using System.Collections;
using Convergence.App.Dev;
using Convergence.Core.Battle;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>GG-T3407: the results line "Combo bonus: +12% XP, +8% gold". It appears after a beat with the best combo's own
    /// rank cue and counts up. Its two timings are feel dials (docs/FEEL_LAB.md, Hit Lab), read as it plays.</summary>
    public static class ComboBonusLine
    {
        public const string RevealDial = "results.combo-reveal", CountUpDial = "results.combo-count-up";
        /// <summary>Seconds after the results open before the line appears: it follows the title's cue.</summary>
        public const float RevealSeconds = 0.6f;
        /// <summary>Seconds the percents take to count up from 0.</summary>
        public const float CountUpSeconds = 0.5f;

        public static string Words(int xp, int gold) => UiText.Get("results/combo-bonus", ("xp", xp), ("gold", gold));

        /// <summary>The line as a row, at its final numbers.</summary>
        public static VisualElement Row(ComboBonus bonus, VisualElement parent)
        {
            var row = Ui.MenuRow(Words(bonus.XpPercent, bonus.GoldPercent), null, null, parent)
                .WithKindIcon(RowKind.Hero, Art.UiIcon("battle-perform"));
            row.name = "results-combo-bonus";
            row.Q<Label>("label").AddToClassList("gold");
            return row;
        }

        /// <summary>Hides <paramref name="row"/>, brings it in and counts it up. Reduce Motion shows the final numbers at once.</summary>
        public static IEnumerator Play(VisualElement row, ComboBonus bonus, ComboRank best)
        {
            var label = row.Q<Label>("label");
            bool calm = GameApp.I.Settings.ReduceMotion;
            row.style.opacity = 0f;
            if (!calm) label.text = Words(0, 0);
            yield return Tween.Wait(FeelDials.Get(RevealDial));
            row.style.opacity = 1f;
            string cue = BattleScreen.ComboRankCue(best);
            if (cue != null) GameApp.I.Audio.Sfx(cue);
            if (calm) yield break;
            yield return Tween.Run(FeelDials.Get(CountUpDial), k =>
                label.text = Words(Mathf.RoundToInt(bonus.XpPercent * k), Mathf.RoundToInt(bonus.GoldPercent * k)));
            label.text = Words(bonus.XpPercent, bonus.GoldPercent);
            yield return Tween.Pop(row, 1.12f, 0.18f);
        }
    }
}
