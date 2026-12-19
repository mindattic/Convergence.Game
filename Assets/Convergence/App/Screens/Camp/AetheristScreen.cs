using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>The Aetherist's counter (GG-T624): buy Aetherite Dust with gold, refine it into Aetherite Shards. The
    /// only station whose two actions are both currency exchanges — no recipes, no gear. Opened on Buy or Refine from the
    /// Manasmith's vendor menu (<see cref="AetheristPage"/>, GG-T2225).</summary>
    public sealed class AetheristScreen : HubPage
    {
        private readonly bool refining;

        public AetheristScreen(bool refining = false) => this.refining = refining;

        public override string Id => refining ? "aetherist-refining" : "aetherist";
        protected override string Title => refining ? UiText.Get("vendor/aetherist/refine") : UiText.Get("vendor/aetherist/buy-dust");
        protected override string Backdrop => "desert";

        private int buyAmount = 10;
        private int refineAmount = 1;

        protected override void BuildBody(VisualElement body)
        {
            int dust = DustEconomy.Have(S);
            int shards = DiamondExchange.Have(S);
            int maxBuy = DustEconomy.MaxBuy(C, S);
            int maxRefine = DustEconomy.MaxRefine(C, S);
            // GG-T2577: after a buy or refine the steppers come back within the new maximum, not above it.
            buyAmount = Math.Max(1, Math.Min(buyAmount, Math.Max(1, maxBuy)));
            refineAmount = Math.Max(1, Math.Min(refineAmount, Math.Max(1, maxRefine)));

            var bal = Ui.Panel(body, null, false, "aetherist-balance");
            var wallet = Ui.Actions(bal);
            wallet.name = "aetherist-wallet";
            Ui.TapTip(Ui.Chip($"{DustEconomy.DustName}: {Ui.Count(dust)}", wallet, RowKind.Station, name: "aetherist-dust-count"), "mana_dust", acts: false); // GG-T2769
            Ui.TapTip(Ui.Chip($"{ShardText.Plural}: {Ui.Count(shards)}", wallet, RowKind.Diamond, tone: "gold", name: "aetherist-shard-count"), "aetherite_shard", acts: false);
            var greet = ShopBark(C, "aetherist/greet");
            if (greet != null) Ui.Para(greet, bal, "dim");

            var action = refining ? RefinePanel(body, dust, maxRefine) : BuyPanel(body, maxBuy);

            Ui.Note(UiText.Get("vendor/aetherist/rate", ("n", DustEconomy.DustPerShard), ("dust", DustEconomy.DustName), ("shard", ShardText.Name), ("gold", DustEconomy.GoldPerDust)) +
                " " + UiText.Get("vendor/aetherist/rate-shards", ("shards", ShardText.Plural), ("store", ShardText.Store)), action);
        }

        private VisualElement BuyPanel(VisualElement body, int maxBuy)
        {
            var buy =Ui.Panel(body, UiText.Get("vendor/aetherist/buy-panel"), false, "aetherist-buy-panel");
            var pick = Ui.Actions(buy);
            var buyCount = Ui.Stepper(pick, Ui.Count(buyAmount), () => { buyAmount = Math.Max(1, buyAmount - 1); Refresh(); }, () => { buyAmount += 1; Refresh(); }, out var buyMinus, out var buyPlus, "gold");
            buyMinus.name = "aetherist-buy-minus";
            buyCount.name = "aetherist-buy-amount";
            buyPlus.name = "aetherist-buy-plus";
            Ui.SetEnabled(buyMinus, buyAmount > 1);
            var maxBuyBtn = RowIcon.IconButton(UiText.Get("vendor/max"), RowKind.Enter, () => { buyAmount = Math.Max(1, maxBuy); Refresh(); }, "btn--small", pick, null, Art.UiIcon("chrome-max"));
            maxBuyBtn.name = "aetherist-buy-max";
            Ui.SetEnabled(maxBuyBtn, maxBuy > 0);
            Ui.Field(UiText.Get("vendor/costs"), Ui.Gold(DustEconomy.GoldFor(buyAmount)), buy, S.Gold >= DustEconomy.GoldFor(buyAmount) ? null : "bad", "aetherist-buy-quote");
            var buyBtn = RowIcon.IconButton(UiText.Get("vendor/aetherist/buy", ("n", Ui.Count(buyAmount)), ("dust", DustEconomy.DustName)), RowKind.Confirm, () => Done(DustEconomy.Buy(C, S, buyAmount), true, "ui.buy"), "btn--primary", buy);
            buyBtn.name = "aetherist-buy";
            Ui.Commit(buyBtn, () => UiText.Get("vendor/aetherist/buy-commit", ("gold", Ui.Gold(DustEconomy.GoldFor(buyAmount))), ("n", Ui.Count(buyAmount)), ("dust", DustEconomy.DustName))); // GG-T2783
            Ui.SetEnabled(buyBtn, buyAmount <= maxBuy);
            return buy;
        }

        private VisualElement RefinePanel(VisualElement body, int dust, int maxRefine)
        {
            var refine =Ui.Panel(body, UiText.Get("vendor/aetherist/refine-panel", ("shards", ShardText.Plural)), false, "aetherist-refine-panel");
            var rpick = Ui.Actions(refine);
            var refineCount = Ui.Stepper(rpick, Ui.Count(refineAmount), () => { refineAmount = Math.Max(1, refineAmount - 1); Refresh(); }, () => { refineAmount += 1; Refresh(); }, out var refineMinus, out var refinePlus, "gold");
            refineMinus.name = "aetherist-refine-minus";
            refineCount.name = "aetherist-refine-amount";
            refinePlus.name = "aetherist-refine-plus";
            Ui.SetEnabled(refineMinus, refineAmount > 1);
            var maxRefineBtn = RowIcon.IconButton(UiText.Get("vendor/max"), RowKind.Enter, () => { refineAmount = Math.Max(1, maxRefine); Refresh(); }, "btn--small", rpick, null, Art.UiIcon("chrome-max"));
            maxRefineBtn.name = "aetherist-refine-max";
            Ui.SetEnabled(maxRefineBtn, maxRefine > 0);
            Ui.Field(UiText.Get("vendor/needs"), $"{Ui.Count(refineAmount * DustEconomy.DustPerShard)} {DustEconomy.DustName}", refine,
                dust >= refineAmount * DustEconomy.DustPerShard ? null : "bad", "aetherist-refine-quote");
            var refineBtn = RowIcon.IconButton(UiText.Get("vendor/aetherist/refine-button", ("shards", ShardText.Of(refineAmount))), RowKind.Confirm, () =>
            {
                // GG-T2577: short of Dust, the Aetherist says so ("Not enough dust...") instead of the button doing nothing.
                if (dust < refineAmount * DustEconomy.DustPerShard)
                {
                    GameApp.I?.Audio?.Sfx("ui.error");
                    App.Toast(ShopBark(C, "aetherist/short") ?? UiText.Get("vendor/aetherist/short", ("dust", DustEconomy.DustName)), 2.6f);
                    return;
                }
                var r = DustEconomy.Refine(C, S, refineAmount);
                var bark = r.Ok ? ShopBark(C, "aetherist/refine") : null;
                Done(r, true, "ui.diamond");
                if (bark != null) App.Toast(bark, 2.6f);
            }, "btn--primary", refine);
            refineBtn.name = "aetherist-refine";
            Ui.Commit(refineBtn, () => UiText.Get("vendor/aetherist/refine-commit", ("n", Ui.Count(refineAmount * DustEconomy.DustPerShard)), ("dust", DustEconomy.DustName), ("shards", ShardText.Of(refineAmount)))); // GG-T2783
            Ui.SetEnabled(refineBtn, refineAmount <= maxRefine || dust < refineAmount * DustEconomy.DustPerShard);
            return refine;
        }

        /// <summary>A random line for this shop occasion, or null with nothing authored for it yet.</summary>
        private static string ShopBark(ContentDb c, string key) =>
            c != null && c.ShopBarks.TryGetValue(key, out var lines) && lines.Count > 0 ? lines[UnityEngine.Random.Range(0, lines.Count)] : null;
    }
}
