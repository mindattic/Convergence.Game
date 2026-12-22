using System;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    // MA:PLAN(GG-T2715) Draw, Open, Silhouette (MA:ARCH in Core/Content/HeroSources.cs).
    /// <summary>GG-T2715: an unmet hero's card: the blacked-out figure, the rumour of where to find them, and Go to when the
    /// place is open.</summary>
    internal static class HeroRumourCard
    {
        /// <summary>Draws <paramref name="r"/> into <paramref name="parent"/>.</summary>
        public static void Draw(VisualElement parent, HeroRumour r, Action onGo = null) => throw new NotImplementedException();

        /// <summary>The card on a sheet of its own.</summary>
        public static void Open(HeroRumour r) => throw new NotImplementedException();

        /// <summary>Blacks out an icon's art: someone or something not met yet.</summary>
        public static void Silhouette(VisualElement icon) => throw new NotImplementedException();
    }
}
