using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// The cosmetic catalogue at runtime (GG-T1458): <c>Resources/UI/cosmetics.json</c> read once through
    /// <see cref="Cosmetics.Parse"/> (a bad entry is logged and left out), what this account owns and has equipped, and the
    /// equipped unit frame drawn on a portrait frame (<see cref="DressFrame"/>): battle hero tokens and hero cards.
    /// </summary>
    public static class CosmeticLooks
    {
        /// <summary>The USS class a dressed frame carries (Theme.uss: the cosmetic frame's width).</summary>
        public const string FrameClass = "unit-frame--cosmetic";

        private static List<CosmeticDef> all;

        public static IReadOnlyList<CosmeticDef> All
        {
            get
            {
                if (all != null) return all;
                var asset = Resources.Load<TextAsset>("UI/cosmetics");
                var errors = new List<string>();
                if (asset != null) all = Cosmetics.Parse(asset.text, out errors);
                else
                {
                    all = new List<CosmeticDef>();
                    Debug.LogError("[Cosmetics] Resources/UI/cosmetics.json is missing; no cosmetics");
                }
                foreach (var e in errors) Debug.LogError("[Cosmetics] " + e);
                return all;
            }
        }

        public static CosmeticDef Of(string id) => string.IsNullOrEmpty(id) ? null : All.FirstOrDefault(c => c.Id == id);

        public static IEnumerable<CosmeticDef> OfKind(CosmeticKind kind) => All.Where(c => c.Kind == kind);

        public static bool Owns(CosmeticDef c) => Cosmetics.Owns(DiamondExchange.Wallet, c);

        /// <summary>The cosmetic equipped for <paramref name="kind"/> that this account still owns, or null for the plain look.</summary>
        public static CosmeticDef Equipped(CosmeticKind kind)
        {
            var c = Of(Cosmetics.Equipped(GameApp.I?.Settings, kind));
            return c != null && Owns(c) ? c : null;
        }

        /// <summary>The premium theme cosmetic named <paramref name="name"/> (a window theme name), or null.</summary>
        public static CosmeticDef ThemeNamed(string name) =>
            string.IsNullOrEmpty(name) ? null : OfKind(CosmeticKind.Theme).FirstOrDefault(c => string.Equals(c.Theme?.Name, name, StringComparison.OrdinalIgnoreCase));

        /// <summary>How an unowned cosmetic is got, for a locked card: the Shard price, the pass tier, the Shop's offers.</summary>
        public static string HowToGet(CosmeticDef c)
        {
            var parts = new List<string>();
            if (c.Has(Cosmetics.Shards)) parts.Add(ShardText.ShortOf(c.ShardPrice ?? 0));
            if (c.Has(Cosmetics.Pass)) parts.Add($"Season pass tier {c.PassTier}");
            if (c.Has(Cosmetics.Offer)) parts.Add("Shop offers");
            return string.Join(" · ", parts);
        }

        /// <summary>Draws the equipped frame cosmetic on <paramref name="frame"/> (a .unit-frame or .thumb), if one is equipped.</summary>
        public static void DressEquippedFrame(VisualElement frame) => DressFrame(frame, Equipped(CosmeticKind.Frame));

        /// <summary>Paints <paramref name="c"/>'s colours on <paramref name="frame"/>'s border, keeping its shape (so a battle
        /// token's keyline and its turn and selection rings, drawn inside, are untouched): one colour all round, two as a
        /// bevel (light top-left, dark bottom-right), three as light top, mid sides, dark bottom. The colours fade in from the
        /// plain frame, and a glow breathes through them for as long as the frame is shown (held still under Reduce motion).</summary>
        public static void DressFrame(VisualElement frame, CosmeticDef c)
        {
            if (frame == null || c?.Kind != CosmeticKind.Frame || c.Colors == null || c.Colors.Length == 0) return;
            var cols = c.Colors.Select(h => WindowThemes.Hex(h, Palette.White)).ToArray();
            Color top = cols[0], side = cols[Math.Min(1, cols.Length - 1)], bottom = cols[cols.Length - 1];
            Color left = cols.Length == 2 ? top : side, right = cols.Length == 2 ? bottom : side;
            Color? glow = c.Glow != null ? WindowThemes.Hex(c.Glow, Palette.White) : (Color?)null;
            var plain = frame.resolvedStyle.borderTopColor;
            frame.AddToClassList(FrameClass);
            float start = -1f;
            IVisualElementScheduledItem beat = null;
            beat = frame.schedule.Execute(() =>
            {
                if (start < 0f) start = Tween.Clock;
                bool still = GameApp.I?.Settings?.ReduceMotion == true;
                float fade = still ? 1f : Mathf.Clamp01((Tween.Clock - start) / Timing.Standard);
                float shine = glow.HasValue ? (still ? 0.25f : 0.2f + 0.3f * (0.5f + 0.5f * Mathf.Sin(Tween.Clock * 2.4f))) : 0f;
                Color Side(Color col) => Color.Lerp(plain, glow.HasValue ? Color.Lerp(col, glow.Value, shine) : col, fade);
                frame.style.borderTopColor = Side(top);
                frame.style.borderLeftColor = Side(left);
                frame.style.borderRightColor = Side(right);
                frame.style.borderBottomColor = Side(bottom);
                if (fade >= 1f && (!glow.HasValue || still)) beat?.Pause();
            }).Every(33);
        }
    }
}
