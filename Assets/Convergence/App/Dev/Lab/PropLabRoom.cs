#if CONVERGENCE_DEV || UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App.Dev
{
    /// <summary>
    /// GG-T3690 (docs/FEEL_LAB.md "Prop Lab"): <c>lab:prop</c>. Every <see cref="CastProps"/> prop spins on its own tile of a
    /// square grid, rendered by a small 3D rig far off on <see cref="CastCinematic.Layer"/> into a texture over the board. A tap
    /// on a tile picks that prop; one button per <see cref="PropMove"/> plays the motion with the picked prop on a tilted
    /// stage, over and over, so the <c>prop.*</c> dials can be turned while it plays; Grid goes back. Dev text, English only,
    /// never shipped.
    /// </summary>
    public sealed class PropLabRoom : LabRoom
    {
        public override string Id => "prop";
        public override string Purpose => "Every cast prop spins on its tile: tap one to pick it, then play a motion. Turn the prop.* dials while it loops.";
        public override int Seed => 3690;
        public override int Cols => Grid;
        public override int Rows => Grid;

        /// <summary>Tiles along the grid's side: the smallest square that holds every prop.</summary>
        private static int Grid => Mathf.CeilToInt(Mathf.Sqrt(CastProps.Ids.Count));
        private const float Fov = 30f, ViewPixels = 640f, Pause = 0.45f;
        private static readonly Vector3 Origin = new Vector3(-30000f, 20000f, 0f);
        private static readonly Color[] Tints =
        {
            new Color(0.45f, 0.9f, 1f), Palette.GoldLight, Palette.Good, Palette.Life, Palette.Mana, Palette.Warn,
        };

        private LabRoomFrame frame;
        private VisualElement controls, view;
        private Label readout;
        private GameObject rig, gridRoot, stageRoot;
        private Camera cam;
        private RenderTexture texture;
        private readonly List<(Transform t, Material m)> gridProps = new List<(Transform, Material)>();
        private readonly List<(Transform t, Material m, Vector3 scale)> performers = new List<(Transform, Material, Vector3)>();
        private readonly List<Material> stageMats = new List<Material>();
        private VisualElement wiredBoard;
        private int picked;
        private PropMove? playing;
        private float clock;
        private int loops;

        public override void Build(LabRoomFrame f)
        {
            frame = f;
            Teardown();
            BuildControls(f);
            BuildRig();
            BuildView(f);
            ShowGrid();
        }

        public override void OnTap(LabRoomFrame f, Vector2Int tile)
        {
            if (playing != null) { Play(playing.Value); f.Responded(); return; }
            int i = tile.y * Grid + tile.x;
            if (i < CastProps.Ids.Count) picked = i;
            f.Flash(tile);
            ShowReadout();
        }

        public override void Tick(LabRoomFrame f, float dt)
        {
            if (rig == null) return;
            float spin = PropMotion.Spin * 0.25f * dt;
            foreach (var (t, m) in gridProps)
            {
                t.Rotate(Vector3.up, spin, UnityEngine.Space.World);
                m.SetFloat("_Rim", CastProps.Rim);
            }
            if (playing == null) return;
            clock += dt;
            float d = PropMotion.Fly;
            if (clock >= d + Pause) { clock = 0f; loops++; }
            float t01 = Mathf.Clamp01(clock / d);
            var (move, from, to, count) = Setup(playing.Value);
            for (int i = 0; i < performers.Count; i++)
            {
                var p = performers[i];
                PropMotion.Apply(p.t, PropMotion.Evaluate(move, from, to, t01, d, i, count, Seed + loops), p.scale, p.m);
                p.m.SetFloat("_Rim", CastProps.Rim);
                p.m.SetFloat("_Phase", clock);
            }
        }

        public override void Close()
        {
            Teardown();
            FeelDials.Changed -= OnDial;
        }

        private void BuildControls(LabRoomFrame f)
        {
            FeelDials.Changed -= OnDial;
            FeelDials.Changed += OnDial;
            if (controls != null && controls.parent != null) return;
            var page = f.Board.parent;
            controls = new VisualElement { name = "lab-prop-controls" };
            page.Insert(page.IndexOf(f.Board), controls);
            var row = Ui.El("row", controls);
            row.style.flexWrap = Wrap.Wrap;
            Ui.Button("Grid", ShowGrid, "btn--small", row).name = "lab-prop-grid";
            foreach (PropMove m in System.Enum.GetValues(typeof(PropMove)))
            {
                var move = m;
                Ui.Button(PropMotion.IdOf(move), () => Play(move), "btn--small", row).name = "lab-prop-" + PropMotion.IdOf(move);
            }
            readout = Ui.Text("", "small", controls);
            readout.name = "lab-prop-readout";
            readout.style.whiteSpace = WhiteSpace.Normal;
        }

        private void BuildRig()
        {
            rig = new GameObject("PropLabRig") { hideFlags = HideFlags.DontSave };
            rig.transform.position = Origin;
            cam = new GameObject("Camera").AddComponent<Camera>();
            cam.transform.SetParent(rig.transform, false);
            cam.fieldOfView = Fov;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 60f;
            cam.cullingMask = 1 << CastCinematic.Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Ink.WithA(0f);
            cam.depth = -61;
            texture = new RenderTexture((int)ViewPixels, (int)ViewPixels, 24, RenderTextureFormat.ARGB32) { name = "PropLabView", antiAliasing = 4 };
            texture.Create();
            cam.targetTexture = texture;

            gridRoot = new GameObject("Grid") { layer = CastCinematic.Layer };
            gridRoot.transform.SetParent(rig.transform, false);
            gridProps.Clear();
            for (int i = 0; i < CastProps.Ids.Count; i++)
            {
                var id = CastProps.Ids[i];
                var mat = CastProps.NewMaterial(Tints[i % Tints.Length]);
                var go = CastProps.Spawn(id, gridRoot.transform, mat, CastCinematic.Layer, 0.9f / Mathf.Max(0.3f, CastProps.Size(id)));
                if (go == null) { Object.Destroy(mat); continue; }
                go.transform.localPosition = new Vector3(i % Grid - (Grid - 1) / 2f, (Grid - 1) / 2f - i / Grid, 0f);
                go.transform.localRotation = Quaternion.Euler(-12f, i * 37f, 0f);
                gridProps.Add((go.transform, mat));
            }
            stageRoot = new GameObject("Stage") { layer = CastCinematic.Layer };
            stageRoot.transform.SetParent(rig.transform, false);
        }

        private void BuildView(LabRoomFrame f)
        {
            var b = f.Board;
            b.style.flexGrow = 0;
            if (wiredBoard != b)
            {
                wiredBoard = b;
                b.RegisterCallback<GeometryChangedEvent>(_ => Fit());
            }
            view = new VisualElement { name = "lab-prop-view", pickingMode = PickingMode.Ignore };
            view.style.position = Position.Absolute;
            view.style.left = view.style.top = view.style.right = view.style.bottom = 0;
            view.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(texture));
            b.Add(view);
            Fit();
        }

        private void Fit()
        {
            if (frame == null) return;
            float w = frame.Board.resolvedStyle.width;
            if (float.IsNaN(w) || w <= 0f) return;
            if (Mathf.Abs(frame.Board.resolvedStyle.height - w) > 0.5f) frame.Board.style.height = w;
        }

        private void ShowGrid()
        {
            playing = null;
            ClearStage();
            if (gridRoot != null) gridRoot.SetActive(true);
            if (cam != null)
            {
                float dist = Grid / 2f / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);
                cam.transform.localPosition = new Vector3(0f, 0f, -dist);
                cam.transform.localRotation = Quaternion.identity;
            }
            frame?.Responded();
            ShowReadout();
        }

        private void Play(PropMove move)
        {
            if (rig == null) return;
            ClearStage();
            gridRoot.SetActive(false);
            cam.transform.localPosition = new Vector3(0f, 3.4f, -7.5f);
            cam.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, 0.6f, 0f) - cam.transform.localPosition);
            var id = CastProps.Ids[picked];
            var (_, _, _, count) = Setup(move);
            for (int i = 0; i < count; i++)
            {
                var mat = CastProps.NewMaterial(Tints[picked % Tints.Length]);
                stageMats.Add(mat);
                var go = CastProps.Spawn(id, stageRoot.transform, mat, CastCinematic.Layer);
                if (go != null) performers.Add((go.transform, mat, go.transform.localScale));
            }
            playing = move;
            clock = 0f;
            loops = 0;
            frame?.Responded();
            ShowReadout();
        }

        /// <summary>Each motion's demo: its from and to points on the stage (tiles) and how many props it flies.</summary>
        private static (PropMove move, Vector3 from, Vector3 to, int count) Setup(PropMove m)
        {
            switch (m)
            {
                case PropMove.Orbit: return (m, new Vector3(1.2f, 0.5f, 0f), new Vector3(0f, 0.5f, 0f), 3);
                case PropMove.Rain: return (m, Vector3.zero, new Vector3(0f, 0.2f, 0f), 6);
                case PropMove.Burst: return (m, new Vector3(0f, 0.4f, 0f), new Vector3(1.6f, 0.4f, 0f), 8);
                case PropMove.HoverBob: return (m, new Vector3(-1.5f, 0.3f, 0f), new Vector3(0f, 0.8f, 0f), 1);
                case PropMove.Rise: return (m, new Vector3(0f, -0.4f, 0f), new Vector3(0f, 1.3f, 0f), 1);
                case PropMove.Slam: return (m, new Vector3(-1.2f, 0.3f, 0f), new Vector3(0.3f, 0.3f, 0f), 1);
                default: return (m, new Vector3(-2.4f, 0.4f, 0f), new Vector3(2.4f, 0.4f, 0f), 1);
            }
        }

        private void ClearStage()
        {
            performers.Clear();
            if (stageRoot != null)
                foreach (Transform child in stageRoot.transform) Object.Destroy(child.gameObject);
            foreach (var m in stageMats) Object.Destroy(m);
            stageMats.Clear();
        }

        private void Teardown()
        {
            playing = null;
            ClearStage();
            foreach (var (_, m) in gridProps) Object.Destroy(m);
            gridProps.Clear();
            view?.RemoveFromHierarchy();
            view = null;
            if (cam != null) cam.targetTexture = null;
            if (rig != null) Object.Destroy(rig);
            rig = gridRoot = stageRoot = null;
            cam = null;
            if (texture != null) { texture.Release(); Object.Destroy(texture); }
            texture = null;
        }

        private void OnDial(string id) => ShowReadout();

        private void ShowReadout()
        {
            if (readout == null) return;
            var id = CastProps.Ids[Mathf.Clamp(picked, 0, CastProps.Ids.Count - 1)];
            var mesh = CastProps.Shared(id);
            int tris = mesh != null ? mesh.triangles.Length / 3 : 0;
            readout.text = $"Prop {id} ({tris} tris, {CastProps.Size(id):0.##} tiles)  |  {(playing == null ? "grid" : PropMotion.IdOf(playing.Value))}"
                + $"  |  scale {CastProps.Scale:0.##}, spin {PropMotion.Spin:0} deg/s, fly {PropMotion.Fly:0.##} s, arc {PropMotion.Arc:0.##} tiles, rim {CastProps.Rim:0.##}"
                + $"  |  {CastProps.Ids.Count} props: {string.Join(", ", CastProps.Ids)}";
        }
    }
}
#endif
