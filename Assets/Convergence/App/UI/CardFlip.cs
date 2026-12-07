using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T1071: the one flip rule for anything that turns about its vertical (Y) axis on a flat UI: a timeline diamond
    /// spinning on a pushback, an actor tile card flipping (GG-T1072). Drawn orthographically: the width scales by
    /// |cos(angle)|, so at 90° the face is truly edge-on (about a pixel thick), and the face swaps exactly there:
    /// the front while cos(angle) ≥ 0 (facing the camera), the back only once it has turned past 90° (facing away).
    /// Because the swap lands on the edge-on frame, there is no visible pop.
    /// </summary>
    public static class CardFlip
    {
        /// <summary>True while the front faces the camera: cos(angle) ≥ 0, i.e. the angle (mod 360) is within
        /// [0, 90] or [270, 360). Exactly 90° (and 270°) is edge-on and still counts as the front.</summary>
        public static bool FrontFacing(float degrees)
        {
            float a = Mathf.Repeat(degrees, 360f);
            return a <= 90f || a >= 270f;
        }

        /// <summary>The projected width share, |cos(angle)|, floored at <paramref name="minScale"/> (pass 1 ÷ the drawn
        /// width in px to keep the edge-on frame one pixel thick rather than vanishing).</summary>
        public static float WidthScale(float degrees, float minScale = 0f) =>
            Mathf.Max(minScale, Mathf.Abs(Mathf.Cos(degrees * Mathf.Deg2Rad)));

        /// <summary>Both at once: which face shows and how wide it is drawn.</summary>
        public static (bool front, float widthScale) At(float degrees, float minScale = 0f) =>
            (FrontFacing(degrees), WidthScale(degrees, minScale));

        /// <summary>
        /// Applies the rule to a pair of face elements: shows <paramref name="back"/> (above the front) only while the
        /// angle faces away, and returns the width scale for the caller to fold into its own X scale (the host usually
        /// has a scale of its own, so this never writes one).
        /// </summary>
        public static float Apply(VisualElement back, float degrees, float minScale = 0f)
        {
            var (front, w) = At(degrees, minScale);
            if (back != null)
            {
                back.style.display = front ? DisplayStyle.None : DisplayStyle.Flex;
                if (!front) back.BringToFront();
            }
            return w;
        }

        private static bool ReduceMotion => GameApp.I?.Settings?.ReduceMotion == true;

        /// <summary>
        /// GG-T2437: the one flip over time. Turns <paramref name="host"/> <paramref name="degrees"/> about its Y axis
        /// over <paramref name="seconds"/> (360 = a full spin back to the front, 180 = it ends face down): its X scale
        /// runs through |cos| (down to one pixel edge-on, folded into the host's own scale), the back shows past 90° and
        /// the front again past 270°. <paramref name="faces"/> hears each face swap (true = front) so a host can hide
        /// front parts that sit above the back; <paramref name="atBack"/> runs once, when the back first faces the
        /// camera, so a change to the front happens unseen. <paramref name="sound"/> plays as it starts. Reduce Motion:
        /// no turn, the back crossfades in over the front (and out again on a full turn).
        /// </summary>
        public static IEnumerator Flip(VisualElement host, VisualElement back, float seconds, float degrees = 360f,
            string sound = null, System.Action<bool> faces = null, System.Action atBack = null, float volume = 1f, float pitch = 1f)
        {
            if (host == null || back == null) yield break;
            if (!string.IsNullOrEmpty(sound)) GameApp.I?.Audio?.Sfx(sound, volume, pitch);
            bool endsFront = FrontFacing(degrees);
            bool fired = atBack == null;
            if (ReduceMotion)
            {
                back.style.display = DisplayStyle.Flex;
                back.BringToFront();
                yield return Tween.Run(seconds, k =>
                {
                    back.style.opacity = endsFront ? Mathf.Sin(Mathf.PI * k) : k;
                    if (!fired && k >= 0.5f) { fired = true; atBack(); }
                });
                if (!fired) atBack();
                back.style.opacity = 1f;
                back.style.display = endsFront ? DisplayStyle.None : DisplayStyle.Flex;
                faces?.Invoke(endsFront);
                yield break;
            }
            var s = host.style.scale.keyword == StyleKeyword.Undefined ? (Vector2)host.style.scale.value.value : Vector2.one;
            float onePixel = 1f / Mathf.Max(1f, host.resolvedStyle.width * Mathf.Abs(s.x));
            bool? showingFront = null;
            void Pose(float deg)
            {
                bool front = FrontFacing(deg);
                if (showingFront != front) { showingFront = front; faces?.Invoke(front); }
                float w = Apply(back, deg, onePixel);
                host.style.scale = new Scale(new Vector2(s.x * w, s.y));
                if (!fired && deg >= 180f) { fired = true; atBack(); }
            }
            yield return Tween.Run(seconds, k => Pose(degrees * k), Tween.EaseInOut);
            Pose(degrees);
            if (!fired) atBack();
            host.style.scale = new Scale(new Vector2(s.x * WidthScale(degrees, onePixel), s.y));
        }

        /// <summary>GG-T2437: holds a host face down (or face up again) with no turn: the back shown over the front at
        /// full width, or hidden. <paramref name="faces"/> as in <see cref="Flip"/>.</summary>
        public static void Hold(VisualElement back, bool faceDown, System.Action<bool> faces = null)
        {
            if (back == null) return;
            back.style.opacity = 1f;
            back.style.display = faceDown ? DisplayStyle.Flex : DisplayStyle.None;
            if (faceDown) back.BringToFront();
            faces?.Invoke(!faceDown);
        }
    }
}
