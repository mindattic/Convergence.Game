using System;
using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// The season pass (GG-T1463, rules in <see cref="SeasonPass"/>): the season's tier, its pass XP filling toward the next
    /// tier, the premium unlock at both prices (the store product through the store's gate, or Mana Shards), Claim all, and
    /// one card per tier with its free and premium rewards and a Claim button each. Its own page from the hub's pass row, and
    /// the Shop's Pass tab hosts the same body (<see cref="HubPage.BuildAsTab"/>).
    /// </summary>
    public sealed class SeasonPassScreen : HubPage
    {
        /// <summary>The XP bar's last shown fill: a rebuild eases it from there to the pass's XP, the first one from empty.</summary>
        private float shownFill;
        /// <summary>The tier card just claimed from, popped when the rebuilt list shows it.</summary>
        private string popName;

        public override string Id => "season-pass";
        protected override string Title => "Season Pass";
        protected override string Backdrop => "cityruins";

        protected override void BuildBody(VisualElement body)
        {
            var utc = DateTime.UtcNow;
            var season = SeasonPass.Sync(C, S, utc);
            if (season == null)
            {
                var none = Ui.Panel(body, "Season Pass", false, "pass-panel");
                Ui.EmptyState(none, RowKind.Quest, "No season is running. The next one opens soon.", "pass-empty");
                return;
            }
            var w = DiamondExchange.Wallet;
            bool premium = SeasonPass.IsPremium(w, season);
            Progress(season, body);
            if (!premium) Premium(season, w, body);
            int ready = SeasonPass.Claimable(C, S, w, utc);
            if (ready > 0)
            {
                var all = RowIcon.IconButton($"Claim all ({ready})", RowKind.New, ClaimAll, "btn--primary", body);
                all.name = "pass-claim-all";
                Ui.Margin(all, bottom: Kit.Gap);
            }
            var scroll = Ui.List(body);
            scroll.name = "pass-tiers";
            int reached = SeasonPass.Tier(season, S.Pass.Xp);
            for (int tier = 1; tier <= season.Tiers.Count; tier++) TierCard(season, tier, reached, premium, w, scroll.contentContainer);
        }

        /// <summary>The season's name, tier and the XP bar toward the next tier (eased from its last fill), and how XP is earned.</summary>
        private void Progress(SeasonDef season, VisualElement body)
        {
            var panel = Ui.Panel(body, season.Name, false, "pass-progress");
            int xp = S.Pass.Xp, tier = SeasonPass.Tier(season, xp), count = season.Tiers.Count;
            Ui.Field("Tier", $"{tier}/{count}", panel, "gold", "pass-tier");
            int from = tier == 0 ? 0 : season.Tiers[tier - 1].Xp;
            float fill = 1f;
            string label = "Every tier reached";
            if (tier < count)
            {
                int to = season.Tiers[tier].Xp;
                fill = (xp - from) / (float)Math.Max(1, to - from);
                label = $"{Ui.Count(xp - from)}/{Ui.Count(to - from)} XP";
            }
            var bar = Ui.TapTip(Ui.ProgressBar(shownFill, panel, label, "pass-xp"), "pass-xp", acts: false); // GG-T2767
            float start = shownFill;
            shownFill = fill;
            if (!Mathf.Approximately(start, fill))
                App.StartCoroutine(Tween.Run(Timing.Emphasis, t => Ui.SetProgress(bar, Mathf.Lerp(start, fill, t)), Ease.Out));
            Ui.Caption($"+{season.XpPerWin} XP a battle won · +{season.XpFirstClear} on a first clear · +{season.XpPerCrucibleWave} a Crucible wave", panel, "dim").name = "pass-earn";
        }

        /// <summary>The premium unlock at both prices: the store product (its local price) and <see cref="SeasonDef.PremiumShards"/>.</summary>
        private void Premium(SeasonDef season, AccountWallet w, VisualElement body)
        {
            var panel = Ui.Panel(body, "Premium Track", false, "pass-premium");
            Ui.Para("Unlock the premium reward on every tier, including the ones you've already reached.", panel);
            var product = StoreCatalog.Sells(C, season.ProductId) ? StoreCatalog.Of(season.ProductId) : null;
            var store = DiamondStores.Current;
            var act = Ui.Actions(panel);
            if (product != null)
            {
                string price = DiamondStores.InFlight == product.Id ? "Processing" : store.PriceOf(product) ?? product.Price;
                var buy = RowIcon.IconButton($"Buy {price}", RowKind.Diamond, () => BuyWithMoney(season), "btn--primary", act);
                buy.name = "pass-buy";
                Ui.SetEnabled(buy, store.Connected && DiamondStores.InFlight == null);
            }
            var shards = RowIcon.IconButton($"Buy {ShardText.Of(season.PremiumShards)}", RowKind.Diamond, () => BuyWithShards(season), null, act);
            shards.name = "pass-buy-shards";
            Ui.SetEnabled(shards, SeasonPass.CanBuyPremiumWithShards(w, season));
            if (!AccountWallets.CanSpend(w, season.PremiumShards))
                Ui.Note($"You need {Ui.Count(season.PremiumShards - (w?.Diamonds ?? 0))} more {ShardText.Plural}.", panel).name = "pass-shards-short";
        }

        /// <summary>One tier: the XP that reaches it and a row per track with its reward and Claim, Claimed or why not.</summary>
        private void TierCard(SeasonDef season, int tier, int reached, bool premium, AccountWallet w, VisualElement list)
        {
            var card = Ui.Panel(list, $"Tier {tier}", false, "pass-tier-" + tier);
            Ui.Caption(tier <= reached ? "Reached" : $"{Ui.Count(season.Tiers[tier - 1].Xp)} XP", card, tier <= reached ? "good" : "dim");
            Track(season, tier, PassTrack.Free, reached, premium, w, card);
            Track(season, tier, PassTrack.Premium, reached, premium, w, card);
            if (card.name == popName)
            {
                popName = null;
                App.StartCoroutine(Tween.Pop(card, 1.06f, Timing.Standard));
            }
        }

        private void Track(SeasonDef season, int tier, PassTrack track, int reached, bool premium, AccountWallet w, VisualElement card)
        {
            var r = SeasonPass.Reward(season, tier, track);
            if (r == null || r.IsEmpty) return;
            string key = (track == PassTrack.Free ? "free-" : "premium-") + tier;
            var row = Ui.El("row", card);
            row.name = "pass-" + key;
            row.style.alignItems = Align.Center;
            var text = Ui.El("col grow", row);
            text.style.minWidth = 0;
            Ui.Caption(track == PassTrack.Free ? "Free" : "Premium", text, track == PassTrack.Free ? "dim" : "gold");
            Ui.Para(Describe(r), text).name = "pass-reward-" + key;
            if (SeasonPass.Claimed(S, tier, track)) { Ui.Caption("Claimed", row, "good").name = "pass-claimed-" + key; return; }
            if (track == PassTrack.Premium && !premium)
            {
                Ui.El(null, row).KindIcon(RowKind.Locked).name = "pass-locked-" + key;
                return;
            }
            if (tier > reached) return;
            var claim = RowIcon.IconButton("Claim", RowKind.New, () => Claim(tier, track), "btn--small btn--primary", row);
            claim.name = "pass-claim-" + key;
            Ui.SetEnabled(claim, SeasonPass.CantClaim(C, S, w, tier, track, DateTime.UtcNow) == null);
        }

        /// <summary>"500 G · Mana Dust ×3 · 1 Summon Ticket · 30 Mana Shards · 1 cosmetic".</summary>
        private string Describe(SeasonRewardDef r)
        {
            var parts = new List<string>();
            if (r.Gold > 0) parts.Add(Ui.Gold(r.Gold));
            if (!string.IsNullOrEmpty(r.Item) && r.Count > 0) parts.Add($"{C.TryItem(r.Item)?.Name ?? r.Item} ×{r.Count}");
            if (r.Tickets > 0) parts.Add(TicketText.Of(r.Tickets));
            if (r.Shards > 0) parts.Add(ShardText.Of(r.Shards));
            if (!string.IsNullOrEmpty(r.Cosmetic)) parts.Add("1 cosmetic");
            return string.Join(" · ", parts);
        }

        private void Claim(int tier, PassTrack track)
        {
            var w = DiamondExchange.Wallet;
            string why = SeasonPass.CantClaim(C, S, w, tier, track, DateTime.UtcNow);
            var r = why == null ? SeasonPass.Claim(C, S, w, tier, track, DateTime.UtcNow) : null;
            if (r == null)
            {
                App.Toast(why ?? "Can't claim that", 3f);
                App.Audio.Sfx("ui.error");
                return;
            }
            Saved();
            App.Toast($"Tier {tier}: {Describe(r)}", 2.2f);
            App.Audio.Sfx("ui.buy");
            popName = "pass-tier-" + tier;
            Refresh();
        }

        private void ClaimAll()
        {
            int n = SeasonPass.ClaimAll(C, S, DiamondExchange.Wallet, DateTime.UtcNow);
            if (n <= 0) { App.Audio.Sfx("ui.error"); return; }
            Saved();
            App.Toast(n == 1 ? "1 reward claimed" : $"{n} rewards claimed", 2.2f);
            App.Audio.Sfx("ui.buy");
            Refresh();
        }

        /// <summary>Saves the save, and the wallet when a cosmetic or Shards landed on it.</summary>
        private void Saved()
        {
            if (DiamondExchange.WalletDirty) App.PersistWallet();
            App.Persist();
        }

        private void BuyWithShards(SeasonDef season)
        {
            var w = DiamondExchange.Wallet;
            if (!SeasonPass.CanBuyPremiumWithShards(w, season))
            {
                App.Toast($"You need {ShardText.Of(season.PremiumShards)} for the premium track.", 3f);
                App.Audio.Sfx("ui.error");
                return;
            }
            Confirm.Show($"Unlock {season.Name}'s premium track for {ShardText.Of(season.PremiumShards)}?", "Buy", () =>
            {
                bool ok = SeasonPass.BuyPremiumWithShards(DiamondExchange.Wallet, season, DateTime.UtcNow);
                if (ok) App.PersistWallet();
                App.Toast(ok ? "Premium track unlocked" : $"Not enough {ShardText.Plural}.", ok ? 2.2f : 3f);
                App.Audio.Sfx(ok ? "ui.diamond" : "ui.error");
                Refresh();
            });
        }

        /// <summary>The store product through the Shard Store's gate (GG-T1559), as the Shop's offers buy theirs: age band,
        /// monthly limit, parental gate, then the store. The grant makes the wallet own the product.</summary>
        private void BuyWithMoney(SeasonDef season)
        {
            var w = DiamondExchange.Wallet;
            var store = DiamondStores.Current;
            var product = StoreCatalog.Sells(C, season.ProductId) ? StoreCatalog.Of(season.ProductId) : null;
            if (DiamondStores.InFlight != null || product == null) return;
            if (!store.Connected) { Answer(PurchaseResult.Of(PurchaseKind.Unavailable, store.Status, product.Id)); return; }
            if (SpendLimits.NeedsAge(w)) { SpendGate.AskAge(w, () => BuyWithMoney(season)); return; }
            var refusal = SpendLimits.Refusal(w, product, DateTime.UtcNow);
            if (refusal != null) { Answer(PurchaseResult.Of(PurchaseKind.Unavailable, refusal, product.Id)); return; }
            if (SpendLimits.NeedsParentalGate(w)) { SpendGate.Parental(() => Purchase(store, product)); return; }
            Purchase(store, product);
        }

        private void Purchase(IDiamondStore store, StoreProduct product)
        {
            if (DiamondStores.InFlight != null) return;
            DiamondStores.InFlight = product.Id;
            App.Audio.Sfx("ui.select");
            Refresh();
            store.Purchase(C, S, product, r => { DiamondStores.InFlight = null; Answer(r); });
        }

        private void Answer(PurchaseResult r)
        {
            if (r == null) return;
            App.Toast(r.Message, r.Ok ? 2.2f : 3f);
            App.Audio.Sfx(r.Ok ? "ui.diamond" : r.Kind == PurchaseKind.Pending || r.Kind == PurchaseKind.Cancelled ? "ui.select" : "ui.error");
            if (r.Ok && DiamondExchange.WalletDirty) App.PersistWallet();
            if (App.Router.Current == this || App.Router.Current == TabHost) Refresh();
        }
    }
}
