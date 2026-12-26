using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Meta
{
    public static class BattleFactory
    {
        /// <summary>The battle spec for <paramref name="h"/>; <paramref name="s"/> (when given) supplies its Trust tier (GG-T1581).</summary>
        public static HeroSpec SpecFor(ContentDb c, HeroSave h, SaveData s = null)
        {
            var spec = new HeroSpec
            {
                ClassId = h.ClassId, Level = Progression.Level(h), Hp = h.Hp,
                CustomName = HeroNames.InBattle(h), CustomTitle = HeroNames.Title(h), // GG-T3755
            };
            foreach (var kv in h.Armor)
            {
                if (kv.Value?.ItemId == null) continue;
                spec.Armor[kv.Key] = new ArmorPieceSpec { ItemId = kv.Value.ItemId, Durability = kv.Value.Durability, Mastery = kv.Value.Mastery, Enchant = kv.Value.Enchant };
                spec.EquippedItemIds.Add(kv.Value.ItemId);
            }
            foreach (var id in h.Jewelry.Values) if (id != null) spec.EquippedItemIds.Add(id);
            spec.Bar = new List<string>(h.Bar);
            spec.Layout = h.Actions; // GG-T1917: the hero's own Abilities sheet tree
            // GG-T296: learned passives/reactives (skill-tree grants like Last Bastion's Counter Attack) fight with the hero.
            // GG-T301: only the ones switched on, up to the hero's passive slots (PassiveLoadout); class-kit ones are innate.
            spec.Passives.AddRange(PassiveLoadout.Active(c, h));
            spec.Domesticated = h.Domesticated; // fights on its own AI (GG-T303)
            if (s != null) spec.TrustTier = Bonds.HasTrust(s, h.ClassId) ? Bonds.TrustTier(s, h.ClassId) : 0;
            spec.MaxHpScale = TrueWoundRules.Scale(h); // GG-T2685 (§34.7): every max-HP reader (battle, Preview) sees the lowered max
            Meals.Apply(c, s, spec); // GG-T2983: fed on the last rest's meal, or Malnourished
            return spec;
        }

        /// <summary>§14.26 (GG-T3111): the campaign region (1-based) a stage belongs to, by the theme that lists it, else its
        /// own theme; 1 when neither is a campaign region. Somnolith shards fall more often the further it is.</summary>
        public static int ShardRegion(ContentDb c, StageDef stage)
        {
            var themes = c.Campaign.Themes;
            int i = themes.FindIndex(t => t != null && t.Stages.Contains(stage.Id));
            if (i < 0) i = themes.FindIndex(t => t != null && IdMatch.Same(t.Id, stage.Theme));
            return Math.Max(0, i) + 1;
        }

        public static BattleSetup Build(ContentDb c, SaveData s, string stageId, int seed, int difficulty = DifficultyTable.Neutral,
            TurnMode profileTurnMode = TurnModes.Default) =>
            Build(c, s, c.Stage(stageId), seed, difficulty, profileTurnMode);

        /// <summary>A battle for this save. <paramref name="difficulty"/> is the profile's dial 1..10 (GG-T309; the app passes
        /// <c>Settings.Difficulty.Level</c>, the soaks CONVERGENCE_DIFFICULTY); the default <see cref="DifficultyTable.Neutral"/> is unscaled.
        /// <paramref name="profileTurnMode"/> is the profile's turn mode (§2.13, GG-T773; the app passes <c>Settings.TurnMode</c>);
        /// the save's lock wins over it (<see cref="TurnModeSetting.Resolve"/>).</summary>
        public static BattleSetup Build(ContentDb c, SaveData s, StageDef stage, int seed, int difficulty = DifficultyTable.Neutral,
            TurnMode profileTurnMode = TurnModes.Default)
        {
            Mercenaries.Settle(c, s); // a spent contract never fights an unpaid battle (GG-T233)
            bool crucible = Crucible.IsStage(stage.Id);
            bool drill = Drills.IsDrill(stage);
            var setup = new BattleSetup
            {
                Stage = stage,
                Seed = drill && stage.Seed is int fixedSeed ? fixedSeed : seed,
                Tutorial = drill, // GG-T1626: every drill stages its lessons' situations (TutorialSceneCommand)
                UnlockedSlots = Progression.UnlockedSlots(s),
                // A Crucible run authors every wave's level from the party's own (§22.10), so neither the campaign
                // curve nor New Game+'s step may lift it further.
                RecommendedLevel = crucible ? 1 : Progression.StageRecommendedLevel(c, s, stage),
                NewGamePlus = crucible ? 0 : s.NewGamePlus,
                Difficulty = difficulty <= DifficultyTable.Neutral ? DifficultyTable.Neutral : DifficultyTable.Clamp(difficulty),
                // §3.1.0 (GG-T1927): points granted to the party mana pool before wave 1: mana carried on the road, Well
                // Rested and the Mana Casks.
                StartAbilityCurrency = (crucible || drill ? 0 : TravelRules.StartAbilityCurrency(s) + CampRestService.WellRestedAbilityCurrency(s)) + (int)CaravanUpgrades.Value(c, s, CaravanUpgrades.AuraCasks),
                TurnMode = TurnModeSetting.Resolve(s, profileTurnMode), // §2.13 (GG-T773): the save's lock, else the profile's
                ShardRegion = crucible || drill ? 0 : ShardRegion(c, stage), // §14.26 (GG-T3111): Somnolith shards fall by region
            };
            // GG-T3790: a preset chapter (the Prologue's) scales its foes to its own small party, on its own region's stages.
            var chapter = s.ChapterId == null ? null : c.TryStoryline(s.StorylineId)?.Chapters?.Find(ch => ch != null && IdMatch.Same(ch.Id, s.ChapterId));
            if (chapter?.Preset != null && !crucible && !drill && IdMatch.Same(c.ThemeOf(stage.Id)?.Id, chapter.Region))
            {
                setup.FoeHp = chapter.Preset.FoeHp;
                setup.FoeStrike = chapter.Preset.FoeStrike;
            }
            foreach (var h in s.Roster) setup.ExcludedGuests.Add(h.ClassId);
            foreach (var g in s.LostGuests) if (Permadeath.IsLost(s, g)) setup.ExcludedGuests.Add(g);
            setup.Permadeath = Permadeath.Enabled(s);
            setup.Purse = s.Gold; // a recruitable's PayGold comes out of the banked coins (GG-T132)
            if (!crucible) setup.Bounties = Bounties.MarksFor(c, s, stage); // GG-T431: a hunted target roams this stage
            // One shared pool: every hero's item slots draw from the same owned counts, in party order, so five heroes
            // can't each carry a full stack of the same five potions (GG-T285: 5 owned X-Potions became 25 heals).
            var owned = new Dictionary<string, int>(s.Inventory);
            int fielded = drill && stage.PartySize is int size ? size : int.MaxValue; // GG-T1958: The Trap fields two
            foreach (var id in s.Party)
            {
                var h = s.Hero(id);
                if (h == null) continue;
                if (setup.Party.Count >= fielded) break;
                var spec = SpecFor(c, h, s);
                spec.ItemCounts = owned;
                if (!crucible && !drill) spec.MaxHpScale *= CampRestService.WellRestedHpScale(s); // GG-T3721
                setup.Party.Add(spec);
                LoadoutProfiles.NoteUsed(h); // GG-T3396
            }
            ItemStacks.ForBattle(c, s, setup.Party); // GG-T3656: each item slot fights with one owned stack
            // §25.20 (GG-T1308): each bonded pair of the party's tier, for the pincer damage bonus.
            for (int i = 0; i < s.Party.Count; i++)
                for (int j = i + 1; j < s.Party.Count; j++)
                {
                    string key = Bonds.PairKey(s.Party[i], s.Party[j]);
                    if (key == null || !Bonds.HasCohesion(s, s.Party[i]) || !Bonds.HasCohesion(s, s.Party[j])) continue;
                    int tier = Bonds.CohesionTier(s, s.Party[i], s.Party[j]);
                    if (tier > 0) setup.Cohesion[key] = tier;
                }
            return setup;
        }

        /// <summary>GG-T2858 (GG-T2829 b): pays each recorded clutch play's XP (<see cref="Formulas.ClutchPlayPoints"/> XP points at that hero's level) to the hero who made it (the battle core
        /// already capped them at <see cref="Formulas.ClutchPlaysPerBattle"/>) and lists them on the report. GG-T2865: Drill and
        /// Crucible commits return before this, on purpose: a Drill is practice with no rewards, and the Crucible is hidden at
        /// release (§22.10); their playback shows no clutch-play toast either.</summary>
        public static void PayClutchPlays(ContentDb c, SaveData s, BattleState battle, BattleReport rep)
        {
            foreach (var (heroClass, play) in battle.Results.ClutchPlays)
            {
                var h = s.Hero(heroClass);
                if (h == null) continue;
                int xp = Formulas.XpForPoints(Progression.Level(h), Formulas.ClutchPlayPoints);
                GrantBonusXp(c, s, rep, h, xp, "clutch", battle.Stage?.Id);
                rep.ClutchPlays.Add((heroClass, play, xp));
            }
        }

        /// <summary>GG-T3638: a bonus XP payout beside the battle's own (a clutch play, a replay's find); a level it brings joins
        /// the report's level-ups.</summary>
        private static void GrantBonusXp(ContentDb c, SaveData s, BattleReport rep, HeroSave h, int xp, string source, string stageId)
        {
            var (before, after) = BalanceLog.GrantXp(c, s, h, xp, xp, source, stageId);
            if (after > before) NoteLevelUp(rep, h.ClassId, before, after);
        }

        /// <summary>Adds a level-up to the report, merged with the hero's earlier one this battle so each hero shows once.</summary>
        private static void NoteLevelUp(BattleReport rep, string classId, int before, int after)
        {
            int i = rep.LevelUps.FindIndex(x => x.classId == classId);
            if (i < 0) rep.LevelUps.Add((classId, before, after));
            else rep.LevelUps[i] = (classId, Math.Min(before, rep.LevelUps[i].fromLevel), Math.Max(after, rep.LevelUps[i].toLevel));
        }

        /// <summary>GG-T2859 (GG-T2829 c): whether a replayed clear of <paramref name="stageId"/> fought on <paramref name="seed"/>
        /// finds XP (<see cref="Formulas.ReplaySkillFindChance"/>). Its own Rng off the battle seed and the stage,
        /// so it never shifts the battle's stream and the same battle always rolls the same.</summary>
        public static bool RollReplaySkillFind(int seed, string stageId)
        {
            return SaveSeeds.Roll(seed, SaveSeeds.Prime1M, stageId, ignoreCase: true).Chance(Formulas.ReplaySkillFindChance);
        }

        /// <summary>GG-T2859: a replay's find, <see cref="Formulas.FoundPoints"/> XP points to each of <paramref name="heroClasses"/>
        /// on the save (each at its own level, GG-T3640) when <see cref="RollReplaySkillFind"/> hits; recorded on
        /// <see cref="BattleReport.SkillFindEach"/>.</summary>
        public static void PayReplaySkillFind(ContentDb c, SaveData s, int seed, string stageId, IEnumerable<string> heroClasses, BattleReport rep)
        {
            if (!RollReplaySkillFind(seed, stageId)) return;
            rep.SkillFindEach = Formulas.FoundPoints;
            foreach (var id in heroClasses)
                if (s.Hero(id) is HeroSave h) GrantBonusXp(c, s, rep, h, Formulas.XpForPoints(Progression.Level(h), Formulas.FoundPoints), "find", stageId);
        }

        /// <summary>Commits a finished battle into the save (XP, gold, loot, wounds, durability, kills, bestiary, unlocks).
        /// GG-T3087: counts the try (<see cref="SaveData.StageAttempts"/>) and writes the balance <c>stage.result</c>.
        /// GG-T3776: <paramref name="utc"/> is the time the battle ended (the day's first win, the season, the save's stamp);
        /// null, as the game passes, is now. BalanceSim passes its own clock so a seed replays the same on any day.</summary>
        public static BattleReport Commit(ContentDb c, SaveData s, BattleState battle, DateTime? utc = null)
        {
            int attempt = CountAttempt(s, battle.Stage.Id);
            var partyLevels = BalanceLog.Enabled ? BalanceLog.PartyLevels(s) : Array.Empty<int>();
            var rep = CommitBattle(c, s, battle, utc ?? DateTime.UtcNow);
            BalanceLog.StageResult(c, s, battle, rep, attempt, partyLevels);
            return rep;
        }

        /// <summary>GG-T3087 (BALANCE_DATA.md stage.result.attempt): one more try of <paramref name="stageId"/> on this save,
        /// this one included; kept on the save so it survives a relaunch.</summary>
        public static int CountAttempt(SaveData s, string stageId)
        {
            if (stageId == null) return 0;
            s.StageAttempts ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            s.StageAttempts.TryGetValue(stageId, out var n);
            return s.StageAttempts[stageId] = n + 1;
        }

        private static BattleReport CommitBattle(ContentDb c, SaveData s, BattleState battle, DateTime utc)
        {
            if (Drills.IsDrill(battle.Stage)) return Drills.Commit(c, s, battle, utc);
            // GG-T3724 (DEMO.md 4): a Prologue chapter fought and not won costs nothing and pays nothing; the save stays as it set out.
            bool preset = Storylines.HasPreset(c, s.StorylineId, s.ChapterId);
            if (battle.Phase != BattlePhase.Victory && preset) return BattleReport.From(battle);
            // Gold paid to a recruitable mid-battle (GG-T132) left the purse at that moment, whatever the outcome.
            if (battle.Results.CoinsSpent > 0)
            {
                int took = Math.Min(s.Gold, battle.Results.CoinsSpent);
                s.Gold -= took;
                BalanceLog.GoldSpent(c, s, took, "inbattle", battle.Stage.Id, battle.Stage.Id);
            }
            Mercenaries.CountBattle(s); // every contract loses a battle, fought in or not (GG-T233)
            if (Crucible.IsStage(battle.Stage.Id))
            {
                var run = Crucible.Commit(c, s, battle, utc);
                run.PassXp = SeasonPass.AfterBattle(c, s, run, utc); // GG-T1462
                return run;
            }
            var r = battle.Results;
            var rep = BattleReport.From(battle);
            rep.AbilityCurrencyLeft = battle.PartyAbilityCurrency;
            rep.ComboAttackerPoints = new Dictionary<string, int>(r.ComboAttackerPoints);
            rep.ComboSupporterPoints = new Dictionary<string, int>(r.ComboSupporterPoints);
            // GG-T2680 (§34.5.3): Well Rested was in this battle (Build); it lasts a number of stages fought, whatever the
            // outcome, counted here before a wipe's checkpoint can rest anywhere.
            if (s.WellRested > 0) rep.WellRestedLeft = CampRestService.AfterStage(s);
            bool wasHungry = Meals.Malnourished(s);
            Meals.AfterBattle(s); // GG-T2983
            rep.Malnourished = Meals.Malnourished(s) && !wasHungry;
            // GG-T852: the top supporter, ties to the lower class id so it is deterministic.
            foreach (var kv in r.ComboSupporterPoints.OrderBy(kv => kv.Key, StringComparer.Ordinal))
                if (kv.Value > rep.TopSupporterPoints) { rep.TopSupporter = kv.Key; rep.TopSupporterPoints = kv.Value; }
            int slotsBefore = Progression.UnlockedSlots(s);
            Bargains.Rotate(s);

            if (!rep.Withdrawn) // GG-T2070: a scripted withdrawal costs nothing
            {
                ItemStacks.AfterBattle(c, s, battle); // GG-T3656
                ItemStacks.SpendLoose(c, s, r.ItemsConsumed);
            }
            foreach (var id in r.Seen) Entry(s, id).Seen = true;
            // GG-T2685 (§34.7, §34.4.3): every hero down at the end takes a true wound (a lost battle's take none, GG-T3788); before the HP lines
            // below so the retreat floor reads the lowered max. A scripted withdrawal costs nothing.
            // GG-T3783: nor does a Prologue chapter's road win: most chapters have nowhere to rest, so its wounds would hurt every Retry.
            if (!rep.Withdrawn && !preset) rep.TrueWounded = TrueWoundRules.AfterBattle(s, battle);
            PayClutchPlays(c, s, battle, rep); // GG-T2858: whatever the outcome; the in-battle toast already promised it


            if (rep.Victory)
            {
                var heroes = battle.Units.Where(u => u.IsHero && !u.IsVisitor).ToList(); // a wild tamed beast or a wanderer isn't yours (GG-T303, GG-T342)
                int xpEach = heroes.Count > 0 ? r.Xp : 0;
                rep.ComboBonus = ComboBonus.For(r.ComboRanks, xpEach, r.Coins); // GG-T3407
                PayCoins(c, s, rep, r.Coins + (rep.ComboBonus?.Gold ?? 0), "battle", battle.Stage.Id);
                GrantItems(c, s, rep, r.Items);
                foreach (var kv in r.Kills) Entry(s, kv.Key).Defeated += kv.Value;
                foreach (var kv in r.Kills) if (c.TryClass(kv.Key) is ClassDef k) rep.Meat += Math.Max(0, k.Meat) * kv.Value; // GG-T2993

                rep.XpEach = xpEach + (rep.ComboBonus?.Xp ?? 0);
                int foeLevel = TopFoeLevel(battle);
                foreach (var u in heroes)
                {
                    var h = s.Hero(u.Def.Id);
                    if (h == null) continue;
                    var (before, after) = BalanceLog.GrantXp(c, s, h, rep.XpEach, Formulas.CatchUpXp(rep.XpEach, Progression.Level(h), foeLevel), "battle", battle.Stage.Id);
                    if (after > before) NoteLevelUp(rep, h.ClassId, before, after);
                    // Wounds carry; a hero who fell revives at 1 HP; a level-up refreshes to full. GG-T3783: a Prologue chapter
                    // keeps the HP it set out with (DEMO.md 4), unless a level-up fills it.
                    if (preset) { if (after > before) h.Hp = 0; }
                    else h.Hp = after > before ? 0 : (u.Alive ? (u.Hp >= u.MaxHp ? 0 : u.Hp) : 1);
                    SyncGear(s, h, u, r);
                }
                // Shattered weapons and broken armor become salvage-only Broken fragments instead of
                // vanishing outright (GG-T41) — can't be equipped or repaired, only scrapped for materials.
                KeepBrokenFragments(s, r);
                rep.BondChanges = Bonds.ApplyBattle(s, r.PairCredits, heroes.Where(u => !u.IsGuest).Select(u => u.Def.Id));

                var stages = c.CampaignStages();
                int index = stages.FindIndex(x => IdMatch.Same(x.Id, battle.Stage.Id));
                rep.FirstClear = s.ClearedStages.Add(battle.Stage.Id);
                if (!rep.FirstClear) PayReplaySkillFind(c, s, battle.Seed, battle.Stage.Id, heroes.Select(u => u.Def.Id), rep); // GG-T2859
                Progression.ClearStage(c, s, battle.Stage.Id); // GG-T2607: the entry below opens
                if (rep.FirstClear && index >= 0) rep.TicketsEarned += SummonTickets.AfterFirstClear(c, s, battle.Stage.Id); // GG-T1422
                rep.TicketsEarned += SummonTickets.AfterWin(s) + SummonTickets.DailyFirstWin(s, utc);
                rep.PassXp = SeasonPass.AfterBattle(c, s, rep, utc); // GG-T1462
                // GG-T623: a slow, repeatable trickle of Aetherite Dust on every victory, paid out before the Aetherist
                // joins the caravan just as gold is — it simply has nowhere to refine until then.
                rep.DustEarned = DustEconomy.DustPerVictory + (rep.FirstClear ? DustEconomy.FirstClearDustBonus : 0);
                s.AddItem(DustEconomy.DustId, rep.DustEarned);
                rep.CampaignComplete = stages.Count > 0 && index == stages.Count - 1;
                AdvanceFrontier(s, rep, stages, index);
                rep.UnlockedRegion = rep.FirstClear ? Progression.RegionOpenedBy(c, battle.Stage.Id)?.Name : null; // GG-T2984
                if (rep.UnlockedRegion != null) TrueWoundRules.RegionWon(s, rep.TrueWounded); // GG-T3788
                rep.QuestProgress = Quests.RecordBattle(c, s, battle);
                if (c.ThemeOf(battle.Stage.Id) is ThemeDef wonIn
                    && wonIn.Entries.Find(e => e != null && e.Kind == EntryKind.Stage && e.Id == battle.Stage.Id) is EntryDef wonAt)
                    RegionRoad.State(s, wonIn.Id).Quelled.Add(Progression.EntryKey(wonAt)); // GG-T2980: beaten here, rare until a rest
                rep.CampKitsEarned = CampKits.AfterVictory(c, s, battle.Stage.Id, rep.FirstClear); // GG-T2616 (§34.3)
                var milestone = Milestones.Pay(c, s, rep, battle.Stage.Id); // a theme's first full clear teaches (GG-T301)
                AbilityCurrencyRewards.AfterVictory(c, s, rep, battle.Stage.Id, milestone); // GG-T1811: milestone Shards, Halcyon find Dust
                rep.TameOffers.AddRange(Domestication.Offers(c, s, battle)); // a fully bonded tamed monster asks to join (GG-T303)
            }
            else if (rep.Withdrawn)
            {
                // GG-T2070: a scripted withdrawal is no defeat and costs nothing: everyone is back to full, the items used
                // are kept (above), gear wears nothing, and the stage counts as played so the story goes on. It earns nothing.
                s.HealParty();
                var stages = c.CampaignStages();
                int index = stages.FindIndex(x => IdMatch.Same(x.Id, battle.Stage.Id));
                rep.FirstClear = s.ClearedStages.Add(battle.Stage.Id);
                Progression.ClearStage(c, s, battle.Stage.Id); // GG-T2607: the entry below opens
                AdvanceFrontier(s, rep, stages, index);
            }
            else if (rep.Escaped)
            {
                // Escaping keeps wounds (no defeat reset) and grants nothing. GG-T2617 (§34.3.4): like a retreat it keeps the
                // CampKits.RetreatFloor, so running away is never a soft lock.
                CarryWounds(s, battle);
                CampKits.ApplyRetreatFloor(c, s);
            }
            else if (rep.Retreated)
            {
                // FFIV-style partial loss (owner direction 2026-10-11): a voluntary retreat keeps a
                // fraction of this fight's uncommitted gold/loot plus hard-won XP — better than a wipe,
                // but not free. GG-T2616 (§34.3.4): wounds stay, with a floor of CampKits.RetreatFloor of max HP, so the
                // party can always go on without a Camp Kit.
                CarryWounds(s, battle);
                CampKits.ApplyRetreatFloor(c, s);
                PayCoins(c, s, rep, (int)Math.Floor(r.Coins * BattleConfig.RetreatKeepFraction), "retreat", battle.Stage.Id);
                var kept = new Dictionary<string, int>();
                foreach (var kv in r.Items)
                {
                    int n = (int)Math.Floor(kv.Value * BattleConfig.RetreatKeepFraction);
                    if (n > 0) kept[kv.Key] = n;
                }
                GrantItems(c, s, rep, kept);
                GrantHardWonXp(c, s, battle, r, rep);
            }
            else
            {
                // GG-T2981 (owner): a wipe costs only this fight: HP stays as the save held it when the fight began, nothing relocks
                var wipeRegion = c.ThemeOf(battle.Stage.Id);
                if (wipeRegion != null) rep.SteppedBack = Checkpoints.Wipe(c, s, wipeRegion.Id);
                GrantHardWonXp(c, s, battle, r, rep);
            }
            // Guests: standing at a victory (a revived guest counts) → they join the caravan. Down at the end → they're
            // NOT lost (GG-T114): the offer stays open and they turn up again on that stage. Only permadeath — off in the
            // normal game, the hook for a future Ironman mode — makes a fall permanent.
            foreach (var g in battle.Units.Where(u => u.IsGuest))
            {
                if (!g.Alive)
                {
                    if (Permadeath.Enabled(s)) { s.LostGuests.Add(g.Def.Id); rep.GuestsLost.Add(g.Def.Id); }
                    else if (s.Hero(g.Def.Id) == null) rep.GuestsFell.Add(g.Def.Id);
                    continue;
                }
                if (!rep.Victory || s.Hero(g.Def.Id) != null) continue;
                JoinRoster(c, s, g.Def.Id, g.Level, g.Hp, g.MaxHp, JoinRoute.Hire);
                rep.GuestsJoined.Add(g.Def.Id);
                BalanceLog.Summon(c, s, g.Def.Id, "guest");
            }
            // A wanderer (GG-T342, GG-T2712): standing at a victory with full trust it joins, no talk; anything less sends it
            // back to the road — nothing recorded, still in the pool.
            Wanderers.Settle(c, s, battle, rep);
            rep.BountyProgress = Bounties.RecordBattle(c, s, battle); // GG-T431: a marked target that fell is slain, whatever the ending
            // GG-T1790 (§28): on the road a win carries the party mana pool's points on and the Medic Wagon patches wounds; a
            // loss camps.
            if (!rep.Withdrawn) rep.CarriedAbilityCurrency = TravelRules.AfterBattle(c, s, rep.Victory, rep.AbilityCurrencyLeft, out rep.MedicHealed); // GG-T2070: a withdrawal doesn't make camp
            // GG-T676, GG-T1927 (§3.1.0): the points left at the end of a won stage settle into Mana Dust, floor(points / 100)
            // x DustPer100AbilityCurrencyLeft. Points travel carries to its next battle settle at the battle that finally keeps them; a lost
            // stage's mana simply discharges (no Dust, like every other reward of a loss).
            if (rep.Victory && rep.CarriedAbilityCurrency == 0) rep.AbilityCurrencyDust = DustEconomy.SettleAbilityCurrency(rep.AbilityCurrencyLeft);
            if (rep.AbilityCurrencyDust > 0)
            {
                s.AddItem(DustEconomy.DustId, rep.AbilityCurrencyDust);
                rep.DustEarned += rep.AbilityCurrencyDust;
            }
            rep.NewSlots = Progression.UnlockedSlots(s) - slotsBefore;
            s.LastStage = battle.Stage.Id;
            // GG-T929: the place fought in, then everything else the battle showed (foes seen, loot, joiners, kits).
            Codex.UnlockStage(c, s, battle.Stage.Id);
            Codex.Sync(c, s);
            s.UpdatedUtc = utc;
            return rep;
        }

        /// <summary>A hero met in battle joins the roster at <paramref name="level"/> with its wounds (a freed guest, a
        /// wanderer won round — GG-T342), and the party when there's room, with the Trust of <paramref name="route"/>.
        /// Returns whether it took a party slot.</summary>
        public static bool JoinRoster(ContentDb c, SaveData s, string classId, int level, int hp, int maxHp, JoinRoute route)
        {
            if (s.Hero(classId) != null) return false;
            var h = Progression.NewHero(c, classId);
            Progression.RaiseTo(c, h, level); // a hero met on the road arrives trained to their level (GG-T388)
            h.Hp = hp >= maxHp ? 0 : hp;
            return Progression.Admit(s, h, route);
        }

        /// <summary>Writes one hero's end-of-battle gear back into the save: current weapon/armor wear and gear
        /// that shattered mid-battle (no bag change: gear is fixed at battle start, GG-T3237). Shared by Victory and the Crucible (§22.10).</summary>
        internal static void SyncGear(SaveData s, HeroSave h, Unit u, BattleResults r)
        {
            if (r.WeaponDurability.TryGetValue(u.Def.Id, out var dur))
            {
                if (dur < 0 && h.WeaponId != null && u.WeaponId == null) h.ClearWeapon();
                else if (dur >= 0 && h.WeaponId != null) h.WeaponDurability = dur;
            }
            if (r.ArmorDurability.TryGetValue(u.Def.Id, out var armorDur))
                foreach (var slot in BattleEngine.ArmorSlots)
                {
                    if (!armorDur.TryGetValue(slot, out var adur) || !h.Armor.TryGetValue(slot, out var piece)) continue;
                    if (adur < 0 && !u.Gear.ContainsKey(slot)) h.Armor.Remove(slot); // broke mid-battle
                    else if (adur >= 0) piece.Durability = adur; // survived: sync current wear
                }
        }

        internal static void KeepBrokenFragments(SaveData s, BattleResults r)
        {
            foreach (var list in r.BrokenWeapons.Values) foreach (var id in list) s.AddBroken(id, 1);
            foreach (var list in r.BrokenArmors.Values) foreach (var id in list) s.AddBroken(id, 1);
        }

        /// <summary>Pays <paramref name="coins"/> of a battle's gold into the save and the report.
        /// GG-T3087: writes <c>gold.earned</c> with <paramref name="source"/> (battle or retreat) and the stage.</summary>
        internal static void PayCoins(ContentDb c, SaveData s, BattleReport rep, int coins, string source, string stageId)
        {
            rep.Gold = coins;
            s.Gold += coins;
            s.LifetimeCoins += coins;
            BalanceLog.GoldEarned(c, s, coins, source, stageId, stageId);
        }

        /// <summary>A non-victory end's HP: wounds carry, a hero who fell is back at 1 HP.</summary>
        private static void CarryWounds(SaveData s, BattleState battle)
        {
            foreach (var u in battle.Units.Where(u => u.IsHero && !u.IsVisitor))
            {
                var h = s.Hero(u.Def.Id);
                if (h != null) h.Hp = u.Alive ? (u.Hp >= u.MaxHp ? 0 : u.Hp) : 1;
            }
        }

        /// <summary>A first clear of campaign stage <paramref name="index"/> past the frontier moves it there and names the
        /// stage it opens.</summary>
        private static void AdvanceFrontier(SaveData s, BattleReport rep, List<StageDef> stages, int index)
        {
            if (index <= s.HighestClearedStage) return;
            s.HighestClearedStage = index;
            if (index + 1 < stages.Count) rep.UnlockedStage = stages[index + 1].Name;
        }

        /// <summary>One <paramref name="itemId"/> into the save through <see cref="GrantItems"/> (stack cap, report).</summary>
        internal static void GrantOne(ContentDb c, SaveData s, BattleReport rep, string itemId) =>
            GrantItems(c, s, rep, new Dictionary<string, int> { [itemId] = 1 });

        /// <summary>Grants items into the save, respecting stack caps (overflow auto-sells, US-245). Shared by
        /// Victory's full haul and a voluntary Retreat's partial one.</summary>
        internal static void GrantItems(ContentDb c, SaveData s, BattleReport rep, Dictionary<string, int> items)
        {
            foreach (var kv in items)
            {
                var def = c.TryItem(kv.Key);
                bool firstEver = s.Count(kv.Key) == 0;
                // An item the Merchant won't buy (SellValue 0, e.g. Diamonds) can't be auto-sold, and dropping it would lose
                // something the player may have paid real money for: it all goes in the bag, past the stack cap if need be.
                int room = def == null || Shop.SellPrice(def) <= 0 ? kv.Value : Shop.MaxBuy(s, def);
                int keep = Math.Min(room, kv.Value), extra = kv.Value - keep;
                if (keep > 0)
                {
                    s.AddItem(kv.Key, keep);
                    rep.Items[kv.Key] = keep;
                    if (firstEver) RecipeDiscovery.OnItemAcquired(c, s, kv.Key);
                }
                if (extra > 0 && def != null) { int g = Math.Max(1, (int)Math.Round(extra * Shop.SellPrice(def) * BattleConfig.OverflowSaleShare)); s.Gold += g; rep.Gold += g; rep.AutoSold += extra; BalanceLog.GoldEarned(c, s, g, "autosell", kv.Key, rep.StageId); }
            }
        }

        /// <summary>Hard-won experience (amended 2026-10-11): the XP of every foe felled is kept on a non-victory
        /// end, so each retry of a long gauntlet leaves the party stronger. Shared by Defeat and Retreat.</summary>
        private static void GrantHardWonXp(ContentDb c, SaveData s, BattleState battle, BattleResults r, BattleReport rep)
        {
            GrantXp(s, battle, r, rep, source: "hardwon", c: c);
            foreach (var kv in r.Kills) Entry(s, kv.Key).Defeated += kv.Value;
        }

        /// <summary>The battle's XP to each of the party's own heroes (no guest or visitor), with their level-ups and skill
        /// points. Shared by Defeat, Retreat, a prologue battle's win (GG-T2138) and the Crucible, which pays no catch-up
        /// (<paramref name="catchUp"/> false: every hero takes the same XP).
        /// GG-T3087: <paramref name="source"/> names it on the balance <c>xp.earned</c> (hardwon, crucible, drill).</summary>
        internal static void GrantXp(SaveData s, BattleState battle, BattleResults r, BattleReport rep, bool catchUp = true,
            string source = "hardwon", ContentDb c = null)
        {
            var heroes = battle.Units.Where(u => u.IsHero && !u.IsGuest && !u.IsVisitor).ToList();
            rep.XpEach = heroes.Count > 0 ? r.Xp : 0;
            int foeLevel = TopFoeLevel(battle);
            foreach (var u in heroes)
            {
                var h = s.Hero(u.Def.Id);
                if (h == null || rep.XpEach <= 0) continue;
                int xp = catchUp ? Formulas.CatchUpXp(rep.XpEach, Progression.Level(h), foeLevel) : rep.XpEach;
                var (before, after) = BalanceLog.GrantXp(c, s, h, rep.XpEach, xp, source, battle.Stage?.Id);
                if (after > before) rep.LevelUps.Add((h.ClassId, before, after));
            }
        }

        /// <summary>The level of the strongest foe in the battle: what catch-up XP measures a hero against (GG-T474).</summary>
        internal static int TopFoeLevelOf(BattleState battle) => TopFoeLevel(battle);

        private static int TopFoeLevel(BattleState battle) =>
            battle.Units.Where(u => !u.IsHero).Select(u => u.Level).DefaultIfEmpty(0).Max();

        internal static BestiaryEntry Entry(SaveData s, string id)
        {
            if (!s.Bestiary.TryGetValue(id, out var e)) { e = new BestiaryEntry(); s.Bestiary[id] = e; }
            return e;
        }
    }
}
