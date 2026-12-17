using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;

namespace Convergence.App.Dev
{
    public enum ScenarioKind { Battle, Screen, Camp, Lab }

    /// <summary>Where a scenario lands: a battle (a stage, from one wave), a screen, Camp (on the road) or (GG-T3348, dev
    /// builds only) a feel lab room.</summary>
    public sealed class ScenarioTarget
    {
        public ScenarioKind Kind;
        /// <summary>The battle's stage, or for Screen/Camp the next stage to play (null past the campaign's end).</summary>
        public string StageId;
        /// <summary>Campaign index of <see cref="StageId"/>: the number of stages cleared before it.</summary>
        public int StageIndex;
        public int Wave;
        public bool IsBoss;
        /// <summary>GG-T2145: the stage is a Prologue or Tutorial drill, which sits outside the campaign's stage list
        /// (<see cref="StageIndex"/> is 0: no campaign stage is cleared before it).</summary>
        public bool Drill;
        public string BossClass;
        public string Screen;
        /// <summary>GG-T2635: a region list target's region and the entry key it opens scrolled to (Screen "region:&lt;theme&gt;").</summary>
        public string Region, Entry;
        /// <summary>GG-T2963: a settlement target's settlements.json id (Screen "settlement:&lt;id&gt;"): the party arrives there
        /// (<see cref="Checkpoints.Arrive"/>), camped, and lands on the hub showing its camp-settlement section.</summary>
        public string Settlement;
        /// <summary>GG-T3348: a lab target's room (<c>lab:&lt;room&gt;</c>, <see cref="LabRooms"/>); dev builds and the editor only.</summary>
        public string Lab;
    }

    /// <summary>What <see cref="ScenarioBuilder.Build"/> made: the save and how each gap was filled.</summary>
    public sealed class ScenarioResult
    {
        public SaveData Save;
        public ScenarioTarget Target;
        public int Level;
        public List<string> Story = new List<string>();
        public Dictionary<string, List<string>> Gear = new Dictionary<string, List<string>>();

        public object Summary(ContentDb c) => new
        {
            target = new { kind = Target.Kind.ToString(), stage = Target.StageId, stageIndex = Target.StageIndex, wave = Target.Wave, boss = Target.BossClass, screen = Target.Screen, region = Target.Region, entry = Target.Entry, lab = Target.Lab },
            level = Level,
            party = Save.Party.Select(id => new { hero = id, level = Progression.Level(Save.Hero(id)) }).ToList(),
            reserve = Save.Roster.Where(h => !Save.Party.Contains(h.ClassId)).Select(h => h.ClassId).ToList(),
            gear = Gear,
            consumables = Save.Party.ToDictionary(id => id, id => Save.Hero(id).Bar.Where(e => e != null && e.StartsWith("item:")).Select(e => e.Substring(5)).ToList()),
            cleared = Save.ClearedStages.Count,
            highestCleared = Save.HighestClearedStage,
            story = Story,
            caravan = Save.Caravan,
            caravanOpen = CampUnlocks.CaravanOpen(Save),
            gold = Save.Gold,
            food = Save.Food,
            camped = Save.Camped,
            campSupplies = CampKits.Count(Save),
            carriedAbilityCurrency = Save.CarriedAbilityCurrency,
            checkpoints = Save.RegionCheckpoint, // GG-T2689
            trueWounds = Save.Roster.Where(h => h.TrueWounds > 0).ToDictionary(h => h.ClassId, h => h.TrueWounds),
            wellRested = Save.WellRested,
        };
    }

    /// <summary>
    /// GG-T1801: turns a <see cref="ScenarioDef"/> into a coherent save at its target, filling every gap the way real
    /// play would have: the starting party plus the story recruits due by then, levels at the target's recommended level
    /// (+1 for a boss) with the skill points and veteran moves that come with them, every stage before the target cleared
    /// and its story beats played headlessly, the best shop gear per slot, and the caravan scaled with progress.
    /// </summary>
    public static class ScenarioBuilder
    {
        public const string SaveName = "Scenario";
        /// <summary>Gold a save carries per stage cleared on "auto", on top of <see cref="Progression.StartingGold"/>.</summary>
        public const int GoldPerClear = 150;

