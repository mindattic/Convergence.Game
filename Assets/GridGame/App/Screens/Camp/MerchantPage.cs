using Convergence.Meta;

namespace Convergence.App
{
    /// <summary>
    /// The Merchant on the shared vendor screen (GG-T2223, docs/DESIGN_SYSTEM.md §3.1): Buy, Sell, Talk, Exit over his
    /// portrait. Buy and Sell open <see cref="ShopScreen"/> (the Bargain shelf is the first section of Buy); Back from
    /// either returns here.
    /// </summary>
    public sealed class MerchantPage : VendorPage
    {
        public override string Id => "merchant";
        protected override string Title => "Merchant";
        protected override string Npc => CampNpcs.Merchant;
        protected override string Portrait => CampNpcs.Merchant + "-00";
        protected override RowKind Emblem => RowKind.Shop;
        /// <summary>The Merchant's lesson (+ then Buy) waits on the Buy list, where its controls are.</summary>
        protected override string TipStation => null;

        protected override VendorMenuSpec Menu => new VendorMenuSpec
        {
            Name = "Merchant",
            BuyCaption = "Potions, gear and bottles, with a shelf of worn bargains first.",
            SellCaption = "Sell anything in your pack for gold.",
            TalkCaption = "Ask the Merchant about the road.",
        };

        protected override void Open(VendorRow row) => App.Router.Push(new ShopScreen(row.Kind == VendorRowKind.Sell));
    }
}
