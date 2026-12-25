using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Content;
using Convergence.Core.World;

namespace Convergence.Meta
{
    /// <summary>GG-T2819: one road fight, built and registered by <see cref="RoadBattles"/>.</summary>
    public sealed class RoadBattle
    {
        public string RegionId;
        public string DotId;
        /// <summary>A set piece (one fixed hand-made battle per dot) rather than a random encounter.</summary>
        public bool SetPiece;
        /// <summary>GG-T3809: a fight a road meeting started (no Keep hunting from it).</summary>
        public bool Scripted;
        /// <summary>The library battle it was drawn from.</summary>
        public LibraryBattle Source;
        /// <summary>The registered stage (in <see cref="ContentDb.Stages"/>, id <see cref="LibraryBattles.IdPrefix"/>road-...):
        /// launch it like any library stage.</summary>
        public StageDef Stage;
        /// <summary>Biome materials a win pays (<see cref="RoadBattles.Won"/>); decided up front so a reload pays the same.</summary>
        public List<ItemCount> Materials = new List<ItemCount>();
        /// <summary>Where a retreat steps the party back to on the road ("" = the region's start).</summary>
        public string RetreatTo = "";
        /// <summary>GG-T2846: the arrival inputs that sprang it (saved with the fight so a reload rebuilds it).</summary>
        public bool AfterWipe;
        /// <summary>GG-T2993: the link of a hunting chain: 0 = the encounter that sprang, 1+ = a Keep hunting wave.</summary>
        public int Chain;
        /// <summary>GG-T2993: the road arrival the chain began on (keys its rolls).</summary>
        public int Visit;
        /// <summary>GG-T2993: set by <see cref="RoadBattles.Won"/>: the kills' meat carried home as Food, and what was left
        /// behind (over <see cref="RoadBattles.CarryLimit"/>).</summary>
        public int MeatCarried, MeatLeft;
    }

    /// <summary>
    /// GG-T2819 (GG-T2804 owner rules): the fights on a region's road. A random encounter springs on an encounter-capable dot
    /// at <see cref="RegionRoad.EncounterChance"/>, rolled deterministically per (dot, arrival) so a reload never rerolls;
    /// it draws a one-wave (GG-T2993) Ambush, Hunt or GameAnimals battle from the region's library battles
    /// (Content/battles/&lt;region&gt;), kept to the region's enemy families and weighted toward the dot's
    /// <see cref="RoadEncounterBias"/> (Beasts = Beast-tagged foes, Brigands = Humanoid, Restless = Undead). A win pays biome
    /// materials; a retreat is allowed (the battle's own partial loss, <see cref="Core.Battle.BattleConfig.RetreatKeepFraction"/>,
    /// plus no materials and one road step back). A SetPiece dot always fights the same hand-made Guardian, WildBoss or Defend
    /// battle at its authored waves; its win marks the dot won and makes it the road checkpoint
    /// (<see cref="Checkpoints.WinSetPiece"/>), no heal.
    /// App hookup (GG-T2821): after <see cref="RegionRoad.Move"/> + <see cref="RoadStops.Reach"/> onto a dot, call
    /// <see cref="Encounter"/> (or <see cref="SetPiece"/> on a SetPiece dot), launch <see cref="RoadBattle.Stage"/>, and on the
    /// battle's end call <see cref="Won"/> or <see cref="Retreat"/>, then return to the road screen.
    /// GG-T2993 (owner 2026-12-11, chain hunting as in Bravely Default II): every open-world fight is one wave, so none is
    /// hard. After winning a random encounter the party may <see cref="KeepHunting"/>: another single wave of game drawn
    /// from the same spot's table (its region's GameAnimals battles, leaning to the spot's bias), each link paying a little
    /// more XP (<see cref="ChainXp"/>), so farming needs no walking back and forth. The kills' meat comes home as Food, up
    /// to <see cref="CarryLimit"/> a chain. Stages (the big circles) stay their authored five waves.
    /// </summary>
    public static class RoadBattles
    {
        /// <summary>Kinds a random road encounter draws from.</summary>
        public static readonly BattleKind[] EncounterKinds = { BattleKind.Ambush, BattleKind.Hunt, BattleKind.GameAnimals };
        /// <summary>Kinds a set piece draws from (hand-made set fights).</summary>
        public static readonly BattleKind[] SetPieceKinds = { BattleKind.Guardian, BattleKind.WildBoss, BattleKind.Defend };

