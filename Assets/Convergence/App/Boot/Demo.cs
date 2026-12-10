using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine;

namespace Convergence.App
{
    /// <summary>
    /// GG-T2913 (docs/DEMO.md): the free demo build. <c>pwsh tools/build.ps1 -Demo</c> (or GG_DEMO=1) compiles the player with
    /// <see cref="Define"/>; a development player can also try it with the <c>-demo</c> command-line flag. The segments run
    /// in this order, each from its own preset save, with a chapter card before each; the buy page closes the run.
    /// Story words (cards, accounts) are Prose keys (GG-T2914), never text here.
    /// </summary>
    public static class Demo
    {
        public const string Define = "CONVERGENCE_DEMO";

#if CONVERGENCE_DEMO
        public const bool Compiled = true;
#else
        public const bool Compiled = false;
#endif

        /// <summary>True in a demo build, or a development player started with <c>-demo</c> (CommandLine ignores it in a release build).</summary>
        public static bool Active => Compiled || CommandLine.Has("-demo");

        /// <summary>GG-T2920: the running segment's preset (demo.json), or null between segments (title, cards, buy page).
        /// The runner (GG-T2916) sets it as it launches a segment and clears it after; while the demo is active, every
        /// system the preset's <see cref="DemoPresetDef.Opens"/> does not name stays shut.</summary>
        public static DemoPresetDef Preset
        {
            get => preset;
            set
            {
                preset = value;
                DemoGate.Allows = Active ? (System.Func<DemoSystem, bool>)Allows : null;
            }
        }
        private static DemoPresetDef preset;

        /// <summary>GG-T2920 (DEMO.md section 4): may <paramref name="system"/> open now? Always outside the demo; in it,
        /// only what the running segment opens (nothing between segments).</summary>
        public static bool Allows(DemoSystem system) => !Active || (preset != null && preset.Allows(system));

        /// <summary>GG-T2920: the demo system a screen belongs to, or null for screens the demo never gates (battle,
        /// heroes, settings, the runner's own). <paramref name="never"/>: a screen no segment opens (the world list,
        /// Crucible, caravan, bounties).</summary>
        public static DemoSystem? SystemOf(GameScreen screen, out bool never)
        {
            never = false;
            switch (screen)
            {
                case RegionTravelScreen _: return DemoSystem.Road;
                case ShopScreen _: case ShopHubScreen _: case MerchantPage _: case DiamondStoreScreen _: return DemoSystem.Shop;
                case BlacksmithScreen _: case BlacksmithPage _: case AlchemistScreen _: case AlchemistPage _:
                case AetheristScreen _: case AetheristPage _: case EnchantressScreen _: case EnchantressPage _:
                    return DemoSystem.Forge;
                case SkillHexScreen _: return DemoSystem.SkillHex;
                case SummonScreen _: case SummonHistoryScreen _: case MercenaryScreen _: return DemoSystem.Summon;
                case CampGroupScreen _: return DemoSystem.Camp;
                case WorldMapScreen _: case StageSelectScreen _: case CrucibleScreen _: case CaravanScreen _: case BountyScreen _:
                    never = true; return null;
                default: return null;
            }
        }

        /// <summary>GG-T2920: true when the demo keeps <paramref name="screen"/> shut right now; the router refuses it.</summary>
        public static bool Refuses(GameScreen screen)
        {
            if (!Active || screen == null) return false;
            var system = SystemOf(screen, out bool never);
            return never || (system.HasValue && !Allows(system.Value));
        }

        /// <summary>The full game's one-time price, shown on the buy page (memory: premium, $4.99, no IAP).</summary>
        public const string Price = "$4.99";

        /// <summary>One demo segment: its stage, its region theme and the Prose key of the chapter card before it.</summary>
        public sealed class Segment
        {
            public string Id, Stage, Theme, CardKey;
            public Segment(string id, string stage, string theme)
            {
                Id = id; Stage = stage; Theme = theme; CardKey = "crawl:demo/" + id;
            }
        }

        /// <summary>DEMO.md §3, in play order.</summary>
        public static readonly IReadOnlyList<Segment> Segments = new[]
        {
            new Segment("ch1-moors", "greenvalley-04", "greenvalley"),
            new Segment("ch2-reddenwood", "bloom-05", "bloom"),
            new Segment("ch3-lanternroad", "lanternroad-03", "lanternroad"),
            new Segment("ch4-arkgrave", "swamp-06", "swamp"),
            new Segment("ch5-emberreach", "desert-05", "desert"),
            new Segment("ch6-halcyon", "cityruins-04", "cityruins"),
        };

        /// <summary>The Prose keys of the cold open and the last card ("something old opened its eyes").</summary>
        public const string ColdOpenKey = "crawl:demo/cold-open";
        public const string LastCardKey = "crawl:demo/last-card";

        /// <summary>DEMO.md §5: the platform's own store page for the full game, one link per build, no web checkout. Null
        /// where the game is not yet listed (the buy page then hides its button).</summary>
        public static string StoreUrl
        {
            get
            {
                switch (Application.platform)
                {
                    case RuntimePlatform.Android: return "https://play.google.com/store/apps/details?id=com.mindattic.convergence";
                    case RuntimePlatform.IPhonePlayer: return null; // App Store listing not live yet
                    default: return null; // Steam listing not live yet
                }
            }
        }
    }
}
