using Convergence.Core.Content;
using Convergence.Meta;

namespace Convergence.App
{
    /// <summary>
    /// GG-T2682 (§34.5.5): one of a settlement's own vendors on the shared vendor screen (<see cref="VendorPage"/>): Buy and
    /// Exit over its portrait. Buy opens <see cref="ShopScreen"/> on this vendor's shelf (<see cref="SettlementShop.Stock"/>),
    /// items found only at this settlement. Reached from the camped hub's settlement section (<c>settlement-services</c>).
    /// </summary>
    public sealed class SettlementVendorPage : VendorPage
    {
        private readonly SettlementDef town;
        private readonly SettlementVendorDef vendor;

        public SettlementVendorPage(SettlementDef town, SettlementVendorDef vendor)
        {
            this.town = town;
            this.vendor = vendor;
        }

        public override string Id => "settlement-vendor-" + vendor?.Id;
        protected override string Title => SettlementShop.Name(C, vendor);
        /// <summary>The settlement it trades in, under the title.</summary>
        protected override string Subtitle => HubScreen.SettlementName(null, town);
        protected override string Portrait => vendor?.Portrait;
        protected override RowKind Emblem => RowKind.Shop;
        /// <summary>No station lesson: it is the Merchant's Buy list, on a shelf of its own.</summary>
        protected override string TipStation => null;
        protected override VendorMenuSpec Menu
        {
            get
            {
                var spec = SettlementShop.Menu(C, vendor);
                spec.ExitCaption = UiText.Get("vendor/exit-settlement");
                return spec;
            }
        }

        protected override void Open(VendorRow row)
        {
            if (row.Kind == VendorRowKind.Buy) App.Router.Push(new ShopScreen(vendor));
        }
    }
}
