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
            if (c.Has(Cosmetics.Shards)) parts.Add(ShardText.Of(c.ShardPrice ?? 0));
            if (c.Has(Cosmetics.Pass)) parts.Add(UiText.Get("cosmetic/how/pass", ("tier", c.PassTier)));
            if (c.Has(Cosmetics.Offer)) parts.Add(UiText.Get("cosmetic/how/offer"));
            if (c.Has(Cosmetics.Pioneer)) parts.Add(UiText.Get("cosmetic/how/pioneer")); // GG-T2938: the Pioneer Pack
            return string.Join(" · ", parts);
        }

        /// <summary>The USS class of a hub backdrop cosmetic's layer.</summary>
        public const string BackdropClass = "cosmetic-backdrop";

        private static bool backdropDrawn;
        private static string drawnBackdrop;
        private static readonly Dictionary<string, Texture2D> backdrops = new Dictionary<string, Texture2D>();

        /// <summary>Covers the hub's backdrop art in <paramref name="bg"/> with the equipped Backdrop cosmetic, if one is
        /// owned and equipped: its gradient, with its texture over it, tinted <paramref name="tint"/> like the art. When the
        /// equipped backdrop differs from the one last drawn, the new look cross-fades in over the old one (the art when
        /// either is none) over <see cref="Timing.Dramatic"/>; Reduce motion swaps at once.</summary>
        public static void DressBackdrop(VisualElement bg, Color tint)
        {
            if (bg == null) return;
            var now = Equipped(CosmeticKind.Backdrop);
            if (now?.Gradient == null) now = null;
            var was = backdropDrawn && drawnBackdrop != now?.Id ? Of(drawnBackdrop) : null;
            bool fade = backdropDrawn && drawnBackdrop != now?.Id && GameApp.I?.Settings?.ReduceMotion != true;
            backdropDrawn = true;
            drawnBackdrop = now?.Id;
            if (now == null && (!fade || was?.Gradient == null)) return;
            bg.AddToClassList(LivingBackdrop.RootClass);
            var under = fade && was?.Gradient != null ? BackdropLayer(bg, was, tint) : null;
            var over = now != null ? BackdropLayer(bg, now, tint) : null;
            if (!fade) return;
            var fading = over ?? under;
            float from = over != null ? 0f : 1f, to = 1f - from, start = -1f;
            fading.style.opacity = from;
            IVisualElementScheduledItem step = null;
            step = fading.schedule.Execute(() =>
            {
                if (start < 0f) start = Tween.Clock;
                float k = Mathf.Clamp01((Tween.Clock - start) / Timing.Dramatic);
                fading.style.opacity = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, k));
                if (k < 1f) return;
                step?.Pause();
                if (over != null) under?.RemoveFromHierarchy();
                else fading.RemoveFromHierarchy();
            }).Every(33);
        }

        private static VisualElement BackdropLayer(VisualElement bg, CosmeticDef c, Color tint)
        {
            var theme = new WindowThemeDef { Gradient = c.Gradient, Texture = c.Texture };
            if (!backdrops.TryGetValue(c.Id, out var tex) || tex == null)
            {
                tex = WindowThemes.NewTexture(128, 256, "cosmetic-backdrop");
                WindowThemes.Paint(tex, theme);
                backdrops[c.Id] = tex;
            }
            var layer = new VisualElement { name = BackdropClass + "-" + c.Id, pickingMode = PickingMode.Ignore };
            layer.AddToClassList(BackdropClass);
            layer.style.position = Position.Absolute;
            layer.style.left = layer.style.top = layer.style.right = layer.style.bottom = Space.S0;
            layer.style.backgroundImage = new StyleBackground(tex);
            layer.style.unityBackgroundImageTintColor = tint;
            WindowThemes.DressWith(layer, theme);
            var grain = layer.Q(className: WindowThemes.OverlayClass);
            if (grain != null) grain.style.unityBackgroundImageTintColor = new Color(tint.r, tint.g, tint.b, grain.style.unityBackgroundImageTintColor.value.a);
            bg.Add(layer);
            return layer;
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
            var cols = c.Colors.Select(h => Palette.Hex(h, Palette.White)).ToArray();
            Color top = cols[0], side = cols[Math.Min(1, cols.Length - 1)], bottom = cols[cols.Length - 1];
            Color left = cols.Length == 2 ? top : side, right = cols.Length == 2 ? bottom : side;
            Color? glow = c.Glow != null ? Palette.Hex(c.Glow, Palette.White) : (Color?)null;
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
