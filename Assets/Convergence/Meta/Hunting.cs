using System;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.World;

namespace Convergence.Meta
{
    /// <summary>GG-T2986: a hunt under way from camp (<see cref="SaveData.Hunt"/>): the region it is in, the fights so far
    /// and the meat taken.</summary>
    public sealed class HuntSave
    {
        public string RegionId;
        public int Fights;
        public int Meat;
    }

    /// <summary>GG-T2986 (owner 2026-12-11: "in camp you can choose to Hunt, a series of battles against beasts that drop
    /// common mats... a bit like the Oregon Trail, you can only carry so much meat home"): from camp the party goes out
    /// for up to <see cref="MaxFights"/> fights against the region's game (its GameAnimals library battles). Each kill
    /// yields its class's <see cref="ClassDef.Meat"/> and its drop table's materials as usual. After each win the party
    /// hunts on or heads back; only <see cref="CarryLimit"/> meat comes home as Food, the rest is left behind. One hunt
    /// per camp stay: a rest makes the next one possible. A lost fight ends the hunt with nothing carried.</summary>
    public static class Hunting
    {
        public const int MaxFights = 3;
        /// <summary>Meat each hero can haul back.</summary>
        public const int CarryPerHero = 4;
        public const string StagePrefix = LibraryBattles.IdPrefix + "hunt-";

        public static bool IsStage(string stageId) => stageId != null && stageId.StartsWith(StagePrefix, StringComparison.OrdinalIgnoreCase);

        public static int CarryLimit(SaveData s) => Math.Max(1, s?.Party.Count ?? 1) * CarryPerHero;

        /// <summary>Whether the party can go hunting in <paramref name="region"/>: camped (not on the road), not hunted since
        /// its last rest, and the region has game.</summary>
        public static bool CanHunt(ContentDb c, SaveData s, ThemeDef region) =>
            c != null && s != null && region != null && !TravelRules.OnTheRoad(s) && !s.HuntedSinceRest && s.Hunt == null
            && c.Battles.Any(b => b?.Kind == BattleKind.GameAnimals && string.Equals(b.Region, region.Id, StringComparison.OrdinalIgnoreCase));

        /// <summary>The next hunt fight in the hunt's region (registered as a stage), or null. Starts a hunt when none is
        /// under way.</summary>
        public static StageDef NextFight(ContentDb c, SaveData s, ThemeDef region)
        {
            if (c == null || s == null || region == null) return null;
            s.Hunt ??= new HuntSave { RegionId = region.Id };
            if (s.Hunt.Fights >= MaxFights) return null;
            var game = c.Battles.Where(b => b?.Kind == BattleKind.GameAnimals && b.Stage != null
                && string.Equals(b.Region, region.Id, StringComparison.OrdinalIgnoreCase)).ToList();
            if (game.Count == 0) return null;
            string key = "hunt@" + s.ClockMinutes + "#" + s.Hunt.Fights;
            var src = game[(int)(RoadStops.Roll(region.Id, key, "pick") * game.Count) % game.Count];
            var stage = LibraryBattles.Build(new PickedBattle { Battle = src }, Math.Max(1, Progression.PartyLevel(s)), RegionRoad.Seed(region.Id, key));
            stage.Id = StagePrefix + src.Id;
            foreach (var old in c.Stages.Keys.Where(IsStage).ToList()) c.Stages.Remove(old);
            c.Stages[stage.Id] = stage;
            return stage;
        }

        /// <summary>Commit hook (<see cref="BattleFactory.Commit"/>): a won hunt fight adds its kills' meat; a lost one ends
        /// the hunt with nothing. Returns the meat this fight took.</summary>
        public static int AfterFight(ContentDb c, SaveData s, BattleState battle)
        {
            if (s?.Hunt == null || battle == null) return 0;
            if (battle.Phase != BattlePhase.Victory) { End(s); return 0; }
            int meat = 0;
            foreach (var kv in battle.Results.Kills)
                if (c.TryClass(kv.Key) is ClassDef k) meat += Math.Max(0, k.Meat) * kv.Value;
            s.Hunt.Meat += meat;
            s.Hunt.Fights++;
            return meat;
        }

        /// <summary>The party heads back to camp: up to <see cref="CarryLimit"/> meat becomes Food. Returns (carried, left
        /// behind).</summary>
        public static (int Carried, int Left) HeadBack(SaveData s)
        {
            if (s?.Hunt == null) return (0, 0);
            int carried = Math.Min(s.Hunt.Meat, CarryLimit(s));
            int left = s.Hunt.Meat - carried;
            s.Food += carried;
            End(s);
            return (carried, left);
        }

        private static void End(SaveData s)
        {
            s.Hunt = null;
            s.HuntedSinceRest = true;
        }
    }
}
