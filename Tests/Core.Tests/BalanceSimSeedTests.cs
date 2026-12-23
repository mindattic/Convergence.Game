using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.BalanceSim;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Bot;
using Convergence.Core.Rules;
using Convergence.Meta;
using Newtonsoft.Json;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T3776: one BalanceSim seed is one campaign, whatever the machine's clock says and whatever the process
    /// played before it.</summary>
    public class BalanceSimSeedTests
    {
        /// <summary>The start of a BalanceSim campaign, pinned as BalanceSim pins it: battles, roads and camps. Every save
        /// field (gear, gold, bag, stamps) after each cycle, as JSON.</summary>
        private static List<string> Play(int seed, int cycles)
        {
            var c = TestKit.FreshReal();
            SimClock.PinStatics(seed);
            var s = SimClock.Pin(Progression.NewGame(c, "Sim"), seed);
            s.TutorialDone = true;
            Drills.MarkAllCleared(c, s);
            Onboarding.Finish(s);
            Story.MarkAllChaptersSeen(c, s);
            var rng = new Rng(seed);
            int battle = seed * 100000;
            BattleReport Fight(string id, int battleSeed, int actions)
            {
                var st = BotRunner.Play(c, BattleFactory.Build(c, s, id, battleSeed, DifficultyTable.Default), new HeroBot(battleSeed), actions, null);
                s.PlaySeconds += st.Results.PartyTurns * 6;
                return BattleFactory.Commit(c, s, st, SimClock.Now(s));
            }
            var after = new List<string>();
            for (int i = 0, losses = 0; i < cycles; i++)
            {
                string stage = TestLoop.PickStage(c, s, losses);
                TestCycle.Begin(c, s, stage, 0);
                bool lost = TestLoop.Walks(c, s, stage, losses)
                    && TestLoop.Walk(c, s, stage, b => Fight(b.Stage.Id, battle++, 900), seed: battle).Lost;
                losses = !lost && Fight(stage, battle++, 3000).Victory ? 0 : losses + 1;
                CampRoutine.Run(c, s, null, new Rng(rng.Range(0, int.MaxValue)));
                after.Add(JsonConvert.SerializeObject(s, SaveFiles.Settings));
            }
            return after;
        }

        [Test]
        public void The_same_seed_plays_the_same_campaign_twice_and_another_seed_does_not()
        {
            var first = Play(7, 5);
            var other = Play(8, 5);
            Assert.That(Play(7, 5), Is.EqualTo(first), "seed 7 played differently the second time, after another seed's run");
            Assert.That(other.Last(), Is.Not.EqualTo(first.Last()));
        }

        [Test]
        public void The_seed_sets_the_shelf_and_the_clock_never_reads_the_machine()
        {
            var a = SimClock.Pin(new SaveData(), 7);
            var b = SimClock.Pin(new SaveData(), 7);
            Assert.That(SaveSeeds.ForKey(a, "bargain", 1), Is.EqualTo(SaveSeeds.ForKey(b, "bargain", 1)));
            Assert.That(SaveSeeds.ForKey(SimClock.Pin(new SaveData(), 8), "bargain", 1), Is.Not.EqualTo(SaveSeeds.ForKey(a, "bargain", 1)));
            a.PlaySeconds = 3600;
            Assert.That(SimClock.Now(a), Is.EqualTo(SimClock.Epoch.AddSeconds(7 + 3600)));
        }

        [Test]
        public void A_battle_committed_without_a_time_is_stamped_now_as_the_game_needs()
        {
            var c = TestKit.FreshReal();
            var s = Progression.NewGame(c, "Player");
            s.UpdatedUtc = SimClock.Epoch.AddYears(-20);
            string stage = c.CampaignStages()[0].Id;
            var before = DateTime.UtcNow;
            BattleFactory.Commit(c, s, BotRunner.Play(c, BattleFactory.Build(c, s, stage, 1, DifficultyTable.Default), new HeroBot(1), 3000, null));
            Assert.That(s.UpdatedUtc, Is.InRange(before, DateTime.UtcNow));
        }
    }
}
