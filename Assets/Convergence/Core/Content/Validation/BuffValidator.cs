using System;
using System.Collections.Generic;
using static Convergence.Core.Content.ContentLoader;

namespace Convergence.Core.Content
{
    /// <summary>The buffs.json checks. Part of <see cref="ContentLoader.Validate"/>.</summary>
    internal static class BuffValidator
    {
        internal static void Validate(ContentDb db, List<string> p)
        {
            var need = new ValidationRefs(db, p);
            foreach (var b in db.Buffs.Values)
            {
                need.Buff(b.OnExpireApply, $"buff {b.Id}");
                foreach (var c in b.Cancels ?? new List<string>())
                {
                    need.Buff(c, $"buff {b.Id} Cancels");
                    if (string.Equals(c, b.Id, StringComparison.OrdinalIgnoreCase)) p.Add($"buff {b.Id}: Cancels itself (GG-T667)");
                }
                // GG-T3259: Whetstone's weapon debuffs, honed's physical bonus and steadfast's wards.
                if (b.WeaponDebuff && b.Kind != BuffKind.Debuff) p.Add($"buff {b.Id}: WeaponDebuff must be a Debuff (GG-T3259)");
                if (!(b.PhysicalDamageDealtBonus >= 0f && b.PhysicalDamageDealtBonus <= 1f))
                    p.Add($"buff {b.Id}: PhysicalDamageDealtBonus {b.PhysicalDamageDealtBonus} outside 0..1 (GG-T3259)");
                if (b.Wards != null && b.Wards.Count > 0)
                {
                    if (b.Kind != BuffKind.Buff) p.Add($"buff {b.Id}: Wards must be on a Buff (GG-T3259)");
                    foreach (var w in b.Wards)
                    {
                        need.Buff(w, $"buff {b.Id} Wards");
                        if (string.Equals(w, b.Id, StringComparison.OrdinalIgnoreCase)) p.Add($"buff {b.Id}: Wards itself (GG-T3259)");
                    }
                }
                if (b.Intercepts && b.Kind != BuffKind.Buff) p.Add($"buff {b.Id}: Intercepts must be a Buff (GG-T533)");
                if (b.Hides && (b.Kind != BuffKind.Buff || !b.EndsOnAction)) p.Add($"buff {b.Id}: Hides must be a Buff that EndsOnAction (GG-T2440)");
                if (b.Frightens && b.Kind != BuffKind.Debuff) p.Add($"buff {b.Id}: Frightens must be a Debuff (GG-T917)");
                if (b.Frightens && b.Immobile) p.Add($"buff {b.Id}: Frightens can't also be Immobile, a frightened unit runs (GG-T917)");
                if (!(b.EvasionBonus >= -Rules.Formulas.EvasionCap && b.EvasionBonus <= Rules.Formulas.EvasionCap))
                    p.Add($"buff {b.Id}: EvasionBonus {b.EvasionBonus} outside -{Rules.Formulas.EvasionCap}..{Rules.Formulas.EvasionCap} (GG-T297)");
                // GG-T2580: every buff runs out (none is permanent), ticks never go negative, and a multiplier scales, never flips.
                if (b.Duration <= 0) p.Add($"buff {b.Id}: Duration {b.Duration} must be positive");
                if (b.DamagePerTick < 0 || b.HealPerTick < 0) p.Add($"buff {b.Id}: DamagePerTick and HealPerTick can't be negative");
                if (!(b.IncomingDamageMultiplier >= 0 && b.OutgoingDamageMultiplier >= 0 && b.TimelineSpeedMultiplier >= 0 && b.AccuracyMultiplier >= 0))
                    p.Add($"buff {b.Id}: a damage, timeline speed or accuracy multiplier can't be negative");
            }
        }
    }
}
