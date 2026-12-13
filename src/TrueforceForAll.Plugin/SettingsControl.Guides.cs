// The "?" button in the header card: the plugin's guides, and the standing
// Farming Simulator install control one of them opens.
//
// Setup is what the first entries happen to be about, not what the list is:
// some games need something done outside the plugin before the wheel does
// anything (iRacing's two switches, Forza's Data Out, Farming Simulator's game
// mod), and every one of those was delivered by a banner that appears when the
// setup is already wrong, or a dialog that fires once and is gone the moment it
// is answered. Neither is somewhere a user can GO. This is. Anything else worth
// walking someone through belongs here too, so nothing in the button or its
// tooltip promises setup specifically.
//
// EVERY entry is a document. An earlier version mixed documents with entries
// that silently navigated the panel, which meant the list could not be browsed:
// you had to already know which rows were safe to click. Going somewhere is now
// always the second step, behind the guide's own action button, and it happens
// after the window closes rather than underneath it.
//
// The text lives in Guides\*.md, embedded in the DLL (see GuideText) and
// rendered by MarkdownView, the same renderer the release notes use. Two of
// those files are ALSO rendered into the settings panel itself (the Forza and
// Farming Simulator steps), so the steps a reader follows in the guide and the
// steps printed beside the controls are one text, not two that drift.
//
// Its own partial class: SettingsControl.xaml.cs is past 13,000 lines and this
// list will grow.

using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using TrueforceForAll.Plugin.Localization;

namespace TrueforceForAll.Plugin
{
    public partial class SettingsControl
    {
        // ---- the list -----------------------------------------------------------

        private void HelpGuides_Click(object sender, RoutedEventArgs e)
            => OpenGuides(null);

        /// <summary>Open the browser, optionally straight to one guide (the "why?"
        /// links that sit beside individual settings).</summary>
        private void OpenGuides(string initialKey)
        {
            if (_plugin == null) return;
            GuideBrowserWindow.Show(Window.GetWindow(this), BuildGuideEntries(), initialKey, GoToPanelTab);
        }

        /// <summary>Open the guides from outside the panel (a plugin-side
        /// dialog), with an owner the caller supplies: the panel may not be the
        /// visible page, so its own window can be null.</summary>
        internal void OpenGuidesFrom(Window owner, string initialKey)
        {
            if (_plugin == null) return;
            GuideBrowserWindow.Show(owner ?? Window.GetWindow(this), BuildGuideEntries(), initialKey, GoToPanelTab);
        }

        /// <summary>Resolve a [label](tab:key) link inside a guide to a place in
        /// the settings panel: a tab, or a section within one. The browser has
        /// already closed when this runs.</summary>
        private void GoToPanelTab(string key)
        {
            switch ((key ?? "").Trim().ToLowerInvariant())
            {
                case "controls":  SelectTab(ControlsTab); break;
                case "effects":   SelectTab(EffectsTab); break;
                case "lightsync": SelectTab(LightsyncTab); break;
                case "settings":  SelectTab(SettingsTab); break;
                case "ffb":       SelectTab(TelemetryFfbTab); break;
                case "credits":   JumpToCredits(); break;
                case "about":     JumpToAbout(); break;
                case "color-trim":
                    // A section rather than a tab: LIGHTSYNC forward, the Color
                    // Trim expander open, and the scroll deferred until the tab
                    // has laid out (the JumpToForzaTelemetrySetup pattern).
                    // Color Trim is Advanced, so a link from Simple switches
                    // modes on the way, or it would land on nothing.
                    ShowAdvancedMode();
                    SelectTab(LightsyncTab);
                    if (LedTrimExpander != null)
                    {
                        LedTrimExpander.IsExpanded = true;
                        Dispatcher.BeginInvoke(new Action(() => LedTrimExpander.BringIntoView()),
                            DispatcherPriority.Background);
                    }
                    break;
            }
        }

        // Read each time the browser is built, so the headings follow the panel's
        // language like the titles under them. The list groups rows by equal
        // strings, which one build always produces.
        private static string GroupSetup   => Loc.T("Guides_GroupGameSetup");
        private static string GroupTrouble => Loc.T("Guides_GroupSomethingWrong");
        private static string GroupAbout   => Loc.T("Guides_GroupGoodToKnow");

        /// <summary>"Open the &lt;tab&gt; tab", using the name the tab is actually
        /// wearing right now.
        ///
        /// That header is not fixed: it is "Telemetry FFB" normally, "FFB" in the
        /// reshape games, and "Wheel (FFB, LED)" when the lights have not been
        /// given their own tab. A hard-coded label sends the reader looking for a
        /// tab that is not on screen, and it does so worst in iRacing, which is
        /// the one game whose guide is mostly about that tab.
        ///
        /// The name comes from the key the header's own writer last applied, not
        /// from the Header property, so the sentence and the tab cannot end up in
        /// two languages. Before the first write there is no key yet and the XAML
        /// default's key stands in, which is the value the property would have
        /// carried. The guide browser is built when it opens, long after the
        /// panel's first refresh, so in practice the writer has always run.</summary>
        private string TelemetryFfbTabLabel()
            => Loc.F("Guides_OpenTheTab_Fmt", Loc.T(TelemetryFfbTabHeaderKey));

