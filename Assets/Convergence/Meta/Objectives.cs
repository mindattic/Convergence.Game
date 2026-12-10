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
        /// <see cref="RegionId"/>'s road; a tap opens that road at it. Null for a quest or prologue line.</summary>
        public string RoadKey;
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
            if (step != OnboardingStep.Done) return Prologue(c, step);
            // GG-T2633: a quest ready to hand in first, then the next stop on the road, then the quest under way.
            var t = Tracked(c, s);
            if (t?.QuestId != null && c.TryQuest(t.QuestId) is QuestDef q && Quests.IsReady(c, s, q)) return t;
            return NextStop(c, s) ?? t;
        }

        /// <summary>GG-T2633: the next stop on the road: the first open region's first major (battle or settlement) not yet
        /// passed, named as its road bar is ("Reach" for a settlement). Null when every major is passed.</summary>
        public static Objective NextStop(ContentDb c, SaveData s)
        {
            var themes = c?.Campaign?.Themes;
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

        /// <summary>The prologue step's line, or null for a step outside the prologue (the old crawl, drills and Camp intro).</summary>
        public static Objective Prologue(ContentDb c, OnboardingStep step)
        {
            bool prologue = c?.Campaign?.Prologue != null && c.Campaign.Prologue.Count > 0;
            switch (step)
            {
                case OnboardingStep.Crawl when !prologue:
                case OnboardingStep.Drill:
                case OnboardingStep.HubIntro:
                case OnboardingStep.Done:
                    return null;
                case OnboardingStep.Shop: return At(c, "Buy a Healing Potion", Hamlet);
                case OnboardingStep.Equip: return At(c, "Equip the Healing Potion", Hamlet);
                case OnboardingStep.Bridge:
                case OnboardingStep.Withdraw: return At(c, "Cross the Tithe Bridge", Bridge);
                case OnboardingStep.Learn: return At(c, "Learn Sunder", Hamlet);
                case OnboardingStep.Rematch: return At(c, "Face the Collector at the bridge", Bridge);
                case OnboardingStep.Stone: return At(c, "Wake the Sleeping Stone", WardStone);
                default: return At(c, "Reach the hamlet", Hamlet); // Wake, FirstFight, Crawl, Road, Hamlet
            }
        }

        /// <summary>The tracked quest's line: "Hand in" once it is ready, else its name with progress when it counts more
        /// than one. A Clear-stage quest points at the node holding that stage.</summary>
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
            if (q.Objective?.Kind == QuestObjectiveKind.ClearStage && q.Objective.Id != null && c.World != null)
                foreach (var r in c.World.Regions)
                {
                    var n = r?.Nodes.Find(x => x != null && string.Equals(x.StageId, q.Objective.Id, StringComparison.OrdinalIgnoreCase));
                    if (n == null) continue;
                    o.RegionId = r.Id; o.NodeId = n.Id;
                    break;
                }
            return o;
        }

        private static Objective At(ContentDb c, string text, string node)
        {
            var o = new Objective { Text = text };
            if (c?.Node(PrologueRegion, node) != null) { o.RegionId = PrologueRegion; o.NodeId = node; }
            return o;
        }
    }
}