        /// <summary>Waves an open-world fight keeps (GG-T2993 owner rule: one, so none is too hard).</summary>
        public const int MaxEncounterWaves = 1;
        /// <summary>GG-T2993: the battle kinds a Keep hunting wave draws from (the spot's game).</summary>
        public static readonly BattleKind[] HuntKinds = { BattleKind.GameAnimals };
        /// <summary>GG-T2993: the XP bonus each link of a hunting chain adds, and its cap.</summary>
        public const float ChainXpStep = 0.1f, ChainXpCap = 0.5f;
        /// <summary>GG-T2993: meat each hero can carry home from one hunting chain.</summary>
        public const int CarryPerHero = 4;

        /// <summary>GG-T2993: the XP multiplier of chain link <paramref name="chain"/> (1 for the first fight, +10% a link,
        /// at most +50%).</summary>
        public static float ChainXp(int chain) => 1f + Math.Min(ChainXpCap, ChainXpStep * Math.Max(0, chain));

        /// <summary>GG-T2993: the meat a hunting chain can bring home as Food.</summary>
        public static int CarryLimit(SaveData s) => Math.Max(1, s?.Party.Count ?? 1) * CarryPerHero;
        /// <summary>Extra pick weight a battle gets when every foe matches the dot's bias (scaled by the share that does).</summary>
        public const double BiasWeight = 4.0;
        /// <summary>Biome material stacks a win pays: one per wave fought, each <see cref="MaterialMin"/>..<see cref="MaterialMax"/>.</summary>
        public const int MaterialMin = 1, MaterialMax = 2;

        public const string StagePrefix = LibraryBattles.IdPrefix + "road-";

        /// <summary>The class tag a bias leans toward; null for Mixed.</summary>
        public static string BiasTag(RoadEncounterBias bias) => bias switch
        {
            RoadEncounterBias.Beasts => "Beast",
            RoadEncounterBias.Brigands => "Humanoid",
            RoadEncounterBias.Restless => "Undead",
            _ => null,
        };

        /// <summary>A foe class's family: its id without the trailing variant digits (wolf00 = wolf).</summary>
        public static string FamilyOf(string classId) => classId?.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');

        /// <summary>The enemy families of <paramref name="region"/>'s story stages.</summary>
        public static HashSet<string> RegionFamilies(ContentDb c, ThemeDef region)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (c == null || region == null) return set;
            foreach (var e in region.Entries)
            {
                if (e == null || e.Kind != EntryKind.Stage || e.Id == null || !c.Stages.TryGetValue(e.Id, out var stage) || stage == null) continue;
                foreach (var f in Foes(stage)) set.Add(FamilyOf(f));
            }
            return set;
        }

        /// <summary>The deterministic roll in [0, 1) for an arrival: <paramref name="visit"/> is the road's arrival count
        /// (<see cref="RoadSave.Steps"/>), so the same arrival always rolls the same.</summary>
        public static double EncounterRoll(string regionId, string dotId, int visit) =>
            RoadStops.Roll(regionId, dotId, "encounter@" + visit);


