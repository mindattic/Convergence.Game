using System;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// Learnable-passive rewards on screen (§25.6.4, GG-T301): a Tome's taught passive as its generated sentence (terms
    /// tappable through GlossaryText) with a "Teach to…" row of hero buttons, and a Chest's "Open" button. Used by the
    /// results screen, the Items bag, the quest hand-in card and the bounty board, so every reward source reads the same.
    /// </summary>
    internal static class TomeUi
    {
        private static GameApp App => GameApp.I;

        /// <summary>"[Reactive] Counter Attack: When [attacked directly]: …" — the kind, the name and the trigger sentence. A spell or
        /// skill has no kind label (GG-T3838), so it starts at its name.</summary>
        public static string Sentence(ContentDb c, AbilityDef a) =>
            a == null ? "" : $"{(TriggerText.KindLabel(c, a) is string kind ? $"[{kind}] " : "")}{a.Name}: {TriggerText.Describe(c, a)}";

        /// <summary>The taught passive's sentence alone (no buttons), for a reward that isn't in the bag yet.</summary>
        public static void Preview(VisualElement parent, ItemDef tome)
        {
            var a = RewardCatalog.TaughtBy(App.Content, tome);
            if (a == null) return;
            var l = GlossaryText.Create("Teaches " + Sentence(App.Content, a), "kit-text dim", parent);
            l.style.whiteSpace = WhiteSpace.Normal;
        }

        /// <summary>The sentence plus "Teach to…": one button per roster hero (party first), disabled for a hero who already
        /// knows it or whose class can't learn it. Teaching uses up one Tome from the bag; the block redraws itself.</summary>
        /// <param name="sentence">False when the caller already shows the sentence (the Items detail panel).</param>
        public static VisualElement Offer(VisualElement parent, ItemDef tome, Action<Result> after = null, bool sentence = true)
        {
            var box = Ui.El("col", parent);
            box.name = "tome-" + tome.Id;
            box.style.marginLeft = Space.S16; box.style.marginBottom = Space.S8;
            Build(box, tome, after, null, sentence);
            return box;
        }

        private static void Build(VisualElement box, ItemDef tome, Action<Result> after, string taughtTo, bool sentence)
        {
            box.Clear();
            var c = App.Content; var s = App.Save;
            var a = RewardCatalog.TaughtBy(c, tome);
            if (a == null) return;
            if (sentence) GlossaryText.Create(Sentence(c, a), "kit-text", box).style.whiteSpace = WhiteSpace.Normal;
            if (taughtTo != null)
            {
                var done = Ui.Para($"{taughtTo} learned {a.Name}.", box, "good");
                App.StartCoroutine(Tween.Pop(done, 1.12f, Timing.Quick));
            }
            if (s.Count(tome.Id) <= 0) return;
            Ui.Caption(s.Count(tome.Id) > 1 ? UiText.Get("tome/teach-to-n", ("n", s.Count(tome.Id))) : UiText.Get("tome/teach-to"), box, "dim");
            TeachRow(box, tome, (id, name, teach, row) =>
            {
                var b = RowIcon.IconButton(name, RowKind.Hero, teach, "btn--small", row); // GG-T754 (§26.7)
                Ui.Shrink(b, grow: true).style.flexBasis = Length.Percent(30);
                return b;
            }, (r, name) =>
            {
                Build(box, tome, after, r.Ok ? name : null, sentence);
                after?.Invoke(r);
            });
        }

        /// <summary>The "Teach to…" row: a button per roster hero (party first) from <paramref name="button"/> (hero id, name,
        /// the teach action, the row), dimmed with the reason for one who can't learn <paramref name="tome"/>. A tap teaches,
        /// voices the result and hands it and the hero's name to <paramref name="redraw"/>.</summary>
        private static void TeachRow(VisualElement box, ItemDef tome, Func<string, string, Action, VisualElement, Button> button, Action<Result, string> redraw)
        {
            var c = App.Content; var s = App.Save;
            var row = Ui.El("row", box);
            row.style.flexWrap = Wrap.Wrap;
            foreach (var h in s.Roster.OrderByDescending(x => s.Party.Contains(x.ClassId)).ToList())
            {
                string id = h.ClassId, name = HeroNames.Short(c, s, id);
                string why = Tomes.WhyNot(c, s, tome.Id, id);
                var b = button(id, name, () =>
                {
                    var r = Tomes.Teach(c, s, tome.Id, id);
                    Ui.Voice(r, "battle.powerup", 2.4f);
                    redraw(r, name);
                }, row);
                b.name = "teach-" + id;
                Ui.SetEnabled(b, why == null);
                if (why != null) b.tooltip = why;
            }
        }

        /// <summary>GG-T1969: a looted Tome on the results as one card: the tome's icon and "Teach Counter Attack to", the
        /// taught passive's sentence, then a thumbnail button per roster hero (party first), dimmed for a hero who can't
        /// learn it. A tap selects a hero and a second tap teaches (it uses up one Tome); the card redraws itself.</summary>
        public static VisualElement TeachCard(VisualElement parent, ItemDef tome)
        {
            var card = Ui.Panel(parent, null, false, "tome-" + tome.Id);
            DrawTeachCard(Ui.El("col", card), tome, null);
            return card;
        }

        private static void DrawTeachCard(VisualElement box, ItemDef tome, string taughtTo)
        {
            box.Clear();
            var c = App.Content; var s = App.Save;
            var a = RewardCatalog.TaughtBy(c, tome);
            if (a == null) return;
            int left = s.Count(tome.Id);
            var head = Ui.El("row", box);
            head.style.alignItems = Align.Center;
            var title = Ui.Heading(a.Name, head, "gold");
            title.style.whiteSpace = WhiteSpace.NoWrap; // GG-T2813: one line, the shared Marquee scrolls any overflow
            title.style.flexShrink = 1;
            head.KindIcon(RowKind.Item, Art.ItemIcon(tome.Id));
            GlossaryText.Create(Sentence(c, a), "kit-text dim", box).style.whiteSpace = WhiteSpace.Normal;
            if (taughtTo != null)
            {
                var done = Ui.Para($"{taughtTo} learned {a.Name}.", box, "good");
                App.StartCoroutine(Tween.Pop(done, 1.12f, Timing.Quick));
            }
            if (left <= 0) return;
            Ui.Caption(left > 1 ? UiText.Get("tome/teach-to-n", ("n", left)) : UiText.Get("tome/teach-to"), box, "dim");
            TeachRow(box, tome, (id, name, teach, row) =>
            {
                var b = Ui.Button("", teach, "btn--small", row, confirmTap: true);
                b.style.flexDirection = FlexDirection.Column;
                b.style.alignItems = Align.Center;
                b.style.flexGrow = 1; b.style.flexShrink = 1; b.style.flexBasis = Length.Percent(22); b.style.minWidth = Size.Target;
                Ui.Pad(b, Space.S8, Space.S8, Space.S8, Space.S8);
                Ui.Thumb(id, b, Size.Avatar).pickingMode = PickingMode.Ignore;
                HeroNameUi.Fit(Ui.Caption(name, b), s.Hero(id)).pickingMode = PickingMode.Ignore;
                return b;
            }, (r, name) => DrawTeachCard(box, tome, r.Ok ? name : null));
        }

        /// <summary>A Chest's "Open" button: rolls it, toasts the haul, and calls <paramref name="opened"/> with what came out.</summary>
        public static Button OpenButton(VisualElement parent, ItemDef chest, Action<Result, Chests.Haul> opened)
        {
            var b = RowIcon.IconButton(App.Save.Count(chest.Id) > 1 ? $"Open ({App.Save.Count(chest.Id)})" : "Open", RowKind.Item, () =>
            {
                var r = Chests.Open(App.Content, App.Save, chest.Id, out var haul);
                Ui.Voice(r, "item.chest", 2.8f); // GG-T2900
                opened?.Invoke(r, haul);
            }, "btn--small btn--primary", parent);
            b.name = "open-" + chest.Id;
            Ui.SetEnabled(b, App.Save.Count(chest.Id) > 0);
            return b;
        }
    }
}
