using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;

namespace Convergence.Tests
{
    /// <summary>GG-T3286: gives a test class plate walls the way content does (one Front wall unless a test needs more).</summary>
    public static class PlateKit
    {
        /// <summary>One Front wall of <paramref name="pips"/> (none at 0).</summary>
        public static void Plate(this ClassDef c, int pips, bool unyielding = false) =>
            c.Plates = pips > 0
                ? new List<PlateDef> { new PlateDef { Side = PlateSide.Front, Pips = pips, Unyielding = unyielding } }
                : new List<PlateDef>();

        /// <summary>Makes every wall of the class unyielding (or not).</summary>
        public static void Unyield(this ClassDef c, bool unyielding = true)
        {
            foreach (var w in c.Plates) w.Unyielding = unyielding;
        }

        /// <summary>Pips over every wall of the class.</summary>
        public static int Pips(this ClassDef c) => c.Plates.Sum(w => w.Pips);
    }
}
