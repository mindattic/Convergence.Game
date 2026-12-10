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
    /// to it and the panel under the board explains it, with Buy route (<see cref="SkillHexProgress.BuyRoute"/>, joining the
    /// board first, free, when the hero has not yet). Back returns to wherever it was pushed from. Keeps the id "talents" so
    /// `-start talents` and the harness's goto land here. During onboarding step 7 the guided first skill heads the board.
    /// </summary>
    public class SkillHexScreen : HubPage
    {
        /// <summary>The board's floor in design px: on the shortest stages the detail window gives way first (GG-T1113).</summary>
        private const float BoardMinHeight = 280f;
        /// <summary>The detail window's floor in design px: room for the node's name and the pinned Buy route row (GG-T1113).</summary>
        private const float DetailMinHeight = 150f;
        private readonly PanZoomState zoom = new PanZoomState();
        private (int Q, int R)? selected;
        internal string HeroId;

        /// <param name="boardNode">Opens with this node tapped, its route previewed and Buy route ready (GG-T1404: a Learn button's next ability).</param>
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

            var detail = Ui.DetailPanel(body, "hex-detail");
            var detailWindow = body.Q("hex-detail");
            detailWindow.style.minHeight = DetailMinHeight; // GG-T1113
            detailWindow.style.overflow = Overflow.Hidden;
            var scroll = detailWindow.Q<ScrollView>();
            if (scroll != null) { scroll.style.flexGrow = 1; scroll.style.flexShrink = 1; scroll.style.minHeight = 0; }
            // The Buy route row sits under the scroll, outside it, so a long route never scrolls it off the stage.
            var foot = Ui.El("kit-footer", detailWindow);
            foot.name = "hex-foot";
            foot.style.flexShrink = 0;
            void Show((int Q, int R)? pt)
            {
                detail.Clear();
                foot.Clear();
                var route = pt.HasValue ? board.CheapestRoute(owned, pt.Value) : null;
                view.SetPreview(route);
                Detail(board, h, owned, pt, route, detail, foot);
                foot.style.display = foot.childCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            view.HoverChanged += pt =>
            {
                var at = pt ?? selected;
                view.SetPreview(at.HasValue ? board.CheapestRoute(owned, at.Value) : null);
            };
            // GG-T1971: select, then confirm with Buy route.
            view.Tapped += pt =>
            {
                if (!pt.Equals(selected)) GameApp.I?.Audio?.Sfx("ui.select");
                selected = pt;
                view.SetSelected(pt);
                Show(pt);
            };
            Show(selected);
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

        /// <summary>What the shown node is, the route to it (SP, stats, abilities) and, for the tapped node, Buy route.</summary>
        private void Detail(SkillHexBoard board, HeroSave h, IReadOnlyCollection<(int Q, int R)> owned, (int Q, int R)? pt,
            List<(int Q, int R)> route, VisualElement w, VisualElement foot)
        {
            if (!pt.HasValue)
            {
                Ui.Para("Tap a node to see the cheapest route to it, then tap Buy route.", w, "dim");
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

            int cost = board.SpCost(route, owned);
            Ui.Para($"Route: {route.Count} node{(route.Count == 1 ? "" : "s")} · {cost} SP (you have {h.SkillPoints})", w, h.SkillPoints >= cost ? null : "bad").name = "hex-route-cost";
            var gains = StatLine(board.StatTotals(route));
            if (gains.Length > 0) Ui.Para("Stats: " + gains, w, "gold").name = "hex-route-stats";
            var abilities = board.OwnedAbilities(route).Select(id => C.TryAbility(id)?.Name ?? id).ToList();
            if (abilities.Count > 0) Ui.Para("Learns: " + string.Join(", ", abilities), w, "good").name = "hex-route-abilities";

            bool isSelected = pt.Equals(selected);
            Ui.El("grow", foot);
            var target = pt.Value;
            var buy = RowIcon.IconButton($"Buy route · {cost} SP", RowKind.Confirm, () =>
            {
                if (h.HexNodes == null || h.HexNodes.Count == 0)
                {
                    var j = SkillHexProgress.Join(C, h);
                    if (!j.Ok) { Done(j); return; }
                    App.Persist(); // GG-T2576: the join is kept even if the route buy below fails
                }
                Done(SkillHexProgress.BuyRoute(C, h, target));
            }, "btn--primary btn--small", foot);
            buy.name = "hex-buy";
            // GG-T2852: a commit — the OK bar says the whole route's SP before it is spent.
            string toName = NodeName(node);
            Ui.Commit(buy, () => $"Spend {cost} SP for {route.Count} node{(route.Count == 1 ? "" : "s")} to {toName}");
            Ui.SetEnabled(buy, isSelected && h.SkillPoints >= cost);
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
