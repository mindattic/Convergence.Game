using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Meta
{
    /// <summary>GG-T2942: the per-load sync every save goes through (slot load, transfer import). Saves have one shape,
    /// <see cref="SaveData.CurrentVersion"/>: no build upgrades an older one (the game is unreleased; owner 2026-12-10), so a
    /// save of any other version is refused (<see cref="SaveVersionException"/>). What runs is null-fill of every collection
    /// and content sync: retired and cut heroes (converted, never refused: owner 2026-12-16, fix what's broken), the party
    /// tidied, Camp vendors past their beats, the Codex. A field taken out of the shape needs no step here: SaveFiles.Settings
    /// ignores unknown members, so the Skill Hex's HeroSave.HexNodes and AbilityReadySeen (GG-T3635) fall away on load and
    /// every hero stays.</summary>
    public static class SaveSync
    {
        /// <summary>GG-T2942: a save of a version other than <see cref="SaveData.CurrentVersion"/>, older or newer. Not
        /// corruption: SaveStore leaves its files alone.</summary>
        public sealed class SaveVersionException : InvalidOperationException
        {
            public SaveVersionException(int version) : base($"Save version {version} isn't this build's ({SaveData.CurrentVersion})") { }
            public SaveVersionException(string why) : base($"Save is from an older build: {why}") { }
        }

        /// <summary>Ability ids removed from content with nothing to become; a save still holding one drops it on load
        /// (GG-T290: Scan, retired when the Bestiary began learning from defeats).</summary>
        public static readonly HashSet<string> RetiredAbilities = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "scan" };

        /// <summary>Null-fills <paramref name="s"/> in place and syncs it with content. A save of any other version throws
        /// <see cref="SaveVersionException"/>. <paramref name="c"/> is optional: without it only the null-fill runs.
        /// <paramref name="profileName"/> names the Commander of a save with no name.</summary>
        public static SaveData Sync(SaveData s, ContentDb c = null, string profileName = null)
        {
            if (s == null) return null;
            if (s.Version != SaveData.CurrentVersion) throw new SaveVersionException(s.Version);
            // A null roster entry (a hand-edited or damaged save) is dropped, so no step below can throw on it (GG-T2572).
            s.Roster ??= new List<HeroSave>();
            s.Roster.RemoveAll(h => h == null);
            s.Bounty ??= new BountySave();
            s.Bounty.Taken ??= new List<string>();
            s.Bounty.Slain ??= new List<string>();
            s.Bounty.Claimed ??= new HashSet<string>();
            s.Quests ??= new QuestSave();
            s.Quests.Active ??= new Dictionary<string, int>();
            s.Quests.Done ??= new HashSet<string>();
            s.Crucible ??= new CrucibleSave();
            s.Mercenaries ??= new MercenarySave();
            s.Worn ??= new Dictionary<string, List<WornGear>>();
            s.ItemUses ??= new Dictionary<string, List<int>>();
            s.Broken ??= new Dictionary<string, int>();
            s.StationXp ??= new Dictionary<string, int>();
            s.DiscoveredRecipes ??= new HashSet<string>();
            s.Flags ??= new HashSet<string>();
            s.SeenDialogues ??= new HashSet<string>();
            s.SeenCampTips ??= new HashSet<string>();
            s.SeenGear ??= new HashSet<string>();
            s.Rested ??= new RestedSave();
            s.Jobs ??= new List<PaywallJob>();
            foreach (var h in s.Roster)
            {
                h.Bar ??= new List<string>();
                while (h.Bar.Count < Progression.MaxBarSlots) h.Bar.Add(null);
                // A retired ability leaves the known list and the bar (idempotent; restored after 1ca80b25 dropped it).
                h.Known?.RemoveAll(id => RetiredAbilities.Contains(id));
                for (int i = 0; i < h.Bar.Count; i++)
                    if (h.Bar[i] != null && RetiredAbilities.Contains(h.Bar[i])) h.Bar[i] = null;
                h.TrueWounds = MathUtil.Clamp(h.TrueWounds, 0, TrueWoundRules.MaxCount);
                h.Actions ??= new ActionLayout();
                h.Actions.Sanitize();
                LoadoutProfiles.Sanitize(h);
                // A variant the enum doesn't know (a hand-edited save) reads as the female default.
                if (h.Variant != HeroVariant.Female && h.Variant != HeroVariant.Male) h.Variant = HeroVariant.Female;
                h.Armor ??= new Dictionary<EquipmentSlot, EquippedArmor>();
                h.Jewelry ??= new Dictionary<EquipmentSlot, string>();
            }
            if (string.IsNullOrWhiteSpace(s.CommanderName))
                s.CommanderName = string.IsNullOrWhiteSpace(profileName) ? Commander.Fallback : profileName.Trim();
            s.Codex ??= new HashSet<string>();
            s.CodexRead ??= new HashSet<string>();
            s.MetHeroes ??= new HashSet<string>();
            s.Summon ??= new SummonState();
            s.Summon.Pulls ??= new Dictionary<BannerKind, int>();
            s.Summon.History ??= new List<PullRecord>();
            s.ClearedDrills ??= new HashSet<string>();
            s.Onboarding ??= new OnboardingSave { Step = OnboardingStep.Done };
            s.HuntCounts ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            s.StageAttempts ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            s.CampKitsEarned ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            s.CampKitCount = MathUtil.Clamp(s.CampKitCount, 0, CampKits.Cap);
            s.Requests ??= new Dictionary<string, RequestSave>(StringComparer.OrdinalIgnoreCase);
            s.Roads ??= new Dictionary<string, RoadSave>(StringComparer.OrdinalIgnoreCase);
            foreach (var key in s.Roads.Where(kv => kv.Value == null).Select(kv => kv.Key).ToList()) s.Roads.Remove(key);
            foreach (var road in s.Roads.Values)
            {
                road.At ??= "";
                road.Visited ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                road.Won ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }
            s.SeenEntries ??= new HashSet<string>();
            s.RegionReach ??= new Dictionary<string, string>();
            s.Pass ??= new PassSave();
            s.Pass.ClaimedFree ??= new HashSet<int>();
            s.Pass.ClaimedPremium ??= new HashSet<int>();
            if (!Enum.IsDefined(typeof(CommanderPronouns), s.CommanderPronouns)) s.CommanderPronouns = CommanderPronouns.TheyThem;
            s.Trust ??= new Dictionary<string, int>();
            s.Cohesion ??= new Dictionary<string, int>();
            s.TrustTierReached ??= new Dictionary<string, int>();
            s.CohesionTierReached ??= new Dictionary<string, int>();
            s.BondChoices ??= new HashSet<string>();
            // A lock the enum doesn't know (a hand-edited save) reads as unlocked.
            if (s.TurnModeLock is TurnMode lockMode && !Enum.IsDefined(typeof(TurnMode), lockMode)) s.TurnModeLock = null;
            s.ShopBought ??= new HashSet<string>();
            s.Restocked ??= new Dictionary<CraftStation, HashSet<string>>();
            s.RestockedFrom ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            s.CraftedRecipes ??= new HashSet<string>();
            Notes.Clear();
            if (c != null)
            {
                ItemStacks.Migrate(c, s); // GG-T3663: a bag written before stacks turns its counts into stacks, once
                DropRetiredHeroes(s, c);
                ConvertCutHeroes(s, c);
                ReturnRetiredGear(s, c);
                DropRetiredBarMoves(s, c);
                FitLoadouts(s, c);
            }
            ReleaseLead(s);
            if (c != null) EnsureVendors(s, c);
            // GG-T923: every load catches the Codex up with what the save shows (idempotent).
            Codex.Sync(c, s, markRead: false);
            return s;
        }

        /// <summary>What the last <see cref="Sync"/> did that the player should hear about (e.g. a retired hero leaving,
        /// GG-T531). Core/Meta can't log, so the save store logs these after a load.</summary>
        public static readonly List<string> Notes = new List<string>();

        /// <summary>GG-T531: a hero whose class no longer exists (the Echo was cut; the Aetherist, GG-T570, became a Camp
        /// NPC) can't be built into a battle, so it leaves the roster and the party. Its gear goes back to the bag with its
        /// wear (nobody's gear vanishes); its levels can't move to a class it
        /// never was. Idempotent: a clean roster is untouched. Never throws: a hero it can't clear is still removed.</summary>
        public static void DropRetiredHeroes(SaveData s, ContentDb c)
        {
            if (s?.Roster == null || c == null) return;
            for (int i = s.Roster.Count - 1; i >= 0; i--)
            {
                var h = s.Roster[i];
                if (h == null) { s.Roster.RemoveAt(i); continue; }
                if (h.ClassId != null && c.TryClass(h.ClassId) != null) continue;
                ReturnGear(s, c, h, "retired hero");
                s.Roster.RemoveAt(i);
                s.Party?.RemoveAll(id => string.Equals(id, h.ClassId, StringComparison.OrdinalIgnoreCase));
                Notes.Add($"hero class '{h.ClassId ?? "(none)"}' no longer exists; removed from the roster, gear returned to the bag");
            }
        }

        /// <summary>Takes every piece a leaving hero wears off into the bag, with its wear (GG-T531, GG-T1064). Never throws.</summary>
        private static void ReturnGear(SaveData s, ContentDb c, HeroSave h, string who)
        {
            try
            {
                h.Armor ??= new Dictionary<EquipmentSlot, EquippedArmor>();
                h.Jewelry ??= new Dictionary<EquipmentSlot, string>();
                var slots = new List<EquipmentSlot> { EquipmentSlot.Weapon };
                slots.AddRange(h.Armor.Keys);
                slots.AddRange(h.Jewelry.Keys);
                foreach (var slot in slots)
                {
                    try { Equipment.Unequip(c, s, h, slot); }
                    catch (Exception e) { Notes.Add($"{who} '{h.ClassId}': couldn't return {slot} gear ({e.Message})"); }
                }
            }
            catch (Exception e) { Notes.Add($"{who} '{h.ClassId}': couldn't clear its gear ({e.Message})"); }
        }

        /// <summary>GG-T3632: gear worn in a slot heroes no longer have (Weapon, Legs, Necklace, Earrings, Rings) goes back to the
        /// bag with its wear, where it sells for full price (<see cref="ItemDef.IsRetiredGear"/>): the player didn't choose to lose
        /// it. Idempotent: a hero wearing only Head/Torso/Gloves/Boots is untouched. Never throws, never drops a hero.</summary>
        public static void ReturnRetiredGear(SaveData s, ContentDb c)
        {
            if (s?.Roster == null || c == null) return;
            foreach (var h in s.Roster)
            {
                if (h == null) continue;
                var slots = Equipment.WornSlots.Concat(Equipment.JewelrySlots).Where(GearSlots.IsRetired).ToList();
                h.Armor ??= new Dictionary<EquipmentSlot, EquippedArmor>();
                h.Jewelry ??= new Dictionary<EquipmentSlot, string>();
                slots.AddRange(h.Armor.Keys.Concat(h.Jewelry.Keys).Where(sl => GearSlots.IsRetired(sl) && !slots.Contains(sl)));
                foreach (var slot in slots)
                {
                    try
                    {
                        string id = Equipment.Equipped(h, slot);
                        if (id == null) { h.Armor.Remove(slot); h.Jewelry.Remove(slot); continue; }
                        Equipment.Unequip(c, s, h, slot);
                        Notes.Add($"hero '{h.ClassId}': {slot} is no longer a gear slot; '{id}' returned to the bag");
                    }
                    catch (Exception e)
                    {
                        Notes.Add($"hero '{h.ClassId}': couldn't return {slot} gear ({e.Message})");
                        if (slot == EquipmentSlot.Weapon) h.ClearWeapon();
                        h.Armor.Remove(slot);
                        h.Jewelry.Remove(slot);
                    }
                }
            }
        }

        /// <summary>GG-T1064: a hero of a class cut from the roster (<see cref="ClassDef.IsCut"/>, GG-T1037) becomes its
        /// <see cref="ClassDef.CutInto"/> hero. When the save doesn't own that hero yet, the cut hero's place in the roster
        /// and party goes to a new one at the same experience: trained to its level (the old class's abilities
        /// don't carry over), the same look. When it does, the cut hero's
        /// experience folds into it and the cut hero leaves. Either way its gear
        /// goes back to the bag with its wear, and the party, Permadeath and Codex follow the new id (the cut class keeps
        /// its Codex entry). Idempotent: a save with no cut hero is untouched. Never throws.</summary>
        public static void ConvertCutHeroes(SaveData s, ContentDb c)
        {
            if (s?.Roster == null || c == null) return;
            for (int i = s.Roster.Count - 1; i >= 0; i--)
            {
                var h = s.Roster[i];
                var def = h?.ClassId == null ? null : c.TryClass(h.ClassId);
                if (def == null || !def.IsCut) continue;
                var into = c.TryClass(def.CutInto);
                if (into == null || into.Team != Team.Hero || into.IsCut)
                {
                    Notes.Add($"cut hero '{h.ClassId}': CutInto '{def.CutInto}' is not a hero in play; left as it is");
                    continue;
                }
                string from = h.ClassId, to = into.Id;
                try
                {
                    ReturnGear(s, c, h, "cut hero");
                    var owned = s.Hero(to);
                    if (owned != null)
                    {
                        owned.TotalXp += Math.Max(0, h.TotalXp);
                        s.Roster.RemoveAt(i);
                        Notes.Add($"cut hero '{from}' folded into {into.Name} (experience kept, gear returned to the bag, GG-T1064)");
                    }
                    else
                    {
                        var nh = Progression.NewHero(c, to);
                        nh.TotalXp = Math.Max(0, h.TotalXp);
                        nh.Variant = h.Variant;
                        nh.VariantPending = h.VariantPending;
                        Progression.TrainTo(c, nh);
                        s.Roster[i] = nh;
                        Codex.UnlockHero(s, nh);
                        Notes.Add($"cut hero '{from}' became {into.Name} (experience kept, gear returned to the bag, GG-T1064)");
                    }
                }
                catch (Exception e)
                {
                    Notes.Add($"couldn't convert cut hero '{from}': {e.Message}");
                    continue;
                }
                if (s.Party != null)
                {
                    bool inParty = s.Party.Exists(id => string.Equals(id, to, StringComparison.OrdinalIgnoreCase));
                    for (int p = s.Party.Count - 1; p >= 0; p--)
                    {
                        if (!string.Equals(s.Party[p], from, StringComparison.OrdinalIgnoreCase)) continue;
                        if (inParty) s.Party.RemoveAt(p);
                        else { s.Party[p] = to; inParty = true; }
                    }
                }
                if (s.LostGuests != null && s.LostGuests.Remove(from)) s.LostGuests.Add(to);
            }
        }

        /// <summary>GG-T3569: the ability roster (docs/ABILITY_ROSTER.md, applied by GG-T3512..GG-T3518) cuts each class's
        /// Skill/Spell actives in classes.json down to its four, so a saved hero's bar can still hold a move its class no
        /// longer has. Data-driven, no retired list: a bar ability (never an item) stays when content still has it and it is
        /// not a Skill or Spell, or one of the class's <see cref="ClassDef.Abilities"/>. Anything else leaves the bar,
        /// and each slot it emptied takes the next class <see cref="ClassDef.DefaultLoadout"/> ability that is not on the bar
        /// yet (learned if it wasn't), so a hero never loses a slot to a move it can't have. Known is left as it is and so are
        /// empty slots, item slots and the slot count: <see cref="FitLoadouts"/> (GG-T3520) runs next. Tamed
        /// heroes keep their bars (an enemy class). Idempotent; never throws.</summary>
        public static void DropRetiredBarMoves(SaveData s, ContentDb c)
        {
            if (s?.Roster == null || c == null) return;
            foreach (var h in s.Roster)
            {
                if (h?.Bar == null || h.Domesticated) continue;
                var def = h.ClassId == null ? null : c.TryClass(h.ClassId);
                if (def == null || def.Team != Team.Hero) continue;
                try
                {
                    var emptied = new List<int>();
                    for (int i = 0; i < h.Bar.Count; i++)
                    {
                        var id = h.Bar[i];
                        if (string.IsNullOrEmpty(id) || id.StartsWith("item:", StringComparison.Ordinal)) continue;
                        var a = c.TryAbility(id);
                        if (a != null && ((a.Kind != AbilityKind.Skill && a.Kind != AbilityKind.Spell) || def.Abilities.Contains(id))) continue;
                        h.Bar[i] = null;
                        emptied.Add(i);
                    }
                    if (emptied.Count == 0) continue;
                    var refill = def.DefaultLoadout
                        .Where(e => !string.IsNullOrEmpty(e) && !e.StartsWith("item:", StringComparison.Ordinal) && c.TryAbility(e) != null)
                        .Distinct().Where(e => !h.Bar.Contains(e)).ToList();
                    int next = 0;
                    foreach (int i in emptied)
                    {
                        if (next >= refill.Count) break;
                        var id = refill[next++];
                        h.Bar[i] = id;
                        h.Known ??= new List<string>();
                        if (!h.Known.Contains(id)) h.Known.Add(id);
                    }
                    Notes.Add($"hero '{h.ClassId}': {emptied.Count} retired move(s) left the bar, {Math.Min(emptied.Count, refill.Count)} refilled from the class loadout (GG-T3569)");
                }
                catch (Exception e)
                {
                    Notes.Add($"couldn't tidy hero '{h.ClassId}' bar: {e.Message}");
                }
            }
        }

        /// <summary>GG-T3520: the loadout is <see cref="Progression.MaxBarSlots"/> (4) slots shared by actives and item stacks,
        /// and a hero learns only its roster actives, by level. Per hero class hero (a tamed one keeps its bar): Known drops
        /// every Skill/Spell that is not one of its <see cref="Progression.RosterActives"/> (a roster active it already knew, or
        /// had on its bar, stays known whatever its level), then learns the ones its level has reached
        /// (<see cref="Progression.LearnRoster"/>). A bar longer than four (the old 5-slot bar) is rebuilt: its actives first,
        /// in roster order, then its items; one slot is kept for an item when it had any, so over four the 4th active goes
        /// before the potion. Idempotent; never throws, never drops a hero.</summary>
        public static void FitLoadouts(SaveData s, ContentDb c)
        {
            if (s?.Roster == null || c == null) return;
            foreach (var h in s.Roster)
            {
                if (h == null || h.Domesticated) continue;
                var def = h.ClassId == null ? null : c.TryClass(h.ClassId);
                if (def == null || def.Team != Team.Hero) continue;
                try
                {
                    var roster = Progression.RosterActives(c, def);
                    h.Known ??= new List<string>();
                    h.Bar ??= new List<string>();
                    foreach (var id in h.Bar)
                        if (id != null && roster.Contains(id) && !h.Known.Contains(id)) h.Known.Add(id);
                    int forgot = h.Known.RemoveAll(id => Progression.IsActive(c.TryAbility(id)) && !roster.Contains(id)
                        && !(c.TryAbility(id).Kind == AbilityKind.Spell && RewardCatalog.AllowedFor(c.TryAbility(id), def))); // GG-T3724: the Red Mage keeps the Tome's Bolt
                    if (h.Bar.Count > Progression.MaxBarSlots)
                    {
                        var moves = h.Bar.Where(e => !string.IsNullOrEmpty(e) && !e.StartsWith("item:", StringComparison.Ordinal)).Distinct()
                            .OrderBy(e => roster.IndexOf(e) is int k && k >= 0 ? k : roster.Count).ToList();
                        var items = h.Bar.Where(e => e != null && e.StartsWith("item:", StringComparison.Ordinal)).ToList();
                        int keepMoves = Math.Min(moves.Count, Progression.MaxBarSlots - (items.Count > 0 ? 1 : 0));
                        int keepItems = Math.Min(items.Count, Progression.MaxBarSlots - keepMoves);
                        int was = h.Bar.Count(e => !string.IsNullOrEmpty(e));
                        h.Bar = moves.Take(keepMoves).Concat(items.Take(keepItems)).ToList();
                        Abilities.PadBar(h);
                        Notes.Add($"hero '{h.ClassId}': bar fitted to {Progression.MaxBarSlots} slots, {was - keepMoves - keepItems} entr(ies) left it (GG-T3520)");
                    }
                    var learned = Progression.LearnRoster(c, h);
                    if (forgot > 0 || learned.Count > 0)
                        Notes.Add($"hero '{h.ClassId}': forgot {forgot} off-roster active(s), learned {learned.Count} roster active(s) of its level (GG-T3520)");
                }
                catch (Exception e)
                {
                    Notes.Add($"couldn't fit hero '{h.ClassId}' loadout: {e.Message}");
                }
            }
        }

        /// <summary>GG-T1405: tidies the party: each member once, each one a roster hero, no more than the cap (extras step back to the
        /// reserve; no one leaves the roster). Idempotent; never throws.</summary>
        public static void ReleaseLead(SaveData s)
        {
            if (s == null) return;
            try
            {
                s.Roster ??= new List<HeroSave>();
                s.Party ??= new List<string>();
                var party = new List<string>();
                foreach (var id in s.Party)
                    if (id != null && s.Hero(id) != null && !party.Exists(p => IdMatch.Same(p, id))) party.Add(id);
                if (party.Count > Progression.MaxPartySize) party.RemoveRange(Progression.MaxPartySize, party.Count - Progression.MaxPartySize);
                if (party.Count == s.Party.Count) return; // only ever drops members, so the same count is the same party
                s.Party.Clear();
                s.Party.AddRange(party);
                Notes.Add("the party was tidied: a member twice, not in the roster or past the cap (GG-T1405)");
            }
            catch (Exception e) { Notes.Add($"couldn't tidy the party: {e.Message}"); }
        }

        /// <summary>GG-T537: every Camp vendor whose story beat's stage this save has cleared is with the caravan: a save past
        /// the beat (one that skipped the scene) gets the vendor on load, never locked out. Nobody is ever removed. GG-T2741: a beat a region lists as its own entry goes by that entry instead: a save past it (the
        /// beat seen, or any campaign stage after the entry cleared) gets its keepers and its station ("station:&lt;id&gt;");
        /// an unlisted beat keeps the stage-clear rule. Idempotent; never throws.</summary>
        public static void EnsureVendors(SaveData s, ContentDb c)
        {
            if (s == null || c == null) return;
            try
            {
                s.Flags ??= new HashSet<string>();
                s.SeenDialogues ??= new HashSet<string>();
                foreach (var npc in CampUnlocks.WakeNpcs(c)) // GG-T2210: every save is past the wake
                    if (s.Flags.Add(ContentLoader.NpcFlagPrefix + npc)) Notes.Add($"{DialogueRunner.Npc(npc)} joined (there at the wake, GG-T2210)");
                var stages = c.CampaignStages();
                foreach (var d in c.DialogueOrder)
                {
                    if (!DialogueRunner.IsVendorBeat(d)) continue;
                    string stage = d.Trigger.Id;
                    if (CampUnlocks.EntryName(c, d) is string entry)
                    {
                        if (!CampUnlocks.PastEntry(c, s, d)) continue;
                        stage = entry;
                    }
                    else
                    {
                        int at = stages.FindIndex(st => string.Equals(st.Id, stage, StringComparison.OrdinalIgnoreCase));
                        if (!(s.ClearedStages != null && s.ClearedStages.Contains(stage)) && !(at >= 0 && at <= s.HighestClearedStage)) continue;
                    }
                    foreach (var e in d.AllEffects())
                    {
                        if (e?.Type == DialogueEffectType.JoinNpc && s.Flags.Add(ContentLoader.NpcFlagPrefix + e.Id))
                            Notes.Add($"{DialogueRunner.Npc(e.Id)} joined (the save is past {stage}, GG-T537)");
                        else if (e?.Type == DialogueEffectType.OpenStation && s.Flags.Add(CampUnlocks.StationFlagPrefix + e.Id))
                            Notes.Add($"{CampUnlocks.StationName(c, e.Id)} opened (the save is past {stage}, GG-T2741)");
                    }
                }
            }
            catch (Exception e) { Notes.Add($"couldn't bring the Camp vendors: {e.Message}"); }
        }
    }
}
