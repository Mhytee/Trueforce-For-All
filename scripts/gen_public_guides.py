#!/usr/bin/env python3
"""Generate the public guides/ folder from the guides the plugin ships.

The in-app guides are the source of truth: they are embedded in the plugin
and rendered by its own viewer, which understands three things GitHub does
not.

    [label](guide:key)          a cross-reference to another guide
    [label](tab:key)            a jump to a tab in the settings panel
    {{guide:A|panel:B}}         A in the guide browser, B in the panel

Published raw, those read as dead links and literal braces. So the public
copy is generated: cross-references become relative .md links, panel jumps
become plain text, and the context tokens resolve to their guide half.

One source, one command, no second copy to keep in step by hand:

    python scripts/gen_public_guides.py

It rewrites guides/ in place and prints what changed. Run it after editing
anything under src/TrueforceForAll.Plugin/Guides.
"""

import io
import json
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "src", "TrueforceForAll.Plugin", "Guides")
OUT = os.path.join(ROOT, "guides")

# Titles and grouping mirror BuildGuideEntries() in SettingsControl.Guides.cs,
# which is what the in-app browser lists: same three groups, same order, same
# wording, so a rename in the panel is one copy-across away from the site.
# The one deliberate addition is forza-forward, which the browser does not
# list (the Forza guide and the panel link to it). Anything not named here
# still gets published; it just lands under "More" with a title made from its
# file name.
TITLES = [
    ("Game setup", [
        ("iracing-setup", "iRacing"),
        ("raceroom-setup", "RaceRoom"),
        ("lmu-setup", "Le Mans Ultimate"),
        ("forza-setup", "Forza"),
        ("forza-forward", "Forwarding Forza telemetry to SimHub"),
        ("farming-sim", "Farming Simulator"),
        ("assetto-corsa-setup", "Assetto Corsa"),
        ("csp-bridge", "The TF4ALL CSP Bridge"),
        ("native-trueforce", "Games with native Trueforce"),
        ("telemetry-ffb", "Telemetry Based FFB"),
        ("force-handover", "Force handover"),
    ]),
    ("When something is wrong", [
        ("ffb-not-working", "Force feedback: limp, weak, or silent"),
        ("weak-effects", "Effects feel weak"),
    ]),
    ("Good to know", [
        ("car-facts", "Car facts"),
        ("tuning-effects", "Tuning the effects"),
        ("trueforce-eq", "Trueforce EQ"),
        ("force-and-lights", "Where your rev lights and screen work"),
        ("wheel-screen", "The wheel's screen"),
        ("backup-sync", "Backup and sync"),
        ("light-patterns", "Light patterns"),
        ("lovely-car-data", "Per-car rev light data"),
        ("dash", "TF4ALL Dash"),
        ("home-tile", "The Trueforce widget"),
        ("bindings", "Bindings"),
        ("languages", "Languages and translating"),
        ("normal-ffb", "Will this change or replace my normal force feedback?"),
        ("simhub-license", "Do I need to pay for SimHub?"),
        ("usbpcap", "Why does it need USBPcap, and is that safe?"),
        ("anti-cheat", "Is this anti-cheat safe?"),
        # Not in the in-app browser: the panel shows these two on the
        # Settings and Support us tabs. Listed so the site files them here.
        ("about", "About"),
        ("credits", "Credits"),
    ]),
]

HEADER = ("<!-- Generated from src/TrueforceForAll.Plugin/Guides by "
          "scripts/gen_public_guides.py. Edit the source, not this file. -->\n\n")

# ---- translations -----------------------------------------------------------
#
# Each language the plugin ships gets its own copy of the site under
# guides/<tag>/, written from Guides/<tag>/<key>.md where that guide is
# translated and from the English otherwise (with a line saying so). The pages
# carry `lang: <tag>` front matter, which the layout reads to pick the sidebar,
# the header strings and the language picker's current entry.

LANGDIR = os.path.join(ROOT, "src", "TrueforceForAll.Plugin", "Languages")

# Picker order, each language under its own name.
LANGUAGES = [("en", "English"), ("de", "Deutsch"), ("es", "Español"),
             ("pt", "Português"), ("ru", "Русский"), ("zh", "中文"),
             ("ja", "日本語"), ("ko", "한국어"), ("pl", "Polski"), ("tr", "Türkçe")]

