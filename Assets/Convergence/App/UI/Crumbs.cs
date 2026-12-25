using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>One level of a page's breadcrumb: its id (the element is <c>crumb-&lt;id&gt;</c>), its name, and the page it opens.
    /// The last level is the page itself, with nothing to open.</summary>
    public sealed class Crumb
    {
        public readonly string Id, Label;
        public readonly Func<GameScreen> Open;

        public Crumb(string id, string label, Func<GameScreen> open = null) { Id = id; Label = label; Open = open; }
    }

    /// <summary>GG-T3817: the breadcrumb line over a drill-down page ("Heroes › Mira › Equipment"). Every level above the page is a
    /// full tap target that goes up to it (<see cref="ScreenRouter.UpTo"/>). A line too long for the page keeps every crumb on
    /// it: the far levels give up their width first, and a name wider than its crumb scrolls (<see cref="Marquee"/>).</summary>
    public static class Crumbs
    {
        /// <summary>How much sooner a level above the parent gives up width than the page and its parent do.</summary>
        private const float FarShrink = 4f;

        /// <summary>Draws <paramref name="path"/>, the root first. With <paramref name="live"/> false the levels only say where
        /// the page is (a page shown in a story has nowhere to go up to).</summary>
        public static VisualElement Bar(VisualElement parent, IReadOnlyList<Crumb> path, bool live)
        {
            var w = Ui.Panel(parent, name: "crumbs");
            Ui.Pad(w, top: Space.S0, bottom: Space.S0);
            var row = Ui.El("row", w);
            row.style.flexWrap = Wrap.NoWrap;
            row.style.alignItems = Align.Center;
            row.style.minHeight = path.Count > 1 ? Kit.Row : Kit.Button;
            for (int i = 0; i < path.Count; i++)
            {
                var crumb = path[i];
                bool last = i == path.Count - 1, opens = live && !last && crumb.Open != null;
                if (i > 0)
                {
                    var sep = Ui.Caption("›", row, "dim");
                    sep.style.flexShrink = 0;
                    Ui.Margin(sep, left: Space.S8, right: Space.S8);
                }
                var cell = Ui.Shrink(Ui.El("row", row));
                cell.name = "crumb-" + crumb.Id;
                cell.style.alignItems = Align.Center;
                cell.style.flexShrink = i < path.Count - 2 ? FarShrink : 1f;
                if (path.Count > 1) cell.style.minWidth = Kit.Row;
                Ui.Marquee(Ui.Name(crumb.Label, cell, opens ? "gold" : null), grow: false);
                if (!opens) continue;
                cell.style.minHeight = Kit.Row;
                Ui.Tappable(cell, () => GameApp.I.Router.UpTo(crumb.Open()), "ui.select");
            }
            return w;
        }

        /// <summary>How to reach the level <paramref name="target"/> from the top of the stack (<paramref name="stack"/>, top
        /// first): pop back to it when it is there, else pop the trail's own pages above whatever opened them and push it.</summary>
        public static (int Pops, bool Push) Plan(IReadOnlyList<(string Key, bool OnTrail)> stack, string target)
        {
            for (int i = 0; i < stack.Count; i++)
                if (stack[i].Key == target) return (i, false);
            int pops = 0;
            while (pops < stack.Count && stack[pops].OnTrail) pops++;
            return (pops, true);
        }
    }
}
