using System.Collections.Generic;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3337: the Mode A re-baseline tallies (<see cref="SoakMetrics"/>) on a scripted battle: a knight and a
    /// cleric against two goblins, fed one pincer kill, one ability kill landing a weak hit, and an enemy turn. Each is
    /// tallied once, under its own source.</summary>
    public class SoakMetricsTests
    {
        private static (BattleState s, Unit knight, Unit cleric, Unit gob1, Unit gob2) Board()
        {
            var (s, _) = Battle(Mini(), Stage(("goblin", 2, 3), ("goblin", 5, 5)), ("knight", 1, 3), ("cleric", 3, 4));
            return (s, Hero(s, "knight"), Hero(s, "cleric"), At(s, 2, 3), At(s, 5, 5));
        }

        private static SoakMetrics Scripted()
        {
            var (s, knight, cleric, gob1, gob2) = Board();
            var m = new SoakMetrics();
            m.BeginBattle();
            // Party turn 1: the cleric drops beside the first goblin and the pincer kills it.
            m.Command(new MoveCommand { HeroId = cleric.Id, Path = P((3, 3)) }, new List<BattleEvent>
            {
                new ActionBeganEvent { ActorId = cleric.Id, Id = "move" },
                new PincerFormedEvent { Team = Team.Hero, Attacker1 = knight.Id, Attacker2 = cleric.Id, Opponents = { gob1.Id } },
                new DamagedEvent { TargetId = gob1.Id, SourceId = knight.Id, Amount = 6, HpAfter = 4 },
                new DamagedEvent { TargetId = gob1.Id, SourceId = cleric.Id, Amount = 4, HpAfter = 0 },
                new DiedEvent { UnitId = gob1.Id, Team = Team.Enemy },
                new AbilityCurrencyGainedEvent { Kind = AbilityCurrencyGainKind.Earned, Reason = "pincer", Amount = 30 },
                new AbilityCurrencyGainedEvent { Kind = AbilityCurrencyGainKind.Earned, Reason = "kill", Amount = 10 },
                new ComboEndedEvent { Rank = ComboRank.C, Score = 40, Hits = 2 },
                new PlayerControlEvent { NewWindow = true },
            }, s, null);
            // Party turn 2: the knight's spell lands a weak hit and kills the second goblin; then a foe's turn burns a hero.
            m.Command(new UseSlotCommand { HeroId = knight.Id, Slot = 0, Target = gob2.Pos }, new List<BattleEvent>
            {
                new ActionBeganEvent { ActorId = knight.Id, Label = "Fireball" },
                new AbilityResolvedEvent { CasterId = knight.Id, AbilityId = "fireball", Targets = { gob2.Id } },
                new DamagedEvent { TargetId = gob2.Id, SourceId = knight.Id, Amount = 12, HpAfter = 0, Effectiveness = HitEffectiveness.Weak, Type = DamageType.Fire },
                new DiedEvent { UnitId = gob2.Id, Team = Team.Enemy },
                new AbilityCurrencyGainedEvent { Kind = AbilityCurrencyGainKind.Earned, Reason = "kill", Amount = 10 },
                new TurnStartedEvent { UnitId = gob2.Id },
                new DamagedEvent { TargetId = cleric.Id, SourceId = gob2.Id, Amount = 3, HpAfter = 20 },
                new BattleEndedEvent(),
            }, s, "Spell");
            m.EndBattle(s);
            return m;
        }

        [Test]
        public void A_pincer_kill_is_tallied_once_as_a_pincer()
        {
            var m = Scripted();
            Assert.That(m.Of(m.FoeKills, SoakMetrics.Pincer), Is.EqualTo(1));
            Assert.That(m.Of(m.FoeDamage, SoakMetrics.Pincer), Is.EqualTo(10));
        }

        [Test]
        public void An_ability_kill_is_tallied_once_as_an_ability()
        {
            var m = Scripted();
            Assert.That(m.Of(m.FoeKills, SoakMetrics.Ability), Is.EqualTo(1));
            Assert.That(m.Of(m.FoeDamage, SoakMetrics.Ability), Is.EqualTo(12));
            Assert.That(m.Of(m.UsesByKind, "Spell"), Is.EqualTo(1));
            Assert.That(m.AbilityUses, Is.EqualTo(1));
        }

        [Test]
        public void A_weak_hit_is_tallied_once()
        {
            var m = Scripted();
            Assert.That(m.WeakHits, Is.EqualTo(1));
            Assert.That(m.ResistHits, Is.EqualTo(0));
            Assert.That(m.ImmuneHits, Is.EqualTo(0));
        }

        [Test]
        public void Damage_to_heroes_and_kills_by_nobody_are_not_credited()
        {
            var m = Scripted();
            Assert.That(m.Of(m.FoeDamage, SoakMetrics.Other), Is.EqualTo(0));
            Assert.That(m.Of(m.FoeKills, SoakMetrics.Other), Is.EqualTo(0));
            Assert.That(m.FoeDamageShare(SoakMetrics.Pincer), Is.EqualTo(100f * 10 / 22).Within(0.01f));
        }

        [Test]
        public void Ability_currency_and_combo_ranks_go_to_their_buckets()
        {
            var m = Scripted();
            Assert.That(m.Of(m.AbilityCurrencyBySource, "pincer"), Is.EqualTo(30));
            Assert.That(m.Of(m.AbilityCurrencyBySource, "kill"), Is.EqualTo(20));
            Assert.That(m.Of(m.ComboRanks, "C"), Is.EqualTo(1));
        }

        [Test]
        public void An_ability_in_another_party_turn_than_the_move_does_not_count_as_with_a_move()
        {
            Assert.That(Scripted().AbilitiesWithMove, Is.EqualTo(0));
        }

        [Test]
        public void An_ability_in_the_same_party_turn_as_a_move_counts()
        {
            var (s, knight, cleric, _, gob2) = Board();
            var m = new SoakMetrics();
            m.BeginBattle();
            m.Command(new MoveCommand { HeroId = cleric.Id, Path = P((3, 3)) }, new List<BattleEvent> { new PlayerControlEvent { NewWindow = false } }, s, null);
            m.Command(new UseSlotCommand { HeroId = knight.Id, Slot = 0, Target = gob2.Pos }, new List<BattleEvent> { new PlayerControlEvent { NewWindow = true } }, s, "Skill");
            Assert.That(m.AbilitiesWithMove, Is.EqualTo(1));
        }

        [Test]
        public void Pips_and_walls_are_counted_on_foes_only()
        {
            var (s, knight, _, gob1, _) = Board();
            var m = new SoakMetrics();
            m.BeginBattle();
            m.Events(new List<BattleEvent>
            {
                new PlateHitEvent { UnitId = gob1.Id, AttackerId = knight.Id, Amount = 2 },
                new PlateBrokenEvent { UnitId = gob1.Id, AttackerId = knight.Id },
                new PlateHitEvent { UnitId = knight.Id, AttackerId = gob1.Id, Amount = 1 },
            }, s);
            Assert.That(m.PipsStripped, Is.EqualTo(2));
            Assert.That(m.WallsBroken, Is.EqualTo(1));
        }

        [Test]
        public void The_row_json_names_every_new_metric()
        {
            var json = Scripted().JsonMembers();
            foreach (var key in new[] { "partyTurns", "partyTurnsPerBattle", "usesByKind", "abilityUses", "abilitiesPerPartyTurn", "usesPerPartyTurn",
                         "abilitiesWithMove", "foeDamage", "foeDamagePincerPct", "foeDamageAbilityPct", "foeKills", "pipsStripped", "wallsBroken",
                         "weakHits", "resistHits", "immuneHits", "comboRanks", "abilityCurrencyBySource" })
                Assert.That(json, Does.Contain($"\"{key}\":"), key);
        }
    }
}
