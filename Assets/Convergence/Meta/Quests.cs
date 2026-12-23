using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.World;

namespace Convergence.Meta
{
    /// <summary>Where a quest stands for this save (§22.11, GG-T237).</summary>
    public enum QuestState { Locked, Available, Active, Ready, Done }

    /// <summary>
    /// Optional side quests (§22.11, GG-T237): offered by Camp conversations (dialogue <c>StartQuest</c>), tracked in the
    /// journal, progressed by battles (<see cref="RecordBattle"/>, next to the bounty in <c>BattleFactory.Commit</c>) and
    /// handed in at camp (GG-T2752). Separate from the bounty board: any number may run at once and none ever gates the campaign.
    /// </summary>
    public static class Quests
    {
        /// <summary>Offered once its <see cref="QuestDef.Unlock"/> stage is cleared and, in a chain (GG-T434), the quest it
        /// <see cref="QuestDef.Requires"/> is done.</summary>
        public static bool Unlocked(SaveData s, QuestDef q) =>
            (q.Unlock == null || s.ClearedStages.Contains(q.Unlock)) && (q.Requires == null || s.Quests.Done.Contains(q.Requires));

        public static QuestState State(ContentDb c, SaveData s, QuestDef q)
        {
            if (s.Quests.Done.Contains(q.Id)) return QuestState.Done;
            if (s.Quests.Active.ContainsKey(q.Id)) return IsReady(c, s, q) ? QuestState.Ready : QuestState.Active;
            return Unlocked(s, q) ? QuestState.Available : QuestState.Locked;
        }

        public static bool Available(ContentDb c, SaveData s, string id) { var q = c.TryQuest(id); return q != null && State(c, s, q) == QuestState.Available; }
        public static bool Active(SaveData s, string id) => id != null && s.Quests.Active.ContainsKey(id);
        public static bool Done(SaveData s, string id) => id != null && s.Quests.Done.Contains(id);

        /// <summary>How far along it is, out of <see cref="Goal"/>. Bring, Flag, Recruit, ReachLevel, LearnSkill and PayGold
        /// read the save live (a hero already recruited, levelled or taught, or gold already in the purse, counts the moment
        /// the quest is taken).</summary>
        public static int Progress(SaveData s, QuestDef q)
        {
            if (s.Quests.Done.Contains(q.Id)) return Goal(q);
            var o = q.Objective;
            switch (o.Kind)
            {
                case QuestObjectiveKind.Bring: return Math.Min(Goal(q), s.Count(o.Id));
                case QuestObjectiveKind.Flag: return s.Flags.Contains(o.Id) ? 1 : 0;
                case QuestObjectiveKind.Recruit: return s.Hero(o.Id) is HeroSave r && !r.Domesticated ? 1 : 0;
                case QuestObjectiveKind.ReachLevel:
                    return Math.Min(Goal(q), Heroes(s, o.Hero).Select(Progression.Level).DefaultIfEmpty(0).Max());
                case QuestObjectiveKind.LearnSkill:
                    return Heroes(s, o.Hero).Any(h => h.Known.Contains(o.Id, StringComparer.OrdinalIgnoreCase)) ? 1 : 0;
                case QuestObjectiveKind.PayGold: return Math.Min(Goal(q), Math.Max(0, s.Gold));
                default: return s.Quests.Active.TryGetValue(q.Id, out var n) ? Math.Min(Goal(q), n) : 0;
            }
        }

        /// <summary>The heroes an objective's <see cref="QuestObjective.Hero"/> means: that one, or every owned hero
        /// (never a domesticated monster).</summary>
        private static IEnumerable<HeroSave> Heroes(SaveData s, string hero) =>
            s.Roster.Where(h => h != null && !h.Domesticated && (hero == null || IdMatch.Same(h.ClassId, hero)));

        public static int Goal(QuestDef q)
        {
            switch (q.Objective.Kind)
            {
                case QuestObjectiveKind.Defeat:
                case QuestObjectiveKind.DefeatFamily:
                case QuestObjectiveKind.Bring:
                case QuestObjectiveKind.ReachLevel:
                case QuestObjectiveKind.PayGold:
                    return Math.Max(1, q.Objective.Count);
                default: return 1;
            }
        }

