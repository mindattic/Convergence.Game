using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>GG-T3836: the one face each Camp keeper shows everywhere (caravan cards, vendor pages, Talk): the art their
    /// conversations use. A keeper with none yet shows their station's emblem, never the blank mannequin.</summary>
    internal static class CampFaces
    {
        /// <summary>A class or Portraits/ file with art, or null.</summary>
        public static string Of(string npc)
        {
            string id = null;
            switch (npc)
            {
                case CampNpcs.Alchemist: id = "alchemist"; break;
                case CampNpcs.Blacksmith: id = "tinkerer"; break;
                case CampNpcs.Enchantress: id = "whitewitch"; break;
                case CampNpcs.Innkeeper: id = "pandagirl"; break;
                case CampNpcs.Aetherist: id = "aetherist-00"; break;
            }
            return id != null && Art.HasPortrait(id) ? id : null;
        }

        /// <summary>Fills an empty <see cref="Ui.Thumb"/> with a UI icon, centred with room round it.</summary>
        public static void Emblem(VisualElement thumb, string icon)
        {
            var art = thumb.Q(Ui.ThumbArt);
            if (art == null) return;
            art.style.backgroundImage = new StyleBackground(Art.UiIcon(icon));
            art.style.left = art.style.top = Length.Percent(20);
            art.style.width = art.style.height = Length.Percent(60);
            art.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
        }
    }
}
