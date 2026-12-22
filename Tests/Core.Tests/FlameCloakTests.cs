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
    /// <summary>GG-T3296: the flame cloak. A close blow burns its striker, reach never does, and Ice, water or smoke puts the
    /// cloak out for the rest of the battle.</summary>
    public class FlameCloakTests
    {
        /// <summary>An Emberheart on (2,3), the knight at one side and the cleric dropping in on the other.</summary>
        private static (BattleState s, List<BattleEvent> ev) Pincer(System.Action<BattleState> before = null)
        {
            var (s, _) = Battle(Real, Stage(("hellspawn03", 2, 3)), ("knight", 1, 3), ("cleric", 3, 4));
            var foe = s.Units.Single(u => u.Def.Id == "hellspawn03");
            foe.MaxHp = foe.Hp = 5000; // it must outlive the pincer to burn anyone
            before?.Invoke(s);
            return (s, BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "cleric").Id, Path = P((3, 3)) }));
        }

        private static Unit Foe(BattleState s) => s.Units.Single(u => u.Def.Id == "hellspawn03");

        [Test]
        public void The_emberheart_enters_cloaked_and_validates()
        {
            var problems = ContentLoader.Validate(Real).Where(p => p.Contains("flamecloak") || p.Contains("hellspawn03")).ToList();
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
            var (s, _) = Battle(Real, Stage(("hellspawn03", 2, 0)), ("knight", 1, 6));
            Assert.That(FlameCloak.Of(Foe(s)), Is.Not.Null);
        }

        [Test]
        public void A_pincer_burns_each_striker_it_lands_for_once()
        {
            var (s, ev) = Pincer();
            var scorched = ev.OfType<CloakScorchEvent>().Select(e => e.StrikerId).ToList();
            Assert.That(scorched, Is.Not.Empty, string.Join("\n", ev));
            Assert.That(scorched.Distinct().Count(), Is.EqualTo(scorched.Count), "once per striker per action");
            foreach (var id in scorched) Assert.That(s.UnitById(id).HasBuff("burning"), Is.True);
        }

        [Test]
        public void A_scorch_never_takes_the_last_point()
        {
            var cloak = Real.Buff("flamecloak");
            Assert.That(FlameCloak.ScorchDamage(cloak, new Unit { MaxHp = 100, Hp = 100 }), Is.EqualTo(6));
            Assert.That(FlameCloak.ScorchDamage(cloak, new Unit { MaxHp = 100, Hp = 3 }), Is.EqualTo(2));
            Assert.That(FlameCloak.ScorchDamage(cloak, new Unit { MaxHp = 100, Hp = 1 }), Is.EqualTo(0));
        }

        [Test]
        public void Reach_is_never_burned()
        {
            var foe = new Unit { Def = Real.Classes["hellspawn03"], Team = Team.Enemy };
            foe.Buffs.Add(new BuffInstance { Def = Real.Buff("flamecloak"), Remaining = 1 });
            var close = new Unit { Def = new ClassDef { Id = "close", AttackRange = 1 }, Team = Team.Hero };
            var far = new Unit { Def = new ClassDef { Id = "far", AttackRange = 3 }, Team = Team.Hero };
            Assert.That(FlameCloak.Burns(close, foe), Is.True);
            Assert.That(FlameCloak.Burns(far, foe), Is.False);
        }

        [Test]
        public void Ice_water_and_smoke_snuff_it_and_fire_does_not()
        {
            var foe = new Unit { Def = Real.Classes["hellspawn03"], Team = Team.Enemy };
            foe.Buffs.Add(new BuffInstance { Def = Real.Buff("flamecloak"), Remaining = 1 });
            foreach (var id in new[] { "flask_frost_burst", "drench", "undertow", "shadowstep_smoke_veil", "tactician_smoke_signal" })
                Assert.That(FlameCloak.Snuffs(Real.TryAbility(id), foe), Is.True, id);
            foreach (var id in new[] { "flask_fire_burst", "flask_storm_burst" })
                Assert.That(FlameCloak.Snuffs(Real.TryAbility(id), foe), Is.False, id);
        }

        [Test]
        public void A_snuffed_foe_burns_nobody()
        {
            var (_, ev) = Pincer(s => Foe(s).Buffs.RemoveAll(b => b.Def.ScorchShare > 0f));
            Assert.That(ev.OfType<CloakScorchEvent>(), Is.Empty);
        }
    }
}
