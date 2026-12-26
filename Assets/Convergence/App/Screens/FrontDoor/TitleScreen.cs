using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    public sealed class TitleScreen : GameScreen
    {
        public override string Id => "title";
        /// <summary>GG-T458: campaign.json MomentMusic.title, drawn once per screen.</summary>
        public override string Music => music ??= App.Playlist.Moment(App.Content.Campaign, MusicPlaylist.Title) ?? "teller-of-the-tales-00";
        private string music;
        /// <summary>GG-T1794: the menu and the Continue card span this share of the content column, so the side margins stay
        /// inside POL-C9's 10% (66 left 17% each side on a phone-framed stage).</summary>
        private const float TitleColumnPct = 84f;
        /// <summary>GG-T2412: the wordmark's letter spacing as a share of its size (spaced Cinzel caps).</summary>
        private const float WordmarkTracking = 0.08f;

        protected override void Build(VisualElement root)
        {
            LivingBackdrop.FrontDoor(root, dim: false);
            var shade = Ui.El("fill", root);
            shade.style.backgroundColor = Palette.Ink.WithA(0.45f);

            staged.Clear();
            var col = Ui.El("fill col center title-lockup", root);
            // GG-T1350 (§11.2): the Main Menu's code-drawn wordmark, Cinzel over a mana conduit underline.
            // GG-T2412: the game's name is the dominant element: the celebration size (the one size above the GUI size,
            // as VICTORY), tracked out, full white on a heavy edge with a mana halo (.title-wordmark).
            var title = Ui.Display(GameApp.Series.ToUpperInvariant(), col, "title-wordmark");
            title.name = "title-wordmark";
            title.style.fontSize = TypeScale.Celebration;
            title.style.letterSpacing = TypeScale.Celebration * WordmarkTracking;
            Stage(title);
            // GG-T2412: the subtitle and tagline are one set on a dark edge and halo (.title-lockup__line), not on plates.
            var subtitle = Ui.Heading(GameApp.Subtitle, col, "gold title-lockup__line");
            subtitle.name = "title-subtitle";
            Stage(subtitle);
            var conduit = Ui.El("title-conduit", col);
            conduit.name = "title-conduit";
            conduit.style.width = Fit.C(56f);
            Stage(conduit);
            var tag = Ui.Heading(UiText.Get("title/tagline"), col, "title-lockup__line"); // GG-T2353: full text colour; dim read 4.31:1 over the backdrop
            Ui.Margin(tag, top: Space.S16, bottom: Fit.H(4f));
            Stage(tag);

            int recent = App.Saves.MostRecent();
            Debug.Log($"[Title] most recent save slot: {recent}");
            var save = recent >= 0 ? App.Saves.Load(recent, App.Content) : null;
            if (save != null) Stage(ContinueCard(save, recent, col));

            var menu = Ui.Panel(col);
            menu.style.width = Fit.C(TitleColumnPct); // GG-T1794
            Stage(menu);
            // GG-T738 (§26.7): each Title row leads with its kind icon.
            if (Demo.Active) DemoRows(menu); // GG-T2947: the demo build plays its storyline, not the campaign
            else
            {
                var start = Ui.MenuRow(UiText.Get("title/start"), "", SaveSlotScreen.StartCampaign, menu);
                start.name = "title-start";
                start.KindIcon(RowKind.New);
                var load = Ui.MenuRow(UiText.Get("title/load"), "", () => App.Router.Push(new SaveSlotScreen(false)), menu, null, recent >= 0 || App.Cloud.Available); // GG-T608: a new device restores from the cloud there
                load.name = "title-load";
                load.KindIcon(RowKind.Save);
            }
            // GG-T99 (§15.4): the player profile owns the settings and these three slots; switch / create / rename / delete here.
            var profile = Ui.MenuRow(UiText.Get("title/profile"), Commander.ProfileLabel(App.Profile?.Name), () => App.Router.Push(new ProfileSelectScreen()), menu);
            profile.name = "title-profile";
            profile.KindIcon(RowKind.Hero);
            profile.Q<Label>("value").AddToClassList("gold");
            var settings = Ui.MenuRow(UiText.Get("title/settings"), "", () => App.Router.Push(new SettingsScreen()), menu);
            settings.name = "title-settings";
            settings.KindIcon(RowKind.Settings);
            var about = Ui.MenuRow(UiText.Get("title/about"), "", () => App.Router.Push(new AboutScreen()), menu);
            about.name = "title-about";
            about.KindIcon(RowKind.Document);
            var credits = Ui.MenuRow(UiText.Get("credits/title"), "", () => App.Router.Push(new CreditsScreen()), menu);
            credits.name = "title-credits";
            credits.KindIcon(RowKind.Document); // GG-T3616: one icon for credits and notices; the quill is Story's
            Ui.SelectFirst(menu);

            var ver = Ui.Caption(UiText.Get("title/version", ("version", Application.version)), root, "corner-tag"); // GG-T1794: POL-C9 skips corner tags; GG-T2353: not dim (3.98:1)
            ver.style.position = Position.Absolute;
            ver.style.right = Space.S32; ver.style.bottom = Space.S24;
            Ui.Scrim(ver);
        }

        /// <summary>The Continue card (§11.2): the Commander, the stage Continue leads to, play time, when it was last
        /// played and the party's faces; one tap resumes.</summary>
        private VisualElement ContinueCard(SaveData s, int slot, VisualElement parent)
        {
            var card = Ui.El("card card-tap col title-continue", parent);
            card.name = "title-continue";
            card.style.width = Fit.C(TitleColumnPct);
            Ui.Heading(UiText.Get("common/continue"), card);
            Ui.Caption(Commander.Name(s, App.Profile?.Name), card, "gold");
            var next = HubScreen.NextStage(App.Content, s);
            var stage = next != null ? App.Content.TryStage(next)?.Name : null;
            if (stage != null) Ui.Caption(stage, card);
            Ui.Caption(UiText.Get("title/continue-line", ("time", PlayerFormat.PlayTime(s.PlaySeconds)), ("date", PlayerFormat.Stamp(s.UpdatedUtc.ToLocalTime()))), card, "dim");
            var faces = Ui.El("row", card);
            faces.style.flexWrap = Wrap.Wrap;
            Ui.Margin(faces, top: Space.S8);
            foreach (var id in s.Party)
            {
                if (s.Hero(id) == null) continue;
                Ui.Margin(Ui.Thumb(id, faces), right: Space.S8);
            }
            Ui.Tappable(card, () => Continue(slot), "ui.select");
            return card;
        }

        private readonly List<VisualElement> staged = new List<VisualElement>();
        private bool entered;
        /// <summary>A Continue waiting on <see cref="CloudSaves.BeforeLoad"/>: a second tap loads nothing more.</summary>
        private bool loading;

        private void Stage(VisualElement e)
        {
            staged.Add(e);
            if (!entered && !Tween.Calm) e.style.opacity = 0f;
        }

        public override void OnShown()
        {
            loading = false; // a cloud offer dismissed by a screen change never answered
            if (entered) return;
            entered = true;
            if (!Tween.Calm) App.StartCoroutine(Entrance(staged.ToList()));
        }

        /// <summary>The staged entrance (GG-T1350): the wordmark rises, the conduit charges outward with the orb cue, then the
        /// tagline, the Continue card and the rows follow each with a soft tick. Reduce Motion shows everything at once.</summary>
        private IEnumerator Entrance(List<VisualElement> parts)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                var e = parts[i];
                if (e.name == "title-conduit")
                {
                    App.Audio.Sfx("battle.orb");
                    yield return Tween.Run(Timing.Quick * 2f, k => { e.style.opacity = k; e.style.scale = new Scale(new Vector2(k, 1f)); }, Ease.Out);
                    continue;
                }
                if (i > 0) App.Audio.Sfx("ui.click");
                yield return Tween.SlideIn(e, new Vector2(0f, 30f), Timing.Quick);
            }
        }

        private void Continue(int slot)
        {
            if (loading) return;
            Debug.Log($"[Title] continue slot {slot}");
            var s = App.Saves.Load(slot, App.Content);
            if (s == null) { App.Toast(UiText.Get("saves/unreadable")); return; }
            loading = true;
            // GG-T608: a newer cloud copy of this slot is offered first (no-op without a signed-in cloud).
            App.Cloud.BeforeLoad(App, slot, s, chosen =>
            {
                loading = false;
                App.Save = chosen; App.Slot = slot;
                App.ApplySettings();
                StorylineRunner.Restore(chosen); // GG-T2947: the storyline and chapter it was in
                if (StorylineRunner.Resume()) return; // GG-T3770: a Prologue chapter already won goes on to the next
                // GG-T2938: a Pioneer Pack still waiting is claimed into the continued campaign first.
                PioneerCardScreen.ShowIfDue(() => App.Router.ResetTo(StoryBeats.Resume() ?? StoryBeats.WithChapter(new HubScreen()))); // GG-T1480: e.g. ch05, held past the ending's credits
            });
        }

        /// <summary>GG-T2947: the demo build's first rows: Play the demo (the runner on the demo storyline: its cold open,
        /// then chapter 1) and The full game (the buy page). No Start Campaign or Load: the Continue card resumes the run.</summary>
        private void DemoRows(VisualElement menu)
        {
            var storyline = Demo.Storyline;
            var play = Ui.MenuRow(UiText.Get("title/demo-play"), UiText.Get("title/demo-begin"), () => StorylineRunner.Start(storyline, () => StorylineRunner.Begin(storyline)), menu, null, storyline != null);
            play.name = "title-demo-play";
            play.KindIcon(RowKind.New);
            OneLine(play);
            Ui.TapTip(play, new GlossaryEntry
            {
                Id = "title-demo-play", Term = UiText.Get("title/demo-play"),
                Text = UiText.Get("title/demo-play-tip"),
            }, true);
            var buy = Ui.MenuRow(UiText.Get("demo/full-game"), Demo.Price, () => App.Router.Push(new DemoBuyScreen()), menu);
            buy.name = "title-demo-buy";
            buy.KindIcon(RowKind.Shop);
            OneLine(buy);
            Ui.TapTip(buy, new GlossaryEntry
            {
                Id = "title-demo-buy", Term = UiText.Get("demo/full-game"),
                Text = UiText.Get("title/demo-buy-tip"),
            }, true);
        }

        /// <summary>A title row's labels never wrap; the shared Marquee scrolls any overflow.</summary>
        private static void OneLine(VisualElement row)
        {
            foreach (var l in row.Query<Label>().ToList()) l.style.whiteSpace = WhiteSpace.NoWrap;
        }
    }
}