        /// <summary>Bosses in campaign order: each campaign stage wave with a rule-breaking spawn, as (stage index, wave, class).</summary>
        public static List<(int index, int wave, string cls)> Bosses(ContentDb c)
        {
            var list = new List<(int, int, string)>();
            var stages = c.CampaignStages();
            for (int i = 0; i < stages.Count; i++)
                for (int w = 0; w < stages[i].Waves.Count; w++)
                    if (stages[i].Waves[w].Enemies.FirstOrDefault(e => e.RuleBreak != RuleBreak.None) is SpawnDef sp)
                        list.Add((i, w, sp.Class));
            return list;
        }

        private static bool BossLike(ContentDb c, SpawnDef sp)
        {
            if (sp.RuleBreak != RuleBreak.None) return true;
            var d = c.TryClass(sp.Class);
            return d != null && (d.HasTag("Boss") || (d.BossPhases != null && d.BossPhases.Count > 0));
        }

        /// <summary>The wave a stage's boss stands in: the last wave with a boss-like spawn, else the last wave.</summary>
        private static int BossWave(ContentDb c, StageDef st, out string cls)
        {
            cls = null;
            for (int w = st.Waves.Count - 1; w >= 0; w--)
                if (st.Waves[w].Enemies.FirstOrDefault(e => BossLike(c, e)) is SpawnDef sp) { cls = sp.Class; return w; }
            return Math.Max(0, st.Waves.Count - 1);
        }

        /// <summary>GG-T2145: the Prologue or Tutorial drill named <paramref name="id"/>, or null.</summary>
        public static StageDef DrillStage(ContentDb c, string id)
        {
            var stage = c.TryStage(id);
            return stage != null && Drills.IsDrill(stage) && Drills.OrderOf(c, stage.Id).Exists(x => string.Equals(x, stage.Id, StringComparison.OrdinalIgnoreCase)) ? stage : null;
        }

