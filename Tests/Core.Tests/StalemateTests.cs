using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3834 (BIBLE §22.10): nothing holds a battle open for ever.</summary>
    public class StalemateTests
    {
        [Test]
        public void The_last_foe_runs_for_three_turns_then_fights()
        {
            var (s, _) = Battle(Mini(), Stage(("tank", 2, 2)), ("knight", 0, 7), ("cleric", 5, 7));
            var foe = s.Units.First(u => u.Team == Team.Enemy);
            foe.Hp = 1;
            Assert.That(EnemyPlanner.Retreats(s, foe), Is.True, "wounded, it runs at first");
            for (int i = 0; i < 80 && foe.TurnsTaken < BattleConfig.LastFoeRetreatTurns; i++)
                BattleEngine.Apply(s, new ForfeitTurnForAbilityCurrencyCommand());
            Assert.That(foe.LoneRetreats, Is.EqualTo(BattleConfig.LastFoeRetreatTurns));
            Assert.That(EnemyPlanner.Retreats(s, foe), Is.False);
        }

        [Test]
        public void A_foe_that_keeps_moving_never_counts_as_idle()
        {
            var (s, _) = Battle(Mini(), Stage(("tank", 2, 1)), ("knight", 0, 7), ("cleric", 5, 7));
            var foe = s.Units.First(u => u.Team == Team.Enemy);
            for (int i = 0; i < 40 && foe.TurnsTaken < 3; i++) BattleEngine.Apply(s, new ForfeitTurnForAbilityCurrencyCommand());
            Assert.That(foe.IdleTurns, Is.LessThan(BattleConfig.HazardPatienceTurns));
        }

        /// <summary>GG-T3841: a Sentinel never moves, so alone in a corner no pincer could ever reach it.</summary>
        [Test]
        public void The_last_sentinel_leaves_its_post_once_it_has_idled_long_enough()
        {
            var c = Mini();
            c.Class("tank").Brain = Brain.Sentinel;
            var (s, _) = Battle(c, Stage(("tank", 0, 0)), ("knight", 0, 7), ("cleric", 5, 7));
            var foe = s.Units.First(u => u.Team == Team.Enemy);
            Assert.That(EnemyPlanner.PlanStep(s, foe), Is.EqualTo(foe.Pos), "it holds its post at first");
            foe.IdleTurns = BattleConfig.HazardPatienceTurns;
            Assert.That(EnemyPlanner.PlanStep(s, foe), Is.Not.EqualTo(foe.Pos));
        }

        [Test]
        public void A_foe_with_an_ally_keeps_retreating()
        {
            var (s, _) = Battle(Mini(), Stage(("tank", 2, 2), ("tank", 4, 2)), ("knight", 0, 7), ("cleric", 5, 7));
            var foe = s.Units.First(u => u.Team == Team.Enemy);
            foe.Hp = 1;
            for (int i = 0; i < 80 && foe.TurnsTaken < BattleConfig.LastFoeRetreatTurns + 1; i++)
                BattleEngine.Apply(s, new ForfeitTurnForAbilityCurrencyCommand());
            Assert.That(foe.LoneRetreats, Is.Zero);
            Assert.That(EnemyPlanner.Retreats(s, foe), Is.True);
        }
    }
}
