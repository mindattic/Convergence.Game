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
    }
}