        private List<GuideEntry> BuildGuideEntries()
        {
            var list = new List<GuideEntry>
            {
                new GuideEntry
                {
                    Key = "iracing-setup", Group = GroupSetup,
                    Title = Loc.T("Guides_IRacing"),
                    ActionLabel = TelemetryFfbTabLabel(),
                    Action = () => SelectTab(TelemetryFfbTab),
                },
                new GuideEntry
                {
                    Key = "raceroom-setup", Group = GroupSetup,
                    Title = Loc.T("Guides_RaceRoom"),
                    ActionLabel = TelemetryFfbTabLabel(),
                    Action = () => SelectTab(TelemetryFfbTab),
                },
                new GuideEntry
                {
                    Key = "lmu-setup", Group = GroupSetup,
                    Title = Loc.T("Guides_LeMansUltimate"),
                    ActionLabel = TelemetryFfbTabLabel(),
                    Action = () => SelectTab(TelemetryFfbTab),
                },
                new GuideEntry
                {
                    Key = "forza-setup", Group = GroupSetup,
                    Title = Loc.T("Guides_Forza"),
                    ActionLabel = Loc.T("Guides_OpenUDPSettings"),
                    Action = () => JumpToForzaTelemetrySetup(openTroubleshooter: false),
                    // The forwarding half lives in its own file because the panel
                    // shows it in a different place: down beside the forward host
                    // and port boxes, not under the Data Out steps. One text, two
                    // homes, rather than a second copy written for each.
                    Extra = () => GuideText.Load("forza-forward"),
                },
                new GuideEntry
                {
                    Key = "farming-sim", Group = GroupSetup,
                    Title = Loc.T("Guides_FarmingSimulator"),
                    ActionLabel = Loc.T("Guides_OpenModInstaller"),
                    Action = JumpToFsModSetup,
                },
                new GuideEntry
                {
                    Key = "assetto-corsa-setup", Group = GroupSetup,
                    Title = Loc.T("Guides_AssettoCorsa"),
                    ActionLabel = Loc.T("Guides_InstallTF4ALLCSPBridge"),
                    Action = () => _plugin.InstallAcCspBridgeInteractive(),
                },
                // What the bridge IS, kept apart from how to install it: the setup
                // guide above is a procedure and already long, and someone asking
                // "what is this thing about to touch my game" wants a page, not a
                // paragraph buried above the install steps.
                new GuideEntry
                {
                    Key = "csp-bridge", Group = GroupSetup,
                    Title = Loc.T("Guides_TF4ALLCSPBridge"),
                    ActionLabel = Loc.T("Guides_InstallTF4ALLCSPBridge"),
                    Action = () => _plugin.InstallAcCspBridgeInteractive(),
                },
                // Game-specific like the rows above it, and the thing to read
                // when a title the plugin stands aside in is the one you want to
                // drive: the cure is a game-side switch, which is setup.
                new GuideEntry
                {
                    Key = "native-trueforce", Group = GroupSetup,
                    Title = Loc.T("Guides_GamesNativeTrueforce"),
                    ActionLabel = Loc.T("Guides_OpenFullTable"),
                    Action = () => OpenUrl(
                        "https://github.com/Mhytee/Trueforce-For-All#games-with-native-trueforce"),
                },
                new GuideEntry
                {
                    Key = "telemetry-ffb", Group = GroupSetup,
                    Title = Loc.T("TelemetryFfb_TeleFfbSection"),
                    ActionLabel = TelemetryFfbTabLabel(),
                    Action = () => SelectTab(TelemetryFfbTab),
                },
                // The other half of that story, kept separate because the two want
                // OPPOSITE game-side settings and one page could not say both
                // without hedging the sentence that matters most. The FFB tab
                // already renames itself per game along the same line.
                new GuideEntry
                {
                    Key = "force-handover", Group = GroupSetup,
                    Title = Loc.T("Guides_ForceHandover"),
                    ActionLabel = TelemetryFfbTabLabel(),
                    Action = () => SelectTab(TelemetryFfbTab),
                },

                new GuideEntry
                {
                    Key = "ffb-not-working", Group = GroupTrouble,
                    Title = Loc.T("Guides_ForceFeedbackLimpWeak"),
                    ActionLabel = Loc.T("Guides_RunSelfTest"),
                    Action = RunWheelCheck,
                },
                new GuideEntry
                {
                    Key = "weak-effects", Group = GroupTrouble,
                    Title = Loc.T("Guides_EffectsFeelWeak"),
                    ActionLabel = Loc.T("Guides_OpenGainControls"),
                    Action = () =>
                    {
                        SelectTab(EffectsTab);
                        Dispatcher.BeginInvoke(new Action(() => MasterGainSlider?.BringIntoView()),
                            DispatcherPriority.Background);
                    },
                },
                new GuideEntry
                {
                    Key = "car-facts", Group = GroupAbout,
                    Title = Loc.T("Settings_CarFacts"),
                    ActionLabel = Loc.T("Guides_OpenCarFacts"),
                    Action = JumpToCarFacts,
                },
                new GuideEntry
                {
                    Key = "tuning-effects", Group = GroupAbout,
                    Title = Loc.T("Guides_TuningEffects"),
                    ActionLabel = Loc.T("Guides_OpenEffectsTab"),
                    Action = () => SelectTab(EffectsTab),
                },
                new GuideEntry
                {
                    Key = "trueforce-eq", Group = GroupAbout,
                    Title = Loc.T("Guides_TrueforceEq"),
                    ActionLabel = Loc.T("Guides_OpenTrueforceEq"),
                    Action = JumpToTrueforceEq,
                },
                // Gated the same way the lights guide's own entry is not: the
                // screen is G PRO / RS50 only, so on a detected wheel without one
                // the entry would open a page about hardware the reader does not
                // have. Fails OPEN on an undetected wheel, like the LIGHTSYNC tab.
                // Why the lights and screen are conditional at all: the page the
                // two force guides, the bridge and the screen guide all point at
                // to explain themselves. Sits beside the screen guide rather than
                // in Game setup, since it is an explainer and not a procedure;
                // the titles keep them apart (this one is WHERE they work, the
                // other is what you put on the screen).
                new GuideEntry
                {
                    Key = "force-and-lights", Group = GroupAbout,
                    Title = Loc.T("Guides_WhereRevLightsScreen"),
                    ActionLabel = Loc.T("Guides_OpenLightsSettings"),
                    Action = JumpToWheelLights,
                },
                new GuideEntry
                {
                    Key = "wheel-screen", Group = GroupAbout,
                    Title = Loc.T("Guides_WheelSScreen"),
                    Visible = () => !(_plugin != null && _plugin.WheelDetected
                                      && !_plugin.WheelHasOledScreen),
                    ActionLabel = Loc.T("Guides_OpenScreenSettings"),
                    Action = JumpToWheelScreen,
                },
                new GuideEntry
                {
                    Key = "backup-sync", Group = GroupAbout,
                    Title = Loc.T("Guides_BackupSync"),
                    ActionLabel = Loc.T("Guides_OpenBackupSync"),
                    Action = JumpToBackupSync,
                },
                new GuideEntry
                {
                    // Gated on the tab existing, which is BOTH terms of the rule in
                    // ApplyLightsyncTabVisibility, not just the unlock. A detected
                    // wheel whose strip has a fixed look (the G923) never gets the
                    // tab however unlocked the setting is, and listing a guide whose
                    // button selects a collapsed tab strands the reader on an empty
                    // pane. Fails OPEN on an undetected wheel, same as the tab does,
                    // so a wheel powered on after SimHub does not lose the entry.
                    Key = "light-patterns", Group = GroupAbout,
                    Title = Loc.T("Guides_LightPatterns"),
                    Visible = () => _plugin?.Settings?.LightsyncTabUnlocked == true
                                 && !(_plugin.WheelDetected && !_plugin.WheelHasSelectableLightPattern),
                    ActionLabel = Loc.T("Guides_OpenLIGHTSYNCTab"),
                    Action = () => SelectTab(LightsyncTab),
                },
                new GuideEntry
                {
                    Key = "lovely-car-data", Group = GroupAbout,
                    Title = Loc.T("Guides_PerCarRevLight"),
                    ActionLabel = Loc.T("Guides_OpenLovelyDataset"),
                    Action = () => OpenUrl("https://github.com/Lovely-Sim-Racing/lovely-car-data"),
                },
                // TF4ALL Dash. The phone button in the header and the Settings
                // section are both entry points to the QR dialog, which carries
                // the getting-it-there steps; what neither surface says is what
                // the dash IS, which is the thing a user has to know before
                // they would ever press a phone-shaped button.
                new GuideEntry
                {
                    Key = "dash", Group = GroupAbout,
                    Title = Loc.T("Guides_TF4ALLDash"),
                    ActionLabel = Loc.T("Guides_OpenPhone"),
                    Action = () => DashPhoneAccess_Click(null, null),
                },
                // The home-screen tile. Its two sliders carry one word each, in
                // someone else's UI, with no room for a sentence: "Master" reads
                // to a wheel user as the wheel's own force strength, which is the
                // one thing it is not. The "?" in the tile's corner opens this.
                new GuideEntry
                {
                    Key = "home-tile", Group = GroupAbout,
                    Title = Loc.T("Guides_TrueforceWidget"),
                },
                new GuideEntry
                {
                    Key = "bindings", Group = GroupAbout,
                    Title = Loc.T("Guides_Bindings"),
                    ActionLabel = Loc.T("Guides_OpenControlsTab"),
                    Action = () => SelectTab(ControlsTab),
                },
                new GuideEntry
                {
                    Key = "languages", Group = GroupAbout,
                    Title = Loc.T("Guides_Languages"),
                    ActionLabel = Loc.T("Guides_OpenLanguageSettings"),
                    Action = JumpToLanguage,
                },
                new GuideEntry
                {
                    Key = "normal-ffb", Group = GroupAbout,
                    Title = Loc.T("Guides_WillChangeReplaceMy"),
                },
                new GuideEntry
                {
                    Key = "simhub-license", Group = GroupAbout,
                    Title = Loc.T("Guides_DoINeedPay"),
                    Extra = LiveTelemetryRateLine,
                },
                new GuideEntry
                {
                    Key = "usbpcap", Group = GroupAbout,
                    Title = Loc.T("Guides_WhyDoesNeedUSBPcap"),
                },
                new GuideEntry
                {
                    Key = "anti-cheat", Group = GroupAbout,
                    Title = Loc.T("Guides_AntiCheatSafe"),
                },
            };
            return list;
        }

