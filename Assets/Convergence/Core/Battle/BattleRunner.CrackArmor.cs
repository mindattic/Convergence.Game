using System;
using System.Collections.Generic;
using Convergence.Core.Content;

namespace Convergence.Core.Battle
{
    /// <summary>
    /// GG-T3263 (Crack Armor, epic GG-T3238 decisions 7 and 13; owner GG-T3275: "the whole point of armor is that it
    /// protects a side"): the Sunder passive, lent in the Prep phase before the blows. On each trapped foe it knocks its
    /// Magnitude pips (whole, capped at <see cref="BattleConfig.PassiveMaxSunderPips"/>, never scaled by the bond) off the
    /// wall on the side the attacker it is lent to strikes from, through <see cref="StripPips"/> as
    /// <see cref="PlateSource.Sunder"/>. An open side is left alone; an unyielding wall clangs for 0. Two Crack Armor
    /// supporters strip twice. Nothing reaches a plate from an open side, so a pincer with no wall facing the attacker
    /// announces Capped. No Rng is drawn.
    /// </summary>
    internal sealed partial class BattleRunner
    {
        /// <summary>The <see cref="PlateHitEvent.AbilityId"/> a Crack Armor strip carries (telemetry reads
        /// "sunder:passive:&lt;id&gt;").</summary>
        public static string PassiveSource(PassiveDef passive) => "passive:" + passive.Id;

        /// <summary>Whole pips one Sunder passive knocks off: Magnitude rounded, 0..<see cref="BattleConfig.PassiveMaxSunderPips"/>.</summary>
        public static int SunderPipsOf(float magnitude) =>
            Math.Max(0, Math.Min(BattleConfig.PassiveMaxSunderPips, (int)Math.Round(magnitude)));

        /// <summary>The wall of <paramref name="target"/> facing <paramref name="attacker"/>, or null when that side is open.</summary>
        private static ArmorWall WallFacing(Unit target, Unit attacker) =>
            target.HasPlate ? target.WallOn(SideOf(target, attacker)) : null;

        /// <summary>Can Crack Armor lent to <paramref name="attacker"/> take a pip off any of <paramref name="targets"/>
        /// (a yielding wall stands on the side the attacker strikes from)? False makes the announcement Capped.</summary>
        private static bool CracksAny(Unit attacker, List<Unit> targets, float magnitude)
        {
            if (SunderPipsOf(magnitude) <= 0) return false;
            foreach (var t in targets)
            {
                var wall = t.Alive && t.Team != attacker.Team ? WallFacing(t, attacker) : null;
                if (wall != null && !wall.Unyielding) return true;
            }
            return false;
        }

        /// <summary>Strips the passive's pips off each trapped foe's wall on <paramref name="attacker"/>'s side; an open side
        /// is untouched (no event), an unyielding wall clangs (a 0 <see cref="PlateHitEvent"/>).</summary>
        private void CrackArmor(Unit sup, Unit attacker, List<Unit> targets, float magnitude, PassiveDef passive)
        {
            int pips = SunderPipsOf(magnitude);
            if (pips <= 0 || !attacker.Alive) return;
            string source = passive != null ? PassiveSource(passive) : null;
            foreach (var t in targets)
            {
                if (!t.Alive || t.Team == attacker.Team || S.IsOver) continue;
                var wall = WallFacing(t, attacker);
                if (wall != null) StripPips(t, wall, sup.Id, pips, PlateSource.Sunder, source, false);
            }
        }
    }
}
