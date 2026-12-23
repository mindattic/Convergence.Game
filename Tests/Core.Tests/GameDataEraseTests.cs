using System;
using System.IO;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T3771: what Delete all game data erases outside the profiles folder, and the words that go with
    /// <see cref="Features.Monetized"/>. Every test works in its own temp folder, never the real data.</summary>
    public class GameDataEraseTests
    {
        private string root, data, temp;
        private bool wasMonetized;

        [SetUp]
        public void SetUp()
        {
            wasMonetized = Features.Monetized;
            root = Path.Combine(Path.GetTempPath(), "GameDataEraseTests_" + Guid.NewGuid().ToString("N"));
            data = Path.Combine(root, "data");
            temp = Path.Combine(root, "temp");
            Directory.CreateDirectory(data);
            Directory.CreateDirectory(temp);
        }

        [TearDown]
        public void TearDown()
        {
            Features.Monetized = wasMonetized;
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        private static string Write(string folder, string rel, string text = "x")
        {
            var p = Path.Combine(folder, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.WriteAllText(p, text);
            return p;
        }

        [Test]
        public void Every_file_the_game_writes_goes_and_anything_else_stays()
        {
            Write(data, "Diagnostics/errors.jsonl");
            Write(data, "Diagnostics/errors.jsonl.1");
            Write(data, "battle-records/20261222-120000_s1_Victory.json");
            Write(data, "Telemetry/Convergence/run/events.jsonl");
            Write(data, "feedback/1/note.json");
            Write(data, "Saves/slot1.json");
            Write(data, "Saves.migrated/slot1.json");
            Write(data, "Saves.migrated-2/slot1.json");
            Write(data, "Player-prev.log");
            Write(temp, "Crashes/Crash_1/error.log");
            Write(temp, "ThrowawayProfiles/current.txt");
            var other = Write(temp, "dx12_pso_cache_lib.bin");

            Assert.That(GameDataErase.Run(data, temp), Is.True);
            Assert.That(Directory.GetFileSystemEntries(data), Is.Empty);
            Assert.That(Directory.GetFileSystemEntries(temp), Is.EqualTo(new[] { other }));
        }

        [Test]
        public void The_open_player_log_is_erased_on_the_next_start()
        {
            var log = Write(data, GameDataErase.PlayerLog, "this run");
            using (new FileStream(log, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
                Assert.That(GameDataErase.Run(data, temp), Is.True, "an open Player.log is expected, not a failure");
            Assert.That(File.Exists(log), Is.True);

            var previous = Path.Combine(data, GameDataErase.PreviousPlayerLog);
            File.Move(log, previous); // what Unity does as it starts
            var now = Write(data, GameDataErase.PlayerLog, "next run");
            Assert.That(GameDataErase.FinishLogs(data), Is.True);
            Assert.That(File.Exists(previous), Is.False);
            Assert.That(File.Exists(now), Is.True);
            Assert.That(File.Exists(Path.Combine(data, GameDataErase.LogMarker)), Is.False);
        }

        [Test]
        public void A_start_nobody_erased_before_keeps_the_previous_log()
        {
            var previous = Write(data, GameDataErase.PreviousPlayerLog);
            Assert.That(GameDataErase.FinishLogs(data), Is.True);
            Assert.That(File.Exists(previous), Is.True);
        }

        [Test]
        public void The_product_rename_marker_is_emptied_but_kept()
        {
            var marker = Write(data, ProductRenameMigration.MarkerFile, "Copied from C:/Users/Ann");
            Assert.That(GameDataErase.Run(data, temp), Is.True);
            Assert.That(File.ReadAllText(marker), Is.Empty);
        }

        [Test]
        public void Missing_folders_are_not_a_failure()
        {
            Assert.That(GameDataErase.Run(Path.Combine(root, "nowhere"), null), Is.True);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Purchase_words_show_only_while_the_product_sells_something(bool monetized)
        {
            Features.Monetized = monetized;
            var last = TestKit.Real.Ui(GameDataErase.LastAskId, ("shards", ShardText.Plural));
            Assert.That(last.Contains("Purchased") || last.Contains("refunded"), Is.EqualTo(monetized), last);
            var rate = TestKit.Real.Ui(ShardText.RateId, ("shard", ShardText.Name), ("gold", 6), ("dollar", "100"));
            Assert.That(rate.Contains("$"), Is.EqualTo(monetized), rate);
            Assert.That(rate, Does.Not.Contain("{"));
        }

        [Test]
        public void The_cloud_is_named_only_where_there_is_one()
        {
            Assert.That(TestKit.Real.Ui(GameDataErase.AskId(true)), Does.Contain("cloud"));
            Assert.That(TestKit.Real.Ui(GameDataErase.AskId(false)), Does.Not.Contain("cloud"));
        }
    }
}
