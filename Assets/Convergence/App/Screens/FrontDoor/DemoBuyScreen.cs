using System;
using System.Collections.Generic;
using Convergence.Core.Content;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T2917: the buy page's words. GG-T2947: the chapter seam (Source, Chapter, Play) is gone: Replay a chapter reads
    /// the demo storyline's chapters (<see cref="Demo.Segments"/>) and plays one through <see cref="StorylineRunner.Play"/>.
    /// </summary>
    public static class DemoChapters
    {
        /// <summary>GG-T2927: the Prose key of the buy page's words, the demo storyline's own End.Page
        /// (crawl:story/cdos-demo/buy; payload paragraphs: the waking line, then the Pioneer Pack line). Optional: with no
        /// text <see cref="Line"/> returns null and the page leaves the line out.</summary>
        public static string BuyKey => Demo.Storyline?.End?.Page ?? Storylines.Key(Demo.StorylineId, "buy");

        /// <summary>GG-T2927: paragraph <c>index</c> of a storyline crawl's words from Content/Text (the Prose snapshot,
        /// <see cref="ContentDb.StoryParagraph"/>). Null: no text yet.</summary>
        public static Func<string, int, string> Line = (key, index) => GameApp.I?.Content?.StoryParagraph(key, index);
    }

    /// <summary>
    /// GG-T2917 (docs/DEMO.md section 5): the buy page, after the last card and from the title. The title art and name, the
    /// waking line (Prose), what the demo skipped, one button to the platform's own store page at <see cref="Demo.Price"/>
    /// (<see cref="Product.StoreUrl"/>, products.json; hidden where it is null), "No ads. One purchase unlocks the whole game.", Back to title top-left and
    /// Replay a chapter. No timer, no nag. Single lines never wrap (the shared Marquee scrolls them); everything explains
    /// itself on a tap or long-press.
    /// </summary>
    public sealed class DemoBuyScreen : GameScreen
    {
        public override string Id => "demo-buy";

        /// <summary>GG-T3770: opened from the title, Back pops to it. After the last card nothing is under the page, so Back
        /// goes to the title itself (the run is saved first), or the player would have no way off it.</summary>
        public override bool OnBack()
        {
            if (System.Linq.Enumerable.Count(App.Router.Stack) > 1) return true;
            HubScreen.ToTitle();
            return false;
        }

        protected override void Build(VisualElement root)
        {
            LivingBackdrop.FrontDoor(root, dim: false);
            var shade = Ui.El("fill", root);
            shade.style.backgroundColor = Palette.Ink.WithA(0.45f);

            var col = Ui.El("fill col", root);
            Ui.Header(UiText.Get("demo/full-game"), () => App.Router.Back(), col, out _);
            var body = Ui.PageBody(col);
            body.style.justifyContent = Justify.Center;
            var panel = Ui.Panel(body, null, false, "demo-buy");

            var title = Ui.Display(Product.Sold?.Title ?? GameApp.Title, panel, "shadow gold", false);
            title.name = "demo-buy-title";
            OneLine(title);
            Tip(title, "title", UiText.Get("demo/title-term"), UiText.Get("demo/title-tip"));

            AddLine(panel, 0, "demo-buy-waking");

            Ui.Section(UiText.Get("demo/skipped"), panel);
            foreach (var name in Skipped)
            {
                var fact = UiText.Get("demo/skipped/" + name);
                var row = Ui.Para(fact, panel);
                row.name = "demo-buy-skipped-" + name;
                OneLine(row);
                Tip(row, name, fact, UiText.Get("demo/skipped/" + name + "/tip"));
            }

            var url = Product.StoreUrl; // GG-T3078
            if (url != null)
            {
                var buy = Ui.Button(UiText.Get("demo/buy", ("price", Demo.Price)), () => Legal.Open(url), "btn--primary", panel);
                buy.name = "demo-buy-store";
                buy.style.alignSelf = Align.FlexEnd; // mobile rules: the primary action sits right
                Ui.TapTip(buy, new GlossaryEntry
                {
                    Id = "demo-buy", Term = UiText.Get("demo/buy-term"),
                    Text = UiText.Get("demo/buy-tip", ("price", Demo.Price)),
                });
            }
            else
            {
                var soon = Ui.Note(UiText.Get("demo/soon"), panel);
                soon.name = "demo-buy-soon";
                OneLine(soon);
                Ui.NoTip(soon, "plain status line; nothing to explain");
            }
            var pledge = Ui.Note(UiText.Get("demo/pledge"), panel);
            pledge.name = "demo-buy-pledge";
            OneLine(pledge);
            Tip(pledge, "one-time price", UiText.Get("demo/pledge-term"), UiText.Get("demo/pledge-tip"));

            AddLine(panel, 1, "demo-buy-pioneer");

            var replay = Ui.MenuRow(UiText.Get("demo/replay"), UiText.Get("common/open"), () => App.Router.Push(new DemoChapterSelectScreen()), panel);
            replay.name = "demo-buy-replay";
            Ui.TapTip(replay, new GlossaryEntry
            {
                Id = "demo-replay", Term = UiText.Get("demo/replay"),
                Text = UiText.Get("demo/replay-tip"),
            }, true);
        }

        private static readonly string[] Skipped = { "lands", "battles", "council", "road" };

        private static void AddLine(VisualElement panel, int index, string name)
        {
            var text = DemoChapters.Line?.Invoke(DemoChapters.BuyKey, index);
            if (string.IsNullOrWhiteSpace(text)) return;
            var line = Ui.Para(text, panel, "shadow");
            line.name = name;
            Ui.NoTip(line, "story line; the words are the explanation");
        }

        private static void OneLine(Label l) => l.style.whiteSpace = WhiteSpace.NoWrap; // the shared Marquee scrolls overflow

        private static void Tip(VisualElement el, string id, string term, string text) =>
            Ui.TapTip(el, new GlossaryEntry { Id = "demo-" + id, Term = term, Text = text }, false);
    }

    /// <summary>GG-T2917: Replay a chapter. One row per chapter of the demo storyline (<see cref="Demo.Segments"/>);
    /// GG-T2947: a row plays it from its own preset through <see cref="StorylineRunner.Play"/>.</summary>
    public sealed class DemoChapterSelectScreen : GameScreen
    {
        public override string Id => "demo-chapters";

        protected override void Build(VisualElement root)
        {
            LivingBackdrop.FrontDoor(root);
            var col = Ui.El("fill col", root);
            Ui.Header(UiText.Get("demo/chapters"), () => App.Router.Back(), col, out _);
            var list = Ui.ListPanel(Ui.PageBody(col), null, "demo-chapters-list");
            var storyline = Demo.Storyline;
            var chapters = Demo.Segments;
            for (int i = 0; i < chapters.Count; i++)
            {
                var ch = chapters[i];
                if (ch == null) continue;
                var land = App.Content.Campaign.Themes.Find(t => t?.Id == ch.Region)?.Name ?? ch.Region;
                int number = i + 1;
                var row = Ui.MenuRow(UiText.Get("demo/chapter", ("n", number), ("land", land)), UiText.Get("common/play"), () => StorylineRunner.Start(storyline, () => StorylineRunner.Play(ch, storyline)), list);
                row.name = "demo-chapter-" + ch.Id;
                Ui.TapTip(row, new GlossaryEntry
                {
                    Id = "demo-chapter-" + ch.Id, Term = UiText.Get("demo/chapter", ("n", number), ("land", land)),
                    Text = UiText.Get("demo/chapter-tip"),
                }, true);
            }
        }
    }
}