        public static bool IsReady(ContentDb c, SaveData s, QuestDef q) => s.Quests.Active.ContainsKey(q.Id) && Progress(s, q) >= Goal(q);

        /// <summary>Quests ready to hand in — Camp's "!" marker.</summary>
        public static int ReadyCount(ContentDb c, SaveData s) => c.QuestOrder.Count(q => State(c, s, q) == QuestState.Ready);

        /// <summary>Quests whose offer the player has heard (the giver's conversation is seen) but didn't take up, so the
        /// journal can still accept them — a "Not now" in the conversation never loses a quest.</summary>
        public static List<QuestDef> Heard(ContentDb c, SaveData s) =>
            c.QuestOrder.Where(q => State(c, s, q) == QuestState.Available && c.DialogueOrder.Any(d => s.SeenDialogues.Contains(d.Id)
                && d.AllEffects().Any(e => e?.Type == DialogueEffectType.StartQuest && IdMatch.Same(e.Id, q.Id)))).ToList();

        public static Result Start(ContentDb c, SaveData s, string id)
        {
            var q = c.TryQuest(id);
            if (q == null) return Result.Fail(c.Ui("result/no-such-quest"));
            var st = State(c, s, q);
            if (st == QuestState.Done) return Result.Fail(c.Ui("result/already-done"));
            if (st == QuestState.Active || st == QuestState.Ready) return Result.Fail(c.Ui("result/already-under-way"));
            s.Quests.Active[q.Id] = 0;
            return Result.Success(c.Ui("result/quest-started", ("name", q.Name)));
        }

        public static Result Abandon(ContentDb c, SaveData s, string id)
        {
            if (id == null || !s.Quests.Active.Remove(id)) return Result.Fail(c.Ui("result/not-under-way"));
            return Result.Success(c.Ui("result/quest-set-aside", ("name", c.TryQuest(id)?.Name ?? id)));
        }

        /// <summary>Progress from one finished stage battle (victories only, like the bounty board). Returns a note per
        /// quest it moved ("Quest — Wolves at the Wells: 4/6") for the results screen. GG-T2752: a Defeat/DefeatFamily objective
        /// pinned to a <see cref="QuestObjective.Stage"/> counts only that stage's kills.</summary>
        public static List<string> RecordBattle(ContentDb c, SaveData s, BattleState battle)
        {
            var notes = new List<string>();
            if (battle == null || battle.Phase != BattlePhase.Victory) return notes;
            var own = battle.Units.Where(u => u.IsHero && !u.IsGuest && !u.IsVisitor).ToList();
            foreach (var q in c.QuestOrder)
            {
                if (!s.Quests.Active.TryGetValue(q.Id, out var have) || IsReady(c, s, q)) continue;
                var o = q.Objective;
                int next = have;
                if (o.Stage != null && !IdMatch.Same(o.Stage, battle.Stage?.Id)) continue;
                if (o.Kind == QuestObjectiveKind.Defeat && battle.Results.Kills.TryGetValue(o.Id, out var n)) next = Math.Min(Goal(q), have + n);
                else if (o.Kind == QuestObjectiveKind.DefeatFamily)
                {
                    int fell = battle.Results.Kills.Where(k => IdMatch.Same(c.TryClass(k.Key)?.DropTable, o.Id)).Sum(k => k.Value);
                    if (fell > 0) next = Math.Min(Goal(q), have + fell);
                }
                else if (o.Kind == QuestObjectiveKind.ClearStage && IdMatch.Same(battle.Stage.Id, o.Id)
                         && (o.MaxHeroes <= 0 || own.Count <= o.MaxHeroes) && (!o.NoneFallen || own.All(u => u.Alive)))
                    next = 1;
                if (next == have) continue;
                s.Quests.Active[q.Id] = next;
                notes.Add(next >= Goal(q) ? $"{q.Name}: ready to hand in!" : $"{q.Name}: {next}/{Goal(q)}");
            }
            return notes;
        }


