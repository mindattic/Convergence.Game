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
    /// (talk, crawl, cutscene) shows its kind's icon; every entry past the region's <see cref="Progression.Frontier"/>
    /// collapses into one locked teaser row. The list opens scrolled to the frontier entry. "All regions" opens Stage
    /// select's region step. Phone-first (§34): no cursor gutter, sizes from Tokens.
    /// </summary>
    public sealed class RegionScreen : HubPage
    {
        private readonly string regionId;
        public RegionScreen(string regionId) { this.regionId = regionId; }

        public override string Id => "region";
        protected override string Title => Region?.Name ?? "Journey";
        protected override string Backdrop => Region?.Id ?? HubScreen.ThemeFor(C, S);

        private ThemeDef Region => Progression.Region(C, regionId);

        /// <summary>The region the next entry is in: the region of <see cref="HubScreen.NextStage"/>, else the last open one.</summary>
        public static ThemeDef NextRegion(ContentDb c, SaveData s)
        {
            var next = HubScreen.NextStage(c, s);
            var t = next == null ? null : c.ThemeOf(next);
            if (t != null && t.Entries.Count > 0) return t;
            return c?.Campaign?.Themes.LastOrDefault(r => r != null && r.Entries.Count > 0 && Progression.IsRegionOpen(c, s, r));
        }

        protected override void BuildBody(VisualElement body)
        {
            var region = Region;
            var list = Ui.ListPanel(body, null, out var scroll, "region-list");
            // GG-T2719: a touch list with no PC scrollbar, whose track took a gutter off every row once the list overflowed.
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            if (region == null) { Ui.Empty("That region is gone.", list); return; }

            var all = Row("All regions", "", () => App.Router.Push(new StageSelectScreen()), list, true);
            all.name = "region-picker";
            all.KindIcon(RowKind.Place, region.Id);

            var blurb = ContentDb.Blurb(C.PlaceBlurbs, region.Id);
            if (!string.IsNullOrEmpty(blurb)) Ui.Note(blurb, list).name = "region-blurb";

            var stages = C.CampaignStages();
            bool open = Progression.IsRegionOpen(C, S, region);
            int frontier = open ? Progression.Frontier(C, S, region) : -1;
            VisualElement focus = null;
            int lockedStages = 0, lockedBeats = 0;
            for (int i = 0; i < region.Entries.Count; i++)
            {
                var e = region.Entries[i];
                if (e == null) continue;
                bool reachable = e.Kind == EntryKind.Stage ? Progression.IsStageEntryOpen(C, S, region, i) : Progression.IsEntryOpen(C, S, region, i);
                if (!reachable && i > frontier)
                {
                    if (e.Kind == EntryKind.Stage) lockedStages++; else lockedBeats++;
                    continue;
                }
                var row = e.Kind == EntryKind.Stage ? StageRow(region, e, stages, list) : BeatRow(region, e, list);
                if (row != null && focus == null && i >= frontier) focus = row;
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
            // Opens scrolled to the frontier entry: the next thing to play.
            if (focus != null)
            {
                Ui.Select(focus);
                var target = focus;
                void Scroll(GeometryChangedEvent _) { scroll.contentContainer.UnregisterCallback<GeometryChangedEvent>(Scroll); scroll.ScrollTo(target); }
                scroll.contentContainer.RegisterCallback<GeometryChangedEvent>(Scroll);
            }
        }

        private VisualElement StageRow(ThemeDef region, EntryDef e, List<StageDef> stages, VisualElement list)
        {
            var st = C.TryStage(e.Id);
            if (st == null) return null;
            int index = stages.FindIndex(x => x.Id == st.Id);
            bool cleared = S.ClearedStages.Contains(st.Id);
            bool can = Progression.IsStageUnlocked(C, S, index);
            int level = st.LevelOverride ?? Progression.RecommendedLevel(index);
            string value = $"Lv {level} · {st.Waves.Count} waves";
            var row = Row(e.Name ?? st.Name, value, () => App.Router.Push(new StageConfirmScreen(st.Id)), list, can);
            row.name = "entry-stage-" + st.Id;
            var icon = row.KindIcon(RowKind.Stage, region.Id);
            RowIcon.Badge(icon, cleared ? RowKind.Cleared : can ? RowKind.New : RowKind.Locked);
            Tip(icon, cleared ? "cleared" : "new");
            Tip(row.Q<Label>("value"), "recommended-level");
            if (!cleared && can) row.Q<Label>("value")?.AddToClassList("gold");
            var drops = DropsHint(st);
            if (can && drops.Length > 0) Tip(Ui.Note($"Drops: {drops}", list), "drops");
            return row;
        }

        private VisualElement BeatRow(ThemeDef region, EntryDef e, VisualElement list)
        {
            string name = e.Name;
            RowKind kind;
            switch (e.Kind)
            {
                case EntryKind.Dialogue: kind = RowKind.Talk; name ??= C.Dialogues.TryGetValue(e.Id ?? "", out var d) ? d.Title : null; break;
                case EntryKind.Crawl: kind = RowKind.Lore; break;
                default: kind = RowKind.Document; break;
            }
            bool seen = Progression.IsSeen(S, e);
            var row = Row(name ?? region.Name, seen ? "Seen" : "", null, list, true);
            row.name = "entry-beat-" + e.Id;
            RowIcon.Badge(row.KindIcon(kind), seen ? RowKind.Cleared : RowKind.New);
            return row;
        }

        /// <summary>A screen-wide entry button: a <see cref="Ui.MenuRow"/> without the PC cursor or its gutter (GG-T2711).</summary>
        private static VisualElement Row(string label, string value, System.Action onClick, VisualElement list, bool enabled)
        {
            var row = Ui.MenuRow(label, value, onClick, list, null, enabled);
            row.Q(className: "menu-cursor")?.RemoveFromHierarchy();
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

        private string DropsHint(StageDef st)
        {
            var names = st.Waves.SelectMany(w => w.Enemies).Select(en => C.TryClass(en.Class)?.DropTable).Where(t => t != null && C.DropTables.ContainsKey(t))
                .SelectMany(t => C.DropTables[t].Entries).Select(en => C.TryItem(en.Item)?.Name).Where(n => n != null).Distinct().Take(3);
            return string.Join(", ", names);
        }
    }
}
