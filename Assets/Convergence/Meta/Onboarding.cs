using System.Collections.Generic;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>GG-T1392: the onboarding step a save is on, in order: the opening crawl, the tutorial drills, Camp's first
    /// visit, done. GG-T2077: the prologue's steps (docs/STORY_SLICE.md) follow, numbered after Done so an older save
    /// reads as it did.</summary>
    public enum OnboardingStep
    {
        Crawl = 0, Drill = 1, HubIntro = 2, Done = 3,
        Wake = 4, FirstFight = 5, Road = 6, Hamlet = 7, Shop = 8, Equip = 9, Bridge = 10, Withdraw = 11, Learn = 12,
        Rematch = 13, Stone = 14,
    }

    /// <summary>GG-T1392: where a new campaign's onboarding stands (<see cref="SaveData.Onboarding"/>). Save v25: an older
    /// save is <see cref="OnboardingStep.Done"/>.</summary>
    public sealed class OnboardingSave
    {
        public OnboardingStep Step;
        /// <summary>The drill's index in the new-game drill order (<see cref="Drills.NewGameOrder"/>) while <see cref="Step"/> is <see cref="OnboardingStep.Drill"/>.</summary>
        public int Drill;
    }

    /// <summary>The screen a save resumes at: <see cref="Step"/>, and for a drill its index and stage id.</summary>
    public readonly struct OnboardingResume
    {
        public readonly OnboardingStep Step;
        public readonly int Drill;
        public readonly string StageId;

        public OnboardingResume(OnboardingStep step, int drill = 0, string stageId = null)
        {
            Step = step;
            Drill = drill;
            StageId = stageId;
        }
    }

    /// <summary>
    /// GG-T1392: the onboarding checkpoint. Each step writes itself as it starts (<see cref="Begin"/>); a Continue or Load
    /// asks <see cref="Next"/> which screen to resume. A battle is never saved mid-fight (BIBLE 26.8), so a drill resumes
    /// from its start.
    /// </summary>
    public static class Onboarding
    {
        /// <summary>Records <paramref name="step"/> (with its drill index) as started. Never moves a finished onboarding back.</summary>
        public static void Begin(SaveData s, OnboardingStep step, int drill = 0)
        {
            if (s == null) return;
            s.Onboarding ??= new OnboardingSave();
            if (s.Onboarding.Step == OnboardingStep.Done) return;
            s.Onboarding.Step = step;
            s.Onboarding.Drill = step == OnboardingStep.Drill ? System.Math.Max(0, drill) : 0;
        }

        /// <summary>Marks the onboarding finished.</summary>
        public static void Finish(SaveData s)
        {
            if (s == null) return;
            s.Onboarding ??= new OnboardingSave();
            s.Onboarding.Step = OnboardingStep.Done;
            s.Onboarding.Drill = 0;
        }

        public static bool IsDone(SaveData s) => Next(s).Step == OnboardingStep.Done;

        /// <summary>The screen to resume <paramref name="s"/> at. With content, a drill names its stage, and a drill past
        /// the end of campaign.json Tutorial (or whose stage is gone) resumes at Camp's first visit instead.</summary>
        public static OnboardingResume Next(SaveData s, ContentDb c = null)
        {
            var o = s?.Onboarding;
            if (o == null) return new OnboardingResume(OnboardingStep.Done);
            switch (o.Step)
            {
                case OnboardingStep.Crawl:
                case OnboardingStep.HubIntro:
                    return new OnboardingResume(o.Step);
                case OnboardingStep.Drill:
                    int n = System.Math.Max(0, o.Drill);
                    if (c == null) return new OnboardingResume(OnboardingStep.Drill, n);
                    IReadOnlyList<string> tutorial = Drills.NewGameOrder(c);
                    string id = tutorial != null && n < tutorial.Count ? tutorial[n] : null;
                    return id != null && c.TryStage(id) != null
                        ? new OnboardingResume(OnboardingStep.Drill, n, id)
                        : new OnboardingResume(OnboardingStep.HubIntro);
                case OnboardingStep.Done:
                    return new OnboardingResume(OnboardingStep.Done);
                default: // GG-T2077: a prologue step resumes at itself
                    return new OnboardingResume(o.Step);
            }
        }

        /// <summary>GG-T2077: the Prologue dialogue trigger Id (<see cref="DialogueDef.PrologueSteps"/>) that plays on
        /// <paramref name="step"/>, or null when none does.</summary>
        public static string PrologueTrigger(OnboardingStep step)
        {
            switch (step)
            {
                case OnboardingStep.Wake: return "Wake";
                case OnboardingStep.FirstFight:
                case OnboardingStep.Drill: return "Drill";
                case OnboardingStep.Crawl: return "Crawl";
                case OnboardingStep.Road: return "Travel";
                case OnboardingStep.Hamlet: return "Tithe";
                case OnboardingStep.Bridge: return "Bridge";
                case OnboardingStep.Learn: return "Camp";
                case OnboardingStep.Rematch: return "Rematch";
                case OnboardingStep.Stone: return "Waystone";
                default: return null;
            }
        }
    }
}
