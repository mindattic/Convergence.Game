using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;

namespace Convergence.App
{
    /// <summary>
    /// GG-T2926: plays any storyline (Resources/Content/storylines/&lt;id&gt;.json). The demo build runs it on
    /// <see cref="Demo.StorylineId"/>, the full game on <see cref="ContentDb.FullGameId"/> (whose chapters still play through
    /// the road and region flow). It holds the running storyline and chapter, gates the systems a chapter does not open
    /// (replacing the old Demo.Preset wiring: <see cref="DemoGate.Allows"/> is set from here), turns a chapter's card key
    /// into a crawl screen, and runs the storyline's End (the buy page, the credits or the next storyline), recording the
    /// Pioneer Pack carry-over first.
    /// </summary>
    public static class StorylineRunner
    {
        /// <summary>The storyline this build plays: the demo's in a demo build, else the full game's.</summary>
        public static string BuildStorylineId => Demo.Active ? Demo.StorylineId : ContentDb.FullGameId;

        /// <summary>The running storyline, or null before one starts.</summary>
        public static StorylineDef Storyline { get; private set; }

        /// <summary>The running chapter, or null between chapters (title, cards, the buy page).</summary>
        public static ChapterDef Chapter { get; private set; }

        /// <summary>Makes <paramref name="chapter"/> of <paramref name="storyline"/> the running one (null: between chapters)
        /// and sets the gate: in the demo, every system the chapter does not open stays shut.</summary>
        public static void Enter(StorylineDef storyline, ChapterDef chapter)
        {
            Storyline = storyline;
            Chapter = chapter;
            DemoGate.Allows = Demo.Active ? (System.Func<StorySystem, bool>)Allows : null;
        }

        /// <summary>Between chapters: the storyline stays, no chapter runs (the demo then opens nothing).</summary>
        public static void Leave() => Enter(Storyline, null);

        /// <summary>May <paramref name="system"/> open now? Always outside the demo; in it, only what the running chapter
        /// opens (nothing between chapters).</summary>
        public static bool Allows(StorySystem system) => !Demo.Active || (Chapter != null && Chapter.Allows(system));

        /// <summary>The storyline's chapter after <paramref name="chapter"/>, or null at its end.</summary>
        public static ChapterDef NextChapter(StorylineDef storyline, ChapterDef chapter)
        {
            var list = storyline?.Chapters;
            if (list == null) return null;
            int i = chapter == null ? -1 : list.IndexOf(chapter);
            return i + 1 < list.Count ? list[i + 1] : null;
        }

        /// <summary>The crawl screen for a storyline crawl key, then <paramref name="next"/>; <paramref name="next"/> itself
        /// when the key has no words yet. A campaign crawl key plays its record; a storyline's own key
        /// (<see cref="Storylines.KeyPrefix"/>) plays its Prose paragraphs.</summary>
        public static GameScreen Card(string key, GameScreen next, string backdrop = null)
        {
            if (string.IsNullOrWhiteSpace(key)) return next;
            var c = GameApp.I?.Content;
            if (c == null) return next;
            var record = c.CrawlRecord(key);
            if (record != null) return new StoryCrawlScreen(record, next);
            if (!c.StoryParagraphs.TryGetValue(key, out var paragraphs) || paragraphs == null) return next;
            var text = string.Join("\n\n", paragraphs.Where(p => !string.IsNullOrWhiteSpace(p)));
            return string.IsNullOrEmpty(text) ? next : new StoryCrawlScreen(null, text, backdrop ?? "cityruins", next);
        }

        /// <summary>The storyline's End: records the Pioneer Pack carry-over when the storyline carries it (the wallet is
        /// persisted), then its last card, then the buy page, the credits (then the title) or the next storyline's
        /// opening card. The stack resets to it.</summary>
        public static void End(StorylineDef storyline)
        {
            var app = GameApp.I;
            if (app == null || storyline == null) return;
            if (PioneerPack.CarriesOver(storyline) && PioneerPack.RecordDemoCompleted(DiamondExchange.Wallet, System.DateTime.UtcNow))
            {
                DiamondExchange.WalletDirty = true;
                app.PersistWallet();
            }
            var end = storyline.End ?? new StoryEndDef();
            GameScreen after;
            switch (end.Action)
            {
                case StoryEndAction.BuyPage:
                    Enter(storyline, null);
                    after = new DemoBuyScreen();
                    break;
                case StoryEndAction.Next:
                    var next = app.Content?.TryStoryline(end.Next);
                    Enter(next, null);
                    after = next == null ? new TitleScreen() : Card(next.Open, new HubScreen());
                    break;
                default:
                    Enter(storyline, null);
                    after = new CreditsScreen(() => new TitleScreen());
                    break;
            }
            app.Router.ResetTo(Card(end.Card, after));
        }

        /// <summary>The chapter ids of <paramref name="storyline"/>, in play order (empty for none).</summary>
        public static IReadOnlyList<ChapterDef> Chapters(StorylineDef storyline) =>
            (IReadOnlyList<ChapterDef>)storyline?.Chapters ?? System.Array.Empty<ChapterDef>();
    }
}
