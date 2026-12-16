using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Convergence.Core.Battle;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using Unity.Shared.Core;
using Unity.Shared.Core.Json;

namespace Convergence.Meta
{
    /// <summary>
    /// Player profiles (bible §15.4, GG-T99) on top of the shared com.mindattic.unity.shared package: each profile is
    /// <c>Profiles/&lt;Name&gt;/settings.json</c> plus <c>Profiles/&lt;Name&gt;/Saves/slot1-3.json</c>. Settings belong to the
    /// profile, not to a save slot (this reverses the 2026-10-09 "settings are per save slot" amendment). The shared
    /// <c>common</c> block carries what every MindAttic game reads (volumes, mutes, reduce motion, language); everything
    /// Convergence-only lives under <c>game</c>. <see cref="SettingsSave"/> stays the in-memory model the app reads.
    /// </summary>
    public static class GameSettings
    {
        /// <summary>Keys of the Convergence-only <c>game</c> block of settings.json.</summary>
        public static class Keys
        {
            public const string BattleSpeed = "battleSpeed";
            public const string DragTimer = "dragTimer";
            public const string UntimedTurns = "untimedTurns";
            public const string ColorblindMode = "colorblindMode";
            public const string PincerCutIns = "pincerCutIns";
            public const string ConfirmActions = "confirmActions";
            public const string BoardGrid = "boardGridOn"; // GG-T3113: renamed when the default turned on, so a profile saved with the old off default shows the grid
            public const string MenuTheme = "menuTheme";
            /// <summary>The player's own window themes (GG-T407): an array of <see cref="WindowThemeDef"/> objects.</summary>
            public const string CustomThemes = "customThemes";
            /// <summary>Brightness/Contrast/Gamma per preset theme (GG-T563): {"&lt;name&gt;": {"brightness", "contrast", "gamma"}}.</summary>
            public const string ThemeTones = "themeTones";
            public const string FontName = "fontName";
            public const string Hyphenate = "hyphenate";
            public const string Difficulty = "difficulty";
            /// <summary>Settings → Text size (GG-T495): 100, 115 or 130 (percent).</summary>
            public const string TextScale = "textScale";
            /// <summary>The turn mode (§2.13, GG-T773): a <see cref="Convergence.Core.Battle.TurnMode"/> name, default Mode A (AnyHeroEveryTurn, GG-T2445).</summary>
            public const string TurnMode = "turnMode";
            /// <summary>Graphics and Sound (GG-T1221): see the matching <see cref="SettingsSave"/> fields.</summary>
            public const string QualityLevel = "qualityLevel";
            public const string FrameRateCap = "frameRateCap";
            public const string VSync = "vsync";
            public const string ScreenShake = "screenShake";
            public const string VfxAmount = "vfxAmount";
            public const string MasterVolume = "masterVolume";
            public const string MuteWhenUnfocused = "muteWhenUnfocused";
            /// <summary>Display and Accessibility (GG-T1222): see the matching <see cref="SettingsSave"/> fields.</summary>
            public const string FullScreen = "fullScreen";
            public const string ResolutionWidth = "resolutionWidth";
            public const string ResolutionHeight = "resolutionHeight";
            public const string ThumbMargin = "thumbMargin";
            public const string UiScale = "uiScale";
            /// <summary>GG-T1618: the first-run commander-name prompt is done; a profile without the key but with save slots counts as done.</summary>
            public const string FirstRunDone = "firstRunDone";
            /// <summary>GG-T1645: this profile pressed To Camp after the last drill on some slot; Start Campaign then defaults to Skip.</summary>
            public const string DrillsFinished = "drillsFinished";
            /// <summary>Settings → About → Share crash reports (GG-T1543); missing = off.</summary>
            public const string ShareCrashReports = "shareCrashReports";
            /// <summary>The equipped cosmetics (GG-T1456): {"&lt;CosmeticKind&gt;": "&lt;cosmetic id&gt;"}; missing = none equipped.</summary>
            public const string Cosmetics = "cosmetics";
        }

        /// <summary>The most design px Display → Thumb margin may keep clear (GG-T1222).</summary>
        public const int MaxThumbMargin = 96;

        /// <summary>A window mode the game offers (GG-T1222): -1 (as launched), 0 windowed or 1 fullscreen.</summary>
        public static int ClampFullScreen(int mode) => mode == 0 || mode == 1 ? mode : -1;

