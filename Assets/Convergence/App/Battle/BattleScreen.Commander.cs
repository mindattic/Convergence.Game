using System.Collections;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T1461 (§9.2.1): the Commander card, the description panel's advice. The idle hint and Ask put one line on it in
    /// the Commander's voice, a Prose bark per kind (<see cref="ProseText.AdviceKinds"/>) with {hero} and {ability} filled;
    /// it fades in with a soft cue and fades out after <see cref="AdviceSeconds"/>. No portrait: the Commander is never
    /// drawn (GG-T2189), so the card is the Commander's name over the line.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private const float AskCooldown = 3f;
        private const float AdviceFade = 0.3f;
        private float askedAt = -AskCooldown;
        /// <summary>The advice line pick; its own seed, never the battle RNG.</summary>
        private System.Random adviceRng;
        private string lastAdviceLine;
        private bool adviceFresh, adviceFading;
        private VisualElement commanderCard;

        /// <summary>Ask is offered whenever the player holds control (not on Auto, not while aiming or tap-moving).</summary>
        private bool CanAsk => !AutoPlay && CanCommand() && TargetingSlot < 0 && !TapMoving && !Coach.Active && !OrderAiming;

        /// <summary>A line of the <paramref name="kind"/> advice bark, never the last one shown, with {hero} and {ability}
        /// filled; <paramref name="fallback"/> while the bark has no text yet.</summary>
        private string CommanderLine(string kind, string fallback, string hero = null, AbilityDef ability = null)
        {
            if (App.Content == null || !App.Content.AdviceBarks.TryGetValue(kind, out var lines) || lines.Count == 0
                || lines[0] == ProseText.Placeholder(ProseText.AdviceKey + kind)) return fallback;
            adviceRng ??= new System.Random(1461);
            int i = adviceRng.Next(lines.Count);
            if (lines.Count > 1 && lines[i] == lastAdviceLine) i = (i + 1 + adviceRng.Next(lines.Count - 1)) % lines.Count;
            lastAdviceLine = lines[i];
            return Commander.Fill(lines[i], App.Save, App.Profile?.Name).Replace("{hero}", hero ?? "").Replace("{ability}", ability?.Name ?? "");
        }

        /// <summary>The card at the top of the panel: the Commander's name, Ask and the orders row (GG-T1466), then the advice line
        /// or the order being aimed when there is one.</summary>
        private void CommanderCard(VisualElement page)
        {
            bool ask = CanAsk, orders = OrdersShown;
            commanderCard = null;
            if (advice == null && !ask && !orders) return;
            var card = Ui.El("commander-card", page);
            card.name = "commander-card";
            var head = Ui.El("commander-card__head", card);
            Ui.Text(Commander.Name(App.Save, App.Profile?.Name), "small dim grow", head).name = "commander-name";
            if (ask)
            {
                var b = Ui.Button(UiText.Get("battle/ask"), Ask, "btn--small", head);
                b.name = "commander-ask";
                float wait = AskCooldown - (battleTime - askedAt);
                if (wait > 0f)
                {
                    Ui.SetEnabled(b, false);
                    b.schedule.Execute(() => Ui.SetEnabled(b, true)).StartingIn((long)(wait * 1000f));
                }
            }
            if (orders) OrdersRow(head, card);
            if (advice != null)
            {
                var line = Ui.Text(advice, "small gold commander-card__line", card);
                line.name = "advice";
            }
            commanderCard = card;
            if (!adviceFresh) return;
            adviceFresh = false;
            card.style.opacity = 0f;
            App.StartCoroutine(Tween.Fade(card, 0f, 1f, AdviceFade));
        }

        /// <summary>Ask (§9.2.1): the advice at once from the same call as the idle hint; no mana, no time, not a command, never
        /// recorded. During a drill it replays the current lesson (its focus, and the demo move's path).</summary>
        private void Ask()
        {
            if (!CanAsk || battleTime - askedAt < AskCooldown) return;
            askedAt = battleTime;
            if (TutorialActive)
            {
                ClearHint();
                FocusLesson();
                SyncPanel();
                return;
            }
            ClearHint();
            ShowHint();
            if (!hintShown || advice == null) SyncPanel();
        }

        /// <summary>The idle hint's timeout: the card fades out over time, then the line drops.</summary>
        private void FadeAdvice()
        {
            if (adviceFading) return;
            var card = commanderCard;
            if (card == null || card.panel == null) { DropAdvice(); return; }
            adviceFading = true;
            App.StartCoroutine(FadeOut(card, advice));
        }

        private IEnumerator FadeOut(VisualElement card, string line)
        {
            yield return Tween.Fade(card, 1f, 0f, AdviceFade);
            adviceFading = false;
            if (advice == line) DropAdvice();
        }
    }
}
