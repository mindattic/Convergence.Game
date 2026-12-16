using System;
using Convergence.Core.Battle;
using Convergence.Core.Content;

namespace Convergence.Core.Rules
{
    /// <summary>
    /// How an ability targets and who it targets, as two sentences worded from ui:aim/* (BIBLE §9.0, GG-T1816, GG-T3202), e.g.
    /// "Pick a unit [adjacent] to you (beside, not diagonal); it strikes that unit alone." and "One foe.". Built from the
    /// targeting data alone (mode, shape, radius, reach, filter and the special picks <see cref="TargetResolver"/> obeys),
    /// so the words never drift from the rules. Keyword terms sit in [brackets] for the glossary.
    /// </summary>
    public static class TargetText
    {
        /// <summary>The aim: no aim, a unit, several units, a way or a tile, where it may be, and the area it covers. Worded
        /// ui:aim/how/&lt;id&gt; with the reach (ui:aim/reach/*) and area (ui:aim/area/*) filled in (GG-T3202).</summary>
        public static string How(ContentDb c, AbilityDef a)
        {
            if (a == null) return "";
            if (a.Trigger != null || a.Kind == AbilityKind.Passive || a.Kind == AbilityKind.Reactive) return c.Ui("aim/how/trigger");
            if (a.Escape) return c.Ui("aim/how/escape");
            if (a.Revives) return c.Ui("aim/how/revives");
            if (a.Vanishes) return c.Ui("aim/how/vanishes");
            if (a.Shape == TargetShape.Self) return c.Ui("aim/how/self");
            if (a.Shape == TargetShape.AllEnemies || a.Shape == TargetShape.AllAllies) return c.Ui("aim/how/whole-board");

            var area = ("area", (object)Area(c, a.Shape, a.Radius));
            var tiles = ("tiles", (object)Cells(a.Shape, a.Radius));
            if (a.Mode == TargetMode.Auto)
            {
                if (IsSingle(a.Shape)) return c.Ui("aim/how/own-tile");
                if (a.Shape == TargetShape.Wall) return c.Ui("aim/how/own-row", ("tiles", 2 * a.Radius + 1));
                return c.Ui("aim/how/around-you", area, tiles);
            }

            if (a.Mode == TargetMode.PickMulti) return c.Ui("aim/how/pick-units", ("picks", a.MaxPicks), ("reach", Reach(c, a)));

            if (a.Mode == TargetMode.PickDirection)
                return IsSingle(a.Shape) ? c.Ui("aim/how/way-tile") : c.Ui("aim/how/way-area", area, tiles);

            if (a.Mode == TargetMode.PickActor)
                return IsSingle(a.Shape) ? c.Ui("aim/how/unit-alone", ("reach", Reach(c, a))) : c.Ui("aim/how/unit-area", ("reach", Reach(c, a)), area, tiles);

            if (a.Filter == TargetFilter.EmptyOnly)
            {
                if (a.Afterimage > 0) return c.Ui("aim/how/afterimage", ("tiles", a.Afterimage));
                if (a.Vaults) return c.Ui("aim/how/vault");
                if (IsSingle(a.Shape)) return c.Ui(a.AdjacentOnly ? "aim/how/empty-adjacent" : "aim/how/empty-any");
                return c.Ui(a.AdjacentOnly ? "aim/how/empty-adjacent-area" : "aim/how/empty-any-area", area, tiles);
            }
            if (a.Magnetizes > 0) return c.Ui(a.Radius == 1 ? "aim/how/magnetize-1" : "aim/how/magnetize", ("radius", a.Radius), ("pull", a.Magnetizes));
            if (IsSingle(a.Shape)) return c.Ui(a.AdjacentOnly ? "aim/how/tile-adjacent" : "aim/how/tile-any");
            return c.Ui(a.AdjacentOnly ? "aim/how/tile-adjacent-area" : "aim/how/tile-any-area", area, tiles);
        }

