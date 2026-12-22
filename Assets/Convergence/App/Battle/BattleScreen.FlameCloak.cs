using System.Collections;
using Convergence.Core.Battle;
using UnityEngine;

namespace Convergence.App
{
    // MA:ARCH(GG-T3296 < GG-T3736) Flame cloak on the board
    // What: flames licking a cloaked token, the lash that burns its striker, and the hiss of steam as it goes out.
    // MA:VERIFY(GG-T3296) Seen only in the player: the cloak reads at token size, and a snuffed foe looks wet and dull.
    /// <summary>GG-T3296: the cloak's standing look is its vfxstyle.json status (the flame loop) plus an ember ring that
    /// breathes; the ring stays, still, under Reduce Motion. A snuffed foe keeps the same portrait, damp and dull, for the
    /// rest of the battle.</summary>
    public sealed partial class BattleScreen
    {
        private const float CloakBeatSeconds = 0.4f;
        private float cloakClock;
        private bool cloakHigh;

        /// <summary>On a slow beat, so a hit flash or a selection glow plays out before the cloak's own look comes back.</summary>
        private void TickCloaks(float dt)
        {
            if (board == null || State == null || ended) return;
            cloakClock += dt;
            if (cloakClock < CloakBeatSeconds) return;
            cloakClock = 0f;
            cloakHigh = !cloakHigh;
            foreach (var u in State.Units)
            {
                if (!u.Alive || !board.Units.TryGetValue(u.Id, out var v) || v.Dead) continue;
                if (FlameCloak.Of(u) != null) { if (u.Id != SelectedHeroId) v.SetGlow(Palette.Vfx.Burning, cloakHigh || ReduceMotion ? 0.75f : 0.45f); }
                else if (u.CloakSnuffed) v.Art.style.unityBackgroundImageTintColor = Palette.Vfx.Doused;
            }
        }

        /// <summary>The cloak lashes back: a tongue of fire whips from the foe into its striker. The damage number and the
        /// Burning follow from their own events.</summary>
        private IEnumerator ScorchAnim(CloakScorchEvent e)
        {
            var foe = State.UnitById(e.UnitId);
            var striker = State.UnitById(e.StrikerId);
            if (foe == null || striker == null) yield break;
            Vector2 from = ViewCenter(foe), to = ViewCenter(striker);
            var fire = Palette.Vfx.Burning;
            App.Audio.Sfx("element.fire", 0.9f, 1.15f);
            Text.Show(to, CombatTextKind.Callout, UiText.Get("callout/scorched"), 0f, fire);
            if (ReduceMotion)
            {
                board.Lines.Add(from, to, fire.WithA(0.85f), 7f);
                yield return Tween.Wait(Timing.Quick);
                board.Lines.ClearLines();
                yield break;
            }
            var side = new Vector2(from.y - to.y, to.x - from.x).normalized;
            yield return Tween.Run(Timing.Quick, k =>
            {
                board.Lines.ClearLines();
                const int segs = 7;
                float reach = Mathf.Min(1f, k * 1.8f), fade = k < 0.6f ? 1f : (1f - k) / 0.4f;
                for (int strand = -1; strand <= 1; strand++)
                {
                    var prev = from;
                    for (int i = 1; i <= segs; i++)
                    {
                        float t = reach * i / segs;
                        var p = Vector2.Lerp(from, to, t) + side * (Mathf.Sin(t * 9f + k * 14f + strand * 2f) * 16f * Ease.Arc(t));
                        board.Lines.Add(prev, p, Color.Lerp(Palette.Warn, fire, t).WithA(fade * (strand == 0 ? 0.95f : 0.55f)), strand == 0 ? 8f : 4f);
                        prev = p;
                    }
                }
                if (reach >= 1f) board.Lines.Ring(to, 24f + 40f * k, fire.WithA(fade), 6f);
            });
            board.Lines.ClearLines();
        }

        /// <summary>The cloak goes out: a hiss, a ring of steam rolling off the foe, and its colour draining to damp grey.</summary>
        private IEnumerator SnuffAnim(CloakSnuffedEvent e)
        {
            var u = State.UnitById(e.UnitId);
            if (u == null || !board.Units.TryGetValue(e.UnitId, out var v) || v.Dead) yield break;
            var at = v.Center();
            v.SetGlow(Palette.White, 0f);
            App.Audio.Sfx("element.steam", 1f, 0.8f);
            Text.Show(at, CombatTextKind.Callout, UiText.Get("callout/snuffed"), 0f, Palette.Vfx.Frozen);
            if (ReduceMotion)
            {
                v.Art.style.unityBackgroundImageTintColor = Palette.Vfx.Doused;
                yield return Tween.Wait(Timing.Quick);
                yield break;
            }
            if (StatusStyle("wet") is Convergence.Core.Content.VfxStyleDef wet) Emit(wet, at, quiet: true);
            yield return Tween.Run(Timing.Emphasis, k =>
            {
                v.Art.style.unityBackgroundImageTintColor = Color.Lerp(Palette.Vfx.Burning, Palette.Vfx.Doused, k);
                board.Lines.ClearLines();
                for (int i = 0; i < 3; i++)
                {
                    float t = Mathf.Clamp01(k * 1.4f - i * 0.2f);
                    if (t > 0f) board.Lines.Ring(at + new Vector2(0f, -46f * t), 20f + 58f * t, Palette.White.WithA(0.6f * (1f - t)), 10f * (1f - t) + 2f);
                }
            });
            board.Lines.ClearLines();
        }
    }
}
