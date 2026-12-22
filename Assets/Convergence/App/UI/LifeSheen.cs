using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T3629 (RESOURCE_REWORK decision 7): the Life bar's shard look. UI Toolkit can't draw ShardRig's
    /// <c>Convergence/ShardCrystal</c> material, so its thin-film colour is baked once into a small tileable texture (the
    /// shader's <c>0.5 + 0.5 cos(2pi (thick x _Film + (0, .33, .67)))</c>, squared, two bands across the tile) with a
    /// glassy highlight along the top, laid over a gauge fill at part opacity and drifted sideways, as the shader's
    /// <c>_Phase</c> drifts its film. The fill's own colour stays under it, so the HP fill and its mid/low warning read
    /// as before. Under Reduce Motion the film holds still. Put one inside a gauge fill: <c>fill.Add(new LifeSheen())</c>.
    /// </summary>
    public sealed class LifeSheen : VisualElement
    {
        /// <summary>The film's tile width (design px) and drift speed (px per second).</summary>
        private const float Tile = 220f, Drift = 26f;
        private const int TexWidth = 128, TexHeight = 16;
        /// <summary>The shader's default film bands across one tile.</summary>
        private const float Film = 2f;
        private static Texture2D film;

        public LifeSheen()
        {
            name = "life-sheen";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.top = style.right = style.bottom = 0;
            style.backgroundImage = new StyleBackground(FilmTexture());
            style.backgroundRepeat = new BackgroundRepeat(Repeat.Repeat, Repeat.NoRepeat);
            style.backgroundSize = new BackgroundSize(new Length(Tile), Length.Percent(100f));
            style.opacity = 0.6f;
            RegisterCallback<AttachToPanelEvent>(_ => Place());
            schedule.Execute(Place).Every(50);
        }

        private static bool Calm => GameApp.I?.Settings?.ReduceMotion ?? false;

        /// <summary>One clock for every bar, so neighbouring bars' films drift as one sheet.</summary>
        private void Place()
        {
            float x = Calm ? 0f : -(Time.unscaledTime * Drift % Tile);
            style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Left, new Length(x));
        }

        private static Texture2D FilmTexture()
        {
            if (film != null) return film;
            film = new Texture2D(TexWidth, TexHeight, TextureFormat.RGBA32, false)
            {
                name = "LifeSheenFilm", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave,
            };
            var px = new Color[TexWidth * TexHeight];
            for (int y = 0; y < TexHeight; y++)
            {
                float v = y / (TexHeight - 1f); // 0 = bottom, 1 = top
                float glint = Mathf.Exp(-Mathf.Pow((v - 0.78f) / 0.09f, 2f)); // the glassy top highlight
                float a = Mathf.Lerp(0.35f, 0.85f, v) + 0.15f * glint;
                for (int x = 0; x < TexWidth; x++)
                {
                    float thick = x / (float)TexWidth + v * 0.12f;
                    var c = FilmAt(thick);
                    c = Color.Lerp(c, Color.white, 0.3f + 0.6f * glint);
                    c.a = Mathf.Clamp01(a);
                    px[y * TexWidth + x] = c;
                }
            }
            film.SetPixels(px);
            film.Apply(false, true);
            return film;
        }

        /// <summary>The thin-film colour at <paramref name="thick"/> (it repeats every whole step); <see cref="AuraRibbon"/> shares it.</summary>
        internal static Color FilmAt(float thick) => new Color(Band(thick, 0f), Band(thick, 0.33f), Band(thick, 0.67f));

        private static float Band(float thick, float shift)
        {
            float f = 0.5f + 0.5f * Mathf.Cos(2f * Mathf.PI * (thick * Film + shift));
            return f * f;
        }
    }
}
