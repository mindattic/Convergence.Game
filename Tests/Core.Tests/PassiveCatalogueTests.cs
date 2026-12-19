using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3259 (§1.2.3 Supporter passives): passives.json loads as <see cref="ContentDb.Passives"/> with its Prose
    /// words, the three passive buffs (honed, marked, steadfast) are in buffs.json, and every PassiveValidator and new
    /// BuffValidator check reports its problem.</summary>
    public class PassiveCatalogueTests
    {
        private static readonly string[] Shipped =
        {
            "grant_extra_attack", "cheer", "whetstone", "mark_weakness", "crack_armor", "purify", "steady_nerves",
            "shield_ally", "aura_well",
        };

        [Test]
        public void The_catalogue_loads_the_nine_passives_with_their_effects()
        {
            var db = Real;
            Assert.That(db.Passives.Select(x => x.Id), Is.EquivalentTo(Shipped));
            Assert.That(db.TryPassive("grant_extra_attack").Support.Effect, Is.EqualTo(SupportEffect.ExtraStrike));
            Assert.That(db.TryPassive("grant_extra_attack").Support.Magnitude, Is.EqualTo(0.5f));
            Assert.That(db.TryPassive("cheer").Support.Effect, Is.EqualTo(SupportEffect.Accuracy));
            Assert.That(db.TryPassive("cheer").Support.Magnitude, Is.EqualTo(15f));
            Assert.That(db.TryPassive("whetstone").Support.Effect, Is.EqualTo(SupportEffect.Hone));
            Assert.That(db.TryPassive("whetstone").Support.Buff, Is.EqualTo("honed"));
            Assert.That(db.TryPassive("mark_weakness").Support.Effect, Is.EqualTo(SupportEffect.Status));
            Assert.That(db.TryPassive("mark_weakness").Support.Buff, Is.EqualTo("marked"));
            Assert.That(db.TryPassive("mark_weakness").Support.Magnitude, Is.EqualTo(1f), "certain, no Rng draw");
            Assert.That(db.TryPassive("crack_armor").Support.Effect, Is.EqualTo(SupportEffect.Sunder));
            Assert.That(db.TryPassive("purify").Support.Effect, Is.EqualTo(SupportEffect.Cleanse));
            Assert.That(db.TryPassive("steady_nerves").Support.Buff, Is.EqualTo("steadfast"));
            Assert.That(db.TryPassive("shield_ally").Support.Buff, Is.EqualTo("ward"));
            Assert.That(db.TryPassive("aura_well").Support.Effect, Is.EqualTo(SupportEffect.AbilityCurrency));
            Assert.That(db.TryPassive("Cheer")?.Id, Is.EqualTo("cheer"), "ids match in any case");
            Assert.That(db.TryPassive("nope"), Is.Null);
            foreach (var ps in db.Passives) Assert.That(ps.Counters, Is.Not.Empty, ps.Id);
        }

        [Test]
        public void The_shipped_content_validates_with_the_passives()
        {
            var problems = ContentLoader.Validate(Real).Where(x => x.StartsWith("passive") || (x.StartsWith("class ") && x.Contains("passive"))
                || x.StartsWith("buff honed") || x.StartsWith("buff marked") || x.StartsWith("buff steadfast")).ToList();
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        [Test]
        public void Each_passive_has_its_Prose_words_and_its_label_is_the_name()
        {
            var db = Real;
            Assert.That(db.TryPassive("cheer").Support.Label, Is.EqualTo(db.Ui(PassiveDef.NameId("cheer"))));
            foreach (var ps in db.Passives)
                foreach (var id in new[] { PassiveDef.NameId(ps.Id), PassiveDef.ShortId(ps.Id), PassiveDef.TipId(ps.Id), PassiveDef.RuleId(ps.Support.Effect) })
                {
                    Assert.That(db.UiLines.ContainsKey(id), id);
                    Assert.That(db.Ui(id), Does.Not.StartWith("(missing text"), id);
                }
        }

        [Test]
        public void The_passive_buffs_carry_their_decided_numbers()
        {
            var db = Real;
            var honed = db.Buff("honed");
            Assert.That(honed.Kind, Is.EqualTo(BuffKind.Buff));
            Assert.That(honed.PhysicalDamageDealtBonus, Is.EqualTo(0.15f));
            Assert.That(honed.Duration, Is.EqualTo(2));
            Assert.That(honed.Stacking, Is.EqualTo(BuffStacking.Refresh));
            var marked = db.Buff("marked");
            Assert.That(marked.Kind, Is.EqualTo(BuffKind.Debuff));
            Assert.That(marked.IncomingDamageMultiplier, Is.EqualTo(1.15f));
            Assert.That(marked.Cancels, Is.EquivalentTo(new[] { "protection", "ward" }));
            var steadfast = db.Buff("steadfast");
            Assert.That(steadfast.Braces, Is.True);
            Assert.That(steadfast.Wards, Is.EquivalentTo(new[] { "frightened", "sleep" }));
            Assert.That(BattleConfig.PassiveMaxExtraStrikes, Is.EqualTo(2));
            Assert.That(BattleConfig.PassiveMaxAccuracy, Is.EqualTo(40f));
        }

        [Test]
        public void UiIds_lists_each_passives_three_lines_then_one_rule_per_used_effect()
        {
            var ids = PassiveDef.UiIds(new[] { Passive("a"), Passive("b") });
            Assert.That(ids, Is.EqualTo(new[] { "passive/a/name", "passive/a/short", "passive/a/tip", "passive/b/name", "passive/b/short", "passive/b/tip", "passive/rule/cleanse" }));
        }

        // ---- validation, on the Mini fixture ----

        private static PassiveDef Passive(string id, SupportDef s = null) => new PassiveDef
        {
            Id = id, Counters = { "poisoned" },
            Support = s ?? new SupportDef { Effect = SupportEffect.Cleanse, Magnitude = 0f, Projectile = "Shuriken", Sfx = "battle.heal" },
        };

        private static SupportDef Fx(SupportEffect e, float m, string buff = null) =>
            new SupportDef { Effect = e, Magnitude = m, Buff = buff, Projectile = "Shuriken", Sfx = "battle.whoosh" };

        private static ContentDb Db(params PassiveDef[] passives)
        {
            var db = Mini();
            db.VfxPrefabs.Effects.Add(new VfxPrefabDef { Id = "Shuriken" });
            db.Buffs["ward"] = new BuffDef { Id = "ward", Name = "Ward", Kind = BuffKind.Buff, Duration = 2 };
            db.Passives.AddRange(passives);
            // GG-T3260: with a catalogue, every hero class lends a passive; each Mini hero lends the first one.
            if (passives.Length > 0)
                foreach (var c in db.Classes.Values)
                    if (c.Team == Team.Hero && c.Passives.Count == 0) c.Passives.Add(passives[0].Id);
            return db;
        }

        private static List<string> Problems(ContentDb db) =>
            ContentLoader.Validate(db, _ => true).Where(x => x.StartsWith("passive") || (x.StartsWith("class ") && x.Contains("passive")) || x.StartsWith("buff")).ToList();

        private static List<string> Problems(params PassiveDef[] passives) => Problems(Db(passives));

        [Test]
        public void A_good_passive_has_no_problems()
        {
            Assert.That(Problems(Passive("purify"), Passive("ex", Fx(SupportEffect.ExtraStrike, 0.5f)), Passive("acc", Fx(SupportEffect.Accuracy, 15f)),
                Passive("sun", Fx(SupportEffect.Sunder, 1f)), Passive("hone", Fx(SupportEffect.Hone, 0f, "ward")),
                Passive("mark", Fx(SupportEffect.Status, 1f, "sleep")), Passive("well", Fx(SupportEffect.AbilityCurrency, 20f))), Is.Empty);
        }

        [Test]
        public void Ids_must_be_set_and_unique()
        {
            Assert.That(Problems(Passive("a"), Passive("A")), Has.Some.Contains("passive A: duplicate id"));
            Assert.That(Problems(Passive(" ")), Has.Some.Contains("a passive needs an Id"));
        }

        [Test]
        public void Counters_and_a_Support_are_required()
        {
            var bare = Passive("a"); bare.Counters.Clear();
            Assert.That(Problems(bare), Has.Some.Contains("needs Counters"));
            var none = Passive("b"); none.Support = null;
            Assert.That(Problems(none), Has.Some.Contains("passive b: needs a Support"));
        }

        [Test]
        public void Only_passive_effects_are_allowed()
        {
            Assert.That(Problems(Passive("a", Fx(SupportEffect.Strike, 0.5f))), Has.Some.Contains("Strike is not a passive effect"));
            Assert.That(Problems(Passive("b", Fx(SupportEffect.Pushback, 0.5f))), Has.Some.Contains("Pushback is not a passive effect"));
        }

        [Test]
        public void Effect_magnitudes_stay_in_range()
        {
            Assert.That(Problems(Passive("a", Fx(SupportEffect.ExtraStrike, 1.5f))), Has.Some.Contains("ExtraStrike damage 1.5 outside (0, 1]"));
            Assert.That(Problems(Passive("b", Fx(SupportEffect.ExtraStrike, 0f))), Has.Some.Contains("ExtraStrike damage"));
            Assert.That(Problems(Passive("c", Fx(SupportEffect.Accuracy, 41f))), Has.Some.Contains("Accuracy 41 outside 1..40"));
            Assert.That(Problems(Passive("d", Fx(SupportEffect.Accuracy, 0.5f))), Has.Some.Contains("Accuracy 0.5 outside"));
            Assert.That(Problems(Passive("e", Fx(SupportEffect.Sunder, 4f))), Has.Some.Contains("Sunder 4 pips"));
            Assert.That(Problems(Passive("f", Fx(SupportEffect.Sunder, 1.5f))), Has.Some.Contains("Sunder 1.5 pips"));
            Assert.That(Problems(Passive("g", Fx(SupportEffect.Status, 1.5f, "sleep"))), Has.Some.Contains("Status chance 1.5"));
            Assert.That(Problems(Passive("h", Fx(SupportEffect.AbilityCurrency, 0f))), Has.Some.Contains("needs a positive magnitude"));
        }

        [Test]
        public void Buff_ids_must_exist_and_fit_the_effect()
        {
            Assert.That(Problems(Passive("a", Fx(SupportEffect.Hone, 0f))), Has.Some.Contains("a Hone passive needs a Buff id"));
            Assert.That(Problems(Passive("b", Fx(SupportEffect.Hone, 0f, "nope"))), Has.Some.Contains("unknown buff 'nope'"));
            Assert.That(Problems(Passive("c", Fx(SupportEffect.Hone, 0f, "sleep"))), Has.Some.Contains("Hone buff sleep is not a buff"));
            Assert.That(Problems(Passive("d", Fx(SupportEffect.Buff, 0f, "nope"))), Has.Some.Contains("unknown buff 'nope'"));
            Assert.That(Problems(Passive("e", Fx(SupportEffect.Buff, 0f, "sleep"))), Has.Some.Contains("Buff sleep is a debuff"));
            Assert.That(Problems(Passive("f", Fx(SupportEffect.Status, 1f, "nope"))), Has.Some.Contains("unknown status nope"));
        }

        [Test]
        public void A_passive_is_lent_to_the_attacker_or_its_chain()
        {
            var chain = Fx(SupportEffect.Cleanse, 0f); chain.Target = SupportTarget.Chain;
            Assert.That(Problems(Passive("a", chain)), Is.Empty);
            foreach (var t in new[] { SupportTarget.Party, SupportTarget.Self })
            {
                var s = Fx(SupportEffect.Cleanse, 0f); s.Target = t;
                Assert.That(Problems(Passive("b", s)), Has.Some.Contains($"Target {t}"), t.ToString());
            }
        }

        [Test]
        public void Projectile_and_sound_must_be_known()
        {
            var noFx = Fx(SupportEffect.Cleanse, 0f); noFx.Projectile = null;
            Assert.That(Problems(Passive("a", noFx)), Has.Some.Contains("needs a Projectile"));
            var badFx = Fx(SupportEffect.Cleanse, 0f); badFx.Projectile = "NoSuchVfx";
            Assert.That(Problems(Passive("b", badFx)), Has.Some.Contains("Projectile 'NoSuchVfx' is not in vfx.json"));
            var noSfx = Fx(SupportEffect.Cleanse, 0f); noSfx.Sfx = null;
            Assert.That(Problems(Passive("c", noSfx)), Has.Some.Contains("needs an Sfx"));
            var badSfx = Fx(SupportEffect.Cleanse, 0f); badSfx.Sfx = "battle.nope";
            Assert.That(Problems(Passive("d", badSfx)), Has.Some.Contains("Sfx 'battle.nope'"));
        }

        [Test]
        public void Every_Prose_line_must_be_present_once_the_text_is_joined()
        {
            var db = Db(Passive("purify"));
            Assert.That(Problems(db), Is.Empty, "an unjoined fixture skips the Prose check");
            db.TextJoined = true;
            var p = Problems(db);
            Assert.That(p, Has.Some.Contains("no Prose text ui:passive/purify/name"));
            Assert.That(p, Has.Some.Contains("no Prose text ui:passive/purify/short"));
            Assert.That(p, Has.Some.Contains("no Prose text ui:passive/purify/tip"));
            Assert.That(p, Has.Some.Contains("no Prose text ui:passive/rule/cleanse"));
        }

        [Test]
        public void Class_passives_must_be_known_unique_and_at_most_two()
        {
            var db = Db(Passive("a"), Passive("b"), Passive("c"));
            db.Classes["knight"].Passives.Clear();
            db.Classes["knight"].Passives.AddRange(new[] { "a", "b" });
            Assert.That(Problems(db), Is.Empty);
            db.Classes["knight"].Passives.Add("c");
            Assert.That(Problems(db), Has.Some.Contains("class knight: 3 passives, at most 2"));
            db.Classes["cleric"].Passives.Add("nope");
            Assert.That(Problems(db), Has.Some.Contains("class cleric: unknown passive 'nope'"));
            db.Classes["mage"].Passives.Add("A"); // the fixture gave it "a"
            Assert.That(Problems(db), Has.Some.Contains("class mage: passive 'A' listed twice"));
        }

        [Test]
        public void A_Mana_passive_is_hero_only()
        {
            var db = Db(Passive("well", Fx(SupportEffect.AbilityCurrency, 20f)));
            Assert.That(db.Classes["knight"].Passives, Is.EqualTo(new[] { "well" }), "the fixture lends every hero the first passive");
            Assert.That(Problems(db), Is.Empty);
            db.Classes["goblin"].Passives.Add("well");
            Assert.That(Problems(db), Has.Some.Contains("class goblin: passive 'well' is a Mana passive, hero classes only"));
        }

        [Test]
        public void The_new_buff_fields_validate()
        {
            var db = Db();
            db.Buffs["acid"] = new BuffDef { Id = "acid", Name = "Acid", Kind = BuffKind.Debuff, Duration = 2, WeaponDebuff = true };
            db.Buffs["edge"] = new BuffDef { Id = "edge", Name = "Edge", Kind = BuffKind.Buff, Duration = 2, PhysicalDamageDealtBonus = 0.15f, Wards = { "sleep" } };
            Assert.That(Problems(db), Is.Empty);
            db.Buffs["badweapon"] = new BuffDef { Id = "badweapon", Name = "X", Kind = BuffKind.Buff, Duration = 1, WeaponDebuff = true };
            db.Buffs["toomuch"] = new BuffDef { Id = "toomuch", Name = "X", Kind = BuffKind.Buff, Duration = 1, PhysicalDamageDealtBonus = 1.5f };
            db.Buffs["negative"] = new BuffDef { Id = "negative", Name = "X", Kind = BuffKind.Buff, Duration = 1, PhysicalDamageDealtBonus = -0.1f };
            db.Buffs["wardsdebuff"] = new BuffDef { Id = "wardsdebuff", Name = "X", Kind = BuffKind.Debuff, Duration = 1, Wards = { "sleep" } };
            db.Buffs["wardsnothing"] = new BuffDef { Id = "wardsnothing", Name = "X", Kind = BuffKind.Buff, Duration = 1, Wards = { "nope" } };
            db.Buffs["wardsself"] = new BuffDef { Id = "wardsself", Name = "X", Kind = BuffKind.Buff, Duration = 1, Wards = { "wardsself" } };
            var p = Problems(db);
            Assert.That(p, Has.Some.Contains("buff badweapon: WeaponDebuff must be a Debuff"));
            Assert.That(p, Has.Some.Contains("buff toomuch: PhysicalDamageDealtBonus 1.5 outside 0..1"));
            Assert.That(p, Has.Some.Contains("buff negative: PhysicalDamageDealtBonus -0.1 outside 0..1"));
            Assert.That(p, Has.Some.Contains("buff wardsdebuff: Wards must be on a Buff"));
            Assert.That(p, Has.Some.Contains("buff wardsnothing Wards: unknown buff 'nope'"));
            Assert.That(p, Has.Some.Contains("buff wardsself: Wards itself"));
        }
    }
}
