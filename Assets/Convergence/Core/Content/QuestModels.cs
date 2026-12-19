using System;
using System.Collections.Generic;
using Convergence.Core.World;

namespace Convergence.Core.Content
{
    /// <summary>What an optional side quest asks for (§22.11, GG-T237) — only things the save already tracks. GG-T434 added
    /// <see cref="DefeatFamily"/>, <see cref="Recruit"/>, <see cref="ReachLevel"/> and <see cref="LearnSkill"/>; GG-T1755 the side-story
    /// kind <see cref="PayGold"/>. GG-T2752 dropped the map-node kinds (Defend, SlayBoss, Treasure, Escort): quests are worked at
    /// campaign Stage entries (<see cref="QuestObjective.Stage"/>) and handed in at camp.</summary>
    public enum QuestObjectiveKind { ClearStage, Defeat, Bring, Flag, DefeatFamily, Recruit, ReachLevel, LearnSkill, PayGold }

    public sealed class QuestObjective
    {
        public QuestObjectiveKind Kind;
        /// <summary>ClearStage: the stage id. Defeat: the enemy class id. Bring: the item id. Flag: the save flag.
        /// DefeatFamily: the enemy family (the drop table its classes share, e.g. "slime"). Recruit: the hero class.
        /// ReachLevel: unused (see <see cref="Hero"/>). LearnSkill: the ability id. PayGold: unused.</summary>
        public string Id;
        /// <summary>Defeat/DefeatFamily: foes to fell (after accepting). Bring: items handed over (consumed on turn-in).
        /// ReachLevel: the level to reach. PayGold: the gold paid on turn-in. Default 1.</summary>
        public int Count = 1;
        /// <summary>ReachLevel/LearnSkill only (GG-T434): the hero class that must do it; null = any hero in the roster.</summary>
        public string Hero;
        /// <summary>Defeat/DefeatFamily only (GG-T2752): a campaign Stage entry id (campaign.json theme Entries); kills count
        /// only in that stage's battles. Null = anywhere. GG-T2753: <see cref="Count"/> may not exceed what one clear of the
        /// stage fields (<see cref="QuestCatalog.FieldedCount"/>), so no quest forces replays.</summary>
        public string Stage;
        /// <summary>ClearStage only: win with at most this many heroes of your own in the fight (0 = any).</summary>
        public int MaxHeroes;
        /// <summary>ClearStage only: every hero of your own must be standing at the victory.</summary>
        public bool NoneFallen;
    }

    /// <summary>One optional side quest (quests.json, §22.11, GG-T237): offered by a Camp conversation (a dialogue
    /// <c>StartQuest</c> effect), tracked in the journal, turned in from Camp for its rewards. Never gates the campaign.</summary>
    public sealed class QuestDef
    {
        public string Id;
        public string Name;
        /// <summary>Who hands it out, as the journal shows it ("Innkeeper").</summary>
        public string Giver;
        /// <summary>The campaign theme it belongs to (journal grouping and backdrop).</summary>
        public string Theme;
        /// <summary>Offered only once this stage is cleared; null = from the start.</summary>
        public string Unlock;
        /// <summary>The journal's one-paragraph ask, in the giver's voice.</summary>
        public string Summary;
        /// <summary>What the giver says when it's handed in (the turn-in toast).</summary>
        public string TurnIn;
        public QuestObjective Objective = new QuestObjective();
        public int RewardGold;
        public string RewardItem;
        public int RewardItemCount = 1;
        /// <summary>XP points each hero in the active party gains on turn-in (GG-T3638: was skill points; GG-T3640: a point is
        /// a tenth of that hero's level, Formulas.XpForPoints at payout).</summary>
        public int RewardXpPoints;
        /// <summary>Summon Tickets paid on turn-in (GG-T1607), into the save's earned Tickets.</summary>
        public int RewardTickets;
        /// <summary>A save flag set on turn-in — opens a follow-up Talk dialogue gated on it.</summary>
        public string RewardFlag;
        /// <summary>A hero class who joins the roster on turn-in (GG-T434; like a dialogue RecruitHero, nothing if owned).</summary>
        public string RewardHero;
        /// <summary>Quest chains (GG-T434): offered only once this quest is done. The journal shows the chain's steps.</summary>
        public string Requires;
    }

