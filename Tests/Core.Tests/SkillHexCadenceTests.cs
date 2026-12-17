using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T2884: BIBLE 25.6.7's cadence rule (a new ability at least every 4 levels, Lv 1-40) re-checked at the
    /// shipped prices (passive 4, ability 10) and income (reaching level L pays L). Each class walks from its Start path,
    /// always buying the cheapest route to any ability it doesn't know yet (the best case the board allows; the bots'
    /// value-weighted picks, measured by tools/skillhex/cadence.py, can run a level or two behind it).</summary>
    public class SkillHexCadenceTests
    {
        private const int MaxLevel = 40;
        private const int MaxGap = 4;

        /// <summary>Levels at which a class gains each new ability, Lv 1 first (its Start path's abilities).</summary>
        private static List<int> NewAbilityLevels(SkillHexBoard board, string classId)
        {
            var owned = new HashSet<(int Q, int R)>(board.StartOf(classId));
            var levels = new List<int> { 1 };
            int sp = 0;
            for (int level = 2; level <= MaxLevel; level++)
            {
                sp += Formulas.SkillPointsForLevel(level);
                while (true)
                {
                    var (cost, route) = CheapestAbility(board, owned);
                    if (route == null || cost > sp) break;
                    sp -= cost;
                    foreach (var pt in route) owned.Add(pt);
                    levels.Add(level);
                }
            }
            return levels;
        }

        /// <summary>The cheapest route (by price) from what is owned to any unowned ability node.</summary>
        private static (int Cost, List<(int Q, int R)> Route) CheapestAbility(SkillHexBoard board, HashSet<(int Q, int R)> owned)
        {
            var dist = new Dictionary<(int, int), int>();
            var prev = new Dictionary<(int, int), (int, int)>();
            var open = new SortedSet<(int D, int Q, int R)>();
            foreach (var pt in owned) { dist[pt] = 0; open.Add((0, pt.Q, pt.R)); }
            while (open.Count > 0)
            {
                var cur = open.Min;
                open.Remove(cur);
                var at = (cur.Q, cur.R);
                if (!owned.Contains(at) && board.Node(at).Kind == SkillHexNodeKind.Ability)
                {
                    var route = new List<(int Q, int R)>();
                    for (var p = at; !owned.Contains(p); p = prev[p]) route.Add(p);
                    return (cur.D, route);
                }
                foreach (var nb in board.Neighbors(at))
                {
                    if (owned.Contains(nb) || !board.IsTakeable(nb)) continue;
                    int d = cur.D + board.Price(nb);
                    if (dist.TryGetValue(nb, out var old))
                    {
                        if (d >= old) continue;
                        open.Remove((old, nb.Q, nb.R));
                    }
                    dist[nb] = d;
                    prev[nb] = at;
                    open.Add((d, nb.Q, nb.R));
                }
            }
            return (0, null);
        }

        [Test]
        public void Every_class_gains_a_new_ability_at_least_every_four_levels_at_the_shipped_prices()
        {
            var board = new SkillHexBoard(Real.SkillHex);
            var heroes = Real.SkillHex.Heroes.Where(h => !string.IsNullOrEmpty(h.Class) && h.Start.Count > 0).ToList();
            Assert.That(heroes, Is.Not.Empty);

            var flagged = new List<string>();
            foreach (var h in heroes)
            {
                var levels = NewAbilityLevels(board, h.Class);
                var marks = levels.Distinct().OrderBy(l => l).ToList();
                marks.Add(MaxLevel); // the end of the walk: the last ability must not be followed by a long dry spell
                for (int i = 1; i < marks.Count; i++)
                    if (marks[i] - marks[i - 1] > MaxGap)
                        flagged.Add($"{h.Class}: Lv {marks[i - 1]} to {(i == marks.Count - 1 && marks[i] == MaxLevel && !levels.Contains(MaxLevel) ? "Lv 40, nothing new" : "Lv " + marks[i])}");
            }
            Assert.That(flagged, Is.Empty, string.Join("; ", flagged));
        }
    }
}
