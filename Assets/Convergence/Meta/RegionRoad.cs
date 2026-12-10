using System;
using System.Collections.Generic;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>A major event on a region's road: one campaign entry, drawn as a screen-wide button (GG-T2804).</summary>
    public enum RoadNodeKind { Battle, Settlement, Campsite, Conversation }

    /// <summary>What a small stop (dot) between two major events holds (GG-T2804 owner sketch and refinement 2).
    /// Gather = a rare ingredient (mushrooms, biome materials); Grind = an XP spot; SetPiece = a fixed hand-made battle
    /// that must be won to pass and, once won, is a checkpoint.</summary>
    public enum RoadDotKind { Empty, Treasure, Gather, Grind, SideQuest, SetPiece }

    /// <summary>The kind of foe a dot's terrain leans an encounter toward (GG-T2819 draws the fight): Beasts in the wilds
    /// (forest, fen, cave), Brigands where people live or pass (farmstead, bridge, street), Restless at old places (ruin,
    /// shrine, standing stones), Mixed where anything comes to drink (ford, oasis).</summary>
    public enum RoadEncounterBias { Mixed, Beasts, Brigands, Restless }

    /// <summary>A major event: one entry of <see cref="Checkpoints.Entries"/>, in order.</summary>
    public sealed class RoadMajor
    {
        /// <summary>Its index in the merged entry list the road was built from (camps included).</summary>
        public int Index;
        public EntryDef Entry;
        /// <summary><see cref="Progression.EntryKey"/> of <see cref="Entry"/>.</summary>
        public string Key;
        public RoadNodeKind Kind;
        /// <summary>A Battle is a campaign stage of this many waves; 0 for any other kind.</summary>
        public int Waves;

        /// <summary>Reaching a Settlement is an automatic checkpoint; a Campsite is the camp checkpoint already placed.</summary>
        public bool IsCheckpoint => Kind == RoadNodeKind.Settlement || Kind == RoadNodeKind.Campsite;

        public override string ToString() => $"{Kind} {Key}";
    }

    /// <summary>A small stop on the chain between two major events.</summary>
    public sealed class RoadDot
    {
        /// <summary>Stable id "&lt;fromKey&gt;~&lt;index&gt;": fromKey is the content entry the chain leaves (see
        /// <see cref="RoadChain.FromKey"/>), so a camp placed or removed never renames a dot. Save keys visited/won dots by it.</summary>
        public string Id;
        /// <summary>Its position in its chain, 0 = the dot right after the major it leaves.</summary>
        public int Index;
        public RoadDotKind Kind;
        /// <summary>This dot may roll a random encounter (<see cref="RegionRoad.EncounterChance"/>); a SetPiece never does.</summary>
        public bool EncounterCapable;
        /// <summary>The place icon drawn on the dot's base circle (forest, ford, farmstead, ruin...), from the region's biome
        /// list (<see cref="RegionRoad.TerrainsOf"/>).</summary>
        public string Terrain;
        /// <summary>A '?' badge: a mystery or side-quest dot. Every SideQuest is one; some other dots are too.</summary>
        public bool Mystery;
        /// <summary>What an encounter here leans toward, from <see cref="Terrain"/> (<see cref="RegionRoad.BiasOf"/>).</summary>
        public RoadEncounterBias EncounterBias;
        /// <summary>Layout bend in [-1, 1]: negative left of the road's centre, positive right, so the chain winds.</summary>
        public float Bend;

        /// <summary>The caravan can camp here (a mini waypoint, costs a Camp Kit): any dot but a set-piece battle.</summary>
        public bool CanCamp => Kind != RoadDotKind.SetPiece;

        /// <summary>A set-piece battle, once won, locks in progress: a wipe after it returns the party here.</summary>
        public bool IsCheckpoint(bool won) => Kind == RoadDotKind.SetPiece && won;

        public override string ToString() => $"{Id} {Kind} {Terrain}{(Mystery ? " ?" : "")}{(EncounterCapable ? " (encounter)" : "")}";
    }

    /// <summary>The winding chain of dots that leads from one major event to the next.</summary>
    public sealed class RoadChain
    {
        /// <summary>The major this chain leaves (<see cref="RegionRoad.Majors"/>[i]) and the one it leads to ([i + 1]).</summary>
        public RoadMajor From, To;
        /// <summary>Key of the last content (non-camp) entry at or before <see cref="From"/>: the dots' seed and id prefix.</summary>
        public string FromKey;
        /// <summary>Empty when the chain only reaches a camp placed right after its entry, or leaves one at the region's start.</summary>
        public List<RoadDot> Dots = new List<RoadDot>();
    }

    /// <summary>GG-T2816 (GG-T2804): a region's road, derived from <see cref="Checkpoints.Entries"/>. Major nodes are the
    /// entries in order (Battle stage with waves, Settlement, Campsite, Conversation by <see cref="EntryKind"/>); each is
    /// joined to the next by a chain of <see cref="MinDots"/>-<see cref="MaxDots"/> small stops generated deterministically
    /// from a stable hash of the region id and the leaving entry's key (never <c>string.GetHashCode</c>, which varies per
    /// process). Rules as pure functions: walking a chain to its end unlocks the next major (<see cref="UnlocksNext"/>), a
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
        /// never on its first dot (stepping off a major never lands straight in a fixed fight).</summary>
        public const double SetPieceChainChance = 0.35;

        /// <summary>Chance a non-set-piece dot can hold a random encounter: occasional, not on every step (owner sketch).</summary>
        public const double EncounterDotChance = 0.3;

        /// <summary>Encounter odds on an encounter-capable dot: low on first visit, lower when walking back over it, and zero on
        /// the dot right after a wipe (no ambush while recovering).</summary>
        public const double FirstVisitEncounterChance = 0.25, RevisitEncounterChance = 0.08;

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
        public List<RoadMajor> Majors = new List<RoadMajor>();
        /// <summary>Chains[i] joins Majors[i] to Majors[i + 1] (one fewer than the majors). The first major has no chain before
        /// it: entering a region opens it straight away.</summary>
        public List<RoadChain> Chains = new List<RoadChain>();

        /// <summary>The road of region <paramref name="regionId"/> as the player sees it (camps merged); empty when unknown.</summary>
        public static RegionRoad Build(ContentDb c, SaveData s, string regionId)
        {
            var region = Progression.Region(c, regionId);
            return Build(regionId, region == null ? new List<EntryDef>() : Checkpoints.Entries(c, s, region));
        }

        /// <summary>The road over <paramref name="entries"/> (a region's merged list, in order). Pure and deterministic.</summary>
        public static RegionRoad Build(string regionId, IList<EntryDef> entries)
        {
            var road = new RegionRoad { RegionId = regionId ?? "" };
            if (entries == null) return road;
            foreach (var e in entries)
            {
                if (e == null) continue;
                road.Majors.Add(new RoadMajor
                {
                    Index = road.Majors.Count,
                    Entry = e,
                    Key = Progression.EntryKey(e),
                    Kind = NodeKind(e.Kind),
                    Waves = e.Kind == EntryKind.Stage ? ThemeDef.StageWaves : 0,
                });
            }
            string contentKey = "";
            for (int i = 0; i + 1 < road.Majors.Count; i++)
            {
                var from = road.Majors[i];
                var to = road.Majors[i + 1];
                if (from.Entry.Kind != EntryKind.Camp) contentKey = from.Key;
                var chain = new RoadChain { From = from, To = to, FromKey = contentKey };
                // The dots belong to the stretch between two content entries; a camp merged into it sits right after the entry
                // it follows, so the chain into a camp (or out of a start camp) is empty and the dots stay on the leg after it.
                if (to.Entry.Kind != EntryKind.Camp && contentKey.Length > 0)
                    chain.Dots = Dots(road.RegionId, contentKey);
                road.Chains.Add(chain);
            }
            return road;
        }

        /// <summary>The major event shown for an entry kind: a Stage is a Battle, a Settlement a Settlement, a Camp a
        /// Campsite, and every story beat (Dialogue, Crawl, Cutscene) a Conversation.</summary>
        public static RoadNodeKind NodeKind(EntryKind k)
        {
            switch (k)
            {
                case EntryKind.Stage: return RoadNodeKind.Battle;
                case EntryKind.Settlement: return RoadNodeKind.Settlement;
                case EntryKind.Camp: return RoadNodeKind.Campsite;
                default: return RoadNodeKind.Conversation;
            }
        }

        /// <summary>Dot id for the <paramref name="index"/>th dot after content entry <paramref name="fromKey"/>.</summary>
        public static string DotId(string fromKey, int index) => (fromKey ?? "") + "~" + index;

        /// <summary>The dot with <paramref name="id"/>, or null.</summary>
        public RoadDot Dot(string id)
        {
            foreach (var ch in Chains)
                foreach (var d in ch.Dots)
                    if (string.Equals(d.Id, id, StringComparison.OrdinalIgnoreCase)) return d;
            return null;
        }

        /// <summary>The chain that holds the dot with <paramref name="id"/>, or null.</summary>
        public RoadChain ChainOf(string id)
        {
            foreach (var ch in Chains)
                foreach (var d in ch.Dots)
                    if (string.Equals(d.Id, id, StringComparison.OrdinalIgnoreCase)) return ch;
            return null;
        }

        /// <summary>The chain of dots after the content entry keyed <paramref name="fromKey"/>, generated alone. Deterministic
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
                uint h = 2166136261;
                foreach (char ch in ((regionId ?? "") + "|" + (fromKey ?? "")).ToLowerInvariant())
                {
                    h ^= ch;
                    h *= 16777619;
                }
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

        /// <summary>The party can walk on past <paramref name="dot"/>: anything but an unwon set piece.</summary>
        public static bool CanPass(RoadDot dot, Func<string, bool> won) =>
            dot != null && (dot.Kind != RoadDotKind.SetPiece || (won != null && won(dot.Id)));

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

        /// <summary>Odds a random encounter springs when the party steps onto <paramref name="dot"/>: zero unless the dot is
        /// encounter-capable, zero on the dot right after a wipe, <see cref="FirstVisitEncounterChance"/> the first time,
        /// <see cref="RevisitEncounterChance"/> after.</summary>
        public static double EncounterChance(RoadDot dot, bool firstVisit, bool rightAfterWipe)
        {
            if (dot == null || !dot.EncounterCapable || dot.Kind == RoadDotKind.SetPiece || rightAfterWipe) return 0;
            return firstVisit ? FirstVisitEncounterChance : RevisitEncounterChance;
        }

        /// <summary>A roll in [0, 1) springs an encounter on <paramref name="dot"/> (see <see cref="EncounterChance"/>).</summary>
        public static bool RollsEncounter(RoadDot dot, bool firstVisit, bool rightAfterWipe, double roll) =>
            roll < EncounterChance(dot, firstVisit, rightAfterWipe);
    }
}
