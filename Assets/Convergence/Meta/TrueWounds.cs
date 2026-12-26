using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>GG-T2685 (BIBLE §34.7): true wounds. A hero knocked out in battle (down when the battle ends; a lost battle
    /// wounds nobody, GG-T3788) gains one (<see cref="HeroSave.TrueWounds"/>). Each cuts that hero's max HP by <see cref="Share"/> of its base,
    /// stacking, never below <see cref="Floor"/> (<see cref="Scale"/>, applied through <see cref="BattleFactory.SpecFor"/> so
    /// the battle, <see cref="Progression.Preview"/>, the retreat floor and the Medic Wagon all read the lowered max). A camp
    /// rest or a wipe heals HP only up to that lowered max (Hp 0 = full, as everywhere in the save); only resting at or
    /// reaching a settlement (<see cref="Checkpoints.Rest"/>) clears them (<see cref="HealAll"/>).</summary>
    public static class TrueWoundRules
    {
        /// <summary>Each wound takes this share of the hero's base max HP (§34.7: about 20%).</summary>
        public const float Share = 0.20f;
        /// <summary>Wounds never take a hero below this share of base max HP (tuned in build, GG-T2685; 40% before GG-T3788): two
        /// wounds reach it. At 40% a party five stages from a settlement met The Reddenwood's hardest fights on half its health.</summary>
        public const float Floor = 0.60f;
        /// <summary>Wounds counted at most: past this the floor holds, so more add nothing.</summary>
        public static readonly int MaxCount = (int)Math.Round((1f - Floor) / Share);

        /// <summary>The share of base max HP <paramref name="wounds"/> true wounds leave (1 = unwounded).</summary>
        public static float Scale(int wounds) => wounds <= 0 ? 1f : Math.Max(Floor, 1f - Share * wounds);

        public static float Scale(HeroSave h) => Scale(h?.TrueWounds ?? 0);

        /// <summary>Gives <paramref name="h"/> one true wound (counted up to <see cref="MaxCount"/>). Returns true when it took one.</summary>
        public static bool Wound(HeroSave h)
        {
            if (h == null) return false;
            if (h.TrueWounds >= MaxCount) { h.TrueWounds = MaxCount; return false; }
            h.TrueWounds++;
            return true;
        }

        /// <summary>A finished battle: every one of the save's own heroes down at its end (a guest or wanderer isn't the
        /// save's) takes a true wound, and each wound a tagged enemy skill gave (GG-T2686, §34.7.1,
        /// <see cref="BattleResults.TrueWounds"/>) is added too, so a hero both cut and knocked out takes two (capped at
        /// <see cref="MaxCount"/>). GG-T3788: a lost battle costs only that fight (§34.12.6), so it wounds nobody: its wounds made
        /// every retry harder than the try before, with no settlement within reach. Returns the class ids wounded, each once.</summary>
        public static List<string> AfterBattle(SaveData s, BattleState battle)
        {
            var hurt = new List<string>();
            if (s == null || battle == null || battle.Phase == BattlePhase.Defeat) return hurt;
            foreach (var u in battle.Units.Where(u => u.IsHero && !u.IsVisitor && !u.IsGuest && !u.Alive))
                if (Wound(s.Hero(u.Def.Id))) hurt.Add(u.Def.Id);
            var skill = battle.Results?.TrueWounds;
            if (skill != null)
                foreach (var kv in skill.OrderBy(kv => kv.Key, StringComparer.Ordinal))
                    for (int i = 0; i < kv.Value; i++)
                        if (Wound(s.Hero(kv.Key)) && !hurt.Contains(kv.Key)) hurt.Add(kv.Key);
            return hurt;
        }

        /// <summary>A settlement's rest: every true wound on the roster is healed. Returns each hero healed (class id) with
        /// the wounds it had, in roster order (GG-T2687: the arrival names them, <see cref="HealedLine"/>).</summary>
        public static List<(string ClassId, int Wounds)> HealAll(SaveData s)
        {
            var healed = new List<(string ClassId, int Wounds)>();
            if (s == null) return healed;
            foreach (var h in s.Roster)
            {
                if (h == null) continue;
                if (h.TrueWounds > 0) healed.Add((h.ClassId, h.TrueWounds));
                h.TrueWounds = 0;
            }
            return healed;
        }

        /// <summary>GG-T3788: a region won: the party goes on whole, so the next region's first stages, which no settlement stands
        /// before, are met without the last region's wounds. Nothing is reported as wounded by the battle that won it.</summary>
        public static void RegionWon(SaveData s, List<string> woundedNow)
        {
            HealAll(s);
            s?.HealParty();
            woundedNow?.Clear();
        }

        /// <summary>GG-T2687: the arrival's line naming the wounds a settlement healed ("True wounds healed: Ranger (2),
        /// Cleric."), or null when none were.</summary>
        public static string HealedLine(ContentDb c, SaveData s, List<(string ClassId, int Wounds)> healed)
        {
            if (healed == null || healed.Count == 0) return null;
            var names = healed.Select(x => HeroNames.Short(c, s, x.ClassId) + (x.Wounds > 1 ? $" ({x.Wounds})" : ""));
            int total = healed.Sum(x => x.Wounds);
            return c.Ui(total == 1 ? "wound/healed-one" : "wound/healed", ("heroes", string.Join(", ", names)));
        }
    }
}
