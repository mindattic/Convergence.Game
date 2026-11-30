using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// The final choice (GG-T2268, canon 06-arc "Endings"): after the first victory over the endings' stage, the vendor
    /// screen's speech window and command menu (docs/DESIGN_SYSTEM.md §3.1) over the last battlefield, one row per ending
    /// (<see cref="Story.EndingRows"/>), each led by the portrait of the council member who argued for it and echoing their
    /// word from the council beat. Rows are select-then-confirm; there is no Back. The choice is saved, then its ending
    /// crawl plays, then the credits, then the Title.
    /// </summary>
    public sealed class FinalChoiceScreen : GameScreen
    {
        private readonly string stageId;
        private readonly List<(VisualElement row, VendorRow def, DialogueSpeaker who)> rows = new List<(VisualElement, VendorRow, DialogueSpeaker)>();
        private Label name, speech;
        private DialogueSpeaker host;
        private string greeting;
        private bool chosen;

        public FinalChoiceScreen(string stageId) { this.stageId = stageId; }
        public override string Id => "final-choice";
        public override string Music => music ??= App.Playlist.Moment(App.Content.Campaign, MusicPlaylist.Story);
        private string music;
        public override bool OnBack() => false;

        protected override void Build(VisualElement root)
        {
            var c = App.Content;
            var bg = Ui.El("fill", root);
            LivingBackdrop.Show(bg, c.ThemeOf(stageId)?.Id ?? c.Campaign.Endings.FirstOrDefault()?.Backdrop, 1);
            bg.style.unityBackgroundImageTintColor = Palette.Backdrop.Hub;

            c.Dialogues.TryGetValue(Story.CouncilBeat, out var beat);
            // The beat's last word (the Merchant's tally) greets the screen.
            var last = beat?.Nodes.LastOrDefault(n => n?.Text != null);
            host = Speaker(beat, last);
            greeting = last?.Text ?? "";

            var col = Ui.El("fill col", root);
            Ui.Header("The Final Choice", null, col, out _);
            var body = Ui.PageBody(col);
            Ui.El("grow", body);

            var say = Ui.Panel(body, null, false, "vendor-speech");
            name = Ui.Name(host?.Name ?? "", say, "gold");
            speech = Ui.Para(greeting, say);
            speech.name = "vendor-line";

            var menu = Ui.Panel(body, null, false, "vendor-menu");
            menu.AddToClassList("vendor-menu");
            rows.Clear();
            foreach (var def in Story.EndingRows(c))
            {
                var d = def;
                var ending = c.Campaign.Endings.Find(e => e?.Id == d.Id);
                var who = Speaker(beat, Story.Advocate(beat, ending));
                var row = Ui.MenuRow(d.Label, "", () => Choose(ending), menu);
                row.name = "ending-" + d.Id;
                row.KindIcon(RowKind.Hero, who?.Portrait ?? who?.Class);
                row.RegisterCallback<ClickEvent>(_ => Speak());
                row.RegisterCallback<PointerEnterEvent>(_ => Speak());
                rows.Add((row, d, who));
            }
            Typography.Watch(body);
        }

        private static DialogueSpeaker Speaker(DialogueDef beat, DialogueNode node) =>
            node == null ? null : beat.Speakers.Find(s => s?.Id == node.Speaker);

        /// <summary>The speech window: the selected ending's council word under its speaker's name, else the greeting.</summary>
        private void Speak()
        {
            var sel = rows.FirstOrDefault(r => r.row.ClassListContains("menu-row--selected"));
            if (speech == null) return;
            bool any = sel.def != null && !string.IsNullOrEmpty(sel.def.Caption);
            speech.text = any ? sel.def.Caption : greeting;
            name.text = (any ? sel.who?.Name : host?.Name) ?? "";
        }

        private void Choose(CrawlDef ending)
        {
            if (chosen || ending == null) return;
            chosen = true;
            Story.ChooseEnding(App.Save, ending);
            App.Persist();
            App.Router.ResetTo(new StoryCrawlScreen(ending.Title, ending.Crawl, ending.Backdrop ?? App.Content.ThemeOf(stageId)?.Id,
                new CreditsScreen(() => new TitleScreen())));
        }
    }
}
