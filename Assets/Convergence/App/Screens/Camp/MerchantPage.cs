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
        protected override string Title => UiText.Get("vendor/merchant/name");
        protected override string Npc => CampNpcs.Merchant;
        protected override string Portrait => CampFaces.Of(CampNpcs.Merchant);
        protected override RowKind Emblem => RowKind.Shop;
        /// <summary>The Merchant's lesson (+ then Buy) waits on the Buy list, where its controls are.</summary>
        protected override string TipStation => null;

        protected override VendorMenuSpec Menu => new VendorMenuSpec
        {
            Name = UiText.Get("vendor/merchant/name"),
            BuyCaption = UiText.Get("vendor/merchant/buy-caption"),
            SellCaption = UiText.Get("vendor/merchant/sell-caption"),
            TalkCaption = UiText.Get("vendor/merchant/talk"),
        };

        protected override void Open(VendorRow row) => App.Router.Push(new ShopScreen(row.Kind == VendorRowKind.Sell));
    }
}
