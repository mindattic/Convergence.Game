using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Meta;

namespace Convergence.App
{
    /// <summary>
    /// The Enchantress on the shared vendor screen (GG-T2226, docs/DESIGN_SYSTEM.md §3.1): Enchant, Talk, Exit over her
    /// portrait. Enchant opens <see cref="EnchantressScreen"/> with its Armor and Weapons tabs; Back returns here.
    /// </summary>
    public sealed class EnchantressPage : VendorPage
    {
        public const string EnchantRow = "enchant";

        public override string Id => "enchant";
        protected override string Title => "Enchantress";
        protected override string Backdrop => "swamp";
        protected override string Subtitle => "Unlocks with the Alchemist: " + StationProgress.HeaderText(S, StationKind.Alchemist);
        protected override string Npc => CampNpcs.Enchantress;
        protected override string Portrait => CampNpcs.Enchantress + "-00";
        protected override RowKind Emblem => RowKind.Craft;
        /// <summary>Her lesson (the first armor enchant) waits on the Enchant screen, where its controls are.</summary>
        protected override string TipStation => null;

        protected override VendorMenuSpec Menu => new VendorMenuSpec
        {
            Name = "Enchantress",
            Services = new List<VendorService>
            {
                new VendorService { Id = EnchantRow, Label = "Enchant", Caption = "Bind runes into worn armor, or enchant a weapon." },
            },
            TalkCaption = "Ask the Enchantress about her runes.",
        };

        protected override void Open(VendorRow row) => App.Router.Push(new EnchantressScreen());
    }
}
