using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3266 (epic GG-T3238 decisions 16, 17): every catalogue passive renders its name, rule sentence, float and
    /// tip from Prose, with no unfilled {token} and every bracketed term in the glossary; SupportText.Short floats the four
    /// passive-only effects.</summary>
    public class PassiveTextTests
    {
        [Test]
        public void Every_catalogue_passive_renders_from_Prose()
        {
            var db = Real;
            Assert.That(db.Passives, Is.Not.Empty);
            foreach (var p in db.Passives)
            {
                foreach (var s in new[] { PassiveText.Name(db, p.Id), PassiveText.Describe(db, p), PassiveText.Tip(db, p.Id), PassiveText.Short(db, p.Id, p.Support.Magnitude) })
                {
                    Assert.That(s, Is.Not.Null.And.Not.Empty, p.Id);
                    Assert.That(s, Does.Not.Contain("{").And.Not.Contain("}"), $"{p.Id}: an unfilled token in '{s}'");
                    Assert.That(s, Is.Not.EqualTo(ProseText.Placeholder(ProseText.UiKey + PassiveDef.NameId(p.Id))), p.Id);
                }
                Assert.That(PassiveText.Card(db, p), Does.StartWith(PassiveText.Describe(db, p)).And.EndWith(PassiveText.Tip(db, p.Id)));
            }
        }

        [Test]
        public void Every_bracketed_term_in_a_rule_sentence_is_in_the_glossary()
        {
            var db = Real;
            Assert.That(db.TryTerm("Passive"), Is.Not.Null, "the Passives label explains the [Passive] term");
            foreach (var p in db.Passives)
                foreach (var t in Glossary.Terms(PassiveText.Describe(db, p)))
                    Assert.That(db.TryTerm(t), Is.Not.Null, $"{p.Id}: unknown glossary term [{t}]");
        }

        [Test]
        public void Rule_sentences_fill_the_amount_and_name_the_status()
        {
            var db = Real;
            Assert.That(PassiveText.Describe(db, db.TryPassive("grant_extra_attack")), Does.Contain("50"));
            Assert.That(PassiveText.Describe(db, db.TryPassive("cheer")), Does.Contain("15"));
            Assert.That(PassiveText.Describe(db, db.TryPassive("whetstone")), Does.Contain(RulesText.BuffName(db, "honed")));
            Assert.That(PassiveText.Describe(db, db.TryPassive("mark_weakness")), Does.Contain(RulesText.BuffName(db, "marked")));
            Assert.That(PassiveText.Short(db, "cheer", 15f), Does.Contain("15"));
            Assert.That(PassiveText.Amount(SupportEffect.AbilityCurrency, 20f), Is.EqualTo("10"), "the bar charge after SupportAbilityCurrencyFactor");
            Assert.That(PassiveText.Amount(SupportEffect.ExtraStrike, 0.5f), Is.EqualTo("50"));
        }

        [Test]
        public void A_hero_class_lists_its_passives_in_order()
        {
            var db = Real;
            var cls = db.Class("blackninja");
            Assert.That(PassiveText.Of(db, cls).Select(p => p.Id), Is.EqualTo(cls.Passives.Select(id => db.TryPassive(id).Id)));
            Assert.That(PassiveText.Of(db, cls).Select(p => p.Id), Does.Contain("grant_extra_attack"));
            Assert.That(PassiveText.Of(db, null), Is.Empty);
        }

        [Test]
        public void Party_coverage_counts_each_passive_once_per_hero_in_first_lent_order()
        {
            // GG-T3267 (decision 16): "Party passives: Cheer! x1, Whetstone x2".
            var db = Real;
            var heroes = db.Classes.Values.Where(d => d.Team == Team.Hero && !d.IsCut && PassiveText.Of(db, d).Count > 0).OrderBy(d => d.Id).ToList();
            var a = heroes.First();
            string aId = PassiveText.Of(db, a)[0].Id;
            var b = heroes.First(d => PassiveText.Of(db, d).All(p => p.Id != aId));
            var party = new[] { a, b, a, null };
            var cov = PassiveText.Coverage(db, party);
            Assert.That(cov[0].Passive.Id, Is.EqualTo(aId), "the order the party first lends them");
            Assert.That(cov[0].Count, Is.EqualTo(2));
            Assert.That(cov.Select(x => x.Passive.Id), Is.Unique);
            Assert.That(cov.Sum(x => x.Count), Is.EqualTo(party.Sum(d => PassiveText.Of(db, d).Select(p => p.Id).Distinct().Count())));
            Assert.That(PassiveText.Coverage(db, null), Is.Empty);
            string chip = PassiveText.Count(db, aId, 2);
            Assert.That(chip, Does.Contain(PassiveText.Name(db, aId)).And.Contain("2").And.Not.Contain("{"));
            Assert.That(db.Ui("party/passives"), Is.Not.EqualTo(ProseText.Placeholder(ProseText.UiKey + "party/passives")));
        }

        [Test]
        public void SupportText_Short_floats_the_four_passive_effects()
        {
            var db = Real;
            foreach (var e in new[] { SupportEffect.ExtraStrike, SupportEffect.Accuracy, SupportEffect.Hone, SupportEffect.Sunder })
            {
                var p = PassiveText.ByEffect(db, e);
                Assert.That(p, Is.Not.Null, e.ToString());
                Assert.That(SupportText.Short(db, e, p.Support.Magnitude), Is.EqualTo(PassiveText.Short(db, p.Id, p.Support.Magnitude)), e.ToString());
            }
            Assert.That(SupportText.Short(db, SupportEffect.Buff, 0f, passiveId: "steady_nerves"), Is.EqualTo(PassiveText.Short(db, "steady_nerves", 0f)));
        }
    }
}
