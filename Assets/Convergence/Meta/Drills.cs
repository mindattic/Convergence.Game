using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Meta
{
    /// <summary>
    /// The tutorial drills (GG-T1374, GG-T1626): campaign.json's Tutorial stages, each a stage with Lessons. A drill plays
    /// on its own fixed seed as a tutorial battle, so its lessons may stage their situations. It is practice: nothing is
    /// earned, spent or worn (no XP, gold, loot, item use or durability wear; wounds stay as they were) and campaign
    /// progress never moves. The Bestiary still counts the foes seen and defeated, and a win marks the drill cleared
    /// (<see cref="SaveData.ClearedDrills"/>). GG-T2138: campaign.json's Prologue battles are drills too, but story battles:
    /// a win pays its gold, loot and XP and, like a withdrawal, wears its gear (<see cref="Commit"/>); a practice replay (<see cref="Report"/>) still pays nothing.
    /// </summary>
    public static class Drills
    {
        public static bool IsDrill(StageDef stage) => stage?.Lessons != null && stage.Lessons.Count > 0;

        /// <summary>GG-T2075: the drills a new game plays, in order: campaign.json's Prologue battles, else its Tutorial drills.</summary>
        public static List<string> NewGameOrder(ContentDb c)
        {
            var prologue = c?.Campaign?.Prologue;
            return prologue != null && prologue.Count > 0 ? prologue : c?.Campaign?.Tutorial ?? new List<string>();
        }

        /// <summary>GG-T2075: the drill list <paramref name="stageId"/> sits in: the Prologue for a prologue battle, else the
        /// Tutorial (Play a drill's list).</summary>
        public static List<string> OrderOf(ContentDb c, string stageId)
        {
            var prologue = c?.Campaign?.Prologue;
            return prologue != null && prologue.Exists(id => IdMatch.Same(id, stageId))
                ? prologue : c?.Campaign?.Tutorial ?? new List<string>();
        }

        public static bool IsCleared(SaveData s, string stageId) => s?.ClearedDrills != null && stageId != null && s.ClearedDrills.Contains(stageId);

        /// <summary>GG-T1398: the save flag Skip tutorial in a drill leaves: the drills were skipped, not cleared.</summary>
        public const string SkippedFlag = "drills:skipped";

        public static bool Skipped(SaveData s) => s?.Flags != null && s.Flags.Contains(SkippedFlag);

        /// <summary>GG-T1398: the drills are skipped as a set; the onboarding is done.</summary>
        public static void Skip(SaveData s)
        {
            if (s == null) return;
            s.Flags.Add(SkippedFlag);
            Onboarding.Finish(s);
        }

        /// <summary>GG-T1959: the lesson that teaches the turn clock; its drill is The Clock.</summary>
        public const string ClockLesson = "hold";

        /// <summary>GG-T1959: a drill that comes before The Clock in its list's order (Tutorial, or GG-T2075 Prologue) plays
        /// untimed, so the clock waits even while a hero is held until the drill that teaches it.</summary>
        public static bool BeforeClock(ContentDb c, StageDef stage)
        {
            if (!IsDrill(stage) || c == null) return false;
            var order = OrderOf(c, stage.Id);
            int at = order.FindIndex(id => IdMatch.Same(id, stage.Id));
            int clock = order.FindIndex(id => c.TryStage(id)?.Lessons?.Any(l => l.Id == ClockLesson) == true);
            return at >= 0 && clock >= 0 && at < clock;
        }

        /// <summary>Marks every drill cleared: a save that finished the tutorial, and Test Mode.</summary>
        public static void MarkAllCleared(ContentDb c, SaveData s)
        {
            s.ClearedDrills ??= new HashSet<string>();
            foreach (var id in (c?.Campaign?.Tutorial ?? Enumerable.Empty<string>()).Concat(c?.Campaign?.Prologue ?? Enumerable.Empty<string>()))
                if (id != null) s.ClearedDrills.Add(id);
        }

        /// <summary>GG-T2138: <paramref name="stageId"/> is one of campaign.json's Prologue battles.</summary>
        public static bool IsPrologue(ContentDb c, string stageId)
        {
            var prologue = c?.Campaign?.Prologue;
            return prologue != null && prologue.Count > 0 && ReferenceEquals(OrderOf(c, stageId), prologue);
        }

        /// <summary>Commits a finished drill: only the Bestiary and, on a win, the drill's clear. GG-T2138: a Prologue battle
        /// is a story battle, so its win also pays its gold, loot and XP, and its scripted withdrawal (GG-T2070) counts as
        /// played so the story goes on. A Tutorial drill earns nothing.</summary>
        public static BattleReport Commit(ContentDb c, SaveData s, BattleState battle, DateTime? utc = null)
        {
            var r = battle.Results;
            var rep = Report(battle);
            bool prologue = IsPrologue(c, battle.Stage.Id);
            foreach (var id in r.Seen) BattleFactory.Entry(s, id).Seen = true;
            foreach (var kv in r.Kills) BattleFactory.Entry(s, kv.Key).Defeated += kv.Value;
            if (rep.Victory && prologue)
            {
                BattleFactory.PayCoins(c, s, rep, r.Coins, "battle", battle.Stage.Id);
                BattleFactory.GrantItems(c, s, rep, r.Items);
                BattleFactory.GrantXp(s, battle, r, rep, source: "drill", c: c);
            }
            if (rep.Victory || (rep.Withdrawn && prologue))
            {
                // GG-T2060: a Prologue battle won or withdrawn from (the Collector fights) wears the gear it was fought in,
                // so the Blacksmith's repair lesson has something to mend.
                if (prologue)
                {
                    foreach (var u in battle.Units.Where(u => u.IsHero && !u.IsGuest && !u.IsVisitor))
                        if (s.Hero(u.Def.Id) is HeroSave h) BattleFactory.SyncGear(s, h, u, r);
                    BattleFactory.KeepBrokenFragments(s, r);
                    CaravanUpgrades.Grant(s, CaravanUpgrades.MedicWagon); // GG-T2350: the prologue grants the Medic Wagon
                }
                s.ClearedDrills ??= new HashSet<string>();
                rep.FirstClear = s.ClearedDrills.Add(battle.Stage.Id);
            }
            Codex.Sync(c, s);
            s.UpdatedUtc = utc ?? DateTime.UtcNow;
            return rep;
        }

        /// <summary>GG-T3724: Skip prologue pays story battle <paramref name="stage"/> as its win always would, so a skipped
        /// prologue leaves what a played one does: each foe's XP to the heroes it fields and the drops that never miss (chance
        /// drops and coins are the fight's own). Nothing for a battle already cleared or one the story withdraws from.</summary>
        public static void PaySkipped(ContentDb c, SaveData s, StageDef stage)
        {
            if (stage == null || stage.Withdraw != null || IsCleared(s, stage.Id)) return;
            int xp = 0;
            foreach (var e in stage.Waves.SelectMany(w => w.Enemies))
            {
                if (!(c.TryClass(e.Class) is ClassDef foe)) continue;
                int level = Math.Max(1, e.Level);
                xp += Formulas.XpReward(foe, level, Formulas.StatsAtLevel(foe, level));
                if (foe.DropTable == null || !c.DropTables.TryGetValue(foe.DropTable, out var table)) continue;
                foreach (var drop in table.Entries) if (drop.Chance >= 1f) s.AddItem(drop.Item, drop.Min);
            }
            foreach (var id in s.Party.Take(stage.PartySize ?? s.Party.Count))
                if (s.Hero(id) is HeroSave h) BalanceLog.GrantXp(c, s, h, xp, xp, "drill", stage.Id);
        }

        /// <summary>GG-T1647: a finished drill's report, written nowhere (a practice drill from Settings leaves the save as it was).</summary>
        public static BattleReport Report(BattleState battle)
        {
            return BattleReport.From(battle);
        }
    }
}
