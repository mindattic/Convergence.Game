using System.Linq;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T2857: skill-point income pays L for reaching level L, board nodes cost more than 1 SP, and save v41 tops
    /// an older save's heroes up by the income they missed and reprices the nodes they bought.</summary>
    public class SkillPointIncomeTests
    {
        private static ContentDb Real => TestKit.Real;

        [Test]
        public void Reaching_level_L_pays_L_with_no_milestone_bonus()
        {
            Assert.That(Formulas.SkillPointsForLevelUp(1, 2), Is.EqualTo(2));
            Assert.That(Formulas.SkillPointsForLevelUp(4, 5), Is.EqualTo(5));
            Assert.That(Formulas.SkillPointsForLevelUp(1, 10), Is.EqualTo(54));
            Assert.That(Formulas.SkillPointsForLevelUp(1, 40), Is.EqualTo(819));
            Assert.That(Formulas.SkillPointsForLevelUp(1, 20) + Formulas.SkillPointsForLevelUp(20, 40), Is.EqualTo(819), "a jump pays every level crossed");
            Assert.That(Formulas.SkillPointsForLevelUp(5, 5), Is.EqualTo(0));
        }

        [Test]
        public void Board_nodes_cost_more_than_1_and_abilities_more_than_passives()
        {
            var costs = SkillHexProgress.Board(Real).Costs;
            Assert.That(costs.Passive, Is.GreaterThan(1));
            Assert.That(costs.Ability, Is.GreaterThan(costs.Passive));
            Assert.That(costs.PlannerPassThroughAbility, Is.GreaterThan(costs.Ability));
            var board = SkillHexProgress.Board(Real);
            int all = Real.SkillHex.Nodes.Sum(n => board.Price((n.Q, n.R)));
            Assert.That(all, Is.GreaterThan(2 * Formulas.SkillPointsForLevelUp(1, 40)), "a level-40 hero can't buy the whole board");
        }

        [Test]
        public void A_v40_hero_gets_the_missed_income_once_and_pays_the_new_price_for_bought_nodes()
        {
            var s = new SaveData { Version = 40 };
            var h = new HeroSave { ClassId = "not_a_board_class", TotalXp = Formulas.TotalXpForLevel(10), SkillPoints = 3 };
            s.Roster.Add(h);
            var m = SaveMigrations.Migrate(SaveFiles.Deserialize(SaveFiles.Serialize(s)), Real);
            int expected = 3 + Formulas.SkillPointsForLevelUp(1, 10) - SaveMigrations.LegacySkillPointsForLevelUp(1, 10);
            Assert.That(m.Version, Is.EqualTo(SaveData.CurrentVersion));
            Assert.That(m.Roster[0].SkillPoints, Is.EqualTo(expected));
            var again = SaveMigrations.Migrate(SaveFiles.Deserialize(SaveFiles.Serialize(m)), Real);
            Assert.That(again.Roster[0].SkillPoints, Is.EqualTo(expected), "idempotent");
        }

        [Test]
        public void Repricing_charges_the_difference_for_bought_nodes_and_never_goes_below_0()
        {
            var s = Progression.NewGame(Real, "Reprice");
            var h = s.Hero(s.Party[0]);
            var board = SkillHexProgress.Board(Real);
            SkillHexProgress.Join(Real, h);
            var pt = board.Frontier(SkillHexProgress.Owned(h).Nodes).First();
            h.SkillPoints = board.Price(pt);
            Assume.That(SkillHexProgress.Buy(Real, h, pt).Ok, Is.True);
            h.SkillPoints = 100;
            SaveMigrations.RepriceBoardNodes(s, Real);
            Assert.That(h.SkillPoints, Is.EqualTo(100 - (board.Price(pt) - SaveMigrations.LegacyNodePrice)));
            h.SkillPoints = 0;
            SaveMigrations.RepriceBoardNodes(s, Real);
            Assert.That(h.SkillPoints, Is.EqualTo(0));
        }
    }
}
