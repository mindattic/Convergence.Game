using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// The bounty skull (§22.4, GG-T431): a dark red roundel holding the set's skull icon. Worn by a marked target on the
    /// board and printed on the board's posters, so the player learns one sign for "tougher variant, reward at the board".
    /// GG-T3564 (ICO-G1): the icon is <c>UI/Icons/map-bounty-00</c>, not a font ☠. It and hub-bounties-00 are the same
    /// picture; map-bounty is the one that already names a hunted target (the Journey's roams-here mark), where
    /// hub-bounties names the board itself, so a marked unit wears map-bounty. Trap tiles and DoT feed lines use it too.
    /// </summary>
    internal static class BountySkull
    {
        public static readonly Color Fill = Palette.Scene.SkullFill;

        /// <summary>The set's skull (GG-T3564): the bounty roundel's face, the trap tile mark and the DoT feed line's lead.</summary>
        public static Texture2D Icon => Art.UiIcon(IconId);
        public const string IconId = "map-bounty";

        public static VisualElement Make(float size, VisualElement parent = null)
        {
            var disc = new VisualElement { pickingMode = PickingMode.Ignore };
            disc.style.width = disc.style.height = size;
            Ui.Circle(disc);
            disc.style.backgroundColor = Fill;
            disc.style.borderTopWidth = disc.style.borderBottomWidth = disc.style.borderLeftWidth = disc.style.borderRightWidth = Size.Underline; // GG-T2088: the token, not a literal
            disc.style.borderTopColor = disc.style.borderBottomColor = disc.style.borderLeftColor = disc.style.borderRightColor = Palette.Bad;
            disc.style.alignItems = Align.Center;
            disc.style.justifyContent = Justify.Center;
            var icon = new VisualElement { name = "bounty-skull-icon", pickingMode = PickingMode.Ignore };
            icon.style.width = icon.style.height = size * 0.72f;
            var tex = Icon;
            if (tex != null)
            {
                icon.style.backgroundImage = new StyleBackground(tex);
                icon.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            }
            disc.Add(icon);
            parent?.Add(disc);
            return disc;
        }
    }
}
