using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Bot;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// The guided first battle (US-331, expanded 2026-10-11 — owner: "there needs to be a full tutorial with
    /// explanations and examples, the first battle needs 5 waves of increasing difficulty"). Each lesson opens with a
    /// blocking popup and then coach marks (GG-T539, owner 2026-11-21: "it shows the user what to do with highlights and
    /// arrows and dotted lines ... wait for the user to click that exact area"): the stage dims except the one hero, tile,
    /// slot or button to use, a move's route is a dotted line the drag is held to, and the lesson completes when the player
    /// does exactly that. A lesson whose situation isn't on the board yet (no chain to make, no foe charging) keeps its
    /// popup text in the description panel and puts its marks up the moment the situation arrives, or completes the old way
    /// (the player does it, a few actions pass, or Next). Lessons that need particular foes wait for their wave.
    /// Under automation (no `-coach`) the marks are off and the description panel teaches alone.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private sealed class Lesson
        {
            /// <summary>The lesson image (Resources/Tutorial/&lt;Id&gt;.png) and its save flag.</summary>
            public string Id;
            public string Title => Words("title");
            public string Text => Words("text");
            public string Example => Words("example");
            /// <summary>The popup's one or two lines (GG-T539); the description panel keeps the longer <see cref="Text"/>.</summary>
            public string Short => Words("short");
            private string Words(string part) => UiText.Get("tutorial/" + Id + "/" + part);
            /// <summary>The wave (0-based) the lesson needs on the board: the drill's (<see cref="StageLessonDef.Wave"/>).</summary>
            public int Wave;
            /// <summary>Show the bot's move as a glowing demo while idle (the description panel's mode, without coach marks).</summary>
            public bool DemoMove;
            /// <summary>Done when this returns true for a committed command's events.</summary>
            public Func<BattleScreen, BattleCommand, List<BattleEvent>, bool> Done;
            /// <summary>Highlight on show: the party's first hero of the drill's role (<see cref="StageLessonDef.FocusRole"/>;
            /// GG-T1405: no fixed lead to point at) and its bar slot to pulse.</summary>
            public string FocusRole; public int FocusSlot = -1;
            /// <summary>Actions after which the lesson moves on by itself.</summary>
            public int Patience = 5;
            /// <summary>Done the moment the player holds something to read it (GG-T252).</summary>
            public bool DoneOnInspect;
            /// <summary>GG-T539: the coach marks for this board, or null/empty when its situation isn't here yet.</summary>
            public Func<BattleScreen, List<CoachStep>> Marks;
            /// <summary>Without marks, the lesson stays (in the description panel) until done instead of ending on the popup's Next.</summary>
            public bool Waits;
            /// <summary>GG-T542: the tutorial battle sets this lesson's situation up (<see cref="TutorialSceneCommand"/>) when its
            /// marks find nothing to point at: a chain to close, a foe charging, a plated foe, a full spell bar.</summary>
            public string Scene;
            /// <summary>Stage the scene as the lesson opens even when marks exist (Taunt: a foe closes on the Cleric).</summary>
            public bool SceneFirst;

            /// <summary>GG-T1377: this catalogue lesson as a drill places it (its wave and focus role).</summary>
            public Lesson For(StageLessonDef d)
            {
                var l = (Lesson)MemberwiseClone();
                l.Wave = d.Wave;
                l.FocusRole = d.FocusRole;
                return l;
            }
        }

        /// <summary>GG-T1377: the battle lessons by id, in their first-battle order; a drill's stage picks and places them.</summary>
        // GG-T3004: Core's StageLessonDef.Ids (what a stage's Lessons may name) lists these ids; add or retire one in both.
        private static readonly Lesson[] AllLessons =
        {
            new Lesson { Id = "pincer", DemoMove = true, Waits = true, Scene = "pincer",
                Done = (b, c, e) => e.Exists(x => x is PincerFormedEvent p && p.Team == Team.Hero),
                Marks = b => b.MoveMarks(b.FindMove(pv => pv.Pincers.Exists(p => p.A.IsHero)), "tutorial/pincer/hint") },
            // GG-T252: recognition over recall — anything on screen explains itself. GG-T450: a tap reads it too.
            new Lesson { Id = "read", Patience = 3, DoneOnInspect = true,
                Done = (b, c, e) => false,
                Marks = b => b.ReadMarks() },
            // GG-T190: shoving is a tactic, not an accident — the held hero moves other heroes and enemies into place.
            new Lesson { Id = "shove", Patience = 4, Waits = true, Scene = "shove",
                Done = (b, c, e) => ShovedIntoPincer(e),
                Marks = b => b.MoveMarks(b.FindMove(pv => ShovePincers(b.State, b.findHero, pv)), "tutorial/shove/hint") },
            new Lesson { Id = "hold", Patience = 3, Waits = true,
                Done = (b, c, e) => c is MoveCommand,
                Marks = b => b.CancelMarks() },
            new Lesson { Id = "chain", DemoMove = true, Waits = true, Scene = "chain",
                Done = (b, c, e) => e.Exists(x => x is PincerFormedEvent p && p.Team == Team.Hero && p.ChainIndex >= 1),
                Marks = b => b.MoveMarks(b.FindMove(pv => pv.Pincers.Count(p => p.A.IsHero) >= 2), "tutorial/chain/hint") },
            new Lesson { Id = "support", Waits = true, Patience = 4, Scene = "support",
                Done = (b, c, e) => e.Exists(x => x is PincerFormedEvent p && p.Team == Team.Hero && p.Supporters.Count > 0),
                Marks = b => b.MoveMarks(b.FindMove(pv => pv.Pincers.Exists(p => p.A.IsHero && p.SupportersA.Count + p.SupportersB.Count > 0)), "tutorial/support/hint") },
            new Lesson { Id = "spell", FocusSlot = 0, Waits = true, Scene = "spell",
                Done = (b, c, e) => e.Exists(x => x is CastQueuedEvent q && !q.IsCharge),
                Marks = b => b.AbilityCurrencyBarMarks(b.SlotMarks(a => a.Kind == AbilityKind.Spell, preferHeal: true)) },
            new Lesson { Id = "buffs", Patience = 3, Waits = true, Scene = "buffs",
                Done = (b, c, e) => e.Exists(x => x is BuffAppliedEvent),
                Marks = b => b.BuffMarks() },
            new Lesson { Id = "timeline", Patience = 3,
                Done = (b, c, e) => e.Exists(x => x is PushedBackEvent),
                Marks = b => b.TimelineMarks() },
            new Lesson { Id = "taunt", FocusSlot = 0, Waits = true, Scene = "taunt", SceneFirst = true,
                Done = (b, c, e) => e.Exists(x => x is BuffAppliedEvent a && a.BuffId == "taunting"),
                Marks = b => b.SlotMarks(a => (a.Id ?? "").Contains("taunt")) },
            new Lesson { Id = "guard", Patience = 2,
                Done = (b, c, e) => c is ForfeitTurnForAbilityCurrencyCommand,
                Marks = b => b.GuardMarks() },
            new Lesson { Id = "pickup", Waits = true, Scene = "pickup",
                Done = (b, c, e) => e.Exists(x => x is PickupCollectedEvent),
                Marks = b => b.MoveMarks(b.FindMove(pv => b.State.Pickups.Exists(k => pv.Positions.TryGetValue(b.findHero, out var at) && at == k.At)), "tutorial/pickup/hint") },
            new Lesson { Id = "interrupt", Waits = true, Scene = "interrupt",
                Done = (b, c, e) => e.Exists(x => x is CastStaggeredEvent),
                Marks = b => b.MoveMarks(b.FindMove(pv => pv.Pincers.Exists(p => p.A.IsHero && p.Opponents.Exists(o => b.State.CastEntryOf(o.Id) != null))), "tutorial/interrupt/hint") },
            new Lesson { Id = "plate", Patience = 2, Waits = true, Scene = "plate",
                Done = (b, c, e) => e.Exists(x => x is PlateBrokenEvent),
                Marks = b => b.PlateMarks() },
            // GG-T3293: a foe walled on two or more sides: walls stop slides; come in from the open side.
            new Lesson { Id = "walls", Patience = 2, Waits = true, Scene = "walls",
                Done = (b, c, e) => e.Exists(x => x is PlateBrokenEvent),
                Marks = b => b.WallsMarks() },
            // GG-T2081: the Sleeping Stone's lessons: Info shows the Ward-Engine's immunities, then the Red Mage casts Bolt.
            new Lesson { Id = "immune", Patience = 3, Waits = true,
                Done = (b, c, e) => false,
                Marks = b => b.ImmuneMarks() },
            new Lesson { Id = "bolt", FocusSlot = 0, Waits = true, Scene = "spell",
                Done = (b, c, e) => e.Exists(x => x is CastQueuedEvent q && !q.IsCharge),
                Marks = b => b.AbilityCurrencyBarMarks(b.SlotMarks(a => a.Id == "bolt")) },
        };

        /// <summary>GG-T190: did this command's drag shove an enemy into a line that its drop then pincered?</summary>
        private static bool ShovedIntoPincer(List<BattleEvent> events)
        {
            var shoved = new HashSet<int>();
            foreach (var x in events)
            {
                if (x is DisplacedEvent d) shoved.Add(d.UnitId);
                else if (x is PincerFormedEvent p && p.Team == Team.Hero && p.Opponents.Exists(shoved.Contains)) return true;
                else if (x is TimelineAdvancedEvent) return false; // the move is over; later slides are enemy turns
            }
            return false;
        }

        /// <summary>GG-T1377: this drill's lessons, in its order; empty when the battle teaches none.</summary>
        private Lesson[] Lessons = new Lesson[0];

        /// <summary>GG-T1377: the lessons <paramref name="stage"/> (a drill) lists, each placed on its wave and focus role.</summary>
        private static Lesson[] DrillLessons(StageDef stage) => (stage?.Lessons ?? new List<StageLessonDef>())
            .Select(d => AllLessons.FirstOrDefault(l => l.Id == d.Id)?.For(d)).Where(l => l != null).ToArray();

        private static bool DrillLessonsSeen(SaveData s, StageDef stage) => stage?.Lessons == null || stage.Lessons.All(l => Coach.Seen(s, "battle-" + l.Id));

        /// <summary>GG-T1377: "Drill n of 5": this stage's place among campaign.json's Tutorial drills.</summary>
        private string DrillLabel()
        {
            var drills = Drills.OrderOf(App.Content, State.Stage?.Id);
            int n = drills.FindIndex(id => string.Equals(id, State.Stage?.Id, StringComparison.OrdinalIgnoreCase));
            return n < 0 ? "" : UiText.Get("tutorial/drill-of", ("n", n + 1), ("total", drills.Count)) + " · ";
        }

        public int TutorialStep { get; private set; } = -1;
        private int tutorialActions;
        private bool TutorialActive => TutorialStep >= 0;
        private Lesson CurrentLesson => TutorialActive ? Lessons[TutorialStep] : null;
        private bool LessonWaiting => CurrentLesson != null && State.Wave < CurrentLesson.Wave;
        private bool TutorialDemoMove => CurrentLesson != null && CurrentLesson.DemoMove && !LessonWaiting && !CoachOn;

        /// <summary>GG-T1377: this drill's lessons count as seen; the tutorial is done once every drill's lessons are.</summary>
        private void FinishTutorial()
        {
            TutorialStep = -1;
            if (Coach.Active && (Coach.LessonId ?? "").StartsWith("battle-")) Coach.Cancel();
            if (App.Save != null && !practice)
            {
                foreach (var l in Lessons) Coach.MarkSeen(App.Save, "battle-" + l.Id);
                if (Drills.NewGameOrder(App.Content).All(id => DrillLessonsSeen(App.Save, App.Content.TryStage(id))))
                    App.Save.TutorialDone = true;
                App.Persist();
            }
            SyncPanel();
        }

        /// <summary>GG-T1398: Skip tutorial (confirmed, lessons already off) in a drill leaves it for Camp's first visit;
        /// the drills count as skipped and the battle is never committed. A practice drill only stops its lessons.</summary>
        private void SkipDrills()
        {
            FinishTutorial();
            if (practice || App.Save == null || !Drills.IsDrill(State?.Stage)) return;
            Drills.Skip(App.Save);
            App.Persist();
            App.Audio.Sfx("ui.cancel");
            App.Router.ResetTo(new HubScreen());
        }

        private void AdvanceTutorial(int to)
        {
            if (!TutorialActive || to <= TutorialStep) return;
            if (to >= Lessons.Length) { FinishTutorial(); return; }
            TutorialStep = to;
            tutorialActions = 0;
            hintShown = false; idle = 0f;
            App.Audio.Sfx("ui.select", 0.6f);
            panelUnitId = -1;
            readSlot = -1;
            SyncPanel();
            FocusLesson();
        }

        private void NextLesson() => AdvanceTutorial(TutorialStep + 1);

        /// <summary>A lesson's full text. GG-T2445: the per-mode variants are gone with the retired turn modes; every lesson
        /// is written for Mode A (§2.13.1), one action by any hero per party turn.</summary>
        private string LessonText(Lesson l)
        {
            return l.Text; // GG-T2445: Mode A is the only turn mode, so each lesson has one text
        }

        private void TutorialAfterCommit(BattleCommand cmd, List<BattleEvent> events)
        {
            commitCount++;
            if (cmd is TutorialSceneCommand) return; // a lesson's set-up is nobody's action
            if (Coach.InSteps) coachCommitted = true;
            if (events.Exists(x => x is ReinforcementsArrivedEvent)) reinforcementsArrived = events.OfType<ReinforcementsArrivedEvent>().SelectMany(r => r.Spawned).ToList();
            if (events.Exists(x => x is PlateShatteredEvent p && State.UnitById(p.UnitId)?.Def?.Id == CollectorClass)) collectorPlateShattered = true;
            if (cmd is MoveCommand && events.Exists(x => x is StepBlockedEvent sb && sb.Reason == "plate")) WallHint();
            if (!TutorialActive) { NoteComboRank(events); return; }
            var l = CurrentLesson;
            if (LessonWaiting) return;
            // With coach marks, a lesson moves on when its marks are done; the old completion (the player did it, a few
            // actions passed) runs only once its popup has shown and it has no marks to put up.
            // Autoplay doesn't move lessons on either: they wait for the player to take the battle back.
            if (CoachAvailable && (AutoPlay || Coach.Active || coachPopupFor != TutorialStep)) return;
            tutorialActions++;
            if (l.Done(this, cmd, events) || tutorialActions >= l.Patience) NextLesson();
            if (CoachAvailable) return; // each lesson gets its own popup, even one the player already did
            // A lesson the player already did earlier (a chain in wave 1 …) is skipped as soon as it comes up.
            while (TutorialActive && !LessonWaiting && CurrentLesson.Done(this, cmd, events) && TutorialStep < Lessons.Length - 1) NextLesson();
        }

        /// <summary>A lesson that names a hero/slot selects the hero and pulses the slot (the "example" made visible). With
        /// coach marks the player does the selecting.</summary>
        private void FocusLesson()
        {
            var l = CurrentLesson;
            if (l == null || LessonWaiting || l.FocusRole == null || CoachOn) return;
            var hero = State.Units.FirstOrDefault(u => u.IsHero && u.Alive && u.Def.Role == l.FocusRole);
            if (hero == null) return;
            SelectHero(hero.Id);
            if (l.FocusSlot >= 0 && l.FocusSlot < BarSlots && SlotCell(l.FocusSlot) is VisualElement cell)
            {
                App.StartCoroutine(Tween.Pop(cell, 1.15f, 0.4f));
                App.StartCoroutine(Tween.Pop(board.Units[hero.Id].Root, 1.12f, 0.4f));
            }
        }

        /// <summary>The lesson's recap in the description panel (GG-T449, GG-T1827): the popup's lesson in full, its example,
        /// and Next / Skip for a lesson whose situation hasn't come up yet.</summary>
        private void TutorialCard(VisualElement page)
        {
            var l = CurrentLesson;
            var row = Ui.El("row", page);
            row.style.alignItems = Align.Center;
            var col = Ui.El("col grow", row);
            col.style.flexShrink = 1;
            var title = Ui.Text(DrillLabel() + UiText.Get("tutorial/lesson-of", ("n", TutorialStep + 1), ("total", Lessons.Length)) + " · " + l.Title, "small gold", col);
            title.name = "tutorial-title";
            title.style.whiteSpace = WhiteSpace.NoWrap; // GG-T2812: the drill · lesson · title header is one line; the shared Marquee scrolls it, never wraps or clips
            if (LessonWaiting)
            {
                var w = Ui.Text(UiText.Get("tutorial/next-wave", ("wave", l.Wave + 1)), "tiny", col);
                w.style.whiteSpace = WhiteSpace.Normal;
            }
            else
            {
                var t = Ui.Text(LessonText(l), "tiny", col);
                t.name = "tutorial-text";
                t.style.whiteSpace = WhiteSpace.Normal;
                var ex = Ui.Text(l.Example, "tiny", col);
                ex.name = "tutorial-example";
                ex.style.whiteSpace = WhiteSpace.Normal;
                ex.style.color = Palette.Term;
            }
            // Next / Skip side by side at the top, so they never scroll out of the short panel; 24 px apart (GG-T656, POL-C3).
            var btns = Ui.El("row", row);
            btns.style.flexShrink = 0;
            btns.style.alignSelf = Align.FlexStart;
            bool last = TutorialStep == Lessons.Length - 1;
            Button first = null;
            if (last) (first = RowIcon.IconButton(UiText.Get("tutorial/got-it"), RowKind.Confirm, FinishTutorial, "btn--small btn--primary", btns, confirmTap: false)).name = "tutorial-done";
            else if (!LessonWaiting) (first = RowIcon.IconButton(UiText.Get("tutorial/next"), RowKind.Enter, NextLesson, "btn--small btn--primary", btns)).name = "tutorial-next";
            if (first != null) Ui.Margin(first, right: Space.S24);
            RowIcon.IconButton(UiText.Get("tutorial/skip"), RowKind.Close, FinishTutorial, "btn--small", btns).name = "tutorial-skip";
        }

        /// <summary>When a wave starts, a lesson that was waiting for it comes on stage.</summary>
        private void TutorialWaveStarted()
        {
            if (!TutorialActive) return;
            // GG-T1149: a lesson whose popup showed but whose moment passed (a pickup that rang out) gives way once the next wave's lesson is due.
            while (TutorialStep < Lessons.Length - 1 && coachPopupFor == TutorialStep && !LessonWaiting && Lessons[TutorialStep + 1].Wave <= State.Wave && Lessons[TutorialStep].Waits)
            {
                if (Coach.Active) Coach.Cancel();
                DisarmCoach();
                NextLesson();
            }
            SyncPanel();
            if (!LessonWaiting) { App.Audio.Sfx("ui.select", 0.6f); FocusLesson(); }
        }

        // ─────────────────────────────────────────────────────────────────────────
        // Coach marks (GG-T539)
        // ─────────────────────────────────────────────────────────────────────────

        /// <summary>Blocking lessons with coach marks: not under automation (unless `-coach`), not on autoplay, not once the
        /// player has turned the tutorial off.</summary>
        private bool CoachOn => CoachAvailable && !AutoPlay;
        /// <summary>Coach marks would be on but for autoplay.</summary>
        private bool CoachAvailable => !Coach.Suppressed && App.Save != null && (practice || !Coach.Off(App.Save)) && setupOverride == null;

        private int commitCount, coachTriedAt = -1, coachPopupFor = -1, sceneStep = -1, sceneCommit = -1;
        /// <summary>GG-T1149: how often the current lesson's scene was staged again and its mark aborted, after its popup showed;
        /// a lesson that keeps failing (the pickup rings out, a foe keeps attacking) is skipped instead of repeating forever.</summary>
        private int stuckStep = -1, stuckScenes, stuckAborts;
        private const int StuckLimit = 3;
        private bool NoteStuck(int step, bool scene)
        {
            if (stuckStep != step) { stuckStep = step; stuckScenes = 0; stuckAborts = 0; }
            if (scene) stuckScenes++; else stuckAborts++;
            return stuckScenes >= StuckLimit || stuckAborts >= StuckLimit;
        }
        /// <summary>GG-T1149: skips the lesson in progress when its popup has shown and it is stuck or overdue (the next lesson's wave has begun).</summary>
        private bool SkipStuckLesson(int step)
        {
            if (step >= Lessons.Length - 1 || TutorialStep != step) return false;
            NextLesson();
            return true;
        }
        /// <summary>The armed drag rail: the hero a move mark is for, where it starts, and the only route it may take.</summary>
        private int coachHeroId = -1;
        private Coord coachStart;
        private List<Coord> coachPath;
        private bool coachMoveDone, coachCancelStep, coachCancelDone, coachCommitted;
        private List<int> reinforcementsArrived;
        /// <summary>GG-T853: the best combo rank of B or better that landed since the Combo lesson last looked.</summary>
        private ComboRank comboLanded;
        /// <summary>The hero <see cref="FindMove"/> is trying (read by a lesson's preview test).</summary>
        private int findHero = -1;

        private bool CoachRail => coachHeroId >= 0 && coachPath != null && coachPath.Count > 0 && dragHeroId == coachHeroId;
        private Coord CoachDest => coachPath[coachPath.Count - 1];
        /// <summary>A tap mark on a hero (Spells, Taunt) selects it; it doesn't start a drag.</summary>
        private bool CoachBlocksDrag => Coach.InSteps && coachHeroId < 0 && !coachCancelStep;

        /// <summary>Called every frame: when the player has control and nothing is teaching, the current lesson (or a
        /// battle system met for the first time: Guard, potions, reinforcements, Heavy foes, tactical tiles, hidden mines) opens.</summary>
        private void TickCoach()
        {
            // GG-T2404: one tutorial surface at a time: the panel drops its lesson card while a coach popup or caption is up,
            // and takes it back when the coach closes.
            if (Coach.Active != panelCoachOn)
            {
                panelCoachOn = Coach.Active;
                if (TutorialActive) SyncPanel();
            }
            if (Coach.Active)
            {
                if (AutoPlay || ended) Coach.Cancel();
                return;
            }
            if (!CoachOn || !CanCommand() || pressing || TargetingSlot >= 0 || State.IsOver) return;
            if (TutorialActive)
            {
                // GG-T2374: while the drill's next lesson waits for its wave (the bridge skirmish's wave 0 after Pickups),
                // a hurt hero still gets the Potions lesson.
                if (!LessonWaiting) StartTutorialCoach();
                else if (!practice) StartPotionLesson();
                return;
            }
            if (!practice) StartSystemLesson();
        }

        private void StartTutorialCoach()
        {
            int step = TutorialStep;
            if (step == 0 && !drillIntroShown && coachPopupFor < 0 && !string.IsNullOrEmpty(State.Stage?.Intro)) { DrillIntro(); return; }
            var l = CurrentLesson;
            bool popupDone = coachPopupFor == step;
            // A lesson waiting for its situation looks again only after the board changed.
            if (popupDone && coachTriedAt == commitCount) return;
            coachTriedAt = commitCount;
            var marks = SafeMarks(l.Marks);
            // GG-T542: the tutorial battle sets the lesson's situation up when there is nothing to point at (or, for
            // Taunt, as the lesson opens), once per board: the marks are looked for again after it plays.
            if (l.Scene != null && State.Tutorial && (marks.Count == 0 || (l.SceneFirst && !popupDone)) && !(sceneStep == step && sceneCommit == commitCount))
            {
                if (popupDone && NoteStuck(step, true) && SkipStuckLesson(step)) return;
                Commit(new TutorialSceneCommand { Scene = l.Scene });
                sceneStep = step;
                sceneCommit = commitCount;
                coachTriedAt = -1;
                return;
            }
            if (popupDone && marks.Count == 0) return;
            coachPopupFor = step;
            coachCommitted = false;
            ClearHint();
            bool hadMarks = marks.Count > 0;
            Coach.Run(new CoachLesson
            {
                Id = "battle-" + l.Id,
                Kicker = DrillLabel() + UiText.Get("tutorial/lesson-of", ("n", step + 1), ("total", Lessons.Length)),
                Title = l.Title,
                Text = l.Short ?? LessonText(l),
                Image = "Tutorial/" + l.Id,
                Steps = marks,
                SkipPopup = popupDone,
                Hold = CoachHold,
                Avoid = HeroesRect,
                Practice = practice,
                Finished = how => TutorialCoachEnded(step, how, hadMarks),
            });
        }

        private bool drillIntroShown;
        private bool panelCoachOn;

        /// <summary>GG-T1641: the drill's intro card (its stage's <see cref="StageDef.Intro"/>) before the first lesson: a coach
        /// popup with no marks, so it fades in with its chime (Reduce Motion drops the fade) and Next opens lesson 1.</summary>
        private void DrillIntro()
        {
            drillIntroShown = true;
            ClearHint();
            var stage = State.Stage;
            Coach.Run(new CoachLesson
            {
                Id = "drill-intro-" + stage.Id,
                Kicker = DrillLabel().TrimEnd(' ', '·'),
                Title = stage.Name,
                Text = string.Equals(App.Content.Campaign?.Tutorial?.FirstOrDefault(), stage.Id, StringComparison.OrdinalIgnoreCase) ? Coach.LoopLine + "\n\n" + stage.Intro : stage.Intro,
                Hold = CoachHold,
                Avoid = HeroesRect,
                Practice = practice,
                Finished = how =>
                {
                    if (how == CoachEnd.TurnedOff) SkipDrills();
                    else if (how == CoachEnd.Cancelled) drillIntroShown = false;
                },
            });
        }

        private bool CoachHold() => Paused || playing || ended || State == null || State.IsOver;

        /// <summary>GG-T2404: the party's tiles on the board (world space), which a drill's popup card stays clear of.</summary>
        private Rect? HeroesRect()
        {
            Rect? all = null;
            if (State == null || board == null) return null;
            foreach (var u in State.Units)
            {
                if (!u.IsHero || !u.Alive || !board.Units.TryGetValue(u.Id, out var v) || v?.Root?.panel == null) continue;
                var r = v.Root.worldBound;
                all = all is Rect a ? Rect.MinMaxRect(Mathf.Min(a.xMin, r.xMin), Mathf.Min(a.yMin, r.yMin), Mathf.Max(a.xMax, r.xMax), Mathf.Max(a.yMax, r.yMax)) : r;
            }
            return all;
        }

        private void TutorialCoachEnded(int step, CoachEnd how, bool hadMarks)
        {
            DisarmCoach();
            if (how == CoachEnd.TurnedOff) { SkipDrills(); return; }
            if (how == CoachEnd.Cancelled) { coachPopupFor = -1; return; }
            if (TutorialStep != step) return;
            var l = Lessons[step];
            if (step == Lessons.Length - 1) { FinishTutorial(); return; }
            if (how == CoachEnd.Completed && (hadMarks || !l.Waits)) NextLesson();
            // Aborted, or no marks for a lesson that waits: the popup's words stay in the description panel and the lesson
            // completes the old way, or puts its marks up when its situation arrives.
            else
            {
                if (how == CoachEnd.Aborted && l.Waits && NoteStuck(step, false) && SkipStuckLesson(step)) return;
                SyncPanel();
            }
        }

        private void DisarmCoach()
        {
            coachHeroId = -1; coachPath = null; coachCancelStep = false;
        }

        private List<CoachStep> SafeMarks(Func<BattleScreen, List<CoachStep>> build)
        {
            if (build == null) return new List<CoachStep>();
            try { return build(this) ?? new List<CoachStep>(); }
            catch (Exception ex) { Debug.LogException(ex); return new List<CoachStep>(); }
        }

        // ── Lessons met outside the first battle (GG-T539: each fires the first time its system appears) ──

        private void StartSystemLesson()
        {
            var s = App.Save;
            if (StartRematchLesson(s)) return;
            if (Coach.Pending(s, "battle-guard") && BattleEngine.TooLittleTime(State))
            {
                RunSystem("battle-guard", UiText.Get("tutorial/system/guard/title"), UiText.Get("tutorial/system/guard/text"), GuardMarks());
                return;
            }
            if (StartPotionLesson()) return;
            if (comboLanded >= ComboRank.B)
            {
                // GG-T853: the first B-or-better combo opens the Combo lesson.
                var rank = comboLanded;
                comboLanded = ComboRank.None;
                if (Coach.Pending(s, "battle-combo"))
                {
                    RunSystem("battle-combo", UiText.Get("tutorial/system/combo/title"), UiText.Get("tutorial/system/combo/text", ("rank", rank)), ComboMarks(rank));
                    return;
                }
            }
            if (reinforcementsArrived != null && reinforcementsArrived.Count > 0)
            {
                var ids = reinforcementsArrived;
                reinforcementsArrived = null;
                if (Coach.Pending(s, "battle-reinforce"))
                    RunSystem("battle-reinforce", UiText.Get("tutorial/system/reinforce/title"), UiText.Get("tutorial/system/reinforce/text"), ReinforceMarks(ids));
                if (Coach.Active) return;
            }
            // GG-T908: the bombastic-battle systems, each the first time it is on the board (a lesson whose situation is
            // gone by the time the player has control simply waits for the next one).
            if (Coach.Pending(s, "battle-heavy") && HeavyFoe() is Unit heavy)
            {
                RunSystem("battle-heavy", UiText.Get("tutorial/system/heavy/title"), UiText.Get("tutorial/system/heavy/text"), HeavyMarks(heavy));
                return;
            }
            if (Coach.Pending(s, "battle-tactical") && TacticalTile() is Coord laid)
            {
                RunSystem("battle-tactical", UiText.Get("tutorial/system/tactical/title"), UiText.Get("tutorial/system/tactical/text"), TacticalMarks(laid));
                return;
            }
            if (Coach.Pending(s, "battle-hidden") && HiddenMine() is Coord mine)
            {
                RunSystem("battle-hidden", UiText.Get("tutorial/system/hidden/title"), UiText.Get("tutorial/system/hidden/text"), HiddenMarks(mine));
                return;
            }
            StartJustInTimeLesson();
        }

        /// <summary>campaign.json Prologue's rematch battle (StoryBeats' RematchBattle) and the camp skill it coaches.</summary>
        private const int RematchBattle = 4;
        private const string SunderHero = "barbarian", SunderSkill = "sunder", CollectorClass = "collector";

        private bool collectorPlateShattered;

        private bool InRematch()
        {
            var p = App.Content?.Campaign?.Prologue;
            return p != null && p.Count > RematchBattle && p[RematchBattle] == stageId;
        }

        /// <summary>GG-T2375: the rematch coaches Sunder on the Tithe Collector's plate, then, once it shatters, a pincer
        /// from the front.</summary>
        private bool StartRematchLesson(SaveData s)
        {
            if (!InRematch() || !(State.Units.FirstOrDefault(u => u.Alive && u.Def?.Id == CollectorClass) is Unit collector)) return false;
            if (Coach.Pending(s, "battle-sunder") && SunderPick() is (Unit barbarian, int slot))
            {
                RunSystem("battle-sunder", UiText.Get("tutorial/system/sunder/title"), UiText.Get("tutorial/system/sunder/text"),
                    CastMarks(barbarian, slot, collector));
                if (Coach.Active) return true;
            }
            if (collectorPlateShattered && Coach.Pending(s, "battle-pincer-front"))
            {
                int id = collector.Id;
                RunSystem("battle-pincer-front", UiText.Get("tutorial/system/pincer-front/title"), UiText.Get("tutorial/system/pincer-front/text"),
                    MoveMarks(FindMove(pv => pv.Pincers.Exists(p => p.Opponents.Exists(o => o.Id == id))), "tutorial/pincer-front/hint"));
                if (Coach.Active) return true;
            }
            return false;
        }

        /// <summary>The Barbarian's Sunder slot, when it is ready.</summary>
        private (Unit, int)? SunderPick()
        {
            var h = State.Units.FirstOrDefault(u => u.IsCommandable && u.Alive && u.Def?.Id == SunderHero);
            if (h == null) return null;
            for (int i = 0; i < BarSlots; i++)
                if (BattleEngine.SlotAbility(State, h, i)?.Id == SunderSkill && BattleEngine.GetSlotStatus(State, h.Id, i) == SlotStatus.Ready) return (h, i);
            return null;
        }

        /// <summary>The Potions lesson, the first time a hero is hurt with a potion ready on a bar: hero, Abilities, the
        /// Consumables tab, the potion, Use, the most hurt hero, confirm.</summary>
        private bool StartPotionLesson()
        {
            if (!Coach.Pending(App.Save, "battle-potion") || !(PotionPick() is (Unit hero, int slot))) return false;
            RunSystem("battle-potion", UiText.Get("tutorial/system/potion/title"), UiText.Get("tutorial/system/potion/text"), CastMarks(hero, slot));
            return Coach.Active;
        }

        /// <summary>GG-T1960: the drill lessons that left the drills (UX review §4.4), each taught the first time its situation
        /// is on the board in a real stage, at most one per <see cref="JustInTimeGapSeconds"/>.</summary>
        private static readonly string[] JustInTimeLessons = { "support", "shove", "buffs", "taunt", "pickup", "interrupt", "plate", "walls" };

        private const float JustInTimeGapSeconds = 60f;
        private float lastJustInTimeAt = float.NegativeInfinity;

        private void StartJustInTimeLesson()
        {
            if (State.Tutorial || Time.unscaledTime - lastJustInTimeAt < JustInTimeGapSeconds) return;
            foreach (var id in JustInTimeLessons)
            {
                if (!Coach.Pending(App.Save, "battle-" + id) || (id == "taunt" && !HealerHurt())) continue;
                var l = AllLessons.First(x => x.Id == id);
                var marks = SafeMarks(l.Marks);
                if (marks.Count == 0) continue;
                lastJustInTimeAt = Time.unscaledTime;
                RunSystem("battle-" + id, l.Title, l.Short, marks);
                return;
            }
        }

        /// <summary>GG-T3293: the first slide a wall refuses (<see cref="StepBlockedEvent"/> "plate", or the drag held at a
        /// wall) puts one line on the Commander card, once per profile; the flag is spent only when it shows.</summary>
        private void WallHint()
        {
            if (AutoPlay || App.Save == null || App.Save.TestMode || !Coach.TakeWallHint(App.Save)) return;
            App.Persist();
            Advise(UiText.Get("panel/hint-walls"));
        }

        /// <summary>GG-T1960: Taunt is taught once a foe has reached the party's Healer.</summary>
        private bool HealerHurt() => State.Units.Exists(u => u.IsCommandable && u.Alive && u.Def.Role == "Healer" && u.HpFraction < 1f);

        // ── GG-T908: Heavy foes, tactical tiles, hidden mines ──

        /// <summary>A foe on the board that is Heavy now (not Floating), in plain sight (not a hidden mimic).</summary>
        private Unit HeavyFoe() => State.Units.FirstOrDefault(u => u.Alive && !u.IsHero && u.Team == Team.Enemy && u.IsHeavy && !RegionBoard.Hidden(State, u));

        private List<CoachStep> HeavyMarks(Unit u)
        {
            int id = u.Id;
            return new List<CoachStep>
            {
                new CoachStep
                {
                    Caption = UiText.Get("coach/heavy", ("unit", u.Name)), Area = () => UnitRect(id), Info = true,
                    Valid = () => State.UnitById(id) is Unit x && x.Alive,
                },
            };
        }

        /// <summary>A timed harmful tile the party laid (a hero's firewall or mine), drawn with its life ring.</summary>
        private Coord? TacticalTile()
        {
            foreach (var kv in State.Region.Tiles)
            {
                var m = kv.Value;
                if (m.OwnerTeam != Team.Hero || !m.Hazard || m.LifeTicks <= 0 || !RegionBoard.Sees(m, Team.Hero)) continue;
                if ((State.Content?.TryTileState(m.State)?.LifeSeconds ?? 0f) > 0f) return kv.Key;
            }
            return null;
        }

        private List<CoachStep> TacticalMarks(Coord c)
        {
            var m = State.Region.At(c);
            if (m == null) return null;
            string state = m.State;
            return new List<CoachStep>
            {
                new CoachStep { Caption = UiText.Get("coach/mark-holds", ("mark", MarkWord(state))), Area = () => TileRect(c), Info = true, Valid = () => MarkStillAt(c, state) },
            };
        }

        /// <summary>A mark the party can see that fades from sight: still in its seen-by-all window, or the party's own
        /// already hidden (drawn faint for its own side).</summary>
        private Coord? HiddenMine()
        {
            foreach (var kv in State.Region.Tiles)
            {
                var m = kv.Value;
                if ((m.SightTicks > 0 || m.Hidden) && RegionBoard.Sees(m, Team.Hero)) return kv.Key;
            }
            return null;
        }

        private List<CoachStep> HiddenMarks(Coord c)
        {
            var m = State.Region.At(c);
            if (m == null) return null;
            string state = m.State, word = MarkWord(state);
            string caption = m.Hidden ? UiText.Get("coach/mark-faded", ("mark", word))
                : m.OwnerTeam == Team.Hero ? UiText.Get("coach/mark-fading-yours", ("mark", word))
                : UiText.Get("coach/mark-fading-theirs", ("mark", word));
            return new List<CoachStep>
            {
                new CoachStep { Caption = caption, Area = () => TileRect(c), Info = true, Valid = () => MarkStillAt(c, state) },
            };
        }

        /// <summary>The marks' step stays only while the party still sees that mark on that tile (never a soft-lock).</summary>
        private bool MarkStillAt(Coord c, string state) =>
            State?.Region?.At(c) is TileMark m && string.Equals(m.State, state, StringComparison.OrdinalIgnoreCase) && RegionBoard.Sees(m, Team.Hero);

        /// <summary>A tile state's id as a word for a caption ("firewall", "mine", "buried mine").</summary>
        private static string MarkWord(string state)
        {
            if (string.IsNullOrEmpty(state)) return UiText.Get("coach/mark/tile");
            var w = state.ToLowerInvariant();
            if (w.Contains("firewall")) return UiText.Get("coach/mark/firewall");
            if (w.Contains("mine")) return UiText.Get("coach/mark/mine");
            return w.Replace('_', ' ').Replace('-', ' ');
        }

        private void RunSystem(string id, string title, string text, List<CoachStep> marks)
        {
            if (marks == null || marks.Count == 0) return;
            coachCommitted = false;
            ClearHint();
            Coach.Run(new CoachLesson
            {
                Id = id, Kicker = UiText.Get("tutorial/new"), Title = title, Text = text, Image = "Tutorial/" + id.Substring("battle-".Length),
                Steps = marks, Hold = CoachHold, Finished = how => { DisarmCoach(); if (how == CoachEnd.TurnedOff) SkipDrills(); },
            });
        }

        /// <summary>GG-T853: keeps the best combo rank of B or better a command's playback showed (outside the first battle).</summary>
        private void NoteComboRank(List<BattleEvent> events)
        {
            foreach (var x in events)
            {
                var r = x is ComboChangedEvent cc ? cc.Rank : x is ComboEndedEvent ce ? ce.Rank : ComboRank.None;
                if (r >= ComboRank.B && r > comboLanded) comboLanded = r;
            }
        }

        /// <summary>GG-T853: one mark on the hero with the largest share of the combo that landed (GG-T1828: the meter left
        /// the board), else on any hero still standing.</summary>
        private List<CoachStep> ComboMarks(ComboRank rank)
        {
            var u = State?.UnitById(comboTopUnit);
            if (u == null || !u.Alive || board == null || !board.Units.ContainsKey(u.Id))
                u = State?.Units.FirstOrDefault(x => x.IsCommandable && x.Alive && board != null && board.Units.ContainsKey(x.Id));
            if (u == null) return null;
            int id = u.Id;
            return new List<CoachStep>
            {
                new CoachStep
                {
                    Caption = UiText.Get("coach/combo-rank", ("rank", rank)),
                    Element = () => board != null && board.Units.TryGetValue(id, out var v) ? v.Root : null, Info = true,
                    Valid = () => board != null && board.Units.ContainsKey(id),
                },
            };
        }

        /// <summary>A hero with a ready item (a potion) on its bar while someone in the party is hurt.</summary>
        private (Unit, int)? PotionPick()
        {
            if (!State.Units.Exists(u => u.IsCommandable && u.Alive && u.HpFraction < 0.8f)) return null;
            foreach (var h in State.Units.Where(u => u.IsCommandable && u.Alive))
                for (int i = 0; i < BarSlots; i++)
                {
                    var a = BattleEngine.SlotAbility(State, h, i);
                    if (a != null && a.Kind == AbilityKind.Item && BattleEngine.GetSlotStatus(State, h.Id, i) == SlotStatus.Ready) return (h, i);
                }
            return null;
        }

        // ── Mark builders ──────────────────────────────────────────────────────────

        /// <summary>A cast mark for the first ready bar slot (any hero) whose ability passes <paramref name="want"/>; a heal first
        /// when <paramref name="preferHeal"/>.</summary>
        private List<CoachStep> SlotMarks(Func<AbilityDef, bool> want, bool preferHeal = false)
        {
            var found = new List<(Unit hero, int slot, AbilityDef a)>();
            foreach (var h in State.Units.Where(u => u.IsCommandable && u.Alive))
                for (int i = 0; i < BarSlots; i++)
                {
                    var a = BattleEngine.SlotAbility(State, h, i);
                    if (a != null && want(a) && BattleEngine.GetSlotStatus(State, h.Id, i) == SlotStatus.Ready) found.Add((h, i, a));
                }
            if (found.Count == 0) return null;
            var pick = preferHeal ? found.OrderByDescending(f => f.a.BaseHeal > 0).First() : found[0];
            return CastMarks(pick.hero, pick.slot);
        }

        private Rect? TileRect(Coord c) => board == null ? (Rect?)null
            : board.Root.LocalToWorld(new Rect(BoardView.PosOf(c), new Vector2(BoardView.Tile, BoardView.Tile)));

        private Rect? UnitRect(int id)
        {
            var u = State.UnitById(id);
            if (u == null || !u.Alive || board == null) return null;
            return board.Root.LocalToWorld(new Rect(BoardView.PosOf(u.Pos), new Vector2(BoardView.Tile * u.W, BoardView.Tile * u.H)));
        }

        private Vector2 TileCenter(Coord c) => board.Root.LocalToWorld(BoardView.CenterOf(c));

        private Rect? RouteRect(Coord start, List<Coord> route)
        {
            var all = new List<Coord>(route) { start };
            int x0 = all.Min(c => c.X), x1 = all.Max(c => c.X), y0 = all.Min(c => c.Y), y1 = all.Max(c => c.Y);
            return board.Root.LocalToWorld(new Rect(x0 * BoardView.Tile, y0 * BoardView.Tile, (x1 - x0 + 1) * BoardView.Tile, (y1 - y0 + 1) * BoardView.Tile));
        }

        private MoveCommand BotMove()
        {
            var bot = new HeroBot(7);
            return bot.BestMove(State) ?? bot.Decide(State) as MoveCommand;
        }

        /// <summary>The shortest move (any hero, an L-shaped route to any tile) whose preview passes <paramref name="want"/>;
        /// the bot's best move first.</summary>
        private MoveCommand FindMove(Func<MovePreview, bool> want)
        {
            var best = BotMove();
            if (best != null && best.Path.Count > 0 && Test(best.HeroId, best.Path)) return best;
            MoveCommand found = null;
            foreach (var h in State.Units.Where(u => u.IsCommandable && u.Alive && BattleEngine.CanMove(State, u.Id)))
                for (int y = 0; y < BattleConfig.Rows; y++)
                    for (int x = 0; x < BattleConfig.Cols; x++)
                    {
                        var to = new Coord(x, y);
                        if (to == h.Pos) continue;
                        foreach (var path in new[] { LPath(h.Pos, to, true), LPath(h.Pos, to, false) })
                        {
                            if (found != null && path.Count >= found.Path.Count) continue;
                            if (Test(h.Id, path)) found = new MoveCommand { HeroId = h.Id, Path = path };
                        }
                    }
            findHero = -1;
            return found;

            bool Test(int heroId, List<Coord> path)
            {
                findHero = heroId;
                var pv = BattleEngine.PreviewMove(State, heroId, path);
                return pv.StepsTaken.Count == path.Count && want(pv);
            }
        }

        private static List<Coord> LPath(Coord from, Coord to, bool xFirst)
        {
            var p = new List<Coord>();
            var c = from;
            void Walk(bool horizontal)
            {
                while (horizontal ? c.X != to.X : c.Y != to.Y)
                {
                    c = horizontal ? new Coord(c.X + Math.Sign(to.X - c.X), c.Y) : new Coord(c.X, c.Y + Math.Sign(to.Y - c.Y));
                    p.Add(c);
                }
            }
            Walk(xFirst); Walk(!xFirst);
            return p;
        }

        private static bool ShovePincers(BattleState s, int hero, MovePreview pv)
        {
            if (pv.Pincers.Count == 0 || hero < 0) return false;
            var shove = ShovePreview.Of(s, hero, pv);
            return pv.Pincers.Exists(p => p.A.IsHero && shove.CompletedByShove(p));
        }

        /// <summary>A move mark: box the hero, a dotted route to a dashed destination box, and a drag held to that route.</summary>
        private List<CoachStep> MoveMarks(MoveCommand m, string hint)
        {
            var hero = m == null ? null : State.UnitById(m.HeroId);
            if (hero == null || m.Path == null || m.Path.Count == 0) return null;
            var start = hero.Pos;
            var route = new List<Coord>(m.Path);
            var dest = route[route.Count - 1];
            int id = hero.Id;
            string name = hero.Name;
            return new List<CoachStep>
            {
                new CoachStep
                {
                    Caption = UiText.Get(hint ?? "tutorial/move-hint", ("hero", name)),
                    // While the hero is lifted the whole route stays lit, so the held token isn't dimmed.
                    Area = () => dragging && dragHeroId == id ? RouteRect(start, route) : TileRect(start),
                    Path = () => { var pts = new List<Vector2> { TileCenter(start) }; foreach (var c in route) pts.Add(TileCenter(c)); return pts; },
                    Goal = () => TileRect(dest),
                    Done = () => coachMoveDone,
                    Dock = true,
                    Valid = () => coachMoveDone || dragging || (State.UnitById(id) is Unit u && u.Alive && u.Pos == start && BattleEngine.CanMove(State, id)),
                    Enter = () => { coachHeroId = id; coachStart = start; coachPath = route; coachMoveDone = false; },
                    Exit = () => { coachHeroId = -1; coachPath = null; },
                },
            };
        }

        /// <summary>The hold timer: lift a hero and drop it off the board (any drop cancels during this mark).</summary>
        private List<CoachStep> CancelMarks()
        {
            var hero = State.Units.FirstOrDefault(u => u.IsCommandable && u.Alive && BattleEngine.CanMove(State, u.Id));
            if (hero == null) return null;
            int id = hero.Id;
            var start = hero.Pos;
            return new List<CoachStep>
            {
                new CoachStep
                {
                    Caption = UiText.Get("coach/lift-cancel", ("hero", hero.Name)),
                    Area = () => dragging && dragHeroId == id ? board.Root.worldBound : TileRect(start),
                    Done = () => coachCancelDone,
                    Dock = true,
                    Valid = () => coachCancelDone || dragging || BattleEngine.CanMove(State, id),
                    Enter = () => { coachCancelStep = true; coachCancelDone = false; },
                    Exit = () => coachCancelStep = false,
                },
            };
        }

        private List<CoachStep> ReadMarks()
        {
            var foe = State.Units.FirstOrDefault(u => u.Alive && !u.IsHero && !u.IsIndependent && !u.IsNeutral);
            if (foe == null) return null;
            int id = foe.Id;
            return new List<CoachStep>
            {
                new CoachStep { Caption = UiText.Get("coach/read-card", ("unit", foe.Name)), Area = () => UnitRect(id),
                    Done = () => InspectCard.IsOpen, Valid = () => State.UnitById(id) is Unit u && u.Alive },
            };
        }

        /// <summary>GG-T2081: Info on, then the foe whose resistances are the lesson (<see cref="ClassDef.RevealResistances"/>).</summary>
        private List<CoachStep> ImmuneMarks()
        {
            var foe = State.Units.FirstOrDefault(u => u.Alive && !u.IsHero && u.Def.RevealResistances);
            if (foe == null || infoButton == null) return null;
            int id = foe.Id;
            bool Alive() => State.UnitById(id) is Unit u && u.Alive;
            return new List<CoachStep>
            {
                new CoachStep { Caption = UiText.Get("coach/tap-info"), Element = () => infoButton,
                    Done = () => examining, Valid = Alive },
                new CoachStep { Caption = UiText.Get("coach/immune-card", ("unit", foe.Name)), Area = () => UnitRect(id),
                    Done = () => examineCard != null, Valid = () => examining && Alive() },
            };
        }

        /// <summary>A cast mark: tap the hero, Abilities, the move's tab and row, Perform / Cast / Use, the target (when it has
        /// one), then Cast / Use / Go.</summary>
        private List<CoachStep> CastMarks(Unit hero, int slot, Unit aimAt = null)
        {
            if (hero == null || slot < 0 || slot >= BarSlots) return null;
            var a = BattleEngine.SlotAbility(State, hero, slot);
            if (a == null || BattleEngine.GetSlotStatus(State, hero.Id, slot) != SlotStatus.Ready) return null;
            int id = hero.Id;
            Coord? target = null;
            if (a.Mode != TargetMode.Auto)
            {
                var valid = BattleEngine.ValidTargets(State, id, slot);
                if (valid.Count == 0) return null;
                if (aimAt != null)
                {
                    var at = valid.Where(t => State.UnitAt(t)?.Id == aimAt.Id).ToList();
                    if (at.Count == 0) return null;
                    valid = at;
                }
                bool harmful = a.BaseDamage > 0 || a.Filter == TargetFilter.EnemyOnly;
                // A heal or a potion goes to the most hurt ally it can reach; anything harmful to a foe.
                var pick = harmful
                    ? valid.FirstOrDefault(t => State.UnitAt(t) is Unit u && !u.IsHero)
                    : valid.Where(t => State.UnitAt(t) is Unit u && u.IsHero).OrderBy(t => State.UnitAt(t).HpFraction).FirstOrDefault();
                target = valid.Contains(pick) ? pick : valid[0];
            }
            string verb = CommitVerb(a);
            var path = ActionTree.PathTo(ActionTree.For(State, hero), slot);
            if (path == null) return null;
            bool Aiming() => coachCommitted || (SelectedHeroId == id && TargetingSlot == slot);
            bool Ready() => coachCommitted || (SelectedHeroId == id && BattleEngine.GetSlotStatus(State, id, slot) == SlotStatus.Ready);
            bool SheetOpen() => AbilitiesOpen && sheetHeroId == id;
            bool SheetAt(int depth) => SheetOpen() && sheetPath.Count > depth
                && Enumerable.Range(0, depth + 1).All(i => sheetPath[i].Name == path[i].Name && sheetPath[i].Slot == path[i].Slot);
            var marks = new List<CoachStep>
            {
                new CoachStep { Caption = UiText.Get("coach/tap-the", ("name", hero.Name)), Area = () => UnitRect(id),
                    Done = () => coachCommitted || (SelectedHeroId == id && !pressing), Valid = () => State.UnitById(id) is Unit u && u.Alive },
                new CoachStep { Caption = UiText.Get("coach/find-ability", ("ability", a.Name)), Element = () => abilitiesButton,
                    Done = () => Aiming() || SheetOpen(), Valid = Ready },
            };
            // The sheet (GG-T1922): the move's tab, any folder holding it, its row, then the commit button. A step the sheet
            // already stands past (it opened on that tab) is done at once.
            for (int d = 0; d < path.Count; d++)
            {
                var node = path[d];
                int depth = d;
                string el = node.IsMove ? "move" + node.Slot : d == 0 ? "tab-" + node.Name.ToLowerInvariant().Replace(' ', '-') : "folder-" + node.Name.ToLowerInvariant();
                marks.Add(new CoachStep { Caption = node.IsMove ? UiText.Get("coach/tap", ("name", a.Name)) : d == 0 ? UiText.Get("coach/tap-tab", ("name", node.Name)) : UiText.Get("coach/open", ("name", node.Name)),
                    Element = () => sheetVeil?.Q(el), Done = () => Aiming() || SheetAt(depth), Valid = Ready });
            }
            marks.Add(new CoachStep { Caption = UiText.Get("coach/tap", ("name", CommitVerb(a))), Element = () => sheetVeil?.Q("abilities-commit"), Done = Aiming, Valid = Ready });
            if (target is Coord t)
            {
                var who = State.UnitAt(t);
                marks.Add(new CoachStep { Caption = who != null ? UiText.Get("coach/aim-unit", ("unit", who.Name), ("ability", a.Name)) : UiText.Get("coach/aim-tile", ("ability", a.Name)), Area = () => TileRect(t),
                    Done = () => coachCommitted || (Aiming() && PendingTarget == t), Valid = Aiming });
            }
            marks.Add(new CoachStep { Caption = UiText.Get("coach/tap", ("name", verb)), Element = () => Root?.Q("confirm-action"), Done = () => coachCommitted,
                Valid = () => coachCommitted || (Aiming() && PendingTarget.HasValue) });
            return marks;
        }

        private List<CoachStep> BuffMarks()
        {
            var u = State.Units.FirstOrDefault(x => x.Alive && x.Buffs.Count > 0);
            if (u == null) return null;
            int id = u.Id;
            return new List<CoachStep>
            {
                new CoachStep { Caption = UiText.Get("coach/buff-pips", ("unit", u.Name)), Area = () => UnitRect(id),
                    Done = () => InspectCard.IsOpen || panelUnitId == id, Valid = () => State.UnitById(id) is Unit x && x.Alive },
            };
        }

        private List<CoachStep> TimelineMarks()
        {
            var marks = new List<CoachStep>
            {
                new CoachStep { Caption = UiText.Get("coach/timeline-next"), Element = () => timelineSlot, Info = true },
                new CoachStep { Caption = UiText.Get("coach/timeline-flow"), Element = () => Root?.Q("timeline"), Info = true },
            };
            var next = State.Units.Where(u => u.Alive && !u.IsHero && BattleEngine.ActionsUntilTurn(State, u.Id) >= 0)
                .OrderBy(u => BattleEngine.ActionsUntilTurn(State, u.Id)).FirstOrDefault();
            if (next != null)
            {
                int id = next.Id;
                marks.Add(new CoachStep { Caption = UiText.Get("coach/timeline-ringed", ("unit", next.Name)), Area = () => UnitRect(id), Info = true });
            }
            return marks;
        }

        private List<CoachStep> GuardMarks() => forfeitTurnForAbilityCurrencyButton == null ? null : new List<CoachStep>
        {
            new CoachStep { Caption = UiText.Get("coach/guard-mana"), Element = () => partyAbilityCurrencyHost, Info = true },
            new CoachStep { Caption = UiText.Get("coach/tap-guard"), Element = () => forfeitTurnForAbilityCurrencyButton, Done = () => coachCommitted },
        };

        /// <summary>GG-T1934: the spell lesson opens on the party mana bar and the action row before the cast's own marks.</summary>
        private List<CoachStep> AbilityCurrencyBarMarks(List<CoachStep> cast)
        {
            if (cast == null || partyAbilityCurrencyHost == null) return cast;
            cast.InsertRange(0, new[]
            {
                new CoachStep { Caption = UiText.Get("coach/mana-bar"), Element = () => partyAbilityCurrencyHost, Info = true },
                new CoachStep { Caption = UiText.Get("coach/ability-bar"), Element = () => abilityBar, Info = true },
            });
            return cast;
        }

        private List<CoachStep> PlateMarks()
        {
            var u = State.Units.FirstOrDefault(x => x.Alive && !x.IsHero && x.HasPlate);
            if (u == null) return null;
            int id = u.Id;
            return new List<CoachStep>
            {
                new CoachStep { Caption = UiText.Get("coach/plate", ("unit", u.Name)), Area = () => UnitRect(id), Info = true },
            };
        }

        /// <summary>GG-T3293: the foe the walls lesson points at: the first living foe in plain sight with two or more standing
        /// walls (a Front-only shield never qualifies), or null.</summary>
        public static Unit WallsLessonFoe(BattleState s) =>
            s.Units.FirstOrDefault(x => x.Alive && x.Team == Team.Enemy && x.Walls.Count(w => w.Standing) >= 2 && !RegionBoard.Hidden(s, x));

        /// <summary>GG-T3293: the first foe with two or more standing walls in plain sight: one mark on its walls, then one
        /// on the tile beyond an open side (none for a shell walled all round).</summary>
        private List<CoachStep> WallsMarks()
        {
            var u = WallsLessonFoe(State);
            if (u == null) return null;
            int id = u.Id;
            Func<bool> alive = () => State.UnitById(id) is Unit x && x.Alive;
            var marks = new List<CoachStep>
            {
                new CoachStep { Caption = UiText.Get("coach/walls", ("unit", u.Name), ("count", u.Walls.Count(w => w.Standing))), Area = () => UnitRect(id), Info = true, Valid = alive },
            };
            if (u.IsMultiTile) return marks; // nothing slides into a 2x2; its walls only gate blows
            foreach (PlateSide side in Enum.GetValues(typeof(PlateSide)))
            {
                if (u.Walls.Exists(w => w.Side == side && w.Standing)) continue;
                var open = u.Pos + u.EdgeOf(side);
                if (!BattleState.InBounds(open)) continue;
                marks.Add(new CoachStep { Caption = UiText.Get("coach/walls-open"), Area = () => TileRect(open), Info = true, Valid = alive });
                break;
            }
            return marks;
        }

        private List<CoachStep> ReinforceMarks(List<int> ids)
        {
            var u = ids.Select(State.UnitById).FirstOrDefault(x => x != null && x.Alive);
            if (u == null) return null;
            int id = u.Id;
            var marks = new List<CoachStep>
            {
                new CoachStep { Caption = UiText.Get("coach/arrived", ("unit", u.Name)), Area = () => UnitRect(id), Info = true },
            };
            var entry = State.TurnEntryOf(id);
            if (entry != null)
                marks.Add(new CoachStep { Caption = UiText.Get("coach/arrived-icon"), Element = () => Root?.Q("tl-" + entry.Id), Info = true });
            return marks;
        }

        /// <summary>The nearest point to <paramref name="p"/> on the armed rail (the hero's start, then each route tile).</summary>
        private Vector2 OnRail(Vector2 p)
        {
            var pts = new List<Vector2> { BoardView.CenterOf(coachStart) };
            foreach (var c in coachPath) pts.Add(BoardView.CenterOf(c));
            Vector2 best = pts[0];
            float bestD = float.MaxValue;
            for (int i = 1; i < pts.Count; i++)
            {
                var a = pts[i - 1]; var b = pts[i];
                var ab = b - a;
                float k = ab.sqrMagnitude <= 0f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                var q = a + ab * k;
                float d = (q - p).sqrMagnitude;
                if (d < bestD) { bestD = d; best = q; }
            }
            return best;
        }

        /// <summary>The drag rail: the path grows only along the marked route, one tile at a time, never back.</summary>
        private void ExtendOnRail(Coord over)
        {
            int idx = coachPath.IndexOf(over);
            while (idx >= 0 && dragPath.Count <= idx)
            {
                var step = coachPath[dragPath.Count];
                var candidate = new List<Coord>(dragPath) { step };
                var pv = BattleEngine.PreviewMove(State, dragHeroId, candidate);
                if (pv.StepsTaken.Count < candidate.Count) return;
                dragPath.Add(step);
                dragTile = step;
                preview = pv;
                App.Audio.Sfx("battle.move", 0.5f);
                ApplyPreview(pv, dragHeroId);
            }
        }
    }
}
