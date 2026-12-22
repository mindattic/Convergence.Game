using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T290 (§25.11): the Bestiary learns from defeats, and the Scan ability is gone.</summary>
    public class BestiaryKnowledgeTests
    {
        private static BestiaryEntry E(int defeated, bool seen = true, bool scanned = false) =>
            new BestiaryEntry { Seen = seen, Defeated = defeated, Scanned = scanned };

        [Test]
        public void The_weakness_mark_shows_extra_damage_or_the_one_element_that_hurts()
        {
            var plain = new ClassDef();
            var weak = new ClassDef { Resistances = { [DamageType.Fire] = 1.5f, [DamageType.Ice] = 0.5f } };
            var locked = new ClassDef();
            foreach (DamageType t in System.Enum.GetValues(typeof(DamageType)))
                if (t != DamageType.Holy) locked.Resistances[t] = 0f;
            Assert.That(BestiaryKnowledge.Weaknesses(plain), Is.Empty);
            Assert.That(BestiaryKnowledge.Weaknesses(weak), Is.EqualTo(new[] { DamageType.Fire }));
            Assert.That(BestiaryKnowledge.Weaknesses(locked), Is.EqualTo(new[] { DamageType.Holy }));
        }

        [Test]
        public void Tier_follows_the_defeat_thresholds()
        {
            Assert.That(BestiaryKnowledge.Tier(null), Is.EqualTo(BestiaryKnowledge.None));
            Assert.That(BestiaryKnowledge.Tier(E(0, seen: false)), Is.EqualTo(BestiaryKnowledge.None));
            Assert.That(BestiaryKnowledge.Tier(E(0)), Is.EqualTo(BestiaryKnowledge.Description));
            Assert.That(BestiaryKnowledge.Tier(E(1)), Is.EqualTo(BestiaryKnowledge.Elements));
            Assert.That(BestiaryKnowledge.Tier(E(2)), Is.EqualTo(BestiaryKnowledge.Speed));
            Assert.That(BestiaryKnowledge.Tier(E(3)), Is.EqualTo(BestiaryKnowledge.Stats));
            Assert.That(BestiaryKnowledge.Tier(E(9)), Is.EqualTo(BestiaryKnowledge.Stats));
            Assert.That(BestiaryKnowledge.Tier(E(10)), Is.EqualTo(BestiaryKnowledge.Abilities));
            Assert.That(BestiaryKnowledge.Tier(E(250)), Is.EqualTo(BestiaryKnowledge.Abilities));
        }

        [Test]
        public void Thresholds_are_the_named_constants()
        {
            Assert.That(BestiaryKnowledge.DefeatsForElements, Is.EqualTo(1));
            Assert.That(BestiaryKnowledge.DefeatsForSpeed, Is.EqualTo(2));
            Assert.That(BestiaryKnowledge.DefeatsForStats, Is.EqualTo(3));
            Assert.That(BestiaryKnowledge.DefeatsForAbilities, Is.EqualTo(10));
            // The ladder order the screens compare against: each later tier implies the earlier ones.
            Assert.That(BestiaryKnowledge.Description, Is.LessThan(BestiaryKnowledge.Elements));
            Assert.That(BestiaryKnowledge.Elements, Is.LessThan(BestiaryKnowledge.Speed));
            Assert.That(BestiaryKnowledge.Speed, Is.LessThan(BestiaryKnowledge.Stats));
            Assert.That(BestiaryKnowledge.Stats, Is.LessThan(BestiaryKnowledge.Abilities));
        }

        [Test]
        public void DefeatsToNext_counts_down_to_each_tier_and_stops_at_the_last()
        {
            Assert.That(BestiaryKnowledge.DefeatsToNext(E(0)), Is.EqualTo(1));
            Assert.That(BestiaryKnowledge.DefeatsToNext(E(1)), Is.EqualTo(1));
            Assert.That(BestiaryKnowledge.DefeatsToNext(E(2)), Is.EqualTo(1));
            Assert.That(BestiaryKnowledge.DefeatsToNext(E(4)), Is.EqualTo(6));
            Assert.That(BestiaryKnowledge.DefeatsToNext(E(7)), Is.EqualTo(3));
            Assert.That(BestiaryKnowledge.DefeatsToNext(E(10)), Is.EqualTo(0));
            Assert.That(BestiaryKnowledge.Hint(TestKit.Real, E(0)), Is.EqualTo("Defeat 1 more to learn its weaknesses."));
            Assert.That(BestiaryKnowledge.Hint(TestKit.Real, E(1)), Is.EqualTo("Defeat 1 more to learn its speed."));
            Assert.That(BestiaryKnowledge.Hint(TestKit.Real, E(2)), Is.EqualTo("Defeat 1 more to learn its HP and stats."));
            Assert.That(BestiaryKnowledge.Hint(TestKit.Real, E(10)), Is.Null);
        }

        [Test]
        public void An_old_scanned_entry_keeps_at_least_the_stats_tier()
        {
            Assert.That(BestiaryKnowledge.Tier(E(0, scanned: true)), Is.EqualTo(BestiaryKnowledge.Stats));
            Assert.That(BestiaryKnowledge.Tier(E(1, scanned: true)), Is.EqualTo(BestiaryKnowledge.Stats));
            Assert.That(BestiaryKnowledge.KnowsWeaknesses(E(0, scanned: true)), Is.True, "the stats tier sits above elements");
            // Next to learn after a scanned Stats tier is Abilities, at 10 defeats.
            Assert.That(BestiaryKnowledge.DefeatsToNext(E(0, scanned: true)), Is.EqualTo(10));
        }

        [Test]
        public void The_first_defeat_reveals_weaknesses()
        {
            // GG-T3497: one kill of a kind teaches its elements, e.g. that amphibians are weak to Lightning.
            Assert.That(BestiaryKnowledge.KnowsWeaknesses((BestiaryEntry)null), Is.False);
            Assert.That(BestiaryKnowledge.KnowsWeaknesses(E(0)), Is.False, "seen is not enough");
            Assert.That(BestiaryKnowledge.KnowsWeaknesses(E(1)), Is.True);
            Assert.That(BestiaryKnowledge.KnowsWeaknesses(E(1, seen: false)), Is.True, "a kill counts even without a Seen flag");
            Assert.That(BestiaryKnowledge.KnowsWeaknesses(E(250)), Is.True);

            var s = new SaveData();
            Assert.That(BestiaryKnowledge.KnowsWeaknesses(s, "slime00"), Is.False);
            s.Bestiary["slime00"] = E(0);
            Assert.That(BestiaryKnowledge.KnowsWeaknesses(s, "slime00"), Is.False);
            s.Bestiary["slime00"].Defeated += 1;
            Assert.That(BestiaryKnowledge.KnowsWeaknesses(s, "slime00"), Is.True);
            Assert.That(BestiaryKnowledge.KnowsWeaknesses(s, (string)null), Is.False);
            Assert.That(BestiaryKnowledge.KnowsWeaknesses((SaveData)null, "slime00"), Is.False);
        }

        [Test]
        public void KnowsWeaknesses_by_class_honours_RevealResistances()
        {
            var s = new SaveData();
            Assert.That(BestiaryKnowledge.KnowsWeaknesses(s, new ClassDef { Id = "slime00" }), Is.False);
            Assert.That(BestiaryKnowledge.KnowsWeaknesses(s, new ClassDef { Id = "slime00", RevealResistances = true }), Is.True);
            s.Bestiary["slime00"] = E(1);
            Assert.That(BestiaryKnowledge.KnowsWeaknesses(s, new ClassDef { Id = "slime00" }), Is.True);
            Assert.That(BestiaryKnowledge.KnowsWeaknesses(s, (ClassDef)null), Is.False);
        }

        [Test]
        public void A_first_kill_mid_battle_reveals_weaknesses_at_once_without_touching_the_save()
        {
            // GG-T3506: the save is credited only when the battle commits; the battle's own kill tally counts until then.
            var s = new SaveData();
            var slime = new ClassDef { Id = "slime00" };
            var kills = new Dictionary<string, int>();
            Assert.That(BestiaryKnowledge.KnowsWeaknesses(s, slime, kills), Is.False, "an unknown kind hides its weaknesses");
            Assert.That(BestiaryKnowledge.KnowsWeaknesses(s, slime, null), Is.False);
            kills["slime00"] = 1;
            Assert.That(BestiaryKnowledge.KnowsWeaknesses(s, slime, kills), Is.True, "the first kill this battle reveals them");
            Assert.That(BestiaryKnowledge.Tier(s, "slime00", kills), Is.EqualTo(BestiaryKnowledge.Elements));
            Assert.That(s.Bestiary.ContainsKey("slime00"), Is.False, "the save is not written mid-battle, so the commit counts it once");
            Assert.That(BestiaryKnowledge.KnowsWeaknesses(s, new ClassDef { Id = "wolf00" }, kills), Is.False, "another kind stays unknown");

            // Pending kills stack on the saved count: 2 saved + 1 this battle reaches the stats tier.
            s.Bestiary["wolf00"] = E(2);
            kills["wolf00"] = 1;
            Assert.That(BestiaryKnowledge.Tier(s, "wolf00", kills), Is.EqualTo(BestiaryKnowledge.Stats));
            Assert.That(s.Bestiary["wolf00"].Defeated, Is.EqualTo(2));
            Assert.That(BestiaryKnowledge.Tier(s, "wolf00", null), Is.EqualTo(BestiaryKnowledge.Speed));

            Assert.That(BestiaryKnowledge.KnowsWeaknesses(s, new ClassDef { Id = "imp00", RevealResistances = true }, null), Is.True);
            Assert.That(BestiaryKnowledge.KnowsWeaknesses(s, (ClassDef)null, kills), Is.False);
            Assert.That(BestiaryKnowledge.Tier(s, null, kills), Is.EqualTo(BestiaryKnowledge.None));
        }

        [Test]
        public void An_older_save_that_already_felled_a_kind_knows_its_weaknesses_after_sync()
        {
            // Before GG-T3497 elements took 6 defeats; the tier is computed from Defeated, so the old save just reads higher.
            var s = new SaveData();
            s.Bestiary["slime00"] = E(2);
            s.Bestiary["wolf00"] = E(0);
            var back = SaveSync.Sync(s);
            Assert.That(back.Bestiary["slime00"].Defeated, Is.EqualTo(2));
            Assert.That(BestiaryKnowledge.KnowsWeaknesses(back, "slime00"), Is.True);
            Assert.That(BestiaryKnowledge.KnowsWeaknesses(back, "wolf00"), Is.False);
        }

        [Test]
        public void Tier_by_save_and_class_id()
        {
            var s = new SaveData();
            s.Bestiary["slime00"] = E(3);
            Assert.That(BestiaryKnowledge.Tier(s, "slime00"), Is.EqualTo(BestiaryKnowledge.Stats));
            Assert.That(BestiaryKnowledge.Tier(s, "nobody"), Is.EqualTo(BestiaryKnowledge.None));
            Assert.That(BestiaryKnowledge.Knows(s, "slime00", BestiaryKnowledge.Speed), Is.True);
            Assert.That(BestiaryKnowledge.Knows(s, "slime00", BestiaryKnowledge.Elements), Is.True);
            Assert.That(BestiaryKnowledge.Knows(s, "slime00", BestiaryKnowledge.Abilities), Is.False);
        }

        [Test]
        public void Element_line_reads_the_class_multipliers()
        {
            var d = new ClassDef { Resistances = { [DamageType.Poison] = 0f, [DamageType.Fire] = 1.5f, [DamageType.Ice] = 0.5f } };
            var line = BestiaryKnowledge.ElementLine(TestKit.Real, d);
            Assert.That(line, Does.Contain("mmune to Poison"));
            Assert.That(line, Does.Contain("weak to Fire"));
            Assert.That(line, Does.Contain("resists Ice"));
            Assert.That(BestiaryKnowledge.ElementLine(TestKit.Real, new ClassDef()), Is.EqualTo("No elemental weakness or resistance"));
        }

        [Test]
        public void Element_line_names_an_element_locked_foe_by_its_one_open_element()
        {
            var d = new ClassDef();
            foreach (DamageType t in System.Enum.GetValues(typeof(DamageType))) d.Resistances[t] = t == DamageType.Lightning ? 1.5f : 0f;
            Assert.That(BestiaryKnowledge.ElementLine(TestKit.Real, d), Is.EqualTo("Immune to all but Lightning · weak to Lightning (×1.5)"));
            d.Resistances[DamageType.Lightning] = 1f;
            Assert.That(BestiaryKnowledge.ElementLine(TestKit.Real, d), Is.EqualTo("Immune to all but Lightning"));
        }

        [Test]
        public void Migration_drops_the_retired_scan_from_known_and_the_bar()
        {
            var s = new SaveData { Roster = { new HeroSave { ClassId = "knight", Known = { "scan", "taunt" }, Bar = new List<string> { "taunt", "scan", null, null, null } } } };
            s.Bestiary["slime00"] = E(0, scanned: true);
            var back = SaveSync.Sync(s);
            Assert.That(back.Roster[0].Known, Is.EqualTo(new[] { "taunt" }));
            Assert.That(back.Roster[0].Bar, Does.Not.Contain("scan"));
            Assert.That(back.Roster[0].Bar[0], Is.EqualTo("taunt"));
            Assert.That(BestiaryKnowledge.Tier(back.Bestiary["slime00"]), Is.EqualTo(BestiaryKnowledge.Stats));
        }

        [Test]
        public void No_content_references_scan()
        {
            var db = TestKit.Real;
            Assert.That(db.TryAbility("scan"), Is.Null, "the Scan ability is retired");
            foreach (var c in db.Classes.Values)
            {
                Assert.That(c.Abilities, Has.None.EqualTo("scan").IgnoreCase, c.Id);
                Assert.That(c.DefaultLoadout ?? new List<string>(), Has.None.EqualTo("scan").IgnoreCase, c.Id);
            }
            // Any JSON value naming the ability id (a kit, a skill-tree node, a shop) — VFX names like "ScanRays" don't count.
            var id = new Regex("\"scan\"", RegexOptions.IgnoreCase);
            foreach (var f in Directory.GetFiles(TestKit.ContentDir, "*.json"))
                Assert.That(id.IsMatch(File.ReadAllText(f)), Is.False, Path.GetFileName(f));
        }
    }
}
