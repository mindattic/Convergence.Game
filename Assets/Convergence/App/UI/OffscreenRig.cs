using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T3029: what <see cref="SomnolithRig"/> and <see cref="MoonRig"/> share: one DontDestroyOnLoad rig per type, far
    /// off at its own world offset and on its own culling layer, rendered by an off-screen camera into a raw texture that the
    /// <see cref="SomnolithBloom"/> pass writes into the transparent texture attached UI layers show as their background. The
    /// camera renders only while an attached layer is on a panel; Reduce Motion holds the rig still. The rigs must never see
    /// each other: each keeps a distinct <see cref="CullLayer"/> (Moon 29, Somnolith 30, VfxPrefabLayer 31) and offset.
    /// </summary>
    public abstract class OffscreenRig<T> : MonoBehaviour where T : OffscreenRig<T>
    {
        protected static T instance;
        private static readonly List<WeakReference<VisualElement>> users = new List<WeakReference<VisualElement>>();

        protected Camera cam;
        protected RenderTexture rt;
        private RenderTexture raw; // the camera's own target; rt is it with the bloom (GG-T3049)
        private SomnolithBloom bloom;
        protected float t;

        /// <summary>The layer the rig's objects sit on and its camera and lights cull to.</summary>
        protected abstract int CullLayer { get; }

        /// <summary>Shows <paramref name="rig"/>'s render as <paramref name="e"/>'s background; false when there is no rig.</summary>
        protected static bool Attach(OffscreenRig<T> rig, VisualElement e)
        {
            if (rig == null) return false;
            e.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(rig.rt));
            users.Add(new WeakReference<VisualElement>(e));
            return true;
        }

        /// <summary>Makes the rig's object at world x <paramref name="offsetX"/> and sets it as the instance.</summary>
        protected static T Spawn(string name, float offsetX)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            if (Application.isPlaying) DontDestroyOnLoad(go);
            go.transform.position = new Vector3(offsetX, 0f, 0f);
            instance = go.AddComponent<T>();
            return instance;
        }

        /// <summary>The camera on view-space +z (world -z) at the distance where a 1-unit body fills
        /// <paramref name="fillHeight"/> of the frame, into a square HDR texture; returns its bloom pass to configure, which
        /// runs when URP has rendered the camera.</summary>
        protected SomnolithBloom BuildCamera(string name, float fovDegrees, float fillHeight, float farPad, float depth, int texSize)
        {
            float dist = 1f / fillHeight / (2f * Mathf.Tan(fovDegrees * 0.5f * Mathf.Deg2Rad));
            cam = new GameObject("Camera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.transform.localPosition = new Vector3(0f, 0f, -dist);
            cam.fieldOfView = fovDegrees;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = dist + farPad;
            cam.cullingMask = 1 << CullLayer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Clear;
            cam.allowHDR = true;
            cam.allowMSAA = true;
            cam.depth = depth;
            raw = new RenderTexture(texSize, texSize, 24, RenderTextureFormat.ARGBHalf) { name = name + " raw", antiAliasing = 4 };
            raw.Create();
            rt = new RenderTexture(texSize, texSize, 0, RenderTextureFormat.ARGBHalf) { name = name };
            rt.Create();
            cam.targetTexture = raw;
            bloom = new SomnolithBloom();
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += Rendered;
            cam.enabled = false;
            return bloom;
        }

        /// <summary>A shadowless directional light on the rig's layer, shining from view-space <paramref name="from"/>.</summary>
        protected void AddLight(Vector3 from, Color c, float intensity)
        {
            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(transform, false);
            l.type = LightType.Directional;
            l.color = c;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            l.cullingMask = 1 << CullLayer;
            l.transform.rotation = Quaternion.LookRotation(-SomnolithRig.ViewToWorld(from));
        }

        /// <summary>The SomnolithSatellite PBR material with its maps (each optional) and a mana-blue rim.</summary>
        protected static Material SatelliteMaterial(Shader shader, Texture albedo, Texture gloss, Texture normal, float bump,
            float rimPower, float rimIntensity)
        {
            var mat = new Material(shader);
            if (albedo != null) mat.SetTexture("_MainTex", albedo);
            if (gloss != null) mat.SetTexture("_MetallicGlossMap", gloss);
            if (normal != null) mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", bump);
            mat.SetColor("_RimColor", SomnolithRig.ManaBlue);
            mat.SetFloat("_RimPower", rimPower);
            mat.SetFloat("_RimIntensity", rimIntensity);
            return mat;
        }

        protected static void NoShadows(Renderer r)
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>Dresses an instantiated model: <paramref name="mat"/> on every renderer, every object on the rig's layer,
        /// then D = 1: its longest bounding-box edge scaled to one unit and its bounds centred on <paramref name="pivot"/>.</summary>
        protected void FitModel(GameObject inst, Transform pivot, Material mat)
        {
            var rs = inst.GetComponentsInChildren<Renderer>();
            foreach (var r in rs)
            {
                r.sharedMaterial = mat;
                NoShadows(r);
            }
            foreach (var tr in inst.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = CullLayer;
            if (rs.Length == 0) return;
            Bounds Box()
            {
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                return b;
            }
            var box = Box();
            float longest = Mathf.Max(box.size.x, Mathf.Max(box.size.y, box.size.z));
            inst.transform.localScale *= 1f / Mathf.Max(1e-5f, longest);
            box = Box();
            inst.transform.position -= box.center - pivot.position;
        }

        /// <summary>Renders one frame now on <paramref name="background"/> (the screenshot tool; at runtime the camera
        /// renders itself).</summary>
        protected RenderTexture RenderFrame(Color background)
        {
            cam.backgroundColor = background;
            cam.Render();
            bloom.Apply(raw, rt);
            cam.backgroundColor = Palette.Clear;
            return rt;
        }

        /// <summary>One frame at <paramref name="size"/> pixels square, for pictures larger than the rig's own (the app icon,
        /// GG-T3857). The caller releases it.</summary>
        protected RenderTexture RenderLarge(int size, Color background)
        {
            var big = new RenderTexture(size, size, 24, RenderTextureFormat.ARGBHalf) { antiAliasing = 4 };
            var done = new RenderTexture(size, size, 0, RenderTextureFormat.ARGBHalf);
            cam.backgroundColor = background;
            cam.targetTexture = big;
            cam.Render();
            bloom.Apply(big, done);
            cam.targetTexture = raw;
            cam.backgroundColor = Palette.Clear;
            big.Release();
            return done;
        }

        /// <summary>Called each frame with whether the rig is held (no layer shown, or Reduce Motion).</summary>
        protected virtual void Hold(bool held) { }

        /// <summary>Moves the rig on by <paramref name="dt"/> seconds of game time (<see cref="Tween.Dt"/>, 0 while paused) while it is not held.</summary>
        protected abstract void Step(float dt);

        protected void Update()
        {
            bool shown = false;
            for (int i = users.Count - 1; i >= 0; i--)
            {
                if (!users[i].TryGetTarget(out var e)) { users.RemoveAt(i); continue; }
                if (e.panel != null) shown = true;
            }
            cam.enabled = shown;
            var app = GameApp.I;
            bool held = !shown || (app != null && app.Settings != null && app.Settings.ReduceMotion);
            Hold(held);
            if (held) return;
            Step(Mathf.Min(Tween.Dt, 0.1f));
        }

        private void Rendered(UnityEngine.Rendering.ScriptableRenderContext context, Camera c)
        {
            if (c == cam) bloom.Apply(raw, rt);
        }

        protected void OnDestroy()
        {
            if (instance == this) instance = null;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= Rendered;
            if (rt != null) rt.Release();
            if (raw != null) raw.Release();
        }
    }
}
