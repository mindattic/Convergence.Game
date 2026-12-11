using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Meta
{
    /// <summary>GG-T2942: the per-load sync every save goes through (slot load, transfer import). Saves have one shape,
    /// <see cref="SaveData.CurrentVersion"/>: no build upgrades an older one (the game is unreleased; owner 2026-12-10), so a
    /// save of any other version is refused (<see cref="SaveVersionException"/>). What runs is null-fill of every collection
    /// and content sync: merged ability aliases, retired and cut heroes, Camp vendors past their beats, the Codex.</summary>
    public static class SaveSync
    {
        /// <summary>GG-T973: rewrites every merged ability id a save still holds to the ability it was merged into
        /// (<paramref name="aliases"/>, alias → survivor; abilities.json's <see cref="AbilityDef.MergedInto"/> rows). Per hero:
        /// <see cref="HeroSave.Known"/> and <see cref="HeroSave.ActivePassives"/> are rewritten in place and deduped (the first
        /// occurrence keeps its position); on <see cref="HeroSave.Bar"/> the alias's slot keeps the survivor, unless the survivor
        /// is already on the bar, when that slot empties ("item:" entries are untouched). Codex "ability:" entries move to the
        /// survivor, read state kept. Inventory holds item ids only: a Tome's taught ability is content (Validate keeps it off
        /// aliases). Idempotent; runs on every load so a merge needs no save-version bump. Returns how many ids it rewrote.</summary>
        public static int ResolveAbilityAliases(SaveData s, IReadOnlyDictionary<string, string> aliases)
        {
            if (s == null || aliases == null || aliases.Count == 0) return 0;
            int rewrites = 0;
            string To(string id) => id != null && aliases.TryGetValue(id, out var to) && !string.IsNullOrEmpty(to) ? to : null;
            void RewriteList(List<string> ids)
            {
                if (ids == null) return;
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < ids.Count; i++)
                {
                    var to = To(ids[i]);
                    if (to != null) { ids[i] = to; rewrites++; }
                    if (ids[i] != null && !seen.Add(ids[i])) ids.RemoveAt(i--);
                }
            }
            foreach (var h in s.Roster)
            {
                if (h == null) continue;
                RewriteList(h.Known);
                RewriteList(h.ActivePassives);
                if (h.Bar == null) continue;
                for (int i = 0; i < h.Bar.Count; i++)
                {
                    var to = To(h.Bar[i]);
                    if (to == null) continue;
                    rewrites++;
                    bool onBar = false;
                    for (int j = 0; j < h.Bar.Count; j++)
                        if (j != i && string.Equals(h.Bar[j], to, StringComparison.OrdinalIgnoreCase)) onBar = true;
                    h.Bar[i] = onBar ? null : to;
                }
            }
            foreach (var kv in aliases)
            {
                if (string.IsNullOrEmpty(kv.Value)) continue;
                string from = CodexKinds.Key(CodexKinds.Ability, kv.Key), into = CodexKinds.Key(CodexKinds.Ability, kv.Value);
                if (s.Codex != null && s.Codex.Remove(from)) { s.Codex.Add(into); rewrites++; }
                if (s.CodexRead != null && s.CodexRead.Remove(from)) s.CodexRead.Add(into);
            }
            return rewrites;
        }

        /// <summary>GG-T2942: a save of a version other than <see cref="SaveData.CurrentVersion"/>, older or newer. Not
        /// corruption: SaveStore leaves its files alone.</summary>
        public sealed class SaveVersionException : InvalidOperationException
        {
            public SaveVersionException(int version) : base($"Save version {version} isn't this build's ({SaveData.CurrentVersion})") { }
        }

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
                while (h.Bar.Count < 5) h.Bar.Add(null);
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
            s.CampKitsEarned ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            s.CampKitCount = Math.Max(0, Math.Min(CampKits.Cap, s.CampKitCount));
            foreach (var h in s.Roster) if (h != null) h.TrueWounds = Math.Max(0, Math.Min(TrueWoundRules.MaxCount, h.TrueWounds));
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
            foreach (var h in s.Roster)
            {
                if (h == null) continue;
                h.Actions ??= new ActionLayout();
                h.Actions.Sanitize();
            }
            if (!Enum.IsDefined(typeof(CommanderPronouns), s.CommanderPronouns)) s.CommanderPronouns = CommanderPronouns.TheyThem;
            s.Trust ??= new Dictionary<string, int>();
            s.Cohesion ??= new Dictionary<string, int>();
            s.TrustTierReached ??= new Dictionary<string, int>();
            s.CohesionTierReached ??= new Dictionary<string, int>();
            s.BondChoices ??= new HashSet<string>();
            // Any version: a lock the enum doesn't know (a hand-edited save) reads as unlocked.
            if (s.TurnModeLock is TurnMode lockMode && !Enum.IsDefined(typeof(TurnMode), lockMode)) s.TurnModeLock = null;
            // Any version: a variant the enum doesn't know (a hand-edited or future save) reads as the female default.
            foreach (var h in s.Roster)
                if (h != null && h.Variant != HeroVariant.Female && h.Variant != HeroVariant.Male) h.Variant = HeroVariant.Female;
            s.ShopBought ??= new HashSet<string>();
            s.Restocked ??= new Dictionary<CraftStation, HashSet<string>>();
            s.RestockedFrom ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            s.CraftedRecipes ??= new HashSet<string>();
            s.Purchases ??= new PurchaseSave();
            s.Purchases.Granted ??= new Dictionary<string, PurchaseRecord>(StringComparer.Ordinal);
            foreach (var h in s.Roster)
            {
                h.Armor ??= new Dictionary<EquipmentSlot, EquippedArmor>();
                h.Jewelry ??= new Dictionary<EquipmentSlot, string>();
            }
            Notes.Clear();
            if (c != null)
            {
                int merged = ResolveAbilityAliases(s, c.AbilityAliases);
                if (merged > 0) Notes.Add($"{merged} merged ability id(s) rewritten to the abilities they became (GG-T973)");
                DropRetiredHeroes(s, c);
                ConvertCutHeroes(s, c);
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
        /// wear (nobody's gear vanishes); its levels and skill points can't move to a class it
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

        /// <summary>GG-T1064: a hero of a class cut from the roster (<see cref="ClassDef.IsCut"/>, GG-T1037) becomes its
        /// <see cref="ClassDef.CutInto"/> hero. When the save doesn't own that hero yet, the cut hero's place in the roster
        /// and party goes to a new one at the same experience: trained to its level, every skill point it has earned
        /// unspent (the old class's abilities and board don't carry over), the same look. When it does, the cut hero's
        /// experience folds into it (with the skill points those levels bring) and the cut hero leaves. Either way its gear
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
                        int before = Progression.Level(owned);
                        owned.TotalXp += Math.Max(0, h.TotalXp);
                        owned.SkillPoints += Formulas.SkillPointsForLevelUp(before, Progression.Level(owned));
                        s.Roster.RemoveAt(i);
                        Notes.Add($"cut hero '{from}' folded into {into.Name} (experience kept, gear returned to the bag, GG-T1064)");
                    }
                    else
                    {
                        var nh = Progression.NewHero(c, to);
                        nh.TotalXp = Math.Max(0, h.TotalXp);
                        nh.SkillPoints += Formulas.SkillPointsForLevelUp(1, Progression.Level(nh));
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
                    if (id != null && s.Hero(id) != null && !party.Exists(p => string.Equals(p, id, StringComparison.OrdinalIgnoreCase))) party.Add(id);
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
                            Notes.Add($"{CampUnlocks.StationName(e.Id)} opened (the save is past {stage}, GG-T2741)");
                    }
                }
            }
            catch (Exception e) { Notes.Add($"couldn't bring the Camp vendors: {e.Message}"); }
        }
    }
}