# The panel key each title is read from. BuildGuideEntries() in
# SettingsControl.Guides.cs uses the same keys, so the site and the plugin's
# guide browser name every guide alike in every language.
TITLE_KEYS = {
    "iracing-setup": "Guides_IRacing", "raceroom-setup": "Guides_RaceRoom",
    "lmu-setup": "Guides_LeMansUltimate", "forza-setup": "Guides_Forza",
    "farming-sim": "Guides_FarmingSimulator", "assetto-corsa-setup": "Guides_AssettoCorsa",
    "csp-bridge": "Guides_TF4ALLCSPBridge", "native-trueforce": "Guides_GamesNativeTrueforce",
    "telemetry-ffb": "TelemetryFfb_TeleFfbSection", "force-handover": "Guides_ForceHandover",
    "ffb-not-working": "Guides_ForceFeedbackLimpWeak", "weak-effects": "Guides_EffectsFeelWeak",
    "car-facts": "Settings_CarFacts", "tuning-effects": "Guides_TuningEffects",
    "trueforce-eq": "Guides_TrueforceEq", "force-and-lights": "Guides_WhereRevLightsScreen",
    "wheel-screen": "Guides_WheelSScreen", "backup-sync": "Guides_BackupSync",
    "light-patterns": "Guides_LightPatterns", "lovely-car-data": "Guides_PerCarRevLight",
    "dash": "Guides_TF4ALLDash", "home-tile": "Guides_TrueforceWidget",
    "bindings": "Guides_Bindings", "languages": "Guides_Languages",
    "normal-ffb": "Guides_WillChangeReplaceMy", "simhub-license": "Guides_DoINeedPay",
    "usbpcap": "Guides_WhyDoesNeedUSBPcap", "anti-cheat": "Guides_AntiCheatSafe",
    "about": "Settings_About", "credits": "Support_Credits",
}
GROUP_KEYS = {"Game setup": "Guides_GroupGameSetup",
              "When something is wrong": "Guides_GroupSomethingWrong",
              "Good to know": "Guides_GroupGoodToKnow"}

