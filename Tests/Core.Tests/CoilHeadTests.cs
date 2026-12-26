using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3775 (BIBLE §14.2): a coil's body falls with its head, so no body lies in a corner, out of every pincer's
    /// reach, holding the battle open.</summary>
    public class CoilHeadTests
    {
        private static ContentDb Db()
        {
            var db = Mini();
            db.Classes["naga"] = new ClassDef { Id = "naga", Name = "Naga", Team = Team.Enemy, XpReward = 10, BaseStats = new Stats { Strength = 1, Vitality = 20, Speed = 1, Agility = 0 }, SnakeSegments = 3, MoveRange = 0 };
            return db;
        }

        /// <summary>The body folded into the corner, the head at (2,1), the knight above it and the cleric about to close below.</summary>
        private static (BattleState s, List<Unit> coil) Cornered(ContentDb db, params (string cls, int x, int y)[] others)
        {
            var foes = new List<(string, int, int)> { ("naga", 2, 4) };
            foes.AddRange(others);
            var (s, _) = Battle(db, Stage(foes.ToArray()), ("knight", 0, 7), ("cleric", 5, 7));
            var coil = s.Units.Where(u => u.IsSnakeMember).OrderBy(u => u.SnakeIndex).ToList();
            Assert.That(coil.Count, Is.EqualTo(4));
            var spots = P((2, 1), (1, 1), (1, 0), (0, 0));
            for (int i = 0; i < coil.Count; i++) coil[i].Pos = spots[i];
            Hero(s, "knight").Pos = new Coord(2, 0);
            Hero(s, "cleric").Pos = new Coord(3, 2);
            return (s, coil);
        }

        private static List<BattleEvent> CloseOnTheHead(BattleState s) =>
            BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "cleric").Id, Path = P((2, 2)) });

        [Test]
        public void The_body_falls_with_the_head_front_to_back_and_the_battle_ends()
        {
            var (s, coil) = Cornered(Db());
            coil[0].Hp = 1;
            var ev = CloseOnTheHead(s);

            Assert.That(ev.OfType<DiedEvent>().Select(d => d.UnitId), Is.EqualTo(coil.Select(u => u.Id)), "one death each, head first, then down the body");
            Assert.That(s.Phase, Is.EqualTo(BattlePhase.Victory));
        }

        [Test]
        public void Each_member_pays_its_usual_xp_and_the_coil_is_one_kill()
        {
            var (s, coil) = Cornered(Db());
            coil[0].Hp = 1;
            var loot = CloseOnTheHead(s).OfType<LootEvent>().ToList();

            Assert.That(loot.Select(l => l.FromUnitId), Is.EqualTo(coil.Select(u => u.Id)), "every member pays out once");
            Assert.That(loot.Skip(1).Select(l => l.Coins), Is.All.EqualTo(0), "segments still pay no coins");
            Assert.That(s.Results.Xp, Is.EqualTo(loot.Sum(l => l.Xp)));
            Assert.That(s.Results.Kills["naga"], Is.EqualTo(1));
        }

        [Test]
        public void The_other_foes_fight_on()
        {
            var (s, coil) = Cornered(Db(), ("tank", 5, 0));
            coil[0].Hp = 1;
            CloseOnTheHead(s);

            Assert.That(coil.Any(u => u.Alive), Is.False);
            Assert.That(s.LivingList(Team.Enemy).Select(u => u.Def.Id), Is.EqualTo(new[] { "tank" }));
            Assert.That(s.IsOver, Is.False);
        }

        [Test]
        public void Cutting_the_tail_leaves_the_rest_of_the_coil_fighting()
        {
            var (s, coil) = Cornered(Db());
            // Lay the coil straight so the tail's sides are open: head (2,4) up to the tail at (2,1).
            for (int i = 0; i < coil.Count; i++) coil[i].Pos = new Coord(2, 4 - i);
            Hero(s, "knight").Pos = new Coord(1, 1);
            Hero(s, "cleric").Pos = new Coord(4, 1);
            coil[3].Hp = 1;
            BattleEngine.Apply(s, new MoveCommand { HeroId = Hero(s, "cleric").Id, Path = P((3, 1)) });

            Assert.That(coil[3].Alive, Is.False);
            Assert.That(coil.Take(3).All(u => u.Alive), Is.True);
        }

        /// <summary>GG-T3834: a head walled in by its own body, with the party out of reach.</summary>
        [Test]
        public void A_head_boxed_in_by_its_own_body_turns_round_after_three_idle_turns()
        {
            var db = Db();
            db.Classes["naga"].MoveRange = 1;
            var (s, coil) = Cornered(db);
            var spots = P((0, 0), (1, 0), (1, 1), (0, 1));
            for (int i = 0; i < coil.Count; i++) coil[i].Pos = spots[i];
            Hero(s, "knight").Pos = new Coord(5, 7);
            Hero(s, "cleric").Pos = new Coord(4, 7);
            var ev = new List<BattleEvent>();
            for (int i = 0; i < 60 && !ev.OfType<AnnounceEvent>().Any(a => a.Id == "turns-round"); i++)
            {
                Assert.That(coil[0].Pos, Is.EqualTo(spots[0]), "it can't step before it turns round");
                ev = BattleEngine.Apply(s, new ForfeitTurnForAbilityCurrencyCommand());
            }

            Assert.That(ev.OfType<AnnounceEvent>().Any(a => a.Id == "turns-round"), Is.True);
            Assert.That(coil[0].TurnsTaken, Is.EqualTo(BattleConfig.CoilTurnsRoundAfter));
            Assert.That(coil.Select(u => u.Pos), Is.EqualTo(Enumerable.Reverse(spots)), "head to tail, on the same tiles");
        }

        [Test]
        public void A_wounded_coil_never_retreats()
        {
            var (s, coil) = Cornered(Db());
            coil[0].Hp = 1;
            Assert.That(EnemyPlanner.Retreats(s, coil[0]), Is.False);
        }

        [Test]
        public void Striking_the_armored_head_down_never_costs_less_than_cutting_from_the_tail()
        {
            foreach (var def in Real.Classes.Values.Where(d => d.SnakeSegments > 0))
            {
                float headFirst = 1f / BattleConfig.ArmoredDamageShare, tailFirst = 1f + 0.5f * def.SnakeSegments; // in head HP; a segment has half
                Assert.That(headFirst, Is.GreaterThanOrEqualTo(tailFirst), $"{def.Id}: sniping the head skips the fight");
            }
        }
    }
}
