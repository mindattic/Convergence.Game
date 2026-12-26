#if CONVERGENCE_DEV || UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App.Dev
{
    /// <summary>GG-T3633: the casts the Cast Lab plays.</summary>
    public enum CastLabMove { Heal, Fire, Rally, Potion, Bolt, MassHeal }

    /// <summary>
    /// GG-T3633 (prototype, docs/FEEL_LAB.md "Cast Lab"): <c>lab:cast</c>. A three-row strip of a real <see cref="BoardView"/>
    /// with a Cleric, a Red Mage, a Fighter and a wolf on the heroes' side and two frogs across from them. One button per
    /// cast plays <see cref="CastCinematic"/> on it (the board tips back in 3D, the caster and its targets stand up as
    /// holograms, the number and sparkles play, the board tips back); a tap on the board plays the selected one again, a
    /// tap during it skips it. A second row picks the camera shot (Auto rotates the cast's shape's shots per firing, as a
    /// battle does per cast; GG-T3688) and toggles the Dutch tilt. The room always plays the cinematic; the
    /// <c>cast.cinematic</c> dial decides whether battles do. Reduce Motion plays the flat fallback here too. Dev text,
    /// English only, never shipped.
    /// </summary>
    public sealed class CastLabRoom : LabRoom
    {
        public override string Id => "cast";
        public override string Purpose => "Fire a cast: the board tips back, the caster and its targets rise as holograms and become themselves. Pick a shot to replay it. Tap to skip. Dial cast.cinematic = 0 turns it off in battles.";
        public override int Seed => 3633;
        public override int Cols => BattleConfig.Cols;
        public override int Rows => 3;

        private const int Cleric = 1, Mage = 2, Fighter = 3, Wolf = 4, FrogA = 5, FrogB = 6;

        private LabRoomFrame frame;
        private VisualElement stage, host, controls;
        private Label readout;
        private BoardView board;
        private readonly Dictionary<int, Unit> units = new Dictionary<int, Unit>();
        private CastLabMove selected = CastLabMove.Heal;
        private CastShot shot = CastShot.Auto;
        private bool? dutch;
        private int fired;
        private Coroutine driver;
        private VisualElement wiredBoard;

        private static GameApp App => GameApp.I;

        public override void Build(LabRoomFrame f)
        {
            frame = f;
            Stop();
            BuildControls(f);
            BuildBoard(f);
            ShowReadout();
        }

        public override void OnTap(LabRoomFrame f, Vector2Int tile) => Fire(selected);

        public override void Close()
        {
            Stop();
            FeelDials.Changed -= OnDial;
        }

        private void BuildControls(LabRoomFrame f)
        {
            FeelDials.Changed -= OnDial;
            FeelDials.Changed += OnDial;
            if (controls != null && controls.parent != null) return;
            var page = f.Board.parent;
            controls = new VisualElement { name = "lab-cast-controls" };
            page.Insert(page.IndexOf(f.Board), controls);
            var row = Ui.El("row", controls);
            row.style.flexWrap = Wrap.Wrap;
            foreach (CastLabMove m in System.Enum.GetValues(typeof(CastLabMove)))
            {
                var move = m;
                Ui.Button(Name(move), () => Fire(move), "btn--small", row).name = "lab-cast-" + move.ToString().ToLowerInvariant();
            }
            var shots = Ui.El("row", controls);
            shots.style.flexWrap = Wrap.Wrap;
            foreach (CastShot k in System.Enum.GetValues(typeof(CastShot)))
            {
                var pick = k;
                Ui.Button(k.ToString(), () => { shot = pick; Fire(selected); }, "btn--small", shots).name = "lab-cast-shot-" + k.ToString().ToLowerInvariant();
            }
            Ui.Button("Dutch", () => { dutch = dutch == null ? true : dutch == true ? false : (bool?)null; Fire(selected); }, "btn--small", shots).name = "lab-cast-dutch";
            readout = Ui.Text("", "small", controls);
            readout.name = "lab-cast-readout";
            readout.style.whiteSpace = WhiteSpace.Normal;
        }

        /// <summary>A real board over the frame's tiles, scaled to the frame's width; it picks nothing, so a tap reaches the
        /// frame's tile under it.</summary>
        private void BuildBoard(LabRoomFrame f)
        {
            var b = f.Board;
            b.style.flexGrow = 0;
            if (wiredBoard != b)
            {
                wiredBoard = b;
                b.RegisterCallback<GeometryChangedEvent>(_ => Fit());
            }
            host = new VisualElement { name = "lab-cast-host", pickingMode = PickingMode.Ignore };
            host.style.position = Position.Absolute;
            host.style.left = host.style.top = host.style.right = host.style.bottom = 0;
            host.style.overflow = Overflow.Hidden;
            b.Add(host);
            stage = new VisualElement { name = "lab-cast-stage", pickingMode = PickingMode.Ignore };
            stage.style.position = Position.Absolute;
            stage.style.width = BoardView.Tile * BattleConfig.Cols;
            stage.style.height = BoardView.Tile * Rows;
            stage.style.transformOrigin = new TransformOrigin(0, 0);
            host.Add(stage);
            board = new BoardView(stage);
            board.Root.pickingMode = PickingMode.Ignore;
            units.Clear();
            Spawn(FrogA, LabCast.Of(App.Content, Team.Enemy, 0), Team.Enemy, new Coord(1, 0));
            Spawn(FrogB, LabCast.Of(App.Content, Team.Enemy, 0), Team.Enemy, new Coord(3, 0));
            Spawn(Wolf, LabCast.Of(App.Content, Team.Enemy, 1), Team.Hero, new Coord(0, 1));
            Spawn(Fighter, LabCast.Of(App.Content, Team.Hero, 0), Team.Hero, new Coord(2, 1));
            Spawn(Cleric, LabCast.Of(App.Content, Team.Hero, 1), Team.Hero, new Coord(4, 2));
            Spawn(Mage, LabCast.Of(App.Content, Team.Hero, 2), Team.Hero, new Coord(1, 2));
            Fit();
        }

        private void Fit()
        {
            if (frame == null || stage == null) return;
            float w = frame.Board.resolvedStyle.width;
            if (float.IsNaN(w) || w <= 0f) return;
            float h = w * Rows / BattleConfig.Cols;
            if (Mathf.Abs(frame.Board.resolvedStyle.height - h) > 0.5f) frame.Board.style.height = h;
            stage.style.scale = new Scale(Vector2.one * (w / (BoardView.Tile * BattleConfig.Cols)));
        }

        private void Spawn(int id, ClassDef def, Team team, Coord at)
        {
            var u = new Unit { Id = id, Def = def, Team = team, Level = 1, Pos = at, OnBoard = true, MaxHp = 100, Hp = 100 };
            if (team == Team.Enemy) u.Facing = new Coord(0, 1);
            units[id] = u;
            board.Add(u);
        }

        private void Fire(CastLabMove move)
        {
            selected = move;
            ShowReadout();
            if (driver != null) return; // a tap while one plays is the cinematic's own skip
            driver = App.StartCoroutine(Drive(move));
        }

        private IEnumerator Drive(CastLabMove move)
        {
            frame?.Responded();
            yield return CastCinematic.Play(board, Figures(move), App.Settings.ReduceMotion, ShapeOf(move), Seed + fired++, shot, dutch);
            driver = null;
        }

        private void Stop()
        {
            if (driver != null && App != null) App.StopCoroutine(driver);
            driver = null;
            CastCinematic.Abort();
        }

        private List<CastCinematic.Figure> Figures(CastLabMove move)
        {
            switch (move)
            {
                case CastLabMove.Fire:
                    return Cast(Mage, Palette.Element(DamageType.Fire), (FrogA, "-36", Palette.Bad), (FrogB, "-31", Palette.Bad));
                case CastLabMove.Rally:
                    return Cast(Fighter, Palette.GoldLight, (Fighter, "ATK+", Palette.GoldLight), (Wolf, "ATK+", Palette.GoldLight));
                case CastLabMove.Potion:
                    return Cast(Fighter, Palette.Good, (Fighter, "+30", Palette.Good));
                case CastLabMove.Bolt:
                    return Cast(Mage, Palette.Element(DamageType.Dark), (FrogB, "-44", Palette.Bad));
                case CastLabMove.MassHeal:
                    return Cast(Cleric, Palette.Good, (Cleric, "+18", Palette.Good), (Mage, "+18", Palette.Good), (Fighter, "+18", Palette.Good), (Wolf, "+18", Palette.Good));
                default:
                    return Cast(Cleric, Palette.Good, (Wolf, "+20", Palette.Good));
            }
        }

        private List<CastCinematic.Figure> Cast(int caster, Color c, params (int id, string number, Color color)[] hits)
        {
            var figs = CastCinematic.Figures(board, units[caster], hits.Select(h => units[h.id]), c);
            foreach (var h in hits)
            {
                var fig = figs.FirstOrDefault(x => x.UnitId == h.id);
                if (fig == null) continue;
                fig.Number = h.number;
                fig.NumberColor = h.color;
            }
            return figs;
        }

        private static CastShape ShapeOf(CastLabMove m)
        {
            switch (m)
            {
                case CastLabMove.Fire: case CastLabMove.Rally: case CastLabMove.MassHeal: return CastShape.Area;
                case CastLabMove.Potion: return CastShape.Item;
                case CastLabMove.Bolt: return CastShape.Enemy;
                default: return CastShape.Ally;
            }
        }

        private void OnDial(string id) => ShowReadout();

        private void ShowReadout()
        {
            if (readout == null) return;
            bool on = CastCinematic.On;
            readout.text = $"{Name(selected)}  |  shot {shot}{(dutch == null ? "" : dutch == true ? " + dutch" : " no dutch")}  |  tip {CastCinematic.Tip:0} deg, hold {CastCinematic.Hold:0.##} s, zoom {CastCinematic.Zoom:0.##}, orbit {CastCinematic.Orbit:0} deg  |  in battles: {(on ? "ON" : "off (dial cast.cinematic = 0)")}"
                + (App.Settings.ReduceMotion ? "  |  Reduce Motion: flat fallback" : "");
        }

        private static string Name(CastLabMove m)
        {
            switch (m)
            {
                case CastLabMove.Fire: return "Fire (spell, 2 foes)";
                case CastLabMove.Rally: return "Rally (skill)";
                case CastLabMove.Potion: return "Potion (item)";
                case CastLabMove.Bolt: return "Bolt (spell, 1 foe)";
                case CastLabMove.MassHeal: return "Mass Heal (4 allies)";
                default: return "Heal (spell on wolf)";
            }
        }
    }
}
#endif