    /// <summary>quests.json validation (§22.11): run from <see cref="ContentLoader.Validate"/>.</summary>
    public static class QuestCatalog
    {
        public static void Validate(ContentDb db, List<string> p)
        {
            var given = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in db.DialogueOrder)
                foreach (var e in d.AllEffects())
                    if (e?.Type == DialogueEffectType.StartQuest && e.Id != null) given.Add(e.Id);
            foreach (var q in db.QuestOrder)
            {
                string w = $"quest {q.Id}";
                if (string.IsNullOrWhiteSpace(q.Name)) p.Add($"{w}: needs a Name");
                if (string.IsNullOrWhiteSpace(q.Summary)) p.Add($"{w}: needs a Summary");
                if (q.Theme != null && !db.Campaign.Themes.Exists(t => string.Equals(t.Id, q.Theme, StringComparison.OrdinalIgnoreCase))) p.Add($"{w}: unknown theme '{q.Theme}'");
                if (q.Unlock != null && !db.Stages.ContainsKey(q.Unlock)) p.Add($"{w}: unknown unlock stage '{q.Unlock}'");
                if (q.Requires != null)
                {
                    if (db.TryQuest(q.Requires) == null) p.Add($"{w}: requires unknown quest '{q.Requires}'");
                    else if (InCycle(db, q)) p.Add($"{w}: its Requires chain loops back on itself");
                }
                if (q.RewardHero != null && db.TryClass(q.RewardHero)?.Team != Team.Hero) p.Add($"{w}: RewardHero needs a hero class, has '{q.RewardHero}'");
                var o = q.Objective;
                if (o == null) { p.Add($"{w}: needs an Objective"); continue; }
                if (o.Count <= 0) p.Add($"{w}: objective Count must be positive");
                switch (o.Kind)
                {
                    case QuestObjectiveKind.ClearStage:
                        if (new ValidationRefs(db, p).RequiredStage(o.Id, w) && !IsStageEntry(db, o.Id)) p.Add($"{w}: stage '{o.Id}' is not a Stage entry of any campaign region");
                        if (o.MaxHeroes < 0) p.Add($"{w}: MaxHeroes can't be negative");
                        break;
                    case QuestObjectiveKind.Defeat:
                        if (db.TryClass(o.Id)?.Team != Team.Enemy) p.Add($"{w}: Defeat needs an enemy class, has '{o.Id}'");
                        break;
                    case QuestObjectiveKind.Bring:
                        new ValidationRefs(db, p).RequiredItem(o.Id, w);
                        break;
                    case QuestObjectiveKind.Flag:
                        if (string.IsNullOrEmpty(o.Id)) p.Add($"{w}: Flag needs a flag Id");
                        break;
                    case QuestObjectiveKind.DefeatFamily:
                        if (FamilyClasses(db, o.Id).Count == 0) p.Add($"{w}: unknown enemy family '{o.Id}'");
                        break;
                    case QuestObjectiveKind.Recruit:
                        if (db.TryClass(o.Id)?.Team != Team.Hero) p.Add($"{w}: Recruit needs a hero class, has '{o.Id}'");
                        break;
                    case QuestObjectiveKind.ReachLevel:
                        if (o.Count < 2 || o.Count > 99) p.Add($"{w}: ReachLevel needs a level from 2 to 99, has {o.Count}");
                        if (o.Id != null) p.Add($"{w}: ReachLevel names its hero in Hero, not Id");
                        break;
                    case QuestObjectiveKind.LearnSkill:
                        if (db.TryAbility(o.Id) == null) p.Add($"{w}: unknown skill '{o.Id}'");
                        break;
                    case QuestObjectiveKind.PayGold:
                        if (o.Id != null) p.Add($"{w}: PayGold names its amount in Count, not Id");
                        break;
                }
                if (o.Stage != null)
                {
                    if (o.Kind != QuestObjectiveKind.Defeat && o.Kind != QuestObjectiveKind.DefeatFamily) p.Add($"{w}: Stage only fits a Defeat or DefeatFamily objective");
                    else if (!IsStageEntry(db, o.Stage)) p.Add($"{w}: stage '{o.Stage}' is not a Stage entry of any campaign region");
                    else if (o.Kind == QuestObjectiveKind.DefeatFamily ? !Fields(db, db.TryStage(o.Stage), o.Id) : !FieldsClass(db.TryStage(o.Stage), o.Id))
                        p.Add($"{w}: stage '{o.Stage}' never fields '{o.Id}'");
                    else if (o.Count > FieldedCount(db, db.TryStage(o.Stage), o)) // GG-T2753: one clear must do, no replays
                        p.Add($"{w}: Count {o.Count} is more than the {FieldedCount(db, db.TryStage(o.Stage), o)} '{o.Id}' one clear of '{o.Stage}' fields");
                }
                if (o.Hero != null && o.Kind != QuestObjectiveKind.ReachLevel && o.Kind != QuestObjectiveKind.LearnSkill) p.Add($"{w}: Hero only fits a ReachLevel or LearnSkill objective");
                if (o.Hero != null && db.TryClass(o.Hero)?.Team != Team.Hero) p.Add($"{w}: unknown hero '{o.Hero}'");
                if (o.Kind != QuestObjectiveKind.ClearStage && (o.MaxHeroes != 0 || o.NoneFallen)) p.Add($"{w}: MaxHeroes/NoneFallen only fit a ClearStage objective");
                if (q.RewardItem != null && db.TryItem(q.RewardItem) == null) p.Add($"{w}: unknown reward item '{q.RewardItem}'");
                if (q.RewardGold < 0 || q.RewardXpPoints < 0 || q.RewardTickets < 0 || q.RewardItemCount <= 0) p.Add($"{w}: rewards can't be negative");
                if (q.RewardGold == 0 && q.RewardItem == null && q.RewardXpPoints == 0 && q.RewardTickets == 0 && q.RewardFlag == null && q.RewardHero == null) p.Add($"{w}: needs a reward");
                if (q.RewardFlag != null && (q.RewardFlag.StartsWith(ContentLoader.NpcFlagPrefix) || q.RewardFlag.StartsWith("sp:"))) p.Add($"{w}: reward flag '{q.RewardFlag}' is reserved");
                if (!given.Contains(q.Id)) p.Add($"{w}: no dialogue offers it (needs a StartQuest effect)");
            }
        }

