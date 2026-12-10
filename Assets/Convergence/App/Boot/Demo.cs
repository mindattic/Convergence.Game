using System.Collections.Generic;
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
