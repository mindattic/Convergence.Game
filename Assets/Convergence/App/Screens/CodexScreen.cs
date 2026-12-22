using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T925: the Codex, the in-game Lore / Encyclopedia (GG-T922) a player reads to catch up. One tab per
    /// <see cref="CodexKinds"/> kind, each led by its kind icon and carrying its entry count; an entry is listed once it is
    /// unlocked (<see cref="Codex"/>), and one codex.json names but the save hasn't reached shows as a "???" silhouette.
    /// An unlocked, unread entry wears the New badge until it is opened. Opening one shows the reading view: its title,
    /// its body (glossary terms tappable, <see cref="GlossaryText"/>) and its related entries as links. The Foes tab is
    /// the Bestiary's own grid and detail (<see cref="BestiaryScreen.BuildGrid"/>), not a copy of it.
    /// </summary>
    public sealed class CodexScreen : HubPage
    {
        private readonly struct Tab
        {
            public readonly string Kind;
            public readonly RowKind Icon;
            /// <summary>GG-T3468: the tab's plural label, from Prose (ui:codex/tab/&lt;kind&gt;).</summary>
            public string Label => UiText.Get("codex/tab/" + KindKey(Kind));
            /// <summary>Open-ended kinds (items, abilities, keywords) list only what has been found: codex.json doesn't
            /// name every one, so they have no total and no silhouettes.</summary>
            public readonly bool OpenEnded;
            public Tab(string kind, RowKind icon, bool openEnded = false) { Kind = kind; Icon = icon; OpenEnded = openEnded; }
        }

        private static readonly Tab[] Tabs =
        {
            new Tab(CodexKinds.Place, RowKind.Place),
            new Tab(CodexKinds.Faction, RowKind.Faction),
            new Tab(CodexKinds.Character, RowKind.Hero),
            new Tab(CodexKinds.Foe, RowKind.Bestiary),
            new Tab(CodexKinds.Item, RowKind.Item, true),
            new Tab(CodexKinds.Ability, RowKind.Ability, true),
            new Tab(CodexKinds.Keyword, RowKind.Codex, true),
            new Tab(CodexKinds.Story, RowKind.Lore),
        };

        private int tab;
        private string selected;
        private bool synced;
        private readonly BestiaryScreen bestiary = new BestiaryScreen();
        private VisualElement[] tabIcons;
        private readonly Dictionary<string, VisualElement> rowIcons = new Dictionary<string, VisualElement>();

        /// <param name="kind">The <see cref="CodexKinds"/> tab to open on; null for the first.</param>
        public CodexScreen(string kind = null) { tab = Math.Max(0, Array.FindIndex(Tabs, t => t.Kind == kind)); }

        public override string Id => "codex";
        /// <summary>GG-T1206: the bestiary's heroes and enemies load into its own Screen art scope, released when it closes.</summary>
        public override bool HoldsScreenArt => true;
        protected override string Title => UiText.Get("camp/tile/codex"); // GG-T2088: the Camp tile's own word, from Prose

        protected override void BuildBody(VisualElement body)
        {
            // Catch up on anything the save already shows before the first look (Codex.Sync is idempotent).
            if (!synced)
            {
                synced = true;
                if (Codex.Sync(C, S) > 0) App.Persist();
            }
            TabBar(body);
            var t = Tabs[tab];
            if (t.Kind == CodexKinds.Foe)
            {
                bestiary.BuildGrid(body, id => { if (Codex.MarkRead(S, CodexKinds.Foe, id)) { App.Persist(); UpdateTabBadge(tab); } },
                    id => Codex.IsNew(S, CodexKinds.Foe, id));
                return;
            }

            var entries = Entries(t);
            int open = entries.Count(e => e.Unlocked);
            var list = Ui.ListPanel(body, CountLabel(t, open, entries.Count), "codex-list");
            var detail = Ui.DetailPanel(body, "codex-detail");
            rowIcons.Clear();
            foreach (var e in entries)
            {
                string id = e.Id;
                if (!e.Unlocked)
                {
                    // GG-T2715: a hero not met yet tells where to look.
                    var rumour = t.Kind == CodexKinds.Character ? HeroRumours.Of(C, S, id) : null;
                    var locked = Ui.MenuRow(UiText.Get("common/unknown"), "", rumour == null ? (Action)null : () => { selected = null; detail.Clear(); HeroRumourCard.Draw(detail, rumour); }, list, null, rumour != null);
                    locked.name = "codex-locked-" + id;
                    LockedKindIcon(locked, t.Kind, id);
                    continue;
                }
                var row = Ui.MenuRow(e.Title, "", () => Read(id, detail), list);
                row.name = "codex-" + id;
                var icon = EntryKindIcon(row, t.Kind, id);
                if (Codex.IsNew(S, t.Kind, id)) RowIcon.Badge(icon, RowKind.New, "codex-new"); // GG-T2767
                rowIcons[id] = icon;
            }
            // GG-T2088: a tab with nothing at all shows the kit's empty state (its kind's emblem); one with only locked
            // "???" rows keeps the line among them.
            string none = UiText.Get(t.OpenEnded ? "codex/none-found" : "codex/none-yet");
            if (entries.Count == 0) Ui.EmptyState(list, t.Icon, none, "codex-empty");
            else if (open == 0) Ui.Empty(none, list);
            if (selected != null && Codex.IsUnlocked(S, t.Kind, selected)) Read(selected, detail);
            else Ui.Empty(UiText.Get("codex/pick"), detail);
        }

        // ── Tabs ────────────────────────────────────────────────────────────────────

        /// <summary>The kit's tab bar (<see cref="Ui.Tabs"/>'s classes), each tab led by its kind icon and showing its
        /// count; a tab with unread entries wears the New badge on its icon.</summary>
        private void TabBar(VisualElement body)
        {
            var bar = Ui.El("tabs", body);
            bar.name = "codex-tabs";
            bar.style.flexWrap = Wrap.Wrap;
            tabIcons = new VisualElement[Tabs.Length];
            for (int i = 0; i < Tabs.Length; i++)
            {
                int idx = i;
                var t = Tabs[i];
                var el = Ui.El("tab" + (i == tab ? " tab--active" : ""), bar);
                el.name = "tab-" + t.Kind;
                el.style.flexDirection = FlexDirection.Row;
                el.style.alignItems = Align.Center;
                el.pickingMode = PickingMode.Position;
                var icon = el.KindIcon(t.Icon);
                icon.style.width = icon.style.height = Size.IconS;
                icon.AddToClassList("tab-icon");
                tabIcons[i] = icon;
                var label = Ui.Text($"{t.Label} {TabCount(t)}", null, el);
                label.pickingMode = PickingMode.Ignore;
                UpdateTabBadge(i);
                Ui.Tappable(el, () =>
                {
                    if (tab == idx) return;
                    tab = idx;
                    selected = null;
                    Refresh();
                });
            }
        }

        private void UpdateTabBadge(int i)
        {
            if (tabIcons == null || i < 0 || i >= tabIcons.Length || tabIcons[i] == null) return;
            if (Codex.NewCount(S, Tabs[i].Kind) > 0) RowIcon.Badge(tabIcons[i], RowKind.New, "codex-new", acts: true); // GG-T2767
            else RowIcon.ClearBadge(tabIcons[i]);
        }

        /// <summary>"3/15" for a listed kind (unlocked of every entry), "12" for an open-ended one; the Foes tab counts
        /// what the Bestiary has seen of every foe, as its own grid does.</summary>
        private string TabCount(Tab t)
        {
            if (t.Kind == CodexKinds.Foe)
            {
                var foes = C.Classes.Values.Where(c => c.Team == Team.Enemy).ToList();
                return $"{foes.Count(f => S.Bestiary.TryGetValue(f.Id, out var b) && b.Seen)}/{foes.Count}";
            }
            var entries = Entries(t);
            int open = entries.Count(e => e.Unlocked);
            return t.OpenEnded ? Ui.Count(open) : $"{open}/{entries.Count}";
        }

        private static string CountLabel(Tab t, int open, int total) =>
            t.OpenEnded ? UiText.Get("codex/count-found", ("tab", t.Label), ("n", Ui.Count(open)))
                : UiText.Get("codex/count", ("tab", t.Label), ("open", open), ("total", total));

        // ── Entries ─────────────────────────────────────────────────────────────────

        private readonly struct Entry
        {
            public readonly string Id, Title;
            public readonly bool Unlocked;
            public Entry(string id, string title, bool unlocked) { Id = id; Title = title; Unlocked = unlocked; }
        }

        /// <summary>One tab's entries: codex.json's, in its order, then any other unlocked one by title. Only entries whose
        /// record exists; a locked one has no title (it is never shown).</summary>
        private List<Entry> Entries(Tab t)
        {
            var list = new List<Entry>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var key in C.Codex.Keys)
            {
                if (!CodexKinds.TrySplit(key.Trim().ToLowerInvariant(), out var kind, out var id) || kind != t.Kind) continue;
                if (!seen.Add(id) || !C.CodexRecordExists(kind, id)) continue;
                bool open = Codex.IsUnlocked(S, kind, id);
                list.Add(new Entry(id, open ? C.CodexEntry(kind, id).Title : null, open));
            }
            var extra = new List<Entry>();
            foreach (var id in Codex.Unlocked(S, t.Kind))
                if (seen.Add(id) && C.CodexRecordExists(t.Kind, id)) extra.Add(new Entry(id, C.CodexEntry(t.Kind, id).Title, true));
            list.AddRange(extra.OrderBy(e => e.Title, StringComparer.OrdinalIgnoreCase));
            return list;
        }

        /// <summary>The kind icon an entry's row leads with: its own art (board tile, portrait, item or ability icon) where
        /// there is one, else its kind's emblem.</summary>
        private VisualElement EntryKindIcon(VisualElement row, string kind, string id)
        {
            switch (kind)
            {
                case CodexKinds.Place: return row.KindIcon(RowKind.Place, id);
                case CodexKinds.Faction: return row.KindIcon(RowKind.Faction);
                case CodexKinds.Character: return row.KindIcon(C.TryClass(id)?.Team == Team.Hero ? RowKind.Hero : RowKind.Npc, id);
                case CodexKinds.Foe: return row.KindIcon(RowKind.Hero, id);
                case CodexKinds.Item: return row.KindIcon(RowKind.Item, id);
                case CodexKinds.Ability: return row.KindIcon(RowKind.Ability, id);
                case CodexKinds.Keyword: return row.KindIcon(RowKind.Codex);
                default: return row.KindIcon(RowKind.Lore);
            }
        }

        /// <summary>A locked entry's icon: its art blacked out (the Bestiary's unseen silhouette), or the padlock where it
        /// has only its kind's set icon.</summary>
        private void LockedKindIcon(VisualElement row, string kind, string id)
        {
            var icon = EntryKindIcon(row, kind, id);
            if (RowIcon.IsSetIcon(icon)) { row.KindIcon(RowKind.Locked); return; }
            HeroRumourCard.Silhouette(icon);
        }

        // ── Reading view ────────────────────────────────────────────────────────────

        /// <summary>Shows one entry in the reading view and marks it read (its New badges go).</summary>
        private void Read(string id, VisualElement w)
        {
            var t = Tabs[tab];
            selected = id;
            if (rowIcons.TryGetValue(id, out var entryIcon) && entryIcon.parent != null) Ui.Select(entryIcon.parent);
            if (Codex.MarkRead(S, t.Kind, id))
            {
                App.Persist();
                RowIcon.ClearBadge(entryIcon);
                UpdateTabBadge(tab);
            }
            var e = C.CodexEntry(t.Kind, id);
            w.Clear();
            var top = Ui.El("row", w);
            Ui.Heading(e.Title, top, "grow").name = "codex-title";
            Ui.Caption(KindName(t.Kind), top, "dim");
            GlossaryText.Create(e.Body, "kit-text", w).name = "codex-body";
            if (e.Related.Count == 0) return;
            Ui.Section(UiText.Get("codex/see-also"), w);
            foreach (var key in e.Related)
            {
                if (!CodexKinds.TrySplit(key, out var rk, out var rid)) continue;
                if (!Codex.IsUnlocked(S, rk, rid))
                {
                    var locked = Ui.MenuRow(UiText.Get("common/unknown"), KindName(rk), null, w, null, false);
                    locked.name = "codex-link-" + rk + "-" + rid;
                    LockedKindIcon(locked, rk, rid);
                    continue;
                }
                string kind = rk, target = rid;
                var link = Ui.MenuRow(C.CodexEntry(rk, rid).Title, KindName(rk), () => Jump(kind, target), w);
                link.name = "codex-link-" + rk + "-" + rid;
                var icon = EntryKindIcon(link, rk, rid);
                if (Codex.IsNew(S, rk, rid)) RowIcon.Badge(icon, RowKind.New, "codex-new"); // GG-T2767
            }
        }

        /// <summary>Follows a link: opens that entry's tab with it selected (a foe opens in the Bestiary's detail).</summary>
        private void Jump(string kind, string id)
        {
            int i = Array.FindIndex(Tabs, x => x.Kind == kind);
            if (i < 0) return;
            tab = i;
            if (kind == CodexKinds.Foe)
            {
                bestiary.Selected = id;
                selected = null;
                Codex.MarkRead(S, kind, id);
                App.Persist();
            }
            else selected = id;
            Refresh();
        }

        /// <summary>GG-T3468: a kind's singular caption word, from Prose (ui:codex/kind/&lt;kind&gt;).</summary>
        private static string KindName(string kind) => UiText.Get("codex/kind/" + KindKey(kind));

        /// <summary>GG-T3468: the Prose key segment for a Codex kind (an unknown kind reads as Story, as before).</summary>
        private static string KindKey(string kind)
        {
            switch (kind)
            {
                case CodexKinds.Place: return "place";
                case CodexKinds.Faction: return "faction";
                case CodexKinds.Character: return "character";
                case CodexKinds.Foe: return "foe";
                case CodexKinds.Item: return "item";
                case CodexKinds.Ability: return "ability";
                case CodexKinds.Keyword: return "keyword";
                default: return "story";
            }
        }
    }

    /// <summary>
    /// GG-T926: a "New Codex entry" toast whenever the story kinds (places, factions, characters, foes, story) gain an
    /// entry, in the hub or after a battle (never over the board, GG-T2415). Unlocks are gathered for a frame (a battle's
    /// until it is over) and shown as one toast ("New Codex entry: The Tithe Moors", or "3 new Codex entries"), so
    /// a battle's end or a joining hero doesn't stack a pile of them. Items, abilities and keywords stay quiet (they unlock
    /// with every pickup and glossary tap); a back-fill read straight away, a seeded save's own entries, a bot save and a save
    /// that is no longer the one being played show nothing.
    /// </summary>
    public static class CodexNotice
    {
        private static readonly List<(SaveData Save, string Kind, string Id)> pending = new List<(SaveData, string, string)>();
        private static bool scheduled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Hook()
        {
            pending.Clear();
            scheduled = false;
            Codex.EntryUnlocked -= OnUnlocked; // no double subscription when domain reload is off
            Codex.EntryUnlocked += OnUnlocked;
        }

        /// <summary>The kinds whose unlock is worth a toast.</summary>
        public static bool Announces(string kind) =>
            kind == CodexKinds.Place || kind == CodexKinds.Faction || kind == CodexKinds.Character || kind == CodexKinds.Foe || kind == CodexKinds.Story;

        private static void OnUnlocked(SaveData s, string kind, string id)
        {
            var app = GameApp.I;
            if (app == null || s == null || s.TestMode || !Announces(kind)) return;
            pending.Add((s, kind, id));
            if (scheduled) return;
            scheduled = true;
            app.StartCoroutine(Flush());
        }

        private static System.Collections.IEnumerator Flush()
        {
            yield return null; // a back-fill marks its entries read in the same call; let it finish first
            var app = GameApp.I;
            // GG-T2415: a battle's unlocks wait for the battle to end (the board is no place for them); later unlocks join
            // this one notice. GG-T2406: the battle's end routes to the next screen; wait out that fade too, so the screen
            // it lands on (the Level Up pane) can letter the note in its own layout instead of a detached toast.
            while (app != null && app.Router != null && (app.Router.Busy || app.Router.Current is BattleScreen)) yield return null;
            scheduled = false;
            var c = app != null ? app.Content : null;
            var fresh = new List<(string Kind, string Id)>();
            foreach (var p in pending)
                if (app != null && p.Save == app.Save && Codex.IsNew(p.Save, p.Kind, p.Id) && (c == null || c.CodexRecordExists(p.Kind, p.Id))
                    && !fresh.Contains((p.Kind, p.Id)))
                    fresh.Add((p.Kind, p.Id));
            pending.Clear();
            if (app == null || fresh.Count == 0) yield break;
            string title = fresh.Count == 1 && c != null ? c.CodexEntry(fresh[0].Kind, fresh[0].Id).Title : null;
            string text = fresh.Count > 1 ? UiText.Get("codex/new-entries", ("n", fresh.Count))
                : string.IsNullOrWhiteSpace(title) ? UiText.Get("codex/new-entry") : UiText.Get("codex/new-entry-named", ("title", title));
            if (app.Router?.Current is ICodexNoticeHost host && host.ShowCodexNotice(text)) yield break;
            app.Toast(text, 2.4f);
        }
    }

    /// <summary>GG-T2406: a screen with no header (no toast band of its own) that shows the Codex notice inside its own
    /// layout. Return false to fall back to the toast.</summary>
    public interface ICodexNoticeHost
    {
        bool ShowCodexNotice(string text);
    }
}
