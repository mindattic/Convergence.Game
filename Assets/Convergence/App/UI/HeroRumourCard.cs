using System;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>GG-T2715: an unmet hero's card: the blacked-out figure, the rumour of where to find them, and Go to when the
    /// place is open.</summary>
    internal static class HeroRumourCard
    {
        /// <summary>Draws <paramref name="r"/> into <paramref name="parent"/>.</summary>
        public static void Draw(VisualElement parent, HeroRumour r, Action onGo = null)
        {
            var row = Ui.El("row", parent);
            row.style.alignItems = Align.Center;
            Silhouette(row.KindIcon(RowKind.Hero, r.ClassId));
            var line = Ui.Para(r.Line, row);
            line.name = "hero-rumour";
            line.style.flexShrink = 1;
            if (!r.CanGo) return;
            RowIcon.IconButton(UiText.Get("rumour/go"), RowKind.Enter, () => { onGo?.Invoke(); Go(r); }, "btn--small", Ui.Actions(parent)).name = "hero-rumour-go";
        }

        private static void Go(HeroRumour r)
        {
            GameScreen to = r.Station == CampMenu.Summon ? new SummonScreen()
                : r.Station == CampMenu.Mercenaries ? new MercenaryScreen()
                : RegionTravelScreen.After(GameApp.I.Content, r.StageId)?.Invoke() ?? new RegionTravelScreen(r.RegionId);
            GameApp.I.Router.Push(to);
        }

        /// <summary>The card on a sheet of its own.</summary>
        public static void Open(HeroRumour r)
        {
            var sheet = Ui.Sheet("hero-rumour-sheet");
            Ui.Heading(UiText.Get("common/unknown"), sheet);
            Draw(sheet, r, () => Ui.CloseSheet(sheet, false));
        }

        /// <summary>Blacks out an icon's art: someone or something not met yet.</summary>
        public static void Silhouette(VisualElement icon)
        {
            icon.style.unityBackgroundImageTintColor = Shadow;
            icon.Query<VisualElement>().ForEach(e => e.style.unityBackgroundImageTintColor = Shadow);
        }

        /// <summary>The silhouette tint (the Bestiary's unseen tint).</summary>
        private static readonly Color Shadow = Palette.Black.WithA(0.92f);
    }
}
