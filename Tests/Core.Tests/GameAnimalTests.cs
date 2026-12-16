using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T1777: the overworld's game animals - the grouse flies off, the boar charges (GG-T2987: the 50-animal
    /// set, deer and buffalo gone).</summary>
    public class GameAnimalTests
    {
        private static readonly string[] Animals = { "grouse00", "boar00" };

        private static ContentDb WithAnimals()
        {
            var db = Mini();
            foreach (var id in Animals) db.Classes[id] = Real.Classes[id];
            return db;
        }

        [Test]
        public void Game_animal_classes_load_and_validate()
        {
            var db = Real;
            foreach (var id in Animals)
            {
                Assert.That(db.Classes.ContainsKey(id), Is.True, id);
                var c = db.Classes[id];
                Assert.That(c.Team, Is.EqualTo(Team.Enemy), id);
                Assert.That(c.HasTag("GameAnimal"), Is.True, id);
                Assert.That(db.DropTables.ContainsKey(c.DropTable), Is.True, id);
                Assert.That(string.IsNullOrWhiteSpace(c.Description), Is.False, id);
            }
            Assert.That(db.Classes["grouse00"].Brain, Is.EqualTo(Brain.Flee));
            Assert.That(db.Classes["boar00"].Brain, Is.EqualTo(Brain.Berserker));
            Assert.That(db.Classes.Values.Count(c => c.HasTag("GameAnimal")), Is.EqualTo(50), "an even 50 game animals");
            var problems = ContentLoader.Validate(db).Where(p => Animals.Any(a => p.Contains($"class {a}:") || p.Contains($"droptable {a}"))).ToList();
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
            Assert.That(EnemyPlanner.DescribeBrain(db, Brain.Flee), Is.Not.EqualTo(EnemyPlanner.DescribeBrain(db, Brain.Hunter)));
        }

        [Test]
        public void Grouse_moves_away_from_an_adjacent_hero()
        {
            var (s, _) = Battle(WithAnimals(), Stage(("grouse00", 3, 3)), ("knight", 3, 4), ("cleric", 0, 7));
            var deer = s.Units.First(u => u.Def.Id == "grouse00" && u.Alive);
            var knight = Hero(s, "knight");
            Assert.That(deer.HpFraction, Is.EqualTo(1f), "unhurt: it runs anyway");
            Assert.That(EnemyPlanner.Retreats(s, deer), Is.True);
            var plan = EnemyPlanner.PlanStep(s, deer);
            Assert.That(plan.Manhattan(knight.Pos), Is.GreaterThan(1), $"planned {plan}");
        }

        [TestCase("boar00")]
        public void Charging_game_moves_toward_and_holds_on_its_prey(string id)
        {
            var (s, _) = Battle(WithAnimals(), Stage((id, 3, 1)), ("knight", 3, 5), ("cleric", 0, 7));
            var animal = s.Units.First(u => u.Def.Id == id && u.Alive);
            var knight = Hero(s, "knight");
            int before = animal.Pos.Manhattan(knight.Pos);
            Assert.That(EnemyPlanner.PlanStep(s, animal).Manhattan(knight.Pos), Is.LessThan(before), "it closes in");

            animal.Pos = new Coord(3, 4);
            Assert.That(animal.IsAdjacentTo(knight), Is.True);
            Assert.That(EnemyPlanner.PlanStep(s, animal).Manhattan(knight.Pos), Is.EqualTo(1), "adjacent, it stays to strike");
            Assert.That(EnemyPlanner.Retreats(s, animal), Is.False);
        }
    }
}
