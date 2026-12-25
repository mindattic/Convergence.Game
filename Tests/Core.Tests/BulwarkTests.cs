using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>The Bulwark (GG-T332, BIBLE §14.15): four Pale Concord power-armour soldiers. Their aether packs are portable
    /// Stills, so the Siphoner's charge drains orbs from the party's bank — the new <see cref="AbilityDef.DrainsAbilityCurrency100s"/>.</summary>
    [NonParallelizable] // sets AbilityCurrencyEnabled (process-wide): no other fixture may run while it does (GG-T3480)
    public class BulwarkTests
    {
        private static readonly string[] Family = { "heavytrooper01", "heavytrooper02", "heavytrooper03", "heavytrooper04" };

        [Test]
        public void The_bulwark_validates_plays_four_roles_and_marches_in_halcyon()
        {
            var db = Real;
            var problems = ContentLoader.Validate(db).Where(p => p.Contains("heavytrooper") || p.Contains("bulwark") || p.Contains("aegis_field")
                                                                 || p.Contains("aether_siphon") || p.Contains("siege_shot") || p.Contains("suppressing_fire")).ToList();
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
            var halcyon = db.Campaign.Themes.Where(t => t.Id == "cityruins").SelectMany(t => t.Stages).ToList();
            foreach (var id in Family)
            {
                var c = db.Classes[id];
                Assert.That(c.HasTag("Sentient"), Is.True, $"{id}: Concord soldiers plan their pincers");
                Assert.That(c.DropTable, Is.EqualTo("bulwark"), id);
                Assert.That(c.Resistances[DamageType.Lightning], Is.GreaterThan(1f), $"{id}: power armour shorts out");
                Assert.That(new[] { 8f, 11f }, Does.Contain(c.BaseStats.Speed), $"{id}: heavy armour is slow or steady, never swift");
                Assert.That(halcyon.Any(s => db.Stages[s].Waves.Any(w => w.Enemies.Any(e => e.Class == id))), $"{id} marches in Halcyon");
            }
            var kits = Family.Select(id => db.Classes[id]).Select(c => (c.Brain, c.Targeting, c.ChargeAbility, c.AttackRange)).ToList();
            Assert.That(kits.Distinct().Count(), Is.EqualTo(4), "four roles");
            Assert.That(db.Classes["heavytrooper01"].AttackRange, Is.EqualTo(3), "the rifleman shoots");
            Assert.That(db.Classes["heavytrooper04"].ChargeShape, Is.EqualTo(ChargeShape.Line), "the siege gunner's round runs down a line");
            Assert.That(db.Abilities["charge_siege_shot"].RecoverSeconds, Is.GreaterThanOrEqualTo(2f), "a heavy round recovers long");
        }

        [Test]
        public void The_siphon_drains_an_orb_from_the_party_pool_when_it_lands()
        {
            var (s, _) = Battle(Real, Stage(("heavytrooper03", 2, 0)), ("paladin", 2, 6), ("redmage", 4, 7));
            var siphoner = s.Units.Single(u => u.Def.Id == "heavytrooper03");
            Hero(s, "redmage").GearStats.Intelligence += 10; // every hero opens on the same stats (GG-T1059), so make the caster plain
            GrantAbilityCurrency(s, 4);
            var seen = new List<BattleEvent>();
            for (int i = 0; i < 16 && !seen.OfType<AbilityResolvedEvent>().Any(e => e.AbilityId == "charge_aether_siphon") && !s.IsOver; i++)
                seen.AddRange(Turn(s, new ForfeitTurnForAbilityCurrencyCommand()));
            var hit = seen.OfType<AbilityResolvedEvent>().FirstOrDefault(e => e.AbilityId == "charge_aether_siphon");
            Assert.That(hit, Is.Not.Null, "the siphoner charges and lands its siphon");
            Assert.That(Hero(s, "redmage").Id, Is.EqualTo(hit.Targets.Single()), "it hunts the caster");
            var drained = seen.OfType<AbilityCurrencyGainedEvent>().Where(e => e.Kind == AbilityCurrencyGainKind.Siphon).ToList();
            Assert.That(drained.Count, Is.EqualTo(1));
            Assert.That(drained[0].AbilityCurrency100s, Is.EqualTo(1));
            Assert.That(drained[0].Amount, Is.EqualTo(-BattleConfig.AbilityCurrencyPointsPerCost), "an orb's worth of points leaves the pool");
            Assert.That(drained[0].After, Is.EqualTo(drained[0].Before - BattleConfig.AbilityCurrencyPointsPerCost));
            Assert.That(drained[0].SourceId, Is.EqualTo(siphoner.Id));
            Assert.That(seen.OfType<AnnounceEvent>().Any(a => a.Id == "siphoned"), Is.True);
        }

        [Test] // turns the team bar off, which the rest of the suite plays with on
        public void With_the_life_rules_on_the_siphon_draws_life_from_the_hero_into_the_foe()
        {
            bool bar = BattleConfig.AbilityCurrencyEnabled;
            BattleConfig.AbilityCurrencyEnabled = false;
            try
            {
                var (s, _) = Battle(Real, Stage(("heavytrooper03", 2, 0)), ("paladin", 2, 6), ("redmage", 4, 7));
                var siphoner = s.Units.Single(u => u.Def.Id == "heavytrooper03");
                var mage = Hero(s, "redmage");
                mage.GearStats.Intelligence += 10;
                var seen = new List<BattleEvent>();
                for (int i = 0; i < 16 && !seen.OfType<AbilityResolvedEvent>().Any(e => e.AbilityId == "charge_aether_siphon") && !s.IsOver; i++)
                    seen.AddRange(Turn(s, new ForfeitTurnForAbilityCurrencyCommand()));
                var hit = seen.OfType<AbilityResolvedEvent>().FirstOrDefault(e => e.AbilityId == "charge_aether_siphon");
                Assert.That(hit, Is.Not.Null, "the siphoner charges and lands its siphon");
                Assert.That(seen.OfType<AbilityCurrencyGainedEvent>().Any(e => e.Kind == AbilityCurrencyGainKind.Siphon), Is.False, "no bar to drain");
                var name = Real.TryAbility("charge_aether_siphon").Name;
                var drawn = seen.OfType<DamagedEvent>().Where(d => d.Note == name && d.SourceId == siphoner.Id).ToList();
                Assert.That(drawn.Count, Is.EqualTo(1), "one Life draw");
                Assert.That(drawn[0].TargetId, Is.EqualTo(hit.Targets.Single()));
                Assert.That(drawn[0].Amount, Is.InRange(1, LifeRules.SiphonLife(mage, 1)));
                Assert.That(drawn[0].HpAfter, Is.GreaterThanOrEqualTo(1), "never the hero's last Life");
                Assert.That(seen.OfType<AnnounceEvent>().Any(a => a.Id == "siphoned" || a.Id == "no-mana-to-take"), Is.False);
            }
            finally { BattleConfig.AbilityCurrencyEnabled = bar; }
        }

        [Test]
        public void The_siphon_draws_a_tenth_of_max_life_per_orb_and_names_no_bar()
        {
            var u = Hero(Battle(Real, Stage(("heavytrooper03", 2, 0)), ("paladin", 2, 6)).state, "paladin");
            Assert.That(LifeRules.SiphonLife(u, 1), Is.EqualTo(System.Math.Max(1, (int)System.Math.Round(u.MaxHp * (double)BattleConfig.SiphonLifeShare))));
            Assert.That(LifeRules.SiphonLife(u, 0), Is.EqualTo(0));
            var a = Real.TryAbility("charge_aether_siphon");
            Assert.That(a.Name + a.Description, Does.Not.Contain("{AbilityCurrency}"));
            Assert.That(Real.TryAbility("charge_slime_glob").Description, Does.Not.Contain("{AbilityCurrency}"));
        }

        [Test]
        public void A_siphon_takes_no_more_than_the_pool_holds()
        {
            // §3.1.0: Guard and regen earn into the party pool whatever the bar holds, so the pool is emptied before every
            // turn and Guard is held to the end of its window (no bank). Whatever earned mana lands in the siphon's own
            // turn before it is all it can take; an empty pool has nothing to siphon.
            var (s, _) = Battle(Real, Stage(("heavytrooper03", 2, 0)), ("paladin", 2, 6), ("redmage", 4, 7));
            var siphoner = s.Units.Single(u => u.Def.Id == "heavytrooper03");
            List<BattleEvent> turn = null;
            for (int i = 0; i < 16 && !s.IsOver; i++)
            {
                s.SetPartyAbilityCurrency(0);
                turn = Turn(s, new ForfeitTurnForAbilityCurrencyCommand { HeldSeconds = 999f });
                if (turn.OfType<AbilityResolvedEvent>().Any(e => e.AbilityId == "charge_aether_siphon")) break;
                turn = null;
            }
            Assert.That(turn, Is.Not.Null, "the siphoner charges and lands its siphon");
            int landed = turn.FindIndex(e => e is AnnounceEvent a && a.UnitId == siphoner.Id && (a.Id == "no-mana-to-take" || a.Id == "siphoned"));
            Assert.That(landed, Is.GreaterThanOrEqualTo(0));
            var siphon = turn.OfType<AbilityCurrencyGainedEvent>().Where(e => e.Kind == AbilityCurrencyGainKind.Siphon).ToList();
            int held = turn.Take(landed).OfType<AbilityCurrencyGainedEvent>().Where(e => e.Kind != AbilityCurrencyGainKind.Siphon).Sum(e => e.Amount);
            if (held == 0)
            {
                Assert.That(siphon, Is.Empty);
                Assert.That(((AnnounceEvent)turn[landed]).Id, Is.EqualTo("no-mana-to-take"));
            }
            else
            {
                Assert.That(siphon.Count, Is.EqualTo(1));
                Assert.That(siphon[0].Amount, Is.EqualTo(-System.Math.Min(held, BattleConfig.AbilityCurrencyPointsPerCost)));
                Assert.That(siphon[0].After, Is.EqualTo(System.Math.Max(0, held - BattleConfig.AbilityCurrencyPointsPerCost)), "floored at 0");
            }
        }

        [Test]
        public void Validation_keeps_the_siphon_on_enemy_charges_and_in_range()
        {
            var db = FreshReal(); // written below: never the shared Real (GG-T527)
            var siphon = db.Abilities["charge_aether_siphon"];
            var cleave = db.Abilities.Values.First(a => a.Kind == AbilityKind.Skill && !a.Id.StartsWith("charge_"));
            int keep = siphon.DrainsAbilityCurrency100s;
            siphon.DrainsAbilityCurrency100s = AbilityDef.MaxDrainsAbilityCurrency100s + 1;
            Assert.That(ContentLoader.Validate(db).Any(p => p.Contains("charge_aether_siphon") && p.Contains("DrainsAbilityCurrency100s")), Is.True);
            siphon.DrainsAbilityCurrency100s = keep;
            cleave.DrainsAbilityCurrency100s = 1;
            Assert.That(ContentLoader.Validate(db).Any(p => p.Contains(cleave.Id) && p.Contains("DrainsAbilityCurrency100s")), Is.True, "a hero skill can't siphon");
            Assert.That(AbilitySources.IsHeroUsable(siphon), Is.False, "charges are never learnable");
        }

        [Test]
        public void The_aegis_field_wards_every_soldier_near_the_shieldbearer()
        {
            var (s, _) = Battle(Real, Stage(("heavytrooper02", 2, 0), ("heavytrooper01", 4, 0)), ("paladin", 0, 7), ("cleric", 5, 7));
            var rifle = s.Units.Single(u => u.Def.Id == "heavytrooper01");
            var seen = new List<BattleEvent>();
            for (int i = 0; i < 16 && !seen.OfType<AbilityResolvedEvent>().Any(e => e.AbilityId == "charge_aegis_field") && !s.IsOver; i++)
            {
                rifle.Pos = new Coord(4, 0); // hold the rifleman inside the field's 2 tiles
                seen.AddRange(Turn(s, new ForfeitTurnForAbilityCurrencyCommand()));
            }
            var field = seen.OfType<AbilityResolvedEvent>().FirstOrDefault(e => e.AbilityId == "charge_aegis_field");
            Assert.That(field, Is.Not.Null, "the shieldbearer charges its field");
            Assert.That(field.Targets, Does.Contain(rifle.Id));
            Assert.That(seen.OfType<BuffAppliedEvent>().Any(b => b.UnitId == rifle.Id && b.BuffId == "ward"), Is.True);
        }

        [Test]
        public void The_siege_shot_marks_a_line_through_its_target()
        {
            var (s, _) = Battle(Real, Stage(("heavytrooper04", 2, 0)), ("paladin", 2, 6), ("cleric", 5, 7));
            var seen = new List<BattleEvent>();
            for (int i = 0; i < 16 && !seen.OfType<CastQueuedEvent>().Any(e => e.AbilityId == "charge_siege_shot") && !s.IsOver; i++)
                seen.AddRange(Turn(s, new ForfeitTurnForAbilityCurrencyCommand()));
            var queued = seen.OfType<CastQueuedEvent>().FirstOrDefault(e => e.AbilityId == "charge_siege_shot");
            Assert.That(queued, Is.Not.Null, "the gunner braces and charges");
            Assert.That(queued.LineTiles, Is.Not.Empty);
        }
    }
}
