using System;
using System.Collections.Generic;
using Convergence.Core;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>A major event on a region's road, drawn as a screen-wide bar: only a Battle (a campaign stage) or a
    /// Settlement (GG-T2804 owner rules, GG-T2826). Story beats sit on dots (<see cref="RoadDotKind.Story"/>) and a camp
    /// marks a dot (<see cref="RoadDot.Camp"/>).</summary>
    public enum RoadNodeKind { Battle, Settlement }

    /// <summary>What a small stop (dot) between two major events holds (GG-T2804 owner sketch and refinement 2).
    /// Gather = a rare ingredient (mushrooms, biome materials); Grind = an XP spot; SetPiece = a fixed hand-made battle
    /// that must be won to pass and, once won, is a checkpoint; Story = a Dialogue, Cutscene or Crawl entry, played on
    /// walking onto it (GG-T2826). Stage = a campaign.json Prologue battle on greenvalley's approach (GG-T2885).</summary>
    public enum RoadDotKind { Empty, Treasure, Gather, Grind, SideQuest, SetPiece, Story, Stage }

    /// <summary>The kind of foe a dot's terrain leans an encounter toward (GG-T2819 draws the fight): Beasts in the wilds
    /// (forest, fen, cave), Brigands where people live or pass (farmstead, bridge, street), Restless at old places (ruin,
    /// shrine, standing stones), Mixed where anything comes to drink (ford, oasis).</summary>
    public enum RoadEncounterBias { Mixed, Beasts, Brigands, Restless }

    /// <summary>A major event: one Stage or Settlement entry of <see cref="Checkpoints.Entries"/>, in order.</summary>
    public sealed class RoadMajor
    {
        /// <summary>Its index in <see cref="RegionRoad.Majors"/> (what <see cref="RegionRoad.MajorRevealed"/> takes).</summary>
        public int Index;
        /// <summary>Its index in the merged entry list the road was built from (beats and camps included).</summary>
        public int EntryIndex;
        public EntryDef Entry;
        /// <summary><see cref="Progression.EntryKey"/> of <see cref="Entry"/>.</summary>
        public string Key;
        public RoadNodeKind Kind;
        /// <summary>A Battle is a campaign stage of this many waves; 0 for a Settlement.</summary>
        public int Waves;
        /// <summary>The placed camp marked here, or null: only when the camp has no dot to mark (a camp right after the last
        /// major with no story after it, or at the start of a region whose first entry is a major).</summary>
        public EntryDef Camp;

        /// <summary>Reaching a Settlement is an automatic checkpoint; so is a camp placed here.</summary>
        public bool IsCheckpoint => Kind == RoadNodeKind.Settlement || Camp != null;

        public override string ToString() => $"{Kind} {Key}{(Camp != null ? " (camp)" : "")}";
    }

    /// <summary>A small stop on the chain between two major events.</summary>
    public sealed class RoadDot
    {
        /// <summary>Stable id. A generated dot's is "&lt;fromKey&gt;~&lt;index&gt;": fromKey is the key of the major the chain
        /// leaves (<see cref="RoadChain.FromKey"/>), so a camp placed or a beat added never renames it. A Story dot's is its
        /// entry's key (<see cref="EntryKey"/>, "Dialogue:x"), which never holds '~' and never equals a major's key, so story
        /// dots take no generated number. Save keys visited/won dots by it.</summary>
        public string Id;
        /// <summary>Its position in its chain, 0 = the dot right after the major it leaves. Generated dots come first (their
        /// Index is their id number), then the chain's story dots in entry order.</summary>
        public int Index;
        public RoadDotKind Kind;
        /// <summary>A Story dot's entry (Dialogue, Cutscene or Crawl), played on walking onto it; null for any other dot.</summary>
        public EntryDef Entry;
        /// <summary><see cref="Progression.EntryKey"/> of <see cref="Entry"/>; null for a non-story dot.</summary>
        public string EntryKey;
        /// <summary>A Story dot whose entry blocks the road (<see cref="RegionRoad.BlocksRoad"/>): it must be played before the
        /// party can walk past it. False for every dot today.</summary>
        public bool Blocking;
        /// <summary>The placed camp (a <see cref="EntryKind.Camp"/> entry) marked on this dot, or null. Camping itself is any
        /// dot the party chooses (<see cref="CanCamp"/>); this only marks where one stands.</summary>
        public EntryDef Camp;
        /// <summary>This dot may roll a random encounter (<see cref="RegionRoad.EncounterChance"/>); a SetPiece or Story dot
        /// never does.</summary>
        public bool EncounterCapable;
        /// <summary>The place icon drawn on the dot's base circle (forest, ford, farmstead, ruin...), from the region's biome
        /// list (<see cref="RegionRoad.TerrainsOf"/>).</summary>
        public string Terrain;
        /// <summary>A '?' badge: a mystery or side-quest dot. Every SideQuest is one; some other dots are too (never a
        /// SetPiece or Story dot).</summary>
        public bool Mystery;
        /// <summary>What an encounter here leans toward, from <see cref="Terrain"/> (<see cref="RegionRoad.BiasOf"/>).</summary>
        public RoadEncounterBias EncounterBias;
        /// <summary>Layout bend in [-1, 1]: negative left of the road's centre, positive right, so the chain winds.</summary>
        public float Bend;
        /// <summary>GG-T2885: a Prologue stop on greenvalley's approach (<see cref="RegionRoad.AddPrologue"/>): a Stage dot or
        /// one of its beat dots (Learn Sunder, Learn Bolt, the Stone).</summary>
        public bool Prologue;
        /// <summary>GG-T2887: the prologue's ward stop, its road waystone: the ward won wakes it (<see cref="RegionRoad.WakeStone"/>)
        /// into the road's camp and checkpoint, so resting there again is free and a wipe returns the party there.</summary>
        public bool Waystone;

        /// <summary>The caravan can camp here (a mini waypoint, costs a Camp Kit): any dot but a set-piece or prologue battle;
        /// the prologue's waystone (the ward) always.</summary>
        public bool CanCamp => Waystone || (Kind != RoadDotKind.SetPiece && Kind != RoadDotKind.Stage);

        /// <summary>A placed camp stands on this dot.</summary>
        public bool HasCamp => Camp != null;

        /// <summary>A set-piece battle, once won, locks in progress: a wipe after it returns the party here. So does a camp
        /// placed on the dot.</summary>
        public bool IsCheckpoint(bool won) => (Kind == RoadDotKind.SetPiece && won) || Camp != null;

        public override string ToString() => $"{Id} {Kind} {Terrain}{(Mystery ? " ?" : "")}{(EncounterCapable ? " (encounter)" : "")}{(Camp != null ? " (camp)" : "")}";
    }

    /// <summary>The winding chain of dots that leads from one major event to the next.</summary>
    public sealed class RoadChain
    {
        /// <summary>The major this chain leaves (<see cref="RegionRoad.Majors"/>[i]) and the one it leads to ([i + 1]). The
        /// region's <see cref="RegionRoad.Approach"/> has no From; its <see cref="RegionRoad.Trail"/> no To.</summary>
        public RoadMajor From, To;
        /// <summary>Key of <see cref="From"/> ("" for the approach): the generated dots' seed and id prefix.</summary>
        public string FromKey;
        /// <summary>Generated dots (<see cref="RegionRoad.MinDots"/>-<see cref="RegionRoad.MaxDots"/> between two majors, none
        /// on the approach or trail), then the story dots of the beats that come before <see cref="To"/>.</summary>
        public List<RoadDot> Dots = new List<RoadDot>();
    }

    /// <summary>GG-T2816 (GG-T2804): a region's road, derived from <see cref="Checkpoints.Entries"/>. Major nodes (bars) are
    /// its Stage entries (Battle, with waves) and Settlements, in order (GG-T2826); each is joined to the next by a chain of
    /// <see cref="MinDots"/>-<see cref="MaxDots"/> small stops generated deterministically from a stable hash of the region
    /// id and the leaving major's key (never <c>string.GetHashCode</c>, which varies per process). Every Dialogue, Cutscene
    /// and Crawl entry is a Story dot on the chain into the major it comes before in entry order (beats before the first
    /// major on <see cref="Approach"/>, beats after the last on <see cref="Trail"/>); a placed camp marks the dot it stands
    /// on (<see cref="RoadDot.Camp"/>). Which majors show is <see cref="MajorRevealed"/>.
    /// Rules as pure functions: walking a chain to its end unlocks the next major (<see cref="UnlocksNext"/>), a
    /// SetPiece dot must be won to pass (<see cref="CanEnter"/>), and encounters are occasional (<see cref="EncounterChance"/>)
    /// so back-and-forth travel stays cheap (play-anywhere pillar). Plain data, no save state yet (GG-T2817 keys it by dot id).</summary>
    public sealed class RegionRoad
    {
        /// <summary>Fewest / most dots on a chain: enough to feel like travel, few enough that a short session crosses one.</summary>
        public const int MinDots = 3, MaxDots = 6;

        // Dot kind weights (out of their sum) for every dot but a set piece. Empty is the commonest so the road breathes and
        // backtracking isn't a reward treadmill; Gather is next because ingredients feed crafting; Treasure, Grind and
        // SideQuest are the rarer highlights.
        public const int WeightEmpty = 35, WeightGather = 20, WeightTreasure = 15, WeightGrind = 15, WeightSideQuest = 15;

        /// <summary>Chance a chain holds one set-piece battle: some chains are gated, most aren't. Never more than one a chain,
        /// never on its first dot (stepping off a major never lands straight in a fixed fight) and never on the way into a
        /// settlement (GG-T3783, <see cref="Build(string, IList{EntryDef})"/>).</summary>
        public const double SetPieceChainChance = 0.35;

        /// <summary>Chance a non-set-piece dot can hold a random encounter: occasional, not on every step (owner sketch).</summary>
        public const double EncounterDotChance = 0.3;

        /// <summary>GG-T2980 (owner: "each time you pass through there is a chance of being ambushed, though it starts very low
        /// since you just defeated them, and everything resets once you rest"): the odds on every pass of a wild space, of a
        /// won stage's space, and of either where the party beat foes since its last rest (<see cref="RoadSave.Quelled"/>);
        /// zero on the arrival right after a wipe.</summary>
        public const double AmbushChance = 0.25, StageAmbushChance = 0.15, QuelledAmbushChance = 0.04;

        /// <summary>Most a dot bends from the road's centre is 1; the least, so a bend always reads as a turn.</summary>
        public const float MinBend = 0.35f;

        /// <summary>Chance the next dot swaps side: high, so the chain zigzags, but not always, so it doesn't look ruled.</summary>
        public const double BendSwapChance = 0.75;

        /// <summary>Chance a dot that isn't a side quest or a set piece still wears a '?' badge: a little mystery keeps the
        /// road worth walking without hiding what most dots are.</summary>
        public const double MysteryDotChance = 0.15;

        /// <summary>How many dots past the party's are revealed as it approaches (visited dots stay revealed).</summary>
        public const int RevealAhead = 2;

        // Per-biome terrain lists (docs/REGIONS.md, keyed by region id), each a handful of place icons so a chain varies but
        // still reads as its biome. An unknown region falls back to DefaultTerrains.
        private static readonly string[] DefaultTerrains = { "plain", "forest", "farmstead", "ruin", "cave-mouth", "ford", "grove" };
        private static readonly Dictionary<string, string[]> Terrains = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["greenvalley"] = new[] { "moor", "farmstead", "standing-stones", "ford", "copse", "ruin" },
            ["bloom"] = new[] { "forest", "grove", "hollow-tree", "ford", "woodcutter-hut", "ruin" },
            ["lanternroad"] = new[] { "pass", "ledge", "shrine", "cave-mouth", "waystation", "bridge" },
            ["swamp"] = new[] { "fen", "reedbed", "stilt-house", "ford", "grove", "ruin" },
            ["desert"] = new[] { "dunes", "canyon", "oasis", "ruin", "cave-mouth", "waystation" },
            ["morrowsshadow"] = new[] { "ashfield", "lava-flow", "vent", "cave-mouth", "ruin", "waystation" },
            ["cave"] = new[] { "snowfield", "ice-cave", "frozen-lake", "hut", "pass", "ruin" },
            ["cityruins"] = new[] { "street", "plaza", "house", "sewer", "tower", "ruin" },
        };

        private static readonly Dictionary<string, RoadEncounterBias> Biases = new Dictionary<string, RoadEncounterBias>(StringComparer.OrdinalIgnoreCase)
        {
            ["forest"] = RoadEncounterBias.Beasts, ["grove"] = RoadEncounterBias.Beasts, ["copse"] = RoadEncounterBias.Beasts,
            ["hollow-tree"] = RoadEncounterBias.Beasts, ["moor"] = RoadEncounterBias.Beasts, ["fen"] = RoadEncounterBias.Beasts,
            ["reedbed"] = RoadEncounterBias.Beasts, ["dunes"] = RoadEncounterBias.Beasts, ["canyon"] = RoadEncounterBias.Beasts,
            ["cave-mouth"] = RoadEncounterBias.Beasts, ["ice-cave"] = RoadEncounterBias.Beasts, ["snowfield"] = RoadEncounterBias.Beasts,
            ["frozen-lake"] = RoadEncounterBias.Beasts, ["ashfield"] = RoadEncounterBias.Beasts, ["lava-flow"] = RoadEncounterBias.Beasts,
            ["vent"] = RoadEncounterBias.Beasts, ["ledge"] = RoadEncounterBias.Beasts, ["plain"] = RoadEncounterBias.Beasts,
            ["farmstead"] = RoadEncounterBias.Brigands, ["woodcutter-hut"] = RoadEncounterBias.Brigands, ["stilt-house"] = RoadEncounterBias.Brigands,
            ["waystation"] = RoadEncounterBias.Brigands, ["pass"] = RoadEncounterBias.Brigands, ["bridge"] = RoadEncounterBias.Brigands,
            ["hut"] = RoadEncounterBias.Brigands, ["street"] = RoadEncounterBias.Brigands, ["plaza"] = RoadEncounterBias.Brigands,
            ["house"] = RoadEncounterBias.Brigands,
            ["ruin"] = RoadEncounterBias.Restless, ["standing-stones"] = RoadEncounterBias.Restless, ["shrine"] = RoadEncounterBias.Restless,
            ["sewer"] = RoadEncounterBias.Restless, ["tower"] = RoadEncounterBias.Restless,
            ["ford"] = RoadEncounterBias.Mixed, ["oasis"] = RoadEncounterBias.Mixed,
        };

        /// <summary>The place icons a dot in <paramref name="regionId"/> can show (its biome's list, or the default one).</summary>
        public static IReadOnlyList<string> TerrainsOf(string regionId) =>
            regionId != null && Terrains.TryGetValue(regionId, out var list) ? list : DefaultTerrains;

        /// <summary>What an encounter on <paramref name="terrain"/> leans toward; Mixed for an unknown terrain.</summary>
        public static RoadEncounterBias BiasOf(string terrain) =>
            terrain != null && Biases.TryGetValue(terrain, out var b) ? b : RoadEncounterBias.Mixed;

        public string RegionId;
        /// <summary>The bars: the region's Stage and Settlement entries in order.</summary>
        public List<RoadMajor> Majors = new List<RoadMajor>();
        /// <summary>Chains[i] joins Majors[i] to Majors[i + 1] (one fewer than the majors).</summary>
        public List<RoadChain> Chains = new List<RoadChain>();
        /// <summary>The story dots before the first major (From null, To = Majors[0], or null with no majors). Never
        /// generated dots: entering a region walks its opening beats, then the first major is open.</summary>
        public RoadChain Approach = new RoadChain { FromKey = "" };
        /// <summary>The story dots after the last major (From = the last major, To null), e.g. a region's closing crawl.</summary>
        public RoadChain Trail = new RoadChain { FromKey = "" };

        /// <summary>Every chain in walking order: <see cref="Approach"/>, <see cref="Chains"/>, <see cref="Trail"/>.</summary>
        public IEnumerable<RoadChain> AllChains
        {
            get
            {
                yield return Approach;
                foreach (var ch in Chains) yield return ch;
                yield return Trail;
            }
        }

        /// <summary>The road of region <paramref name="regionId"/> as the player sees it (camps merged); empty when unknown.</summary>
        public static RegionRoad Build(ContentDb c, SaveData s, string regionId)
        {
            var region = Progression.Region(c, regionId);
            var road = Build(regionId, region == null ? new List<EntryDef>() : Checkpoints.Entries(c, s, region));
            if (region != null && IdMatch.Same(region.Id, PrologueRegion))
            {
                var stages = c.Campaign?.Prologue;
                if (stages != null)
                {
                    var stops = PrologueEntries(stages.ConvertAll(id => c.TryStage(id) != null ? id : null));
                    foreach (var e in stops) if (e.Kind == EntryKind.Cutscene) e.Name = BeatName(c, e.Id);
                    road.AddPrologue(stops);
                }
            }
            return road;
        }

        // ---- GG-T2885 (GG-T2882 part 1): the Prologue chain on greenvalley's approach ----

        /// <summary>The region whose approach holds campaign.json's Prologue (the Tithe Moors).</summary>
        public const string PrologueRegion = "greenvalley";

        /// <summary>Ids of the prologue's beat dots (Cutscene entries, keyed "Cutscene:&lt;id&gt;"): the Learn Sunder scene
        /// before the bridge rematch, then the Learn Bolt and Stone (Glint) scenes before the ward.</summary>
        public const string LearnSunderBeat = "prologue-learn-sunder", LearnBoltBeat = "prologue-learn-bolt", StoneBeat = "prologue-stone";

        /// <summary>What a beat's space is called on the road: its scene's title, or the tome it teaches from, never three rows of
        /// "Story". Null (the kind's own word) without that content.</summary>
        private static string BeatName(ContentDb c, string beat) =>
            IdMatch.Same(beat, LearnBoltBeat) ? c.TryItem("tome_bolt")?.Name
                : c.Dialogues.TryGetValue(IdMatch.Same(beat, StoneBeat) ? "prologue_glint" : "prologue_camp", out var d) ? d.Title : null;

        /// <summary>Indices into campaign.json's Prologue list the beats come before (StoryBeats' RematchBattle, WardBattle).</summary>
        public const int PrologueRematch = 4, PrologueWard = 5;

        /// <summary>The prologue's stops in play order: each Prologue stage as a Stage entry (a null or empty id is skipped but
        /// keeps its place), the Learn Sunder beat before stage <see cref="PrologueRematch"/>, the Learn Bolt and Stone beats
        /// before stage <see cref="PrologueWard"/>. Pure.</summary>
        public static List<EntryDef> PrologueEntries(IList<string> stages)
        {
            var list = new List<EntryDef>();
            if (stages == null) return list;
            for (int i = 0; i < stages.Count; i++)
            {
                if (i == PrologueRematch) list.Add(new EntryDef { Kind = EntryKind.Cutscene, Id = LearnSunderBeat });
                if (i == PrologueWard)
                {
                    list.Add(new EntryDef { Kind = EntryKind.Cutscene, Id = LearnBoltBeat });
                    list.Add(new EntryDef { Kind = EntryKind.Cutscene, Id = StoneBeat });
                }
                if (!string.IsNullOrEmpty(stages[i])) list.Add(new EntryDef { Kind = EntryKind.Stage, Id = stages[i] });
            }
            return list;
        }

        /// <summary>Puts <paramref name="prologue"/> (<see cref="PrologueEntries"/>) at the head of <see cref="Approach"/>,
        /// ahead of the region's own opening beats and its first major: a Stage entry as a <see cref="RoadDotKind.Stage"/> dot,
        /// a beat as a Story dot, each marked <see cref="RoadDot.Prologue"/> and keyed by its entry key ("Stage:prologue-vault")
        /// so a RoadKey can name it. GG-T2887: each blocks until passed (<see cref="Passed"/>), so the road can't be walked past
        /// the stop the prologue waits on; the Stage after the Stone beat (the ward) is the <see cref="RoadDot.Waystone"/>.
        /// Approach indices are renumbered.</summary>
        public void AddPrologue(IList<EntryDef> prologue)
        {
            if (prologue == null || prologue.Count == 0) return;
            var dots = new List<RoadDot>();
            bool afterStone = false;
            foreach (var e in prologue)
            {
                if (e == null) continue;
                var d = StoryDot(RegionId, e, dots.Count);
                if (e.Kind == EntryKind.Stage) d.Kind = RoadDotKind.Stage;
                d.Prologue = true;
                d.Blocking = true;
                if (afterStone && e.Kind == EntryKind.Stage) { d.Waystone = true; afterStone = false; }
                if (e.Kind == EntryKind.Cutscene && IdMatch.Same(e.Id, StoneBeat)) afterStone = true;
                dots.Add(d);
            }
            Approach.Dots.InsertRange(0, dots);
            for (int i = 0; i < Approach.Dots.Count; i++) Approach.Dots[i].Index = i;
        }

        /// <summary>GG-T2886/GG-T2888: prologue step <paramref name="step"/>'s stops on greenvalley's road (<see cref="AddPrologue"/>
        /// dot ids), in walking order: the vault, the ambush, the bridge skirmish then fight, the Learn Sunder beat, the rematch,
        /// and the Learn Bolt beat, Stone beat and ward. Only stops the road holds; empty for a step played off the road (Wake,
        /// Crawl, Hamlet, Shop, Equip, Withdraw) or with no road.</summary>
        public static List<string> PrologueStepStops(ContentDb c, SaveData s, OnboardingStep step)
        {
            var keys = new List<string>();
            var order = c?.Campaign?.Prologue;
            string Stage(int n) => order != null && n < order.Count && c.TryStage(order[n]) is StageDef st
                ? Progression.EntryKey(new EntryDef { Kind = EntryKind.Stage, Id = st.Id }) : null;
            string Beat(string id) => Progression.EntryKey(new EntryDef { Kind = EntryKind.Cutscene, Id = id });
            switch (step)
            {
                case OnboardingStep.FirstFight: keys.Add(Stage(0)); break;
                case OnboardingStep.Road: keys.Add(Stage(1)); break;
                case OnboardingStep.Bridge: keys.Add(Stage(2)); keys.Add(Stage(3)); break;
                case OnboardingStep.Learn: keys.Add(Beat(LearnSunderBeat)); break;
                case OnboardingStep.Rematch: keys.Add(Stage(PrologueRematch)); break;
                case OnboardingStep.Stone:
                    keys.Add(Beat(LearnBoltBeat)); keys.Add(Beat(StoneBeat)); keys.Add(Stage(PrologueWard)); break;
                default: return keys;
            }
            if (Progression.Region(c, PrologueRegion) == null) return new List<string>();
            var road = Build(c, s, PrologueRegion);
            keys.RemoveAll(k => k == null || road.Dot(k)?.Prologue != true);
            return keys;
        }

        /// <summary>GG-T2888: the stop prologue step <paramref name="step"/> waits on next: its first stop
        /// (<see cref="PrologueStepStops"/>) not yet passed; null when it has none left (or none on the road).</summary>
        public static string NextPrologueStop(ContentDb c, SaveData s, OnboardingStep step) =>
            PrologueStepStops(c, s, step).Find(k => !ProloguePassed(s, k));

        /// <summary>Records prologue stop <paramref name="key"/> (a <see cref="RoadDot.Prologue"/> dot id) passed in
        /// greenvalley's <see cref="RoadSave.Prologue"/>.</summary>
        public static void PassPrologue(SaveData s, string key)
        {
            if (s == null || string.IsNullOrEmpty(key)) return;
            State(s, PrologueRegion).Prologue.Add(key);
        }

        /// <summary>Prologue stop <paramref name="key"/> is passed: recorded (<see cref="PassPrologue"/>), or for a Stage stop
        /// its drill cleared (<see cref="Drills.IsCleared"/>), or the save's onboarding is finished.</summary>
        public static bool ProloguePassed(SaveData s, string key)
        {
            if (s == null || string.IsNullOrEmpty(key)) return false;
            if (s.Onboarding?.Step == OnboardingStep.Done) return true;
            if (s.Roads != null && s.Roads.TryGetValue(PrologueRegion, out var st) && st?.Prologue != null && st.Prologue.Contains(key)) return true;
            const string stage = "Stage:";
            return key.StartsWith(stage, StringComparison.OrdinalIgnoreCase) && Drills.IsCleared(s, key.Substring(stage.Length));
        }

        /// <summary>GG-T2887: the <c>won</c> answer for <see cref="CanPass"/> / <see cref="CanMove"/> on this road for
        /// <paramref name="s"/>: a set piece won (<see cref="RoadSave.Won"/>), or a prologue stop passed
        /// (<see cref="ProloguePassed"/>, so a finished onboarding never traps a save behind one).</summary>
        public Func<string, bool> Passed(SaveData s)
        {
            if (s == null) return id => false;
            var st = State(s, RegionId);
            return id => st.Won.Contains(id) || (Dot(id) is RoadDot d && d.Prologue && ProloguePassed(s, id));
        }

        /// <summary>GG-T2887: greenvalley's road waystone (the ward stop), or null when the road has none.</summary>
        public RoadDot Waystone() => Approach.Dots.Find(d => d.Waystone);

        /// <summary>GG-T2887: the ward won wakes the prologue's road waystone: the stop passed and visited, and it becomes the
        /// road's camp and checkpoint (re-resting there is free; a wipe returns the party there fully healed). False when
        /// greenvalley's road has no waystone.</summary>
        public static bool WakeStone(ContentDb c, SaveData s)
        {
            if (s == null || Progression.Region(c, PrologueRegion) == null) return false;
            var stone = Build(c, s, PrologueRegion).Waystone();
            if (stone == null) return false;
            var st = State(s, PrologueRegion);
            PassPrologue(s, stone.Id);
            st.Visited.Add(stone.Id);
            st.Camp = st.Checkpoint = stone.Id;
            return true;
        }

        /// <summary>GG-T2887: a skipped prologue on greenvalley's road: every prologue stop passed and visited, the waystone
        /// woken (<see cref="WakeStone"/>), and the party standing on the road past them, at the waystone (else the last
        /// prologue stop).</summary>
        public static void SkipPrologue(ContentDb c, SaveData s)
        {
            if (s == null || Progression.Region(c, PrologueRegion) == null) return;
            var road = Build(c, s, PrologueRegion);
            var stops = road.Approach.Dots.FindAll(d => d.Prologue);
            if (stops.Count == 0) return;
            var st = State(s, PrologueRegion);
            foreach (var d in stops)
            {
                PassPrologue(s, d.Id);
                st.Visited.Add(d.Id);
            }
            WakeStone(c, s);
            st.At = (road.Waystone() ?? stops[stops.Count - 1]).Id;
        }

        /// <summary>The road over <paramref name="entries"/> (a region's merged list, in order). Pure and deterministic.</summary>
        public static RegionRoad Build(string regionId, IList<EntryDef> entries)
        {
            var road = new RegionRoad { RegionId = regionId ?? "" };
            if (entries == null) return road;
            var beats = new List<EntryDef>();
            var camps = new List<EntryDef>();
            for (int at = 0; at < entries.Count; at++)
            {
                var e = entries[at];
                if (e == null) continue;
                if (e.Kind == EntryKind.Camp) { camps.Add(e); continue; }
                if (!IsMajor(e.Kind)) { beats.Add(e); continue; }
                var major = new RoadMajor
                {
                    Index = road.Majors.Count,
                    EntryIndex = at,
                    Entry = e,
                    Key = Progression.EntryKey(e),
                    Kind = e.Kind == EntryKind.Stage ? RoadNodeKind.Battle : RoadNodeKind.Settlement,
                    Waves = e.Kind == EntryKind.Stage ? ThemeDef.StageWaves : 0,
                };
                RoadChain into;
                if (road.Majors.Count == 0) into = road.Approach;
                else
                {
                    var from = road.Majors[road.Majors.Count - 1];
                    // Generated from the leaving major's key alone, so the beats between two majors never renumber its dots.
                    into = new RoadChain { From = from, FromKey = from.Key, Dots = Dots(road.RegionId, from.Key) };
                    // GG-T3783: no set piece stands between a party and its next settlement. Only a settlement heals true wounds,
                    // so a party beaten there could neither pass nor rest (the Leaning Stone before Blackwick).
                    if (major.Kind == RoadNodeKind.Settlement)
                        foreach (var d in into.Dots)
                            if (d.Kind == RoadDotKind.SetPiece) d.Kind = RoadDotKind.Empty;
                    road.Chains.Add(into);
                }
                into.To = major;
                AddStoryDots(road.RegionId, into, beats);
                road.Majors.Add(major);
            }
            if (road.Majors.Count == 0) AddStoryDots(road.RegionId, road.Approach, beats);
            else
            {
                var last = road.Majors[road.Majors.Count - 1];
                road.Trail.From = last;
                road.Trail.FromKey = last.Key;
                AddStoryDots(road.RegionId, road.Trail, beats);
            }
            foreach (var camp in camps) road.PlaceCamp(camp);
            return road;
        }

        private static void AddStoryDots(string regionId, RoadChain chain, List<EntryDef> beats)
        {
            foreach (var e in beats) chain.Dots.Add(StoryDot(regionId, e, chain.Dots.Count));
            beats.Clear();
        }

        /// <summary>A placed camp (its Id the key of the entry it follows, "" = the region's start) marks the first dot after
        /// that entry: a story dot's own dot, or the first dot of the chain leaving a major (never a set piece: those are
        /// never first). With no dot there, it marks the major itself (or, at the start, the first major).</summary>
        private void PlaceCamp(EntryDef camp)
        {
            string after = camp.Id ?? "";
            if (after.Length == 0)
            {
                if (Approach.Dots.Count > 0) Mark(Approach.Dots[0], camp);
                else if (Majors.Count > 0 && Majors[0].Camp == null) Majors[0].Camp = camp;
                return;
            }
            int m = Majors.FindIndex(x => IdMatch.Same(x.Key, after));
            if (m >= 0)
            {
                var leaving = m < Chains.Count ? Chains[m] : Trail;
                if (leaving.Dots.Count > 0) Mark(leaving.Dots[0], camp);
                else if (Majors[m].Camp == null) Majors[m].Camp = camp;
                return;
            }
            var story = Dot(after);
            if (story != null) Mark(story, camp);
        }

        private static void Mark(RoadDot d, EntryDef camp)
        {
            if (d.Camp == null) d.Camp = camp;
        }

        /// <summary>A bar on the road: a Stage (Battle) or a Settlement. Dialogue, Cutscene and Crawl are story dots; a Camp
        /// marks a dot.</summary>
        public static bool IsMajor(EntryKind k) => k == EntryKind.Stage || k == EntryKind.Settlement;

        /// <summary>The bar shown for an entry kind: a Stage is a Battle, a Settlement a Settlement; null for any other kind
        /// (not a major).</summary>
        public static RoadNodeKind? NodeKind(EntryKind k)
        {
            switch (k)
            {
                case EntryKind.Stage: return RoadNodeKind.Battle;
                case EntryKind.Settlement: return RoadNodeKind.Settlement;
                default: return null;
            }
        }

        /// <summary>The story entry <paramref name="e"/> blocks the road: its dot must be played before walking past it. No
        /// entry does today: beats play on the way and never gate a stage (<see cref="Progression.IsStageEntryOpen"/>), so a
        /// Story dot is walked through; this is the one place a blocking beat would be declared.</summary>
        public static bool BlocksRoad(EntryDef e) => false;

        /// <summary>Dot id for the <paramref name="index"/>th generated dot after the major keyed <paramref name="fromKey"/>.</summary>
        public static string DotId(string fromKey, int index) => (fromKey ?? "") + "~" + index;

        /// <summary>The dot with <paramref name="id"/> on any chain (approach and trail included), or null.</summary>
        public RoadDot Dot(string id)
        {
            foreach (var ch in AllChains)
                foreach (var d in ch.Dots)
                    if (IdMatch.Same(d.Id, id)) return d;
            return null;
        }

        /// <summary>The chain that holds the dot with <paramref name="id"/>, or null.</summary>
        public RoadChain ChainOf(string id)
        {
            foreach (var ch in AllChains)
                foreach (var d in ch.Dots)
                    if (IdMatch.Same(d.Id, id)) return ch;
            return null;
        }

        /// <summary>The Story dot for beat <paramref name="e"/> at chain position <paramref name="index"/>: id = its entry key,
        /// terrain and bend seeded by the region id and that key alone, so its look never depends on where it lands.</summary>
        public static RoadDot StoryDot(string regionId, EntryDef e, int index)
        {
            string key = Progression.EntryKey(e) ?? "";
            var rng = new Random(Seed(regionId, key));
            int side = rng.Next(2) == 0 ? -1 : 1;
            float bend = side * (MinBend + (1f - MinBend) * (float)rng.NextDouble());
            var terrains = TerrainsOf(regionId);
            string terrain = terrains[rng.Next(terrains.Count)];
            return new RoadDot
            {
                Id = key,
                Index = index,
                Kind = RoadDotKind.Story,
                Entry = e,
                EntryKey = key,
                Blocking = BlocksRoad(e),
                Bend = bend,
                Terrain = terrain,
                EncounterBias = BiasOf(terrain),
            };
        }

        /// <summary>The generated dots after the major keyed <paramref name="fromKey"/>, alone (no story dots). Deterministic
        /// from <paramref name="regionId"/> and <paramref name="fromKey"/>.</summary>
        public static List<RoadDot> Dots(string regionId, string fromKey)
        {
            var rng = new Random(Seed(regionId, fromKey));
            int count = rng.Next(MinDots, MaxDots + 1);
            int setPiece = rng.NextDouble() < SetPieceChainChance ? rng.Next(1, count) : -1;
            int side = rng.Next(2) == 0 ? -1 : 1;
            var terrains = TerrainsOf(regionId);
            var dots = new List<RoadDot>(count);
            for (int i = 0; i < count; i++)
            {
                // Draw every roll for every dot, in the same order, so a change to one rule never reshuffles the others.
                var kind = i == setPiece ? RoadDotKind.SetPiece : PickKind(rng.Next(TotalWeight));
                bool encounter = rng.NextDouble() < EncounterDotChance;
                if (i > 0 && rng.NextDouble() < BendSwapChance) side = -side;
                float bend = side * (MinBend + (1f - MinBend) * (float)rng.NextDouble());
                string terrain = terrains[rng.Next(terrains.Count)];
                bool mystery = rng.NextDouble() < MysteryDotChance;
                dots.Add(new RoadDot
                {
                    Id = DotId(fromKey, i),
                    Index = i,
                    Kind = kind,
                    EncounterCapable = encounter && kind != RoadDotKind.SetPiece,
                    Bend = bend,
                    Terrain = terrain,
                    Mystery = kind == RoadDotKind.SideQuest || (mystery && kind != RoadDotKind.SetPiece),
                    EncounterBias = BiasOf(terrain),
                });
            }
            return dots;
        }

        private const int TotalWeight = WeightEmpty + WeightGather + WeightTreasure + WeightGrind + WeightSideQuest;

        private static RoadDotKind PickKind(int roll)
        {
            if ((roll -= WeightEmpty) < 0) return RoadDotKind.Empty;
            if ((roll -= WeightGather) < 0) return RoadDotKind.Gather;
            if ((roll -= WeightTreasure) < 0) return RoadDotKind.Treasure;
            if ((roll -= WeightGrind) < 0) return RoadDotKind.Grind;
            return RoadDotKind.SideQuest;
        }

        /// <summary>Stable 32-bit FNV-1a of "regionId|fromKey" (case-folded): the same in every process and platform.</summary>
        public static int Seed(string regionId, string fromKey)
        {
            unchecked
            {
                uint h = Hashing.Fnv1a(((regionId ?? "") + "|" + (fromKey ?? "")).ToLowerInvariant());
                return (int)(h & 0x7FFFFFFF);
            }
        }

        // ---- Rules (pure) ----

        /// <summary>The party can step onto dot <paramref name="index"/> of <paramref name="chain"/>: it is at most one past the
        /// furthest dot reached (<paramref name="furthest"/>, -1 = only the leaving major), and every set piece before it is won.
        /// Dots already reached can always be walked back to.</summary>
        public static bool CanEnter(RoadChain chain, int index, int furthest, Func<string, bool> won)
        {
            if (chain == null || index < 0 || index >= chain.Dots.Count) return false;
            if (index > furthest + 1) return false;
            for (int i = 0; i < index; i++)
                if (!CanPass(chain.Dots[i], won)) return false;
            return true;
        }

        /// <summary>The party can walk on past <paramref name="dot"/>: anything but an unwon set piece or an unplayed blocking
        /// story dot (<paramref name="won"/> answers both by dot id: a set piece won, a story dot played). A story dot that
        /// doesn't block plays on arrival and never holds the party.</summary>
        public static bool CanPass(RoadDot dot, Func<string, bool> won)
        {
            if (dot == null) return false;
            bool gate = dot.Kind == RoadDotKind.SetPiece || ((dot.Kind == RoadDotKind.Story || dot.Kind == RoadDotKind.Stage) && dot.Blocking);
            return !gate || (won != null && won(dot.Id));
        }

        /// <summary>Major <paramref name="majorIndex"/> (into <see cref="Majors"/>) shows its name and type: it is reached or
        /// cleared, or it is the current open one. <paramref name="partyProgress"/> is the index of the current open major
        /// (every major before it reached; -1 = none open yet, still on the <see cref="Approach"/>).</summary>
        public static bool MajorRevealed(int majorIndex, int partyProgress) =>
            majorIndex >= 0 && majorIndex <= partyProgress;

        /// <summary>Major <paramref name="majorIndex"/> is the next one past the current open major: drawn as a bar reading
        /// ui:common/unknown instead of its name, its type hidden (owner rule). Majors beyond it aren't drawn yet.</summary>
        public static bool MajorHidden(int majorIndex, int partyProgress) =>
            majorIndex >= 0 && majorIndex == partyProgress + 1;

        /// <summary>Walking <paramref name="chain"/> to its end unlocks its next major: its last dot is reached
        /// (<paramref name="furthest"/>) and every set piece on it is won. A chain with no dots unlocks straight away.</summary>
        public static bool UnlocksNext(RoadChain chain, int furthest, Func<string, bool> won)
        {
            if (chain == null) return false;
            if (chain.Dots.Count == 0) return true;
            if (furthest < chain.Dots.Count - 1) return false;
            foreach (var d in chain.Dots)
                if (!CanPass(d, won)) return false;
            return true;
        }

        /// <summary>A dot shows its terrain and kind once the party has visited it or is within <see cref="RevealAhead"/> dots
        /// behind it (<paramref name="partyIndex"/> -1 = on the major the chain leaves); further dots are unrevealed circles.</summary>
        public static bool Revealed(int dotIndex, int partyIndex, bool visited) =>
            visited || (dotIndex >= partyIndex && dotIndex <= partyIndex + RevealAhead);

        /// <summary>GG-T2980: odds an ambush springs when the party passes or stops on <paramref name="dot"/>: zero unless it
        /// is a wild (encounter-capable) space, zero right after a wipe, <see cref="QuelledAmbushChance"/> where the party beat
        /// foes since its last rest, else <see cref="AmbushChance"/>.</summary>
        public static double EncounterChance(RoadDot dot, bool quelled, bool rightAfterWipe)
        {
            if (dot == null || !dot.EncounterCapable || dot.Kind == RoadDotKind.SetPiece || dot.Kind == RoadDotKind.Story || dot.Kind == RoadDotKind.Stage || rightAfterWipe) return 0;
            return quelled ? QuelledAmbushChance : AmbushChance;
        }

        /// <summary>GG-T2980: the same for a stage's space: only once it is won (an unwon stage is fought, not ambushed).</summary>
        public static double StageEncounterChance(bool passed, bool quelled, bool rightAfterWipe) =>
            !passed || rightAfterWipe ? 0 : quelled ? QuelledAmbushChance : StageAmbushChance;

        // GG-T2838: travel. A position id is a major's Key or a dot's Id; "" (or null) is the region's start.

        /// <summary>Every position id in walking order: the <see cref="Approach"/> dots, then each major followed by the chain
        /// leaving it (<see cref="Chains"/>[i]; the last major's is <see cref="Trail"/>).</summary>
        public List<string> Positions()
        {
            var list = new List<string>();
            foreach (var d in Approach.Dots) list.Add(d.Id);
            for (int i = 0; i < Majors.Count; i++)
            {
                list.Add(Majors[i].Key);
                var leaving = i < Majors.Count - 1 ? (i < Chains.Count ? Chains[i] : null) : Trail;
                if (leaving != null) foreach (var d in leaving.Dots) list.Add(d.Id);
            }
            if (Majors.Count == 0) foreach (var d in Trail.Dots) list.Add(d.Id);
            return list;
        }

        /// <summary>Where <paramref name="id"/> stands in <see cref="Positions"/>: -1 for the start (""/null), -2 when unknown.</summary>
        public int PositionIndex(string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            int i = Positions().FindIndex(p => IdMatch.Same(p, id));
            return i >= 0 ? i : -2;
        }

        /// <summary>The major keyed <paramref name="key"/>, or null.</summary>
        public RoadMajor Major(string key) =>
            string.IsNullOrEmpty(key) ? null : Majors.Find(m => IdMatch.Same(m.Key, key));

        /// <summary><see cref="CanMove(string, string, Func{string, bool}, Func{string, bool})"/> against this save: dots this
        /// party has won, and a major passed once its checkpoint anchor is (the walk and the travel screen share it).</summary>
        public bool CanMove(ContentDb c, SaveData s, ThemeDef region, string from, string to) =>
            CanMove(from, to, Passed(s), key => Major(key) is RoadMajor m && Progression.IsPassed(c, s, region, Checkpoints.Anchor(region, m.Entry)));

        /// <summary>The party may step from <paramref name="from"/> to <paramref name="to"/>: adjacent positions only; back is
        /// always open; forward needs the spot it leaves passable: the start always, a dot by <see cref="CanPass"/>
        /// (<paramref name="won"/> by dot id), a Settlement always, a Battle once <paramref name="majorPassed"/> (by key) says
        /// so. Pure.</summary>
        public bool CanMove(string from, string to, Func<string, bool> won, Func<string, bool> majorPassed)
        {
            int f = PositionIndex(from), t = PositionIndex(to);
            if (f < -1 || t < -1 || Math.Abs(f - t) != 1) return false;
            if (t < f) return true;
            if (f == -1) return true;
            var dot = Dot(from);
            if (dot != null) return CanPass(dot, won);
            var major = Major(from);
            if (major == null) return false;
            return major.Kind == RoadNodeKind.Settlement || (majorPassed != null && majorPassed(major.Key));
        }

        /// <summary>The party's road state in <paramref name="regionId"/> (<see cref="SaveData.Roads"/>), created at the start
        /// when it has none.</summary>
        public static RoadSave State(SaveData s, string regionId)
        {
            s.Roads ??= new Dictionary<string, RoadSave>(StringComparer.OrdinalIgnoreCase);
            if (!s.Roads.TryGetValue(regionId ?? "", out var st) || st == null) s.Roads[regionId ?? ""] = st = new RoadSave();
            return st;
        }

        /// <summary>Steps the party to <paramref name="to"/> on region <paramref name="regionId"/>'s road (an unknown saved spot
        /// counts as the start; <see cref="CanMove"/> with <see cref="RoadSave.Won"/> and a Battle passed when its content entry
        /// <see cref="Progression.IsPassed"/>). Records the spot and the dot visited. Stepping forward onto a Settlement past
        /// the current checkpoint (<see cref="RoadSave.Checkpoint"/>, else the region's <see cref="SaveData.RegionCheckpoint"/>,
        /// else one not yet passed) arrives there (<see cref="Checkpoints.Arrive"/>), so walking back never relocks.</summary>
        public static Result Move(ContentDb c, SaveData s, string regionId, string to)
        {
            var region = Progression.Region(c, regionId);
            if (s == null || region == null) return Result.Fail(c.Ui("result/no-road-here"));
            var road = Build(c, s, regionId);
            var st = State(s, region.Id);
            string from = road.PositionIndex(st.At) == -2 ? "" : st.At;
            if (!road.CanMove(c, s, region, from, to))
                return Result.Fail(c.Ui("travel/road-closed"));

            var positions = road.Positions();
            int f = road.PositionIndex(from), t = road.PositionIndex(to);
            st.At = t < 0 ? "" : positions[t];
            var dot = road.Dot(st.At);
            if (dot != null) st.Visited.Add(dot.Id);

            var major = road.Major(st.At);
            if (t > f && major != null && major.Kind == RoadNodeKind.Settlement)
            {
                int anchor = Checkpoints.Anchor(region, major.Entry);
                bool past;
                if (st.Checkpoint != null) past = t > road.PositionIndex(st.Checkpoint);
                else if (s.RegionCheckpoint.TryGetValue(region.Id, out var key) && !string.IsNullOrEmpty(key))
                {
                    int cp = road.PositionIndex(key);
                    past = cp != -2 ? t > cp : anchor > Checkpoints.CheckpointAnchor(c, s, region); // a camp key: by content order
                }
                else past = !Progression.IsPassed(c, s, region, anchor);
                if (past)
                {
                    var arrived = Checkpoints.Arrive(c, s, region.Id, anchor);
                    if (arrived.Ok)
                    {
                        st.Checkpoint = major.Key;
                        return arrived;
                    }
                }
            }
            return Result.Success("");
        }
    }
}
