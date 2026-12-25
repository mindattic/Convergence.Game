using System.Collections;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    // MA:ARCH(GG-T3745 < GG-T3403) What a foe is weak to, on its tile: the element icons once the first kill of its kind has
    // taught them (BestiaryKnowledge.Weaknesses through BattleScreen's one KnowsWeaknesses gate), "?" before, nothing when it has
    // none. BattleScreen.SyncAll calls Sync. It sits inside the armor walls' thickness, at the corner no other badge uses.
    // MA:ARCH(GG-T3404) The kill that teaches the kind flips each "?" over into its elements; Sync says so and SyncAll chimes once.
    // It takes no taps: the hold card's element row (Ui.ElementChips, which says "Weakness: ?" while unknown) explains it.
    public static class WeaknessBadge
    {
        /// <summary>Draws, changes or hides the badge on foe <paramref name="u"/>'s tile. True when its "?" has just been
        /// answered: the mark flips over into the weak elements (or away, for a foe with none) and the caller chimes.</summary>
        public static bool Sync(UnitView v, Unit u, bool known)
        {
            // A prone foe shows only its card back.
            bool foe = !u.IsHero && !u.IsNeutral && !u.IsCorpse && !u.IsProne;
            var weak = foe && known ? BestiaryKnowledge.Weaknesses(u.Def) : null;
            string shows = !foe ? "" : !known ? "?" : string.Join(",", weak);
            string name = "weakness-" + u.Id;
            var badge = v.Root.Q(name);
            if ((badge?.userData as string ?? "") == shows) return false;
            bool answered = foe && known && (badge?.userData as string) == "?";
            if (answered)
            {
                // The "?" closes edge on under its own name, so a second Sync finds the new badge and leaves both be.
                badge.name = name + "-asked";
                GameApp.I.StartCoroutine(Turn(badge, 1f, 0f, 0f));
            }
            else badge?.RemoveFromHierarchy();
            if (shows.Length == 0) return answered;

            badge = new VisualElement { name = name, pickingMode = PickingMode.Ignore, userData = shows };
            Ui.NoTip(badge, "board stays tappable: the unit hold card's element row explains it");
            badge.style.position = Position.Absolute;
            badge.style.flexDirection = FlexDirection.Row;
            badge.style.left = badge.style.top = HitFeel.WallThick + Space.S4;
            if (!known) Mark(badge).Add(Unknown());
            else foreach (var t in weak) Mark(badge).style.backgroundImage = new StyleBackground(Art.UiIcon(RowIcon.ElementId(t)));
            v.Root.Add(badge);
            if (answered) GameApp.I.StartCoroutine(Turn(badge, 0f, 1f, HitFeel.FlipSeconds * 0.5f));
            return answered;
        }

        /// <summary>Half of the flip: after <paramref name="wait"/> seconds the badge turns about its upright axis (a squeeze of
        /// its width) from <paramref name="from"/> to <paramref name="to"/>; one that ends closed is removed. Reduce Motion
        /// fades instead.</summary>
        private static IEnumerator Turn(VisualElement badge, float from, float to, float wait)
        {
            void Pose(float x)
            {
                if (Tween.Calm) badge.style.opacity = Mathf.Clamp01(x);
                else badge.style.scale = new Scale(new Vector2(x, 1f));
            }
            Pose(from);
            if (wait > 0f) yield return Tween.Wait(wait);
            yield return Tween.Run(HitFeel.FlipSeconds * 0.5f, k => Pose(to > from && !Tween.Calm ? Mathf.LerpUnclamped(from, to, Ease.Back(k)) : Mathf.Lerp(from, to, k)));
            Pose(to);
            if (to <= 0f) badge.RemoveFromHierarchy();
        }

        /// <summary>One dark disc of the badge, behind an element icon or the "?".</summary>
        private static VisualElement Mark(VisualElement badge)
        {
            var disc = new VisualElement { pickingMode = PickingMode.Ignore };
            disc.style.width = disc.style.height = Size.Pip;
            disc.style.alignItems = Align.Center;
            disc.style.justifyContent = Justify.Center;
            disc.style.backgroundColor = Palette.Ink.WithA(0.85f);
            Ui.Round(disc, Size.Pip * 0.5f);
            badge.Add(disc);
            return disc;
        }

        private static Label Unknown()
        {
            var q = new Label("?") { pickingMode = PickingMode.Ignore };
            q.style.fontSize = BoardView.TileLabelFont;
            q.style.color = Palette.Text;
            Fonts.UseHeavy(q);
            return q;
        }
    }
}
