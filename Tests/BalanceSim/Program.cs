using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Bot;
using Convergence.Core.Content;
using Convergence.Meta;
using MindAttic.Telemetry;

namespace Convergence.BalanceSim
{
    /// <summary>GG-T3089: plays a fresh save through the full-game storyline (<see cref="ContentDb.FullGameId"/>, cdos) with
    /// <see cref="HeroBot"/> in battle and <see cref="CampRoutine"/> at camp, seeded, and writes every balance event of the
    /// run into one Telemetry session (<c>scope</c> <c>run</c>, docs/BALANCE_DATA.md 1-2) through <see cref="BalanceLog.Sink"/>.
    /// The loop is Test Mode's (TestLoop.PickStage, TestCycle.Begin's headless story beats, TestLoop.Walk's road), on a fresh
    /// save that meets its Camp NPCs through the story rather than all at once. Profiles, difficulty, the Prologue storyline
    /// and overrides are GG-T3090.
    /// Usage: BalanceSim [--seed N] [--runs N] [--max-cycles N] [--content DIR] [--out DIR]</summary>
    public static class Program
    {
        /// <summary>Modelled play time (BALANCE_DATA.md 2, build <c>sim</c>: sim seconds are modelled), so <c>playSeconds</c>
        /// grows the way a player's would: seconds per party turn, per road step and per camp visit.</summary>
        const double SecondsPerPartyTurn = 6, SecondsPerRoadStep = 4, SecondsPerCamp = 45;

        public static int Main(string[] args)
        {
            int seed = IntArg(args, "--seed", 1), runs = IntArg(args, "--runs", 1), maxCycles = IntArg(args, "--max-cycles", 2000);
            string contentDir = Arg(args, "--content") ?? Path.Combine(RepoRoot(), "Assets", "Convergence", "Resources", "Content");
            string outDir = Arg(args, "--out");
            BattleEngine.StrictTiles = false;
            for (int r = 0; r < runs; r++)
            {
                var c = ContentLoader.Load(name =>
                {
                    var p = Path.Combine(contentDir, name + ".json");
                    return File.Exists(p) ? File.ReadAllText(p) : null;
                });
                var (finished, cycles) = PlayRun(c, seed + r, maxCycles, outDir);
                Console.WriteLine($"[BalanceSim] run {r + 1}/{runs} seed {seed + r}: {(finished ? "finished" : "not finished")} in {cycles} cycles");
            }
            return 0;
        }

        /// <summary>One run: a fresh save, one Telemetry session, the loop until the main campaign's Ending stage is cleared,
        /// nothing is launchable, or <paramref name="maxCycles"/>.</summary>
        public static (bool finished, int cycles) PlayRun(ContentDb c, int seed, int maxCycles, string outDir)
        {
            var storyline = c.FullGame;
            var options = new TelemetryOptions { AppName = "Convergence", AppVersion = "sim" };
            if (!string.IsNullOrEmpty(outDir)) options.OutputRoot = outDir;
            var tags = new TelemetryData
            {
                ["product"] = ProductSheet.FullGameId, ["difficulty"] = DifficultyTable.Neutral, ["build"] = "sim", ["source"] = "sim",
                ["monetized"] = false, ["run"] = Guid.NewGuid().ToString(), ["storyline"] = storyline?.Id ?? ContentDb.FullGameId,
                ["scope"] = "run", ["balanceSchema"] = BalanceLog.Schema,
            };
            var session = Telemetry.Begin(options, "convergence", seed, null, tags);
            var rng = new Rng(seed);
            var s = NewSave(c, storyline);
            BalanceLog.BeginRun();
            BalanceLog.Sink = new SessionSink(session);
            string ending = Story.EndingStage(c);
            bool finished = false, wiped = false;
            int losses = 0, cycle = 0, battleSeed = seed * 100000;
            try
            {
                for (; cycle < maxCycles && !finished; cycle++)
                {
                    string stageId = TestLoop.PickStage(c, s, losses);
                    if (stageId == null) break;
                    EnterChapter(c, s, storyline, stageId);
                    TestCycle.Begin(c, s, stageId, cycle + 1);
                    if (TestLoop.Walks(c, s, stageId, losses))
                    {
                        var walk = TestLoop.Walk(c, s, stageId, b => Fight(c, s, b.Stage.Id, battleSeed++, 900), seed: battleSeed, rightAfterWipe: wiped);
                        wiped = walk.Wiped;
                        s.PlaySeconds += walk.Steps * SecondsPerRoadStep;
                        if (walk.Lost) { losses++; Camp(c, s, rng); continue; }
                    }
                    var report = Fight(c, s, stageId, battleSeed++, 3000);
                    losses = report.Victory || report.Withdrawn ? 0 : losses + 1;
                    if (report.Victory && ending != null && IdMatch.Same(stageId, ending)) finished = true;
                    Camp(c, s, rng);
                }
            }
            finally
            {
                BalanceLog.Sink = null;
                session.FinishAsync(new { finished, cycles = cycle, partyLevel = Progression.PartyLevel(s), gold = s.Gold, playSeconds = s.PlaySeconds })
                    .GetAwaiter().GetResult();
            }
            return (finished, cycle);
        }

