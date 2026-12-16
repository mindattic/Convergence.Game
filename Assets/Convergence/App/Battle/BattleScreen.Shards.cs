using System.Collections;
using Convergence.Core;
using Convergence.Core.Battle;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T3112 (BIBLE §14.26): the falling Somnolith shards played on the board (<see cref="ShardLayer"/>): the telegraph,
    /// the fall from the sky (an accelerating streak, like Ricochet's crates, shortened under Reduce Motion) and its
    /// impact (shake, flash, debris, the explosion cue), the crush on whoever stood there, the Shard Combo's beams of
    /// light to the empowered attackers and their supporters, the stream of its mana into the party bar, the shatter on
    /// its last charge (a magic shard flares and settles until then, GG-T3125), and the dissolve when its time runs out.
    /// </summary>
    public partial class BattleScreen
    {
        private ShardLayer shardLayer;
        private static readonly Color ShardLight = new Color(0.72f, 0.86f, 1f);
        /// <summary>The last Shard Combo's shard (its heart, on the stage, and its light): its mana streams from there.</summary>
        private Vector2? shardAbilityCurrencyFrom;
        private Color shardAbilityCurrencyLight;

        /// <summary>The shard layer, over the units (made, or moved back, when the board is rebuilt).</summary>
        private ShardLayer ShardViews
        {
            get
            {
                var host = board.UnitLayer.parent;
                if (shardLayer == null) shardLayer = new ShardLayer();
                if (shardLayer.parent != host) host.Insert(host.IndexOf(board.UnitLayer) + 1, shardLayer);
                return shardLayer;
            }
        }

        /// <summary>Shards whose expiry or shatter is in the playback under way and has not played yet: a sync mid-playback
        /// (control returning mid-list) keeps their views, so they end on their own beat instead of vanishing (GG-T3143).</summary>
        private readonly System.Collections.Generic.HashSet<int> shardEndsToPlay = new System.Collections.Generic.HashSet<int>();

        private void SyncShards() => ShardViews.Sync(State, shardEndsToPlay);

        /// <summary>GG-T3145: the overlay pieces a shard beat has out (beams, bloom, stream, ring, flash), so a playback the
        /// watchdog stops never leaves one on screen.</summary>
        private readonly System.Collections.Generic.List<VisualElement> shardFx = new System.Collections.Generic.List<VisualElement>();

        private T ShardFx<T>(T e) where T : VisualElement { shardFx.Add(e); return e; }

        /// <summary>A playback ended (or was stopped): no shard beat is still to play, and none of their pieces stays.</summary>
        private void DropShardFx()
        {
            foreach (var e in shardFx) e.RemoveFromHierarchy();
            shardFx.Clear();
            shardEndsToPlay.Clear();
        }

        private IEnumerator ShardTelegraphAnim(ShardTelegraphedEvent e)
        {
            var v = ShardViews.Ensure(e.ShardId, e.At, e.Seed);
            v.Place(e.At);
            v.SetKind(e.Magic, e.Charges);
            v.SetTelegraph();
            App.Audio.Sfx("battle.channel", 0.6f, 0.6f);
            Billboard(e.Magic ? UiText.Get("shard/falls-magic") : UiText.Get("shard/falls"), Art.Glow, v.Light);
            yield return Tween.Run(Timing.Emphasis, k =>
            {
                v.Shadow.style.scale = new Scale(Vector2.one * Mathf.Lerp(0.2f, 1f, Ease.Out(k)));
                v.Crack.style.scale = new Scale(Vector2.one * Mathf.Lerp(0.4f, 1f, k));
            });
        }

        private IEnumerator ShardFallAnim(ShardLandedEvent e)
        {
            var v = ShardViews.Ensure(e.ShardId, e.At, e.Seed);
            v.Place(e.At);
            v.SetKind(e.Magic, e.Charges);
            v.SetFalling();
            // From well above the board (a short drop under Reduce Motion), accelerating: the shadow tightens under it.
            float from = ReduceMotion ? BoardView.Tile * 1.2f : BoardView.Tile * 9f;
            float secs = ReduceMotion ? Timing.Quick : Timing.Dramatic;
            App.Audio.Sfx("battle.whoosh", 0.8f, 0.55f);
            yield return Tween.Run(secs, k =>
            {
                float drop = (1f - k * k) * from;
                v.Crystal.style.translate = new Translate(0, -drop);
                v.Crystal.style.opacity = Mathf.Clamp01(k * 4f);
                v.Shadow.style.scale = new Scale(Vector2.one * Mathf.Lerp(1.4f, 0.8f, k * k));
                v.Shadow.style.opacity = Mathf.Lerp(0.3f, 1f, k);
            });
            v.Crystal.style.translate = new Translate(0, 0);
            v.Busy = false;
            v.SetLanded(e.TurnsLeft);

            // The impact.
            var at = BoardView.PosOf(e.At) + new Vector2(BoardView.Tile * 0.5f, ShardView.Ground);
            App.Audio.Sfx("battle.explosion", 0.9f, 0.7f);
            App.Audio.Sfx("battle.shatter", 0.5f, 0.6f);
            App.StartCoroutine(Tween.Shake(shake, 14f * Fx, Timing.Emphasis));
            Dust(at, ReduceMotion ? 6 : 14);
            Splinters(at, ReduceMotion ? 6 : 16);
            Sparks(at, ReduceMotion ? 3 : 8, v.Light);
            var flash = Ui.El("fill", App.Overlay);
            flash.style.backgroundColor = v.Light;
            flash.pickingMode = PickingMode.Ignore;
            App.StartCoroutine(Tween.Run(Timing.Quick, k =>
            {
                flash.style.opacity = 0.5f * Mathf.Max(0.3f, Fx) * (1f - k);
                if (k >= 1f) flash.RemoveFromHierarchy();
            }));
            yield return Tween.Run(Timing.Standard, k =>
            {
                v.Crystal.style.scale = new Scale(new Vector2(1f + 0.12f * (1f - k), 1f - 0.1f * (1f - k)));
                v.Erupt(k);
            });
        }

        /// <summary>The impact's dust: soft clouds that billow out low along the ground, rise a little, and settle.</summary>
        private void Dust(Vector2 at, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var p = new VisualElement { pickingMode = PickingMode.Ignore };
                p.style.position = Position.Absolute;
                float size = Random.Range(50f, 110f);
                p.style.width = p.style.height = size;
                p.style.backgroundImage = new StyleBackground(Art.Glow);
                p.style.unityBackgroundImageTintColor = new Color(0.62f, 0.55f, 0.47f);
                board.FxLayer.Add(p);
                float dir = i % 2 == 0 ? 1f : -1f, reach = Random.Range(60f, 200f), rise = Random.Range(10f, 70f);
                float secs = Random.Range(0.9f, 1.4f);
                App.StartCoroutine(Tween.Run(secs, k =>
                {
                    float e = Ease.Out(k);
                    var pos = at + new Vector2(dir * reach * e, -rise * e + 20f * k * k);
                    float sz = size * (0.5f + 0.9f * e);
                    p.style.width = p.style.height = sz;
                    p.style.left = pos.x - sz / 2; p.style.top = pos.y - sz / 2;
                    p.style.opacity = 0.75f * (1f - k);
                    if (k >= 1f) p.RemoveFromHierarchy();
                }));
            }
        }

        /// <summary>Splinters of the crystal and chips of the ground flung out of the impact, spinning, falling back.</summary>
        private void Splinters(Vector2 at, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var p = new VisualElement { pickingMode = PickingMode.Ignore };
                p.style.position = Position.Absolute;
                bool glass = i % 3 != 0;
                float w = glass ? Random.Range(3f, 7f) : Random.Range(8f, 14f), h = glass ? Random.Range(14f, 30f) : Random.Range(8f, 14f);
                p.style.width = w; p.style.height = h;
                p.style.backgroundColor = glass ? Color.HSVToRGB(Random.value, 0.45f, 1f) : new Color(0.2f, 0.15f, 0.11f);
                board.FxLayer.Add(p);
                float ang = Random.Range(Mathf.PI * 1.05f, Mathf.PI * 1.95f), speed = Random.Range(220f, 520f), spin = Random.Range(-720f, 720f);
                var vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * speed;
                App.StartCoroutine(Tween.Run(Timing.Dramatic, k =>
                {
                    float s = k * Timing.Dramatic;
                    var pos = at + vel * s + Vector2.up * (900f * s * s);
                    p.style.left = pos.x - w / 2; p.style.top = pos.y - h / 2;
                    p.style.rotate = new Rotate(spin * s);
                    p.style.opacity = 1f - k * k;
                    if (k >= 1f) p.RemoveFromHierarchy();
                }));
            }
        }

        /// <summary>The crush: the victim flattened under the blow, a heavy thud and "Crushed!" (its damage and shove
        /// follow as their own events).</summary>
        private IEnumerator ShardCrushAnim(ShardCrushedEvent e)
        {
            App.Audio.Sfx("battle.crit", 0.9f, 0.6f);
            App.Audio.Sfx("battle.squish", 0.6f, 0.7f);
            if (board.Units.TryGetValue(e.VictimId, out var uv) && !uv.Dead)
            {
                App.StartCoroutine(Tween.Run(Timing.Emphasis, k =>
                {
                    float q = ReduceMotion ? 0f : Mathf.Sin(k * Mathf.PI) * 0.35f;
                    uv.Root.style.scale = new Scale(new Vector2(1f + q * 0.6f, 1f - q));
                    if (k >= 1f) uv.Root.style.scale = new Scale(Vector2.one);
                }));
                App.StartCoroutine(Tween.Shake(uv.Root, 10f * Fx, Timing.Emphasis));
            }
            yield return FloatText(e.VictimId, CombatTextKind.Callout, UiText.Get("callout/crushed"), 0.3f, 1f, Palette.Bad);
        }

        /// <summary>The heart of the shard on <paramref name="at"/>, on the board, where its light leaves it.</summary>
        private static Vector2 ShardHeart(Coord at) => BoardView.PosOf(at) + new Vector2(BoardView.Tile * 0.5f + ShardView.Inset(at), ShardView.Heart);

        /// <summary>The Shard Combo: the shard flares, beams of its light reach each empowered attacker and then its
        /// supporters, a bloom and the callout; then it settles, a fragment fewer for a magic shard. It never breaks here:
        /// its last charge's <see cref="ShardShatteredEvent"/> follows, after its mana streams to the party bar.</summary>
        private IEnumerator ShardComboAnim(ShardComboEvent e)
        {
            var v = ShardViews.Get(e.ShardId);
            if (v != null) v.Busy = true;
            var light = v?.Light ?? (e.Magic ? ShardView.MagicLight : ShardLight);
            var from = ShardHeart(e.At);
            shardAbilityCurrencyFrom = new Vector2(BoardLeft, BoardTop) + from;
            shardAbilityCurrencyLight = light;
            App.Audio.Sfx("battle.powerup", 1f, e.Magic ? 0.65f : 0.75f);
            App.Audio.Sfx("battle.cast", 0.7f, 0.6f);
            var main = new System.Collections.Generic.List<VisualElement>();
            var support = new System.Collections.Generic.List<VisualElement>();
            var mainFlash = new System.Collections.Generic.List<(VisualElement Disc, Vector2 At)>();
            var supportFlash = new System.Collections.Generic.List<(VisualElement Disc, Vector2 At)>();
            foreach (int id in e.AttackerIds)
                if (State.UnitById(id) is Unit a)
                {
                    main.Add(ShardFx(Beam(from, ViewCenter(a), light, 1.5f)));
                    mainFlash.Add((ShardFx(UnitFlash(light)), ViewCenter(a)));
                }
            foreach (int id in e.SupporterIds)
                if (State.UnitById(id) is Unit su)
                {
                    support.Add(ShardFx(Beam(from, ViewCenter(su), light, 1.1f)));
                    supportFlash.Add((ShardFx(UnitFlash(light)), ViewCenter(su)));
                }
            var bloom = ShardFx(new VisualElement { pickingMode = PickingMode.Ignore });
            bloom.style.position = Position.Absolute;
            bloom.style.backgroundImage = new StyleBackground(Art.Glow);
            bloom.style.unityBackgroundImageTintColor = light;
            bloom.style.opacity = 0f;
            board.FxLayer.Add(bloom);
            // The flare swells while the attackers' beams reach out; the supporters' thinner beams follow a beat behind.
            yield return Tween.Run(Timing.Emphasis, k =>
            {
                v?.Flare(k * 0.5f, ReduceMotion);
                float reach = ReduceMotion ? 1f : Ease.Out(k);
                foreach (var b in main) { b.style.opacity = Mathf.Min(1f, k * 3f); b.style.scale = new Scale(new Vector2(reach, 1f + (ReduceMotion ? 0f : 0.6f * Mathf.Sin(k * Mathf.PI)))); }
                float ks = Mathf.Clamp01(k * 1.6f - 0.6f);
                foreach (var b in support) { b.style.opacity = Mathf.Min(1f, ks * 3f); b.style.scale = new Scale(new Vector2(ReduceMotion ? 1f : Ease.Out(ks), 1f)); }
                // Each empowered unit flashes as its beam arrives.
                foreach (var (disc, at) in mainFlash) PlaceFlash(disc, at, Mathf.Clamp01(k * 1.5f - 0.5f));
                foreach (var (disc, at) in supportFlash) PlaceFlash(disc, at, Mathf.Clamp01(ks * 1.5f - 0.5f));
                float size = BoardView.Tile * Mathf.Lerp(0.6f, 1.6f, k);
                bloom.style.width = bloom.style.height = size;
                bloom.style.left = from.x - size / 2; bloom.style.top = from.y - size / 2;
                bloom.style.opacity = 0.8f * k;
            });
            App.StartCoroutine(Tween.Shake(shake, 6f * Fx, Timing.Standard));
            Sparks(from, ReduceMotion ? 6 : 18, light);
            Sparks(from, ReduceMotion ? 3 : 10, SomnolithRig.ManaBlue);
            foreach (int id in e.AttackerIds)
                if (State.UnitById(id) is Unit a) Sparks(ViewCenter(a), ReduceMotion ? 3 : 8, light);
            Billboard(UiText.Get("shard/combo", ("pct", e.Percent)), Art.Glow, light, true);
            if (v != null) v.SetKind(e.Magic, e.ChargesLeft);
            // Then it settles: the beams and bloom fade as the light sinks back into the crystal.
            yield return Tween.Run(Timing.Dramatic, k =>
            {
                v?.Flare(0.5f + k * 0.5f, ReduceMotion);
                float size = BoardView.Tile * Mathf.Lerp(1.6f, ReduceMotion ? 2f : 3.4f, Ease.Out(k));
                bloom.style.width = bloom.style.height = size;
                bloom.style.left = from.x - size / 2; bloom.style.top = from.y - size / 2;
                bloom.style.opacity = 0.8f * (1f - k);
                foreach (var b in main) b.style.opacity = 1f - k;
                foreach (var b in support) b.style.opacity = 1f - k;
                foreach (var (disc, _) in mainFlash) disc.style.opacity = 0.9f * (1f - k);
                foreach (var (disc, _) in supportFlash) disc.style.opacity = 0.9f * (1f - k);
            });
            bloom.RemoveFromHierarchy();
            foreach (var b in main) b.RemoveFromHierarchy();
            foreach (var b in support) b.RemoveFromHierarchy();
            foreach (var (disc, _) in mainFlash) disc.RemoveFromHierarchy();
            foreach (var (disc, _) in supportFlash) disc.RemoveFromHierarchy();
            if (v != null) { v.Busy = false; if (v.Landed) v.SetLanded(v.TurnsLeft); }
        }

        /// <summary>A Shard Combo's mana leaving its shard: a stream of its light shoots from its heart straight into the
        /// party mana bar where the fill will end, holds while the bar fills, and fades. <paramref name="width"/> is the
        /// stream's thickness (the attackers' share full, the supporters' trickle thinner).</summary>
        private IEnumerator ShardAbilityCurrencyStream(Vector2 to, float width, float seconds)
        {
            var stream = ShardFx(Beam(shardAbilityCurrencyFrom.Value, to, shardAbilityCurrencyLight, width, App.Overlay));
            yield return Tween.Run(seconds, k =>
            {
                stream.style.scale = new Scale(new Vector2(Ease.Out(Mathf.Clamp01(k * 2.5f)), 1f));
                stream.style.opacity = k < 0.6f ? Mathf.Min(1f, k * 5f) : (1f - k) / 0.4f;
            });
            stream.RemoveFromHierarchy();
        }

        /// <summary>A shard spent its last charge: it shatters, its light bursting out in a flash and a ring, splinters of
        /// crystal flung wide, the crystal gone in a blink. Reduce Motion: a short fade and a few splinters.</summary>
        private IEnumerator ShardShatterAnim(ShardShatteredEvent e)
        {
            shardEndsToPlay.Remove(e.ShardId);
            var v = ShardViews.Get(e.ShardId);
            if (v != null) v.Busy = true;
            var light = v?.Light ?? (e.Magic ? ShardView.MagicLight : ShardLight);
            var at = ShardHeart(e.At);
            shardAbilityCurrencyFrom = null;
            App.Audio.Sfx("battle.shatter", 1f, e.Magic ? 0.7f : 0.85f);
            App.Audio.Sfx("battle.glass", 0.8f, 0.9f);
            App.StartCoroutine(Tween.Shake(shake, 10f * Fx, Timing.Standard));
            Splinters(at, ReduceMotion ? 6 : e.Magic ? 30 : 22);
            Sparks(at, ReduceMotion ? 6 : 20, light);
            Sparks(at, ReduceMotion ? 3 : 10, Palette.White);
            var ring = ShardFx(new VisualElement { pickingMode = PickingMode.Ignore });
            ring.style.position = Position.Absolute;
            ring.style.backgroundImage = new StyleBackground(Art.Glow);
            ring.style.unityBackgroundImageTintColor = light;
            board.FxLayer.Add(ring);
            var flash = ShardFx(Ui.El("fill", App.Overlay));
            flash.style.backgroundColor = light;
            flash.pickingMode = PickingMode.Ignore;
            yield return Tween.Run(ReduceMotion ? Timing.Standard : Timing.Emphasis, k =>
            {
                float size = BoardView.Tile * Mathf.Lerp(1f, ReduceMotion ? 2f : 4.5f, Ease.Out(k));
                ring.style.width = ring.style.height = size;
                ring.style.left = at.x - size / 2; ring.style.top = at.y - size / 2;
                ring.style.opacity = 1f - k;
                flash.style.opacity = 0.35f * Mathf.Max(0.3f, Fx) * (1f - k);
                if (v != null)
                {
                    v.Dissolve(Mathf.Clamp01(k * 2.5f));
                    if (!ReduceMotion) v.Crystal.style.scale = new Scale(Vector2.one * (1f + 0.25f * Ease.Out(k)));
                }
            });
            ring.RemoveFromHierarchy();
            flash.RemoveFromHierarchy();
            if (v != null) ShardViews.Remove(e.ShardId);
        }

        /// <summary>A soft disc of the shard's light on the board's FX layer, laid over an empowered unit by <see cref="PlaceFlash"/>.</summary>
        private VisualElement UnitFlash(Color light)
        {
            var disc = new VisualElement { pickingMode = PickingMode.Ignore };
            disc.style.position = Position.Absolute;
            disc.style.backgroundImage = new StyleBackground(Art.Glow);
            disc.style.unityBackgroundImageTintColor = light;
            disc.style.opacity = 0f;
            board.FxLayer.Add(disc);
            return disc;
        }

        /// <summary>The flash on the unit at <paramref name="at"/>, <paramref name="k"/> 0..1 from nothing to a tile-and-a-half glow.</summary>
        private void PlaceFlash(VisualElement disc, Vector2 at, float k)
        {
            float size = BoardView.Tile * Mathf.Lerp(0.8f, ReduceMotion ? 1.2f : 1.5f, Ease.Out(k));
            disc.style.width = disc.style.height = size;
            disc.style.left = at.x - size / 2; disc.style.top = at.y - size / 2;
            disc.style.opacity = 0.9f * k;
        }

        /// <summary>A line of light from <paramref name="a"/> to <paramref name="b"/> on <paramref name="layer"/> (the
        /// board's FX layer when none is given).</summary>
        private VisualElement Beam(Vector2 a, Vector2 b, Color light, float width, VisualElement layer = null)
        {
            var d = b - a;
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.style.position = Position.Absolute;
            line.style.left = a.x; line.style.top = a.y - 9f * width;
            line.style.width = d.magnitude; line.style.height = 18f * width;
            line.style.backgroundImage = new StyleBackground(Art.Glow);
            line.style.unityBackgroundImageTintColor = light;
            line.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            line.style.transformOrigin = new TransformOrigin(0, Length.Percent(50));
            line.style.rotate = new Rotate(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            line.style.opacity = 0f;
            var core = new VisualElement { pickingMode = PickingMode.Ignore };
            core.style.position = Position.Absolute;
            core.style.left = 0; core.style.right = 0; core.style.top = 7f * width; core.style.height = 4f * width;
            core.style.backgroundColor = Palette.White;
            line.Add(core);
            (layer ?? board.FxLayer).Add(line);
            return line;
        }

        private IEnumerator ShardExpireAnim(ShardExpiredEvent e)
        {
            shardEndsToPlay.Remove(e.ShardId);
            var v = ShardViews.Get(e.ShardId);
            if (v == null) yield break;
            v.Busy = true;
            App.Audio.Sfx("battle.glass", 0.5f, 0.6f);
            yield return Tween.Run(ReduceMotion ? Timing.Standard : Timing.Cinematic, k => v.Dissolve(k));
            ShardViews.Remove(e.ShardId);
        }
    }
}
