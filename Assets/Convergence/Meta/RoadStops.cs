using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Meta
{
    /// <summary>GG-T2818: what one dot paid when the party reached it (<see cref="RoadStops.Reach"/>), for the UI to show.
    /// Everything here is already applied to the save.</summary>
    public sealed class RoadPayout
    {
        public string DotId;
        /// <summary>The dot's kind; <see cref="RoadDotKind.Empty"/> when it gave nothing this time (an empty dot, a SideQuest
        /// with nothing on offer, a region with no drop tables).</summary>
        public RoadDotKind Kind;
        public int Gold;
        public List<ItemCount> Items = new List<ItemCount>();
        /// <summary>GG-T3793: the region relic among <see cref="Items"/> (<see cref="ThemeDef.RoadRelics"/>), or null.</summary>
        public string Relic;
        /// <summary>XP each party hero got (a Grind dot).</summary>
        public int XpEach;
        /// <summary>(class id, level before, level after) for each hero the XP levelled up.</summary>
        public List<(string hero, int from, int to)> LevelUps = new List<(string, int, int)>();
        /// <summary>XP points each party hero found (a rare find, <see cref="RoadStops.SkillFindChance"/>; GG-T3638: was a skill
        /// point; GG-T3640: each hero's XP from its own level, <see cref="Formulas.XpForPoints"/>).</summary>
        public int FindPoints;
        /// <summary>A SideQuest dot's offer: a side-story meeting of the region (played with <see cref="SideStories.Begin"/>)...</summary>
        public DialogueDef Meeting;
        /// <summary>...or a request of the region whose hero is not met yet (met at its stage, <see cref="Requests.At"/>).</summary>
        public RequestDef Request;
        /// <summary>A Gather or Grind dot picked clean: it regrows after <see cref="RoadStops.RegrowSteps"/> more arrivals.</summary>
        public bool Regrowing;
        /// <summary>A Treasure or SideQuest dot whose one payout was already taken.</summary>
        public bool Taken;

        public bool IsEmpty => Gold == 0 && Items.Count == 0 && XpEach == 0 && FindPoints == 0 && Meeting == null && Request == null;
    }

    /// <summary>
    /// GG-T2818: what each road dot (<see cref="RoadDot"/>) gives when the party steps onto it. Every roll is deterministic
    /// per dot (a hash of the region, the dot id and what is rolled), so reloading never rerolls.
    /// <list type="bullet">
    /// <item>Treasure (once): gold and one item from one of the region's drop tables (its stages' foes'), plus the next of
    /// the region's relics still unfound (GG-T3793).</item>
    /// <item>Gather (repeatable): 1-2 of one of the region's crafting materials (<see cref="SettlementValidator.RegionMaterials"/>),
    /// plus 1 of its <see cref="ThemeDef.RoadGather"/> (GG-T3793: ark-tin on the Tithe Moors).</item>
    /// <item>Grind (repeatable): <see cref="GrindXp"/> XP to each party hero.</item>
    /// <item>SideQuest (once): offers a side-story meeting or an unmet request of the region; none on offer = Empty, and
    /// the dot can offer one on a later visit.</item>
    /// <item>Story, SetPiece: nothing here (the entry plays; the battle pays, GG-T2819). Empty: nothing.</item>
    /// </list>
    /// Repeat rule (owner, GG-T2804): Gather and Grind pay on every visit after a light cooldown: a dot that paid regrows
    /// once the party has arrived at <see cref="RegrowSteps"/> dots on this road since (<see cref="RoadSave.Steps"/>). Why
    /// steps, not time: the play-anywhere pillar wants no clock to wait out, and shuttling between two neighbouring dots
    /// pays only every other step, so walking on (other dots, fresh dots) always beats camping one dot and no single dot is
    /// the farm. Skill finds (owner, GG-T2829 owns the rates): a Treasure, a SideQuest offer or a Mystery dot rolls once,
    /// on its first payout, for a rare <see cref="SkillFindPoints"/> XP points to each party hero.
    /// </summary>
    public static class RoadStops
    {
        /// <summary>A chest beats one foe's purse: the table's coin roll times this.</summary>
        public const int TreasureCoinMultiplier = 3;
        /// <summary>The least gold a Treasure gives in the first region (GG-T3725: <see cref="TreasureFloor"/> scales it).</summary>
        public const int TreasureMinGold = 25;
        /// <summary>GG-T3725: how far above its region's floor a Treasure's own roll can lift it.</summary>
        public const float TreasureSpread = 0.4f;
        public const int GatherMin = 1, GatherMax = 2;
        /// <summary>Small next to a battle's XP: a top-up on the way, not a level.</summary>
        public const int GrindXp = 20;
        /// <summary>Dot arrivals on the same road before a Gather or Grind dot pays again.</summary>
        public const int RegrowSteps = 4;
        /// <summary>Chance a Treasure, a SideQuest offer or a Mystery dot holds a find (rolled once per dot).</summary>
        public const double SkillFindChance = 0.1;
        public const int SkillFindPoints = Formulas.FoundPoints;

        /// <summary>The party arrives at dot <paramref name="dotId"/> of <paramref name="regionId"/>'s road (call it after a
        /// successful <see cref="RegionRoad.Move"/> onto a dot): pays what it holds and records it. Not a dot = an empty payout.</summary>
        /// <summary>GG-T2974: the chance a plain space, on its first payout, turns up a wandering hero or a side-story meeting
        /// (what a SideQuest space always offers, <see cref="Offer"/>).</summary>
        public const double WandererChance = 0.12;

        public static RoadPayout Reach(ContentDb c, SaveData s, string regionId, string dotId)
        {
            var region = Progression.Region(c, regionId);
            if (s == null || region == null) return new RoadPayout { DotId = dotId };
            var dot = RegionRoad.Build(c, s, region.Id).Dot(dotId);
            return dot == null ? new RoadPayout { DotId = dotId } : Pay(c, s, region, dot);
        }

        /// <summary><see cref="Reach"/> for a dot already in hand.</summary>
        public static RoadPayout Pay(ContentDb c, SaveData s, ThemeDef region, RoadDot dot)
        {
            var p = new RoadPayout { DotId = dot?.Id, Kind = RoadDotKind.Empty };
            if (c == null || s == null || region == null || dot?.Id == null) return p;
            var st = RegionRoad.State(s, region.Id);
            st.Paid ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            st.Harvested ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            int step = ++st.Steps;
            bool firstPayout = !st.Paid.Contains(dot.Id);
            bool canFind = false;

            switch (dot.Kind)
            {
                case RoadDotKind.Treasure:
                    if (!firstPayout) { p.Taken = true; return p; }
                    p.Kind = RoadDotKind.Treasure;
                    Treasure(c, region, dot, p);
                    Relic(c, region, st, p);
                    s.Gold += p.Gold;
                    BalanceLog.GoldEarned(c, s, p.Gold, "road", dot.Id, region.Id);
                    foreach (var it in p.Items) s.AddItem(it.Item, it.Count);
                    st.Paid.Add(dot.Id);
                    canFind = true;
                    break;

                case RoadDotKind.SideQuest:
                    if (!firstPayout) { p.Taken = true; return p; }
                    if (!Offer(c, s, region, dot, p)) break; // nothing on offer: Empty, try again on a later visit
                    p.Kind = RoadDotKind.SideQuest;
                    st.Paid.Add(dot.Id);
                    canFind = true;
                    break;

                case RoadDotKind.Empty:
                    // GG-T2974: a quiet space may, once, turn up someone on the road: a wandering hero or a side story
                    if (!firstPayout || Roll(region.Id, dot.Id, "wanderer") >= WandererChance || !Offer(c, s, region, dot, p)) break;
                    p.Kind = RoadDotKind.SideQuest;
                    st.Paid.Add(dot.Id);
                    break;

                case RoadDotKind.Gather:
                case RoadDotKind.Grind:
                    if (st.Harvested.TryGetValue(dot.Id, out int last) && step - last < RegrowSteps) { p.Regrowing = true; break; }
                    bool paid = dot.Kind == RoadDotKind.Gather ? Gather(c, s, region, dot, last, p) : Grind(c, s, region.Id, p);
                    if (paid)
                    {
                        p.Kind = dot.Kind;
                        st.Harvested[dot.Id] = step;
                    }
                    break;
            }

            // A Mystery dot's find is its one-time payout (Gather and Grind ones keep their repeat harvests).
            if (dot.Mystery && dot.Kind != RoadDotKind.Story && dot.Kind != RoadDotKind.SetPiece && firstPayout)
            {
                st.Paid.Add(dot.Id);
                canFind = true;
            }
            if (canFind && firstPayout && Roll(region.Id, dot.Id, "skill") < SkillFindChance) Find(c, s, region.Id, p);
            return p;
        }

        /// <summary>GG-T2982: the name a quiet space goes by: one of its terrain's names (roadspots.json), picked by the dot;
        /// null when its terrain has none.</summary>
        public static string SpotName(ContentDb c, string regionId, RoadDot dot)
        {
            if (c == null || dot?.Terrain == null || !c.RoadSpots.TryGetValue(dot.Terrain, out var names) || names.Count == 0) return null;
            return names[Pick(regionId ?? "", dot.Id ?? "", "spot", names.Count)];
        }

        /// <summary>GG-T2982: the key in <see cref="RoadSave.Paid"/> marking a quiet space explored.</summary>
        public static string ExploredKey(string dotId) => "explore:" + dotId;

        /// <summary>GG-T2982: odds exploring a quiet space turns up a cache (coins and a region item) and an XP find; the
        /// rest is the view.</summary>
        public const double ExploreFindChance = 0.55, ExploreSkillChance = 0.15;

        /// <summary>GG-T2982 (owner: "places you can choose to explore, set up camp or ignore and move on"): the party looks
        /// around the quiet space it stands on, once: a small cache (<see cref="ExploreFindChance"/>), an XP find, or
        /// only the view. <see cref="RoadPayout.Taken"/> when it was explored already.</summary>
        public static RoadPayout Explore(ContentDb c, SaveData s, string regionId, string dotId)
        {
            var p = new RoadPayout { DotId = dotId, Kind = RoadDotKind.Empty };
            var region = Progression.Region(c, regionId);
            if (s == null || region == null || string.IsNullOrEmpty(dotId)) return p;
            var dot = RegionRoad.Build(c, s, region.Id).Dot(dotId);
            if (dot == null || dot.Kind != RoadDotKind.Empty) return p;
            var st = RegionRoad.State(s, region.Id);
            st.Paid ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!st.Paid.Add(ExploredKey(dot.Id))) { p.Taken = true; return p; }
            double roll = Roll(region.Id, dot.Id, "explore");
            if (roll < ExploreFindChance)
            {
                p.Kind = RoadDotKind.Treasure;
                Treasure(c, region, dot, p);
                p.Gold = Math.Max(1, p.Gold / 2); // a cache, not a chest
                s.Gold += p.Gold;
                BalanceLog.GoldEarned(c, s, p.Gold, "road", dot.Id, region.Id);
                foreach (var it in p.Items) s.AddItem(it.Item, it.Count);
            }
            else if (roll < ExploreFindChance + ExploreSkillChance) Find(c, s, region.Id, p);
            return p;
        }

        /// <summary>A deterministic roll in [0, 1) for <paramref name="what"/> at <paramref name="dotId"/>.</summary>
        public static double Roll(string regionId, string dotId, string what) =>
            RegionRoad.Seed(regionId, (dotId ?? "") + "#" + what) / 2147483648.0;

        private static int Pick(string regionId, string dotId, string what, int count) =>
            count <= 0 ? 0 : Math.Min(count - 1, (int)(Roll(regionId, dotId, what) * count));

        /// <summary>The region's drop tables (its stages' foes'), in id order.</summary>
        public static List<DropTableDef> RegionTables(ContentDb c, ThemeDef region)
        {
            var ids = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in region.Entries)
            {
                if (e == null || e.Kind != EntryKind.Stage || e.Id == null || !c.Stages.TryGetValue(e.Id, out var stage)) continue;
                foreach (var wave in stage.Waves)
                    foreach (var en in wave.Enemies)
                        if (en != null && c.TryClass(en.Class)?.DropTable is string t && c.DropTables.ContainsKey(t)) ids.Add(t);
            }
            return ids.Select(id => c.DropTables[id]).ToList();
        }

        /// <summary>GG-T3725: the least gold a Treasure gives in <paramref name="region"/>: <see cref="TreasureMinGold"/> times
        /// its place on the campaign's road (25 in the first region, 200 in the eighth). Foe tables carry no coins, so without
        /// this every region's chest paid the first one's 25 while prices and kill gold rose along the road.</summary>
        public static int TreasureFloor(ContentDb c, ThemeDef region) =>
            TreasureMinGold * (Math.Max(0, c.Campaign.Themes.FindIndex(t => IdMatch.SameNotNull(t?.Id, region?.Id))) + 1);

        private static void Treasure(ContentDb c, ThemeDef region, RoadDot dot, RoadPayout p)
        {
            var tables = RegionTables(c, region);
            int floor = TreasureFloor(c, region);
            if (tables.Count == 0) { p.Gold = floor; return; }
            var table = tables[Pick(region.Id, dot.Id, "table", tables.Count)];
            int lo = Math.Max(0, table.CoinsMin), hi = Math.Max(lo, table.CoinsMax);
            floor += Pick(region.Id, dot.Id, "gold", (int)(floor * TreasureSpread) + 1);
            p.Gold = Math.Max(floor, (lo + Pick(region.Id, dot.Id, "coins", hi - lo + 1)) * TreasureCoinMultiplier);
            var items = table.Entries.Where(e => e?.Item != null && c.Items.ContainsKey(e.Item)).ToList();
            if (items.Count == 0) return;
            var de = items[Pick(region.Id, dot.Id, "item", items.Count)];
            int min = Math.Max(1, de.Min), max = Math.Max(min, de.Max);
            p.Items.Add(new ItemCount { Item = de.Item, Count = min + Pick(region.Id, dot.Id, "count", max - min + 1) });
        }

        /// <summary>GG-T3793: the first of the region's relics this road hasn't turned up yet (kept in <see cref="RoadSave.Paid"/>,
        /// so selling one never brings it back).</summary>
        private static void Relic(ContentDb c, ThemeDef region, RoadSave st, RoadPayout p)
        {
            foreach (var id in region.RoadRelics)
            {
                if (id == null || !c.Items.ContainsKey(id) || !st.Paid.Add("relic:" + id)) continue;
                p.Relic = id;
                p.Items.Add(new ItemCount { Item = id, Count = 1 });
                return;
            }
        }

        /// <summary>One of the region's materials; <paramref name="harvest"/> (the step it last paid) varies each regrowth.</summary>
        private static bool Gather(ContentDb c, SaveData s, ThemeDef region, RoadDot dot, int harvest, RoadPayout p)
        {
            var materials = SettlementValidator.RegionMaterials(c, region).OrderBy(m => m, StringComparer.OrdinalIgnoreCase).ToList();
            if (materials.Count == 0) return false;
            string salt = "gather" + harvest;
            string item = materials[Pick(region.Id, dot.Id, salt, materials.Count)];
            int n = GatherMin + Pick(region.Id, dot.Id, salt + "n", GatherMax - GatherMin + 1);
            s.AddItem(item, n);
            p.Items.Add(new ItemCount { Item = item, Count = n });
            if (region.RoadGather != null && c.Items.ContainsKey(region.RoadGather))
            {
                s.AddItem(region.RoadGather, 1);
                p.Items.Add(new ItemCount { Item = region.RoadGather, Count = 1 });
            }
            return true;
        }

        /// <summary>GG-T3638: a find pays <see cref="SkillFindPoints"/> XP points to each party hero (it paid a skill point before
        /// the Skill Hex was cut), GG-T3640: each at its own level.</summary>
        private static void Find(ContentDb c, SaveData s, string regionId, RoadPayout p)
        {
            p.FindPoints = SkillFindPoints;
            foreach (var hid in s.Party)
            {
                if (!(s.Hero(hid) is HeroSave h)) continue;
                int xp = Formulas.XpForPoints(Progression.Level(h), SkillFindPoints);
                var (before, after) = BalanceLog.GrantXp(c, s, h, xp, xp, "find", regionId);
                if (after <= before) continue;
                int i = p.LevelUps.FindIndex(x => x.hero == h.ClassId); // a Mystery Grind dot levels a hero twice: one entry
                if (i < 0) p.LevelUps.Add((h.ClassId, before, after));
                else p.LevelUps[i] = (h.ClassId, p.LevelUps[i].from, after);
            }
        }

        private static bool Grind(ContentDb c, SaveData s, string regionId, RoadPayout p)
        {
            bool any = false;
            foreach (var hid in s.Party)
            {
                var h = s.Hero(hid);
                if (h == null) continue;
                any = true;
                var (before, after) = BalanceLog.GrantXp(c, s, h, GrindXp, GrindXp, "grind", regionId);
                if (after > before) p.LevelUps.Add((h.ClassId, before, after));
            }
            if (any) p.XpEach = GrindXp;
            return any;
        }

        /// <summary>What a SideQuest dot can offer now: the region's side-story meetings, then its requests whose hero is
        /// not owned and not met yet (a request's stage is one of the region's).</summary>
        private static bool Offer(ContentDb c, SaveData s, ThemeDef region, RoadDot dot, RoadPayout p)
        {
            var meetings = SideStories.Meetings(c, s, region.Id);
            // GG-T3793: a road meeting (no hero: the Hullpickers) is what the first side-quest space offers
            if (meetings.FirstOrDefault(m => m.Trigger.Id == null) is DialogueDef road) { p.Meeting = road; return true; }
            var stages = new HashSet<string>(region.Entries.Where(e => e?.Kind == EntryKind.Stage && e.Id != null).Select(e => e.Id),
                StringComparer.OrdinalIgnoreCase);
            var requests = c.Requests.Where(r => r?.Id != null && r.Entry != null && stages.Contains(r.Entry)
                && Requests.State(s, r) == RequestState.NotMet && s.Hero(r.Hero) == null).ToList();
            int n = meetings.Count + requests.Count;
            if (n == 0) return false;
            int i = Pick(region.Id, dot.Id, "offer", n);
            if (i < meetings.Count) p.Meeting = meetings[i];
            else p.Request = requests[i - meetings.Count];
            return true;
        }
    }
}