# What the site says around the guides, per language. `search`, `none` and
# `language` come from the panel's own strings instead (see site_strings).
# forza_forward is the title of the one guide the browser does not list, so
# it has no panel key.
SITE = {
    "en": {"index": "TF4ALL guides", "all": "All guides", "download": "Download",
           "footer": "These are generated from the plugin's own copies, so they never drift from what you see in the app.",
           "untranslated": "", "forza_forward": "Forwarding Forza telemetry to SimHub"},
    "de": {"index": "TF4ALL-Anleitungen", "all": "Alle Anleitungen", "download": "Download",
           "intro": "Dieselben Anleitungen, die das Plugin unter dem **?** in seinem Fenster zeigt.",
           "footer": "Diese Seiten entstehen aus den Kopien im Plugin selbst und weichen daher nie von dem ab, was du in der App siehst. Maschinell aus dem Englischen übersetzt.",
           "untranslated": "Diese Anleitung ist noch nicht übersetzt und erscheint auf Englisch.",
           "forza_forward": "Forza-Telemetrie an SimHub weiterleiten"},
    "es": {"index": "Guías de TF4ALL", "all": "Todas las guías", "download": "Descargar",
           "intro": "Las mismas guías que el plugin muestra bajo el **?** de su panel.",
           "footer": "Se generan a partir de las copias del propio plugin, así que nunca se apartan de lo que ves en la aplicación. Traducción automática del inglés.",
           "untranslated": "Esta guía aún no está traducida y se muestra en inglés.",
           "forza_forward": "Reenviar la telemetría de Forza a SimHub"},
    "pt": {"index": "Guias do TF4ALL", "all": "Todos os guias", "download": "Baixar",
           "intro": "Os mesmos guias que o plugin mostra no **?** do painel.",
           "footer": "Eles são gerados a partir das cópias do próprio plugin, então nunca ficam diferentes do que você vê no app. Tradução automática do inglês.",
           "untranslated": "Este guia ainda não foi traduzido e aparece em inglês.",
           "forza_forward": "Encaminhar a telemetria do Forza para o SimHub"},
    "ru": {"index": "Руководства TF4ALL", "all": "Все руководства", "download": "Скачать",
           "intro": "Те же руководства, что плагин показывает под кнопкой **?** в своей панели.",
           "footer": "Они создаются из копий внутри самого плагина, поэтому никогда не расходятся с тем, что вы видите в приложении. Машинный перевод с английского.",
           "untranslated": "Это руководство ещё не переведено и показано на английском.",
           "forza_forward": "Пересылка телеметрии Forza в SimHub"},
    "zh": {"index": "TF4ALL 指南", "all": "全部指南", "download": "下载",
           "intro": "和插件面板里 **?** 下面显示的是同一套指南。",
           "footer": "这些页面由插件自带的副本生成，所以永远和你在应用里看到的一致。由英文机器翻译。",
           "untranslated": "这篇指南还没有翻译，以英文显示。",
           "forza_forward": "把 Forza 遥测数据转发给 SimHub"},
    "ja": {"index": "TF4ALLガイド", "all": "すべてのガイド", "download": "ダウンロード",
           "intro": "プラグインのパネルの「**?**」から開けるものと同じガイドです。",
           "footer": "プラグイン自身のコピーから生成されるため、アプリで見る内容と食い違うことはありません。英語からの機械翻訳です。",
           "untranslated": "このガイドはまだ翻訳されていないため、英語で表示しています。",
           "forza_forward": "ForzaのテレメトリーをSimHubに転送する"},
    "ko": {"index": "TF4ALL 가이드", "all": "모든 가이드", "download": "다운로드",
           "intro": "플러그인 패널의 **?** 아래에 나오는 것과 같은 가이드입니다.",
           "footer": "플러그인 자체의 사본에서 생성되므로 앱에서 보는 내용과 어긋나지 않습니다. 영어에서 기계 번역했습니다.",
           "untranslated": "이 가이드는 아직 번역되지 않아 영어로 표시됩니다.",
           "forza_forward": "Forza 텔레메트리를 SimHub로 전달하기"},
    "pl": {"index": "Poradniki TF4ALL", "all": "Wszystkie poradniki", "download": "Pobierz",
           "intro": "Te same poradniki, które plugin pokazuje pod **?** w swoim panelu.",
           "footer": "Powstają z kopii w samym pluginie, więc nigdy nie rozjeżdżają się z tym, co widzisz w aplikacji. Tłumaczenie maszynowe z angielskiego.",
           "untranslated": "Ten poradnik nie jest jeszcze przetłumaczony i jest pokazany po angielsku.",
           "forza_forward": "Przekazywanie telemetrii Forzy do SimHub"},
    "tr": {"index": "TF4ALL rehberleri", "all": "Tüm rehberler", "download": "İndir",
           "intro": "Eklentinin panelindeki **?** düğmesiyle açılan rehberlerin aynısı.",
           "footer": "Bu sayfalar eklentinin içindeki kopyalardan oluşturulur, bu yüzden uygulamada gördüklerinizden hiçbir zaman farklılaşmaz. İngilizceden makine çevirisidir.",
           "untranslated": "Bu rehber henüz çevrilmediği için İngilizce gösteriliyor.",
           "forza_forward": "Forza telemetrisini SimHub'a iletme"},
}


def load_panel(lang):
    path = os.path.join(LANGDIR, lang + ".json")
    with io.open(path, encoding="utf-8-sig") as f:
        return json.load(f)


def site_strings(lang, panel):
    """The header, search and footer words for one language. English keeps
    the wording the site has always had."""
    s = dict(SITE[lang])
    if lang == "en":
        s.update(search="Search the guides", none='Nothing matches "{0}"', language="Language")
    else:
        s.update(search=panel.get("GuideBrowser_SearchGuides", "Search the guides"),
                 none=panel.get("GuideBrowser_NoGuideMentions_Fmt", 'Nothing matches "{0}"'),
                 language=panel.get("Settings_Language", "Language"))
    return s


def write_if_changed(path, text, written, label):
    old = io.open(path, encoding="utf-8").read() if os.path.exists(path) else None
    if old != text:
        d = os.path.dirname(path)
        if not os.path.isdir(d):
            os.makedirs(d)
        io.open(path, "w", encoding="utf-8", newline="\n").write(text)
        written.append(label)


def nav_yaml(groups):
    nav = ["# Generated by scripts/gen_public_guides.py. Do not edit by hand.",
           "# The sidebar on the published guides site is built from this."]
    for group, rows in groups:
        nav.append("- group: %s" % yaml_str(group))
        nav.append("  items:")
        for k, t in rows:
            nav.append("      - key: %s" % yaml_str(k))
            nav.append("        title: %s" % yaml_str(t))
    return "\n".join(nav) + "\n"


