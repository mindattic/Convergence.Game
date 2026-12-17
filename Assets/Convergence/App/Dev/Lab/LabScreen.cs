#if CONVERGENCE_DEV || UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App.Dev
{
    /// <summary>
    /// GG-T3348: the screen a <c>lab:&lt;room&gt;</c> scenario lands on. Header (Back, the room's name, a Dials button that
    /// slides the <see cref="FeelDialPanel"/> in from the right), the room's purpose, the readouts (taps, tap-to-response
    /// latency), the <see cref="LabRoomFrame"/> board and a Reset button. Opening it writes the Core dials into BattleConfig
    /// (<see cref="FeelDials.ApplyCore"/>); leaving puts the shipped values back. Dev text, English only, never shipped.
    /// </summary>
    public sealed class LabScreen : GameScreen
    {
        private readonly LabRoom room;
        private LabRoomFrame frame;
        private FeelDialPanel panel;

        public LabScreen(LabRoom room) { this.room = room; }

        public override string Id => "lab";
        public LabRoom Room => room;
        public LabRoomFrame Frame => frame;

        protected override void Build(VisualElement root)
        {
            var col = Ui.El("fill col", root);
            Ui.Header("Lab: " + room.Id, () => App.Router.Back(), col, out var right);
            var dials = Ui.Button("Dials", TogglePanel, "btn--small", right);
            dials.name = "lab-dials";
            var body = Ui.PageBody(col);
            var page = Ui.Panel(body, null, true, "lab-room");
            if (!string.IsNullOrEmpty(room.Purpose)) Ui.Note(room.Purpose, page).name = "lab-purpose";
            frame = new LabRoomFrame(room, page);
            var actions = Ui.Actions(page);
            Ui.Button("Reset", frame.Reset, "btn--small", actions).name = "lab-reset";
            frame.Reset();
        }

        public override void OnShown() => FeelDials.ApplyCore();

        public override void OnHidden()
        {
            panel?.Close(false);
            panel = null;
            room.Close();
            FeelDials.RestoreCore();
        }

        public override void Tick(float dt)
        {
            if (frame != null) room.Tick(frame, dt);
        }

        public override bool OnBack()
        {
            if (panel == null || !panel.IsOpen) return true;
            panel.Close(true);
            panel = null;
            return false;
        }

        private void TogglePanel()
        {
            if (panel != null && panel.IsOpen) { panel.Close(true); panel = null; return; }
            panel = FeelDialPanel.Open(room.Id);
        }
    }

    /// <summary>
    /// GG-T3348: the frame every lab room shares: a fixed small board (<see cref="LabRoom.Cols"/> by <see cref="LabRoom.Rows"/>
    /// tiles, shaded from <see cref="LabRoom.Seed"/> so a Reset or another device shows the same board), a tap counter and a
    /// tap-to-response latency readout. A tap's clock starts at its pointer-down and stops at the end of the first frame
    /// drawn after the room reports a visible response (<see cref="Responded"/>); the readout shows the last, the mean and
    /// the worst since the last Reset. It times the game's side only: the OS and the screen's own input lag come on top.
    /// </summary>
    public sealed class LabRoomFrame
    {
        private readonly LabRoom room;
        private readonly VisualElement board;
        private readonly Label taps, latency;
        private readonly List<float> samples = new List<float>();
        private VisualElement[,] tiles;
        private Color[,] shades;
        private int tapCount;
        private double pendingSince = -1;
        private bool measuring;

        public LabRoomFrame(LabRoom room, VisualElement parent)
        {
            this.room = room;
            var readouts = Ui.El("row", parent);
            readouts.name = "lab-readouts";
            readouts.style.justifyContent = Justify.SpaceBetween;
            taps = Ui.Text("", "small", readouts);
            taps.name = "lab-taps";
            latency = Ui.Text("", "small gold", readouts);
            latency.name = "lab-latency";
            board = Ui.El(null, parent);
            board.name = "lab-board";
            board.style.flexGrow = 1;
            board.style.marginTop = Space.S16;
            board.style.flexDirection = FlexDirection.Column;
        }

        public VisualElement Board => board;
        public int Taps => tapCount;
        public IReadOnlyList<float> LatencyMs => samples;

        /// <summary>Rebuilds the board from the seed, zeroes the counter and the latency samples, and lets the room set up.</summary>
        public void Reset()
        {
            tapCount = 0;
            samples.Clear();
            pendingSince = -1;
            board.Clear();
            int cols = Mathf.Max(1, room.Cols), rows = Mathf.Max(1, room.Rows);
            tiles = new VisualElement[cols, rows];
            shades = new Color[cols, rows];
            var rng = new System.Random(room.Seed);
            for (int y = 0; y < rows; y++)
            {
                var row = Ui.El(null, board);
                row.style.flexDirection = FlexDirection.Row;
                row.style.flexGrow = 1;
                for (int x = 0; x < cols; x++)
                {
                    var tile = Ui.El(null, row);
                    tile.name = $"lab-tile-{x}-{y}";
                    tile.style.flexGrow = 1;
                    tile.style.marginLeft = tile.style.marginRight = tile.style.marginTop = tile.style.marginBottom = Space.S4;
                    Ui.Round(tile, Radius.R8);
                    float v = 0.16f + (float)rng.NextDouble() * 0.12f;
                    shades[x, y] = new Color(v, v, v + 0.04f, 1f);
                    tile.style.backgroundColor = shades[x, y];
                    tile.pickingMode = PickingMode.Position;
                    var at = new Vector2Int(x, y);
                    tile.RegisterCallback<PointerDownEvent>(e => Tap(at));
                    tiles[x, y] = tile;
                }
            }
            room.Build(this);
            Refresh();
        }

        public VisualElement Tile(Vector2Int at) =>
            tiles != null && at.x >= 0 && at.y >= 0 && at.x < tiles.GetLength(0) && at.y < tiles.GetLength(1) ? tiles[at.x, at.y] : null;

        private void Tap(Vector2Int at)
        {
            tapCount++;
            pendingSince = Time.realtimeSinceStartupAsDouble;
            Refresh();
            room.OnTap(this, at);
        }

        /// <summary>Lights <paramref name="at"/> for the <c>lab.response-flash</c> dial's seconds, and reports the response.</summary>
        public void Flash(Vector2Int at)
        {
            var tile = Tile(at);
            if (tile == null) return;
            var shade = shades[at.x, at.y];
            tile.style.backgroundColor = Palette.Gold;
            Responded();
            float seconds = FeelDials.Get("lab.response-flash");
            GameApp.I.StartCoroutine(Tween.Run(seconds, k =>
            {
                if (k >= 1f) tile.style.backgroundColor = shade;
            }));
        }

        /// <summary>The room has just put its first visible response to the latest tap on screen: the latency sample is
        /// taken at the end of this frame, once it is drawn. Later calls for the same tap are ignored.</summary>
        public void Responded()
        {
            if (pendingSince < 0 || measuring) return;
            measuring = true;
            GameApp.I.StartCoroutine(Measure(pendingSince));
            pendingSince = -1;
        }

        private IEnumerator Measure(double since)
        {
            yield return new WaitForEndOfFrame();
            measuring = false;
            samples.Add((float)((Time.realtimeSinceStartupAsDouble - since) * 1000.0));
            Refresh();
        }

        private void Refresh()
        {
            taps.text = $"Taps {tapCount}";
            if (samples.Count == 0) { latency.text = "Latency: tap a tile"; return; }
            float sum = 0f, worst = 0f;
            foreach (var s in samples) { sum += s; worst = Mathf.Max(worst, s); }
            latency.text = $"Latency {samples[samples.Count - 1]:0} ms  (mean {sum / samples.Count:0}, worst {worst:0}, n {samples.Count})";
        }
    }
}
#endif
