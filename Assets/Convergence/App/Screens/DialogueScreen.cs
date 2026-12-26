using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// A conversation (§27.1, GG-T117, GG-T225, DESIGN_SYSTEM §3.2): the speakers take the left and right of the one
    /// shared text box at the bottom, each with a name plate on its top edge. The lines trade back and forth in that
    /// box — each replaces the last and types out — and whoever is talking has their name plate lit (theme accent,
    /// glow) while the listener's dims. Inside the box, on the speaker's side, one portrait tile shows the last speaker
    /// with art as their baked thumbnail: lit while they talk, dimmed while the Commander answers them or the choices
    /// show (GG-T2230). The Commander never has a tile (GG-T2189). The player's choices appear in the same box. It only
    /// draws what <see cref="DialogueRunner"/> says; every save change happens there.
    /// </summary>
    public sealed class DialogueScreen : GameScreen
    {
        private const float CharsPerSecond = 70f;
        /// <summary>How far a tile slides toward its own edge as it leaves, and from outside it as it arrives (§3.2).</summary>
        private const float TileSlide = 40f;
        private readonly DialogueDef def;
        private readonly string with;
        private DialogueRunner run;
        private readonly GameScreen next;
        private readonly Func<GameScreen> nextFactory;
        private readonly string backdrop;
        private readonly Side[] sides = { new Side(0), new Side(1) };
        private int talking = -1;
        /// <summary>The side whose tile shows (the last speaker other than the Commander, if they have one), or -1.</summary>
        private int tileSide = -1;
        private VisualElement controls;
        private Label typing, typingLabel;
        /// <summary>The whole line, invisible, under the typing copy: it gives the box the line's height (GG-T2410).</summary>
        private Label textSizer;
        private string typingText;
        private float typed;
        private int shownLines, shownLog;
        private bool done;
        /// <summary>Where bond chips (GG-T1297) stack while they show.</summary>
        private VisualElement bondChips;

        /// <summary>One side of the conversation: who speaks there, their tile and their name plate. <see cref="Portrait"/>
        /// is the tile's art (an id with a baked thumbnail) or null. <see cref="Lit"/> (talking 1 / listening 0),
        /// <see cref="Present"/> (plate up 1 / off 0) and <see cref="Shown"/> (tile in 1 / out 0) ease toward their targets
        /// every frame, so no change is ever a single-frame swap.</summary>
        private sealed class Side
        {
            public readonly int Index;
            public string Speaker, Portrait, Name;
            /// <summary>The occupant has a tile: a baked thumbnail, or a keeper's station emblem.</summary>
            public bool HasTile;
            /// <summary>A new occupant waiting for the old one to step off (Present reaching 0) before stepping on.</summary>
            public bool Pending;
            public string PendingSpeaker, PendingPortrait, PendingName;
            public float Lit, LitTarget, Present, PresentTarget, Shown;
            public VisualElement Tile, Emblem, Plate, GlowNear, GlowFar;
            public Label NameLabel;
            public Side(int index) { Index = index; }
            public float Outward => Index == 0 ? -1f : 1f; // +x points toward this side's own edge
        }

        /// <param name="next">Screen to replace this one with when it ends (a story beat's battle); null = go back (Camp Talk).</param>
        public DialogueScreen(DialogueDef def, string with, GameScreen next, string backdrop = null)
        {
            this.def = def; this.with = with;
            this.next = next;
            this.backdrop = def.Backdrop ?? backdrop ?? HubScreen.ThemeFor(GameApp.I.Content, GameApp.I.Save);
        }

        /// <param name="next">Builds the screen to replace this one with once it ends — decided then, not now, so a
        /// chain of story beats sees what the earlier ones did (GG-T119).</param>
        public DialogueScreen(DialogueDef def, Func<GameScreen> next, string backdrop = null) : this(def, null, (GameScreen)null, backdrop)
        {
            nextFactory = next;
        }

        private DialogueScreen(Func<GameScreen> next, DialogueDef def, string with) : this(def, with, (GameScreen)null)
        {
            nextFactory = next;
        }

        /// <summary>Plays a runner already set up by the meta layer (a Joined scene, a bond scene, a Meeting), then goes to
        /// whatever <paramref name="next"/> builds.</summary>
        public static DialogueScreen ForRunner(DialogueRunner runner, Func<GameScreen> next) =>
            new DialogueScreen(next, runner.Def, runner.With) { run = runner };

        public override string Id => "dialogue";
        /// <summary>Keeps whatever was playing (the crawl's theme before a beat, camp music for a chat), except the ending's
        /// scene, which starts the ending's music (GG-T2725).</summary>
        public override string Music => def?.Id != Story.EndingSceneId ? null
            : music ??= App.Playlist.Moment(App.Content.Campaign, MusicPlaylist.Ending);
        private string music;
        public override bool RebuildOnResize => false; // a rebuild would replay the scene from its first line

        /// <summary>Without this, a screen change away from a still-playing dialogue (demo-mode AutoPlay is the
        /// only thing that keeps running on its own) left AutoPlay ticking on a popped screen: it kept tapping
        /// through lines, applying effects and eventually called Finish(), which Replace()/Back()'d whatever
        /// screen had since been mounted — the same failure class as LevelUpScreen's fanfare coroutine (GG-T127).</summary>
        public override void OnHidden() => done = true;

        /// <summary>A scene that hands on to a next screen (a story beat before a battle that has already spent Rested, a
        /// beat on the way to Camp) treats Back as Skip ›: popping it went back to the stage list, and relaunching
        /// charged again. Choices are never skipped, so at one Back does nothing. A plain Camp chat still pops.</summary>
        public override bool OnBack()
        {
            if (next == null && nextFactory == null) return true;
            if (!done && run != null) SkipAhead();
            return false;
        }

        protected override void Build(VisualElement root)
        {
            // Started on first show, not at construction: a beat queued behind a story crawl mustn't apply its
            // first line's effects before the player sees it.
            run ??= new DialogueRunner(App.Content, App.Save, def, with);
            shownLines = shownLog = 0;
            talking = tileSide = -1;
            // No figures stand above the box (§3.2): the backdrop shows there, and a tap on it is "next line".
            var bg = Ui.El("fill", root);
            LivingBackdrop.Show(bg, backdrop, 0);
            bg.style.unityBackgroundImageTintColor = Palette.BackdropDim;
            bg.RegisterCallback<ClickEvent>(_ => TapLine());

            var title = Ui.Text(def.Title ?? "", "small dim shadow", root);
            title.style.position = Position.Absolute; title.style.left = Fit.Inset + Space.S32; title.style.top = Space.S48;

            var skip = RowIcon.IconButton(UiText.Get("common/skip"), RowKind.Enter, SkipAhead, "btn--small", root);
            skip.name = "dlg-skip";
            skip.style.position = Position.Absolute; skip.style.right = Space.S24; skip.style.top = Space.S24;

            bondChips = Ui.El(null, root);
            bondChips.name = "dlg-bonds";
            bondChips.pickingMode = PickingMode.Ignore;
            bondChips.style.position = Position.Absolute;
            bondChips.style.left = bondChips.style.right = Fit.Inset + Fit.Edge; bondChips.style.top = Fit.H(12f);
            bondChips.style.alignItems = Align.Center;

            // The one shared text box: each line replaces the last in it; the choices sit in it too.
            var box = Ui.Panel(root, null, false, "dlg-box");
            box.AddToClassList("window--plain");
            box.AddToClassList("dlg-box");
            box.style.position = Position.Absolute;
            box.style.left = box.style.right = Fit.Inset + Fit.Edge; box.style.bottom = Space.S48;
            box.style.overflow = Overflow.Visible;
            box.RegisterCallback<ClickEvent>(e =>
            {
                // A choice/Next button's click bubbles up here too; only a tap on the box itself is "next line".
                if (e.target is VisualElement t && controls != null && (t == controls || controls.Contains(t))) return;
                TapLine();
            });
            foreach (var s in sides)
            {
                s.Speaker = s.Portrait = s.Name = null;
                s.HasTile = s.Pending = false;
                s.Lit = s.LitTarget = s.Present = s.PresentTarget = s.Shown = 0f;
            }
            // The line between the two tile slots, top-aligned; only one tile shows at a time.
            var line = Ui.El("row", box);
            line.name = "dlg-line";
            line.style.alignItems = Align.FlexStart;
            BuildSide(sides[0], line, box);
            // GG-T2410: the box fits its line. An invisible copy of the whole line sizes the text cell, so the box takes
            // the line's height from its first letter and holds still while it types; the typing copy lies over it.
            var cell = Ui.El(null, line);
            cell.name = "dlg-text-cell";
            cell.style.flexGrow = 1;
            cell.style.flexShrink = 1;
            cell.style.flexBasis = 0;
            textSizer = LineText("dlg-text-sizer", cell);
            textSizer.style.visibility = Visibility.Hidden;
            var text = LineText("dlg-text", cell);
            text.style.position = Position.Absolute;
            text.style.left = text.style.top = text.style.right = Space.S0;
            typing = null;
            BuildSide(sides[1], line, box);

            // One tap target tall even while the line types, so Next comes up right under the last line without the box
            // growing; the choices stack taller. The box never takes more than the detail share of the stage.
            controls = Ui.El("col", box);
            controls.name = "dlg-controls";
            controls.style.justifyContent = Justify.FlexEnd;
            controls.style.minHeight = Kit.Row;
            box.style.maxHeight = Fit.H(Kit.DetailMaxPct);

            typingLabel = text;
            ShowNew();
            if (DemoMode.Active) App.StartCoroutine(AutoPlay());
        }

        /// <summary>A copy of the line's text in the cell: body type, wrapping, the cell's full width.</summary>
        private static Label LineText(string name, VisualElement cell)
        {
            var t = Ui.Text("", "h2", cell);
            t.name = name;
            t.pickingMode = PickingMode.Ignore;
            t.style.whiteSpace = WhiteSpace.Normal;
            t.style.unityFontStyleAndWeight = FontStyle.Normal;
            t.style.fontSize = TypeScale.Base;
            return t;
        }

        /// <summary>Builds a side's portrait tile in the line row (the one thumbnail size, baked, so
        /// a conversation never loads a full portrait; a tap opens the full art, R9) and its name plate, which sits on the
        /// text box's top edge with two soft glow layers behind it.</summary>
        private static void BuildSide(Side s, VisualElement line, VisualElement box)
        {
            string tag = s.Index == 0 ? "left" : "right";
            var tile = Ui.Thumb(null, line, thumbOnly: true);
            tile.name = "dlg-portrait-" + tag;
            tile.style.flexShrink = 0;
            tile.style.marginLeft = s.Index == 0 ? Space.S0 : Space.S24;
            tile.style.marginRight = s.Index == 0 ? Space.S24 : Space.S0;
            SetBorder(tile, 3);
            tile.style.display = DisplayStyle.None;
            tile.RegisterCallback<ClickEvent>(e =>
            {
                if (s.Portrait == null) return; // the emblem: a tap there is "next line" like the rest of the box
                e.StopPropagation();
                ArtPreview.Open(s.Portrait);
            });
            var emblem = RowIcon.SetIcon(RowIcon.IconId(RowKind.Station), null);
            emblem.style.position = Position.Absolute;
            emblem.style.left = emblem.style.right = emblem.style.top = emblem.style.bottom = Space.S16;
            emblem.style.display = DisplayStyle.None;
            tile.Add(emblem);
            s.Tile = tile;
            s.Emblem = emblem;

            var plate = Ui.El(null, box);
            plate.name = "dlg-plate-" + tag;
            plate.pickingMode = PickingMode.Ignore;
            plate.style.position = Position.Absolute;
            plate.style.top = -Space.S64;
            if (s.Index == 0) plate.style.left = Space.S32; else plate.style.right = Space.S32;
            plate.style.height = Size.Plate;
            plate.AddToClassList("dlg-plate");
            plate.style.justifyContent = Justify.Center;
            plate.style.alignItems = Align.Center;
            Ui.Round(plate, Radius.R22);
            SetBorder(plate, 4);
            plate.style.opacity = 0f;
            s.GlowFar = Glow(plate, 22, GlowFarAlpha);
            s.GlowNear = Glow(plate, 10, GlowNearAlpha);
            s.NameLabel = Ui.Text("", null, plate);
            s.NameLabel.name = "dlg-name-" + tag;
            s.NameLabel.style.fontSize = TypeScale.Base;
            Fonts.UseHeavy(s.NameLabel);
            s.NameLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            s.Plate = plate;
        }

        /// <summary>The nameplate glows' accent alpha (far drawn first, near over it).</summary>
        private const float GlowFarAlpha = 0.18f, GlowNearAlpha = 0.4f;

        private static VisualElement Glow(VisualElement plate, float spread, float alpha)
        {
            var g = new VisualElement { pickingMode = PickingMode.Ignore };
            g.style.position = Position.Absolute;
            g.style.left = g.style.right = g.style.top = g.style.bottom = -spread;
            Ui.Round(g, Radius.R22 + spread);
            g.style.opacity = 0f;
            g.userData = alpha;
            plate.Add(g);
            return g;
        }


        private static void SetBorder(VisualElement e, float w) =>
            e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = w;

        public override void Tick(float dt)
        {
            foreach (var s in sides) Animate(s, dt);
            if (typing == null || typed >= typingText.Length) return;
            App.Audio.DuckFor(Timing.Dramatic); // POL-F3: music sits under the line while it types
            int before = (int)typed;
            typed = Mathf.Min(typingText.Length, typed + dt * CharsPerSecond);
            if ((int)typed != before) typing.text = typingText.Substring(0, (int)typed);
            if (typed >= typingText.Length) LineDone();
        }

        /// <summary>Eases a side toward its targets and draws it: the talker's tile full-bright, full-size and framed in
        /// the accent, its plate lit in the theme accent with a glow; the listener's tile dimmed, shrunk back and framed
        /// in the rail, plate greyed. A tile leaves (fading, sliding toward its own edge) before the other side's comes
        /// in, so only one ever shows; a side handed to a new speaker steps the old one off first. Reduce Motion keeps the
        /// fades and drops the slide and the scale.</summary>
        private void Animate(Side s, float dt)
        {
            s.Lit = Mathf.MoveTowards(s.Lit, s.LitTarget, dt / Timing.Standard);
            float presentTarget = s.Pending ? 0f : s.PresentTarget;
            s.Present = Mathf.MoveTowards(s.Present, presentTarget, dt / (presentTarget < s.Present ? Timing.Quick : Timing.Standard));
            if (s.Pending && s.Present <= 0f)
            {
                s.Pending = false;
                Occupy(s, s.PendingSpeaker, s.PendingPortrait, s.PendingName);
            }
            float shownTarget = tileSide == s.Index && s.HasTile && !s.Pending ? 1f : 0f;
            if (shownTarget > s.Shown && sides[1 - s.Index].Shown > 0f) shownTarget = s.Shown;
            s.Shown = Mathf.MoveTowards(s.Shown, shownTarget, dt / (shownTarget < s.Shown ? Timing.Quick : Timing.Standard));
            if (s.Tile == null) return;

            bool calm = App.Settings.ReduceMotion;
            float lit = Ease.Out(s.Lit), present = Ease.Out(s.Present), shown = Ease.Out(s.Shown);
            var accent = Art.ThemeAccent;

            s.Tile.style.display = s.Shown > 0f ? DisplayStyle.Flex : DisplayStyle.None;
            s.Tile.style.opacity = shown;
            s.Tile.style.translate = new Translate(calm ? 0f : s.Outward * (1f - shown) * TileSlide, 0);
            s.Tile.style.scale = new Scale(Vector2.one * (calm ? 1f : Mathf.Lerp(0.93f, 1f, lit)));
            var tint = Palette.Grey(Mathf.Lerp(0.42f, 1f, lit));
            var art = s.Tile.Q(Ui.ThumbArt);
            if (art != null) art.style.unityBackgroundImageTintColor = tint;
            s.Emblem.style.unityBackgroundImageTintColor = tint;
            var frame = Color.Lerp(Palette.Pewter, Palette.GlassLit, lit);
            s.Tile.style.borderTopColor = s.Tile.style.borderBottomColor = s.Tile.style.borderLeftColor = s.Tile.style.borderRightColor = frame;

            s.Plate.style.opacity = present * Mathf.Lerp(0.6f, 1f, lit);
            s.Plate.style.scale = new Scale(Vector2.one * (calm ? 1f : Mathf.Lerp(0.9f, 1.06f, lit)));
            s.Plate.style.translate = new Translate(0, calm ? 0f : Mathf.Lerp(8f, 0f, lit));
            var dimBg = Palette.Ink.WithA(0.92f);
            // GG-T2579: the lit plate is the speaker's colour taken darker until the white name on it reads at 4.5:1
            // (with a little margin for the plate's 2% see-through); a light accent like the Knight's went only to 4.3:1.
            // GG-T3588: the two glows are the plate's children, so their accent wash lies over the plate's inside too (far
            // 18%, then near 40%): the Knight's plate measured #637AA9 (4.3:1) though the bare plate cleared 4.7. The check
            // now reads the plate as seen behind the name; a near-white custom accent that black alone can't carry also
            // thins the glow.
            var litBg = Color.Lerp(accent, Palette.Black, 0.3f); litBg.a = 1f;
            float glowK = 1f;
            Color Seen() => Color.Lerp(Color.Lerp(litBg, accent, GlowFarAlpha * glowK), accent, GlowNearAlpha * glowK);
            for (int i = 0; i < 48 && Palette.Contrast(Seen(), Palette.White) < 4.7f; i++)
            {
                if (i < 32) litBg = Color.Lerp(litBg, Palette.Black, 0.08f); else glowK *= 0.85f;
            }
            litBg.a = 0.98f;
            s.Plate.style.backgroundColor = Color.Lerp(dimBg, litBg, lit);
            var border = Color.Lerp(Palette.PlateRim, Color.Lerp(accent, Palette.White, 0.55f), lit);
            s.Plate.style.borderTopColor = s.Plate.style.borderBottomColor = s.Plate.style.borderLeftColor = s.Plate.style.borderRightColor = border;
            s.NameLabel.style.color = Color.Lerp(Palette.TextDim, Palette.White, lit);
            foreach (var g in new[] { s.GlowNear, s.GlowFar })
            {
                var c = accent; c.a = (float)g.userData * glowK;
                g.style.backgroundColor = c;
                g.style.opacity = lit;
            }
        }

        /// <summary>Puts <paramref name="speaker"/> on the side: their baked thumbnail in the tile (<paramref name="portrait"/>
        /// already checked by <see cref="TileArt"/>), else a keeper's station emblem, else no tile. The same speaker with
        /// another expression cross-fades in place.</summary>
        private void Occupy(Side s, string speaker, string portrait, string name)
        {
            string was = s.Portrait;
            bool sameSpeaker = s.Speaker == speaker;
            s.Speaker = speaker;
            s.Portrait = portrait;
            s.Name = name;
            s.HasTile = portrait != null || Keeper(speaker);
            if (s.Tile == null) return;
            if (sameSpeaker && was != null && portrait != null && was != portrait && s.Shown > 0f) CrossFade(s.Tile, was);
            Ui.PortraitThumb(s.Tile, portrait, true, thumbOnly: true);
            s.Emblem.style.display = portrait == null && s.HasTile ? DisplayStyle.Flex : DisplayStyle.None;
            s.NameLabel.text = name ?? "";
            // GG-T3756: a name the player gave stays on one line in half the box (the other speaker's plate has the rest) and scrolls past that.
            bool own = name != null && App.Save.Roster.Exists(h => HeroNames.Own(h) == name);
            s.NameLabel.style.whiteSpace = own ? WhiteSpace.NoWrap : (StyleEnum<WhiteSpace>)StyleKeyword.Null;
            s.NameLabel.style.maxWidth = own ? Length.Percent(100) : (StyleLength)StyleKeyword.Null;
            s.Plate.style.maxWidth = own ? Length.Percent(48) : (StyleLength)StyleKeyword.Null;
            s.Plate.style.display = string.IsNullOrEmpty(name) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        /// <summary>The old expression <paramref name="was"/> laid over the tile and faded out over the new one.</summary>
        private void CrossFade(VisualElement tile, string was)
        {
            var ghost = new VisualElement { pickingMode = PickingMode.Ignore };
            ghost.style.position = Position.Absolute;
            ghost.style.left = ghost.style.right = ghost.style.top = ghost.style.bottom = Space.S0;
            tile.Add(ghost);
            Ui.PortraitThumb(ghost, was, true, thumbOnly: true);
            App.StartCoroutine(FadeOutGhost(ghost));
        }

        private static IEnumerator FadeOutGhost(VisualElement ghost)
        {
            yield return Tween.Fade(ghost, 1f, 0f, Timing.Quick);
            ghost.RemoveFromHierarchy();
        }

        /// <summary>The portrait id a tile draws: one with a baked thumbnail, else null. A conversation never loads a full
        /// portrait (R9, DESIGN_SYSTEM §3.2).</summary>
        private static string TileArt(string id) => HasPortrait(id) && Art.Thumb(id) != null ? id : null;

        /// <summary>A caravan keeper speaking as itself (a classless speaker named for a Camp NPC; dialogues call the
        /// Blacksmith "smith"): with no thumbnail yet its tile shows the station emblem, as the vendor menu does (§3.1).</summary>
        private bool Keeper(string speakerId) =>
            (speakerId == "smith" || CampNpcs.All.Contains(speakerId)) && run.Def.Speakers.FirstOrDefault(x => x?.Id == speakerId)?.Class == null;

        private bool Typing => typing != null && typed < typingText.Length;

        /// <summary>Puts the newest transcript line in the box (one per Advance/Choose; lines rushed past by Skip
        /// still claim their sides) and toasts what effects did; a bond change shows as a bond chip instead.</summary>
        private void ShowNew()
        {
            int chips = 0;
            while (shownLog < run.Log.Count)
            {
                int at = shownLog++;
                if (run.BondChanges.TryGetValue(at, out var bond) && bondChips != null) ShowBond(bond, chips++);
                else
                {
                    App.Toast(run.Log[at]);
                    App.Audio.Sfx("ui.buy");
                }
            }
            if (run.Finished) { Finish(); return; }
            if (shownLines >= run.Transcript.Count) return;
            int before = talking;
            DialogueLine line = null;
            while (shownLines < run.Transcript.Count)
            {
                line = run.Transcript[shownLines++];
                Speak(line);
            }
            if (talking != before && before >= 0) App.Audio.Sfx("battle.slide", 0.45f);
            ShowLine(line);
        }

        /// <summary>Hands the line's speaker a side and lights it: the talker's plate and tile come up, the other side's
        /// go down. The tile is the last speaker's other than the Commander's: a Commander line leaves it where it is,
        /// dimmed, and a speaker with no art takes it away so the line has the box's full width.</summary>
        private void Speak(DialogueLine line)
        {
            int side = SideFor(line);
            var s = sides[side];
            string speaker = line.SpeakerId ?? "";
            string portrait = TileArt(line.Portrait);
            if ((s.Pending ? s.PendingSpeaker : s.Speaker) != speaker)
            {
                if (s.Speaker == null || s.Present <= 0f) { s.Pending = false; Occupy(s, speaker, portrait, line.Name); }
                else { s.Pending = true; s.PendingSpeaker = speaker; s.PendingPortrait = portrait; s.PendingName = line.Name; }
            }
            else if ((s.Pending ? s.PendingPortrait : s.Portrait) != portrait)
            {
                if (s.Pending) s.PendingPortrait = portrait;
                else Occupy(s, speaker, portrait, line.Name);
            }
            if (!line.Commander) tileSide = portrait != null || Keeper(speaker) ? side : -1;
            s.PresentTarget = 1f;
            s.LitTarget = 1f;
            sides[1 - side].LitTarget = 0f;
            talking = side;
        }

        private void ShowLine(DialogueLine line)
        {
            typing = typingLabel;
            typingText = line.Text ?? "";
            typed = 0;
            typing.text = "";
            if (textSizer != null) textSizer.text = typingText;
            controls.Clear();
            App.Audio.Sfx("ui.select");
        }

        /// <summary>The side a speaker stands on: theirs if they already have one, else a free one, else (a third
        /// speaker) the side of whoever is not talking right now, so the one who just spoke stays put. In a dialogue with
        /// a Commander speaker, the Commander takes the right and everyone else the left, so the face reads first and the
        /// player's words sit where a phone puts a reply (§3.2, flipping GG-T1576).</summary>
        private int SideFor(DialogueLine line)
        {
            if (CommanderSpeaker != null) return line.Commander ? 1 : 0;
            string speakerId = line.SpeakerId ?? "";
            for (int i = 0; i < 2; i++)
                if ((sides[i].Pending ? sides[i].PendingSpeaker : sides[i].Speaker) == speakerId) return i;
            for (int i = 0; i < 2; i++)
                if (sides[i].Speaker == null && !sides[i].Pending) return i;
            return talking < 0 ? 0 : 1 - talking;
        }

        /// <summary>True when there is portrait art for class <paramref name="id"/> (a speaker's class, or the class an NPC
        /// speaker's <c>Portrait</c> borrows, GG-T557). Dialogue shows its baked thumbnail as a tile (§3.2).</summary>
        internal static bool HasPortrait(string id) => !string.IsNullOrEmpty(id) && !id.StartsWith("$") && Art.HasPortrait(id);

        /// <summary>The dialogue's Commander speaker (GG-T1576), or null when the player doesn't speak in it.</summary>
        private DialogueSpeaker CommanderSpeaker => run.Def.Speakers.FirstOrDefault(x => x?.Class == Commander.Token);

        /// <summary>The line has fully typed out: offer its choices, or a Next button. GG-T1576: choices are the
        /// Commander's lines, so in a dialogue with a Commander speaker their side lights (stepping on if not there yet);
        /// either way the tile dims while the choices show (§3.2).</summary>
        private void LineDone()
        {
            if (typing != null) typing.text = typingText;
            controls.Clear();
            if (run.AwaitingChoice)
            {
                var commander = CommanderSpeaker;
                if (commander != null)
                {
                    var (name, portrait) = run.Resolve(commander);
                    Speak(new DialogueLine { SpeakerId = commander.Id, Name = name, Portrait = portrait, Commander = true });
                }
                else if (tileSide >= 0) sides[tileSide].LitTarget = 0f;
                var choices = run.Choices;
                for (int i = 0; i < choices.Count; i++)
                {
                    int idx = i;
                    var b = RowIcon.IconButton(Commander.Fill(choices[i].Label, App.Save, App.Profile?.Name), RowKind.Talk, () => Choose(idx), i == 0 ? "btn--primary" : null, controls);
                    b.name = "choice-" + i;
                    b.AddToClassList("dlg-choice");
                    b.style.opacity = 0f;
                    App.StartCoroutine(FadeUp(b, i * 0.06f));
                }
            }
            else
            {
                var b = RowIcon.IconButton(UiText.Get(run.Node.Next == null ? "common/done" : "results/next"), RowKind.Enter, Advance, "btn--primary btn--small", controls);
                b.name = "dlg-next";
                b.style.alignSelf = Align.FlexEnd; b.style.width = Size.Card;
                b.style.opacity = 0f;
                App.StartCoroutine(FadeUp(b, 0f));
            }
        }

        private IEnumerator FadeUp(VisualElement e, float delay)
        {
            if (delay > 0) yield return Tween.Wait(delay);
            yield return Tween.SlideIn(e, new Vector2(0f, 30f), Timing.Quick);
        }

        private void TapLine()
        {
            if (done) return;
            if (Typing) { FinishLine(); return; }
            if (!run.AwaitingChoice) Advance();
        }

        /// <summary>The line being typed shows in full at once (GG-T2150: the audit's settled dialogue box).</summary>
        internal void FinishLine()
        {
            if (done || !Typing) return;
            typed = typingText.Length;
            typing.text = typingText;
            LineDone();
        }

        private void Advance()
        {
            if (done || Typing || !run.Advance()) return;
            ShowNew();
        }

        private void Choose(int index)
        {
            if (done) return;
            var r = run.Choose(index);
            if (!r.Ok) { App.Audio.Sfx("ui.error"); return; }
            App.Audio.Sfx("ui.confirm");
            App.Persist();
            ShowNew();
        }

        // ── bond chips (GG-T1297) ───────────────────────────────────────────────────

        /// <summary>A Trust or cohesion change that landed: the hero's (or the pair's) thumbnails and the amount slide in,
        /// hold and fade; a tier-up adds a gold "Tier N!" line, a pop and the power-up cue (Law 5). Reduce Motion keeps
        /// the text and sound and drops the slide and pop. <paramref name="order"/> staggers chips from one choice.</summary>
        private void ShowBond(DialogueRunner.BondChange b, int order)
        {
            string Name(string id) => HeroNames.Short(App.Content, App.Save, id);
            var chip = Ui.El("kit-chip dlg-bond" + (b.TierUp ? " dlg-bond--tier" : ""), bondChips);
            chip.name = "dlg-bond-" + (b.B == null ? b.A : b.A + "-" + b.B);
            chip.pickingMode = PickingMode.Ignore;
            chip.style.opacity = 0f;
            foreach (var id in b.B == null ? new[] { b.A } : new[] { b.A, b.B })
                Ui.Thumb(id, chip).AddToClassList("dlg-bond__thumb");
            var col = Ui.El("col dlg-bond__text", chip);
            string what = b.B == null ? UiText.Get("dialogue/bond/trust", ("name", Name(b.A))) : UiText.Get("dialogue/bond/pair", ("a", Name(b.A)), ("b", Name(b.B)));
            var amount = Ui.Text(UiText.Get("dialogue/bond/moved", ("what", what), ("n", b.Moved.ToString("+0;-0"))), b.Moved > 0 ? null : "dim", col);
            Fonts.UseHeavy(amount);
            if (b.TierUp) Ui.Text(UiText.Get("dialogue/bond/tier-up", ("n", b.TierAfter)), "small gold", col);
            App.StartCoroutine(PlayBond(chip, b, order * Timing.Emphasis));
        }

        private IEnumerator PlayBond(VisualElement chip, DialogueRunner.BondChange b, float delay)
        {
            if (delay > 0) yield return Tween.Wait(delay);
            bool calm = App.Settings.ReduceMotion;
            App.Audio.Sfx(b.TierUp ? "battle.powerup" : b.Moved > 0 ? "ui.buy" : "status.debuff");
            yield return Tween.Run(Timing.Standard, k =>
            {
                chip.style.opacity = k;
                if (!calm) chip.style.translate = new Translate(0, Mathf.Lerp(-40f, 0f, k));
            }, Ease.Out);
            if (b.TierUp) yield return Tween.Pop(chip, 1.15f, Timing.Emphasis);
            yield return Tween.Wait(b.TierUp ? Timing.Cinematic * 2f : Timing.Cinematic * 1.5f);
            yield return Tween.Run(Timing.Standard, k =>
            {
                chip.style.opacity = 1f - k;
                if (!calm) chip.style.translate = new Translate(0, Mathf.Lerp(0f, -20f, k));
            });
            chip.RemoveFromHierarchy();
        }

        /// <summary>Skip ›: rushes through lines up to the next choice (choices are never skipped — they can change the
        /// save), or to the end.</summary>
        private void SkipAhead()
        {
            if (done) return;
            if (Typing) { typed = typingText.Length; typing.text = typingText; }
            int guard = 0;
            while (!run.Finished && !run.AwaitingChoice && guard++ < 200) run.Advance();
            ShowNew();
            if (!done && typing != null) { typed = typingText.Length; LineDone(); }
        }

        private IEnumerator AutoPlay()
        {
            while (!done)
            {
                yield return Tween.Wait(Timing.Cinematic + Timing.Quick);
                if (done) yield break;
                if (Typing) TapLine();
                else if (run.AwaitingChoice) Choose(run.Choices.Count - 1); // the last choice is the way out by convention
                else Advance();
            }
        }

        private void Finish()
        {
            if (done) return;
            done = true;
            controls?.Clear();
            App.Persist();
            var then = next ?? nextFactory?.Invoke();
            if (then != null) App.Router.Replace(then);
            else if (!App.Router.Back()) App.Router.ResetTo(new HubScreen()); // nothing under it: never strand on a finished scene
        }
    }

    /// <summary>Camp's Talk row (§27.1, GG-T117): the party and every joined Camp NPC, one row each with what they'd talk
    /// about. GG-T2023: a hero's bond scenes, open or locked, sit in that hero's own sheet (<see cref="TalkPartnerScreen"/>),
    /// not as rows under them; the row carries the New badge and a count when anything there is new.</summary>
    public sealed class TalkScreen : HubPage
    {
        public override string Id => "talk";
        protected override string Title => UiText.Get("camp/tile/talk");

        protected override void BuildBody(VisualElement body)
        {
            var list = Ui.ListPanel(body, null, out var scroll, "talk-list");
            var scenes = DialogueRunner.BondScenes(C, S);
            var partners = DialogueRunner.TalkPartners(S);
            foreach (var who in partners)
            {
                bool npc = who.StartsWith(ContentLoader.NpcFlagPrefix);
                string npcId = npc ? who.Substring(ContentLoader.NpcFlagPrefix.Length) : null;
                var topic = DialogueRunner.TalkTopic(C, S, who);
                string name = npc ? DialogueRunner.Npc(C, npcId) : HeroNames.Short(C, S, who);
                var own = npc ? new List<BondScene>() : TalkPartnerScreen.ScenesOf(scenes, who);
                int fresh = (topic != null && !S.SeenDialogues.Contains(topic.Id) ? 1 : 0) + own.Count(b => b.Unlocked);
                string value = fresh > 1 ? UiText.Get("talk/fresh", ("n", fresh)) : fresh == 1 ? UiText.Get("talk/new")
                    : topic == null ? UiText.Get(own.Count > 0 ? "talk/nothing-new" : "talk/nothing") : topic.Title ?? "";
                Action open = own.Count > 0 ? () => App.Router.Push(new TalkPartnerScreen(who))
                    : (Action)(() => App.Router.Push(new DialogueScreen(topic, npc ? null : who, null)));
                var row = Ui.MenuRow(name, value, open, list, null, topic != null || own.Count > 0);
                // GG-T748: every partner leads with its kind icon (BIBLE §26.7). An NPC: the thumbnail of the topic's first
                // speaker with art (GG-T225), else the bust emblem; a hero: its baked thumbnail (§12.1.1, GG-T720). The whole
                // figure shows only when a thumbnail is tapped (R9).
                // GG-T3617: a partner who speaks in the topic shows their own art or the emblem, never the next speaker's face.
                var self = npc ? topic?.Speakers.FirstOrDefault(sp => sp.Id == npcId) : null;
                string npcArt = (self != null ? new[] { self } : topic?.Speakers.ToArray() ?? Array.Empty<DialogueSpeaker>())
                    .Select(sp => sp.Portrait ?? sp.Class).FirstOrDefault(DialogueScreen.HasPortrait);
                npcArt = npc ? CampFaces.Of(npcId) ?? npcArt : npcArt; // the face Camp shows (GG-T3836)
                var icon = npc ? row.KindIcon(RowKind.Npc, npcArt)
                    : row.KindIcon(RowKind.Hero, DialogueScreen.HasPortrait(who) ? who : null);
                if (npc && npcArt == null)
                {
                    // GG-T3843: a keeper with no portrait yet shows their emblem in the same frame every face has
                    icon.AddToClassList("menu-icon--face");
                    row.AddToClassList("menu-row--face");
                    icon.style.width = icon.style.height = Kit.Thumb;
                    icon.style.backgroundSize = new BackgroundSize(Length.Percent(60), Length.Percent(60));
                }
                row.name = "talk-" + (npc ? npcId : who);
                if (fresh > 0)
                {
                    RowIcon.Badge(icon, RowKind.New, "talk-new"); // GG-T2767
                    row.Q<Label>("value").AddToClassList("gold");
                }
            }
            var together = scenes.Where(b => b.Unlocked && b.Def.Trigger.Kind == DialogueTriggerKind.Cohesion).ToList();
            if (together.Count > 0)
            {
                Ui.Section("Together", list).name = "talk-together";
                foreach (var b in together) TalkPartnerScreen.SceneRow(list, b, null);
            }
            if (partners.Count == 0 && together.Count == 0) Ui.EmptyState(list, RowKind.Talk, UiText.Get("talk/empty"), "talk-empty");
            Ui.SelectFirst(list);
        }
    }
}
