using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Bot;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>
    /// Test Mode (`-testmode`, GG-T93): the engine-free half of a bot-only loop that self-plays the whole
    /// mechanical cycle — launch a stage → autoplayed battle → results → camp (<see cref="CampRoutine"/>)
    /// → launch again, forever — on a throwaway save with no story, crawl or tutorial. The app side
    /// (GameApp.TestMode) only drives screens; every decision and the per-cycle log line live here so the
    /// dotnet tests can run the same loop headlessly.
    ///
    /// Difficulty follows the party (owner 2026-10-19): a test-mode save's stages take their recommended
    /// level from <see cref="Progression.PartyLevel"/> instead of the campaign index (see
    /// <see cref="Progression.StageRecommendedLevel"/>), and spawns stay max(authored, recommended), so
    /// enemies climb as the party levels and the loop keeps reflecting rising difficulty.
    /// </summary>
    public static class TestLoop
    {
        public const string SaveName = "Test Mode";
        /// <summary>Losses in a row on the next stage before the loop counts as stuck and replays a cleared stage to farm
        /// (GG-T2619): XP, gold, materials and the rare Camp Kit replay drop (<see cref="CampKits.ReplayDropChance"/>).</summary>
        public const int LossesBeforeStepBack = 3;
        /// <summary>GG-T2619: while stuck, each further <see cref="LossesBeforeStepBack"/> losses replays one cleared stage
        /// further back, up to this many, then tries the next stage again; the cycle repeats, so a wall never parks the loop
        /// on a replay forever (any win resets the count).</summary>
        public const int MaxFarmStepBack = 3;

        /// <summary>A throwaway save (the app keeps it on slot -1, which Persist never writes): the default small
        /// starting party (GG-T118; story recruits join headlessly in <see cref="TestCycle.Begin"/>), the tutorial
        /// marked done, every story crawl marked seen and every Camp NPC joined (GG-T119).</summary>
        public static SaveData NewSave(ContentDb c)
        {
            var s = Progression.NewGame(c, SaveName);
            s.TestMode = true;
            s.TutorialDone = true;
            Drills.MarkAllCleared(c, s); // GG-T1626
            Onboarding.Finish(s); // GG-T1392
            Story.MarkAllChaptersSeen(c, s); // GG-T386 (theme crawls are retired)
            // Every Camp NPC joins up front (GG-T119): Test Mode shows no story, and although TestCycle.Begin's headless
            // beats would bring them along the way, the loop should exercise repair, rest, buying and brewing from cycle 1.
            CampNpcs.JoinAll(s);
            return s;
        }

        /// <summary>The next stage to launch from camp (GG-T2619, §34.2): the region lists walked in order, the furthest open
        /// region's first launchable Stage entry at or past its frontier (beats on the way play headlessly in
        /// <see cref="TestCycle.Begin"/>). When stuck, <see cref="LossesBeforeStepBack"/> losses in a row, it replays the
        /// furthest cleared stage to farm, stepping one cleared stage further back per further block of losses up to
        /// <see cref="MaxFarmStepBack"/>, then retries the next stage (see <see cref="MaxFarmStepBack"/>).</summary>
        public static string PickStage(ContentDb c, SaveData s, int consecutiveLosses = 0)
        {
            var stages = c.CampaignStages();
            string next = NextStage(c, s);
            int block = Math.Max(0, consecutiveLosses) / LossesBeforeStepBack;
            if (block == 0) return next ?? stages.FirstOrDefault()?.Id;
            int back = (block - 1) % (MaxFarmStepBack + 1);
            if (back == MaxFarmStepBack && next != null) return next;
            var cleared = Progression.EverCleared(c, s);
            var farm = stages.Select((st, i) => (st, i))
                .Where(x => x.st.Id != next && cleared.Contains(x.st.Id) && Progression.IsStageUnlocked(c, s, x.i))
                .Select(x => x.st.Id).ToList();
            if (farm.Count == 0) return next ?? stages.FirstOrDefault()?.Id;
            return farm[farm.Count - 1 - Math.Min(back, farm.Count - 1)];
        }

        /// <summary>GG-T2619: the next stage on the region lists: of the open regions, furthest first, the first Stage entry at or
        /// past the region's frontier that can be launched now (<see cref="Progression.IsStageUnlocked(ContentDb, SaveData, int)"/>),
        /// so a checkpoint reset walks the list again from the checkpoint. Null when every list is done.</summary>
        public static string NextStage(ContentDb c, SaveData s)
        {
            var stages = c.CampaignStages();
            var themes = c.Campaign?.Themes;
            if (themes == null) return null;
            for (int r = themes.Count - 1; r >= 0; r--)
            {
                var region = themes[r];
                if (region == null || region.Entries.Count == 0 || !Progression.IsRegionOpen(c, s, region)) continue;
                for (int i = Math.Max(0, Progression.Frontier(c, s, region)); i < region.Entries.Count; i++)
                {
                    var e = region.Entries[i];
                    if (e == null || e.Kind != EntryKind.Stage) continue;
                    int at = stages.FindIndex(x => IdMatch.Same(x.Id, e.Id));
                    if (at >= 0 && Progression.IsStageUnlocked(c, s, at)) return e.Id;
                    break;
                }
            }
            return null;
        }

        /// <summary>GG-T2619: the region the party travels: the next stage's (<see cref="NextStage"/>), else the furthest open
        /// region with a list.</summary>
        public static ThemeDef TravelRegion(ContentDb c, SaveData s)
        {
            var next = NextStage(c, s);
            var t = next == null ? null : c.ThemeOf(next);
            if (t != null && t.Entries.Count > 0) return t;
            return c?.Campaign?.Themes.LastOrDefault(r => r != null && r.Entries.Count > 0 && Progression.IsRegionOpen(c, s, r));
        }

        /// <summary>GG-T2848: whether the loop walks the road to <paramref name="stageId"/> (<see cref="Walk"/>) before launching
        /// it. A farm pick (<see cref="PickStage"/> while stuck: a block of <see cref="LossesBeforeStepBack"/> losses and a
        /// stage other than <see cref="NextStage"/>) replays from the list and skips the walk; a lost road fight
        /// (<see cref="RoadWalk.Lost"/>) counts as one of those losses.</summary>
        public static bool Walks(ContentDb c, SaveData s, string stageId, int consecutiveLosses)
        {
            int block = Math.Max(0, consecutiveLosses) / LossesBeforeStepBack;
            return block == 0 || IdMatch.Same(stageId, NextStage(c, s));
        }

        /// <summary>GG-T2848: walks the party along <see cref="TravelRegion"/>'s <see cref="RegionRoad"/> toward the Battle
        /// major whose entry is <paramref name="stageId"/>, one <see cref="RegionRoad.CanMove"/>-legal step at a time, each
        /// arrival in the App's order (RegionTravelScreen's ArriveAt and After): note the first visit, <see cref="RegionRoad.Move"/>,
        /// <see cref="RoadStops.Reach"/>, then <see cref="RoadBattles.SetPiece"/> (unwon) or <see cref="RoadBattles.Encounter"/>,
        /// <paramref name="fight"/> it, and settle it: a win <see cref="RoadBattles.Won"/>, a retreat, escape or withdrawal
        /// <see cref="RoadBattles.Retreat"/>, a wipe Retreat plus <see cref="Checkpoints.Wipe"/> (the next arrival, in the next
        /// call, passes <paramref name="rightAfterWipe"/> from <see cref="RoadWalk.Wiped"/>). Before each forward step a party
        /// with a hero below <see cref="CampRoutine.CampBelowFraction"/> of max HP, a Camp Kit and a campable dot underfoot
        /// makes camp there (<see cref="Checkpoints.MakeCampOnDot"/>) and sets out again. Stops on arrival, a blocked step,
        /// any fight not won, or <paramref name="maxSteps"/> steps, so it never stalls. A stage not on the road arrives at once.
        /// GG-T3758: a won stage's own space may spring an ambush too (GG-T2980), as on the travel screen.
        /// GG-T2988: once per walk, a party whose true wounds reach <see cref="CampRoutine.WoundsBeforeSettlement"/> detours to
        /// the nearest open settlement it can walk to (<see cref="TownToRest"/>, behind or ahead), rests there (<see cref="Checkpoints.Arrive"/> or
        /// <see cref="Checkpoints.Rest"/>, unless <see cref="RegionRoad.Move"/> already arrived), runs
        /// <see cref="CampRoutine.SettlementStep"/>, sets out and goes on to the stage; it never camps right before a settlement.
        /// The default fight is the headless bot (<see cref="BotRunner.Play"/> with a <see cref="HeroBot"/>, committed by
        /// <see cref="BattleFactory.Commit"/>).</summary>
        public static RoadWalk Walk(ContentDb c, SaveData s, string stageId, Func<RoadBattle, BattleReport> fight = null, int maxSteps = 200,
            int seed = 1, bool rightAfterWipe = false)
        {
            var walk = new RoadWalk { StageId = stageId };
            var region = TravelRegion(c, s);
            if (c == null || s == null || region == null || string.IsNullOrEmpty(stageId))
            {
                walk.Arrived = true;
                walk.Log.Add("[Road] no road to walk");
                return walk;
            }
            string rid = region.Id;
            var target = RegionRoad.Build(c, s, rid).Majors.FirstOrDefault(m =>
                m.Kind == RoadNodeKind.Battle && IdMatch.Same(m.Entry?.Id, stageId));
            if (target == null)
            {
                walk.Arrived = true;
                walk.Log.Add($"[Road] {stageId} is not on {rid}'s road: launched from the list");
                return walk;
            }
            walk.RegionId = rid;
            int fightSeed = seed;
            fight ??= b =>
            {
                int n = fightSeed++;
                var st = BotRunner.Play(c, BattleFactory.Build(c, s, b.Stage.Id, n), new HeroBot(n) { KnowsKind = d => BestiaryKnowledge.KnowsWeaknesses(s, d) }, 900); // GG-T3408
                return BattleFactory.Commit(c, s, st);
            };

            RoadMajor town = null;      // GG-T2988: the settlement this walk detours to, while it heads there
            bool triedTown = false;     // once per walk, so a closed or useless settlement never loops
            bool restedOnMove = false;  // RegionRoad.Move already arrived (and rested) at the settlement
            while (true)
            {
                var road = RegionRoad.Build(c, s, rid);
                var st = RegionRoad.State(s, rid);
                string from = road.PositionIndex(st.At) == -2 ? "" : st.At ?? "";
                int f = road.PositionIndex(from);
                // GG-T2988: true wounds stacked past CampRoutine.WoundsBeforeSettlement: the nearest open settlement (behind or
                // ahead) becomes the goal; the party rests there, does its settlement errands, sets out and goes on to the stage.
                if (!triedTown && CampRoutine.NeedsSettlement(s))
                {
                    triedTown = true;
                    town = TownToRest(c, s, region, road, f, st);
                    if (town != null) walk.Log.Add($"[Road] wounds stacked: heading to {town.Key} to rest");
                }
                if (town != null && road.PositionIndex(town.Key) == f)
                {
                    int anchor = Checkpoints.Anchor(region, town.Entry);
                    var rested = restedOnMove ? Result.Success("rested on arrival")
                        : Progression.IsSeen(s, town.Entry) ? Checkpoints.Rest(c, s, rid, town.Entry) : Checkpoints.Arrive(c, s, rid, anchor);
                    walk.Log.Add($"[Road] settlement {town.Key}: {(rested.Ok ? "rested" : rested.Message)}");
                    // GG-T3758: a turn-back that got there: the party grows before it turns back again (TownToRest).
                    if (rested.Ok && TurnBacksOf.GetOrCreateValue(st) is TurnBacks turns && turns.Count > 0) turns.Count = MaxTurnBacks;
                    if (rested.Ok)
                        CampRoutine.SettlementStep(c, s, r => { if (r.Ok && !string.IsNullOrEmpty(r.Message)) walk.Log.Add($"[Road] {town.Key}: {r.Message}"); });
                    TravelRules.SetOut(s);
                    town = null;
                    restedOnMove = false;
                    // A rest relocks the entries past the settlement (Progression.Relock): aim at the stage still to be won.
                    var nextStage = NextStage(c, s);
                    var again = RegionRoad.Build(c, s, rid).Majors.FirstOrDefault(m => m.Kind == RoadNodeKind.Battle
                        && IdMatch.Same(m.Entry?.Id, nextStage ?? stageId));
                    if (again != null) target = again;
                    continue;
                }
                string goal = town?.Key ?? target.Key;
                int t = road.PositionIndex(goal);
                if (t < 0) { walk.Log.Add($"[Road] {goal} has no place on the road"); return walk; }
                if (f == t)
                {
                    walk.Arrived = true;
                    walk.Log.Add($"[Road] arrived at {target.Key} in {walk.Steps} step(s)");
                    return walk;
                }
                if (walk.Steps >= maxSteps) { walk.Log.Add($"[Road] gave up after {maxSteps} steps"); return walk; }
                int dir = t > f ? 1 : -1;

                // Camp before stepping on, when the party needs it and the dot underfoot allows it.
                // GG-T2988: never on the spot right before a settlement (the party walks on and rests there), nor on the way to one.
                bool settlementNext = f + 1 < road.Positions().Count && road.Major(road.Positions()[f + 1])?.Kind == RoadNodeKind.Settlement;
                if (dir > 0 && town == null && !settlementNext && road.Dot(from) is RoadDot here && here.CanCamp && CampKits.Count(s) > 0
                    && CampRoutine.NeedsCamp(c, s))
                {
                    var camped = Checkpoints.MakeCampOnDot(c, s, rid, here.Id);
                    walk.Log.Add($"[Road] camp at {here.Id}: {camped.Message}");
                    if (camped.Ok) TravelRules.SetOut(s);
                }

                int i = f + dir;
                string next = i < 0 ? "" : road.Positions()[i];
                if (!road.CanMove(c, s, region, from, next))
                {
                    walk.Log.Add($"[Road] the road is closed from {(from.Length == 0 ? "the start" : from)} to {next}");
                    return walk;
                }

                // One arrival, as RegionTravelScreen.ArriveAt.
                var d = road.Dot(next);
                var moved = RegionRoad.Move(c, s, rid, next);
                if (!moved.Ok) { walk.Log.Add($"[Road] {moved.Message ?? "the road is closed"} at {next}"); return walk; }
                walk.Steps++;
                if (!string.IsNullOrEmpty(moved.Message)) walk.Log.Add($"[Road] {next}: {moved.Message}");
                if (town != null && IdMatch.Same(next, town.Key) && !string.IsNullOrEmpty(moved.Message))
                    restedOnMove = true;
                var pay = d == null ? null : RoadStops.Reach(c, s, rid, d.Id);
                if (pay != null && !pay.IsEmpty) walk.Log.Add($"[Road] {next} {d.Kind}: +{pay.Gold} gold, {pay.Items.Count} item(s), +{pay.XpEach} XP each");
                bool afterWipe = rightAfterWipe;
                rightAfterWipe = false;
                // GG-T3758: a major (d is null) rolls too: a won stage's own space can spring an ambush (GG-T2980).
                var battle = d != null && d.Kind == RoadDotKind.SetPiece
                    ? (st.Won.Contains(d.Id) ? null : RoadBattles.SetPiece(c, s, rid, d.Id))
                    : RoadBattles.Encounter(c, s, rid, next, afterWipe);
                if (battle == null) continue;

                // The fight and its settlement, as RegionTravelScreen.After.
                var report = fight(battle) ?? new BattleReport();
                walk.Fights++;
                string kind = battle.SetPiece ? "set piece" : "encounter";
                if (report.Victory)
                {
                    var mats = RoadBattles.Won(c, s, battle, report.Meat);
                    walk.Log.Add($"[Road] {kind} at {next}: VICTORY, {mats.Sum(m => m.Count)} material(s)");
                    continue;
                }
                walk.Lost = true;
                if (report.Retreated || report.Escaped || report.Withdrawn)
                {
                    RoadBattles.Retreat(c, s, battle);
                    walk.Log.Add($"[Road] {kind} at {next}: retreated");
                }
                else
                {
                    RoadBattles.Retreat(c, s, battle); // unregisters the stage
                    Checkpoints.Wipe(c, s, rid);
                    walk.Wiped = true;
                    walk.Log.Add($"[Road] {kind} at {next}: DEFEAT, back to the checkpoint");
                }
                return walk;
            }
        }

        /// <summary>GG-T3758: walks a wounded party may start back toward a settlement whose rest locks stages it has won,
        /// before it has to grow (a stage first cleared or a party level): a lost ambush ends a walk, so the way back gets a
        /// few tries.</summary>
        public const int MaxTurnBacks = 3;

        private sealed class TurnBacks
        {
            public int Growth = -1;
            public int Count;
        }

        /// <summary>Each road's turn-backs so far: the bot's own memory, never saved.</summary>
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<RoadSave, TurnBacks> TurnBacksOf =
            new System.Runtime.CompilerServices.ConditionalWeakTable<RoadSave, TurnBacks>();

        /// <summary>GG-T3758: the settlement a party at position <paramref name="f"/> walks to for its true wounds, or null: it
        /// goes on to the stage wounded. The nearest open one it can reach on foot; failing that, one further on past an unwon
        /// set piece, which is on the way to the stage anyway. Never stuck: a settlement behind whose rest would lock won stages
        /// again (<see cref="Checkpoints.RelockCount"/>) is tried at most <see cref="MaxTurnBacks"/> times, once if the party
        /// gets there, until it has grown past every earlier turn-back (stages ever cleared plus party level), so each is
        /// paid for by growth; any other settlement costs no progress and the same walk goes on to the stage.</summary>
        private static RoadMajor TownToRest(ContentDb c, SaveData s, ThemeDef region, RegionRoad road, int f, RoadSave st)
        {
            var positions = road.Positions();
            var turns = TurnBacksOf.GetOrCreateValue(st);
            int growth = Progression.EverCleared(c, s).Count + Progression.PartyLevel(s);
            if (growth > turns.Growth) { turns.Growth = growth; turns.Count = 0; }

            bool Behind(RoadMajor m) => road.PositionIndex(m.Key) < f;
            bool Locks(RoadMajor m) => Checkpoints.RelockCount(c, s, region, Checkpoints.Anchor(region, m.Entry)) > 0;
            bool Blocked(RoadMajor m)
            {
                for (int i = f, t = road.PositionIndex(m.Key); i < t; i++)
                    if (!road.CanMove(c, s, region, i < 0 ? "" : positions[i], positions[i + 1])) return true;
                return false;
            }

            var town = road.Majors
                .Where(m => m.Kind == RoadNodeKind.Settlement && road.PositionIndex(m.Key) >= 0
                    && Progression.IsEntryOpen(c, s, region, Checkpoints.Anchor(region, m.Entry))
                    && (!Behind(m) || turns.Count < MaxTurnBacks || !Locks(m)))
                .OrderBy(Blocked).ThenBy(m => Math.Abs(road.PositionIndex(m.Key) - f)).FirstOrDefault();
            if (town != null && Behind(town) && Locks(town)) turns.Count++;
            return town;
        }

        /// <summary>The level range the stage's enemies will spawn at for this save — the same
        /// max(authored, recommended) + NG+ rule BattleRunner.Setup applies.</summary>
        public static (int min, int max) EnemyLevels(ContentDb c, SaveData s, string stageId)
        {
            var stage = c.Stage(stageId);
            int rec = Progression.StageRecommendedLevel(c, s, stage);
            var levels = stage.Waves.SelectMany(w => w.Enemies)
                .Select(sp => stage.IsTest ? sp.Level : Math.Max(sp.Level, rec) + s.NewGamePlus * BattleConfig.NgPlusLevelStep).ToList();
            return levels.Count == 0 ? (rec, rec) : (levels.Min(), levels.Max());
        }

        /// <summary>A run of at least this many cycles that never learned an ability fails the Test Mode check
        /// (GG-T100: "learn abilities" is part of what the owner wants Test Mode to prove). The harness
        /// (tools/harness.py testmode) applies the same rule to the logged camp lines.</summary>
        public const int CyclesThatMustLearnAnAbility = 6;

        /// <summary>Whether any camp action in the run was learning an ability (see <see cref="CampRoutine.LearnedMarker"/>).</summary>
        public static bool LearnedAnAbility(IEnumerable<string> campActions) => campActions.Any(a => a.Contains(CampRoutine.LearnedMarker));

        /// <summary>Crafting materials in a battle's loot.</summary>
        public static Dictionary<string, int> Materials(ContentDb c, BattleReport r) =>
            r.Items.Where(kv => c.TryItem(kv.Key)?.Type == ItemType.CraftingMaterial).ToDictionary(kv => kv.Key, kv => kv.Value);
    }

    /// <summary>GG-T2848: how <see cref="TestLoop.Walk"/> went.</summary>
    public sealed class RoadWalk
    {
        public string StageId;
        public string RegionId;
        /// <summary>The party stands on the stage's major (or the stage isn't on the road): launch it.</summary>
        public bool Arrived;
        /// <summary>A road fight was not won (a retreat, escape, withdrawal or wipe): the walk stopped there, and it counts as
        /// a loss toward <see cref="TestLoop.LossesBeforeStepBack"/>.</summary>
        public bool Lost;
        /// <summary>The lost fight wiped the party back to the checkpoint: pass it as the next walk's rightAfterWipe.</summary>
        public bool Wiped;
        public int Steps;
        public int Fights;
        public List<string> Log = new List<string>();

        public override string ToString() => string.Join("\n", Log);
    }

    /// <summary>One cycle's facts, gathered as the loop passes each step, rendered as one log line.</summary>
    public sealed class TestCycle
    {
        public int Number;
        public string StageId;
        public string StageName;
        public int PartyLevel;
        public int EnemyMin, EnemyMax;
        public BattleReport Report;
        public int PartyLevelAfter;
        public Dictionary<string, int> Materials = new Dictionary<string, int>();
        public int GoldBeforeCamp, GoldAfterCamp;
        public List<string> Camp = new List<string>();
        /// <summary>What the story beats before this stage did — Test Mode shows no story, but its recruits still
        /// join (GG-T118: the small starting party grows at story beats), so the beats are played headlessly.</summary>
        public List<string> Story = new List<string>();

        public static TestCycle Begin(ContentDb c, SaveData s, string stageId, int number)
        {
            var story = DialogueRunner.PlayPendingBeatsHeadless(c, s, stageId);
            var (min, max) = TestLoop.EnemyLevels(c, s, stageId);
            return new TestCycle { Number = number, StageId = stageId, StageName = c.Stage(stageId).Name, PartyLevel = Progression.PartyLevel(s), EnemyMin = min, EnemyMax = max, Story = story };
        }

        public void Battle(ContentDb c, SaveData s, BattleReport r)
        {
            Report = r;
            PartyLevelAfter = Progression.PartyLevel(s);
            Materials = TestLoop.Materials(c, r);
            GoldBeforeCamp = s.Gold;
        }

        /// <summary>Runs <see cref="CampRoutine"/> on the save and records what it did.</summary>
        public void RunCamp(ContentDb c, SaveData s)
        {
            GoldBeforeCamp = s.Gold;
            Camp = CampRoutine.Run(c, s);
            GoldAfterCamp = s.Gold;
        }

        public string Result => Report == null ? "?" : Report.Victory ? "VICTORY" : Report.Retreated ? "RETREAT" : Report.Escaped ? "ESCAPED" : Report.Withdrawn ? "WITHDRAWN" : "DEFEAT";

        public override string ToString()
        {
            var r = Report ?? new BattleReport();
            string enemy = EnemyMin == EnemyMax ? $"{EnemyMax}" : $"{EnemyMin}-{EnemyMax}";
            string mats = Materials.Count == 0 ? "none" : string.Join(", ", Materials.Select(kv => $"{kv.Key}x{kv.Value}"));
            string camp = Camp.Count == 0 ? "nothing to do" : string.Join("; ", Camp);
            string story = Story.Count == 0 ? "" : $"story: {string.Join("; ", Story)} | ";
            return $"[TestMode] cycle {Number} | stage {StageId} ({StageName}) | {story}party Lv {PartyLevel}->{PartyLevelAfter} | enemy Lv {enemy} | {Result} | " +
                   $"+{r.XpEach} XP each | +{r.Gold} gold | mats {mats} | camp gold {GoldBeforeCamp}->{GoldAfterCamp}: {camp}";
        }
    }
}
