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
    /// and content sync: the party tidied, the Codex. A hero of a class content no longer has, or has cut, is refused the same way.</summary>
    public static class SaveSync
    {
        /// <summary>GG-T2942: a save of a version other than <see cref="SaveData.CurrentVersion"/>, older or newer. Not
        /// corruption: SaveStore leaves its files alone.</summary>
        public sealed class SaveVersionException : InvalidOperationException
        {
            public SaveVersionException(int version) : base($"Save version {version} isn't this build's ({SaveData.CurrentVersion})") { }
            public SaveVersionException(string why) : base($"Save is from an older build: {why}") { }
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
                h.TrueWounds = MathUtil.Clamp(h.TrueWounds, 0, TrueWoundRules.MaxCount);
                h.Actions ??= new ActionLayout();
                h.Actions.Sanitize();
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
            if (c != null) RefuseStaleHeroes(s, c);
            ReleaseLead(s);
            // GG-T923: every load catches the Codex up with what the save shows (idempotent).
            Codex.Sync(c, s, markRead: false);
            return s;
        }

        /// <summary>What the last <see cref="Sync"/> did that the player should hear about (e.g. the party tidied). Core/Meta
        /// can't log, so the save store logs these after a load.</summary>
        public static readonly List<string> Notes = new List<string>();

        /// <summary>A roster hero whose class content no longer has, or has cut (<see cref="ClassDef.IsCut"/>), is from an
        /// older build: the save is refused (<see cref="SaveVersionException"/>), not converted.</summary>
        private static void RefuseStaleHeroes(SaveData s, ContentDb c)
        {
            foreach (var h in s.Roster)
            {
                var def = h.ClassId == null ? null : c.TryClass(h.ClassId);
                if (def == null || def.IsCut) throw new SaveVersionException($"hero class '{h.ClassId ?? "(none)"}' is not in play");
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
    }
}
