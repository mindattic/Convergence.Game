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
        protected override string Title => UiText.Get("vendor/aetherist/name");
        protected override string Backdrop => "desert";
        protected override string Npc => CampNpcs.Aetherist;
        protected override string Portrait => CampFaces.Of(CampNpcs.Aetherist);
        protected override RowKind Emblem => RowKind.Diamond;

        protected override VendorMenuSpec Menu => new VendorMenuSpec
        {
            Name = UiText.Get("vendor/aetherist/name"),
            BuyCaption = $"{DustEconomy.DustName} for gold, {DustEconomy.GoldPerDust} G a piece.",
            Services = new List<VendorService>
            {
                new VendorService { Id = RefineRow, Label = UiText.Get("vendor/aetherist/refine"),
                    Caption = UiText.Get("vendor/aetherist/refine-caption", ("n", DustEconomy.DustPerShard), ("dust", DustEconomy.DustName), ("shard", ShardText.Name)) },
            },
            TalkCaption = UiText.Get("vendor/aetherist/talk"),
        };

        protected override void Open(VendorRow row) => App.Router.Push(new AetheristScreen(row.Id == RefineRow));
    }
}
