using System;
using System.Collections.Generic;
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
    /// (the free camp on entering it: only the first entry stays open), and a wipe (<see cref="Wipe"/>) falls back to the
    /// region's checkpoint fully healed with the same re-lock, never across regions. A camp or a wipe heals HP only, up to the
    /// max HP true wounds leave (GG-T2685, <see cref="TrueWoundRules"/>); a settlement's rest also clears every true wound.
    /// Well Rested is settlement-Inn only (§34.5): a settlement's rest is a night at its Inn (GG-T2771,
    /// <see cref="CampRestService.InnNight"/>); a camp's never grants it.</summary>
    public static class Checkpoints
    {
        /// <summary>A Camping entry for the merged view: <paramref name="after"/> is the followed entry's
        /// <see cref="Progression.EntryKey"/> ("" = the region's start).</summary>
        public static EntryDef CampEntry(string after) => new EntryDef { Kind = EntryKind.Camp, Id = after ?? "" };

        private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        /// <summary>A camp is placed in <paramref name="regionId"/> after the entry keyed <paramref name="after"/>.</summary>
        public static bool HasCamp(SaveData s, string regionId, string after) =>
            s != null && s.Camps.Exists(x => x != null && Same(x.Region, regionId) && Same(x.After ?? "", after ?? ""));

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
                return string.IsNullOrEmpty(e.Id) ? -1 : region.Entries.FindIndex(x => Same(Progression.EntryKey(x), e.Id)) is int i && i >= 0 ? i : -2;
            int at = region.Entries.IndexOf(e);
            return at >= 0 ? at : region.Entries.FindIndex(x => Same(Progression.EntryKey(x), Progression.EntryKey(e)));
        }

        /// <summary>The content entry the party stands on: the furthest one passed (-1 = none yet, the region's start).</summary>
        public static int StandingOn(ContentDb c, SaveData s, ThemeDef region) =>
            region == null ? -1 : Math.Min(Progression.Frontier(c, s, region), region.Entries.Count) - 1;

        /// <summary>The entry at <paramref name="entry"/> has been passed (-1, the region's start, always has): a camp after it
        /// can be placed or rested at.</summary>
        private static bool Passed(ContentDb c, SaveData s, ThemeDef region, int entry) =>
            entry == -1 || (entry >= 0 && entry < region.Entries.Count && Progression.IsRegionOpen(c, s, region) && entry < Progression.Frontier(c, s, region));

        /// <summary>Places a Camping entry after content entry <paramref name="entry"/> (-1 = the region's start), which must
        /// already be passed. Returns true when a new camp was placed; false when one is already there or it can't be.</summary>
        public static bool Place(ContentDb c, SaveData s, string regionId, int entry)
        {
            var region = Progression.Region(c, regionId);
            if (s == null || region == null || !Passed(c, s, region, entry)) return false;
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
            if (s == null || region == null) return Result.Fail("Nowhere to camp");
            if (!Passed(c, s, region, entry)) return Result.Fail("Camp only where the party has reached");
            string after = entry < 0 ? "" : Progression.EntryKey(region.Entries[entry]);
            bool placed = !HasCamp(s, region.Id, after);
            if (placed)
            {
                if (CampKits.Count(s) <= 0) return Result.Fail("No Camp Kit");
                s.CampKitCount = CampKits.Count(s) - 1;
                TravelRules.MakeCamp(c, s, region.Id, entry);
            }
            var rest = Rest(c, s, region.Id, CampEntry(after));
            if (!rest.Ok) return rest;
            return Result.Success(placed ? "Camp made: the party is fully rested" : "The party rests at camp");
        }

        /// <summary>Rests at a Camping or Settlement entry of the region (free): every hero to max HP, the entry becomes the
        /// region's checkpoint, and every entry after it locks again except the very next one.</summary>
        public static Result Rest(ContentDb c, SaveData s, string regionId, EntryDef at)
        {
            var region = Progression.Region(c, regionId);
            if (s == null || region == null || at == null) return Result.Fail("Nowhere to rest");
            int anchor = Anchor(region, at);
            switch (at.Kind)
            {
                case EntryKind.Camp:
                    if (anchor < -1 || !HasCamp(s, region.Id, at.Id)) return Result.Fail("No camp here");
                    if (!Passed(c, s, region, anchor)) return Result.Fail("That camp is past the party");
                    break;
                case EntryKind.Settlement:
                    if (anchor < 0 || !Progression.IsEntryOpen(c, s, region, anchor)) return Result.Fail("The party hasn't reached it");
                    break;
                default:
                    return Result.Fail("Rest only at a camp or a settlement");
            }
            HealAll(s);
            if (at.Kind == EntryKind.Settlement)
            {
                TrueWoundRules.HealAll(s); // GG-T2685 (§34.5.6, §34.7): only a settlement heals true wounds
                CampRestService.InnNight(s); // GG-T2771 (§34.5): a night at the settlement Inn leaves the party Well Rested
            }
            TravelRules.MakeCamp(s);
            s.RegionCheckpoint[region.Id] = Progression.EntryKey(at);
            Progression.Relock(c, s, region.Id, anchor);
            return Result.Success("The party is fully rested");
        }

        /// <summary>GG-T2771: the Settlement entry the party is camped at in <paramref name="region"/> (off the road, the region's
        /// checkpoint is that settlement and it is the entry the party stands on), else null: there the hub's rest is a night
        /// at its Inn (<see cref="Rest"/>).</summary>
        public static EntryDef SettlementHere(ContentDb c, SaveData s, ThemeDef region)
        {
            if (s == null || region == null || TravelRules.OnTheRoad(s)) return null;
            if (!s.RegionCheckpoint.TryGetValue(region.Id, out var key)) return null;
            int at = StandingOn(c, s, region);
            if (at < 0 || at >= region.Entries.Count) return null;
            var e = region.Entries[at];
            return e != null && e.Kind == EntryKind.Settlement && Same(Progression.EntryKey(e), key) ? e : null;
        }

        /// <summary>Reaching a Settlement entry: it is seen (the entry below opens) and the party rests there, making it the
        /// new checkpoint.</summary>
        public static Result Arrive(ContentDb c, SaveData s, string regionId, int entry)
        {
            var region = Progression.Region(c, regionId);
            if (region == null || entry < 0 || entry >= region.Entries.Count || region.Entries[entry]?.Kind != EntryKind.Settlement)
                return Result.Fail("No settlement here");
            if (!Progression.IsEntryOpen(c, s, region, entry)) return Result.Fail("The party hasn't reached it");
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

        /// <summary>A party wipe in <paramref name="regionId"/>: back to the region's checkpoint, every hero fully healed, with
        /// the same re-lock. Only that region moves back.</summary>
        public static void Wipe(ContentDb c, SaveData s, string regionId)
        {
            var region = Progression.Region(c, regionId);
            if (s == null || region == null) return;
            HealAll(s);
            TravelRules.MakeCamp(s);
            Progression.Relock(c, s, region.Id, CheckpointAnchor(c, s, region));
        }

        /// <summary>Every hero on the roster to max HP (0 is full in the save).</summary>
        private static void HealAll(SaveData s)
        {
            foreach (var h in s.Roster) if (h != null) h.Hp = 0;
        }
    }
}
