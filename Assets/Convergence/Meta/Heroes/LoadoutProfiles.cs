using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    // MA:ARCH(GG-T3396 < GG-T3243) Loadout profiles
    //   Purpose:   a hero re-wears a whole setup (gear and the four-slot bar) in one step, so preparing for a foe is cheap.
    //   Shape:     HeroSave.Profiles { LastUsed, Saves[2] }; Recommended is worked out, never stored.
    //   Flow:      BattleFactory.Build -> NoteUsed; the picker (GG-T3397) and CampRoutine -> Save, Apply -> what was skipped.
    //   Contracts: gear is never taken off another hero, nothing is lost, and a profile never empties a slot.
    //   Files:     App/Screens/Heroes/ProfilePicker.cs, App/Screens/Heroes/ProfileSaveScreen.cs, Meta/Heroes/LoadoutProfiles.cs, Meta/Save/HeroSave.cs, Meta/BattleFactory.cs, Meta/CampRoutine.cs.

    /// <summary>One remembered setup of a hero: ids only, so it owns nothing and the bag stays the truth.</summary>
    public sealed class LoadoutProfile
    {
        /// <summary>The player's name for a save ("Anti-armor"); null = unnamed.</summary>
        public string Name;
        /// <summary>Item id by slot, the filled <see cref="Equipment.AllSlots"/> only.</summary>
        public Dictionary<EquipmentSlot, string> Gear = new Dictionary<EquipmentSlot, string>();
        /// <summary>The bar as on <see cref="HeroSave.Bar"/>: ability id, "item:id", or null.</summary>
        public List<string> Bar = new List<string>();
    }

    /// <summary>A hero's stored profiles; an older save simply lacks them.</summary>
    public sealed class HeroProfiles
    {
        /// <summary>What the hero last took into a battle; null before the first.</summary>
        public LoadoutProfile LastUsed;
        /// <summary><see cref="LoadoutProfiles.SaveSlots"/> entries; null = nothing saved there.</summary>
        public LoadoutProfile[] Saves = new LoadoutProfile[LoadoutProfiles.SaveSlots];
    }

    public enum ProfileKind { Recommended, LastUsed, Save1, Save2 }

    /// <summary>Why a profile's entry was left out.</summary>
    public enum ProfileSkipReason
    {
        /// <summary>No copy is owned, or the item is gone from the game.</summary>
        Missing,
        /// <summary>The only copy left is a broken fragment.</summary>
        Broken,
        /// <summary>Another hero (<see cref="ProfileSkip.WornBy"/>) wears the only copy.</summary>
        WornElsewhere,
        /// <summary>The hero can't wear it (<see cref="Equipment.Fits(ContentDb, HeroSave, ItemDef, EquipmentSlot)"/>).</summary>
        CannotWear,
        /// <summary>The hero doesn't know the ability.</summary>
        NotLearned,
    }

    public sealed class ProfileSkip
    {
        /// <summary>The ability or item id (no "item:" prefix).</summary>
        public string Id;
        public ProfileSkipReason Reason;
        /// <summary>The gear slot; None for a bar entry.</summary>
        public EquipmentSlot Slot = EquipmentSlot.None;
        /// <summary>The class id of the hero wearing it, for <see cref="ProfileSkipReason.WornElsewhere"/>.</summary>
        public string WornBy;
    }

    public sealed class ProfileOutcome
    {
        /// <summary>False when there was nothing to apply: an empty profile, no hero, or a tamed monster.</summary>
        public bool Applied;
        public readonly List<ProfileSkip> Skipped = new List<ProfileSkip>();
    }

    /// <summary>GG-T3396: per-hero loadout profiles: Recommended (the class's own bar), Last used, and two saves.</summary>
    public static class LoadoutProfiles
    {
        public const int SaveSlots = 2;
        public const int MaxName = HeroNames.MaxName;

        /// <summary>What <paramref name="h"/> wears and has on the bar now.</summary>
        public static LoadoutProfile Snapshot(HeroSave h, string name = null)
        {
            var p = new LoadoutProfile { Name = name };
            foreach (var slot in Equipment.AllSlots)
                if (Equipment.Equipped(h, slot) is string id) p.Gear[slot] = id;
            if (h.Bar != null) p.Bar.AddRange(h.Bar);
            return p;
        }

        /// <summary>Remembers the hero's setup as Last used; <see cref="BattleFactory"/> calls it for each hero fielded.</summary>
        public static void NoteUsed(HeroSave h)
        {
            if (h == null || h.Domesticated) return;
            h.Profiles ??= new HeroProfiles();
            h.Profiles.LastUsed = Snapshot(h);
        }

        /// <summary>Overwrites save <paramref name="slot"/> (0 or 1) with the hero's setup now. A null
        /// <paramref name="name"/> keeps the save's name; blank text clears it. False when there is no such slot or hero.</summary>
        public static bool Save(HeroSave h, int slot, string name = null)
        {
            if (h == null || h.Domesticated || slot < 0 || slot >= SaveSlots) return false;
            Sanitize(h);
            h.Profiles.Saves[slot] = Snapshot(h, name == null ? h.Profiles.Saves[slot]?.Name : HeroNames.Clean(name, MaxName));
            return true;
        }

        /// <summary>Renames a filled save; blank text clears its name.</summary>
        public static bool Rename(HeroSave h, int slot, string name)
        {
            if (h == null || slot < 0 || slot >= SaveSlots) return false;
            Sanitize(h);
            if (!(h.Profiles.Saves[slot] is LoadoutProfile p)) return false;
            p.Name = HeroNames.Clean(name, MaxName);
            return true;
        }

        /// <summary>The profile of <paramref name="kind"/>, or null when nothing is stored there.</summary>
        public static LoadoutProfile Get(ContentDb c, SaveData s, HeroSave h, ProfileKind kind)
        {
            if (h == null) return null;
            switch (kind)
            {
                case ProfileKind.Recommended: return Recommended(c, s, h);
                case ProfileKind.LastUsed: return h.Profiles?.LastUsed;
                default:
                    int slot = kind - ProfileKind.Save1;
                    return h.Profiles?.Saves is LoadoutProfile[] saves && slot < saves.Length ? saves[slot] : null;
            }
        }

        /// <summary>GG-T3397: the profile the hero is on: the first of Save 1, Save 2, Recommended and Last used whose every
        /// entry is in place, so applying it would change nothing. Null when none is.</summary>
        public static ProfileKind? Current(ContentDb c, SaveData s, HeroSave h)
        {
            if (h == null || h.Domesticated) return null;
            foreach (var kind in new[] { ProfileKind.Save1, ProfileKind.Save2, ProfileKind.Recommended, ProfileKind.LastUsed })
                if (InPlace(h, Get(c, s, h, kind))) return kind;
            return null;
        }

        private static bool InPlace(HeroSave h, LoadoutProfile p)
        {
            if (p == null) return false;
            bool any = false;
            if (p.Gear != null)
                foreach (var g in p.Gear)
                {
                    if (g.Value == null) continue;
                    if (!IdMatch.Same(Equipment.Equipped(h, g.Key), g.Value)) return false;
                    any = true;
                }
            for (int i = 0; i < (p.Bar?.Count ?? 0); i++)
            {
                if (string.IsNullOrEmpty(p.Bar[i])) continue;
                if (h.Bar == null || i >= h.Bar.Count || h.Bar[i] != p.Bar[i]) return false;
                any = true;
            }
            return any;
        }

        /// <summary>The hero's gear as it is, and the class's default bar from what they know and carry: its default loadout
        /// in place, then the class's other actives in the slots left.</summary>
        public static LoadoutProfile Recommended(ContentDb c, SaveData s, HeroSave h)
        {
            var def = h == null || h.Domesticated ? null : c.TryClass(h.ClassId);
            if (def == null) return null;
            var p = Snapshot(h);
            var bar = new string[Progression.MaxBarSlots];
            for (int i = 0; i < bar.Length && i < def.DefaultLoadout.Count; i++)
                if (def.DefaultLoadout[i] is string e && SkipFor(c, s, h, e) == null && !bar.Contains(e)) bar[i] = e;
            foreach (var id in Progression.KitAbilities(c, def))
            {
                int free = Array.IndexOf(bar, null);
                if (free < 0) break;
                if (SkipFor(c, s, h, id) == null && !bar.Contains(id)) bar[free] = id;
            }
            p.Bar = bar.ToList();
            return p;
        }

        /// <summary>Puts the hero in the profile of <paramref name="kind"/> and lists what it left out. A skipped or empty
        /// entry leaves its slot as it was. <paramref name="by"/> is <c>player</c> or <c>camp</c>, for telemetry.</summary>
        public static ProfileOutcome Apply(ContentDb c, SaveData s, HeroSave h, ProfileKind kind, string by = "player")
        {
            var done = new ProfileOutcome();
            var p = h == null || h.Domesticated ? null : Get(c, s, h, kind);
            if (p == null) return done;
            done.Applied = true;
            foreach (var slot in Equipment.AllSlots)
            {
                if (p.Gear == null || !p.Gear.TryGetValue(slot, out var id) || id == null || IdMatch.Same(Equipment.Equipped(h, slot), id)) continue;
                var skip = SkipFor(c, s, h, slot, id);
                if (skip != null) done.Skipped.Add(skip);
                else Equipment.Equip(c, s, h, slot, id);
            }
            ApplyBar(c, s, h, p, done.Skipped);
            BalanceLog.ProfileApply(c, s, h.ClassId, kind, by, done.Skipped);
            return done;
        }

        private static void ApplyBar(ContentDb c, SaveData s, HeroSave h, LoadoutProfile p, List<ProfileSkip> skipped)
        {
            Abilities.PadBar(h);
            var bar = new string[Progression.MaxBarSlots];
            for (int i = 0; i < bar.Length && i < (p.Bar?.Count ?? 0); i++)
            {
                var entry = p.Bar[i];
                if (string.IsNullOrEmpty(entry) || bar.Contains(entry)) continue;
                var skip = SkipFor(c, s, h, entry);
                if (skip != null) skipped.Add(skip);
                else bar[i] = entry;
            }
            for (int i = 0; i < bar.Length; i++)
                if (bar[i] == null && h.Bar[i] != null && !bar.Contains(h.Bar[i])) bar[i] = h.Bar[i];
            for (int i = 0; i < bar.Length; i++) h.Bar[i] = bar[i];
        }

        /// <summary>Why the hero can't put on this piece now, or null when they can.</summary>
        private static ProfileSkip SkipFor(ContentDb c, SaveData s, HeroSave h, EquipmentSlot slot, string id)
        {
            var skip = new ProfileSkip { Id = id, Slot = slot };
            var item = c.TryItem(id);
            if (item == null) return skip; // Missing
            if (!Equipment.Fits(c, h, item, slot)) { skip.Reason = ProfileSkipReason.CannotWear; return skip; }
            if (s.Count(id) > 0) return null;
            var wearer = s.Roster.Find(o => o != null && o != h && Equipment.Worn(o).Any(w => IdMatch.Same(w.ItemId, id)));
            if (wearer != null) { skip.Reason = ProfileSkipReason.WornElsewhere; skip.WornBy = wearer.ClassId; }
            else if (s.BrokenCount(id) > 0) skip.Reason = ProfileSkipReason.Broken;
            return skip;
        }

        /// <summary>Why this bar entry can't be slotted now, or null when it can.</summary>
        private static ProfileSkip SkipFor(ContentDb c, SaveData s, HeroSave h, string entry)
        {
            if (entry.StartsWith("item:", StringComparison.Ordinal))
            {
                string id = entry.Substring(5);
                return c.TryItem(id)?.Type == ItemType.Consumable && s.Count(id) > 0 ? null : new ProfileSkip { Id = id };
            }
            return c.TryAbility(entry) != null && h.Known.Contains(entry) ? null
                : new ProfileSkip { Id = entry, Reason = ProfileSkipReason.NotLearned };
        }

        /// <summary>The save whose name says it answers this stage: "armor" (or "armour") in it when a foe the party knows
        /// there is armored, "agile" when one is Agile (<see cref="StageIntel.Known"/>). Null when none does.</summary>
        public static ProfileKind? ForStage(ContentDb c, SaveData s, HeroSave h, StageDef stage)
        {
            if (h?.Profiles?.Saves == null || !h.Profiles.Saves.Any(p => p?.Name != null)) return null;
            var foes = StageIntel.Known(c, s, stage);
            var tags = new List<string>();
            if (foes.Any(d => d.Plates.Count > 0)) { tags.Add("armor"); tags.Add("armour"); }
            if (foes.Any(d => d.HasTag(ClassDef.AgileTag))) tags.Add("agile");
            for (int i = 0; i < SaveSlots && i < h.Profiles.Saves.Length; i++)
                if (h.Profiles.Saves[i]?.Name is string name && tags.Any(t => name.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0))
                    return ProfileKind.Save1 + i;
            return null;
        }

        /// <summary>Fills in what a save lacks, so <see cref="HeroProfiles.Saves"/> always has <see cref="SaveSlots"/> entries.</summary>
        public static void Sanitize(HeroSave h)
        {
            h.Profiles ??= new HeroProfiles();
            h.Profiles.Saves ??= new LoadoutProfile[SaveSlots];
            if (h.Profiles.Saves.Length != SaveSlots) Array.Resize(ref h.Profiles.Saves, SaveSlots);
        }
    }
}