        /// <summary>A window dimension in px (GG-T1222), or 0 (as launched) for anything not positive.</summary>
        public static int ClampResolution(int px) => Math.Max(0, px);

        /// <summary>A thumb margin in design px (GG-T1222), held to 0..<see cref="MaxThumbMargin"/>.</summary>
        public static int ClampThumbMargin(int px) => Math.Min(MaxThumbMargin, Math.Max(0, px));

        /// <summary>A UI scale the game offers (GG-T1222): 80, 90 or 100 percent; 100 for anything else in the file.</summary>
        public static int ClampUiScale(int pct) => pct == 80 || pct == 90 ? pct : 100;

        /// <summary>A text size the game offers (GG-T495), or 100 for anything else in the file.</summary>
        public static int ClampTextScale(int pct) => pct == 115 || pct == 130 ? pct : 100;

        /// <summary>A frame rate the game offers (GG-T2102): 60 or 120; 60 for anything else in the file, the old 30 and uncapped included.</summary>
        public static int ClampFrameRateCap(int fps) => fps == 120 ? 120 : 60;

        /// <summary>The settings a profile's settings.json holds, with defaults for anything missing.</summary>
        public static SettingsSave Read(ProfileSettings ps, bool hasSaves = false)
        {
            var d = new SettingsSave();
            if (ps == null) return d;
            // Read the stored values, not CommonSettings' properties: those report 0/muted during a CLI session mute
            // (SessionSwitches.Muted), and writing that back would make a session-only mute permanent.
            var c = ps.Common.Data;
            d.MusicVolume = Clamp01(c.GetFloat(CommonSettings.Keys.MusicVolume, d.MusicVolume));
            d.SfxVolume = Clamp01(c.GetFloat(CommonSettings.Keys.SfxVolume, d.SfxVolume));
            d.MuteMusic = c.GetBool(CommonSettings.Keys.MuteMusic, d.MuteMusic);
            d.MuteSfx = c.GetBool(CommonSettings.Keys.MuteSfx, d.MuteSfx);
            d.ReduceMotion = c.GetBool(CommonSettings.Keys.ReduceMotion, d.ReduceMotion);

            var g = ps.Game;
            d.BattleSpeed = g.GetFloat(Keys.BattleSpeed, d.BattleSpeed);
            d.DragTimer = g.GetBool(Keys.DragTimer, d.DragTimer);
            d.UntimedTurns = g.GetBool(Keys.UntimedTurns, d.UntimedTurns);
            d.ColorblindMode = g.GetBool(Keys.ColorblindMode, d.ColorblindMode);
            d.PincerCutIns = g.GetBool(Keys.PincerCutIns, d.PincerCutIns);
            d.ConfirmActions = g.GetBool(Keys.ConfirmActions, d.ConfirmActions);
            d.BoardGrid = g.GetBool(Keys.BoardGrid, d.BoardGrid);
            d.MenuTheme = g.GetString(Keys.MenuTheme, d.MenuTheme);
            d.FontName = g.GetString(Keys.FontName, d.FontName);
            d.Hyphenate = g.GetBool(Keys.Hyphenate, d.Hyphenate);
            d.TextScale = ClampTextScale(g.GetInt(Keys.TextScale, d.TextScale));
            d.CustomThemes = ReadCustomThemes(g.GetArray(Keys.CustomThemes));
            d.ThemeTones = ReadThemeTones(g.GetObject(Keys.ThemeTones));
            d.TurnMode = TurnModeSetting.Parse(g.GetString(Keys.TurnMode, null)); // GG-T773: missing/unknown = TurnModes.Default (Mode A, GG-T2445)
            d.QualityLevel = Math.Max(-1, g.GetInt(Keys.QualityLevel, d.QualityLevel));
            d.FrameRateCap = ClampFrameRateCap(g.GetInt(Keys.FrameRateCap, d.FrameRateCap));
            d.VSync = g.GetBool(Keys.VSync, d.VSync);
            d.ScreenShake = Clamp01(g.GetFloat(Keys.ScreenShake, d.ScreenShake));
            d.VfxAmount = Clamp01(g.GetFloat(Keys.VfxAmount, d.VfxAmount));
            d.MasterVolume = Clamp01(g.GetFloat(Keys.MasterVolume, d.MasterVolume));
            d.MuteWhenUnfocused = g.GetBool(Keys.MuteWhenUnfocused, d.MuteWhenUnfocused);
            d.FullScreen = ClampFullScreen(g.GetInt(Keys.FullScreen, d.FullScreen));
            d.ResolutionWidth = ClampResolution(g.GetInt(Keys.ResolutionWidth, d.ResolutionWidth));
            d.ResolutionHeight = ClampResolution(g.GetInt(Keys.ResolutionHeight, d.ResolutionHeight));
            d.ThumbMargin = ClampThumbMargin(g.GetInt(Keys.ThumbMargin, d.ThumbMargin));
            d.UiScale = ClampUiScale(g.GetInt(Keys.UiScale, d.UiScale));
            d.FirstRunDone = g.GetBool(Keys.FirstRunDone, hasSaves);
            d.DrillsFinished = g.GetBool(Keys.DrillsFinished, d.DrillsFinished);
            d.ShareCrashReports = g.GetBool(Keys.ShareCrashReports, d.ShareCrashReports);
            var worn = g.GetObject(Keys.Cosmetics);
            if (worn != null)
                foreach (var kv in worn)
                    if (!string.IsNullOrEmpty(kv.Key) && worn.GetString(kv.Key, null) is string id && id.Length > 0)
                        d.Cosmetics[kv.Key] = id;
            // GG-T309: {"level": 1..10}; a missing block is a new profile, at the default 10.
            var diff = g.GetObject(Keys.Difficulty);
            if (diff != null) d.Difficulty.Level = DifficultyTable.Clamp(diff.GetInt(DifficultyLevelKey, DifficultyTable.Default));
            return d;
        }

