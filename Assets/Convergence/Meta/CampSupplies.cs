using System;
using Convergence.Core;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>
    /// GG-T2616 (BIBLE §34.3): Camp Kits, the scarce resource that places a camp. Held on <see cref="SaveData.CampKitCount"/>,
    /// at most <see cref="Cap"/>. Earned three ways only (owner 2026-12-09): a milestone on the first clear of every
    /// <see cref="MilestoneEvery"/>th stage of a region, one free on entering a region, and a rare drop
    /// (<see cref="ReplayDropChance"/>) on replaying a cleared stage. Placing a new camp spends one and fully heals the party;
    /// resting again at the camp already made is free. Never a soft lock: a wipe falls back to camp healed and a retreat
    /// keeps the party at no less than <see cref="RetreatFloor"/> of max HP, kit or no kit.
    /// </summary>
    public static class CampKits
    {
        /// <summary>Kits held at most (§34.3.3).</summary>
        public const int Cap = 3;
        /// <summary>A region's every 5th stage cleared pays a kit: 2 per 10-stage region (GG-T2728).</summary>
        public const int MilestoneEvery = 5;
        /// <summary>Chance a replayed clear drops a kit: rare, about one in eight replays (BIBLE §34.3).</summary>
        public const float ReplayDropChance = 0.125f;
        /// <summary>Kits an older save (before v35) starts with: one, so a returning player can camp once at once (BIBLE §34.3).</summary>
        public const int MigratedStart = 1;
        /// <summary>A voluntary retreat leaves each party hero at no less than this share of max HP (§34.3.4).</summary>
        public const float RetreatFloor = 0.25f;

        public static int Count(SaveData s) => s == null ? 0 : Math.Max(0, Math.Min(Cap, s.CampKitCount));

        /// <summary>Adds up to <paramref name="n"/> kits, never past <see cref="Cap"/>. Returns the kits actually gained.</summary>
        public static int Earn(SaveData s, int n = 1)
        {
            if (s == null || n <= 0) return 0;
            int before = Count(s);
            s.CampKitCount = Math.Min(Cap, before + n);
            return s.CampKitCount - before;
        }

        /// <summary>Pays an earn keyed by <paramref name="key"/> once ever. Returns the kits gained.</summary>
        private static int EarnOnce(SaveData s, string key)
        {
            s.CampKitsEarned ??= new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            return s.CampKitsEarned.Add(key) ? Earn(s) : 0;
        }

        /// <summary>The free camp on entering a region: one kit, the first time only. Returns the kits gained.</summary>
        public static int EnterRegion(SaveData s, string regionId)
        {
            if (s == null || string.IsNullOrEmpty(regionId)) return 0;
            return EarnOnce(s, "region:" + regionId);
        }

        /// <summary>Whether <paramref name="stageId"/> is a milestone stage: every <see cref="MilestoneEvery"/>th of its region.</summary>
        public static bool IsMilestone(ContentDb c, string stageId)
        {
            var region = c?.ThemeOf(stageId);
            if (region == null) return false;
            int i = -1;
            for (int k = 0; k < region.Stages.Count && i < 0; k++) if (string.Equals(region.Stages[k], stageId, StringComparison.OrdinalIgnoreCase)) i = k;
            return i >= 0 && (i + 1) % MilestoneEvery == 0;
        }

        /// <summary>A stage won (after <see cref="SaveData.ClearedStages"/> records it): entering its region pays the free
        /// kit, a first clear of a milestone stage pays one, and a replay may drop one. Returns the kits gained.</summary>
        public static int AfterVictory(ContentDb c, SaveData s, string stageId, bool firstClear)
        {
            var region = c?.ThemeOf(stageId);
            if (s == null || region == null) return 0;
            int gained = EnterRegion(s, region.Id);
            if (firstClear) return gained + (IsMilestone(c, stageId) ? EarnOnce(s, "milestone:" + stageId) : 0);
            return gained + (RollReplayDrop(s, stageId) ? Earn(s) : 0);
        }

        /// <summary>One replay drop roll, seeded from <see cref="SaveData.CampKitRolls"/> so a save replays it identically.</summary>
        public static bool RollReplayDrop(SaveData s, string stageId)
        {
            int hash = 17;
            foreach (char ch in stageId ?? "") hash = unchecked(hash * 31 + char.ToLowerInvariant(ch));
            var rng = new Rng(unchecked(s.CampKitRolls * 7919 + 104729 + hash));
            s.CampKitRolls++;
            return rng.Chance(ReplayDropChance);
        }

        /// <summary>Makes camp: at a camp already made it is a free rest; otherwise it spends one kit, or fails with none.
        /// Either way the party wakes at full HP. Wounds that lower max HP and Well Rested are settlement-only (§34.5),
        /// not touched here.</summary>
        public static Result MakeCamp(SaveData s)
        {
            if (s == null) return Result.Fail("Nowhere to camp");
            bool placed = TravelRules.OnTheRoad(s);
            if (placed)
            {
                if (Count(s) <= 0) return Result.Fail("No Camp Kit");
                s.CampKitCount = Count(s) - 1;
                TravelRules.MakeCamp(s);
            }
            foreach (var id in s.Party) { var h = s.Hero(id); if (h != null) h.Hp = 0; }
            return Result.Success(placed ? "Camp made: the party is fully rested" : "The party rests at camp");
        }

        /// <summary>A voluntary retreat's floor: each party hero below <see cref="RetreatFloor"/> of max HP is raised to it
        /// (rounded up, at least 1); wounds above it stay. Returns the HP given.</summary>
        public static int ApplyRetreatFloor(ContentDb c, SaveData s)
        {
            int given = 0;
            foreach (var id in s.Party)
            {
                var h = s.Hero(id);
                if (h == null || h.Hp <= 0) continue; // 0 is full
                int max = Progression.Preview(c, h).MaxHp;
                int floor = Math.Max(1, (int)Math.Ceiling(max * RetreatFloor));
                if (h.Hp >= floor) continue;
                given += floor - h.Hp;
                h.Hp = floor >= max ? 0 : floor;
            }
            return given;
        }
    }
}
