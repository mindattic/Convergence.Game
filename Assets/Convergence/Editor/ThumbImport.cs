using UnityEditor;
using UnityEngine;

namespace Convergence.EditorTools
{
    /// <summary>
    /// GG-T719 (GG-T713): import settings for the baked actor thumbnails under Resources/Thumbs (tools/make_thumbs.py).
    /// <see cref="ConvergenceImport"/> turns mipmaps off for everything in Resources; a 320 px thumb is drawn at 40-200 px,
    /// so without mips it aliases exactly like the shrunk portraits it replaces. This runs after it
    /// (<see cref="GetPostprocessOrder"/> 1) and gives Thumbs mips, trilinear filtering, a 512 cap, scaled to the nearest power of two (256, GG-T2434) and CompressedHQ,
    /// with an Android ASTC 6x6 override (GG-T499). Portraits keep no mips.
    /// </summary>
    public sealed class ThumbImport : AssetPostprocessor
    {
        public const string ThumbFolder = "Assets/Convergence/Resources/Thumbs/";

        public override int GetPostprocessOrder() => 1;
        public override uint GetVersion() => 3;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ThumbFolder)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.mipmapEnabled = true;
            ti.alphaIsTransparency = true;
            // GG-T2434: power of two. A 320 px NPOT thumb with mips imported as RGBA32 on Android whatever its ASTC override
            // (533 KB each, 136 MB for 261, which put the Play download at 252 MB); scaled to 256 it compresses. Thumbs
            // draw at 40-200 px, so 256 still covers the largest.
            ti.npotScale = TextureImporterNPOTScale.ToNearest;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Trilinear;
            ti.sRGBTexture = true;
            ti.maxTextureSize = 512; // GG-T1210: thumbs bake at 320 px (framing + 10% margin); GG-T2434 imports them at 256
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            var a = ti.GetPlatformTextureSettings("Android");
            a.overridden = true;
            a.maxTextureSize = 512;
            a.format = TextureImporterFormat.ASTC_6x6;
            a.compressionQuality = 100;
            a.resizeAlgorithm = TextureResizeAlgorithm.Mitchell;
            ti.SetPlatformTextureSettings(a);
        }
    }
}
