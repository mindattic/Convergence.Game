using System.Linq;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3293: "walls" is a lesson a stage may name, and the tutorial scene that stages it brings on a foe walled on
    /// two or more sides (the plate scene stays a Front-only soldier).</summary>
    public class WallsLessonContentTests
    {
        [Test]
        public void Walls_follows_plate_in_the_lesson_ids()
        {
            var ids = StageLessonDef.Ids.ToList();
            Assert.That(ids.IndexOf("walls"), Is.EqualTo(ids.IndexOf("plate") + 1));
        }

        [Test]
        public void The_walls_scene_stages_a_foe_with_two_or_more_walls()
        {
            var scenes = Real.Stages.Values.SelectMany(s => s.Scenes ?? new System.Collections.Generic.List<TutorialSceneDef>()).ToList();
            var walls = scenes.Where(sc => sc.Id == "walls").ToList();
            Assert.That(walls, Is.Not.Empty);
            foreach (var sc in walls) Assert.That(Real.Classes[sc.Class].Plates.Count(w => w.Pips > 0), Is.GreaterThanOrEqualTo(2), sc.Class);
            foreach (var sc in scenes.Where(sc => sc.Id == "plate")) Assert.That(Real.Classes[sc.Class].Plates.Count, Is.EqualTo(1), sc.Class);
        }
    }
}
