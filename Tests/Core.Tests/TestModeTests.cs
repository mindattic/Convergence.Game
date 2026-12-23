using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Bot;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>Test Mode (`-testmode`, GG-T93): enemy level follows the party on a test save and is unchanged
    /// otherwise; stage picking keeps the loop cycling; the headless loop runs battle → results → camp.</summary>
    public class TestModeTests
    {
        private static void SetPartyLevel(SaveData s, int level)
        {
            foreach (var id in s.Party) s.Hero(id).TotalXp = Formulas.TotalXpForLevel(level);
        }

        private static List<int> SpawnedEnemyLevels(SaveData s, string stageId)
        {
            var st = BattleEngine.Create(Real, BattleFactory.Build(Real, s, stageId, 11), new List<BattleEvent>());
            return st.Units.Where(u => !u.IsHero && u.Team == Team.Enemy).Select(u => u.Level).ToList();
        }

        [Test]
        public void Party_level_is_the_rounded_average_of_the_party()
        {
            var s = Progression.NewGame(Real, "PL");
            Assert.That(Progression.PartyLevel(s), Is.EqualTo(1));
            SetPartyLevel(s, 6);
            s.Hero(s.Party[0]).TotalXp = Formulas.TotalXpForLevel(11); // one hero at 11, two at 6 → 7.67 → 8
            Assert.That(Progression.PartyLevel(s), Is.EqualTo(8));
            s.Hero(s.Party[0]).TotalXp = Formulas.TotalXpForLevel(7); // 7, 6, 6 → 6.33 → 6
            Assert.That(Progression.PartyLevel(s), Is.EqualTo(6));
        }

        [Test]
        public void In_test_mode_enemy_level_rises_with_party_level()
        {
            var s = TestLoop.NewSave(Real);
            string stage = Real.CampaignStages()[0].Id;
            SetPartyLevel(s, 1);
            var low = SpawnedEnemyLevels(s, stage);
            int lowRec = BattleFactory.Build(Real, s, stage, 1).RecommendedLevel;
            SetPartyLevel(s, 12);
            var high = SpawnedEnemyLevels(s, stage);
            Assert.That(BattleFactory.Build(Real, s, stage, 1).RecommendedLevel, Is.EqualTo(12).And.GreaterThan(lowRec));
            Assert.That(low, Is.Not.Empty);
            Assert.That(high.Min(), Is.GreaterThanOrEqualTo(12), "spawns stay max(authored, party level)");
            Assert.That(high.Max(), Is.GreaterThan(low.Max()));
            Assert.That(TestLoop.EnemyLevels(Real, s, stage).max, Is.EqualTo(high.Max()));
        }

        [Test]
        public void Outside_test_mode_enemy_level_ignores_party_level()
        {
            var s = Progression.NewGame(Real, "Normal");
            // Every campaign stage carries its level (GG-T2645's curves), so any one shows it.
            var def = Real.CampaignStages()[0];
            string stage = def.Id;
            SetPartyLevel(s, 1);
            var low = SpawnedEnemyLevels(s, stage);
            SetPartyLevel(s, 12);
            var high = SpawnedEnemyLevels(s, stage);
            Assert.That(BattleFactory.Build(Real, s, stage, 1).RecommendedLevel, Is.EqualTo(Progression.StageRecommendedLevel(Real, s, def)));
            Assert.That(high.OrderBy(x => x), Is.EqualTo(low.OrderBy(x => x)));
        }

        [Test]
        public void New_test_save_skips_tutorial_and_crawls()
        {
            var s = TestLoop.NewSave(Real);
            Assert.That(s.TestMode && s.TutorialDone, Is.True);
            Assert.That(Real.Campaign.Chapters.All(c => s.SeenCrawls.Contains(c.SeenMark)), Is.True); // GG-T386
            Assert.That(s.Party, Is.EquivalentTo(Progression.StartingRoster));
        }

        [Test]
        public void Stage_pick_walks_the_region_lists_and_farms_a_cleared_stage_on_a_wall()
        {
            var c = Real; var s = TestLoop.NewSave(c);
            var themes = c.Campaign.Themes;
            Assert.That(TestLoop.PickStage(c, s), Is.EqualTo(themes[0].Stages[0]));
            // Clear the first region: the next region's first stage becomes the pick.
            s.HighestClearedStage = themes[0].Stages.Count - 1;
            Assert.That(TestLoop.PickStage(c, s), Is.EqualTo(themes[1].Stages[0]));
            // GG-T2619: stuck, it replays the furthest cleared stage, then further back, then retries the next stage.
            int L = TestLoop.LossesBeforeStepBack;
            Assert.That(TestLoop.PickStage(c, s, L), Is.EqualTo(themes[0].Stages[themes[0].Stages.Count - 1]));
            Assert.That(TestLoop.PickStage(c, s, 2 * L), Is.EqualTo(themes[0].Stages[themes[0].Stages.Count - 2]));
            Assert.That(TestLoop.PickStage(c, s, (TestLoop.MaxFarmStepBack + 1) * L), Is.EqualTo(themes[1].Stages[0]), "the farm cycle retries the wall");
        }

        /// <summary>GG-T100: the owner's Test Mode bar includes "learn abilities". Over a 10-cycle run the starting
        /// X-Potion slot runs dry, and the camp routine must learn an ability into it (not spend every coin on
        /// gear first) and put it on the bar.</summary>
        [Test]
        public void Ten_cycle_headless_run_learns_and_slots_an_ability()
        {
            var c = Real; var s = TestLoop.NewSave(c);
            int losses = 0, seed = 93;
            var camp = new List<string>();
            for (int n = 1; n <= 10; n++)
            {
                string stageId = TestLoop.PickStage(c, s, losses);
                TravelRules.SetOut(s);
                var cycle = TestCycle.Begin(c, s, stageId, n);
                var st = BotRunner.Play(c, BattleFactory.Build(c, s, stageId, seed++), new HeroBot(seed), 900);
                var report = BattleFactory.Commit(c, s, st);
                cycle.Battle(c, s, report);
                losses = report.Victory ? 0 : losses + 1;
                cycle.RunCamp(c, s);
                camp.AddRange(cycle.Camp);
                TestContext.Out.WriteLine(cycle.ToString());
            }
            Assert.That(TestLoop.LearnedAnAbility(camp), Is.True, "a 10-cycle Test Mode run never learned an ability");
            var learnedOnBar = s.Party.Select(s.Hero).Any(h => h.Bar.Any(e => e != null && !e.Contains(":") &&
                !c.Class(h.ClassId).DefaultLoadout.Contains(e)));
            Assert.That(learnedOnBar, Is.True, "a learned ability never made it onto a bar");
        }

        [Test]
        public void Headless_loop_runs_battle_results_and_camp_every_cycle()
        {
            var c = Real; var s = TestLoop.NewSave(c);
            int losses = 0, seed = 93;
            var lines = new List<TestCycle>();
            for (int n = 1; n <= 4; n++)
            {
                string stageId = TestLoop.PickStage(c, s, losses);
                TravelRules.SetOut(s);
                var cycle = TestCycle.Begin(c, s, stageId, n);
                Assert.That(cycle.EnemyMin, Is.GreaterThanOrEqualTo(cycle.PartyLevel));
                var st = BotRunner.Play(c, BattleFactory.Build(c, s, stageId, seed++), new HeroBot(seed), 900);
                var report = BattleFactory.Commit(c, s, st);
                cycle.Battle(c, s, report);
                losses = report.Victory ? 0 : losses + 1;
                cycle.RunCamp(c, s);
                lines.Add(cycle);
                TestContext.Out.WriteLine(cycle.ToString());
                Assert.That(cycle.ToString(), Does.StartWith($"[TestMode] cycle {n} | stage {stageId}"));
                Assert.That(cycle.ToString(), Does.Contain("| camp gold"));
            }
            Assert.That(lines.Any(l => l.Report.XpEach > 0), Is.True, "the loop earns XP");
            Assert.That(lines.Last().PartyLevelAfter, Is.GreaterThan(lines.First().PartyLevel), "the party levels over the run");
            Assert.That(lines.Last().EnemyMax, Is.GreaterThan(lines.First().EnemyMax), "enemy level climbs with it");
        }

        // ── GG-T2849: TestLoop.Walk, the bot's road walk to the next stage's major ──
        // s1 (cleared), s2 (the walk's target), s3: the chain leaving s1 holds a set piece and opens on a campable dot.
        private static string _walkRegion;

        private static string WalkRegion()
        {
            if (_walkRegion != null) return _walkRegion;
            for (int i = 0; i < 1000; i++)
            {
                var dots = RegionRoad.Dots("tw" + i, "Stage:s1");
                if (dots.Count > 1 && dots[0].CanCamp && dots.Any(d => d.Kind == RoadDotKind.SetPiece)) return _walkRegion = "tw" + i;
            }
            Assert.Fail("no region id gives a campable first dot and a set piece after s1");
            return null;
        }

        /// <summary>Mini content with one region of three stages and a road library of a single set piece (a Guardian; no
        /// encounter kinds, so only the set piece fights).</summary>
        private static ContentDb WalkDb()
        {
            var db = Mini();
            var t = new ThemeDef { Id = WalkRegion(), Name = "TW" };
            foreach (var id in new[] { "s1", "s2", "s3" })
            {
                t.Entries.Add(new EntryDef { Kind = EntryKind.Stage, Id = id });
                db.Stages[id] = new StageDef { Id = id, Theme = WalkRegion() };
            }
            db.Campaign.Themes.Add(t);
            var guardian = new StageDef();
            var w = new WaveDef();
            w.Enemies.Add(new SpawnDef { Class = "wolf", Level = 1 });
            guardian.Waves.Add(w);
            db.Battles.Add(new Convergence.Core.World.LibraryBattle
            {
                Id = "tw-guardian", Kind = Convergence.Core.World.BattleKind.Guardian, Region = WalkRegion(), Tier = 1, Stage = guardian,
            });
            return db;
        }

        /// <summary>A one-knight party standing on s1's major, s1 cleared and its road checkpoint there.</summary>
        private static SaveData WalkSave(ContentDb c)
        {
            var s = new SaveData { Gold = 50 };
            s.Roster.Add(new HeroSave { ClassId = "knight", TotalXp = 300 });
            s.Party.Add("knight");
            s.ClearedStages.Add("s1");
            Progression.ClearStage(c, s, "s1");
            var st = RegionRoad.State(s, WalkRegion());
            st.At = "Stage:s1";
            st.Checkpoint = "Stage:s1";
            return s;
        }

        [Test]
        public void Walk_gets_past_a_won_set_piece_to_the_next_major()
        {
            var c = WalkDb(); var s = WalkSave(c);
            Assert.That(TestLoop.NextStage(c, s), Is.EqualTo("s2"));
            Assert.That(TestLoop.Walks(c, s, "s2", 0), Is.True);
            var piece = RegionRoad.Build(c, s, WalkRegion()).Chains[0].Dots.First(d => d.Kind == RoadDotKind.SetPiece);
            int fought = 0;

            var walk = TestLoop.Walk(c, s, "s2", b => { fought++; Assert.That(b.SetPiece, Is.True); return new BattleReport { Victory = true }; });

            TestContext.Out.WriteLine(walk.ToString());
            Assert.That(walk.Arrived, Is.True, walk.ToString());
            Assert.That(walk.Lost, Is.False);
            Assert.That(walk.RegionId, Is.EqualTo(WalkRegion()));
            Assert.That(walk.Fights, Is.EqualTo(fought).And.GreaterThanOrEqualTo(1));
            Assert.That(walk.Steps, Is.GreaterThan(1));
            var st = RegionRoad.State(s, WalkRegion());
            Assert.That(st.Won, Does.Contain(piece.Id), "the set piece is won on the road");
            Assert.That(st.At, Is.EqualTo("Stage:s2"), "the party stands on the next major");
            Assert.That(c.Stages.Keys.Any(k => k.StartsWith(RoadBattles.StagePrefix)), Is.False, "the road fight's stage is unregistered");
        }

        [Test]
        public void Walk_camps_on_a_dot_with_a_Camp_Kit_when_a_hero_is_under_half_HP()
        {
            var c = WalkDb(); var s = WalkSave(c);
            s.CampKitCount = 1;
            s.Roster[0].Hp = 1; // 0 is full in the save: 1 HP is well under half
            Assert.That(CampRoutine.NeedsCamp(c, s), Is.True);
            var first = RegionRoad.Build(c, s, WalkRegion()).Chains[0].Dots[0];

            var walk = TestLoop.Walk(c, s, "s2", b => new BattleReport { Victory = true });

            TestContext.Out.WriteLine(walk.ToString());
            Assert.That(walk.Arrived, Is.True, walk.ToString());
            Assert.That(walk.Log.Any(l => l.StartsWith($"[Road] camp at {first.Id}")), Is.True, "it camps on the first campable dot");
            Assert.That(CampKits.Count(s), Is.EqualTo(0), "the Camp Kit is spent");
            Assert.That(s.Roster[0].Hp, Is.EqualTo(0), "fully healed");
            Assert.That(CampRoutine.NeedsCamp(c, s), Is.False);
            var st = RegionRoad.State(s, WalkRegion());
            Assert.That(st.Camp, Is.EqualTo(first.Id));
            Assert.That(walk.Log.Count(l => l.StartsWith("[Road] camp at")), Is.EqualTo(1), "one camp is enough");
        }

        [Test]
        public void Walk_does_not_camp_without_a_Camp_Kit()
        {
            var c = WalkDb(); var s = WalkSave(c);
            s.CampKitCount = 0;
            s.Roster[0].Hp = 1;

            var walk = TestLoop.Walk(c, s, "s2", b => new BattleReport { Victory = true });

            Assert.That(walk.Arrived, Is.True, walk.ToString());
            Assert.That(walk.Log.Any(l => l.StartsWith("[Road] camp at")), Is.False);
            Assert.That(s.Roster[0].Hp, Is.EqualTo(1));
        }

        [Test]
        public void Walk_never_stalls_when_a_set_piece_keeps_winning_and_the_loop_steps_back_to_farm()
        {
            var c = WalkDb(); var s = WalkSave(c);
            var piece = RegionRoad.Build(c, s, WalkRegion()).Chains[0].Dots.First(d => d.Kind == RoadDotKind.SetPiece);
            string pick = TestLoop.PickStage(c, s, 0);
            Assert.That(pick, Is.EqualTo("s2"), "still the next stage");
            Assert.That(TestLoop.Walks(c, s, pick, 0), Is.True);
            var walk = TestLoop.Walk(c, s, pick, b => new BattleReport(), maxSteps: 50);
            TestContext.Out.WriteLine(walk.ToString());
            Assert.That(walk.Arrived, Is.False, walk.ToString());
            Assert.That(walk.Lost, Is.True);
            Assert.That(walk.Wiped, Is.True, "a defeat wipes the party");
            Assert.That(walk.Fights, Is.EqualTo(1));
            Assert.That(walk.Steps, Is.LessThanOrEqualTo(50));
            // GG-T2981: a loss costs only that fight; the party steps one space back along the road (RoadBattles.Retreat to
            // RetreatTo, as the travel screen does), so the set piece is fought again by walking on.
            var positions = RegionRoad.Build(c, s, WalkRegion()).Positions();
            int at = positions.IndexOf(piece.Id);
            Assert.That(RegionRoad.State(s, WalkRegion()).At, Is.EqualTo(at > 0 ? positions[at - 1] : ""), "one space back from the set piece");

            int losses = TestLoop.LossesBeforeStepBack;
            string farm = TestLoop.PickStage(c, s, losses);
            Assert.That(farm, Is.EqualTo("s1"), "after LossesBeforeStepBack losses the loop replays a cleared stage");
            Assert.That(TestLoop.Walks(c, s, farm, losses), Is.False, "a farm pick launches from the list, no walk");

            // A bounded walk stops at its step cap instead of running on.
            var capped = TestLoop.Walk(c, s, "s2", b => new BattleReport { Victory = true }, maxSteps: 1, rightAfterWipe: true);
            Assert.That(capped.Arrived, Is.False);
            Assert.That(capped.Steps, Is.EqualTo(1));
            Assert.That(capped.Log.Last(), Does.Contain("gave up after 1 steps"));
        }

        // ── GG-T2990: a wounded walk detours to a settlement, rests and does its errands, then walks on ──
        // s1 (cleared), the settlement "tw-town" (a quest giver and an herbalist), s2 (the walk's target).
        private static ContentDb TownDb()
        {
            var db = WalkDb();
            // The walk's settlement errands report through ui:result/* lines (77a3a010); lend this small db the real ones.
            foreach (var kv in Real.UiLines) db.UiLines[kv.Key] = kv.Value;
            var t = db.Campaign.Themes.First(r => r.Id == WalkRegion());
            t.Entries.Insert(1, new EntryDef { Kind = EntryKind.Settlement, Id = "tw-town" });
            t.Entries.RemoveAt(t.Entries.Count - 1); // s1, tw-town, s2
            db.Items["tw_salve"] = new ItemDef { Id = "tw_salve", Name = "Salve", Type = ItemType.Consumable, BaseCost = 2 };
            var quest = new QuestDef { Id = "tw_errand", Name = "An errand", Theme = WalkRegion() };
            db.Quests[quest.Id] = quest;
            db.QuestOrder.Add(quest);
            db.Settlements["tw-town"] = new SettlementDef
            {
                Id = "tw-town", Name = SettlementDef.NameKey("tw-town"), Region = WalkRegion(),
                QuestGivers = { "tw_errand" },
                Vendors = { new SettlementVendorDef { Id = "herbalist", Name = SettlementDef.VendorKey("tw-town", "herbalist"), Role = "herbalist", Inventory = { "tw_salve" } } },
            };
            return db;
        }

        [Test]
        public void Walk_with_stacked_true_wounds_rests_at_the_settlement_and_does_its_errands()
        {
            var c = TownDb(); var s = WalkSave(c);
            s.Roster[0].TrueWounds = CampRoutine.WoundsBeforeSettlement;
            Assert.That(CampRoutine.NeedsSettlement(s), Is.True);
            var town = RegionRoad.Build(c, s, WalkRegion()).Majors.FirstOrDefault(m => m.Kind == RoadNodeKind.Settlement);
            Assert.That(town, Is.Not.Null, "the settlement is a major on the road");

            var walk = TestLoop.Walk(c, s, "s2", b => new BattleReport { Victory = true });

            TestContext.Out.WriteLine(walk.ToString());
            Assert.That(walk.Log.Any(l => l.Contains($"heading to {town.Key}")), Is.True, walk.ToString());
            Assert.That(walk.Log.Any(l => l.StartsWith($"[Road] settlement {town.Key}: rested")), Is.True, walk.ToString());
            Assert.That(s.Roster[0].TrueWounds, Is.EqualTo(0), "only a settlement heals true wounds");
            Assert.That(CampRoutine.NeedsSettlement(s), Is.False);
            Assert.That(Quests.Active(s, "tw_errand"), Is.True, "the quest giver's errand is taken up");
            Assert.That(walk.Log.Any(l => l.Contains("Quest: An errand")), Is.True, walk.ToString());
            Assert.That(s.Count("tw_salve"), Is.EqualTo(CampRoutine.SettlementStock), "the herbalist's consumable is stocked up");
            Assert.That(walk.Log.Any(l => l.Contains(c.Ui("result/bought-for").Split('{')[0])), Is.True, walk.ToString());
            Assert.That(walk.Log.Any(l => l.StartsWith("[Road] camp at")), Is.False, "no camp on the way to a settlement");
            Assert.That(TravelRules.OnTheRoad(s), Is.True, "the party set out again");
            Assert.That(walk.Arrived, Is.True, walk.ToString());
            Assert.That(RegionRoad.State(s, WalkRegion()).At, Is.EqualTo("Stage:s2"), "then it walks on to the stage");
        }

        // ── GG-T3758: a settlement is reached only on foot, and a wounded party is never parked ──

        [Test]
        public void The_bots_rest_on_the_road_uses_a_settlement_only_where_the_party_stands()
        {
            var c = TownDb(); var s = WalkSave(c);
            TravelRules.SetOut(s);
            s.CampKitCount = 0;
            s.Roster[0].Hp = 1;
            s.Roster[0].TrueWounds = CampRoutine.WoundsBeforeSettlement;
            Assert.That(CampRoutine.RestStep(c, s).Ok, Is.False, "the settlement is further on: walk there");
            Assert.That(s.Roster[0].Hp, Is.EqualTo(1));
            Assert.That(s.Roster[0].TrueWounds, Is.EqualTo(CampRoutine.WoundsBeforeSettlement));

            RegionRoad.State(s, WalkRegion()).At = "Settlement:tw-town";
            Assert.That(CampRoutine.RestStep(c, s).Ok, Is.True, "standing there, the rest is free");
            Assert.That(s.Roster[0].Hp, Is.EqualTo(0));
            Assert.That(s.Roster[0].TrueWounds, Is.EqualTo(0));
        }

        [Test]
        public void A_wounded_party_turns_back_to_a_settlement_once_until_it_grows_then_walks_on()
        {
            var c = TownDb(); var s = WalkSave(c);
            c.Campaign.Themes.First(r => r.Id == WalkRegion()).Entries.Add(new EntryDef { Kind = EntryKind.Stage, Id = "s3" }); // s1, tw-town, s2, s3
            s.CampKitCount = 0;
            var st = RegionRoad.State(s, WalkRegion());
            s.ClearedStages.Add("s2");
            RoadWalk FromS2Wounded(int xp)
            {
                Progression.MarkSeen(c, s, WalkRegion(), 1);
                Progression.ClearStage(c, s, "s2"); // won (again): the rest at the town locked it
                st.At = "Stage:s2";
                s.Roster[0].TotalXp = xp; // the road's own finds never count as growth here
                s.Roster[0].TrueWounds = CampRoutine.WoundsBeforeSettlement;
                return TestLoop.Walk(c, s, "s3", b => new BattleReport { Victory = true });
            }

            var first = FromS2Wounded(300);
            Assert.That(first.Log.Any(l => l.Contains("heading to Settlement:tw-town")), Is.True, first.ToString());
            Assert.That(first.Log.Any(l => l.StartsWith("[Road] settlement Settlement:tw-town: rested")), Is.True, first.ToString());

            var second = FromS2Wounded(300);
            Assert.That(second.Log.Any(l => l.Contains("heading to")), Is.False, second.ToString());
            Assert.That(second.Arrived, Is.True, "no reachable rest left: it walks on wounded");
            Assert.That(st.At, Is.EqualTo("Stage:s3"));

            var grown = FromS2Wounded(300000);
            Assert.That(grown.Log.Any(l => l.Contains("heading to Settlement:tw-town")), Is.True, "levels gained: it may turn back again");
        }

        [Test]
        public void A_wounded_party_with_no_kit_that_always_loses_still_ends_every_walk_and_reaches_for_the_stage()
        {
            var c = TownDb(); var s = WalkSave(c);
            s.CampKitCount = 0;
            for (int n = 0; n < 20; n++)
            {
                s.Roster[0].Hp = 1;
                s.Roster[0].TrueWounds = CampRoutine.WoundsBeforeSettlement;
                CampRoutine.RestStep(c, s);
                var walk = TestLoop.Walk(c, s, "s2", b => new BattleReport(), maxSteps: 50, rightAfterWipe: n > 0);
                Assert.That(walk.Arrived || walk.Lost, Is.True, "a walk ends at the stage or in a fight, never on its step cap: " + walk);
            }
        }

        [Test]
        public void A_campaign_harness_stands_on_the_stage_it_fights_so_an_earlier_camp_is_not_a_free_rest()
        {
            // GG-T3757: a harness that never walked stayed on its first camp's spot, and every rest after it read as free.
            var c = TownDb(); var s = WalkSave(c);
            WalkTo(c, s, "s2", 1, id => new BattleReport { Victory = true });
            var st = RegionRoad.State(s, WalkRegion());
            Assert.That(st.At, Is.EqualTo("Stage:s2"));
            s.ClearedStages.Add("s2");
            Progression.ClearStage(c, s, "s2");
            TravelRules.MakeCamp(s);
            Assert.That(Checkpoints.RestIsFree(c, s, c.Campaign.Themes.First(r => r.Id == WalkRegion())), Is.False, "s2 has no camp");

            // Beaten back every time, the party still reaches the stage, in a bounded number of road fights.
            var c2 = TownDb(); var s2 = WalkSave(c2);
            int fights = 0;
            var walk = WalkTo(c2, s2, "s2", 1, id => { fights++; return new BattleReport(); });
            Assert.That(walk.Lost, Is.True, walk.ToString());
            Assert.That(fights, Is.EqualTo(TestLoop.LossesBeforeStepBack));
            Assert.That(RegionRoad.State(s2, WalkRegion()).At, Is.EqualTo("Stage:s2"));
        }

        [Test]
        public void After_a_wipe_the_next_walk_carries_on_from_where_the_party_stands()
        {
            var c = TownDb(); var s = WalkSave(c);
            var wiped = TestLoop.Walk(c, s, "s2", b => new BattleReport(), maxSteps: 50);
            Assert.That(wiped.Wiped, Is.True, wiped.ToString());
            string fell = RegionRoad.State(s, WalkRegion()).At;
            Assert.That(fell, Is.Not.EqualTo("Stage:s1"), "a wipe no longer sends the party back to the checkpoint");

            var walk = TestLoop.Walk(c, s, "s2", b => new BattleReport { Victory = true }, rightAfterWipe: true);

            TestContext.Out.WriteLine(walk.ToString());
            Assert.That(walk.Arrived, Is.True, walk.ToString());
            int start = RegionRoad.Build(c, s, WalkRegion()).PositionIndex(fell);
            Assert.That(start, Is.GreaterThan(RegionRoad.Build(c, s, WalkRegion()).PositionIndex("Stage:s1")), "it picks up past s1");
        }
    }
}