        /// <summary>GG-T2752: where a quest's objective is worked, as (theme id, stage id) campaign Stage entries in campaign
        /// order: its pinned <see cref="QuestObjective.Stage"/>, its ClearStage stage, or every Stage entry fielding its foe
        /// (Defeat) or a foe of its family (DefeatFamily). Empty for an objective with no place (Bring, Recruit, ...).</summary>
        public static List<(string themeId, string stageId)> TargetEntries(ContentDb c, QuestDef q)
        {
            var list = new List<(string, string)>();
            var o = q?.Objective;
            if (o == null || c?.Campaign?.Themes == null) return list;
            foreach (var t in c.Campaign.Themes)
            {
                if (t?.Entries == null) continue;
                foreach (var e in t.Entries)
                {
                    if (e == null || e.Kind != EntryKind.Stage || string.IsNullOrEmpty(e.Id)) continue;
                    bool hit;
                    if (o.Stage != null) hit = (o.Kind == QuestObjectiveKind.Defeat || o.Kind == QuestObjectiveKind.DefeatFamily) && IdMatch.Same(e.Id, o.Stage);
                    else switch (o.Kind)
                    {
                        case QuestObjectiveKind.ClearStage: hit = IdMatch.Same(e.Id, o.Id); break;
                        case QuestObjectiveKind.DefeatFamily: hit = QuestCatalog.Fields(c, c.TryStage(e.Id), o.Id); break;
                        case QuestObjectiveKind.Defeat: hit = QuestCatalog.FieldsClass(c.TryStage(e.Id), o.Id); break;
                        default: hit = false; break;
                    }
                    if (hit) list.Add((t.Id, e.Id));
                }
            }
            return list;
        }

        /// <summary>GG-T2632: where quest <paramref name="q"/>'s giver stands on the road: the first Settlement entry (campaign
        /// order) whose <see cref="SettlementDef.QuestGivers"/> offer it, as (theme id, <see cref="Progression.EntryKey"/>).
        /// Null when no settlement offers it (a companion's or the caravan's quest).</summary>
        public static (string themeId, string key)? GiverAt(ContentDb c, QuestDef q)
        {
            if (q == null || c?.Campaign?.Themes == null) return null;
            foreach (var t in c.Campaign.Themes)
            {
                if (t?.Entries == null) continue;
                foreach (var e in t.Entries)
                    if (e != null && e.Kind == EntryKind.Settlement && e.Id != null && c.Settlements.TryGetValue(e.Id, out var town)
                        && town?.QuestGivers != null && town.QuestGivers.Any(x => IdMatch.Same(x, q.Id)))
                        return (t.Id, Progression.EntryKey(e));
            }
            return null;
        }

        /// <summary>GG-T2632: where a quest's Go to opens the road: a ready (or not yet taken) quest at its giver's settlement
        /// (<see cref="GiverAt"/>); one under way at its first target entry (<see cref="TargetEntries"/>) in a region already
        /// open, else its first target. Null for a done quest or one with no place on the road.</summary>
        public static (string themeId, string key)? GoTo(ContentDb c, SaveData s, QuestDef q)
        {
            if (q == null || c == null || s == null) return null;
            switch (State(c, s, q))
            {
                case QuestState.Ready:
                case QuestState.Available: return GiverAt(c, q);
                case QuestState.Active:
                    var targets = TargetEntries(c, q);
                    if (targets.Count == 0) return null;
                    var open = targets.FirstOrDefault(x => Progression.Region(c, x.themeId) is ThemeDef r && Progression.IsRegionOpen(c, s, r));
                    var at = open.themeId != null ? open : targets[0];
                    return (at.themeId, EntryKind.Stage + ":" + at.stageId);
                default: return null;
            }
        }

