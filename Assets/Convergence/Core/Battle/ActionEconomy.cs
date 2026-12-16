namespace Convergence.Core.Battle
{
    /// <summary>
    /// The action economy (epic GG-T3335 decision 2, GG-T3339): what a hero's abilities spend. Copied from
    /// <see cref="BattleSetup.ActionEconomy"/> to <see cref="BattleState.ActionEconomy"/> and recorded with the battle
    /// (<see cref="BattleRecorder"/>, <see cref="CommandCodec.ReadActionEconomy"/>) the way <see cref="TurnMode"/> is, so a
    /// replay reproduces it. Only the TurnRules seam may read it (<see cref="TurnRules.Economy"/>). Append new values at the
    /// end; the recorded name, not the number, is what persists.
    /// </summary>
    public enum ActionEconomy
    {
        /// <summary>Today's rules and the default.</summary>
        Today = 0,
        /// <summary>The one shared ability-currency bar arm ({AbilityCurrency} on screen). Until its rules land (GG-T3340) it plays exactly like Today.</summary>
        SharedBar = 1,
    }
}
