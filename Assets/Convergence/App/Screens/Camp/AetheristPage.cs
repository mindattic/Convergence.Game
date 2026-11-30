using System.Collections.Generic;
using Convergence.Meta;

namespace Convergence.App
{
    /// <summary>
    /// The Manasmith on the shared vendor screen (GG-T2225, docs/DESIGN_SYSTEM.md §3.1): Buy, Refine, Talk, Exit over the
    /// keeper's portrait. Buy opens <see cref="AetheristScreen"/> on buying Dust with gold, Refine on refining Dust into Shards; Back
    /// from either returns here.
    /// </summary>
    public sealed class AetheristPage : VendorPage
    {
        public const string RefineRow = "refine";

        public override string Id => "manasmith";
        protected override string Title => "Manasmith";
        protected override string Backdrop => "desert";
        protected override string Npc => CampNpcs.Aetherist;
        protected override string Portrait => CampNpcs.Aetherist + "-00";
        protected override RowKind Emblem => RowKind.Diamond;

        protected override VendorMenuSpec Menu => new VendorMenuSpec
        {
            Name = "Manasmith",
            BuyCaption = $"{DustEconomy.DustName} for gold, {DustEconomy.GoldPerDust} G a piece.",
            Services = new List<VendorService>
            {
                new VendorService { Id = RefineRow, Label = "Refine",
                    Caption = $"Refine {DustEconomy.DustPerShard} {DustEconomy.DustName} into 1 {ShardText.Short}." },
            },
            TalkCaption = "Ask the Manasmith about mana.",
        };

        protected override void Open(VendorRow row) => App.Router.Push(new AetheristScreen(row.Id == RefineRow));
    }
}
