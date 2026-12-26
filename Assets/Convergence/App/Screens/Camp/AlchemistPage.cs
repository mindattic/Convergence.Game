using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Meta;

namespace Convergence.App
{
    /// <summary>
    /// The Alchemist on the shared vendor screen (GG-T2225, docs/DESIGN_SYSTEM.md §3.1): Brew, Talk, Exit over his portrait.
    /// Brew opens <see cref="AlchemistScreen"/>'s recipe list; Back returns here. GG-T2965: once a settlement has restocked
    /// reagents for him (<see cref="Restock.Stock"/>) a Buy row leads, opening <see cref="ShopScreen"/> on that shelf.
    /// </summary>
    public sealed class AlchemistPage : VendorPage
    {
        public const string BrewRow = "brew";

        public override string Id => "alchemy";
        protected override string Title => UiText.Get("vendor/alchemist/name");
        protected override string Backdrop => "swamp";
        protected override string Subtitle => $"{Facilities.Current(C, S, CraftStation.Alchemy)} · {StationProgress.HeaderText(S, StationKind.Alchemist)}";
        protected override string Npc => CampNpcs.Alchemist;
        protected override string Portrait => CampFaces.Of(CampNpcs.Alchemist);
        protected override RowKind Emblem => RowKind.Craft;
        /// <summary>His lesson (the first brew) waits on the Brew list, where its controls are.</summary>
        protected override string TipStation => null;

        protected override VendorMenuSpec Menu => new VendorMenuSpec
        {
            Name = UiText.Get("vendor/alchemist/name"),
            BuyCaption = Restock.BuyCaption(C, S, CraftStation.Alchemy),
            Services = new List<VendorService>
            {
                new VendorService { Id = BrewRow, Label = UiText.Get("camp/verb/brew"), Caption = UiText.Get("vendor/alchemist/brew-caption") },
            },
            TalkCaption = UiText.Get("vendor/alchemist/talk"),
        };

        protected override void Open(VendorRow row) =>
            App.Router.Push(row.Kind == VendorRowKind.Buy ? (GameScreen)new ShopScreen(CraftStation.Alchemy) : new AlchemistScreen());
    }
}
