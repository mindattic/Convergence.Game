using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Meta;

namespace Convergence.App
{
    /// <summary>
    /// The Alchemist on the shared vendor screen (GG-T2225, docs/DESIGN_SYSTEM.md §3.1): Brew, Talk, Exit over his portrait.
    /// Brew opens <see cref="AlchemistScreen"/>'s recipe list; Back returns here.
    /// </summary>
    public sealed class AlchemistPage : VendorPage
    {
        public const string BrewRow = "brew";

        public override string Id => "alchemy";
        protected override string Title => "Alchemist";
        protected override string Backdrop => "swamp";
        protected override string Subtitle => $"{Facilities.Current(C, S, CraftStation.Alchemy)} · {StationProgress.HeaderText(S, StationKind.Alchemist)}";
        protected override string Npc => CampNpcs.Alchemist;
        protected override string Portrait => CampNpcs.Alchemist + "-00";
        protected override RowKind Emblem => RowKind.Craft;
        /// <summary>His lesson (the first brew) waits on the Brew list, where its controls are.</summary>
        protected override string TipStation => null;

        protected override VendorMenuSpec Menu => new VendorMenuSpec
        {
            Name = "Alchemist",
            Services = new List<VendorService>
            {
                new VendorService { Id = BrewRow, Label = "Brew", Caption = "Brew potions and bottles from what you gather." },
            },
            TalkCaption = "Ask the Alchemist about his work.",
        };

        protected override void Open(VendorRow row) => App.Router.Push(new AlchemistScreen());
    }
}