        /// <summary>The one thing a document cannot do: tell the reader what rate
        /// they are getting right now. We cannot ask SimHub whether it is licensed,
        /// but the rate IS the difference, and we measure it.</summary>
        private string LiveTelemetryRateLine()
        {
            var src = _plugin?.TelemetrySource;
            double hz = src?.MeasuredHz ?? 0;
            if (src == null || hz <= 0)
                return Loc.T("Guides_StartGameDiagnosticsSection");
            return Loc.F("Guides_RightNowHz_Fmt", src.Name, hz, (src.IsEnhanced
                     ? Loc.T("Guides_DataComesStraightGame")
                     : ""));
        }

        private void SelectTab(object tab)
        {
            if (MainTabs != null && tab != null) MainTabs.SelectedItem = tab;
        }

        // ---- the panel's own copies of two guides -------------------------------

        /// <summary>Render the Forza and Farming Simulator step lists into the
        /// settings panel from the SAME Markdown the guides show.
        ///
        /// Those steps used to be four and three hand-written TextBlocks in the
        /// XAML. Once the guides carried the same steps there were two texts to
        /// keep in agreement, and the one nobody would remember to update is the
        /// one printed next to the controls. Called once, from the panel's
        /// first refresh, and again whenever the panel's language changes, since
        /// the guides are translated too.</summary>
        private void RenderEmbeddedGuideSteps()
        {
            if (_guideStepsRendered) return;
            _guideStepsRendered = true;
            SubscribeGuideStepsLanguage();
            try
            {
                if (ForzaStepsHost != null)
                {
                    ForzaStepsHost.Children.Clear();
                    ForzaStepsHost.Children.Add(MarkdownView.Render(
                        GuideText.Load("forza-setup", GuideContext.Panel)));
                }
                if (ForzaForwardStepsHost != null)
                {
                    ForzaForwardStepsHost.Children.Clear();
                    ForzaForwardStepsHost.Children.Add(
                        MarkdownView.Render(GuideText.Load("forza-forward", GuideContext.Panel)));
                }
                // The Farming Simulator block is NOT rendered here. It is the
                // one whose text depends on state that changes while the panel is
                // open, so RefreshModsList owns it.
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Warn("[TF4ALL] Guide steps render failed: " + ex.Message);
            }
        }
        private bool _guideStepsRendered;
        private LocStore _guideStepsLocStore;

