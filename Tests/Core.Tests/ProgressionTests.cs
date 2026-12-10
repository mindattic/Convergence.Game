using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T2607 (§34.2, §34.4): entry progression: unlock order, Relock keeping what was ever cleared, the v34 migration.</summary>
    public class ProgressionTests
    {
        private static ThemeDef First(ContentDb c) => c.Campaign.Themes.First(t => t.Entries.Count(e => e.Kind == EntryKind.Stage) >= 3);

        private static int StageEntry(ThemeDef r, int n) =>
            r.Entries.Select((e, i) => (e, i)).Where(x => x.e.Kind == EntryKind.Stage).ElementAt(n).i;

        private static void Win(ContentDb c, SaveData s, ThemeDef r, int entry)
        {
            s.ClearedStages.Add(r.Entries[entry].Id);
            Progression.ClearStage(c, s, r.Entries[entry].Id);
        }

        [Test]
        public void Entries_open_in_order_down_the_list()
        {
            var c = Real;
            var s = Progression.NewGame(c, "Order");
            var r = First(c);
            int s0 = StageEntry(r, 0), s1 = StageEntry(r, 1), s2 = StageEntry(r, 2);
            Assert.That(Progression.IsEntryOpen(c, s, r, 0), Is.True, "the first entry is open");
            Assert.That(Progression.IsStageEntryOpen(c, s, r, s0), Is.True);
            Assert.That(Progression.IsStageEntryOpen(c, s, r, s1), Is.False);
            Win(c, s, r, s0);
            Assert.That(Progression.IsEntryOpen(c, s, r, s0 + 1), Is.True, "clearing a stage opens the entry below");
            Assert.That(Progression.IsStageEntryOpen(c, s, r, s1), Is.True);
            Assert.That(Progression.IsStageEntryOpen(c, s, r, s2), Is.False);
        }

        [Test]
        public void A_seen_beat_opens_the_entry_below()
        {
            var c = Real;
            var s = Progression.NewGame(c, "Beat");
            var r = c.Campaign.Themes.First(t => t.Entries.Skip(1).Any(Progression.IsBeat));
            int beat = r.Entries.FindIndex(1, Progression.IsBeat);
            for (int i = 0; i < beat; i++)
                if (r.Entries[i].Kind == EntryKind.Stage) Win(c, s, r, i); else Progression.MarkSeen(c, s, r.Id, i);
            Assert.That(Progression.IsEntryOpen(c, s, r, beat), Is.True);
            Progression.MarkSeen(c, s, r.Id, beat);
            Assert.That(s.SeenEntries, Does.Contain(Progression.EntryKey(r.Entries[beat])));
            if (beat + 1 < r.Entries.Count) Assert.That(Progression.IsEntryOpen(c, s, r, beat + 1), Is.True);
        }

        [Test]
        public void The_entry_after_a_beat_stays_locked_until_the_beat_is_seen()
        {
            // GG-T2609: a beat row played to its end (RegionScreen's MarkSeen) is what unlocks the entry below it.
            var c = Real;
            var s = Progression.NewGame(c, "Unlock");
            var r = c.Campaign.Themes.First(t => t.Entries.Count > 1 && t.Entries.Take(t.Entries.Count - 1).Any(Progression.IsBeat));
            int beat = 0;
            for (; beat < r.Entries.Count - 1; beat++)
            {
                var e = r.Entries[beat];
                if (Progression.IsBeat(e) && !Progression.IsSeen(s, e)) break;
                if (e.Kind == EntryKind.Stage) Win(c, s, r, beat);
            }
            Assume.That(beat, Is.LessThan(r.Entries.Count - 1), "an unseen beat with an entry below it");
            Assert.That(Progression.IsEntryOpen(c, s, r, beat), Is.True, "the beat's row is open");
            Assert.That(Progression.IsEntryOpen(c, s, r, beat + 1), Is.False, "the entry below an unseen beat is locked");
            Progression.MarkSeen(c, s, r.Id, beat);
            Assert.That(Progression.IsSeen(s, r.Entries[beat]), Is.True);
            Assert.That(Progression.IsEntryOpen(c, s, r, beat + 1), Is.True, "seeing the beat unlocks the next entry");
        }

        [Test]
        public void The_next_region_opens_when_the_last_entry_is_cleared()
        {
            var c = Real;
            var s = Progression.NewGame(c, "Regions");
            var themes = c.Campaign.Themes.Where(t => t.Entries.Count > 0).ToList();
            var (a, b) = (themes[0], themes[1]);
            Assert.That(Progression.IsRegionOpen(c, s, b), Is.False);
            foreach (var st in a.Stages) s.ClearedStages.Add(st);
            Assert.That(Progression.IsRegionOpen(c, s, b), Is.True);
            Assert.That(Progression.IsEntryOpen(c, s, b, 0), Is.True);
        }

        [Test]
        public void Relock_locks_past_the_next_entry_and_keeps_what_was_ever_cleared()
        {
            var c = Real;
            var s = Progression.NewGame(c, "Relock");
            var r = First(c);
            int s0 = StageEntry(r, 0), s1 = StageEntry(r, 1), s2 = StageEntry(r, 2);
            for (int i = 0; i <= s2; i++)
                if (r.Entries[i].Kind == EntryKind.Stage) Win(c, s, r, i); else Progression.MarkSeen(c, s, r.Id, i);
            Progression.Relock(c, s, r.Id, s0);
            Assert.That(Progression.IsEntryOpen(c, s, r, s0 + 1), Is.True, "the very next entry stays open");
            Assert.That(Progression.IsStageEntryOpen(c, s, r, s2), Is.False, "entries past it lock again");
            Assert.That(s.ClearedStages, Does.Contain(r.Entries[s2].Id), "ever-cleared is kept");
            Win(c, s, r, s1);
            Assert.That(Progression.IsStageEntryOpen(c, s, r, s2), Is.True, "clearing again moves the frontier on");
            Progression.Relock(c, s, r.Id, s2);
            Assert.That(Progression.IsStageEntryOpen(c, s, r, s2), Is.True, "Relock never moves the frontier forward");
        }

        [Test]
        public void Relock_never_closes_a_later_region()
        {
            var c = Real;
            var s = Progression.NewGame(c, "Cross");
            var themes = c.Campaign.Themes.Where(t => t.Entries.Count > 0).ToList();
            foreach (var st in themes[0].Stages) { s.ClearedStages.Add(st); Progression.ClearStage(c, s, st); }
            Progression.Relock(c, s, themes[0].Id, 0);
            Assert.That(Progression.IsRegionOpen(c, s, themes[1]), Is.True);
        }

        [Test]
        public void Migration_from_v33_keeps_the_save_in_place()
        {
            var c = Real;
            var s = Progression.NewGame(c, "Old");
            var all = c.CampaignStages();
            s.HighestClearedStage = 4;
            for (int i = 0; i <= 4; i++) s.ClearedStages.Add(all[i].Id);
            s.Version = 33;
            SaveMigrations.Migrate(s, c);
            Assert.That(s.Version, Is.EqualTo(SaveData.CurrentVersion));
            bool slice = Features.Slice;
            Features.Slice = false; // the slice closes everything past its last stage; this checks the entry rule alone
            try
            {
                for (int i = 0; i <= 5; i++) Assert.That(Progression.IsStageUnlocked(c, s, i), Is.True, all[i].Id);
                Assert.That(Progression.IsStageUnlocked(c, s, 6), Is.False);
                SaveMigrations.PlaceOnEntries(s, c);
                Assert.That(Progression.IsStageUnlocked(c, s, 6), Is.False, "idempotent");
            }
            finally { Features.Slice = slice; }
            var region = c.ThemeOf(all[4].Id);
            Assert.That(s.RegionReach.ContainsKey(region.Id), Is.True);
            int at = region.Entries.FindIndex(e => e.Id == all[4].Id);
            Assert.That(region.Entries.Take(at).Where(Progression.IsBeat).All(e => Progression.IsSeen(s, e)), Is.True, "beats above are seen");
        }
    }
}
