using System;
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
        public static float PincerAttacker(ContentDb db, Unit o, Unit att, Coord at)
        {
            var w = o?.WallOn(BattleRunner.SideOf(o, at));
            if (w == null) return 0f;
            if (w.Unyielding) return -BlockedHit;
            int strikes = Math.Max(1, Formulas.StrikesOf(db, att));
            int stripped = Math.Min(strikes, w.Pips);
            float spill = (strikes - stripped) / (float)strikes;
            return stripped * PincerPip + (stripped >= w.Pips ? BreakBonus : 0f) - BlockedHit * (1f - spill);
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
