using System.Collections;
using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// One hero at a time: portrait slam, an XP bar that ticks through every level crossed, then stat
    /// deltas — fanfare between a battle and PostBattleScreen (owner direction 2026-10-11: "pomp and
    /// circumstance... the same tempo and pause that makes video games enjoyable"). Reuses
    /// Tween.SlamIn's reveal and CutIns.ChargeAnim's tween-driven bar-fill idiom.
    /// Only ever reached via <see cref="PostBattleScreen.RouteFrom"/>, which skips it entirely when
    /// nobody leveled up. A
    /// roster ability the new level unlocked is named after the stats (GG-T3521); one that found the four slots full is then
    /// offered in exchange for one of them (GG-T3724), and the bar never changes unasked.
    /// </summary>
    public sealed class LevelUpScreen : GameScreen, ICodexNoticeHost
    {
        /// <summary>GG-T2406: the battle's "New Codex entry" note, lettered at the pane's foot for every hero's fanfare
        /// instead of a toast in the empty band above (this screen has no header).</summary>
        private string codexNote;
        private readonly BattleReport report;
        private readonly string stageId;
        private int index;
        private Coroutine running;
        private readonly List<Coroutine> reveals = new List<Coroutine>();
        private VisualElement portraitRow, xpBar, statColumn;
        private Label levelLabel;
        private Button skipButton;
        /// <summary>The ability whose swap is on offer, or null during the fanfare.</summary>
        private string offer;
        /// <summary>This hero's offers already answered.</summary>
        private readonly HashSet<string> answered = new HashSet<string>();
        private bool skipHandlerBound;
        /// <summary>Set once the router pops this screen. The fanfare coroutine runs on GameApp, not on this screen, so
        /// without this it played on after a ResetTo (the harness's randombattle calls one mid-fanfare): it rebuilt a
        /// popped screen against a generated stage already pruned ("Unknown stage 'skirmish-…'") and its Advance()
        /// Replace()d whatever screen had just been mounted (GG-T127).</summary>
        private bool hidden;

        public LevelUpScreen(BattleReport report, string stageId) { this.report = report; this.stageId = stageId; }
        public override string Id => "levelup";
        public override string Music => music ??= App.Playlist.Moment(App.Content.Campaign, MusicPlaylist.LevelUp) ?? "heroic-age-00";
        private string music;

        public override void OnHidden()
        {
            hidden = true;
            if (running != null) App.StopCoroutine(running);
            running = null;
            foreach (var co in reveals) if (co != null) App.StopCoroutine(co);
            reveals.Clear();
        }

        protected override void Build(VisualElement root)
        {
            var c = App.Content;
            var (classId, from, _) = report.LevelUps[index];
            var def = c.Class(classId);

            var bg = Ui.El("fill", root);
            LivingBackdrop.Show(bg, PostBattleScreen.ThemeOf(c, report, stageId), 1);
            bg.style.unityBackgroundImageTintColor = Palette.BackdropDim;
            // GG-T2406 (DESIGN_SYSTEM layout, BIBLE §9.0):the title and one standard pane centred in the content column, every line in the
            // pane on its left edge, the Codex note at the pane's foot, and Skip / Learn in the footer in the thumb zone.
            var col = Ui.El("fill col", root);
            Fit.Columnize(col, Space.S32); // the same centred column as the results this fanfare hands off to
            Ui.El("grow", col);

            var head = Ui.Display(UiText.Get("levelup/title"), col, "shadow");
            head.name = "levelup-title";
            head.style.fontSize = TypeScale.Celebration;
            head.style.unityTextAlign = TextAnchor.MiddleCenter;
            head.style.color = Palette.Gold;
            Ui.Margin(head, bottom: Space.S24);

            var pane = Ui.Panel(col, null, false, "levelup-pane");
            portraitRow = Ui.El("row", pane);
            portraitRow.style.opacity = 0f;
            var frame = Ui.El(null, portraitRow);
            frame.style.width = Size.PortraitW; frame.style.height = Size.PortraitH; frame.style.flexShrink = 0;
            frame.style.borderTopWidth = frame.style.borderBottomWidth = frame.style.borderLeftWidth = frame.style.borderRightWidth = Size.Hairline;
            var roleColor = Ui.RoleColor(def.Role);
            frame.style.borderTopColor = frame.style.borderBottomColor = frame.style.borderLeftColor = frame.style.borderRightColor = roleColor;
            frame.style.backgroundColor = Palette.Ink.WithA(0.6f);
            frame.style.backgroundImage = new StyleBackground(Art.PortraitFigure(classId));
            frame.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);

            // Name, role badge, level and XP bar share one left edge (flex-start: the badge no longer stretches); the bar
            // alone spans the column.
            var info = Ui.El("col grow", portraitRow);
            Ui.Margin(info, left: Space.S24);
            info.style.flexShrink = 1;
            info.style.alignItems = Align.FlexStart;
            HeroNameUi.Fit(Ui.Heading(HeroNames.Short(App.Content, App.Save, classId), info, "shadow"), App.Save.Hero(classId)).name = "levelup-name";
            Ui.Margin(Ui.RoleBadge(def.Role, info), bottom: Space.S8);
            levelLabel = Ui.Heading(UiText.Get("common/level", ("n", from)), info, "shadow gold");
            levelLabel.name = "levelup-level";
            xpBar = Ui.TapTip(Ui.ProgressBar(0f, info, null, "levelup-xp"), "xp"); // GG-T2789
            xpBar.style.alignSelf = Align.Stretch;
            Ui.Margin(xpBar, top: Space.S8);

            statColumn = Ui.El("col", pane);

            if (codexNote != null)
            {
                var note = Ui.Para(codexNote, pane);
                note.name = "levelup-codex";
                Ui.Margin(note, top: Space.S16);
            }

            Ui.El("grow", col);

            // Root is reused across Refresh() calls (one per hero that leveled up) — Root.Clear() drops
            // child elements but not callbacks registered on Root itself, so this must only ever bind once
            // or each additional hero stacks another handler and a single tap fires Skip() that many times.
            // A tap on the Skip button's own ClickEvent also bubbles up to root — without the Button filter one
            // tap on "Skip ›" ran Skip() twice and jumped past the next hero's fanfare too (GG-T70).
            if (!skipHandlerBound) { root.RegisterCallback<ClickEvent>(e => { if (offer == null && !(e.target is Button)) Skip(); }); skipHandlerBound = true; }
            // The standard footer (as PostBattleScreen's): Skip, the primary.
            var footer = Ui.Footer(col, "levelup-footer");
            skipButton = FooterButton(UiText.Get("common/skip"), RowKind.Enter, Skip, true, footer);
            skipButton.name = "levelup-skip";
            offer = null; // a rebuild replays the fanfare, then asks again
            Ui.El("", col).style.height = Kit.Gap;

            // A rebuild mid-fanfare (a resize) restarts this hero's fanfare: stop the one already playing, or two ran at
            // once and each Advance()d (a hero skipped, PostBattle Replace()d twice).
            if (running != null) App.StopCoroutine(running);
            foreach (var co in reveals) if (co != null) App.StopCoroutine(co);
            reveals.Clear();
            running = App.StartCoroutine(PlayHero());
        }

        /// <summary>Android Back skips the rest of the fanfare to the results, like Skip on the last hero — it must not
        /// pop past them (the results' Continue runs the ending, offers and story beats).</summary>
        public override bool OnBack()
        {
            if (hidden || leaving) return false;
            leaving = true;
            if (running != null) App.StopCoroutine(running);
            running = null;
            App.Router.Replace(new PostBattleScreen(report, stageId));
            return false;
        }

        private bool leaving;

        public bool ShowCodexNotice(string text)
        {
            if (hidden || leaving || Root == null) return false;
            codexNote = text;
            var note = Root.Q<Label>("levelup-codex");
            if (note != null) { note.text = text; return true; }
            var pane = Root.Q("levelup-pane");
            if (pane == null) return false;
            note = Ui.Para(text, pane);
            note.name = "levelup-codex";
            Ui.Margin(note, top: Space.S16);
            return true;
        }

        private static Button FooterButton(string text, RowKind kind, System.Action onClick, bool primary, VisualElement footer)
        {
            var b = RowIcon.IconButton(text, kind, onClick, primary ? "btn--primary" : null, footer);
            b.style.flexGrow = 1; b.style.flexShrink = 1; b.style.flexBasis = 0;
            return b;
        }

        private void Skip()
        {
            if (hidden) return;
            if (running != null) App.StopCoroutine(running);
            running = null;
            foreach (var co in reveals) if (co != null) App.StopCoroutine(co);
            reveals.Clear();
            if (offer != null) answered.Add(offer);
            Advance();
        }

        /// <summary>The next ability this level-up brought that the full bar left out, or null. Bots and demos aren't asked.</summary>
        private string NextOffer()
        {
            var (classId, from, to) = report.LevelUps[index];
            var hero = App.Save?.Hero(classId);
            if (hero == null || Coach.Suppressed) return null;
            return Progression.UnlockedBetween(App.Content, App.Content.Class(classId), from, to)
                .Find(id => hero.Known.Contains(id) && !hero.Bar.Contains(id) && !answered.Contains(id));
        }

        /// <summary>GG-T3724: the new ability and the four slots; tapping one swaps it in, the footer keeps the loadout.</summary>
        private void ShowOffer(string id)
        {
            offer = id;
            var c = App.Content;
            var (classId, _, to) = report.LevelUps[index];
            var hero = App.Save.Hero(classId);
            var ability = c.TryAbility(id);
            portraitRow.style.opacity = 1f; // a Skip can land here mid-slam
            portraitRow.style.scale = new Scale(Vector2.one);
            portraitRow.style.rotate = new Rotate(0f);
            levelLabel.text = UiText.Get("common/level", ("n", to));
            Ui.SetProgress(xpBar, Mathf.Clamp01((hero.TotalXp - Formulas.TotalXpForLevel(to)) / (float)Formulas.XpToNext(to)));
            statColumn.Clear();
            Ui.Margin(Ui.Para(UiText.Get("levelup/unlocked", ("name", ability.Name)), statColumn, "gold"), top: Space.S16);
            GlossaryText.Create(ability.Description ?? "", "kit-text dim", statColumn).style.whiteSpace = WhiteSpace.Normal;
            Ui.Margin(Ui.Para(UiText.Get("levelup/swap-ask"), statColumn), top: Space.S16);
            for (int i = 0; i < hero.Bar.Count && i < Progression.MaxBarSlots; i++)
            {
                int slot = i;
                string entry = hero.Bar[slot];
                if (entry == null) continue;
                bool item = entry.StartsWith("item:", System.StringComparison.Ordinal);
                string name = (item ? c.TryItem(entry.Substring(5))?.Name : c.TryAbility(entry)?.Name) ?? entry;
                RowIcon.IconButton(UiText.Get("levelup/swap-for", ("name", name)), item ? RowKind.Item : RowKind.Ability, () =>
                {
                    if (hidden || leaving || offer != id) return;
                    if (Abilities.Assign(c, App.Save, hero, slot, id).Ok) { App.Audio.Sfx("ui.buy"); App.Persist(); }
                    Skip();
                }, null, statColumn).name = "levelup-swap-" + slot;
            }
            skipButton.Q<Label>().text = UiText.Get("levelup/swap-keep");
        }

        private void Advance()
        {
            if (hidden || leaving) return;
            if (NextOffer() is string ask) { ShowOffer(ask); return; }
            answered.Clear();
            index++;
            if (index >= report.LevelUps.Count) { leaving = true; App.Router.Replace(new PostBattleScreen(report, stageId)); return; }
            Refresh();
        }

        private IEnumerator PlayHero()
        {
            var (classId, from, to) = report.LevelUps[index];
            var def = App.Content.Class(classId);
            var hero = App.Save.Hero(classId);

            App.Audio.DuckFor(Timing.Cinematic * 3f); // POL-F3: the fanfare plays over a ducked track
            yield return Tween.SlamIn(portraitRow);
            yield return Tween.Wait(Timing.Standard);

            // A battle can carry a hero past more than one level; tick fully through each one crossed
            // (bar fills, "Lv N" pops, resets) before a true partial fill for the level landed on.
            for (int lvl = from; lvl < to; lvl++)
            {
                App.Audio.Sfx("story.level_up", 0.8f, 1f + 0.06f * (lvl - from)); // GG-T2900: a bell per level, rising
                yield return Tween.Run(Timing.Standard, k => Ui.SetProgress(xpBar, k));
                levelLabel.text = UiText.Get("common/level", ("n", lvl + 1));
                reveals.Add(App.StartCoroutine(Tween.Pop(levelLabel, 1.3f, 0.2f)));
                yield return Tween.Wait(Timing.Quick);
                Ui.SetProgress(xpBar, 0f);
            }
            int intoFinal = hero != null ? hero.TotalXp - Formulas.TotalXpForLevel(to) : 0;
            float finalFrac = Mathf.Clamp01(intoFinal / (float)Formulas.XpToNext(to));
            App.Audio.Sfx("battle.orb", 0.5f);
            yield return Tween.Run(Timing.Emphasis, k => Ui.SetProgress(xpBar, Mathf.Lerp(0f, finalFrac, k)));
            yield return Tween.Wait(Timing.Standard);

            var before = Formulas.StatsAtLevel(def, from);
            var after = Formulas.StatsAtLevel(def, to);
            foreach (var (label, b, a) in StatRows(before, after))
            {
                var row = Ui.Field(label, UiText.Get("levelup/stat", ("from", b.ToString("0")), ("to", a.ToString("0")), ("gain", (a - b).ToString("0"))), statColumn, "good", "levelup-stat-" + label.ToLowerInvariant());
                row.Q<Label>("value").style.whiteSpace = WhiteSpace.NoWrap; // the column grows row by row; a short value never wraps
                reveals.Add(App.StartCoroutine(Tween.Pop(row, 1.15f, 0.15f)));
                yield return Tween.Wait(Timing.Instant);
            }
            // GG-T3521: a level that reached one of the hero's roster abilities names it (Progression.LearnRoster taught it).
            foreach (var id in Progression.RosterActives(App.Content, def))
            {
                int at = Progression.UnlockLevel(App.Content, def, id);
                if (at <= from || at > to || hero == null || !hero.Known.Contains(id) || !(App.Content.TryAbility(id) is AbilityDef ab)) continue;
                App.Audio.Sfx("battle.powerup", 0.8f);
                var line = Ui.Para(UiText.Get("levelup/unlocked", ("name", ab.Name)), statColumn, "gold");
                line.name = "levelup-unlocked-" + id;
                Ui.Margin(line, top: Space.S16);
                reveals.Add(App.StartCoroutine(Tween.Pop(line, 1.3f, 0.2f)));
                yield return Tween.Wait(Timing.Standard);
            }
            yield return Tween.Wait(Timing.Cinematic); // the fanfare hold
            running = null;
            Advance();
        }

        private static IEnumerable<(string label, float before, float after)> StatRows(Stats before, Stats after)
        {
            foreach (var (id, _) in Stats.Ids)
                if (after.Get(id) > before.Get(id)) yield return (id, before.Get(id), after.Get(id));
        }
    }
}
