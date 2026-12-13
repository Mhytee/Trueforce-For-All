// Credits (the Support us tab) and About (the Settings tab).
//
// Two documents, not two forms: the text is Guides\credits.md and
// Guides\about.md, embedded like every guide, translated like every guide and
// published on the guides site from the same files. The panel only hosts them,
// so the README, the site and the plugin say the same thing and there is one
// copy to keep up to date.
//
// Both sections start closed and draw on first open (light on CPU: the panel
// runs beside a game), and again when the panel's language changes while one
// is open. About's link to Credits is a [label](tab:credits) link, which the
// guides site turns into plain text and the panel turns into a jump.

using System;
using System.Windows;
using System.Windows.Threading;
using TrueforceForAll.Plugin.Localization;

namespace TrueforceForAll.Plugin
{
    public partial class SettingsControl
    {
        private bool _creditsRendered;
        private bool _aboutRendered;
        private LocStore _aboutLocStore;

        private void CreditsExpander_Expanded(object sender, RoutedEventArgs e) => RenderCredits();

        private void AboutExpander_Expanded(object sender, RoutedEventArgs e) => RenderAbout();

        private void RenderCredits()
        {
            if (_creditsRendered || CreditsHost == null) return;
            _creditsRendered = true;
            SubscribeAboutLanguage();
            RenderDocInto(CreditsHost, "credits");
        }

        private void RenderAbout()
        {
            if (_aboutRendered || AboutHost == null) return;
            _aboutRendered = true;
            SubscribeAboutLanguage();
            if (AboutVersionText != null)
            {
                var v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
                AboutVersionText.Text = v != null ? Loc.F("Settings_AboutVersion_Fmt", v.ToString(3)) : "";
            }
            RenderDocInto(AboutHost, "about");
        }

        private void RenderDocInto(System.Windows.Controls.Panel host, string guide)
        {
            try
            {
                host.Children.Clear();
                host.Children.Add(MarkdownView.Render(GuideText.Load(guide, GuideContext.Panel), OnPanelDocLink));
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Warn("[TF4ALL] " + guide + " render failed: " + ex.Message);
            }
        }

        /// <summary>Links inside the two documents: a [label](tab:key) arrives
        /// with its scheme and goes where GoToPanelTab sends it; a
        /// [label](guide:key) arrives bare and opens that guide.</summary>
        private void OnPanelDocLink(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (key.StartsWith("tab:", StringComparison.OrdinalIgnoreCase)) GoToPanelTab(key.Substring(4));
            else OpenGuides(key);
        }

        /// <summary>Support us tab, Credits open and scrolled to.</summary>
        private void JumpToCredits()
        {
            SelectTab(SupportTab);
            if (CreditsExpander == null) return;
            CreditsExpander.IsExpanded = true;
            Dispatcher.BeginInvoke(new Action(() => CreditsExpander.BringIntoView()), DispatcherPriority.Background);
        }

        /// <summary>Settings tab, About open and scrolled to.</summary>
        private void JumpToAbout()
        {
            SelectTab(SettingsTab);
            if (AboutExpander == null) return;
            AboutExpander.IsExpanded = true;
            Dispatcher.BeginInvoke(new Action(() => AboutExpander.BringIntoView()), DispatcherPriority.Background);
        }

        // Weak, like the guide steps: the store lives for the whole process and
        // must not root the panel.
        private void SubscribeAboutLanguage()
        {
            var store = Loc.Instance;
            if (store == null || ReferenceEquals(store, _aboutLocStore)) return;
            if (_aboutLocStore != null)
                WeakEventManager<LocStore, EventArgs>.RemoveHandler(_aboutLocStore, nameof(LocStore.LanguageChanged), OnAboutLanguageChanged);
            WeakEventManager<LocStore, EventArgs>.RemoveHandler(store, nameof(LocStore.LanguageChanged), OnAboutLanguageChanged);
            WeakEventManager<LocStore, EventArgs>.AddHandler(store, nameof(LocStore.LanguageChanged), OnAboutLanguageChanged);
            _aboutLocStore = store;
        }

        private void OnAboutLanguageChanged(object sender, EventArgs e)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => OnAboutLanguageChanged(sender, e)));
                return;
            }
            // A closed section redraws when it is next opened.
            _creditsRendered = false;
            _aboutRendered = false;
            if (CreditsExpander?.IsExpanded == true) RenderCredits();
            if (AboutExpander?.IsExpanded == true) RenderAbout();
        }
    }
}
