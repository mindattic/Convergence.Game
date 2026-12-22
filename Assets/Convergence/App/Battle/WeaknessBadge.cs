using System.Linq;
using Convergence.Core.Battle;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    // MA:ARCH(GG-T3745 < GG-T3403) What a foe is weak to, on its tile: the element icons once the first kill of its kind has
    // taught them (BestiaryKnowledge.Weaknesses through BattleScreen's one KnowsWeaknesses gate), "?" before, nothing when it has
    // none. BattleScreen.SyncAll calls Sync. It sits inside the armor walls' thickness, at the corner no other badge uses, and
    // takes no taps: the hold card's element row (Ui.ElementChips, which says "Weakness: ?" while unknown) explains it.
    public static class WeaknessBadge
    {
        /// <summary>Draws, changes or hides the badge on foe <paramref name="u"/>'s tile.</summary>
        public static void Sync(UnitView v, Unit u, bool known)
        {
            // A prone foe shows only its card back.
            bool foe = !u.IsHero && !u.IsNeutral && !u.IsCorpse && !u.IsProne;
            var weak = foe && known ? BestiaryKnowledge.Weaknesses(u.Def) : null;
            string shows = !foe ? "" : !known ? "?" : string.Join(",", weak);
            string name = "weakness-" + u.Id;
            var badge = v.Root.Q(name);
            if ((badge?.userData as string ?? "") == shows) return;
            badge?.RemoveFromHierarchy();
            if (shows.Length == 0) return;

            badge = new VisualElement { name = name, pickingMode = PickingMode.Ignore, userData = shows };
            Ui.NoTip(badge, "board stays tappable: the unit hold card's element row explains it");
            badge.style.position = Position.Absolute;
            badge.style.flexDirection = FlexDirection.Row;
            badge.style.left = badge.style.top = HitFeel.WallThick + Space.S4;
            if (!known) Mark(badge).Add(Unknown());
            else foreach (var t in weak) Mark(badge).style.backgroundImage = new StyleBackground(Art.UiIcon(RowIcon.ElementId(t)));
            v.Root.Add(badge);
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