        /// <summary>The targets: you, an ally, a foe, anyone or every one of a side, with any special condition, and how many
        /// it can catch at most. Worded ui:aim/who/&lt;id&gt;, {only} filled from ui:aim/only (GG-T3202).</summary>
        public static string Who(ContentDb c, AbilityDef a)
        {
            if (a == null) return "";
            if (a.Trigger != null || a.Kind == AbilityKind.Passive || a.Kind == AbilityKind.Reactive) return c.Ui("aim/who/trigger");
            if (a.Escape) return c.Ui("aim/who/escape");
            if (a.Revives) return c.Ui("aim/who/revives");
            if (a.Vanishes) return c.Ui("aim/who/vanishes");
            if (a.IsTeleport || a.Afterimage > 0 || a.Vaults) return c.Ui("aim/who/moves-you");
            if (a.Shape == TargetShape.Self) return c.Ui("aim/who/self");
            var only = ("only", (object)Only(c, a));
            var upTo = ("tiles", (object)Cells(a.Shape, a.Radius));
            if (a.Shape == TargetShape.AllEnemies) return c.Ui("aim/who/every-foe", only);
            if (a.Shape == TargetShape.AllAllies) return c.Ui("aim/who/every-ally", only);
            if (a.GrantsAbilityCurrency100s > 0 && a.BaseDamage <= 0 && a.BaseHeal <= 0 && string.IsNullOrEmpty(a.ApplyBuff)) return c.Ui("aim/who/mana");
            if (a.Tame > 0f) return c.Ui("aim/who/tame");
            if (a.StealsBoon) return c.Ui("aim/who/steals-boon");
            if (a.RedirectsDebuffs) return c.Ui("aim/who/redirects-debuff");
            if (a.Magnetizes > 0) return c.Ui("aim/who/magnetize", only, upTo);

            if (a.Mode == TargetMode.PickMulti)
                return c.Ui(a.Filter == TargetFilter.EnemyOnly ? "aim/who/picks-foes" : a.Filter == TargetFilter.AllyOnly ? "aim/who/picks-allies" : "aim/who/picks-units",
                    ("picks", a.MaxPicks), only);

            bool single = IsSingle(a.Shape);
            bool youInArea = a.Mode == TargetMode.Auto;
            string id;
            switch (a.Filter)
            {
                case TargetFilter.EnemyOnly:
                    id = single ? "one-foe" : "area-foes";
                    break;
                case TargetFilter.AllyOnly:
                    id = single ? (a.AdjacentOnly ? "one-ally-beside" : "one-ally") : youInArea ? "area-allies-you" : "area-allies";
                    break;
                case TargetFilter.EmptyOnly:
                    id = single ? "empty-tile" : "empty-area";
                    break;
                default:
                    id = single ? "one-unit" : youInArea ? "area-all-you" : "area-all";
                    break;
            }
            return c.Ui(a.SwapsPlaces ? "aim/who/swaps" : "aim/who/sentence", ("who", c.Ui("aim/who/" + id, upTo)), only);
        }

        private static string Only(ContentDb c, AbilityDef a) => string.IsNullOrEmpty(a.OnlyVsTag) ? "" : c.Ui("aim/only", ("tag", a.OnlyVsTag));

        private static string Reach(ContentDb c, AbilityDef a) =>
            a.AdjacentOnly ? c.Ui("aim/reach/adjacent")
            : a.MaxRange > 0 ? c.Ui(a.MaxRange == 1 ? "aim/reach/within-1" : "aim/reach/within", ("tiles", a.MaxRange))
            : c.Ui("aim/reach/anywhere");

        private static bool IsSingle(TargetShape s) => s == TargetShape.SingleActor || s == TargetShape.SingleTile;

        private static string Area(ContentDb c, TargetShape shape, int r)
        {
            switch (shape)
            {
                case TargetShape.Square: return c.Ui("aim/area/square", ("side", 2 * r + 1));
                case TargetShape.Diamond: return c.Ui(r == 1 ? "aim/area/diamond-1" : "aim/area/diamond", ("radius", r));
                case TargetShape.Cross: return c.Ui(r == 1 ? "aim/area/cross-1" : "aim/area/cross", ("radius", r));
                case TargetShape.Plus: return c.Ui("aim/area/plus");
                case TargetShape.Row: return c.Ui("aim/area/row");
                case TargetShape.Column: return c.Ui("aim/area/column");
                case TargetShape.Wall: return c.Ui("aim/area/wall", ("tiles", 2 * r + 1));
                default: return c.Ui("aim/area/tile");
            }
        }

        /// <summary>The most board tiles the shape can cover from any anchor (a wall either way round): the most units it
        /// can catch, one tile each.</summary>
        public static int Cells(TargetShape shape, int r)
        {
            int best = 0;
            for (int y = 0; y < BattleConfig.Rows; y++)
                for (int x = 0; x < BattleConfig.Cols; x++)
                {
                    var at = new Coord(x, y);
                    best = Math.Max(best, TargetResolver.Tiles(at, shape, r).Count);
                    if (shape == TargetShape.Wall) best = Math.Max(best, TargetResolver.Tiles(at, shape, r, new Coord(x - 1, y)).Count);
                }
            return best;
        }
    }
}
