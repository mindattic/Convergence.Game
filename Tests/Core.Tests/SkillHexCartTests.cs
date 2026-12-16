using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T2861: the skill hexagon's shopping list (<see cref="SkillHexCart"/>) and its checkout
    /// (<see cref="SkillHexProgress.BuyPlan"/>) on a small hand-built radius-2 board (passives 1 SP, abilities 2).</summary>
    public class SkillHexCartTests
    {
        private static readonly (int Q, int R)[] StartPath = { (-2, 0), (-2, 1), (-1, 0) };
        private static readonly (int Q, int R) Far = (2, 0);

        private static ContentDb Db()
        {
            var def = new SkillHexDef
            {
                Version = 1, Radius = 2,
                Costs = new SkillHexCostsDef { Passive = 1, Ability = 2, PlannerPassThroughAbility = 4 },
            };
            for (int q = -2; q <= 2; q++)
                for (int r = -2; r <= 2; r++)
                {
                    if (!SkillHexDef.OnLattice(q, r, 2)) continue;
                    var n = new SkillHexNodeDef { Q = q, R = r };
                    if (SkillHexDef.IsSlot(q, r)) { n.Kind = SkillHexNodeKind.Ability; n.Ability = $"a{q}_{r}"; }
                    else { n.Kind = SkillHexNodeKind.Passive; n.Stats = new Dictionary<string, int> { ["VIT"] = 1 }; }
                    def.Nodes.Add(n);
                }
            var hero = new SkillHexHeroDef { Class = "tester", Status = SkillHexHeroStatus.Placed };
            foreach (var pt in StartPath) hero.Start.Add(new[] { pt.Q, pt.R });
            def.Heroes.Add(hero);
            return new ContentDb { SkillHex = def };
        }

        private static HeroSave Joined(ContentDb db, int sp)
        {
            var h = new HeroSave { ClassId = "tester", SkillPoints = sp };
            Assert.That(SkillHexProgress.Join(db, h).Ok, Is.True);
            return h;
        }

        private static IReadOnlyCollection<(int Q, int R)> Owned(HeroSave h) => SkillHexProgress.Owned(h).Nodes;

        /// <summary>A takeable node next to <paramref name="pt"/> that is neither owned nor on the list.</summary>
        private static (int Q, int R) FreeNeighbour(SkillHexBoard board, IReadOnlyCollection<(int Q, int R)> owned, SkillHexCart cart, (int Q, int R) pt) =>
            board.Neighbors(pt).First(nb => board.IsTakeable(nb) && !owned.Contains(nb) && !cart.Contains(nb) && !board.Neighbors(nb).Any(owned.Contains));

        [Test]
        public void Adding_an_unconnected_node_brings_its_cheapest_route_as_one_group()
        {
            var db = Db();
            var board = SkillHexProgress.Board(db);
            var owned = Owned(Joined(db, 0));
            var cart = new SkillHexCart();

            var r = cart.Add(db, board, owned, Far);
            Assert.That(r.Ok, Is.True, r.Message);
            Assert.That(cart.Count, Is.EqualTo(1));
            var g = cart.Groups[0];
            Assert.That(g.Target, Is.EqualTo(Far));
            Assert.That(g.Nodes.Count, Is.GreaterThan(1), "the far node needs a route");
            Assert.That(g.Nodes.Last(), Is.EqualTo(Far), "the route ends at the node asked for");
            Assert.That(cart.Plan(), Is.EqualTo(g.Nodes));
            Assert.That(cart.Valid(board, owned), Is.True);
            Assert.That(cart.IsTarget(Far), Is.True);
            Assert.That(cart.IsTarget(g.Nodes[0]), Is.False, "a pass-through node is planned, not asked for");
            Assert.That(cart.Contains(g.Nodes[0]), Is.True);
            Assert.That(cart.Cost(board, owned), Is.EqualTo(g.Nodes.Sum(board.Price)));
            Assert.That(SkillHexCart.Cost(board, g), Is.EqualTo(cart.Cost(board, owned)));
        }

        [Test]
        public void Adding_an_owned_planned_or_unreachable_node_changes_nothing()
        {
            var db = Db();
            var board = SkillHexProgress.Board(db);
            var owned = Owned(Joined(db, 0));
            var cart = new SkillHexCart();
            Assert.That(cart.Add(db, board, owned, (-1, 0)).Ok, Is.False, "already owned");
            Assert.That(cart.Add(db, board, owned, (5, 5)).Ok, Is.False, "off the board");
            Assert.That(cart.IsEmpty, Is.True);

            Assert.That(cart.Add(db, board, owned, Far).Ok, Is.True);
            var plan = cart.Plan();
            Assert.That(cart.Add(db, board, owned, Far).Ok, Is.False, "already on the list");
            Assert.That(cart.Add(db, board, owned, plan[0]).Ok, Is.False, "a planned pass-through node is already on the list");
            Assert.That(cart.Plan(), Is.EqualTo(plan));
        }

        [Test]
        public void A_later_group_connects_through_what_the_list_already_plans()
        {
            var db = Db();
            var board = SkillHexProgress.Board(db);
            var owned = Owned(Joined(db, 0));
            var cart = new SkillHexCart();
            Assert.That(cart.Add(db, board, owned, Far).Ok, Is.True);
            var next = FreeNeighbour(board, owned, cart, Far);

            Assert.That(cart.Add(db, board, owned, next).Ok, Is.True);
            Assert.That(cart.Count, Is.EqualTo(2));
            Assert.That(cart.Groups[1].Nodes, Is.EqualTo(new[] { next }), "next to a planned node: no extra route");
            Assert.That(cart.Plan().Distinct().Count(), Is.EqualTo(cart.Plan().Count), "no node planned twice");
            Assert.That(cart.Valid(board, owned), Is.True);
            Assert.That(cart.Cost(board, owned), Is.EqualTo(cart.Plan().Sum(board.Price)));
        }

        [Test]
        public void Removing_a_group_reroutes_the_groups_that_leaned_on_it()
        {
            var db = Db();
            var board = SkillHexProgress.Board(db);
            var owned = Owned(Joined(db, 0));
            var cart = new SkillHexCart();
            Assert.That(cart.Add(db, board, owned, Far).Ok, Is.True);
            var next = FreeNeighbour(board, owned, cart, Far);
            Assert.That(cart.Add(db, board, owned, next).Ok, Is.True);

            Assert.That(cart.Remove(board, owned, Far), Is.True);
            Assert.That(cart.Count, Is.EqualTo(1));
            var g = cart.Groups[0];
            Assert.That(g.Target, Is.EqualTo(next));
            Assert.That(g.Nodes.Count, Is.GreaterThan(1), "it now brings its own route from what is owned");
            Assert.That(g.Nodes.Last(), Is.EqualTo(next));
            Assert.That(cart.Valid(board, owned), Is.True);
            Assert.That(cart.Remove(board, owned, Far), Is.False, "no longer on the list");
        }

        [Test]
        public void Removing_a_pass_through_node_takes_off_its_whole_group_and_Clear_empties_the_list()
        {
            var db = Db();
            var board = SkillHexProgress.Board(db);
            var owned = Owned(Joined(db, 0));
            var cart = new SkillHexCart();
            Assert.That(cart.Add(db, board, owned, Far).Ok, Is.True);
            var via = cart.Plan()[0];
            Assert.That(cart.Remove(board, owned, via), Is.True);
            Assert.That(cart.IsEmpty, Is.True);

            Assert.That(cart.Add(db, board, owned, Far).Ok, Is.True);
            cart.Clear();
            Assert.That(cart.IsEmpty, Is.True);
            Assert.That(cart.Cost(board, owned), Is.EqualTo(0));
        }

        [Test]
        public void Shortfall_is_what_the_hero_lacks_for_the_whole_list()
        {
            var db = Db();
            var board = SkillHexProgress.Board(db);
            var owned = Owned(Joined(db, 0));
            var cart = new SkillHexCart();
            Assert.That(cart.Add(db, board, owned, Far).Ok, Is.True);
            int cost = cart.Cost(board, owned);
            Assert.That(cost, Is.GreaterThanOrEqualTo(3), "three steps at 1 SP or more");
            Assert.That(cart.Shortfall(board, owned, cost - 2), Is.EqualTo(2));
            Assert.That(cart.Shortfall(board, owned, cost), Is.EqualTo(0));
            Assert.That(cart.Shortfall(board, owned, cost + 5), Is.EqualTo(0));
        }

        [Test]
        public void Reroute_drops_a_target_that_is_now_owned()
        {
            var db = Db();
            var board = SkillHexProgress.Board(db);
            var h = Joined(db, 100);
            var cart = new SkillHexCart();
            Assert.That(cart.Add(db, board, Owned(h), Far).Ok, Is.True);
            var next = FreeNeighbour(board, Owned(h), cart, Far);
            Assert.That(cart.Add(db, board, Owned(h), next).Ok, Is.True);

            Assert.That(SkillHexProgress.BuyRoute(db, h, Far).Ok, Is.True);
            cart.Reroute(board, Owned(h));
            Assert.That(cart.Count, Is.EqualTo(1));
            Assert.That(cart.Groups[0].Nodes, Is.EqualTo(new[] { next }));
            Assert.That(cart.Valid(board, Owned(h)), Is.True);
        }

        [Test]
        public void BuyPlan_spends_the_whole_list_in_order()
        {
            var db = Db();
            var board = SkillHexProgress.Board(db);
            var h = Joined(db, 0);
            var cart = new SkillHexCart();
            Assert.That(cart.Add(db, board, Owned(h), Far).Ok, Is.True);
            Assert.That(cart.Add(db, board, Owned(h), FreeNeighbour(board, Owned(h), cart, Far)).Ok, Is.True);
            int cost = cart.Cost(board, Owned(h));
            h.SkillPoints = cost + 1;
            var plan = cart.Plan();

            var r = SkillHexProgress.BuyPlan(db, h, plan);
            Assert.That(r.Ok, Is.True, r.Message);
            Assert.That(h.SkillPoints, Is.EqualTo(1), "exactly the list's cost");
            Assert.That(h.HexNodes, Is.EquivalentTo(StartPath.Concat(plan).Select(SkillHexProgress.Key)));
            var abilities = plan.Select(board.Node).Where(n => n.Kind == SkillHexNodeKind.Ability).Select(n => n.Ability);
            Assert.That(h.Known, Is.SupersetOf(abilities));
            cart.Reroute(board, Owned(h));
            Assert.That(cart.IsEmpty, Is.True, "a bought list empties");
        }

        [Test]
        public void BuyPlan_short_or_out_of_order_changes_nothing()
        {
            var db = Db();
            var board = SkillHexProgress.Board(db);
            var h = Joined(db, 0);
            var cart = new SkillHexCart();
            Assert.That(cart.Add(db, board, Owned(h), Far).Ok, Is.True);
            var plan = cart.Plan();
            int cost = cart.Cost(board, Owned(h));

            h.SkillPoints = cost - 1;
            Assert.That(SkillHexProgress.BuyPlan(db, h, plan).Ok, Is.False, "short of the whole cost");
            Assert.That(h.SkillPoints, Is.EqualTo(cost - 1));
            Assert.That(h.HexNodes, Is.EquivalentTo(StartPath.Select(SkillHexProgress.Key)), "no partial buy");

            h.SkillPoints = cost;
            var backwards = plan.AsEnumerable().Reverse().ToList();
            Assert.That(SkillHexCart.ValidOrder(board, Owned(h), backwards), Is.False);
            Assert.That(SkillHexProgress.BuyPlan(db, h, backwards).Ok, Is.False, "the far end first doesn't connect");
            Assert.That(h.SkillPoints, Is.EqualTo(cost));
            Assert.That(h.HexNodes, Is.EquivalentTo(StartPath.Select(SkillHexProgress.Key)));
            Assert.That(SkillHexProgress.BuyPlan(db, h, new List<(int Q, int R)>()).Ok, Is.False, "empty list");
        }
    }
}
