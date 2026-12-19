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
                hitFx = new HitFxPlayer((App.Content.HitFx ?? new HitFxSheet()).ParticleCap);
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
            string weaponType = src != null && src.Gear.TryGetValue(EquipmentSlot.Gloves, out var gloves) ? App.Content.TryItem(gloves.ItemId)?.WeaponType : null; // GG-T3642
            string cue = types == null || types.Types.Count == 0 ? "battle.hit" : Audio.HitPrefix + types.ForHit(classId, weaponType, ability, note);
            return (cue, WeaponHitFx ? App.Content.HitFx?.ForHit(types, classId, weaponType, ability, note) : null);
        }

        /// <summary>GG-T3492: the drawn per-weapon hits (hitfx.json) are switched off for now (owner: they look terrible);
        /// a physical hit plays the red slash (vfxstyle.json Physical's prefab) again and supporters fly their Projectile.
        /// The typed hit sounds stay, typed by the attacker's Gloves since there is no weapon slot (GG-T3642). Flip back to true to bring the drawn hits back; dev devhitfx still plays them.</summary>
        public static bool WeaponHitFx = false;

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

        private UnityEngine.Coroutine devHitFxAll;

        /// <summary>Dev (automation <c>devhitfx</c>): plays hitfx.json profile <paramref name="key"/> (a profile id or a
        /// weapon type) from the first standing hero onto the <paramref name="nth"/> standing foe with its real shake, without
        /// touching battle state; <paramref name="hold"/> (0..1) freezes it at that share of its run for a screenshot.
        /// <c>all</c> plays every profile in hitfx.json in order, each captioned with its id, a hit-stop plus
        /// <see cref="DevHitFxGap"/> after the last one ends. Null when there is no such profile or foe.</summary>
        public object DevHitFx(string key, int nth, float hold, DamageType element, float tier)
        {
            var sheet = App.Content.HitFx;
            if (sheet == null || board == null || State == null || DevHitFxEnds(nth) == null) return null;
            if (string.Equals(key, "all", System.StringComparison.OrdinalIgnoreCase))
            {
                if (devHitFxAll != null) App.StopCoroutine(devHitFxAll);
                devHitFxAll = App.StartCoroutine(DevHitFxAll(sheet.Profiles, nth, element, tier));
                return new { ok = true, profiles = sheet.Profiles.ConvertAll(x => x.Id) };
            }
            var p = sheet.Profile(key) ?? sheet.ForWeapon(key);
            if (p == null) return null;
            var beat = DevPlayHitFx(p, nth, element, tier);
            if (hold >= 0f) hitFx.Hold(hold);
            return new { ok = true, profile = p.Id, motion = p.Motion.ToString(), beat.Duration, beat.Impact, beat.HitStop, beat.Shake };
        }

        /// <summary>Seconds between the end of one profile and the next in <c>devhitfx?id=all</c>.</summary>
        private const float DevHitFxGap = 0.35f;

        private System.Collections.IEnumerator DevHitFxAll(System.Collections.Generic.List<HitFxProfile> profiles, int nth, DamageType element, float tier)
        {
            foreach (var p in profiles)
            {
                if (DevHitFxEnds(nth) == null) break;
                Billboard(p.Id, null, Palette.White);
                var beat = DevPlayHitFx(p, nth, element, tier);
                yield return Tween.Wait(beat.Duration + Vfx.TierDef(hitTier).HitStop * beat.HitStop + DevHitFxGap);
            }
            devHitFxAll = null;
        }

        /// <summary>The first standing hero (or a point two tiles left of the foe) and the <paramref name="nth"/> standing foe.</summary>
        private (UnityEngine.Vector2 From, Unit Foe)? DevHitFxEnds(int nth)
        {
            var foe = State.Units.Find(u => u.Alive && !u.IsHero && nth-- <= 0);
            if (foe == null) return null;
            var hero = State.Units.Find(u => u.Alive && u.IsHero);
            var to = ViewCenter(foe);
            return (hero != null ? ViewCenter(hero) : to - new UnityEngine.Vector2(BoardView.Tile * 2f, 0f), foe);
        }

        /// <summary>One dev blow: the profile's stroke plus, at its impact, the foe's tile jolt, hurt flash and the screen
        /// shake a basic hit of the current tier gives it (DamageAnim's), scaled by the profile.</summary>
        private HitFxBeat DevPlayHitFx(HitFxProfile p, int nth, DamageType element, float tier)
        {
            var (from, foe) = DevHitFxEnds(nth).Value;
            var beat = PlayHitFx(p, from, ViewCenter(foe), element, tier);
            float shakeBy = Vfx.TierDef(hitTier).Shake * beat.Shake;
            hitFx.schedule.Execute(() =>
            {
                if (board.Units.TryGetValue(foe.Id, out var v))
                {
                    App.StartCoroutine(Tween.Shake(v.Root, Impact.HitTileShake * Fx, Timing.Quick));
                    HurtFlash(v, beat.Accent);
                    hitFx.schedule.Execute(() => HurtFlash(v, null)).ExecuteLater((long)((Timing.Instant + (ReduceMotion ? 0f : Vfx.TierDef(hitTier).HitStop * beat.HitStop)) * 1000f));
                }
                if (shakeBy > 0f) App.StartCoroutine(Tween.Shake(shake, shakeBy * Fx, Timing.Standard));
            }).ExecuteLater((long)(beat.Impact * 1000f));
            return beat;
        }
    }
}
