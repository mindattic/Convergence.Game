using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>
    /// GG-T3272 (epic GG-T3238 decision 10, §13.1.0 amendment): a foe whose class carries the Agile tag dodges pincer,
    /// supporter and extra blows with <see cref="BattleConfig.AgilePincerEvasionFactor"/> of its Evasion; a plain foe never
    /// dodges them. Cheer!'s lent accuracy still comes off that band, and the roll keeps its single Rng draw.
    /// </summary>
    public class AgileTests
    {
        private static BuffDef Evasive(float points) =>
            new BuffDef { Id = "evasive", Name = "Evasive", Kind = BuffKind.Buff, Unit = DurationUnit.Turns, Duration = 99, EvasionBonus = points };

        private static (Unit knight, Unit tank) Duel(bool agile)
        {
            var db = Mini();
            var (s, _) = Battle(db, Stage(("tank", 0, 0)), ("knight", 5, 7), ("cleric", 4, 7));
            var tank = s.Units.First(u => u.Def.Id == "tank");
            if (agile) tank.Def.Tags.Add(ClassDef.AgileTag);
            tank.Buffs.Add(new BuffInstance { Def = Evasive(30), Remaining = 99 });
            return (Hero(s, "knight"), tank);
        }

        /// <summary>A pincer-blow roll (not normally dodgeable) at the defender's Agile share of Evasion.</summary>
        private static (HitKind hit, bool dodged) PincerRoll(Unit k, Unit t, int seed, float lent = 0f)
        {
            float share = Formulas.AgileEvasionShare(t);
            k.SupportAccuracy = lent;
            var hit = Formulas.RollHit(k, t, new Rng(seed), share > 0f, share, out bool dodged);
            k.SupportAccuracy = 0f;
            return (hit, dodged);
        }

        [Test]
        public void Only_an_Agile_class_gets_an_Evasion_share_on_pincer_blows()
        {
            Assert.That(Formulas.AgileEvasionShare(Duel(false).tank), Is.EqualTo(0f));
            Assert.That(Formulas.AgileEvasionShare(Duel(true).tank), Is.EqualTo(BattleConfig.AgilePincerEvasionFactor));
        }

        [Test]
        public void An_Agile_foe_dodges_a_pincer_blow_a_plain_foe_cannot_and_Cheer_turns_it_into_a_hit()
        {
            var (k, plain) = Duel(false);
            var (ka, agile) = Duel(true);
            int found = -1;
            for (int seed = 1; seed <= 3000; seed++)
            {
                var p = PincerRoll(k, plain, seed);
                Assert.That(p.dodged, Is.False, $"seed {seed}: a plain foe never dodges a pincer blow");
                var a = PincerRoll(ka, agile, seed);
                if (found < 0 && a.dodged && p.hit != HitKind.Miss && PincerRoll(ka, agile, seed, 30f).hit != HitKind.Miss) found = seed;
            }
            Assert.That(found, Is.GreaterThan(0), "some seed: the Agile foe dodges, the plain foe is hit, and Cheer! turns the dodge into a hit");
        }

        [Test]
        public void Agile_is_on_enemy_classes_only_and_tags_five_to_eight_families()
        {
            var db = FreshReal();
            var agile = db.Classes.Values.Where(c => c.HasTag(ClassDef.AgileTag)).ToList();
            Assert.That(agile.All(c => c.Team == Team.Enemy), Is.True, "Agile is a foe's trait");
            int families = agile.Select(c => c.Portrait?.Split('-')[0]).Distinct().Count();
            Assert.That(families, Is.InRange(5, 8));
            var hero = db.Classes.Values.First(c => c.Team == Team.Hero);
            hero.Tags.Add(ClassDef.AgileTag);
            Assert.That(ContentLoader.Validate(db, _ => true).Any(e => e.Contains("GG-T3272")), Is.True, "the validator rejects a hero tagged Agile");
        }
    }
}
