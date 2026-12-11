using System;
using System.Collections.Generic;
using Convergence.Core.Content;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T2917: the seam the demo's chapter select reads its chapters through, so the screen never walks
    /// <see cref="Demo.Segments"/> itself: <see cref="Source"/> reads the demo storyline (GG-T2929, storylines/cdos-demo.json). <see cref="Play"/> is the runner's (GG-T2916): it launches a chapter from its
    /// preset; until it is set, the chapter rows show but stay shut.
    /// </summary>
    public static class DemoChapters
    {
        public sealed class Chapter
        {
            public string Id, Stage, Theme, CardKey;
            public int Number;
        }

        /// <summary>The chapters in play order: the demo storyline's (<see cref="Demo.Storyline"/>, GG-T2929).</summary>
        public static Func<IReadOnlyList<Chapter>> Source = FromStoryline;

        /// <summary>Launches a chapter (the demo runner, GG-T2916). Null: nothing can launch one yet.</summary>
        public static Action<Chapter> Play;

        /// <summary>GG-T2927: the Prose key of the buy page's words, the demo storyline's own End.Page
        /// (crawl:story/cdos-demo/buy; payload paragraphs: the waking line, then the Pioneer Pack line). Optional: with no
        /// text <see cref="Line"/> returns null and the page leaves the line out.</summary>
        public static string BuyKey => Demo.Storyline?.End?.Page ?? Storylines.Key(Demo.StorylineId, "buy");

        /// <summary>GG-T2927: paragraph <c>index</c> of a storyline crawl's words from Content/Text (the Prose snapshot,
        /// <see cref="ContentDb.StoryParagraph"/>). Null: no text yet.</summary>
        public static Func<string, int, string> Line = (key, index) => GameApp.I?.Content?.StoryParagraph(key, index);

        public static IReadOnlyList<Chapter> All => Source?.Invoke() ?? Array.Empty<Chapter>();

        private static IReadOnlyList<Chapter> FromStoryline()
        {
            var list = new List<Chapter>();
            var chapters = Demo.Segments;
            for (int i = 0; i < chapters.Count; i++)
            {
                var c = chapters[i];
                if (c == null) continue;
                list.Add(new Chapter { Id = c.Id, Stage = Storylines.StartStage(GameApp.I?.Content, c), Theme = c.Region, CardKey = c.Card, Number = i + 1 });
            }
            return list;
        }
    }

    /// <summary>
    /// GG-T2917 (docs/DEMO.md section 5): the buy page, after the last card and from the title. The title art and name, the
    /// waking line (Prose), what the demo skipped, one button to the platform's own store page at <see cref="Demo.Price"/>
    /// (hidden where <see cref="Demo.StoreUrl"/> is null), "No ads. One purchase unlocks the whole game.", Back to title top-left and
    /// Replay a chapter. No timer, no nag. Single lines never wrap (the shared Marquee scrolls them); everything explains
    /// itself on a tap or long-press.
    /// </summary>
    public sealed class DemoBuyScreen : GameScreen
    {
        public override string Id => "demo-buy";

        protected override void Build(VisualElement root)
        {
            var bg = Ui.El("fill", root);
            LivingBackdrop.Show(bg, "cityruins", 0);
            var shade = Ui.El("fill", root);
            shade.style.backgroundColor = Palette.Ink.WithA(0.45f);

            var col = Ui.El("fill col", root);
            Ui.Header("The full game", () => App.Router.Back(), col, out _);
            var body = Ui.PageBody(col);
            body.style.justifyContent = Justify.Center;
            var panel = Ui.Panel(body, null, false, "demo-buy");

            var title = Ui.Display(GameApp.Title, panel, "shadow gold", false);
            title.name = "demo-buy-title";
            OneLine(title);
            Tip(title, "Convergence: Descent of Somnolith", "The full game: the whole Long Road, from the moors to the spire.");

            AddLine(panel, 0, "demo-buy-waking");

            Ui.Section("What the demo skipped", panel);
            foreach (var (name, fact, tip) in Skipped)
            {
                var row = Ui.Para(fact, panel);
                row.name = "demo-buy-skipped-" + name;
                OneLine(row);
                Tip(row, fact, tip);
            }

            var url = Demo.StoreUrl;
            if (url != null)
            {
                var buy = Ui.Button("Buy the full game - " + Demo.Price, () => Legal.Open(url), "btn--primary", panel);
                buy.name = "demo-buy-store";
                buy.style.alignSelf = Align.FlexEnd; // mobile rules: the primary action sits right
                Ui.TapTip(buy, new GlossaryEntry
                {
                    Id = "demo-buy", Term = "Buy the full game",
                    Text = "Opens this platform's own store page. One price, " + Demo.Price + ", once.",
                });
            }
            else
            {
                var soon = Ui.Note("The full game is coming to this store soon.", panel);
                soon.name = "demo-buy-soon";
                OneLine(soon);
                Ui.NoTip(soon, "plain status line; nothing to explain");
            }
            var pledge = Ui.Note("No ads. One purchase unlocks the whole game.", panel);
            pledge.name = "demo-buy-pledge";
            OneLine(pledge);
            Tip(pledge, "One-time price", "Pay once for the whole game. Nothing else is ever sold inside it.");

            AddLine(panel, 1, "demo-buy-pioneer");

            var replay = Ui.MenuRow("Replay a chapter", "Open", () => App.Router.Push(new DemoChapterSelectScreen()), panel);
            replay.name = "demo-buy-replay";
            Ui.TapTip(replay, new GlossaryEntry
            {
                Id = "demo-replay", Term = "Replay a chapter",
                Text = "Play any of the demo's six chapters again, each from its own start.",
            }, true);
        }

        private static readonly (string name, string fact, string tip)[] Skipped =
        {
            ("lands", "8 lands", "The demo visits six; the full game crosses all eight, end to end."),
            ("battles", "80 battles", "Every hand-made battle of the campaign, bosses included."),
            ("council", "The war council", "Recruit, argue with and lead the council that carries the story."),
            ("road", "The Long Road, moors to spire", "One journey east, from the Tithe Moors to Halcyon's spire."),
        };

        private static void AddLine(VisualElement panel, int index, string name)
        {
            var text = DemoChapters.Line?.Invoke(DemoChapters.BuyKey, index);
            if (string.IsNullOrWhiteSpace(text)) return;
            var line = Ui.Para(text, panel, "shadow");
            line.name = name;
            Ui.NoTip(line, "story line; the words are the explanation");
        }

        private static void OneLine(Label l) => l.style.whiteSpace = WhiteSpace.NoWrap; // the shared Marquee scrolls overflow

        private static void Tip(VisualElement el, string term, string text) =>
            Ui.TapTip(el, new GlossaryEntry { Id = "demo-" + term.ToLowerInvariant(), Term = term, Text = text }, false);
    }

    /// <summary>GG-T2917: Replay a chapter. One row per chapter from <see cref="DemoChapters.All"/>; a row launches it
    /// through <see cref="DemoChapters.Play"/> (the runner, GG-T2916) and stays shut while that is unset.</summary>
    public sealed class DemoChapterSelectScreen : GameScreen
    {
        public override string Id => "demo-chapters";

        protected override void Build(VisualElement root)
        {
            var bg = Ui.El("fill", root);
            LivingBackdrop.Show(bg, "cityruins", 0);
            bg.style.unityBackgroundImageTintColor = Palette.BackdropDim;
            var col = Ui.El("fill col", root);
            Ui.Header("Chapters", () => App.Router.Back(), col, out _);
            var list = Ui.ListPanel(Ui.PageBody(col), null, "demo-chapters-list");
            var play = DemoChapters.Play;
            foreach (var ch in DemoChapters.All)
            {
                var land = App.Content.Campaign.Themes.Find(t => t?.Id == ch.Theme)?.Name ?? ch.Theme;
                var c = ch;
                var row = Ui.MenuRow($"Chapter {ch.Number}: {land}", play != null ? "Play" : "Soon",
                    () => play?.Invoke(c), list, null, play != null);
                row.name = "demo-chapter-" + ch.Id;
                Ui.TapTip(row, new GlossaryEntry
                {
                    Id = "demo-chapter-" + ch.Id, Term = $"Chapter {ch.Number}: {land}",
                    Text = play != null ? "Play this chapter from its start, with its own party and gear."
                        : "Chapters open once the demo's story is in.",
                }, true);
            }
        }
    }
}
