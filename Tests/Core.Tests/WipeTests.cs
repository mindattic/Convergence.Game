using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T2676 (§34.4.3): a party wipe (every hero down, not a voluntary retreat) puts the party back at the
    /// region's last checkpoint fully healed with the same re-lock a rest makes, keeping everything it holds; the lost stage
    /// pays no first-clear reward. A voluntary retreat keeps the 25% floor and its place in the list.</summary>
    public class WipeTests
    {
        static SaveData Veterans(ContentDb c, string name)
        {
            var s = Progression.NewGame(c, name);
            s.Caravan.Remove(CaravanUpgrades.MedicWagon); // no wagon patch muddying the carried HP
            foreach (var id in s.Party) { var h = s.Hero(id); h.TotalXp = Formulas.TotalXpForLevel(30); h.Hp = 0; }
            s.CampKitCount = 2;
            return s;
        }

        /// <summary>Passes entries <paramref name="from"/>..<paramref name="through"/>: stages cleared, beats seen.</summary>
        static void Pass(ContentDb c, SaveData s, ThemeDef r, int from, int through)
        {
            for (int i = from; i <= through; i++)
                if (r.Entries[i].Kind == EntryKind.Stage) { s.ClearedStages.Add(r.Entries[i].Id); Progression.ClearStage(c, s, r.Entries[i].Id); }
                else Progression.MarkSeen(c, s, r.Id, i);
        }

        static List<int> StageEntries(ThemeDef r) =>
            Enumerable.Range(0, r.Entries.Count).Where(i => r.Entries[i].Kind == EntryKind.Stage).ToList();

        static BattleState Fight(ContentDb c, SaveData s, string stageId, BattlePhase phase, int heroHp)
        {
            TravelRules.SetOut(s);
            var st = BattleEngine.Create(c, BattleFactory.Build(c, s, stageId, 7), new List<BattleEvent>());
            st.Phase = phase;
            foreach (var u in st.Units.Where(u => u.IsHero && !u.IsVisitor)) u.Hp = heroHp;
            return st;
        }

        [Test]
        public void A_wipe_two_stages_past_a_camp_falls_back_to_it_healed_with_only_the_next_entry_open()
        {
            var c = Real;
            var s = Veterans(c, "Wipe1");
            var r = c.Campaign.Themes[0];
            var stages = StageEntries(r);
            Assert.That(stages.Count, Is.GreaterThanOrEqualTo(3), "the test needs three stages in the first region");

            // Camp just before the first stage, then clear two stages past it.
            int campAfter = stages[0] - 1;
            Pass(c, s, r, 0, campAfter);
            var made = Checkpoints.MakeCamp(c, s, r.Id, campAfter);
            Assert.That(made.Ok, Is.True, made.Message);
            Pass(c, s, r, campAfter + 1, stages[2] - 1);
            Assert.That(Progression.IsStageEntryOpen(c, s, r, stages[2]), Is.True, "the third stage is reached");

            foreach (var id in s.Party) s.Hero(id).Hp = 5; // wounded on the way
            int gold = s.Gold, kits = CampKits.Count(s);
            var inventory = new Dictionary<string, int>(s.Inventory);
            var party = s.Party.ToList();
            var lost = r.Entries[stages[2]].Id;

            var rep = BattleFactory.Commit(c, s, Fight(c, s, lost, BattlePhase.Defeat, 0));

            Assert.That(rep.Victory, Is.False);
            Assert.That(rep.FirstClear, Is.False, "the lost stage pays no first-clear reward");
            Assert.That(rep.CampKitsEarned, Is.EqualTo(0));
            Assert.That(s.ClearedStages, Does.Not.Contain(lost));
            Assert.That(TravelRules.OnTheRoad(s), Is.False, "back at camp");
            foreach (var id in s.Party) Assert.That(s.Hero(id).Hp, Is.EqualTo(0), id + " is fully healed");

            // At the camp with the same re-lock a rest makes: only the next entry (the first stage) is open.
            Assert.That(s.RegionCheckpoint[r.Id], Is.EqualTo(Progression.EntryKey(Checkpoints.CampEntry(Progression.EntryKey(r.Entries[campAfter])))));
            Assert.That(Progression.IsStageEntryOpen(c, s, r, stages[0]), Is.True, "the entry after the camp is open");
            Assert.That(Progression.IsStageEntryOpen(c, s, r, stages[1]), Is.False);
            Assert.That(Progression.IsStageEntryOpen(c, s, r, stages[2]), Is.False);

            // Everything the party holds is kept.
            Assert.That(s.Gold, Is.EqualTo(gold));
            Assert.That(CampKits.Count(s), Is.EqualTo(kits), "no kit spent");
            Assert.That(s.Party, Is.EqualTo(party));
            foreach (var kv in inventory) Assert.That(s.Count(kv.Key), Is.GreaterThanOrEqualTo(kv.Value), kv.Key + " kept");
            Assert.That(s.ClearedStages, Does.Contain(r.Entries[stages[0]].Id).And.Contain(r.Entries[stages[1]].Id), "ever-cleared is kept");
        }

        [Test]
        public void A_retreat_keeps_the_floor_and_its_place_in_the_list()
        {
            var c = Real;
            var s = Veterans(c, "Wipe2");
            var r = c.Campaign.Themes[0];
            var stages = StageEntries(r);
            Pass(c, s, r, 0, stages[2] - 1);
            string reachBefore = s.RegionReach.TryGetValue(r.Id, out var k) ? k : null;
            var fought = r.Entries[stages[2]].Id;

            var rep = BattleFactory.Commit(c, s, Fight(c, s, fought, BattlePhase.Retreated, 1));

            Assert.That(rep.Retreated, Is.True);
            Assert.That(rep.FirstClear, Is.False);
            foreach (var id in s.Party)
            {
                var h = s.Hero(id);
                int max = Progression.Preview(c, h).MaxHp;
                int floor = System.Math.Max(1, (int)System.Math.Ceiling(max * CampKits.RetreatFloor));
                Assert.That(h.Hp, Is.Not.EqualTo(0), id + " is not healed to full");
                Assert.That(h.Hp, Is.GreaterThanOrEqualTo(floor), id + " keeps the 25% floor");
            }
            Assert.That(CampKits.RetreatFloor, Is.EqualTo(0.25f).Within(1e-6f));
            Assert.That(s.RegionReach.TryGetValue(r.Id, out var after) ? after : null, Is.EqualTo(reachBefore), "no re-lock");
            Assert.That(Progression.IsStageEntryOpen(c, s, r, stages[1]), Is.True);
            Assert.That(Progression.IsStageEntryOpen(c, s, r, stages[2]), Is.True, "the fought stage is still open");
        }
    }
}
