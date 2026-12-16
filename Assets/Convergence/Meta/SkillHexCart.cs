using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Meta
{
    /// <summary>GG-T2861: the skill hexagon's shopping list (owner 2026-12-10: "build yourself a little list and pay for it
    /// like it's a shopping cart"). Each entry is a group: a node the player asked for plus the cheapest route that connects
    /// it (<see cref="SkillHexBoard.CheapestRoute"/>) from what the hero owns and what earlier groups already plan. Pure and
    /// unsaved: the screen keeps one per hero for the session. <see cref="Plan"/> is the buy order, every node next to one
    /// owned or planned before it; <see cref="SkillHexProgress.BuyPlan"/> spends it.</summary>
    public sealed class SkillHexCart
    {
        /// <summary>One line of the list: the node asked for and the nodes it takes to get there, in buy order, ending with
        /// <see cref="Target"/>.</summary>
        public sealed class Group
        {
            public (int Q, int R) Target { get; }
            public IReadOnlyList<(int Q, int R)> Nodes { get; }
            public Group((int Q, int R) target, IReadOnlyList<(int Q, int R)> nodes) { Target = target; Nodes = nodes; }
        }

        private List<Group> groups = new List<Group>();

        /// <summary>The list in the order it was built (and is bought).</summary>
        public IReadOnlyList<Group> Groups => groups;
        public int Count => groups.Count;
        public bool IsEmpty => groups.Count == 0;

        /// <summary>Every planned node in buy order.</summary>
        public List<(int Q, int R)> Plan() => groups.SelectMany(g => g.Nodes).ToList();

        /// <summary>Whether <paramref name="pt"/> is on the list, asked for or on the way to one.</summary>
        public bool Contains((int Q, int R) pt) => groups.Any(g => g.Nodes.Contains(pt));

        /// <summary>Whether <paramref name="pt"/> was asked for (a group's target), not only passed through.</summary>
        public bool IsTarget((int Q, int R) pt) => groups.Any(g => g.Target.Equals(pt));

        /// <summary>The group holding <paramref name="pt"/>, or null.</summary>
        public Group GroupOf((int Q, int R) pt) => groups.FirstOrDefault(g => g.Nodes.Contains(pt));

        /// <summary>Adds <paramref name="target"/> with the cheapest route that connects it to what is owned or already
        /// planned, as one group. Fails, changing nothing, when it is owned, already planned or can't be reached.</summary>
        public Result Add(ContentDb c, SkillHexBoard board, IReadOnlyCollection<(int Q, int R)> owned, (int Q, int R) target)
        {
            if (board == null || owned == null) return Result.Fail(c.Ui("result/no-skill-hexagon"));
            if (owned.Contains(target)) return Result.Fail(c.Ui("result/already-owned"));
            if (Contains(target)) return Result.Fail(c.Ui("result/already-on-the-list"));
            var have = new HashSet<(int, int)>(owned);
            have.UnionWith(Plan());
            var route = board.CheapestRoute(have, target, Wanted(target));
            if (route == null || route.Count == 0) return Result.Fail(c.Ui("result/cant-reach-that"));
            groups.Add(new Group(target, route));
            return Result.Success(route.Count == 1 ? c.Ui("result/added-to-the-list") : c.Ui(route.Count == 2 ? "result/added-with-nodes-one" : "result/added-with-nodes", ("n", route.Count - 1)));
        }

        /// <summary>Takes off the group holding <paramref name="pt"/>, then re-routes the groups after it so the list
        /// still connects (<see cref="Reroute"/>). False when the point isn't on the list.</summary>
        public bool Remove(SkillHexBoard board, IReadOnlyCollection<(int Q, int R)> owned, (int Q, int R) pt)
        {
            int at = groups.FindIndex(g => g.Nodes.Contains(pt));
            if (at < 0) return false;
            groups.RemoveAt(at);
            Reroute(board, owned);
            return true;
        }

        public void Clear() => groups.Clear();

        /// <summary>Rebuilds every group's route, in list order, from <paramref name="owned"/> plus the groups before it:
        /// after a removal, a purchase or a respec. A target now owned or unreachable drops off.</summary>
        public void Reroute(SkillHexBoard board, IReadOnlyCollection<(int Q, int R)> owned)
        {
            if (board == null || owned == null) { groups.Clear(); return; }
            var have = new HashSet<(int, int)>(owned);
            var kept = new List<Group>();
            var targets = groups.Select(g => g.Target).ToList();
            foreach (var t in targets)
            {
                if (have.Contains(t)) continue;
                var route = board.CheapestRoute(have, t, targets);
                if (route == null || route.Count == 0) continue;
                kept.Add(new Group(t, route));
                have.UnionWith(route);
            }
            groups = kept;
        }

        /// <summary>SP for one group (its nodes are planned by no earlier group, so each costs its board price).</summary>
        public static int Cost(SkillHexBoard board, Group g) => g == null || board == null ? 0 : g.Nodes.Sum(board.Price);

        /// <summary>SP for the whole list: every planned node at <see cref="SkillHexBoard.Price"/>, any owned since free.</summary>
        public int Cost(SkillHexBoard board, IReadOnlyCollection<(int Q, int R)> owned) =>
            board == null ? 0 : board.SpCost(Plan(), owned);

        /// <summary>SP the hero is short of paying for the whole list, 0 when it can.</summary>
        public int Shortfall(SkillHexBoard board, IReadOnlyCollection<(int Q, int R)> owned, int skillPoints) =>
            System.Math.Max(0, Cost(board, owned) - skillPoints);

        /// <summary>Whether the plan can be bought in order: no repeats, nothing already owned, each node takeable and next
        /// to one owned or planned before it.</summary>
        public bool Valid(SkillHexBoard board, IReadOnlyCollection<(int Q, int R)> owned) => ValidOrder(board, owned, Plan());

        /// <summary>Whether <paramref name="plan"/> can be bought node by node in that order from <paramref name="owned"/>.</summary>
        public static bool ValidOrder(SkillHexBoard board, IReadOnlyCollection<(int Q, int R)> owned, IEnumerable<(int Q, int R)> plan)
        {
            if (board == null || owned == null || plan == null || owned.Count == 0) return false;
            var have = new HashSet<(int, int)>(owned);
            foreach (var pt in plan)
            {
                if (!board.CanTake(have, pt)) return false;
                have.Add(pt);
            }
            return true;
        }

        private List<(int Q, int R)> Wanted((int Q, int R) target)
        {
            var w = groups.Select(g => g.Target).ToList();
            w.Add(target);
            return w;
        }
    }
}
