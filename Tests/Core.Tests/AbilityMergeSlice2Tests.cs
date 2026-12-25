using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T975 (BIBLE §25.6.6.1, slice 2: the audit's Shadow, Wild and Machina rows). Each folded move left
    /// abilities.json, every class, loadout and attack-type entry names the survivor, and each
    /// hero whose signature was folded holds a new signature that is its own (no other class holds it) on or beside its
    /// spot. Hex Shot is the one new family id. Held back: the two ninja element-variant rows (ninja_fang, ninja_edge),
    /// striker_finishingblow and technician_diagnostic (no unique move of their own near their spot), and chill_aura
    /// (monsters hold it). GG-T1134 since folded the four edges into ninja_edge and blackninja_shadowfang into ninja_fang
    /// (AbilityMergeSlice2LeftoversTests).</summary>
    public class AbilityMergeSlice2Tests
    {
        private static readonly Dictionary<string, string> Merged = new Dictionary<string, string>
        {
            ["assassain_killingblow"] = "duelist_exploit_opening",
            ["ripper_rend"] = "opportunist_exploit",
            ["bluelion_roar"] = "primalpack_rally",
            ["hexsniper_piercingshot"] = "hex_shot",
            ["hexwarden_snareshot"] = "hex_shot",
            ["hexstalker_fadingshot"] = "hex_shot",
            ["trapper_binding_shot"] = "hex_shot",
            ["marksman_deadeye_shot"] = "ranged_quickshot",
            ["skirmisher_rapid_barrage"] = "ranged_calledshot",
            ["marksman_piercing_volley"] = "ranged_suppressingfire",
            ["skirmisher_covering_volley"] = "ranged_suppressingfire",
            ["fieldcaster_wardgrid"] = "fieldeng_mine",
            ["operative_shock"] = "fieldeng_overdrive",
            ["tinkerer_juryrig"] = "fieldeng_patch",
        };

        /// <summary>GG-T3519 gave every hero four actives no other hero class holds, so each survivor now sits on one hero.</summary>
        private static readonly Dictionary<string, string> Holders = new Dictionary<string, string>
        {
            ["assassain_shadow_swap"] = "assassain",
            ["ripper_flay"] = "ripper",
            ["bluelion_intimidate"] = "bluelion",
            ["marksman_execution_shot"] = "hexsniper",
            ["trapper_snare_net"] = "hexwarden",
            ["hexstalker_flare_shot"] = "hexstalker",
            ["operative_timebomb"] = "operative",
            ["tinkerer_magnetize"] = "tinkerer",
            ["hex_shot"] = "hexwarden",
            ["duelist_exploit_opening"] = "striker",
            ["opportunist_exploit"] = "nighthunter",
            ["fieldeng_overdrive"] = "machinist",
            ["fieldeng_mine"] = "tinkerer",
            ["fieldeng_patch"] = "engineer",
            ["ranged_quickshot"] = "hexsniper",
            ["ranged_suppressingfire"] = "hexstalker",
        };

        /// <summary>Ids this slice leaves live on purpose.</summary>
        private static readonly string[] HeldBack =
        {
            // the five ninja fangs and nighthunter_nightstalk merged into ninja_fang by GG-T1198 // striker_finishingblow, technician_diagnostic and chill_aura merged by GG-T1197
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
                Assert.That(Real.Abilities.ContainsKey(id), Is.True, id + " is held back from slice 2");
        }

        [Test]
        public void No_class_loadout_or_attack_type_names_a_merged_id()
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
        public void Survivors_carry_the_audit_numbers()
        {
            var hex = Real.Ability("hex_shot");
            Assert.That(hex.DamageType, Is.EqualTo(DamageType.Dark));
            Assert.That(hex.BaseDamage, Is.EqualTo(14));
            Assert.That(hex.ApplyBuff, Is.EqualTo("slowed"));
            Assert.That(hex.CooldownTurns, Is.EqualTo(3));
            var patch = Real.Ability("fieldeng_patch");
            Assert.That(patch.BaseHeal, Is.EqualTo(10));
            Assert.That(patch.RemovesDebuffs, Is.True, "Field Patch gains Jury-Rig's Cleanse");
            Assert.That(patch.CooldownTurns, Is.EqualTo(3));
        }
    }
}
