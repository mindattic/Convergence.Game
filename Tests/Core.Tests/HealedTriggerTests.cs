using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3860: "Reactive: when it receives healing", and what a backdrop's life data may hold (GG-T3858).</summary>
    public class HealedTriggerTests
    {
        private static ContentDb Db()
        {
            var db = Mini();
            db.Classes["wolf"].MoveRange = 0;
            db.Abilities["mend"] = new AbilityDef
            {
                Id = "mend", Name = "Mend", Kind = AbilityKind.Passive,
                Trigger = new TriggerDef { On = TriggerOn.TurnStart, Effects = { new TriggerEffect { Kind = TriggerEffectKind.Heal, Amount = 0.1f } } },
            };
            db.Abilities["answer"] = new AbilityDef
            {
                Id = "answer", Name = "Answer", Kind = AbilityKind.Reactive,
                Trigger = new TriggerDef { On = TriggerOn.OnHealed, Cooldown = 99, Effects = { new TriggerEffect { Kind = TriggerEffectKind.Heal, Amount = 0.05f } } },
            };
            return db;
        }

        private static (Unit knight, List<BattleEvent> ev) Play(bool hurt)
        {
            var setup = new BattleSetup { Stage = Stage(("wolf", 0, 0)), Seed = 3, UnlockedSlots = 2 };
            setup.Party.Add(new HeroSpec { ClassId = "knight", Start = new Coord(5, 7), Passives = { "mend", "answer" } });
            var ev = new List<BattleEvent>();
            var s = BattleEngine.Create(Db(), setup, ev);
            var k = Hero(s, "knight");
            if (hurt) k.Hp = 1;
            ev.Clear();
            for (int i = 0; i < 3 && !s.IsOver; i++) ev.AddRange(BattleEngine.Apply(s, new ForfeitTurnForAbilityCurrencyCommand()));
            return (k, ev);
        }

        [Test]
        public void Healing_that_lands_sets_it_off_once_until_it_has_rested()
        {
            var (k, ev) = Play(hurt: true);
            Assert.That(ev.OfType<TriggeredEvent>().Count(t => t.UnitId == k.Id && t.On == TriggerOn.OnHealed), Is.EqualTo(1));
        }

        [Test]
        public void Healing_a_full_hero_is_no_healing()
        {
            var (_, ev) = Play(hurt: false);
            Assert.That(ev.OfType<TriggeredEvent>().Any(t => t.On == TriggerOn.OnHealed), Is.False);
        }

        [Test]
        public void Life_data_out_of_range_is_refused()
        {
            var bad = new LifeDef { Fog = 2f, Fall = "frogs", FallCount = 5, FallColors = { "#FFFFFF" }, Creatures = { new LifeCreatureDef { Kind = "dragon", Count = 50 } } };
            var p = new List<string>();
            bad.Validate("test", p);
            Assert.That(p.Any(x => x.Contains("Fog")), Is.True);
            Assert.That(p.Any(x => x.Contains("frogs")), Is.True);
            Assert.That(p.Any(x => x.Contains("dragon")), Is.True);
            var ok = new List<string>();
            new LifeDef { Fog = 0.4f, Creatures = { new LifeCreatureDef { Kind = "stag" } } }.Validate("test", ok);
            Assert.That(ok, Is.Empty);
        }
    }
}
