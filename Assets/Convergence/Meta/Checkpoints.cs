using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>GG-T2675 (BIBLE §34.4): camps and settlements are checkpoints. Making camp places a Camping entry
    /// (<see cref="EntryKind.Camp"/>) on the region's list after the entry the party stands on (<see cref="SaveData.Camps"/>),
    /// merged into the region's view by <see cref="Entries"/>. <see cref="Rest"/> at a Camping or Settlement entry heals every
    /// hero to max HP, makes it the region's checkpoint (<see cref="SaveData.RegionCheckpoint"/>) and re-locks every entry
    /// after it except the very next one (<see cref="Progression.Relock"/>); everything else (XP, levels, party and
    /// recruits, gold, items, materials, quest progress, what was ever cleared or seen) is kept. Reaching a settlement rests
    /// there (<see cref="Arrive"/>). Owner rules (§34.3.5, §34.4.4): resting again at a camp already placed, or at a
    /// settlement, is free; only placing a new camp spends a Camp Kit. Before any camp in a region its start is the checkpoint
    /// (the free camp on entering it: only the first entry stays open). A wipe (<see cref="Wipe"/>) heals nothing, re-locks
    /// nothing and never sends the party back to a checkpoint; it costs only that fight (GG-T2981). A camp heals HP only, up to
    /// the max HP true wounds leave (GG-T2685, <see cref="TrueWoundRules"/>); a settlement's rest also clears every true wound.
    /// Well Rested is settlement-Inn only (§34.5): a rest at a settlement with an Inn (<see cref="HasInn"/>) is a night there
    /// (GG-T2771, <see cref="CampRestService.InnNight"/>); a camp's never grants it.</summary>
    public static class Checkpoints
    {
        /// <summary>The line every rest's message starts with; a settlement's adds the wounds healed and what was restocked
        /// after it (a settlement Inn night swaps this lead for its own, HubScreen).</summary>
        public static string RestedLine(ContentDb c) => c.Ui("result/the-party-is-fully-rested");

        /// <summary>A Camping entry for the merged view: <paramref name="after"/> is the followed entry's
        /// <see cref="Progression.EntryKey"/> ("" = the region's start).</summary>
        public static EntryDef CampEntry(string after) => new EntryDef { Kind = EntryKind.Camp, Id = after ?? "" };


        /// <summary>A camp is placed in <paramref name="regionId"/> after the entry keyed <paramref name="after"/>.</summary>
        public static bool HasCamp(SaveData s, string regionId, string after) =>
            s != null && s.Camps.Exists(x => x != null && IdMatch.Same(x.Region, regionId) && IdMatch.Same(x.After ?? "", after ?? ""));

        /// <summary>The region's list as the player sees it: its content entries with every camp placed in it inserted right
        /// after the entry it follows (a camp at the region's start comes first).</summary>
        public static List<EntryDef> Entries(ContentDb c, SaveData s, ThemeDef region)
        {
            var list = new List<EntryDef>();
            if (region == null) return list;
            if (HasCamp(s, region.Id, "")) list.Add(CampEntry(""));
            foreach (var e in region.Entries)
            {
                list.Add(e);
                var key = Progression.EntryKey(e);
                if (key != null && HasCamp(s, region.Id, key)) list.Add(CampEntry(key));
            }
            return list;
        }

        /// <summary>The content index (into <see cref="ThemeDef.Entries"/>) a view entry checkpoints at: a camp, the entry it
        /// follows (-1 = the region's start); any other entry, its own index. -2 when it is not in the region.</summary>
        public static int Anchor(ThemeDef region, EntryDef e)
        {
            if (region == null || e == null) return -2;
            if (e.Kind == EntryKind.Camp)
                return string.IsNullOrEmpty(e.Id) ? -1 : region.Entries.FindIndex(x => IdMatch.Same(Progression.EntryKey(x), e.Id)) is int i && i >= 0 ? i : -2;
            int at = region.Entries.IndexOf(e);
            return at >= 0 ? at : region.Entries.FindIndex(x => IdMatch.Same(Progression.EntryKey(x), Progression.EntryKey(e)));
        }

        /// <summary>The content entry the party stands on: the furthest one passed (-1 = none yet, the region's start).</summary>
        public static int StandingOn(ContentDb c, SaveData s, ThemeDef region) =>
            region == null ? -1 : Math.Min(Progression.Frontier(c, s, region), region.Entries.Count) - 1;

        /// <summary>Places a Camping entry after content entry <paramref name="entry"/> (-1 = the region's start), which must
        /// already be passed. Returns true when a new camp was placed; false when one is already there or it can't be.</summary>
        public static bool Place(ContentDb c, SaveData s, string regionId, int entry)
        {
            var region = Progression.Region(c, regionId);
            if (s == null || region == null || !Progression.IsPassed(c, s, region, entry)) return false;
            string after = entry < 0 ? "" : Progression.EntryKey(region.Entries[entry]);
            if (HasCamp(s, region.Id, after)) return false;
            s.Camps.Add(new PlacedCamp { Region = region.Id, After = after });
            return true;
        }

        /// <summary>Makes camp after content entry <paramref name="entry"/> and rests there. A camp already placed there is a
        /// free rest; a new one spends a Camp Kit (fails with none). A kit spent just before a settlement is the player's
        /// call (§34.3.6): the camp is placed all the same.</summary>
        public static Result MakeCamp(ContentDb c, SaveData s, string regionId, int entry)
        {
            var region = Progression.Region(c, regionId);
            if (s == null || region == null) return Result.Fail(c.Ui("result/nowhere-to-camp"));
            if (!Progression.IsPassed(c, s, region, entry)) return Result.Fail(c.Ui("result/camp-only-where-the-party-has-reached"));
            string after = entry < 0 ? "" : Progression.EntryKey(region.Entries[entry]);
            bool placed = !HasCamp(s, region.Id, after);
            if (placed)
            {
                if (CampKits.Count(s) <= 0) return Result.Fail(c.Ui("result/no-camp-kit"));
                s.CampKitCount = CampKits.Count(s) - 1;
                TravelRules.MakeCamp(c, s, region.Id, entry);
            }
            var rest = Rest(c, s, region.Id, CampEntry(after), out _, placed);
            if (!rest.Ok) return rest;
            return Result.Success(c.Ui(placed ? "result/camp-made-fully-rested" : "result/the-party-rests-at-camp"));
        }

        /// <summary>Rests at a Camping or Settlement entry of the region (free): every hero to max HP, the entry becomes the
        /// region's checkpoint, and every entry after it locks again except the very next one. A settlement only where the
        /// party stands (GG-T3768, <see cref="StandsAt"/>).</summary>
        public static Result Rest(ContentDb c, SaveData s, string regionId, EntryDef at) => Rest(c, s, regionId, at, out _);

        /// <summary><see cref="Rest(ContentDb, SaveData, string, EntryDef)"/> that also gives what the rest said after the
        /// rested line (the true wounds healed, what was restocked; "" when nothing), so a caller with its own lead composes
        /// the message with <see cref="RestedMessage"/> (HubScreen's Inn night).</summary>
        public static Result Rest(ContentDb c, SaveData s, string regionId, EntryDef at, out string news) =>
            Rest(c, s, regionId, at, out news, false);

        /// <summary>GG-T3472: the rest, with <paramref name="campMade"/> (a new camp placed, a Camp Kit spent) for the balance
        /// <c>camp.rest</c>.</summary>
        private static Result Rest(ContentDb c, SaveData s, string regionId, EntryDef at, out string news, bool campMade)
        {
            news = "";
            var region = Progression.Region(c, regionId);
            if (s == null || region == null || at == null) return Result.Fail(c.Ui("result/nowhere-to-rest"));
            int anchor = Anchor(region, at);
            switch (at.Kind)
            {
                case EntryKind.Camp:
                    if (anchor < -1 || !HasCamp(s, region.Id, at.Id)) return Result.Fail(c.Ui("result/no-camp-here"));
                    if (!Progression.IsPassed(c, s, region, anchor)) return Result.Fail(c.Ui("result/that-camp-is-past-the-party"));
                    break;
                case EntryKind.Settlement:
                    if (anchor < 0 || !Progression.IsEntryOpen(c, s, region, anchor)) return Result.Fail(c.Ui("result/the-party-hasnt-reached-it"));
                    if (!StandsAt(c, s, region, anchor)) return Result.Fail(c.Ui("result/walk-there-to-rest"));
                    break;
                default:
                    return Result.Fail(c.Ui("result/rest-only-at-a-camp-or-a-settlement"));
            }
            int hpHealed = BalanceLog.PartyMissingHp(c, s);
            bool ate = HealAll(s, eat: !HasInn(c, at)); // an Inn serves its own meal (CampRestService.InnNight)
            string healed = null;
            int woundsHealed = 0;
            bool wellRested = false;
            if (at.Kind == EntryKind.Settlement)
            {
                // GG-T2685 (§34.5.6, §34.7): only a settlement heals true wounds; GG-T2687: the arrival names them
                var wounds = TrueWoundRules.HealAll(s);
                woundsHealed = wounds.Sum(w => w.Wounds);
                healed = TrueWoundRules.HealedLine(c, s, wounds);
                wellRested = HasInn(c, at) && CampRestService.InnNight(s); // GG-T2771 (§34.5): a night at the settlement Inn leaves the party Well Rested
                ate = ate || wellRested; // the Inn serves the chosen meal
            }
            TravelRules.MakeCamp(s);
            s.RegionCheckpoint[region.Id] = Progression.EntryKey(at);
            int relocked = BalanceLog.Enabled ? RelockCount(c, s, region, anchor) : 0;
            Progression.Relock(c, s, region.Id, anchor);
            BalanceLog.CampRest(c, s, region.Id, at.Kind == EntryKind.Settlement ? "settlement" : "camp", Progression.EntryKey(at),
                campMade, hpHealed, woundsHealed, wellRested, relocked, ate); // GG-T3472
            // GG-T2839: the road follows the rest: the party stands on the rested entry's spot, now the road's checkpoint.
            if (RoadPosition(RegionRoad.Build(c, s, region.Id), Progression.EntryKey(at)) is string pos)
            {
                var st = RegionRoad.State(s, region.Id);
                st.At = pos;
                st.Checkpoint = pos;
            }
            // GG-T2681 (§34.5.4): reaching a settlement restocks its regional materials into the caravan vendors.
            string arrived = at.Kind == EntryKind.Settlement ? Restock.ArrivedLine(c, Restock.Visit(c, s, at.Id)) : null;
            news = string.Join(" ", new[] { healed, arrived == null ? null : arrived.TrimEnd('.') + "." }.Where(x => x != null));
            return Result.Success(RestedMessage(c, RestedLine(c), news));
        }

        /// <summary>A rest's message: the <paramref name="rested"/> lead, then the <paramref name="news"/> when there is any.</summary>
        public static string RestedMessage(ContentDb c, string rested, string news) =>
            string.IsNullOrEmpty(news) ? rested : c.Ui("result/rested-news", ("rested", rested), ("news", news));

        // GG-T2839: road checkpoints. A won set piece (no heal), a camp made on a dot, a Settlement reached and an entry camp
        // rested at all set RoadSave.Checkpoint.

        /// <summary>The road position (<see cref="RegionRoad.Positions"/>) of a checkpoint entry key: a Camping key
        /// ("Camp:&lt;after&gt;") is the dot or major that camp marks (<see cref="RoadDot.Camp"/>, <see cref="RoadMajor.Camp"/>);
        /// any other key (a Settlement's) is the position of that id. null when the road has no such spot.</summary>
        public static string RoadPosition(RegionRoad road, string entryKey)
        {
            if (road == null || string.IsNullOrEmpty(entryKey)) return null;
            const string camp = "Camp:";
            if (entryKey.StartsWith(camp, StringComparison.OrdinalIgnoreCase))
            {
                string after = entryKey.Substring(camp.Length);
                foreach (var ch in road.AllChains)
                    foreach (var d in ch.Dots)
                        if (d.Camp != null && IdMatch.Same(d.Camp.Id ?? "", after)) return d.Id;
                var m = road.Majors.Find(x => x.Camp != null && IdMatch.Same(x.Camp.Id ?? "", after));
                return m?.Key;
            }
            return road.PositionIndex(entryKey) >= 0 ? road.Positions()[road.PositionIndex(entryKey)] : null;
        }

        /// <summary>GG-T2960: the road position a wipe in <paramref name="region"/> brings the party back to, as
        /// <see cref="Wipe"/> picks it: the road's checkpoint (<see cref="RoadSave.Checkpoint"/>) while it is still on the
        /// road, else the region checkpoint entry's spot (<see cref="RoadPosition"/>). null when there is none (the start).</summary>
        public static string RoadCheckpoint(ContentDb c, SaveData s, ThemeDef region, RegionRoad road = null)
        {
            if (s == null || region == null) return null;
            road = road ?? RegionRoad.Build(c, s, region.Id);
            if (road == null) return null;
            var st = RegionRoad.State(s, region.Id);
            if (!string.IsNullOrEmpty(st.Checkpoint) && road.PositionIndex(st.Checkpoint) >= 0)
                return road.Positions()[road.PositionIndex(st.Checkpoint)];
            return s.RegionCheckpoint.TryGetValue(region.Id, out var key) ? RoadPosition(road, key) : null;
        }

        /// <summary>The content index (for <see cref="Progression.Relock"/>) a road position checkpoints at: a Settlement, its
        /// entry; a Battle with a camp on it, that camp's <see cref="Anchor"/>; a story dot, its entry; a generated dot, the
        /// entry of the major its chain leaves (-1 on the approach). -1 for the start or an unknown spot.</summary>
        public static int RoadAnchor(ThemeDef region, RegionRoad road, string id)
        {
            if (region == null || road == null || string.IsNullOrEmpty(id)) return -1;
            int at;
            var major = road.Major(id);
            if (major != null)
                at = major.Kind == RoadNodeKind.Battle && major.Camp != null ? Anchor(region, major.Camp) : Anchor(region, major.Entry);
            else if (road.Dot(id) is RoadDot dot)
            {
                if (dot.Kind == RoadDotKind.Story && dot.Entry != null) at = Anchor(region, dot.Entry);
                else
                {
                    var chain = road.ChainOf(dot.Id);
                    at = chain?.From == null ? -1 : Anchor(region, chain.From.Entry);
                }
            }
            else return -1;
            return at < -1 ? -1 : at;
        }

        /// <summary>A set piece won on dot <paramref name="dotId"/>: it is won and visited and becomes the road's checkpoint.
        /// No heal (owner rule): the party walks on with its wounds.</summary>
        public static Result WinSetPiece(ContentDb c, SaveData s, string regionId, string dotId)
        {
            var region = Progression.Region(c, regionId);
            if (s == null || region == null) return Result.Fail(c.Ui("result/no-road-here"));
            var dot = RegionRoad.Build(c, s, region.Id).Dot(dotId);
            if (dot == null || dot.Kind != RoadDotKind.SetPiece) return Result.Fail(c.Ui("result/no-set-piece-here"));
            var st = RegionRoad.State(s, region.Id);
            st.Won.Add(dot.Id);
            st.Visited.Add(dot.Id);
            st.Checkpoint = dot.Id;
            return Result.Success("");
        }

        /// <summary>Makes camp on the road dot <paramref name="dotId"/>, where the party must stand. Free when the dot is the
        /// road's camp or checkpoint already, or an entry camp marks it; otherwise the dot must allow it
        /// (<see cref="RoadDot.CanCamp"/>, never a set piece) and a Camp Kit is spent, the dot becoming the road's camp
        /// (<see cref="RoadSave.Camp"/>). Then every hero to max HP, off the road, the dot is the checkpoint and the region
        /// re-locks after it (<see cref="RoadAnchor"/>). Never Well Rested (settlement Inn only).</summary>
        public static Result MakeCampOnDot(ContentDb c, SaveData s, string regionId, string dotId)
        {
            var region = Progression.Region(c, regionId);
            if (s == null || region == null) return Result.Fail(c.Ui("result/nowhere-to-camp"));
            var road = RegionRoad.Build(c, s, region.Id);
            var dot = road.Dot(dotId);
            var st = RegionRoad.State(s, region.Id);
            if (dot == null || !IdMatch.Same(st.At ?? "", dot.Id)) return Result.Fail(c.Ui("result/camp-only-where-the-party-stands"));
            bool free = IdMatch.Same(st.Camp ?? "", dot.Id) || IdMatch.Same(st.Checkpoint ?? "", dot.Id) || dot.HasCamp;
            if (!free)
            {
                if (!dot.CanCamp) return Result.Fail(c.Ui("result/no-room-to-camp-here"));
                if (CampKits.Count(s) <= 0) return Result.Fail(c.Ui("result/no-camp-kit"));
                s.CampKitCount = CampKits.Count(s) - 1;
                st.Camp = dot.Id;
            }
            int hpHealed = BalanceLog.PartyMissingHp(c, s);
            bool ate = HealAll(s);
            TravelRules.MakeCamp(s);
            st.Checkpoint = dot.Id;
            int anchor = RoadAnchor(region, road, dot.Id);
            int relocked = BalanceLog.Enabled ? RelockCount(c, s, region, anchor) : 0;
            Progression.Relock(c, s, region.Id, anchor);
            BalanceLog.CampRest(c, s, region.Id, "camp", dot.Id, !free, hpHealed, 0, false, relocked, ate); // GG-T3472
            return Result.Success(c.Ui(free ? "result/the-party-rests-at-camp" : "result/camp-made-fully-rested"));
        }

        /// <summary>GG-T2771: the Settlement entry the party is camped at in <paramref name="region"/> (off the road, the region's
        /// checkpoint is that settlement, it is the last entry passed and the party stands there, <see cref="StandsAt"/>), else null: there the hub's rest is a night
        /// at its Inn (<see cref="Rest"/>).</summary>
        public static EntryDef SettlementHere(ContentDb c, SaveData s, ThemeDef region)
        {
            if (s == null || region == null || TravelRules.OnTheRoad(s)) return null;
            if (!s.RegionCheckpoint.TryGetValue(region.Id, out var key)) return null;
            int at = StandingOn(c, s, region);
            if (at < 0 || at >= region.Entries.Count) return null;
            var e = region.Entries[at];
            return e != null && e.Kind == EntryKind.Settlement && IdMatch.Same(Progression.EntryKey(e), key) && StandsAt(c, s, region, at) ? e : null;
        }

        /// <summary>GG-T3721: whether <paramref name="at"/> is a settlement with an Inn (<see cref="SettlementDef.Inn"/>): only
        /// there is a rest a night at the Inn.</summary>
        public static bool HasInn(ContentDb c, EntryDef at) =>
            at != null && at.Kind == EntryKind.Settlement && !(at.Id != null && c.Settlements.TryGetValue(at.Id, out var town) && town != null && !town.Inn);

        /// <summary>GG-T3721: whether a rest where the party stands in <paramref name="region"/> costs no Camp Kit: a settlement
        /// it is camped at, a camp already made there, the road's checkpoint, or the region's start. Being off the road
        /// (<see cref="SaveData.Camped"/>, set when the results return to the caravan) is not a camp. With no region there
        /// is no road to stand on, so off the road is enough.</summary>
        public static bool RestIsFree(ContentDb c, SaveData s, ThemeDef region)
        {
            if (s == null) return false;
            if (region == null) return !TravelRules.OnTheRoad(s);
            if (SettlementHere(c, s, region) != null) return true;
            int standing = StandingOn(c, s, region);
            if (HasCamp(s, region.Id, standing < 0 ? "" : Progression.EntryKey(region.Entries[standing]))) return true;
            var st = RegionRoad.State(s, region.Id);
            if (string.IsNullOrEmpty(st.At)) return standing < 0;
            if (IdMatch.Same(st.At, st.Checkpoint ?? "") || IdMatch.Same(st.At, st.Camp ?? "")) return true;
            var road = RegionRoad.Build(c, s, region.Id);
            return road.Dot(st.At)?.HasCamp == true || road.Major(st.At)?.Camp != null;
        }

        /// <summary>GG-T3768 (§34.10 item 2): whether the party stands at content entry <paramref name="entry"/>, a settlement:
        /// its road position (<see cref="RoadSave.At"/>) is that entry's. A party with no place on this road, never having
        /// walked it (a save that only launched from the bars) or standing on a spot the road no longer has, stands where its
        /// progress is instead: at the settlement it would reach next, or the last one it passed with no battle or settlement
        /// passed since. So no save is shut out of a settlement it could enter.</summary>
        public static bool StandsAt(ContentDb c, SaveData s, ThemeDef region, int entry)
        {
            if (s == null || region == null || entry < 0 || entry >= region.Entries.Count) return false;
            var road = RegionRoad.Build(c, s, region.Id);
            var st = RegionRoad.State(s, region.Id);
            string key = Progression.EntryKey(region.Entries[entry]);
            bool walked = !string.IsNullOrEmpty(st.At) || st.Steps > 0 || st.Visited.Count > 0;
            if (walked && road.PositionIndex(st.At) != -2 && road.PositionIndex(key) >= 0) return IdMatch.Same(st.At ?? "", key);
            int standing = StandingOn(c, s, region);
            if (entry > standing) return entry == standing + 1;
            for (int i = entry + 1; i <= standing; i++)
                if (region.Entries[i]?.Kind == EntryKind.Stage || region.Entries[i]?.Kind == EntryKind.Settlement) return false;
            return true;
        }

        /// <summary>Reaching a Settlement entry, where the party must stand (<see cref="StandsAt"/>): it is seen (the entry
        /// below opens) and the party rests there, making it the new checkpoint.</summary>
        public static Result Arrive(ContentDb c, SaveData s, string regionId, int entry)
        {
            var region = Progression.Region(c, regionId);
            if (region == null || entry < 0 || entry >= region.Entries.Count || region.Entries[entry]?.Kind != EntryKind.Settlement)
                return Result.Fail(c.Ui("result/no-settlement-here"));
            if (!Progression.IsEntryOpen(c, s, region, entry)) return Result.Fail(c.Ui("result/the-party-hasnt-reached-it"));
            if (!StandsAt(c, s, region, entry)) return Result.Fail(c.Ui("result/walk-there-to-rest"));
            Progression.MarkSeen(c, s, region.Id, entry);
            return Rest(c, s, region.Id, region.Entries[entry]);
        }

        /// <summary>The content index the region's checkpoint anchors at: its last camp or settlement rested at, else -1 (the
        /// region's start, its free camp).</summary>
        public static int CheckpointAnchor(ContentDb c, SaveData s, ThemeDef region)
        {
            if (s == null || region == null || !s.RegionCheckpoint.TryGetValue(region.Id, out var key) || string.IsNullOrEmpty(key)) return -1;
            int sep = key.IndexOf(':');
            if (sep < 0 || !Enum.TryParse<EntryKind>(key.Substring(0, sep), out var kind)) return -1;
            int at = Anchor(region, new EntryDef { Kind = kind, Id = key.Substring(sep + 1) });
            return at < -1 ? -1 : at;
        }

        /// <summary>GG-T2981 (owner, GG-T2978: "everything is saved after a battle is won so you never lose any more progression
        /// than what you had at the beginning of a fight"): a party wipe in <paramref name="regionId"/> costs only that fight.
        /// Nothing is relocked and the party is not sent back to a camp; its HP stays what the save held when the fight began
        /// (a fight writes HP only when it is won or left), and heroes down at the end still take their true wounds. A party
        /// that fell on a stage's own space steps back one space, so the stage is fought again by walking onto it. Returns
        /// whether it stepped back (GG-T3472: the balance <c>wipe</c>'s <c>steppedBack</c>).</summary>
        public static bool Wipe(ContentDb c, SaveData s, string regionId)
        {
            var region = Progression.Region(c, regionId);
            if (s == null || region == null) return false;
            var road = RegionRoad.Build(c, s, region.Id);
            var st = RegionRoad.State(s, region.Id);
            if (road.Major(st.At) is RoadMajor m && m.Kind == RoadNodeKind.Battle)
            {
                int i = road.PositionIndex(st.At);
                st.At = i > 0 ? road.Positions()[i - 1] : "";
                return true;
            }
            return false;
        }

        /// <summary>GG-T2677: how many of the region's entries a rest anchored at content index <paramref name="anchor"/>
        /// (<see cref="Anchor"/>) would lock again: open now, locked after its <see cref="Progression.Relock"/>. The save is
        /// left as it was.</summary>
        public static int RelockCount(ContentDb c, SaveData s, ThemeDef region, int anchor)
        {
            if (s == null || region == null || anchor < -1) return 0;
            int before = OpenCount(c, s, region);
            bool had = s.RegionReach.TryGetValue(region.Id, out var old);
            Progression.Relock(c, s, region.Id, anchor);
            int after = OpenCount(c, s, region);
            if (had) s.RegionReach[region.Id] = old;
            else s.RegionReach.Remove(region.Id);
            return Math.Max(0, before - after);
        }

        private static int OpenCount(ContentDb c, SaveData s, ThemeDef region) =>
            Math.Min(Progression.Frontier(c, s, region) + 1, region.Entries.Count);

        /// <summary>Every hero on the roster to max HP (0 is full in the save).</summary>
        /// <summary>Returns whether the party ate a camp meal.</summary>
        private static bool HealAll(SaveData s, bool eat = true)
        {
            // GG-T2983: a camp rest feeds the party its chosen meal when the Food allows
            int cost = Convergence.Core.World.CampRest.MealCost(s.Party.Count);
            bool ate = eat && s.Food >= cost;
            if (ate) { s.Food -= cost; Meals.Ate(s); }
            s.HealRoster();
            // GG-T2980: a rest at a camp or settlement brings every road's foes back to their starting odds
            foreach (var road in s.Roads.Values) road?.Quelled?.Clear();
            return ate;
        }
    }
}
