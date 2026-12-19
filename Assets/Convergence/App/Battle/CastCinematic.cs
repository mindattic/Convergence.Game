using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.App.Dev;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T3633 (prototype, owner 2026-12-19 "casting tips the board flat"; docs/FEEL_LAB.md "Cast Lab"): when a skill,
    /// spell or item resolves, the whole board tips back in real 3D and the caster and the affected units rise out of their
    /// tiles as standing holograms, the effect plays on them, and the board tips back. Off by default: the battle plays it
    /// only while the dev dial <see cref="OnDial"/> is 1 (<see cref="On"/>; never in a release or store build, where every
    /// dial is its shipped value). Removable: this file, its shader, the Cast Lab room, three dial lines and one line in
    /// <c>BattleScreen.AbilityAnim</c>.
    /// <para>How: the board is UI Toolkit, so at the end of a frame the screen is captured into a texture
    /// (<see cref="ScreenCapture.CaptureScreenshotIntoRenderTexture"/>) and the board's rectangle of it is put on a quad in
    /// a small 3D rig far off on layer <see cref="Layer"/>. A perspective camera frames that quad exactly where the board
    /// sits on screen, so the first frame matches the live board; the quad then rotates about its horizontal axis (with a
    /// little roll), and each figure stands up as a camera-facing billboard at its tile's 3D position on the tipped plane.
    /// The camera renders into a screen-sized texture shown by one overlay element over the whole panel while the real board
    /// is hidden. Numbers and sparkles are UI elements placed at the figures' projected points. A tap anywhere skips.</para>
    /// <para>It runs inside the battle's playback coroutine, as the caster cut-in does, so the battle waits on it like any
    /// other beat. Reduce Motion: no tip and no rise; the holograms fade in flat over their tiles for the beat and fade out.</para>
    /// </summary>
    public sealed class CastCinematic
    {
        public const int Layer = 27; // ShardRig 28, MoonRig 29, SomnolithRig 30, VfxPrefabLayer 31

        public const string OnDial = "cast.cinematic", TipDial = "cast.tip", HoldDial = "cast.hold";
        /// <summary>Shipped: off. 1 plays the cinematic on every skill, spell and item in battle.</summary>
        public const float Enabled = 0f;
        /// <summary>Degrees the board tips back from facing the player.</summary>
        public const float TipDegrees = 58f;
        /// <summary>Seconds the effect holds on the standing holograms.</summary>
        public const float HoldSeconds = 0.7f;

        private const float RollDegrees = -14f, TipInSeconds = 0.45f, RiseAt = 0.3f, RiseSeconds = 0.35f, OutSeconds = 0.45f,
            SinkSeconds = 0.22f, CalmFade = 0.2f, FigureTiles = 1.9f, Fov = 30f, MaxRtSide = 2048f;
        private const float RigX = -30000f;

        public static bool On => FeelDials.Get(OnDial, Enabled) >= 0.5f;
        public static float Tip => FeelDials.Get(TipDial, TipDegrees);
        public static float Hold => FeelDials.Get(HoldDial, HoldSeconds);

        /// <summary>One unit standing up: its foot point in board pixels, its art, its tint, and an optional number.</summary>
        public sealed class Figure
        {
            public Vector2 At;
            public Texture Art;
            public Color Tint = Palette.Mana;
            public bool Caster;
            public string Number;
            public Color NumberColor = Palette.White;
        }

        /// <summary>The caster and every unit it touched (once each), at their view tiles, in the ability's colour.</summary>
        public static List<Figure> Figures(BoardView board, Unit caster, IEnumerable<Unit> targets, Color c)
        {
            var list = new List<Figure>();
            var seen = new HashSet<int>();
            void AddOne(Unit u, bool isCaster)
            {
                if (u == null || !seen.Add(u.Id)) return;
                var at = board.Units.TryGetValue(u.Id, out var v) ? BoardView.CenterOf(v.Tile, v.W, v.H) : BoardView.CenterOf(u.Pos, u.W, u.H);
                list.Add(new Figure { At = at, Art = ArtOf(u), Tint = Color.Lerp(Palette.Mana, c, 0.5f), Caster = isCaster });
            }
            AddOne(caster, true);
            foreach (var t in targets) AddOne(t, false);
            return list;
        }

        /// <summary>The unit's full portrait (recoloured for its breed), the art the hologram is drawn from.</summary>
        public static Texture ArtOf(Unit u)
        {
            string id = u.IsCorpse && u.CorpseOf != null ? u.CorpseOf : u.Def?.Id;
            var tex = string.IsNullOrEmpty(id) ? null : Art.Portrait(id);
            if (tex != null && !string.IsNullOrEmpty(u.Breed)) tex = BreedArt.Recolor(tex, Art.PortraitFolder, u.Breed) ?? tex;
            return tex;
        }

        private static CastCinematic current;

        /// <summary>Tears down a cinematic still on screen (a lab room closing mid-cast).</summary>
        public static void Abort() => current?.Cleanup();

        /// <summary>Plays the cinematic over <paramref name="board"/>; returns at once with no panel, no graphics device,
        /// no figures or under Tween.Instant (automation).</summary>
        public static IEnumerator Play(BoardView board, IList<Figure> figures, bool calm)
        {
            if (board?.Root?.panel == null || figures == null || figures.Count == 0 || Tween.Instant
                || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) yield break;
            Abort();
            var shot = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32) { name = "CastShot" };
            shot.Create();
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshotIntoRenderTexture(shot);
            if (board.Root.panel == null) { shot.Release(); Object.Destroy(shot); yield break; }
            var cine = new CastCinematic(board, figures, shot, calm);
            current = cine;
            yield return cine.Run();
            cine.Cleanup();
        }

        private readonly BoardView board;
        private readonly IList<Figure> figures;
        private readonly bool calm;
        private readonly RenderTexture shot, view;
        private readonly GameObject rig;
        private readonly Transform pivot;
        private readonly Camera cam;
        private readonly Material boardMat;
        private readonly List<(Figure f, Transform t, Material m, float h)> holos = new List<(Figure, Transform, Material, float)>();
        private readonly VisualElement overlay;
        private readonly List<(Figure f, Label l)> numbers = new List<(Figure, Label)>();
        private readonly List<(Figure f, VisualElement e, float seed)> sparks = new List<(Figure, VisualElement, float)>();
        private readonly float W, H;
        private bool skipped, done;
        private StyleEnum<Visibility> boardWas;

        private Vector3 Origin => new Vector3(RigX, 0f, 0f);

        private CastCinematic(BoardView board, IList<Figure> figures, RenderTexture shot, bool calm)
        {
            this.board = board;
            this.figures = figures;
            this.shot = shot;
            this.calm = calm;
            var root = board.Root.panel.visualTree;
            W = Mathf.Max(1f, root.layout.width);
            H = Mathf.Max(1f, root.layout.height);
            var r = board.Root.worldBound;
            float ts = (board.Root.LocalToWorld(new Vector2(BoardView.Tile, 0f)) - board.Root.LocalToWorld(Vector2.zero)).x;

            rig = new GameObject("CastCinematicRig") { hideFlags = HideFlags.DontSave };
            rig.transform.position = Origin;
            var shader = Resources.Load<Shader>("Shaders/CastHologram");

            float dist = H / (2f * Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad));
            cam = new GameObject("Camera").AddComponent<Camera>();
            cam.transform.SetParent(rig.transform, false);
            cam.transform.localPosition = new Vector3(0f, 0f, -dist);
            cam.fieldOfView = Fov;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = dist * 3f;
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Ink.WithA(0f);
            cam.depth = -60;
            float k = Mathf.Min(1f, MaxRtSide / Mathf.Max(Screen.width, Screen.height));
            view = new RenderTexture(Mathf.Max(8, Mathf.RoundToInt(Screen.width * k)), Mathf.Max(8, Mathf.RoundToInt(Screen.height * k)), 24,
                RenderTextureFormat.ARGB32) { name = "CastView", antiAliasing = 4 };
            view.Create();
            cam.targetTexture = view;

            pivot = new GameObject("Board").transform;
            pivot.SetParent(rig.transform, false);
            pivot.localPosition = Local(r.center);
            var quad = Quad("Snapshot", pivot, shader);
            quad.localScale = new Vector3(r.width, r.height, 1f);
            boardMat = quad.GetComponent<Renderer>().sharedMaterial;
            boardMat.SetTexture("_MainTex", shot);
            boardMat.SetFloat("_Holo", 0f);
            float sx = r.width / W, sy = r.height / H, u0 = r.xMin / W, v0 = 1f - r.yMax / H;
            // The captured screen comes upside down where UVs start at the top (D3D, Metal, Vulkan).
            boardMat.SetTextureScale("_MainTex", SystemInfo.graphicsUVStartsAtTop ? new Vector2(sx, -sy) : new Vector2(sx, sy));
            boardMat.SetTextureOffset("_MainTex", SystemInfo.graphicsUVStartsAtTop ? new Vector2(u0, 1f - v0) : new Vector2(u0, v0));
            boardMat.renderQueue = 3000;

            foreach (var f in figures)
            {
                var t = Quad("Hologram", rig.transform, shader);
                var m = t.GetComponent<Renderer>().sharedMaterial;
                if (f.Art != null) m.SetTexture("_MainTex", f.Art);
                m.SetColor("_Tint", f.Tint);
                m.SetFloat("_Holo", 1f);
                m.renderQueue = 3001;
                float h = ts * (calm ? 1f : FigureTiles);
                float aspect = f.Art != null && f.Art.height > 0 ? (float)f.Art.width / f.Art.height : 0.7f;
                t.localScale = new Vector3(h * aspect, h, 1f);
                holos.Add((f, t, m, h));
            }

            overlay = new VisualElement { name = "cast-cinematic", pickingMode = PickingMode.Position };
            overlay.style.position = Position.Absolute;
            overlay.style.left = overlay.style.top = 0f;
            overlay.style.width = W;
            overlay.style.height = H;
            overlay.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(view));
            overlay.RegisterCallback<PointerDownEvent>(e => { skipped = true; e.StopPropagation(); });
            root.Add(overlay);
            foreach (var f in figures)
            {
                if (string.IsNullOrEmpty(f.Number)) continue;
                var l = new Label(f.Number) { pickingMode = PickingMode.Ignore };
                l.style.position = Position.Absolute;
                l.style.fontSize = 72f;
                l.style.color = f.NumberColor;
                l.style.unityFontStyleAndWeight = FontStyle.Bold;
                l.style.unityTextOutlineColor = Palette.Ink;
                l.style.unityTextOutlineWidth = 2f;
                l.style.opacity = 0f;
                overlay.Add(l);
                numbers.Add((f, l));
            }
            foreach (var f in figures)
                for (int i = 0; i < (f.Caster ? 9 : 7); i++)
                {
                    var e = new VisualElement { pickingMode = PickingMode.Ignore };
                    e.style.position = Position.Absolute;
                    e.style.width = e.style.height = f.Caster ? 16f : 20f;
                    e.style.backgroundColor = f.Tint;
                    e.style.rotate = new Rotate(new Angle(45f));
                    e.style.opacity = 0f;
                    overlay.Add(e);
                    sparks.Add((f, e, i / (float)(f.Caster ? 9 : 7)));
                }

            foreach (Transform tr in rig.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = Layer;
            boardWas = board.Root.style.visibility;
            board.Root.style.visibility = Visibility.Hidden;
            Pose(0f, 0f, 0f, 0f, 0f);
        }

        private static Transform Quad(string name, Transform parent, Shader shader)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            var rend = go.GetComponent<Renderer>();
            rend.sharedMaterial = shader != null ? new Material(shader) : new Material(Shader.Find("Hidden/InternalErrorShader"));
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            return go.transform;
        }

        /// <summary>A panel point (panel units) on the rig's screen plane, relative to the rig.</summary>
        private Vector3 Local(Vector2 p) => new Vector3(p.x - W / 2f, H / 2f - p.y, 0f);

        private Vector2 PanelOf(Vector3 world)
        {
            var v = cam.WorldToViewportPoint(world);
            return new Vector2(v.x * W, (1f - v.y) * H);
        }

        private IEnumerator Run()
        {
            float hold = Mathf.Max(0.1f, Hold);
            float tipIn = calm ? CalmFade : TipInSeconds, effectAt = calm ? CalmFade : RiseAt + RiseSeconds;
            float outAt = effectAt + hold, total = outAt + (calm ? CalmFade : OutSeconds);
            float t = 0f, clock = 0f;
            while (t < total && !skipped && !done)
            {
                float tip = calm ? 0f : Ease.InOut(Mathf.Clamp01(t / tipIn)) * (1f - Ease.InOut(Mathf.Clamp01((t - outAt) / OutSeconds)));
                float rise = calm ? 1f : Ease.Out(Mathf.Clamp01((t - RiseAt) / RiseSeconds)) * (1f - Mathf.Clamp01((t - outAt) / SinkSeconds));
                float alpha = calm ? Mathf.Clamp01(t / CalmFade) * (1f - Mathf.Clamp01((t - outAt) / CalmFade)) : rise > 0f ? 1f : 0f;
                float fx = t < effectAt || t > outAt ? 0f : (t - effectAt) / hold;
                Pose(tip, rise, alpha, fx, clock);
                yield return null;
                float dt = Tween.Dt * Mathf.Max(0.1f, Tween.Speed);
                t += dt;
                clock += dt;
            }
        }

        /// <summary>Everything at one moment: <paramref name="tip"/> 0..1 of the tip, the holograms' rise and alpha, and
        /// <paramref name="fx"/> 0..1 through the effect's beat (0 outside it).</summary>
        private void Pose(float tip, float rise, float alpha, float fx, float clock)
        {
            pivot.localRotation = Quaternion.Euler(Tip * tip, 0f, 0f) * Quaternion.Euler(0f, 0f, RollDegrees * tip);
            var r = board.Root.worldBound;
            foreach (var (f, t, m, h) in holos)
            {
                var foot = pivot.TransformPoint(Local(board.Root.LocalToWorld(f.At)) - Local(r.center));
                float lift = calm ? 0f : h * 0.08f * (1f - rise);
                t.position = foot + Vector3.up * (h / 2f - lift) - Vector3.forward * 2f;
                if (calm) t.position = foot - Vector3.forward * 2f;
                m.SetFloat("_Rise", rise);
                m.SetFloat("_Alpha", alpha * (calm ? 0.75f : 1f));
                m.SetFloat("_Phase", clock);
                m.SetFloat("_Flash", fx > 0f ? Mathf.Sin(Mathf.Clamp01(fx * 2f) * Mathf.PI) * (f.Caster ? 0.7f : 1f) : 0f);
            }
            foreach (var (f, l) in numbers)
            {
                var hd = holos.First(x => x.f == f);
                var head = PanelOf(hd.t.position + Vector3.up * hd.h * (calm ? 0.3f : 0.55f));
                float k = Mathf.Clamp01(fx * 4f);
                l.style.opacity = fx > 0f ? Mathf.Min(k, 1f - Mathf.Clamp01((fx - 0.8f) * 5f)) : 0f;
                l.style.left = head.x - 60f;
                l.style.top = head.y - 40f - 50f * fx;
                l.style.scale = new Scale(Vector2.one * (1f + 0.4f * (1f - k)));
            }
            foreach (var (f, e, seed) in sparks)
            {
                var hd = holos.First(x => x.f == f);
                float o = fx > 0f ? Mathf.Sin(Mathf.Clamp01(fx) * Mathf.PI) : 0f;
                e.style.opacity = o;
                if (o <= 0f) continue;
                Vector3 c = hd.t.position;
                Vector3 p;
                if (f.Caster)
                {
                    // A swirl: the motes orbit the caster, climbing as the beat runs.
                    float a = (seed + fx * 1.5f) * Mathf.PI * 2f;
                    p = c + new Vector3(Mathf.Cos(a) * hd.h * 0.32f, (fx - 0.3f + seed * 0.4f) * hd.h * 0.6f, 0f);
                }
                else
                {
                    // Sparkles drifting up from the feet past the head, each on its own column.
                    float x = (Mathf.Repeat(seed * 7.31f, 1f) - 0.5f) * hd.h * 0.55f;
                    float y = Mathf.Repeat(seed + fx, 1f) * hd.h * 1.1f - hd.h * 0.5f;
                    p = c + new Vector3(x, y, 0f);
                }
                var at = PanelOf(p);
                e.style.left = at.x - 10f;
                e.style.top = at.y - 10f;
            }
        }

        private void Cleanup()
        {
            if (done) return;
            done = true;
            if (current == this) current = null;
            if (board.Root != null) board.Root.style.visibility = boardWas;
            overlay?.RemoveFromHierarchy();
            if (cam != null) cam.targetTexture = null;
            if (rig != null)
            {
                foreach (var rend in rig.GetComponentsInChildren<Renderer>(true)) Object.Destroy(rend.sharedMaterial);
                Object.Destroy(rig);
            }
            if (view != null) { view.Release(); Object.Destroy(view); }
            if (shot != null) { shot.Release(); Object.Destroy(shot); }
        }
    }
}
