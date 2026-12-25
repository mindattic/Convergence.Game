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
    /// <summary>GG-T3349: the blows the Hit Lab fires.</summary>
    public enum HitLabMove { Pincer, MultiHit, Weak, Resisted, PipStrip, WallBreak, Kill, Reveal }

    /// <summary>
    /// GG-T3349 (epic GG-T3335 decision 7, docs/FEEL_LAB.md): <c>lab:hit</c>. A fixed three-row strip of a real
    /// <see cref="BoardView"/>: a hero pair (Fighter, Fencer) flanking two dummies on row 1, a fire-weak one (which shrugs off
    /// ice) and an Agile one (it dodges a pincer's blow), and a plated dummy on row 2 under the Fighter with a front and a
    /// side wall (<see cref="UnitView.SetWalls(Unit)"/>). One button per blow (pincer, multi-hit, weak, resisted, pip strip,
    /// wall break, kill) fires it, and Reveal flips the dummies' "?" marks (GG-T3404); Repeat fires the last one again and again; a tap on the board fires it too and is timed.
    /// Every blow plays the battle's own pieces (the hit-fx profile through <see cref="HitFxPlayer"/>, the damage number
    /// through <see cref="CombatText"/>, the tier's shake and hit-stop) with the <see cref="HitFeel"/> dials on top, read at
    /// the moment it lands, so a dial turned in the panel is felt on the next blow. The dummies stand back up between blows.
    /// Dev text, English only, never shipped.
    /// </summary>
    public sealed class HitLabRoom : LabRoom
    {
        public override string Id => "hit";
        public override string Purpose => "Fire a blow, turn its dials, fire again. Repeat loops the last one; a board tap fires it too.";
        public override int Seed => 3349;
        public override int Cols => BattleConfig.Cols;
        public override int Rows => 3;

        private const int HeroA = 1, HeroB = 2, WeakFoe = 3, AgileFoe = 4, PlatedFoe = 5;
        private const int DummyHp = 120, PlateMax = 3;
        /// <summary>Seconds between one blow's end and the next while Repeat is on.</summary>
        private const float RepeatGap = 0.6f;

        private static readonly Coord Up = new Coord(0, -1);

        private LabRoomFrame frame;
        private VisualElement stage, host, controls;
        private Label readout;
        private Button repeatButton;
        private BoardView board;
        private CombatText text;
        private HitFxPlayer fx;
        private readonly Dictionary<int, Unit> units = new Dictionary<int, Unit>();
        private HitLabMove selected = HitLabMove.Weak;
        private HitLabMove? queued;
        private bool repeat, busy, closed;
        private Coroutine driver, bonusLine;
        private VisualElement wiredBoard;

        private static GameApp App => GameApp.I;
        private static bool Calm => App.Settings.ReduceMotion;
        private static float FxScale => Calm ? 0f : 1f;

        public override void Build(LabRoomFrame f)
        {
            frame = f;
            closed = false;
            StopDriver();
            BuildControls(f);
            BuildBoard(f);
            ShowReadout();
        }

        public override void OnTap(LabRoomFrame f, Vector2Int tile) => Fire(selected);

        public override void Close()
        {
            closed = true;
            StopDriver();
            if (bonusLine != null && App != null) App.StopCoroutine(bonusLine);
            bonusLine = null;
            FeelDials.Changed -= OnDial;
        }

        // ── Layout ────────────────────────────────────────────────────────────────────────────────────────────────

        private void BuildControls(LabRoomFrame f)
        {
            FeelDials.Changed -= OnDial;
            FeelDials.Changed += OnDial;
            if (controls != null && controls.parent != null) return;
            var page = f.Board.parent;
            controls = new VisualElement { name = "lab-hit-controls" };
            page.Insert(page.IndexOf(f.Board), controls);
            var row = Ui.El("row", controls);
            row.style.flexWrap = Wrap.Wrap;
            foreach (HitLabMove m in System.Enum.GetValues(typeof(HitLabMove)))
            {
                var move = m;
                Ui.Button(Name(move), () => Fire(move), "btn--small", row).name = "lab-hit-" + move.ToString().ToLowerInvariant();
            }
            repeatButton = Ui.Button("", ToggleRepeat, "btn--small", row);
            repeatButton.name = "lab-hit-repeat";
            Ui.Button("Combo bonus", PlayComboBonus, "btn--small", row).name = "lab-hit-combo-bonus";
            readout = Ui.Text("", "small", controls);
            readout.name = "lab-hit-readout";
            readout.style.whiteSpace = WhiteSpace.Normal;
        }

        /// <summary>GG-T3407: plays the results screen's combo bonus line under the readout, at an S-rank combo's numbers, to feel
        /// its reveal and count-up dials.</summary>
        private void PlayComboBonus()
        {
            if (bonusLine != null) App.StopCoroutine(bonusLine);
            controls.Q("results-combo-bonus")?.RemoveFromHierarchy();
            var (xp, gold) = ComboBonus.Of(ComboRank.S);
            var bonus = new ComboBonus { XpPercent = xp, GoldPercent = gold };
            bonusLine = App.StartCoroutine(ComboBonusLine.Play(ComboBonusLine.Row(bonus, controls), bonus, ComboRank.S));
        }

        /// <summary>The top <see cref="Rows"/> rows of a real board over the frame's tiles, scaled to the frame's width. It
        /// picks nothing, so a tap still reaches the frame's tile under it (the tap counter and the latency clock).</summary>
        private void BuildBoard(LabRoomFrame f)
        {
            var b = f.Board;
            b.style.flexGrow = 0;
            if (wiredBoard != b)
            {
                wiredBoard = b;
                b.RegisterCallback<GeometryChangedEvent>(_ => Fit());
            }
            host = new VisualElement { name = "lab-hit-host", pickingMode = PickingMode.Ignore };
            host.style.position = Position.Absolute;
            host.style.left = host.style.top = host.style.right = host.style.bottom = 0;
            host.style.overflow = Overflow.Hidden;
            b.Add(host);
            stage = new VisualElement { name = "lab-hit-stage", pickingMode = PickingMode.Ignore };
            stage.style.position = Position.Absolute;
            stage.style.width = BoardView.Tile * BattleConfig.Cols;
            stage.style.height = BoardView.Tile * Rows;
            stage.style.transformOrigin = new TransformOrigin(0, 0);
            host.Add(stage);
            board = new BoardView(stage);
            board.Root.pickingMode = PickingMode.Ignore;
            text = new CombatText(board, App);
            fx = null;
            units.Clear();
            Spawn(HeroA, LabCast.Of(App.Content, Team.Hero, 0), Team.Hero, new Coord(1, 1));
            Spawn(WeakFoe, LabCast.Of(App.Content, Team.Enemy, 0), Team.Enemy, new Coord(2, 1));
            Spawn(AgileFoe, LabCast.Of(App.Content, Team.Enemy, 1), Team.Enemy, new Coord(3, 1));
            Spawn(HeroB, LabCast.Of(App.Content, Team.Hero, 1), Team.Hero, new Coord(4, 1));
            var plated = Spawn(PlatedFoe, LabCast.Of(App.Content, Team.Enemy, 2), Team.Enemy, new Coord(1, 2));
            plated.Facing = Up;
            StandWalls(plated);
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

        private Unit Spawn(int id, ClassDef def, Team team, Coord at)
        {
            var u = new Unit { Id = id, Def = def, Team = team, Level = 1, Pos = at, OnBoard = true, MaxHp = DummyHp, Hp = DummyHp };
            if (team == Team.Enemy) u.Facing = new Coord(0, 1);
            units[id] = u;
            board.Add(u);
            return u;
        }

        /// <summary>The plated dummy's walls back to full: front (toward the Fighter above it) and right.</summary>
        private void StandWalls(Unit u)
        {
            u.Walls.Clear();
            u.Walls.Add(new ArmorWall { Side = PlateSide.Front, Pips = PlateMax, Max = PlateMax });
            u.Walls.Add(new ArmorWall { Side = PlateSide.Right, Pips = PlateMax, Max = PlateMax });
            if (board.Units.TryGetValue(u.Id, out var v)) v.SetWalls(u);
        }

        // ── Driving ───────────────────────────────────────────────────────────────────────────────────────────────

        private void Fire(HitLabMove move)
        {
            selected = move;
            ShowReadout();
            if (driver != null) { queued = move; return; } // the driver plays it as soon as the blow on screen ends
            driver = App.StartCoroutine(Drive(move));
        }

        private void ToggleRepeat()
        {
            repeat = !repeat;
            ShowReadout();
            if (repeat && driver == null) Fire(selected);
        }

        private IEnumerator Drive(HitLabMove move)
        {
            while (!closed)
            {
                busy = true;
                queued = null;
                yield return Play(move);
                busy = false;
                if (closed) break;
                if (queued.HasValue) { move = queued.Value; continue; }
                if (!repeat) break;
                yield return Tween.Wait(RepeatGap);
                if (!repeat && !queued.HasValue) break;
                move = queued ?? selected;
            }
            busy = false;
            driver = null;
        }

        private void StopDriver()
        {
            if (driver != null && App != null) App.StopCoroutine(driver);
            driver = null;
            busy = false;
            queued = null;
        }

        private IEnumerator Play(HitLabMove move)
        {
            Restore();
            Unit a = units[HeroA], b = units[HeroB], weak = units[WeakFoe], agile = units[AgileFoe], plated = units[PlatedFoe];
            switch (move)
            {
                case HitLabMove.Pincer:
                    // A pincer's blows land as Major; the Agile dummy dodges the Fencer's.
                    Callout(Mid(weak, agile), "PINCER!");
                    yield return Blow(a, weak, 18, HitEffectiveness.Normal, DamageType.Physical, "sword", VfxTier.Major);
                    yield return Tween.Wait(Timing.Quick);
                    yield return Dodge(b, agile);
                    yield return Tween.Wait(Timing.Quick);
                    yield return Blow(b, weak, 16, HitEffectiveness.Normal, DamageType.Physical, "rapier", VfxTier.Major);
                    break;
                case HitLabMove.MultiHit:
                    yield return Blow(a, agile, 24, HitEffectiveness.Normal, DamageType.Physical, "dagger", VfxTier.Minor);
                    break;
                case HitLabMove.Weak:
                    yield return Blow(b, weak, 36, HitEffectiveness.Weak, DamageType.Fire, "magic", VfxTier.Minor);
                    break;
                case HitLabMove.Resisted:
                    yield return Blow(b, weak, 6, HitEffectiveness.Resist, DamageType.Ice, "magic", VfxTier.Minor);
                    break;
                case HitLabMove.PipStrip:
                    yield return Strip(a, plated, 2, false);
                    break;
                case HitLabMove.WallBreak:
                    yield return Strip(a, plated, PlateMax, true);
                    break;
                case HitLabMove.Kill:
                    agile.Hp = 20;
                    board.Units[agile.Id].SetHp(agile.Hp, agile.MaxHp);
                    yield return Blow(a, agile, 32, HitEffectiveness.Normal, DamageType.Physical, "greatsword", VfxTier.Minor);
                    break;
                case HitLabMove.Reveal:
                    yield return Reveal();
                    break;
            }
        }

        /// <summary>GG-T3404: the dummies wear "?", then the first kill of their kinds answers it, as SyncAll does in battle.</summary>
        private IEnumerator Reveal()
        {
            foreach (var u in units.Values) if (!u.IsHero) WeaknessBadge.Sync(board.Units[u.Id], u, false);
            yield return Tween.Wait(Timing.Emphasis);
            bool revealed = false;
            foreach (var u in units.Values) if (!u.IsHero) revealed |= WeaknessBadge.Sync(board.Units[u.Id], u, true);
            if (revealed) App.Audio.Sfx("battle.reveal", HitFeel.ChimeGain);
            frame.Responded();
            yield return Tween.Wait(HitFeel.FlipSeconds + Timing.Standard);
        }

        /// <summary>Every dummy standing again at full HP, walls up, before the next blow.</summary>
        private void Restore()
        {
            foreach (var u in units.Values)
            {
                if (!board.Units.TryGetValue(u.Id, out var v) || v.Dead || v.Root.parent == null)
                {
                    board.Units.Remove(u.Id);
                    board.Add(u);
                    v = board.Units[u.Id];
                }
                u.Hp = u.MaxHp;
                v.SetHp(u.Hp, u.MaxHp);
                v.Root.style.opacity = 1f;
                v.Root.style.scale = new Scale(Vector2.one);
            }
            StandWalls(units[PlatedFoe]);
        }

        // ── Blows: DamageAnim's beats, with the HitFeel dials ──────────────────────────────────────────────────────

        private HitFxPlayer Fx()
        {
            if (fx == null || fx.parent == null)
            {
                fx = new HitFxPlayer((App.Content.HitFx ?? new HitFxSheet()).ParticleCap) { pickingMode = PickingMode.Ignore };
                board.FxLayer.Add(fx);
            }
            return fx;
        }

        private HitFxProfile Profile(string key)
        {
            var sheet = App.Content.HitFx;
            return sheet == null ? null : sheet.Profile(key) ?? sheet.ForWeapon(key) ?? sheet.Profile("default");
        }

        private static string HitCue(string weaponType)
        {
            var types = App.Content.AttackTypes;
            return types == null || types.Types.Count == 0 ? "battle.hit" : Audio.HitPrefix + types.ForHit(null, weaponType, null, null);
        }

        private Vector2 At(Unit u) => board.Units.TryGetValue(u.Id, out var v) ? v.Center() : BoardView.CenterOf(u.Pos);

        private static Vector2 Mid(Unit a, Unit b) => (BoardView.CenterOf(a.Pos) + BoardView.CenterOf(b.Pos)) * 0.5f;

        private void Callout(Vector2 at, string words)
        {
            text.Show(at, CombatTextKind.Callout, words, 0.6f);
            frame.Responded();
        }

        private IEnumerator Blow(Unit src, Unit t, int amount, HitEffectiveness effect, DamageType element, string profile, VfxTier tierKind)
        {
            if (!board.Units.TryGetValue(t.Id, out var v)) yield break;
            var at = v.Center();
            var tier = App.Content.Vfx.TierDef(tierKind);
            var p = Profile(profile);
            int strokes = p != null ? Mathf.Max(1, p.Count) : 1;
            bool kill = amount >= t.Hp;
            var kind = HitFeel.KindOf(kill, effect, strokes);
            var beat = default(HitFxBeat);
            if (p != null)
            {
                beat = Fx().Play(p, At(src), at, element, tier.Size, Calm);
                frame.Responded();
                float lead = beat.Impact - (Calm ? 0f : Timing.Instant);
                if (lead > 0f) yield return Tween.Wait(lead);
            }
            string cue = element == DamageType.Fire ? "element.fire" : element == DamageType.Ice ? "element.ice" : HitCue(profile);
            App.Audio.Sfx(cue, HitFeel.Gain(kind));
            if (effect == HitEffectiveness.Weak) App.Audio.Sfx("battle.weak", HitFeel.Gain(HitFeelKind.Weak)); // GG-T3404
            else if (effect == HitEffectiveness.Resist) App.Audio.Sfx("battle.resist", 0.8f);
            frame.Responded();
            if (!Calm) yield return Tween.Run(Timing.Instant, k => v.Root.style.scale = new Scale(Vector2.one * (1f - 0.06f * Ease.Out(k))));
            int after = Mathf.Max(0, t.Hp - amount), overkill = Mathf.Max(0, amount - t.Hp);
            var textKind = kill ? CombatTextKind.Overkill : CombatTextKind.Damage;
            text.Damage(at, textKind, amount.ToString(), amount, t.MaxHp, effect, overkill, textKind == CombatTextKind.Damage ? Palette.White : (Color?)null);
            t.Hp = after;
            v.SetHp(after, t.MaxHp);
            Hurt(v, p != null ? beat.Accent : Palette.Vfx.HurtTint);
            App.StartCoroutine(Tween.Shake(v.Root, Impact.HitTileShake * FxScale, Timing.Quick));
            float shakeBy = p != null ? beat.Shake : 1f, stopBy = p != null ? beat.HitStop : 1f;
            if (tier.Shake * shakeBy > 0f) App.StartCoroutine(Tween.Shake(host, tier.Shake * shakeBy * HitFeel.Shake * FxScale, Timing.Standard));
            yield return Tween.Wait(Timing.Instant + (Calm ? 0f : tier.HitStop * stopBy + HitFeel.StopSeconds(kind, strokes)));
            if (!Calm) App.StartCoroutine(Tween.Run(Timing.Quick, k => v.Root.style.scale = new Scale(Vector2.one * Mathf.LerpUnclamped(0.94f, 1f, Ease.Back(k)))));
            Hurt(v, null);
            if (kill) yield return Die(v);
            else if (p != null) yield return Tween.Wait(Mathf.Max(0f, beat.Duration - beat.Impact));
        }

        private IEnumerator Dodge(Unit src, Unit t)
        {
            if (!board.Units.TryGetValue(t.Id, out var v)) yield break;
            App.Audio.Sfx("battle.miss");
            text.Show(v.Center(), CombatTextKind.Miss, UiText.Get("combat/miss"));
            text.Show(v.Center(), CombatTextKind.Callout, "AGILE", 0.2f, Palette.Info);
            frame.Responded();
            float side = src.Pos.X < t.Pos.X ? 1f : -1f;
            yield return Tween.Run(Timing.Quick, k => v.Root.style.translate = new Translate(side * BoardView.Tile * 0.18f * Ease.Arc(k) * FxScale, 0));
            v.Root.style.translate = new Translate(0, 0);
        }

        /// <summary>The death beat, cut short: the killing blow's cry at the kill gain, and the token shrinks and fades.</summary>
        private IEnumerator Die(UnitView v)
        {
            App.Audio.Sfx("battle.death", HitFeel.Gain(HitFeelKind.Kill));
            yield return Tween.Run(Timing.Emphasis, k =>
            {
                v.Root.style.opacity = 1f - k;
                v.Root.style.scale = new Scale(Vector2.one * Mathf.Lerp(1f, 0.6f, k));
            });
            v.Dead = true;
            v.Root.RemoveFromHierarchy();
            yield return Tween.Wait(Timing.Standard);
        }

        private static void Hurt(UnitView v, Color? frameTint)
        {
            v.Frame.style.unityBackgroundImageTintColor = frameTint ?? Palette.White;
            v.Art.style.unityBackgroundImageTintColor = frameTint.HasValue ? Palette.Vfx.HurtTint : Palette.White;
        }

        /// <summary>PlateHitAnim's beat on the plated dummy's front wall: <paramref name="pips"/> studs knocked off in the
        /// attacker's rhythm (the multi-hit spacing dial over its profile's stagger), each clink at the pip strip gain, then
        /// the strip's hit-stop; <paramref name="breaks"/> carries on into PlateBrokenAnim's crash, shrapnel and shake.</summary>
        private IEnumerator Strip(Unit src, Unit t, int pips, bool breaks)
        {
            if (!board.Units.TryGetValue(t.Id, out var v)) yield break;
            var front = t.Walls.Find(w => w.Side == PlateSide.Front);
            var edge = ArmorWalls.Edge(t.Facing, PlateSide.Front);
            var wall = v.WallOn(edge);
            var at = WallPoint(v, edge);
            var p = Profile("knife");
            if (p != null)
            {
                Fx().Play(p, At(src), at, DamageType.Physical, 1f, Calm);
                frame.Responded();
            }
            text.Show(at + new Vector2(0, -30), CombatTextKind.Resist, UiText.Get("callout/clang-n", ("n", pips)), 0f, Palette.Info);
            frame.Responded();
            float beat = Mathf.Max(p != null ? HitFxPlayer.Stagger(p) : 0f, Timing.Instant);
            int before = front.Pips;
            for (int i = 0; i < pips && front.Pips > 0; i++)
            {
                int idx = before - 1 - i;
                if (idx >= 0 && idx < wall.Studs.Count) PopStud(wall.Studs[idx], edge);
                front.Pips--;
                App.Audio.Sfx("battle.wall.hit", 0.85f * HitFeel.Gain(HitFeelKind.PipStrip), 1f + 0.08f * i);
                if (i < pips - 1) yield return Tween.Wait(beat);
            }
            yield return Tween.Wait(Timing.Quick + (Calm ? 0f : HitFeel.StopSeconds(HitFeelKind.PipStrip)));
            v.SetWall(edge, front.Pips, front.Max);
            if (!breaks || front.Pips > 0) yield break;
            float gain = HitFeel.Gain(HitFeelKind.WallBreak);
            App.Audio.Sfx("battle.wall.break", gain);
            v.SetWall(edge, 0, 1);
            if (!Calm) WallBurst.Play(App, board.FxLayer, at, edge);
            App.StartCoroutine(Tween.Shake(host, 10f * HitFeel.Shake * FxScale, Timing.Standard));
            if (!Calm && HitFeel.StopSeconds(HitFeelKind.WallBreak) > 0f) yield return Tween.Wait(HitFeel.StopSeconds(HitFeelKind.WallBreak));
            text.Show(v.Center(), CombatTextKind.Debuff, UiText.Get("callout/armor-broken"), 0.15f, Palette.Vfx.Shatter);
            yield return Tween.Wait(Timing.Emphasis);
        }

        private static Vector2 WallPoint(UnitView v, Coord edge) =>
            v.Center() + new Vector2(edge.X, edge.Y) * (BoardView.Tile * v.W * 0.5f);

        private void PopStud(VisualElement stud, Coord edge)
        {
            var at = board.FxLayer.WorldToLocal(stud.worldBound.center);
            UnitView.SetStud(stud, false);
            if (Calm) return;
            var chip = UnitView.NewStud();
            chip.style.position = Position.Absolute;
            board.FxLayer.Add(chip);
            var vel = new Vector2(edge.X, edge.Y) * Random.Range(160f, 240f) + new Vector2(Random.Range(-90f, 90f), Random.Range(-260f, -160f));
            float spin = Random.Range(-540f, 540f), half = Size.Crack * 0.5f;
            App.StartCoroutine(Tween.Run(Timing.Emphasis, k =>
            {
                var q = at + vel * k + new Vector2(0, 600f * k * k);
                chip.style.left = q.x - half; chip.style.top = q.y - half; chip.style.rotate = new Rotate(spin * k); chip.style.opacity = 1f - k;
                if (k >= 1f) chip.RemoveFromHierarchy();
            }));
        }

        // ── Readout ───────────────────────────────────────────────────────────────────────────────────────────────

        private void OnDial(string id) => ShowReadout();

        private void ShowReadout()
        {
            if (repeatButton != null) repeatButton.text = repeat ? "Repeat: on" : "Repeat: off";
            if (readout == null) return;
            var kinds = KindsOf(selected);
            var parts = new List<string>();
            foreach (var k in kinds)
                parts.Add($"{HitFeel.Slug(k)}: stop +{FeelDials.Get(HitFeel.StopDial(k)):0} ms, gain {HitFeel.Gain(k):0.##}");
            if (selected == HitLabMove.Weak) parts.Add($"Weak! x{HitFeel.WeakScale:0.##} for {HitFeel.WeakSeconds:0.##} s");
            if (selected == HitLabMove.Reveal) { parts.Clear(); parts.Add($"flip {HitFeel.FlipSeconds:0.##} s, chime {HitFeel.ChimeGain:0.##}"); }
            readout.text = $"{Name(selected)}  |  {string.Join("  |  ", parts)}  |  shake x{HitFeel.Shake:0.##}, pop {HitFeel.Pop:0.##}, hold x{HitFeel.PopHold:0.##}, spacing x{HitFeel.Spacing:0.##}";
        }

        /// <summary>The feel kinds a move's blows read as, for the readout.</summary>
        private static HitFeelKind[] KindsOf(HitLabMove m)
        {
            switch (m)
            {
                case HitLabMove.MultiHit: return new[] { HitFeelKind.MultiHit };
                case HitLabMove.Weak: return new[] { HitFeelKind.Weak };
                case HitLabMove.PipStrip: return new[] { HitFeelKind.PipStrip };
                case HitLabMove.WallBreak: return new[] { HitFeelKind.PipStrip, HitFeelKind.WallBreak };
                case HitLabMove.Kill: return new[] { HitFeelKind.Kill };
                default: return new[] { HitFeelKind.Normal };
            }
        }

        private static string Name(HitLabMove m)
        {
            switch (m)
            {
                case HitLabMove.MultiHit: return "Multi-hit";
                case HitLabMove.Weak: return "Weak";
                case HitLabMove.Resisted: return "Resisted";
                case HitLabMove.PipStrip: return "Pip strip";
                case HitLabMove.WallBreak: return "Wall break";
                case HitLabMove.Kill: return "Kill";
                case HitLabMove.Reveal: return "Reveal";
                default: return "Pincer";
            }
        }
    }
}
#endif
