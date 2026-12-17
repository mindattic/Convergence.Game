using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Convergence.App.Dev
{
    /// <summary>
    /// GG-T1801: a "show me X" spec (tools/scenarios/*.json, the -scenario boot flag, the automation <c>scenario</c>
    /// endpoint). Every field is optional; <see cref="ScenarioBuilder"/> fills each gap from the target.
    /// The loose fields take "auto" (or are left out) or a value: <c>level</c> a number, <c>progress</c> a count of
    /// stages cleared, "none" or a stage id, <c>gear</c> "auto"|"none", <c>caravan</c> "auto"|"none"|"max"|a level,
    /// <c>gold</c> a number.
    /// </summary>
    public sealed class ScenarioDef
    {
        /// <summary>"first-boss", "boss:N" (1-based), "boss:&lt;classId&gt;", "final-boss", "stage:&lt;id&gt;",
        /// "region:&lt;theme&gt;" or "region:&lt;theme&gt;:&lt;entry&gt;" (GG-T2635: that region's list, scrolled to the entry, a stage id
        /// or entry key, every stage before it cleared; the first stage by default), "screen:&lt;StartScreens id&gt;" (screen:region:&lt;theme&gt;
        /// is the region list as the save stands; GG-T2963: screen:settlement:&lt;id&gt; is the camped hub at that Settlement entry, every
        /// stage before it cleared), "lab:&lt;room&gt;" (GG-T3348, dev builds only: a feel lab room, docs/FEEL_LAB.md) or "camp" (the default: the hub).</summary>
        public string Target;
        public string Name;
        /// <summary>Class ids for the party; the default is the starting trio plus the story recruits due by then.</summary>
        public List<string> Party;
        public JToken Level;
        public JToken Progress;
        public JToken Gear;
        public JToken Caravan;
        public JToken Gold;
        public int? Food;
        /// <summary>GG-T2635: the party sits at camp (the caravan hub) instead of standing on the road (the default).</summary>
        public bool? Camped;
        /// <summary>GG-T2635: Camp Kits held (<see cref="Convergence.Meta.SaveData.CampKitCount"/>, capped by
        /// <see cref="Convergence.Meta.CampKits.Cap"/>); left out, the save holds what its progress earned.</summary>
        public int? CampSupplies;
        /// <summary>Mana carried on the road, in hundreds of points; each is <see cref="Convergence.Core.Battle.BattleConfig.AbilityCurrencyPointsPerCost"/>
        /// points of <see cref="Convergence.Meta.SaveData.CarriedAbilityCurrency"/> (GG-T1927).</summary>
        public int? CarriedAbilityCurrency100s;
        /// <summary>Every Camp NPC joined, so every station is open.</summary>
        public bool AllFeatures;
        /// <summary>Battle items put on a hero's bar (GG-T2076), as class id → item id → how many: each stack goes into the bag and
        /// into the hero's first empty bar slot (else its last), the way Heroes > Abilities > Items equips one, so the battle
        /// Abilities sheet lists it under Consumables.</summary>
        public Dictionary<string, Dictionary<string, int>> Consumables;
        /// <summary>Items put in the bag, unequipped (GG-T2061), as item id → how many: a drop waiting to be worn, so Camp's
        /// Heroes tab shows its New badge and Heroes › Equip compares it.</summary>
        public Dictionary<string, int> Bag;
        /// <summary>Profile settings by automation <c>setting</c> key (cutins, reducemotion, colorblind, ...): 0/1 or a value.</summary>
        public Dictionary<string, JToken> Settings;
        /// <summary>Battle targets: play every wave from the target wave on, not just the target wave.</summary>
        public bool FullStage;
        /// <summary>Battle targets: launch the real stage through StageLauncher (crawl, beats, every wave).</summary>
        public bool RealLaunch;
        /// <summary>GG-T2129: a state the target screen opens on once it is up, with no taps: "abilities:consumables", "info",
        /// "abilities:spells/fire" (see <see cref="ScenarioOpen"/> and <see cref="ScenarioLander.Openers"/>).</summary>
        public string Open;
        /// <summary>GG-T2078: an <see cref="Convergence.Meta.OnboardingStep"/> name ("Shop", "Bridge") the save stands at
        /// instead of a finished onboarding, so Camp shows that prologue step's objective line.</summary>
        public string Onboarding;
        /// <summary>GG-T2593: quests the save stands at, as quest id → "taken" (under way, nothing done), "ready" (its goal met,
        /// waiting to be handed in), "done" (handed in) or a number (progress so far), written to
        /// <see cref="Convergence.Meta.SaveData.Quests"/> so the world map shows their target and turn-in markers.</summary>
        public Dictionary<string, JToken> Quests;
        /// <summary>GG-T2758 (shots only, never shipped content): requests (<see cref="Convergence.Core.Content.RequestDef"/>)
        /// put into the in-memory ContentDb for this scenario (requests.json ships []), each standing where
        /// <see cref="ScenarioRequest.State"/> says, so the region badges, the battle callout and the results hand-over show.</summary>
        public List<ScenarioRequest> Requests;
        /// <summary>GG-T2963 (shots only, never shipped content): settlements (<see cref="Convergence.Core.Content.SettlementDef"/>)
        /// put into the in-memory ContentDb (settlements.json ships [], campaign.json lists no Settlement entry), each with its
        /// Settlement entry right after <see cref="ScenarioSettlement.After"/>; a "screen:settlement:&lt;id&gt;" target lands there.</summary>
        public List<ScenarioSettlement> Settlements;
        /// <summary>GG-T2689: Camping entries placed on region lists (<see cref="Convergence.Meta.SaveData.Camps"/>), each after
        /// an entry the party has passed.</summary>
        public List<ScenarioCamp> Camps;
        /// <summary>GG-T2689: the camp the party last rested at (placed if missing), through <see cref="Convergence.Meta.Checkpoints.Rest"/>:
        /// the region's checkpoint and the road's, the entries after it locked again; a wipe returns there.</summary>
        public ScenarioCamp Checkpoint;
        /// <summary>GG-T2689: true wounds per hero, class id → count (<see cref="Convergence.Meta.HeroSave.TrueWounds"/>).</summary>
        public Dictionary<string, int> TrueWounds;
        /// <summary>GG-T2689: Well Rested stages left (<see cref="Convergence.Meta.SaveData.WellRested"/>).</summary>
        public int? WellRested;

        public static ScenarioDef Parse(string json) =>
            JsonConvert.DeserializeObject<ScenarioDef>(json) ?? new ScenarioDef();

        /// <summary>A bare target ("first-boss", "screen:caravan") as a spec.</summary>
        public static ScenarioDef ForTarget(string target) => new ScenarioDef { Target = target };

        internal static bool IsAuto(JToken t) =>
            t == null || t.Type == JTokenType.Null || t.Type == JTokenType.String && string.Equals((string)t, "auto", System.StringComparison.OrdinalIgnoreCase);

        internal static bool IsWord(JToken t, string word) =>
            t != null && t.Type == JTokenType.String && string.Equals((string)t, word, System.StringComparison.OrdinalIgnoreCase);

        internal static int? Int(JToken t) =>
            t != null && (t.Type == JTokenType.Integer || t.Type == JTokenType.Float) ? (int?)t.Value<int>()
            : t != null && t.Type == JTokenType.String && int.TryParse((string)t, out var n) ? n : (int?)null;
    }

    /// <summary>GG-T2758: a <see cref="ScenarioDef.Requests"/> entry: the request's fields and its <see cref="State"/>,
    /// "notmet", "met", "held" (met, one of the item in the bag: the default) or "joined".</summary>
    public sealed class ScenarioRequest
    {
        public string Id, Hero, Entry, Item, Source;
        public string State;
    }

    /// <summary>GG-T2963: a <see cref="ScenarioDef.Settlements"/> entry: the settlement's id, <see cref="After"/> (the entry it
    /// follows, a stage id or entry key; keep a stage of the same region after it, since the hub finds the region through the
    /// next stage), an optional <see cref="Region"/> to search, the entry's label (<see cref="Name"/>; blank shows the id),
    /// whether it has an Inn (default true), its Talk dialogue ids, quest ids and per-station restock materials.</summary>
    public sealed class ScenarioSettlement
    {
        public string Id, Region, After, Name;
        public bool? Inn;
        public List<string> Npcs, QuestGivers;
        public Dictionary<Convergence.Core.Content.CraftStation, List<string>> Restock;
    }

    /// <summary>GG-T2689: a camp on a region's list: <see cref="Region"/> (a campaign theme id) and <see cref="After"/>, the
    /// entry it follows (a stage id or an entry key such as "Settlement:x"; blank = the region's start).</summary>
    public sealed class ScenarioCamp
    {
        public string Region, After;
    }

    /// <summary>GG-T2129: a parsed <see cref="ScenarioDef.Open"/>: the opener's name before the colon (lowercase) and the
    /// slash-separated path after it, so "abilities:spells/fire" is abilities with ["spells", "fire"].</summary>
    public sealed class ScenarioOpen
    {
        public string What;
        public List<string> Path = new List<string>();

        /// <summary>Null for a blank spec.</summary>
        public static ScenarioOpen Parse(string spec)
        {
            if (string.IsNullOrWhiteSpace(spec)) return null;
            var t = spec.Trim();
            int colon = t.IndexOf(':');
            var open = new ScenarioOpen { What = (colon < 0 ? t : t.Substring(0, colon)).Trim().ToLowerInvariant() };
            if (colon >= 0)
                foreach (var part in t.Substring(colon + 1).Split('/'))
                    if (part.Trim().Length > 0) open.Path.Add(part.Trim());
            return open;
        }
    }
}