        /// <summary>GG-T2632: the road badges of region <paramref name="regionId"/>: each major key (<see cref="Progression.EntryKey"/>)
        /// to the quests marked there, in quests.json order: a quest under way at each of its target entries, a ready quest
        /// at its giver's settlement (HandIn true).</summary>
        public static Dictionary<string, List<(QuestDef quest, bool handIn)>> RoadMarks(ContentDb c, SaveData s, string regionId)
        {
            var marks = new Dictionary<string, List<(QuestDef, bool)>>(StringComparer.OrdinalIgnoreCase);
            if (c == null || s == null || regionId == null) return marks;
            void Mark(string key, QuestDef q, bool handIn)
            {
                if (!marks.TryGetValue(key, out var list)) marks[key] = list = new List<(QuestDef, bool)>();
                if (!list.Any(x => x.Item1 == q)) list.Add((q, handIn));
            }
            foreach (var q in c.QuestOrder)
            {
                var st = State(c, s, q);
                if (st == QuestState.Ready)
                {
                    if (GiverAt(c, q) is var g && g != null && IdMatch.Same(g.Value.themeId, regionId)) Mark(g.Value.key, q, true);
                }
                else if (st == QuestState.Active)
                    foreach (var (themeId, stageId) in TargetEntries(c, q))
                        if (IdMatch.Same(themeId, regionId)) Mark(EntryKind.Stage + ":" + stageId, q, false);
            }
            return marks;
        }

        /// <summary>Hands a finished quest in, only at camp (GG-T2752, not on the road): Bring items are given over, then gold, item, XP (each active-party
        /// hero) and the follow-up flag are paid.</summary>
        public static Result TurnIn(ContentDb c, SaveData s, string id)
        {
            var q = c.TryQuest(id);
            if (q == null || !s.Quests.Active.ContainsKey(q.Id)) return Result.Fail(c.Ui("result/not-under-way"));
            if (!IsReady(c, s, q)) return Result.Fail(c.Ui("result/not-finished-yet"));
            if (TravelRules.OnTheRoad(s)) return Result.Fail(c.Ui("result/hand-it-in-at-camp")); // GG-T2752
            if (q.Objective.Kind == QuestObjectiveKind.Bring) s.AddItem(q.Objective.Id, -Goal(q));
            if (q.Objective.Kind == QuestObjectiveKind.PayGold) { s.Gold -= Goal(q); BalanceLog.GoldSpent(c, s, Goal(q), "quest", q.Id); }
            var paid = new List<string>();
            if (q.RewardGold > 0) { s.Gold += q.RewardGold; s.LifetimeCoins += q.RewardGold; BalanceLog.GoldEarned(c, s, q.RewardGold, "quest", q.Id); paid.Add(c.Ui("result/paid-gold", ("gold", q.RewardGold))); }
            if (q.RewardItem != null)
            {
                int n = Math.Max(1, q.RewardItemCount);
                s.AddItem(q.RewardItem, n);
                string item = c.ItemName(q.RewardItem);
                paid.Add(n > 1 ? c.Ui("result/paid-items", ("name", item), ("n", n)) : item);
            }
            if (q.RewardXpPoints > 0)
            {
                foreach (var hid in s.Party)
                {
                    var h = s.Hero(hid);
                    if (h == null) continue;
                    int xp = Convergence.Core.Rules.Formulas.XpForPoints(Progression.Level(h), q.RewardXpPoints);
                    BalanceLog.GrantXp(c, s, h, xp, xp, "quest", q.Id);
                }
                paid.Add(c.Ui("result/paid-sp-each", ("n", q.RewardXpPoints)));
            }
            if (q.RewardTickets > 0) { SummonTickets.Earn(s, q.RewardTickets); paid.Add(TicketText.Of(q.RewardTickets)); } // GG-T1607
            if (q.RewardFlag != null) s.Flags.Add(q.RewardFlag);
            if (q.RewardHero != null && s.Hero(q.RewardHero) == null && c.TryClass(q.RewardHero) != null)
            {
                Summon.Join(c, s, q.RewardHero);
                paid.Add(c.Ui("result/paid-joins-you", ("name", c.Class(q.RewardHero).Name)));
            }
            s.Quests.Active.Remove(q.Id);
            s.Quests.Done.Add(q.Id);
            return Result.Success(paid.Count > 0 ? c.Ui("result/quest-complete-paid", ("name", q.Name), ("paid", string.Join(" + ", paid))) : c.Ui("result/quest-complete", ("name", q.Name)));
        }

