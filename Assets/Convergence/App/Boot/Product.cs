using Convergence.Core.Content;
using UnityEngine;

namespace Convergence.App
{
    /// <summary>
    /// GG-T3078 (docs/PRODUCTS.md): which product this player is. <c>pwsh tools/build.ps1 -Product Prologue</c> (GG-T3079,
    /// GG_PRODUCT=prologue) compiles the free Convergence: Prologue with <see cref="Define"/>; any other build is the paid
    /// Convergence: Fall of Somnolith. A development player can also try the Prologue with the <c>-demo</c> command-line
    /// flag (CommandLine ignores it in a release build). The per-product values live in products.json
    /// (<see cref="ProductSheet"/>), never here.
    /// </summary>
    public static class Product
    {
        /// <summary>GG-T3078: replaces GG-T2913's CONVERGENCE_DEMO.</summary>
        public const string Define = "CONVERGENCE_PROLOGUE";

#if CONVERGENCE_PROLOGUE
        public const bool PrologueCompiled = true;
#else
        public const bool PrologueCompiled = false;
#endif

        /// <summary>True in a Prologue build, or a development player started with <c>-demo</c>.</summary>
        public static bool IsPrologue => PrologueCompiled || CommandLine.Has("-demo");

        /// <summary>The running product's id; known before content loads.</summary>
        public static string CurrentId => IsPrologue ? ProductSheet.PrologueId : ProductSheet.FullGameId;

        /// <summary>The running product's row in products.json, or null while content is not loaded.</summary>
        public static ProductDef Current => GameApp.I?.Content?.Products?.Find(CurrentId);

        /// <summary>The product the running one's buy page sells (the Prologue's: Fall of Somnolith), or null.</summary>
        public static ProductDef Sold => GameApp.I?.Content?.Products?.Find(Current?.Sells);

        /// <summary>This platform's key in <see cref="ProductDef.StoreLinks"/>: Android, Ios, or Steam for everything else (PC).</summary>
        public static string StorePlatform
        {
            get
            {
                switch (Application.platform)
                {
                    case RuntimePlatform.Android: return "Android";
                    case RuntimePlatform.IPhonePlayer: return "Ios";
                    default: return "Steam";
                }
            }
        }

        /// <summary>DEMO.md section 5, PRODUCTS.md section 2: the platform's own store page for what this product sells, one
        /// link per platform, no web checkout. Null where there is none yet (the buy page then hides its button).</summary>
        public static string StoreUrl => Current?.StoreLink(StorePlatform);
    }
}
