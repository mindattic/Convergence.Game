using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>The Commander's orders in Core (§9.2.2, GG-T1465): charges per wave, refusal, validation, the codec.</summary>
    public class OrdersTests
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
            return db;
        }

        [Test]
        public void An_order_spends_the_waves_charge_and_takes_no_time()
        {
            var (s, _) = Battle(WithOrders(), Stage(("wolf", 0, 0)), ("knight", 2, 5), ("cleric", 4, 7));
            long clock = s.Clock;
            int orbs = s.PartyAbilityCurrency;
            var ev = BattleEngine.Apply(s, new OrderCommand { OrderId = "hold" });
            Assert.That(ev.OfType<OrderIssuedEvent>().Single().ChargesLeft, Is.EqualTo(BattleConfig.OrderChargesPerWave - 1));
            Assert.That(s.OrderCharges, Is.EqualTo(BattleConfig.OrderChargesPerWave - 1));
            Assert.That(s.Clock, Is.EqualTo(clock));
            Assert.That(s.PartyAbilityCurrency, Is.EqualTo(orbs));
            Assert.That(s.LivingList(Team.Hero).All(h => h.HasBuff("protection")), Is.True);
        }

        [Test]
        public void An_order_is_refused_when_out_of_charges_and_changes_nothing()
        {
            var (s, _) = Battle(WithOrders(), Stage(("wolf", 0, 0)), ("knight", 2, 5), ("cleric", 4, 7));
            for (int i = 0; i < BattleConfig.OrderChargesPerWave; i++)
                Assert.That(BattleEngine.Apply(s, new OrderCommand { OrderId = "hold" }).OfType<OrderIssuedEvent>().Count(), Is.EqualTo(1));
            Assert.That(s.OrderCharges, Is.Zero);
            int tempo = s.NetTempo;
            var ev = BattleEngine.Apply(s, new OrderCommand { OrderId = "rally" });
            Assert.That(ev.OfType<OrderRefusedEvent>().Count(), Is.EqualTo(1));
            Assert.That(ev.OfType<OrderIssuedEvent>(), Is.Empty);
            Assert.That(ev.OfType<TempoChangedEvent>(), Is.Empty);
            Assert.That(s.NetTempo, Is.EqualTo(tempo));
            Assert.That(BattleEngine.LegalOrders(s), Is.Empty);
        }

        [Test]
        public void An_order_with_a_bad_target_is_refused()
        {
            var (s, _) = Battle(WithOrders(), Stage(("wolf", 0, 0)), ("knight", 2, 5), ("cleric", 4, 7));
            var knight = Hero(s, "knight");
            var ev = BattleEngine.Apply(s, new OrderCommand { OrderId = "focus", Targets = { knight.Id } });
            Assert.That(ev.OfType<OrderRefusedEvent>().Count(), Is.EqualTo(1));
            Assert.That(s.OrderCharges, Is.EqualTo(BattleConfig.OrderChargesPerWave));
            Assert.That(s.FocusId, Is.EqualTo(-1));
        }

        [Test]
        public void Regroup_swaps_two_heroes()
        {
            var (s, _) = Battle(WithOrders(), Stage(("wolf", 0, 0)), ("knight", 2, 5), ("cleric", 4, 7));
            var knight = Hero(s, "knight");
            var cleric = Hero(s, "cleric");
            Coord k = knight.Pos, c = cleric.Pos;
            BattleEngine.Apply(s, new OrderCommand { OrderId = "regroup", Targets = { knight.Id, cleric.Id } });
            Assert.That(knight.Pos, Is.EqualTo(c));
            Assert.That(cleric.Pos, Is.EqualTo(k));
        }

        [Test]
        public void Shipped_orders_validate_and_an_unknown_order_does_not()
        {
            Assert.That(Real.OrderOrder.Count, Is.InRange(1, BattleConfig.MaxOrders));
            Assert.That(ContentLoader.Validate(Real).Where(p => p.StartsWith("order ") || p.StartsWith("orders.json")), Is.Empty);

            var db = WithOrders();
            db.Orders["charge"] = new OrderDef { Id = "charge", Target = OrderTarget.None, Icon = "x" };
            db.OrderOrder.Add(db.Orders["charge"]);
            db.Orders["focus"].Target = OrderTarget.None;
            var problems = ContentLoader.Validate(db);
            Assert.That(problems, Has.Some.Contains("order charge: the engine has no case"));
            Assert.That(problems, Has.Some.Contains("order focus: target None"));
            Assert.That(problems, Has.Some.Contains("at most " + BattleConfig.MaxOrders));
        }

        [Test]
        public void The_codec_round_trips_an_order()
        {
            var cmd = new OrderCommand { OrderId = "regroup", Targets = { 3, 5 } };
            string json = CommandCodec.ToJson(cmd);
            var back = (OrderCommand)CommandCodec.FromJson(json);
            Assert.That(back.OrderId, Is.EqualTo("regroup"));
            Assert.That(back.Targets, Is.EqualTo(new List<int> { 3, 5 }));
            Assert.That(CommandCodec.ToJson(back), Is.EqualTo(json));
        }
    }
}
