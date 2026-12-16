using System;
using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Core.Battle
{
    /// <summary>Falling Somnolith shards (§14.26, GG-T3111): dropped, landed and dissolved at each party turn's start,
    /// spent by an aligned hero pincer (a Shard Combo), and lending a hero's cast its boost. See <see cref="Shards"/>.</summary>
    internal sealed partial class BattleRunner
    {
        /// <summary>A party turn opens: landed shards age and dissolve, last turn's telegraphed shards land (and crush), then a new one
        /// may be telegraphed. <paramref name="first"/>: the battle's first turn (nothing ages or lands yet).</summary>
        private void ShardsTurnBegins(bool first)
        {
            if (!first) { AgeShards(); LandShards(); }
            if (S.ShardRegion <= 0 || S.Shards.Count >= BattleConfig.ShardMaxOnBoard) return;
            // Its own stream of the battle's seed, keyed by the turn: a replay drops the same shard, no other roll moves.
            var rng = new Rng(unchecked(S.Seed ^ 0x5A4D0000 ^ (S.Results.TurnsEnded * 7919)));
            if (rng.Chance(Shards.Chance(S.ShardRegion))) TelegraphShard(rng, null);
        }

        /// <summary>Telegraphs a shard on <paramref name="at"/> (a dev drop) or a random free target tile; false when there
        /// is no free tile.</summary>
        private bool TelegraphShard(Rng rng, Coord? at)
        {
            Coord target;
            if (at is Coord c && Shards.Free(S, c)) target = c;
            else
            {
                var free = Shards.Targets(S);
                if (free.Count == 0) return false;
                target = free[rng.Range(0, free.Count)];
            }
            var shard = new Shard { Id = S.NextShardId++, At = target, Seed = rng.Range(1, int.MaxValue) };
            S.Shards.Add(shard);
            Emit(new ShardTelegraphedEvent { ShardId = shard.Id, At = target, Seed = shard.Seed, LandsInTurns = 1 });
            return true;
        }

        private void AgeShards()
        {
            for (int i = 0; i < S.Shards.Count; i++)
            {
                var sh = S.Shards[i];
                if (!sh.Landed || --sh.TurnsLeft > 0) continue;
                S.Shards.RemoveAt(i--);
                Emit(new ShardExpiredEvent { ShardId = sh.Id, At = sh.At });
            }
        }

        /// <summary>Last turn's telegraphed shards land on their tiles. Whoever stands there, hero or foe, is crushed
        /// (<see cref="Shards.CrushDamage"/>); a one-tile survivor is shoved to <see cref="Shards.ShoveTile"/>. The shard
        /// then embeds.</summary>
        private void LandShards()
        {
            foreach (var sh in new List<Shard>(S.Shards))
            {
                if (sh.Landed || S.IsOver) continue;
                sh.Landed = true; sh.TurnsLeft = BattleConfig.ShardLifetime;
                Emit(new ShardLandedEvent { ShardId = sh.Id, At = sh.At, TurnsLeft = sh.TurnsLeft, Seed = sh.Seed });
                var victims = S.Units.FindAll(u => u.Alive && u.OnBoard && !u.Burrowed && !u.IsCorpse && !u.IsRemains && u.Occupies(sh.At));
                foreach (var v in victims) CrushUnder(sh, v);
            }
        }

        private void CrushUnder(Shard sh, Unit v)
        {
            if (!v.Alive || S.IsOver) return;
            int amount = Shards.CrushDamage(v);
            var from = v.Pos;
            Coord? to = !v.IsMultiTile && amount < v.Hp ? Shards.ShoveTile(S, v, from) : null;
            Emit(new ShardCrushedEvent { ShardId = sh.Id, At = sh.At, VictimId = v.Id, Damage = amount, ShovedTo = to });
            Damage(v, amount, null, HitKind.Normal, DamageType.Physical, "Shard crush");
            if (!v.Alive || S.IsOver || v.IsMultiTile || !v.Occupies(sh.At)) return;
            to = Shards.ShoveTile(S, v, from);
            if (to == null || !Relocate(v, to.Value)) return;
            Emit(new DisplacedEvent { UnitId = v.Id, From = from, To = to.Value, ByUnitId = -1 });
            ShovePickupsUnder(v, from);
            TriggerTrap(v);
        }

        /// <summary>The fraction a hero's <paramref name="a"/> gains from the shard its caster stands on as it resolves (0
        /// off every shard, for a foe, an item, or an ability that neither harms nor heals), announced with a
        /// <see cref="ShardBoostEvent"/>. The shard stays.</summary>
        private float ShardBoost(Unit caster, AbilityDef a)
        {
            if (S.Shards.Count == 0 || (a.BaseDamage <= 0 && a.BaseHeal <= 0)) return 0f;
            var shard = Shards.Under(S, caster);
            float bonus = Shards.CastBonus(shard, caster, a);
            if (bonus <= 0f) return 0f;
            Emit(new ShardBoostEvent { UnitId = caster.Id, AbilityId = a.Id, ShardId = shard.Id, At = shard.At, Percent = (int)Math.Round(bonus * 100f) });
            return bonus;
        }

        /// <summary>The pincer attackers a Shard Combo empowered for the pincer now resolving (null: none).</summary>
        private HashSet<Unit> shardEmpowered;

        /// <summary>A hero pincer an end of which is aligned with a landed shard (<see cref="Shards.Empowered"/>, each end
        /// where it formed or at its afterimage) makes a Shard Combo, in the Prep phase before any support or blow: that
        /// end's pincer blows deal +<see cref="BattleConfig.ShardAttackBonus"/> and every supporter chained to it supports at
        /// x(1+<see cref="BattleConfig.ShardSupportBonus"/>) (<see cref="SupportScale"/>). Each shard used is spent: both ends
        /// on one shard spend it once, on two spend both. Returns the empowered ends, or null.</summary>
        private HashSet<Unit> ShardCombo(Pincer p, Team team, List<Unit> supporters)
        {
            if (team != Team.Hero || S.Shards.Count == 0) return null;
            var ends = Shards.Empowered(S, p.A, p.APos, p.B, p.BPos);
            if (ends.Count == 0) return null;
            var empowered = new HashSet<Unit>();
            var shards = new List<Shard>();
            foreach (var (end, shard) in ends)
            {
                empowered.Add(end);
                if (!shards.Contains(shard)) shards.Add(shard);
            }
            foreach (var shard in shards)
            {
                S.Shards.Remove(shard);
                var ev = new ShardComboEvent
                {
                    ShardId = shard.Id, At = shard.At,
                    Percent = (int)Math.Round(BattleConfig.ShardAttackBonus * 100f), SupportPercent = (int)Math.Round(BattleConfig.ShardSupportBonus * 100f),
                };
                foreach (var (end, sh) in ends)
                {
                    if (sh != shard) continue;
                    ev.AttackerIds.Add(end.Id);
                    foreach (var su in supporters)
                        if (su.Alive && p.AttackerOf(su) == end && !ev.SupporterIds.Contains(su.Id)) ev.SupporterIds.Add(su.Id);
                }
                Emit(ev);
            }
            return empowered;
        }

        /// <summary>What a Shard Combo adds to <paramref name="attacker"/>'s pincer blows this pincer (0 unless empowered).</summary>
        private float ShardAttackBonus(Unit attacker) =>
            shardEmpowered != null && shardEmpowered.Contains(attacker) ? BattleConfig.ShardAttackBonus : 0f;

        /// <summary>Dev (GG-T3111): telegraph a shard now, on the first free target tile, whatever the battle's odds and
        /// the cap; it lands at the next party turn's start like any other.</summary>
        private void DevDropShard()
        {
            var free = Shards.Targets(S);
            if (free.Count > 0) TelegraphShard(new Rng(unchecked(S.Seed ^ 0x5A4DDE00 ^ S.NextShardId)), free[0]);
        }
    }
}
