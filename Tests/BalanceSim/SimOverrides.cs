using System;
using System.Collections.Generic;
using System.IO;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using Newtonsoft.Json;

namespace Convergence.BalanceSim
{
    /// <summary>GG-T3090: <c>--overrides file.json</c>, balance multipliers applied in memory for one sim process; the content
    /// files are never written. Every field is optional and defaults to 1 (unchanged). Shape:
    /// <code>
    /// { "EnemyHp": 1.1, "EnemyStrike": 0.9, "GoldRewards": 1.2, "XpRewards": 1.0, "XpToNext": 1.15,
    ///   "ShopPrices": 1.0, "ShopPriceTiers": { "1": 0.8, "4": 1.25 } }
    /// </code>
    /// EnemyHp, EnemyStrike, GoldRewards and XpRewards multiply the running difficulty row (the battle's one scale on enemy
    /// HP, an enemy's blow on a hero, kill coins and kill XP); GoldRewards also multiplies every quest's gold reward. XpToNext
    /// multiplies <see cref="Formulas.XpToNext"/>. ShopPrices multiplies every item's BaseCost (the buy price everywhere, so sell
    /// and Bargain prices follow it), and ShopPriceTiers multiplies the items of a vendor tier (<see cref="VendorTiers.ShopTier"/>)
    /// on top of it.</summary>
    public sealed class SimOverrides
    {
        public float EnemyHp = 1f, EnemyStrike = 1f, GoldRewards = 1f, XpRewards = 1f, XpToNext = 1f, ShopPrices = 1f;
        public Dictionary<int, float> ShopPriceTiers = new Dictionary<int, float>();

        /// <summary>The <c>overrides</c> session tag (BALANCE_DATA.md 2): the file name and a short hash of its text, so each
        /// candidate's runs group together; null without a file.</summary>
        [JsonIgnore] public string Label;

        public static SimOverrides Load(string path)
        {
            if (string.IsNullOrEmpty(path)) return new SimOverrides();
            string text = File.ReadAllText(path);
            var o = JsonConvert.DeserializeObject<SimOverrides>(text) ?? new SimOverrides();
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                var hash = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text));
                o.Label = Path.GetFileName(path) + "@" + BitConverter.ToString(hash, 0, 4).Replace("-", "").ToLowerInvariant();
            }
            o.ShopPriceTiers ??= new Dictionary<int, float>();
            var bad = new List<string>();
            void Check(string name, float v) { if (!(v > 0f) || float.IsInfinity(v)) bad.Add(name); }
            Check(nameof(EnemyHp), o.EnemyHp); Check(nameof(EnemyStrike), o.EnemyStrike); Check(nameof(GoldRewards), o.GoldRewards);
            Check(nameof(XpRewards), o.XpRewards); Check(nameof(XpToNext), o.XpToNext); Check(nameof(ShopPrices), o.ShopPrices);
            foreach (var kv in o.ShopPriceTiers)
            {
                if (kv.Key < 1 || kv.Key > VendorTiers.Count) bad.Add($"{nameof(ShopPriceTiers)}[{kv.Key}] (tiers are 1..{VendorTiers.Count})");
                Check($"{nameof(ShopPriceTiers)}[{kv.Key}]", kv.Value);
            }
            if (bad.Count > 0) throw new ArgumentException($"{path}: every multiplier must be a positive number: {string.Join(", ", bad)}");
            return o;
        }

        public bool Any => EnemyHp != 1f || EnemyStrike != 1f || GoldRewards != 1f || XpRewards != 1f || XpToNext != 1f || ShopPrices != 1f
            || ShopPriceTiers.Count > 0;

        /// <summary>The process-wide part, once per process: the difficulty row <paramref name="difficulty"/> reads (the sim
        /// owns its process, so scaling the shared row object is in memory only) and the XpToNext scale.</summary>
        public void ApplyGlobal(int difficulty)
        {
            var row = DifficultyTable.At(difficulty);
            row.EnemyHp *= EnemyHp;
            row.EnemyDamage *= EnemyStrike;
            row.RewardGold *= GoldRewards;
            row.RewardXp *= XpRewards;
            Formulas.XpToNextScale = XpToNext;
        }

        /// <summary>The content part, on each freshly loaded <paramref name="c"/>: quest gold and item prices.</summary>
        public void ApplyContent(ContentDb c)
        {
            if (GoldRewards != 1f)
                foreach (var q in c.Quests.Values)
                    if (q != null && q.RewardGold > 0) q.RewardGold = DifficultyTable.Scale(q.RewardGold, GoldRewards, 1);
            if (ShopPrices == 1f && ShopPriceTiers.Count == 0) return;
            foreach (var item in c.Items.Values)
            {
                if (item == null || item.BaseCost <= 0) continue;
                float m = ShopPrices * (ShopPriceTiers.TryGetValue(VendorTiers.ShopTier(item), out var t) ? t : 1f);
                item.BaseCost = DifficultyTable.Scale(item.BaseCost, m, 1);
            }
        }
    }
}
