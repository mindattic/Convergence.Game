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
    // New game / progression
    // ─────────────────────────────────────────────────────────────────────────────

    public static class Progression
    {
        /// <summary>
        /// The default starting party. Owner 2026-10-11 made it five ("a 5 player team seems about right for max");
        /// owner 2026-10-19 (GG-T118) shrank the start to a small party — Tank, Striker, Healer — with the rest of
        /// the party joining at story beats (dialogue JoinHero), on top of rescued guests and the Summon Circle.
        /// GG-T1405: there is no fixed lead any more (the player is the Commander), so the warden is an ordinary hero.
        /// </summary>
        public static readonly string[] StartingRoster = { "knight", "barbarian", "cleric" };
        /// <summary>Heroes a new game starts with (character select locks in this many; GG-T118).</summary>
        public const int StartingPartySize = 3;
        public const int StartingGold = 200;
        /// <summary>
        /// The party cap (§25.14). Owner 2026-11-06 (GG-T291): six — "two attackers and two supporters for each
        /// attacker". Slots fill at the story beats (GG-T118): the 4th after the first stage, the 5th at the
        /// start of the Ember Reach, the 6th at the start of the Hoarfrost; later recruits, guests and summons wait in reserve when it's full.
        /// </summary>
        public const int MaxPartySize = 6;
        /// <summary>The loadout slots a hero brings to battle (GG-T3520, owner 2026-12-19): the battle row is five buttons,
        /// these four and Focus/Guard. Each slot holds an ability, a spell or an item stack, so an item costs an ability slot.</summary>
        public const int MaxBarSlots = 4;
        /// <summary>GG-T3520 (BIBLE 25.6.6): the hero level at which a hero learns each of its four roster actives
        /// (<see cref="RosterActives"/>), in roster order: the first at join, then the middle of region 1, the start of region 2
        /// and the start of region 3 (band starts 1, 6, 11, BALANCE_TARGETS section 2).</summary>
        public static readonly int[] ActiveUnlockLevels = { 1, 3, 6, 11 };
        /// <summary>
        /// Slot unlocks (§4.7). Amended 2026-10-11 (owner: "give each character 2 stacks of full life potions and unlock
        /// the slots to put them in"): every slot is open from the start, so the thresholds no longer gate anything.
        /// </summary>
        public static readonly int[] UnlockThresholds = { };
        public const int StartingSlots = MaxBarSlots;

        public static SaveData NewGame(ContentDb c, string name) => NewGame(c, name, StartingRoster);

        /// <summary>A custom party (e.g. from the character-select screen) in place of the default <see cref="StartingRoster"/>.</summary>
        public static SaveData NewGame(ContentDb c, string name, IReadOnlyList<string> party)
        {
            var s = new SaveData { Name = string.IsNullOrWhiteSpace(name) ? "Lightbearer" : name.Trim(), CommanderName = Commander.Name(null, name), Gold = StartingGold };
            var ids = new List<string>();
            foreach (var id in party ?? Array.Empty<string>())
                if (id != null && !ids.Contains(id, StringComparer.OrdinalIgnoreCase)) ids.Add(id);
            foreach (var id in ids)
            {
                if (c.TryClass(id) == null || s.Party.Count >= MaxPartySize) continue;
                var h = NewHero(c, id);
                s.Roster.Add(h);
                s.Party.Add(id);
                Bonds.Joined(s, h.ClassId, JoinRoute.Starting);
            }
            // Every item slot on a starting bar is a full stack (GG-T3520: one X-Potion stack per hero; GG-T3656: one owned stack).
            foreach (var h in s.Roster)
                foreach (var e in h.Bar)
                    if (e != null && e.StartsWith("item:") && c.TryItem(e.Substring(5)) is var item)
                        s.AddItem(e.Substring(5), item == null || item.IsStack ? 1 : Math.Max(1, item.MaxStack));
            foreach (var h in s.Roster) Codex.UnlockHero(s, h); // GG-T929: the starting party and its starter kits
            return s;
        }

        /// <summary>A new hero joins: onto the roster, into the Codex (GG-T929), into the party when there's room, and, given a
        /// <paramref name="route"/>, with its Trust (a domesticated monster has none). Returns whether it took a party slot.</summary>
        public static bool Admit(SaveData s, HeroSave h, JoinRoute? route)
        {
            s.Roster.Add(h);
            Codex.UnlockHero(s, h);
            bool party = s.Party.Count < MaxPartySize;
            if (party) s.Party.Add(h.ClassId);
            if (route is JoinRoute r) Bonds.Joined(s, h.ClassId, r);
            return party;
        }

        public static HeroSave NewHero(ContentDb c, string classId)
        {
            var def = c.Class(classId);
            // GG-T532: every hero who joins (new game, story, summon, Diamond draw, wanderer, freed guest, mercenary, quest)
            // waits for the player's female/male pick; the app asks at its next quiet moment (VariantPicker).
            var h = new HeroSave { ClassId = def.Id, VariantPending = true };
            // GG-T3520: a new hero knows the roster actives of its level, the first at join, and its bar follows the class
            // default loadout, an active only once known.
            Abilities.PadBar(h);
            for (int i = 0; i < def.DefaultLoadout.Count && i < MaxBarSlots; i++)
                if (def.DefaultLoadout[i] is string entry && entry.StartsWith("item:")) h.Bar[i] = entry;
            LearnRoster(c, h);
            return h;
        }

        /// <summary>GG-T3520: is <paramref name="a"/> an active (a Skill or a Spell), the kind a hero learns from its roster?</summary>
        public static bool IsActive(AbilityDef a) => a != null && (a.Kind == AbilityKind.Skill || a.Kind == AbilityKind.Spell);

        /// <summary>GG-T3520: a class's roster actives, its <see cref="ClassDef.Abilities"/> Skill/Spell entries in order (four
        /// for a hero, GG-T3519).</summary>
        public static List<string> RosterActives(ContentDb c, ClassDef def) =>
            def == null || c == null ? new List<string>() : def.Abilities.Where(id => IsActive(c.TryAbility(id))).Distinct().ToList();

        /// <summary>GG-T3520: the hero level at which this class learns <paramref name="abilityId"/>, or 0 when it is not one of
        /// its roster actives. A roster past <see cref="ActiveUnlockLevels"/> learns the rest at the last threshold.</summary>
        public static int UnlockLevel(ContentDb c, ClassDef def, string abilityId)
        {
            int k = RosterActives(c, def).IndexOf(abilityId);
            return k < 0 ? 0 : ActiveUnlockLevels[Math.Min(k, ActiveUnlockLevels.Length - 1)];
        }

        /// <summary>GG-T3724: the roster actives a climb from level <paramref name="from"/> to <paramref name="to"/> brings, in order.</summary>
        public static List<string> UnlockedBetween(ContentDb c, ClassDef def, int from, int to) =>
            RosterActives(c, def).Where(id => UnlockLevel(c, def, id) is int at && at > from && at <= to).ToList();

        /// <summary>GG-T3520: the hero learns every roster active its level has reached (<see cref="ActiveUnlockLevels"/>) and
        /// slots each new one into its default loadout slot when that slot is empty, else the first empty slot. With
        /// no slot free it waits off the bar and nothing is dropped: the level-up screen offers the swap (GG-T3724). Returns the
        /// ids it learned. A tamed monster has no roster (GG-T303).</summary>
        public static List<string> LearnRoster(ContentDb c, HeroSave h)
        {
            var learned = new List<string>();
            var def = c?.TryClass(h?.ClassId);
            if (def == null || h.Domesticated) return learned;
            h.Known ??= new List<string>();
            int level = Level(h);
            foreach (var id in RosterActives(c, def))
            {
                if (h.Known.Contains(id) || level < UnlockLevel(c, def, id)) continue;
                h.Known.Add(id);
                learned.Add(id);
                if (h.Bar.Contains(id)) continue;
                Abilities.PadBar(h);
                int at = def.DefaultLoadout.IndexOf(id);
                int slot = at >= 0 && at < MaxBarSlots && h.Bar[at] == null ? at : h.Bar.IndexOf(null);
                if (slot >= 0 && slot < MaxBarSlots) h.Bar[slot] = id;
            }
            return learned;
        }

        /// <summary>The abilities of a class's default loadout, in bar order (items left out).</summary>
        public static List<string> KitAbilities(ClassDef def) =>
            def == null ? new List<string>() : def.DefaultLoadout.Where(e => e != null && !e.StartsWith("item:")).Distinct().ToList();

        /// <summary>The class's kit with content in hand: its <see cref="RosterActives"/> (GG-T3520: all four, the loadout
        /// holds only three of them), then any other default loadout ability.</summary>
        public static List<string> KitAbilities(ContentDb c, ClassDef def) =>
            RosterActives(c, def).Concat(KitAbilities(def)).Distinct().ToList();

        /// <summary>What a new hero knows with content in hand (GG-T3520): its first roster active.</summary>
        public static List<string> StarterKit(ContentDb c, ClassDef def) => RosterActives(c, def).Take(1).ToList();

        /// <summary>What a new hero knows without content to tell actives apart: the default loadout's first ability.</summary>
        public static List<string> StarterKit(ClassDef def) => KitAbilities(def).Take(1).ToList();

        /// <summary>A hero who joins mid-campaign arrives trained to its level (GG-T388): GG-T3520, every roster active its
        /// level has reached (<see cref="LearnRoster"/>).</summary>
        public static void TrainTo(ContentDb c, HeroSave h) => LearnRoster(c, h);

        public static int Level(HeroSave h) => Formulas.LevelFromTotalXp(h.TotalXp).level;

        /// <summary>GG-T3332: earns <paramref name="xp"/> the way every reward does: a tamed monster's share
        /// (<see cref="Domestication.XpFor"/>) is added. Returns the levels
        /// before and after, for the caller's level-up list.</summary>
        public static (int before, int after) GrantXp(HeroSave h, int xp)
        {
            int before = Level(h);
            h.TotalXp += Domestication.XpFor(h, xp);
            int after = Level(h);
            return (before, after);
        }

        /// <summary>GG-T3332: raises a hero to <paramref name="level"/> the way leveling would: its XP and the roster actives of that level (<see cref="TrainTo"/>). Never lowers a hero.</summary>
        public static void RaiseTo(ContentDb c, HeroSave h, int level)
        {
            int from = Level(h);
            if (from >= level) return;
            h.TotalXp = Formulas.TotalXpForLevel(level);
            TrainTo(c, h);
        }

        public static int UnlockedSlots(SaveData s)
        {
            int n = StartingSlots;
            foreach (var t in UnlockThresholds) if (s.HighestClearedStage >= t) n++;
            return Math.Min(MaxBarSlots, n);
        }

        /// <summary>The legacy campaign-index rule (no content to read entries from): everything up to the stage after the
        /// furthest cleared. The content overload answers from region entries (GG-T2607).</summary>
        public static bool IsStageUnlocked(SaveData s, int campaignIndex) => campaignIndex <= s.HighestClearedStage + 1;

        /// <summary>GG-T2607 (§34.2): the stage's region entry is open (<see cref="IsStageEntryOpen"/>); a stage in no region
        /// falls back to the campaign-index rule.</summary>
        public static bool IsStageUnlocked(ContentDb c, SaveData s, int campaignIndex)
        {
            var stages = c.CampaignStages();
            if (campaignIndex < 0 || campaignIndex >= stages.Count) return IsStageUnlocked(s, campaignIndex);
            var region = c.ThemeOf(stages[campaignIndex].Id);
            int at = region == null ? -1 : region.Entries.FindIndex(e => e != null && e.Kind == EntryKind.Stage && IdMatch.Same(e.Id, stages[campaignIndex].Id));
            return at < 0 ? IsStageUnlocked(s, campaignIndex) : IsStageEntryOpen(c, s, region, at);
        }

        // ── Entry progression (§34.2, §34.4, GG-T2607) ──
        // What is open now (SaveData.RegionReach, a frontier a checkpoint reset moves back) is kept apart from what was ever
        // cleared or seen (ClearedStages, HighestClearedStage, SeenEntries/SeenDialogues/SeenCrawls), which first-clear
        // rewards, quest credit and region unlocks read, so a reset never takes those away.

        /// <summary>An entry's key in <see cref="SaveData.SeenEntries"/> and <see cref="SaveData.RegionReach"/>: "Kind:Id".</summary>
        public static string EntryKey(EntryDef e) => e == null ? null : e.Kind + ":" + e.Id;

        /// <summary>A story beat: any entry that is not a battle stage.</summary>
        public static bool IsBeat(EntryDef e) => e != null && e.Kind != EntryKind.Stage;

        public static ThemeDef Region(ContentDb c, string regionId) =>
            regionId == null ? null : c?.Campaign?.Themes.Find(t => t != null && IdMatch.Same(t.Id, regionId));

        /// <summary>Stage ids ever cleared: <see cref="SaveData.ClearedStages"/> and every campaign stage up to
        /// <see cref="SaveData.HighestClearedStage"/>.</summary>
        public static HashSet<string> EverCleared(ContentDb c, SaveData s)
        {
            var set = new HashSet<string>(s.ClearedStages, StringComparer.OrdinalIgnoreCase);
            var all = c.CampaignStages();
            for (int i = 0; i <= s.HighestClearedStage && i < all.Count; i++) set.Add(all[i].Id);
            return set;
        }

        /// <summary>A beat ever seen: in <see cref="SaveData.SeenEntries"/>, or its dialogue or crawl already played.</summary>
        public static bool IsSeen(SaveData s, EntryDef e)
        {
            if (e == null) return false;
            if (s.SeenEntries.Contains(EntryKey(e))) return true;
            switch (e.Kind)
            {
                case EntryKind.Dialogue: return s.SeenDialogues.Contains(e.Id);
                case EntryKind.Crawl:
                    return e.Id != null && s.SeenCrawls.Contains(e.Id.StartsWith("region/", StringComparison.Ordinal) ? "region:" + e.Id.Substring(7) : "chapter:" + e.Id);
                default: return false;
            }
        }

        private static bool EverDone(SaveData s, HashSet<string> cleared, EntryDef e) =>
            e != null && (e.Kind == EntryKind.Stage ? e.Id != null && cleared.Contains(e.Id) : IsSeen(s, e));

        /// <summary>The frontier a region with no <see cref="SaveData.RegionReach"/> reads from what it ever cleared: the entry
        /// after its furthest cleared stage (0 = only the first entry open).</summary>
        public static int DerivedFrontier(ThemeDef region, HashSet<string> cleared)
        {
            for (int i = region.Entries.Count - 1; i >= 0; i--)
                if (region.Entries[i] is EntryDef e && e.Kind == EntryKind.Stage && e.Id != null && cleared.Contains(e.Id)) return i + 1;
            return 0;
        }

        /// <summary>The furthest open entry of a region (Entries.Count = every entry open): the stored reach (else
        /// <see cref="DerivedFrontier"/>), then past every beat already seen, since a seen beat opens the entry below it.</summary>
        public static int Frontier(ContentDb c, SaveData s, ThemeDef region) => Frontier(s, region, EverCleared(c, s));

        private static int Frontier(SaveData s, ThemeDef region, HashSet<string> cleared)
        {
            int f = -1;
            if (s.RegionReach.TryGetValue(region.Id, out var key))
                f = string.IsNullOrEmpty(key) ? 0 : region.Entries.FindIndex(e => EntryKey(e) == key) is int at && at >= 0 ? at + 1 : -1;
            if (f < 0) f = DerivedFrontier(region, cleared);
            while (f < region.Entries.Count && IsBeat(region.Entries[f]) && IsSeen(s, region.Entries[f])) f++;
            return f;
        }

        /// <summary>Region n+1 opens when region n's last entry is ever cleared (or, a beat, seen); trailing beats after the
        /// last stage play on the way, so its last stage cleared is enough. Ever-based: a reset never re-locks across regions
        /// (§34.4.4). The first region is always open; a region with no entries passes.</summary>
        public static bool IsRegionOpen(ContentDb c, SaveData s, ThemeDef region) => IsRegionOpen(c, s, region, EverCleared(c, s));

        private static bool IsRegionOpen(ContentDb c, SaveData s, ThemeDef region, HashSet<string> cleared)
        {
            var themes = c.CampaignRegions(); // GG-T2925: the full game storyline's chapter order
            int k = themes.IndexOf(region);
            for (int i = k - 1; i >= 0; i--)
            {
                var prev = themes[i];
                if (prev == null || prev.Entries.Count == 0) continue;
                return RegionDone(s, prev, cleared);
            }
            return true;
        }

        /// <summary>GG-T2984: the region after <paramref name="region"/> in the campaign (one with entries), or null.</summary>
        public static ThemeDef NextRegion(ContentDb c, ThemeDef region)
        {
            var themes = c?.CampaignRegions();
            int k = themes == null || region == null ? -1 : themes.IndexOf(region);
            if (k < 0) return null;
            for (int i = k + 1; i < themes.Count; i++)
                if (themes[i] != null && themes[i].Entries.Count > 0) return themes[i];
            return null;
        }

        /// <summary>GG-T2984: the region a win of <paramref name="stageId"/> opens: the next region when the stage is its
        /// region's boss (the last Stage entry), else null.</summary>
        public static ThemeDef RegionOpenedBy(ContentDb c, string stageId)
        {
            var region = stageId == null ? null : c?.ThemeOf(stageId);
            if (region == null) return null;
            var boss = region.Entries.LastOrDefault(e => e != null && e.Kind == EntryKind.Stage);
            return boss != null && IdMatch.Same(boss.Id, stageId) ? NextRegion(c, region) : null;
        }

        /// <summary>A region is done when its boss (its last Stage entry) was ever cleared, as <see cref="RegionOpenedBy"/>
        /// has it. Only a region with no stage at all goes by its last entry being seen: a chapter crawl after the boss is
        /// seen in other ways too (Test Mode marks every chapter seen, GG-T386), and must not open the next region alone.</summary>
        private static bool RegionDone(SaveData s, ThemeDef region, HashSet<string> cleared)
        {
            var list = region.Entries;
            int lastStage = list.FindLastIndex(e => e != null && e.Kind == EntryKind.Stage);
            return lastStage >= 0 ? cleared.Contains(list[lastStage].Id ?? "") : EverDone(s, cleared, list[list.Count - 1]);
        }

        /// <summary>An entry is open when its region is open and it is at or above the region's <see cref="Frontier"/>.</summary>
        public static bool IsEntryOpen(ContentDb c, SaveData s, ThemeDef region, int entry)
        {
            if (region == null || entry < 0 || entry >= region.Entries.Count) return false;
            var cleared = EverCleared(c, s);
            return IsRegionOpen(c, s, region, cleared) && entry <= Frontier(s, region, cleared);
        }

        /// <summary>The entry at <paramref name="entry"/> has been passed (-1, the region's start, always has): its region is
        /// open and the entry is above the <see cref="Frontier"/>, so the one below it is open. A camp after it can be placed or
        /// rested at, and a Battle major on the road (<see cref="RegionRoad.CanMove"/>) can be walked past.</summary>
        public static bool IsPassed(ContentDb c, SaveData s, ThemeDef region, int entry) =>
            entry == -1 || (region != null && entry >= 0 && entry < region.Entries.Count && IsRegionOpen(c, s, region) && entry < Frontier(c, s, region));

        /// <summary>A stage entry can be fought: its region is open and only beats stand between the frontier and it (they
        /// play on the way into the stage, as its ThemeStart/StageStart dialogues did before the list screen).</summary>
        public static bool IsStageEntryOpen(ContentDb c, SaveData s, ThemeDef region, int entry)
        {
            if (region == null || entry < 0 || entry >= region.Entries.Count) return false;
            var cleared = EverCleared(c, s);
            if (!IsRegionOpen(c, s, region, cleared)) return false;
            for (int i = Frontier(s, region, cleared); i < entry; i++) if (!IsBeat(region.Entries[i])) return false;
            return true;
        }

        /// <summary>Moves a region's reach forward to <paramref name="entry"/> (never back): the entries through the one after
        /// it are open.</summary>
        private static void Reach(ContentDb c, SaveData s, ThemeDef region, int entry)
        {
            if (region == null || entry < 0 || entry >= region.Entries.Count) return;
            if (Frontier(c, s, region) >= entry + 1) return;
            s.RegionReach[region.Id] = EntryKey(region.Entries[entry]);
        }

        /// <summary>A stage won (call after <see cref="SaveData.ClearedStages"/> records it): the entry below it opens.</summary>
        public static void ClearStage(ContentDb c, SaveData s, string stageId)
        {
            var region = c.ThemeOf(stageId);
            if (region == null) return;
            Reach(c, s, region, region.Entries.FindIndex(e => e != null && e.Kind == EntryKind.Stage && IdMatch.Same(e.Id, stageId)));
        }

        /// <summary>A beat played to its end: recorded ever-seen in <see cref="SaveData.SeenEntries"/>, and the entry below it opens.</summary>
        public static void MarkSeen(ContentDb c, SaveData s, string regionId, int entry)
        {
            var region = Region(c, regionId);
            if (region == null || entry < 0 || entry >= region.Entries.Count) return;
            s.SeenEntries.Add(EntryKey(region.Entries[entry]));
            Reach(c, s, region, entry);
        }

        /// <summary>A checkpoint reset (§34.4: a rest at a camp or settlement, or a wipe back to it) at
        /// <paramref name="entry"/> of <paramref name="regionId"/>: every entry after it locks again except the very next
        /// one. -1 locks all but the region's first entry. It only ever moves the frontier back, only in that region, and
        /// keeps everything ever cleared or seen. GG-T3780: never in a Prologue chapter (<see cref="Storylines.HasPreset"/>):
        /// it fights only its own stage, so the ones before it could not be won again to reopen it.</summary>
        public static void Relock(ContentDb c, SaveData s, string regionId, int entry)
        {
            if (Storylines.HasPreset(c, s.StorylineId, s.ChapterId)) return;
            var region = Region(c, regionId);
            if (region == null || entry < -1 || entry >= region.Entries.Count) return;
            if (Frontier(c, s, region) <= entry + 1) return;
            s.RegionReach[region.Id] = entry < 0 ? "" : EntryKey(region.Entries[entry]);
        }

        public static int RecommendedLevel(int campaignIndex) => campaignIndex + 1;

        /// <summary>The party's level: the average of its heroes' levels, rounded (min 1). Small and shared on
        /// purpose — anything that scales enemies to the party (Test Mode, GG-T93; the Crucible) uses this.</summary>
        public static int PartyLevel(SaveData s)
        {
            var levels = s.Party.Select(s.Hero).Where(h => h != null).Select(Level).ToList();
            return levels.Count == 0 ? 1 : Math.Max(1, (int)Math.Round(levels.Average(), MidpointRounding.AwayFromZero));
        }

        /// <summary>A stage's recommended level for this save (the floor its enemies spawn at): the party's
        /// level on a Test Mode save (GG-T93, so difficulty rises as the party levels), otherwise the
        /// stage's LevelOverride or its flattened campaign index.</summary>
        public static int StageRecommendedLevel(ContentDb c, SaveData s, StageDef stage)
        {
            if (s.TestMode) return PartyLevel(s);
            int index = c.CampaignStages().FindIndex(x => x.Id == stage.Id);
            return stage.LevelOverride ?? (index >= 0 ? RecommendedLevel(index) : 1);
        }

        public static bool CanStartNewGamePlus(ContentDb c, SaveData s)
        {
            var all = c.CampaignStages();
            return all.Count > 0 && s.HighestClearedStage >= all.Count - 1;
        }

        /// <summary>New Game+ (US-332): replay the campaign from the start with everything you own; enemies +10 levels per cycle.</summary>
        public static Result StartNewGamePlus(ContentDb c, SaveData s)
        {
            if (!CanStartNewGamePlus(c, s)) return Result.Fail(c.Ui("result/clear-the-whole-campaign-first"));
            s.NewGamePlus++;
            s.HighestClearedStage = -1;
            s.ClearedStages.Clear();
            s.RegionReach.Clear(); // GG-T2607
            s.SeenEntries.Clear();
            s.SeenCrawls.Clear();
            s.SeenDialogues.Clear(); // story beats replay with the crawls; flags (joined NPCs) carry over
            s.Flags.Remove(Story.EndingFlag);
            return Result.Success(c.Ui("result/new-game-plus", ("n", s.NewGamePlus)));
        }

        public static Unit Preview(ContentDb c, HeroSave h)
        {
            var spec = BattleFactory.SpecFor(c, h);
            var setup = new BattleSetup
            {
                Stage = new StageDef { Id = "_preview", IsTest = true, Waves = { new WaveDef() } },
                Party = { spec },
            };
            var state = BattleEngine.Create(c, setup, new List<BattleEvent>());
            return state.Units.First(u => u.IsHero);
        }

        // ── Build screen read models (GG-T48): every number here is derived from data the hero already has
        // (Known, its class, the tree content GG-T50 shipped) — none of it invents a spend ledger ahead of the
        // real one (§25.6).

        /// <summary>Proficiency-unlock passives staged by GG-T74 for GG-T52's gear gating. Granted by a tree
        /// node like any other, but GG-T52 hasn't landed yet, so nothing can unlock one through play today —
        /// <see cref="KnownProficiencies"/> simply reports whichever of these a hero's <c>Known</c> already
        /// has, ready to light up once GG-T52 wires the gate.</summary>
        public static readonly string[] ProficiencyPassiveIds =
            { "heavy_armor_proficiency", "martial_weapons_proficiency", "arcane_focus_proficiency" };

        /// <summary>Friendly names of every proficiency-unlock passive (<see cref="ProficiencyPassiveIds"/>)
        /// the hero already knows.</summary>
        public static List<string> KnownProficiencies(ContentDb c, HeroSave h) =>
            ProficiencyPassiveIds.Where(h.Known.Contains).Select(id => c.TryAbility(id)?.Name).Where(n => n != null).ToList();

        /// <summary>Weapon classes this hero can currently wield (GG-T52, gear-proficiency gating): every hero
        /// can always use <see cref="WeaponClass.Simple"/>; Martial/Arcane come from the class's own home-tree
        /// training (<see cref="ClassDef.WeaponProficiencies"/>) or from having learned that class's unlock
        /// passive (<c>martial_weapons_proficiency</c> / <c>arcane_focus_proficiency</c> — <see cref="ProficiencyPassiveIds"/>),
        /// e.g. a cleric earning Martial Weapons or a warrior earning Arcane Focus. GG-T3642: unread by the game since the
        /// weapon slot went (RESOURCE_REWORK decision 9); kept for the data and its tests.</summary>
        public static HashSet<WeaponClass> EffectiveWeaponProficiencies(ContentDb c, HeroSave h)
        {
            var cls = c.TryClass(h.ClassId);
            var set = new HashSet<WeaponClass> { WeaponClass.Simple };
            if (cls != null) foreach (var w in cls.WeaponProficiencies) set.Add(w);
            if (h.Known.Contains("martial_weapons_proficiency")) set.Add(WeaponClass.Martial);
            if (h.Known.Contains("arcane_focus_proficiency")) set.Add(WeaponClass.Arcane);
            return set;
        }

        /// <summary>Heaviest armor this hero can currently wear (GG-T52): the class's own training
        /// (<see cref="ClassDef.ArmorProficiency"/>), bumped straight to Heavy if Heavy Armor Proficiency is
        /// known — the passive's own text ("regardless of class") skips Medium on purpose, matching how
        /// Light and Medium are never gated behind any passive today.</summary>
        public static ArmorWeight EffectiveArmorProficiency(ContentDb c, HeroSave h)
        {
            var cls = c.TryClass(h.ClassId);
            var max = cls?.ArmorProficiency ?? ArmorWeight.Medium;
            if (h.Known.Contains("heavy_armor_proficiency") && max < ArmorWeight.Heavy) max = ArmorWeight.Heavy;
            return max;
        }

        /// <summary>A one-line "what this hero is" summary for the Build screen, e.g. "Knight — a tank" (GG-T1098: the talent
        /// trees are retired, so no tree investment or cross-tree flavor): the class name and its <see cref="ClassDef.Role"/>.</summary>
        public static string BuildSummary(ContentDb c, HeroSave h)
        {
            var def = c.Class(h.ClassId);
            return $"{def.Name} — {RoleWord(def.Role)}";
        }

        private static string RoleWord(string role)
        {
            switch (role)
            {
                case "Tank": return "a tank";
                case "Healer": return "a healer";
                case "Mage": return "a mage";
                case "Striker": return "a striker";
                case "Support": return "a support";
                case "Ranged": return "a ranged attacker";
                default: return "a hero";
            }
        }
    }
}
