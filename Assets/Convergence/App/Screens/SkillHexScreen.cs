using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T2851: the hero's skill hexagon as a full-screen page (it was the Abilities tab's Talents sub-tab, SkillHexTab).
    /// The header carries the hero's portrait, name and level with prev/next over the roster (party first, as the Heroes
    /// picker orders it), the unspent skill points and, while camped, Respec on the right. The board fills the rest in a
    /// <see cref="SkillHexView"/> host (pan and pinch-zoom); tapping a node previews <see cref="SkillHexBoard.CheapestRoute"/>
    /// to it (from what is owned plus what is already planned) and the panel under the board shows its full card, with Add to
    /// list / Remove in its foot. GG-T2871: the list is the hero's <see cref="SkillHexCart"/>, kept per hero for the session
    /// (not saved) and re-routed on every build; its nodes wear the view's planned ring. The tray under the detail panel
    /// counts the list and its total SP, has a row per wanted node (tap re-reads it, x takes it off) and Clear, and on the
    /// right a Buy all commit that joins the board first (free) when the hero has not yet, then spends the plan in order
    /// (<see cref="SkillHexProgress.BuyPlan"/>); over budget it greys and says how short. Back returns to wherever it was
    /// pushed from. Keeps the id "talents" so `-start talents` and the harness's goto land here. During onboarding step 7
    /// the guided first skill heads the board.
    /// </summary>
    public class SkillHexScreen : HubPage
    {
        /// <summary>The board's floor in design px: on the shortest stages the detail window gives way first (GG-T1113).</summary>
        private const float BoardMinHeight = 280f;
        /// <summary>The detail window's floor in design px: room for the node's name and the pinned Add to list row (GG-T1113).</summary>
        private const float DetailMinHeight = 150f;
        /// <summary>The tray's list window cap in design px: about three rows before it scrolls, so the board keeps its room.</summary>
        private const float CartListMaxHeight = 132f;
        /// <summary>GG-T2871: each hero's shopping list for this session, by class id. Not saved: a list is a plan, not progress.</summary>
        private static readonly Dictionary<string, SkillHexCart> Carts = new Dictionary<string, SkillHexCart>();
        private readonly PanZoomState zoom = new PanZoomState();
        private (int Q, int R)? selected;
        internal string HeroId;

        /// <param name="boardNode">Opens with this node tapped, its route previewed and Add to list ready (GG-T1404: a Learn button's next ability).</param>
        public SkillHexScreen(string heroId = null, (int Q, int R)? boardNode = null)
        {
            HeroId = heroId;
            selected = boardNode;
        }

        public override string Id => "talents";
        public override bool HoldsScreenArt => true;
        protected override string Title => UiText.Get("hex/title");
        protected override string TipStation => Training.Step(S) ? Training.TipStation : null;
        internal HeroSave Hero => S.Hero(HeroId) ?? S.Roster.FirstOrDefault();

        /// <summary>The roster in the Heroes picker's order: the party first, then the reserves.</summary>
        private List<HeroSave> Heroes() => S.Party.Select(S.Hero).Where(h => h != null)
            .Concat(S.Roster.Where(h => !S.Party.Contains(h.ClassId))).ToList();

        private void Switch(int step)
        {
            var heroes = Heroes();
            if (heroes.Count < 2) return;
            int at = Mathf.Max(0, heroes.IndexOf(Hero));
            HeroId = heroes[(at + step + heroes.Count) % heroes.Count].ClassId;
            selected = null;
            Refresh();
        }

        protected override void BuildBody(VisualElement body)
        {
            var h = Hero;
            HeroId = h?.ClassId;
            var board = HeroBoard.Board(C);
            if (board == null || h == null)
            {
                Ui.Empty(UiText.Get("hex/none"), Ui.Panel(body, null, true));
                return;
            }
            // GG-T1407: an open board marks its hero's ready ability seen.
            if (NextAbility.MarkSeen(C, h)) App.Persist();
            var owned = HeroBoard.Owned(C, h).Nodes;
            var start = board.StartOf(h.ClassId);
            var cart = CartOf(h);
            cart.Reroute(board, owned); // a purchase, respec or route change since the last build

            Header(h, board, owned, body);
            var plan = Training.First(C, S);
            if (plan != null && plan.Hero == h) GuidedLesson(plan, body); // GG-T1086: above the hexagon

            var frame = Ui.Panel(body, null, true, "hex-board");
            var host = SkillHexView.Host(board, zoom, out var view);
            host.style.backgroundColor = SkillHexView.Bg; // GG-T1068
            host.FitAll = true; // GG-T1875: the whole hexagon fits the free height at rest
            frame.Add(host);
            frame.style.minHeight = BoardMinHeight;
            frame.style.flexGrow = 1;
            view.SetOwned(start, owned);
            view.SetFrontier(SkillHexProgress.Frontier(C, h)); // GG-T2852: every point buyable next
            view.Wearer = C.TryClass(h.ClassId);
            view.SetSelected(selected);
            view.SetPlanned(cart.Plan()); // GG-T2871: the list's nodes wear the broken gold ring

            var detail = Ui.DetailPanel(body, "hex-detail");
            var detailWindow = body.Q("hex-detail");
            detailWindow.style.minHeight = DetailMinHeight; // GG-T1113
            detailWindow.style.overflow = Overflow.Hidden;
            var scroll = detailWindow.Q<ScrollView>();
            if (scroll != null) { scroll.style.flexGrow = 1; scroll.style.flexShrink = 1; scroll.style.minHeight = 0; }
            // The Add to list / Remove row sits under the scroll, outside it, so a long card never scrolls it off the stage.
            var foot = Ui.El("kit-footer", detailWindow);
            foot.name = "hex-foot";
            foot.style.flexShrink = 0;
            void Show((int Q, int R)? pt)
            {
                detail.Clear();
                foot.Clear();
                var route = RouteTo(board, owned, cart, pt);
                view.SetPreview(route);
                Detail(board, h, owned, cart, pt, route, detail, foot);
                foot.style.display = foot.childCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            view.HoverChanged += pt => view.SetPreview(RouteTo(board, owned, cart, pt ?? selected));
            // GG-T1971: select, then Add to list; the tray's Buy all spends the list.
            void Select((int Q, int R)? pt)
            {
                if (!pt.Equals(selected)) GameApp.I?.Audio?.Sfx("ui.select");
                selected = pt;
                view.SetSelected(pt);
                Show(pt);
            }
            view.Tapped += pt => Select(pt);
            Show(selected);
            Tray(board, h, owned, cart, body, pt => Select(pt));
        }

        private static SkillHexCart CartOf(HeroSave h)
        {
            if (!Carts.TryGetValue(h.ClassId, out var cart)) Carts[h.ClassId] = cart = new SkillHexCart();
            return cart;
        }

        /// <summary>The route a tap on <paramref name="pt"/> would plan: its list group when it is on the list, else the
        /// cheapest route from what is owned plus what is planned (what Add to list would add). Null: nothing to show.</summary>
        private static List<(int Q, int R)> RouteTo(SkillHexBoard board, IReadOnlyCollection<(int Q, int R)> owned, SkillHexCart cart, (int Q, int R)? pt)
        {
            if (!pt.HasValue) return null;
            var group = cart.GroupOf(pt.Value);
            if (group != null) return group.Nodes.ToList();
            var have = new HashSet<(int Q, int R)>(owned);
            have.UnionWith(cart.Plan());
            return board.CheapestRoute(have, pt.Value);
        }

        /// <summary>GG-T2871: the shopping list's tray under the detail panel. The screens root already sits inside the
        /// safe area's top and bottom (GameApp.ApplySafeArea), so the tray, last in the body, rests on the thumb edge; only
        /// the side insets are padded here. Count and total SP, one row per wanted node (tap selects it, x takes it off),
        /// Clear, and Buy all on the right.</summary>
        /// <summary>GG-T2976: Suggest puts the board bot's next pick for this hero on the list (<see cref="BoardBot.PickTarget"/>:
        /// the ability that best covers what the party lacks for the SP to reach it), with its route, and shows it. It only
        /// plans: nothing is spent until Buy all, so the player reads the pick first.</summary>
        private void Suggest(SkillHexBoard board, HeroSave h, IReadOnlyCollection<(int Q, int R)> owned, SkillHexCart cart,
            VisualElement row, System.Action<(int Q, int R)?> select)
        {
            var b = RowIcon.IconButton(UiText.Get("hex/suggest"), RowKind.New, () =>
            {
                var pick = BoardBot.PickTarget(C, S, h, 0, BoardBot.Needs(C, S), cart.Plan());
                if (pick == null) { Done(Result.Fail(UiText.Get("hex/suggest-none")), false, "ui.error"); return; }
                var r = cart.Add(C, board, owned, pick.Value);
                select(pick.Value);
                string name = C.TryAbility(board.Node(pick.Value)?.Ability)?.Name;
                Done(r.Ok && name != null ? Result.Success(UiText.Get("hex/suggested", ("name", name), ("text", r.Message))) : r, false, "ui.select");
            }, "btn--small", row, false);
            b.name = "hex-suggest";
            b.style.marginLeft = Space.S8;
            Ui.TapTip(b, bb => InspectCard.Explain(bb, null, UiText.Get("hex/suggest"), UiText.Get("hex/suggest-sub"), Palette.Gold,
                UiText.Get("hex/suggest-text"),
                new[] { UiText.Get("hex/suggest-tip-1"), UiText.Get("hex/suggest-tip-2") }), acts: true);
        }

        private void Tray(SkillHexBoard board, HeroSave h, IReadOnlyCollection<(int Q, int R)> owned, SkillHexCart cart,
            VisualElement body, System.Action<(int Q, int R)?> select)
        {
            var tray = Ui.Panel(body, null, false, "hex-cart");
            tray.style.flexShrink = 0;
            void Sides() { tray.style.marginLeft = GameApp.SafeLeft; tray.style.marginRight = GameApp.SafeRight; }
            Sides();
            tray.RegisterCallback<AttachToPanelEvent>(_ => GameApp.SafeAreaChanged += Sides);
            tray.RegisterCallback<DetachFromPanelEvent>(_ => GameApp.SafeAreaChanged -= Sides);

            int total = cart.Cost(board, owned);
            int nodes = cart.Plan().Count;
            int shortBy = cart.Shortfall(board, owned, h.SkillPoints);
            bool CartCard(VisualElement b) => InspectCard.Explain(b, null, UiText.Get("hex/cart-title"), UiText.Get(nodes == 1 ? "hex/wanted-one" : "hex/wanted", ("wanted", cart.Count), ("n", nodes), ("total", total)),
                Palette.Gold, UiText.Get("hex/cart-text"),
                new[] { UiText.Get("hex/cart-tip-1"), UiText.Get("hex/cart-tip-2"), UiText.Get("hex/cart-tip-3") });

            var top = Ui.El("row", tray);
            top.style.alignItems = Align.Center;
            var sum = Ui.Caption(cart.IsEmpty ? UiText.Get("hex/cart-empty")
                : UiText.Get(nodes == 1 ? "hex/cart-sum-one" : "hex/cart-sum", ("wanted", cart.Count), ("n", nodes), ("total", total)) + (shortBy > 0 ? " · " + UiText.Get("hex/short", ("n", shortBy)) : ""),
                top, shortBy > 0 ? "bad" : cart.IsEmpty ? "dim" : "gold");
            sum.name = "hex-cart-sum";
            sum.style.whiteSpace = WhiteSpace.NoWrap;
            sum.style.flexGrow = 1; sum.style.flexShrink = 1; sum.style.minWidth = 0;
            Ui.Marquee(sum);
            Ui.TapTip(sum, CartCard, acts: false);
            Suggest(board, h, owned, cart, top, select);
            if (cart.IsEmpty) return;

            var clear = RowIcon.IconButton(UiText.Get("hex/clear"), RowKind.Close, () => { cart.Clear(); Done(Result.Success(UiText.Get("hex/cleared")), false, "ui.select"); }, "btn--small", top, false);
            clear.name = "hex-cart-clear";
            clear.style.marginLeft = Space.S8;
            Ui.TapTip(clear, b => InspectCard.Explain(b, null, UiText.Get("hex/clear-title"), UiText.Get("hex/wanted-total", ("wanted", cart.Count), ("total", total)), Palette.TextDim,
                UiText.Get("hex/clear-text"), Enumerable.Empty<string>()), acts: true);

            // Thumb reach: Buy all is the tray's rightmost control.
            var buy = RowIcon.IconButton(UiText.Get("hex/buy-all-cost", ("total", total)), RowKind.Confirm, () =>
            {
                if (h.HexNodes == null || h.HexNodes.Count == 0)
                {
                    var j = SkillHexProgress.Join(C, h);
                    if (!j.Ok) { Done(j); return; }
                    App.Persist(); // GG-T2576: the join is kept even if the buy below fails
                }
                var r = SkillHexProgress.BuyPlan(C, h, cart.Plan());
                cart.Reroute(board, HeroBoard.Owned(C, h).Nodes); // bought nodes drop off; what's left still connects
                Done(r);
            }, "btn--primary btn--small", top);
            buy.name = "hex-cart-buy";
            buy.style.marginLeft = Space.S8;
            Ui.Commit(buy, () => UiText.Get(nodes == 1 ? "hex/spend-one" : "hex/spend", ("total", total), ("n", nodes)));
            Ui.SetEnabled(buy, shortBy == 0);
            Ui.TapTip(buy, b => InspectCard.Explain(b, null, UiText.Get("hex/buy-all"), UiText.Get("hex/buy-all-sub", ("total", total), ("have", h.SkillPoints)), shortBy > 0 ? Palette.Bad : Palette.Gold,
                UiText.Get("hex/buy-all-text"),
                shortBy > 0 ? new[] { UiText.Get("hex/short-tip", ("n", shortBy)) } : Enumerable.Empty<string>()), acts: true);

            var list = new ScrollView(ScrollViewMode.Vertical);
            list.name = "hex-cart-list";
            list.style.maxHeight = CartListMaxHeight;
            list.style.marginTop = Space.S4;
            tray.Add(list);
            foreach (var g in cart.Groups)
            {
                var target = g.Target;
                var row = Ui.El("row", list);
                row.name = "hex-cart-row";
                row.style.alignItems = Align.Center;
                string name = NodeName(board.Node(target));
                int cost = SkillHexCart.Cost(board, g);
                var label = Ui.Caption(UiText.Get(g.Nodes.Count == 1 ? "hex/cart-row-one" : "hex/cart-row", ("name", name), ("n", g.Nodes.Count), ("cost", cost)), row, target.Equals(selected) ? "gold" : null);
                label.style.whiteSpace = WhiteSpace.NoWrap;
                label.style.flexGrow = 1; label.style.flexShrink = 1; label.style.minWidth = 0;
                Ui.Marquee(label);
                label.AddManipulator(new Clickable(() => select(target)));
                Ui.TapTip(label, b => InspectCard.Explain(b, null, name, UiText.Get(g.Nodes.Count == 1 ? "hex/nodes-cost-one" : "hex/nodes-cost", ("n", g.Nodes.Count), ("cost", cost)), Palette.Gold,
                    UiText.Get("hex/cart-row-text"),
                    g.Nodes.Where(p => !p.Equals(target)).Select(p => UiText.Get("hex/on-way", ("name", NodeName(board.Node(p)))))), acts: true);
                var x = RowIcon.IconButton("", RowKind.Close, () =>
                {
                    cart.Remove(board, owned, target);
                    Done(Result.Success(UiText.Get("hex/taken-off", ("name", name))), false, "ui.select");
                }, "btn--small", row, false);
                x.name = "hex-cart-remove";
                Ui.TapTip(x, b => InspectCard.Explain(b, null, UiText.Get("hex/take-off"), name, Palette.TextDim,
                    UiText.Get("hex/take-off-text"), Enumerable.Empty<string>()), acts: true);
            }
        }

        /// <summary>The hero switcher (prev, portrait, name and level, next), the unspent skill points and Respec on the right.</summary>
        private void Header(HeroSave h, SkillHexBoard board, IReadOnlyCollection<(int Q, int R)> owned, VisualElement body)
        {
            var head = Ui.Panel(body, null, false, "hex-head");
            var top = Ui.El("row", head);
            top.style.alignItems = Align.Center;
            var heroes = Heroes();
            int at = Mathf.Max(0, heroes.IndexOf(h));
            HeroSave Neighbour(int step) => heroes[(at + step + heroes.Count) % heroes.Count];
            string NameOf(HeroSave x) => C.TryClass(x.ClassId)?.Name ?? x.ClassId;
            bool HeroCard(VisualElement b, HeroSave x) => InspectCard.Explain(b, Art.Thumb(x.ClassId), NameOf(x),
                UiText.Get("hex/hero-card", ("level", Progression.Level(x)), ("sp", x.SkillPoints)), Palette.Gold, null, Enumerable.Empty<string>());

            var prev = RowIcon.IconButton("", RowKind.Back, () => Switch(-1), "btn--small", top);
            prev.name = "hex-hero-prev";
            Ui.SetEnabled(prev, heroes.Count > 1);
            if (heroes.Count > 1) Ui.TapTip(prev, b => HeroCard(b, Neighbour(-1)), acts: true);

            var face = Ui.Thumb(h.ClassId, top, Kit.Thumb);
            face.name = "hex-hero-portrait";
            Ui.Margin(face, left: Space.S8, right: Space.S8);
            Ui.TapTip(face, b => HeroCard(b, h), acts: false);

            var who = Ui.El("col", top);
            who.style.flexGrow = 1; who.style.flexShrink = 1; who.style.minWidth = 0;
            var name = Ui.Heading(UiText.Get("hex/hero-name", ("name", NameOf(h)), ("level", Progression.Level(h))), who);
            name.name = "hex-hero-name";
            name.style.whiteSpace = WhiteSpace.NoWrap;
            Ui.Marquee(name);
            var pointsLine = RowIcon.Line("cur-skill-points", who);
            var points = Ui.Caption(UiText.Get(h.SkillPoints == 1 ? "hex/points-one" : "hex/points", ("n", h.SkillPoints)), pointsLine, h.SkillPoints > 0 ? "gold" : "dim");
            points.name = "hex-points";
            points.style.whiteSpace = WhiteSpace.NoWrap;
            Ui.Marquee(points);
            Ui.TapTip(pointsLine, "skill-points", acts: false);

            var next = RowIcon.IconButton("", RowKind.Enter, () => Switch(1), "btn--small", top);
            next.name = "hex-hero-next";
            Ui.SetEnabled(next, heroes.Count > 1);
            if (heroes.Count > 1) Ui.TapTip(next, b => HeroCard(b, Neighbour(1)), acts: true);

            // GG-T2085: the Inn's Respec opens from here while the caravan is camped.
            if (CampMenu.Build(C, S, App.Settings).Any(d => d.Id == CampMenu.Respec))
            {
                var respec = RowIcon.IconButton(UiText.Get("hex/respec"), RowKind.Station, () => App.Router.Push(new RespecScreen()), "btn--small", top, false, Art.UiIcon("hub-respec"));
                respec.name = "hex-respec";
                respec.style.marginLeft = Space.S16;
                Ui.TapTip(respec, "skill-points", acts: true);
            }
            var have = StatLine(board.StatTotals(owned));
            int bought = SkillHexProgress.Refundable(C, h).Count;
            Ui.Caption(UiText.Get(owned.Count == 1 ? "hex/owns-one" : "hex/owns", ("n", owned.Count), ("bought", bought), ("stats", (string.IsNullOrEmpty(have) ? "" : " · " + have))), head, "dim");
        }

        /// <summary>The guided first skill (GG-T180, §25.0.9, GG-T1086): its board node is free and it goes onto the bar,
        /// with a Learn button (the camp tip's target) that buys the node and slots the skill in one tap.</summary>
        private void GuidedLesson(Training.Plan plan, VisualElement body)
        {
            var card = Ui.Panel(body, null, false, "guided-lesson");
            var head = Ui.El("row", card);
            head.style.alignItems = Align.Center;
            head.KindIcon(RowKind.Ability, Art.AbilityIcon(plan.Skill));
            Ui.Heading(plan.Skill.Name, head, "grow");
            GlossaryText.Create(plan.Skill.Description ?? "", "kit-text dim", card);
            string hero = C.TryClass(plan.Hero.ClassId)?.Name ?? plan.Hero.ClassId;
            Ui.Para(plan.Slot >= 0 ? UiText.Get("hex/lesson-slot", ("hero", hero), ("slot", plan.Slot + 1)) : UiText.Get("hex/lesson", ("hero", hero)), card, "gold");
            var btn = RowIcon.IconButton(UiText.Get("hex/learn"), RowKind.Confirm, () => Done(Training.Teach(C, S)), "btn--primary", Ui.Actions(card));
            btn.name = CampTips.CraftButton;
        }

        /// <summary>What the shown node is, the route to it (SP, stats, abilities) and, for the tapped node, Add to list
        /// (or Remove when it is already on the list).</summary>
        private void Detail(SkillHexBoard board, HeroSave h, IReadOnlyCollection<(int Q, int R)> owned, SkillHexCart cart, (int Q, int R)? pt,
            List<(int Q, int R)> route, VisualElement w, VisualElement foot)
        {
            if (!pt.HasValue)
            {
                Ui.Para(UiText.Get("hex/tap-node"), w, "dim");
                return;
            }
            var node = board.Node(pt.Value);
            bool isAbility = node != null && node.Kind == SkillHexNodeKind.Ability && C.TryAbility(node.Ability) != null;
            // GG-T1803: an ability node explains the whole skill with the battle's own card; the card carries the name.
            if (isAbility) InspectCard.Ability(w, C.TryAbility(node.Ability), null, C.TryClass(h.ClassId));
            else Ui.Heading(NodeName(node), w).style.whiteSpace = WhiteSpace.NoWrap; // GG-T2813: one line, the shared Marquee scrolls any overflow
            if (node != null && node.Kind == SkillHexNodeKind.Passive) Explain(node, w);
            else if (node != null && node.Kind == SkillHexNodeKind.Open) Ui.Para(UiText.Get("hex/open-text"), w, "dim");
            if (route == null) { if (node == null || node.Kind != SkillHexNodeKind.Open) Ui.Para(UiText.Get("hex/cant-reach"), w, "dim"); return; }
            if (route.Count == 0) { Ui.Para(UiText.Get("hex/owned"), w, "good").name = "hex-owned"; return; }

            var group = cart.GroupOf(pt.Value);
            if (group != null && !group.Target.Equals(pt.Value))
                Ui.Para(UiText.Get("hex/on-list-way", ("name", NodeName(board.Node(group.Target)))), w, "gold").name = "hex-cart-onway";
            int cost = board.SpCost(route, owned);
            Ui.Para(UiText.Get(route.Count == 1 ? "hex/route-one" : "hex/route", ("n", route.Count), ("cost", cost), ("have", h.SkillPoints)), w, h.SkillPoints >= cost ? null : "bad").name = "hex-route-cost";
            var gains = StatLine(board.StatTotals(route));
            if (gains.Length > 0) Ui.Para(UiText.Get("hex/stats", ("stats", gains)), w, "gold").name = "hex-route-stats";
            var abilities = board.OwnedAbilities(route).Select(id => C.TryAbility(id)?.Name ?? id).ToList();
            if (abilities.Count > 0) Ui.Para(UiText.Get("hex/learns", ("list", string.Join(", ", abilities))), w, "good").name = "hex-route-abilities";

            bool isSelected = pt.Equals(selected);
            Ui.El("grow", foot);
            var target = pt.Value;
            string toName = NodeName(node);
            // GG-T2871: the foot plans, the tray's Buy all spends. Neither spends SP, so neither is a commit.
            if (group != null)
            {
                string groupName = NodeName(board.Node(group.Target));
                var remove = RowIcon.IconButton(UiText.Get("hex/remove"), RowKind.Close, () =>
                {
                    cart.Remove(board, owned, target);
                    Done(Result.Success(UiText.Get("hex/taken-off", ("name", groupName))), false, "ui.select");
                }, "btn--small", foot, false);
                remove.name = "hex-cart-take";
                Ui.SetEnabled(remove, isSelected);
                Ui.TapTip(remove, b => InspectCard.Explain(b, null, UiText.Get("hex/remove"), groupName, Palette.TextDim,
                    UiText.Get(group.Nodes.Count == 1 ? "hex/remove-text-one" : "hex/remove-text", ("name", groupName), ("n", group.Nodes.Count)),
                    Enumerable.Empty<string>()), acts: true);
                return;
            }
            var add = RowIcon.IconButton(UiText.Get("hex/add-cost", ("cost", cost)), RowKind.Confirm, () =>
            {
                var r = cart.Add(C, board, owned, target);
                if (r.Ok)
                {
                    var on = cart.GroupOf(target)?.Nodes.Where(p => !p.Equals(target)).Select(p => NodeName(board.Node(p)))
                        .GroupBy(n => n).Select(n => n.Count() > 1 ? $"{n.Key} ×{n.Count()}" : n.Key).ToList();
                    r = Result.Success(on == null || on.Count == 0 ? UiText.Get("hex/added", ("name", toName)) : UiText.Get("hex/added-with", ("name", toName), ("list", string.Join(", ", on))));
                }
                Done(r, false, "ui.select");
            }, "btn--primary btn--small", foot, false);
            add.name = "hex-cart-add";
            Ui.SetEnabled(add, isSelected);
            Ui.TapTip(add, b => InspectCard.Explain(b, null, UiText.Get("hex/add"), UiText.Get(route.Count == 1 ? "hex/nodes-cost-one" : "hex/nodes-cost", ("n", route.Count), ("cost", cost)), Palette.Gold,
                UiText.Get("hex/add-text", ("name", toName)),
                route.Where(p => !p.Equals(target)).Select(p => UiText.Get("hex/on-way", ("name", NodeName(board.Node(p)))))), acts: true);
        }

        /// <summary>A passive node's stats, one per line with what each does (GG-T1803).</summary>
        private void Explain(SkillHexNodeDef n, VisualElement w)
        {
            Ui.Para(UiText.Get("hex/passive-text"), w, "dim");
            foreach (var kv in (n.Stats ?? new Dictionary<string, int>()).OrderBy(kv => kv.Key))
            {
                var term = C.TryTerm(kv.Key);
                string val = $"{(kv.Value >= 0 ? "+" : "")}{kv.Value}";
                var id = HeroIcons.Stat(kv.Key);
                var t = GlossaryText.Create(term != null ? $"[{kv.Key}] {val} — {term.Text}" : $"{kv.Key} {val}", "kit-text", id != null ? RowIcon.Line(id, w) : w);
                t.name = "hex-stat-line";
            }
        }

        private string NodeName(SkillHexNodeDef n)
        {
            if (n == null) return UiText.Get("common/empty");
            switch (n.Kind)
            {
                case SkillHexNodeKind.Ability: return C.TryAbility(n.Ability)?.Name ?? n.Ability;
                case SkillHexNodeKind.Passive: return UiText.Get("hex/node-passive", ("stats", StatLine(n.Stats ?? new Dictionary<string, int>())));
                default: return UiText.Get("hex/open-slot");
            }
        }

        private static string StatLine(Dictionary<string, int> totals) =>
            string.Join(" · ", totals.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key} {(kv.Value >= 0 ? "+" : "")}{kv.Value}"));
    }
}
