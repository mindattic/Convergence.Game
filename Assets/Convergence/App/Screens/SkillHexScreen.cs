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
        protected override string Title => "Skills";
        protected override string TipStation => Training.Step(S) ? Training.TipStation : null;
        internal HeroSave Hero => S.Hero(HeroId) ?? S.Roster.FirstOrDefault();

        /// <summary>The page's trail for the breadcrumb bar (GG-T2831): Heroes › the hero › Skills.</summary>
        public IReadOnlyList<string> Crumbs => new[] { "Heroes", C.TryClass(Hero?.ClassId)?.Name ?? Hero?.ClassId ?? "", Title };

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
                Ui.Empty("There are no Talents.", Ui.Panel(body, null, true));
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
            var b = RowIcon.IconButton("Suggest", RowKind.New, () =>
            {
                var pick = BoardBot.PickTarget(C, S, h, 0, BoardBot.Needs(C, S), cart.Plan());
                if (pick == null) { Done(Result.Fail("Nothing more to suggest from here"), false, "ui.error"); return; }
                var r = cart.Add(board, owned, pick.Value);
                select(pick.Value);
                string name = C.TryAbility(board.Node(pick.Value)?.Ability)?.Name;
                Done(r.Ok && name != null ? Result.Success($"Suggested {name}: {r.Message}") : r, false, "ui.select");
            }, "btn--small", row, false);
            b.name = "hex-suggest";
            b.style.marginLeft = Space.S8;
            Ui.TapTip(b, bb => InspectCard.Explain(bb, null, "Suggest", "Plans, never spends", Palette.Gold,
                "Adds the ability that best fills what your party lacks (healing, control, area damage...) for the skill points it takes to reach, with the cheapest route to it.",
                new[] { "Tap again for the next pick.", "Buy all spends the list; Clear empties it." }), acts: true);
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
            bool CartCard(VisualElement b) => InspectCard.Explain(b, null, "Shopping list", $"{cart.Count} wanted · {nodes} node{(nodes == 1 ? "" : "s")} · {total} SP",
                Palette.Gold, "Plan several nodes, then buy them in one go. Each wanted node brings the cheapest route to it from what you own and what is already on the list.",
                new[] { "Tap a node on the board, then Add to list.", "Tap a row to read that node again; x takes it (and nothing else you still need) off.", "Buy all spends the whole list in order. The list lasts this session and is not saved." });

            var top = Ui.El("row", tray);
            top.style.alignItems = Align.Center;
            var sum = Ui.Caption(cart.IsEmpty ? "List empty: tap a node, then Add to list"
                : $"{cart.Count} on the list · {nodes} node{(nodes == 1 ? "" : "s")} · {total} SP" + (shortBy > 0 ? $" · short {shortBy} SP" : ""),
                top, shortBy > 0 ? "bad" : cart.IsEmpty ? "dim" : "gold");
            sum.name = "hex-cart-sum";
            sum.style.whiteSpace = WhiteSpace.NoWrap;
            sum.style.flexGrow = 1; sum.style.flexShrink = 1; sum.style.minWidth = 0;
            Ui.Marquee(sum);
            Ui.TapTip(sum, CartCard, acts: false);
            Suggest(board, h, owned, cart, top, select);
            if (cart.IsEmpty) return;

            var clear = RowIcon.IconButton("Clear", RowKind.Close, () => { cart.Clear(); Done(Result.Success("List cleared"), false, "ui.select"); }, "btn--small", top, false);
            clear.name = "hex-cart-clear";
            clear.style.marginLeft = Space.S8;
            Ui.TapTip(clear, b => InspectCard.Explain(b, null, "Clear the list", $"{cart.Count} wanted · {total} SP", Palette.TextDim,
                "Empties the shopping list. Nothing is spent and nothing you own changes.", Enumerable.Empty<string>()), acts: true);

            // Thumb reach: Buy all is the tray's rightmost control.
            var buy = RowIcon.IconButton($"Buy all · {total} SP", RowKind.Confirm, () =>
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
            Ui.Commit(buy, () => $"Spend {total} SP for {nodes} node{(nodes == 1 ? "" : "s")} on the list");
            Ui.SetEnabled(buy, shortBy == 0);
            Ui.TapTip(buy, b => InspectCard.Explain(b, null, "Buy all", $"{total} SP · you have {h.SkillPoints}", shortBy > 0 ? Palette.Bad : Palette.Gold,
                "Buys every node on the list in order, all or nothing.",
                shortBy > 0 ? new[] { $"Short {shortBy} SP: take something off the list or earn more (1 SP a level, clutch plays, finds)." } : Enumerable.Empty<string>()), acts: true);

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
                var label = Ui.Caption($"{name} · {g.Nodes.Count} node{(g.Nodes.Count == 1 ? "" : "s")} · {cost} SP", row, target.Equals(selected) ? "gold" : null);
                label.style.whiteSpace = WhiteSpace.NoWrap;
                label.style.flexGrow = 1; label.style.flexShrink = 1; label.style.minWidth = 0;
                Ui.Marquee(label);
                label.AddManipulator(new Clickable(() => select(target)));
                Ui.TapTip(label, b => InspectCard.Explain(b, null, name, $"{g.Nodes.Count} node{(g.Nodes.Count == 1 ? "" : "s")} · {cost} SP", Palette.Gold,
                    "On the list with the route to it. Tap to read it again on the board.",
                    g.Nodes.Where(p => !p.Equals(target)).Select(p => "On the way: " + NodeName(board.Node(p)))), acts: true);
                var x = RowIcon.IconButton("", RowKind.Close, () =>
                {
                    cart.Remove(board, owned, target);
                    Done(Result.Success($"{name} taken off the list"), false, "ui.select");
                }, "btn--small", row, false);
                x.name = "hex-cart-remove";
                Ui.TapTip(x, b => InspectCard.Explain(b, null, "Take off the list", name, Palette.TextDim,
                    "Removes this node and its route; later picks re-route so the list still connects.", Enumerable.Empty<string>()), acts: true);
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
                $"Lv {Progression.Level(x)} · {x.SkillPoints} SP", Palette.Gold, null, Enumerable.Empty<string>());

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
            var name = Ui.Heading($"{NameOf(h)} · Lv {Progression.Level(h)}", who);
            name.name = "hex-hero-name";
            name.style.whiteSpace = WhiteSpace.NoWrap;
            Ui.Marquee(name);
            var pointsLine = RowIcon.Line("cur-skill-points", who);
            var points = Ui.Caption($"{h.SkillPoints} skill point{(h.SkillPoints == 1 ? "" : "s")}", pointsLine, h.SkillPoints > 0 ? "gold" : "dim");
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
                var respec = RowIcon.IconButton("Respec", RowKind.Station, () => App.Router.Push(new RespecScreen()), "btn--small", top, false, Art.UiIcon("hub-respec"));
                respec.name = "hex-respec";
                respec.style.marginLeft = Space.S16;
                Ui.TapTip(respec, "skill-points", acts: true);
            }
            var have = StatLine(board.StatTotals(owned));
            int bought = SkillHexProgress.Refundable(C, h).Count;
            Ui.Caption($"Owns {owned.Count} node{(owned.Count == 1 ? "" : "s")} ({bought} bought){(string.IsNullOrEmpty(have) ? "" : " · " + have)} · earn 1 a level", head, "dim");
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
            Ui.Para($"First lesson free — the {hero} takes this Talents node at no skill point cost, and it goes onto the battle bar" + (plan.Slot >= 0 ? $", slot {plan.Slot + 1}." : "."), card, "gold");
            var btn = RowIcon.IconButton("Learn", RowKind.Confirm, () => Done(Training.Teach(C, S)), "btn--primary", Ui.Actions(card));
            btn.name = CampTips.CraftButton;
        }

        /// <summary>What the shown node is, the route to it (SP, stats, abilities) and, for the tapped node, Add to list
        /// (or Remove when it is already on the list).</summary>
        private void Detail(SkillHexBoard board, HeroSave h, IReadOnlyCollection<(int Q, int R)> owned, SkillHexCart cart, (int Q, int R)? pt,
            List<(int Q, int R)> route, VisualElement w, VisualElement foot)
        {
            if (!pt.HasValue)
            {
                Ui.Para("Tap a node to see the cheapest route to it, then Add to list and Buy all.", w, "dim");
                return;
            }
            var node = board.Node(pt.Value);
            bool isAbility = node != null && node.Kind == SkillHexNodeKind.Ability && C.TryAbility(node.Ability) != null;
            // GG-T1803: an ability node explains the whole skill with the battle's own card; the card carries the name.
            if (isAbility) InspectCard.Ability(w, C.TryAbility(node.Ability), null, C.TryClass(h.ClassId));
            else Ui.Heading(NodeName(node), w).style.whiteSpace = WhiteSpace.NoWrap; // GG-T2813: one line, the shared Marquee scrolls any overflow
            if (node != null && node.Kind == SkillHexNodeKind.Passive) Explain(node, w);
            else if (node != null && node.Kind == SkillHexNodeKind.Open) Ui.Para("An open slot: it adds nothing, but the trail runs through it to the nodes beyond.", w, "dim");
            if (route == null) { if (node == null || node.Kind != SkillHexNodeKind.Open) Ui.Para("Can't reach that.", w, "dim"); return; }
            if (route.Count == 0) { Ui.Para("Owned", w, "good").name = "hex-owned"; return; }

            var group = cart.GroupOf(pt.Value);
            if (group != null && !group.Target.Equals(pt.Value))
                Ui.Para("On the list, on the way to " + NodeName(board.Node(group.Target)) + ".", w, "gold").name = "hex-cart-onway";
            int cost = board.SpCost(route, owned);
            Ui.Para($"Route: {route.Count} node{(route.Count == 1 ? "" : "s")} · {cost} SP (you have {h.SkillPoints})", w, h.SkillPoints >= cost ? null : "bad").name = "hex-route-cost";
            var gains = StatLine(board.StatTotals(route));
            if (gains.Length > 0) Ui.Para("Stats: " + gains, w, "gold").name = "hex-route-stats";
            var abilities = board.OwnedAbilities(route).Select(id => C.TryAbility(id)?.Name ?? id).ToList();
            if (abilities.Count > 0) Ui.Para("Learns: " + string.Join(", ", abilities), w, "good").name = "hex-route-abilities";

            bool isSelected = pt.Equals(selected);
            Ui.El("grow", foot);
            var target = pt.Value;
            string toName = NodeName(node);
            // GG-T2871: the foot plans, the tray's Buy all spends. Neither spends SP, so neither is a commit.
            if (group != null)
            {
                string groupName = NodeName(board.Node(group.Target));
                var remove = RowIcon.IconButton("Remove", RowKind.Close, () =>
                {
                    cart.Remove(board, owned, target);
                    Done(Result.Success($"{groupName} taken off the list"), false, "ui.select");
                }, "btn--small", foot, false);
                remove.name = "hex-cart-take";
                Ui.SetEnabled(remove, isSelected);
                Ui.TapTip(remove, b => InspectCard.Explain(b, null, "Remove", groupName, Palette.TextDim,
                    $"Takes {groupName} and its route ({group.Nodes.Count} node{(group.Nodes.Count == 1 ? "" : "s")}) off the list; later picks re-route so the list still connects.",
                    Enumerable.Empty<string>()), acts: true);
                return;
            }
            var add = RowIcon.IconButton($"Add to list · {cost} SP", RowKind.Confirm, () =>
            {
                var r = cart.Add(board, owned, target);
                if (r.Ok)
                {
                    var on = cart.GroupOf(target)?.Nodes.Where(p => !p.Equals(target)).Select(p => NodeName(board.Node(p)))
                        .GroupBy(n => n).Select(n => n.Count() > 1 ? $"{n.Key} ×{n.Count()}" : n.Key).ToList();
                    r = Result.Success(on == null || on.Count == 0 ? $"{toName} added to the list" : $"{toName} added, with {string.Join(", ", on)} on the way");
                }
                Done(r, false, "ui.select");
            }, "btn--primary btn--small", foot, false);
            add.name = "hex-cart-add";
            Ui.SetEnabled(add, isSelected);
            Ui.TapTip(add, b => InspectCard.Explain(b, null, "Add to list", $"{route.Count} node{(route.Count == 1 ? "" : "s")} · {cost} SP", Palette.Gold,
                $"Plans {toName} with the cheapest route to it. Nothing is spent until Buy all.",
                route.Where(p => !p.Equals(target)).Select(p => "On the way: " + NodeName(board.Node(p)))), acts: true);
        }

        /// <summary>A passive node's stats, one per line with what each does (GG-T1803).</summary>
        private void Explain(SkillHexNodeDef n, VisualElement w)
        {
            Ui.Para("A passive: it permanently raises these stats while owned.", w, "dim");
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
            if (n == null) return "Empty";
            switch (n.Kind)
            {
                case SkillHexNodeKind.Ability: return C.TryAbility(n.Ability)?.Name ?? n.Ability;
                case SkillHexNodeKind.Passive: return "Passive · " + StatLine(n.Stats ?? new Dictionary<string, int>());
                default: return "Open slot";
            }
        }

        private static string StatLine(Dictionary<string, int> totals) =>
            string.Join(" · ", totals.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key} {(kv.Value >= 0 ? "+" : "")}{kv.Value}"));
    }
}
