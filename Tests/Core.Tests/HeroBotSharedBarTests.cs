using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Bot;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>
    /// GG-T3342 (epic GG-T3335 decision 5): HeroBot plays the Momentum arm. It spends abilities before the move that ends
    /// the party turn (a strip that sets up the pincer), keeps Momentum for a heal when a hero is low, and plays a scripted
    /// stage with no refused command.
    /// </summary>
    [NonParallelizable] // sets AbilityCostsWholeBar (process-wide): no other fixture may run while it does (GG-T3480)
    public class HeroBotSharedBarTests
    {
        // GG-T3493: these boards price abilities per segment, which only applies with the whole-bar rule off.
        private bool wholeBar;
        [SetUp] public void PerAbilityPrices() { wholeBar = BattleConfig.AbilityCostsWholeBar; BattleConfig.AbilityCostsWholeBar = false; }
        [TearDown] public void RestoreWholeBar() => BattleConfig.AbilityCostsWholeBar = wholeBar;

        private static BattleState Create(ContentDb db, StageDef stage, params (string cls, int x, int y)[] heroes)
        {
            var setup = new BattleSetup { Stage = stage, Seed = 7, UnlockedSlots = 5, ActionEconomy = ActionEconomy.SharedBar };
            foreach (var h in heroes) setup.Party.Add(new HeroSpec { ClassId = h.cls, Start = new Coord(h.x, h.y) });
            return BattleEngine.Create(db, setup, new List<BattleEvent>());
        }

        /// <summary>The goblin at (2,3) wears a 5-pip wall on its front (2,4), where the knight stands; the cleric at (0,2) can
        /// walk to its open back (2,2) and close the only pincer on offer, through the wall.</summary>
        [Test]
        public void It_strips_a_wall_and_then_pincers()
        {
            var db = Mini();
            var gob = db.Classes["goblin"];
            gob.Plate(5);
            gob.BaseStats.Vitality = 60;
            gob.DropTable = null;
            db.Abilities["sundering_blow"] = new AbilityDef
            {
                Id = "sundering_blow", Name = "Sundering Blow", Kind = AbilityKind.Skill, AbilityCurrencyCost = 1, BaseDamage = 6, SunderPips = 5, AdjacentOnly = true,
                DamageType = DamageType.Physical, Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.EnemyOnly,
            };
            var s = Create(db, Stage(("goblin", 2, 3)), ("knight", 2, 4), ("cleric", 0, 2));
            var goblin = s.Units.Single(u => u.Def.Id == "goblin");
            goblin.Facing = new Coord(0, 1);
            var knight = Hero(s, "knight");
            knight.Bar[0] = new AbilitySlot { AbilityId = "sundering_blow" };
            var bot = new HeroBot(1);

            var first = bot.Decide(s);
            Assert.That(first, Is.TypeOf<UseSlotCommand>(), "the strip comes first: it does not end the turn");
            Assert.That(((UseSlotCommand)first).HeroId, Is.EqualTo(knight.Id));
            Assert.That(((UseSlotCommand)first).Target, Is.EqualTo(goblin.Pos));
            var ev = BattleEngine.Apply(s, first);
            Assert.That(ev.OfType<AbilityRefusedEvent>().Any(), Is.False);
            Assert.That(goblin.HasPlate, Is.False, "the wall is gone");
            Assert.That(TurnRules.HasActed(s, knight), Is.False, "spending Momentum is not the knight's action");

            var second = bot.Decide(s);
            Assert.That(second, Is.TypeOf<MoveCommand>(), "then the move, on the same turn");
            var m = (MoveCommand)second;
            var pv = BattleEngine.PreviewMove(s, m.HeroId, m.Path);
            Assert.That(pv.Pincers.Any(p => p.Opponents.Any(o => o.Id == goblin.Id)), Is.True, "the move pincers the stripped goblin");
        }

        /// <summary>The knight carries a 1-segment Scorch, the cleric a 2-segment Heal; the bar holds the 1 start segment.</summary>
        private static (BattleState s, Unit knight) ReserveBoard()
        {
            var db = Mini();
            db.Abilities["heal"].AbilityCurrencyCost = 2;
            db.Abilities["scorch"] = new AbilityDef
            {
                Id = "scorch", Name = "Scorch", Kind = AbilityKind.Skill, AbilityCurrencyCost = 1, BaseDamage = 8, DamageType = DamageType.Fire,
                Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.EnemyOnly,
            };
            var s = Create(db, Stage(("goblin", 2, 2)), ("knight", 0, 7), ("cleric", 4, 7));
            var knight = Hero(s, "knight");
            knight.Bar[0] = new AbilitySlot { AbilityId = "scorch" };
            Hero(s, "cleric").Bar[0] = new AbilitySlot { AbilityId = "heal" };
            s.SetPartyAbilityCurrency(BattleConfig.AbilityCurrencySegmentPoints);
            return (s, knight);
        }

        [Test]
        public void It_holds_Ability_currency_for_a_heal_when_a_hero_is_low()
        {
            var (healthy, hk) = ReserveBoard();
            var spent = new HeroBot(1).Decide(healthy);
            Assert.That(spent is UseSlotCommand u && u.HeroId == hk.Id, Is.True, "with nobody low, the cheap Scorch is not left unspent");

            var (s, knight) = ReserveBoard();
            knight.Hp = knight.MaxHp / 5;
            Assert.That(BattleEngine.GetSlotStatus(s, Hero(s, "cleric").Id, 0), Is.EqualTo(SlotStatus.Unaffordable), "the heal needs 2 segments");
            var held = new HeroBot(1).Decide(s);
            Assert.That(held, Is.Not.TypeOf<UseSlotCommand>(), "a low knight: the segment is kept towards the heal");
            Assert.That(s.PartyAbilityCurrency, Is.EqualTo(BattleConfig.AbilityCurrencySegmentPoints));
        }

        // ── GG-T3408: weaknesses ──

        /// <summary>A knight with an equal Ice, Fire and Physical skill, two segments to spare, and goblins out of pincer reach.</summary>
        private static (BattleState s, Unit knight) ElementBoard(bool fireWeak, params (string cls, int x, int y)[] foes)
        {
            var db = Mini();
            if (fireWeak) db.Classes["goblin"].Resistances[DamageType.Fire] = 1.5f;
            foreach (var (id, type) in new[] { ("chill", DamageType.Ice), ("scorch", DamageType.Fire), ("bash", DamageType.Physical) })
                db.Abilities[id] = new AbilityDef
                {
                    Id = id, Name = id, Kind = AbilityKind.Skill, AbilityCurrencyCost = 1, BaseDamage = 8, DamageType = type,
                    Shape = TargetShape.SingleActor, Mode = TargetMode.PickActor, Filter = TargetFilter.EnemyOnly,
                };
            var s = Create(db, Stage(foes), ("knight", 0, 7));
            var knight = Hero(s, "knight");
            knight.Bar[0] = new AbilitySlot { AbilityId = "chill" };
            knight.Bar[1] = new AbilitySlot { AbilityId = "scorch" };
            knight.Bar[2] = new AbilitySlot { AbilityId = "bash" };
            s.SetPartyAbilityCurrency(3 * BattleConfig.AbilityCurrencySegmentPoints);
            return (s, knight);
        }

        private static string Cast(BattleState s, BattleCommand cmd)
        {
            Assert.That(cmd, Is.TypeOf<UseSlotCommand>());
            var u = (UseSlotCommand)cmd;
            return s.UnitById(u.HeroId).Bar[u.Slot].AbilityId;
        }

        /// <summary>Either element would fell the goblin, so its damage alone is a tie: the known weakness decides.</summary>
        [Test]
        public void It_casts_Fire_at_a_foe_known_to_be_weak_to_it()
        {
            for (int seed = 1; seed <= 8; seed++)
            {
                var (s, _) = ElementBoard(true, ("goblin", 2, 2));
                s.Units.Single(u => u.Def.Id == "goblin").Hp = 1;
                var bot = new HeroBot(seed) { KnowsKind = d => d.Id == "goblin" };
                Assert.That(Cast(s, bot.Decide(s)), Is.EqualTo("scorch"), "seed " + seed);
            }
        }

        [Test]
        public void It_probes_an_unknown_kind_it_meets_again_with_each_element_once()
        {
            var (s, _) = ElementBoard(false, ("goblin", 2, 2), ("goblin", 4, 1));
            var bot = new HeroBot(1);
            var tried = new[] { Cast(s, bot.Decide(s)), Cast(s, bot.Decide(s)) };
            Assert.That(tried, Is.EquivalentTo(new[] { "chill", "scorch" }), "both elements, before the plain blow and never the same twice");
        }

        [TestCase(0f)]
        [TestCase(0.3f)]
        public void A_scripted_stage_plays_with_no_refusals(float randomness)
        {
            var db = Real;
            var save = Convergence.Meta.Progression.NewGame(db, "Momentum");
            var setup = Convergence.Meta.BattleFactory.Build(db, save, db.CampaignStages()[0].Id, 11);
            setup.ActionEconomy = ActionEconomy.SharedBar;
            int refusals = 0;
            var final = BotRunner.Play(db, setup, new HeroBot(11, randomness), 3000, (cmd, ev, st) =>
            {
                if (cmd == null) return;
                bool acted = ev.Exists(e => e is PlayerControlEvent || e is BattleEndedEvent);
                if (!acted || ev.OfType<AbilityRefusedEvent>().Any()) refusals++;
            });
            Assert.That(final.ActionEconomy, Is.EqualTo(ActionEconomy.SharedBar));
            Assert.That(final.IsOver, Is.True, "the bot finished the stage");
            Assert.That(refusals, Is.EqualTo(0), "no command the bot sent was refused");
        }
    }
}
