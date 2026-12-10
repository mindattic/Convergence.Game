using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>
    /// Which Camp stations are open, and if not, when they will be (GG-T174, bible §25.0.3). GG-T537 (owner, 2026-11-21):
    /// every station arrives on a story beat of the campaign, clearing a stage, one new system at a time, never on an
    /// incidental trigger (worn gear, money, loot). Keeper stations open when their NPC joins at that beat (a StageCleared
    /// dialogue with a JoinNpc effect, §25.0.1); the keeperless ones open on the clear of their stage, and their beat (an
    /// OpenStation effect) is the story moment. A station the save has already used never locks again, and bot-played saves
    /// see everything.
    /// </summary>
    public static class CampUnlocks
    {
        /// <summary>GG-T2741: save-flag prefix a keeperless station's OpenStation beat sets ("station:summon") when it plays
        /// from its region entry; ClearFlag can't touch it, like "npc:".</summary>
        public const string StationFlagPrefix = "station:";

        /// <summary>The OpenStation ids (<see cref="DialogueDef.Stations"/>).</summary>
        public const string Summon = "summon", Bounties = "bounties", Crucible = "crucible", Caravan = "caravan";

        /// <summary>GG-T2741: true once the station's OpenStation beat has played (its flag is set).</summary>
        public static bool StationFlag(SaveData s, string station) => s?.Flags != null && s.Flags.Contains(StationFlagPrefix + station);
        /// <summary>A save that has already graduated the whole onboarding chain: Test Mode, New Game+, or every Camp
        /// NPC already joined (the v4 migration's "they'd been using every service already" — <see
        /// cref="SaveMigrations.Migrate"/> — and the balance sim's no-story yardstick, GG-T199). Such a save never saw the
        /// milestone locks go up in the first place, so it doesn't see them now either.</summary>
        private static bool Veteran(SaveData s) => s.TestMode || s.NewGamePlus > 0 || CampNpcs.All.All(n => CampNpcs.Joined(s, n));

        public static bool NpcOpen(SaveData s, string npc) => s != null && (CampNpcs.Joined(s, npc) || s.TestMode);

        public static bool BountiesOpen(SaveData s) => s != null && (Veteran(s) || StationFlag(s, Bounties) || (s.Bounty != null && (s.Bounty.Used || s.Bounty.Taken.Count > 0 || s.Bounty.Claimed.Count > 0)));
        public static bool SummonOpen(SaveData s) => s != null && (Veteran(s) || StationFlag(s, Summon) || s.Recruits > 0);
        public static bool CrucibleOpen(SaveData s) => s != null && (Veteran(s) || StationFlag(s, Crucible) || (s.Crucible?.Runs ?? 0) > 0);
        // GG-T432: a facility level is bought at its own station, so building one doesn't open the Caravan row early.
        public static bool CaravanOpen(SaveData s) => s != null && (Veteran(s) || StationFlag(s, Caravan) || (s.Caravan?.Where(kv => !Facilities.IsFacilityId(kv.Key)).Sum(kv => kv.Value) ?? 0) > 0);
        /// <summary>GG-T537: the Diamond Store's Camp row opens with the Summon Circle (a Diamond's first use is a summon), or
        /// once the save has bought anything with real money. A paywall prompt short of Diamonds still offers the store.</summary>
        public static bool DiamondStoreOpen(SaveData s) => s != null && (SummonOpen(s) || (s.Purchases?.Granted?.Count ?? 0) > 0
            || (DiamondExchange.WalletOf(s)?.Granted?.Count ?? 0) > 0); // GG-T702: purchases are booked in the account wallet now

        /// <summary>The Blacksmith's Forge, Upgrade and Salvage tabs (GG-T175, §25.0.4). He joins to mend worn gear, so
        /// Repair is his only tab at first; the workshop opens a step later in the onboarding chain — once the Alchemist
        /// has joined (GG-T177 hands it the first forge). Old saves joined everyone (v4 migration), so they keep it.</summary>
        public static bool SmithWorkshopOpen(SaveData s) => s != null && (Veteran(s) || CampNpcs.Joined(s, CampNpcs.Alchemist));

        /// <summary>The locked workshop tab's hint: "Opens when the Alchemist joins at &lt;entry name&gt;" (GG-T2741: the
        /// region entry her join beat plays from), or ", after &lt;stage&gt;" for an unlisted beat.</summary>
        public static string SmithWorkshopHint(ContentDb c)
        {
            var beat = JoinBeat(c, CampNpcs.Alchemist);
            var entry = EntryName(c, beat);
            if (entry != null) return "Opens when the Alchemist joins at " + entry;
            var stage = c?.TryStage(beat?.Trigger.Id);
            return "Opens when the Alchemist joins" + (stage != null ? ", after " + stage.Name : "");
        }

        /// <summary>GG-T2741: the beat that opens a keeperless station (a vendor beat with its OpenStation effect), or null.</summary>
        public static DialogueDef StationBeat(ContentDb c, string station) =>
            c?.DialogueOrder.FirstOrDefault(d => DialogueRunner.IsVendorBeat(d) && d.AllEffects().Any(e => e?.Type == DialogueEffectType.OpenStation && e.Id == station));

        /// <summary>GG-T2741: the name of the region entry a listed beat plays from (the entry's Name, else the dialogue's
        /// Title), or null when no region lists it.</summary>
        public static string EntryName(ContentDb c, DialogueDef d)
        {
            if (c == null || d?.Id == null || !DialogueRunner.ListedBeats(c).TryGetValue(d.Id, out var at)) return null;
            return at.region.Entries[at.index].Name ?? d.Title ?? d.Id;
        }

        /// <summary>GG-T2741: "Opens at &lt;entry name&gt;": the region entry whose beat opens the station (or "Opens after
        /// &lt;stage&gt;" for an unlisted beat).</summary>
        public static string StationHint(ContentDb c, string station)
        {
            var beat = StationBeat(c, station);
            var entry = EntryName(c, beat);
            if (entry != null) return "Opens at " + entry;
            var stage = c?.TryStage(beat?.Trigger.Id);
            return stage != null ? "Opens after " + stage.Name : "Opens later on the road";
        }

        /// <summary>GG-T2741: how many campaign stages stand above the entry that opens <paramref name="station"/> (all of
        /// them when no region lists it), e.g. for a dev scenario that wants every station open.</summary>
        public static int StagesBeforeStation(ContentDb c, string station)
        {
            var beat = StationBeat(c, station);
            var stages = c.CampaignStages();
            if (beat?.Id == null || !DialogueRunner.ListedBeats(c).TryGetValue(beat.Id, out var at)) return stages.Count;
            int n = 0;
            foreach (var t in c.Campaign.Themes)
            {
                if (t == null) continue;
                if (t == at.region) return n + t.Entries.Take(at.index).Count(e => e != null && e.Kind == EntryKind.Stage && c.TryStage(e.Id) != null);
                n += t.Stages.Count(id => c.TryStage(id) != null);
            }
            return n;
        }

        /// <summary>GG-T2741: true once the save is past the region entry that lists <paramref name="d"/>: the beat has been
        /// seen, or some campaign stage after the entry (later in its region, or in a later region) was ever cleared. False
        /// for a beat no region lists.</summary>
        public static bool PastEntry(ContentDb c, SaveData s, DialogueDef d)
        {
            if (c == null || s == null || d?.Id == null || !DialogueRunner.ListedBeats(c).TryGetValue(d.Id, out var at)) return false;
            if (s.SeenDialogues != null && s.SeenDialogues.Contains(d.Id)) return true;
            var stages = c.CampaignStages();
            bool Cleared(string id)
            {
                if (id == null) return false;
                if (s.ClearedStages != null && s.ClearedStages.Contains(id)) return true;
                int i = stages.FindIndex(st => string.Equals(st.Id, id, System.StringComparison.OrdinalIgnoreCase));
                return i >= 0 && i <= s.HighestClearedStage;
            }
            bool after = false;
            foreach (var t in c.Campaign.Themes)
            {
                if (t == null) continue;
                for (int i = 0; i < t.Entries.Count; i++)
                {
                    if (t == at.region && i == at.index) { after = true; continue; }
                    var e = t.Entries[i];
                    if (after && e != null && e.Kind == EntryKind.Stage && Cleared(e.Id)) return true;
                }
            }
            return false;
        }

        /// <summary>"Opens after &lt;stage&gt;": the stage whose clear opens a keeperless station.</summary>
        public static string MilestoneHint(ContentDb c, int clears)
        {
            var stages = c.CampaignStages();
            if (clears <= 0 || stages.Count == 0) return "";
            return "Opens after " + stages[System.Math.Min(clears, stages.Count) - 1].Name;
        }

        /// <summary>A keeperless station's Camp row name ("summon" → "Summon Circle").</summary>
        public static string StationName(string station)
        {
            switch (station)
            {
                case Summon: return "Summon Circle";
                case Bounties: return "Bounties";
                case Crucible: return "Crucible";
                case Caravan: return "Caravan";
                default: return DialogueRunner.Npc(station);
            }
        }

        /// <summary>GG-T537: the story beat that recruits <paramref name="npc"/> (a StageCleared dialogue with its JoinNpc), or null.</summary>
        public static DialogueDef JoinBeat(ContentDb c, string npc) =>
            c?.DialogueOrder.FirstOrDefault(d => DialogueRunner.IsVendorBeat(d) && d.AllEffects().Any(e => e?.Type == DialogueEffectType.JoinNpc && e.Id == npc));

        /// <summary>GG-T2210 (§25.0.1.2): the keepers already there when the Commander wakes, from the JoinNpc effects of the
        /// Prologue Wake beat (the Merchant).</summary>
        public static List<string> WakeNpcs(ContentDb c) =>
            c?.DialogueOrder.Where(DialogueRunner.IsWakeBeat).SelectMany(d => d.AllEffects())
                .Where(e => e?.Type == DialogueEffectType.JoinNpc && e.Id != null).Select(e => e.Id).Distinct().ToList() ?? new List<string>();

        /// <summary>GG-T2210: joins the keepers who are there at the wake, whether or not the wake scene played, so a skipped
        /// scene never keeps the Merchant shut. Idempotent.</summary>
        public static void Wake(ContentDb c, SaveData s)
        {
            if (s == null) return;
            s.Flags ??= new HashSet<string>();
            foreach (var npc in WakeNpcs(c)) s.Flags.Add(ContentLoader.NpcFlagPrefix + npc);
        }

        /// <summary>The stage whose clear brings <paramref name="npc"/> (its join beat's stage), or null.</summary>
        public static string JoinStage(ContentDb c, string npc) => JoinBeat(c, npc)?.Trigger.Id;

        /// <summary>"Joins at &lt;entry name&gt;" (GG-T2741: the region entry the keeper's join beat plays from), or "Joins
        /// after The Tithe Moors III" for an unlisted beat: read from the story beat whose JoinNpc recruits this keeper, so
        /// the hint follows the content.</summary>
        public static string JoinHint(ContentDb c, string npc)
        {
            var entry = EntryName(c, JoinBeat(c, npc));
            if (entry != null) return "Joins at " + entry;
            var stage = c.TryStage(JoinStage(c, npc));
            return stage == null ? "Joins later on the road" : "Joins after " + stage.Name;
        }

        /// <summary>GG-T537, the results screen's unlock lines: who joins and what opens at Camp because of this clear of
        /// <paramref name="stageId"/> ("Blacksmith joins the caravan", "Summon Circle opens at Camp"), from the vendor beats
        /// on that stage the save hasn't played yet. None for a bot-played save, which never sees the locks.</summary>
        public static List<string> Arrivals(ContentDb c, SaveData s, string stageId)
        {
            var list = new List<string>();
            if (c == null || s == null || stageId == null || Veteran(s)) return list;
            foreach (var d in c.DialogueOrder)
            {
                // GG-T2741: a beat a region lists plays from its own entry, not on this clear.
                if (!DialogueRunner.IsVendorBeat(d) || s.SeenDialogues.Contains(d.Id) || EntryName(c, d) != null
                    || !string.Equals(d.Trigger.Id, stageId, System.StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var e in d.AllEffects().Where(e => e != null).GroupBy(e => (e.Type, e.Id)).Select(g => g.First()))
                {
                    if (e.Type == DialogueEffectType.JoinNpc && !CampNpcs.Joined(s, e.Id)) list.Add($"{DialogueRunner.Npc(e.Id)} joins the caravan");
                    else if (e.Type == DialogueEffectType.OpenStation) list.Add($"{StationName(e.Id)} opens at Camp");
                }
            }
            return list;
        }
    }
}