        /// <summary>Writes <paramref name="s"/> into a profile's settings (in memory; the caller saves the file).
        /// Unknown fields already in the file are kept.</summary>
        public static void Write(ProfileSettings ps, SettingsSave s)
        {
            if (ps == null || s == null) return;
            var c = ps.Common;
            c.MusicVolume = s.MusicVolume;
            c.SfxVolume = s.SfxVolume;
            c.MuteMusic = s.MuteMusic;
            c.MuteSfx = s.MuteSfx;
            c.ReduceMotion = s.ReduceMotion;

            var g = ps.Game;
            g.Set(Keys.BattleSpeed, s.BattleSpeed);
            g.Set(Keys.DragTimer, s.DragTimer);
            g.Set(Keys.UntimedTurns, s.UntimedTurns);
            g.Set(Keys.ColorblindMode, s.ColorblindMode);
            g.Set(Keys.PincerCutIns, s.PincerCutIns);
            g.Set(Keys.ConfirmActions, s.ConfirmActions);
            g.Set(Keys.BoardGrid, s.BoardGrid);
            g.Set(Keys.MenuTheme, s.MenuTheme ?? SettingsSave.DefaultMenuTheme);
            g.Set(Keys.FontName, s.FontName ?? SettingsSave.DefaultFontName);
            g.Set(Keys.Hyphenate, s.Hyphenate);
            g.Set(Keys.TextScale, ClampTextScale(s.TextScale));
            g.Set(Keys.TurnMode, TurnModeSetting.Parse(s.TurnMode.ToString()).ToString());
            g.Set(Keys.QualityLevel, Math.Max(-1, s.QualityLevel));
            g.Set(Keys.FrameRateCap, ClampFrameRateCap(s.FrameRateCap));
            g.Set(Keys.VSync, s.VSync);
            g.Set(Keys.ScreenShake, Clamp01(s.ScreenShake));
            g.Set(Keys.VfxAmount, Clamp01(s.VfxAmount));
            g.Set(Keys.MasterVolume, Clamp01(s.MasterVolume));
            g.Set(Keys.MuteWhenUnfocused, s.MuteWhenUnfocused);
            g.Set(Keys.FullScreen, ClampFullScreen(s.FullScreen));
            g.Set(Keys.ResolutionWidth, ClampResolution(s.ResolutionWidth));
            g.Set(Keys.ResolutionHeight, ClampResolution(s.ResolutionHeight));
            g.Set(Keys.ThumbMargin, ClampThumbMargin(s.ThumbMargin));
            g.Set(Keys.UiScale, ClampUiScale(s.UiScale));
            g.Set(Keys.FirstRunDone, s.FirstRunDone);
            g.Set(Keys.DrillsFinished, s.DrillsFinished);
            g.Set(Keys.ShareCrashReports, s.ShareCrashReports);
            var worn = new JsonObject();
            foreach (var kv in s.Cosmetics ?? new Dictionary<string, string>())
                if (!string.IsNullOrEmpty(kv.Key) && !string.IsNullOrEmpty(kv.Value)) worn.Set(kv.Key, kv.Value);
            g.Set(Keys.Cosmetics, worn);
            var themes = new JsonArray();
            foreach (var t in s.CustomThemes ?? new List<WindowThemeDef>())
                if (t != null) themes.Add(JsonObject.Parse(t.ToJson()));
            g.Set(Keys.CustomThemes, themes);
            var tones = new JsonObject();
            foreach (var kv in s.ThemeTones ?? new Dictionary<string, WindowToneDef>())
            {
                if (string.IsNullOrEmpty(kv.Key) || kv.Value == null || kv.Value.Tone.IsNeutral) continue;
                var t = kv.Value.Tone;
                tones.Set(kv.Key, new JsonObject().Set(ToneBrightness, t.Brightness).Set(ToneContrast, t.Contrast).Set(ToneGamma, t.Gamma));
            }
            g.Set(Keys.ThemeTones, tones);
            var x = s.Difficulty ?? new DifficultySettings();
            var diff = g.GetOrAddObject(Keys.Difficulty);
            diff.Set(DifficultyLevelKey, DifficultyTable.Clamp(x.Level));
        }