        // Weak, like MotdStrip: the store lives for the whole process and must
        // not root the panel. Remove before Add so a second first-refresh cannot
        // stack two registrations.
        private void SubscribeGuideStepsLanguage()
        {
            var store = Loc.Instance;
            if (store == null || ReferenceEquals(store, _guideStepsLocStore)) return;
            if (_guideStepsLocStore != null)
                WeakEventManager<LocStore, EventArgs>.RemoveHandler(_guideStepsLocStore, nameof(LocStore.LanguageChanged), OnGuideStepsLanguageChanged);
            WeakEventManager<LocStore, EventArgs>.RemoveHandler(store, nameof(LocStore.LanguageChanged), OnGuideStepsLanguageChanged);
            WeakEventManager<LocStore, EventArgs>.AddHandler(store, nameof(LocStore.LanguageChanged), OnGuideStepsLanguageChanged);
            _guideStepsLocStore = store;
        }

        private void OnGuideStepsLanguageChanged(object sender, EventArgs e)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => OnGuideStepsLanguageChanged(sender, e)));
                return;
            }
            if (!_guideStepsRendered) return;   // the first refresh has not drawn them yet
            _guideStepsRendered = false;
            RenderEmbeddedGuideSteps();
        }

        // ---- routes the guides' action buttons take -----------------------------

        /// <summary>Settings tab, Diagnostics open, and the self-test run. Deferred
        /// so the tab has laid out before the result lands under it.</summary>
        private void RunWheelCheck()
        {
            SelectTab(SettingsTab);
            if (DiagnosticsExpander != null) DiagnosticsExpander.IsExpanded = true;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                SelfTestButton?.BringIntoView();
                SelfTest_Click(null, null);
            }), DispatcherPriority.Background);
        }

        private void WheelLightsWhy_Click(object sender, RoutedEventArgs e)
            => OpenGuides("force-and-lights");

        /// <summary>The "What this covers" link beside the Lovely credit. The
        /// credit itself stays in the panel because the licence asks for it;
        /// this is the disclosure that used to sit under it.</summary>
        private void LovelyGuide_Click(object sender, RoutedEventArgs e)
            => OpenGuides("lovely-car-data");

        /// <summary>Open the lights section, wherever it currently lives: the block
        /// is REPARENTED into the LIGHTSYNC tab when that tab is unlocked, so its
        /// tab cannot be named here without being wrong for half of users. Walking
        /// up to whichever tab owns it right now is the only version that stays
        /// true.</summary>
        private void JumpToWheelLights()
        {
            if (WheelLightsBlock == null) return;
            var tab = FindAncestorTab(WheelLightsBlock);
            if (tab != null) SelectTab(tab);
            Dispatcher.BeginInvoke(new Action(() => WheelLightsBlock.BringIntoView()),
                DispatcherPriority.Background);
        }

        /// <summary>The OLED block, wherever it currently lives. The twin of
        /// JumpToWheelLights, and reparented the same way: the screen settings sit
        /// on the LIGHTSYNC tab when that tab is unlocked and on the FFB tab when
        /// it is not, so the tab cannot be named here without being wrong for half
        /// of users.</summary>
        private void JumpToWheelScreen()
        {
            if (WheelScreenBlock == null) return;
            var tab = FindAncestorTab(WheelScreenBlock);
            if (tab != null) SelectTab(tab);
            Dispatcher.BeginInvoke(new Action(() => WheelScreenBlock.BringIntoView()),
                DispatcherPriority.Background);
        }

        /// <summary>The Car Facts block in the pinned header. No tab to select:
        /// the header card sits above the tabs and is on screen whatever is
        /// selected, so this only opens the expander and scrolls to it.</summary>
        private void JumpToCarFacts()
        {
            if (CarFactsExpander == null) return;
            CarFactsExpander.IsExpanded = true;
            Dispatcher.BeginInvoke(new Action(() => CarFactsExpander.BringIntoView()),
                DispatcherPriority.Background);
        }

        /// <summary>Effects tab, the Trueforce EQ open and scrolled to. The EQ
        /// is Advanced, so a link from Simple switches modes on the way, or it
        /// would land on nothing.</summary>
        private void JumpToTrueforceEq()
        {
            ShowAdvancedMode();
            SelectTab(EffectsTab);
            if (TrueforceEqExpander != null) TrueforceEqExpander.IsExpanded = true;
            Dispatcher.BeginInvoke(new Action(() => TrueforceEqExpander?.BringIntoView()),
                DispatcherPriority.Background);
        }

        /// <summary>Settings tab, Language open and scrolled to.</summary>
        private void JumpToLanguage()
        {
            SelectTab(SettingsTab);
            if (LanguageExpander != null) LanguageExpander.IsExpanded = true;
            Dispatcher.BeginInvoke(new Action(() => LanguageExpander?.BringIntoView()),
                DispatcherPriority.Background);
        }

        /// <summary>Settings tab, Backup &amp; Sync open and scrolled to.</summary>
        private void JumpToBackupSync()
        {
            SelectTab(SettingsTab);
            if (BackupExpander != null) BackupExpander.IsExpanded = true;
            Dispatcher.BeginInvoke(new Action(() => BackupExpander?.BringIntoView()),
                DispatcherPriority.Background);
        }

        private static TabItem FindAncestorTab(DependencyObject d)
        {
            while (d != null)
            {
                if (d is TabItem tab) return tab;
                // Logical first: a reparented panel keeps its logical parent chain
                // even before the visual tree for that tab has been built.
                var next = LogicalTreeHelper.GetParent(d);
                if (next == null && d is System.Windows.Media.Visual)
                    next = System.Windows.Media.VisualTreeHelper.GetParent(d);
                d = next;
            }
            return null;
        }

        // ---- Farming Simulator mod: the standing install control ----------------

        /// <summary>Settings tab, Farming Simulator section open and scrolled to.
        /// The FS twin of JumpToForzaTelemetrySetup.</summary>
        private void JumpToFsModSetup()
        {
            SelectTab(SettingsTab);
            // Expanding raises Expanded, which refreshes the rows, so the state
            // shown is read at the moment it is looked at.
            if (FsModExpander == null) return;
            if (FsModExpander.IsExpanded) RefreshModsList();
            else FsModExpander.IsExpanded = true;
            Dispatcher.BeginInvoke(new Action(() => FsModExpander.BringIntoView()),
                DispatcherPriority.Background);
        }

        private void FsModExpander_Expanded(object sender, RoutedEventArgs e)
            => RefreshModsList();

        /// <summary>Rebuild one row per Farming Simulator title found on this PC.
        ///
        /// Read on open rather than on the refresh tick: this is disk state that
        /// only changes when someone installs something, and rebuilding buttons
        /// under the pointer several times a second is its own bug.</summary>
        // Rebuild the mods list: one card per installable mod found on this PC.
        // This is the home for every game mod (Farming Simulator telemetry, the
        // Assetto Corsa TF4ALL CSP Bridge, and any future one). Each card is
        // uniform: title + version, a short description, a status line, and
        // Install/Remove buttons.
        private void RefreshModsList()
        {
            if (_plugin == null || FsModTargetsPanel == null) return;
            FsModTargetsPanel.Children.Clear();

            // Group as we build so installed mods can lead the list, then the
            // available-but-not-installed, then the greyed unavailable ones.
            var installedCards = new List<UIElement>();
            var availableCards = new List<UIElement>();
            var otherCards = new List<UIElement>();
            void Add(bool installed, bool available, UIElement card)
                => (installed ? installedCards : available ? availableCards : otherCards).Add(card);

            // Farming Simulator: one card per title we ship a mod for, whether
            // or not it is on this PC. A title that is not installed still shows,
            // greyed, with a note, so the list is the same on every machine.
            foreach (var t in _plugin.FsModTargets())
            {
                var target = t;
                bool found = t.GameFound;
                bool inst = found && t.Installed;
                string status = !found
                    ? Loc.T("Guides_GameNotInstalledPC")
                    : t.Installed
                        ? Loc.T("Guides_InstalledTickGameS")
                        : Loc.T("Guides_NotInstalled");
                Add(inst, found, BuildModCard(
                    t.DisplayName,
                    Loc.T("Guides_EnhancedTelemetryGroundTexture"),
                    "v" + _plugin.FsModVersionString,
                    found, t.Installed, status,
                    found ? (Action)(() => InstallFsModFor(target)) : null,
                    inst ? (Action)(() => UninstallFsModFor(target)) : null));
            }

            // Arcade cabinets under TeknoParrot: one card per configured game.
            // The list comes from TeknoParrot's own profiles, so it reflects what
            // this PC actually has rather than a fixed catalogue.
            foreach (var a in _plugin.ArcadeModTargets())
            {
                var target = a;
                bool ready = a.GameFound && a.IniFound && !string.IsNullOrEmpty(a.WrapperName);
                bool arcIn = ready && a.Installed;
                string arcStatus = !a.GameFound
                    ? Loc.T("Guides_GameFolderNotFound")
                    : string.IsNullOrEmpty(a.WrapperName)
                    ? Loc.T("Guides_SetFFBArcadePluginUpGame")
                    : !a.IniFound
                        ? Loc.T("Guides_RunGameOnceTeknoParrot")
                        : a.Installed
                            ? Loc.T("Guides_InstalledRestartGameSoLoads")
                            : a.HasStamp && !a.PublishModeOn
                                ? Loc.T("Guides_InstalledButGameNo")
                                : Loc.T("Guides_NotInstalled");
                Add(arcIn, ready, BuildModCard(
                    a.DisplayName,
                    Loc.T("Guides_BringsCabinetSOwn"),
                    "v" + _plugin.ArcadeModVersionString,
                    ready, a.Installed, arcStatus,
                    ready ? (Action)(() => InstallArcadeModFor(target)) : null,
                    arcIn ? (Action)(() => UninstallArcadeModFor(target)) : null));
            }

            // Assetto Corsa: the TF4ALL CSP Bridge. Greyed when Assetto Corsa
            // with Custom Shaders Patch is not on this PC.
            bool avail = _plugin.AcCspAvailable();
            bool acIn = avail && _plugin.AcCspBridgeInstalled();
            string acStatus = !avail
                ? "Needs Assetto Corsa with Custom Shaders Patch."
                : acIn
                    ? "Installed. Restart Assetto Corsa so CSP loads it."
                    : "Not installed.";
            Add(acIn, avail, BuildModCard(
                Loc.T("Guides_AssettoCorsaTF4ALLCSP"),
                Loc.T("Guides_RequiresCustomShadersPatch"),
                "v" + _plugin.AcCspBridgeVersionString,
                avail, acIn, acStatus,
                avail ? (Action)(() => InstallAcCspRow()) : null,
                acIn ? (Action)(() => UninstallAcCspRow()) : null));

            foreach (var c in installedCards) FsModTargetsPanel.Children.Add(c);
            foreach (var c in availableCards) FsModTargetsPanel.Children.Add(c);
            foreach (var c in otherCards) FsModTargetsPanel.Children.Add(c);

            // The bottom line is only for install/remove outcomes now; every mod
            // has its own card, so there is no "nothing found" case to report.
            if (FsModTargetsStatus != null) FsModTargetsStatus.Visibility = Visibility.Collapsed;
        }

        private static System.Windows.Media.Brush ModCardBrush(string hex)
            => new System.Windows.Media.SolidColorBrush(
                   (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex));

        // One uniform mod card, drawn in a bordered panel: title + version across
        // the top with the Install/Remove buttons, a wrapped description, then a
        // status line. When the mod is not available on this PC (game or CSP
        // missing) the whole card is dimmed and Install is disabled.
        private UIElement BuildModCard(string title, string description, string version,
                                       bool available, bool installed, string status,
                                       Action onInstall, Action onRemove)
        {
            var card = new StackPanel();

            var head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleWrap = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            titleWrap.Children.Add(new TextBlock
            {
                Text = title,
                FontWeight = FontWeights.SemiBold,
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center,
            });
            if (!string.IsNullOrEmpty(version))
                titleWrap.Children.Add(new TextBlock
                {
                    Text = "  " + version,
                    FontSize = 11,
                    Opacity = 0.6,
                    VerticalAlignment = VerticalAlignment.Center,
                });
            Grid.SetColumn(titleWrap, 0);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(buttons, 1);
            var install = new Button
            {
                Content = installed ? Loc.T("Settings_UsbPcapReinstall") : Loc.T("TelemetryFfb_FsModInstall"),
                Padding = new Thickness(12, 3, 12, 3),
                IsEnabled = available && onInstall != null,
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = installed ? Loc.T("Guides_CopyModAgainOver") : Loc.T("Guides_InstallMod"),
            };
            if (install.IsEnabled)
            {
                ModalButtonTheme.Primary(install);
                install.Click += (s, ev) => onInstall?.Invoke();
            }
            buttons.Children.Add(install);
            if (onRemove != null)
            {
                var rm = new Button
                {
                    Content = Loc.T("PresetManager_Remove"),
                    Padding = new Thickness(12, 3, 12, 3),
                    Margin = new Thickness(6, 0, 0, 0),
                    Cursor = System.Windows.Input.Cursors.Hand,
                    ToolTip = Loc.T("Guides_RemoveMod"),
                };
                ModalButtonTheme.Destructive(rm);
                rm.Click += (s, ev) => onRemove.Invoke();
                buttons.Children.Add(rm);
            }

            head.Children.Add(titleWrap);
            head.Children.Add(buttons);
            card.Children.Add(head);

            var help = TryFindResource("HelpText") as Style;
            card.Children.Add(new TextBlock
            {
                Text = description,
                Style = help,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 0),
            });
            if (!string.IsNullOrEmpty(status))
                card.Children.Add(new TextBlock
                {
                    Text = status,
                    FontSize = 11,
                    Opacity = 0.7,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 2, 0, 0),
                });

            var border = new Border
            {
                Background = ModCardBrush("#14FFFFFF"),
                BorderBrush = ModCardBrush("#33FFFFFF"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 0, 0, 8),
                Child = card,
                Opacity = available ? 1.0 : 0.55,
            };
            return border;
        }

        // Mods-list Install/Remove for the Assetto Corsa bridge, with inline
        // status like the Farming Simulator rows. Remove is confirmed.
        private void InstallAcCspRow()
        {
            if (_plugin == null) return;
            string err = _plugin.InstallAndEnableAcCspBridge();
            // A failure in the status line at the foot of the section goes
            // unseen; a refusal needs a dialog the user cannot miss, and
            // "close Content Manager and try again" should be one click.
            while (err != null)
            {
                // The dialog carries a real link to the setup guide instead of
                // describing where to find it.
                var guideLink = new TextBlock { Margin = new Thickness(0, 8, 0, 0) };
                var link = new System.Windows.Documents.Hyperlink(
                    new System.Windows.Documents.Run(Loc.T("Guides_OpenAssettoCorsaSetup")))
                {
                    Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x6C, 0xB4, 0xEE)),
                };
                link.Click += (s2, e2) => OpenGuides("assetto-corsa-setup");
                guideLink.Inlines.Add(link);
                bool? again = TrueforceDialog.Show(Window.GetWindow(this),
                    Loc.T("Guides_CouldNotInstallTF4ALL"), err,
                    DialogKind.Error, okLabel: Loc.T("Guides_Retry"), cancelLabel: Loc.T("Common_Cancel"), goldOk: true,
                    extraContent: guideLink);
                if (again != true) { RefreshModsList(); return; }
                err = _plugin.InstallAndEnableAcCspBridge();
            }
            string outcome = Loc.T("Guides_TF4ALLCSPBridgeInstalled");
            RefreshModsList();
            if (FsModTargetsStatus == null) return;
            FsModTargetsStatus.Text = outcome;
            FsModTargetsStatus.Visibility = Visibility.Visible;
        }

        private void UninstallAcCspRow()
        {
            if (_plugin == null) return;
            bool? go = TrueforceDialog.Show(Window.GetWindow(this),
                Loc.T("Guides_RemoveTF4ALLCSPBridge"),
                Loc.T("Guides_DeletesBridgeScriptAssetto"),
                DialogKind.Destructive, okLabel: Loc.T("PresetManager_Remove"), cancelLabel: Loc.T("Guides_Keep"));
            if (go != true) return;
            string err = _plugin.UninstallAcCspBridge();
            while (err != null)
            {
                bool? again = TrueforceDialog.Show(Window.GetWindow(this),
                    Loc.T("Guides_CouldNotRemoveTF4ALL"), err,
                    DialogKind.Error, okLabel: Loc.T("Guides_Retry"), cancelLabel: Loc.T("Common_Cancel"), goldOk: true);
                if (again != true) { RefreshModsList(); return; }
                err = _plugin.UninstallAcCspBridge();
            }
            string outcome = Loc.T("Guides_TF4ALLCSPBridgeRemoved");
            RefreshModsList();
            if (FsModTargetsStatus == null) return;
            FsModTargetsStatus.Text = outcome;
            FsModTargetsStatus.Visibility = Visibility.Visible;
        }

        /// <summary>Confirm, then remove. Confirmed because it deletes a file
        /// from another product's folder, and the confirm says the thing a user
        /// actually needs to weigh: the steering is not what they are giving
        /// up.</summary>
        private void UninstallFsModFor(TrueforcePlugin.FsModTarget t)
        {
            if (_plugin == null) return;
            bool? go = TrueforceDialog.Show(Window.GetWindow(this),
                Loc.T("Guides_RemoveFarmingSimulatorMod"),
                Loc.F("Guides_DeletesTF4ALLEnhancedTelemetry_Fmt", t.DisplayName),
                DialogKind.Destructive, okLabel: Loc.T("PresetManager_Remove"), cancelLabel: Loc.T("Guides_Keep"));
            if (go != true) return;

            string err = _plugin.UninstallFsMod(t.Game);
            string outcome = err == null
                ? Loc.F("Guides_RemovedStopsLoadingNext_Fmt", t.DisplayName)
                : Loc.F("Guides_CouldNotRemove_Fmt", t.DisplayName, err);
            RefreshModsList();
            if (FsModTargetsStatus == null) return;
            FsModTargetsStatus.Text = outcome;
            FsModTargetsStatus.Visibility = Visibility.Visible;
        }

        private void InstallArcadeModFor(TrueforcePlugin.ArcadeModTarget t)
        {
            if (_plugin == null) return;
            string err = _plugin.InstallArcadeMod(t);
            string outcome = err == null
                ? Loc.F("Guides_InstalledRestartGameSo_Fmt", t.DisplayName)
                : Loc.F("Guides_InstallFailed_Fmt", t.DisplayName, err);
            // Rebuild first, THEN write the outcome: the rebuild owns that line.
            RefreshModsList();
            if (FsModTargetsStatus == null) return;
            FsModTargetsStatus.Text = outcome;
            FsModTargetsStatus.Visibility = Visibility.Visible;
        }

        private void UninstallArcadeModFor(TrueforcePlugin.ArcadeModTarget t)
        {
            if (_plugin == null) return;
            bool? go = TrueforceDialog.Show(Window.GetWindow(this),
                Loc.T("Guides_RemoveArcadePlugin"),
                Loc.F("Guides_PutsBackWayWas_Fmt", t.DisplayName),
                DialogKind.Destructive, okLabel: Loc.T("PresetManager_Remove"), cancelLabel: Loc.T("Guides_Keep"));
            if (go != true) return;

            string err = _plugin.UninstallArcadeMod(t);
            string outcome = err == null
                ? Loc.F("Guides_RemovedTakesEffectNext_Fmt", t.DisplayName)
                : Loc.F("Guides_CouldNotRemove_Fmt", t.DisplayName, err);
            RefreshModsList();
            if (FsModTargetsStatus == null) return;
            FsModTargetsStatus.Text = outcome;
            FsModTargetsStatus.Visibility = Visibility.Visible;
        }

        private void InstallFsModFor(TrueforcePlugin.FsModTarget t)
        {
            if (_plugin == null) return;
            string err = _plugin.InstallFsMod(t.Game);
            string outcome = err == null
                ? Loc.F("Guides_InstalledLoadsNextTime_Fmt", t.DisplayName)
                : Loc.F("Guides_InstallFailed_Fmt", t.DisplayName, err);
            // Rebuild first so the row reads Installed / Reinstall, THEN write the
            // outcome: the rebuild owns that line and would clear it.
            RefreshModsList();
            if (FsModTargetsStatus == null) return;
            FsModTargetsStatus.Text = outcome;
            FsModTargetsStatus.Visibility = Visibility.Visible;
        }
    }
}
