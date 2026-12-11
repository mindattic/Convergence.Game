using System;
using System.Linq;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>GG-T2078: the one thing to do next, as the objective line on the map HUD and the hub shows it, and the map
    /// node it points at (null when it points at none).</summary>
    public sealed class Objective
    {
        public string Text;
        /// <summary>The world.json region and node a tap shows; null when the objective has no place on the map.</summary>
        public string RegionId, NodeId;
        /// <summary>The tracked quest the line follows, once the prologue is over; null during it.</summary>
        public string QuestId;
        /// <summary>GG-T2633: the road stop (<see cref="Progression.EntryKey"/> of a major) the line names on region
        /// <see cref="RegionId"/>'s road; a tap opens that road at it. GG-T2888: a prologue line names its next prologue
        /// stop (a <see cref="RoadDot.Prologue"/> dot id) on greenvalley's road. GG-T2632: a quest line names its
        /// <see cref="Quests.GoTo"/> (a ready quest's giver, else its target entry); null when the quest has no place on the road.</summary>
        public string RoadKey;
        /// <summary>GG-T2890: what a tap on a line with no place to show says instead (where and how to do it); null uses
        /// <see cref="DefaultHint"/>.</summary>
        public string Hint;

        public const string DefaultHint = "Your next step. Look for it on this screen.";
    }

    /// <summary>
    /// GG-T2078: the always-visible objective. During the prologue it follows <see cref="Onboarding.Next"/> (Reach the
    /// hamlet, Buy a Healing Potion, ...); after it, the tracked quest: the first quest in quests.json order that is ready
    /// to hand in, else the first under way. Null when there is nothing to point at.
    /// </summary>
    public static class Objectives
    {
        /// <summary>world.json's prologue region and its nodes (docs/STORY_SLICE.md).</summary>
        public const string PrologueRegion = "greenvalley", Hamlet = "tithe", Bridge = "tithe-bridge", WardStone = "ward-stone";

        public static Objective Current(ContentDb c, SaveData s)
        {
            if (s == null) return null;
            var step = Onboarding.Next(s, c).Step;
            if (step != OnboardingStep.Done) return Prologue(c, s, step);
            // GG-T2633: a quest ready to hand in first, then the next stop on the road, then the quest under way.
            var t = Tracked(c, s);
            if (t?.QuestId != null && c.TryQuest(t.QuestId) is QuestDef q && Quests.IsReady(c, s, q)) return t;
            return NextStop(c, s) ?? t;
        }

        /// <summary>GG-T2633: the next stop on the road: the first open region's first major (battle or settlement) not yet
        /// passed, named as its road bar is ("Reach" for a settlement). Null when every major is passed.</summary>
        public static Objective NextStop(ContentDb c, SaveData s)
        {
            var themes = c?.CampaignRegions(); // GG-T2925: the full game storyline's chapter order
            if (themes == null || s == null) return null;
            foreach (var region in themes)
            {
                if (region == null || region.Entries.Count == 0 || !Progression.IsRegionOpen(c, s, region)) continue;
                var road = RegionRoad.Build(c, s, region.Id);
                foreach (var m in road.Majors)
                {
                    if (m?.Entry == null || Progression.IsPassed(c, s, region, Checkpoints.Anchor(region, m.Entry))) continue;
                    string name = !string.IsNullOrEmpty(m.Entry.Name) ? m.Entry.Name
                        : m.Kind == RoadNodeKind.Battle ? c.TryStage(m.Entry.Id)?.Name ?? m.Entry.Id : m.Entry.Id;
                    return new Objective
                    {
                        Text = m.Kind == RoadNodeKind.Settlement ? "Reach " + name : name,
                        RegionId = region.Id, RoadKey = m.Key,
                    };
                }
            }
            return null;
        }

        /// <summary>The prologue step's line, or null for a step outside the prologue (the old crawl, drills and Camp intro).
        /// GG-T2888: a step played on greenvalley's road names the stop it waits on next
        /// (<see cref="RegionRoad.NextPrologueStop"/>) as <see cref="Objective.RoadKey"/>, so a tap opens the road at it; a
        /// step played off the road (Wake, Crawl, Hamlet, Shop, Equip, Withdraw) keeps its line with no place to show.</summary>
        public static Objective Prologue(ContentDb c, SaveData s, OnboardingStep step)
        {
            bool prologue = c?.Campaign?.Prologue != null && c.Campaign.Prologue.Count > 0;
            switch (step)
            {
                case OnboardingStep.Crawl when !prologue:
                case OnboardingStep.Drill:
                case OnboardingStep.HubIntro:
                case OnboardingStep.Done:
                    return null;
                case OnboardingStep.Shop: return new Objective { Text = "Buy a Healing Potion", Hint = "Open the hamlet's shop and buy one Healing Potion." };
                case OnboardingStep.Equip: return new Objective { Text = "Equip the Healing Potion", Hint = "Open a hero and put the Healing Potion in an item slot." };
                case OnboardingStep.Withdraw: return new Objective { Text = "Cross the Tithe Bridge", Hint = "Leave the hamlet and take the road to the Tithe Bridge." };
                case OnboardingStep.FirstFight:
                case OnboardingStep.Road:
                case OnboardingStep.Bridge:
                case OnboardingStep.Learn:
                case OnboardingStep.Rematch:
                case OnboardingStep.Stone:
                    return OnRoad(c, s, step);
                default: return new Objective { Text = "Reach the hamlet", Hint = "Keep going: the hamlet of Tithe is the next stop." }; // Wake, Crawl, Hamlet
            }
        }

        /// <summary>GG-T2888: a road step's line, pointing at its next unpassed stop on greenvalley's road. A battle with
        /// no authored line (the vault, the ambush) reads as its stage's name, as <see cref="NextStop"/> names a battle.</summary>
        private static Objective OnRoad(ContentDb c, SaveData s, OnboardingStep step)
        {
            string key = RegionRoad.NextPrologueStop(c, s, step);
            string text;
            switch (step)
            {
                case OnboardingStep.Bridge: text = "Cross the Tithe Bridge"; break;
                case OnboardingStep.Learn: text = "Learn Sunder"; break;
                case OnboardingStep.Rematch: text = "Face the Collector at the bridge"; break;
                case OnboardingStep.Stone:
                    text = key != null && key.Equals(LearnBoltKey, StringComparison.OrdinalIgnoreCase) ? "Learn Bolt" : "Wake the Sleeping Stone";
                    break;
                default:
                    const string stage = "Stage:";
                    string name = key != null && key.StartsWith(stage, StringComparison.OrdinalIgnoreCase)
                        ? c?.TryStage(key.Substring(stage.Length))?.Name : null;
                    text = !string.IsNullOrWhiteSpace(name) ? name.Trim() : step == OnboardingStep.FirstFight ? "Wake in the vault" : "Reach the hamlet";
                    break;
            }
            var o = new Objective { Text = text };
            if (key != null) { o.RegionId = RegionRoad.PrologueRegion; o.RoadKey = key; }
            return o;
        }

        private static readonly string LearnBoltKey = "Cutscene:" + RegionRoad.LearnBoltBeat;

        /// <summary>The tracked quest's line: "Hand in" once it is ready, else its name with progress when it counts more
        /// than one. GG-T2632: it points at <see cref="Quests.GoTo"/> on the road (<see cref="Objective.RoadKey"/>); a
        /// Clear-stage quest also names the world.json node holding that stage.</summary>
        public static Objective Tracked(ContentDb c, SaveData s)
        {
            if (c == null || s?.Quests == null) return null;
            var q = c.QuestOrder.FirstOrDefault(x => Quests.State(c, s, x) == QuestState.Ready)
                    ?? c.QuestOrder.FirstOrDefault(x => Quests.State(c, s, x) == QuestState.Active);
            if (q == null) return null;
            string name = string.IsNullOrWhiteSpace(q.Name) ? q.Id : q.Name.Trim();
            int goal = Quests.Goal(q);
            string text = Quests.IsReady(c, s, q) ? $"Hand in {name}" : goal > 1 ? $"{name} ({Quests.Progress(s, q)}/{goal})" : name;
            var o = new Objective { Text = text, QuestId = q.Id };
            if (Quests.GoTo(c, s, q) is var at && at != null) { o.RegionId = at.Value.themeId; o.RoadKey = at.Value.key; }
            if (q.Objective?.Kind == QuestObjectiveKind.ClearStage && q.Objective.Id != null && c.World != null)
                foreach (var r in c.World.Regions)
                {
                    var n = r?.Nodes.Find(x => x != null && string.Equals(x.StageId, q.Objective.Id, StringComparison.OrdinalIgnoreCase));
                    if (n == null) continue;
                    o.RegionId ??= r.Id; o.NodeId = n.Id;
                    break;
                }
            return o;
        }
    }
}
