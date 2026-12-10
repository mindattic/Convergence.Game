using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace Convergence.Core.Content
{
    /// <summary>GG-T2918 (docs/DEMO.md 3.1, section 4): a screen or system a demo segment may open. Everything not listed in
    /// a segment's <see cref="DemoPresetDef.Opens"/> stays closed for that segment (Camp, the world list, other regions).</summary>
    public enum DemoSystem { Road, Battle, Settlement, Inn, Shop, Forge, SkillHex, Summon, Camp }

    /// <summary>One party hero of a demo preset: its class, its weapon (null: an empty slot, e.g. segment 2's forge target),
    /// the armor set worn in every slot the set covers, an optional armor enchant on each piece, and true wounds.</summary>
    public sealed class DemoHeroDef
    {
        public string Class;
        public string Weapon;
        public string ArmorSet;
        public string ArmorEnchant;
        public int TrueWounds;
    }

    /// <summary>GG-T2918: one demo segment's preset save, as data (Resources/Content/demo.json). Nothing carries between
    /// segments; the runner (GG-T2916) builds a fresh save from this. <see cref="Level"/> is the stage's REGIONS.md band
    /// level (its <c>LevelOverride</c>, GG-T2915), so the party meets the stage at its own level.</summary>
    public sealed class DemoPresetDef
    {
        /// <summary>The segment id, as in App's <c>Demo.Segments</c>.</summary>
        public string Segment;
        public string Stage;
        public int Level;
        public List<DemoHeroDef> Party = new List<DemoHeroDef>();
        public int Gold;
        /// <summary>Item id to count, into the bag.</summary>
        public Dictionary<string, int> Bag = new Dictionary<string, int>();
        /// <summary>Recipes already open (segment 2: the town's forge recipe).</summary>
        public List<string> Recipes = new List<string>();
        /// <summary>Skill points each hero starts with (segment 3: 0, the road's find pays the first).</summary>
        public int SkillPoints;
        public int CampKits;
        public int Food;
        /// <summary>The party's HP as a percent of max (segment 4: about 55, carried between two fights); 100 elsewhere.</summary>
        public int HpPercent = 100;
        /// <summary>Segment 5: the orb bank starts full.</summary>
        public bool FullOrbs;
        /// <summary>Segment 6: every ability slot is filled so the late kit shows.</summary>
        public bool FullBar;
        public List<DemoSystem> Opens = new List<DemoSystem>();

        public bool Allows(DemoSystem system) => Opens != null && Opens.Contains(system);
    }

    /// <summary>GG-T2918: reads demo.json and checks it against the content. Engine-free; the text source is injected like
    /// <see cref="ContentLoader.Load"/>'s.</summary>
    public static class DemoPresets
    {
        public const string File = "demo";

        /// <summary>The presets in play order, or an empty list when the file is absent.</summary>
        public static List<DemoPresetDef> Load(Func<string, string> readText)
        {
            var text = readText(File);
            if (string.IsNullOrWhiteSpace(text)) return new List<DemoPresetDef>();
            return JsonConvert.DeserializeObject<List<DemoPresetDef>>(text, ContentLoader.Settings) ?? new List<DemoPresetDef>();
        }

        public static DemoPresetDef Find(IEnumerable<DemoPresetDef> presets, string segment)
        {
            foreach (var p in presets)
                if (p != null && string.Equals(p.Segment, segment, StringComparison.OrdinalIgnoreCase)) return p;
            return null;
        }

        /// <summary>Every id the presets name resolves, the level matches the stage's band, and the numbers are sane.</summary>
        public static List<string> Validate(ContentDb db, IReadOnlyList<DemoPresetDef> presets)
        {
            var problems = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in presets)
            {
                if (p == null) { problems.Add("demo: null preset"); continue; }
                string at = $"demo {p.Segment}";
                if (string.IsNullOrWhiteSpace(p.Segment) || !seen.Add(p.Segment)) problems.Add($"{at}: empty or repeated segment id");
                if (!db.Stages.TryGetValue(p.Stage ?? "", out var stage)) problems.Add($"{at}: unknown stage '{p.Stage}'");
                else if (stage.LevelOverride.HasValue && stage.LevelOverride.Value != p.Level)
                    problems.Add($"{at}: level {p.Level} is not stage {p.Stage}'s band level {stage.LevelOverride.Value}");
                if (p.Level < 1) problems.Add($"{at}: level {p.Level} below 1");
                if (p.Party == null || p.Party.Count == 0 || p.Party.Count > 4) problems.Add($"{at}: party must hold 1-4 heroes");
                foreach (var h in p.Party ?? new List<DemoHeroDef>())
                {
                    if (db.TryClass(h?.Class) == null) { problems.Add($"{at}: unknown class '{h?.Class}'"); continue; }
                    if (h.Weapon != null && db.TryItem(h.Weapon) == null) problems.Add($"{at} {h.Class}: unknown weapon '{h.Weapon}'");
                    if (h.ArmorSet != null && !db.ArmorSets.ContainsKey(h.ArmorSet)) problems.Add($"{at} {h.Class}: unknown armor set '{h.ArmorSet}'");
                    if (h.ArmorEnchant != null && db.TryArmorEnchant(h.ArmorEnchant) == null) problems.Add($"{at} {h.Class}: unknown armor enchant '{h.ArmorEnchant}'");
                    if (h.TrueWounds < 0) problems.Add($"{at} {h.Class}: negative true wounds");
                }
                foreach (var kv in p.Bag ?? new Dictionary<string, int>())
                {
                    if (db.TryItem(kv.Key) == null) problems.Add($"{at}: unknown bag item '{kv.Key}'");
                    if (kv.Value < 1) problems.Add($"{at}: bag item '{kv.Key}' count below 1");
                }
                foreach (var r in p.Recipes ?? new List<string>())
                    if (db.TryRecipe(r) == null) problems.Add($"{at}: unknown recipe '{r}'");
                if (p.Gold < 0 || p.SkillPoints < 0 || p.CampKits < 0 || p.Food < 0) problems.Add($"{at}: negative gold, skill points, camp kits or food");
                if (p.HpPercent < 1 || p.HpPercent > 100) problems.Add($"{at}: HpPercent {p.HpPercent} outside 1-100");
                if (p.Opens == null || !p.Opens.Contains(DemoSystem.Battle)) problems.Add($"{at}: opens no battle");
            }
            return problems;
        }
    }
}