        /// <summary>The custom window themes in a settings.json (GG-T407). One that no longer validates (a hand edit, a
        /// renamed field) is dropped rather than failing the whole file, and so is a second one with the same name.</summary>
        private static List<WindowThemeDef> ReadCustomThemes(JsonArray arr)
        {
            var list = new List<WindowThemeDef>();
            if (arr == null) return list;
            foreach (var o in arr)
            {
                if (!(o is JsonObject jo)) continue;
                WindowThemeDef t;
                try { t = WindowThemeDef.FromJson(jo.ToJson()); }
                catch (Exception) { continue; }
                if (WindowThemeCatalog.Validate(t).Count > 0 || list.Any(x => string.Equals(x.Name, t.Name, StringComparison.OrdinalIgnoreCase))) continue;
                list.Add(t);
                if (list.Count >= WindowThemeCatalog.MaxCustom) break;
            }
            return list;
        }

        private const string ToneBrightness = "brightness", ToneContrast = "contrast", ToneGamma = "gamma";

        /// <summary>The preset tone map in a settings.json (GG-T563); a missing value reads 0.5, a missing map is empty.</summary>
        private static Dictionary<string, WindowToneDef> ReadThemeTones(JsonObject o)
        {
            var map = new Dictionary<string, WindowToneDef>(StringComparer.OrdinalIgnoreCase);
            if (o == null) return map;
            foreach (var kv in o)
            {
                if (string.IsNullOrEmpty(kv.Key) || !(kv.Value is JsonObject t)) continue;
                var tone = new WindowTone(t.GetFloat(ToneBrightness, WindowTone.Neutral), t.GetFloat(ToneContrast, WindowTone.Neutral), t.GetFloat(ToneGamma, WindowTone.Neutral));
                if (!tone.IsNeutral) map[kv.Key] = WindowToneDef.From(tone);
            }
            return map;
        }

        /// <summary>The dial's key inside the <c>difficulty</c> object (GG-T309).</summary>
        public const string DifficultyLevelKey = "level";

        private static float Clamp01(float v) => float.IsNaN(v) ? 0f : Math.Max(0f, Math.Min(1f, v));
    }

    /// <summary>The three save-slot files in one folder (a profile's <c>Saves/</c>): names and the JSON shape. Engine-free,
    /// so the dotnet tests and the app's <c>SaveStore</c> read and write the same files the same way.</summary>
    public static class SaveFiles
    {
        public const int Slots = 3;

        /// <summary>Saves tolerate unknown/stale properties (unlike strict content loading) so a renamed or removed field
        /// never stops <see cref="SaveSync.Sync"/> from running — including the old per-slot "Settings" block.</summary>
        public static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            Converters = { new StringEnumConverter() },
            MissingMemberHandling = MissingMemberHandling.Ignore,
            NullValueHandling = NullValueHandling.Ignore,
            ObjectCreationHandling = ObjectCreationHandling.Replace,
        };

        public static string FileName(int slot) => $"slot{slot + 1}.json";

