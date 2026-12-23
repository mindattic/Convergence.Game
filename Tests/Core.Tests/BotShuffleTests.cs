using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Bot;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3769: a party that has drawn no blood for a few windows stops going round: a board it already stood in
    /// costs it, whichever hero holds which tile, and it strikes an armored coil member for its share of the blow.</summary>
    public class BotShuffleTests
    {
        private static object Get(HeroBot bot, string field) =>
            typeof(HeroBot).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(bot);

        private static void Stall(HeroBot bot, int windows) =>
            typeof(HeroBot).GetField("stalled", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(bot, windows);

        [Test]
        public void A_stalled_party_pays_for_trading_places_and_not_for_a_new_board()
        {
            var (s, _) = Battle(Mini(), Stage(("tank", 4, 2), ("tank", 4, 3)), ("knight", 3, 2), ("cleric", 3, 3), ("mage", 0, 7));
            var bot = new HeroBot(7);
            var key = (ulong)typeof(HeroBot).GetMethod("BoardKey", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { s, null });
            ((Dictionary<ulong, int>)Get(bot, "stoodIn"))[key] = 2; // the party has stood here twice
            var penalty = typeof(HeroBot).GetMethod("RepeatPenalty", BindingFlags.NonPublic | BindingFlags.Instance);
            float Cost(string cls, List<Coord> path) => (float)penalty.Invoke(bot, new object[] { s, BattleEngine.PreviewMove(s, Hero(s, cls).Id, path) });

            Stall(bot, HeroBot.RepeatAfter - 1);
            Assert.That(Cost("knight", P((3, 3))), Is.EqualTo(0f), "a party that has just drawn blood arranges itself freely");
            Stall(bot, HeroBot.RepeatAfter);
            Assert.That(Cost("knight", P((3, 3))), Is.EqualTo(2 * HeroBot.RepeatCost), "knight and cleric trading places is the same board");
            Assert.That(Cost("mage", P((1, 7))), Is.EqualTo(0f), "a tile nobody held is a new one");
        }

        /// <summary>A coil standing straight down column 2: head (2,4), body (2,3), tail (2,2).</summary>
        private static (BattleState s, Unit head, Unit body, Unit cleric) Coil()
        {
            var db = Mini();
            db.Classes["naga"] = new ClassDef { Id = "naga", Name = "Naga", Team = Team.Enemy, Tags = { "Boss" }, BaseStats = new Stats { Strength = 5, Vitality = 20, Speed = 12, Agility = 5 }, SnakeSegments = 2, MoveRange = 1 };
            var (s, _) = Battle(db, Stage(("naga", 2, 4)), ("knight", 0, 6), ("cleric", 5, 6), ("mage", 0, 7));
            var coil = s.Units.Where(u => u.IsSnakeMember).OrderBy(u => u.SnakeIndex).ToList();
            for (int i = 0; i < coil.Count; i++) coil[i].Pos = new Coord(2, 4 - i);
            Assert.That(BattleEngine.IsArmored(s, coil[0]) && BattleEngine.IsArmored(s, coil[1]) && !BattleEngine.IsArmored(s, coil[2]), Is.True);
            return (s, coil[0], coil[1], Hero(s, "cleric"));
        }

        [TestCase(0, false, -1f)]
        [TestCase(HeroBot.RepeatAfter, false, 2.5f)]
        [TestCase(0, true, -1f)]
        [TestCase(HeroBot.RepeatAfter, true, 2.5f)]
        public void Only_a_stalled_party_takes_the_armored_share(int bloodless, bool atHead, float worth)
        {
            var (s, head, body, cleric) = Coil();
            var foe = atHead ? head : body;
            Hero(s, "knight").Pos = new Coord(1, foe.Pos.Y);
            cleric.Pos = new Coord(4, foe.Pos.Y);
            var pv = BattleEngine.PreviewMove(s, cleric.Id, P((3, foe.Pos.Y)));
            Assert.That(pv.Pincers.Single().Opponents, Is.EqualTo(new List<Unit> { foe }));

            var bot = new HeroBot(7);
            Stall(bot, bloodless);
            var score = typeof(HeroBot).GetMethod("ScoreMove", BindingFlags.NonPublic | BindingFlags.Instance);
            float with = (float)score.Invoke(bot, new object[] { s, pv, cleric });
            pv.Pincers[0].Opponents.Clear(); // the same drag with nobody trapped
            float without = (float)score.Invoke(bot, new object[] { s, pv, cleric });
            Assert.That(with - without, Is.EqualTo(worth).Within(0.05f));
        }

        [Test]
        public void A_party_that_can_draw_no_blood_keeps_finding_new_boards()
        {
            // A Heavy foe in the corner has no two opposite sides to stand on and won't slide out of it, so no pincer ever
            // lands, and nobody holds an ability.
            var a = Boards(11);
            Assert.That(a.Count, Is.GreaterThan(20), "the bot keeps moving");
            Assert.That(a.GroupBy(b => b).Max(g => g.Count()), Is.LessThanOrEqualTo(8), "no board is gone back to over and over");
            Assert.That(Boards(11), Is.EqualTo(a), "the same seed plays the same way");
        }

        /// <summary>The tiles the party held after each of its moves in 60 commands, whoever stood on which.</summary>
        private static List<string> Boards(int seed)
        {
            var db = Mini();
            db.Classes["tank"].Heavy = true;
            var (s, _) = Battle(db, Stage(("tank", 0, 0)), ("knight", 1, 0), ("cleric", 0, 1), ("mage", 1, 1));
            var bot = new HeroBot(seed);
            var boards = new List<string>();
            for (int i = 0; i < 60 && !s.IsOver; i++)
            {
                var cmd = bot.Decide(s);
                BattleEngine.Apply(s, cmd);
                if (cmd is MoveCommand) boards.Add(string.Join(" ", s.LivingList(Team.Hero).Select(h => h.Pos).OrderBy(p => p.Y).ThenBy(p => p.X)));
            }
            return boards;
        }
    }
}
