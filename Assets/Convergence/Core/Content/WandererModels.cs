using System;
using System.Collections.Generic;

namespace Convergence.Core.Content
{
    /// <summary>A STORY.md faction (factions.json, GG-T342) and the hero classes who belong to it; a faction's Joined
    /// scene (<see cref="DialogueTriggerKind.Joined"/> with this <see cref="Id"/>) speaks for every hero in it without a
    /// scene of their own.</summary>
    public sealed class FactionDef
    {
        public string Id;
        /// <summary>As the game says it: "the Lantern Road".</summary>
        public string Name;
        public List<string> Heroes = new List<string>();
        /// <summary>GG-T387: the campaign themes (regions) this faction's people roam. A wanderer met in one of them is one of
        /// its own heroes while any are left to meet (Meta <c>Wanderers.Roll</c>): "random Hero NPCs from that area".</summary>
        public List<string> Regions = new List<string>();
    }

    public static class WandererContent
    {
        /// <summary>factions.json: known hero classes, each in at most one faction, no duplicate ids; each region a campaign
        /// theme claimed by at most one faction (GG-T387).</summary>
        public static void ValidateFactions(ContentDb db, List<string> p)
        {
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var member = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var roams = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in db.Factions)
            {
                if (f == null || string.IsNullOrWhiteSpace(f.Id)) { p.Add("faction with empty Id"); continue; }
                string w = $"faction {f.Id}";
                if (!ids.Add(f.Id)) p.Add($"{w}: duplicate id");
                if (string.IsNullOrWhiteSpace(f.Name)) p.Add($"{w}: needs a Name");
                if (db.TryClass(f.Id) != null) p.Add($"{w}: id clashes with a class id");
                foreach (var h in f.Heroes)
                {
                    if (db.TryClass(h)?.Team != Team.Hero) { p.Add($"{w}: '{h}' is not a hero class"); continue; }
                    if (member.TryGetValue(h, out var other)) p.Add($"{w}: '{h}' is already in faction {other}");
                    else member[h] = f.Id;
                }
                foreach (var r in f.Regions ?? new List<string>())
                {
                    if (!db.Campaign.Themes.Exists(t => string.Equals(t.Id, r, StringComparison.OrdinalIgnoreCase))) { p.Add($"{w}: region '{r}' is not a campaign theme"); continue; }
                    if (roams.TryGetValue(r, out var other)) p.Add($"{w}: region '{r}' already belongs to faction {other}");
                    else roams[r] = f.Id;
                }
            }
        }
    }
}