        /// <summary>Resolves a target string against content. Throws ArgumentException on one that names nothing.</summary>
        public static ScenarioTarget Resolve(ContentDb c, string target)
        {
            var stages = c.CampaignStages();
            string t = string.IsNullOrWhiteSpace(target) ? "camp" : target.Trim();
            int colon = t.IndexOf(':');
            string head = (colon < 0 ? t : t.Substring(0, colon)).ToLowerInvariant();
            string arg = colon < 0 ? null : t.Substring(colon + 1).Trim();
            var bosses = Bosses(c);

            ScenarioTarget Boss((int index, int wave, string cls) b) =>
                new ScenarioTarget { Kind = ScenarioKind.Battle, StageId = stages[b.index].Id, StageIndex = b.index, Wave = b.wave, IsBoss = true, BossClass = b.cls };
            ScenarioTarget Camp(int index) => new ScenarioTarget
            {
                Kind = ScenarioKind.Camp, StageIndex = Math.Max(0, Math.Min(index, stages.Count)),
                StageId = index >= 0 && index < stages.Count ? stages[index].Id : null,
            };

            switch (head)
            {
                case "first-boss":
                    if (bosses.Count == 0) throw new ArgumentException("no campaign stage has a rule-breaking boss");
                    return Boss(bosses[0]);
                case "boss" when arg != null && int.TryParse(arg, out int n):
                    if (n < 1 || n > bosses.Count) throw new ArgumentException($"boss:{n} — there are {bosses.Count} bosses");
                    return Boss(bosses[n - 1]);
                case "boss" when arg != null:
                {
                    var b = bosses.FirstOrDefault(x => string.Equals(x.cls, arg, StringComparison.OrdinalIgnoreCase));
                    if (b.cls != null) return Boss(b);
                    for (int i = 0; i < stages.Count; i++)
                        for (int w = 0; w < stages[i].Waves.Count; w++)
                            if (stages[i].Waves[w].Enemies.FirstOrDefault(e => string.Equals(e.Class, arg, StringComparison.OrdinalIgnoreCase) && BossLike(c, e)) is SpawnDef sp)
                                return Boss((i, w, sp.Class));
                    throw new ArgumentException($"no campaign boss '{arg}'");
                }
                case "final-boss":
                {
                    var id = global::Convergence.Meta.Story.EndingStage(c);
                    int i = stages.FindIndex(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
                    if (i < 0) throw new ArgumentException("the full game storyline names no ending stage");
                    int w = BossWave(c, stages[i], out var cls);
                    return new ScenarioTarget { Kind = ScenarioKind.Battle, StageId = stages[i].Id, StageIndex = i, Wave = w, IsBoss = true, BossClass = cls };
                }
                case "stage":
                {
                    int i = stages.FindIndex(x => string.Equals(x.Id, arg, StringComparison.OrdinalIgnoreCase));
                    if (i < 0 && DrillStage(c, arg) is StageDef drill)
                        return new ScenarioTarget { Kind = ScenarioKind.Battle, StageId = drill.Id, StageIndex = 0, Drill = true };
                    if (i < 0) throw new ArgumentException($"no campaign or drill stage '{arg}'");
                    return new ScenarioTarget { Kind = ScenarioKind.Battle, StageId = stages[i].Id, StageIndex = i };
                }
                case "region":
                {
                    // GG-T2635: "region:<theme>[:<entry>]" - the region's list scrolled to the entry (a stage id or an entry
                    // key, Kind:Id), every campaign stage before it cleared; no entry is the region's first stage.
                    int sep = arg?.IndexOf(':') ?? -1;
                    string rid = sep < 0 ? arg : arg.Substring(0, sep), entry = sep < 0 ? null : arg.Substring(sep + 1).Trim();
                    var theme = c.Campaign.Themes.FirstOrDefault(x => string.Equals(x.Id, rid, StringComparison.OrdinalIgnoreCase) && x.Stages.Count > 0);
                    if (theme == null) throw new ArgumentException($"no campaign region '{rid}'");
                    int at = string.IsNullOrEmpty(entry) ? theme.Entries.FindIndex(e => e != null && e.Kind == EntryKind.Stage)
                        : theme.Entries.FindIndex(e => e != null && (string.Equals(Progression.EntryKey(e), entry, StringComparison.OrdinalIgnoreCase)
                            || string.Equals(e.Id, entry, StringComparison.OrdinalIgnoreCase)));
                    if (at < 0) throw new ArgumentException(string.IsNullOrEmpty(entry) ? $"region '{theme.Id}' lists no stage" : $"region '{theme.Id}' has no entry '{entry}'");
                    // The stage the entry stands at: itself, else the next stage entry after it, else the region's last.
                    string stage = theme.Entries.Skip(at).FirstOrDefault(e => e != null && e.Kind == EntryKind.Stage)?.Id ?? theme.Stages.Last();
                    var camp = Camp(stages.FindIndex(x => string.Equals(x.Id, stage, StringComparison.OrdinalIgnoreCase)));
                    camp.Kind = ScenarioKind.Screen;
                    camp.Region = theme.Id;
                    camp.Entry = Progression.EntryKey(theme.Entries[at]);
                    camp.Screen = "region:" + theme.Id;
                    return camp;
                }
                case "screen" when arg != null && arg.StartsWith("settlement:", StringComparison.OrdinalIgnoreCase):
                {
                    // GG-T2963: "screen:settlement:<id>" - every campaign stage before the region's Settlement entry cleared,
                    // the party arrived there, camped. HubScreen.SettlementHere finds the region through RegionScreen.NextRegion,
                    // so the next stage must stand after the settlement in the same region.
                    string sid = arg.Substring("settlement:".Length).Trim();
                    var (theme, at) = FindSettlement(c, sid);
                    if (theme == null) throw new ArgumentException($"no region lists the settlement '{sid}' (add it with the settlements field)");
                    string stage = theme.Entries.Skip(at + 1).FirstOrDefault(e => e != null && e.Kind == EntryKind.Stage)?.Id
                        ?? throw new ArgumentException($"settlement '{sid}' has no stage after it in region '{theme.Id}' (place it before one)");
                    var camp = Camp(stages.FindIndex(x => string.Equals(x.Id, stage, StringComparison.OrdinalIgnoreCase)));
                    camp.Kind = ScenarioKind.Screen;
                    camp.Region = theme.Id;
                    camp.Entry = Progression.EntryKey(theme.Entries[at]);
                    camp.Screen = "settlement:" + theme.Entries[at].Id;
                    camp.Settlement = theme.Entries[at].Id;
                    return camp;
                }
                case "screen":
                {
                    var camp = Camp(CampUnlocks.StagesBeforeStation(c, CampUnlocks.Caravan));
                    camp.Kind = ScenarioKind.Screen;
                    camp.Screen = arg;
                    return camp;
                }
                case "camp":
                    return Camp(CampUnlocks.StagesBeforeStation(c, CampUnlocks.Caravan));
                case "lab":
                {
                    // GG-T3348: "lab:<room>" - a feel lab room (docs/FEEL_LAB.md) over a camp-standing save; dev builds only.
#if CONVERGENCE_DEV || UNITY_EDITOR
                    string room = string.IsNullOrWhiteSpace(arg) ? "empty" : arg.Trim();
                    if (!LabRooms.Has(room)) throw new ArgumentException($"no lab room '{room}' (one of {LabRooms.Names})");
                    var lab = Camp(CampUnlocks.StagesBeforeStation(c, CampUnlocks.Caravan));
                    lab.Kind = ScenarioKind.Lab;
                    lab.Lab = room.ToLowerInvariant();
                    lab.Screen = "lab:" + lab.Lab;
                    return lab;
#else
                    throw new ArgumentException("lab rooms exist in dev builds only");
#endif
                }
                default:
                    throw new ArgumentException($"unknown scenario target '{target}'");
            }
        }

        public static ScenarioResult Build(ContentDb c, ScenarioDef def)
        {
            def = def ?? new ScenarioDef();
            SetSettlements(c, def.Settlements); // GG-T2963: before Resolve, so a settlement target finds its entry
            var target = Resolve(c, def.Target);
            var stages = c.CampaignStages();

            // Progress overrides where Camp/Screen targets stand (a battle target always clears exactly what precedes it).
            int cleared = target.StageIndex;
            if (target.Kind != ScenarioKind.Battle && target.Settlement == null && !ScenarioDef.IsAuto(def.Progress))
            {
                if (ScenarioDef.IsWord(def.Progress, "none")) cleared = 0;
                else if (ScenarioDef.Int(def.Progress) is int n) cleared = n;
                else
                {
                    int i = stages.FindIndex(x => string.Equals(x.Id, (string)def.Progress, StringComparison.OrdinalIgnoreCase));
                    if (i < 0) throw new ArgumentException($"progress: no campaign stage '{def.Progress}'");
                    cleared = i;
                }
                cleared = Math.Max(0, Math.Min(cleared, stages.Count));
                target.StageIndex = cleared;
                target.StageId = cleared < stages.Count ? stages[cleared].Id : null;
            }

            var party = def.Party != null && def.Party.Count > 0 ? def.Party : (IReadOnlyList<string>)Progression.StartingRoster;
            foreach (var id in party)
                if (c.TryClass(id) == null) throw new ArgumentException($"party: unknown class '{id}'");
            var s = Progression.NewGame(c, string.IsNullOrWhiteSpace(def.Name) ? SaveName : def.Name, party.Take(Progression.MaxPartySize).ToList());
            foreach (var id in party.Skip(Progression.MaxPartySize)) Summon.Join(c, s, id);

            // TestLoop.NewSave's recipe, minus TestMode (this save sees story) and the up-front NPCs (the beats bring them).
            s.TutorialDone = true;
            if (target.Drill) ClearDrillsBefore(c, s, target.StageId);
            else Drills.MarkAllCleared(c, s);
            Onboarding.Finish(s);
            if (def.AllFeatures) CampNpcs.JoinAll(s);

            for (int i = 0; i < cleared; i++) { s.ClearedStages.Add(stages[i].Id); BestiaryRegions.RecordStage(s, stages[i]); }
            s.HighestClearedStage = cleared - 1;

            if (target.Drill && c.Stage(target.StageId).PartySize is int fielded && s.Party.Count > fielded) s.Party.RemoveRange(fielded, s.Party.Count - fielded);

            var result = new ScenarioResult { Save = s, Target = target };
            var nextStage = target.StageId != null ? c.Stage(target.StageId) : stages.LastOrDefault();
            int level = ScenarioDef.Int(def.Level)
                ?? (nextStage == null || target.Drill ? 1 : Progression.StageRecommendedLevel(c, s, nextStage) + (target.IsBoss ? 1 : 0));
            result.Level = level = Math.Max(1, level);

            foreach (var h in s.Roster) Progression.RaiseTo(c, h, level);
            if (nextStage != null && !target.Drill) result.Story = DialogueRunner.PlayPendingBeatsHeadless(c, s, nextStage.Id);
            foreach (var h in s.Roster) { Progression.RaiseTo(c, h, level); h.VariantPending = false; }

            for (var ch = Story.ChapterDue(c, s); ch != null; ch = Story.ChapterDue(c, s)) Story.MarkChapterSeen(c, s, ch);
            var themeIndex = c.Campaign.Themes.FindIndex(th => nextStage != null && th.Stages.Contains(nextStage.Id));
            for (int i = 0; i <= themeIndex; i++)
                if (c.Campaign.Themes[i].HasCrawl) Story.MarkRegionSeen(s, c.Campaign.Themes[i]);

            s.Gold = ScenarioDef.Int(def.Gold) ?? Progression.StartingGold + GoldPerClear * cleared;
            if (!ScenarioDef.IsWord(def.Gear, "none")) EquipBest(c, s, result);
            EquipConsumables(c, s, def.Consumables);
            if (def.Bag != null)
                foreach (var kv in def.Bag)
                    s.AddItem((c.TryItem(kv.Key) ?? throw new ArgumentException($"bag: unknown item '{kv.Key}'")).Id, Math.Max(1, kv.Value));
            FillCaravan(c, s, def.Caravan, cleared, stages.Count);

            if (def.Food is int food) s.Food = Math.Max(0, food);
            SetCamps(c, s, def.Camps, def.Checkpoint);
            if (target.Settlement != null)
            {
                // GG-T2963: the party reaches the settlement and rests there (camped, its checkpoint, its restocks in).
                var (theme, at) = FindSettlement(c, target.Settlement);
                var r = Checkpoints.Arrive(c, s, theme.Id, at);
                if (!r.Ok) throw new ArgumentException($"settlement '{target.Settlement}': {r.Message}");
            }
            else if (!(def.Camped ?? false))
            {
                TravelRules.SetOut(s);
                s.CarriedAbilityCurrency = Math.Max(0, def.CarriedAbilityCurrency100s ?? 0) * BattleConfig.AbilityCurrencyPointsPerCost;
            }
            else TravelRules.MakeCamp(s);
            if (def.CampSupplies is int kits) s.CampKitCount = Math.Max(0, Math.Min(CampKits.Cap, kits));
            if (def.WellRested is int rested) s.WellRested = Math.Max(0, rested);
            if (def.TrueWounds != null)
                foreach (var kv in def.TrueWounds)
                    (s.Hero(kv.Key) ?? throw new ArgumentException($"trueWounds: '{kv.Key}' is not in the roster")).TrueWounds =
                        Math.Max(0, Math.Min(TrueWoundRules.MaxCount, kv.Value));
            if (!string.IsNullOrWhiteSpace(def.Onboarding))
            {
                if (!Enum.TryParse(def.Onboarding.Trim(), true, out OnboardingStep step) || !Enum.IsDefined(typeof(OnboardingStep), step))
                    throw new ArgumentException($"onboarding: unknown step '{def.Onboarding}'");
                s.Onboarding ??= new OnboardingSave();
                s.Onboarding.Step = step; // GG-T2078: mid-prologue, so Camp's objective line shows that step's
                s.Onboarding.Drill = 0;
            }
            SetQuests(c, s, def.Quests);
            SetRequests(c, s, def.Requests);
            // GG-T2415: the seeded progress is the save's past, not a discovery: its Codex entries are unlocked and read, so
            // the first look or battle doesn't toast "122 new Codex entries".
            Codex.Sync(c, s);
            (s.CodexRead ??= new HashSet<string>()).UnionWith(s.Codex);
            return result;
        }

        /// <summary>GG-T2145: every drill ahead of <paramref name="stageId"/> in its own list (Prologue or Tutorial) is cleared,
        /// as a player standing at it would have.</summary>
        private static void ClearDrillsBefore(ContentDb c, SaveData s, string stageId)
        {
            s.ClearedDrills ??= new HashSet<string>();
            var order = Drills.OrderOf(c, stageId);
            foreach (var id in order.Take(order.FindIndex(x => string.Equals(x, stageId, StringComparison.OrdinalIgnoreCase)))) s.ClearedDrills.Add(id);
        }

        private static readonly EquipmentSlot[] GearSlots = Equipment.AllSlots;

        /// <summary>The weapon family a class is trained in (Martial, Arcane), or Simple for a class trained in neither.</summary>
        public static WeaponClass WeaponFamily(ContentDb c, HeroSave h) =>
            c.TryClass(h.ClassId)?.WeaponProficiencies.Where(w => w != WeaponClass.Simple).DefaultIfEmpty(WeaponClass.Simple).First() ?? WeaponClass.Simple;

        /// <summary>Per party hero and slot, the dearest piece on this save's shelf (the stock tiers its progress has
        /// opened) that the hero can wear, bought and equipped; the weapon of the hero's own family first.</summary>
        private static void EquipBest(ContentDb c, SaveData s, ScenarioResult result)
        {
            var shelf = Shop.Stock(c, s).Where(i => i.Type == ItemType.Equipment).ToList();
            foreach (var h in s.Party.Select(s.Hero).Where(h => h != null && !h.Domesticated))
            {
                var worn = new List<string>();
                foreach (var slot in GearSlots)
                {
                    var fits = shelf.Where(i => Equipment.Fits(c, h, i, slot)).ToList();
                    if (slot == EquipmentSlot.Weapon)
                    {
                        var own = WeaponFamily(c, h);
                        var family = fits.Where(i => i.WeaponClass == own).ToList();
                        if (family.Count > 0) fits = family;
                    }
                    var best = fits.OrderByDescending(i => i.BaseCost).ThenByDescending(i => i.Rarity).FirstOrDefault();
                    if (best == null) continue;
                    s.AddItem(best.Id, 1);
                    if (Equipment.Equip(c, s, h, slot, best.Id).Ok) worn.Add(best.Id);
                    else s.AddItem(best.Id, -1);
                }
                result.Gear[h.ClassId] = worn;
            }
        }

        /// <summary>Each hero's battle items (<see cref="ScenarioDef.Consumables"/>): the stack into the bag, then onto the bar
        /// through <see cref="Abilities.Assign"/>, in the first empty unlocked slot or else the last unlocked one.</summary>
        private static void EquipConsumables(ContentDb c, SaveData s, Dictionary<string, Dictionary<string, int>> spec)
        {
            if (spec == null) return;
            int unlocked = Progression.UnlockedSlots(s);
            foreach (var kv in spec)
            {
                var h = s.Hero(kv.Key) ?? throw new ArgumentException($"consumables: '{kv.Key}' is not in the roster");
                foreach (var stack in kv.Value ?? new Dictionary<string, int>())
                {
                    var item = c.TryItem(stack.Key);
                    if (item == null || item.Type != ItemType.Consumable) throw new ArgumentException($"consumables: '{stack.Key}' is not a battle item");
                    s.AddItem(item.Id, Math.Max(1, stack.Value));
                    int free = h.Bar.IndexOf(null);
                    int slot = free >= 0 && free < unlocked ? free : unlocked - 1;
                    var r = Abilities.Assign(c, s, h, slot, "item:" + item.Id);
                    if (!r.Ok) throw new ArgumentException($"consumables: {kv.Key} can't carry {item.Id}: {r.Message}");
                }
            }
        }

        /// <summary>"auto": once the Caravan is open, each upgrade at the share of its levels that the share of the campaign
        /// cleared would have paid for; "max" every level; a number that level each; "none" nothing.</summary>
        /// <summary>GG-T2758 (shots only): <see cref="ScenarioDef.Requests"/> into the in-memory ContentDb (replacing one with the
        /// same id) and the save: "met" meets the hero, "held" (the default) also puts one of the item in the bag, "joined"
        /// marks it done; "notmet" leaves the save alone.</summary>
        private static void SetRequests(ContentDb c, SaveData s, List<ScenarioRequest> requests)
        {
            if (requests == null) return;
            foreach (var sr in requests)
            {
                if (sr == null) continue;
                if (c.TryClass(sr.Hero)?.Team != Team.Hero) throw new ArgumentException($"requests: '{sr.Hero}' is not a hero class");
                var item = c.TryItem(sr.Item) ?? throw new ArgumentException($"requests: unknown item '{sr.Item}'");
                var r = new RequestDef { Id = string.IsNullOrWhiteSpace(sr.Id) ? "scenario-" + sr.Hero : sr.Id, Hero = sr.Hero, Entry = sr.Entry, Item = item.Id, Source = sr.Source };
                c.Requests.RemoveAll(x => string.Equals(x?.Id, r.Id, StringComparison.OrdinalIgnoreCase));
                c.Requests.Add(r);
                var state = string.IsNullOrWhiteSpace(sr.State) ? "held" : sr.State.Trim().ToLowerInvariant();
                if (state == "notmet") continue;
                if (state != "met" && state != "held" && state != "joined")
                    throw new ArgumentException($"requests: '{r.Id}' wants notmet, met, held or joined, not '{sr.State}'");
                Requests.Meet(s, r);
                if (state == "held" && s.Count(r.Item) == 0) s.AddItem(r.Item, 1);
                if (state == "joined") s.Requests[r.Id].Joined = true;
            }
        }

        /// <summary>GG-T2963: the region listing Settlement entry <paramref name="id"/> and the entry's index, else (null, -1).</summary>
        private static (ThemeDef theme, int at) FindSettlement(ContentDb c, string id)
        {
            foreach (var t in c.Campaign.Themes)
            {
                int at = t == null ? -1 : t.Entries.FindIndex(e => e != null && e.Kind == EntryKind.Settlement && string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));
                if (at >= 0) return (t, at);
            }
            return (null, -1);
        }

