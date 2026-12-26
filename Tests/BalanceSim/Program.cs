using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Bot;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using MindAttic.Telemetry;

namespace Convergence.BalanceSim
{
    /// <summary>GG-T3089: plays a fresh save through the full-game storyline (<see cref="ContentDb.FullGameId"/>, cdos) with
    /// <see cref="HeroBot"/> in battle and <see cref="CampRoutine"/> at camp, seeded, and writes every balance event of the
    /// run into one Telemetry session (<c>scope</c> <c>run</c>, docs/BALANCE_DATA.md 1-2) through <see cref="BalanceLog.Sink"/>.
    /// The loop is Test Mode's (TestLoop.PickStage, TestCycle.Begin's headless story beats, TestLoop.Walk's road), on a fresh
    /// save that meets its Camp NPCs through the story rather than all at once.
    /// GG-T3090: <c>--profile</c> picks the player's camp and retry habits (<see cref="SimProfile"/>), <c>--difficulty</c> the
    /// dial 1..10 (default 10, the player's default and the level every balance pass targets; 0 is unscaled), <c>--storyline cdos-demo</c> plays the Prologue's chapters instead, each from
    /// its own preset save as the demo starts them, and <c>--overrides</c> applies balance multipliers in memory
    /// (<see cref="SimOverrides"/>; the content files are never written).
    /// GG-T3776: a seed replays exactly: the save's clock and every roll come from it (<see cref="SimClock"/>), never from the
    /// machine. Only the session's id, its <c>run</c> tag and its <c>atUtc</c> stamps differ between two plays of one seed.
    /// Usage: BalanceSim [--seed N] [--runs N] [--max-cycles N] [--content DIR] [--out DIR] [--profile casual|steady|greedy]
    /// [--difficulty 0..10] [--storyline cdos|cdos-demo] [--overrides file.json] [--casts file.tsv] [--stuck file.txt]
    /// [--calibrate file.tsv [--samples N] [--hp lo,hi] [--strike lo,hi]]</summary>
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
            var opts = new RunOptions();
            try
            {
                opts.Profile = SimProfile.Parse(Arg(args, "--profile"));
                opts.Difficulty = IntArg(args, "--difficulty", DifficultyTable.Default);
                if (opts.Difficulty < DifficultyTable.Neutral || opts.Difficulty > DifficultyTable.Max)
                    throw new ArgumentException($"--difficulty must be {DifficultyTable.Neutral}..{DifficultyTable.Max} ({DifficultyTable.Neutral} is unscaled)");
                opts.StorylineId = Arg(args, "--storyline") ?? ContentDb.FullGameId;
                if (!IdMatch.Same(opts.StorylineId, ContentDb.FullGameId) && !IdMatch.Same(opts.StorylineId, PrologueStorylineId))
                    throw new ArgumentException($"--storyline must be {ContentDb.FullGameId} or {PrologueStorylineId}, not '{opts.StorylineId}'");
                opts.Overrides = SimOverrides.Load(Arg(args, "--overrides"));
                opts.Casts = Arg(args, "--casts");
                opts.Stuck = Arg(args, "--stuck");
                opts.Calibrate = Arg(args, "--calibrate");
                opts.Samples = IntArg(args, "--samples", 24);
                opts.HpRange = Range(args, "--hp", opts.HpRange);
                opts.StrikeRange = Range(args, "--strike", opts.StrikeRange);
                if (opts.Calibrate != null) File.WriteAllText(opts.Calibrate, "stage\tseed\thp\tstrike\twin\tturns\tdown\t" + HurtTally.Header + "\thealth\twounds\tkits\tgold\tparty\n");
                if (opts.Casts != null) File.WriteAllText(opts.Casts, CastTally.Header + "\n");
            }
            catch (Exception e) when (e is ArgumentException || e is IOException || e is Newtonsoft.Json.JsonException)
            {
                Console.Error.WriteLine("[BalanceSim] " + e.Message);
                return 2;
            }
            BattleEngine.StrictTiles = false;
            opts.Overrides.ApplyGlobal(opts.Difficulty);
            for (int r = 0; r < runs; r++)
            {
                var c = ContentLoader.Load(name =>
                {
                    var p = Path.Combine(contentDir, name + ".json");
                    return File.Exists(p) ? File.ReadAllText(p) : null;
                });
                opts.Overrides.ApplyContent(c);
                var storyline = c.TryStoryline(opts.StorylineId);
                if (storyline == null && !IdMatch.Same(opts.StorylineId, ContentDb.FullGameId))
                {
                    Console.Error.WriteLine($"[BalanceSim] no storyline '{opts.StorylineId}' in {contentDir}");
                    return 2;
                }
                var (finished, cycles) = PlayRun(c, storyline, seed + r, maxCycles, outDir, opts);
                Console.WriteLine($"[BalanceSim] run {r + 1}/{runs} seed {seed + r} {opts.StorylineId} {opts.Profile.Name} difficulty {opts.Difficulty}: " +
                                  $"{(finished ? "finished" : "not finished")} in {cycles} cycles");
            }
            return 0;
        }

        /// <summary>The Prologue's storyline (products.json's prologue product plays storylines/cdos-demo.json).</summary>
        public const string PrologueStorylineId = "cdos-demo";

        /// <summary>GG-T3090: one run's settings from the command line.</summary>
        public sealed class RunOptions
        {
            public SimProfile Profile = SimProfile.Parse("steady");
            public int Difficulty = DifficultyTable.Default;
            public string StorylineId = ContentDb.FullGameId;
            public SimOverrides Overrides = new SimOverrides();
            /// <summary>GG-T3622: <c>--casts file.tsv</c>, one line per battle of the skill and spell casts it saw (<see cref="CastTally"/>).</summary>
            public string Casts;
            public string Stuck;
            /// <summary>GG-T3788: <c>--calibrate file.tsv</c>: before a stage's first try, <see cref="Samples"/> throwaway battles on the
            /// save as it stands, each with a random foe HP and strike scale on top of the content's, one line each. Fitting win
            /// and turns against the two scales says what a stage needs; nothing of them is committed to the save.</summary>
            public string Calibrate;
            public int Samples = 24;
            public (double Lo, double Hi) HpRange = (0.45, 1.1), StrikeRange = (0.5, 3.2);
            public bool Prologue => IdMatch.Same(StorylineId, PrologueStorylineId);
        }

        /// <summary>One run, one Telemetry session: the full game from a fresh save until the main campaign's Ending stage is
        /// cleared, nothing is launchable, or <paramref name="maxCycles"/>; or the Prologue's chapters in order, each from its
        /// preset, until the last chapter's exit stage is won or <paramref name="maxCycles"/>.</summary>
        public static (bool finished, int cycles) PlayRun(ContentDb c, StorylineDef storyline, int seed, int maxCycles, string outDir, RunOptions opts)
        {
            opts ??= new RunOptions();
            var options = new TelemetryOptions { AppName = "Convergence", AppVersion = "sim" };
            if (!string.IsNullOrEmpty(outDir)) options.OutputRoot = outDir;
            var tags = new TelemetryData
            {
                ["product"] = opts.Prologue ? ProductSheet.PrologueId : ProductSheet.FullGameId, ["difficulty"] = opts.Difficulty,
                ["build"] = "sim", ["source"] = "sim", ["monetized"] = false, ["run"] = Guid.NewGuid().ToString(),
                ["storyline"] = storyline?.Id ?? opts.StorylineId, ["scope"] = "run", ["balanceSchema"] = BalanceLog.Schema,
                ["profile"] = opts.Profile.Name,
            };
            if (opts.Overrides.Label != null) tags["overrides"] = opts.Overrides.Label;
            var session = Telemetry.Begin(options, "convergence", seed, null, tags);
            var run = new Run { C = c, Opts = opts, Seed = seed, Rng = new Rng(seed), BattleSeed = seed * 100000 };
            SimClock.PinStatics(seed);
            BalanceLog.BeginRun();
            BalanceLog.Sink = new SessionSink(session);
            bool finished = false;
            int cycle = 0;
            try
            {
                if (opts.Prologue) finished = PlayPrologue(run, storyline, maxCycles, ref cycle);
                else finished = PlayFullGame(run, storyline, maxCycles, ref cycle);
            }
            finally
            {
                BalanceLog.Sink = null;
                var s = run.Save;
                session.FinishAsync(new { finished, cycles = cycle, partyLevel = s == null ? 0 : Progression.PartyLevel(s), gold = s?.Gold ?? 0,
                        playSeconds = s?.PlaySeconds ?? 0, chapter = s?.ChapterId })
                    .GetAwaiter().GetResult();
            }
            return (finished, cycle);
        }

        /// <summary>One run's moving parts.</summary>
        sealed class Run
        {
            public ContentDb C;
            public RunOptions Opts;
            public int Seed;
            public Rng Rng;
            public SaveData Save;
            public int BattleSeed;
            public bool Wiped;
            public HashSet<string> Calibrated = new HashSet<string>();
        }

        /// <summary>GG-T3089's loop with the profile's habits: the stage pick and road see the profile's loss streak, and camp
        /// follows <see cref="SimProfile.CampEveryBattle"/>.</summary>
        static bool PlayFullGame(Run run, StorylineDef storyline, int maxCycles, ref int cycle)
        {
            var c = run.C;
            var s = run.Save = SimClock.Pin(NewSave(c, storyline), run.Seed);
            string ending = Story.EndingStage(c);
            int losses = 0;
            for (; cycle < maxCycles; cycle++)
            {
                int streak = run.Opts.Profile.Streak(losses);
                string stageId = TestLoop.PickStage(c, s, streak);
                if (stageId == null) return false;
                EnterChapter(c, s, storyline, stageId);
                if (PlayStage(run, stageId, streak, true, true, ref losses)) { cycle++; return true; }
            }
            return false;
        }

        /// <summary>GG-T3090: the Prologue's chapters in play order, each from its own preset save (as the demo starts them),
        /// playing its region's stages from its start to its exit stage. The road is never walked (GG-T3783); a
        /// chapter's <see cref="ChapterDef.Opens"/> decides whether the party camps between battles. Finished once the last exit stage is won.</summary>
        static bool PlayPrologue(Run run, StorylineDef storyline, int maxCycles, ref int cycle)
        {
            var c = run.C;
            var chapters = storyline?.Chapters?.Where(ch => ch != null && ch.Preset != null).ToList() ?? new List<ChapterDef>();
            if (chapters.Count == 0) return false;
            foreach (var chapter in chapters)
            {
                var s = run.Save = SimClock.Pin(PresetSave(c, chapter, "Sim"), run.Seed);
                if (s == null) return false;
                s.StorylineId = storyline.Id;
                s.ChapterId = chapter.Id;
                run.Wiped = false;
                string exit = Storylines.ExitStage(c, chapter);
                var region = Storylines.RegionStages(c, chapter.Region);
                // GG-T3783: the card opens straight onto the chapter's battle (DEMO.md 3: no road walk), whatever Opens lists.
                const bool road = false;
                bool camp = chapter.Allows(StorySystem.Camp);
                int losses = 0;
                bool cleared = false;
                for (; cycle < maxCycles && !cleared; cycle++)
                {
                    int streak = run.Opts.Profile.Streak(losses);
                    string next = TestLoop.NextStage(c, s);
                    string stageId = next != null && region.Any(id => IdMatch.Same(id, next)) ? next : exit;
                    if (stageId == null) return false;
                    bool victory = PlayStage(run, stageId, streak, road, camp, ref losses, exit);
                    cleared = victory;
                }
                if (!cleared) return false;
            }
            return true;
        }

        /// <summary>One cycle on <paramref name="stageId"/>: its story beats, the road (when <paramref name="road"/> and the
        /// stage walks), the battle, then camp per the profile (never when <paramref name="camp"/> is false). True when the
        /// battle won <paramref name="goal"/> (default: the main campaign's Ending stage).</summary>
        static bool PlayStage(Run run, string stageId, int streak, bool road, bool camp, ref int losses, string goal = null)
        {
            var c = run.C;
            var s = run.Save;
            goal ??= Story.EndingStage(c);
            TestCycle.Begin(c, s, stageId, 0);
            if (road && TestLoop.Walks(c, s, stageId, streak))
            {
                var walk = TestLoop.Walk(c, s, stageId, b => Fight(run, b.Stage.Id, run.BattleSeed++, 900), seed: run.BattleSeed, rightAfterWipe: run.Wiped);
                run.Wiped = walk.Wiped;
                s.PlaySeconds += walk.Steps * SecondsPerRoadStep;
                if (walk.Lost) { losses++; if (camp) Camp(run); return false; }
            }
            if (run.Opts.Calibrate != null && run.Calibrated.Add(run.Save.ChapterId + stageId)) Calibrate(run, stageId);
            var report = Fight(run, stageId, run.BattleSeed++, 3000);
            losses = report.Victory || report.Withdrawn ? 0 : losses + 1;
            bool done = report.Victory && goal != null && IdMatch.Same(stageId, goal);
            if (camp && !done && (run.Opts.Profile.CampEveryBattle || !report.Victory || CampRoutine.NeedsCamp(c, s))) Camp(run);
            return done;
        }

        /// <summary>A fresh save as a new player has it after the opening: the small starting party, the tutorial, drills
        /// and onboarding done (screens the sim does not play), on the full-game storyline. Camp NPCs join at their story
        /// beats (TestCycle.Begin plays them headlessly), unlike Test Mode's every-NPC save.</summary>
        static SaveData NewSave(ContentDb c, StorylineDef storyline)
        {
            var s = Progression.NewGame(c, "Sim");
            s.TutorialDone = true;
            PayPrologue(c, s);
            Drills.MarkAllCleared(c, s);
            Onboarding.Finish(s);
            Story.MarkAllChaptersSeen(c, s);
            s.StorylineId = storyline?.Id ?? ContentDb.FullGameId;
            return s;
        }

        /// <summary>GG-T3783: what the story prologue leaves a real player, played or skipped (StoryBeats.SkipPrologue): each
        /// battle's sure drops and XP, the Barbarian with Sunder, the Red Mage with Bolt, and the Medic Wagon. Without it the
        /// sim met The Tithe Moors I three strong at level 1, which no player does.</summary>
        static void PayPrologue(ContentDb c, SaveData s)
        {
            const int rematch = 4; // StoryBeats.RematchBattle: she joins at the toll bridge
            void Teach(string hero, string ability)
            {
                var h = s.Hero(hero);
                if (h == null || c.TryAbility(ability) == null) return;
                if (!h.Known.Contains(ability)) h.Known.Add(ability);
                int slot = h.Bar.Contains(ability) ? -1 : Training.SlotFor(s, h);
                if (slot >= 0) Abilities.Assign(c, s, h, slot, ability);
            }
            CampUnlocks.Wake(c, s);
            var battles = c.Campaign?.Prologue ?? new List<string>();
            for (int i = 0; i < battles.Count; i++)
            {
                if (i == rematch)
                {
                    DialogueRunner.JoinStoryHero(c, s, Training.LearnHero);
                    Teach(Training.LearnHero, Training.LearnSkill);
                }
                Drills.PaySkipped(c, s, c.TryStage(battles[i]));
                if (i == rematch) DialogueRunner.JoinStoryHero(c, s, "redmage");
            }
            Teach("redmage", "bolt");
            CaravanUpgrades.Grant(s, CaravanUpgrades.MedicWagon);
            RegionRoad.SkipPrologue(c, s);
        }

        /// <summary>The full game's chapters are its regions (Storylines.ValidateFullGame), so the chapter is the stage's region's.</summary>
        static void EnterChapter(ContentDb c, SaveData s, StorylineDef storyline, string stageId)
        {
            var region = c.ThemeOf(stageId)?.Id;
            var chapter = storyline?.Chapters?.Find(ch => ch != null && IdMatch.Same(ch.Region, region));
            if (chapter != null) s.ChapterId = chapter.Id;
        }

        static BattleReport Fight(Run run, string stageId, int seed, int maxActions)
        {
            var c = run.C;
            var s = run.Save;
            var casts = run.Opts.Casts == null ? null : new CastTally();
            var stuck = run.Opts.Stuck == null ? null : new StuckLog(run.Opts.Stuck, stageId, seed);
            var st = BotRunner.Play(c, BattleFactory.Build(c, s, stageId, seed, run.Opts.Difficulty),
                new HeroBot(seed) { KnowsKind = d => BestiaryKnowledge.KnowsWeaknesses(s, d) }, maxActions, // GG-T3408
                casts == null && stuck == null ? null : (cmd, events, state) => { casts?.Observe(cmd, events, state); stuck?.Observe(cmd, events, state); });
            stuck?.Write(st);
            casts?.Write(run.Opts.Casts, stageId, maxActions < 3000, st);
            s.PlaySeconds += st.Results.PartyTurns * SecondsPerPartyTurn;
            return BattleFactory.Commit(c, s, st, SimClock.Now(s));
        }

        /// <summary>GG-T3788: the throwaway battles of <see cref="RunOptions.Calibrate"/>. The scales are log-uniform over
        /// <c>--hp lo,hi</c> and <c>--strike lo,hi</c>. A battle over 400 actions counts as lost.</summary>
        static void Calibrate(Run run, string stageId)
        {
            var c = run.C;
            var rng = new Random(run.Seed * 7919 + run.Calibrated.Count);
            double Pick(double lo, double hi) => lo * Math.Pow(hi / lo, rng.NextDouble());
            var lines = new System.Text.StringBuilder();
            string party = PartyState(c, run.Save);
            for (int i = 0; i < run.Opts.Samples; i++)
            {
                int seed = 1 + rng.Next(1 << 30);
                var setup = BattleFactory.Build(c, run.Save, stageId, seed, run.Opts.Difficulty);
                var tally = new HurtTally();
                double hp = Pick(run.Opts.HpRange.Lo, run.Opts.HpRange.Hi), strike = Pick(run.Opts.StrikeRange.Lo, run.Opts.StrikeRange.Hi);
                setup.FoeHp *= (float)hp;
                setup.FoeStrike *= (float)strike;
                var st = BotRunner.Play(c, setup, new HeroBot(seed) { KnowsKind = d => BestiaryKnowledge.KnowsWeaknesses(run.Save, d) }, 400, tally.Observe);
                lines.Append(FormattableString.Invariant($"{stageId}\t{run.Seed}\t{hp:0.000}\t{strike:0.000}\t{(st.Phase == BattlePhase.Victory ? 1 : 0)}\t{st.Results.PartyTurns}\t{st.Units.Count(u => u.IsHero && !u.Alive)}\t{tally.Line(st)}\t{party}\n"));
            }
            File.AppendAllText(run.Opts.Calibrate, lines.ToString());
        }

        /// <summary>The party as it walks into the stage: health (share of full), true wounds, Camp Kits, gold, and who fights.</summary>
        static string PartyState(ContentDb c, SaveData s)
        {
            var heroes = s.Party.Select(s.Hero).Where(h => h != null).ToList();
            double health = heroes.Count == 0 ? 0 : heroes.Average(h => { int max = Math.Max(1, Progression.Preview(c, h).MaxHp); return h.Hp <= 0 ? 1.0 : Math.Min(1.0, h.Hp / (double)max); });
            return FormattableString.Invariant($"{health:0.00}\t{heroes.Sum(h => h.TrueWounds)}\t{CampKits.Count(s)}\t{s.Gold}\t{string.Join(",", heroes.Select(h => h.ClassId))}");
        }

        /// <summary>A camp visit with the profile's spending habits: the routine sees only <see cref="SimProfile.SpendShare"/>
        /// of the purse (the held-back gold comes back after) and stocks counters only when the profile does.</summary>
        static void Camp(Run run)
        {
            var s = run.Save;
            int held = s.Gold - (int)Math.Floor(s.Gold * Math.Clamp(run.Opts.Profile.SpendShare, 0f, 1f));
            s.Gold -= held;
            try { CampRoutine.Run(run.C, s, null, new Rng(run.Rng.Range(0, int.MaxValue)), run.Opts.Profile.Counters); }
            finally { s.Gold += held; }
            s.PlaySeconds += SecondsPerCamp;
        }

        /// <summary>GG-T3090: the Prologue's preset save for <paramref name="chapter"/>, built the way the demo's
        /// StorylineRunner.BuildSave builds it (App code the sim can't compile): the preset's party classes, drills, tutorial
        /// and onboarding done, every campaign stage before the start stage cleared and the crawls up to it seen, each hero
        /// raised to the preset level wearing its weapon and armor set, then gold, bag, recipes, skill points, Camp Kits, food,
        /// HP, mana and a full bar as the preset says. Null without a preset.</summary>
        static SaveData PresetSave(ContentDb c, ChapterDef chapter, string name)
        {
            var p = chapter?.Preset;
            if (c == null || p == null) return null;
            var classes = p.Party.Where(h => h != null && c.TryClass(h.Class) != null).Select(h => h.Class).ToList();
            var s = Progression.NewGame(c, name, classes.Take(Progression.MaxPartySize).ToList());
            foreach (var id in classes.Skip(Progression.MaxPartySize)) Summon.Join(c, s, id);
            s.TutorialDone = true;
            Drills.MarkAllCleared(c, s);
            Onboarding.Finish(s);

            var stages = c.CampaignStages();
            string start = Storylines.StartStage(c, chapter);
            int cleared = Math.Max(0, stages.FindIndex(x => string.Equals(x.Id, start, StringComparison.OrdinalIgnoreCase)));
            for (int i = 0; i < cleared; i++) { s.ClearedStages.Add(stages[i].Id); BestiaryRegions.RecordStage(s, stages[i]); }
            s.HighestClearedStage = cleared - 1;
            for (var ch = Story.ChapterDue(c, s); ch != null; ch = Story.ChapterDue(c, s)) Story.MarkChapterSeen(c, s, ch);
            int themeIndex = c.Campaign.Themes.FindIndex(t => t != null && start != null && t.Stages.Contains(start));
            for (int i = 0; i <= themeIndex; i++)
                if (c.Campaign.Themes[i].HasCrawl) Story.MarkRegionSeen(s, c.Campaign.Themes[i]);

            int level = Math.Max(1, p.Level);
            foreach (var hd in p.Party)
            {
                var h = hd == null ? null : s.Hero(hd.Class);
                if (h == null) continue;
                Progression.RaiseTo(c, h, level);
                h.VariantPending = false;
                var set = hd.ArmorSet != null && c.ArmorSets.TryGetValue(hd.ArmorSet, out var a) ? a : null;
                foreach (var piece in set?.Pieces ?? new List<string>())
                {
                    var item = c.TryItem(piece);
                    if (item == null || !Wear(c, s, h, item.Slot, item.Id)) continue;
                    if (hd.ArmorEnchant != null && h.Armor.TryGetValue(item.Slot, out var worn) && worn != null) worn.Enchant = hd.ArmorEnchant;
                }
                h.TrueWounds = Math.Max(0, hd.TrueWounds);
                if (p.HpPercent < 100)
                {
                    int max = Progression.Preview(c, h).MaxHp;
                    h.Hp = Math.Max(1, max * Math.Max(0, p.HpPercent) / 100);
                }
                if (p.FullBar) FillBar(c, s, h);
            }

            s.Gold = Math.Max(0, p.Gold);
            foreach (var kv in p.Bag ?? new Dictionary<string, int>())
                if (c.TryItem(kv.Key) is ItemDef bagItem) s.AddItem(bagItem.Id, Math.Max(1, kv.Value));
            foreach (var r in p.Recipes ?? new List<string>()) if (!string.IsNullOrWhiteSpace(r)) s.DiscoveredRecipes.Add(r);
            if (p.CampKits > 0) CampKits.Earn(s, p.CampKits);
            if (p.Food > 0) s.Food = p.Food;
            if (p.FullAbilityCurrency)
            {
                TravelRules.SetOut(s);
                s.CarriedAbilityCurrency = BattleConfig.PartyAbilityCurrencyCapacity;
            }
            Codex.Sync(c, s);
            (s.CodexRead ??= new HashSet<string>()).UnionWith(s.Codex);
            return s;
        }

        static bool Wear(ContentDb c, SaveData s, HeroSave h, EquipmentSlot slot, string itemId)
        {
            s.AddItem(itemId, 1);
            if (Equipment.Equip(c, s, h, slot, itemId).Ok) return true;
            s.AddItem(itemId, -1);
            return false;
        }

        static void FillBar(ContentDb c, SaveData s, HeroSave h)
        {
            int unlocked = Progression.UnlockedSlots(s);
            var spare = h.Known.Where(id => id != null && !h.Bar.Contains(id)).ToList();
            for (int slot = 0, k = 0; slot < unlocked && k < spare.Count; slot++)
            {
                if (slot < h.Bar.Count && h.Bar[slot] != null) continue;
                while (k < spare.Count && !Abilities.Assign(c, s, h, slot, spare[k++]).Ok) { }
            }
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

        /// <summary>A <c>lo,hi</c> pair, for the calibration's scales.</summary>
        static (double, double) Range(string[] args, string name, (double, double) fallback)
        {
            var text = Arg(args, name);
            if (text == null) return fallback;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var p = text.Split(',');
            if (p.Length == 2 && double.TryParse(p[0], System.Globalization.NumberStyles.Float, inv, out double lo)
                && double.TryParse(p[1], System.Globalization.NumberStyles.Float, inv, out double hi) && lo > 0 && hi >= lo) return (lo, hi);
            throw new ArgumentException($"{name} must be lo,hi, not '{text}'");
        }

        static int IntArg(string[] args, string name, int fallback) => int.TryParse(Arg(args, name), out var v) ? v : fallback;
    }
}
