using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T2608 (BIBLE §34.2): one region's stage list, a vertical scroll of screen-wide entry buttons in
    /// <see cref="ThemeDef.Entries"/> order. A stage row shows its cleared badge, recommended level, waves and drop hint
    /// and goes through <see cref="StageConfirmScreen"/> (then <see cref="StageLauncher"/>) as Stage select did; a beat row
    /// (talk, crawl, cutscene) shows its kind's icon and plays its beat on tap (GG-T2718); every entry past the region's <see cref="Progression.Frontier"/>
    /// collapses into one locked teaser row. The list opens scrolled to the frontier entry. "All regions" opens Stage
    /// select's region step. Phone-first (§34): no cursor gutter, sizes from Tokens.
    /// </summary>
    public sealed class RegionScreen : HubPage
    {
        private readonly string regionId;
        private readonly int? focusAt;
        /// <param name="focusAt">GG-T2609: the entry to open scrolled to (the one after a beat just played); null opens at
        /// the region's frontier.</param>
        public RegionScreen(string regionId, int? focusAt = null) { this.regionId = regionId; this.focusAt = focusAt; }

        /// <summary>GG-T2843: "region" is the road (<see cref="RegionTravelScreen"/>) now; this list is "region-list"
        /// (StartScreens "regionlist:&lt;id&gt;").</summary>
        public override string Id => "region-list";
        protected override string Title => Region?.Name ?? "Journey";
        protected override string Backdrop => Region?.Id ?? HubScreen.ThemeFor(C, S);

        private ThemeDef Region => Progression.Region(C, regionId);

        /// <summary>GG-T2740 (§34.3.3): the header names the Camp Kits held, under the region's name.</summary>
        protected override string Subtitle => $"Camp Kits {CampKits.Count(S)}/{CampKits.Cap}";
        protected override string SubtitleName => "region-camp-kits";

        /// <summary>GG-T2740 (§34.3): opening an open region the first time pays its free Camp Kit (<see cref="CampKits.EnterRegion"/>),
        /// before the header reads the count; the region's first win still pays it to a save that never opened the list.</summary>
        protected override void Build(VisualElement root)
        {
            var region = Region;
            int gained = region != null && Progression.IsRegionOpen(C, S, region) ? CampKits.EnterRegion(S, region.Id) : 0;
            if (gained > 0) { App.Persist(); App.Toast($"Camp Kit found on entering {region.Name}"); }
            base.Build(root);
        }

        /// <summary>GG-T2746: on the road the hub is shut, so Back from a list that sits on the hub asks to save and go to
        /// the Title instead of popping to it (as the hub's own Back does); camped, it pops to the hub as before.</summary>
        public override bool OnBack()
        {
            if (!TravelRules.OnTheRoad(S) || !(App.Router.Stack.Skip(1).FirstOrDefault() is HubScreen)) return true;
            Confirm.Show("Save & return to title?", "Title", HubScreen.ToTitle);
            return false;
        }

        /// <summary>GG-T2612: the region's road plates, moving as the list scrolls; null when the region has none.</summary>
        private ScrollingBackdrop road;
        private ScrollView listScroll;
        /// <summary>GG-T2612: the list window's opacity over road plates, enough of the land to read it moving, enough panel to read the rows.</summary>
        private const float ListPanelAlpha = 0.6f;

        /// <summary>GG-T2612: a region with road plates shows them behind its list, scroll-driven (far plates slower than
        /// near, still under Reduce Motion) under the lighter road wash, as Camp's road does; any other keeps its painted backdrop.</summary>
        protected override void PaintBackdrop(VisualElement bg)
        {
            road = ScrollingBackdrop.ShowScrolled(bg, Backdrop);
            if (road == null) { base.PaintBackdrop(bg); return; }
            bg.style.unityBackgroundImageTintColor = Palette.Backdrop.Road;
        }

        /// <summary>GG-T2612 (scenario <c>open: "scroll:&lt;share&gt;"</c>): scrolls the list to <paramref name="share"/> of
        /// its scroll range (0 top, 1 bottom). False until the list has laid out and has somewhere to scroll.</summary>
        public bool ScrollToShare(float share)
        {
            var sv = listScroll;
            if (sv == null) return false;
            float range = sv.contentContainer.layout.height - sv.contentViewport.layout.height;
            if (float.IsNaN(range) || range <= 0f) return false;
            sv.scrollOffset = new UnityEngine.Vector2(sv.scrollOffset.x, UnityEngine.Mathf.Clamp01(share) * range);
            return true;
        }

        private string renamedTo;

        /// <summary>GG-T2734 (scenario <c>open: "rename:&lt;text&gt;"</c>, shots only): shows <paramref name="text"/> as the name
        /// of the entry the list opened on (else its first entry), so a name long enough to overflow its row can be shot
        /// scrolling, flashing, or wrapped under Reduce Motion. Changes only the label on screen. False until the rows exist.</summary>
        public bool RenameEntry(string text)
        {
            var list = listScroll?.contentContainer;
            if (list == null || string.IsNullOrEmpty(text)) return false;
            var rows = list.Query(className: "menu-row").ToList()
                .Where(r => r.name != "region-picker" && r.name != "region-locked" && r.Q<MarqueeLabel>("label") != null).ToList();
            var row = rows.FirstOrDefault(r => r.ClassListContains("menu-row--selected")) ?? rows.FirstOrDefault();
            if (row == null) return false;
            row.Q<MarqueeLabel>("label").text = text;
            renamedTo = text;
            return true;
        }

        private System.Action makeCamp;

        /// <summary>GG-T2747 (scenario <c>open: "camp"</c>, shots only): taps the "Make camp" row, as the player would
        /// (<see cref="Checkpoints.MakeCamp"/>, then home to the camped hub). False until the row is there with a kit.</summary>
        public bool DevMakeCamp()
        {
            var tap = makeCamp;
            if (tap == null) return false;
            makeCamp = null;
            tap();
            return true;
        }

        /// <summary>The region the next entry is in: the region of <see cref="HubScreen.NextStage"/>, else the last open one.</summary>
        public static ThemeDef NextRegion(ContentDb c, SaveData s)
        {
            var next = HubScreen.NextStage(c, s);
            var t = next == null ? null : c.ThemeOf(next);
            if (t != null && t.Entries.Count > 0) return t;
            return c?.Campaign?.Themes.LastOrDefault(r => r != null && r.Entries.Count > 0 && Progression.IsRegionOpen(c, s, r));
        }

        /// <summary>GG-T2610: where a battle's results return to: its region's list scrolled to the entry after the stage
        /// (<paramref name="advance"/>, a win) or to the stage itself (a defeat or retreat). Null when no region lists it.</summary>
        public static System.Func<GameScreen> After(ContentDb c, string stageId, bool advance)
        {
            var region = stageId == null ? null : c?.ThemeOf(stageId);
            int at = region == null ? -1 : region.Entries.FindIndex(e => e != null && e.Kind == EntryKind.Stage && e.Id == stageId);
            if (at < 0) return null;
            string rid = region.Id;
            int focus = advance ? at + 1 : at;
            return () => new RegionScreen(rid, focus);
        }

        /// <summary>GG-T2610: the results' Next entry: the stage entry right after <paramref name="stageId"/> in its region
        /// (past any beats, which play on the way in), when it can be fought; null otherwise.</summary>
        public static string NextStageEntry(ContentDb c, SaveData s, string stageId)
        {
            var region = stageId == null ? null : c?.ThemeOf(stageId);
            int at = region == null ? -1 : region.Entries.FindIndex(e => e != null && e.Kind == EntryKind.Stage && e.Id == stageId);
            if (at < 0) return null;
            for (int j = at + 1; j < region.Entries.Count; j++)
            {
                var e = region.Entries[j];
                if (e == null || e.Kind != EntryKind.Stage) continue;
                return c.TryStage(e.Id) != null && Progression.IsStageEntryOpen(c, s, region, j) ? e.Id : null;
            }
            return null;
        }

        protected override void BuildBody(VisualElement body)
        {
            var region = Region;
            var list = Ui.ListPanel(body, null, out var scroll, "region-list");
            // GG-T2719: a touch list with no PC scrollbar, whose track took a gutter off every row once the list overflowed.
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            listScroll = scroll;
            road?.Follow(scroll);
            // GG-T2612 (GG-T2727): over road plates the list's window is see-through enough to show the land going by;
            // its rows keep their own text colours and the road wash keeps the plates dim behind them.
            if (road != null && body.Q("region-list") is VisualElement win) win.style.unityBackgroundImageTintColor = new UnityEngine.Color(1f, 1f, 1f, ListPanelAlpha);
            // GG-T2740: the header's kit count explains itself on tap (glossary:camp-kit).
            Tip(body.parent?.Q<Label>("region-camp-kits"), "camp-kit");
            if (region == null) { Ui.Empty("That region is gone.", list); return; }

            var all = Row("All regions", "", () => App.Router.Push(new StageSelectScreen()), list, true);
            all.name = "region-picker";
            all.KindIcon(RowKind.Place, region.Id);

            var blurb = ContentDb.Blurb(C.PlaceBlurbs, region.Id);
            if (!string.IsNullOrEmpty(blurb)) Ui.Note(blurb, list).name = "region-blurb";

            var stages = C.CampaignStages();
            bool open = Progression.IsRegionOpen(C, S, region);
            int frontier = open ? Progression.Frontier(C, S, region) : -1;
            int start = focusAt ?? frontier;
            VisualElement focus = null;
            int lockedStages = 0, lockedBeats = 0;
            // GG-T2745 (§34.4): the list as the player sees it, camps placed in play merged in (Checkpoints.Entries). The
            // content index i counts only the region's own entries, so Progression lookups stay on ThemeDef.Entries.
            int standing = open ? Checkpoints.StandingOn(C, S, region) : -2;
            int i = -1;
            foreach (var e in Checkpoints.Entries(C, S, region))
            {
                if (e != null && e.Kind == EntryKind.Camp)
                {
                    int anchor = Checkpoints.Anchor(region, e);
                    if (anchor >= -1 && anchor < frontier) CampRow(region, e, anchor, list);
                    continue;
                }
                i++;
                if (e == null) continue;
                bool reachable = e.Kind == EntryKind.Stage ? Progression.IsStageEntryOpen(C, S, region, i) : Progression.IsEntryOpen(C, S, region, i);
                if (!reachable && i > frontier)
                {
                    if (e.Kind == EntryKind.Stage) lockedStages++; else lockedBeats++;
                    continue;
                }
                var row = e.Kind == EntryKind.Stage ? StageRow(region, e, stages, list)
                    : e.Kind == EntryKind.Settlement ? SettlementRow(region, i, list)
                    : BeatRow(region, i, list);
                if (row != null && focus == null && i >= start) focus = row;
                if (i == standing) MakeCampRow(region, i, list);
            }
            if (lockedStages + lockedBeats > 0)
            {
                string what = lockedStages > 0 ? $"{lockedStages} more stage{(lockedStages == 1 ? "" : "s")} ahead" : "More ahead";
                var teaser = Row(what, "Locked", null, list, false);
                teaser.name = "region-locked";
                teaser.KindIcon(RowKind.Locked);
            }
            foreach (var r in list.Children())
                if (r.ClassListContains("menu-row")) r.style.flexGrow = 0f;
            Ui.SelectFirst(list);
            // Opens scrolled to the frontier entry (or, back from a beat, the entry after it): the next thing to play.
            if (focus != null)
            {
                Ui.Select(focus);
                var target = focus;
                void Scroll(GeometryChangedEvent _) { scroll.contentContainer.UnregisterCallback<GeometryChangedEvent>(Scroll); scroll.ScrollTo(target); }
                scroll.contentContainer.RegisterCallback<GeometryChangedEvent>(Scroll);
            }
            if (renamedTo != null) RenameEntry(renamedTo); // GG-T2734: a scenario's long name survives a rebuild (safe area, text size)
        }

        private VisualElement StageRow(ThemeDef region, EntryDef e, List<StageDef> stages, VisualElement list)
        {
            var st = C.TryStage(e.Id);
            if (st == null) return null;
            int index = stages.FindIndex(x => x.Id == st.Id);
            bool cleared = S.ClearedStages.Contains(st.Id);
            bool can = Progression.IsStageUnlocked(C, S, index);
            int level = st.LevelOverride ?? Progression.RecommendedLevel(index);
            // GG-T2626: a cleared stage reads as a replay (full XP, gold and drops again, GG-T2625); the tap is the same.
            string value = cleared ? $"Replay · Lv {level}" : $"Lv {level} · {st.Waves.Count} waves";
            var row = Row(e.Name ?? st.Name, value, () => App.Router.Push(new StageConfirmScreen(st.Id)), list, can);
            row.name = "entry-stage-" + st.Id;
            var icon = row.KindIcon(RowKind.Stage, region.Id);
            RowIcon.Badge(icon, cleared ? RowKind.Cleared : can ? RowKind.New : RowKind.Locked, cleared ? "cleared" : can ? "new" : "locked"); // GG-T2791
            Tip(icon, cleared ? "cleared" : can ? "new" : "locked"); // GG-T2767: a locked stage says so
            Tip(row.Q<Label>("value"), "recommended-level");
            if (!cleared && can) row.Q<Label>("value")?.AddToClassList("gold");
            RequestBadges(st.Id, row);
            if (can) DropsStrip(st, list);
            return row;
        }

        /// <summary>GG-T2622: while a request (GG-T2621) is open (met, not joined) its meeting entry and the entry its item
        /// drops from each carry the quest icon before the row's value; a tap names the hero and the item (mobile: tap-tip,
        /// no hover).</summary>
        private void RequestBadges(string stageId, VisualElement row)
        {
            var value = row.Q<Label>("value");
            if (value == null) return;
            foreach (var r in C.Requests)
            {
                if (r == null) continue;
                bool entry = string.Equals(r.Entry, stageId, System.StringComparison.OrdinalIgnoreCase);
                bool source = string.Equals(r.Source, stageId, System.StringComparison.OrdinalIgnoreCase);
                if (!entry && !source) continue;
                var st = Requests.State(S, r);
                if (st == RequestState.NotMet || st == RequestState.Joined) continue;
                string hero = C.TryClass(r.Hero)?.Name ?? r.Hero, item = C.TryItem(r.Item)?.Name ?? r.Item;
                RowIcon.Prefix(value, RowIcon.IconId(RowKind.Quest));
                var icon = value.parent[value.parent.IndexOf(value) - 1];
                icon.name = entry ? "request-entry" : "request-source";
                CodeTip(icon, new GlossaryEntry
                {
                    Id = "request",
                    Term = $"{hero}'s request",
                    Text = entry
                        ? (st == RequestState.Held
                            ? $"You carry {item}. {hero} waits here: win with {hero} standing and their trust full to hand it over, and they join."
                            : $"{hero} waits here for {item}. Find it further on the road, then bring it back.")
                        : $"{item} drops here. {hero} asked for it: carry it back to where you met them.",
                });
                return;
            }
        }

        private VisualElement BeatRow(ThemeDef region, int index, VisualElement list)
        {
            var e = region.Entries[index];
            string name = e.Name;
            RowKind kind;
            switch (e.Kind)
            {
                case EntryKind.Dialogue: kind = RowKind.Talk; name ??= C.Dialogues.TryGetValue(e.Id ?? "", out var d) ? d.Title : null; break;
                case EntryKind.Crawl: kind = RowKind.Lore; name ??= CrawlTitle(e.Id); break;
                default: kind = RowKind.Document; break;
            }
            bool seen = Progression.IsSeen(S, e);
            var row = Row(name ?? region.Name, seen ? "Seen" : "", BeatPlay(C, region, index, seen, screen => App.Router.Replace(screen)), list, true);
            row.name = "entry-beat-" + e.Id;
            RowIcon.Badge(row.KindIcon(kind), seen ? RowKind.Cleared : RowKind.New, seen ? "beat-seen" : "beat-new"); // GG-T2767
            return row;
        }

        /// <summary>GG-T2745 (§34.4): a Camping entry the party has passed: tapping it rests there for free
        /// (<see cref="Checkpoints.Rest"/>: every hero to max HP, the camp becomes the region's checkpoint, entries past the
        /// next one lock again), then the list comes back scrolled to the entry after it.</summary>
        private VisualElement CampRow(ThemeDef region, EntryDef e, int anchor, VisualElement list)
        {
            string rid = region.Id;
            bool checkpoint = S.RegionCheckpoint.TryGetValue(rid, out var key) && key == Progression.EntryKey(e);
            var row = Row("Camp", checkpoint ? "Checkpoint · Rest" : "Rest", () => Rested(Checkpoints.Rest(C, S, rid, e), rid, anchor + 1), list, true);
            row.name = "entry-camp-" + (string.IsNullOrEmpty(e.Id) ? "start" : e.Id);
            Tip(row.KindIcon(RowKind.Home), "camp-kit");
            Tip(row.Q<Label>("value"), "camp-kit");
            return row;
        }

        /// <summary>GG-T2745 (§34.4): the "Make camp" offer right after the entry the party stands on
        /// (<see cref="Checkpoints.StandingOn"/>), when no camp is there yet and it isn't a settlement (a natural camp):
        /// <see cref="Checkpoints.MakeCamp"/> spends a Camp Kit, rests the party and makes the camp the checkpoint. With no
        /// kit the row stays, dimmed, saying why.</summary>
        private void MakeCampRow(ThemeDef region, int standing, VisualElement list)
        {
            if (standing < 0 || standing >= region.Entries.Count) return;
            var at = region.Entries[standing];
            if (at == null || at.Kind == EntryKind.Settlement || Checkpoints.HasCamp(S, region.Id, Progression.EntryKey(at))) return;
            string rid = region.Id;
            bool kit = CampKits.Count(S) > 0;
            System.Action tap = () => Rested(Checkpoints.MakeCamp(C, S, rid, standing), rid, standing + 1);
            var row = Row("Make camp", kit ? "1 Camp Kit" : "No Camp Kit", tap, list, kit);
            makeCamp = kit ? tap : null;
            row.name = "region-make-camp";
            Tip(row.KindIcon(RowKind.Home), "camp-kit");
            Tip(row.Q<Label>("value"), "camp-kit");
        }

        /// <summary>GG-T2745 (§34.4, §34.5): a Settlement entry, named from settlements.json (placeholder until its Prose
        /// name lands). The first tap arrives (<see cref="Checkpoints.Arrive"/>: seen, rested, the checkpoint); later taps
        /// rest there again for free (<see cref="Checkpoints.Rest"/>).</summary>
        private VisualElement SettlementRow(ThemeDef region, int index, VisualElement list)
        {
            var e = region.Entries[index];
            string rid = region.Id;
            bool seen = Progression.IsSeen(S, e);
            var row = Row(e.Name ?? SettlementName(e.Id), seen ? "Rest" : "Arrive", () =>
                Rested(seen ? Checkpoints.Rest(C, S, rid, e) : Checkpoints.Arrive(C, S, rid, index), rid, index + 1), list, true);
            row.name = "entry-settlement-" + e.Id;
            var icon = row.KindIcon(RowKind.Station);
            RowIcon.Badge(icon, seen ? RowKind.Cleared : RowKind.New, seen ? "beat-seen" : "beat-new"); // GG-T2791
            CodeTip(icon, SettlementTip);
            CodeTip(row.Q<Label>("value"), SettlementTip);
            return row;
        }

        /// <summary>A settlement's shown name: its settlements.json Name once Prose has joined it, else its id read as words.</summary>
        private string SettlementName(string id)
        {
            if (id != null && C.Settlements.TryGetValue(id, out var sd) && !string.IsNullOrEmpty(sd.Name) && !sd.Name.StartsWith(SettlementDef.KeyPrefix))
                return sd.Name;
            if (string.IsNullOrEmpty(id)) return "Settlement";
            var words = id.Replace('-', ' ').Replace('_', ' ');
            return char.ToUpperInvariant(words[0]) + words.Substring(1);
        }

        private static readonly GlossaryEntry SettlementTip = new GlossaryEntry
        {
            Id = "settlement", Term = "Settlement",
            Text = "A town on the road. Reaching it rests the party to full and makes it this region's checkpoint; resting here again is free.",
        };

        /// <summary>After a camp or settlement rest: a refusal toasts why; a rest saves, says so and opens the caravan hub
        /// for that visit (GG-T2618, §34.3.1: the caravan is reached from the list at a camp or settlement). The hub's
        /// Break camp brings the list back. <paramref name="rid"/> and <paramref name="focus"/> are kept for callers.</summary>
        private void Rested(Result r, string rid, int focus) => Rested(r, () => new RegionScreen(rid, focus));

        /// <summary>GG-T2843: <see cref="Rested(Result, string, int)"/> for any page (the road's settlement bar too):
        /// <paramref name="back"/> is what replaces it when there is no hub to go home to.</summary>
        internal static void Rested(Result r, System.Func<GameScreen> back)
        {
            if (!r.Ok) { App.Toast(r.Message ?? "Can't rest here"); App.Audio.Sfx("ui.error"); return; }
            App.Persist();
            App.Toast(r.Message ?? "The party is fully rested");
            if (!App.Router.Home()) App.Router.Replace(back());
        }

        /// <summary>A tap-tip from a term defined in code (no glossary entry yet).</summary>
        private static void CodeTip(VisualElement el, GlossaryEntry entry)
        {
            if (el == null) return;
            el.pickingMode = PickingMode.Position;
            el.RegisterCallback<ClickEvent>(ev => { ev.StopPropagation(); InspectCard.ShowTerm(el, entry); });
        }

        /// <summary>GG-T2718: an open beat row plays (or replays) its beat in this page's place: a Dialogue entry its
        /// conversation (its own crawl first, <see cref="StoryBeats.Play"/>), a Crawl entry its chapter or region-entry crawl.
        /// When it ends, <see cref="Progression.MarkSeen"/> records it (opening the entry below) and the region's list
        /// comes back scrolled to the entry after it (GG-T2609). A Cutscene (no content yet) or a beat whose content is gone stays inert.</summary>
        /// <remarks>GG-T2732: static so the results' Next entry can play a beat entry directly; <paramref name="show"/>
        /// puts the beat's first screen up (the list replaces itself; the results land it over Camp).</remarks>
        public static System.Action BeatPlay(ContentDb c, ThemeDef region, int index, bool seen, System.Action<GameScreen> show,
            System.Func<GameScreen> back = null)
        {
            var e = region.Entries[index];
            string rid = region.Id;
            string mark = null; // a crawl's own seen-mark, recorded with the entry once it ends
            GameScreen Done()
            {
                var app = GameApp.I;
                if (mark != null) app.Save.SeenCrawls.Add(mark);
                Progression.MarkSeen(app.Content, app.Save, rid, index);
                app.Persist();
                return back?.Invoke() ?? new RegionScreen(rid, index + 1); // GG-T2821: the road's story dots pass the road back
            }
            switch (e.Kind)
            {
                case EntryKind.Dialogue:
                    if (e.Id == null || !c.Dialogues.TryGetValue(e.Id, out var beat)) return null;
                    return () => show(StoryBeats.Play(beat, Done, rid));
                case EntryKind.Crawl:
                    var crawl = Crawl(c, e.Id, out mark);
                    if (crawl == null) return null;
                    return () => show(new StoryCrawlScreen(crawl, Done, !seen));
                default: return null;
            }
        }

        /// <summary>GG-T2732: the results' Next entry when the entry right after <paramref name="stageId"/> in its region is
        /// an open beat (talk or crawl): plays it, landed over Camp (<see cref="StoryBeats.Land"/>, any chapter crawl due
        /// first), and its end returns to the region list scrolled past it. Null when that entry is a stage, locked or inert.</summary>
        public static System.Action NextBeat(ContentDb c, SaveData s, string stageId)
        {
            var region = stageId == null ? null : c?.ThemeOf(stageId);
            int at = region == null ? -1 : region.Entries.FindIndex(e => e != null && e.Kind == EntryKind.Stage && e.Id == stageId);
            int j = at + 1;
            if (at < 0 || j >= region.Entries.Count) return null;
            var next = region.Entries[j];
            if (next == null || next.Kind == EntryKind.Stage || !Progression.IsEntryOpen(c, s, region, j)) return null;
            return BeatPlay(c, region, j, Progression.IsSeen(s, next), first => StoryBeats.Land(StoryBeats.WithChapter(first), true));
        }

        /// <summary>A Crawl entry's crawl: a chapter's (<c>ch01</c>), or <c>region/&lt;themeId&gt;</c> for that region's
        /// entry crawl; <paramref name="mark"/> is what <see cref="SaveData.SeenCrawls"/> records once it plays. Null when
        /// it resolves to nothing.</summary>
        private static CrawlDef Crawl(ContentDb c, string id, out string mark)
        {
            mark = null;
            if (string.IsNullOrEmpty(id)) return null;
            const string prefix = "region/";
            if (id.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
            {
                var t = Progression.Region(c, id.Substring(prefix.Length));
                if (t == null || string.IsNullOrEmpty(t.Crawl)) return null;
                mark = t.SeenMark;
                return new CrawlDef { Title = t.Name, Crawl = t.Crawl, Backdrop = t.Id };
            }
            var ch = c.Campaign?.Chapters.Find(x => x != null && string.Equals(x.Id, id, System.StringComparison.OrdinalIgnoreCase));
            if (ch == null) return null;
            mark = ch.SeenMark;
            return ch;
        }

        private string CrawlTitle(string id) => Crawl(C, id, out _)?.Title;

        /// <summary>A screen-wide entry button: a <see cref="Ui.MenuRow"/> without the PC cursor or its gutter (GG-T2711).</summary>
        private static VisualElement Row(string label, string value, System.Action onClick, VisualElement list, bool enabled)
        {
            var row = Ui.MenuRow(label, value, onClick, list, null, enabled);
            // GG-T2611: the entry name is one line at its own size; a long one scrolls (MarqueeLabel), never wraps.
            MarqueeLabel.Replace(row.Q<Label>("label"));
            row.style.minHeight = Kit.Row;
            return row;
        }

        /// <summary>The tap-tip hook (GG-T2708): an informational icon or badge explains itself on tap when the glossary
        /// has <c>glossary:&lt;term&gt;</c> (recommended-level, cleared, new, drops: GG-T2720); a term with no entry stays inert
        /// and the tap falls through to its row.</summary>
        private void Tip(VisualElement el, string term)
        {
            if (el == null) return;
            var entry = C.TryTerm(term);
            if (entry == null) return;
            el.pickingMode = PickingMode.Position;
            el.RegisterCallback<ClickEvent>(ev => { ev.StopPropagation(); InspectCard.ShowTerm(el, entry); });
        }

        /// <summary>GG-T2626/GG-T2772: the crafting materials and quest items a stage's wave enemies can drop (their classes'
        /// drop tables, chance above 0), each once, most likely first (its best chance across the tables; ties keep wave and
        /// table order). Gear, consumables and currency rolls are left out: the strip is for what is worth farming.
        /// The per-item test for "Where to farm" is <see cref="RequestCatalog.Drops"/>.</summary>
        public static List<string> StageDrops(ContentDb c, StageDef st)
        {
            var ids = new List<string>();
            var best = new Dictionary<string, float>();
            if (c == null || st?.Waves == null) return ids;
            foreach (var w in st.Waves)
                if (w?.Enemies != null)
                    foreach (var en in w.Enemies)
                    {
                        var table = en == null ? null : c.TryClass(en.Class)?.DropTable;
                        if (table == null || !c.DropTables.TryGetValue(table, out var dt) || dt?.Entries == null) continue;
                        foreach (var de in dt.Entries)
                        {
                            if (de == null || de.Chance <= 0f) continue;
                            var it = c.TryItem(de.Item);
                            if (it == null || (it.Type != ItemType.CraftingMaterial && it.Type != ItemType.QuestItem)) continue;
                            if (!best.TryGetValue(de.Item, out var prev)) ids.Add(de.Item);
                            if (de.Chance > prev) best[de.Item] = de.Chance;
                        }
                    }
            return ids.OrderByDescending(id => best[id]).ToList();
        }

        /// <summary>Most drop icons a row's strip shows before "+n" (mobile: one compact line).</summary>
        private const int DropIcons = 3;

        /// <summary>GG-T2626: under an open stage row, one compact line of what it drops: "Drops" (tap: the glossary term),
        /// then up to <see cref="DropIcons"/> material icons (GG-T2772), each tap-tipping its item card, and "+n" only for further materials (tap: their
        /// names). Tap-tips only, no hover (mobile).</summary>
        private void DropsStrip(StageDef st, VisualElement list)
        {
            var ids = StageDrops(C, st);
            if (ids.Count == 0) return;
            var strip = Ui.El("row", list);
            strip.name = "drops-" + st.Id;
            strip.style.paddingLeft = Kit.Indent;
            strip.style.marginBottom = Space.S8;
            var cap = Ui.Caption("Drops", strip, "dim");
            cap.style.marginRight = Space.S8;
            Tip(cap, "drops");
            int shown = System.Math.Min(ids.Count, DropIcons);
            for (int k = 0; k < shown; k++)
            {
                var it = C.TryItem(ids[k]);
                var ic = Ui.El(null, strip);
                ic.name = "drop-" + it.Id;
                ic.style.width = Size.Icon; ic.style.height = Size.Icon;
                ic.style.marginRight = Space.S8;
                ic.style.backgroundImage = Art.ItemIcon(it.Id) ?? Art.UiIcon(RowIcon.IconId(RowKind.Item));
                ic.pickingMode = PickingMode.Position;
                ic.RegisterCallback<ClickEvent>(ev => { ev.StopPropagation(); InspectCard.Tap(ic, b => InspectCard.Item(b, it)); });
            }
            if (shown < ids.Count)
            {
                var rest = ids.Skip(shown).Select(id => C.TryItem(id).Name).ToList();
                var more = Ui.Caption($"+{rest.Count}", strip, "dim");
                more.name = "drops-more";
                CodeTip(more, new GlossaryEntry { Id = "drops", Term = "Also drops", Text = string.Join(", ", rest) + "." });
            }
        }
    }
}
