using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Meta;

namespace Convergence.App
{
    /// <summary>
    /// The Enchantress on the shared vendor screen (GG-T2226, docs/DESIGN_SYSTEM.md §3.1): Enchant, Talk, Exit over her
    /// portrait. Enchant opens <see cref="EnchantressScreen"/> (armor enchants, GG-T3642); Back returns here. GG-T2965:
    /// once a settlement has restocked her materials (<see cref="Restock.Stock"/>) a Buy row leads, opening <see cref="ShopScreen"/>.
    /// </summary>
    public sealed class EnchantressPage : VendorPage
    {
        public const string EnchantRow = "enchant";

        public override string Id => "enchant";
        protected override string Title => UiText.Get("vendor/enchantress/name");
        protected override string Backdrop => "swamp";
        protected override string Subtitle => UiText.Get("vendor/enchantress/locked", ("progress", StationProgress.HeaderText(S, StationKind.Alchemist)));
        protected override string Npc => CampNpcs.Enchantress;
        protected override string Portrait => CampFaces.Of(CampNpcs.Enchantress);
        protected override RowKind Emblem => RowKind.Craft;
        /// <summary>Her lesson (the first armor enchant) waits on the Enchant screen, where its controls are.</summary>
        protected override string TipStation => null;

        protected override VendorMenuSpec Menu => new VendorMenuSpec
        {
            Name = UiText.Get("vendor/enchantress/name"),
            BuyCaption = Restock.BuyCaption(C, S, CraftStation.Enchant),
            Services = new List<VendorService>
            {
                new VendorService { Id = EnchantRow, Label = UiText.Get("camp/verb/enchant"), Caption = UiText.Get("vendor/enchantress/enchant-caption") },
            },
            TalkCaption = UiText.Get("vendor/enchantress/talk"),
        };

        protected override void Open(VendorRow row) =>
            App.Router.Push(row.Kind == VendorRowKind.Buy ? (GameScreen)new ShopScreen(CraftStation.Enchant) : new EnchantressScreen());
    }
}
