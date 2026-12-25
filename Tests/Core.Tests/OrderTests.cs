using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>The Commander's orders through BattleEngine.Apply (§9.2.2, GG-T1468): charges come back each wave and
    /// never carry over, Rally's tempo, Focus's pincer bonus and countdown, a Regroup that can't swap keeps its charge, and
    /// the recorder writes an order the codec reads back. OrdersTests covers spending, refusal, Hold, the codec itself and
    /// validation.</summary>
    [NonParallelizable] // sets OrderChargesPerWave (process-wide): no other fixture may run while it does (GG-T3480)
    public class OrderTests
    {
        private static ContentDb WithOrders()
        {
            var db = Mini();
            foreach (var (id, target) in new[] { ("rally", OrderTarget.None), ("hold", OrderTarget.None), ("focus", OrderTarget.Foe), ("regroup", OrderTarget.HeroPair) })
            {
                var o = new OrderDef { Id = id, Target = target, Icon = "order_" + id };
                db.OrderOrder.Add(o);
                db.Orders[id] = o;
            }
            db.Buffs["rooted"] = Real.Buffs["rooted"];
            return db;
        }

        [Test]
        public void Charges_come_back_each_wave_and_an_unspent_one_does_not_carry_over()
        {
            int before = BattleConfig.OrderChargesPerWave;
            try
            {
                BattleConfig.OrderChargesPerWave = 2;
                var (s, _) = Battle(WithOrders(), Stage(("wolf", 0, 0)), ("knight", 2, 5), ("cleric", 4, 7));
                Assert.That(s.OrderCharges, Is.EqualTo(2), "the first wave has its charges");
                BattleEngine.Apply(s, new OrderCommand { OrderId = "hold" });
                Assert.That(s.OrderCharges, Is.EqualTo(1));

                s.Wave++;
                Assert.That(s.OrderCharges, Is.EqualTo(2), "a new wave restores the charges and adds none for the unspent one");
                BattleEngine.Apply(s, new OrderCommand { OrderId = "rally" });
                BattleEngine.Apply(s, new OrderCommand { OrderId = "hold" });
                Assert.That(s.OrderCharges, Is.Zero);

                s.Wave++;
                Assert.That(s.OrderCharges, Is.EqualTo(2));
            }
            finally { BattleConfig.OrderChargesPerWave = before; }
        }

        [Test]
        public void Rally_adds_the_partys_tempo_for_its_turns()
        {
            var (s, _) = Battle(WithOrders(), Stage(("wolf", 0, 0)), ("knight", 2, 5), ("cleric", 4, 7));
            int tempo = s.NetTempo;
            long clock = s.Clock;
            BattleEngine.Apply(s, new OrderCommand { OrderId = "rally" });
            Assert.That(s.NetTempo, Is.EqualTo(tempo + BattleConfig.RallyTempo));
            var effect = s.Tempo.Single(t => t.Source == "order:rally");
            Assert.That((effect.Amount, effect.TurnsLeft), Is.EqualTo((BattleConfig.RallyTempo, BattleConfig.RallyTurns)));
            Assert.That(s.Clock, Is.EqualTo(clock), "a free action: the clock doesn't run");
        }

        [Test]
        public void Focus_marks_a_foe_for_its_turns_and_its_pincer_blows_hit_harder()
        {
            int Pincered(bool focus)
            {
                var (s, _) = Battle(WithOrders(), Stage(("tank", 1, 0)), ("knight", 0, 1), ("cleric", 2, 0));
                var tank = At(s, 1, 0);
                if (focus)
                {
                    var marked = BattleEngine.Apply(s, new OrderCommand { OrderId = "focus", Targets = { tank.Id } });
                    Assert.That(marked.OfType<FocusMarkedEvent>().Single().UnitId, Is.EqualTo(tank.Id));
                    Assert.That((s.FocusId, s.FocusTurnsLeft), Is.EqualTo((tank.Id, BattleConfig.FocusTurns)));
                }
                var ev = BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "knight").Id, Path = P((0, 0)) });
                Assert.That(ev.OfType<PincerFormedEvent>().Count(), Is.EqualTo(1));
                return ev.OfType<DamagedEvent>().Where(d => d.TargetId == tank.Id).Sum(d => d.Amount);
            }

            Assert.That(Pincered(true), Is.GreaterThan(Pincered(false)));
        }

        [Test]
        public void The_focus_mark_counts_down_and_clears()
        {
            var (s, _) = Battle(WithOrders(), Stage(("tank", 0, 0)), ("knight", 2, 5), ("cleric", 4, 7));
            var tank = At(s, 0, 0);
            BattleEngine.Apply(s, new OrderCommand { OrderId = "focus", Targets = { tank.Id } });
            bool cleared = false;
            for (int i = 0; i < 30 && !cleared && !s.IsOver; i++)
                cleared = BattleEngine.Apply(s, new ForfeitTurnForAbilityCurrencyCommand()).OfType<FocusClearedEvent>().Any(c => c.UnitId == tank.Id);
            Assert.That(cleared, Is.True);
            Assert.That((s.FocusId, s.FocusTurnsLeft), Is.EqualTo((-1, 0)));
        }

        [Test]
        public void A_regroup_that_cannot_swap_is_refused_and_keeps_the_charge()
        {
            var (s, _) = Battle(WithOrders(), Stage(("wolf", 0, 0)), ("knight", 2, 5), ("cleric", 4, 7));
            var knight = Hero(s, "knight");
            var cleric = Hero(s, "cleric");
            knight.Buffs.Add(new BuffInstance { Def = s.Content.Buffs["rooted"], Remaining = 2 });
            Coord k = knight.Pos, c = cleric.Pos;
            var ev = BattleEngine.Apply(s, new OrderCommand { OrderId = "regroup", Targets = { knight.Id, cleric.Id } });
            Assert.That(ev.OfType<OrderRefusedEvent>().Count(), Is.EqualTo(1));
            Assert.That(ev.OfType<OrderIssuedEvent>(), Is.Empty);
            Assert.That(s.OrderCharges, Is.EqualTo(BattleConfig.OrderChargesPerWave));
            Assert.That((knight.Pos, cleric.Pos), Is.EqualTo((k, c)));
        }

        [Test]
        public void The_recorder_writes_an_order_the_codec_reads_back()
        {
            var cmd = new OrderCommand { OrderId = "focus", Targets = { 4 } };
            var back = (OrderCommand)CommandCodec.FromJObject(BattleRecorder.Command(cmd));
            Assert.That((back.OrderId, back.Targets.Single()), Is.EqualTo(("focus", 4)));
            var none = (OrderCommand)CommandCodec.FromJObject(BattleRecorder.Command(new OrderCommand { OrderId = "rally" }));
            Assert.That(none.Targets, Is.Empty);
        }
    }
}