        /// <summary>Picks a battle from <paramref name="library"/>: <paramref name="regionId"/>'s battles of
        /// <paramref name="kinds"/> (any region when it has none), tiers <paramref name="tierMin"/>..<paramref name="tierMax"/>
        /// widened a tier each way up to <see cref="BattlePicker.MaxWiden"/> (no tier limit when both are 0 or less), kept to
        /// <paramref name="families"/> when any fit, then weighted toward <paramref name="bias"/> and drawn by
        /// <paramref name="roll"/> in [0, 1). Deterministic; null when none. Pure.</summary>
        public static LibraryBattle Pick(IReadOnlyList<LibraryBattle> library, string regionId, IReadOnlyCollection<BattleKind> kinds,
            int tierMin, int tierMax, ISet<string> families, RoadEncounterBias bias, Func<string, ClassDef> classOf, double roll,
            Func<StageDef, bool> wanted = null)
        {
            if (library == null || library.Count == 0 || kinds == null) return null;
            var ofKind = library.Where(b => b?.Stage != null && b.Id != null && kinds.Contains(b.Kind)).ToList();
            var here = ofKind.Where(b => IdMatch.Same(b.Region, regionId)).ToList();
            var pool = here.Count > 0 ? here : ofKind;
            if (pool.Count == 0) return null;

            if (tierMin > 0 || tierMax > 0)
            {
                List<LibraryBattle> band = null;
                for (int widen = 0; widen <= BattlePicker.MaxWiden && (band == null || band.Count == 0); widen++)
                    band = pool.Where(b => b.Tier >= tierMin - widen && b.Tier <= tierMax + widen).ToList();
                if (band != null && band.Count > 0) pool = band;
            }
            if (families != null && families.Count > 0)
            {
                var fit = pool.Where(b => Foes(b.Stage).All(f => families.Contains(FamilyOf(f)))).ToList();
                if (fit.Count > 0) pool = fit;
            }
            pool.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));

            string tag = BiasTag(bias);
            var weights = pool.Select(b => (1.0 + (tag == null ? 0 : BiasWeight * Share(b.Stage, tag, classOf)))
                * (wanted != null && wanted(b.Stage) ? 1.0 + QuestFoeWeight : 1.0)).ToList(); // GG-T2974
            double total = weights.Sum(), at = Math.Max(0, Math.Min(0.999999, roll)) * total;
            for (int i = 0; i < pool.Count; i++)
            {
                at -= weights[i];
                if (at < 0) return pool[i];
            }
            return pool[pool.Count - 1];
        }

        /// <summary>Rolls a random encounter for the party's arrival on <paramref name="dotId"/> (call after
        /// <see cref="RoadStops.Reach"/>, which counts the arrival). <paramref name="firstVisit"/>: the dot had not been visited
        /// before this arrival (the caller notes it before <see cref="RegionRoad.Move"/>). Null when none springs or the
        /// library has nothing to draw; otherwise the battle, its stage registered.</summary>
        /// <summary>GG-T2974: how much likelier a road fight is drawn when it fields a foe a taken quest asks for.</summary>
        public const double QuestFoeWeight = 3.0;

        /// <summary>GG-T2974: whether a stage fields a foe a taken, unfinished Defeat or DefeatFamily quest still wants and that
        /// a road fight counts for (not pinned to one stage); null when no such quest is under way.</summary>
        public static Func<StageDef, bool> QuestFoes(ContentDb c, SaveData s)
        {
            if (c == null || s?.Quests == null) return null;
            var wants = c.QuestOrder.Where(q => q?.Objective != null && q.Objective.Stage == null && q.Objective.Id != null
                    && (q.Objective.Kind == QuestObjectiveKind.Defeat || q.Objective.Kind == QuestObjectiveKind.DefeatFamily)
                    && Quests.State(c, s, q) == QuestState.Active)
                .Select(q => q.Objective).ToList();
            if (wants.Count == 0) return null;
            return stage => stage != null && wants.Any(o => o.Kind == QuestObjectiveKind.Defeat
                ? QuestCatalog.FieldsClass(stage, o.Id) : QuestCatalog.Fields(c, stage, o.Id));
        }

        public static RoadBattle Encounter(ContentDb c, SaveData s, string regionId, string dotId, bool rightAfterWipe)
        {
            var region = Progression.Region(c, regionId);
            if (s == null || region == null || string.IsNullOrEmpty(dotId)) return null;
            var road = RegionRoad.Build(c, s, region.Id);
            var st = RegionRoad.State(s, region.Id);
            int visit = st.Steps;
            // GG-T2980: a wild space or a won stage's space, rarer where the party beat foes since its last rest
            var at = road.Dot(dotId);
            var major = at == null ? road.Major(dotId) : null;
            bool quelled = st.Quelled.Contains(dotId);
            double chance = at != null ? RegionRoad.EncounterChance(at, quelled, rightAfterWipe)
                : major != null && major.Kind == RoadNodeKind.Battle
                    ? RegionRoad.StageEncounterChance(Progression.IsPassed(c, s, region, Checkpoints.Anchor(region, major.Entry)), quelled, rightAfterWipe)
                    : 0;
            if (!(EncounterRoll(region.Id, dotId, visit) < chance)) return null;
            var dot = at ?? new RoadDot { Id = dotId, EncounterBias = RoadEncounterBias.Mixed };

            var diff = Difficulty.Evaluate(LibraryBattles.Input(c, s, BattleKind.Ambush, region.Id));
            string key = dot.Id + "@" + visit;
            var src = Pick(c.Battles, region.Id, EncounterKinds, diff.TierMin, diff.TierMax, RegionFamilies(c, region),
                dot.EncounterBias, c.TryClass, RoadStops.Roll(region.Id, key, "battle"), QuestFoes(c, s));
            if (src == null) return null;

            int seed = RegionRoad.Seed(region.Id, key);
            var picked = new PickedBattle { Battle = src, LevelOffset = diff.LevelOffset, EliteChance = diff.EliteChance };
            var stage = LibraryBattles.Build(picked, Math.Max(1, Progression.PartyLevel(s)), seed);
            if (stage.Waves.Count > MaxEncounterWaves) stage.Waves.RemoveRange(MaxEncounterWaves, stage.Waves.Count - MaxEncounterWaves);

            var b = new RoadBattle { RegionId = region.Id, DotId = dot.Id, Source = src, RetreatTo = Behind(road, dot.Id), Visit = visit };
            b.Stage = Register(c, stage, src);
            Materials(c, region, key, Math.Max(1, stage.Waves.Count), b.Materials);
            st.ChainMeat = 0; // a new chain
            return b;
        }

        /// <summary>GG-T2993: whether the party can hunt on after winning <paramref name="won"/>: a random encounter (not a
        /// set piece) whose spot has game to draw.</summary>
        public static bool CanKeepHunting(ContentDb c, RoadBattle won) =>
            c != null && won != null && !won.SetPiece && !won.Scripted && !string.IsNullOrEmpty(won.DotId)
            && c.Battles.Any(x => x?.Stage != null && HuntKinds.Contains(x.Kind));

        /// <summary>GG-T2993: Keep hunting after winning <paramref name="won"/>: the chain's next link, one wave of game drawn
        /// from the same spot's table (deterministic per chain link), its XP raised by <see cref="ChainXp"/>. Null when
        /// <see cref="CanKeepHunting"/> is false.</summary>
        public static RoadBattle KeepHunting(ContentDb c, SaveData s, RoadBattle won) =>
            CanKeepHunting(c, won) ? Hunt(c, s, won.RegionId, won.DotId, won.Visit, won.Chain + 1) : null;

        /// <summary>GG-T2993: link <paramref name="chain"/> (1+) of a hunting chain begun on arrival <paramref name="visit"/>
        /// at <paramref name="dotId"/>: no encounter roll, one wave, game only.</summary>
        public static RoadBattle Hunt(ContentDb c, SaveData s, string regionId, string dotId, int visit, int chain)
        {
            var region = Progression.Region(c, regionId);
            if (s == null || region == null || string.IsNullOrEmpty(dotId) || chain < 1) return null;
            var road = RegionRoad.Build(c, s, region.Id);
            var dot = road.Dot(dotId) ?? new RoadDot { Id = dotId, EncounterBias = RoadEncounterBias.Beasts };
            var diff = Difficulty.Evaluate(LibraryBattles.Input(c, s, BattleKind.GameAnimals, region.Id));
            string key = dot.Id + "@" + visit + "#hunt" + chain;
            var src = Pick(c.Battles, region.Id, HuntKinds, diff.TierMin, diff.TierMax, null, dot.EncounterBias, c.TryClass,
                RoadStops.Roll(region.Id, key, "battle"), QuestFoes(c, s));
            if (src == null) return null;
            var picked = new PickedBattle { Battle = src, LevelOffset = diff.LevelOffset, EliteChance = diff.EliteChance };
            var stage = LibraryBattles.Build(picked, Math.Max(1, Progression.PartyLevel(s)), RegionRoad.Seed(region.Id, key));
            if (stage.Waves.Count > MaxEncounterWaves) stage.Waves.RemoveRange(MaxEncounterWaves, stage.Waves.Count - MaxEncounterWaves);
            stage.XpMultiplier = ChainXp(chain);

            var b = new RoadBattle { RegionId = region.Id, DotId = dot.Id, Source = src, RetreatTo = Behind(road, dot.Id), Visit = visit, Chain = chain };
            b.Stage = Register(c, stage, src);
            Materials(c, region, key, 1, b.Materials);
            return b;
        }

        /// <summary>The set piece on <paramref name="dotId"/>: the same hand-made battle every visit (drawn once by the dot's
        /// id), at its authored waves, no elites. Null when the dot isn't a set piece or the library has none.</summary>
        public static RoadBattle SetPiece(ContentDb c, SaveData s, string regionId, string dotId)
        {
            var region = Progression.Region(c, regionId);
            if (s == null || region == null) return null;
            var road = RegionRoad.Build(c, s, region.Id);
            var dot = road.Dot(dotId);
            if (dot == null || dot.Kind != RoadDotKind.SetPiece) return null;

            var src = PickSetPiece(c, region, dot);
            if (src == null) return null;
            var picked = new PickedBattle { Battle = src, LevelOffset = 0, EliteChance = 0 };
            var stage = LibraryBattles.Build(picked, Math.Max(1, Progression.PartyLevel(s)), RegionRoad.Seed(region.Id, dot.Id + "#setpiece"));

            var b = new RoadBattle { RegionId = region.Id, DotId = dot.Id, SetPiece = true, Source = src, RetreatTo = Behind(road, dot.Id) };
            b.Stage = Register(c, stage, src);
            Materials(c, region, dot.Id + "#setpiece", Math.Max(1, stage.Waves.Count), b.Materials);
            return b;
        }

        /// <summary>The library battle a set-piece dot always fights (no tier band: the dot's pick must not drift with the
        /// party's level). Pure but for the content.</summary>
        public static LibraryBattle PickSetPiece(ContentDb c, ThemeDef region, RoadDot dot) =>
            c == null || region == null || dot == null ? null
                : Pick(c.Battles, region.Id, SetPieceKinds, 0, 0, RegionFamilies(c, region), dot.EncounterBias, c.TryClass,
                    RoadStops.Roll(region.Id, dot.Id, "setpiece"));

        /// <summary>GG-T3809: a road meeting's StartBattle effect: records its library battle as the fight under way on the
        /// battle's region, where the party stands, so the road launches it (<see cref="Resume"/>) when it comes back.</summary>
        public static void Queue(ContentDb c, SaveData s, DialogueEffect e)
        {
            var src = c?.Battles.FirstOrDefault(x => IdMatch.SameNotNull(x.Id, e?.Id));
            if (s == null || src == null) return;
            var st = RegionRoad.State(s, src.Region);
            st.Fight = new RoadFightSave { DotId = st.At, BattleId = src.Id, Reward = e.Other, RewardCount = e.Amount };
        }

        /// <summary>GG-T3809: the fight a meeting queued, at the party's level; a win pays only the meeting's reward.</summary>
        private static RoadBattle Scripted(ContentDb c, SaveData s, string regionId, RoadFightSave f)
        {
            var region = Progression.Region(c, regionId);
            var src = c.Battles.FirstOrDefault(x => IdMatch.SameNotNull(x.Id, f.BattleId));
            if (region == null || src?.Stage == null) return null;
            var picked = new PickedBattle { Battle = src, LevelOffset = 0, EliteChance = 0 };
            var stage = LibraryBattles.Build(picked, Math.Max(1, Progression.PartyLevel(s)), RegionRoad.Seed(region.Id, src.Id));
            var road = RegionRoad.Build(c, s, region.Id);
            var b = new RoadBattle { RegionId = region.Id, DotId = f.DotId, Scripted = true, Source = src, RetreatTo = Behind(road, f.DotId) };
            b.Stage = Register(c, stage, src);
            if (f.Reward != null && f.RewardCount > 0) b.Materials.Add(new ItemCount { Item = f.Reward, Count = f.RewardCount });
            return b;
        }

        /// <summary>GG-T2846: records <paramref name="b"/> as the road's fight under way (<see cref="RoadSave.Fight"/>).</summary>
        public static void Begin(SaveData s, RoadBattle b)
        {
            if (s == null || b == null) return;
            RegionRoad.State(s, b.RegionId).Fight = new RoadFightSave { DotId = b.DotId, SetPiece = b.SetPiece, AfterWipe = b.AfterWipe, Chain = b.Chain, Visit = b.Visit };
        }

        /// <summary>GG-T2846: the fight under way on <paramref name="regionId"/>'s road, rebuilt from the save (null, and the
        /// record cleared, when there is none or the content no longer yields it). Its stage is registered again.</summary>
        public static RoadBattle Resume(ContentDb c, SaveData s, string regionId)
        {
            if (s == null || regionId == null || !s.Roads.TryGetValue(regionId, out var st) || st?.Fight == null) return null;
            var f = st.Fight;
            var b = f.BattleId != null ? Scripted(c, s, regionId, f) // GG-T3809
                : f.SetPiece ? SetPiece(c, s, regionId, f.DotId)
                : f.Chain > 0 ? Hunt(c, s, regionId, f.DotId, f.Visit, f.Chain) // GG-T2993
                : Encounter(c, s, regionId, f.DotId, f.AfterWipe);
            if (b == null) { st.Fight = null; return null; }
            b.AfterWipe = f.AfterWipe;
            return b;
        }

        /// <summary>GG-T2846: the fight is settled: clears <see cref="RoadSave.Fight"/> (a wipe also sets
        /// <see cref="RoadSave.AfterWipe"/>, see <see cref="Checkpoints.Wipe"/>'s caller).</summary>
        public static void End(SaveData s, RoadBattle b)
        {
            if (s != null && b != null) RegionRoad.State(s, b.RegionId).Fight = null;
        }

        /// <summary>Commit hook for a won road fight: pays its biome materials; a set piece is also won on the road and becomes
        /// its checkpoint (<see cref="Checkpoints.WinSetPiece"/>, no heal). GG-T2993: <paramref name="meat"/> (the kills'
        /// <see cref="ClassDef.Meat"/>, <see cref="BattleReport.Meat"/>) comes home as Food up to the chain's
        /// <see cref="CarryLimit"/> (<see cref="RoadBattle.MeatCarried"/>, <see cref="RoadBattle.MeatLeft"/>). Returns the
        /// materials paid.</summary>
        public static List<ItemCount> Won(ContentDb c, SaveData s, RoadBattle b, int meat = 0)
        {
            var paid = new List<ItemCount>();
            if (s == null || b == null) return paid;
            if (meat > 0)
            {
                var st = RegionRoad.State(s, b.RegionId);
                b.MeatCarried = MathUtil.Clamp(CarryLimit(s) - st.ChainMeat, 0, meat);
                b.MeatLeft = meat - b.MeatCarried;
                st.ChainMeat += b.MeatCarried;
                s.Food += b.MeatCarried;
            }
            foreach (var m in b.Materials)
            {
                if (m?.Item == null || m.Count <= 0) continue;
                s.AddItem(m.Item, m.Count);
                paid.Add(new ItemCount { Item = m.Item, Count = m.Count });
            }
            if (b.SetPiece) Checkpoints.WinSetPiece(c, s, b.RegionId, b.DotId);
            if (!string.IsNullOrEmpty(b.DotId)) RegionRoad.State(s, b.RegionId).Quelled.Add(b.DotId); // GG-T2980: beaten here, rare until a rest
            Unregister(c, b);
            return paid;
        }

        /// <summary>Commit hook for a retreat (the battle's own partial loss already applied by BattleFactory): no materials,
        /// a set piece stays unwon, and the party steps one place back along the road (<see cref="RoadBattle.RetreatTo"/>).</summary>
        public static Result Retreat(ContentDb c, SaveData s, RoadBattle b)
        {
            if (s == null || b == null) return Result.Fail(c.Ui("result/no-road-fight"));
            var st = RegionRoad.State(s, b.RegionId);
            st.At = b.RetreatTo ?? "";
            Unregister(c, b);
            return Result.Success("");
        }

        private static StageDef Register(ContentDb c, StageDef stage, LibraryBattle src)
        {
            stage.Id = StagePrefix + src.Id;
            foreach (var old in c.Stages.Keys.Where(LibraryBattles.IsStage).ToList()) c.Stages.Remove(old);
            c.Stages[stage.Id] = stage;
            return stage;
        }

        private static void Unregister(ContentDb c, RoadBattle b)
        {
            if (c != null && b?.Stage?.Id != null) c.Stages.Remove(b.Stage.Id);
        }

        /// <summary>The road position just before <paramref name="dotId"/> ("" = the start).</summary>
        private static string Behind(RegionRoad road, string dotId)
        {
            int i = road.PositionIndex(dotId);
            return i > 0 ? road.Positions()[i - 1] : "";
        }

        private static void Materials(ContentDb c, ThemeDef region, string key, int stacks, List<ItemCount> into)
        {
            var materials = SettlementValidator.RegionMaterials(c, region).OrderBy(m => m, StringComparer.OrdinalIgnoreCase).ToList();
            if (materials.Count == 0) return;
            for (int i = 0; i < stacks; i++)
            {
                string item = materials[Index(RoadStops.Roll(region.Id, key, "mat" + i), materials.Count)];
                int n = MaterialMin + Index(RoadStops.Roll(region.Id, key, "matn" + i), MaterialMax - MaterialMin + 1);
                var have = into.Find(m => m.Item == item);
                if (have != null) have.Count += n;
                else into.Add(new ItemCount { Item = item, Count = n });
            }
        }

        private static int Index(double roll, int count) => count <= 0 ? 0 : Math.Min(count - 1, (int)(roll * count));

        private static IEnumerable<string> Foes(StageDef stage)
        {
            if (stage?.Waves == null) yield break;
            foreach (var w in stage.Waves)
                if (w?.Enemies != null)
                    foreach (var e in w.Enemies)
                        if (e?.Class != null) yield return e.Class;
        }

        /// <summary>The share of <paramref name="stage"/>'s foes whose class carries <paramref name="tag"/>.</summary>
        private static double Share(StageDef stage, string tag, Func<string, ClassDef> classOf)
        {
            int all = 0, hit = 0;
            foreach (var f in Foes(stage))
            {
                all++;
                var tags = classOf?.Invoke(f)?.Tags;
                if (tags != null && tags.Any(t => IdMatch.Same(t, tag))) hit++;
            }
            return all == 0 ? 0 : (double)hit / all;
        }
    }
}
