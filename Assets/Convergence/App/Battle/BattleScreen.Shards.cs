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
    /// light to the empowered attackers and their supporters and its burst, and the dissolve when its time runs out.
    /// </summary>
    public partial class BattleScreen
    {
        private ShardLayer shardLayer;
        private static readonly Color ShardLight = new Color(0.72f, 0.86f, 1f);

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

        private void SyncShards() => ShardViews.Sync(State);

        private IEnumerator ShardTelegraphAnim(ShardTelegraphedEvent e)
        {
            var v = ShardViews.Ensure(e.ShardId, e.At, e.Seed);
            v.Place(e.At);
            v.SetTelegraph();
            App.Audio.Sfx("battle.channel", 0.6f, 0.6f);
            Billboard("A Somnolith shard falls next turn", Art.Glow, ShardLight);
            yield return Tween.Run(Timing.Emphasis, k =>
            {
                v.Shadow.style.scale = new Scale(Vector2.one * Mathf.Lerp(0.2f, 1f, Tween.EaseOut(k)));
                v.Crack.style.scale = new Scale(Vector2.one * Mathf.Lerp(0.4f, 1f, k));
            });
        }

        private IEnumerator ShardFallAnim(ShardLandedEvent e)
        {
            var v = ShardViews.Ensure(e.ShardId, e.At, e.Seed);
            v.Place(e.At);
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
            Sparks(at, ReduceMotion ? 3 : 8, ShardLight);
            var flash = Ui.El("fill", App.Overlay);
            flash.style.backgroundColor = ShardLight;
            flash.pickingMode = PickingMode.Ignore;
            App.StartCoroutine(Tween.Run(Timing.Quick, k =>
            {
                flash.style.opacity = 0.5f * Mathf.Max(0.3f, Fx) * (1f - k);
                if (k >= 1f) flash.RemoveFromHierarchy();
            }));
            yield return Tween.Run(Timing.Standard, k =>
            {
                v.Crystal.style.scale = new Scale(new Vector2(1f + 0.12f * (1f - k), 1f - 0.1f * (1f - k)));
                v.Crater.style.scale = v.Lip.style.scale = new Scale(Vector2.one * Mathf.Lerp(0.4f, 1f, Tween.EaseOut(k)));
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
                    float e = Tween.EaseOut(k);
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
            yield return FloatText(e.VictimId, CombatTextKind.Callout, "Crushed!", 0.3f, 1f, Palette.Bad);
        }

        /// <summary>The Shard Combo: beams of light from the shard to each empowered attacker and its supporters, the shard
        /// flaring and shattering into a burst, the power cue and the callout.</summary>
        private IEnumerator ShardComboAnim(ShardComboEvent e)
        {
            var v = ShardViews.Get(e.ShardId);
            if (v != null) v.Busy = true;
            var from = BoardView.CenterOf(e.At) - new Vector2(0f, BoardView.Tile * 0.2f);
            App.Audio.Sfx("battle.powerup", 1f, 0.75f);
            App.Audio.Sfx("battle.cast", 0.7f, 0.6f);
            var beams = new System.Collections.Generic.List<VisualElement>();
            foreach (int id in e.AttackerIds)
                if (State.UnitById(id) is Unit a) beams.Add(Beam(from, ViewCenter(a)));
            foreach (int id in e.SupporterIds)
                if (State.UnitById(id) is Unit su) beams.Add(Beam(from, ViewCenter(su)));
            yield return Tween.Run(Timing.Emphasis, k =>
            {
                foreach (var b in beams) { b.style.opacity = Mathf.Min(1f, k * 3f); b.style.scale = new Scale(new Vector2(Tween.EaseOut(k), 1f + 0.6f * Mathf.Sin(k * Mathf.PI))); }
                v?.Dissolve(k * 0.3f);
            });
            App.Audio.Sfx("battle.shatter", 1f, 0.8f);
            App.StartCoroutine(Tween.Shake(shake, 8f * Fx, Timing.Standard));
            Sparks(from, ReduceMotion ? 8 : 22, ShardLight);
            Sparks(from, ReduceMotion ? 4 : 12, SomnolithRig.ManaBlue);
            var bloom = new VisualElement { pickingMode = PickingMode.Ignore };
            bloom.style.position = Position.Absolute;
            bloom.style.backgroundImage = new StyleBackground(Art.Glow);
            bloom.style.unityBackgroundImageTintColor = ShardLight;
            board.FxLayer.Add(bloom);
            Billboard($"Shard Combo! +{e.Percent}%", Art.Glow, ShardLight, true);
            yield return Tween.Run(Timing.Dramatic, k =>
            {
                float size = BoardView.Tile * Mathf.Lerp(1f, 4f, Tween.EaseOut(k));
                bloom.style.width = bloom.style.height = size;
                bloom.style.left = from.x - size / 2; bloom.style.top = from.y - size / 2;
                bloom.style.opacity = 1f - k;
                foreach (var b in beams) b.style.opacity = 1f - k;
                v?.Dissolve(0.3f + 0.7f * k);
            });
            bloom.RemoveFromHierarchy();
            foreach (var b in beams) b.RemoveFromHierarchy();
            if (v != null) ShardViews.Remove(e.ShardId);
        }

        /// <summary>A line of light from <paramref name="a"/> to <paramref name="b"/> on the FX layer.</summary>
        private VisualElement Beam(Vector2 a, Vector2 b)
        {
            var d = b - a;
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.style.position = Position.Absolute;
            line.style.left = a.x; line.style.top = a.y - 7f;
            line.style.width = d.magnitude; line.style.height = 14f;
            line.style.backgroundImage = new StyleBackground(Art.Glow);
            line.style.unityBackgroundImageTintColor = ShardLight;
            line.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            line.style.transformOrigin = new TransformOrigin(0, Length.Percent(50));
            line.style.rotate = new Rotate(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            line.style.opacity = 0f;
            var core = new VisualElement { pickingMode = PickingMode.Ignore };
            core.style.position = Position.Absolute;
            core.style.left = 0; core.style.right = 0; core.style.top = 5f; core.style.height = 4f;
            core.style.backgroundColor = Palette.White;
            line.Add(core);
            board.FxLayer.Add(line);
            return line;
        }

        private IEnumerator ShardExpireAnim(ShardExpiredEvent e)
        {
            var v = ShardViews.Get(e.ShardId);
            if (v == null) yield break;
            v.Busy = true;
            App.Audio.Sfx("battle.glass", 0.5f, 0.6f);
            yield return Tween.Run(ReduceMotion ? Timing.Standard : Timing.Cinematic, k => v.Dissolve(k));
            ShardViews.Remove(e.ShardId);
        }
    }
}