        /// <summary>The objective in one line ("Defeat 6× Wolf", "Clear &lt;stage&gt; with 3 heroes or fewer"). With <paramref name="s"/>, a hero of
        /// the save goes by its own name (GG-T3756).</summary>
        public static string Describe(ContentDb c, QuestDef q, SaveData s = null)
        {
            var o = q.Objective;
            switch (o.Kind)
            {
                case QuestObjectiveKind.Defeat: return c.Ui("quest/defeat", ("n", Goal(q)), ("foe", c.ClassName(o.Id)));
                case QuestObjectiveKind.Bring: return c.Ui("quest/bring", ("n", Goal(q)), ("item", c.ItemName(o.Id)));
                case QuestObjectiveKind.Flag: return c.Ui("quest/flag");
                case QuestObjectiveKind.DefeatFamily:
                {
                    var fam = QuestCatalog.FamilyClasses(c, o.Id);
                    string name = fam.Count > 0 ? fam[0].Name : o.Id;
                    return c.Ui("quest/defeat-kin", ("n", Goal(q)), ("foe", name));
                }
                case QuestObjectiveKind.Recruit: return c.Ui("quest/recruit", ("hero", c.ClassName(o.Id)));
                case QuestObjectiveKind.ReachLevel: return c.Ui("quest/reach-level", ("hero", HeroName(c, s, o.Hero)), ("level", Goal(q)));
                case QuestObjectiveKind.LearnSkill: return c.Ui("quest/learn", ("hero", HeroName(c, s, o.Hero)), ("skill", c.TryAbility(o.Id)?.Name ?? o.Id));
                case QuestObjectiveKind.PayGold: return c.Ui("quest/pay", ("n", Goal(q)));
                default:
                {
                    var line = c.Ui("quest/clear", ("stage", c.TryStage(o.Id)?.Name ?? o.Id));
                    var terms = new List<string>();
                    if (o.MaxHeroes > 0) terms.Add(c.Ui(o.MaxHeroes == 1 ? "quest/term/max-heroes-one" : "quest/term/max-heroes", ("n", o.MaxHeroes)));
                    if (o.NoneFallen) terms.Add(c.Ui("quest/term/none-fallen"));
                    return terms.Count == 0 ? line : c.Ui("quest/clear-with", ("line", line), ("terms", terms.Aggregate((a, b) => c.Ui("quest/and", ("a", a), ("b", b)))));
                }
            }
        }

        /// <summary>The reward in one line ("300g + Hi-Potion + 1 SP each").</summary>
        public static string RewardText(ContentDb c, QuestDef q)
        {
            var parts = new List<string>();
            if (q.RewardGold > 0) parts.Add(c.Ui("quest/reward/gold", ("n", q.RewardGold)));
            if (q.RewardItem != null) parts.Add(q.RewardItemCount > 1 ? c.Ui("quest/reward/items", ("item", c.ItemName(q.RewardItem)), ("n", q.RewardItemCount)) : c.ItemName(q.RewardItem));
            if (q.RewardXpPoints > 0) parts.Add(c.Ui("quest/reward/sp", ("n", q.RewardXpPoints)));
            if (q.RewardTickets > 0) parts.Add(TicketText.Of(q.RewardTickets));
            if (q.RewardHero != null) parts.Add(c.Ui("quest/reward/hero", ("hero", c.ClassName(q.RewardHero))));
            if (q.RewardFlag != null) parts.Add(c.Ui("quest/reward/talk"));
            return string.Join(" + ", parts);
        }

        private static string HeroName(ContentDb c, SaveData s, string hero) => hero == null ? c.Ui("quest/any-hero") : HeroNames.Short(c, s, hero);

        /// <summary>The chain a quest belongs to (GG-T434), or null for a lone quest: "Part 2 of 3: Iron for the Forge
        /// (done) › Plate from the Wrecks › Quenched in Frost". A step not offered yet shows as "?".</summary>
        public static string ChainLine(ContentDb c, SaveData s, QuestDef q)
        {
            var chain = QuestCatalog.Chain(c, q);
            if (chain.Count < 2) return null;
            var steps = chain.Select(x =>
            {
                var st = State(c, s, x);
                return st == QuestState.Done ? c.Ui("quest/chain-done", ("quest", x.Name)) : st == QuestState.Locked && x != q ? "?" : x.Name;
            });
            return c.Ui("quest/chain", ("n", chain.IndexOf(q) + 1), ("count", chain.Count), ("steps", string.Join(" › ", steps)));
        }
    }
}
