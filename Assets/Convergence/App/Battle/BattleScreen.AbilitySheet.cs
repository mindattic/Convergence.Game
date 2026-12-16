using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T1914 (§9.0, owner 2026-11-28): the Abilities button and the sheet it opens. The sheet slides up over the dimmed,
    /// still-visible board (the hero's tile glows through), with the hero's header, a breadcrumb, the Abilities / Spells /
    /// Consumables tabs and the moves of <see cref="ActionTree.For"/>; a move opens its detail page, whose Perform / Cast /
    /// Use slides the sheet away and starts that move's own aiming on the board (<see cref="OnSlot"/>).
    /// </summary>
    public sealed partial class BattleScreen
    {
        private VisualElement abilitiesButton, sheetVeil, sheetGlow, sheetPreview;
        /// <summary>The sheet's place in the tree: a tab, then folders, then (on the detail page) the move.</summary>
        private readonly List<ActionNode> sheetPath = new List<ActionNode>();
        private int sheetHeroId = -1;
        /// <summary>The last move each hero committed from the sheet (hero id → bar slot): the sheet reopens at it and a
        /// long-press of the Abilities button re-aims it.</summary>
        private readonly Dictionary<int, int> lastMove = new Dictionary<int, int>();
        /// <summary>The slots each hero had ready when its sheet last opened; one ready since then lights the button's dot.</summary>
        private readonly Dictionary<int, HashSet<int>> seenReady = new Dictionary<int, HashSet<int>>();
        /// <summary>The move row last highlighted in the sheet, or −1.</summary>
        private int highlightedMove = -1;
        private bool abilitiesHeld;

        public bool AbilitiesOpen => sheetVeil != null && sheetVeil.parent != null;

        /// <summary>The Abilities cell of the bottom row: the selected hero's thumbnail (the battle-abilities set icon without
        /// one) over the word, and a dot when a move became ready since the sheet last opened. A tap opens the sheet; a hold
        /// re-aims the hero's last move.</summary>
        private void BuildAbilitiesCell(VisualElement bar)
        {
            var cell = abilitiesButton = HudCell(bar);
            cell.name = "abilities";
            Ui.Pressable(cell);
            var thumb = new VisualElement { name = "abilities-thumb" };
            Ui.Marquee(CellFace(cell, thumb, UiText.Get("battle/abilities")), grow: false); // GG-T2403: a growing clip would split the cell with the icon and lift the label off the shared baseline
            var dot = Ui.El(null, cell);
            dot.name = "abilities-dot";
            dot.pickingMode = PickingMode.Ignore;
            dot.style.position = Position.Absolute;
            dot.style.top = dot.style.right = Space.S8;
            dot.style.width = dot.style.height = Size.Pip;
            Ui.Round(dot, Size.Pip / 2f);
            dot.style.backgroundColor = Palette.Gold;
            dot.style.display = DisplayStyle.None;
            IVisualElementScheduledItem hold = null;
            cell.RegisterCallback<PointerDownEvent>(_ =>
            {
                abilitiesHeld = false;
                hold?.Pause();
                hold = cell.schedule.Execute(() => abilitiesHeld = ReaimLastMove()).StartingIn((long)(InspectCard.HoldSeconds * 1000f));
            });
            cell.RegisterCallback<PointerUpEvent>(_ => hold?.Pause());
            cell.RegisterCallback<PointerLeaveEvent>(_ => hold?.Pause());
            cell.RegisterCallback<PointerCancelEvent>(_ => hold?.Pause());
            cell.RegisterCallback<ClickEvent>(_ =>
            {
                ExitExamine();
                if (abilitiesHeld) { abilitiesHeld = false; return; }
                OpenAbilities(TargetingSlot);
            });
        }

        private void SyncAbilitiesButton()
        {
            if (abilitiesButton == null) return;
            var hero = State.UnitById(SelectedHeroId);
            var thumb = abilitiesButton.Q("abilities-thumb");
            var tex = (hero?.Def != null ? Art.Thumb(hero.Def.Id) : null) ?? Art.UiIcon("battle-abilities");
            thumb.style.backgroundImage = tex != null ? new StyleBackground(tex) : new StyleBackground(StyleKeyword.None);
            thumb.style.display = tex != null ? DisplayStyle.Flex : DisplayStyle.None;
            bool fresh = false;
            if (hero != null)
            {
                seenReady.TryGetValue(hero.Id, out var seen);
                fresh = ReadySlots(hero).Any(i => seen == null || !seen.Contains(i));
            }
            abilitiesButton.Q("abilities-dot").style.display = fresh ? DisplayStyle.Flex : DisplayStyle.None;
            abilitiesButton.style.opacity = hero == null ? 0.45f : 1f;
            if (AbilitiesOpen) RenderSheet();
        }

        private IEnumerable<int> ReadySlots(Unit hero)
        {
            for (int i = 0; i < hero.Bar.Count && i < hero.UnlockedSlots; i++)
                if (!hero.Bar[i].IsEmpty && BattleEngine.GetSlotStatus(State, hero.Id, i) == SlotStatus.Ready) yield return i;
        }

        /// <summary>Re-aims the selected hero's last committed move (a long-press of the Abilities button).</summary>
        private bool ReaimLastMove()
        {
            var hero = State.UnitById(SelectedHeroId);
            if (hero == null || !lastMove.TryGetValue(hero.Id, out int slot)) return false;
            OnSlot(slot);
            return true;
        }

        /// <summary>Opens the sheet for the selected hero: at <paramref name="detail"/>'s detail page when given (Cancel while
        /// aiming, GG-T1921), else at the list holding its last move when it has one.</summary>
        private void OpenAbilities(int detail = -1)
        {
            var hero = State.UnitById(SelectedHeroId);
            if (hero == null || ended) { App.Audio.Sfx("ui.error"); return; }
            DropRefusal();
            if (TargetingSlot >= 0) CancelTargeting();
            CloseAbilities(false);
            seenReady[hero.Id] = new HashSet<int>(ReadySlots(hero));
            sheetHeroId = hero.Id;
            sheetPath.Clear();
            highlightedMove = -1;
            var tree = ActionTree.For(State, hero);
            var page = detail >= 0 ? ActionTree.PathTo(tree, detail) : null;
            var at = lastMove.TryGetValue(hero.Id, out int last) ? ActionTree.PathTo(tree, last) : null;
            if (page != null)
            {
                sheetPath.AddRange(page);
                HighlightMove(hero, detail);
            }
            else if (at != null)
            {
                sheetPath.AddRange(at.Take(at.Count - 1));
                HighlightMove(hero, last);
            }
            else sheetPath.Add(tree.FirstOrDefault(t => ActionTree.Moves(t).Any()) ?? tree[0]);

            var veil = sheetVeil = Ui.El("fill", App.Overlay);
            veil.name = "abilities-veil";
            veil.pickingMode = PickingMode.Position;
            // The board stays in view, dimmed (UI Toolkit has no backdrop blur, so the dim alone sets the sheet apart).
            veil.style.backgroundColor = Palette.Ink.WithA(0.5f);
            veil.RegisterCallback<ClickEvent>(e => { if (e.target == veil) CloseAbilities(); });
            if (board.Units.TryGetValue(hero.Id, out var hv))
            {
                var r = veil.parent.WorldToLocal(hv.Root.worldBound);
                var glow = sheetGlow = Ui.El(null, veil);
                glow.pickingMode = PickingMode.Ignore;
                glow.style.position = Position.Absolute;
                glow.style.left = r.x - Space.S16; glow.style.top = r.y - Space.S16;
                glow.style.width = r.width + Space.S32; glow.style.height = r.height + Space.S32;
                glow.style.backgroundImage = new StyleBackground(Art.Glow);
                glow.style.unityBackgroundImageTintColor = Palette.Gold;
            }
            var sheet = Ui.Window(null, veil, "window--compact");
            sheet.name = "abilities-sheet";
            sheet.style.position = Position.Absolute;
            sheet.style.left = sheet.style.right = Fit.Inset + Fit.Edge;
            sheet.style.bottom = GameApp.SafeBottom + Space.S16;
            sheet.style.height = Fit.H(62);
            RenderSheet();
            App.Audio.Sfx("ui.select");
            if (!ReduceMotion)
            {
                float h = Fit.H(62) + GameApp.SafeBottom + Space.S16;
                sheet.style.translate = new Translate(0, h);
                App.StartCoroutine(Tween.Run(Timing.Standard, k => sheet.style.translate = new Translate(0, h * (1f - k)), Ease.Out));
            }
            SyncAbilitiesButton();
        }

        /// <summary>
        /// GG-T2129: opens the sheet at <paramref name="path"/>, tab then folders then a move, matched to the breadcrumb names
        /// ignoring case ("Consumables", "Spells/Fire"), the way tapping the tab and rows would. The hero is the selected one
        /// when its tree holds the path, else the first hero whose does. False while the battle can't take a command yet.
        /// </summary>
        public bool OpenAbilitiesAt(IReadOnlyList<string> path)
        {
            if (!CanCommand() || State.UnitById(SelectedHeroId) == null) return false;
            Unit hero = null;
            List<ActionNode> nodes = null;
            foreach (var u in State.Units.Where(u => u.IsCommandable && u.Alive).OrderBy(u => u.Id == SelectedHeroId ? 0 : 1))
            {
                var n = SheetNodes(ActionTree.For(State, u), path);
                bool full = n.Count == path.Count && (n.Count == 0 || ActionTree.Moves(n[n.Count - 1]).Any());
                if (hero == null || full || n.Count > nodes.Count) { hero = u; nodes = n; }
                if (full) break;
            }
            if (hero == null) return false; // GG-T2576: no commandable unit to open the sheet for
            if (nodes.Count < path.Count) Debug.LogWarning($"[Scenario] abilities: no '{path[nodes.Count]}' in {hero.Def?.Id}'s sheet");
            SelectHero(hero.Id);
            OpenAbilities();
            if (!AbilitiesOpen) return false;
            if (nodes.Count == 0) return true;
            sheetPath.Clear();
            sheetPath.AddRange(nodes);
            var last = nodes[nodes.Count - 1];
            if (last.IsMove) HighlightMove(hero, last.Slot);
            RenderSheet();
            return true;
        }

        /// <summary>The nodes along <paramref name="path"/> from the tabs down, by name ignoring case, up to the first miss.</summary>
        private static List<ActionNode> SheetNodes(List<ActionNode> tree, IReadOnlyList<string> path)
        {
            var nodes = new List<ActionNode>();
            var level = tree;
            foreach (var name in path)
            {
                var match = level.FirstOrDefault(n => string.Equals(n.Name, name, System.StringComparison.OrdinalIgnoreCase));
                if (match == null) break;
                nodes.Add(match);
                level = match.Children;
            }
            return nodes;
        }

        /// <summary>Closes the sheet; it slides down unless Reduce Motion is on or <paramref name="animate"/> is false.</summary>
        private void CloseAbilities(bool animate = true)
        {
            if (sheetVeil == null) return;
            var veil = sheetVeil;
            sheetVeil = sheetGlow = sheetPreview = null;
            sheetHeroId = -1;
            highlightedMove = -1;
            SyncPartyAbilityCurrency();
            var sheet = veil.Q("abilities-sheet");
            if (!animate || ReduceMotion || sheet == null || veil.parent == null) { veil.RemoveFromHierarchy(); return; }
            veil.pickingMode = PickingMode.Ignore;
            float h = sheet.layout.height + GameApp.SafeBottom + Space.S16;
            App.StartCoroutine(Tween.Run(Timing.Quick, k =>
            {
                sheet.style.translate = new Translate(0, h * k);
                veil.style.backgroundColor = Palette.Ink.WithA(0.5f * (1f - k));
                if (k >= 1f) veil.RemoveFromHierarchy();
            }));
        }

        /// <summary>Back in the sheet: the detail page returns to its list, a folder to its tab, a tab closes the sheet.</summary>
        private void SheetBack()
        {
            if (sheetPath.Count > 1) { sheetPath.RemoveAt(sheetPath.Count - 1); App.Audio.Sfx("ui.back"); RenderSheet(); }
            else CloseAbilities();
        }

        /// <summary>A move row was highlighted: the board preview follows it.</summary>
        private void HighlightMove(Unit hero, int slot)
        {
            highlightedMove = slot;
            DrawSheetPreview(hero, slot);
            SyncPartyAbilityCurrency();
        }

        /// <summary>
        /// GG-T1919 (§9.0): the live board preview while browsing. Over the dim, on the veil itself so the dim never mutes
        /// it, the highlighted move outlines what it reaches right now: its valid tiles (gold), the shape of its area at the
        /// pick that catches the most (filled) and the units it would hit (bold). It breathes, or holds still under Reduce
        /// Motion.
        /// </summary>
        private void DrawSheetPreview(Unit hero, int slot)
        {
            sheetPreview?.RemoveFromHierarchy();
            sheetPreview = null;
            var veil = sheetVeil;
            var a = veil == null || hero == null || slot < 0 ? null : BattleEngine.SlotAbility(State, hero, slot);
            if (a == null) return;
            var layer = sheetPreview = Ui.El("fill", veil);
            layer.name = "abilities-preview";
            layer.pickingMode = PickingMode.Ignore;
            var sheet = veil.Q("abilities-sheet");
            if (sheet != null) layer.PlaceBehind(sheet);

            bool harmful = a.BaseDamage > 0 || a.Filter == TargetFilter.EnemyOnly;
            var col = harmful ? Palette.Bad : Palette.Good;
            var valid = BattleEngine.ValidTargets(State, hero.Id, slot);
            var targets = new List<Unit>();
            List<Coord> area = null;
            if (a.Mode == TargetMode.Auto)
            {
                var anchor = TargetResolver.AutoAnchor(hero);
                targets = TargetResolver.Collect(State, a, hero, anchor);
                if (a.Shape != TargetShape.Self && a.Shape != TargetShape.AllEnemies && a.Shape != TargetShape.AllAllies)
                    area = TargetResolver.Tiles(anchor, a.Shape, a.Radius, hero.Pos);
            }
            else if (valid.Count > 0)
            {
                var best = valid[0];
                int most = -1;
                foreach (var c in valid)
                {
                    int n = TargetResolver.Collect(State, a, hero, c).Count;
                    if (n > most) { most = n; best = c; }
                }
                if (TargetResolver.PicksUnit(a))
                {
                    foreach (var c in valid)
                    {
                        var u = State.UnitAt(c);
                        if (u != null && !targets.Contains(u)) targets.Add(u);
                    }
                }
                else targets = TargetResolver.Collect(State, a, hero, best);
                if (!a.IsTeleport && a.Shape != TargetShape.SingleActor && a.Shape != TargetShape.SingleTile)
                    area = TargetResolver.Tiles(best, a.Shape, a.Radius, hero.Pos);
            }

            foreach (var c in valid) PreviewTile(layer, c, Palette.Gold, 0.12f, Space.S2);
            if (area != null) foreach (var c in area) PreviewTile(layer, c, col, 0.3f, Space.S2);
            foreach (var u in targets)
                foreach (var c in u.Tiles()) PreviewTile(layer, c, col, 0f, Space.S4);
            if (valid.Count == 0 && targets.Count == 0 && area == null) PreviewTile(layer, hero.Pos, Palette.Gold, 0f, Space.S4);

            if (ReduceMotion) return;
            layer.schedule.Execute(() => layer.style.opacity = 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 4f)).Every(33);
        }

        /// <summary>One board tile of the preview in overlay space: an outline of <paramref name="edge"/> px over a fill of
        /// <paramref name="fill"/> alpha.</summary>
        private void PreviewTile(VisualElement layer, Coord c, Color col, float fill, float edge)
        {
            var r = App.Overlay.WorldToLocal(board.Root.LocalToWorld(new Rect(BoardView.PosOf(c), new Vector2(BoardView.Tile, BoardView.Tile))));
            var t = Ui.El(null, layer);
            t.pickingMode = PickingMode.Ignore;
            t.style.position = Position.Absolute;
            t.style.left = r.x; t.style.top = r.y;
            t.style.width = r.width; t.style.height = r.height;
            t.style.backgroundColor = col.WithA(fill);
            t.style.borderTopWidth = t.style.borderBottomWidth = t.style.borderLeftWidth = t.style.borderRightWidth = edge;
            t.style.borderTopColor = t.style.borderBottomColor = t.style.borderLeftColor = t.style.borderRightColor = col;
        }

        private void RenderSheet()
        {
            var sheet = sheetVeil?.Q("abilities-sheet");
            var hero = State.UnitById(sheetHeroId);
            if (sheet == null) return;
            if (hero == null || !hero.Alive || hero.Id != SelectedHeroId) { CloseAbilities(false); return; }
            // Rebuild the path against a fresh tree (a move may have moved tabs or gone); fall back to the tab.
            var tree = ActionTree.For(State, hero);
            var fresh = new List<ActionNode>();
            var parent = tree;
            foreach (var n in sheetPath)
            {
                var match = parent.FirstOrDefault(c => c.Name == n.Name && c.Slot == n.Slot);
                if (match == null) break;
                fresh.Add(match);
                parent = match.Children;
            }
            if (fresh.Count == 0) fresh.Add(tree[0]);
            sheetPath.Clear();
            sheetPath.AddRange(fresh);
            DrawSheetPreview(hero, highlightedMove);

            float scroll = sheet.Q<ScrollView>("abilities-list")?.scrollOffset.y ?? 0f;
            sheet.Clear();
            SheetHeader(sheet, hero);
            var crumbs = Ui.El("row", sheet);
            crumbs.name = "abilities-crumbs";
            crumbs.style.flexWrap = Wrap.Wrap;
            crumbs.style.marginBottom = Space.S8;
            for (int i = 0; i < sheetPath.Count; i++)
            {
                int depth = i + 1;
                bool last = depth == sheetPath.Count;
                if (i > 0) Ui.Text(" › ", "small dim", crumbs);
                var c = Ui.Text(sheetPath[i].Name, last ? "small" : "small gold", crumbs);
                c.name = "crumb" + i;
                if (!last) Ui.Tappable(c, () => { sheetPath.RemoveRange(depth, sheetPath.Count - depth); RenderSheet(); });
            }
            int tab = tree.IndexOf(sheetPath[0]);
            var tabs = Ui.Tabs(ActionTree.Tabs, tab, i => { sheetPath.Clear(); sheetPath.Add(tree[i]); RenderSheet(); }, sheet);
            for (int i = 0; i < tree.Count; i++)
                if (!ActionTree.Moves(tree[i]).Any(m => BattleEngine.GetSlotStatus(State, hero.Id, m.Slot) == SlotStatus.Ready))
                    tabs[i].style.opacity = 0.55f;
            var node = sheetPath[sheetPath.Count - 1];
            if (node.IsMove) { MoveDetail(sheet, hero, node.Slot); return; }
            var list = Ui.List(sheet);
            list.name = "abilities-list";
            list.style.flexGrow = 1;
            if (node.Children.Count == 0) Ui.Text(UiText.Get("abilities/none-yet", ("name", hero.Name), ("group", node.Name.ToLowerInvariant())), "small dim", list);
            foreach (var child in node.Children)
            {
                if (child.IsMove) MoveRow(list, hero, child);
                else FolderRow(list, hero, child);
            }
            list.schedule.Execute(() => list.scrollOffset = new Vector2(0f, scroll));
        }

        private void SheetHeader(VisualElement sheet, Unit hero)
        {
            var head = Ui.El("row", sheet);
            head.name = "abilities-header";
            head.style.alignItems = Align.Center;
            head.style.marginBottom = Space.S8;
            var thumb = Ui.El(null, head);
            thumb.style.width = thumb.style.height = Size.Plate;
            thumb.style.marginRight = Space.S16;
            thumb.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            var tex = hero.Def != null ? Art.Thumb(hero.Def.Id) : null;
            if (tex != null) thumb.style.backgroundImage = new StyleBackground(tex);
            var col = Ui.El("col grow", head);
            col.style.flexShrink = 1;
            Ui.Marquee(Ui.Text(hero.Name, "h2", col));
            Ui.Text(UiText.Get("abilities/hp", ("n", hero.Hp), ("max", hero.MaxHp)), "small dim", col);
            var close = RowIcon.IconButton(UiText.Get("battle/close"), RowKind.Close, () => CloseAbilities(), "btn--small", head);
            close.name = "abilities-close";
        }

        private void FolderRow(VisualElement list, Unit hero, ActionNode folder)
        {
            int ready = ActionTree.Moves(folder).Count(m => BattleEngine.GetSlotStatus(State, hero.Id, m.Slot) == SlotStatus.Ready);
            var row = Ui.MenuRow(folder.Name, UiText.Get("abilities/ready-count", ("n", ready)), () => { sheetPath.Add(folder); RenderSheet(); }, list);
            row.KindIcon(RowKind.Menu);
            row.name = "folder-" + folder.Name.ToLowerInvariant();
        }

        /// <summary>One move: its face (recharge sweep, readiness fill or stack), full name, readiness and a one-line summary
        /// of how and whom it targets. A tap opens its detail page.</summary>
        private void MoveRow(VisualElement list, Unit hero, ActionNode move)
        {
            int slot = move.Slot;
            var a = BattleEngine.SlotAbility(State, hero, slot);
            if (a == null) return;
            var status = BattleEngine.GetSlotStatus(State, hero.Id, slot);
            bool ready = status == SlotStatus.Ready;
            var row = Ui.El("row", list);
            row.name = "move" + slot;
            row.style.alignItems = Align.Center;
            row.style.minHeight = Kit.Row;
            row.style.marginBottom = Space.S8;
            if (slot == highlightedMove) row.style.backgroundColor = Palette.Gold.WithA(0.18f);
            var face = MoveFace(row, hero, slot, status);
            face.style.width = face.style.height = Size.Target;
            face.style.marginRight = Space.S16;
            var col = Ui.El("col grow", row);
            col.style.flexShrink = 1;
            var name = Ui.Text(move.Name, "small", col);
            name.style.whiteSpace = WhiteSpace.NoWrap; // GG-T2812: one line, the shared Marquee scrolls any overflow
            var state = Ui.Text(MoveReadiness(hero, slot, a, status), ready ? "small gold" : status == SlotStatus.Unaffordable ? "small warn" : "small dim", col);
            state.style.whiteSpace = WhiteSpace.NoWrap; // GG-T2812: one line, the shared Marquee scrolls any overflow
            PricePips(col, hero, slot);
            var sum = Ui.Text(TargetText.How(App.Content, a), "tiny dim", col);
            sum.style.whiteSpace = WhiteSpace.Normal; // GG-T2812: the targeting how-to is long-form, it wraps
            if (hero.Bar[slot].IsGranted) GearFrom(col, hero, hero.Bar[slot]);
            if (!ready) { face.style.opacity = 0.55f; name.style.opacity = 0.7f; }
            row.RegisterCallback<PointerEnterEvent>(_ => HighlightMove(hero, slot));
            Ui.Tappable(row, () => { HighlightMove(hero, slot); sheetPath.Add(move); RenderSheet(); });
        }

        /// <summary>GG-T3229: a gear move names the worn piece it comes from; a tap explains it lasts while that piece holds.</summary>
        private void GearFrom(VisualElement col, Unit hero, AbilitySlot sl)
        {
            var itemId = sl.GrantedBy.FirstOrDefault(id => BattleEngine.Holds(hero, App.Content.TryItem(id))) ?? sl.GrantedBy.FirstOrDefault();
            string item = App.Content.ItemName(itemId);
            var from = Ui.Text(UiText.Get("abilities/gear-from", ("item", item)), "tiny dim", col);
            from.style.whiteSpace = WhiteSpace.NoWrap;
            Ui.TapTip(from, body => { Ui.Text(UiText.Get("abilities/gear-tip", ("item", item)), "small", body).style.whiteSpace = WhiteSpace.Normal; return true; }, acts: false);
        }

        /// <summary>A move's <see cref="Ui.AbilitySlot"/> face, filled like the bar's.</summary>
        private VisualElement MoveFace(VisualElement parent, Unit hero, int slot, SlotStatus status)
        {
            var face = Ui.El(null, parent);
            face.pickingMode = PickingMode.Ignore;
            face.style.flexShrink = 0;
            Ui.AbilitySlot(face);
            FillMoveFace(face, hero, slot, status, out _);
            return face;
        }

        /// <summary>The detail page: the move's face, full name and readiness, its whole card, and the commit button in thumb
        /// reach, labelled by kind and disabled with the reason when the move can't be used now.</summary>
        private void MoveDetail(VisualElement sheet, Unit hero, int slot)
        {
            var a = BattleEngine.SlotAbility(State, hero, slot);
            if (a == null) { SheetBack(); return; }
            var status = BattleEngine.GetSlotStatus(State, hero.Id, slot);
            bool ready = status == SlotStatus.Ready;
            var body = Ui.List(sheet);
            body.name = "abilities-detail";
            body.style.flexGrow = 1;
            var top = Ui.El("row", body);
            top.style.alignItems = Align.Center;
            top.style.marginBottom = Space.S8;
            var face = MoveFace(top, hero, slot, status);
            face.style.width = face.style.height = Size.Slot;
            face.style.marginRight = Space.S16;
            var col = Ui.El("col grow", top);
            col.style.flexShrink = 1;
            Ui.Text(ActionTree.MoveName(State, hero, slot, a), "h2", col).style.whiteSpace = WhiteSpace.NoWrap; // GG-T2812: name and readiness are one line each; the Marquee scrolls overflow
            Ui.Text(MoveReadiness(hero, slot, a, status), ready ? "small gold" : "small warn", col).style.whiteSpace = WhiteSpace.NoWrap;
            PricePips(col, hero, slot);
            InspectCard.Ability(body, a, state: SlotState(hero, slot, a), battle: State);

            var foot = Ui.El("row", sheet);
            foot.name = "abilities-footer";
            foot.style.justifyContent = Justify.SpaceBetween;
            foot.style.marginTop = Space.S8;
            var back = RowIcon.IconButton(UiText.Get("battle/back"), RowKind.Back, SheetBack, "btn--small", foot);
            back.name = "abilities-back";
            var go = RowIcon.IconButton(CommitVerb(a), RowKind.Confirm, () => CommitMove(hero, slot), "btn--primary", foot, confirmTap: false, Art.UiIcon(RowIcon.CommitId(a.Kind)));
            go.name = "abilities-commit";
            go.SetEnabled(ready && CanCommand());
        }

        /// <summary>Perform / Cast / Use: the sheet slides away and the board takes that move's own aiming.</summary>
        private void CommitMove(Unit hero, int slot)
        {
            lastMove[hero.Id] = slot;
            CloseAbilities();
            OnSlot(slot);
        }

        /// <summary>One line of a move's readiness: "Ready", "Ready in 2 turns", "0 left", the spell's line or why not.</summary>
        private string MoveReadiness(Unit hero, int slot, AbilityDef a, SlotStatus status)
        {
            var sl = hero.Bar[slot];
            switch (status)
            {
                case SlotStatus.Ready:
                    return sl.IsItem ? UiText.Get("abilities/ready-charges", ("n", sl.Charges)) : a.Kind == AbilityKind.Spell && !TurnRules.UsesAbilityCurrency(State) ? UiText.Get("abilities/ready-spell", ("cost", SpellReadyText(hero, slot))) : UiText.Get("abilities/ready");
                case SlotStatus.Cooldown:
                    int cd = hero.Cooldowns.TryGetValue(a.Id, out var c) ? c : 0;
                    return UiText.Get(cd == 1 ? "abilities/ready-in-one" : "abilities/ready-in", ("n", cd));
                case SlotStatus.OutOfCharges: return UiText.Get("abilities/none-left");
                case SlotStatus.Unaffordable: return TurnRules.UsesAbilityCurrency(State) ? UiText.Get("refuse/no-momentum") : SpellReadyText(hero, slot); // GG-T3433: the pips show by how much

                default: return StatusText(status);
            }
        }

        /// <summary>GG-T3433: under SharedBar a move's price as pips, one per segment, lit for the whole segments the bar holds
        /// now (only whole segments pay, GG-T3434); a tap explains them. Today keeps its spell-cost line instead.</summary>
        private void PricePips(VisualElement parent, Unit hero, int slot)
        {
            if (!TurnRules.UsesAbilityCurrency(State)) return;
            int segments = State.SlotPrice(hero, slot) / BattleConfig.AbilityCurrencySegmentPoints;
            if (segments <= 0) return;
            int have = TurnRules.Spendable(State, ShownPool) / BattleConfig.AbilityCurrencySegmentPoints;
            var pips = Ui.CostPips(segments, parent, Space.S16, have, BattleConfig.MaxAbilityCurrencyCost);
            pips.name = "price-pips";
            pips.style.marginTop = Space.S2;
            Ui.TapTip(pips, body => { Ui.Text(UiText.Get("abilities/price-tip"), "small", body).style.whiteSpace = WhiteSpace.Normal; return true; }, acts: false);
        }

        // ── Spell readiness: the spell's price against the party bar (§3.1.0) ──

        /// <summary>How much of a spell's price the shown pool holds, 0..1 (1 = castable), or −1 when it costs nothing.</summary>
        private float SpellFill(Unit hero, int slot)
        {
            int price = State.SpellPrice(hero, slot);
            return price > 0 ? ShownAbilityCurrency(hero.Id, slot) / (float)price : -1f;
        }

        /// <summary>A spell's price against the bar for the sheet ("Costs 300 mana · bar 120").</summary>
        private string SpellReadyText(Unit hero, int slot)
        {
            int price = State.SpellPrice(hero, slot);
            return price <= 0 ? UiText.Get("abilities/no-mana") : UiText.Get("abilities/spell-cost", ("mana", AbilityCurrencyText.Points(price)), ("pool", ShownPool));
        }
    }
}
