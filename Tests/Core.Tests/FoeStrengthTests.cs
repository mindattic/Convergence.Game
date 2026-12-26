using System;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Rules;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3788, GG-T3789: a stage's foe strength counts before armor, and a kill's gold levels off with the foe's level.</summary>
    [TestFixture]
    public class FoeStrengthTests
    {
        [Test]
        public void Strike_scales_a_foe_before_the_armor_takes_its_share()
        {
            var db = Mini();
            var (s, _) = Battle(db, Stage(("wolf", 1, 0)), ("knight", 0, 0), ("cleric", 2, 1));
            var wolf = s.Units.Find(u => !u.IsHero);
            var knight = Hero(s, "knight");
            knight.LevelStats.Vitality = 200; // so armored that a plain blow is at its floor
            float plain = Formulas.ExpectedPhysical(wolf, knight);
            wolf.StrikeScale = 40f;
            Assert.That(Formulas.ExpectedPhysical(wolf, knight), Is.GreaterThan(plain * 40f), "scaled past the armor, not after it");
        }

        [Test]
        public void Gold_per_xp_falls_above_the_par_level()
        {
            float Share(int level) => Math.Min(1f, BattleConfig.CoinParLevel / level);
            foreach (int level in new[] { 5, 36 })
            {
                var db = Mini();
                var stage = Stage(("wolf", 1, 0));
                stage.Waves[0].Enemies[0].Level = level;
                var (s, _) = Battle(db, stage, ("knight", 0, 0), ("cleric", 2, 1));
                foreach (var foe in s.Units.FindAll(u => !u.IsHero)) foe.Hp = 1;
                for (int i = 0; i < 8 && !s.IsOver; i++)
                {
                    var c = Hero(s, "cleric");
                    BattleEngine.Apply(s, new MoveCommand { HeroId = c.Id, Path = c.Pos == new Coord(2, 0) ? P((2, 1)) : P((2, 0)) });
                }
                Assert.That(s.IsOver, Is.True);
                float par = s.Results.Xp * BattleConfig.CoinXpShare * Share(level);
                Assert.That(s.Results.Coins, Is.InRange((int)(par * 0.75f), (int)Math.Ceiling(par * 1.25f) + 1), "level " + level);
            }
        }
    }
}
