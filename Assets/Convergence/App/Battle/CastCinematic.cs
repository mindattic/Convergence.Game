using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.App.Dev;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>What a cast touched, which picks its camera shot (GG-T3688).</summary>
    public enum CastShape { Self, Ally, Enemy, Area, Item }

    /// <summary>The cast cinematic's camera shots (GG-T3688); <see cref="Auto"/> picks one from the cast's shape.</summary>
    public enum CastShot { Auto, PushIn, Arc, Crane, LowOrbit, SnapZoom }

    /// <summary>
    /// GG-T3633 (owner 2026-12-19 "casting tips the board flat"; kept and switched on, owner 2026-12-19 "keep cinematic,
    /// game changer"; docs/FEEL_LAB.md "Cast Lab"): when a skill, spell or item resolves, the whole board tips back in real
    /// 3D, the camera flies one of a few named shots (<see cref="CastShot"/>, GG-T3688) framed on every unit involved, and
    /// the caster and the affected units rise out of their tiles as holograms and resolve into the real characters (GG-T3859, owner 2026-12-26: "it spawns in
    /// hologram but resolves to the actual character before unleashing the ability") carrying the cast's numbers; every tile not
    /// taking part fades away; then
    /// the camera returns to the flat board and the board tips back. Battles play it while <see cref="OnDial"/> is 1
    /// (shipped: 1).
    /// <para>How: the board is UI Toolkit, so at the end of a frame the screen is captured into a texture
    /// (<see cref="ScreenCapture.CaptureScreenshotIntoRenderTexture"/>) and the board's rectangle of it is put on a quad in
    /// a small 3D rig far off on layer <see cref="Layer"/>. A perspective camera frames that quad exactly where the board
    /// sits on screen (the flat pose), so the first and last frames match the live board; in between the camera's pose is
    /// blended from the flat pose to the shot's path and back with an eased weight, so nothing jumps in or out. Each
    /// figure is an upright billboard turned to the camera at its tile's 3D position on the tipped plane. The camera
    /// renders into a screen-sized texture shown by one overlay element over the whole panel while the real board is
    /// hidden. Numbers and sparkles are UI elements placed at the figures' projected points. A tap anywhere skips.</para>
    /// <para>It runs inside the battle's playback coroutine, as the caster cut-in does, so the battle waits on it like any
    /// other beat. Reduce Motion: no tip, no rise and no camera move; the holograms fade in flat over their tiles for the
    /// beat and fade out.</para>
    /// <para>GG-T3715: with the ability's own <see cref="CastEffectDef"/> (cinematics.json) the beat runs as long as the recipe
    /// says and <see cref="CastFx"/> draws it in the rig; the figures flash, the numbers appear and the camera shakes at its
    /// impact. Without one, the plain sparkles play.</para>
    /// </summary>
    public sealed class CastCinematic
    {
        public const int Layer = 27; // ShardRig 28, MoonRig 29, SomnolithRig 30, VfxPrefabLayer 31

        public const string OnDial = "cast.cinematic", TipDial = "cast.tip", HoldDial = "cast.hold", ShotDial = "cast.shot",
            ZoomDial = "cast.zoom", OrbitDial = "cast.orbit", StaggerDial = "cast.stagger", DutchDial = "cast.dutch",
            WindUpDial = "cast.windup-skip", FloorDial = "cast.floor-fade";
        /// <summary>Shipped: on. 1 plays the cinematic on every skill, spell and item in battle; 0 turns it off.</summary>
        public const float Enabled = 1f;
        /// <summary>Degrees the board tips back from facing the player.</summary>
        public const float TipDegrees = 58f;
        /// <summary>Seconds the shot holds on the standing holograms between the move in and the move out.</summary>
        public const float HoldSeconds = 0.9f;
        /// <summary>0 = pick the shot from the cast's shape; 1..5 forces one <see cref="CastShot"/> on every cast.</summary>
        public const float ShotChoice = 0f;
        /// <summary>How close the shot frames its units: 1 fits them all with a margin, 2 is twice as close.</summary>
        public const float ZoomStrength = 1f;
        /// <summary>Degrees an orbiting shot (Arc, Low orbit) swings round the action.</summary>
        public const float OrbitDegrees = 40f;
        /// <summary>Seconds between one figure's rise and the next (the caster rises first).</summary>
        public const float RiseStagger = 0.07f;
        /// <summary>Degrees of camera roll a Dutch-tilted shot leans by (0 = never tilt).</summary>
        public const float DutchDegrees = 8f;
        /// <summary>1 = a cast that plays the cinematic skips the caster's portrait cut-in, so it is not much longer than
        /// one without; 0 = both play.</summary>
        public const float WindUpSkip = 1f;
        /// <summary>GG-T3731 (owner): how much of the board's floor (tiles, wash, grid lines) fades away as the board tips
        /// back, returning as it tips up; the units' own tiles stay. 1 = all of it, 0 = the floor stays.</summary>
        public const float FloorFade = 1f;

        private const float InSeconds = 0.4f, OutSeconds = 0.4f, RiseAt = 0.15f, RiseSeconds = 0.3f, MaxStagger = 0.3f,
            SinkSeconds = 0.22f, ResolveSeconds = 0.26f, CalmFade = 0.2f, FigureTiles = 1.9f, CrowdScale = 0.78f, CasterScale = 1.1f, Fov = 30f,
            MinHalfTiles = 1.3f, FitMargin = 1.12f, MaxRtSide = 2048f;
        /// <summary>How much of a taking-part unit's card fades while its character stands outside it.</summary>
        private const float EmptyCard = 0.7f;
        private const float RigX = -30000f;

        public static bool On => FeelDials.Get(OnDial, Enabled) >= 0.5f;
        public static float Tip => FeelDials.Get(TipDial, TipDegrees);
        public static float Hold => FeelDials.Get(HoldDial, HoldSeconds);
        public static CastShot ForcedShot => (CastShot)Mathf.Clamp(Mathf.RoundToInt(FeelDials.Get(ShotDial, ShotChoice)), 0, 5);
        public static float Zoom => Mathf.Max(0.3f, FeelDials.Get(ZoomDial, ZoomStrength));
        public static float Orbit => FeelDials.Get(OrbitDial, OrbitDegrees);
        public static float Stagger => Mathf.Max(0f, FeelDials.Get(StaggerDial, RiseStagger));
        public static float Dutch => FeelDials.Get(DutchDial, DutchDegrees);
        public static float Floor => Mathf.Clamp01(FeelDials.Get(FloorDial, FloorFade));
        public static bool SkipWindUp => FeelDials.Get(WindUpDial, WindUpSkip) >= 0.5f;

        /// <summary>One unit standing up: its foot point in board pixels, its art, its tint, and an optional number.</summary>
        public sealed class Figure
        {
            public int UnitId = -1;
            public Vector2 At;
            public Texture Art;
            public Color Tint = Palette.Mana;
            public bool Caster;
            public string Number;
            public Color NumberColor = Palette.White;
            /// <summary>GG-T3715: a picked tile with nobody on it: no hologram stands there, but the effect lands on it.</summary>
            public bool Ground;
            /// <summary>GG-T3859: neither caster nor target: a hero whose reactive answers this cast. It stands up too, untouched by
            /// the effect.</summary>
            public bool Reacting;
        }

        /// <summary>The tile a cast was aimed at, for a cast that touches no unit (a wall, a trap, a teleport).</summary>
        public static Figure GroundAt(Coord tile, Color c) => new Figure { At = BoardView.CenterOf(tile, 1, 1), Tint = c, Ground = true };

        /// <summary>The caster and every unit it touched (once each), at their view tiles, in the ability's colour.</summary>
        public static List<Figure> Figures(BoardView board, Unit caster, IEnumerable<Unit> targets, Color c, IEnumerable<Unit> reacting = null)
        {
            var list = new List<Figure>();
            var seen = new HashSet<int>();
            void AddOne(Unit u, bool isCaster, bool reacts = false)
            {
                if (u == null || !seen.Add(u.Id)) return;
                var at = board.Units.TryGetValue(u.Id, out var v) ? BoardView.CenterOf(v.Tile, v.W, v.H) : BoardView.CenterOf(u.Pos, u.W, u.H);
                list.Add(new Figure { UnitId = u.Id, At = at, Art = ArtOf(u), Tint = Color.Lerp(Palette.Mana, c, 0.5f), Caster = isCaster, Reacting = reacts });
            }
            AddOne(caster, true);
            foreach (var t in targets) AddOne(t, false);
            if (reacting != null) foreach (var r in reacting) AddOne(r, false, true);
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

        /// <summary>The shots a cast of <paramref name="shape"/> rotates through, its usual one first.</summary>
        public static CastShot[] ShotsFor(CastShape shape)
        {
            switch (shape)
            {
                case CastShape.Self: return new[] { CastShot.LowOrbit, CastShot.Arc };
                case CastShape.Ally: return new[] { CastShot.LowOrbit, CastShot.PushIn, CastShot.Arc };
                case CastShape.Enemy: return new[] { CastShot.PushIn, CastShot.Arc };
                case CastShape.Area: return new[] { CastShot.Crane, CastShot.Arc };
                default: return new[] { CastShot.SnapZoom, CastShot.LowOrbit };
            }
        }

        /// <summary>The shot, orbit direction and Dutch tilt for one cast: the forced shot if any, else the shape's shots
        /// rotated by <paramref name="seed"/> (the battle seed mixed with the cast's place in the battle), so a replay picks
        /// the same and one ability does not always look alike.</summary>
        public static (CastShot shot, int sign, bool dutch) Pick(CastShape shape, int seed, CastShot force)
        {
            uint h = (uint)seed * 2654435761u;
            h ^= h >> 15;
            var shots = ShotsFor(shape);
            var shot = force != CastShot.Auto ? force : ForcedShot != CastShot.Auto ? ForcedShot : shots[(int)(h % (uint)shots.Length)];
            return (shot, (h & 8u) != 0 ? 1 : -1, (h >> 4) % 3u == 0u);
        }

        private static CastCinematic current;

        /// <summary>Tears down a cinematic still on screen (a lab room closing mid-cast).</summary>
        public static void Abort() => current?.Cleanup();

        /// <summary>Plays the cinematic over <paramref name="board"/>; returns at once with no panel, no graphics device,
        /// no figures or under Tween.Instant (automation). <paramref name="dutch"/> null leaves the tilt to the pick.
        /// <paramref name="effect"/> is the ability's recipe, or null for the plain sparkles; <paramref name="onImpact"/> runs
        /// once as it lands. <paramref name="holdAt"/> freezes the beat at that share of the effect until
        /// <see cref="Abort"/> (the Developer Scene's stills).</summary>
        public static IEnumerator Play(BoardView board, IList<Figure> figures, bool calm, CastShape shape = CastShape.Ally,
            int seed = 0, CastShot force = CastShot.Auto, bool? dutch = null, CastEffectDef effect = null, System.Action onImpact = null,
            float? holdAt = null)
        {
            if (board?.Root?.panel == null || figures == null || figures.Count == 0 || Tween.Instant
                || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) yield break;
            Abort();
            var shot = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32) { name = "CastShot" };
            shot.Create();
            // A frame for the panel to repaint without the marks and ghosts the cast just cleared, then the capture.
            yield return null;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshotIntoRenderTexture(shot);
            if (board.Root.panel == null) { shot.Release(); Object.Destroy(shot); yield break; }
            if (force == CastShot.Auto && ForcedShot == CastShot.Auto && effect?.Shot != null && System.Enum.TryParse(effect.Shot, true, out CastShot own)) force = own;
            var pick = Pick(shape, seed, force);
#if CONVERGENCE_DEV || UNITY_EDITOR
            Debug.Log($"[cast-cinematic] shot {pick.shot} sign {pick.sign} dutch {dutch ?? pick.dutch} caster {figures[0].UnitId} shape {shape}");
#endif
            var cine = new CastCinematic(board, figures, shot, calm, pick.shot, pick.sign, dutch ?? pick.dutch, effect, seed) { onImpact = onImpact, holdAt = holdAt };
            current = cine;
            yield return cine.Run();
            cine.Cleanup();
        }

        private struct CamPose
        {
            public Vector3 Pos, Look;
            public float Fov, Roll;
        }

        private readonly BoardView board;
        private readonly IList<Figure> figures;
        private readonly bool calm, dutch;
        private readonly CastShot shotKind;
        private readonly int sign;
        private readonly RenderTexture shot, view;
        private readonly GameObject rig;
        private readonly Transform pivot;
        private readonly Camera cam;
        private readonly Material boardMat;
        private readonly List<(Figure f, Transform t, Material m, float h, float riseAt)> holos = new List<(Figure, Transform, Material, float, float)>();
        /// <summary>Each unit's own tile in the picture, and its figure (null: it takes no part, so its tile fades away).</summary>
        private readonly List<(Material m, Figure f)> tiles = new List<(Material, Figure)>();
        private readonly VisualElement overlay;
        private readonly List<(Figure f, Label l, int row)> numbers = new List<(Figure, Label, int)>();
        private readonly List<(Figure f, VisualElement e, float seed)> sparks = new List<(Figure, VisualElement, float)>();
        private readonly float W, H, flatDist, aspect;
        private Vector3 centre, casterAt, focusAt;
        private Vector3 extents;
        /// <summary>Each figure's foot and height on the fully tipped board (<see cref="Holds"/>).</summary>
        private readonly List<(Vector3 foot, float tall)> stands = new List<(Vector3, float)>();
        private float minHalf;
        private bool skipped, done;
        private StyleEnum<Visibility> boardWas;
        private readonly CastEffectDef effect;
        private readonly CastFx fx;
        private readonly VisualElement blink;
        private System.Action onImpact;
        private float? holdAt;
        private bool landed;

        private Vector3 Origin => new Vector3(RigX, 0f, 0f);

        private CastCinematic(BoardView board, IList<Figure> figures, RenderTexture shot, bool calm, CastShot shotKind, int sign, bool dutch,
            CastEffectDef effect, int seed)
        {
            this.board = board;
            this.effect = effect;
            this.figures = figures;
            this.shot = shot;
            this.calm = calm;
            this.shotKind = shotKind == CastShot.Auto ? CastShot.Arc : shotKind;
            this.sign = sign;
            this.dutch = dutch;
            var root = board.Root.panel.visualTree;
            W = Mathf.Max(1f, root.layout.width);
            H = Mathf.Max(1f, root.layout.height);
            aspect = W / H;
            var r = board.Root.worldBound;
            float ts = (board.Root.LocalToWorld(new Vector2(BoardView.Tile, 0f)) - board.Root.LocalToWorld(Vector2.zero)).x;

            rig = new GameObject("CastCinematicRig") { hideFlags = HideFlags.DontSave };
            rig.transform.position = Origin;
            var shader = Resources.Load<Shader>("Shaders/CastHologram");

            flatDist = H / (2f * Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad));
            cam = new GameObject("Camera").AddComponent<Camera>();
            cam.transform.SetParent(rig.transform, false);
            cam.transform.localPosition = new Vector3(0f, 0f, -flatDist);
            cam.fieldOfView = Fov;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = flatDist * 8f;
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
            var seen = Visible(board.Root);
            boardMat = Piece("Snapshot", seen, r, shader, 2999);
            // GG-T3731: every unit's tile is its own piece of the picture, so it stays while the floor under it fades.
            var standing = new Dictionary<VisualElement, Figure>();
            foreach (var f in figures)
                if (f.UnitId >= 0 && board.Units.TryGetValue(f.UnitId, out var uv)) standing[uv.Root] = f;
            foreach (var u in board.UnitLayer.Children())
            {
                var b = u.worldBound;
                if (u.resolvedStyle.display == DisplayStyle.None || u.resolvedStyle.opacity < 0.5f || !(b.width > 1f) || !(b.height > 1f) || !seen.Contains(b.center)) continue;
                float inset = UnitView.CardInset * ts / BoardView.Tile; // the card, without the strip of floor round it
                b = new Rect(b.x + inset, b.y + inset, b.width - 2f * inset, b.height - 2f * inset);
                var tile = Piece("Tile", b, r, shader, 3000);
                tile.SetFloat("_Corner", Radius.Card(BoardView.Tile) / BoardView.Tile);
                tiles.Add((tile, standing.TryGetValue(u, out var who) ? who : null));
            }

            // A crowd of figures stands smaller so each reads on its own; the caster stands a little taller and draws on top.
            bool crowd = figures.Count > 3;
            int order = 0;
            foreach (var f in figures)
            {
                if (f.Ground) continue;
                var t = Quad("Hologram", rig.transform, shader);
                var m = t.GetComponent<Renderer>().sharedMaterial;
                if (f.Art != null) m.SetTexture("_MainTex", f.Art);
                m.SetColor("_Tint", f.Tint);
                m.SetFloat("_Holo", 1f);
                m.renderQueue = f.Caster ? 3004 : 3003; // CastFx draws the ground under them and light over them
                float h = ts * (calm ? 1f : FigureTiles * (f.Caster ? CasterScale : crowd ? CrowdScale : 1f));
                float ar = f.Art != null && f.Art.height > 0 ? (float)f.Art.width / f.Art.height : 0.7f;
                t.localScale = new Vector3(h * ar, h, 1f);
                holos.Add((f, t, m, h, RiseAt + Mathf.Min(order * Stagger, MaxStagger)));
                order++;
            }

            overlay = new VisualElement { name = "cast-cinematic", pickingMode = PickingMode.Position };
            overlay.style.position = Position.Absolute;
            overlay.style.left = overlay.style.top = 0f;
            overlay.style.width = W;
            overlay.style.height = H;
            overlay.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(view));
            overlay.RegisterCallback<PointerDownEvent>(e => { skipped = true; e.StopPropagation(); });
            root.Add(overlay);
            int row = 0;
            foreach (var f in figures)
            {
                if (string.IsNullOrEmpty(f.Number)) continue;
                var l = new Label(f.Number) { pickingMode = PickingMode.Ignore };
                l.style.position = Position.Absolute;
                l.style.fontSize = crowd ? 58f : 72f;
                l.style.color = f.NumberColor;
                if (f.Number[0] == '+') Fonts.UseHeal(l); else Fonts.UseDamage(l); // GG-T3853: real heavy cuts, the same faces as on the board
                l.style.unityTextOutlineColor = Palette.Ink;
                l.style.unityTextOutlineWidth = 2f;
                l.style.opacity = 0f;
                overlay.Add(l);
                numbers.Add((f, l, row++ % 2));
            }
            foreach (var f in figures)
                for (int i = 0; effect == null && !f.Ground && i < (f.Caster ? 9 : 7); i++)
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
            if (effect != null)
            {
                fx = new CastFx(effect, rig.transform, pivot, cam, ts, Layer,
                    holos.Where(x => !x.f.Reacting).Select(x => new CastFx.Body { Feet = () => Foot(x.f), Height = calm ? 1f : x.h, Caster = x.f.Caster })
                        .Concat(figures.Where(x => x.Ground).Select(x => new CastFx.Body { Feet = () => Foot(x), Height = ts * 0.4f })), seed, calm);
                blink = new VisualElement { name = "cast-blink", pickingMode = PickingMode.Ignore };
                blink.style.position = Position.Absolute;
                blink.style.left = blink.style.top = blink.style.right = blink.style.bottom = 0f;
                blink.style.backgroundColor = Color.Lerp(Palette.White, fx.Main, 0.6f);
                blink.style.opacity = 0f;
                overlay.Insert(0, blink); // under the numbers
            }
            boardWas = board.Root.style.visibility;
            board.Root.style.visibility = Visibility.Hidden;
            Frame(ts);
            Pose(0f, 0f);
        }

        /// <summary>The box round every involved unit (feet and heads) on the fully tipped board: its centre and extents
        /// (which the shot fits), the caster's point and the point a push-in drives toward.</summary>
        private void Frame(float ts)
        {
            pivot.localRotation = calm ? Quaternion.identity : Quaternion.Euler(Tip, 0f, 0f);
            var b = new Bounds();
            bool any = false;
            casterAt = focusAt = Vector3.zero;
            bool haveFocus = false;
            foreach (var (f, _, _, h, _) in holos)
            {
                var foot = Foot(f);
                if (!any) { b = new Bounds(foot, Vector3.zero); any = true; }
                b.Encapsulate(foot);
                b.Encapsulate(foot + Vector3.up * h);
                stands.Add((foot, h));
                if (f.Caster) casterAt = foot + Vector3.up * h * 0.5f;
                else if (!haveFocus) { focusAt = foot + Vector3.up * h * 0.5f; haveFocus = true; }
            }
            centre = b.center;
            if (!haveFocus) focusAt = centre;
            if (casterAt == Vector3.zero) casterAt = centre;
            extents = b.extents;
            minHalf = ts * MinHalfTiles;
            pivot.localRotation = Quaternion.identity;
        }

        private Vector3 Foot(Figure f)
        {
            var r = board.Root.worldBound;
            return pivot.TransformPoint(Local(board.Root.LocalToWorld(f.At)) - Local(r.center));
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

        /// <summary>GG-T3731: the part of <paramref name="e"/> no clipping parent hides (the Developer Scene shows a few rows of
        /// the board), so the picture never holds what is drawn below it.</summary>
        private static Rect Visible(VisualElement e)
        {
            var r = e.worldBound;
            for (var p = e.parent; p != null; p = p.parent)
            {
                if (p.style.overflow.keyword != StyleKeyword.Undefined || p.style.overflow.value != Overflow.Hidden) continue;
                var c = p.worldBound;
                r = Rect.MinMaxRect(Mathf.Max(r.xMin, c.xMin), Mathf.Max(r.yMin, c.yMin), Mathf.Min(r.xMax, c.xMax), Mathf.Min(r.yMax, c.yMax));
            }
            return r.width > 1f && r.height > 1f ? r : e.worldBound;
        }

        /// <summary>A crop of the captured screen lying on the board where it was; <paramref name="r"/> is the board's rect.</summary>
        private Material Piece(string name, Rect at, Rect r, Shader shader, int queue)
        {
            var quad = Quad(name, pivot, shader);
            quad.localPosition = Local(at.center) - Local(r.center);
            quad.localScale = new Vector3(at.width, at.height, 1f);
            var m = quad.GetComponent<Renderer>().sharedMaterial;
            m.SetTexture("_MainTex", shot);
            m.SetFloat("_Holo", 0f);
            float sx = at.width / W, sy = at.height / H, u0 = at.xMin / W, v0 = 1f - at.yMax / H;
            // The captured screen comes upside down where UVs start at the top (D3D, Metal, Vulkan).
            m.SetTextureScale("_MainTex", SystemInfo.graphicsUVStartsAtTop ? new Vector2(sx, -sy) : new Vector2(sx, sy));
            m.SetTextureOffset("_MainTex", SystemInfo.graphicsUVStartsAtTop ? new Vector2(u0, 1f - v0) : new Vector2(u0, v0));
            m.renderQueue = queue;
            return m;
        }

        /// <summary>A panel point (panel units) on the rig's screen plane, relative to the rig.</summary>
        private Vector3 Local(Vector2 p) => new Vector3(p.x - W / 2f, H / 2f - p.y, 0f);

        private Vector2 PanelOf(Vector3 world)
        {
            var v = cam.WorldToViewportPoint(world);
            return new Vector2(v.x * W, (1f - v.y) * H);
        }

        /// <summary>When the recipe's effect starts: once the caster has risen and become real (GG-T3859), never while a hologram.</summary>
        private const float FxAt = RiseAt + RiseSeconds * 0.8f + ResolveSeconds;
        /// <summary>Seconds the shot holds: the dial, or as long as the recipe needs (scaled by the dial, so it still paces every cast).</summary>
        private float HoldFor => effect == null ? Hold + ResolveSeconds : FxAt + effect.Seconds * Hold / HoldSeconds - InSeconds;
        private float Total => OutAt + (calm ? CalmFade : OutSeconds);
        private float OutAt => calm ? CalmFade + Mathf.Max(0.1f, HoldFor) : InSeconds + Mathf.Max(0.2f, HoldFor);
        /// <summary>The recipe's own time, 0..1, at <paramref name="t"/> seconds into the beat.</summary>
        private float FxShare(float t) => calm ? Mathf.Clamp01(t / Total) : (t - FxAt) / Mathf.Max(0.05f, OutAt - FxAt);

        private IEnumerator Run()
        {
            float t = 0f, clock = 0f, total = Total;
            while (t < total && !skipped && !done)
            {
                Pose(t, clock);
                if (!landed && effect != null && FxShare(t) >= effect.Impact) { landed = true; onImpact?.Invoke(); }
                yield return null;
                float dt = Tween.Dt * Mathf.Max(0.1f, Tween.Speed);
                if (holdAt is float hold && FxShare(t) >= hold) continue; // a still: this moment, until Abort
                t += dt;
                clock += dt;
            }
            if (skipped || done) yield break;
            // The flat board, holograms gone, for one rendered frame before the live board comes back.
            Pose(total, clock);
            yield return null;
        }

        /// <summary>The camera's flat pose: the one that frames the live board exactly.</summary>
        private CamPose Flat => new CamPose { Pos = rig.transform.TransformPoint(new Vector3(0f, 0f, -flatDist)), Look = rig.transform.position, Fov = Fov };

        /// <summary>The shot's own pose <paramref name="s"/> 0..1 through the beat, on the fully tipped board.</summary>
        private CamPose ShotPose(float s)
        {
            float orbit = Orbit * sign, yaw = 0f, elev = 10f, dist = 1f, fov = Fov;
            var look = centre;
            switch (shotKind)
            {
                case CastShot.PushIn:
                {
                    // Over the caster's shoulder toward the target, pushing in.
                    var v = casterAt - focusAt;
                    float behind = new Vector2(v.x, v.z).sqrMagnitude > 1f ? Mathf.Atan2(-v.x, -v.z) * Mathf.Rad2Deg : 0f;
                    yaw = Mathf.Clamp(Mathf.DeltaAngle(0f, behind), -50f, 50f) * 0.7f;
                    elev = Mathf.Lerp(14f, 8f, s);
                    dist = Mathf.Lerp(1.15f, 0.8f, s);
                    look = Vector3.Lerp(centre, focusAt, 0.35f * s);
                    break;
                }
                case CastShot.Crane:
                    // Wide and rising: the camera climbs and pulls back over the whole area.
                    yaw = 0.25f * orbit * s;
                    elev = Mathf.Lerp(6f, 40f, s);
                    dist = Mathf.Lerp(0.95f, 1.12f, s);
                    break;
                case CastShot.LowOrbit:
                    // Low and slow round the caster.
                    yaw = Mathf.Lerp(-0.3f, 0.3f, s) * orbit;
                    elev = 3f;
                    dist = 0.9f;
                    look = Vector3.Lerp(centre, casterAt, 0.35f);
                    break;
                case CastShot.SnapZoom:
                    // A quick punch in on the item's user, then a slow drift.
                    yaw = 0.15f * orbit * s;
                    elev = 10f;
                    fov = Mathf.Lerp(Fov * 1.1f, Fov * 0.72f, Ease.Snap(Mathf.Clamp01(s * 3f)));
                    look = Vector3.Lerp(centre, casterAt, 0.3f);
                    break;
                default:
                    // Arc: a swing round the action's centre.
                    yaw = Mathf.Lerp(-0.5f, 0.5f, s) * orbit;
                    elev = 16f;
                    break;
            }
            // The box's width fits the horizontal view and its height (with half its depth) the vertical one; never further
            // back than the flat board's own camera, which already shows the whole board.
            float vHalf = fov * 0.5f * Mathf.Deg2Rad, hHalf = Mathf.Atan(Mathf.Tan(vHalf) * aspect);
            float dx = Mathf.Max(extents.x, minHalf) / Mathf.Tan(hHalf), dy = Mathf.Max(extents.y + extents.z * 0.5f, minHalf) / Mathf.Tan(vHalf);
            float fit = Mathf.Min(Mathf.Max(dx, dy) * FitMargin + extents.z, flatDist * 1.05f);
            var dir = Quaternion.Euler(elev, yaw, 0f) * Vector3.back;
            float back = fit * dist / Zoom, roll = dutch ? Dutch * sign : 0f;
            // GG-T3715: a shot never cuts a unit off. Its lean toward one figure gives way first, then the camera backs up.
            for (int i = 0; i < 10 && !Holds(look + dir * back, look, fov, roll); i++)
            {
                look = Vector3.Lerp(look, centre, 0.35f);
                back = Mathf.Min(back * 1.07f, Mathf.Max(back, flatDist * 1.2f));
            }
            return new CamPose { Pos = look + dir * back, Look = look, Fov = fov, Roll = roll };
        }

        /// <summary>A camera there sees every figure whole: feet, head and both sides, on the fully tipped board.</summary>
        private bool Holds(Vector3 pos, Vector3 look, float fov, float roll)
        {
            var inv = Quaternion.Inverse(Quaternion.LookRotation(look - pos, Vector3.up) * Quaternion.Euler(0f, 0f, roll));
            float v = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad), h = v * aspect;
            foreach (var (foot, tall) in stands)
                for (int c = 0; c < 4; c++)
                {
                    var q = inv * (foot + Vector3.up * (c < 2 ? 0f : tall) + Vector3.right * (tall * (c % 2 == 0 ? -0.22f : 0.22f)) - pos);
                    if (q.z <= 0f || Mathf.Abs(q.x) > q.z * h || Mathf.Abs(q.y) > q.z * v) return false;
                }
            return true;
        }

        /// <summary>Everything at <paramref name="t"/> seconds into the beat.</summary>
        private void Pose(float t, float clock)
        {
            float total = Total, outAt = OutAt;
            // The weight of the move: 0 is the flat board and the flat camera, 1 the tipped board and the shot's own pose.
            float w = calm ? 0f : t < InSeconds ? Ease.Smooth(Mathf.Clamp01(t / InSeconds)) : 1f - Ease.Smooth(Mathf.Clamp01((t - outAt) / OutSeconds));
            pivot.localRotation = Quaternion.Euler(Tip * w, 0f, 0f);
            boardMat.SetFloat("_Alpha", 1f - Floor * w);
            float gone = calm ? Mathf.Clamp01(t / CalmFade) * (1f - Mathf.Clamp01((t - outAt) / CalmFade)) : Mathf.Clamp01(w * 1.6f);
            foreach (var (tm, tf) in tiles) tm.SetFloat("_Alpha", 1f - gone * (tf == null ? 1f : EmptyCard)); // its card empties as the character steps out
            var flat = Flat;
            var p = calm ? flat : ShotPose(Ease.Smooth(Mathf.Clamp01(t / total)));
            var pos = Vector3.Lerp(flat.Pos, p.Pos, w);
            var look = Vector3.Lerp(flat.Look, p.Look, w);
            cam.fieldOfView = Mathf.Lerp(flat.Fov, p.Fov, w);
            cam.transform.rotation = Quaternion.LookRotation(look - pos, Vector3.up) * Quaternion.Euler(0f, 0f, p.Roll * w);
            cam.transform.position = pos;
            if (fx != null)
            {
                float u = FxShare(t);
                fx.Tick(u, clock, calm ? Mathf.Clamp01(t / CalmFade) * (1f - Mathf.Clamp01((t - outAt) / CalmFade)) : 1f);
                cam.transform.position += fx.ShakeAt(u);
                blink.style.opacity = fx.FlashAt(u);
            }
            var fwd = cam.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();
            var face = Quaternion.LookRotation(fwd, Vector3.up);

            foreach (var (f, tr, m, h, riseAt) in holos)
            {
                float rise, alpha, beat, real;
                if (calm)
                {
                    rise = 1f;
                    alpha = Mathf.Clamp01(t / CalmFade) * (1f - Mathf.Clamp01((t - outAt) / CalmFade));
                    real = Mathf.Clamp01((t - CalmFade) / ResolveSeconds) * (1f - Mathf.Clamp01((t - outAt) / CalmFade));
                    beat = t < CalmFade || t > outAt ? 0f : (t - CalmFade) / Mathf.Max(0.05f, outAt - CalmFade);
                }
                else
                {
                    float riseEnd = riseAt + RiseSeconds;
                    rise = Ease.Out(Mathf.Clamp01((t - riseAt) / RiseSeconds)) * (1f - Mathf.Clamp01((t - outAt) / SinkSeconds));
                    alpha = rise > 0f ? 1f : 0f;
                    // Real from just before it stands full height; a hologram again only as it goes back into its card.
                    real = t >= outAt ? 1f - Mathf.Clamp01((t - outAt) / (SinkSeconds * 0.5f)) : Mathf.Clamp01((t - riseAt - RiseSeconds * 0.8f) / ResolveSeconds);
                    riseEnd += ResolveSeconds;
                    beat = t < riseEnd || t > outAt ? 0f : (t - riseEnd) / Mathf.Max(0.05f, outAt - riseEnd);
                    // With a recipe the targets flash and the numbers show from its impact on; the caster glows from the start.
                    if (effect != null && !(f.Caster && string.IsNullOrEmpty(f.Number)))
                        beat = t > outAt ? 0f : Mathf.Clamp01((FxShare(t) - effect.Impact) / (1f - effect.Impact));
                }
                var foot = Foot(f);
                float lift = calm ? 0f : h * 0.08f * (1f - rise);
                tr.rotation = face;
                tr.position = calm ? foot - fwd * 2f : foot + Vector3.up * (h / 2f - lift) - fwd * 2f;
                m.SetFloat("_Rise", rise);
                m.SetFloat("_Real", real);
                m.SetFloat("_Alpha", alpha);
                m.SetFloat("_Phase", clock);
                m.SetFloat("_Flash", beat > 0f ? Mathf.Sin(Mathf.Clamp01(beat * 2f) * Mathf.PI) * (f.Caster ? 0.7f : 1f) : 0f);
                PlaceNumber(f, tr, h, beat);
                PlaceSparks(f, tr, h, beat);
            }
        }

        private void PlaceNumber(Figure f, Transform tr, float h, float beat)
        {
            foreach (var (nf, l, row) in numbers)
            {
                if (nf != f) continue;
                var head = PanelOf(tr.position + Vector3.up * h * (calm ? 0.3f : 0.55f));
                float k = Mathf.Clamp01(beat * 4f);
                l.style.opacity = beat > 0f ? Mathf.Min(k, 1f - Mathf.Clamp01((beat - 0.85f) * 6f)) : 0f;
                l.style.left = head.x - 60f;
                l.style.top = head.y - 40f - 40f * beat - row * 34f;
                l.style.scale = new Scale(Vector2.one * (1f + 0.4f * (1f - k)));
            }
        }

        private void PlaceSparks(Figure f, Transform tr, float h, float beat)
        {
            foreach (var (sf, e, seed) in sparks)
            {
                if (sf != f) continue;
                float o = beat > 0f ? Mathf.Sin(Mathf.Clamp01(beat) * Mathf.PI) : 0f;
                e.style.opacity = o;
                if (o <= 0f) continue;
                Vector3 c = tr.position, right = tr.right;
                Vector3 p;
                if (f.Caster)
                {
                    // A swirl: the motes orbit the caster, climbing as the beat runs.
                    float a = (seed + beat * 1.5f) * Mathf.PI * 2f;
                    p = c + right * (Mathf.Cos(a) * h * 0.32f) + Vector3.up * ((beat - 0.3f + seed * 0.4f) * h * 0.6f);
                }
                else
                {
                    // Sparkles drifting up from the feet past the head, each on its own column.
                    float x = (Mathf.Repeat(seed * 7.31f, 1f) - 0.5f) * h * 0.55f;
                    float y = Mathf.Repeat(seed + beat, 1f) * h * 1.1f - h * 0.5f;
                    p = c + right * x + Vector3.up * y;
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
            fx?.Dispose();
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
