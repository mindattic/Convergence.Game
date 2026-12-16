using System.Collections.Generic;

namespace Convergence.Core.Battle
{
    /// <summary>
    /// The turn modes a battle may be played in (bible §2.13). Since GG-T2445 (owner 2026-12-07) that is Mode A alone; the
    /// Settings and New Game pickers are gone, and <see cref="TurnModeSetting.Resolve"/> turns any retired mode into
    /// <see cref="Default"/>.
    /// </summary>
    public static class TurnModes
    {
        /// <summary>The one mode the game plays (owner 2026-12-07, GG-T2445): Mode A, any hero every turn. PartyWindow,
        /// UnmovedThisRound and HeroTimeline are retired from play; their rules stay in <see cref="TurnRules"/> only so
        /// recorded battles and the core tests still replay.</summary>
        public const TurnMode Default = TurnMode.AnyHeroEveryTurn;

        /// <summary>The modes a battle may be played in: only <see cref="Default"/> since GG-T2445 (the pickers are gone).</summary>
        public static readonly IReadOnlyList<TurnMode> Available = new[] { Default };

        /// <summary>Whether <paramref name="mode"/> can be played and picked (the one check the pickers use).</summary>
        public static bool IsBuilt(TurnMode mode)
        {
            for (int i = 0; i < Available.Count; i++) if (Available[i] == mode) return true;
            return false;
        }
    }
}