        /// <summary>A fresh save as a new player has it after the opening: the small starting party, the tutorial, drills
        /// and onboarding done (screens the sim does not play), on the full-game storyline. Camp NPCs join at their story
        /// beats (TestCycle.Begin plays them headlessly), unlike Test Mode's every-NPC save.</summary>
        static SaveData NewSave(ContentDb c, StorylineDef storyline)
        {
            var s = Progression.NewGame(c, "Sim");
            s.TutorialDone = true;
            Drills.MarkAllCleared(c, s);
            Onboarding.Finish(s);
            Story.MarkAllChaptersSeen(c, s);
            s.StorylineId = storyline?.Id ?? ContentDb.FullGameId;
            return s;
        }

        /// <summary>The full game's chapters are its regions (Storylines.ValidateFullGame), so the chapter is the stage's region's.</summary>
        static void EnterChapter(ContentDb c, SaveData s, StorylineDef storyline, string stageId)
        {
            var region = c.ThemeOf(stageId)?.Id;
            var chapter = storyline?.Chapters?.Find(ch => ch != null && IdMatch.Same(ch.Region, region));
            if (chapter != null) s.ChapterId = chapter.Id;
        }

        static BattleReport Fight(ContentDb c, SaveData s, string stageId, int seed, int maxActions)
        {
            var st = BotRunner.Play(c, BattleFactory.Build(c, s, stageId, seed), new HeroBot(seed), maxActions);
            s.PlaySeconds += st.Results.PartyTurns * SecondsPerPartyTurn;
            return BattleFactory.Commit(c, s, st);
        }

        static void Camp(ContentDb c, SaveData s, Rng rng)
        {
            CampRoutine.Run(c, s, null, new Rng(rng.Range(0, int.MaxValue)));
            s.PlaySeconds += SecondsPerCamp;
        }

        /// <summary>Forwards each balance event to the run's session as an Event line (name, payload = fields).</summary>
        sealed class SessionSink : IBalanceLog
        {
            readonly ITelemetrySession session;
            public SessionSink(ITelemetrySession session) => this.session = session;
            public void Record(string name, IReadOnlyDictionary<string, object> fields) =>
                session.RecordEvent(name, new Dictionary<string, object>(fields.ToDictionary(kv => kv.Key, kv => kv.Value)));
        }

        static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Assets", "Convergence"))) dir = dir.Parent;
            return dir?.FullName ?? Directory.GetCurrentDirectory();
        }

        static string Arg(string[] args, string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        static int IntArg(string[] args, string name, int fallback) => int.TryParse(Arg(args, name), out var v) ? v : fallback;
    }
}
