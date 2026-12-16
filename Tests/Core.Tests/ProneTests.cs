using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Bot;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>Prone (GG-T2440, story GG-T2427): a stealthy kit's Self skill lays [Prone] on the hero until its next action.
    /// Its tile turns face down, and meanwhile no foe's ability picks it or catches it in an area, no pincer traps it, no
    /// enemy picks it as a target and the hero bot never aims at a prone foe. The bot lies prone only when a lethal hit is coming.</summary>
    public class ProneTests
    {
        private const string Id = "prone";
        private const string Buff = "prone";

        private static ContentDb Db()
        {
            var db = Mini();
            db.Abilities[Id] = Real.Ability(Id);
            db.Buffs[Buff] = Real.Buffs[Buff];
            db.Abilities["claw_all"] = new AbilityDef
            {
                Id = "claw_all", Name = "claw_all", Kind = AbilityKind.Skill, BaseDamage = 5, DamageType = DamageType.Physical,
                Shape = TargetShape.AllEnemies, Mode = TargetMode.Auto, Filter = TargetFilter.EnemyOnly,
            };
            db.Abilities["jab"] = new AbilityDef
            {
                Id = "jab", Name = "jab", Kind = AbilityKind.Skill, BaseDamage = 1, DamageType = DamageType.Physical,
                Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.EnemyOnly,
            };
            return db;
        }

        private static void LieProne(BattleState s, Unit u) =>
            u.Buffs.Add(new BuffInstance { Def = s.Content.Buffs[Buff], Remaining = 1, SourceId = u.Id });

        private static Unit Enemy(BattleState s, string cls) => s.Units.First(u => u.Def.Id == cls && u.Alive);

        [Test]
        public void Prone_ships_as_a_stealthy_self_skill_with_a_hiding_buff()
        {
            var a = Real.Ability(Id);
            Assert.That(a.Kind, Is.EqualTo(AbilityKind.Skill));
            Assert.That((a.Shape, a.Mode), Is.EqualTo((TargetShape.Self, TargetMode.Auto)));
            Assert.That(a.ApplyBuff, Is.EqualTo(Buff));
            var b = Real.Buffs[Buff];
            Assert.That((b.Kind, b.Hides, b.EndsOnAction), Is.EqualTo((BuffKind.Buff, true, true)));
            foreach (var cls in new[] { "thief", "blackninja", "assassain" })
                Assert.That(Real.Classes[cls].Abilities, Does.Contain(Id), cls);
            var problems = ContentLoader.Validate(Real).Where(p => p.Contains("prone")).ToList();
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
            Assert.That(Real.TryTerm("Prone"), Is.Not.Null, "the buff's name is a glossary term");
        }

        [Test]
        public void A_prone_unit_is_untargetable_by_foes_but_not_by_friends()
        {
            var db = Db();
            var (s, _) = Battle(db, Stage(("wolf", 2, 2)), ("knight", 2, 4), ("cleric", 5, 7));
            var wolf = Enemy(s, "wolf");
            var knight = Hero(s, "knight");
            var cleric = Hero(s, "cleric");
            LieProne(s, knight);
            Assert.That(knight.IsProne, Is.True);
            Assert.That(TargetResolver.Passes(TargetFilter.EnemyOnly, wolf, knight), Is.False);
            Assert.That(TargetResolver.Passes(TargetFilter.AllyOnly, cleric, knight), Is.True, "a friend's heal still reaches it");
            Assert.That(TargetResolver.Collect(s, db.Abilities["claw_all"], wolf, wolf.Pos).Select(u => u.Id),
                Is.EquivalentTo(new[] { cleric.Id }), "an area aimed at the party skips the prone hero");

            LieProne(s, wolf);
            Assert.That(TargetResolver.IsValidPick(s, db.Abilities["jab"], knight, wolf.Pos), Is.False, "no hero can pick a prone foe");
        }

        [Test]
        public void A_prone_foe_cannot_be_pincered_and_a_prone_hero_flanks_nothing()
        {
            var (s, _) = Battle(Db(), Stage(("wolf", 2, 2)), ("knight", 2, 1), ("cleric", 2, 3));
            var wolf = Enemy(s, "wolf");
            Assert.That(PincerDetector.Detect(s, Team.Hero, Hero(s, "knight")), Is.Not.Empty, "the plain flank pincers");
            LieProne(s, wolf);
            Assert.That(PincerDetector.Detect(s, Team.Hero, Hero(s, "knight")), Is.Empty, "a prone foe breaks the line");
            wolf.Buffs.Clear();
            LieProne(s, Hero(s, "cleric"));
            Assert.That(PincerDetector.Detect(s, Team.Hero, Hero(s, "knight")), Is.Empty, "a prone hero is no pincer end");
        }

        [Test]
        public void Prone_lasts_through_the_foes_turn_and_ends_as_the_heros_next_action_starts()
        {
            var (s, _) = Battle(Db(), Stage(("tank", 0, 0)), ("knight", 2, 4), ("cleric", 5, 7));
            var k = Hero(s, "knight");
            k.Bar[0] = new AbilitySlot { AbilityId = Id };
            var used = Turn(s, new UseSlotCommand { HeroId = k.Id, Slot = 0, Target = k.Pos });
            Assert.That(used.OfType<BuffAppliedEvent>().Any(e => e.UnitId == k.Id && e.BuffId == Buff), Is.True);
            Assert.That(k.IsProne, Is.True, "still face down after the foes' turn");

            k.ActedThisWindow = false;
            var ev = BattleEngine.Apply(s, new MoveCommand { HeroId = k.Id, Path = P((2, 3)) });
            Assert.That(ev.OfType<BuffRemovedEvent>().Any(r => r.UnitId == k.Id && r.BuffId == Buff && r.Reason == "acted"), Is.True);
            Assert.That(k.IsProne, Is.False);
            AssertInvariants(s);
        }

        [Test]
        public void Enemies_never_pick_a_prone_hero()
        {
            var (s, _) = Battle(Db(), Stage(("wolf", 2, 2)), ("knight", 2, 3), ("cleric", 5, 7));
            var wolf = Enemy(s, "wolf");
            Assert.That(EnemyPlanner.PickTarget(s, wolf).Id, Is.EqualTo(Hero(s, "knight").Id), "the closest hero, standing");
            LieProne(s, Hero(s, "knight"));
            Assert.That(EnemyPlanner.PickTarget(s, wolf).Id, Is.EqualTo(Hero(s, "cleric").Id));
            LieProne(s, Hero(s, "cleric"));
            Assert.That(EnemyPlanner.PickTarget(s, wolf), Is.Null, "with every hero prone there is nobody to go for");
        }

        [Test]
        public void The_hero_bot_never_strikes_a_prone_foe()
        {
            var (s, _) = Battle(Db(), Stage(("wolf", 2, 2)), ("knight", 2, 1), ("cleric", 4, 3));
            var wolf = Enemy(s, "wolf");
            LieProne(s, wolf);
            var ev = BattleEngine.Apply(s, new HeroBot(7).Decide(s));
            var lifted = ev.FindIndex(e => e is BuffRemovedEvent r && r.UnitId == wolf.Id && r.BuffId == Buff);
            var hit = ev.FindIndex(e => e is AttackEvent a && a.TargetId == wolf.Id);
            Assert.That(hit < 0 || (lifted >= 0 && hit > lifted), Is.True, "no blow lands while the wolf lies prone");
        }

        [Test]
        public void The_incoming_blow_carries_the_multipliers_the_real_blow_does()
        {
            // GG-T3413: the estimate used to drop the enemy strike multiplier, the party scale and the foe's outgoing buffs.
            var (s, _) = Battle(Db(), Stage(("wolf", 2, 2)), ("knight", 2, 3), ("cleric", 5, 7));
            var k = Hero(s, "knight");
            var wolf = s.Units.First(u => u.Def.Id == "wolf");
            float kit = BattleConfig.EnemyStrikeMultiplier * BattleEngine.PartyScale(s) * wolf.OutgoingDamageMultiplier; // a plain wolf has no trigger passives
            float full = Formulas.ExpectedBlow(s, wolf, k);
            Assert.That(full, Is.EqualTo(Formulas.ExpectedPhysical(wolf, k, kit)).Within(1e-4));
            Assert.That(Prone.Incoming(s, k), Is.EqualTo(full).Within(1e-4), "the wolf targets the knight beside it");
        }

        [Test]
        public void The_bot_lies_prone_only_when_a_lethal_hit_is_coming()
        {
            var (s, _) = Battle(Db(), Stage(("wolf", 2, 2)), ("knight", 2, 3), ("cleric", 5, 7));
            var k = Hero(s, "knight");
            Assert.That(Prone.Value(s, k), Is.EqualTo(0f), "at full health the wolf's bite is not lethal");
            k.Hp = 1;
            Assert.That(Prone.Incoming(s, k), Is.GreaterThanOrEqualTo(1f));
            Assert.That(Prone.Value(s, k), Is.EqualTo(Prone.LethalValue));
            LieProne(s, k);
            Assert.That(Prone.Value(s, k), Is.EqualTo(0f), "already prone");
        }
    }
}
