// Guide text, loaded from the .md files embedded in the DLL.
//
// Embedded rather than written to PluginsData for the same reason the iRacing
// firing patterns are: no installer step, no folder to go stale or half-written,
// and a plain three-DLL deploy carries the guides with it.
//
// Authoring a guide is writing Markdown in Guides\<name>.md and adding one line
// to the menu. No C# string concatenation, no escaped newlines, and the file
// reads as the guide reads.
//
// Translations sit in Guides\<tag>\<name>.md and are picked by the panel's
// language, one guide at a time, falling back to English. Guides\<tag>\
// sources.json records which English text each one was translated from, so
// tools\loc\validate.ps1 can list the ones that need a refresh.

using System;
using System.IO;
using System.Reflection;
using TrueforceForAll.Plugin.Localization;

namespace TrueforceForAll.Plugin
{
    /// <summary>Where a guide's text is being shown. Two of these files render
    /// both in the help browser and inside the settings panel, and a sentence
    /// that points at a control reads differently depending on whether the
    /// reader is standing in front of it.</summary>
    internal enum GuideContext
    {
        /// <summary>The help browser: the reader is not looking at the panel, so
        /// a control has to be named and located.</summary>
        Guide,
        /// <summary>Rendered into the settings panel itself: the control is on
        /// screen, so naming its tab reads as though it were somewhere else.</summary>
        Panel,
    }

    internal static class GuideText
    {
        /// <summary>Load Guides\<paramref name="name"/>.md. Returns a short
        /// placeholder rather than throwing or showing an empty window if the
        /// resource is missing: a guide that fails to load is a build mistake,
        /// and the reader should see something that says so.</summary>
        /// <param name="ctx">Picks between the two halves of any
        /// {{guide:...|panel:...}} token in the file. See ApplyContext.</param>
        internal static string Load(string name, GuideContext ctx = GuideContext.Guide)
            => ApplyContext(LoadRaw(name), ctx);

        /// <summary>Resolve the context tokens in a guide.
        ///
        /// Syntax: {{guide:seen in the browser|panel:seen in the settings panel}}.
        /// Either half may be omitted, and a half may be empty, which is how a
        /// sentence drops a clause in one context and keeps it in the other.
        /// A literal '|' cannot appear inside a token; nothing needs one.
        ///
        /// This exists because the alternative was writing the text twice, and
        /// the copy that gets forgotten is always the one nobody is looking at.
        /// Deliberately tiny: two named branches, no nesting, no conditions.</summary>
        internal static string ApplyContext(string md, GuideContext ctx)
        {
            if (string.IsNullOrEmpty(md) || md.IndexOf("{{", StringComparison.Ordinal) < 0)
                return md;
            string want = ctx == GuideContext.Panel ? "panel" : "guide";
            var sb = new System.Text.StringBuilder(md.Length);
            int i = 0;
            while (i < md.Length)
            {
                int open = md.IndexOf("{{", i, StringComparison.Ordinal);
                if (open < 0) { sb.Append(md, i, md.Length - i); break; }
                int close = md.IndexOf("}}", open + 2, StringComparison.Ordinal);
                if (close < 0) { sb.Append(md, i, md.Length - i); break; }

                sb.Append(md, i, open - i);
                foreach (string part in md.Substring(open + 2, close - open - 2).Split('|'))
                {
                    int colon = part.IndexOf(':');
                    if (colon <= 0) continue;
                    if (string.Equals(part.Substring(0, colon).Trim(), want,
                                      StringComparison.OrdinalIgnoreCase))
                    {
                        sb.Append(part.Substring(colon + 1));
                        break;
                    }
                }
                i = close + 2;
            }
            return sb.ToString();
        }

        /// <summary>The language a guide would be shown in right now: the panel's
        /// language when that guide has a translation, else the nearest parent
        /// that has one ("pt-BR" falls to "pt"), else English. One guide at a
        /// time, so a guide written after a language was translated still shows,
        /// in English, instead of leaving a hole in the list.</summary>
        internal static string ResolveLanguage(string name)
        {
            var asm = typeof(GuideText).Assembly;
            string tag = Loc.Instance?.ActiveTag;
            for (string t = tag; !string.IsNullOrEmpty(t); t = LocStore.ParentTag(t))
            {
                if (string.Equals(t, LocStore.EnglishTag, StringComparison.OrdinalIgnoreCase)) break;
                if (asm.GetManifestResourceInfo(ResourceName(t, name)) != null) return t;
            }
            return LocStore.EnglishTag;
        }

        /// <summary>Guides\<name>.md for English, Guides\<tag>\<name>.md for a
        /// translation. The csproj builds the same names from the folders.</summary>
        private static string ResourceName(string tag, string name)
            => string.IsNullOrEmpty(tag) || string.Equals(tag, LocStore.EnglishTag, StringComparison.OrdinalIgnoreCase)
                ? "TrueforceForAll.Plugin.Guides." + name + ".md"
                : "TrueforceForAll.Plugin.Guides." + tag + "." + name + ".md";

        private static string LoadRaw(string name)
        {
            string resource = ResourceName(ResolveLanguage(name), name);
            try
            {
                var asm = typeof(GuideText).Assembly;
                using (Stream s = asm.GetManifestResourceStream(resource))
                {
                    if (s == null)
                    {
                        SimHub.Logging.Current.Warn("[TF4ALL] Guide resource missing: " + resource);
                        return Loc.T("Guides_GuideMissingBuildPlease");
                    }
                    using (var r = new StreamReader(s))
                        return r.ReadToEnd();
                }
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Warn("[TF4ALL] Guide load failed (" + resource + "): " + ex.Message);
                return Loc.T("Guides_GuideCouldNotLoaded");
            }
        }
    }
}
