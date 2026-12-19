using System;
using System.Collections.Generic;

namespace Convergence.Core.Content
{
    /// <summary>A hero family (families.json, GG-T971, BIBLE §25.6.6): a loose collection of hero classes that share a
    /// fantasy, a role and a kit, so two heroes of one family can spec into the same moves. Every
    /// <see cref="Team.Hero"/> class names exactly one family in <see cref="ClassDef.Family"/>; the class list of a
    /// family is derived from that field (<see cref="ContentDb.FamilyMembers"/>), never written twice.</summary>
    public sealed class FamilyDef
    {
        public string Id;
        /// <summary>As the game says it: "Shadow".</summary>
        public string Name;
        /// <summary>One line: what every member of the family does.</summary>
        public string Theme;
        /// <summary>GG-T1060: the stat pair the family leans on, as stat ids (<see cref="FamilyContent.StatIds"/>): from
        /// From toward To (once the skill hexagon's wedge; the board is cut, GG-T3634).</summary>
        public string From;
        public string To;
        /// <summary>1-based place on the family ring (neighbours are kin; the last wraps to the first), like the skill
        /// tree ring of §25.6.2.2. Every family has its own slot and the slots run 1..N with no gaps.</summary>
        public int Ring;
        /// <summary>Why a family with a single member is allowed to stand alone; required then, ignored otherwise.</summary>
        public string SoloReason;
    }

    public static class FamilyContent
    {
        public static readonly string[] StatIds = { "VIT", "STR", "AGI", "SPD", "WIS", "INT" };

        /// <summary>families.json and every hero's <see cref="ClassDef.Family"/>: no duplicate or empty ids, a name and
        /// a theme, stat ids From/To, ring slots 1..N each used once, every hero in exactly one
        /// known family, no enemy naming one, no family without members, and a single-member family only with a
        /// <see cref="FamilyDef.SoloReason"/>. A hand-built ContentDb with no families (tests, tools) skips the checks;
        /// a real load without families.json is reported (<see cref="ContentDb.FamiliesFileMissing"/>).</summary>
        public static void Validate(ContentDb db, List<string> p)
        {
            if (db.FamiliesFileMissing) { p.Add("families.json is missing (every hero class names a family, GG-T971)"); return; }
            if (db.Families.Count == 0) return;
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var rings = new HashSet<int>();
            foreach (var f in db.Families)
            {
                if (f == null || string.IsNullOrWhiteSpace(f.Id)) { p.Add("family: missing Id"); continue; }
                var w = $"family {f.Id}";
                if (!ids.Add(f.Id)) p.Add($"{w}: duplicate id");
                if (string.IsNullOrWhiteSpace(f.Name)) p.Add($"{w}: needs a Name");
                if (string.IsNullOrWhiteSpace(f.Theme)) p.Add($"{w}: needs a Theme line");
                if (Array.IndexOf(StatIds, f.From) < 0) p.Add($"{w}: unknown From stat '{f.From}' (use {string.Join("/", StatIds)})");
                if (Array.IndexOf(StatIds, f.To) < 0) p.Add($"{w}: unknown To stat '{f.To}' (use {string.Join("/", StatIds)})");
                else if (string.Equals(f.From, f.To, StringComparison.Ordinal)) p.Add($"{w}: From and To are the same stat");
                if (f.Ring < 1 || f.Ring > db.Families.Count) p.Add($"{w}: Ring {f.Ring} outside 1..{db.Families.Count}");
                else if (!rings.Add(f.Ring)) p.Add($"{w}: Ring {f.Ring} already taken");
                int members = db.FamilyMembers(f.Id).Count;
                if (members == 0) p.Add($"{w}: no hero class belongs to it");
                else if (members == 1 && string.IsNullOrWhiteSpace(f.SoloReason)) p.Add($"{w}: only one member; merge it or give a SoloReason");
            }
            foreach (var c in db.Classes.Values)
            {
                if (c.Team != Team.Hero)
                {
                    if (!string.IsNullOrEmpty(c.Family)) p.Add($"class {c.Id}: only a hero class names a Family");
                    continue;
                }
                if (string.IsNullOrEmpty(c.Family)) p.Add($"class {c.Id}: hero needs a Family");
                else if (db.TryFamily(c.Family) == null) p.Add($"class {c.Id}: unknown family '{c.Family}'");
            }
        }
    }
}
