using Convergence.Core.Battle;

namespace Convergence.Meta
{
    /// <summary>
    /// The release-scope switch table (GG-T392, docs/RELEASE_SCOPE.md). One place that says which finished systems the
    /// player can reach. A switch that is off hides the system's entry points in the App layer (its Camp row, side panel,
    /// Settings row, strips and result rows) and nothing else: the rules engine, content, save data, the bots
    /// (<see cref="CampRoutine"/>, Test Mode, the soaks) and the automation `goto` routes are untouched, so a save that
    /// already used a hidden system keeps every effect it bought and turning a switch back on restores the system as it was.
    /// To bring a system back, set its switch to true (or launch with `-allfeatures`, which calls <see cref="EnableAll"/>).
    /// </summary>
    public static class Features
    {
        /// <summary>The Crucible (§22.10): the "toilet play" horde mode, one team against endlessly harder waves, gold
        /// banked every wave, until the team falls. On since 2026-11-19 (owner, GG-T430).</summary>
        public static bool Crucible = true;

        /// <summary>The bounty board (§22.4): hunts for titled, tougher variants of known foes, with a stage clue, a skull
        /// marker in battle and the reward claimed at the board. On since 2026-11-19 (owner, GG-T431).</summary>
        public static bool Bounties = true;

        /// <summary>Caravan upgrades and the crew barks (§25.12), with the station facilities (§25.12.2): the necessary gold
        /// sink, where Forge and Still levels unlock better material tiers. On since 2026-11-19 (owner, GG-T432).</summary>
        public static bool Caravan = true;

        /// <summary>Settings → Menu theme, Font and Text wrapping (GG-T185, GG-T305): developer look presets. Off: the
        /// rows are hidden and the game draws with the default theme, font and word wrap.</summary>
        // Back on 2026-11-17 (owner, GG-T404): the themes and fonts are options to try and compare until the interface
        // is the best it can be, so Settings offers them again.
        public static bool LookPresets = true;

        /// <summary>Taming and domestication (GG-T303). Off for release (owner 2026-11-19, GG-T433): the Summon Circle
        /// doesn't list the Monster Tamer and the Merchant doesn't stock the Dog Whistle, the only two ways in, so no tame
        /// offer can come up. A save that already tamed something keeps it.</summary>
        public static bool Taming = false;

        /// <summary>The Enchantress's station: armor and weapon enchants (§24.6, GG-T119). On again (GG-T2285, GG-T2457):
        /// her Camp row, the Enchanter's Wagon and the onboarding enchant step are back (it was off for the first release,
        /// GG-T436, owner 2026-11-19). Off, her row is hidden, the Caravan doesn't sell the Wagon and the onboarding chain
        /// skips the enchant step (step 7, Training, follows the first armor). Gems stay parked:
        /// docs/plans/enchanting-and-gems.md.</summary>
        public static bool Enchanter = true;
        public const string TamerClass = "monstertamer", TamingItem = "dog_whistle";

        /// <summary>The Diamond Store's Camp row and its real-money packs (§25.18.1, GG-T455). Off: no Camp row and no packs;
        /// the store screen still opens from a "not enough Diamonds" moment for the gold exchange, and every Diamond price
        /// stays payable in gold. Release builds sell nothing until a billing integration replaces the placeholder store.</summary>
        public static bool DiamondStore = true;

        /// <summary>GG-T3055: the running product's monetization switch (products.json <c>Monetized</c>, docs/PRODUCTS.md),
        /// set at boot by the App (<c>DiamondStores.Warm</c>) and false in both Convergence: Prologue and Convergence: Fall
        /// of Somnolith (owner 2026-12-15: kept in the code, never deleted, but off). Off: no real-money pack, purchase,
        /// restore or spending limit, no offers and no season pass (it earns no XP and shows no row), so the game plays and
        /// balances on gold and the Shards earned in play alone. <see cref="EnableAll"/> leaves it alone: products.json
        /// decides, never a sweep flag.</summary>
        public static bool Monetized = false;

        /// <summary>GG-T3721: Stamina (the Rested pool, <see cref="RestedPool"/>): a launch cost that refills with time, gold or
        /// Shards. Off in both products: no fight is ever gated or charged, and no Stamina cost, meter or refill shows.
        /// <see cref="EnableAll"/> leaves it alone, as it does <see cref="Monetized"/>.</summary>
        public static bool Stamina = false;

        /// <summary>GG-T3754 (§25.6.8): renaming a hero and its class title: the name line, the Custom class badge and the Rename
        /// row on the hero screen's Status tab. Off until every screen shows the custom name: battle is GG-T3755, menus, results
        /// and dialogue are GG-T3756, which turns this on.</summary>
        public static bool HeroRename = false;

        /// <summary>Whether real money can be spent at all: the product is <see cref="Monetized"/> and the Diamond Store is
        /// on (<see cref="DiamondStore"/>).</summary>
        public static bool RealMoney => Monetized && DiamondStore;

        /// <summary>Whether the player may be offered this summon or shop entry: everything, unless it is a hidden
        /// system's way in.</summary>
        public static bool Offers(string id) => Taming || (id != TamerClass && id != TamingItem);

        /// <summary>Whether the Caravan sells this upgrade (GG-T448): the Enchanter's Wagon discounts armor enchants, so
        /// it is only offered while the Enchanter is on (<see cref="Enchanter"/>). GG-T3721: the Aura Casks fill the team
        /// bar, so they are only offered while it is on (<see cref="BattleConfig.AbilityCurrencyEnabled"/>); a save that
        /// owns them keeps them.</summary>
        public static bool OffersCaravan(string id) =>
            (Enchanter || id != CaravanUpgrades.EnchanterWagon) && (BattleConfig.AbilityCurrencyEnabled || id != CaravanUpgrades.AuraCasks);

        /// <summary>Turns every switch on (the `-allfeatures` launch flag, for sweeps and the owner's review).</summary>
        public static void EnableAll()
        {
            Crucible = Bounties = Caravan = LookPresets = Taming = Enchanter = DiamondStore = HeroRename = true;
        }
    }
}
