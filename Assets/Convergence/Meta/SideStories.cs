using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>
    /// Hero side stories (§28.11, GG-T1756): a hero not yet owned waits at their node on a region map their faction roams.
    /// The node's location card offers the <see cref="DialogueTriggerKind.Meeting"/> dialogue, which offers (StartQuest) the
    /// first quest of a chain ending in <see cref="QuestDef.RewardHero"/> = that hero; handing the last one in brings them.
    /// The in-battle wanderer and its Rapport stay as they are ("they've noticed you", <see cref="Wanderers"/>).
    /// </summary>
    public static class SideStories
    {
        /// <summary>The meeting waiting at <paramref name="nodeId"/> of <paramref name="regionId"/>, or null: the first, in
        /// file order, whose hero is neither owned nor lost, whose conditions hold ("$hero" the hero) and whose story's first
        /// quest is still on offer (not taken, not done).</summary>
        public static DialogueDef Meeting(ContentDb c, SaveData s, string regionId, string nodeId) =>
            regionId == null || nodeId == null ? null
                : Meetings(c, s, regionId).FirstOrDefault(d => string.Equals(d.Trigger.Node, nodeId, StringComparison.OrdinalIgnoreCase));

        /// <summary>Every meeting waiting on <paramref name="regionId"/>'s map, in file order.</summary>
        public static List<DialogueDef> Meetings(ContentDb c, SaveData s, string regionId)
        {
            var list = new List<DialogueDef>();
            if (c == null || s == null || regionId == null) return list;
            foreach (var d in c.DialogueOrder)
            {
                var t = d?.Trigger;
                if (t == null || t.Kind != DialogueTriggerKind.Meeting || !string.Equals(t.Region, regionId, StringComparison.OrdinalIgnoreCase)) continue;
                string hero = t.Id;
                if (hero == null || s.Hero(hero) != null || Permadeath.IsLost(s, hero)) continue;
                if (!DialogueRunner.All(c, s, d.Conditions, id => id == "$hero" ? hero : id) || !DialogueRunner.CanBind(s, d)) continue;
                if (!d.AllEffects().Any(e => e?.Type == DialogueEffectType.StartQuest && Quests.Available(c, s, e.Id))) continue;
                list.Add(d);
            }
            return list;
        }

        /// <summary>A runner for <paramref name="meeting"/> with "$hero" bound to the hero met.</summary>
        public static DialogueRunner Begin(ContentDb c, SaveData s, DialogueDef meeting) =>
            new DialogueRunner(c, s, meeting, null, meeting.Trigger.Id);
    }
}
