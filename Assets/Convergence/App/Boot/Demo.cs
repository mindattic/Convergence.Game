using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Meta;

namespace Convergence.App
{
    /// <summary>
    /// GG-T2913 (docs/DEMO.md): the free demo, which ships as Convergence: Prologue. GG-T3078: whether it runs is
    /// <see cref="Product"/>'s call (the CONVERGENCE_PROLOGUE define, or <c>-demo</c> in a development player). The segments run
    /// in this order, each from its own preset save, with a chapter card before each; the buy page closes the run.
    /// Story words (cards, accounts) are Prose keys (GG-T2914), never text here.
    /// </summary>
    public static class Demo
    {
        /// <summary>True in a Prologue build, or a development player started with <c>-demo</c> (CommandLine ignores it in a
        /// release build); GG-T3078: <see cref="Product.IsPrologue"/>.</summary>
        public static bool Active => Product.IsPrologue;

        /// <summary>GG-T2920: the demo system a screen belongs to, or null for screens the demo never gates (battle,
        /// heroes, settings, the runner's own). <paramref name="never"/>: a screen no segment opens (the world list,
        /// Crucible, caravan, bounties).</summary>
        public static StorySystem? SystemOf(GameScreen screen, out bool never)
        {
            never = false;
            switch (screen)
            {
                case RegionTravelScreen _: return StorySystem.Road;
                case ShopScreen _: case ShopHubScreen _: case MerchantPage _: case DiamondStoreScreen _: return StorySystem.Shop;
                case BlacksmithScreen _: case BlacksmithPage _: case AlchemistScreen _: case AlchemistPage _:
                case AetheristScreen _: case AetheristPage _: case EnchantressScreen _: case EnchantressPage _:
                    return StorySystem.Forge;
                case SummonScreen _: case SummonHistoryScreen _: case MercenaryScreen _: return StorySystem.Summon;
                case CampGroupScreen _: return StorySystem.Camp;
                case StageSelectScreen _: case CrucibleScreen _: case CaravanScreen _: case BountyScreen _:
                    never = true; return null;
                default: return null;
            }
        }

        /// <summary>GG-T2920: true when the demo keeps <paramref name="screen"/> shut right now; the router refuses it.</summary>
        public static bool Refuses(GameScreen screen)
        {
            if (!Active || screen == null) return false;
            if (screen is RegionTravelScreen road && !StorylineRunner.RegionOpen(road.RegionId)) return true; // GG-T3770: only the chapter's own region
            var system = SystemOf(screen, out bool never);
            return never || (system.HasValue && !StorylineRunner.Allows(system.Value)); // GG-T2926: the running chapter's rule
        }

        /// <summary>The full game's one-time price, shown on the buy page: GG-T3078, the price of what the running product
        /// sells (products.json, $4.99). Empty while content is not loaded.</summary>
        public static string Price => Product.Sold?.PriceText ?? "";

        /// <summary>GG-T2929: the demo's storyline id. GG-T3106: the running product's Storyline in products.json
        /// (<see cref="Product.Current"/>; the Prologue plays storylines/cdos-demo.json), never a literal here. Null while
        /// content is not loaded.</summary>
        public static string StorylineId => Product.Current?.Storyline;

        /// <summary>The demo's storyline: its chapters (DEMO.md §3, in play order, each with its stage, region, card key and
        /// preset), its cold open (<see cref="StorylineDef.Open"/>) and its last card (<see cref="StoryEndDef.Card"/>).</summary>
        public static StorylineDef Storyline => GameApp.I?.Content?.TryStoryline(StorylineId);

        /// <summary>The demo's chapters in play order (empty while content is not loaded).</summary>
        public static IReadOnlyList<ChapterDef> Segments => (IReadOnlyList<ChapterDef>)Storyline?.Chapters ?? System.Array.Empty<ChapterDef>();

        /// <summary>DEMO.md §5: the platform's own store page for the full game (GG-T3078: <see cref="Product.StoreUrl"/>,
        /// from products.json). Null where the game is not yet listed (the buy page then hides its button).</summary>
        public static string StoreUrl => Product.StoreUrl;
    }
}
