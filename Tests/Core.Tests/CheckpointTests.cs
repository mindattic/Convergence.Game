using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T2675 (§34.4): camps and settlements are checkpoints (Meta/Checkpoints.cs).</summary>
    public class CheckpointTests
    {
        // s1..s5 (0-4), the settlement (5), s6..s8 (6-8).
        private static ContentDb Db()
        {
            var db = new ContentDb();
            var t = new ThemeDef { Id = "t1", Name = "T1" };
            for (int i = 1; i <= 5; i++) t.Entries.Add(new EntryDef { Kind = EntryKind.Stage, Id = "s" + i });
            t.Entries.Add(new EntryDef { Kind = EntryKind.Settlement, Id = "town" });
            for (int i = 6; i <= 8; i++) t.Entries.Add(new EntryDef { Kind = EntryKind.Stage, Id = "s" + i });
            db.Campaign.Themes.Add(t);
            return db;
        }

        private static SaveData Save()
        {
            var s = new SaveData { Gold = 120, Recruits = 2, CampKitCount = 2 };
            s.Roster.Add(new HeroSave { ClassId = "knight", TotalXp = 900, Hp = 7 });
            s.Roster.Add(new HeroSave { ClassId = "cleric", TotalXp = 400, Hp = 3 });
            s.Party.AddRange(new[] { "knight", "cleric" });
            s.Inventory["ore"] = 4;
            s.Quests.Active["lost_cart"] = 1;
            return s;
        }

        /// <summary>GG-T3780: a Prologue chapter fights only its own stage, so a rest that locked it could never be undone.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void A_rest_in_a_prologue_chapter_never_locks_its_stage(bool camp)
        {
            var c = TestKit.Real;
            var line = c.TryStoryline(c.Products.Prologue.Storyline);
            var ch = line.Chapters[0]; // the moors: Tithe stands two stages before the chapter's own
            var region = Progression.Region(c, ch.Region);
            int stage = region.Entries.FindIndex(e => e.Kind == EntryKind.Stage && e.Id == ch.Exit);
            int town = region.Entries.FindIndex(e => e.Kind == EntryKind.Settlement);
            Assert.That(town, Is.InRange(0, stage - 1));

            SaveData Rested(string storyline, string chapter)
            {
                var s = Progression.NewGame(c, "Rest");
                s.StorylineId = storyline;
                s.ChapterId = chapter;
                s.CampKitCount = 1;
                Pass(c, s, region, stage - 1);
                RegionRoad.State(s, region.Id).At = Progression.EntryKey(region.Entries[town]);
                Assert.That(Progression.IsStageEntryOpen(c, s, region, stage), Is.True, "open before the rest");
                var r = camp ? Checkpoints.MakeCamp(c, s, region.Id, town - 1) : Checkpoints.Rest(c, s, region.Id, region.Entries[town]);
                Assert.That(r.Ok, Is.True, r.Message);
                return s;
            }

            Assert.That(Progression.IsStageEntryOpen(c, Rested(line.Id, ch.Id), region, stage), Is.True, "in the chapter");
            Assert.That(Progression.IsStageEntryOpen(c, Rested(null, null), region, stage), Is.False, "in the campaign a rest still locks the road ahead");
        }

        private static void Pass(ContentDb c, SaveData s, ThemeDef r, int through)
        {
            for (int i = 0; i <= through; i++)
                if (r.Entries[i].Kind == EntryKind.Stage) { s.ClearedStages.Add(r.Entries[i].Id); Progression.ClearStage(c, s, r.Entries[i].Id); }
                else Progression.MarkSeen(c, s, r.Id, i);
        }

        private static void StandAt(SaveData s, ThemeDef r, int entry) =>
            RegionRoad.State(s, r.Id).At = Progression.EntryKey(r.Entries[entry]);

        // ── GG-T3768 (§34.10): a settlement is arrived at or rested at only where the party stands ──

        [Test]
        public void A_settlement_the_party_is_not_at_neither_rests_it_nor_changes_anything()
        {
            var c = Db(); var s = Save(); var r = c.Campaign.Themes[0];
            Pass(c, s, r, 7);
            StandAt(s, r, 7);
            Assert.That(Checkpoints.StandsAt(c, s, r, 5), Is.False);
            Assert.That(Checkpoints.Rest(c, s, r.Id, r.Entries[5]).Ok, Is.False, "visited, but further back on the road");
            Assert.That(s.Roster.Select(h => h.Hp), Is.EqualTo(new[] { 7, 3 }), "no heal");
            Assert.That(s.RegionCheckpoint.ContainsKey(r.Id), Is.False);
            Assert.That(Progression.IsStageEntryOpen(c, s, r, 8), Is.True, "nothing locks again");
            StandAt(s, r, 5);
            Assert.That(Checkpoints.Rest(c, s, r.Id, r.Entries[5]).Ok, Is.True, "walked back to it");
        }

        [Test]
        public void A_settlement_never_reached_is_not_arrived_at_from_down_the_road()
        {
            var c = Db(); var s = Save(); var r = c.Campaign.Themes[0];
            Pass(c, s, r, 4);
            StandAt(s, r, 4);
            Assert.That(Checkpoints.Arrive(c, s, r.Id, 5).Ok, Is.False);
            Assert.That(Progression.IsSeen(s, r.Entries[5]), Is.False, "not seen, so its first arrival is still to come");
            StandAt(s, r, 5);
            Assert.That(Checkpoints.Arrive(c, s, r.Id, 5).Ok, Is.True);
            Assert.That(Progression.IsStageEntryOpen(c, s, r, 6), Is.True, "the arrival opens the stage below");
        }

        [TestCase("")]
        [TestCase(null)]
        [TestCase("Stage:gone")]
        public void A_save_with_no_place_on_the_road_is_never_shut_out(string at)
        {
            var c = Db(); var s = Save(); var r = c.Campaign.Themes[0];
            Pass(c, s, r, 4);
            RegionRoad.State(s, r.Id).At = at;
            Assert.That(Checkpoints.Arrive(c, s, r.Id, 5).Ok, Is.True, "the settlement next on the list opens as it did");
            RegionRoad.State(s, r.Id).At = at;
            Assert.That(Checkpoints.Rest(c, s, r.Id, r.Entries[5]).Ok, Is.True, "and rests again while nothing past it is won");
            Pass(c, s, r, 6);
            RegionRoad.State(s, r.Id).At = at;
            Assert.That(Checkpoints.Rest(c, s, r.Id, r.Entries[5]).Ok, Is.False, "a stage won past it: walk back");
        }

        [Test]
        public void Camped_at_a_settlement_ends_when_the_party_walks_off_it()
        {
            var c = Db(); var s = Save(); var r = c.Campaign.Themes[0];
            Pass(c, s, r, 4);
            StandAt(s, r, 5);
            Assert.That(Checkpoints.Arrive(c, s, r.Id, 5).Ok, Is.True);
            Assert.That(Checkpoints.SettlementHere(c, s, r), Is.SameAs(r.Entries[5]));
            var road = RegionRoad.Build(c, s, r.Id);
            string next = road.Positions()[road.PositionIndex("Settlement:town") + 1];
            Assert.That(RegionRoad.Move(c, s, r.Id, next).Ok, Is.True);
            Assert.That(Checkpoints.SettlementHere(c, s, r), Is.Null, "the hub's Inn is not carried along");
            Assert.That(Checkpoints.RestIsFree(c, s, r), Is.False);
            Assert.That(RegionRoad.Move(c, s, r.Id, "Settlement:town").Ok, Is.True, "back is always open");
            Assert.That(Checkpoints.SettlementHere(c, s, r), Is.SameAs(r.Entries[5]));
        }

        [Test]
        public void Resting_at_the_settlement_after_three_more_opens_only_the_first_of_them()
        {
            var c = Db(); var s = Save(); var r = c.Campaign.Themes[0];
            Pass(c, s, r, 8);
            StandAt(s, r, 5); // GG-T3768: a settlement is rested at only where the party stands
            Assert.That(Checkpoints.Rest(c, s, r.Id, r.Entries[5]).Ok, Is.True);
            Assert.That(Progression.IsStageEntryOpen(c, s, r, 6), Is.True, "the first of the 3 opens");
            Assert.That(Progression.IsStageEntryOpen(c, s, r, 7), Is.False);
            Assert.That(Progression.IsStageEntryOpen(c, s, r, 8), Is.False);
            Assert.That(s.RegionCheckpoint[r.Id], Is.EqualTo("Settlement:town"));
            Assert.That(s.Roster.All(h => h.Hp == 0), "every hero at max HP");
        }

        [Test]
        public void Arriving_at_a_settlement_is_a_night_at_its_inn_and_leaves_the_party_well_rested()
        {
            // GG-T2771 (§34.5): Well Rested comes from a settlement's Inn.
            var c = Db(); var s = Save(); var r = c.Campaign.Themes[0];
            Pass(c, s, r, 4);
            Assert.That(CampRestService.WellRestedAbilityCurrency(s), Is.EqualTo(0));
            long before = s.ClockMinutes;
            Assert.That(Checkpoints.Arrive(c, s, r.Id, 5).Ok, Is.True);
            Assert.That(CampRestService.WellRestedAbilityCurrency(s), Is.GreaterThan(0), "the Inn's night grants Well Rested");
            Assert.That(s.ClockMinutes, Is.GreaterThan(before), "the party sleeps to morning");
            Assert.That(Checkpoints.SettlementHere(c, s, r), Is.SameAs(r.Entries[5]), "camped at the settlement");
        }

        [Test]
        public void Back_at_the_caravan_after_a_win_a_rest_is_not_free_until_a_camp_is_made()
        {
            // GG-T3721: the results' Continue takes the party off the road (TravelRules.MakeCamp); that is no camp.
            var c = Db(); var s = Save(); var r = c.Campaign.Themes[0];
            Assert.That(Checkpoints.RestIsFree(c, s, r), Is.True, "the region's start");
            Pass(c, s, r, 2);
            TravelRules.MakeCamp(s);
            Assert.That(Checkpoints.RestIsFree(c, s, r), Is.False);
            Assert.That(Checkpoints.MakeCamp(c, s, r.Id, 2).Ok, Is.True);
            Assert.That(s.CampKitCount, Is.EqualTo(1), "a kit was spent");
            Assert.That(Checkpoints.RestIsFree(c, s, r), Is.True, "resting again there is free");
        }

        // ── GG-T3746: the bot's rest (CampRoutine.RestStep) costs what the player's does ──

        /// <summary>The party back at the caravan after stage index 2, off the road, nowhere a rest is free.</summary>
        private static SaveData BackAtTheCaravan(ContentDb c, int kits)
        {
            // NeedsCamp reads max HP off the class, which the small db lacks; lend it the test kit's.
            foreach (var kv in TestKit.Mini().Classes) c.Classes[kv.Key] = kv.Value;
            var s = Save(); var r = c.Campaign.Themes[0];
            s.CampKitCount = kits;
            s.Hero("knight").Hp = s.Hero("cleric").Hp = 1; // 0 is full in the save: well under CampBelowFraction
            Pass(c, s, r, 2);
            TravelRules.MakeCamp(s); // as after a loss, or the results' Continue
            Assert.That(TravelRules.OnTheRoad(s), Is.False);
            Assert.That(Checkpoints.RestIsFree(c, s, r), Is.False);
            return s;
        }

        [Test]
        public void The_bots_rest_back_at_the_caravan_spends_a_Camp_Kit_and_resting_there_again_is_free()
        {
            var c = Db(); var s = BackAtTheCaravan(c, 2); var r = c.Campaign.Themes[0];
            Assert.That(CampRoutine.RestStep(c, s).Ok, Is.True);
            Assert.That(s.CampKitCount, Is.EqualTo(1), "one kit, as the player's Rest");
            Assert.That(s.Roster.All(h => h.Hp == 0), "every hero at max HP");
            Assert.That(Checkpoints.HasCamp(s, r.Id, "Stage:s3"), Is.True, "a camp is placed where the party stands");

            s.Hero("knight").Hp = 1;
            Assert.That(CampRoutine.RestStep(c, s).Ok, Is.True);
            Assert.That(s.CampKitCount, Is.EqualTo(1), "the camp already made is free");
            Assert.That(s.Hero("knight").Hp, Is.EqualTo(0));
        }

        [Test]
        public void The_bot_back_at_the_caravan_without_a_Camp_Kit_is_not_healed()
        {
            var c = Db(); var s = BackAtTheCaravan(c, 0);
            Assert.That(CampRoutine.RestStep(c, s).Ok, Is.False);
            Assert.That(s.Hero("knight").Hp, Is.EqualTo(1));
            Assert.That(s.Hero("cleric").Hp, Is.EqualTo(1));
            Assert.That(s.CampKitCount, Is.EqualTo(0));
        }

        [Test]
        public void The_bot_back_at_the_caravan_walks_to_a_settlement_and_never_rests_there_from_afar()
        {
            var c = Db(); var s = BackAtTheCaravan(c, 2); var r = c.Campaign.Themes[0];
            Pass(c, s, r, 4); // the settlement is the next entry
            s.Hero("knight").TrueWounds = CampRoutine.WoundsBeforeSettlement;
            CampRoutine.RestStep(c, s);
            Assert.That(s.Hero("knight").TrueWounds, Is.EqualTo(CampRoutine.WoundsBeforeSettlement), "only being there heals true wounds");
            Assert.That(s.SeenEntries, Does.Not.Contain("Settlement:town"), "it has not arrived");
        }

        [Test]
        public void Resting_at_a_camp_never_leaves_the_party_well_rested()
        {
            // GG-T2743 / GG-T2771: camp rest heals but grants no Well Rested.
            var c = Db(); var s = Save(); var r = c.Campaign.Themes[0];
            Pass(c, s, r, 2);
            Assert.That(Checkpoints.MakeCamp(c, s, r.Id, 2).Ok, Is.True);
            Assert.That(CampRestService.Rest(TestKit.Real, s, out var outcome).Ok, Is.True);
            Assert.That(outcome.WellRested, Is.False);
            Assert.That(CampRestService.WellRestedAbilityCurrency(s), Is.EqualTo(0));
            Assert.That(Checkpoints.SettlementHere(c, s, r), Is.Null, "a camp is no settlement");
        }

        [Test]
        public void A_reset_keeps_everything_but_the_unlocks_past_it()
        {
            var c = Db(); var s = Save(); var r = c.Campaign.Themes[0];
            Pass(c, s, r, 8);
            StandAt(s, r, 5);
            Checkpoints.Rest(c, s, r.Id, r.Entries[5]);
            Checkpoints.Wipe(c, s, r.Id);
            Assert.That(s.Gold, Is.EqualTo(120));
            Assert.That(s.Recruits, Is.EqualTo(2));
            Assert.That(s.Roster.Select(h => h.TotalXp), Is.EqualTo(new[] { 900, 400 }));
            Assert.That(s.Party, Is.EqualTo(new[] { "knight", "cleric" }));
            Assert.That(s.Count("ore"), Is.EqualTo(4));
            Assert.That(s.Quests.Active["lost_cart"], Is.EqualTo(1));
            Assert.That(s.ClearedStages, Does.Contain("s8"), "ever-cleared is kept");
            Assert.That(Progression.IsStageEntryOpen(c, s, r, 6), Is.True);
            Assert.That(Progression.IsStageEntryOpen(c, s, r, 7), Is.False);
        }

        [Test]
        public void A_camp_placed_just_before_the_settlement_is_listed_and_rests()
        {
            var c = Db(); var s = Save(); var r = c.Campaign.Themes[0];
            Pass(c, s, r, 4);
            Assert.That(Checkpoints.StandingOn(c, s, r), Is.EqualTo(4));
            var made = Checkpoints.MakeCamp(c, s, r.Id, 4);
            Assert.That(made.Ok, Is.True, made.Message);
            Assert.That(s.CampKitCount, Is.EqualTo(1), "placing a camp spends a kit");
            var view = Checkpoints.Entries(c, s, r);
            Assert.That(view[5].Kind, Is.EqualTo(EntryKind.Camp));
            Assert.That(view[6].Kind, Is.EqualTo(EntryKind.Settlement));
            Assert.That(Checkpoints.MakeCamp(c, s, r.Id, 4).Ok, Is.True);
            Assert.That(s.CampKitCount, Is.EqualTo(1), "resting again at a placed camp is free");
            StandAt(s, r, 5); // the camp's rest stood the party on s5
            Assert.That(Checkpoints.Arrive(c, s, r.Id, 5).Ok, Is.True);
            Assert.That(s.RegionCheckpoint[r.Id], Is.EqualTo("Settlement:town"), "the settlement is the new checkpoint");
        }

        [Test]
        public void Before_any_camp_a_wipe_costs_only_that_fight()
        {
            // GG-T2981 (owner): no fall-back to the region start, no heal, nothing relocks.
            var c = Db(); var s = Save(); var r = c.Campaign.Themes[0];
            Pass(c, s, r, 3);
            var open = Enumerable.Range(0, r.Entries.Count).Select(i => Progression.IsStageEntryOpen(c, s, r, i)).ToList();
            var hp = s.Roster.Select(h => h.Hp).ToList();
            Checkpoints.Wipe(c, s, r.Id);
            Assert.That(Enumerable.Range(0, r.Entries.Count).Select(i => Progression.IsStageEntryOpen(c, s, r, i)), Is.EqualTo(open));
            Assert.That(Progression.IsStageEntryOpen(c, s, r, 1), Is.True);
            Assert.That(s.Roster.Select(h => h.Hp), Is.EqualTo(hp));
        }
    }
}
