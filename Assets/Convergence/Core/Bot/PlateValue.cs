using System;
using System.Collections.Generic;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Core.Bot
{
    /// <summary>
    /// GG-T3232 (epic GG-T3210 decision 13): how the hero bot prices plate walls in pips. Each wall counts on its own side
    /// only (GG-T3287): an open side is flesh, priced as any foe, and every plate value here is 0 from it. Weights are
    /// hand-tuned feel (GOLDEN RULE), not damage math.
    /// </summary>
    public static class PlateValue
    {
        /// <summary>A pincer blow a wall eats outright: the flat cost a plated-side attacker carried before pips.</summary>
        public const float BlockedHit = 4f;
        /// <summary>Each pip a pincer blow knocks off, kept under <see cref="BlockedHit"/> so one strike into a standing wall still costs.</summary>
        public const float PincerPip = 3f;
        /// <summary>Each pip a skill or debuff strips (Sundering Blow, Shredded).</summary>
        public const float StripPip = 3.75f;
        /// <summary>Emptying a wall: the side is flesh from then on.</summary>
        public const float BreakBonus = 6f;
        /// <summary>A strip that leaves the wall standing still brings the break a turn nearer.</summary>
        public const float DentBonus = 2f;
        /// <summary>GG-T3294: a broken wall whose opposite side is open too: the pincer axis through it lands on flesh both ways next window.</summary>
        public const float OpensPincer = 4f;
        /// <summary>GG-T3294: a one-tile foe's broken side no longer refuses a slide, a swap lane through it.</summary>
        public const float OpensLane = 2f;
        /// <summary>Shattering an unyielding wall: nothing else from that side ever gets through it.</summary>
        public const float UnyieldingShatter = 20f;
        /// <summary>Each pip still on an unyielding wall a shatter takes off.</summary>
        public const float UnyieldingShatterPip = 1.25f;
        /// <summary>Shattering an ordinary wall: a flat worth before its pips.</summary>
        public const float ShatterBase = 3f;
        /// <summary>Each pip still on an ordinary wall a shatter takes off (a strip would have got them a few at a time).</summary>
        public const float ShatterPip = 2.5f;

        /// <summary>What <paramref name="att"/>, striking from <paramref name="at"/> in a pincer, adds or costs against the wall on
        /// that side of <paramref name="o"/>, beyond the pincer itself. 0 from an open side. An unyielding wall eats the blow
        /// (<see cref="BlockedHit"/> off). Otherwise each of the weapon's strikes knocks a pip (<see cref="Formulas.StrikesOf"/>),
        /// emptying the wall earns <see cref="BreakBonus"/>, and the strikes to spare carry their share of the hit back onto the
        /// body, as <c>PlateAbsorbs</c> deals it.</summary>
        public static float PincerAttacker(ContentDb db, Unit o, Unit att, Coord at) =>
            o == null ? 0f : Attacker(db, o, att, o.Facing, BattleRunner.SideOf(o, at));

        /// <summary><see cref="PincerAttacker"/> for an attacker on <paramref name="edge"/> of <paramref name="o"/> as if it faced
        /// <paramref name="facing"/> (GG-T3294: a setup judged against the foe's next facing). A blow that empties the wall
        /// also earns what the opened side gives the party (<see cref="Opens"/>).</summary>
        private static float Attacker(ContentDb db, Unit o, Unit att, Coord facing, Coord edge)
        {
            var w = WallUnder(o, facing, edge);
            if (w == null) return 0f;
            if (w.Unyielding) return -BlockedHit;
            int strikes = Math.Max(1, Formulas.StrikesOf(db, att));
            int stripped = Math.Min(strikes, w.Pips);
            float spill = (strikes - stripped) / (float)strikes;
            float v = stripped * PincerPip - BlockedHit * (1f - spill);
            return stripped >= w.Pips ? v + BreakBonus + Opens(o, facing, edge) : v;
        }

        /// <summary>GG-T3294: what breaking the wall on <paramref name="edge"/> opens: the pincer axis through it when the
        /// opposite side is open too (<see cref="OpensPincer"/>), and a swap lane through a one-tile foe (<see cref="OpensLane"/>).</summary>
        private static float Opens(Unit o, Coord facing, Coord edge) =>
            (WallUnder(o, facing, new Coord(-edge.X, -edge.Y)) == null ? OpensPincer : 0f) + (o.IsMultiTile ? 0f : OpensLane);

        /// <summary>The standing wall of <paramref name="u"/> on <paramref name="edge"/> were it facing <paramref name="facing"/>.</summary>
        private static ArmorWall WallUnder(Unit u, Coord facing, Coord edge)
        {
            foreach (var w in u.Walls)
                if (w.Standing && ArmorWalls.Edge(facing, w.Side) == edge) return w;
            return null;
        }

        /// <summary>GG-T3294: what the walls add to or cost a pincer set up on <paramref name="o"/> (standing at
        /// <paramref name="at"/> in the preview), <paramref name="mover"/> on its <paramref name="moverEdge"/> now and
        /// <paramref name="partner"/> closing on the opposite edge. A setup the partner cannot close before the foe acts has to
        /// survive the foe's turn, and the foe turns its walls at its turn end, so it is judged against
        /// <see cref="NextFacing"/>, not the facing it shows now.</summary>
        public static float Setup(BattleState s, MovePreview pv, Unit o, Coord moverEdge, Unit mover, Unit partner, bool closesFirst)
        {
            if (o == null || !o.HasPlate) return 0f;
            var facing = closesFirst ? o.Facing : NextFacing(s, pv, o);
            return Attacker(s.Content, o, mover, facing, moverEdge) + Attacker(s.Content, o, partner, facing, new Coord(-moverEdge.X, -moverEdge.Y));
        }

        /// <summary>GG-T3294: the facing <paramref name="o"/> turns to at its next turn end (<see cref="PlateFacing.Best"/>) on the
        /// board <paramref name="pv"/> previews. Moves the units to their previewed tiles for the question and puts them back.</summary>
        public static Coord NextFacing(BattleState s, MovePreview pv, Unit o)
        {
            var moved = new List<(Unit, Coord)>();
            try
            {
                foreach (var kv in pv.Positions)
                    if (s.UnitById(kv.Key) is Unit u && u.Pos != kv.Value) { moved.Add((u, u.Pos)); u.Pos = kv.Value; }
                return PlateFacing.Best(s, o) ?? o.Facing;
            }
            finally { foreach (var (u, p) in moved) u.Pos = p; }
        }

        /// <summary>GG-T3294 (GG-T3288): does a standing wall refuse a step of <paramref name="path"/> walked by
        /// <paramref name="mover"/>? The engine stops the drag at it, so the bot drops the path before previewing it.</summary>
        public static bool Refused(BattleState s, Unit mover, List<Coord> path)
        {
            var from = mover.Pos;
            foreach (var step in path)
            {
                var occ = s.UnitAt(step);
                if (occ != null && occ != mover && ArmorWalls.Blocks(occ, from)) return true;
                from = step;
            }
            return false;
        }

        /// <summary>What ability <paramref name="a"/> does to the wall on <paramref name="side"/> of <paramref name="t"/>: a shatter
        /// (<see cref="Shatter"/>) or a Sundering Blow's strip (<see cref="Sunder"/>); 0 from an open side.</summary>
        public static float Ability(Unit t, AbilityDef a, Coord side)
        {
            if (a == null || !BattleRunner.PlateGuards(t, side)) return 0f;
            if (a.ShattersPlate) return Shatter(t, side); // GG-T2069: Sunder an unyielding plate
            return a.SunderPips > 0 ? Sunder(t, side, a.SunderPips) : 0f;
        }

        /// <summary>GG-T2069: what shattering the wall on <paramref name="side"/> of this foe outright is worth (GG-T3287: that
        /// wall only). An unyielding wall stops every ordinary blow from its side, so breaking it is worth more than any hit;
        /// an ordinary wall counts by what is left of it.</summary>
        public static float Shatter(Unit t, Coord side)
        {
            var w = t?.WallOn(side);
            if (w == null) return 0f;
            return w.Unyielding ? UnyieldingShatter + w.Pips * UnyieldingShatterPip : ShatterBase + w.Pips * ShatterPip;
        }

        /// <summary>GG-T3328: what stripping <paramref name="pips"/> off <paramref name="w"/> is worth, the one price Sunder and
        /// Shredded share.</summary>
        private static float Strip(ArmorWall w, int pips) => Math.Min(pips, w.Pips) * StripPip + (w.Pips <= pips ? BreakBonus : DentBonus);

        /// <summary>GG-T3230: what knocking <paramref name="pips"/> off the wall on <paramref name="side"/> is worth (a Sundering
        /// Blow): the pips it takes, more when they break it; nothing on an unyielding wall, which clangs.</summary>
        public static float Sunder(Unit t, Coord side, int pips)
        {
            var w = t?.WallOn(side);
            if (w == null || pips <= 0 || w.Unyielding) return 0f;
            return Strip(w, pips);
        }

        /// <summary>GG-T864: what a Shredded-style debuff (plate chip, extra Physical damage taken) is worth on this foe.
        /// The plate bite counts only on the wall on <paramref name="side"/>, the side the caster strikes (GG-T3287; more when
        /// it breaks that wall off); a fresh stack counts by how tough the foe is (VIT, Heavy) and how much of it is left to
        /// hit. Nothing on a soft, nearly dead or fully stacked foe without a plate, so the bot keeps Flay for the plated and
        /// Heavy foes it answers.</summary>
        public static float Shred(Unit t, BuffDef d, Coord side)
        {
            if (t == null || d == null || d.Kind != BuffKind.Debuff || (d.PlateChip <= 0 && d.PhysicalDamageTakenBonus <= 0f)) return 0f;
            float v = 0f;
            var w = t.WallOn(side);
            if (d.PlateChip > 0 && w != null && !w.Unyielding)
                v += Strip(w, d.PlateChip);
            int stacks = 0;
            foreach (var b in t.Buffs) if (b.Def.Id == d.Id) stacks++;
            bool fresh = stacks == 0 || (d.Stacking == BuffStacking.Stack && (d.MaxStacks <= 0 || stacks < d.MaxStacks));
            if (fresh && d.PhysicalDamageTakenBonus > 0f)
            {
                float tough = Math.Max(0.5f, Math.Min(3f, t.Effective.Vitality / 15f)) + (t.IsHeavy ? 1f : 0f);
                v += d.PhysicalDamageTakenBonus * 30f * tough * t.HpFraction;
            }
            return v;
        }
    }
}