        /// <summary>The enemy classes of a family (their shared drop table, as <c>EncounterCatalog.Family</c> reads it).</summary>
        public static List<ClassDef> FamilyClasses(ContentDb db, string family)
        {
            var list = new List<ClassDef>();
            if (string.IsNullOrEmpty(family)) return list;
            foreach (var c in db.Classes.Values)
                if (c.Team == Team.Enemy && string.Equals(c.DropTable, family, StringComparison.OrdinalIgnoreCase)) list.Add(c);
            list.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            return list;
        }

        /// <summary>Does a battle's stage field a foe of <paramref name="family"/> in any wave?</summary>
        public static bool Fields(ContentDb db, StageDef stage, string family)
        {
            if (stage?.Waves == null) return false;
            foreach (var wave in stage.Waves)
                if (wave?.Enemies != null)
                    foreach (var e in wave.Enemies)
                        if (e != null && string.Equals(db.TryClass(e.Class)?.DropTable, family, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>GG-T2752: is <paramref name="stageId"/> a Stage entry of some campaign.json theme's Entries?</summary>
        public static bool IsStageEntry(ContentDb db, string stageId)
        {
            if (string.IsNullOrEmpty(stageId) || db?.Campaign?.Themes == null) return false;
            foreach (var t in db.Campaign.Themes)
                if (t?.Entries != null && t.Entries.Exists(e => e != null && e.Kind == EntryKind.Stage && string.Equals(e.Id, stageId, StringComparison.OrdinalIgnoreCase))) return true;
            return false;
        }

        /// <summary>Does a stage field the enemy class <paramref name="classId"/> in any wave?</summary>
        public static bool FieldsClass(StageDef stage, string classId)
        {
            if (stage?.Waves == null) return false;
            foreach (var wave in stage.Waves)
                if (wave?.Enemies != null)
                    foreach (var e in wave.Enemies)
                        if (e != null && string.Equals(e.Class, classId, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>GG-T2753: how many foes one clear of <paramref name="stage"/> fields that a Defeat (the class <see cref="QuestObjective.Id"/>)
        /// or DefeatFamily (a class of the family <see cref="QuestObjective.Id"/>) objective counts, over every wave. 0 for other kinds.</summary>
        public static int FieldedCount(ContentDb db, StageDef stage, QuestObjective o)
        {
            if (stage?.Waves == null || o == null || string.IsNullOrEmpty(o.Id)) return 0;
            if (o.Kind != QuestObjectiveKind.Defeat && o.Kind != QuestObjectiveKind.DefeatFamily) return 0;
            int n = 0;
            foreach (var wave in stage.Waves)
                if (wave?.Enemies != null)
                    foreach (var e in wave.Enemies)
                    {
                        if (e == null) continue;
                        bool hit = o.Kind == QuestObjectiveKind.Defeat
                            ? string.Equals(e.Class, o.Id, StringComparison.OrdinalIgnoreCase)
                            : string.Equals(db.TryClass(e.Class)?.DropTable, o.Id, StringComparison.OrdinalIgnoreCase);
                        if (hit) n++;
                    }
            return n;
        }

        /// <summary>Does walking <paramref name="q"/>'s <see cref="QuestDef.Requires"/> links come back to a quest already seen?</summary>
        public static bool InCycle(ContentDb db, QuestDef q)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var at = q; at != null; at = db.TryQuest(at.Requires))
                if (!seen.Add(at.Id)) return true;
            return false;
        }

        /// <summary>The chain <paramref name="q"/> belongs to (GG-T434), first step to last: back along Requires to the
        /// first quest, then forward through the quest that requires each step (the first in file order, if several do).
        /// A quest outside any chain, or on a side branch, gives a list of just itself.</summary>
        public static List<QuestDef> Chain(ContentDb db, QuestDef q)
        {
            var chain = new List<QuestDef>();
            if (q == null) return chain;
            if (InCycle(db, q)) { chain.Add(q); return chain; }
            var root = q;
            while (db.TryQuest(root.Requires) is QuestDef prev) root = prev;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var at = root; at != null && seen.Add(at.Id);)
            {
                chain.Add(at);
                var cur = at;
                at = db.QuestOrder.Find(x => string.Equals(x.Requires, cur.Id, StringComparison.OrdinalIgnoreCase));
            }
            if (!chain.Contains(q)) { chain.Clear(); chain.Add(q); }
            return chain;
        }
    }
}
