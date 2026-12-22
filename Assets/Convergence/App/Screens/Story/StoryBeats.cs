using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// Story beats as screens (§27, GG-T231): a beat with a <see cref="DialogueDef.Crawl"/> scrolls it before its
    /// conversation; the way back to Camp after a battle plays a pending level interlude; the final boss's first
    /// defeat rolls the ending crawl, the credits, then the Title.
    /// </summary>
    public static class StoryBeats
    {
        /// <summary>The beat's crawl (if it has one), then its conversation, then <paramref name="next"/>.</summary>
        public static GameScreen Play(DialogueDef beat, Func<GameScreen> next, string backdrop)
        {
            GameScreen talk = new DialogueScreen(beat, next, backdrop);
            return string.IsNullOrEmpty(beat.Crawl) ? talk : new StoryCrawlScreen(beat.Title, beat.Crawl, beat.Backdrop ?? backdrop, talk);
        }

        /// <summary>Camp, after any level interlude that's due (one after another, each chosen when the last ends), then
        /// any Joined scene (GG-T1594).</summary>
        public static GameScreen Camp() => Camp(null);

        /// <summary>GG-T2610: <see cref="Camp()"/> ending at <paramref name="home"/> (the region list after a battle) in
        /// place of Camp; null is Camp.</summary>
        private static GameScreen Camp(Func<GameScreen> home)
        {
            var app = GameApp.I;
            var beat = DialogueRunner.PendingInterlude(app.Content, app.Save);
            return beat == null ? JoinedThenCamp(home) : Play(beat, () => Camp(home), null);
        }

        /// <summary>GG-T386: <paramref name="next"/>, preceded by the chapter crawl that is due (if any), which is marked
        /// played (with every chapter before it) and saved as it starts.</summary>
        public static GameScreen WithChapter(GameScreen next)
        {
            var app = GameApp.I;
            var ch = Story.ChapterDue(app.Content, app.Save);
            if (ch == null) return next;
            Story.MarkChapterSeen(app.Content, app.Save, ch);
            app.Persist();
            return new StoryCrawlScreen(ch, next);
        }

        /// <summary>The results screen's Continue: the ending if this victory earned it; else the chapter crawl this
        /// victory earned (GG-T386), then any vendor join beat (GG-T537), then Camp; else Camp via any interlude. A level interlude due with a chapter waits for
        /// the next launch or results screen, so two scrolls never play back to back.</summary>
        /// <remarks>GG-T2610: <paramref name="home"/> (the region list) takes Camp's place at the end, over Camp on the stack.</remarks>
        public static void AfterResults(bool victory, string stageId, Func<GameScreen> home = null)
        {
            var app = GameApp.I;
            // GG-T2946: victory over the running chapter's exit stage plays the storyline's next chapter, or its End.
            var running = StorylineRunner.Chapter;
            if (victory && running != null && string.Equals(Storylines.ExitStage(app.Content, running), stageId, StringComparison.OrdinalIgnoreCase))
            {
                var storyline = StorylineRunner.Storyline;
                var nextChapter = StorylineRunner.NextChapter(storyline, running);
                if (nextChapter != null) StorylineRunner.Play(nextChapter, storyline); else StorylineRunner.End(storyline);
                return;
            }
            // GG-T2933: the full game storyline's End (Credits): the Convergence scene, its card, the credits, then the Title.
            if (Story.EndingDue(app.Content, app.Save, victory, stageId))
            {
                Story.MarkEndingSeen(app.Save);
                app.Persist();
                var e = Story.EndingCard(app.Content);
                var credits = new CreditsScreen(() => new TitleScreen());
                string sky = app.Content.ThemeOf(stageId)?.Id;
                GameScreen Card() => e == null ? credits : new StoryCrawlScreen(e.Title, e.Crawl, e.Backdrop ?? sky, credits);
                // GG-T3729: the Convergence comes first, with the council's voices, then the card.
                var hour = Story.EndingScene(app.Content);
                app.Router.ResetTo(hour == null ? Card() : Play(hour, Card, sky));
                return;
            }
            // GG-T386: the chapter crawl this victory earned, then Camp. GG-T537: a vendor's join beat (no crawl of its own)
            // still plays between the scroll and Camp, so the vendor arrives with the party; a level interlude waits.
            // GG-T1478: the first victory over a region's last stage also plays the next region's entry crawl, inside the
            // chapter's scroll (same stop) or alone.
            var ch = Story.ChapterDue(app.Content, app.Save);
            var region = victory ? Story.RegionDue(app.Content, app.Save, Story.RegionOpenedBy(app.Content, stageId)?.Id) : null;
            if (ch == null && region == null) { Land(Camp(home), home != null); return; }
            if (ch != null) Story.MarkChapterSeen(app.Content, app.Save, ch);
            if (region != null) Story.MarkRegionSeen(app.Save, region);
            app.Persist();
            Land(Scroll(ch, region, null, VendorsThenCamp(home)), home != null);
        }

        /// <summary>GG-T2610: the stack reset to <paramref name="s"/>, over Camp when <paramref name="onHub"/> (so Back from
        /// the region list it ends at goes to Camp, as from the Journey tab).</summary>
        public static void Land(GameScreen s, bool onHub)
        {
            var app = GameApp.I;
            if (!onHub || s is HubScreen) { app.Router.ResetTo(s); return; }
            app.Router.ResetTo(new HubScreen());
            app.Router.Push(s);
        }

        /// <summary>GG-T1478: the region-entry crawl due on a launch into <paramref name="region"/>, as one scroll with the
        /// chapter crawl due (if any) and the first beat's own crawl (if it has one), so two scrolls never play back to
        /// back; then <paramref name="beats"/> (that beat's conversation first). Marks the crawls played and saves.</summary>
        public static GameScreen WithRegion(ThemeDef region, DialogueDef beatFirst, Func<GameScreen> beats)
        {
            var app = GameApp.I;
            var ch = Story.ChapterDue(app.Content, app.Save);
            if (ch != null) Story.MarkChapterSeen(app.Content, app.Save, ch);
            Story.MarkRegionSeen(app.Save, region);
            app.Persist();
            bool beatCrawl = !string.IsNullOrEmpty(beatFirst?.Crawl);
            return Scroll(ch, region, beatCrawl ? beatFirst : null, beatCrawl ? new DialogueScreen(beatFirst, beats, region.Id) : beats());
        }

        /// <summary>One scroll of the given crawls in order (chapter, region, beat), each after the first headed by its
        /// title, over the region's backdrop when there is one.</summary>
        private static GameScreen Scroll(CrawlDef chapter, ThemeDef region, DialogueDef beat, GameScreen next)
        {
            string title = null, text = null;
            void Add(string heading, string body)
            {
                if (string.IsNullOrEmpty(body)) return;
                if (text == null) { title = heading; text = body; }
                else text += string.IsNullOrEmpty(heading) ? "\n\n" + body : "\n\n" + heading + "\n\n" + body;
            }
            Add(chapter?.Title, chapter?.Crawl);
            Add(region?.Name, region?.Crawl);
            Add(beat?.Title, beat?.Crawl);
            return text == null ? next : new StoryCrawlScreen(title, text, region?.Id ?? chapter?.Backdrop ?? beat?.Backdrop, next);
        }

        /// <summary>GG-T537: Camp, after every vendor join beat that's due (one after another), then any Joined scene (GG-T1594).</summary>
        private static GameScreen VendorsThenCamp(Func<GameScreen> home)
        {
            var app = GameApp.I;
            var beat = DialogueRunner.PendingVendorBeat(app.Content, app.Save);
            return beat == null ? JoinedThenCamp(home) : Play(beat, () => VendorsThenCamp(home), null);
        }

        /// <summary>GG-T1594: Camp, after a Joined scene for each new hero who hasn't been greeted (one after another, each
        /// chosen when the last ends). Reached from the results screen's Continue, so the VariantPicker has already asked
        /// each joiner's look on the results screen.</summary>
        private static GameScreen JoinedThenCamp(Func<GameScreen> home)
        {
            var app = GameApp.I;
            var joined = DialogueRunner.PendingJoined(app.Content, app.Save);
            return joined == null ? home?.Invoke() ?? new HubScreen() : DialogueScreen.ForRunner(joined.Begin(app.Content, app.Save), () => JoinedThenCamp(home));
        }

        /// <summary>The onboarding after the team pick (SaveSlotScreen.Start), in order: each step returns its screen,
        /// leading to the next step's, or the next step's screen when it has nothing to play. After the last, Camp. A drill
        /// is a battle, so its results card carries on (<see cref="AfterFirstDrill"/>, then the next drill).</summary>
        private static readonly Func<Func<GameScreen>, GameScreen>[] NewCampaignSteps = { FirstDrill, OpeningCrawl, Founding, Drill };

        /// <summary>A new campaign's first screen (GG-T1358, the one onboarding sequencer): the first tutorial drill, The
        /// Trap (GG-T1958, REVIEW.md §4.3), then the opening crawl (if any), then the Founding scene (GG-T1594, if one is
        /// due), then the second drill when it exists, else Camp. GG-T2210: the Merchant is there at the wake, so she is
        /// with the caravan from the first screen on.</summary>
        public static GameScreen NewCampaign()
        {
            CampUnlocks.Wake(GameApp.I.Content, GameApp.I.Save);
            return HasPrologue(GameApp.I.Content) ? PrologueStep(0) : NewCampaignStep(0);
        }

        /// <summary>GG-T1958: the first drill's results card Next: the opening crawl, the Founding, then the second drill.
        /// GG-T2355: with a Prologue, the step after the first battle.</summary>
        public static GameScreen AfterFirstDrill()
        {
            var c = GameApp.I.Content;
            return HasPrologue(c) ? AfterPrologueBattle(c.Campaign.Prologue[0], false) : NewCampaignStep(1);
        }

        private static GameScreen NewCampaignStep(int i) =>
            i >= NewCampaignSteps.Length ? new HubScreen() : NewCampaignSteps[i](() => NewCampaignStep(i + 1));

        private static string OpeningBackdrop(CrawlDef p) =>
            p == null ? null : p.Backdrop ?? (p.Pages.Count > 0 ? p.Pages[0].Backdrop : null);

        /// <summary>GG-T1394: records the Crawl checkpoint as the crawl starts; the steps after it are built as it ends, so
        /// each writes its own.</summary>
        private static GameScreen OpeningCrawl(Func<GameScreen> next)
        {
            var app = GameApp.I;
            var p = Story.OpeningCard(app.Content);
            if (p == null) return next();
            Onboarding.Begin(app.Save, OnboardingStep.Crawl);
            app.Persist();
            return new StoryCrawlScreen(p, next);
        }

        /// <summary>The Founding scene (GG-T1594 if one is due). GG-T2189: no look or pronoun pick first — the Commander
        /// has no portrait and is never shown, so the scene plays straight.</summary>
        private static GameScreen Founding(Func<GameScreen> next)
        {
            var app = GameApp.I;
            var founding = DialogueRunner.PendingFounding(app.Content, app.Save);
            if (founding == null) return next();
            string backdrop = OpeningBackdrop(Story.OpeningCard(app.Content));
            return Play(founding, next, backdrop);
        }

        /// <summary>GG-T1958: the first tutorial drill (campaign.json Tutorial, GG-T1374), before the crawl, when its stage
        /// exists and the drills weren't skipped.</summary>
        private static GameScreen FirstDrill(Func<GameScreen> next)
        {
            var app = GameApp.I;
            var first = TutorialStage(app.Content, 0);
            return first == null || Drills.Skipped(app.Save) ? next() : DrillAt(0, first.Id);
        }

        /// <summary>The second tutorial drill when its stage exists; else (or with the drills skipped) Camp's first visit.</summary>
        private static GameScreen Drill(Func<GameScreen> next)
        {
            var app = GameApp.I;
            var second = Drills.Skipped(app.Save) ? null : TutorialStage(app.Content, 1);
            if (second != null) return DrillAt(1, second.Id);
            Onboarding.Finish(app.Save); // GG-T1645: Start Campaign's Skip to Camp
            app.Persist();
            return next();
        }

        /// <summary>GG-T2075: a new game's drill <paramref name="n"/>: campaign.json's Prologue battles, else its Tutorial drills.</summary>
        private static StageDef TutorialStage(ContentDb c, int n)
        {
            var order = Drills.NewGameOrder(c);
            return n < order.Count ? c.TryStage(order[n]) : null;
        }

        /// <summary>Tutorial drill <paramref name="n"/>, its checkpoint written as it starts. A drill always starts from
        /// the top (a battle is never saved mid-fight, BIBLE 26.8).</summary>
        private static GameScreen DrillAt(int n, string stageId)
        {
            var app = GameApp.I;
            Onboarding.Begin(app.Save, OnboardingStep.Drill, n);
            app.Persist();
            return new BattleScreen(stageId);
        }

        /// <summary>GG-T1394: where Continue or Load resumes a campaign whose onboarding isn't done (<see cref="Onboarding.Next"/>):
        /// the opening crawl from the top (then the rest of the sequence), the drill it stopped in, or Camp's first
        /// visit, whose lesson finishes the onboarding (<see cref="CampCoach"/>). Null once onboarding is done.</summary>
        public static GameScreen Resume()
        {
            var app = GameApp.I;
            var r = Onboarding.Next(app.Save, app.Content);
            int at = HasPrologue(app.Content) ? Array.IndexOf(PrologueSteps, r.Step) : -1;
            if (at >= 0)
            {
                // GG-T2355: a prologue step resumes at its own entry; the Shop and Equip steps wait at Camp until their coach (GG-T2079).
                if (r.Step == OnboardingStep.Shop || r.Step == OnboardingStep.Equip) return new HubScreen();
                return PrologueStep(at);
            }
            switch (r.Step)
            {
                case OnboardingStep.Crawl: // GG-T1958: past The Trap, unless the save stopped at the crawl before drill 1 moved ahead of it
                    var first = TutorialStage(app.Content, 0);
                    return first == null || Drills.Skipped(app.Save) || Drills.IsCleared(app.Save, first.Id) ? AfterFirstDrill() : NewCampaign();
                case OnboardingStep.Drill: return DrillAt(r.Drill, r.StageId);
                case OnboardingStep.HubIntro:
                    Onboarding.Begin(app.Save, OnboardingStep.HubIntro);
                    app.Persist();
                    return new HubScreen();
                default: return null;
            }
        }

        /// <summary>GG-T2355: a new game with campaign.json Prologue battles plays the prologue (docs/STORY_SLICE.md) instead
        /// of the Tutorial drills, step by step in this order.</summary>
        private static readonly OnboardingStep[] PrologueSteps =
        {
            OnboardingStep.Wake, OnboardingStep.FirstFight, OnboardingStep.Crawl, OnboardingStep.Road, OnboardingStep.Hamlet,
            OnboardingStep.Shop, OnboardingStep.Equip, OnboardingStep.Bridge, OnboardingStep.Withdraw, OnboardingStep.Learn,
            OnboardingStep.Rematch, OnboardingStep.Stone,
        };

        /// <summary>campaign.json Prologue's battles by index (GG-T2138): the vault, the ambush, the bridge skirmish, the
        /// bridge fight the Collector ends with a withdraw, the rematch, the ward.</summary>
        private const int VaultBattle = 0, AmbushBattle = 1, SkirmishBattle = 2, BridgeBattle = 3, RematchBattle = 4, WardBattle = 5;

        /// <summary>GG-T2373: the Learn lesson's id (its save flag is "lesson:camp-sunder").</summary>
        private const string SunderLesson = "camp-sunder";

        /// <summary>GG-T2381: the Stone step's lesson (save flag "lesson:camp-bolt"): the Collector's chest, its Tome of
        /// Bolt, and the Red Mage who reads it.</summary>
        private const string BoltLesson = "camp-bolt", BoltChest = "chest_tithe", BoltTome = "tome_bolt", BoltHero = "redmage", BoltSkill = "bolt";

        public static bool HasPrologue(ContentDb c) => c?.Campaign?.Prologue != null && c.Campaign.Prologue.Count > 0;

        /// <summary>GG-T3724: <paramref name="classId"/> is the Red Mage and this game's prologue frees her: she joins every party
        /// at the toll bridge, so the party pick leaves her out.</summary>
        public static bool PrologueFrees(ContentDb c, string classId) =>
            HasPrologue(c) && string.Equals(classId, BoltHero, StringComparison.OrdinalIgnoreCase);

        /// <summary>GG-T2383: the save is in one of the prologue's steps.</summary>
        public static bool InPrologue(ContentDb c, SaveData s) =>
            HasPrologue(c) && s?.Onboarding != null && Array.IndexOf(PrologueSteps, s.Onboarding.Step) >= 0;

        /// <summary>GG-T2383: Start Campaign's Skip, or Skip tutorial during a prologue step: the prologue's outcome without
        /// playing it. GG-T3724: the same party and items a played one leaves, from any three heroes: each battle not yet won pays
        /// its sure drops and XP (<see cref="Drills.PaySkipped"/>), the Barbarian and the Red Mage join and know Sunder and
        /// Bolt, the Collector's chest is opened, the Merchant's Healing Potion is on a bar, the Medic Wagon is granted, every prologue battle is cleared, the onboarding is done and (GG-T2887)
        /// every prologue stop on greenvalley's road is passed, its waystone woken and the party standing there, past them
        /// (<see cref="RegionRoad.SkipPrologue"/>); Camp opens, camped. First-time lessons stay on.</summary>
        public static GameScreen SkipPrologue()
        {
            var app = GameApp.I;
            var c = app.Content;
            var s = app.Save;
            CampUnlocks.Wake(c, s);
            GivePotion(c, s);
            s.ClearedDrills ??= new HashSet<string>();
            var battles = c.Campaign?.Prologue ?? new List<string>();
            for (int i = 0; i < battles.Count; i++)
            {
                if (i == RematchBattle)
                {
                    DialogueRunner.JoinStoryHero(c, s, Training.LearnHero);
                    GrantSunder(c, s);
                }
                Drills.PaySkipped(c, s, c.TryStage(battles[i]));
                if (battles[i] != null) s.ClearedDrills.Add(battles[i]);
                if (i == RematchBattle) DialogueRunner.JoinStoryHero(c, s, BoltHero);
            }
            TakeTome(c, s);
            ReadBolt(c, s);
            CaravanUpgrades.Grant(s, CaravanUpgrades.MedicWagon);
            Onboarding.Finish(s);
            RegionRoad.SkipPrologue(c, s);
            TravelRules.MakeCamp(s);
            app.Persist();
            return new HubScreen();
        }

        /// <summary>Prologue step <paramref name="i"/>, its checkpoint written as it starts: its Prologue scenes, one after
        /// another, then its battle (whose results card carries on via <see cref="AfterPrologueBattle"/>) or the next step.
        /// Past the last step the onboarding is done and Camp opens.</summary>
        private static GameScreen PrologueStep(int i)
        {
            var app = GameApp.I;
            var c = app.Content;
            if (i >= PrologueSteps.Length)
            {
                Onboarding.Finish(app.Save);
                app.Persist();
                return new HubScreen();
            }
            var step = PrologueSteps[i];
            Onboarding.Begin(app.Save, step);
            app.Persist();
            Func<GameScreen> next = () => PrologueStep(i + 1);
            var stops = StepStops(c, app.Save, step);
            if (stops.Count > 0)
            {
                // GG-T2886: the step happens at its stops on greenvalley's road: the road opens at the next one, and walking
                // onto it plays it (PrologueStop); standing on it already (a resume, a lost fight) plays it straight away.
                string stop = stops.FirstOrDefault(k => !RegionRoad.ProloguePassed(app.Save, k));
                if (stop == null) return step == OnboardingStep.Rematch ? AfterRematch(next) : next();
                return string.Equals(RegionRoad.State(app.Save, RegionRoad.PrologueRegion).At, stop, StringComparison.OrdinalIgnoreCase)
                    ? PlayStop(i, stop) : new RegionTravelScreen(RegionRoad.PrologueRegion, stop);
            }
            switch (step)
            {
                case OnboardingStep.FirstFight:
                    return Scenes(step, () => PrologueBattle(VaultBattle, next), null, 1);
                case OnboardingStep.Crawl: // the opening crawl, then the vault door; the Founding scene never plays here (GG-T2066 note)
                    var p = Story.OpeningCard(c);
                    string backdrop = OpeningBackdrop(p);
                    GameScreen Door() => Scenes(step, next, backdrop);
                    return p == null ? Door() : new StoryCrawlScreen(p, Door);
                case OnboardingStep.Road:
                    return Scenes(step, () => PrologueBattle(AmbushBattle, next), null);
                case OnboardingStep.Bridge:
                    var skirmish = PrologueStage(c, SkirmishBattle);
                    int fight = skirmish != null && !Drills.IsCleared(app.Save, skirmish.Id) ? SkirmishBattle : BridgeBattle;
                    return Scenes(step, () => PrologueBattle(fight, next), null);
                case OnboardingStep.Rematch:
                    return PrologueStage(c, RematchBattle) is StageDef rematch && !Drills.IsCleared(app.Save, rematch.Id)
                        ? PrologueBattle(RematchBattle, next) : AfterRematch(next);
                case OnboardingStep.Hamlet:
                    return Scenes(step, () => { GivePotion(c, app.Save); app.Persist(); return next(); }, null);
                case OnboardingStep.Learn:
                    return Scenes(step, () => LearnSunder(next), null);
                case OnboardingStep.Stone:
                    return LearnBolt(() => Scenes("Glint", () => Scenes(step, () => PrologueBattle(WardBattle, next), null), null));
                default: // Wake plays its scenes; Shop, Equip (no screen yet) and Withdraw pass through
                    return Scenes(step, next, null);
            }
        }

        // ---- GG-T2886 (GG-T2882 part 2): the prologue played at its stops on greenvalley's road ----

        /// <summary>Step <paramref name="step"/>'s stops on greenvalley's road, in walking order
        /// (<see cref="RegionRoad.PrologueStepStops"/>, GG-T2888 shares it with the objective line).</summary>
        private static List<string> StepStops(ContentDb c, SaveData s, OnboardingStep step) =>
            RegionRoad.PrologueStepStops(c, s, step);

        /// <summary>The save's prologue step index, or -1 outside the prologue.</summary>
        private static int CurrentStep(ContentDb c, SaveData s) =>
            InPrologue(c, s) ? Array.IndexOf(PrologueSteps, s.Onboarding.Step) : -1;

        /// <summary>GG-T2886: <paramref name="key"/> (a prologue dot id) is the stop the prologue waits on next.</summary>
        public static bool IsPrologueStop(string key)
        {
            var app = GameApp.I;
            int i = CurrentStep(app.Content, app.Save);
            if (i < 0 || string.IsNullOrEmpty(key)) return false;
            string stop = StepStops(app.Content, app.Save, PrologueSteps[i]).FirstOrDefault(k => !RegionRoad.ProloguePassed(app.Save, k));
            return string.Equals(stop, key, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>GG-T2886: the party stepped onto prologue stop <paramref name="key"/> (RegionTravelScreen's arrival): its
        /// scenes and battle when it is the stop the prologue waits on, else the road back at that spot.</summary>
        public static GameScreen PrologueStop(string key)
        {
            var app = GameApp.I;
            return IsPrologueStop(key) ? PlayStop(CurrentStep(app.Content, app.Save), key) : new RegionTravelScreen(RegionRoad.PrologueRegion, key);
        }

        /// <summary>Plays stop <paramref name="key"/> of prologue step <paramref name="i"/>: its Prologue scenes then its battle
        /// (whose results card carries on via <see cref="AfterPrologueBattle"/>), or its lesson. A stop with no battle is
        /// marked passed as it ends, then the step carries on (the road at its next stop, or the next step).</summary>
        private static GameScreen PlayStop(int i, string key)
        {
            var app = GameApp.I;
            var c = app.Content;
            var step = PrologueSteps[i];
            Func<GameScreen> passed = () =>
            {
                RegionRoad.PassPrologue(app.Save, key);
                app.Persist();
                return PrologueStep(i);
            };
            bool Is(string beat) => string.Equals(key, Progression.EntryKey(new EntryDef { Kind = EntryKind.Cutscene, Id = beat }), StringComparison.OrdinalIgnoreCase);
            bool IsStage(int n) => PrologueStage(c, n) is StageDef st
                && string.Equals(key, Progression.EntryKey(new EntryDef { Kind = EntryKind.Stage, Id = st.Id }), StringComparison.OrdinalIgnoreCase);
            switch (step)
            {
                case OnboardingStep.FirstFight: return Scenes(step, () => PrologueBattle(VaultBattle, passed), null, 1);
                case OnboardingStep.Road: return Scenes(step, () => PrologueBattle(AmbushBattle, passed), null);
                case OnboardingStep.Bridge: return Scenes(step, () => PrologueBattle(IsStage(SkirmishBattle) ? SkirmishBattle : BridgeBattle, passed), null);
                case OnboardingStep.Learn: return Scenes(step, () => LearnSunder(passed), null);
                case OnboardingStep.Rematch: return PrologueBattle(RematchBattle, passed);
                case OnboardingStep.Stone:
                    if (Is(RegionRoad.LearnBoltBeat)) return LearnBolt(passed);
                    if (Is(RegionRoad.StoneBeat)) return Scenes("Glint", () => Scenes(step, passed, null), null);
                    return PrologueBattle(WardBattle, passed);
                default: return passed();
            }
        }

        /// <summary>GG-T2886: marks prologue battle <paramref name="stageId"/>'s road stop passed.</summary>
        private static void PassStage(SaveData s, string stageId) =>
            RegionRoad.PassPrologue(s, Progression.EntryKey(new EntryDef { Kind = EntryKind.Stage, Id = stageId }));

        /// <summary>GG-T2355: a Prologue battle's results card Next: the next step's screen. The skirmish leads on to the
        /// bridge fight; that fight, withdrawn from (or won), to the Withdraw checkpoint; the ward, won, finishes the
        /// onboarding. A stage outside the Prologue goes to Camp.</summary>
        public static GameScreen AfterPrologueBattle(string stageId, bool withdrawn)
        {
            var app = GameApp.I;
            var order = app.Content.Campaign?.Prologue;
            int n = order == null ? -1 : order.FindIndex(id => string.Equals(id, stageId, StringComparison.OrdinalIgnoreCase));
            // GG-T2886: a stop the story moves on from is passed on the road (the bridge fight only once withdrawn from or won).
            bool on = n >= 0 && (n != BridgeBattle || withdrawn || Drills.IsCleared(app.Save, stageId));
            if (on) { PassStage(app.Save, stageId); app.Persist(); }
            switch (n)
            {
                case VaultBattle: return PrologueAt(OnboardingStep.Crawl);
                case AmbushBattle: return PrologueAt(OnboardingStep.Hamlet);
                case SkirmishBattle: return PrologueAt(OnboardingStep.Bridge);
                case BridgeBattle:
                    return on ? Scenes("Clang", () => PrologueAt(OnboardingStep.Withdraw), null) : PrologueAt(OnboardingStep.Bridge); // GG-T3749: the plate rang
                case RematchBattle: return PrologueAt(OnboardingStep.Rematch); // GG-T3724: its scene is the Collector beaten
                case WardBattle:
                    RegionRoad.WakeStone(app.Content, app.Save); // GG-T2887: the road's waystone
                    return Scenes("Wakes", () => PrologueStep(PrologueSteps.Length), null); // GG-T3749: only once the ward has fallen
                default: return new HubScreen();
            }
        }

        /// <summary>GG-T3724: the rematch won: the Red Mage is freed and joins whoever fought it, then its scenes (the plate in
        /// pieces, the chest on the white wagon), then <paramref name="next"/>. Safe to resume into.</summary>
        private static GameScreen AfterRematch(Func<GameScreen> next)
        {
            Join(BoltHero);
            return Scenes(OnboardingStep.Rematch, next, null);
        }

        /// <summary>GG-T3724: the prologue brings <paramref name="classId"/>, saved and said in a toast; nothing when owned.</summary>
        private static void Join(string classId)
        {
            var app = GameApp.I;
            if (!(DialogueRunner.JoinStoryHero(app.Content, app.Save, classId) is string line)) return;
            app.Persist();
            app.Toast(line, 2.8f);
        }

        /// <summary>GG-T3724: the Merchant's last Healing Potion, handed over at Tithe (prologue_tithe), once: into the bag and
        /// onto the first free bar slot, for the bridge fight that asks for it.</summary>
        private static void GivePotion(ContentDb c, SaveData s)
        {
            if (c.TryItem(CampCoach.PotionId) == null || !s.Flags.Add("prologue:potion")) return;
            s.AddItem(CampCoach.PotionId, 1);
            if (CampCoach.PotionPlan(s) is (HeroSave carrier, int slot)) Abilities.Assign(c, s, carrier, slot, "item:" + CampCoach.PotionId);
        }

        private static GameScreen PrologueAt(OnboardingStep step) => PrologueStep(Array.IndexOf(PrologueSteps, step));

        /// <summary>Prologue battle <paramref name="n"/>, or <paramref name="next"/> when campaign.json has no such stage.</summary>
        private static GameScreen PrologueBattle(int n, Func<GameScreen> next)
        {
            var stage = PrologueStage(GameApp.I.Content, n);
            return stage == null ? next() : new BattleScreen(stage.Id);
        }

        private static StageDef PrologueStage(ContentDb c, int n)
        {
            var order = c?.Campaign?.Prologue;
            return order != null && n < order.Count ? c.TryStage(order[n]) : null;
        }

        private static GameScreen Scenes(OnboardingStep step, Func<GameScreen> then, string backdrop, int drill = 0) =>
            Scenes(Onboarding.PrologueTrigger(step), then, backdrop, drill);

        /// <summary>The Prologue scenes for <paramref name="trigger"/> (<see cref="DialogueRunner.PrologueScenes"/>), each
        /// chosen as the last ends, then <paramref name="then"/>.</summary>
        private static GameScreen Scenes(string trigger, Func<GameScreen> then, string backdrop, int drill = 0)
        {
            if (trigger == null) return then();
            var app = GameApp.I;
            var beat = DialogueRunner.PrologueScenes(app.Content, app.Save, trigger, drill).FirstOrDefault();
            return beat == null ? then() : Play(beat, () => Scenes(trigger, then, backdrop, drill), backdrop);
        }

        /// <summary>GG-T2373: the Learn step opens Heroes > Abilities on the Barbarian, whose guided lesson offers
        /// Sunder free (<see cref="Training.First"/>), and a lesson boxes its Learn button (<see cref="Training.Teach"/>);
        /// then <paramref name="next"/>. With lessons off (or nothing to teach) Sunder is simply granted. GG-T3724: only Sunder
        /// takes the Collector's plate, and no two heroes share an active, so a party picked without the Barbarian is joined by
        /// them here: one of the three Moorfolk the Merchant hired, in every scene since the vault.</summary>
        private static GameScreen LearnSunder(Func<GameScreen> next)
        {
            var app = GameApp.I;
            var s = app.Save;
            Join(Training.LearnHero);
            var plan = Training.First(app.Content, s);
            if (Coach.Suppressed || Coach.Off(s) || plan == null || plan.Skill.Id != Training.LearnSkill)
            {
                GrantSunder(app.Content, s);
                app.Persist();
                return next();
            }
            CampTips.MarkSeen(s, Training.TipStation); // this lesson is the training tip
            var screen = new AbilitiesScreen(plan.Hero.ClassId); // GG-T3634: the guided lesson heads the Abilities tab
            string hero = app.Content.ClassName(plan.Hero.ClassId);
            bool Learned() => app.Save != s || s.Hero(Training.LearnHero)?.Known.Contains(Training.LearnSkill) == true;
            CoachWhenShown(screen, s, () => new CoachLesson
            {
                Id = SunderLesson, Kicker = UiText.Get("camp-coach/kicker"), Title = UiText.Get("camp-coach/sunder/title", ("skill", plan.Skill.Name)),
                Text = UiText.Get("camp-coach/sunder/text", ("hero", hero), ("skill", plan.Skill.Name)),
                Image = "Tutorial/" + SunderLesson,
                Steps = new List<CoachStep>
                {
                    new CoachStep { Caption = UiText.Get("camp-coach/tap-learn"), Element = () => CampTipOverlay.Find(CampTips.CraftButton), Done = Learned },
                },
                Finished = _ =>
                {
                    if (app.Save != s) return;
                    GrantSunder(app.Content, s);
                    app.Persist();
                    app.Router.ResetTo(next());
                },
            });
            return screen;
        }

        /// <summary>Runs the lesson once <paramref name="screen"/> is showing and no other lesson is up: polled every 100 ms
        /// from 120 ms, given up after 50 tries or when the save changes.</summary>
        private static void CoachWhenShown(GameScreen screen, SaveData s, Func<CoachLesson> lesson)
        {
            var app = GameApp.I;
            int tries = 0;
            IVisualElementScheduledItem item = null;
            item = app.Stage.schedule.Execute(() =>
            {
                if (app.Save != s || ++tries > 50) { item.Pause(); return; }
                if (app.Router.Current != screen || screen.Root?.panel == null || Coach.Active) return;
                item.Pause();
                Coach.Run(lesson());
            }).StartingIn(120).Every(100);
        }

        /// <summary>Learns Sunder on the Barbarian and puts it on the battle bar (<see cref="Training.SlotFor"/>). Safe to repeat.</summary>
        private static void GrantSunder(ContentDb c, SaveData s)
        {
            var h = s.Hero(Training.LearnHero);
            if (h == null || c.TryAbility(Training.LearnSkill) == null) return;
            if (!h.Known.Contains(Training.LearnSkill)) h.Known.Add(Training.LearnSkill);
            Codex.Unlock(s, CodexKinds.Ability, Training.LearnSkill);
            if (h.Bar.Contains(Training.LearnSkill)) return;
            int slot = Training.SlotFor(s, h);
            if (slot >= 0) Abilities.Assign(c, s, h, slot, Training.LearnSkill);
        }

        /// <summary>GG-T2381: before the Glint scenes the Collector's chest is opened (if it still sits in the bag) and Items
        /// shows its Tome of Bolt, whose "Teach to" Red Mage button a lesson boxes; once the Red Mage knows Bolt,
        /// <paramref name="next"/>. With lessons off the Tome is simply read to her. Either way Bolt ends up on her bar.
        /// GG-T3724: a save past the rematch without her (from before she joined there) gets her now.</summary>
        private static GameScreen LearnBolt(Func<GameScreen> next)
        {
            var app = GameApp.I;
            var c = app.Content;
            var s = app.Save;
            Join(BoltHero);
            var h = s.Hero(BoltHero);
            var tome = c.TryItem(BoltTome);
            if (h == null || tome == null || h.Known.Contains(BoltSkill))
            {
                BarBolt(c, s);
                app.Persist();
                return next();
            }
            bool lesson = !Coach.Suppressed && !Coach.Off(s);
            if (TakeTome(c, s) is string opened && lesson) app.Toast(opened, 2.8f);
            if (!lesson)
            {
                ReadBolt(c, s);
                app.Persist();
                return next();
            }
            app.Persist();
            var screen = new ItemsScreen(tome);
            string hero = c.ClassName(BoltHero);
            string spell = c.TryAbility(BoltSkill)?.Name ?? BoltSkill;
            bool Learned() => app.Save != s || s.Hero(BoltHero)?.Known.Contains(BoltSkill) == true;
            CoachWhenShown(screen, s, () => new CoachLesson
            {
                Id = BoltLesson, Kicker = UiText.Get("camp-coach/bolt/kicker"), Title = UiText.Get("camp-coach/bolt/title", ("tome", tome.Name)),
                Text = UiText.Get("camp-coach/bolt/text", ("tome", tome.Name), ("hero", hero), ("spell", spell)),
                Steps = new List<CoachStep>
                {
                    new CoachStep { Caption = UiText.Get("coach/tap-the", ("name", hero)), Element = () => CampTipOverlay.Find("teach-" + BoltHero), Done = Learned },
                },
                Finished = _ =>
                {
                    if (app.Save != s) return;
                    ReadBolt(c, s);
                    app.Persist();
                    app.Router.ResetTo(next());
                },
            });
            return screen;
        }

        /// <summary>GG-T3724: the Tome of Bolt is in the bag while the Red Mage hasn't read it: out of the Collector's chest when
        /// that is still shut, else given (the chest was opened and the Tome sold, or the save is older than the chest). Returns
        /// what the chest held, or null.</summary>
        private static string TakeTome(ContentDb c, SaveData s)
        {
            string opened = s.Count(BoltChest) > 0 && Chests.Open(c, s, BoltChest, out _) is var r && r.Ok ? r.Message : null;
            if (s.Hero(BoltHero)?.Known.Contains(BoltSkill) == false && c.TryItem(BoltTome) != null && s.Count(BoltTome) <= 0) s.AddItem(BoltTome, 1);
            return opened;
        }

        /// <summary>The Red Mage reads the Tome of Bolt if she hasn't, and Bolt is on her bar. Safe to repeat.</summary>
        private static void ReadBolt(ContentDb c, SaveData s)
        {
            if (s.Hero(BoltHero)?.Known.Contains(BoltSkill) == false) Tomes.Teach(c, s, BoltTome, BoltHero);
            BarBolt(c, s);
        }

        /// <summary>Puts Bolt on the Red Mage's battle bar once she knows it (<see cref="Training.SlotFor"/>). Safe to repeat.</summary>
        private static void BarBolt(ContentDb c, SaveData s)
        {
            var h = s.Hero(BoltHero);
            if (h == null || !h.Known.Contains(BoltSkill) || h.Bar.Contains(BoltSkill) || c.TryAbility(BoltSkill) == null) return;
            int slot = Training.SlotFor(s, h);
            if (slot >= 0) Abilities.Assign(c, s, h, slot, BoltSkill);
        }
    }
}