        /// <summary>GG-T2963 (shots only, never shipped content): <see cref="ScenarioDef.Settlements"/> into the in-memory
        /// ContentDb (settlements.json ships [] and campaign.json lists no Settlement entry): each SettlementDef replaces one of
        /// the same id, and its Settlement entry, taken out of every region first (idempotent across re-lands), goes right
        /// after <see cref="ScenarioSettlement.After"/> in that entry's region.</summary>
        private static void SetSettlements(ContentDb c, List<ScenarioSettlement> settlements)
        {
            if (settlements == null) return;
            foreach (var ss in settlements)
            {
                if (ss == null) continue;
                if (string.IsNullOrWhiteSpace(ss.Id)) throw new ArgumentException("settlements: each needs an id");
                if (string.IsNullOrWhiteSpace(ss.After)) throw new ArgumentException($"settlements: '{ss.Id}' needs after (a stage id or entry key)");
                string id = ss.Id.Trim(), after = ss.After.Trim();
                foreach (var t in c.Campaign.Themes)
                    t?.Entries.RemoveAll(e => e != null && e.Kind == EntryKind.Settlement && string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));
                ThemeDef theme = null;
                int at = -1;
                foreach (var t in c.Campaign.Themes)
                {
                    if (t == null || (!string.IsNullOrWhiteSpace(ss.Region) && !string.Equals(t.Id, ss.Region.Trim(), StringComparison.OrdinalIgnoreCase))) continue;
                    at = t.Entries.FindIndex(e => e != null && (string.Equals(Progression.EntryKey(e), after, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(e.Id, after, StringComparison.OrdinalIgnoreCase)));
                    if (at >= 0) { theme = t; break; }
                }
                if (theme == null) throw new ArgumentException($"settlements: '{id}': no region has an entry '{after}'");
                foreach (var item in (ss.Restock ?? new Dictionary<CraftStation, List<string>>()).Values.SelectMany(x => x ?? new List<string>()))
                    if (c.TryItem(item) == null) throw new ArgumentException($"settlements: '{id}' restock: unknown item '{item}'");
                c.Settlements[id] = new SettlementDef
                {
                    Id = id, Name = SettlementDef.NameKey(id), Region = theme.Id, Inn = ss.Inn ?? true,
                    Npcs = ss.Npcs ?? new List<string>(), QuestGivers = ss.QuestGivers ?? new List<string>(),
                    Restock = ss.Restock ?? new Dictionary<CraftStation, List<string>>(),
                };
                theme.Entries.Insert(at + 1, new EntryDef { Kind = EntryKind.Settlement, Id = id, Name = ss.Name });
            }
        }

