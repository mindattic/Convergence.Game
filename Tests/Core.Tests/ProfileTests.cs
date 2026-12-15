using System;
using System.IO;
using Convergence.Core.Battle;
using Convergence.Meta;
using NUnit.Framework;
using Unity.Shared.Core;

namespace Convergence.Tests
{
    /// <summary>GG-T99 (bible §15.4): player profiles on com.mindattic.unity.shared — per-profile
    /// isolation of saves and settings, and switching profiles reloading settings. Every test runs in its own temp folder,
    /// never the real persistentDataPath.</summary>
    public class ProfileTests
    {
        private string data;
        private ProfileStore store;

        [SetUp]
        public void SetUp()
        {
            data = Path.Combine(Path.GetTempPath(), "ConvergenceProfileTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(data);
            store = ProfileStore.ForDataPath(data);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(data)) Directory.Delete(data, true);
        }

        [Test]
        public void Each_profile_has_its_own_save_slots()
        {
            var a = store.Create("Alice");
            var b = store.Create("Bob");
            File.WriteAllText(SaveFiles.PathFor(a.EnsureSavesFolder(), 0), SaveFiles.Serialize(new SaveData { Name = "Alice's run" }));

            Assert.That(SaveFiles.MostRecent(a.SavesFolder), Is.EqualTo(0));
            Assert.That(SaveFiles.MostRecent(b.EnsureSavesFolder()), Is.EqualTo(-1), "Bob doesn't see Alice's slot");
            Assert.That(a.SavesFolder, Does.EndWith(Path.Combine("Profiles", "Alice", "Saves")));
        }

        [Test]
        public void Each_profile_has_its_own_settings()
        {
            var session = new ProfileSession(store, "Alice");
            session.Settings.MusicVolume = 0.2f;
            session.Settings.MenuTheme = "Ember";
            Assert.That(session.SaveSettings(), Is.True);

            session.Create("Bob");
            session.Switch("Bob");
            Assert.That(session.Settings.MusicVolume, Is.EqualTo(new SettingsSave().MusicVolume), "Bob starts on defaults, not Alice's");
            Assert.That(session.Settings.MenuTheme, Is.EqualTo(SettingsSave.DefaultMenuTheme));
            session.Settings.BattleSpeed = 2f;
            session.SaveSettings();

            var alice = GameSettings.Read(ProfileSettings.Load(store.Get("Alice").SettingsPath));
            Assert.That(alice.MusicVolume, Is.EqualTo(0.2f).Within(1e-4));
            Assert.That(alice.BattleSpeed, Is.EqualTo(1f), "Bob's change never reaches Alice's settings.json");
        }

        [Test]
        public void Switching_profiles_reloads_settings_and_remembers_the_choice()
        {
            var session = new ProfileSession(store, "Alice");
            session.Settings.ColorblindMode = true;
            session.SaveSettings();
            session.Create("Bob");

            session.Switch("Bob");
            Assert.That(session.Name, Is.EqualTo("Bob"));
            Assert.That(session.Settings.ColorblindMode, Is.False);

            session.Switch("Alice");
            Assert.That(session.Settings.ColorblindMode, Is.True, "Alice's settings come back from her settings.json");

            // The next launch opens the last profile used.
            var relaunch = new ProfileSession(ProfileStore.ForDataPath(data));
            Assert.That(relaunch.Name, Is.EqualTo("Alice"));
            Assert.That(relaunch.Settings.ColorblindMode, Is.True);
        }

        [Test]
        public void Unsaved_setting_changes_are_dropped_on_switch()
        {
            var session = new ProfileSession(store, "Alice");
            session.Create("Bob");
            session.Settings.DragTimer = true; // never saved (e.g. a harness speed tweak)
            session.Switch("Bob");
            session.Switch("Alice");
            Assert.That(session.Settings.DragTimer, Is.False);
        }

        [Test]
        public void Rename_and_delete_keep_the_session_on_a_real_profile()
        {
            var session = new ProfileSession(store, "Alice");
            session.Rename("Alice", "Alicia");
            Assert.That(session.Name, Is.EqualTo("Alicia"));
            Assert.That(Directory.Exists(session.SavesFolder), Is.True);

            session.Delete("Alicia");
            Assert.That(session.Name, Is.EqualTo(ProfileStore.DefaultName), "deleting the last profile leaves a fresh Default");
            Assert.That(Directory.GetDirectories(store.TrashFolder), Has.Length.EqualTo(1), "deleted profiles are moved aside, not erased");
        }

        [Test]
        public void A_session_mute_never_reaches_settings_json()
        {
            var session = new ProfileSession(store, "Alice");
            session.Settings.MusicVolume = 0.8f;
            session.SaveSettings();
            try
            {
                SessionSwitches.Muted = true;
                session.Switch("Alice");
                Assert.That(session.Settings.MusicVolume, Is.EqualTo(0.8f).Within(1e-4), "Convergence reads the stored volume; the CLI mute is SessionAudio's job");
                session.SaveSettings();
            }
            finally { SessionSwitches.Muted = false; }
            var stored = ProfileSettings.Load(store.Get("Alice").SettingsPath);
            Assert.That(stored.Common.MusicVolume, Is.EqualTo(0.8f).Within(1e-4));
            Assert.That(stored.Common.MuteMusic, Is.False);
        }

        /// <summary>GG-T773: turnMode in settings.json, Mode A (GG-T2445) when missing or unknown, written by name.</summary>
        [Test]
        public void Turn_mode_is_a_profile_setting_defaulting_to_Mode_A()
        {
            var session = new ProfileSession(store, "Alice");
            Assert.That(session.Settings.TurnMode, Is.EqualTo(TurnMode.AnyHeroEveryTurn), "a new profile plays the default");
            session.Settings.TurnMode = TurnMode.AnyHeroEveryTurn;
            session.SaveSettings();
            var ps = ProfileSettings.Load(store.Get("Alice").SettingsPath);
            Assert.That(ps.Game.GetString(GameSettings.Keys.TurnMode), Is.EqualTo("AnyHeroEveryTurn"));
            Assert.That(GameSettings.Read(ps).TurnMode, Is.EqualTo(TurnMode.AnyHeroEveryTurn));

            ps.Game.Set(GameSettings.Keys.TurnMode, "NoSuchMode");
            Assert.That(GameSettings.Read(ps).TurnMode, Is.EqualTo(TurnMode.AnyHeroEveryTurn), "an unknown name reads as the default");
            ps.Game.Remove(GameSettings.Keys.TurnMode);
            Assert.That(GameSettings.Read(ps).TurnMode, Is.EqualTo(TurnMode.AnyHeroEveryTurn), "a settings.json from before GG-T773");
        }

        [Test]
        public void A_requested_profile_is_made_if_missing_and_a_bad_name_is_refused()
        {
            var session = new ProfileSession(store, "Harness");
            Assert.That(store.Exists("Harness"), Is.True);
            Assert.That(store.Current.Name, Is.EqualTo("Harness"));
            Assert.Throws<ArgumentException>(() => new ProfileSession(store, "bad/name"));
        }
    }
}
