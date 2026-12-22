using System;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Core.Battle
{
    // MA:ARCH(GG-T3296 < GG-T3736) Flame cloak
    // What: a foe wreathed in fire. Whoever strikes it up close is scorched for a share of their own Life and set Burning,
    //       once per action. An Ice hit, water, smoke or Frozen puts it out for the rest of the battle and leaves it Wet.
    // Why:  the pincer always lands, so the price is on the striker. Answers: shoot it (reach never burns), snuff it first
    //       (Frost Flask, any Ice hit, Drench, a smoke bomb), or pay the Life and burst it.
    // Data: buffs.json `flamecloak` (Lasts, ScorchShare, ScorchBuff, SnuffedBy*); ClassDef.Cloak puts it on at spawn.
    // MA:MEMBRANE(GG-T3296) Pure reads. BattleRunner.FlameCloak.cs is the only writer; the view reads CloakScorchEvent and
    //       CloakSnuffedEvent.
    /// <summary>GG-T3296: the cloak on <see cref="UnitId"/> lashed back at <see cref="StrikerId"/>, who struck it up close. The
    /// scorch's damage and the Burning follow as their own events.</summary>
    public sealed class CloakScorchEvent : BattleEvent
    {
        public int UnitId; public int StrikerId; public string BuffId;
        public override string ToString() => $"CloakScorch #{UnitId} -> #{StrikerId}";
    }

    /// <summary>GG-T3296: the cloak on <see cref="UnitId"/> is out for the rest of the battle. <see cref="ById"/> is who put it
    /// out, or -1 when the tile it stands on did.</summary>
    public sealed class CloakSnuffedEvent : BattleEvent
    {
        public int UnitId; public int ById; public string BuffId;
        public override string ToString() => $"CloakSnuffed #{UnitId} by #{ById}";
    }

    /// <summary>GG-T3296: who a cloak burns, what puts it out, and what both are worth to the bot.</summary>
    public static class FlameCloak
    {
        /// <summary>The cloak <paramref name="u"/> wears, or null.</summary>
        public static BuffInstance Of(Unit u) => u?.Buffs.Find(b => b.Def.ScorchShare > 0f);

        /// <summary>Would <paramref name="striker"/> be burned for a weapon blow on <paramref name="foe"/> from beside it? A hero
        /// with reach never is, even point-blank: an arrow or a thrown blade does the touching.</summary>
        public static bool Burns(Unit striker, Unit foe) =>
            striker != null && foe != null && !striker.IsRanged && Triggers.Foes(striker, foe) && Of(foe) != null;

        /// <summary>The Life a scorch takes from <paramref name="striker"/>: a share of its own maximum, so it bites the same at
        /// every level. It never takes the last point: a won pincer must not fell the hero who made it.</summary>
        public static int ScorchDamage(BuffDef cloak, Unit striker) =>
            Math.Max(0, Math.Min(striker.Hp - 1, Math.Max(1, (int)Math.Round(striker.MaxHp * cloak.ScorchShare))));

        /// <summary>Does damage of <paramref name="type"/> put the cloak out?</summary>
        public static bool SnuffedBy(BuffDef cloak, DamageType type) => cloak.SnuffedByTypes.Contains(type);

        /// <summary>Does the status <paramref name="buffId"/> landing on the wearer put the cloak out?</summary>
        public static bool SnuffedBy(BuffDef cloak, string buffId) =>
            buffId != null && cloak.SnuffedByBuffs.Exists(b => string.Equals(b, buffId, StringComparison.OrdinalIgnoreCase));

        /// <summary>Would ability <paramref name="a"/>, landing on <paramref name="foe"/>, put its cloak out?</summary>
        public static bool Snuffs(AbilityDef a, Unit foe)
        {
            var cloak = Of(foe)?.Def;
            return cloak != null && (a.Snuffs || (a.BaseDamage > 0 && SnuffedBy(cloak, a.DamageType)) || SnuffedBy(cloak, a.ApplyBuff));
        }

        /// <summary>What striking <paramref name="foe"/> up close costs in the bot's eyes (a trapped foe is worth 10): most of a
        /// pincer for a hurt hero, a third of one for a healthy one, nothing when the foe is nearly down and the blow should
        /// finish it. So the bot shoots or snuffs first when it can and still closes in when it cannot.</summary>
        public static float StrikeCost(Unit striker, Unit foe)
        {
            if (!Burns(striker, foe) || foe.HpFraction < 0.25f) return 0f;
            return 2f + 4f * (1f - striker.HpFraction);
        }

        /// <summary>What putting <paramref name="foe"/>'s cloak out is worth: every close fighter still standing strikes it free.</summary>
        public static float SnuffValue(BattleState s, AbilityDef a, Unit foe)
        {
            if (!Snuffs(a, foe)) return 0f;
            int close = 0;
            foreach (var h in s.LivingList(foe.Team.Opposite())) if (!h.IsRanged) close++;
            return Math.Min(4, close) * 2.5f * (0.4f + 0.6f * foe.HpFraction);
        }
    }
}
