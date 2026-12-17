using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.App.Tests
{
    /// <summary>GG-T3293: the walls lesson points only at a foe walled on two or more sides, and the refused-slide hint shows
    /// once per profile.</summary>
    public class WallsLessonTests
    {
        private static Unit Foe(params PlateSide[] sides)
        {
            var u = new Unit { Team = Team.Enemy, Hp = 10, Def = new ClassDef { Id = "foe", Name = "Foe" } };
            foreach (var side in sides) u.AddWall(side, 3, false);
            return u;
        }

        [Test]
        public void The_walls_lesson_marks_a_two_wall_foe()
        {
            var s = new BattleState();
            var knight = Foe(PlateSide.Front, PlateSide.Left, PlateSide.Right);
            s.Units.Add(Foe(PlateSide.Front));
            s.Units.Add(knight);
            Assert.That(BattleScreen.WallsLessonFoe(s), Is.SameAs(knight));
        }

        [Test]
        public void The_walls_lesson_never_marks_a_front_only_foe_or_a_broken_flank()
        {
            var s = new BattleState();
            s.Units.Add(Foe(PlateSide.Front));
            var cracked = Foe(PlateSide.Front, PlateSide.Left);
            cracked.Walls[1].Pips = 0;
            s.Units.Add(cracked);
            Assert.That(BattleScreen.WallsLessonFoe(s), Is.Null);
        }

        [Test]
        public void The_refused_slide_hint_shows_once_per_profile()
        {
            var save = new SaveData();
            Assert.That(Coach.TakeWallHint(save), Is.True, "the first refused slide shows it");
            Assert.That(Coach.TakeWallHint(save), Is.False, "never again on this profile");
            Assert.That(Coach.TakeWallHint(new SaveData()), Is.True, "another profile sees it once too");
            Coach.ResetAll(save);
            Assert.That(Coach.TakeWallHint(save), Is.True, "Replay tutorials shows it again");
        }
    }
}
