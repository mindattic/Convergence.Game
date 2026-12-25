using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T974 (BIBLE §25.6.6.1, slice 1: the audit's Vanguard, Blade and Brawn rows). Each folded move left
    /// abilities.json, every class, loadout and attack-type entry names the survivor, its board
    /// node became an Open slot, and each hero whose signature was folded has a new live signature on its Start path.
    /// Held back from this slice: the two rows that drop a side effect the owner flagged (Holy Bulwark's party reach,
    /// Contract Kill's boss bonus) and berserk into Blood Rage (a monster-wide passive), which GG-T1126 then folded for heroes only.</summary>
    public class AbilityMergeSlice1Tests
    {
        private static readonly Dictionary<string, string> Merged = new Dictionary<string, string>
        {
            ["warchief_banner"] = "warlord_rally_point",
            ["tank_juggernaut"] = "juggernaut_overrun",
            ["myrmidon_phalanx"] = "grappling_hook",
            ["swordmaster_perfectcut"] = "duelist_decisivecut",
            ["odachi_iaijutsu"] = "duelist_decisivecut",
            ["lancer_chargeline"] = "skirmisher_runningriot",
            ["ronin_masterless"] = "skirmisher_hitandrun",
            ["slasher_flurry"] = "brawler_wide_cleave",
            ["basher_skullcrack"] = "berserker_skullrattle",
            ["streetfighter_dirtytrick"] = "berserker_skullrattle",
            ["prizefighter_knockout"] = "combobrawler_knockoutcombo",
            ["fighter_combo"] = "combobrawler_onetwoflurry",
            ["pugilist_jabcross"] = "combobrawler_onetwoflurry",
        };

        /// <summary>GG-T3519 gave every hero four actives no other hero class holds, so each survivor now sits on one hero.</summary>
        private static readonly Dictionary<string, string> Holders = new Dictionary<string, string>
        {
            ["juggernaut_overrun"] = "tank",
            ["grappling_hook"] = "hexwarden",
            ["duelist_decisivecut"] = "duelist",
            ["brawler_guard_break"] = "odachi",
            ["skirmisher_runningriot"] = "speedster",
            ["skirmisher_hitandrun"] = "lancer",
            ["brawler_wide_cleave"] = "slasher",
            ["berserker_skullrattle"] = "bruiser",
            ["dirty_fighting"] = "streetfighter",
            ["combobrawler_knockoutcombo"] = "prizefighter",
            ["combobrawler_onetwoflurry"] = "pugilist",
            ["counterpunch"] = "pugilist",
        };

        [Test]
        public void Merged_ids_are_gone_and_survivors_live()
        {
            foreach (var kv in Merged)
            {
                Assert.That(Real.Abilities.ContainsKey(kv.Key), Is.False, kv.Key);
                Assert.That(Real.Abilities.ContainsKey(kv.Value), Is.True, kv.Value);
            }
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
        public void Knockout_combo_carries_the_knockout_punch_sleep()
        {
            var a = Real.Ability("combobrawler_knockoutcombo");
            Assert.That(a.ApplyBuff, Is.EqualTo("sleep"));
            Assert.That(a.ApplyBuffChance, Is.EqualTo(0.5f));
            Assert.That(a.BaseDamage, Is.EqualTo(16));
        }

        /// <summary>GG-T1126: berserk folds into Blood Rage for heroes only. Monsters keep berserk (+35% below half HP), so
        /// no monster plays differently; the Barbarian holds Blood Rage, and the Tome teaches it. berserk stays a live ability for the monsters and for saves that learned it.</summary>
        [Test]
        public void Berserk_folds_into_blood_rage_for_heroes_only()
        {
            Assert.That(Real.Abilities.ContainsKey("berserk"), Is.True);
            Assert.That(Real.Classes.Values.Where(c => c.Team != Team.Enemy && c.Abilities.Contains("berserk")).Select(c => c.Id), Is.Empty);
            Assert.That(Real.Classes["barbarian"].Abilities, Does.Contain("blood_rage"));
            foreach (var id in new[] { "oni00", "purpleprototype00", "werewolf00", "sandmaw", "minotaur04", "mountaintroll" })
                Assert.That(Real.Classes[id].Abilities, Does.Contain("berserk"), id);
            Assert.That(Real.Item("tome_berserk").TeachesAbility, Is.EqualTo("blood_rage"));
        }
    }
}