def publish_language(lang, keys, known, written):
    """guides/<lang>/: every guide, the index, and _data/nav_<lang>.yml."""
    panel = load_panel(lang)
    s = SITE[lang]
    outdir = os.path.join(OUT, lang)

    def title(k):
        if k == "forza-forward":
            return s["forza_forward"]
        return panel.get(TITLE_KEYS.get(k, ""), "") or title_for(k, {})

    translated = 0
    for key in keys:
        src = os.path.join(SRC, lang, key + ".md")
        note = ""
        if os.path.exists(src):
            translated += 1
        else:
            src = os.path.join(SRC, key + ".md")
            note = "> " + s["untranslated"] + "\n\n"
        raw = io.open(src, encoding="utf-8").read()
        body = rewrite_links(resolve_tokens(raw), known).strip() + "\n"
        text = ("---\nlang: %s\n---\n" % lang) + HEADER + "# " + title(key) + "\n\n" + note + body
        write_if_changed(os.path.join(outdir, key + ".md"), text, written, lang + "/" + key + ".md")

    groups = []
    listed = set()
    for group, entries in TITLES:
        rows = [(k, title(k)) for k, _ in entries if k in known]
        if rows:
            groups.append((panel.get(GROUP_KEYS[group], group), rows))
            listed.update(k for k, _ in rows)
    rest = [k for k in keys if k not in listed]
    if rest:
        groups.append(("More", [(k, title(k)) for k in rest]))

    lines = ["---", "lang: " + lang, "---", HEADER.rstrip("\n"), "", "# " + s["index"], "",
             s["intro"], "", s["footer"], ""]
    for group, rows in groups:
        lines.append("## " + group)
        lines.append("")
        for k, t in rows:
            lines.append("- [%s](%s.md)" % (t, k))
        lines.append("")
    write_if_changed(os.path.join(outdir, "README.md"), "\n".join(lines), written, lang + "/README.md")
    write_if_changed(os.path.join(OUT, "_data", "nav_%s.yml" % lang), nav_yaml(groups),
                     written, "_data/nav_%s.yml" % lang)

    stale = [f for f in os.listdir(outdir)
             if f.endswith(".md") and f != "README.md" and f[:-3] not in known]
    for f in stale:
        os.remove(os.path.join(outdir, f))
    return translated, len(stale)


def publish_site_data(written):
    """_data/langs.yml (the picker) and _data/ui.yml (the header and footer
    words), both read by _layouts/default.html and search.json."""
    langs = ["# Generated by scripts/gen_public_guides.py. Do not edit by hand.",
             "# The language picker on the guides site, in this order."]
    for code, name in LANGUAGES:
        langs.append("- code: %s" % yaml_str(code))
        langs.append("  name: %s" % yaml_str(name))
    write_if_changed(os.path.join(OUT, "_data", "langs.yml"), "\n".join(langs) + "\n",
                     written, "_data/langs.yml")

    ui = ["# Generated by scripts/gen_public_guides.py. Do not edit by hand.",
          "# Header, search and footer words per language. search, none and",
          "# language are the plugin's own panel strings."]
    for code, _ in LANGUAGES:
        panel = load_panel(code)
        s = site_strings(code, panel)
        ui.append("%s:" % code)
        for k in ("search", "none", "language", "all", "download", "footer"):
            ui.append("  %s: %s" % (k, yaml_str(s[k])))
    write_if_changed(os.path.join(OUT, "_data", "ui.yml"), "\n".join(ui) + "\n",
                     written, "_data/ui.yml")


def yaml_str(v):
    """Always quote. A title holding a colon or an apostrophe is otherwise a
    YAML landmine, and the build that breaks is on a runner, not here."""
    return '"' + v.replace("\\", "\\\\").replace('"', '\\"') + '"' 


def resolve_tokens(text):
    """{{guide:A|panel:B}} -> A. Either half may be missing or empty."""
    def one(m):
        body = m.group(1)
        parts = dict()
        for half in body.split("|"):
            if ":" in half:
                k, v = half.split(":", 1)
                parts[k.strip()] = v
            elif half.strip():
                parts["guide"] = half
        return parts.get("guide", "")
    return re.sub(r"\{\{(.*?)\}\}", one, text, flags=re.S)


def rewrite_links(text, known):
    """guide:key -> key.md (when it exists), tab:key -> plain label."""
    def guide_link(m):
        label, key = m.group(1), m.group(2)
        return "[%s](%s.md)" % (label, key) if key in known else label
    text = re.sub(r"\[([^\]]+)\]\(guide:([a-z0-9-]+)\)", guide_link, text)
    # A panel jump has no web equivalent: keep the words, drop the link.
    text = re.sub(r"\[([^\]]+)\]\(tab:[a-z0-9-]+\)", r"\1", text)
    return text


