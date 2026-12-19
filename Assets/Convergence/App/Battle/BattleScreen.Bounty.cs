using System.Collections;
using Convergence.Core.Battle;
using UnityEngine;

namespace Convergence.App
{
    public sealed partial class BattleScreen
    {
        /// <summary>A bounty target (§22.4, GG-T431) arrives or falls. Arriving: a banner with its title, a war cry and a
        /// pop of the unit wearing the skull. Falling: a "BOUNTY SLAIN" float and the pickup cue, since its reward now waits at the board.</summary>
        private IEnumerator BountyAnim(BountyTargetEvent e)
        {
            if (!e.Slain)
            {
                ShowBanner(UiText.Get("bounty/banner", ("title", e.Title)), BountySkull.Icon); // GG-T3564: the set's skull, not a ☠ in the text
                App.Audio.Sfx("battle.warcry");
                if (board.Units.TryGetValue(e.UnitId, out var v)) App.StartCoroutine(Tween.Pop(v.Root, 1.15f, Timing.Emphasis));
                yield return FloatText(e.UnitId, CombatTextKind.Callout, UiText.Get("bounty/float"), 0.9f, 0.8f, Palette.Bad);
                yield break;
            }
            App.Audio.Sfx("battle.pickup");
            ShowBanner(UiText.Get("bounty/slain", ("title", e.Title)), BountySkull.Icon);
            yield return FloatText(e.UnitId, CombatTextKind.Callout, UiText.Get("bounty/slain-float"), 0.9f, 0.8f, Palette.Gold);
        }
    }
}
