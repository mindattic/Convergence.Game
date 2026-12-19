using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3569: a saved hero whose bar holds a Skill/Spell its class no longer has (retired by the ability roster)
    /// loads safely: the move leaves the bar, the slot takes a class DefaultLoadout ability, items and owned moves stay.</summary>
    public class RetiredBarMovesTests
    {
        private static (SaveData s, HeroSave h, string retired) Setup(string classId)
        {
            var c = Real;
            var s = Progression.NewGame(c, "Retired-bar");
            var h = s.Hero(classId) ?? Progression.NewHero(c, classId);
            if (!s.Roster.Contains(h)) s.Roster.Add(h);
            var def = c.Class(classId);
            var board = HeroBoard.BoardAbilities(c, h);
            var retired = c.Abilities.Values.First(a => (a.Kind == AbilityKind.Skill || a.Kind == AbilityKind.Spell)
                                                        && !def.Abilities.Contains(a.Id) && !board.Contains(a.Id)).Id;
            return (s, h, retired);
        }

        [Test]
        public void A_retired_move_on_the_bar_is_replaced_from_the_loadout()
        {
            var (s, h, retired) = Setup("barbarian");
            var def = Real.Class("barbarian");
            h.Bar[0] = retired;
            h.Known.Add(retired);
            var items = h.Bar.Where(e => e != null && e.StartsWith("item:")).ToList();
            SaveSync.Sync(s, Real);
            Assert.That(h.Bar, Does.Not.Contain(retired));
            Assert.That(h.Bar[0] == null || def.DefaultLoadout.Contains(h.Bar[0]), Is.True, h.Bar[0]);
            Assert.That(h.Bar.Where(e => e != null && e.StartsWith("item:")).ToList(), Is.EqualTo(items));
            Assert.That(h.Bar.Count, Is.EqualTo(Progression.MaxBarSlots));
        }

        [Test]
        public void An_unknown_id_leaves_the_bar_and_a_clean_bar_is_untouched()
        {
            var (s, h, _) = Setup("barbarian");
            var before = h.Bar.ToList();
            SaveSync.Sync(s, Real);
            Assert.That(h.Bar, Is.EqualTo(before), "a new hero's bar is all owned moves");
            h.Bar[1] = "no_such_ability_gg_t3569";
            SaveSync.Sync(s, Real);
            Assert.That(h.Bar, Does.Not.Contain("no_such_ability_gg_t3569"));
            foreach (var id in h.Bar.Where(e => e != null && !e.StartsWith("item:")))
                Assert.That(Real.TryAbility(id), Is.Not.Null, id);
        }
    }
}
