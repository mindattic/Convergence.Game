using System;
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
    /// GG-T3097: a fuzz pass over the engine. Seeded battles on every stage are driven by random commands a player could
    /// issue (a drag along cardinal steps, a bar slot on one of its valid targets, Guard, a Commander order, a Talk) straight
    /// through <see cref="BattleEngine.Apply"/>. Unlike the bot soak, nothing here plays well: the point is the odd corners a
    /// bot never visits. After every command nothing may have thrown, and the state must hold: HP within 0..max, one unit per
    /// tile (<see cref="TestKit.AssertInvariants"/>), and a well-formed timeline (<see cref="AssertTimelineOrdered"/>).
    /// </summary>
    public class BattleInvariantTests
    {
        private const int SeedsPerStage = 3;
        private const int CommandsPerBattle = 150;

        /// <summary>Refused commands in a row before the fuzzer hands one command to the bot, so a battle keeps moving.</summary>
        private const int RefusalsBeforeBot = 4;

        [TestCase(1)]
        [TestCase(2)]
        public void Random_legal_commands_never_throw_or_break_invariants(int round)
        {
            var db = Real;
            int index = 0;
            foreach (var stage in db.StageOrder)
            {
                index++;
                for (int seed = 1; seed <= SeedsPerStage; seed++)
                {
                    int battleSeed = round * 104729 + seed * 7919 + index;
                    int level = stage.IsTest ? 5 : Math.Max(1, index);
                    var setup = new BattleSetup
                    {
                        Stage = stage, Seed = battleSeed, UnlockedSlots = 5, RecommendedLevel = stage.IsTest ? 1 : index,
                        Party = ContentAndSoakTests.StarterParty(db, level), TurnMode = SoakTurnMode, ActionEconomy = SoakActionEconomy,
                    };
                    PlayRandom(db, setup, new Random(battleSeed), $"{stage.Id} seed {battleSeed}");
                }
            }
        }

        private static void PlayRandom(ContentDb db, BattleSetup setup, Random rng, string label)
        {
            var created = new List<BattleEvent>();
            BattleState s;
            try { s = BattleEngine.Create(db, setup, created); }
            catch (Exception ex) { Assert.Fail($"{label}: Create threw {ex}"); return; }
            Check(s, created, label, "create");

            var bot = new HeroBot(setup.Seed);
            int refusedInARow = 0;
            for (int i = 0; i < CommandsPerBattle && !s.IsOver; i++)
            {
                var cmd = refusedInARow >= RefusalsBeforeBot ? bot.Decide(s) : RandomCommand(s, rng);
                List<BattleEvent> ev = null;
                try { ev = BattleEngine.Apply(s, cmd); }
                catch (Exception ex) { Assert.Fail($"{label}, command {i} ({cmd}): Apply threw {ex}"); }
                Check(s, ev, label, $"command {i} ({cmd})");
                bool acted = ev.Exists(e => e is PlayerControlEvent || e is BattleEndedEvent);
                refusedInARow = acted ? 0 : refusedInARow + 1;
                Assert.That(refusedInARow, Is.LessThanOrEqualTo(RefusalsBeforeBot + 5),
                    $"{label}: stuck, {cmd} refused again after the bot took over ({string.Join("; ", ev)})");
            }
        }

        private static void Check(BattleState s, List<BattleEvent> ev, string label, string at)
        {
            Assert.That(ev, Is.Not.Null, $"{label}, {at}: no event list");
            try
            {
                AssertInvariants(s);
                AssertEventInvariants(ev);
                AssertTimelineOrdered(s);
            }
            catch (AssertionException ex) { throw new AssertionException($"{label}, after {at}: {ex.Message}", ex); }
        }

        /// <summary>
        /// The timeline is append-only in queue order: every entry carries a fresh id (<see cref="BattleState.NextEntryId"/>)
        /// and none is ever inserted or re-sorted, so ids ascend down the list. Each unit holds at most one turn icon; a turn
        /// icon's load sits in 0..BarLength with no negative stun or recovery; a cast never has negative ticks left; and
        /// every entry's arrival is a real time (ticks until it acts, or -1 for never), so the arrival order is well defined.
        /// </summary>
        public static void AssertTimelineOrdered(BattleState s)
        {
            int prev = 0;
            var turnOwners = new HashSet<int>();
            foreach (var e in s.Timeline)
            {
                Assert.That(e.Id, Is.GreaterThan(prev), $"timeline entry {e.Id} out of queue order (after {prev})");
                Assert.That(e.Id, Is.LessThan(s.NextEntryId), $"timeline entry {e.Id} has an id not yet issued");
                prev = e.Id;
                switch (e.Kind)
                {
                    case TimelineKind.Turn:
                        Assert.That(turnOwners.Add(e.OwnerId), Is.True, $"unit {e.OwnerId} holds two turn icons");
                        Assert.That(e.Ip, Is.InRange(0, BattleConfig.BarLength), $"turn icon {e.Id} load");
                        Assert.That(e.StunTicks, Is.GreaterThanOrEqualTo(0), $"turn icon {e.Id} stun");
                        Assert.That(e.RecoverTicks, Is.GreaterThanOrEqualTo(0), $"turn icon {e.Id} recovery");
                        break;
                    case TimelineKind.Cast:
                        Assert.That(e.RemainingTicks, Is.GreaterThanOrEqualTo(0), $"cast {e.Id} ticks left");
                        break;
                }
                Assert.That(BattleEngine.TicksUntilAct(s, e), Is.GreaterThanOrEqualTo(-1), $"entry {e.Id} arrival");
            }
        }

        /// <summary>One command the player could issue now, picked at random. Guard is always on the list.</summary>
        private static BattleCommand RandomCommand(BattleState s, Random rng)
        {
            var options = new List<BattleCommand> { new ForfeitTurnForAbilityCurrencyCommand { HeldSeconds = (float)rng.NextDouble() } };
            if (s.Phase == BattlePhase.PlayerInput)
            {
                var heroes = TurnRules.HeroesLeftToAct(s);
                foreach (var h in heroes)
                {
                    if (BattleEngine.CanMove(s, h.Id)) options.Add(RandomMove(s, h, rng));
                    for (int slot = 0; slot < h.Bar.Count; slot++)
                    {
                        var a = BattleEngine.SlotAbility(s, h, slot);
                        if (a == null) continue;
                        if (a.Mode == TargetMode.Auto) { options.Add(new UseSlotCommand { HeroId = h.Id, Slot = slot, Target = h.Pos }); continue; }
                        var targets = BattleEngine.ValidTargets(s, h.Id, slot);
                        if (targets.Count > 0) options.Add(new UseSlotCommand { HeroId = h.Id, Slot = slot, Target = targets[rng.Next(targets.Count)] });
                    }
                    foreach (var u in s.Units)
                        if (Recruitment.CanTalk(s, h, u)) options.Add(new TalkCommand { HeroId = h.Id, TargetId = u.Id });
                }
                var orders = BattleEngine.LegalOrders(s);
                if (orders.Count > 0) options.Add(orders[rng.Next(orders.Count)]);
            }
            return options[rng.Next(options.Count)];
        }

        /// <summary>A drag of 1..6 cardinal steps from the hero's tile, each onto a walkable tile not yet in the path. It
        /// may walk into a foe or a wall: refusing or stopping it there is the engine's job, never a throw.</summary>
        private static MoveCommand RandomMove(BattleState s, Unit h, Random rng)
        {
            var path = new List<Coord>();
            var at = h.Pos;
            int steps = 1 + rng.Next(6);
            for (int i = 0; i < steps; i++)
            {
                var next = Coord.Cardinals.Select(d => at + d).Where(c => s.Walkable(c) && c != h.Pos && !path.Contains(c)).ToList();
                if (next.Count == 0) break;
                at = next[rng.Next(next.Count)];
                path.Add(at);
            }
            if (path.Count == 0) path.Add(h.Pos + Coord.Cardinals[rng.Next(4)]);
            return new MoveCommand { HeroId = h.Id, Path = path, HeldSeconds = BattleEngine.DragSeconds(path.Count) };
        }
    }
}
