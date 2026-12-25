using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Meta
{
    // ─────────────────────────────────────────────────────────────────────────────
    // Battle bridge: save → BattleSetup, BattleResults → save (§22.1)
    // ─────────────────────────────────────────────────────────────────────────────

    public sealed class BattleReport
    {
        /// <summary>The report's header straight from a finished battle: the outcome, the stage, the difficulty, the best
        /// combo and the turn counts. The campaign's commit and a drill's report both start here; what the save paid and
        /// earned is filled in by the caller.</summary>
        public static BattleReport From(BattleState battle)
        {
            var r = battle.Results;
            return new BattleReport
            {
                Victory = battle.Phase == BattlePhase.Victory,
                Escaped = battle.Phase == BattlePhase.Escaped,
                Retreated = battle.Phase == BattlePhase.Retreated,
                Withdrawn = battle.Phase == BattlePhase.Withdrawn,
                WithdrawLine = battle.Phase == BattlePhase.Withdrawn ? battle.Stage.Withdraw?.Line : null,
                StageId = battle.Stage.Id,
                StageName = battle.Stage.Name,
                StageTheme = battle.Stage.Theme,
                Difficulty = battle.Difficulty,
                BestComboRank = r.BestComboRank,
                BestComboScore = r.BestComboScore,
                PartyTurns = r.PartyTurns,
                Actions = r.ActionsTaken,
                Rounds = r.Rounds,
                HeroTurns = r.HeroTurns,
            };
        }

        public bool Victory;
        public bool Escaped;
        /// <summary>A voluntary pause-menu Retreat (FFIV-style partial loss, §22.2) — distinct from Defeat.</summary>
        public bool Retreated;
        /// <summary>GG-T2070: the stage's scripted withdrawal ended it (<see cref="Convergence.Core.Content.WithdrawDef"/>): no
        /// defeat and no costs, the story goes on; <see cref="WithdrawLine"/> is the party's line to the Commander.</summary>
        public bool Withdrawn;
        public string WithdrawLine;
        /// <summary>GG-T3472: a wipe stepped the party back one road space (<see cref="Checkpoints.Wipe"/>).</summary>
        public bool SteppedBack;
        public string StageId;
        /// <summary>The stage's name and theme as fought, copied at commit so the results flow never has to look the
        /// stage up again: a generated stage (a harness skirmish, a Crucible run) can be pruned from the ContentDb
        /// while the level-up and results screens are still showing it (GG-T127).</summary>
        public string StageName;
        public string StageTheme;
        public int Gold;
        public int XpEach;
        /// <summary>The difficulty dial this battle was fought at (GG-T309; 0 = unscaled), so the results can name its reward multiplier.</summary>
        public int Difficulty;
        public Dictionary<string, int> Items = new Dictionary<string, int>();
        public List<(string classId, int fromLevel, int toLevel)> LevelUps = new List<(string, int, int)>();
        /// <summary>GG-T2685 (§34.7): the heroes who took a true wound (knocked out at the battle's end).</summary>
        public List<string> TrueWounded = new List<string>();
        /// <summary>GG-T2858: the clutch plays paid this battle (hero class, move, the XP it paid that hero: GG-T3640,
        /// <see cref="Formulas.ClutchPlayPoints"/> XP points at the hero's level).</summary>
        public List<(string classId, ClutchPlay play, int xp)> ClutchPlays = new List<(string, ClutchPlay, int)>();
        /// <summary>GG-T2859: XP points a replayed clear found for each hero who fought (<see cref="Formulas.ReplaySkillFindChance"/>;
        /// GG-T3640: each hero's XP from its own level, <see cref="Formulas.XpForPoints"/>); 0 for none (always 0 on a first clear or short of victory).</summary>
        public int SkillFindEach;
        public bool FirstClear;
        public string UnlockedStage;
        /// <summary>GG-T2984: the region this win opened (its boss beaten for the first time), by name; null when none.</summary>
        public string UnlockedRegion;
        public int NewSlots;
        public string BountyProgress;
        /// <summary>Side quests this victory moved (§22.11, GG-T237), one line each.</summary>
        public List<string> QuestProgress = new List<string>();
        /// <summary>Loot past an item's stack limit is sold on the spot (inventory policy, US-245).</summary>
        public int AutoSold;
        /// <summary>Aetherite Dust this victory paid (GG-T623), on top of <see cref="Gold"/>; 0 on anything short of victory.</summary>
        public int DustEarned;
        /// <summary>Summon Tickets this battle earned (a first clear, a chapter's end, every fifth win; GG-T1607); 0 for none.</summary>
        public int TicketsEarned;
        /// <summary>Season pass XP this battle earned (GG-T1462, <see cref="SeasonPass.XpFor"/>); 0 for none or no season.</summary>
        public int PassXp;
        /// <summary>GG-T1927 (§3.1.0): the party mana pool's points when the battle ended (GG-T676 settles them at the end of
        /// a won stage).</summary>
        public int AbilityCurrencyLeft;
        /// <summary>GG-T676: the Mana Dust <see cref="AbilityCurrencyLeft"/> settled back into at the end of a won stage
        /// (<see cref="DustEconomy.SettleAbilityCurrency"/>, already counted in <see cref="DustEarned"/>); 0 when the mana carried on
        /// along the road or the stage was lost.</summary>
        public int AbilityCurrencyDust;
        /// <summary>GG-T1811: what the milestone and Halcyon-ruin rewards paid this victory, one line each (milestone Shards, a Halcyon
        /// find's Dust; <see cref="AbilityCurrencyRewards.AfterVictory"/>).</summary>
        public List<string> BonusRewards = new List<string>();
        /// <summary>§25.20 (GG-T1573): Trust and cohesion this victory moved, before and after; empty short of victory.</summary>
        public BattleBonds BondChanges = new BattleBonds();
        public bool CampaignComplete;
        /// <summary>Campaign milestone (GG-T301): the theme whose first full clear this was, and the reward it paid (also in <see cref="Items"/>).</summary>
        public string Milestone;
        public string MilestoneItem;
        // Travel (§28, GG-T1786)
        /// <summary>GG-T1790, GG-T1927: mana points carried into the next battle on the road (<see cref="TravelRules.AfterBattle"/>);
        /// 0 at camp.</summary>
        public int CarriedAbilityCurrency;
        /// <summary>GG-T2616: Camp Kits this battle paid (§34.3: a region entered, a milestone stage, a replay drop).</summary>
        public int CampKitsEarned;
        /// <summary>GG-T2680 (§34.5.3): stages of Well Rested left after this one; -1 when the party fought it not Well Rested.</summary>
        public int WellRestedLeft = -1;
        /// <summary>GG-T2983: this battle left the party Malnourished (it went <see cref="Meals.MalnourishedAfter"/> battles
        /// without a meal).</summary>
        public bool Malnourished;
        /// <summary>GG-T2993: the meat this win's kills yield (<see cref="ClassDef.Meat"/>; game animals), carried home as
        /// Food by <see cref="RoadBattles.Won"/>.</summary>
        public int Meat;
        /// <summary>GG-T1790: HP the Medic Wagon patched up after this win (<see cref="MedicWagon"/>; GG-T2058: on the road or not).</summary>
        public int MedicHealed;
        // Guests (§25.11)
        public List<string> GuestsJoined = new List<string>();
        /// <summary>Tamed monsters standing at this victory with a full bond (GG-T303): each asks to join — the results
        /// screen offers <see cref="Domestication.Accept"/> or a decline.</summary>
        public List<Domestication.Offer> TameOffers = new List<Domestication.Offer>();
        /// <summary>Guests down at battle's end — not lost, they'll be met again (GG-T114).</summary>
        public List<string> GuestsFell = new List<string>();
        /// <summary>Guests lost for good — only ever filled with <see cref="Permadeath"/> on (never in the normal game).</summary>
        public List<string> GuestsLost = new List<string>();
        /// <summary>GG-T1956: on a defeat, the last blows the heroes took (oldest first), read from the battle record; the
        /// results list them beside Retry.</summary>
        public List<RecordedHit> LastHits = new List<RecordedHit>();
        /// <summary>The wanderer this battle held (GG-T342), whatever became of them; null = none.</summary>
        public string Wanderer;
        /// <summary>GG-T2712: the wanderer stood at this victory with full trust and joined the caravan (Wanderers.Settle).</summary>
        public bool WandererJoined;
        /// <summary>The wanderer's trust at battle's end, of <see cref="WandererTrustNeeded"/> (the results screen's gauge).</summary>
        public int WandererTrust, WandererTrustNeeded;
        /// <summary>GG-T2756: the wanderer is a request's hero (GG-T2621) who didn't join: the item id they asked for, to be
        /// brought back to this stage. Null otherwise.</summary>
        public string WandererAsked;
        /// <summary>GG-T2622: the wanderer joined by a request's hand-over: the item id they were given. Null otherwise.</summary>
        public string WandererGave;
        // Crucible (§22.10)
        public bool Crucible;
        /// <summary>Waves fully cleared before the party fell or left.</summary>
        public int CrucibleWaves;
        /// <summary>The save's best waves-survived after this run, in this run's turn mode (GG-T945).</summary>
        public int CrucibleBest;
        public bool CrucibleNewBest;
        /// <summary>The save's best haul after this run, in this run's turn mode (GG-T945).</summary>
        public int CrucibleBestGold;
        /// <summary>The turn mode this run's record is kept under (GG-T945, <see cref="TurnRules.RecordMode"/>).</summary>
        public TurnMode CrucibleMode;
        /// <summary>GG-T1626: a tutorial drill (<see cref="Drills"/>): nothing earned, spent or worn.</summary>
        public bool Drill;
        /// <summary>GG-T1647: a drill replayed from Settings for practice (<see cref="Drills.Report"/>): nothing was written.</summary>
        public bool Practice;
        /// <summary>The battle's best combo window (§1.2.8, GG-T852): its rank (None when no combo ran) and score.</summary>
        public ComboRank BestComboRank;
        public int BestComboScore;
        /// <summary>GG-T3407: what the battle's best combos added to this win, already counted in <see cref="Gold"/> and
        /// <see cref="XpEach"/>; null when they added nothing (always null short of victory).</summary>
        public ComboBonus ComboBonus;
        /// <summary>The hero class with the most combo points earned as a supporter this battle (null when none), and its points.</summary>
        public string TopSupporter;
        public int TopSupporterPoints;
        /// <summary>GG-T1828: each hero class's combo points this battle, earned attacking and supporting.</summary>
        public Dictionary<string, int> ComboAttackerPoints = new Dictionary<string, int>();
        public Dictionary<string, int> ComboSupporterPoints = new Dictionary<string, int>();
        /// <summary>GG-T944 (§2.13.1): the party turns the battle took (<see cref="BattleResults.PartyTurns"/>) and the
        /// commands it took (<see cref="BattleResults.ActionsTaken"/>, Guards included).</summary>
        public int PartyTurns;
        public int Actions;
        /// <summary>GG-T1095 (§2.13.2): rounds played (<see cref="BattleResults.Rounds"/>); 0 outside UnmovedThisRound.</summary>
        public int Rounds;
        /// <summary>GG-T1111 (§2.13.3): hero turns taken (<see cref="BattleResults.HeroTurns"/>); 0 outside HeroTimeline.</summary>
        public int HeroTurns;

        /// <summary>The results row's value: "N turns", or "N turns, M actions" when several heroes acted in a turn
        /// (the two differ), then ", R rounds" when the battle kept rounds. Under HeroTimeline (GG-T1111) it reads
        /// "N hero turns" (", M actions" only when the two differ). Empty when no turn was played.</summary>
        public string TurnsLabel()
        {
            if (HeroTurns > 0)
            {
                string heroTurns = HeroTurns == 1 ? "1 hero turn" : $"{HeroTurns} hero turns";
                if (Actions != HeroTurns) heroTurns += Actions == 1 ? ", 1 action" : $", {Actions} actions";
                return heroTurns;
            }
            if (PartyTurns <= 0 && Actions <= 0) return "";
            string turns = PartyTurns == 1 ? "1 turn" : $"{PartyTurns} turns";
            if (Actions != PartyTurns) turns += Actions == 1 ? ", 1 action" : $", {Actions} actions";
            if (Rounds > 0) turns += Rounds == 1 ? ", 1 round" : $", {Rounds} rounds";
            return turns;
        }

        /// <summary>Adds a side grant's items, gold and auto-sold count (paid into its own report) to this one.</summary>
        public void Merge(BattleReport paid)
        {
            foreach (var kv in paid.Items) { Items.TryGetValue(kv.Key, out var had); Items[kv.Key] = had + kv.Value; }
            Gold += paid.Gold;
            AutoSold += paid.AutoSold;
        }
    }
}
