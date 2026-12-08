using System;
using System.Collections.Generic;
using System.Linq;

namespace Convergence.Core.Content
{
    /// <summary>A season pass season (seasons.json, GG-T1462). The pass fills with XP from play only (a won stage, a Crucible
    /// wave), never from money; each tier pays a free reward, and a premium one once the account owns <see cref="ProductId"/>
    /// (bought for money or for <see cref="PremiumShards"/>). Rules in <c>Meta/SeasonPass</c>.</summary>
    public sealed class SeasonDef
    {
        public string Id;
        public string Name;
        /// <summary>When it opens and closes (UTC); null is open from the start, or never closing.</summary>
        public DateTime? StartUtc;
        public DateTime? EndUtc;
        /// <summary>The non-consumable <c>StoreCatalog</c> product whose ownership is this season's premium track.</summary>
        public string ProductId;
        /// <summary>The premium track's price in Mana Shards, beside the real-money product.</summary>
        public int PremiumShards;
        /// <summary>Pass XP for each battle won outside the Crucible, plus <see cref="XpFirstClear"/> on a stage's first clear.</summary>
        public int XpPerWin;
        public int XpFirstClear;
        /// <summary>Pass XP for each Crucible wave cleared.</summary>
        public int XpPerCrucibleWave;
        /// <summary>The tiers in order; tier N (1-based) is reached at its <see cref="SeasonTierDef.Xp"/> total.</summary>
        public List<SeasonTierDef> Tiers = new List<SeasonTierDef>();
    }

    public sealed class SeasonTierDef
    {
        /// <summary>The season's total pass XP that reaches this tier; rises every tier.</summary>
        public int Xp;
        public SeasonRewardDef Free;
        public SeasonRewardDef Premium;
    }

    /// <summary>What one tier's track pays: any of gold, a crafting material, earned Summon Tickets, Mana Shards and a
    /// cosmetic.</summary>
    public sealed class SeasonRewardDef
    {
        public int Gold;
        /// <summary>A crafting material and how many.</summary>
        public string Item;
        public int Count;
        public int Tickets;
        public int Shards;
        /// <summary>A cosmetic id (<c>cosmetics.json</c>), whose own passTier must be this tier.</summary>
        public string Cosmetic;

        public bool IsEmpty => Gold <= 0 && string.IsNullOrEmpty(Item) && Tickets <= 0 && Shards <= 0 && string.IsNullOrEmpty(Cosmetic);
    }

    public static class SeasonContent
    {
        /// <summary>seasons.json on its own: names, XP rates, rising tiers, rewards that pay something and name a real
        /// crafting material, and seasons that don't overlap. The product and cosmetics are checked in Meta.</summary>
        public static void Validate(ContentDb db, List<string> p)
        {
            foreach (var s in db.SeasonOrder)
            {
                if (s == null) { p.Add("seasons: an empty row"); continue; }
                string at = $"season {s.Id}";
                if (string.IsNullOrWhiteSpace(s.Name)) p.Add($"{at}: needs a Name");
                if (string.IsNullOrWhiteSpace(s.ProductId)) p.Add($"{at}: needs a ProductId");
                if (s.PremiumShards <= 0) p.Add($"{at}: needs a PremiumShards price");
                if (s.XpPerWin <= 0 || s.XpFirstClear < 0 || s.XpPerCrucibleWave <= 0) p.Add($"{at}: XpPerWin and XpPerCrucibleWave must be positive, XpFirstClear not negative");
                if (s.StartUtc != null && s.EndUtc != null && s.EndUtc <= s.StartUtc) p.Add($"{at}: EndUtc must be after StartUtc");
                if (s.Tiers == null || s.Tiers.Count == 0) { p.Add($"{at}: needs Tiers"); continue; }
                int last = 0;
                for (int i = 0; i < s.Tiers.Count; i++)
                {
                    var t = s.Tiers[i];
                    string tier = $"{at} tier {i + 1}";
                    if (t == null) { p.Add($"{tier}: empty"); continue; }
                    if (t.Xp <= last) p.Add($"{tier}: Xp {t.Xp} must rise above {last}");
                    last = Math.Max(last, t.Xp);
                    Reward(db, t.Free, $"{tier} Free", p);
                    Reward(db, t.Premium, $"{tier} Premium", p);
                }
            }
            var dated = db.SeasonOrder.Where(s => s != null).ToList();
            for (int i = 0; i < dated.Count; i++)
                for (int j = i + 1; j < dated.Count; j++)
                    if ((dated[i].StartUtc ?? DateTime.MinValue) < (dated[j].EndUtc ?? DateTime.MaxValue)
                        && (dated[j].StartUtc ?? DateTime.MinValue) < (dated[i].EndUtc ?? DateTime.MaxValue))
                        p.Add($"seasons {dated[i].Id} and {dated[j].Id} overlap");
        }

        private static void Reward(ContentDb db, SeasonRewardDef r, string at, List<string> p)
        {
            if (r == null || r.IsEmpty) { p.Add($"{at}: pays nothing"); return; }
            if (r.Gold < 0 || r.Count < 0 || r.Tickets < 0 || r.Shards < 0) p.Add($"{at}: negative number");
            if (string.IsNullOrEmpty(r.Item) != (r.Count <= 0)) p.Add($"{at}: an Item and a positive Count go together");
            if (!string.IsNullOrEmpty(r.Item) && (!db.Items.TryGetValue(r.Item, out var item) || item.Type != ItemType.CraftingMaterial))
                p.Add($"{at}: Item '{r.Item}' is not a crafting material");
        }
    }
}