        /// <summary>GG-T2593: <see cref="ScenarioDef.Quests"/>, each quest taken, ready, done or at a count. "ready" meets the
        /// goal the way the objective reads it: the count for a battle objective, the flag, the items in the bag or the gold
        /// in the purse; a Recruit, ReachLevel or LearnSkill objective reads the party, so set that up with the party and level.</summary>
        private static void SetQuests(ContentDb c, SaveData s, Dictionary<string, Newtonsoft.Json.Linq.JToken> quests)
        {
            if (quests == null) return;
            foreach (var kv in quests)
            {
                var q = c.TryQuest(kv.Key) ?? throw new ArgumentException($"quests: unknown quest '{kv.Key}'");
                int goal = Quests.Goal(q);
                if (ScenarioDef.IsWord(kv.Value, "done")) { s.Quests.Active.Remove(q.Id); s.Quests.Done.Add(q.Id); continue; }
                s.Quests.Done.Remove(q.Id);
                if (ScenarioDef.IsWord(kv.Value, "taken") || ScenarioDef.IsWord(kv.Value, "active")) { s.Quests.Active[q.Id] = 0; continue; }
                if (ScenarioDef.Int(kv.Value) is int n) { s.Quests.Active[q.Id] = Math.Max(0, Math.Min(goal, n)); continue; }
                if (!ScenarioDef.IsWord(kv.Value, "ready"))
                    throw new ArgumentException($"quests: '{kv.Key}' wants taken, ready, done or a number, not '{kv.Value}'");
                s.Quests.Active[q.Id] = goal;
                var o = q.Objective;
                switch (o.Kind)
                {
                    case QuestObjectiveKind.Flag: s.Flags.Add(o.Id); break;
                    case QuestObjectiveKind.Bring: if (s.Count(o.Id) < goal) s.AddItem(o.Id, goal - s.Count(o.Id)); break;
                    case QuestObjectiveKind.PayGold: s.Gold = Math.Max(s.Gold, goal); break;
                }
            }
        }

