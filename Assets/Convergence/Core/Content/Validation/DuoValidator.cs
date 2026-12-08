using System;
using System.Collections.Generic;

namespace Convergence.Core.Content
{
    /// <summary>The Duo support checks (§1.2.3, GG-T1310). Part of <see cref="ContentLoader.Validate"/>. A duo names two
    /// different hero classes, no pair has two duos, its tier is a cohesion tier, and its Support passes the checks a class's
    /// own gets (<see cref="ClassValidator.CheckSupport"/>). Its words are the Prose key <see cref="DuoDef.TextKey"/>.</summary>
    internal static class DuoValidator
    {
        internal static void Validate(ContentDb db, List<string> p)
        {
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var pairs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in db.Duos)
            {
                string w = $"duo {d.Id}";
                if (string.IsNullOrWhiteSpace(d.Id)) { p.Add("duos.json: a duo needs an Id"); continue; }
                if (!ids.Add(d.Id)) p.Add($"{w}: duplicate id");
                if (d.Tier < 1 || d.Tier > DuoDef.TopTier) p.Add($"{w}: Tier {d.Tier} outside 1..{DuoDef.TopTier} (a cohesion tier)");
                var casters = new List<ClassDef>();
                if (d.Pair == null || d.Pair.Count != 2) p.Add($"{w}: Pair must name exactly two hero classes");
                else
                {
                    foreach (var id in d.Pair)
                    {
                        if (id != null && db.Classes.TryGetValue(id, out var c) && c.Team == Team.Hero) casters.Add(c);
                        else p.Add($"{w}: '{id}' is not a hero class");
                    }
                    if (string.Equals(d.Pair[0]?.Trim(), d.Pair[1]?.Trim(), StringComparison.OrdinalIgnoreCase)) p.Add($"{w}: Pair must be two different heroes");
                    else
                    {
                        string a = d.Pair[0]?.Trim().ToLowerInvariant(), b = d.Pair[1]?.Trim().ToLowerInvariant();
                        if (!pairs.Add(string.CompareOrdinal(a, b) < 0 ? a + "|" + b : b + "|" + a)) p.Add($"{w}: another duo already names {a} and {b}");
                    }
                }
                if (d.Support == null) p.Add($"{w}: needs a Support");
                else ClassValidator.CheckSupport(db, d.Support, Team.Hero, casters, w, p);
            }
        }
    }
}
