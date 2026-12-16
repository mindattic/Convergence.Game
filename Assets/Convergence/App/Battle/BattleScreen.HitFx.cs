using Convergence.Core.Content;

namespace Convergence.App
{
    /// <summary>GG-T3131: the battle's hit-FX renderer (<see cref="HitFxPlayer"/>), made on first use in the board's fx layer.
    /// Combat does not call it yet (GG-T3134); <see cref="DevHitFx"/> plays a profile on a foe for the capture sheet.</summary>
    public sealed partial class BattleScreen
    {
        private HitFxPlayer hitFx;

        private HitFxPlayer HitFx()
        {
            if (hitFx == null || hitFx.parent == null)
            {
                hitFx = new HitFxPlayer();
                board.FxLayer.Add(hitFx);
            }
            return hitFx;
        }

        /// <summary>Dev (automation <c>devhitfx</c>): plays hitfx.json profile <paramref name="key"/> (a profile id or a
        /// weapon type) from the first standing hero onto the <paramref name="nth"/> standing foe; <paramref name="hold"/>
        /// (0..1) freezes it at that share of its run for a screenshot. Null when there is no such profile or foe.</summary>
        public object DevHitFx(string key, int nth, float hold, DamageType element, float tier)
        {
            var sheet = App.Content.HitFx;
            var p = sheet?.Profile(key) ?? sheet?.ForWeapon(key);
            if (p == null || board == null || State == null) return null;
            var foe = State.Units.Find(u => u.Alive && !u.IsHero && nth-- <= 0);
            if (foe == null) return null;
            var hero = State.Units.Find(u => u.Alive && u.IsHero);
            var to = ViewCenter(foe);
            var from = hero != null ? ViewCenter(hero) : to - new UnityEngine.Vector2(BoardView.Tile * 2f, 0f);
            var beat = HitFx().Play(p, from, to, element, tier, ReduceMotion);
            if (hold >= 0f) hitFx.Hold(hold);
            return new { ok = true, profile = p.Id, motion = p.Motion.ToString(), beat.Duration, beat.Impact, beat.HitStop, beat.Shake };
        }
    }
}
