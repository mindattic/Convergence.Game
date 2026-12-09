using System;
using System.Collections.Generic;
using static Convergence.Core.Content.ContentLoader;

namespace Convergence.Core.Content
{
    /// <summary>The stage checks: scenes, waves, theme membership, the tutorial drills and their lessons. Part of <see cref="ContentLoader.Validate"/>.</summary>
    internal static class StageValidator
    {
        internal static void Validate(ContentDb db, List<string> p)
        {
            void NeedClass(string id, string where) { if (id != null && !db.Classes.ContainsKey(id)) p.Add($"{where}: unknown class '{id}'"); }
            foreach (var s in db.Stages.Values)
                foreach (var sc in s.Scenes ?? new List<TutorialSceneDef>())
                {
                    if (string.IsNullOrEmpty(sc.Id)) p.Add($"stage {s.Id}: a tutorial scene needs an Id");
                    NeedClass(sc.Class, $"stage {s.Id} scene {sc.Id}");
                    if (sc.Pickup != null && !db.Pickups.ContainsKey(sc.Pickup)) p.Add($"stage {s.Id} scene {sc.Id}: unknown pickup '{sc.Pickup}'");
                }
            foreach (var s in db.Stages.Values)
                if (s.Withdraw is WithdrawDef wd)
                {
                    if (wd.AfterPlateClangs < 0 || wd.AfterTurns < 0) p.Add($"stage {s.Id}: Withdraw counts can't be negative (GG-T2070)");
                    if (wd.AfterPlateClangs <= 0 && wd.AfterTurns <= 0) p.Add($"stage {s.Id}: Withdraw needs AfterPlateClangs or AfterTurns (GG-T2070)");
                    if (string.IsNullOrWhiteSpace(wd.Line)) p.Add($"stage {s.Id}: Withdraw needs a Commander Line (GG-T2070)");
                }
            foreach (var s in db.Stages.Values) ValidatePowerSites(s, p);
            foreach (var s in db.Stages.Values)
                for (int i = 0; i < s.Waves.Count; i++)
                {
                    var w = s.Waves[i];
                    if (w.Enemies.Count == 0) p.Add($"stage {s.Id} wave {i + 1}: has no foes (GG-T2580)");
                    foreach (var e in w.Enemies) NeedClass(e.Class, $"stage {s.Id}");
                    foreach (var g in w.Guests) NeedClass(g.Class, $"stage {s.Id} guest");
                    foreach (var r in w.Recruitables) RecruitableDef.Validate(db, r, $"stage {s.Id} recruitable", p);
                    NeedClass(w.SurpriseSpeaker, $"stage {s.Id} surprise speaker");
                    RuleBreaks.Validate(db, s, w, p);
                }
            // ContentDb.ThemeOf resolves a stage id to the *first* theme that lists it — a stage accidentally
            // listed in two themes would silently belong to the wrong one there (expedition tracking,
            // carried orbs) with no error here to catch it, so every stage id must be theme-unique.
            var stageThemeOwner = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in db.Campaign.Themes)
                foreach (var s in t.Stages)
                {
                    if (s == null) p.Add($"theme {t.Id}: a null entry in Stages");
                    else if (!db.Stages.ContainsKey(s)) p.Add($"theme {t.Id}: unknown stage '{s}'");
                    else if (stageThemeOwner.TryGetValue(s, out var owner)) p.Add($"theme {t.Id}: stage '{s}' already belongs to theme '{owner}'");
                    else stageThemeOwner[s] = t.Id;
                }
            // GG-T1374: the tutorial drills: real stages, never in a theme, each with its lessons; lessons only on a drill.
            // GG-T2075: the prologue battles are drills too.
            var drills = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void DrillList(string list, List<string> ids)
            {
                var listed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var d in ids ?? new List<string>())
                {
                    if (d == null || !db.Stages.ContainsKey(d)) { p.Add($"campaign {list}: unknown stage '{d}'"); continue; }
                    if (!listed.Add(d)) p.Add($"campaign {list}: stage '{d}' listed twice");
                    drills.Add(d);
                    if (stageThemeOwner.TryGetValue(d, out var owner)) p.Add($"campaign {list}: stage '{d}' also belongs to theme '{owner}'");
                    if (db.Stages[d].Lessons.Count == 0) p.Add($"campaign {list}: stage '{d}' has no Lessons");
                }
            }
            DrillList("Tutorial", db.Campaign.Tutorial);
            DrillList("Prologue", db.Campaign.Prologue);
            foreach (var s in db.Stages.Values)
            {
                if (s.Lessons.Count > 0 && !drills.Contains(s.Id)) p.Add($"stage {s.Id}: Lessons on a stage not in campaign Tutorial or Prologue");
                if (s.PartySize is int ps && (ps < 1 || !drills.Contains(s.Id))) p.Add($"stage {s.Id}: PartySize {ps} needs a drill and at least 1 (GG-T1958)");
                var seen = new HashSet<string>();
                foreach (var l in s.Lessons)
                {
                    if (Array.IndexOf(StageLessonDef.Ids, l.Id) < 0) p.Add($"stage {s.Id}: unknown lesson '{l.Id}'");
                    else if (!seen.Add(l.Id)) p.Add($"stage {s.Id}: lesson '{l.Id}' listed twice");
                    if (l.Wave < 0 || l.Wave >= s.Waves.Count) p.Add($"stage {s.Id} lesson {l.Id}: Wave {l.Wave} outside its {s.Waves.Count} waves");
                    if (l.FocusRole != null && !new List<ClassDef>(db.Classes.Values).Exists(cl => cl.Role == l.FocusRole)) p.Add($"stage {s.Id} lesson {l.Id}: no class has role '{l.FocusRole}'");
                }
            }
            foreach (var t in db.Campaign.Themes)
                if (t.OrbFindChance < 0f || t.OrbFindChance > 1f) p.Add($"theme {t.Id}: OrbFindChance {t.OrbFindChance} outside 0..1 (GG-T677)");
        }

        /// <summary>§14.26 (GG-T2441): a place of power is one tile or a 2x2; a leyline is two or more tiles joined edge to
        /// edge; every tile on the board, off the stage's blocks, and in no other site of the same kind.</summary>
        private static void ValidatePowerSites(StageDef s, List<string> p)
        {
            var taken = new Dictionary<Coord, PowerSiteKind>();
            int i = 0;
            foreach (var site in s.PowerSites ?? new List<PowerSiteDef>())
            {
                string where = $"stage {s.Id} power site {i++}";
                if (site == null || site.Tiles == null || site.Tiles.Count == 0) { p.Add($"{where}: needs Tiles"); continue; }
                var tiles = new HashSet<Coord>();
                foreach (var c in site.Tiles)
                {
                    if (!Battle.BattleState.InBounds(c)) p.Add($"{where}: tile {c} is off the board");
                    if (s.Blocks != null && s.Blocks.Contains(c)) p.Add($"{where}: tile {c} is under a block");
                    if (!tiles.Add(c)) p.Add($"{where}: tile {c} listed twice");
                    if (taken.TryGetValue(c, out var k) && k == site.Kind) p.Add($"{where}: tile {c} already belongs to another {k}");
                    taken[c] = site.Kind;
                }
                if (site.Kind == PowerSiteKind.Place)
                {
                    bool square = false;
                    if (tiles.Count == 4)
                    {
                        int minX = int.MaxValue, minY = int.MaxValue;
                        foreach (var c in tiles) { minX = Math.Min(minX, c.X); minY = Math.Min(minY, c.Y); }
                        square = tiles.Contains(new Coord(minX, minY)) && tiles.Contains(new Coord(minX + 1, minY))
                            && tiles.Contains(new Coord(minX, minY + 1)) && tiles.Contains(new Coord(minX + 1, minY + 1));
                    }
                    if (tiles.Count != 1 && !square) p.Add($"{where}: a place of power is one tile or a 2x2");
                }
                else
                {
                    if (tiles.Count < 2) p.Add($"{where}: a leyline needs two or more tiles");
                    var seen = new HashSet<Coord>();
                    var queue = new Queue<Coord>();
                    foreach (var c in tiles) { queue.Enqueue(c); seen.Add(c); break; }
                    while (queue.Count > 0)
                    {
                        var c = queue.Dequeue();
                        foreach (var n in new[] { new Coord(c.X + 1, c.Y), new Coord(c.X - 1, c.Y), new Coord(c.X, c.Y + 1), new Coord(c.X, c.Y - 1) })
                            if (tiles.Contains(n) && seen.Add(n)) queue.Enqueue(n);
                    }
                    if (seen.Count != tiles.Count) p.Add($"{where}: a leyline's tiles must join edge to edge");
                }
            }
        }
    }
}
