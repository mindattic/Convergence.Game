using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3520 (owner 2026-12-19): a hero learns its four roster actives at <see cref="Progression.ActiveUnlockLevels"/>,
    /// the first at join; the loadout is four slots shared by actives and item stacks; an old 5-slot save loads as four.</summary>
    public class ActiveUnlockTests
    {
        [Test]
        public void Unlock_levels_are_one_three_six_eleven_in_roster_order()
        {
            Assert.That(Progression.MaxBarSlots, Is.EqualTo(4));
            Assert.That(Progression.ActiveUnlockLevels, Is.EqualTo(new[] { 1, 3, 6, 11 }));
            var def = Real.Class("barbarian");
            var roster = Progression.RosterActives(Real, def);
            Assert.That(roster, Has.Count.EqualTo(4));
            for (int k = 0; k < roster.Count; k++)
                Assert.That(Progression.UnlockLevel(Real, def, roster[k]), Is.EqualTo(Progression.ActiveUnlockLevels[k]), roster[k]);
            Assert.That(Progression.UnlockLevel(Real, def, "no_such_ability_gg_t3520"), Is.EqualTo(0));
        }

        [Test]
        public void A_new_hero_knows_only_its_first_active()
        {
            foreach (var def in Real.Classes.Values.Where(d => d.Team == Team.Hero && !d.IsCut))
            {
                var h = Progression.NewHero(Real, def.Id);
                var roster = Progression.RosterActives(Real, def);
                var actives = h.Known.Where(id => Progression.IsActive(Real.TryAbility(id))).ToList();
                Assert.That(actives, Is.EqualTo(new[] { roster[0] }), def.Id);
                Assert.That(h.Bar, Has.Count.EqualTo(Progression.MaxBarSlots), def.Id);
                Assert.That(h.Bar[0], Is.EqualTo(roster[0]), def.Id);
                Assert.That(h.Bar[3], Is.EqualTo("item:x_potion"), def.Id);
                Assert.That(h.Bar.Where(e => e != null && !e.StartsWith("item:")), Is.EquivalentTo(new[] { roster[0] }), def.Id);
            }
        }

        [Test]
        public void Leveling_learns_each_active_at_its_threshold_and_slots_it()
        {
            var def = Real.Class("knight");
            var roster = Progression.RosterActives(Real, def);
            var h = Progression.NewHero(Real, "knight");
            Progression.RaiseTo(Real, h, 2);
            Assert.That(h.Known.Where(roster.Contains), Is.EqualTo(roster.Take(1)));
            Progression.RaiseTo(Real, h, 3);
            Assert.That(h.Known.Where(roster.Contains), Is.EqualTo(roster.Take(2)));
            Progression.RaiseTo(Real, h, 6);
            Assert.That(h.Known.Where(roster.Contains), Is.EqualTo(roster.Take(3)));
            Assert.That(h.Bar, Is.EqualTo(new[] { roster[0], roster[1], roster[2], "item:x_potion" }), "the default loadout");
            Progression.RaiseTo(Real, h, 11);
            Assert.That(h.Known.Where(roster.Contains), Is.EqualTo(roster));
            Assert.That(h.Bar, Does.Not.Contain(roster[3]), "a full loadout keeps its potion; the player swaps the 4th active in");
        }

        [Test]
        public void A_hex_node_teaches_no_active()
        {
            var h = Progression.NewHero(Real, "barbarian");
            foreach (var id in HeroBoard.BoardAbilities(Real, h))
                Assert.That(Progression.IsActive(Real.TryAbility(id)), Is.False, id);
        }

        [Test]
        public void An_old_five_slot_save_loads_as_four_slots_keeping_the_potion()
        {
            var s = Progression.NewGame(Real, "Old-bar");
            var h = s.Hero("barbarian");
            var roster = Progression.RosterActives(Real, Real.Class("barbarian"));
            var foreign = Real.Abilities.Values.First(a => Progression.IsActive(a) && !roster.Contains(a.Id)).Id;
            h.Known = new List<string> { roster[0], roster[2], foreign };
            h.Bar = new List<string> { roster[3], roster[1], "item:x_potion", roster[2], roster[0] };
            SaveSync.Sync(s, Real);
            Assert.That(s.Roster, Does.Contain(h), "never drops a hero");
            Assert.That(h.Bar, Is.EqualTo(new[] { roster[0], roster[1], roster[2], "item:x_potion" }), "actives in roster order, the 4th dropped before the potion");
            Assert.That(h.Known, Does.Not.Contain(foreign), "an off-roster active is forgotten");
            Assert.That(h.Known.Where(roster.Contains), Is.EquivalentTo(roster), "what it had on its bar stays known");

            var before = h.Bar.ToList();
            SaveSync.Sync(s, Real);
            Assert.That(h.Bar, Is.EqualTo(before), "idempotent");
        }

        [Test]
        public void An_old_bar_of_items_keeps_its_actives_first()
        {
            var s = Progression.NewGame(Real, "Old-items");
            var h = s.Hero("cleric");
            var roster = Progression.RosterActives(Real, Real.Class("cleric"));
            h.Bar = new List<string> { "item:x_potion", "item:x_potion", roster[0], "item:x_potion", null };
            SaveSync.Sync(s, Real);
            Assert.That(h.Bar, Is.EqualTo(new[] { roster[0], "item:x_potion", "item:x_potion", "item:x_potion" }));
        }
    }
}
