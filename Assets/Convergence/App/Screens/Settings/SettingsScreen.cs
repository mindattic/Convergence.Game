using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    public sealed class SettingsScreen : HubPage
    {
        public override string Id => "settings";

        /// <summary>Opens scrolled to the How to play section, once (the pause menu's How to play row, GG-T3727).</summary>
        private bool openAtHelp;
        public SettingsScreen(bool atHelp = false) => openAtHelp = atHelp;

        protected override string Title => UiText.Get("settings/title");
        /// <summary>The active profile (GG-T99), in the header (GG-T454).</summary>
        protected override string Subtitle => UiText.Get("settings/profile", ("name", App.Profile?.Name));
        protected override string SubtitleName => "settings-profile";

        /// <summary>The difficulty dial (§22.9, GG-T309): − / level / + (each a 132-px target), then one line naming what
        /// the level does and its reward multiplier. Saved at once; the next battle is built at the new level.</summary>
        private void DifficultyControl(SettingsSave st, VisualElement parent)
        {
            st.Difficulty ??= new DifficultySettings();
            int level = DifficultyTable.Clamp(st.Difficulty.Level);
            void Set(int to)
            {
                st.Difficulty.Level = Math.Max(DifficultyTable.Min, Math.Min(DifficultyTable.Max, to));
                App.SaveSettings(); Refresh();
            }
            // GG-T2419: a menu row like every other setting (the row height, padding, label and icon of its neighbours), the
            // stepper on its end the way the shop's item rows carry theirs; the stepper shows the level, so no value label.
            var row = Ui.MenuRow(UiText.Get("settings/difficulty"), null, null, parent);
            row.name = "settings-difficulty";
            row.style.paddingTop = row.style.paddingBottom = Space.S0; // the stepper's targets are the row's height
            row.Q<Label>("value")?.RemoveFromHierarchy();
            row.KindIcon(RowKind.Bounty); // GG-T750 (§26.7)
            var n = Ui.Stepper(row, level.ToString(), () => Set(level - 1), () => Set(level + 1), out var minus, out var plus);
            minus.name = "difficulty-down";
            n.name = "difficulty-level";
            plus.name = "difficulty-up";
            Ui.SetEnabled(minus, level > DifficultyTable.Min);
            Ui.SetEnabled(plus, level < DifficultyTable.Max);
            Ui.Note(DifficultyTable.Describe(level) + " Applies from the next battle.", parent).name = "difficulty-text";
        }

        /// <summary>A parent passed the gate this visit, so the limit cycles freely until Settings closes.</summary>
        private bool limitUnlocked;

        /// <summary>The monthly spending limit (§25.18.1, GG-T1559): the wallet's limit and this month's spend, cycled through
        /// <see cref="SpendLimits.Choices"/> behind the parental gate unless the wallet answered adult.</summary>
        private void SpendingLimitRow(AccountWallet wallet, VisualElement parent)
        {
            void Cycle()
            {
                wallet.MonthlyLimitCents = SpendLimits.Next(wallet.MonthlyLimitCents);
                DiamondExchange.WalletDirty = true;
                App.PersistWallet();
                Refresh();
            }
            string spent = SpendLimits.Money(C, SpendLimits.SpentCents(wallet, DateTime.UtcNow));
            var row = Ui.MenuRow(UiText.Get("settings/spending-limit"), UiText.Get("settings/spend-limit-value", ("limit", SpendLimits.Describe(C, wallet)), ("spent", spent)), () =>
            {
                if (limitUnlocked || !SpendLimits.LimitGated(wallet)) Cycle();
                else SpendGate.Parental(() => { limitUnlocked = true; Cycle(); });
            }, parent);
            row.name = "settings-spending-limit";
            row.KindIcon(RowKind.Shop);
        }

        /// <summary>Delete all game data (§15, GG-T1580): two questions, then <see cref="GameApp.DeleteAllData"/> erases this
        /// device's profiles, slots, settings, wallet, logs and records, and the cloud copies, and the app starts over at the title.
        /// The words come from <see cref="GameDataErase"/>: purchases only while the product sells something, cloud copies only
        /// when there is a cloud (GG-T3771).</summary>
        private void DeleteAllDataRow(VisualElement parent)
        {
            var row = Ui.MenuRow(UiText.Get("settings/delete-all"), UiText.Get("settings/delete-all-erase"), () =>
                Confirm.Show(UiText.Get(GameDataErase.AskId(App.Cloud != null && App.Cloud.Active)), UiText.Get("settings/delete-all-delete"), () =>
                    Confirm.Show(UiText.Get(GameDataErase.LastAskId, ("shards", ShardText.Plural)), UiText.Get("settings/delete-all-confirm"), () =>
                        App.DeleteAllData(ok => App.Toast(ok ? UiText.Get("settings/delete-all-done") : UiText.Get("settings/delete-all-partial"))))), parent);
            row.name = "settings-delete-all-data";
            row.KindIcon(RowKind.Delete);
        }

        /// <summary>Party levels the Developer section cycles through.</summary>
        private static readonly int[] DevLevels = { 1, 5, 10, 20, 30, 40, 50 };

        /// <summary>Shards one tap of the Developer section's Give shards adds (a dev grant, GG-T1965).</summary>
        private static int DevShards = 1000;

        /// <summary>Settings &gt; Developer (GG-T1938): shown only once the version line was tapped seven times on this device.
        /// The Cheats switch adds the pause menu's cheat rows and the DEV badge; with it on, the save cheats below run the
        /// dev automation's own code paths (<see cref="Dev.DevCheats"/>) on the loaded save.</summary>
        private void DeveloperSection(VisualElement w, Action<string> section)
        {
            section(UiText.Get("settings-dev/heading"));
            bool cheats = Dev.DevOptions.Cheats;
            var toggle = Ui.MenuRow(UiText.Get("settings-dev/cheats"), UiText.Get(cheats ? "common/on" : "common/off"), () => { Dev.DevOptions.SetCheats(!cheats); Refresh(); }, w);
            toggle.name = "settings-dev-cheats";
            toggle.KindIcon(RowKind.Settings);
            bool perfHud = Dev.PerfStats.HudOn;
            var hudRow = Ui.MenuRow(UiText.Get("settings-dev/perf-hud"), UiText.Get(perfHud ? "common/on" : "common/off"), () => { Dev.PerfStats.SetHud(!perfHud); Refresh(); }, w);
            hudRow.name = "settings-dev-perfhud";
            hudRow.KindIcon(RowKind.Settings);
            var gallery = Ui.MenuRow(UiText.Get("settings-dev/gallery"), UiText.Get("common/open"), () => App.Router.Push(new ComponentGalleryScreen()), w);
            gallery.name = "settings-dev-components";
            gallery.KindIcon(RowKind.Settings);
#if CONVERGENCE_DEV || UNITY_EDITOR
            // GG-T3716: one ability effect at a time, on its own. Dev text, like the labs': never shipped, so not a Prose key.
            var scene = Ui.MenuRow("Developer Scene (ability effects)", UiText.Get("common/open"), () => App.Router.Push(new Dev.EffectScene(null)), w);
            scene.name = "settings-dev-effects";
            scene.KindIcon(RowKind.Settings);
#endif
            if (!cheats) { Ui.Note(UiText.Get("settings-dev/cheats-off"), w); return; }
            var s = App.Save;
            if (s == null) { Ui.Note(UiText.Get("settings-dev/no-save"), w); return; }
            var c = App.Content;
            void Cheat(string label, string value, string name, Action act, string done)
            {
                var row = Ui.MenuRow(label, value, () => { act(); App.Persist(); App.Toast(done); Refresh(); }, w);
                row.name = name;
                row.KindIcon(RowKind.Settings);
            }
            Cheat(UiText.Get("settings-dev/gold"), UiText.Get("settings-dev/gold-value"), "settings-dev-gold", () => s.Gold += 10000, UiText.Get("settings-dev/gold-done"));
            Cheat(UiText.Get("settings-dev/items"), UiText.Get("settings-dev/items-value"), "settings-dev-items", () =>
            {
                foreach (var item in c.Items.Values.Where(i => i.Type == ItemType.Consumable)) Dev.DevCheats.GiveItem(s, item.Id, 10);
            }, UiText.Get("settings-dev/items-done"));
            Cheat(UiText.Get("settings-dev/stages"), UiText.Get("settings-dev/stages-value", ("cleared", s.HighestClearedStage + 1), ("total", c.CampaignStages().Count)), "settings-dev-stages",
                () => Dev.DevCheats.UnlockAllStages(c, s), UiText.Get("settings-dev/stages-done"));
            Cheat(UiText.Get("settings-dev/stations"), "", "settings-dev-stations", () => Dev.DevCheats.UnlockAllStations(s), UiText.Get("settings-dev/stations-done"));
            int level = s.Roster.Count > 0 ? s.Roster.Max(Progression.Level) : 1;
            int next = DevLevels.FirstOrDefault(l => l > level);
            if (next == 0) next = DevLevels[0];
            Cheat(UiText.Get("settings-dev/level"), UiText.Get("settings-dev/level-value", ("level", level), ("next", next)), "settings-dev-level",
                () => Dev.DevCheats.SetLevel(s.Roster, next), UiText.Get("settings-dev/level-done", ("next", next)));
            Cheat(UiText.Get("settings-dev/shards"), UiText.Get("settings-dev/shards-value", ("count", Ui.Count(DevShards))), "settings-dev-shards",
                () => Dev.DevCheats.GiveShards(c, s, DevShards),
                UiText.Get("settings-dev/shards-done", ("shards", ShardText.Of(DevShards))));
            Cheat(UiText.Get("settings-dev/story"), "", "settings-dev-story", () => Dev.DevCheats.SkipStoryBeats(c, s), UiText.Get("settings-dev/story-done"));
        }

        protected override void BuildBody(VisualElement body)
        {
            // The active profile's settings (GG-T99, §15.4): one set for every save slot, kept in its settings.json.
            var st = App.Settings;
            // GG-T454: one scrolling list (the rows, then How to play), so the last rows are never cut off a short phone.
            // GG-T1223: grouped into sections; GG-T1968 orders them Accessibility, Gameplay, Sound, Graphics, Display, Experimental, Data, then About (GG-T1543).
            var w = Ui.ListPanel(body, null, out var scroll, "settings-list");
            // GG-T750 (§26.7): every setting row leads with its own kind icon (GG-T1886), the save rows with the Save disk.
            VisualElement Row(RowKind kind, string label, string value, Action set, string name = null)
            {
                Action apply = () => { set(); App.ApplySettings(); App.SaveSettings(); Refresh(); };
                var row = Ui.MenuRow(label, value, apply, w);
                row.KindIcon(kind); // returns the icon, so the automation name goes on the row itself
                if (name != null) row.name = name;
                return row;
            }
            void Toggle(RowKind kind, string label, bool value, Action<bool> set, string name = null) => Row(kind, label, UiText.Get(value ? "common/on" : "common/off"), () => set(!value), name);
            void Cycle(RowKind kind, string label, float value, float[] opts, string fmt, Action<float> set, string name = null)
            {
                int i = Array.FindIndex(opts, o => Mathf.Abs(o - value) < 0.01f);
                Row(kind, label, string.Format(System.Globalization.CultureInfo.InvariantCulture, fmt, value), () => set(opts[(i + 1) % opts.Length]), name);
            }
            void CycleInt(RowKind kind, string label, int value, int[] opts, Func<int, string> text, Action<int> set, string name)
            {
                int i = Array.IndexOf(opts, value);
                Row(kind, label, text(value), () => set(opts[(i + 1) % opts.Length]), name);
            }
            void Section(string title) => Ui.Section(title, w).name = "settings-section-" + title.ToLowerInvariant();
            void CycleFont()
            {
                var names = Fonts.Presets.Select(p => p.Name).ToArray();
                int i = Array.IndexOf(names, st.FontName);
                st.FontName = names[(i + 1) % names.Length];
                App.ApplySettings(); App.SaveSettings(); Refresh();
            }
            // GG-T1222: Window mode and Resolution only apply to a desktop player, Thumb margin only to a phone.
            bool mobile = Application.isMobilePlatform;
            bool desktop = !mobile && Application.platform != RuntimePlatform.WebGLPlayer;

            Section(UiText.Get("settings/section/accessibility"));
            // GG-T495: text size, applied live to every screen (TextSize classes on the UI root).
            Row(RowKind.Text, UiText.Get("settings/text-size"), $"{TextSize.Clamp(st.TextScale)}%", () => st.TextScale = TextSize.Next(st.TextScale), "settings-text-size");
            Toggle(RowKind.Eye, UiText.Get("settings/colorblind"), st.ColorblindMode, v => st.ColorblindMode = v);
            Toggle(RowKind.Pause, UiText.Get("settings/reduce-motion"), st.ReduceMotion, v => st.ReduceMotion = v);
            Toggle(RowKind.Timer, UiText.Get("settings/untimed-turns"), st.UntimedTurns, v => st.UntimedTurns = v, "settings-untimed-turns"); // GG-T1978 (§2.0.1)
            // GG-T392: the look presets are developer dials, hidden while Features.LookPresets is off (GameApp.ApplySettings
            // then draws with the default theme, font and word wrap).
            if (Features.LookPresets)
            {
                // GG-T407: every window theme (presets, the player's own, and the editor for gradient, texture and frame).
                // GG-T1968: the theme editor is a developer tool, so only dev builds and the editor list it.
                if (Application.isEditor || Dev.DevOptions.DevBuild)
                {
                    var windows = Ui.MenuRow(UiText.Get("settings/windows"), Art.ThemeName, () => App.Router.Push(new WindowEditorScreen()), w);
                    windows.name = "settings-windows";
                    windows.KindIcon(RowKind.Window);
                }
                Ui.MenuRow(UiText.Get("settings/font"), st.FontName, CycleFont, w).KindIcon(RowKind.Type);
                // GG-T305: how wrapped text breaks, applied live to every screen (TextFit).
                Row(RowKind.TextWrap, UiText.Get("settings/text-wrapping"), st.Hyphenate ? UiText.Get("settings/wrap-hyphenate") : UiText.Get("settings/wrap-word"), () => st.Hyphenate = !st.Hyphenate, "settings-text-wrap");
            }

            if (DiamondExchange.Wallet != null)
            {
                // GG-T1458: equip and buy cosmetics (unit frames, window themes, hub backdrops).
                var wardrobe = Ui.MenuRow(UiText.Get("wardrobe/title"), UiText.Get("common/open"), () => App.Router.Push(new WardrobeScreen()), w);
                wardrobe.name = "settings-wardrobe";
                wardrobe.KindIcon(RowKind.Wardrobe);
            }
            Section(UiText.Get("settings/section/gameplay"));
            DifficultyControl(st, w); // GG-T309: the 1..10 dial
            Cycle(RowKind.Speed, UiText.Get("settings/battle-speed"), st.BattleSpeed, new[] { 0.5f, 1f, 1.5f, 2f, 3f }, "×{0:0.#}", v => st.BattleSpeed = v);
            Toggle(RowKind.Timer, UiText.Get("settings/drag-timer", ("n", BattleConfig.DragTimerSeconds)), st.DragTimer, v => st.DragTimer = v);
            Toggle(RowKind.Confirm, UiText.Get("settings/confirm-actions"), st.ConfirmActions, v => st.ConfirmActions = v);
            Toggle(RowKind.Focus, UiText.Get("settings/pincer-close-ups"), st.PincerCutIns, v => st.PincerCutIns = v);
            Toggle(RowKind.BoardGrid, UiText.Get("settings/board-grid"), st.BoardGrid, v => st.BoardGrid = v, "settings-board-grid"); // GG-T2429: off by default

            Section(UiText.Get("settings/section/sound"));
            Cycle(RowKind.Speaker, UiText.Get("settings/master-volume"), st.MasterVolume, new[] { 0f, 0.2f, 0.4f, 0.6f, 0.8f, 1f }, "{0:0%}", v => st.MasterVolume = v, "settings-master-volume");
            Cycle(RowKind.Note, UiText.Get("settings/music-volume"), st.MusicVolume, new[] { 0f, 0.2f, 0.4f, 0.6f, 0.8f, 1f }, "{0:0%}", v => st.MusicVolume = v);
            Cycle(RowKind.Wave, UiText.Get("settings/sound-volume"), st.SfxVolume, new[] { 0f, 0.25f, 0.5f, 0.7f, 0.85f, 1f }, "{0:0%}", v => st.SfxVolume = v);
            Toggle(RowKind.NoteOff, UiText.Get("settings/mute-music"), st.MuteMusic, v => st.MuteMusic = v);
            Toggle(RowKind.SpeakerOff, UiText.Get("settings/mute-sound"), st.MuteSfx, v => st.MuteSfx = v);
            Toggle(RowKind.WindowOff, UiText.Get("settings/mute-unfocused"), st.MuteWhenUnfocused, v => st.MuteWhenUnfocused = v, "settings-mute-unfocused");

            // GG-T1221: quality (-1 = the project's own), vsync, shake and effects amount.
            Section(UiText.Get("settings/section/graphics"));
            var qualities = QualitySettings.names;
            CycleInt(RowKind.Quality, UiText.Get("settings/quality"), st.QualityLevel >= 0 && st.QualityLevel < qualities.Length ? st.QualityLevel : -1,
                Enumerable.Range(-1, qualities.Length + 1).ToArray(), q => q < 0 ? UiText.Get("settings/quality-default") : qualities[q], v => st.QualityLevel = v, "settings-quality");
            if (!mobile) Toggle(RowKind.Sync, UiText.Get("settings/vsync"), st.VSync, v => st.VSync = v, "settings-vsync"); // GG-T1240: mobile ignores vsync
            Cycle(RowKind.Shake, UiText.Get("settings/screen-shake"), st.ScreenShake, new[] { 0f, 0.5f, 1f }, "{0:0%}", v => st.ScreenShake = v, "settings-screen-shake");
            Cycle(RowKind.Effects, UiText.Get("settings/effects"), st.VfxAmount, new[] { 0f, 0.5f, 1f }, "{0:0%}", v => st.VfxAmount = v, "settings-effects");

            Section(UiText.Get("settings/section/display"));
            // GG-T2102: 120 Hz only where the display draws it (ProMotion iPhones, 120 Hz Galaxies); elsewhere the game runs at 60.
            if (ThermalStepDown.HighRefreshSupported)
                CycleInt(RowKind.Gauge, UiText.Get("settings/frame-rate"), GameSettings.ClampFrameRateCap(st.FrameRateCap), new[] { 60, ThermalStepDown.HighFrameRate },
                    f => $"{f} Hz", v => st.FrameRateCap = v, "settings-frame-rate");
            if (desktop)
            {
                CycleInt(RowKind.Window, UiText.Get("settings/window-mode"), GameSettings.ClampFullScreen(st.FullScreen), new[] { -1, 0, 1 },
                    m => m < 0 ? UiText.Get("settings/as-launched") : m == 1 ? UiText.Get("settings/fullscreen") : UiText.Get("settings/windowed"), v => st.FullScreen = v, "settings-window-mode");
                var sizes = new List<(int w, int h)> { (0, 0) };
                foreach (var r in UnityEngine.Screen.resolutions)
                    if (!sizes.Contains((r.width, r.height))) sizes.Add((r.width, r.height));
                // GG-T1238: a saved size missing from this monitor's list (other monitor, hand edit) is still applied by
                // ApplyDisplay, so list it rather than show "As launched" for it.
                var saved = (st.ResolutionWidth, st.ResolutionHeight);
                if (saved.Item1 > 0 && saved.Item2 > 0 && !sizes.Contains(saved)) sizes.Add(saved);
                int at = Math.Max(0, sizes.IndexOf(saved));
                Row(RowKind.Frame, UiText.Get("settings/resolution"), at == 0 ? UiText.Get("settings/as-launched") : $"{sizes[at].w}×{sizes[at].h}", () =>
                {
                    var next = sizes[(at + 1) % sizes.Count];
                    st.ResolutionWidth = next.w; st.ResolutionHeight = next.h;
                }, "settings-resolution");
            }
            if (mobile)
                CycleInt(RowKind.Hand, UiText.Get("settings/thumb-margin"), GameSettings.ClampThumbMargin(st.ThumbMargin), new[] { 0, 24, 48, 72, GameSettings.MaxThumbMargin },
                    m => m == 0 ? UiText.Get("common/off") : UiText.Get("settings/px", ("n", m)), v => st.ThumbMargin = v, "settings-thumb-margin");
            CycleInt(RowKind.Scale, UiText.Get("settings/ui-scale"), GameSettings.ClampUiScale(st.UiScale), new[] { 80, 90, 100 }, s => $"{s}%", v => st.UiScale = v, "settings-ui-scale");

            // GG-T2445: the Experimental section and its Turn mode row are gone; the game plays Mode A only (§2.13).

            Section(UiText.Get("settings/section/data"));
            // GG-T607 (§15.2): move a slot to another device as a copyable code, no cloud account needed.
            var transfer = Ui.MenuRow(UiText.Get("settings/transfer-save"), UiText.Get("settings/copy-code"), () => App.Router.Push(new SaveExportScreen(App.Slot >= 0 ? App.Slot : Math.Max(0, App.Saves?.Root == null ? 0 : SaveFiles.MostRecent(App.Saves.Root)))), w);
            transfer.name = "settings-transfer-save";
            transfer.KindIcon(RowKind.Save);
            var importRow = Ui.MenuRow(UiText.Get("settings/import-save"), UiText.Get("settings/paste-code"), () => App.Router.Push(new SaveImportScreen()), w);
            importRow.name = "settings-import-save";
            importRow.KindIcon(RowKind.Save);
            if (Features.RealMoney && DiamondExchange.Wallet != null) SpendingLimitRow(DiamondExchange.Wallet, w);
            DeleteAllDataRow(w);

            // GG-T1543: the public pages (StoreLinks, GG-T1542), crash-report consent (inert until GG-T1546), then the
            // GG-T1330 About screen (studio, copyright, third-party notices) and the version line CrashReporter records.
            Section(UiText.Get("settings/section/about"));
            void Link(RowKind kind, string label, string url, string name)
            {
                var row = Ui.MenuRow(label, UiText.Get("common/open"), () => Legal.Open(url), w);
                row.KindIcon(kind);
                row.name = name;
            }
            Link(RowKind.Document, UiText.Get("settings/privacy"), Legal.PrivacyPolicyUrl, "settings-privacy");
            Link(RowKind.Document, UiText.Get("settings/terms"), Legal.TermsUrl, "settings-terms");
            Link(RowKind.Talk, UiText.Get("settings/support"), Legal.SupportUrl, "settings-support");
            if (CrashReporter.CanShare) // GG-T3771: hidden while there is nothing to send to
                Toggle(RowKind.Status, UiText.Get("settings/share-crash-reports"), st.ShareCrashReports, v => st.ShareCrashReports = v, "settings-share-crash-reports");
            var about = Ui.MenuRow(UiText.Get("settings/credits"), "", () => App.Router.Push(new AboutScreen()), w);
            about.name = "settings-about";
            about.KindIcon(RowKind.Document);
            var version = Ui.Note(UiText.Get("settings/version", ("version", Legal.VersionLine())), w);
            version.name = "settings-version";
            Dev.DevOptions.CountTaps(version); // GG-T1938: seven taps unlock the Developer section
            if (Dev.DevOptions.Unlocked) DeveloperSection(w, Section);
            var help = Ui.El("col", w);
            help.name = "settings-help";
            if (openAtHelp)
                scroll.RegisterCallback<GeometryChangedEvent>(_ =>
                {
                    if (!openAtHelp || help.layout.height <= 0) return;
                    openAtHelp = false;
                    scroll.scrollOffset = new Vector2(0, help.worldBound.y - scroll.contentContainer.worldBound.y);
                });
            Ui.Section(UiText.Get("settings/how-to-play"), help);
            Ui.Para(Coach.LoopLine, help).name = "settings-loop-line";
            var t = Ui.Para(UiText.Get("settings/how-to-play-text"), help);
            if (S != null)
            {
                // GG-T539: one button brings back every lesson: the first battle's (on The Tithe Moors I), each battle system's
                // the next time it comes up, and every Camp and vendor lesson. It also turns lessons back on after Skip tutorial.
                var replay = RowIcon.IconButton(UiText.Get("settings/replay-tutorials"), RowKind.NewGamePlus, () => { Coach.ResetAll(S); Done(Result.Success(UiText.Get("settings/lessons-reset"))); }, "btn--small", Ui.Actions(help));
                replay.name = "replay-camp-tips";
                // GG-T1648: practice a drill from Settings; not from the pause menu, which opens Settings mid-battle.
                if (!App.Router.Stack.Any(x => x is BattleScreen))
                    RowIcon.IconButton(UiText.Get("settings/play-drill"), RowKind.Stage, () => App.Router.Push(new DrillPickerScreen()), "btn--small", replay.parent).name = "settings-play-drill";
            }
        }
    }
}
