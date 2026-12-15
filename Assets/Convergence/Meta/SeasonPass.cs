using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>A save's season pass (GG-T1462): the season it is filling, its pass XP and the tiers claimed on each track.
    /// Save v32: an older save starts with none.</summary>
    public sealed class PassSave
    {
        /// <summary>The <see cref="SeasonDef.Id"/> these XP and claims belong to; another season starts over.</summary>
        public string Season;
        public int Xp;
        /// <summary>Tiers (1-based) whose free and premium rewards were claimed.</summary>
        public HashSet<int> ClaimedFree = new HashSet<int>();
        public HashSet<int> ClaimedPremium = new HashSet<int>();
    }

    public enum PassTrack { Free, Premium }

    /// <summary>
    /// The season pass rules (GG-T1462, seasons.json). Pass XP comes only from play, at <see cref="BattleFactory.Commit"/>:
    /// <see cref="SeasonDef.XpPerWin"/> a battle won (plus <see cref="SeasonDef.XpFirstClear"/> on a first clear) and
    /// <see cref="SeasonDef.XpPerCrucibleWave"/> a Crucible wave cleared; money never buys XP or tiers. Every tier reached
    /// pays its free reward to anyone; its premium reward once the account wallet owns the season's
    /// <see cref="SeasonDef.ProductId"/>, either bought in the store (the catalogue's non-consumable, granted by
    /// <see cref="AccountWallets.Grant"/>) or with Shards (<see cref="BuyPremiumWithShards"/>). Bots earn XP through the
    /// same commit and may claim, but nothing in a bot buys premium. A save on an older season starts the current one at
    /// 0 XP with nothing claimed. Pure: callers persist the save and the wallet.
    /// </summary>
    public static class SeasonPass
    {
        /// <summary>The season open at <paramref name="utc"/> (the first in file order), or null between seasons.</summary>
        public static SeasonDef Current(ContentDb c, DateTime utc) =>
            c?.SeasonOrder.FirstOrDefault(x => x != null && (x.StartUtc == null || utc >= x.StartUtc.Value) && (x.EndUtc == null || utc < x.EndUtc.Value));

        /// <summary>Puts the save's pass on the current season, starting it over when the season changed. Returns the
        /// current season, or null when none is open (the pass is left as it was).</summary>
        public static SeasonDef Sync(ContentDb c, SaveData s, DateTime utc)
        {
            var season = Current(c, utc);
            if (season == null || s == null) return season;
            s.Pass ??= new PassSave();
            s.Pass.ClaimedFree ??= new HashSet<int>();
            s.Pass.ClaimedPremium ??= new HashSet<int>();
            if (!string.Equals(s.Pass.Season, season.Id, StringComparison.OrdinalIgnoreCase))
                s.Pass = new PassSave { Season = season.Id };
            return season;
        }

        /// <summary>Tiers reached with <paramref name="xp"/> pass XP (0 before the first).</summary>
        public static int Tier(SeasonDef season, int xp) => season?.Tiers?.Count(t => t != null && xp >= t.Xp) ?? 0;

        /// <summary>The pass XP a finished battle earns: waves cleared in the Crucible, else a win and a first clear.</summary>
        public static int XpFor(SeasonDef season, BattleReport rep)
        {
            if (season == null || rep == null) return 0;
            if (rep.Crucible) return Math.Max(0, rep.CrucibleWaves) * season.XpPerCrucibleWave;
            return rep.Victory ? season.XpPerWin + (rep.FirstClear ? season.XpFirstClear : 0) : 0;
        }

        /// <summary>Adds a finished battle's pass XP to the current season (<see cref="XpFor"/>) and returns it.</summary>
        public static int AfterBattle(ContentDb c, SaveData s, BattleReport rep, DateTime utc)
        {
            var season = Sync(c, s, utc);
            int xp = XpFor(season, rep);
            if (xp <= 0) return 0;
            s.Pass.Xp = MathUtil.SaturatingAdd(Math.Max(0, s.Pass.Xp), xp);
            return xp;
        }

        public static bool IsPremium(AccountWallet w, SeasonDef season) => season != null && StoreCatalog.Owns(w, season.ProductId);

        public static bool CanBuyPremiumWithShards(AccountWallet w, SeasonDef season) =>
            season != null && season.PremiumShards > 0 && StoreCatalog.Of(season.ProductId) != null
            && !IsPremium(w, season) && AccountWallets.CanSpend(w, season.PremiumShards);

        /// <summary>Unlocks <paramref name="season"/>'s premium track for <see cref="SeasonDef.PremiumShards"/> from the
        /// wallet, all or nothing: the wallet then owns its product, as a store purchase would leave it, so the store won't
        /// sell it again. False (nothing changed) when already premium or short of Shards.</summary>
        public static bool BuyPremiumWithShards(AccountWallet w, SeasonDef season, DateTime utc)
        {
            if (!CanBuyPremiumWithShards(w, season)) return false;
            w.Normalize();
            if (!AccountWallets.Spend(w, season.PremiumShards)) return false;
            w.Owned.Add(season.ProductId);
            w.UpdatedUtc = utc;
            DiamondExchange.WalletDirty = true;
            return true;
        }

        public static SeasonRewardDef Reward(SeasonDef season, int tier, PassTrack track)
        {
            var t = season?.Tiers != null && tier >= 1 && tier <= season.Tiers.Count ? season.Tiers[tier - 1] : null;
            return track == PassTrack.Free ? t?.Free : t?.Premium;
        }

        public static bool Claimed(SaveData s, int tier, PassTrack track) =>
            (track == PassTrack.Free ? s?.Pass?.ClaimedFree : s?.Pass?.ClaimedPremium)?.Contains(tier) == true;

        /// <summary>Why tier <paramref name="tier"/>'s <paramref name="track"/> reward can't be claimed now, or null when it can:
        /// a season is open, the tier is reached, it isn't claimed yet, premium is owned for the premium track, and a cosmetic
        /// has a wallet to land in.</summary>
        public static string CantClaim(ContentDb c, SaveData s, AccountWallet w, int tier, PassTrack track, DateTime utc)
        {
            if (s == null) return "No save";
            var season = Sync(c, s, utc);
            if (season == null) return "No season is running";
            var reward = Reward(season, tier, track);
            if (reward == null) return "No such tier";
            if (Tier(season, s.Pass.Xp) < tier) return $"Reach tier {tier} first";
            if (Claimed(s, tier, track)) return "Already claimed";
            if (track == PassTrack.Premium && !IsPremium(w, season)) return "Needs the premium pass";
            if (!string.IsNullOrEmpty(reward.Cosmetic) && w == null) return "Cosmetics need the account wallet";
            return null;
        }

        /// <summary>Claims tier <paramref name="tier"/>'s <paramref name="track"/> reward (<see cref="CantClaim"/>): gold and
        /// materials into the save, Tickets as earned ones, Shards where the save keeps them, a cosmetic onto the wallet.
        /// Returns the reward paid, or null (nothing changed).</summary>
        public static SeasonRewardDef Claim(ContentDb c, SaveData s, AccountWallet w, int tier, PassTrack track, DateTime utc)
        {
            if (CantClaim(c, s, w, tier, track, utc) != null) return null;
            var r = Reward(Current(c, utc), tier, track);
            (track == PassTrack.Free ? s.Pass.ClaimedFree : s.Pass.ClaimedPremium).Add(tier);
            if (r.Gold > 0) s.Gold += r.Gold;
            if (!string.IsNullOrEmpty(r.Item) && r.Count > 0) s.AddItem(r.Item, r.Count);
            SummonTickets.Earn(s, r.Tickets);
            if (r.Shards > 0) DiamondExchange.Add(s, r.Shards);
            if (!string.IsNullOrEmpty(r.Cosmetic))
            {
                w.Normalize();
                if (w.Cosmetics.Add(r.Cosmetic))
                {
                    w.UpdatedUtc = utc;
                    DiamondExchange.WalletDirty = true;
                }
            }
            return r;
        }

        /// <summary>How many rewards could be claimed now (<see cref="CantClaim"/> is null), without syncing the save: a pass
        /// still on an older season has none. The Shop tab's badge and the hub's pass row (GG-T1463).</summary>
        public static int Claimable(ContentDb c, SaveData s, AccountWallet w, DateTime utc)
        {
            var season = Current(c, utc);
            if (season == null || s?.Pass == null || !string.Equals(s.Pass.Season, season.Id, StringComparison.OrdinalIgnoreCase)) return 0;
            bool premium = IsPremium(w, season);
            int n = 0, reached = Tier(season, s.Pass.Xp);
            for (int tier = 1; tier <= reached; tier++)
                foreach (PassTrack track in new[] { PassTrack.Free, PassTrack.Premium })
                {
                    var r = Reward(season, tier, track);
                    if (r == null || Claimed(s, tier, track) || (track == PassTrack.Premium && !premium)) continue;
                    if (string.IsNullOrEmpty(r.Cosmetic) || w != null) n++;
                }
            return n;
        }

        /// <summary>Claims every reward that can be claimed now, free track first, tier by tier; returns how many.</summary>
        public static int ClaimAll(ContentDb c, SaveData s, AccountWallet w, DateTime utc)
        {
            var season = Sync(c, s, utc);
            if (season == null) return 0;
            int n = 0;
            foreach (PassTrack track in new[] { PassTrack.Free, PassTrack.Premium })
                for (int tier = 1; tier <= season.Tiers.Count; tier++)
                    if (Claim(c, s, w, tier, track, utc) != null) n++;
            return n;
        }

        /// <summary>seasons.json against the store and cosmetic catalogues (empty = valid): each season's product is a
        /// catalogue non-consumable no other season shares, each reward cosmetic is a pass cosmetic whose passTier is its
        /// tier, and every pass cosmetic is paid by some season.</summary>
        public static List<string> Validate(ContentDb c, IReadOnlyList<CosmeticDef> cosmetics)
        {
            var p = new List<string>();
            var byId = (cosmetics ?? Array.Empty<CosmeticDef>()).Where(x => x?.Id != null).GroupBy(x => x.Id).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
            var paid = new HashSet<string>(StringComparer.Ordinal);
            var products = new HashSet<string>(StringComparer.Ordinal);
            foreach (var season in c?.SeasonOrder ?? new List<SeasonDef>())
            {
                if (season == null) continue;
                string at = $"season {season.Id}";
                var product = StoreCatalog.Of(season.ProductId);
                if (product == null || product.Type != ProductType.NonConsumable) p.Add($"{at}: ProductId '{season.ProductId}' is not a non-consumable store product");
                if (season.ProductId != null && !products.Add(season.ProductId)) p.Add($"{at}: ProductId '{season.ProductId}' is another season's");
                for (int tier = 1; tier <= (season.Tiers?.Count ?? 0); tier++)
                    foreach (PassTrack track in new[] { PassTrack.Free, PassTrack.Premium })
                    {
                        string id = Reward(season, tier, track)?.Cosmetic;
                        if (string.IsNullOrEmpty(id)) continue;
                        paid.Add(id);
                        if (!byId.TryGetValue(id, out var cos)) p.Add($"{at} tier {tier} {track}: unknown cosmetic '{id}'");
                        else if (!cos.Has(Cosmetics.Pass) || cos.PassTier != tier) p.Add($"{at} tier {tier} {track}: cosmetic '{id}' needs the pass source and passTier {tier}");
                    }
            }
            foreach (var cos in byId.Values)
                if (cos.Has(Cosmetics.Pass) && !paid.Contains(cos.Id)) p.Add($"cosmetic {cos.Id}: pass source but no season tier pays it");
            return p;
        }
    }
}
