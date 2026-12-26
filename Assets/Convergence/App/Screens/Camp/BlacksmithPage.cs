using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Meta;

namespace Convergence.App
{
    /// <summary>
    /// The Blacksmith on the shared vendor screen (GG-T2224, docs/DESIGN_SYSTEM.md §3.1): Forge, Repair, Talk, Exit over
    /// his portrait. Forge opens <see cref="BlacksmithScreen"/> on Forge and Upgrade, Repair on Repair and Salvage; Back from
    /// either returns here. GG-T2965: once a settlement has restocked ore for him (<see cref="Restock.Stock"/>) a Buy row
    /// leads, opening <see cref="ShopScreen"/> on that shelf (five rows then, the most the menu holds). Until his workshop
    /// opens (GG-T175) Forge is dimmed and says when it arrives.
    /// </summary>
    public sealed class BlacksmithPage : VendorPage
    {
        public const string ForgeRow = "forge", RepairRow = "repair";

        public override string Id => "smith";
        protected override string Title => UiText.Get("vendor/blacksmith/name");
        protected override string Backdrop => "cave";
        protected override string Subtitle => $"{Facilities.Current(C, S, CraftStation.Forge)} · {StationProgress.ShortText(S, StationKind.Blacksmith)}";
        protected override string Npc => CampNpcs.Blacksmith;
        protected override string Portrait => CampFaces.Of(CampNpcs.Blacksmith);
        protected override RowKind Emblem => RowKind.Craft;
        /// <summary>His lessons (the repair, the first forge, the first armor) wait on the station screens, where their controls are.</summary>
        protected override string TipStation => null;

        protected override VendorMenuSpec Menu
        {
            get
            {
                bool workshop = CampUnlocks.SmithWorkshopOpen(S);
                return new VendorMenuSpec
                {
                    Name = UiText.Get("vendor/blacksmith/name"),
                    BuyCaption = Restock.BuyCaption(C, S, CraftStation.Forge),
                    Services = new List<VendorService>
                    {
                        new VendorService { Id = ForgeRow, Label = UiText.Get("vendor/blacksmith/forge"), Enabled = workshop,
                            Caption = workshop ? UiText.Get("vendor/blacksmith/forge-caption") : CampUnlocks.SmithWorkshopHint(C) },
                        new VendorService { Id = RepairRow, Label = UiText.Get("vendor/blacksmith/repair"),
                            Caption = workshop ? UiText.Get("vendor/blacksmith/repair-caption-workshop") : UiText.Get("vendor/blacksmith/repair-caption") },
                    },
                    TalkCaption = UiText.Get("vendor/blacksmith/talk"),
                };
            }
        }

        protected override void Open(VendorRow row) =>
            App.Router.Push(row.Kind == VendorRowKind.Buy ? (GameScreen)new ShopScreen(CraftStation.Forge) : new BlacksmithScreen(row.Id == ForgeRow));
    }
}
