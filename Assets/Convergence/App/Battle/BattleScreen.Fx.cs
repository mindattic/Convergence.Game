using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// Staging (owner direction 2026-10-11): "there is a rhythm and tempo to gameplay that requires pauses and
    /// transitions … if I clicked poison and an icon just appeared it would feel meaningless." Every action plays as a
    /// sequence of readable beats — wind-up on the caster, a charging bar that fills while the timeline moves, the cast
    /// splash, a projectile on a curve, the impact splash, and only then the status effect with its icon — and the
    /// status keeps showing (bubbling poison, embers, frost) for as long as it lasts.
    /// </summary>
    public sealed partial class BattleScreen
    {
        // ── Cast ghosts: a hero cast queues and lands inside one action, so the final state no longer holds it during
        //    playback. Playback keeps its own record from CastQueued to the resolve, so the bar/ring/chip and the channel
        //    aura follow the timeline glide. ──
        private sealed class CastGhost { public int EntryId, CasterId, TargetUnitId; public string AbilityId; public Coord TargetTile; public float U, Span; }

        /// <summary>Bar width (u) a cast of <paramref name="ticks"/> spans: it is born at castSeconds / BarSeconds (GG-T286).</summary>
        private static float CastSpanU(int ticks) =>
            Mathf.Clamp01(ticks / (BattleConfig.TicksPerSecond * BattleConfig.BarSeconds));
        private readonly Dictionary<int, CastGhost> castGhosts = new Dictionary<int, CastGhost>();

        private void AddGhost(CastQueuedEvent cq) =>
            castGhosts[cq.EntryId] = new CastGhost { EntryId = cq.EntryId, CasterId = cq.CasterId, AbilityId = cq.AbilityId, TargetUnitId = cq.TargetUnitId, TargetTile = cq.TargetTile, U = CastSpanU(cq.Ticks), Span = CastSpanU(cq.Ticks) };

        private void EndGhost(int casterId, string abilityId)
        {
            var g = castGhosts.Values.FirstOrDefault(x => x.CasterId == casterId && (abilityId == null || x.AbilityId == abilityId));
            if (g != null) castGhosts.Remove(g.EntryId);
        }

        private void PruneGhosts()
        {
            foreach (var id in castGhosts.Keys.ToList())
                if (State.Timeline.All(e => e.Id != id)) castGhosts.Remove(id);
        }

        private bool IsChanneling(int casterId) =>
            castGhosts.Values.Any(g => g.CasterId == casterId) || State.CastEntryOf(casterId) != null;

        // ── Channel aura: energy keeps circling the caster while its spell charges ──
        private readonly HashSet<int> channeling = new HashSet<int>();

        private void StartChannel(int casterId, Color c)
        {
            if (!channeling.Add(casterId)) return;
            App.StartCoroutine(ChannelAura(casterId, c));
        }

        private IEnumerator ChannelAura(int casterId, Color c)
        {
            board.Units.TryGetValue(casterId, out var v);
            VisualElement halo = null;
            if (v != null)
            {
                halo = new VisualElement { name = "channel-" + casterId, pickingMode = PickingMode.Ignore };
                halo.style.position = Position.Absolute;
                halo.style.left = halo.style.top = halo.style.right = halo.style.bottom = -BoardView.Tile * 0.28f;
                halo.style.backgroundImage = new StyleBackground(Art.Glow);
                halo.style.unityBackgroundImageTintColor = c;
                v.Root.Insert(0, halo);
            }
            float t = 0f, nextMote = 0f;
            int motes = 0;
            while (!ended && v != null && !v.Dead && IsChanneling(casterId))
            {
                t += Tween.Dt;
                if (halo != null) halo.style.opacity = ReduceMotion ? 0.5f : 0.45f + 0.3f * Mathf.Sin(t * 7f);
                if (t >= nextMote && !ReduceMotion)
                {
                    nextMote = t + 0.09f;
                    var centre = v.Center();
                    var p = Particle(Random.Range(12f, 22f), Color.Lerp(c, Palette.White, Random.Range(0f, 0.4f)));
                    float ang = (motes++ * 0.9f) % 6.283f, r = BoardView.Tile * (0.42f + Random.Range(0f, 0.12f)) * v.W;
                    App.StartCoroutine(Tween.Run(Timing.Dramatic, k =>
                    {
                        float a = ang + k * 3.2f;
                        var pos = centre + new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.45f + BoardView.Tile * 0.25f - k * BoardView.Tile * 0.7f);
                        p.style.left = pos.x - 9; p.style.top = pos.y - 9;
                        p.style.opacity = Ease.Arc(k);
                        if (k >= 1f) p.RemoveFromHierarchy();
                    }));
                }
                yield return null;
            }
            halo?.RemoveFromHierarchy();
            channeling.Remove(casterId);
        }

        // ── Splashes ──

        /// <summary>The arrival splash: a ring bursts outward and droplets fly — every spell lands visibly, damage or not.</summary>
        private void ImpactSplash(Vector2 at, Color c, float scale = 1f)
        {
            var ring = new VisualElement { pickingMode = PickingMode.Ignore };
            ring.style.position = Position.Absolute;
            board.FxLayer.Add(ring);
            App.StartCoroutine(Tween.Run(Timing.Standard, k =>
            {
                float r = (30f + 120f * Ease.Out(k)) * scale;
                ring.style.left = at.x - r; ring.style.top = at.y - r; ring.style.width = ring.style.height = r * 2f;
                Ui.Round(ring, r);
                float w = Mathf.Lerp(14f, 2f, k) * scale;
                ring.style.borderTopWidth = ring.style.borderBottomWidth = ring.style.borderLeftWidth = ring.style.borderRightWidth = w;
                var col = c.WithA(1f - k);
                ring.style.borderTopColor = ring.style.borderBottomColor = ring.style.borderLeftColor = ring.style.borderRightColor = col;
                if (k >= 1f) ring.RemoveFromHierarchy();
            }));
            if (!ReduceMotion) Sparks(at, Mathf.RoundToInt(8 * scale), Color.Lerp(c, Palette.White, 0.3f));
        }

        /// <summary>An area spell washes over its tiles as a wave from the anchor outward.</summary>
        private IEnumerator AreaSplash(Coord anchor, List<Coord> tiles, Color c)
        {
            int maxD = 0;
            foreach (var t in tiles)
            {
                int d = t.Manhattan(anchor);
                maxD = Mathf.Max(maxD, d);
                var f = new VisualElement { pickingMode = PickingMode.Ignore };
                f.style.position = Position.Absolute;
                f.style.left = t.X * BoardView.Tile - 30; f.style.top = t.Y * BoardView.Tile - 30;
                f.style.width = f.style.height = BoardView.Tile + 60;
                f.style.backgroundImage = new StyleBackground(Art.Glow); // a soft bloom, never an opaque slab over the target
                f.style.unityBackgroundImageTintColor = c.WithA(0.8f);
                f.style.opacity = 0f;
                board.FxLayer.Add(f);
                float delay = d * 0.06f;
                App.StartCoroutine(Tween.Run(0.42f + delay, k =>
                {
                    float total = 0.42f + delay;
                    float kk = Mathf.Clamp01((k * total - delay) / 0.42f);
                    f.style.opacity = kk <= 0f ? 0f : Ease.Arc(kk) * 0.75f;
                    f.style.scale = new Scale(Vector2.one * (0.75f + 0.3f * kk));
                    if (k >= 1f) f.RemoveFromHierarchy();
                }));
            }
            App.Audio.Sfx("element.water", 0.8f);
            yield return Tween.Wait(0.12f + maxD * 0.06f);
        }

        // ── Status infliction: the effect lands, THEN its icon pops in ──

        private IEnumerator InflictAnim(BuffAppliedEvent ba)
        {
            var u = State.UnitById(ba.UnitId);
            var def = App.Content.TryBuff(ba.BuffId);
            if (u == null || def == null || !board.Units.TryGetValue(u.Id, out var v) || v.Dead) { RefreshUnit(ba.UnitId); yield break; }
            var at = v.Center();
            var color = Palette.Hex(def.Color, def.Kind == BuffKind.Buff ? Palette.Mana : Palette.Vfx.Debuff);
            if (!ReduceMotion) yield return StatusBurst(def.Id, at, color, v);
            else App.Audio.Sfx(def.Kind == BuffKind.Buff ? "status.buff" : "status.debuff", 0.6f); // GG-T3473: buffs have their own cue
            RefreshUnit(u.Id);
            App.StartCoroutine(Tween.Pop(v.Buffs, 1.6f, 0.28f));
            var aura = AuraFor(u);
            if (aura.a > 0f && u.Id != SelectedHeroId && !ReduceMotion) v.SetGlow(aura, 0.45f);
            // Lifted above damage numbers (the Buff/Debuff style's lift) and stacked by CombatText, so the status name never
            // sits on top of the hit that caused it (GG-T826). GG-T830: a buff rises with an up-chevron, a debuff drops with a
            // down-chevron, in the status's own colour.
            Text.Status(at, def.Kind == BuffKind.Buff, def.Name, Color.Lerp(color, Palette.White, 0.15f));
            yield return Tween.Wait(Timing.Quick);
        }

        /// <summary>A status taking hold (GG-T253): its vfxstyle.json look (Burning reads as Fire, Frozen as Ice), an
        /// optional tint on the unit's art and a swell for buffs that make it stronger.</summary>
        private IEnumerator StatusBurst(string id, Vector2 at, Color c, UnitView v)
        {
            // Taunt's threat lines point every foe at the tank: a readout, not decoration, so it keeps its own beat.
            if (id == "taunting") { yield return TauntWave(at, v); yield break; }
            var st = StatusStyle(id);
            if (st == null)
            {
                App.Audio.Sfx("status.debuff", 0.6f);
                ImpactSplash(at, c, 0.7f);
                yield return Tween.Wait(Timing.Standard);
                yield break;
            }
            App.Audio.Sfx(st.Cue, 0.8f);
            if (id == "rooted") yield return VineCoil(at); // GG-T881: brambles coil up round the rooted unit first
            bool tinted = st.Tint != null;
            if (tinted) v.Art.style.unityBackgroundImageTintColor = Palette.Hex(st.Tint, Palette.White);
            float seconds = Emit(st, at);
            if (st.Swell == true) App.StartCoroutine(Tween.Run(Timing.Standard, k => v.Root.style.scale = new Scale(Vector2.one * (1f + 0.12f * Ease.Arc(k)))));
            yield return Tween.Wait(Mathf.Min(seconds, Timing.Emphasis));
            if (tinted && st.TintHolds != true) v.Art.style.unityBackgroundImageTintColor = Palette.White;
        }

        /// <summary>Taunt: two red shockwaves roll off the tank, and every enemy's eyes snap to it (threat lines).</summary>
        private IEnumerator TauntWave(Vector2 at, UnitView v)
        {
            App.Audio.Sfx("battle.taunt");
            App.StartCoroutine(Tween.Shake(shake, 8f * Fx, Timing.Standard));
            var tauntStyle = StatusStyle("taunting");
            var red = tauntStyle != null ? CoreOf(tauntStyle) : Palette.Bad;
            var redGlow = tauntStyle != null ? GlowOf(tauntStyle) : Palette.Warn;
            var foes = State.Units.Where(u => u.Alive && !u.IsHero && board.Units.ContainsKey(u.Id)).ToList();
            yield return Tween.Run(Timing.Emphasis, k =>
            {
                board.Lines.ClearLines();
                board.Lines.Ring(at, 50f + 300f * k, red.WithA(1f - k), 22f);
                if (k > 0.25f) board.Lines.Ring(at, 50f + 300f * (k - 0.25f) / 0.75f, redGlow.WithA(1f - k), 12f);
                foreach (var f in foes)
                {
                    var from = ViewCenter(f);
                    board.Lines.Add(from, Vector2.Lerp(from, at, Mathf.Min(1f, k * 1.6f)), red.WithA(0.85f * (1f - k * 0.5f)), 9f);
                }
            });
            foreach (var f in foes) if (board.Units.TryGetValue(f.Id, out var fv)) { fv.SetGlow(red, 0.7f); App.StartCoroutine(UnglowLater(fv, 0.35f)); }
            board.Lines.ClearLines();
        }

        private IEnumerator UnglowLater(UnitView v, float s)
        {
            yield return Tween.Wait(s);
            v.SetGlow(Palette.White, 0f);
        }

        // ── Lingering status: poison keeps bubbling, burns smoulder, frost glitters, sleepers snore ──
        private float lingerClock;
        private int lingerBeat;

        private void TickLinger(float dt)
        {
            if (ReduceMotion || board == null || State == null || ended) return;
            lingerClock += dt;
            if (lingerClock < Timing.Emphasis * 0.8f) return;
            lingerClock = 0f;
            lingerBeat++;
            if (board.FxLayer.childCount > 220) return;
            foreach (var u in State.Units)
            {
                if (!u.Alive || u.Buffs.Count == 0 || !board.Units.TryGetValue(u.Id, out var v) || v.Dead) continue;
                var b = u.Buffs[(lingerBeat + u.Id) % u.Buffs.Count];
                var st = StatusStyle(b.Def.Id);
                if (st == null) continue;
                // A held tint (Frozen) survives the hit flash that resets the art between beats.
                if (st.TintHolds == true && st.Tint != null) v.Art.style.unityBackgroundImageTintColor = Palette.Hex(st.Tint, Palette.White);
                int every = st.LingerEvery ?? 0;
                if (every > 0 && lingerBeat % every == 0 && !HasPrefabLoop(u, b.Def.Id)) Linger(st, v.Center());
            }
        }

        // ── Items: a potion is uncorked and drunk; a bottle is thrown, arcs, and shatters ──
        private int pendingItemUser = -1;
        private string pendingItemId;

        private static Color LiquidFor(AbilityDef a)
        {
            if (a.BaseDamage > 0) return Palette.Element(a.DamageType);
            if (a.GrantsAbilityCurrency100s > 0) return Art.Mana;
            if (a.RemovesDebuffs || a.RemovesBuff != null) return Palette.Vfx.Purge;
            if (a.Revives) return Palette.Gold;
            return Palette.Vfx.Strip;
        }

        private IEnumerator ItemVfx(Unit user, List<Unit> targets, AbilityDef a, string itemId)
        {
            if (!board.Units.TryGetValue(user.Id, out var uv)) yield break;
            var tex = Art.ItemIcon(itemId) ?? Art.AbilityIcon(a);
            var liquid = LiquidFor(a);
            Vector2 from = uv.Center();
            bool thrown = targets.Count > 0 && targets.Any(t => t != user);
            var bottle = new VisualElement { pickingMode = PickingMode.Ignore };
            bottle.style.position = Position.Absolute;
            bottle.style.width = bottle.style.height = Size.Medallion;
            if (tex != null) { bottle.style.backgroundImage = new StyleBackground(tex); bottle.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain); }
            else { bottle.style.backgroundImage = new StyleBackground(Art.Orb); bottle.style.unityBackgroundImageTintColor = liquid; }
            board.FxLayer.Add(bottle);
            void Put(Vector2 p) { bottle.style.left = p.x - 70; bottle.style.top = p.y - 70; }
            // 1. The user produces it: the bottle rises out of the frame.
            Vector2 above = from + new Vector2(0, -BoardView.Tile * 0.62f);
            App.Audio.Sfx("battle.pickup", 0.6f);
            yield return Tween.Run(Timing.Standard, k => { Put(Vector2.Lerp(from, above, Ease.Out(k))); bottle.style.scale = new Scale(Vector2.one * (0.4f + 0.6f * k)); });
            if (!thrown)
            {
                // 2a. Drink: uncork, tip, and the liquid pours into the user.
                App.Audio.Sfx("battle.glug");
                yield return Tween.Run(Timing.Emphasis, k =>
                {
                    bottle.style.rotate = new Rotate(-120f * Ease.InOut(Mathf.Min(1f, k * 1.6f)));
                    if (Random.value < 0.6f && !ReduceMotion)
                    {
                        var d = Particle(Random.Range(10f, 18f), liquid);
                        var mouth = above + new Vector2(-34f, 4f);
                        App.StartCoroutine(Tween.Run(Timing.Standard, kk => { var pos = Vector2.Lerp(mouth, from + new Vector2(Random.Range(-10f, 10f), -10f), kk * kk); d.style.left = pos.x - 7; d.style.top = pos.y - 7; d.style.opacity = 1f - kk * 0.5f; if (kk >= 1f) d.RemoveFromHierarchy(); }));
                    }
                });
                yield return Tween.Fade(bottle, 1f, 0f, 0.14f);
                bottle.RemoveFromHierarchy();
                uv.SetGlow(liquid, 0.8f);
                ImpactSplash(from, liquid, 0.7f);
                App.StartCoroutine(UnglowLater(uv, 0.3f));
                yield return Tween.Wait(Timing.Instant);
                yield break;
            }
            // 2b. Throw: a spinning arc to the target, then the glass shatters into a splash.
            var target = targets.FirstOrDefault(t => t != user) ?? targets[0];
            Vector2 to = ViewCenter(target);
            App.Audio.Sfx("battle.whoosh");
            float travel = Mathf.Clamp(Vector2.Distance(above, to) / 1500f, 0.28f, 0.5f);
            yield return Tween.Run(travel, k =>
            {
                var p = Arcs.Lob(above, to, k, 200f);
                Put(p);
                bottle.style.rotate = new Rotate(540f * k);
            });
            bottle.RemoveFromHierarchy();
            App.Audio.Sfx("battle.glass");
            foreach (var t in targets) ImpactSplash(ViewCenter(t), liquid, 1.1f);
            if (!ReduceMotion) Sparks(to, 10, Palette.Text);
            yield return Tween.Wait(Timing.Quick);
        }

        // ── Skills ──

        /// <summary>A melee or physical skill's beat (GG-T3135): a melee one lunges at its target, a ranged one only winds
        /// up. The blow itself is the caster's resolved hit-fx profile, which DamageAnim plays once per hit.</summary>
        private IEnumerator SkillStrike(Unit caster, Unit target, bool melee)
        {
            if (!melee || !board.Units.TryGetValue(caster.Id, out var cv)) { yield return Tween.Wait(Timing.Instant); yield break; }
            App.Audio.Sfx("battle.dash", 0.8f);
            yield return Lunge(cv, (ViewCenter(target) - ViewCenter(caster)).normalized, 46f * Fx + 8f);
        }

        /// <summary>Self / party skills (Taunt, War Cry): the hero rears up and the call rolls out.</summary>
        private IEnumerator RallyVfx(Unit caster, AbilityDef a)
        {
            if (!board.Units.TryGetValue(caster.Id, out var cv)) yield break;
            var buff = App.Content.TryBuff(a.ApplyBuff);
            var c = Palette.Hex(buff?.Color, Palette.Neutral);
            var at = ViewCenter(caster);
            cv.SetGlow(c, 0.9f);
            yield return Tween.Run(Timing.Standard, k => cv.Root.style.scale = new Scale(Vector2.one * (1f + 0.16f * Mathf.Sin(k * Mathf.PI * 0.5f))));
            if (buff != null && buff.OutgoingDamageMultiplier > 1f)
            {
                App.Audio.Sfx("battle.warcry");
                yield return Tween.Run(Timing.Emphasis, k => { board.Lines.Rings.Clear(); board.Lines.Ring(at, 60f + 520f * k, c.WithA(1f - k), 12f); });
                board.Lines.Rings.Clear(); board.Lines.MarkDirtyRepaint();
            }
            yield return Tween.Run(Timing.Quick, k => cv.Root.style.scale = new Scale(Vector2.one * (1.16f - 0.16f * k)));
            cv.SetGlow(Palette.White, 0f);
        }

        // ── Armor plates (§13.5): the blow rings off the steel; enough of them and it shatters ──

        /// <summary>The middle of <paramref name="v"/>'s wall on absolute edge <paramref name="edge"/>.</summary>
        private Vector2 PlateEdge(UnitView v, Coord edge)
        {
            var c = v.Center();
            return c + new Vector2(edge.X * BoardView.Tile * 0.45f * v.W, edge.Y * BoardView.Tile * 0.45f * v.H);
        }

        /// <summary>GG-T3226: one stud pops off the wall per pip lost, a clink and a spark each, in the attacker's strike
        /// rhythm (its hit-fx stagger) so a dagger's three cuts knock three studs; any spill to the body plays after the last.
        /// An unyielding plate rings and holds: sparks and a shaken wall, no stud lost. Reduce Motion: the studs go dark.
        /// GG-T3290: all of it on the wall the blow struck (the event's edge), never the unit's facing now, which may have
        /// turned later in the same playback.</summary>
        private IEnumerator PlateHitAnim(PlateHitEvent e)
        {
            var u = State.UnitById(e.UnitId);
            if (e.Source == PlateSource.Shatter) yield break; // GG-T3225: PlateShatteredAnim has the crack
            if (u == null || !board.Units.TryGetValue(u.Id, out var v)) yield break;
            var edge = e.Edge;
            var at = PlateEdge(v, edge);
            int before = Mathf.Clamp(e.Left + e.Amount, 1, Mathf.Max(e.Max, 1));
            v.SetWall(edge, before, e.Max, u.Walls.Find(w => w.Side == e.Side)?.Unyielding);
            var wall = v.WallOn(edge);
            Text.Show(at + new Vector2(0, -30), CombatTextKind.Resist, e.Amount > 0 ? UiText.Get("callout/clang-n", ("n", e.Amount)) : UiText.Get("callout/clang"), 0f, Palette.Info); // GG-T2069: an unyielding plate
            if (e.Amount <= 0)
            {
                App.Audio.Sfx("battle.clang", 0.9f, 0.8f);
                if (!ReduceMotion) Sparks(at, 12, Palette.Vfx.Spark);
                yield return Tween.Shake(wall.Wall, 8f * Fx, Timing.Quick);
                yield break;
            }
            var hit = ResolveHit(State.UnitById(e.AttackerId), null);
            // GG-T3349: the strip's rhythm, clink gain and hit-stop read FeelDials (shipped: the profile's stagger, 1, none).
            float beat = Mathf.Max(hit.Fx != null ? HitFxPlayer.Stagger(hit.Fx) : 0f, Timing.Instant);
            for (int i = 0; i < e.Amount; i++)
            {
                int idx = before - 1 - i;
                if (idx >= 0 && idx < wall.Studs.Count) PopStud(wall.Studs[idx], edge);
                App.Audio.Sfx("battle.clang", 0.75f * HitFeel.Gain(HitFeelKind.PipStrip), 1.1f + 0.12f * i);
                if (i < e.Amount - 1) yield return Tween.Wait(beat);
            }
            yield return Tween.Wait(Timing.Quick + (ReduceMotion ? 0f : HitFeel.StopSeconds(HitFeelKind.PipStrip)));
            v.SetWall(edge, e.Left, e.Max);
        }

        /// <summary>GG-T3226: the stud goes dark in its socket and, unless Reduce Motion, a lit chip of it flies off the plated
        /// side with a spark.</summary>
        private void PopStud(VisualElement stud, Coord edge)
        {
            var at = board.FxLayer.WorldToLocal(stud.worldBound.center);
            UnitView.SetStud(stud, false);
            if (ReduceMotion) return;
            Sparks(at, 5, Palette.Vfx.Spark);
            var chip = UnitView.NewStud();
            chip.style.position = Position.Absolute;
            board.FxLayer.Add(chip);
            var out_ = new Vector2(edge.X, edge.Y);
            var vel = out_ * Random.Range(160f, 240f) + new Vector2(Random.Range(-90f, 90f), Random.Range(-260f, -160f));
            float spin = Random.Range(-540f, 540f), half = Size.HpBar * 0.5f;
            App.StartCoroutine(Tween.Run(Timing.Emphasis, k =>
            {
                var p = at + vel * k + new Vector2(0, 600f * k * k);
                chip.style.left = p.x - half; chip.style.top = p.y - half; chip.style.rotate = new Rotate(spin * k); chip.style.opacity = 1f - k;
                if (k >= 1f) chip.RemoveFromHierarchy();
            }));
        }

        /// <summary>GG-T2069 (§13.5): a ShattersPlate ability broke the plate outright: a heavy crack and SHATTERED as a
        /// callout at the plate; the PlateBrokenEvent that follows throws the shards.</summary>
        private IEnumerator PlateShatteredAnim(PlateShatteredEvent e)
        {
            var u = State.UnitById(e.UnitId);
            if (u == null || !board.Units.TryGetValue(u.Id, out var v)) yield break;
            App.Audio.Sfx("battle.shatter", 1f, 0.65f);
            if (!ReduceMotion) Sparks(PlateEdge(v, e.Edge), 16, Palette.Vfx.Spark); // GG-T3290: on the wall it shattered
            Text.Show(PlateEdge(v, e.Edge) + new Vector2(0, -30), CombatTextKind.Callout, UiText.Get("callout/shattered"), 0.8f, Palette.Vfx.Shatter);
            yield return Tween.Wait(Timing.Quick);
        }

        private IEnumerator PlateBrokenAnim(PlateBrokenEvent e)
        {
            var u = State.UnitById(e.UnitId);
            if (u == null || !board.Units.TryGetValue(u.Id, out var v)) yield break;
            var at = PlateEdge(v, e.Edge); // GG-T3290: the edge it broke on, not today's facing
            // GG-T3226: the wall bursts into shrapnel thrown out from the side that broke, under a heavy double crash.
            float gain = HitFeel.Gain(HitFeelKind.WallBreak); // GG-T3349: FeelDials, shipped 1
            App.Audio.Sfx("battle.shatter", gain, 0.6f);
            App.Audio.Sfx("battle.clang", 0.8f * gain, 0.55f);
            v.SetWall(e.Edge, 0, 1);
            var out_ = new Vector2(e.Edge.X, e.Edge.Y);
            var along = new Vector2(-out_.y, out_.x);
            if (!ReduceMotion)
                for (int i = 0; i < 14; i++)
                {
                    var shard = new VisualElement { pickingMode = PickingMode.Ignore };
                    shard.style.position = Position.Absolute;
                    shard.style.width = Random.Range(10f, 30f); shard.style.height = Random.Range(6f, 16f);
                    shard.style.backgroundColor = i % 3 == 0 ? Palette.Vfx.Rivet : Palette.Vfx.Shard;
                    board.FxLayer.Add(shard);
                    var vel = out_ * Random.Range(220f, 420f) + along * Random.Range(-300f, 300f) + new Vector2(0, Random.Range(-260f, -80f));
                    float spin = Random.Range(-720f, 720f);
                    App.StartCoroutine(Tween.Run(Timing.Dramatic, k =>
                    {
                        var p = at + vel * k + new Vector2(0, 700f * k * k);
                        shard.style.left = p.x; shard.style.top = p.y; shard.style.rotate = new Rotate(spin * k); shard.style.opacity = 1f - k;
                        if (k >= 1f) shard.RemoveFromHierarchy();
                    }));
                }
            App.StartCoroutine(Tween.Shake(shake, 10f * HitFeel.Shake * Fx, Timing.Standard));
            if (!ReduceMotion && HitFeel.StopSeconds(HitFeelKind.WallBreak) > 0f) yield return Tween.Wait(HitFeel.StopSeconds(HitFeelKind.WallBreak));
            yield return FloatText(u.Id, CombatTextKind.Debuff, UiText.Get("callout/armor-broken"), 0.3f, 0.15f, Palette.Vfx.Shatter);
        }

        /// <summary>GG-T3290 (law 4): an armored unit turned, and its walls swing round with it as one set over a short
        /// tween, under the turn sound; each keeps its studs. Reduce Motion: they snap to the new edges.</summary>
        private IEnumerator WallsTurnAnim(FacingChangedEvent e)
        {
            var u = State.UnitById(e.UnitId);
            if (u == null || !board.Units.TryGetValue(u.Id, out var v)) yield break;
            var from = v.WallFacing;
            bool shown = v.PlateWalls.Exists(w => w.Wall.style.display != DisplayStyle.None);
            if (!shown || from == e.Facing) { v.TurnWalls(e.Facing); yield break; }
            App.Audio.Sfx("battle.turn", 0.7f);
            float delta = Mathf.DeltaAngle(Mathf.Atan2(from.Y, from.X) * Mathf.Rad2Deg, Mathf.Atan2(e.Facing.Y, e.Facing.X) * Mathf.Rad2Deg);
            if (!ReduceMotion) yield return Tween.Run(Timing.Standard, k => v.Plates.style.rotate = new Rotate(delta * k), Ease.Cubic);
            v.TurnWalls(e.Facing);
        }

        /// <summary>GG-T3290: a slide a wall refused, from playback (a knockback the wall held, a pushed foe whose far wall
        /// refused the unit behind, a bot's drag). The wall is on the edge between the mover's tile and <c>At</c>: the
        /// unit at <c>At</c> walled on that edge, else the mover's own wall (the knockback case). The "walled" announce that
        /// follows carries the callout.</summary>
        private IEnumerator WalledAnim(StepBlockedEvent e)
        {
            if (!board.Units.TryGetValue(e.UnitId, out var mover) || mover.Dead) yield break;
            var edge = new Coord(System.Math.Sign(mover.Tile.X - e.At.X), System.Math.Sign(mover.Tile.Y - e.At.Y));
            UnitView walled = null;
            foreach (var kv in board.Units)
                if (kv.Key != e.UnitId && !kv.Value.Dead && kv.Value.Tile == e.At && kv.Value.ShownWallOn(edge) != null) { walled = kv.Value; break; }
            if (walled == null) { walled = mover; edge = new Coord(-edge.X, -edge.Y); }
            WallBump(mover, walled, edge, new Coord(e.At.X - mover.Tile.X, e.At.Y - mover.Tile.Y), false);
            yield return Tween.Wait(Timing.Standard);
        }

        /// <summary>GG-T3290: a wall held: the mover bumps toward it (<paramref name="toward"/>) and rocks back, the wall on
        /// <paramref name="walled"/>'s edge <paramref name="edge"/> flashes and shakes and throws sparks, under a clank;
        /// <paramref name="callout"/> adds "Walled!" over the wall (the live drag, which plays no announce). Reduce Motion
        /// keeps the clank and the callout.</summary>
        private void WallBump(UnitView mover, UnitView walled, Coord edge, Coord toward, bool callout)
        {
            App.Audio.Sfx("battle.clang", 0.85f, 0.7f);
            var pw = walled?.ShownWallOn(edge);
            Vector2? at = walled != null && !walled.Dead ? PlateEdge(walled, edge) : (Vector2?)null;
            if (callout && at.HasValue) Text?.Show(at.Value + new Vector2(0, -30), CombatTextKind.Callout, UiText.Get("announce/walled"), 0.3f, HeavyTint);
            if (ReduceMotion) return;
            if (at.HasValue) Sparks(at.Value, 10, Palette.Vfx.Spark);
            if (pw != null)
            {
                var steel = pw.Unyielding ? Palette.Vfx.SteelShadow : Palette.Vfx.Steel;
                var wall = pw.Wall;
                App.StartCoroutine(Tween.Run(Timing.Standard, k => wall.style.backgroundColor = Color.Lerp(Palette.Vfx.Spark, steel, k)));
                App.StartCoroutine(Tween.Shake(wall, 6f * Fx, Timing.Quick));
            }
            if (mover == null || mover.Dead) return;
            var root = mover.Root;
            var dir = new Vector2(toward.X, toward.Y) * (BoardView.Tile * 0.12f * Fx);
            App.StartCoroutine(Tween.Run(Timing.Standard, k =>
            {
                float a = k >= 1f ? 0f : Ease.Arc(k);
                root.style.translate = new Translate(dir.x * a, dir.y * a);
            }));
        }

        // ── Pickups (§13.3.1) ──

        private IEnumerator PickupDropAnim(PickupDroppedEvent e)
        {
            // Drawn where it dropped (the event's tile), not where the end-of-command State has it: since GG-T228 a pickup
            // can be shoved later in the same command, and its PickupMovedEvent slides it from here.
            var live = State.Pickups.FirstOrDefault(x => x.Id == e.PickupEntryId);
            var p = new Pickup { Id = e.PickupEntryId, PickupId = e.PickupId, At = e.At, ActionsLeft = live?.ActionsLeft ?? BattleConfig.PickupLifetimeActions };
            App.Content.Pickups.TryGetValue(e.PickupId, out var def);
            var v = board.PickupViews.TryGetValue(p.Id, out var ex) ? ex : board.AddPickup(p, def);
            App.Audio.Sfx("battle.powerup", 0.7f, 0.8f);
            Billboard(UiText.Get("battle/pickup-dropped", ("pickup", def?.Name ?? UiText.Get("battle/pickup"))), Art.UiIcon(def?.Icon), Palette.Hex(def?.Color, Palette.White));
            yield return Tween.Run(Timing.Emphasis, k =>
            {
                float hop = Mathf.Abs(Mathf.Sin(k * Mathf.PI * 1.5f)) * (1f - k) * 120f;
                v.style.translate = new Translate(0, -hop);
                v.style.scale = new Scale(Vector2.one * Mathf.Min(1f, 0.3f + k * 1.4f));
            });
            v.style.translate = new Translate(0, 0);
        }

        private IEnumerator PickupCollectAnim(PickupCollectedEvent e)
        {
            App.Content.Pickups.TryGetValue(e.PickupId, out var def);
            var c = Palette.Hex(def?.Color, Palette.White);
            var hero = State.UnitById(e.UnitId);
            App.Audio.Sfx("battle.powerup");
            if (board.PickupViews.TryGetValue(e.PickupEntryId, out var v))
            {
                var start = new Vector2(v.resolvedStyle.left, v.resolvedStyle.top);
                var to = hero != null ? ViewCenter(hero) - new Vector2(BoardView.PickupSize * 0.5f, BoardView.PickupSize * 0.5f + 40f) : start;
                yield return Tween.Run(Timing.Quick, k => { v.style.left = Mathf.Lerp(start.x, to.x, k); v.style.top = Mathf.Lerp(start.y, to.y, k); v.style.scale = new Scale(Vector2.one * (1f + 0.4f * k)); });
                v.RemoveFromHierarchy();
                board.PickupViews.Remove(e.PickupEntryId);
            }
            if (hero != null)
            {
                var at = ViewCenter(hero);
                ImpactSplash(at, c, 0.9f);
                // GG-T448: this used to splice the pickup's full flavor sentence in too ("Name: Item — Restores 25% of
                // max HP…"), which is exactly the kind of message the announcement box was never meant to fit — a
                // hold/tap on the pickup icon itself still reads the description (GG-T450).
                Billboard(UiText.Get("battle/pickup-grabbed", ("hero", hero.Name), ("pickup", def?.Name ?? UiText.Get("battle/pickup"))), Art.UiIcon(def?.Icon), c);
                yield return FloatText(hero.Id, CombatTextKind.Support, def?.Name ?? UiText.Get("battle/pickup"), 0.2f, 0f, c);
            }
        }

        private IEnumerator PickupExpiredAnim(PickupExpiredEvent e)
        {
            if (!board.PickupViews.TryGetValue(e.PickupEntryId, out var v)) yield break;
            App.Audio.Sfx("battle.miss", 0.5f, 1.4f);
            yield return Tween.Run(Timing.Standard, k => { v.style.opacity = 1f - k; v.style.scale = new Scale(Vector2.one * (1f - 0.6f * k)); });
            v.RemoveFromHierarchy();
            board.PickupViews.Remove(e.PickupEntryId);
        }

        // ── GG-T1928 (§3.1.0): the party mana bar. The state is already the end of the action, so playback keeps the pool as
        //    far as its beats have filled or spent it; idle, the bar reads the state. ──
        private int shownPool = -1;

        private int ShownPool => playing && shownPool >= 0 ? shownPool : State.PartyAbilityCurrency;

        /// <summary>The shown pool capped at the slot's price: how much of a spell's cost the bar holds.</summary>
        private int ShownAbilityCurrency(int heroId, int slot) =>
            State.UnitById(heroId) is Unit h ? Mathf.Min(TurnRules.Spendable(State, ShownPool), State.SlotPrice(h, slot)) : 0;

        /// <summary>The bar starts where the action found the pool: the final pool less its gains, plus its spends.</summary>
        private void BeginMeterPlayback(List<BattleEvent> events)
        {
            int pool = State.PartyAbilityCurrency;
            foreach (var ev in events)
            {
                if (ev is AbilityCurrencyGainedEvent g) pool -= g.Amount;
                else if (ev is SpellAbilityCurrencySpentEvent sp) pool += sp.Points;
            }
            shownPool = Mathf.Clamp(pool, 0, State.PartyAbilityCurrencyCapacity);
        }

        /// <summary>Any living hero's spell the shown pool can pay (the bar's glow).</summary>
        private bool AnySpellAffordable()
        {
            int pool = TurnRules.Spendable(State, ShownPool); // GG-T3434: whole segments only
            foreach (var u in State.Units)
            {
                if (!u.IsHero || !u.Alive) continue;
                for (int i = 0; i < u.Bar.Count && i < u.UnlockedSlots; i++)
                {
                    int price = State.SlotPrice(u, i);
                    if (price > 0 && price <= pool) return true;
                }
            }
            return false;
        }

        private void SyncPartyAbilityCurrency()
        {
            if (partyAbilityCurrencyBar == null) return;
            partyAbilityCurrencyBar.Segmented = TurnRules.UsesAbilityCurrency(State);
            partyAbilityCurrencyBar.Capacity = State.PartyAbilityCurrencyCapacity;
            partyAbilityCurrencyBar.Points = ShownPool;
            partyAbilityCurrencyBar.Ready = AnySpellAffordable();
            // GG-T3433: the aimed move's price, or the move highlighted in the Abilities sheet.
            partyAbilityCurrencyBar.Price = TargetingSlot >= 0 && State.UnitById(SelectedHeroId) is Unit h ? State.SlotPrice(h, TargetingSlot)
                : highlightedMove >= 0 && State.UnitById(sheetHeroId) is Unit sh ? State.SlotPrice(sh, highlightedMove) : 0;
        }

        /// <summary>Where mana motes land, in Overlay (stage) coordinates: the party bar where the gain leaves its fill.</summary>
        private Vector2 PoolPoint(int points)
        {
            var b = partyAbilityCurrencyBar != null ? partyAbilityCurrencyBar.worldBound : new Rect(float.NaN, 0, 0, 0);
            if (float.IsNaN(b.x) || b.width <= 0f) return BarCenter();
            return partyAbilityCurrencyBar.PointAt(points / (float)State.PartyAbilityCurrencyCapacity) - App.Stage.worldBound.position;
        }

        /// <summary>A gain reaches the pool: motes fly from its real source (MintFrom) into the party bar where the fill will
        /// end (Guard's start gold, its turn time poured into mana), and the bar eases up as they land; a siphon drains it.
        /// Time regen has no source on the board, and Reduce Motion skips the flight: the bar just fills.</summary>
        private IEnumerator AbilityCurrencyGainAnim(AbilityCurrencyGainedEvent g)
        {
            if (g.Amount == 0) yield break;
            if (g.Amount > 0 && g.Reason != "regen" && !ReduceMotion)
            {
                var to = PoolPoint(g.After);
                bool guard = g.Reason == "guard";
                float seconds = guard ? Timing.Emphasis : Timing.Standard + Timing.Quick;
                if ((g.Reason == "shard combo" || g.Reason == "shard trickle") && shardAbilityCurrencyFrom.HasValue)
                {
                    // GG-T3125: a Shard Combo's mana streams out of the shard itself into the bar, thinner for the trickle.
                    yield return ShardAbilityCurrencyStream(to, g.Reason == "shard combo" ? 1.4f : 0.8f, seconds);
                }
                else
                {
                    var from = MintFrom(g.Reason, g.SourceId);
                    int motes = Mathf.Clamp(g.Amount / PartyAbilityCurrencyBar.TickEvery, 1, 3);
                    for (int m = 0; m < motes; m++)
                        App.StartCoroutine(MoteFlight(from, seconds, false, guard ? Palette.Gold : (Color?)null, 0.7f, to));
                    yield return Tween.Wait(seconds);
                }
            }
            shownPool = g.After;
            if (g.Amount > 0) App.Audio.Sfx("battle.orb", 0.35f, 1f + Random.Range(-0.05f, 0.1f));
            SyncBar();
        }

        /// <summary>A spell became affordable: the Abilities button pops with a bright tick (its dot shows from here on).</summary>
        private IEnumerator SpellReadyAnim(SpellReadyEvent sr)
        {
            if (sr.UnitId != SelectedHeroId || sr.Slot < 0 || sr.Slot >= BarSlots || abilitiesButton == null) yield break;
            var v = abilitiesButton;
            App.Audio.Sfx("battle.pickup", 0.45f, 1.5f);
            yield return Tween.Pop(v, 1.12f, Timing.Quick);
            v.style.scale = StyleKeyword.Null; // scale belongs to the stylesheet (press / targeting states)
        }

        /// <summary>A cast pays its price from the pool: the party bar drains over time with a falling hum.</summary>
        private void SpellAbilityCurrencySpent(SpellAbilityCurrencySpentEvent sp)
        {
            shownPool = Mathf.Max(0, ShownPool - sp.Points);
            App.Audio.Sfx("battle.channel", 0.4f, 0.7f);
            SyncBar();
        }
    }
}
