using Convergence.Core.Battle;
using Convergence.Core.Content;

namespace Convergence.App
{
    /// <summary>GG-T3131: the battle's hit-FX renderer (<see cref="HitFxPlayer"/>), made on first use in the board's fx layer.
    /// GG-T3134: every unit-dealt hit plays its resolved profile through it (DamageAnim); <see cref="DevHitFx"/> plays a
    /// profile on a foe for the capture sheet.</summary>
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

        /// <summary>GG-T3134: one hit's sound and hit-fx profile, resolved together from the attacker's class, its weapon's
        /// type, the ability playing (<see cref="hitAbility"/>) and the hit's note, so the two always agree. The cue is
        /// battle.hit while attacktypes.json has no types (Audio falls back to the generic hits while a type has no files).</summary>
        /// <param name="ownBlow">A blow that is the unit's own (a supporter's follow-up), never the ability playing.</param>
        private (string Cue, HitFxProfile Fx) ResolveHit(Unit src, string note, bool ownBlow = false)
        {
            string ability = ownBlow ? null : hitAbility;
            var types = App.Content.AttackTypes;
            string classId = src?.Def?.Id;
            string weaponType = src?.WeaponId != null ? App.Content.TryItem(src.WeaponId)?.WeaponType : null;
            string cue = types == null || types.Types.Count == 0 ? "battle.hit" : Audio.HitPrefix + types.ForHit(classId, weaponType, ability, note);
            return (cue, App.Content.HitFx?.ForHit(types, classId, weaponType, ability, note));
        }

        /// <summary>Plays <paramref name="p"/> from <paramref name="from"/> onto <paramref name="to"/>. A profile naming a vfx.json
        /// Prefab plays it through the prefab layer at the blow's impact, standing in for the drawn burst; under Reduce
        /// Motion (or with no prefab layer) the drawn burst is the fallback.</summary>
        private HitFxBeat PlayHitFx(HitFxProfile p, UnityEngine.Vector2 from, UnityEngine.Vector2 to, DamageType element, float tier)
        {
            var fx = prefabFx != null && !ReduceMotion && !string.IsNullOrEmpty(p.Prefab) ? App.Content.VfxPrefabs.Find(p.Prefab) : null;
            if (fx != null && fx.Mode != VfxMode.Once) fx = null;
            var beat = HitFx().Play(p, from, to, element, tier, ReduceMotion, fx != null);
            if (fx != null) hitFx.schedule.Execute(() => prefabFx?.Play(fx, to)).ExecuteLater((long)(beat.Impact * 1000f));
            return beat;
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
            var beat = PlayHitFx(p, from, to, element, tier);
            if (hold >= 0f) hitFx.Hold(hold);
            return new { ok = true, profile = p.Id, motion = p.Motion.ToString(), beat.Duration, beat.Impact, beat.HitStop, beat.Shake };
        }
    }
}