        public static string PathFor(string folder, int slot) => Path.Combine(folder, FileName(slot));

        public static string Serialize(SaveData s) => JsonConvert.SerializeObject(s, Formatting.Indented, Settings);

        public static SaveData Deserialize(string json) => JsonConvert.DeserializeObject<SaveData>(json, Settings);

        /// <summary>The slot most recently written in <paramref name="folder"/>, or -1 when it has none.</summary>
        public static int MostRecent(string folder)
        {
            int best = -1;
            DateTime bestTime = DateTime.MinValue;
            for (int i = 0; i < Slots; i++)
            {
                var p = PathFor(folder, i);
                if (!File.Exists(p)) continue;
                var t = File.GetLastWriteTimeUtc(p);
                if (t > bestTime) { bestTime = t; best = i; }
            }
            return best;
        }
    }

    /// <summary>
    /// The profile being played and its settings — what the app's Title picker and Settings screen work through.
    /// Switching profiles reloads settings from the new profile's settings.json; create / rename / delete go through
    /// the shared <see cref="ProfileStore"/> (deleting moves the folder to <c>.trash</c>, never erases it).
    /// </summary>
    public sealed class ProfileSession
    {
        public ProfileStore Store { get; }
        public Profile Profile { get; private set; }
        /// <summary>The active profile's settings (in memory; <see cref="SaveSettings"/> writes them).</summary>
        public SettingsSave Settings { get; private set; }

        /// <summary>Opens <paramref name="requested"/> (made if it doesn't exist yet), or the store's current profile.</summary>
        public ProfileSession(ProfileStore store, string requested = null)
        {
            Store = store ?? throw new ArgumentNullException(nameof(store));
            if (!string.IsNullOrWhiteSpace(requested))
            {
                requested = requested.Trim();
                if (!ProfileStore.IsValidName(requested)) throw new ArgumentException("Not a valid profile name: \"" + requested + "\".", nameof(requested));
                if (!store.Exists(requested)) store.Create(requested);
                Use(store.Select(requested));
            }
            else Use(store.Current);
        }

        public string Name => Profile.Name;

        /// <summary>This profile's save-slot folder (made if missing).</summary>
        public string SavesFolder => Profile.EnsureSavesFolder();

        /// <summary>GG-T1345: the active profile has neither finished its first run nor any save slot, so a launch opens
        /// Create Profile after the splash.</summary>
        public bool FirstRunDue => !Settings.FirstRunDone && !HasSlots(SavesFolder);

        /// <summary>GG-T1345: the empty <see cref="ProfileStore.DefaultName"/> profile the store makes on its own, which
        /// the first run's Create Profile renames instead of leaving it behind.</summary>
        public bool IsUnclaimedDefault => FirstRunDue && string.Equals(Name, ProfileStore.DefaultName, StringComparison.OrdinalIgnoreCase);

        public IReadOnlyList<string> List() => Store.List();

        /// <summary>Makes <paramref name="name"/> the active profile and loads its settings.</summary>
        public void Switch(string name) => Use(Store.Select(name));

        /// <summary>Makes a new profile (it doesn't become active).</summary>
        public Profile Create(string name) => Store.Create(name?.Trim());

        public void Rename(string name, string newName) => Store.Rename(name, newName?.Trim());

        /// <summary>Moves a profile to the trash. Deleting the active one switches to whichever the store picks next
        /// (another profile, or a fresh Default when it was the last).</summary>
        public void Delete(string name)
        {
            bool active = string.Equals(name, Profile.Name, StringComparison.OrdinalIgnoreCase);
            Store.Delete(name);
            if (active) Use(Store.Current);
        }

        /// <summary>Writes <see cref="Settings"/> to the active profile's settings.json. False when the disk refuses.</summary>
        public bool SaveSettings()
        {
            GameSettings.Write(Profile.Settings, Settings);
            return Profile.TrySaveSettings();
        }

        private static bool HasSlots(string folder)
        {
            for (int i = 0; i < SaveFiles.Slots; i++)
            {
                string f = SaveFiles.PathFor(folder, i);
                if (File.Exists(f) || File.Exists(f + ".bak")) return true;
            }
            return false;
        }

        private void Use(Profile p)
        {
            Profile = p;
            Settings = GameSettings.Read(p.ReloadSettings(), HasSlots(p.EnsureSavesFolder()));
        }
    }
}
