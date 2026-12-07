using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T2437: the back face of an actor board tile and of a timeline diamond, the side <see cref="CardFlip"/> shows
    /// past 90°. A card-back look from tokens only: the active theme's pane colour, a pewter rim and a team-tinted
    /// emblem in the middle; never a portrait. Built hidden, filling its host; the host keeps its own corner radius.
    /// </summary>
    public static class CardBack
    {
        /// <summary>Builds a back face named <paramref name="name"/> (its emblem is <c>name-emblem</c>), rimmed
        /// <paramref name="rim"/> px. The emblem is a lozenge; on a host already turned 45° (a timeline diamond) pass
        /// <paramref name="hostTurned"/> so it still reads as a diamond on screen.</summary>
        public static VisualElement Create(string name, Color team, float rim, bool hostTurned = false)
        {
            var back = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            back.AddToClassList("card-back");
            back.style.position = Position.Absolute;
            back.style.left = back.style.top = back.style.right = back.style.bottom = Space.S0;
            var (a, b) = WindowThemes.Ends(WindowThemes.Current);
            back.style.backgroundColor = Color.Lerp(a, b, 0.5f).WithA(1f);
            back.style.borderTopWidth = back.style.borderBottomWidth = back.style.borderLeftWidth = back.style.borderRightWidth = rim;
            back.style.borderTopColor = back.style.borderBottomColor = back.style.borderLeftColor = back.style.borderRightColor = Palette.Pewter;

            var emblem = new VisualElement { name = name + "-emblem", pickingMode = PickingMode.Ignore };
            emblem.style.position = Position.Absolute;
            emblem.style.left = emblem.style.top = emblem.style.right = emblem.style.bottom = Length.Percent(hostTurned ? 30 : 33);
            emblem.style.rotate = new Rotate(new Angle(hostTurned ? 0f : 45f));
            emblem.style.borderTopWidth = emblem.style.borderBottomWidth = emblem.style.borderLeftWidth = emblem.style.borderRightWidth = Size.Hairline;
            back.Add(emblem);
            Tint(back, team);
            back.style.display = DisplayStyle.None;
            return back;
        }

        /// <summary>Re-tints a back face's emblem (a unit that changed sides).</summary>
        public static void Tint(VisualElement back, Color team)
        {
            var emblem = back?.Q(back.name + "-emblem");
            if (emblem == null) return;
            emblem.style.backgroundColor = team.WithA(0.35f);
            emblem.style.borderTopColor = emblem.style.borderBottomColor = emblem.style.borderLeftColor = emblem.style.borderRightColor = team;
        }
    }
}