        /// <summary>GG-T2689: <see cref="ScenarioDef.Camps"/> placed (<see cref="Checkpoints.Place"/>), then a rest at
        /// <see cref="ScenarioDef.Checkpoint"/> (placed first if missing) making it the region's and the road's checkpoint.</summary>
        private static void SetCamps(ContentDb c, SaveData s, List<ScenarioCamp> camps, ScenarioCamp checkpoint)
        {
            foreach (var camp in camps ?? new List<ScenarioCamp>())
                if (camp != null) PlaceCamp(c, s, camp, "camps");
            if (checkpoint == null) return;
            var after = PlaceCamp(c, s, checkpoint, "checkpoint");
            var r = Checkpoints.Rest(c, s, checkpoint.Region, Checkpoints.CampEntry(after));
            if (!r.Ok) throw new ArgumentException($"checkpoint: {r.Message}");
        }

        /// <summary>Places one camp; returns the entry key it follows ("" = the region's start).</summary>
        private static string PlaceCamp(ContentDb c, SaveData s, ScenarioCamp camp, string field)
        {
            var region = Progression.Region(c, camp.Region) ?? throw new ArgumentException($"{field}: no campaign region '{camp.Region}'");
            int at = string.IsNullOrWhiteSpace(camp.After) ? -1
                : region.Entries.FindIndex(e => e != null && (string.Equals(Progression.EntryKey(e), camp.After.Trim(), StringComparison.OrdinalIgnoreCase)
                    || string.Equals(e.Id, camp.After.Trim(), StringComparison.OrdinalIgnoreCase)));
            if (at < -1 || (at == -1 && !string.IsNullOrWhiteSpace(camp.After)))
                throw new ArgumentException($"{field}: region '{region.Id}' has no entry '{camp.After}'");
            string after = at < 0 ? "" : Progression.EntryKey(region.Entries[at]);
            if (!Checkpoints.HasCamp(s, region.Id, after) && !Checkpoints.Place(c, s, region.Id, at))
                throw new ArgumentException($"{field}: the party hasn't passed '{camp.After}' in '{region.Id}' (set progress past it)");
            return after;
        }

        private static void FillCaravan(ContentDb c, SaveData s, Newtonsoft.Json.Linq.JToken spec, int cleared, int total)
        {
            if (ScenarioDef.IsWord(spec, "none")) return;
            bool auto = ScenarioDef.IsAuto(spec);
            if (auto && !CampUnlocks.CaravanOpen(s)) return;
            foreach (var kv in c.Caravan)
            {
                int max = kv.Value.Levels.Count;
                int n = ScenarioDef.IsWord(spec, "max") ? max
                    : ScenarioDef.Int(spec) is int fixedLevel ? fixedLevel
                    : total <= 0 ? 0 : (int)Math.Round(max * (double)cleared / total, MidpointRounding.AwayFromZero);
                n = Math.Max(0, Math.Min(n, max));
                if (n > 0) s.Caravan[kv.Key] = n;
            }
        }
    }
}
