using System.Collections;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using UnityEngine;

namespace Convergence.App
{
    public sealed partial class BattleScreen
    {
        /// <summary>
        /// GG-T3268 (epic GG-T3238 decisions 6, 16, 17): a supporter passive announcing in Prep. Its float is the passive's
        /// <c>ui:passive/&lt;id&gt;/short</c> ("Cheer! +15 Hit"), its feed line names the supporter and the passive, and it
        /// sounds the passive's own <c>SupportDef.Sfx</c> (a <c>SupportSfxCues</c> id, validated) else its effect's cue. A
        /// landing passive flies to the attacker through the Prep beat; a Capped one stays over its supporter, dimmed, and
        /// reads Max (<c>ui:support/passive-max-float</c>). Reduce Motion is honoured by the shared beat and waits. The
        /// rising cut-ins and aura streams are GG-T3240's.
        /// </summary>
        private IEnumerator PassiveAnim(Unit sup, UnitView sv, SupportActionEvent sa, string label)
        {
            var passive = App.Content.TryPassive(sa.PassiveId);
            var color = SupportColor(sa.Effect);
            string sfx = passive?.Support?.Sfx;
            if (string.IsNullOrEmpty(sfx)) sfx = SupportSfx(sa.Effect);
            if (sa.Capped)
            {
                var dim = Palette.PewterLight;
                Feed(UiText.Get("support/feed-what", ("name", sup.Name), ("label", label), ("what", UiText.Get("support/passive-max"))), dim);
                App.Audio.Sfx(sfx, 0.4f, 0.85f);
                Text.Show(sv.Center(), CombatTextKind.Support, UiText.Get("support/passive-max-float", ("name", label)), 0f, dim);
                yield return Tween.Wait(ReduceMotion ? 0.08f : 0.2f);
                yield break;
            }
            string what = PassiveText.Short(App.Content, sa.PassiveId, sa.Amount);
            // A float that already names the passive ("Cheer! +15 Hit") is the whole feed line; others follow its name.
            bool named = !string.IsNullOrEmpty(label) && what.StartsWith(label, System.StringComparison.OrdinalIgnoreCase);
            Feed(named ? UiText.Get("support/feed", ("name", sup.Name), ("label", what))
                       : UiText.Get("support/feed-what", ("name", sup.Name), ("label", label), ("what", what)), color);
            App.Audio.Sfx(sfx, 0.7f, 1.2f);
            App.StartCoroutine(Tween.Pop(sv.Root, 1.12f, 0.18f));
            if (pincerBeatPhase == PincerPhase.Prep) { yield return PrepBeat(sup, sa, label, what, color, what); yield break; }
            Text.Show(sv.Center(), CombatTextKind.Support, what, 0f, color);
            yield return Tween.Wait(ReduceMotion ? 0.08f : 0.2f);
        }
    }
}
