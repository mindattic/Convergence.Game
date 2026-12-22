using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3239: slime acid. Corroded cuts the bearer's weapon blows, never runs out, gets a stack worse as each of the
    /// bearer's own turns ends (after one turn's grace), and comes off to a Whetstone supporter, a cleanse or the item.</summary>
    public class CorrosionTests
    {
        private static BuffInstance Stack(BuffDef d, bool fresh = false) => new BuffInstance { Def = d, Remaining = d.Duration, Fresh = fresh };

        [Test]
        public void The_acid_content_validates_and_its_answers_exist()
        {
            var problems = ContentLoader.Validate(Real).Where(p => p.Contains("corroded") || p.Contains("slime03") || p.Contains("whetstone") || p.Contains("acid_spit")).ToList();
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
            var acid = Real.Buff("corroded");
            Assert.That(acid.WeaponDebuff, Is.True, "the Whetstone passive strips it");
            var slime = Real.Classes["slime03"];
            Assert.That(slime.OnHitBuff, Is.EqualTo("corroded"));
            Assert.That(slime.ChargeAbility, Is.EqualTo("charge_acid_spit"));
            var item = Real.Items["cons_pocket_whetstone"];
            Assert.That(item.SoldByVendor, Is.True);
            Assert.That(Real.TryAbility(item.OnUseAbility).RemovesBuff, Is.EqualTo("corroded"));
        }

        [Test]
        public void Each_stack_blunts_the_blow_and_never_past_nothing()
        {
            var acid = Real.Buff("corroded");
            var u = new Unit { Def = Real.Classes["knight"], Team = Team.Hero };
            float last = Formulas.PhysicalDealtMultiplier(u);
            Assert.That(last, Is.EqualTo(1f));
            for (int i = 0; i < acid.MaxStacks; i++)
            {
                u.Buffs.Add(Stack(acid));
                float now = Formulas.PhysicalDealtMultiplier(u);
                Assert.That(now, Is.LessThan(last).And.GreaterThan(0f));
                last = now;
            }
            Assert.That(Corrosion.Stacks(u), Is.EqualTo(acid.MaxStacks));
        }

        [Test]
        public void Left_alone_it_deepens_to_its_cap_and_never_wears_off()
        {
            var (s, _) = Battle(Real, Stage(("mannequin", 0, 0)), ("knight", 5, 7), ("cleric", 0, 7));
            var knight = Hero(s, "knight");
            var acid = Real.Buff("corroded");
            knight.Buffs.Add(Stack(acid, fresh: true));
            int most = 1;
            for (int i = 0; i < 60 && !s.IsOver && knight.Alive; i++)
            {
                Turn(s, new ForfeitTurnForAbilityCurrencyCommand());
                int now = Corrosion.Stacks(knight);
                Assert.That(now, Is.GreaterThanOrEqualTo(most).And.LessThanOrEqualTo(acid.MaxStacks));
                most = now;
            }
            Assert.That(most, Is.EqualTo(acid.MaxStacks));
        }
    }
}
