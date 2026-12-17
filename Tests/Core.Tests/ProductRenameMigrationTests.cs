using System;
using System.IO;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T2248: the one-time copy of the old product's Windows data folder when productName changes. Every test
    /// runs under its own temp LocalLow-style folder, never the real persistentDataPath.</summary>
    public class ProductRenameMigrationTests
    {
        private string company, oldPath, newPath;

        [SetUp]
        public void SetUp()
        {
            company = Path.Combine(Path.GetTempPath(), "ProductRenameTests_" + Guid.NewGuid().ToString("N"));
            oldPath = Path.Combine(company, ProductRenameMigration.OldProductName);
            newPath = Path.Combine(company, "Convergence");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(company)) Directory.Delete(company, true);
        }

        private static void Write(string root, string rel, string text)
        {
            var p = Path.Combine(root, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.WriteAllText(p, text);
        }

        private void WriteOldData()
        {
            Write(oldPath, "Profiles/Default/Saves/slot1.json", "{\"Name\":\"Ann\"}");
            Write(oldPath, "Profiles/Default/settings.json", "{}");
            Write(oldPath, "Telemetry/session.jsonl", "a");
            Write(oldPath, "Diagnostics/errors.jsonl", "b");
            Write(oldPath, "feedback/1/note.json", "c");
        }

        [Test]
        public void Old_data_path_is_the_GridGame_sibling_and_none_for_GridGame_itself()
        {
            Assert.That(ProductRenameMigration.OldDataPath(newPath), Is.EqualTo(oldPath));
            Assert.That(ProductRenameMigration.OldDataPath(oldPath), Is.Null);
        }

        [Test]
        public void Copies_every_folder_keeps_the_old_one_and_runs_once()
        {
            WriteOldData();
            Write(newPath, "Diagnostics/errors.jsonl", "new"); // the crash reporter started before profiles opened

            var r = ProductRenameMigration.Run(newPath);

            Assert.That(r.Ran, Is.True);
            Assert.That(File.ReadAllText(Path.Combine(newPath, "Profiles/Default/Saves/slot1.json")), Is.EqualTo("{\"Name\":\"Ann\"}"));
            Assert.That(File.Exists(Path.Combine(newPath, "Telemetry/session.jsonl")));
            Assert.That(File.Exists(Path.Combine(newPath, "feedback/1/note.json")));
            Assert.That(File.ReadAllText(Path.Combine(newPath, "Diagnostics/errors.jsonl")), Is.EqualTo("new"));
            Assert.That(r.Skipped, Is.EqualTo(new[] { "Diagnostics/errors.jsonl" }));
            Assert.That(File.Exists(Path.Combine(oldPath, "Profiles/Default/Saves/slot1.json")), "the old folder is never touched");
            Assert.That(File.Exists(Path.Combine(newPath, ProductRenameMigration.MarkerFile)));

            var again = ProductRenameMigration.Run(newPath);
            Assert.That(again.Ran, Is.False);
            Assert.That(again.Reason, Is.EqualTo("already migrated"));
        }

        [Test]
        public void Skips_when_the_new_folder_already_has_profiles_or_there_is_nothing_old()
        {
            Assert.That(ProductRenameMigration.Run(newPath).Reason, Is.EqualTo("no old folder"));
            WriteOldData();
            Write(newPath, "Profiles/Default/settings.json", "{\"mine\":1}");

            var r = ProductRenameMigration.Run(newPath);

            Assert.That(r.Ran, Is.False);
            Assert.That(File.ReadAllText(Path.Combine(newPath, "Profiles/Default/settings.json")), Is.EqualTo("{\"mine\":1}"));
            Assert.That(File.Exists(Path.Combine(newPath, "Telemetry/session.jsonl")), Is.False);
        }

        [Test]
        public void A_crashed_staging_copy_is_redone()
        {
            WriteOldData();
            Write(newPath, "Profiles.migrating/Default/Saves/slot1.json", "{\"Na");

            Assert.That(ProductRenameMigration.Run(newPath).Ran, Is.True);
            Assert.That(File.ReadAllText(Path.Combine(newPath, "Profiles/Default/Saves/slot1.json")), Is.EqualTo("{\"Name\":\"Ann\"}"));
            Assert.That(Directory.Exists(Path.Combine(newPath, "Profiles.migrating")), Is.False);
        }

        [Test]
        public void Pref_names_match_Unitys_registry_values()
        {
            // Value names read from a real HKCU\Software\MindAttic\GridGame key.
            Assert.That(ProductRenameMigration.PrefValueName("UnitySelectMonitor"), Is.EqualTo("UnitySelectMonitor_h17969598"));
            Assert.That(ProductRenameMigration.PrefValueName("Screenmanager Stereo 3D"), Is.EqualTo("Screenmanager Stereo 3D_h1665754519"));
            Assert.That(ProductRenameMigration.ParseRegDword(
                "\r\nHKEY_CURRENT_USER\\Software\\MindAttic\\GridGame\r\n    dev.options_h123    REG_DWORD    0x1\r\n"), Is.EqualTo(1));
            Assert.That(ProductRenameMigration.ParseRegDword("ERROR: The system was unable to find the specified registry key or value."), Is.Null);
        }
    }
}
