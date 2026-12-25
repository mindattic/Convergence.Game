using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    // MA:ARCH(GG-T2863 < GG-T3754) Rename a hero
    //   Purpose:   the player gives a hero their own name and, once earned, their own class title (BIBLE 25.6.8).
    //   Shape:     HeroNameUi (the name line, the badge and the Rename row on the Status tab) -> HeroNameScreen (the page).
    //   Contracts: every rule and every shown name comes from HeroNames. The Status tab draws HeroNameUi only while Features.HeroRename is on. Typing goes through
    //              Ui.Input and the in-game keyboard.
    //   Files:     this, Meta/Heroes/HeroNames.cs, Meta/Features.cs.

    /// <summary>GG-T3754: how a hero's own name shows on the hero screen.</summary>
    internal static class HeroNameUi
    {
        /// <summary>The Status tab's top lines: the hero's full name, the Custom class badge, and the row to the rename page.</summary>
        public static void StatusHeader(ContentDb c, SaveData s, HeroSave h, VisualElement parent)
        {
            var box = Ui.El("col", parent);
            box.name = "hero-name-header";
            Name(c, s, h, box);
            string id = h.ClassId;
            var row = Ui.MenuRow(UiText.Get("heroname/rename"), "", () => GameApp.I.Router.Push(new HeroNameScreen(id)), box);
            row.name = "hero-rename";
            row.KindIcon(RowKind.Rename);
        }

        /// <summary>The full name on one line (a long one scrolls), with a Custom class badge under it once the hero has a title. A
        /// renamed hero's lines tap-tip the class it began as.</summary>
        public static void Name(ContentDb c, SaveData s, HeroSave h, VisualElement parent)
        {
            var box = Ui.El("col", parent);
            box.name = "hero-full-name";
            Ui.Marquee(Ui.Heading(HeroNames.Full(c, s, h.ClassId), box, "gold"), grow: false);
            if (!HeroNames.IsCustom(h)) return;
            box.style.minHeight = TapTarget.Current;
            box.style.justifyContent = Justify.Center;
            if (HeroNames.Title(h) != null) Ui.Chip(UiText.Get("heroname/badge"), box, RowKind.Rename, tone: "gold", name: "hero-custom-class");
            Ui.TapTip(box, () => new GlossaryEntry
            {
                Id = "custom-class",
                Term = UiText.Get("heroname/badge"),
                Text = UiText.Get("heroname/tip", ("name", HeroNames.Full(c, s, h.ClassId)), ("began", HeroNames.Began(c, h.ClassId))),
            }, acts: false);
        }

        /// <summary>GG-T3756: a label showing <paramref name="h"/>'s name in a list, card or row. A name the player gave stays on
        /// one line in the room its neighbours leave, and scrolls past that; a class name keeps the label as it was. In a <paramref name="row"/> it gives way before the
        /// badges beside it.</summary>
        public static Label Fit(Label name, HeroSave h, bool row = false)
        {
            if (HeroNames.Own(h) == null) return name;
            Ui.Marquee(name, grow: false).style.maxWidth = Length.Percent(100);
            if (row) name.style.flexShrink = 100f;
            return name;
        }
    }

    /// <summary>GG-T3754: type a hero's name and class title, or put both back to the class's own. The title box stays shut, with
    /// the progress shown, until <see cref="HeroNames.TitleUnlocked"/>.</summary>
    public sealed class HeroNameScreen : HeroTrailPage
    {
        private InputBox nameBox, titleBox;
        private Label problem;

        public HeroNameScreen(string heroId) { HeroId = heroId; }

        public override string Id => "hero-name";
        protected override string PageName => UiText.Get("heroname/page");
        /// <summary>A hero that is gone has no page to go up to, and another hero's must not stand in for it.</summary>
        protected override IEnumerable<Crumb> Above => S.Hero(HeroId) == null ? new[] { RootCrumb } : new[] { RootCrumb, HeroCrumb, StatusCrumb };

        protected override void BuildPage(VisualElement body)
        {
            var h = S.Hero(HeroId);
            if (h == null) { Ui.Empty(UiText.Get("heroname/no-such-hero"), body); return; }
            string cls = C.ClassName(h.ClassId);

            // At the top, so both boxes and Save clear the keyboard; as tall as the form, and it scrolls on a short screen.
            var form = Ui.DetailPanel(body, "hero-name-form");
            body.Q("hero-name-form").style.maxHeight = StyleKeyword.None;
            HeroNameUi.Name(C, S, h, form);

            // A rebuild (a resize) keeps what was typed: the old boxes are still referenced here until replaced.
            Ui.Section(UiText.Get("heroname/name-label", ("max", HeroNames.MaxName)), form);
            nameBox = Box("hero-name-field", nameBox?.value ?? h.CustomName, HeroNames.MaxName, form);
            Ui.Para(UiText.Get("heroname/name-hint", ("class", cls)), form, "dim");

            if (!h.Domesticated)
            {
                bool open = HeroNames.TitleUnlocked(C, h);
                Ui.Section(UiText.Get("heroname/title-label", ("max", HeroNames.MaxTitle)), form);
                if (open)
                {
                    titleBox = Box("hero-title-field", titleBox?.value ?? h.CustomTitle, HeroNames.MaxTitle, form);
                    Ui.Para(UiText.Get("heroname/title-hint"), form, "dim");
                }
                else
                {
                    titleBox = null;
                    Ui.Input("hero-title-field", cls, form, HeroNames.MaxTitle, readOnly: true).style.opacity = Dim.Row;
                    var gate = RowIcon.Line("chrome-locked", form);
                    gate.name = "hero-title-gate";
                    gate.style.minHeight = TapTarget.Current;
                    Ui.Caption(UiText.Get("heroname/title-progress", ("have", HeroNames.OffPath(C, h)), ("need", HeroNames.TitleAt)), gate, "warn");
                    Ui.TapTip(gate, () => new GlossaryEntry
                    {
                        Id = "class-title",
                        Term = UiText.Get("heroname/title-term"),
                        Text = UiText.Get("heroname/title-tip", ("need", HeroNames.TitleAt)),
                    }, acts: false);
                }
            }
            problem = Ui.Para("", form, "warn");
            problem.name = "hero-name-problem";

            var foot = Ui.Footer(body, "hero-name-footer");
            var reset = RowIcon.IconButton(UiText.Get("heroname/reset"), RowKind.Sync, () => Finish(HeroNames.Reset(C, S, HeroId)), null, foot, confirmTap: true);
            reset.name = "hero-name-reset";
            Ui.SetEnabled(reset, HeroNames.IsCustom(h));
            Ui.El("grow", foot).style.minWidth = Space.S24;
            RowIcon.IconButton(UiText.Get("heroname/save"), RowKind.Confirm, Save, "btn--primary", foot).name = "hero-name-ok";
        }

        private InputBox Box(string name, string value, int max, VisualElement parent)
        {
            var box = Ui.Input(name, value ?? "", parent, max);
            box.RegisterValueChangedCallback(_ => problem.text = "");
            box.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) Save(); });
            return box;
        }

        private void Save() => Finish(HeroNames.Set(C, S, HeroId, nameBox.value, titleBox?.value));

        /// <summary>Done: say the new name, save the game and go back. Refused: say why under the boxes and stay.</summary>
        private void Finish(Result r)
        {
            if (!r.Ok)
            {
                App.Audio.Sfx("ui.error");
                problem.text = r.Message;
                return;
            }
            Ui.Voice(r, "ui.confirm");
            App.Router.Back();
        }
    }
}
