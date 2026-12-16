using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>Wall shapes by family (GG-T3292, GG-T3275 decisions 2, 3 and 5): a shield is one Front wall, a harness |_| is
    /// Front + Left + Right with each flank ceil(front / 2) and the back open, a shell walls all four sides.</summary>
    public class WallShapeTests
    {
        private static readonly string[] Harness =
        {
            "ceramicknight00", "ceramicknight01", "ceramicknight02", "ceramicknight03", "ceramicknight04", "ceramicknight05", "ceramicknight06",
            "templar00", "templar01", "templar02", "templar03", "templar04", "templar05",
            "wraithknight01", "heavytrooper02", "mechaarmor00", "mechaarmor01", "mechaarmor02", "minotaur02", "cathedralcolossus",
        };

        private static readonly Dictionary<string, int> Shell = new() { ["ironbarkgolem"] = 3, ["crystalbrute"] = 2, ["anchorhulk"] = 2 };

        private static readonly string[] Shield =
        {
            "soldier00", "soldier01", "soldier02", "soldier03", "captain", "moorcaptain", "collector", "holdwright", "holdram", "holdmarksman",
            "chainwarden", "hookthrower", "lampsnuffer", "spireshover", "shardcaller", "gloommender", "stormcaller", "duskmimic", "voidsentinel",
            "heavytrooper04", "hellspawn04", "shardskitter", "tidestrider", "spireburrower", "pitlurker", "duskstalker",
        };

        private static int Wall(ClassDef c, PlateSide side) => c.Plates.Where(w => w.Side == side).Sum(w => w.Pips);

        [Test]
        public void A_harness_walls_front_and_flanks_and_leaves_the_back_open()
        {
            foreach (var id in Harness)
            {
                var c = Real.Classes[id];
                Assert.That(c.Plates.Select(w => w.Side).OrderBy(s => s), Is.EqualTo(new[] { PlateSide.Front, PlateSide.Right, PlateSide.Left }.OrderBy(s => s)), id);
                Assert.That(Wall(c, PlateSide.Back), Is.EqualTo(0), id + ": the back is open");
            }
            var knight = Real.Classes["ceramicknight00"];
            Assert.That((Wall(knight, PlateSide.Front), Wall(knight, PlateSide.Left), Wall(knight, PlateSide.Right)), Is.EqualTo((5, 3, 3)));
            var bouncer = Real.Classes["minotaur02"];
            Assert.That((Wall(bouncer, PlateSide.Front), Wall(bouncer, PlateSide.Left), Wall(bouncer, PlateSide.Right)), Is.EqualTo((4, 2, 2)));
        }

        [Test]
        public void Every_flank_is_half_the_front_rounded_up()
        {
            foreach (var c in Real.Classes.Values.Where(c => c.Plates.Count > 0 && !Shell.ContainsKey(c.Id)))
            {
                int front = Wall(c, PlateSide.Front);
                foreach (var w in c.Plates.Where(w => w.Side == PlateSide.Left || w.Side == PlateSide.Right))
                    Assert.That(w.Pips, Is.EqualTo((front + 1) / 2), $"{c.Id} {w.Side}");
            }
        }

        [Test]
        public void A_shell_walls_all_four_sides_evenly()
        {
            foreach (var (id, pips) in Shell)
            {
                var c = Real.Classes[id];
                foreach (PlateSide side in Enum.GetValues(typeof(PlateSide)))
                    Assert.That(c.Plates.Single(w => w.Side == side).Pips, Is.EqualTo(pips), $"{id} {side}");
            }
        }

        [Test]
        public void A_shield_is_one_front_wall_and_the_tithe_collector_is_unchanged()
        {
            foreach (var id in Shield)
                Assert.That(Real.Classes[id].Plates.Select(w => w.Side), Is.EqualTo(new[] { PlateSide.Front }), id);
            var collector = Real.Classes["collector"].Plates.Single();
            Assert.That((collector.Side, collector.Pips, collector.Unyielding), Is.EqualTo((PlateSide.Front, 4, true)));
        }

        [Test]
        public void Every_walled_class_has_an_open_side_unless_it_is_a_deliberate_shell()
        {
            foreach (var c in Real.Classes.Values.Where(c => c.Plates.Count > 0))
            {
                bool sealedAll = Enum.GetValues(typeof(PlateSide)).Cast<PlateSide>().All(s => c.Plates.Any(w => w.Side == s && w.Pips > 0));
                Assert.That(sealedAll, Is.EqualTo(Shell.ContainsKey(c.Id)), c.Id + (sealedAll ? " walls every side but is not on the shell list" : " should be a shell"));
            }
        }
    }
}
