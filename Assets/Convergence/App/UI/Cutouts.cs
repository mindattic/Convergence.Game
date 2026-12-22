using Convergence.Core;
using UnityEngine;

namespace Convergence.App
{
    // MA:ARCH(GG-T2714 < GG-T3734) Display cutouts
    //   Purpose:   nothing sits under a notch or punch-hole that Screen.safeArea leaves inside the safe area.
    //   Shape:     Cutouts.Clear is a pure function: safe area + cutout rects -> a safe area holding no cutout.
    //   Flow:      GameApp.SafeAreaPx -> Cutouts.Clear -> ApplySafeArea -> SafeTop/Bottom/Left/Right, as every screen and
    //              overlay already reads them.
    //   Contracts: the edge that costs the least area gives way. A cutout away from every edge is ignored.
    //   Files:     this, GameApp.cs, ScreenRouter.cs (backdrops bleed under all four insets), Tokens.cs (Fit).

    /// <summary>GG-T2714: takes the display's cutouts out of the safe area.</summary>
    public static class Cutouts
    {
        /// <summary>Most of a side an edge may give up; a rect that would cost more is not a camera hole.</summary>
        private const float MaxTrim = 0.2f;

        private static Rect[] device;
        private static (Vector2 size, Rect safe, ScreenOrientation turned) readFor;

        /// <summary>The display's cutouts in screen px (bottom-left origin), read again when the screen's shape or turn changes;
        /// <c>-cutout x,y,w,h</c> fakes one on desktop.</summary>
        public static Rect[] Device()
        {
            var now = (new Vector2(Screen.width, Screen.height), Screen.safeArea, Screen.orientation);
            if (device != null && now.Equals(readFor)) return device;
            readFor = now;
            return device = Faked(CommandLine.Value("-cutout")) ?? Screen.cutouts ?? new Rect[0];
        }

        private static Rect[] Faked(string arg)
        {
            var parts = (arg ?? "").Split(',');
            if (parts.Length != 4) return null;
            var v = new float[4];
            for (int i = 0; i < 4; i++) if (!InvariantParse.TryFloat(parts[i], out v[i])) return null;
            return new[] { new Rect(v[0], v[1], v[2], v[3]) };
        }

        /// <summary><paramref name="safe"/> with the edge nearest each cutout moved past it: of the four edges, the one that
        /// loses the least area. A cutout already outside, or too far in to belong to an edge, changes nothing.</summary>
        public static Rect Clear(Rect safe, Rect[] cutouts, Vector2 screen)
        {
            foreach (var c in cutouts)
            {
                if (c.width <= 0f || c.height <= 0f || !safe.Overlaps(c)) continue;
                float left = c.xMax - safe.xMin, right = safe.xMax - c.xMin, bottom = c.yMax - safe.yMin, top = safe.yMax - c.yMin;
                float across = Mathf.Min(left, right), along = Mathf.Min(bottom, top);
                if (along * safe.width <= across * safe.height)
                {
                    if (along > screen.y * MaxTrim) continue;
                    if (top <= bottom) safe.yMax = c.yMin; else safe.yMin = c.yMax;
                }
                else
                {
                    if (across > screen.x * MaxTrim) continue;
                    if (left <= right) safe.xMin = c.xMax; else safe.xMax = c.xMin;
                }
            }
            return safe;
        }
    }
}
