using System;
using System.Collections.Generic;
using System.Linq;

namespace Convergence.Core.Content
{
    /// <summary>GG-T2973 (owner, GG-T2969: the road map's large nodes are towns, caves, keeps... as the story needs): the
    /// kind of place a Stage or Settlement entry is, drawn as its node's icon (<c>UI/place-&lt;place&gt;</c>). A Settlement is
    /// a town. A Stage takes its entry's <see cref="EntryDef.Place"/>, else its region's: the region's last stage is its
    /// boss's lair, every third stage the region's second place, the rest its first.</summary>
    public static class RoadPlaces
    {
        public static readonly string[] Known =
        {
            "town", "cave", "keep", "ruin", "shrine", "tower", "mine", "graveyard", "camp", "lair", "field", "volcano",
            "forest", "bridge", "swamp",
        };

        private static readonly Dictionary<string, (string Main, string Second)> ByRegion =
            new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
            {
                ["greenvalley"] = ("field", "ruin"),
                ["bloom"] = ("forest", "camp"),
                ["lanternroad"] = ("keep", "bridge"),
                ["swamp"] = ("swamp", "graveyard"),
                ["desert"] = ("ruin", "camp"),
                ["morrowsshadow"] = ("volcano", "cave"),
                ["cave"] = ("cave", "mine"),
                ["cityruins"] = ("ruin", "keep"),
            };

        /// <summary>The place <paramref name="e"/> is on <paramref name="region"/>'s road; null for an entry that is no
        /// Stage or Settlement.</summary>
        public static string Of(ThemeDef region, EntryDef e)
        {
            if (e == null) return null;
            if (!string.IsNullOrEmpty(e.Place)) return e.Place;
            if (e.Kind == EntryKind.Settlement) return "town";
            if (e.Kind != EntryKind.Stage) return null;
            var stages = region?.Entries.Where(x => x != null && x.Kind == EntryKind.Stage).ToList() ?? new List<EntryDef>();
            int i = stages.IndexOf(e);
            if (i >= 0 && i == stages.Count - 1 && stages.Count > 1) return "lair";
            var pair = region != null && ByRegion.TryGetValue(region.Id ?? "", out var p) ? p : ("field", "ruin");
            return i >= 0 && i % 3 == 2 ? pair.Item2 : pair.Item1;
        }

        /// <summary>A place's display name: "Cave", "Graveyard".</summary>
        public static string Name(string place) =>
            string.IsNullOrEmpty(place) ? "" : char.ToUpperInvariant(place[0]) + place.Substring(1);

        /// <summary>Content checks: every authored <see cref="EntryDef.Place"/> is one of <see cref="Known"/>, on a Stage or
        /// Settlement entry.</summary>
        public static void Validate(ContentDb db, List<string> p)
        {
            foreach (var t in db?.Campaign?.Themes ?? new List<ThemeDef>())
                foreach (var e in t?.Entries ?? new List<EntryDef>())
                {
                    if (e == null || string.IsNullOrEmpty(e.Place)) continue;
                    if (e.Kind != EntryKind.Stage && e.Kind != EntryKind.Settlement)
                        p.Add($"campaign {t.Id}: {e.Kind} {e.Id} has a Place; only Stage and Settlement entries are places (GG-T2973)");
                    else if (!Known.Contains(e.Place))
                        p.Add($"campaign {t.Id}: {e.Kind} {e.Id} Place '{e.Place}' is not one of {string.Join("/", Known)} (GG-T2973)");
                }
        }
    }
}
