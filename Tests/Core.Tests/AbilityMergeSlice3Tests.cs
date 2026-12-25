using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T976 (BIBLE §25.6.6.1, slice 3: the audit's Arcane, Occult and Grace rows). Each folded move left
    /// abilities.json, every class and loadout names the survivor, and each hero whose
    /// signature was folded, or became a survivor other classes now hold, takes a new signature that is its own (no
    /// other class holds it) on or beside its spot. Held back (GG-T1135): courier_relay, jadeknight_resolve,
    /// cleric_grace, whitewitch_ward and sage_insight (no unique move of their hero's own near its spot), and the
    /// owner-flagged hinder and alchemist_transmute.</summary>
    public class AbilityMergeSlice3Tests
    {
        private static readonly Dictionary<string, string> Merged = new Dictionary<string, string>
        {
            ["redmage_fury"] = "meteor",
            ["ritualist_bloodrite"] = "hexweaver_festeringmark",
            ["vampire_enervate"] = "attrition_bloodletting",
            ["deathguard_venomous_grip"] = "attrition_bloodletting",
            ["darktemplar_rite"] = "blackwitch_shadowbolt",
            ["monk_peace"] = "whiteninja_moonlit",
            ["herald_rebloom"] = "inner_calm",
        };

        /// <summary>GG-T3519 gave every hero four actives no other hero class holds, so each survivor now sits on one hero.</summary>
        private static readonly Dictionary<string, string> Holders = new Dictionary<string, string>
        {
            ["firewall"] = "redmage",
            ["blood_price"] = "ritualist",
            ["dark_retribution"] = "darktemplar",
            ["monk_redirectflow"] = "monk",
            ["attrition_soulfeast"] = "vampire",
            ["blackwitch_curselink"] = "blackwitch",
            ["whiteninja_substitution"] = "whiteninja",
            ["meteor"] = "harbinger",
            ["hexweaver_festeringmark"] = "ritualist",
            ["attrition_bloodletting"] = "vampire",
            ["blackwitch_shadowbolt"] = "blackwitch",
            ["whiteninja_moonlit"] = "whiteninja",
        };

        /// <summary>Ids this slice leaves live on purpose.</summary>
        private static readonly string[] HeldBack =
        {
            // all held-back ids now merged: courier_relay and sage_insight by GG-T1138; jadeknight_resolve, cleric_grace and whitewitch_ward by GG-T1139; hinder and alchemist_transmute by GG-T1140
        };

        [Test]
        public void Merged_ids_are_gone_and_survivors_live()
        {
            foreach (var kv in Merged)
            {
                Assert.That(Real.Abilities.ContainsKey(kv.Key), Is.False, kv.Key);
                Assert.That(Real.Abilities.ContainsKey(kv.Value), Is.True, kv.Value);
            }
            foreach (var id in HeldBack)
                Assert.That(Real.Abilities.ContainsKey(id), Is.True, id + " is held back from slice 3");
        }

        [Test]
        public void No_class_or_loadout_names_a_merged_id()
        {
            foreach (var c in Real.Classes.Values)
            {
                Assert.That(c.Abilities.Where(Merged.ContainsKey), Is.Empty, c.Id);
                var loadout = c.DefaultLoadout.Where(s => s != null).ToList();
                Assert.That(loadout.Where(Merged.ContainsKey), Is.Empty, c.Id);
                Assert.That(loadout.Distinct().Count(), Is.EqualTo(loadout.Count), $"{c.Id} loadout repeats a move");
            }
            Assert.That(Real.AttackTypes.Abilities.Keys.Where(Merged.ContainsKey), Is.Empty);
            Assert.That(ContentLoader.Validate(Real).Where(p => Merged.Keys.Any(p.Contains)), Is.Empty);
        }

        [Test]
        public void Each_survivor_sits_on_one_hero()
        {
            foreach (var kv in Holders)
            {
                var holders = Real.Classes.Values.Where(c => c.Team == Team.Hero && !c.IsCut && c.Abilities.Contains(kv.Key)).Select(c => c.Id);
                Assert.That(holders, Is.EqualTo(new[] { kv.Value }), kv.Key);
            }
        }

        [Test]
        public void Inner_calm_takes_rebloom_numbers()
        {
            var calm = Real.Ability("inner_calm");
            Assert.That(calm.Trigger, Is.Not.Null);
            Assert.That(calm.Trigger.On, Is.EqualTo(TriggerOn.TurnStart));
            Assert.That(calm.Trigger.Condition, Is.Not.Null);
            Assert.That(calm.Trigger.Condition.SelfHpBelow, Is.EqualTo(0.6f).Within(1e-4f));
            Assert.That(calm.Trigger.Effects.Single().Amount, Is.EqualTo(0.05f).Within(1e-4f));
        }
    }
}