def title_for(key, titled):
    if key in titled:
        return titled[key]
    return key.replace("-", " ").capitalize()


def main():
    if not os.path.isdir(SRC):
        print("no guides at " + SRC)
        return 1
    keys = sorted(f[:-3] for f in os.listdir(SRC) if f.endswith(".md"))
    known = set(keys)
    titled = {k: t for _, entries in TITLES for k, t in entries}

    if not os.path.isdir(OUT):
        os.makedirs(OUT)

    written = []
    for key in keys:
        raw = io.open(os.path.join(SRC, key + ".md"), encoding="utf-8").read()
        body = rewrite_links(resolve_tokens(raw), known).strip() + "\n"
        text = HEADER + "# " + title_for(key, titled) + "\n\n" + body
        path = os.path.join(OUT, key + ".md")
        old = io.open(path, encoding="utf-8").read() if os.path.exists(path) else None
        if old != text:
            io.open(path, "w", encoding="utf-8", newline="\n").write(text)
            written.append(key + ".md")

    # The index, in the browser's own order, with anything new at the end.
    lines = [HEADER.rstrip("\n"), "", "# TF4ALL guides", "",
             "The same guides the plugin shows under the **?** in its panel.",
             "They are generated from the plugin's own copies, so they never",
             "drift from what you see in the app.", ""]
    listed = set()
    for group, entries in TITLES:
        rows = [(k, t) for k, t in entries if k in known]
        if not rows:
            continue
        lines.append("## " + group)
        lines.append("")
        for k, t in rows:
            lines.append("- [%s](%s.md)" % (t, k))
            listed.add(k)
        lines.append("")
    rest = [k for k in keys if k not in listed]
    if rest:
        lines.append("## More")
        lines.append("")
        for k in rest:
            lines.append("- [%s](%s.md)" % (title_for(k, titled), k))
        lines.append("")
    index = "\n".join(lines)

    # The site's sidebar, from the same grouping the index just used, so the
    # two can never disagree. Jekyll reads guides/_data/nav.yml on build.
    nav = ["# Generated by scripts/gen_public_guides.py. Do not edit by hand.",
           "# The sidebar on the published guides site is built from this."]
    for group, entries in TITLES:
        rows = [(k, t) for k, t in entries if k in known]
        if not rows:
            continue
        nav.append("- group: %s" % yaml_str(group))
        nav.append("  items:")
        for k, t in rows:
            nav.append("      - key: %s" % yaml_str(k))
            nav.append("        title: %s" % yaml_str(t))
    if rest:
        nav.append("- group: More")
        nav.append("  items:")
        for k in rest:
            nav.append("      - key: %s" % yaml_str(k))
            nav.append("        title: %s" % yaml_str(title_for(k, titled)))
    navdir = os.path.join(OUT, "_data")
    if not os.path.isdir(navdir):
        os.makedirs(navdir)
    npath = os.path.join(navdir, "nav.yml")
    navtext = "\n".join(nav) + "\n"
    old_nav = io.open(npath, encoding="utf-8").read() if os.path.exists(npath) else None
    if old_nav != navtext:
        io.open(npath, "w", encoding="utf-8", newline="\n").write(navtext)
        written.append("_data/nav.yml")

    ipath = os.path.join(OUT, "README.md")
    old = io.open(ipath, encoding="utf-8").read() if os.path.exists(ipath) else None
    if old != index:
        io.open(ipath, "w", encoding="utf-8", newline="\n").write(index)
        written.append("README.md")

    # A guide that vanished upstream should vanish here too.
    stale = [f for f in os.listdir(OUT)
             if f.endswith(".md") and f != "README.md" and f[:-3] not in known]
    for f in stale:
        os.remove(os.path.join(OUT, f))

    publish_site_data(written)
    per_lang = []
    for code, _ in LANGUAGES:
        if code == "en":
            continue
        done, removed = publish_language(code, keys, known, written)
        per_lang.append("%s %d/%d" % (code, done, len(keys)))
        stale += ["%s/(%d)" % (code, removed)] * (1 if removed else 0)

    print("guides: %d published, %d written, %d removed"
          % (len(keys), len(written), len(stale)))
    print("translated: " + ", ".join(per_lang))
    for f in written:
        print("  " + f)
    return 0


if __name__ == "__main__":
    sys.exit(main())
