using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>
    /// GG-T2936 (GG-T2921): the Pioneer Pack, a one-time thank-you to a player who finished the demo and then bought the
    /// full game: healing potions, a few hi-potions, early crafting materials, one Camp Kit and the Pioneer portrait frame.
    /// No gear. The carry-over lives on the device <see cref="AccountWallet"/> (<see cref="AccountWallet.DemoCompletedUtc"/>,
    /// <see cref="AccountWallet.PioneerClaimed"/>), never in a save, because demo chapters run on throwaway preset saves.
    /// Pure: the caller (the StorylineRunner, GG-T2926) persists the wallet and the save.
    /// </summary>
    public static class PioneerPack
    {
        /// <summary>The storyline CarryOver flag (<see cref="StorylineDef.CarryOver"/>) that records a demo completion.</summary>
        public const string CarryOverFlag = "PioneerPack";

        /// <summary>The cosmetic badge (Resources/UI/cosmetics.json, source <see cref="Cosmetics.Pioneer"/>).</summary>
        public const string FrameId = "frame_pioneer";

        /// <summary>Camp Kits granted (still capped by <see cref="CampKits.Cap"/>).</summary>
        public const int CampKitCount = 1;

        /// <summary>The highest Merchant tier (<see cref="ItemDef.ShopTier"/>) a pack item may come from: tier 2 opens on
        /// clearing region 1 (Tithe Moors), so the pack never holds anything past what region 1's clear opens
        /// (Tithe Moors/Reddenwood-tier).</summary>
        public const int MaxShopTier = 2;

        /// <summary>
        /// The pack's items. A static def rather than a Resources json on purpose: it is a fixed, one-time grant of a
        /// handful of ids, checked against items.json by <see cref="Validate"/>; a data file would need its own loader and
        /// Resources entry for no tuning benefit, and the player-facing words come from Prose (GG-T2937), not from here.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, int> Items = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            { "healing_potion_basic", 5 },
            { "hi_potion", 2 },
            { "mat_iron_ore", 6 },
            { "mat_leather", 4 },
            { "mat_cloth", 4 },
            { "mat_wood_plank", 4 },
            { "mat_wolf_pelt", 2 },
        };

        /// <summary>Records that a storyline whose CarryOver lists <see cref="CarryOverFlag"/> ended. Only the first
        /// completion is kept. True when the wallet changed.</summary>
        public static bool RecordDemoCompleted(AccountWallet w, DateTime utc)
        {
            if (w == null || w.DemoCompletedUtc != null) return false;
            w.DemoCompletedUtc = utc;
            w.UpdatedUtc = utc;
            return true;
        }

        /// <summary>GG-T3726: takes a finished Prologue over from its own wallet: the completion only, never its Shards or
        /// cosmetics. True when <paramref name="w"/> changed.</summary>
        public static bool CarryOver(AccountWallet w, AccountWallet prologue, DateTime utc) =>
            prologue?.DemoCompletedUtc != null && RecordDemoCompleted(w, utc);

        /// <summary>Whether <paramref name="storyline"/> carries the Pioneer Pack over when it ends.</summary>
        public static bool CarriesOver(StorylineDef storyline) =>
            storyline?.CarryOver != null && storyline.CarryOver.Contains(CarryOverFlag, StringComparer.Ordinal);

        /// <summary>The pack is waiting: the demo was finished on this login, it has not been claimed, and this is not the
        /// demo running. <paramref name="demoActive"/> is App's Demo.Active (Meta cannot see App).</summary>
        public static bool Due(AccountWallet w, bool demoActive) =>
            w != null && !demoActive && w.DemoCompletedUtc != null && !w.PioneerClaimed;

        /// <summary>Grants the pack once: the items (ids missing from <paramref name="c"/> are skipped) and Camp Kit into
        /// <paramref name="s"/>, the frame into the wallet, then sets <see cref="AccountWallet.PioneerClaimed"/>. False
        /// (nothing granted) when the demo wasn't finished or the pack was already claimed.</summary>
        public static bool Claim(AccountWallet w, SaveData s, ContentDb c)
        {
            if (w == null || s == null || w.DemoCompletedUtc == null || w.PioneerClaimed) return false;
            w.Normalize();
            foreach (var kv in Items)
                if (kv.Value > 0 && (c == null || c.Items.ContainsKey(kv.Key))) s.AddItem(kv.Key, kv.Value);
            CampKits.Earn(s, CampKitCount);
            w.Cosmetics.Add(FrameId);
            w.PioneerClaimed = true;
            return true;
        }

        /// <summary>Every problem with the pack against the content (empty = valid): each item exists, is a consumable or
        /// crafting material (no gear), and is sold by the Merchant at tier <see cref="MaxShopTier"/> or below; the frame
        /// (when <paramref name="cosmetics"/> is given) is a Frame with the pioneer source.</summary>
        public static List<string> Validate(ContentDb c, IEnumerable<CosmeticDef> cosmetics = null)
        {
            var p = new List<string>();
            if (c == null) { p.Add("pioneer pack: no content"); return p; }
            foreach (var kv in Items)
            {
                if (kv.Value <= 0) p.Add($"pioneer pack: '{kv.Key}' count {kv.Value} must be positive");
                if (!c.Items.TryGetValue(kv.Key, out var i)) { p.Add($"pioneer pack: unknown item '{kv.Key}'"); continue; }
                if (i.Type != ItemType.Consumable && i.Type != ItemType.CraftingMaterial) p.Add($"pioneer pack: '{kv.Key}' is {i.Type}, not a consumable or material");
                if (!i.SoldByVendor || VendorTiers.ShopTier(i) > MaxShopTier) p.Add($"pioneer pack: '{kv.Key}' is past region 1 (not a Merchant tier 1-{MaxShopTier} item)");
            }
            if (cosmetics != null)
            {
                var frame = cosmetics.FirstOrDefault(x => x?.Id == FrameId);
                if (frame == null) p.Add($"pioneer pack: cosmetic '{FrameId}' missing");
                else if (frame.Kind != CosmeticKind.Frame || !frame.Has(Cosmetics.Pioneer)) p.Add($"pioneer pack: '{FrameId}' must be a Frame with the pioneer source");
            }
            return p;
        }
    }
}
