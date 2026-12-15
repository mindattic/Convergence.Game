using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T2104 (BIBLE §30): the texture memory ceiling on screen change. A backdrop (1536×3072, ~4.5 MB as a texture) and
    /// the world map's region tiles (400², native resolution) are drawn straight from <c>Resources.Load</c>, outside
    /// <see cref="Art"/>'s cache and scopes, so nothing let them go: every screen that had shown one kept it resident until
    /// the next full collect. When the router mounts a screen (<see cref="ScreenRouter"/>), <see cref="Sweep"/> takes the
    /// screen it replaced and unloads each heavy texture that screen drew inline and nothing on the live panel still draws,
    /// with <c>Resources.UnloadAsset</c>. So one region's tiles are resident at a time (a map of another region, a battle, the
    /// camp all drop them) and a backdrop lives only while a mounted screen shows it.
    /// <para>Left alone: textures in <see cref="Art"/>'s cache (its scopes own them: a stage's preloaded backdrops), textures
    /// made at runtime (marked <see cref="Made"/>, or flagged <c>HideFlags.DontSave</c> as Art's and WindowThemes' generated
    /// textures are; Unity 7's EntityId no longer signs runtime objects negative), USS-set images (their style
    /// sheet holds them) and anything under <see cref="HeavyPixels"/> (thumbnails, icons: cheap, and churned by every list).
    /// Unity reloads an unloaded asset from disk if something still asks for it, so a miss costs a reload, never a blank.</para>
    /// </summary>
    public static class TextureResidency
    {
        /// <summary>A texture this many pixels or more is heavy: a 400² map tile (~0.6 MB) and up; a 256² thumbnail is not.</summary>
        public const int HeavyPixels = 400 * 400;

        // Heavy textures seen drawn by a mounted screen and not yet unloaded (the perf route's resident count).
        private static readonly HashSet<Texture2D> resident = new HashSet<Texture2D>();

        /// <summary>Heavy textures unloaded on screen change this run, and their bytes (RGBA32 estimate).</summary>
        public static int UnloadedTotal { get; private set; }
        public static long UnloadedBytes { get; private set; }
        /// <summary>Heavy textures the last sweep unloaded.</summary>
        public static int UnloadedLast { get; private set; }

        // Heavy textures built at runtime (BreedArt's recolours) that stay collectable, so they can't carry DontSave.
        private static readonly HashSet<EntityId> made = new HashSet<EntityId>();

        /// <summary>Marks <paramref name="t"/> as built at runtime, not loaded from disk, so the sweep never unloads it.
        /// For a texture that must stay collectable by <c>Resources.UnloadUnusedAssets</c>; one that lives for the run
        /// carries <c>HideFlags.DontSave</c> instead. Returns <paramref name="t"/>.</summary>
        public static Texture2D Made(Texture2D t)
        {
            if (t != null) made.Add(t.GetEntityId());
            return t;
        }

        /// <summary>True for a texture the sweep may unload: loaded from disk (not <see cref="Made"/>, no hide flags) and heavy.</summary>
        public static bool IsHeavyAsset(Texture2D t) =>
            t != null && t.hideFlags == HideFlags.None && (long)t.width * t.height >= HeavyPixels && !made.Contains(t.GetEntityId());

        /// <summary>Estimated bytes of <paramref name="t"/> as drawn (RGBA32, no mips): the backdrop's 4.5 MB figure.</summary>
        public static long Bytes(Texture2D t) => t == null ? 0 : (long)t.width * t.height * 4;

        /// <summary>Unloads every heavy texture <paramref name="old"/> (the screen just replaced) drew inline that
        /// <paramref name="live"/> (the whole panel, the new screen mounted) does not, nor <see cref="Art"/>'s cache holds.
        /// Returns how many it unloaded.</summary>
        public static int Sweep(VisualElement old, VisualElement live)
        {
            UnloadedLast = 0;
            var keep = new HashSet<Texture2D>();
            if (live != null) Collect(live, keep);
            resident.UnionWith(keep);
            if (old == null) return 0;
            var candidates = new HashSet<Texture2D>();
            Collect(old, candidates);
            foreach (var t in candidates)
            {
                if (keep.Contains(t) || Art.Holds(t)) continue;
                resident.Remove(t);
                UnloadedBytes += Bytes(t);
                UnloadedTotal++;
                UnloadedLast++;
                Resources.UnloadAsset(t);
            }
            return UnloadedLast;
        }

        /// <summary>Adds every heavy asset texture drawn inline (a background image or sprite) under <paramref name="root"/>.</summary>
        internal static void Collect(VisualElement root, HashSet<Texture2D> into)
        {
            var stack = new Stack<VisualElement>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var e = stack.Pop();
                var bg = e.style.backgroundImage;
                if (bg.keyword == StyleKeyword.Undefined)
                {
                    var b = bg.value;
                    var t = b.texture != null ? b.texture : b.sprite != null ? b.sprite.texture : null;
                    if (IsHeavyAsset(t)) into.Add(t);
                }
                if (e is Image img && img.image is Texture2D it && IsHeavyAsset(it)) into.Add(it);
                for (int i = e.hierarchy.childCount - 1; i >= 0; i--) stack.Push(e.hierarchy[i]);
            }
        }

        /// <summary>The perf route's residency figures: heavy textures resident now (seen drawn, not unloaded) and their
        /// estimated MB, and what screen changes have unloaded.</summary>
        public static Dictionary<string, object> Snapshot()
        {
            long bytes = 0; int n = 0;
            resident.RemoveWhere(t => t == null);
            foreach (var t in resident) { bytes += Bytes(t); n++; }
            return new Dictionary<string, object>
            {
                ["heavy_resident"] = n,
                ["heavy_resident_mb"] = Mathf.Round(bytes / 104857.6f) / 10f,
                ["unloaded_total"] = UnloadedTotal,
                ["unloaded_mb"] = Mathf.Round(UnloadedBytes / 104857.6f) / 10f,
                ["unloaded_last"] = UnloadedLast,
            };
        }
    }
}
