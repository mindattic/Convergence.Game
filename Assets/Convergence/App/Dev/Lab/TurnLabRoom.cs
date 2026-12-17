#if CONVERGENCE_DEV || UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App.Dev
{
    /// <summary>
    /// GG-T3351 (epic GG-T3335 decision 7, feature GG-T3347): <c>lab:turn</c>, the Turn Lab. A fixed 3-hero party against
    /// 3 foes (<see cref="TurnLab.Setup"/>: the first campaign wave that fields three foes at once, on a fixed seed), played
    /// in the real battle screen under either arm of the action economy: Today or Momentum (DevOptions' Action economy,
    /// <see cref="ActionEconomy.SharedBar"/>). The battle carries an overlay (<see cref="TurnLabProbe"/>) that counts taps
    /// from a party turn's start to its end, the seconds it took, the tap-to-response latency and the Momentum segments as
    /// text; the room keeps running averages per arm. The Momentum Core dials (<c>core.momentum-*</c>) write into BattleConfig
    /// while the lab is open, so turning one and pressing Play again plays the new numbers.
    /// </summary>
    public sealed class TurnLabRoom : LabRoom
    {
        public override string Id => "turn";
        public override string Purpose => "3 heroes vs 3 foes. Pick an arm, Play, then compare taps and seconds per party turn. The Momentum dials apply to the next Play.";
        public override int Seed => TurnLab.Seed;
        public override int Cols => TurnLab.Side;
        public override int Rows => 2;

        private Label statsToday, statsMomentum;
        private Button today, momentum;

        public override void Build(LabRoomFrame frame)
        {
            var app = GameApp.I;
            var setup = TurnLab.Setup(app.Content, app.Save, DevOptions.ActionEconomy, out var why);
            // The fixed board as a preview: the foes on the top row, the party on the bottom one.
            for (int i = 0; i < TurnLab.Side; i++)
            {
                TileLabel(frame, new Vector2Int(i, 0), setup != null && i < setup.Stage.Waves[0].Enemies.Count ? Name(app.Content, setup.Stage.Waves[0].Enemies[i].Class) : "-");
                TileLabel(frame, new Vector2Int(i, 1), setup != null && i < setup.Party.Count ? Name(app.Content, setup.Party[i].ClassId) : "-");
            }

            var controls = Ui.El("col", frame.Board);
            controls.name = "lab-turn-controls";
            controls.style.marginTop = Space.S16;
            var arms = Ui.El("row", controls);
            Ui.Text("Arm", "small", arms).style.marginRight = Space.S16;
            today = Ui.Button("Today", () => SetArm(ActionEconomy.Today), "btn--small", arms);
            today.name = "lab-turn-today";
            momentum = Ui.Button("Momentum", () => SetArm(ActionEconomy.SharedBar), "btn--small", arms);
            momentum.name = "lab-turn-momentum";
            statsToday = Ui.Text("", "small", controls);
            statsToday.name = "lab-turn-stats-today";
            statsMomentum = Ui.Text("", "small", controls);
            statsMomentum.name = "lab-turn-stats-momentum";
            if (setup == null) Ui.Note(why, controls).name = "lab-turn-why";
            var actions = Ui.Actions(controls);
            Ui.Button("Play", Play, "btn--small", actions).name = "lab-turn-play";
            Ui.Button("Clear stats", () => { TurnLab.Clear(); Refresh(); }, "btn--small", actions).name = "lab-turn-clear";
            Refresh();
        }

        private static string Name(ContentDb c, string classId) => c.TryClass(classId)?.Name ?? classId ?? "-";

        private static void TileLabel(LabRoomFrame frame, Vector2Int at, string text)
        {
            var tile = frame.Tile(at);
            if (tile == null) return;
            tile.style.justifyContent = Justify.Center;
            tile.style.alignItems = Align.Center;
            Ui.Text(text, "small", tile).pickingMode = PickingMode.Ignore;
        }

        private void SetArm(ActionEconomy arm)
        {
            DevOptions.SetActionEconomy(arm);
            Refresh();
        }

        private void Play()
        {
            var app = GameApp.I;
            var setup = TurnLab.Setup(app.Content, app.Save, DevOptions.ActionEconomy, out var why);
            if (setup == null) { app.Toast(why); return; }
            var battle = new BattleScreen(setup);
            app.Router.Push(battle);
            TurnLabProbe.Attach(battle);
        }

        private void Refresh()
        {
            if (statsToday == null) return;
            var arm = DevOptions.ActionEconomy;
            Mark(today, arm == ActionEconomy.Today);
            Mark(momentum, arm == ActionEconomy.SharedBar);
            statsToday.text = TurnLab.Stats(ActionEconomy.Today).Line("Today");
            statsMomentum.text = TurnLab.Stats(ActionEconomy.SharedBar).Line("Momentum");
        }

        private static void Mark(Button b, bool on)
        {
            if (b == null) return;
            b.style.color = on ? Palette.Gold : Palette.TextDim;
            b.style.unityFontStyleAndWeight = on ? FontStyle.Bold : FontStyle.Normal;
        }
    }

    /// <summary>GG-T3351: one arm's running totals in the Turn Lab: party turns that took at least one action, the taps and
    /// the seconds from each one's start to its last action, and every tap-to-response latency sample.</summary>
    public sealed class TurnLabStats
    {
        public int Turns, Taps;
        public float Seconds;
        public readonly List<float> LatencyMs = new List<float>();

        public float TapsPerTurn => Turns == 0 ? 0f : Taps / (float)Turns;
        public float SecondsPerTurn => Turns == 0 ? 0f : Seconds / Turns;

        public void AddTurn(int taps, float seconds)
        {
            Turns++;
            Taps += taps;
            Seconds += Mathf.Max(0f, seconds);
        }

        public string Line(string arm)
        {
            if (Turns == 0) return $"{arm}: no turns yet";
            string lat = LatencyMs.Count == 0 ? "" : $", latency mean {LatencyMs.Average():0} ms (worst {LatencyMs.Max():0})";
            return $"{arm}: {TapsPerTurn:0.0} taps, {SecondsPerTurn:0.0} s per turn over {Turns} turns{lat}";
        }
    }

    /// <summary>GG-T3351: the Turn Lab's fixed battle and its per-arm stats (kept for the app's run, cleared by Clear stats).</summary>
    public static class TurnLab
    {
        /// <summary>Heroes and foes a side.</summary>
        public const int Side = 3;
        /// <summary>The battle's seed: the same board and the same rolls every Play.</summary>
        public const int Seed = 3351;
        /// <summary>The in-memory stage the lab plays (rebuilt each Play, never saved).</summary>
        public const string StageId = "lab-turn";

        private static readonly Dictionary<ActionEconomy, TurnLabStats> stats = new Dictionary<ActionEconomy, TurnLabStats>();

        public static TurnLabStats Stats(ActionEconomy arm)
        {
            if (!stats.TryGetValue(arm, out var s)) stats[arm] = s = new TurnLabStats();
            return s;
        }

        public static void Clear() => stats.Clear();

        /// <summary>The first campaign wave that fields <see cref="Side"/> foes at once (no delayed reinforcements), in campaign
        /// order: the same three on every device. Null when no wave does.</summary>
        public static WaveDef SourceWave(ContentDb c, out StageDef from)
        {
            foreach (var st in c.CampaignStages())
                foreach (var w in st.Waves)
                    if (w?.Enemies != null && w.Enemies.Count(e => e.DelayTicks == 0) >= Side) { from = st; return w; }
            from = null;
            return null;
        }

        /// <summary>The lab's battle under <paramref name="arm"/>: the save's first three heroes (BattleFactory, as a real
        /// battle builds them) against <see cref="SourceWave"/>'s first three foes, on a one-wave copy of its stage at the
        /// stage's recommended level, seeded with <see cref="Seed"/>. No wanderer, bounty, shard, carried mana, guests or
        /// recruitables, so only the arm and the dials change between Plays. Null, with <paramref name="why"/>, when the save
        /// fields fewer than three heroes or no wave fits.</summary>
        public static BattleSetup Setup(ContentDb c, SaveData save, ActionEconomy arm, out string why)
        {
            why = null;
            if (c == null || save == null) { why = "No game loaded."; return null; }
            var wave = SourceWave(c, out var src);
            if (wave == null) { why = $"No campaign wave fields {Side} foes at once."; return null; }
            var stage = new StageDef
            {
                Id = StageId, Name = "Turn Lab", Theme = src.Theme, Background = src.Background, Music = src.Music, IsTest = false,
                LevelOverride = Progression.StageRecommendedLevel(c, save, src), Blocks = src.Blocks, Rules = new List<string>(),
                Waves = new List<WaveDef>
                {
                    new WaveDef
                    {
                        Enemies = wave.Enemies.Where(e => e.DelayTicks == 0).Take(Side)
                            .Select(e => new SpawnDef { Class = e.Class, Level = e.Level, X = e.X, Y = e.Y }).ToList(),
                    },
                },
            };
            c.Stages[StageId] = stage;
            var setup = BattleFactory.Build(c, save, stage, Seed, GameApp.I?.Settings?.Difficulty?.Level ?? DifficultyTable.Default,
                GameApp.I?.Settings?.TurnMode ?? TurnMode.PartyWindow);
            if (setup.Party.Count < Side) { why = $"The save fields {setup.Party.Count} heroes; the Turn Lab needs {Side}."; return null; }
            setup.Party = setup.Party.Take(Side).ToList();
            setup.ActionEconomy = arm;
            setup.Wanderer = null;
            setup.Bounties.Clear();
            setup.ShardRegion = 0;
            setup.StartAbilityCurrency = 0;
            return setup;
        }
    }

    /// <summary>
    /// GG-T3351: the Turn Lab's overlay on its battle screen. A party turn starts on the first frame the player may command
    /// after the battle opens or a turn boundary passes (<see cref="BattleResults.TurnsEnded"/>), and ends at its last action
    /// (<see cref="BattleResults.ActionsTaken"/>); its taps are the pointer-downs on the battle screen in between, its seconds
    /// the wall time between. The latency is the time from a pointer-down to the end of the first frame drawn after it, the
    /// frame that shows the battle's answer (a lift, a highlight, a sheet). Under Momentum, control coming back inside the same
    /// turn shows the "turn continues" cue for the <c>momentum.turn-continues</c> dial, and the segment readout counts toward
    /// the bar's value over the <c>momentum.segment-fill</c> / <c>momentum.segment-drain</c> dials.
    /// </summary>
    public sealed class TurnLabProbe
    {
        private readonly BattleScreen battle;
        private readonly ActionEconomy arm;
        private VisualElement attachedRoot, overlay;
        private Label turnLine, armLine, barLine, cueLine, latencyLine;
        private readonly List<double> taps = new List<double>();
        private int seenTurnsEnded = -1, seenActions = -1, turnActions;
        private bool turnOpen, hadControl;
        private double turnStart, lastAction, cueUntil;
        private float shownPoints, rate;
        private int targetPoints = -1;

        private TurnLabProbe(BattleScreen battle, ActionEconomy arm) { this.battle = battle; this.arm = arm; }

        public static void Attach(BattleScreen battle)
        {
            var probe = new TurnLabProbe(battle, DevOptions.ActionEconomy);
            GameApp.I.StartCoroutine(probe.Run());
        }

        private IEnumerator Run()
        {
            var router = GameApp.I.Router;
            while (true)
            {
                yield return null;
                var current = router.Current;
                if (current is LabScreen || current is HubScreen) break; // the battle was left
                if (!ReferenceEquals(current, battle) || battle.Root == null || battle.State == null) continue;
                if (!ReferenceEquals(attachedRoot, battle.Root)) Mount(battle.Root);
                Step(battle.State, Time.realtimeSinceStartupAsDouble, Time.unscaledDeltaTime);
                if (battle.State.IsOver) { CloseTurn(); Show(battle.State, Time.realtimeSinceStartupAsDouble); }
            }
            CloseTurn();
        }

        /// <summary>(Re)builds the overlay on the battle screen's root (a fresh root each time the screen mounts).</summary>
        private void Mount(VisualElement root)
        {
            attachedRoot = root;
            root.RegisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);
            overlay = Ui.El(null, root);
            overlay.name = "lab-turn-overlay";
            overlay.pickingMode = PickingMode.Ignore;
            overlay.style.position = Position.Absolute;
            overlay.style.left = Space.S16;
            overlay.style.top = GameApp.SafeTop + 140f;
            overlay.style.paddingLeft = overlay.style.paddingRight = overlay.style.paddingTop = overlay.style.paddingBottom = Space.S8;
            overlay.style.backgroundColor = Palette.Shade;
            Ui.Round(overlay, Radius.R8);
            Label Line(string name, Color color)
            {
                var l = Ui.Text("", "small", overlay);
                l.name = name;
                l.pickingMode = PickingMode.Ignore;
                l.style.color = color;
                return l;
            }
            armLine = Line("lab-turn-arm", Palette.TextDim);
            turnLine = Line("lab-turn-now", Palette.Text);
            barLine = Line("lab-turn-bar", Palette.Mana);
            latencyLine = Line("lab-turn-latency", Palette.Gold);
            cueLine = Line("lab-turn-cue", Palette.GoldLight);
            cueLine.style.unityFontStyleAndWeight = FontStyle.Bold;
        }

        private void OnPointerDown(PointerDownEvent e)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (turnOpen) taps.Add(now);
            GameApp.I.StartCoroutine(Measure(now));
        }

        private IEnumerator Measure(double since)
        {
            yield return new WaitForEndOfFrame();
            TurnLab.Stats(arm).LatencyMs.Add((float)((Time.realtimeSinceStartupAsDouble - since) * 1000.0));
        }

        private void Step(BattleState s, double now, float dt)
        {
            if (seenTurnsEnded < 0) { seenTurnsEnded = s.Results.TurnsEnded; seenActions = s.Results.ActionsTaken; }
            if (s.Results.ActionsTaken > seenActions)
            {
                seenActions = s.Results.ActionsTaken;
                if (turnOpen) { lastAction = now; turnActions++; }
            }
            if (s.Results.TurnsEnded > seenTurnsEnded)
            {
                seenTurnsEnded = s.Results.TurnsEnded;
                CloseTurn();
            }
            bool control = battle.CanCommand();
            if (control && !turnOpen && !s.IsOver)
            {
                turnOpen = true;
                turnStart = now;
                turnActions = 0;
                taps.Clear();
            }
            else if (control && !hadControl && turnOpen && turnActions > 0 && arm == ActionEconomy.SharedBar)
                cueUntil = now + FeelDials.Get("momentum.turn-continues", MomentumTiming.TurnContinuesCueSeconds);
            hadControl = control;
            Animate(s, dt);
            Show(s, now);
        }

        /// <summary>Banks the open turn into its arm's stats when it took an action (a turn with none never happened).</summary>
        private void CloseTurn()
        {
            if (turnOpen && turnActions > 0)
                TurnLab.Stats(arm).AddTurn(taps.Count(t => t <= lastAction), (float)(lastAction - turnStart));
            turnOpen = false;
            turnActions = 0;
            taps.Clear();
        }

        /// <summary>Counts the shown points toward the bar's: a gain over the fill dial's seconds, a spend over the drain dial's.</summary>
        private void Animate(BattleState s, float dt)
        {
            int points = s.PartyAbilityCurrency;
            if (targetPoints < 0) { targetPoints = points; shownPoints = points; }
            if (points != targetPoints)
            {
                float seconds = points > shownPoints
                    ? FeelDials.Get("momentum.segment-fill", MomentumTiming.SegmentFillSeconds)
                    : FeelDials.Get("momentum.segment-drain", MomentumTiming.SegmentDrainSeconds);
                rate = Mathf.Abs(points - shownPoints) / Mathf.Max(0.01f, seconds);
                targetPoints = points;
            }
            shownPoints = Mathf.MoveTowards(shownPoints, targetPoints, rate * dt);
        }

        private void Show(BattleState s, double now)
        {
            if (overlay == null) return;
            var st = TurnLab.Stats(arm);
            armLine.text = (arm == ActionEconomy.SharedBar ? "Momentum" : "Today")
                + (st.Turns == 0 ? "" : $"  avg {st.TapsPerTurn:0.0} taps, {st.SecondsPerTurn:0.0} s over {st.Turns}");
            turnLine.text = turnOpen
                ? $"Turn: {taps.Count} taps, {now - turnStart:0.0} s, {turnActions} actions"
                : s.IsOver ? "Battle over: Back to the lab" : "Foes acting";
            int seg = BattleConfig.AbilityCurrencySegmentPoints;
            int shown = Mathf.RoundToInt(shownPoints);
            barLine.text = arm == ActionEconomy.SharedBar
                ? $"Momentum {shown / seg} / {s.PartyAbilityCurrencyCapacity / seg} segments (+{shown % seg})"
                : $"Mana {shown} / {s.PartyAbilityCurrencyCapacity}";
            var lat = st.LatencyMs;
            latencyLine.text = lat.Count == 0 ? "Latency: tap" : $"Latency {lat[lat.Count - 1]:0} ms (mean {lat.Average():0}, worst {lat.Max():0})";
            bool cue = now < cueUntil;
            cueLine.text = cue ? "Turn continues" : "";
            cueLine.style.display = cue ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
#endif
