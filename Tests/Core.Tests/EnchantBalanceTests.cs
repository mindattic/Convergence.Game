using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T2459 (part of GG-T2285): the Enchantress joins after The Arkgrave I (<c>swamp-01</c>, stage 10), not
    /// at the first launch her prices were set for, so her enchants are checked against what the campaign drops and pays
    /// by then. Stage pay is BIBLE §25.12's measured band: about 210-270 G a stage early, 400-600 G from Lv 9.</summary>
    public class EnchantBalanceTests
    {
        private static ContentDb C => TestKit.Real;

        /// <summary>Her join stage (GG-T537).</summary>
        private const string JoinStage = "swamp-01";
        /// <summary>The low end of a stage's pay around her join (BIBLE §25.12).</summary>
        private const int StagePayAtJoin = 210;
        /// <summary>The low end of a stage's pay once Master tiers open (from about Lv 9, BIBLE §25.12).</summary>
        private const int StagePayLate = 400;
        /// <summary>A Wagon level should pay for itself within this many Master armor enchants.</summary>
        private const int WagonPaybackEnchants = 12;

        private static List<StageDef> Campaign() => C.Stages.Values.Where(s => !s.IsTest).ToList();

        /// <summary>Every item a foe on <paramref name="stage"/> can drop.</summary>
        private static IEnumerable<string> Drops(StageDef stage)
        {
            foreach (var w in stage.Waves ?? new List<WaveDef>())
                foreach (var e in w.Enemies ?? new List<SpawnDef>())
                {
                    var cls = C.TryClass(e.Class);
                    if (cls?.DropTable == null || !C.DropTables.TryGetValue(cls.DropTable, out var t)) continue;
                    foreach (var d in t.Entries) if (d.Chance > 0f) yield return d.Item;
                }
        }

        private static HashSet<string> DropsThrough(int lastIndex) =>
            new HashSet<string>(Campaign().Take(lastIndex + 1).SelectMany(Drops), StringComparer.OrdinalIgnoreCase);

        [Test]
        public void Every_apprentice_armor_enchant_is_makeable_the_day_she_joins()
        {
            int join = Campaign().FindIndex(s => string.Equals(s.Id, JoinStage, StringComparison.OrdinalIgnoreCase));
            Assert.That(join, Is.GreaterThanOrEqualTo(0), JoinStage);
            var have = DropsThrough(join);
            foreach (var e in C.ArmorEnchants.Values.Where(e => e.Tier == 1))
                foreach (var i in e.Inputs)
                    Assert.That(have, Does.Contain(i.Item), $"{e.Id} needs {i.Item}, which no stage up to {JoinStage} drops");
        }

        [Test]
        public void Every_master_armor_enchant_drops_somewhere_and_master_rank_is_reachable()
        {
            var have = DropsThrough(Campaign().Count - 1);
            foreach (var e in C.ArmorEnchants.Values.Where(e => e.Tier >= 3))
                foreach (var i in e.Inputs)
                    Assert.That(have, Does.Contain(i.Item), $"{e.Id} needs {i.Item}, which no campaign stage drops");
            var s = Progression.NewGame(C, "T");
            for (int n = 0; n < 200 && !StationProgress.IsUnlocked(s, StationKind.Alchemist, 3); n++)
                StationProgress.Gain(s, StationKind.Alchemist, Crafting.CraftXp);
            Assert.That(StationProgress.IsUnlocked(s, StationKind.Alchemist, 3), Is.True, "Master within 200 crafts");
        }

        [Test]
        public void Armor_enchant_gold_sits_in_band_against_stage_pay()
        {
            foreach (var e in C.ArmorEnchants.Values)
            {
                if (e.Tier == 1) Assert.That(e.Gold, Is.LessThanOrEqualTo(StagePayAtJoin / 4), $"{e.Id}: Apprentice at most a quarter stage's pay");
                else Assert.That(e.Gold, Is.LessThanOrEqualTo(StagePayLate), $"{e.Id}: at most one stage's pay");
                Assert.That(e.Gold, Is.GreaterThan(0), e.Id);
            }
        }

        [Test]
        public void Weapon_enchant_gold_sits_in_band_against_stage_pay()
        {
            foreach (var r in C.Recipes.Values.Where(r => r.Station == CraftStation.Enchant))
            {
                Assert.That(r.Gold, Is.GreaterThan(0), r.Id);
                Assert.That(r.Gold, Is.LessThanOrEqualTo(StagePayLate), $"{r.Id}: at most one late stage's pay");
                if (r.Tier <= 1) Assert.That(r.Gold, Is.LessThanOrEqualTo(StagePayAtJoin / 2), $"{r.Id}: an Apprentice weapon enchant is at most half a stage's pay");
            }
        }

        /// <summary>Each Wagon level's discount step pays back its price within <see cref="WagonPaybackEnchants"/> Master
        /// armor enchants (the 700/1,600 G it first cost needed 23 and 53).</summary>
        [Test]
        public void The_enchanters_wagon_pays_back_within_a_dozen_master_enchants()
        {
            Assert.That(C.Caravan.TryGetValue(CaravanUpgrades.EnchanterWagon, out var wagon), Is.True);
            int master = C.ArmorEnchants.Values.Where(e => e.Tier >= 3).Max(e => e.Gold);
            float before = 0f;
            foreach (var lvl in wagon.Levels)
            {
                float saved = master * (lvl.Value - before);
                Assert.That(saved, Is.GreaterThan(0f));
                Assert.That(lvl.Cost / saved, Is.LessThanOrEqualTo(WagonPaybackEnchants), $"{lvl.Text}: {lvl.Cost} G");
                before = lvl.Value;
            }
        }
    }
}
