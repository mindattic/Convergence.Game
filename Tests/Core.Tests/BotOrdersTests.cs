using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Bot;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>The bot issues the Commander's orders (§9.2.2, §14.3, GG-T1467): only when asked to, only legal ones, at most
    /// one a wave.</summary>
    public class BotOrdersTests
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
        public void A_bot_without_UseOrders_never_issues_an_order()
        {
            var (s, _) = Battle(WithOrders(), Stage(("wolf", 2, 2)), ("knight", 2, 5), ("cleric", 4, 4));
            var bot = new HeroBot(7) { TimelineAware = true };
            for (int i = 0; i < 40 && s.Phase == BattlePhase.PlayerInput; i++)
            {
                var cmd = bot.Decide(s);
                Assert.That(cmd, Is.Not.InstanceOf<OrderCommand>());
                BattleEngine.Apply(s, cmd);
            }
        }

        [Test]
        public void With_no_orders_to_give_UseOrders_leaves_the_bots_play_unchanged()
        {
            var (off, _) = Battle(Mini(), Stage(("wolf", 2, 2), ("wolf", 4, 2)), ("knight", 2, 5), ("cleric", 4, 4));
            var (on, _) = Battle(Mini(), Stage(("wolf", 2, 2), ("wolf", 4, 2)), ("knight", 2, 5), ("cleric", 4, 4));
            var plain = new HeroBot(7) { TimelineAware = true };
            var ordering = new HeroBot(7) { TimelineAware = true, UseOrders = true };
            for (int i = 0; i < 40 && off.Phase == BattlePhase.PlayerInput && on.Phase == BattlePhase.PlayerInput; i++)
            {
                var a = plain.Decide(off);
                var b = ordering.Decide(on);
                Assert.That(CommandCodec.ToJson(b), Is.EqualTo(CommandCodec.ToJson(a)), "decision " + i);
                BattleEngine.Apply(off, a);
                BattleEngine.Apply(on, b);
            }
        }

        [Test]
        public void A_bot_with_UseOrders_issues_only_legal_orders_and_at_most_one_a_wave()
        {
            var (s, _) = Battle(WithOrders(), Stage(("wolf", 2, 2), ("wolf", 4, 2)), ("knight", 2, 5), ("cleric", 4, 4));
            var bot = new HeroBot(7) { TimelineAware = true, UseOrders = true };
            int wave = s.Wave, ordersThisWave = 0;
            for (int i = 0; i < 60 && s.Phase == BattlePhase.PlayerInput; i++)
            {
                if (s.Wave != wave) { wave = s.Wave; ordersThisWave = 0; }
                var cmd = bot.Decide(s);
                if (cmd is OrderCommand order)
                {
                    Assert.That(BattleEngine.OrderRefusal(s, order), Is.Null, order.ToString());
                    ordersThisWave++;
                    Assert.That(ordersThisWave, Is.LessThanOrEqualTo(1));
                }
                BattleEngine.Apply(s, cmd);
            }
        }
    }
}
