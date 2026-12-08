using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>Duo supports (GG-T1310, §1.2.3, §25.20): a pair bonded to its duo's tier performs the Duo support, the
    /// cut-in reads "Duo: &lt;Label&gt;", duos.json validates, and the shipped duo has its Prose words.</summary>
    public class DuoTests
    {
        private static DuoDef KnightMage(int tier = DuoDef.TopTier) => new DuoDef
        {
            Id = "km", Pair = { "knight", "mage" }, Tier = tier,
            Support = new SupportDef { Effect = SupportEffect.Haste, Magnitude = 1f, Label = "Twin Step" },
        };

        /// <summary>The cleric closes a pincer on the tank with the knight; the mage on (1,4) supports the knight.</summary>
        private static SupportActionEvent MageSupport(int? tier)
        {
            var db = Mini();
            db.Classes["mage"].Support = new SupportDef { Effect = SupportEffect.Crit, Magnitude = 0.3f, Range = 1, Label = "Focus" };
            db.Duos.Add(KnightMage());
            var setup = new BattleSetup { Stage = Stage(("tank", 2, 3)), Seed = 7, UnlockedSlots = 5 };
            if (tier.HasValue) setup.Cohesion["knight|mage"] = tier.Value;
            setup.Party.Add(new HeroSpec { ClassId = "knight", Start = new Coord(1, 3) });
            setup.Party.Add(new HeroSpec { ClassId = "cleric", Start = new Coord(3, 4) });
            setup.Party.Add(new HeroSpec { ClassId = "mage", Start = new Coord(1, 4) });
            var s = BattleEngine.Create(db, setup, new List<BattleEvent>());
            var ev = BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "cleric").Id, Path = P((3, 3)) });
            return ev.OfType<SupportActionEvent>().Single(e => e.SupporterId == Hero(s, "mage").Id);
        }

        [Test]
        public void A_pair_at_the_duo_tier_performs_the_duo_support()
        {
            var duo = MageSupport(DuoDef.TopTier);
            Assert.That(duo.Effect, Is.EqualTo(SupportEffect.Haste));
            Assert.That(duo.Label, Is.EqualTo("Duo: Twin Step"));
            Assert.That(duo.BondTier, Is.EqualTo(DuoDef.TopTier));
        }

        [Test]
        public void Below_the_duo_tier_or_unbonded_the_class_support_plays()
        {
            foreach (var tier in new int?[] { null, DuoDef.TopTier - 1 })
            {
                var ev = MageSupport(tier);
                Assert.That(ev.Effect, Is.EqualTo(SupportEffect.Crit), $"tier {tier}");
                Assert.That(ev.Label, Is.EqualTo("Focus"), $"tier {tier}");
            }
        }

        [Test]
        public void DuoSupport_matches_the_pair_in_either_order_only_at_its_tier()
        {
            var db = new ContentDb();
            var d = KnightMage();
            db.Duos.Add(d);
            Assert.That(db.DuoSupport("mage", "knight", DuoDef.TopTier), Is.SameAs(d.Support));
            Assert.That(db.DuoSupport("knight", "mage", DuoDef.TopTier - 1), Is.Null);
            Assert.That(db.DuoSupport("knight", "cleric", DuoDef.TopTier), Is.Null);
        }

        private static List<string> Problems(params DuoDef[] duos)
        {
            var db = Mini();
            db.Duos.AddRange(duos);
            return ContentLoader.Validate(db, _ => true).Where(p => p.StartsWith("duo")).ToList();
        }

        [Test]
        public void Duos_validate()
        {
            Assert.That(Problems(KnightMage()), Is.Empty);
            var stranger = KnightMage(); stranger.Pair[1] = "goblin";
            Assert.That(Problems(stranger), Has.Some.Contains("'goblin' is not a hero class"));
            var self = KnightMage(); self.Pair[1] = "knight";
            Assert.That(Problems(self), Has.Some.Contains("two different heroes"));
            var again = KnightMage(); again.Id = "mk"; again.Pair.Reverse();
            Assert.That(Problems(KnightMage(), again), Has.Some.Contains("another duo already names"));
            Assert.That(Problems(KnightMage(DuoDef.TopTier + 1)), Has.Some.Contains("outside 1.."));
            var slow = KnightMage(); slow.Support.Magnitude = SupportDef.MaxHasteSeconds + 1f;
            Assert.That(Problems(slow), Has.Some.Contains("Haste"));
            var unknown = KnightMage(); unknown.Support = new SupportDef { Effect = SupportEffect.Buff, Buff = "nope" };
            Assert.That(Problems(unknown), Has.Some.Contains("unknown buff 'nope'"));
        }

        [Test]
        public void The_top_tier_is_the_bonds_top_tier() => Assert.That(DuoDef.TopTier, Is.EqualTo(BondsConfig.MaxTier));

        [Test]
        public void The_shipped_duos_load_with_their_Prose_label()
        {
            Assert.That(Real.Duos, Is.Not.Empty);
            foreach (var d in Real.Duos)
            {
                Assert.That(d.Support?.Label, Is.Not.Null.And.Not.Empty, d.Id);
                Assert.That(d.Text, Is.Not.Null.And.Not.Empty, d.Id);
            }
        }

        private static readonly string[] CoreCast = { "barbarian", "cleric", "redmage", "engineer", "knight", "sage" };

        /// <summary>GG-T1311 (§25.20): one validated Duo for each of the 15 core-cast pairs, no two alike.</summary>
        [Test]
        public void Every_core_cast_pair_has_one_validated_duo()
        {
            Assert.That(ContentLoader.Validate(Real).Where(p => p.StartsWith("duo")), Is.Empty);
            for (int i = 0; i < CoreCast.Length; i++)
                for (int j = i + 1; j < CoreCast.Length; j++)
                {
                    var s = Real.DuoSupport(CoreCast[i], CoreCast[j], DuoDef.TopTier);
                    Assert.That(s, Is.Not.Null, $"{CoreCast[i]} + {CoreCast[j]}");
                    Assert.That(s, Is.Not.SameAs(Real.Classes[CoreCast[i]].Support).And.Not.SameAs(Real.Classes[CoreCast[j]].Support));
                }
            var core = Real.Duos.Where(d => d.Pair.All(CoreCast.Contains)).ToList();
            Assert.That(core, Has.Count.EqualTo(15));
            Assert.That(core.Select(d => d.Support.Label).Distinct().Count(), Is.EqualTo(15), "labels");
            Assert.That(core.Select(d => $"{d.Support.Effect}|{d.Support.Buff}|{d.Support.Target}").Distinct().Count(), Is.EqualTo(15), "effects");
        }
    }
}
