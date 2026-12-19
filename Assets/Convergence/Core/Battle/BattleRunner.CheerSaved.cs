using Convergence.Core.Rules;

namespace Convergence.Core.Battle
{
    /// <summary>
    /// GG-T3536 (parent GG-T3270, epic GG-T3238 decision 19): which weapon blows Cheer! saved. The Accuracy passive lends
    /// its attacker points on the one hit roll (GG-T3264); a blow is "saved" when the real roll hit and was not dodged but
    /// the same roll without the loan would have missed or been dodged. Telemetry credits it to the Accuracy passive.
    /// </summary>
    internal sealed partial class BattleRunner
    {
        /// <summary>
        /// Would this blow's roll have missed (or been dodged) without <paramref name="attacker"/>'s Cheer! loan? Rolls
        /// <see cref="Formulas.Physical"/> again on a <see cref="Rng.Clone"/> of <see cref="BattleState.Rng"/> taken
        /// <b>before</b> the real roll, with <see cref="Unit.SupportAccuracy"/> 0 and every other input the same, so the
        /// same draws decide it; <c>S.Rng</c> never advances here, so seeded replays are unchanged. False (no roll at all)
        /// when nothing is lent. Call it just before the real roll, with the real roll's arguments.
        /// </summary>
        private bool MissesWithoutCheer(Unit attacker, Unit target, float multiplier, bool dodgeable, float evasionScale)
        {
            float lent = attacker.SupportAccuracy;
            if (lent <= 0f || PreviewOnly) return false;
            attacker.SupportAccuracy = 0f;
            var bare = Formulas.Physical(attacker, target, S.Rng.Clone(), multiplier, dodgeable, evasionScale);
            attacker.SupportAccuracy = lent;
            return bare.Hit == HitKind.Miss;
        }
    }
}
