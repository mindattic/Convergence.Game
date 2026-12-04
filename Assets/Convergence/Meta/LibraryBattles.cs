using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.World;
using Newtonsoft.Json;

namespace Convergence.Meta
{
    /// <summary>
    /// GG-T1711 (BIBLE 28.9): the overworld's battles drawn from the library: ambush, hunt, game animals, waystone guardian
    /// (and the Wild boss and defence kinds the same way). <see cref="Difficulty.Evaluate"/> picks the tier band and the level
    /// offset, <see cref="BattlePicker.Pick"/> draws the battle, and <see cref="Prepare"/> registers a copy of its stage in
    /// the in-memory content (never on disk), as the Crucible does, fought at the higher of its authored level and the
    /// party's, plus the offset; elites rise <see cref="BattleConfig.CrucibleEliteLevelBonus"/> levels. Story stages and
    /// side stories keep their authored battles and go through StageLauncher.Launch unchanged.
    /// </summary>
    public static class LibraryBattles
    {
        public const string IdPrefix = "library-";

        public static bool IsStage(string stageId) => stageId != null && stageId.StartsWith(IdPrefix, StringComparison.OrdinalIgnoreCase);

        /// <summary>True for the kinds drawn from the library (every <see cref="BattleKind"/> but the story ones).</summary>
        public static bool IsLibraryKind(BattleKind kind) => !Difficulty.IsStory(kind);

        /// <summary>The Difficulty input as far as the save knows it: region, party level and size, night, the danger gauge,
        /// hunts in the region and story progress. Where the battle fired (road distance, circles, nearby waystones) and the
        /// weather are the caller's to fill in.</summary>
        public static DifficultyInput Input(ContentDb c, SaveData s, BattleKind kind, string regionId)
        {
            var input = new DifficultyInput
            {
                Kind = kind,
                RegionIndex = Math.Max(0, c.Campaign.Themes.FindIndex(t => Same(t?.Id, regionId))),
                PartyLevel = Progression.PartyLevel(s),
                PartySize = s.Party.Count(id => s.Hero(id) != null),
                StoryProgress = Math.Max(0, s.HighestClearedStage + 1),
            };
            var w = s.World;
            if (w != null)
            {
                input.IsNight = Same(WorldSaveAdapter.Clock(w).Period?.Name, "Night");
                input.DangerAtTrigger = (float)(w.Danger?.Level ?? 0);
                if (regionId != null && w.HuntCounts != null && w.HuntCounts.TryGetValue(regionId, out var hunts)) input.AreaHuntCount = hunts;
            }
            return input;
        }

        /// <summary>A seed that changes every battle: the save, the world minute and the hunts taken.</summary>
        public static int SeedFor(SaveData s, string regionId)
        {
            unchecked
            {
                long t = s.CreatedUtc.Ticks;
                int h = (int)(t ^ (t >> 32));
                var w = s.World;
                int hunts = w?.HuntCounts != null && regionId != null && w.HuntCounts.TryGetValue(regionId, out var n) ? n : 0;
                return h * 31 + (int)(w?.ClockMinutes ?? 0) * 7919 + hunts * 104729 + (regionId?.GetHashCode() ?? 0) + 1;
            }
        }

        /// <summary>Draws a battle for <paramref name="input"/> in <paramref name="regionId"/>, applies the level offset and the
        /// elites, and registers its stage (earlier library stages are pruned). Null when the library has none of that kind,
        /// or the kind is a story one.</summary>
        public static StageDef Prepare(ContentDb c, SaveData s, string regionId, DifficultyInput input, int seed)
        {
            if (!IsLibraryKind(input.Kind)) return null;
            var diff = Difficulty.Evaluate(input);
            var picked = BattlePicker.Pick(c.Battles, regionId, input.Kind, diff, seed);
            if (picked?.Battle?.Stage == null) return null;

            var stage = Build(picked, Math.Max(1, input.PartyLevel), seed);
            foreach (var old in c.Stages.Keys.Where(IsStage).ToList()) c.Stages.Remove(old);
            c.Stages[stage.Id] = stage;
            if ((input.Kind == BattleKind.Hunt || input.Kind == BattleKind.GameAnimals) && s.World != null && regionId != null)
            {
                s.World.HuntCounts ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                s.World.HuntCounts.TryGetValue(regionId, out var hunts);
                s.World.HuntCounts[regionId] = hunts + 1;
            }
            return stage;
        }

        /// <summary>A copy of the picked battle's stage at the party's level plus the offset (the authored levels moved by the
        /// same offset are the floor), each foe an elite at the picked chance. Deterministic for (battle, level, seed).</summary>
        public static StageDef Build(PickedBattle picked, int partyLevel, int seed)
        {
            var src = picked.Battle;
            var stage = JsonConvert.DeserializeObject<StageDef>(JsonConvert.SerializeObject(src.Stage, ContentLoader.Settings), ContentLoader.Settings);
            stage.Id = IdPrefix + src.Id;
            stage.Theme ??= src.Region;
            stage.IsTest = false;
            stage.LevelOverride = Math.Max(1, partyLevel + picked.LevelOffset);
            var rng = new Rng(seed ^ 0x5bd1e995);
            foreach (var wave in stage.Waves)
            {
                if (wave == null) continue;
                foreach (var e in wave.Enemies)
                {
                    if (e == null) continue;
                    e.Level = Math.Max(1, e.Level + picked.LevelOffset);
                    if (rng.Chance(picked.EliteChance)) e.Level += BattleConfig.CrucibleEliteLevelBonus;
                }
            }
            return stage;
        }

        static bool Same(string a, string b) => a != null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
