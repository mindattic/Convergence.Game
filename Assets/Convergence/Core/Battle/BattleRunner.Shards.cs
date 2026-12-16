using System;
using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Core.Battle
{
    /// <summary>Falling Somnolith shards (§14.26, GG-T3111): dropped, landed and dissolved at each party turn's start,
    /// and spent by an aligned hero pincer (a Shard Combo). A landed shard is a wall (GG-T3123). See <see cref="Shards"/>.</summary>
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
        /// is no free tile. <paramref name="magic"/>: a magic shard whatever the roll (a dev drop).</summary>
        private bool TelegraphShard(Rng rng, Coord? at, bool magic = false)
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
            shard.Magic = rng.Chance(Shards.MagicChance(S.ShardRegion)) || magic; // GG-T3124
            shard.Charges = Shards.Charges(shard.Magic);
            S.Shards.Add(shard);
            Emit(new ShardTelegraphedEvent { ShardId = shard.Id, At = target, Seed = shard.Seed, LandsInTurns = 1, Magic = shard.Magic, Charges = shard.Charges });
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

        /// <summary>Last turn's telegraphed shards land on their tiles and become walls (GG-T3123). A body, bone pile or egg
        /// there is destroyed; whoever else stands there, hero or foe, is crushed (<see cref="Shards.CrushDamage"/>) and a
        /// survivor, one-tile or a 2x2 boss, is shoved to <see cref="Shards.ShoveTile"/>. Should anyone or any board item
        /// still be on the tile (no footprint fits), the shard shatters on impact rather than share it.</summary>
        private void LandShards()
        {
            foreach (var sh in new List<Shard>(S.Shards))
            {
                if (sh.Landed || S.IsOver) continue;
                sh.Landed = true; sh.TurnsLeft = BattleConfig.ShardLifetime;
                Emit(new ShardLandedEvent { ShardId = sh.Id, At = sh.At, TurnsLeft = sh.TurnsLeft, Seed = sh.Seed, Magic = sh.Magic, Charges = sh.Charges });
                var victims = S.Units.FindAll(u => u.Alive && u.OnBoard && !u.Burrowed && u.Occupies(sh.At));
                foreach (var v in victims)
                {
                    if (S.IsOver) return;
                    if (v.IsMarker) { if (v.Alive) Kill(v, null); }
                    else CrushUnder(sh, v);
                }
                if (S.IsOver) return;
                if (S.UnitAt(sh.At) == null && S.ItemFree(sh.At)) continue;
                S.Shards.Remove(sh);
                Emit(new ShardExpiredEvent { ShardId = sh.Id, At = sh.At });
            }
        }

        private void CrushUnder(Shard sh, Unit v)
        {
            if (!v.Alive || S.IsOver) return;
            int amount = Shards.CrushDamage(v);
            var from = v.Pos;
            Coord? to = amount < v.Hp ? Shards.ShoveTile(S, v, from) : null;
            Emit(new ShardCrushedEvent { ShardId = sh.Id, At = sh.At, VictimId = v.Id, Damage = amount, ShovedTo = to });
            Damage(v, amount, null, HitKind.Normal, DamageType.Physical, null, "shard-crush");
            if (!v.Alive || S.IsOver || !v.Occupies(sh.At)) return;
            to = Shards.ShoveTile(S, v, from);
            if (to == null || !Relocate(v, to.Value)) return;
            Emit(new DisplacedEvent { UnitId = v.Id, From = from, To = to.Value, ByUnitId = -1 });
            ShovePickupsUnder(v, from);
            TriggerTrap(v);
        }

        /// <summary>The pincer attackers a Shard Combo empowered for the pincer now resolving, each with its shard (null: none).</summary>
        private Dictionary<Unit, Shard> shardEmpowered;

        /// <summary>A hero pincer an end of which is aligned with a landed shard (<see cref="Shards.Empowered"/>, each end
        /// where it formed or at its afterimage) makes a Shard Combo, in the Prep phase before any support or blow: that
        /// end's pincer blows deal +<see cref="Shards.AttackBonus"/> and every supporter chained to it supports at
        /// x(1+<see cref="Shards.SupportBonus"/>) (<see cref="SupportScale"/>); a magic shard's are stronger. Each shard used
        /// spends one charge (both ends on one shard spend one, on two one each) and shatters at 0 (GG-T3124). Each combo
        /// charges the party pool through the earned path (<see cref="EarnAbilityCurrency"/>): <see cref="Shards.ComboAbilityCurrency"/> for each
        /// empowered attacker and the <see cref="Shards.SupporterAbilityCurrency"/> trickle for each supporter chained to one. Returns
        /// the empowered ends, or null.</summary>
        private Dictionary<Unit, Shard> ShardCombo(Pincer p, Team team, List<Unit> supporters)
        {
            if (team != Team.Hero || S.Shards.Count == 0) return null;
            var ends = Shards.Empowered(S, p.A, p.APos, p.B, p.BPos);
            if (ends.Count == 0) return null;
            var empowered = new Dictionary<Unit, Shard>();
            var shards = new List<Shard>();
            foreach (var (end, shard) in ends)
            {
                empowered[end] = shard;
                if (!shards.Contains(shard)) shards.Add(shard);
            }
            foreach (var shard in shards)
            {
                shard.Charges--;
                var ev = new ShardComboEvent
                {
                    ShardId = shard.Id, At = shard.At, Magic = shard.Magic, ChargesLeft = Math.Max(0, shard.Charges),
                    Percent = (int)Math.Round(Shards.AttackBonus(shard) * 100f), SupportPercent = (int)Math.Round(Shards.SupportBonus(shard) * 100f),
                };
                foreach (var (end, sh) in ends)
                {
                    if (sh != shard) continue;
                    ev.AttackerIds.Add(end.Id);
                    foreach (var su in supporters)
                        if (su.Alive && p.AttackerOf(su) == end && !ev.SupporterIds.Contains(su.Id)) ev.SupporterIds.Add(su.Id);
                }
                Emit(ev);
                int before = S.PartyAbilityCurrency;
                foreach (int id in ev.AttackerIds) EarnAbilityCurrency(Shards.ComboAbilityCurrency(shard), id, "shard combo");
                foreach (int id in ev.SupporterIds) EarnAbilityCurrency(Shards.SupporterAbilityCurrency(shard), id, "shard trickle");
                ev.AbilityCurrency = S.PartyAbilityCurrency - before;
                if (shard.Charges > 0) continue;
                S.Shards.Remove(shard);
                Emit(new ShardShatteredEvent { ShardId = shard.Id, At = shard.At, Magic = shard.Magic });
            }
            return empowered;
        }

        /// <summary>What a Shard Combo adds to <paramref name="attacker"/>'s pincer blows this pincer (0 unless empowered).</summary>
        private float ShardAttackBonus(Unit attacker) =>
            shardEmpowered != null && shardEmpowered.TryGetValue(attacker, out var sh) ? Shards.AttackBonus(sh) : 0f;

        /// <summary>The scale a Shard Combo gives the support of a supporter chained to <paramref name="attacker"/> (1 unless
        /// empowered).</summary>
        private float ShardSupportScale(Unit attacker) =>
            shardEmpowered != null && shardEmpowered.TryGetValue(attacker, out var sh) ? 1f + Shards.SupportBonus(sh) : 1f;

        /// <summary>Dev (GG-T3111; <paramref name="magic"/>, GG-T3124: a magic one): telegraph a shard now, on the first free target tile, whatever the battle's odds and
        /// the cap; it lands at the next party turn's start like any other.</summary>
        private void DevDropShard(bool magic = false)
        {
            var free = Shards.Targets(S);
            if (free.Count > 0) TelegraphShard(new Rng(unchecked(S.Seed ^ 0x5A4DDE00 ^ S.NextShardId)), free[0], magic);
        }

        /// <summary>Dev (GG-T3145): sets up a Shard Combo one move away, since autoplay never makes one. A foe stands on
        /// <see cref="RigFoe"/>, a hero beside it on <see cref="RigEndA"/> level with a landed common shard on the left edge,
        /// a supporter chained to that hero, and the hero who may act on <see cref="RigMover"/>: walking it up to
        /// <see cref="RigEndB"/> closes the pincer with that end level with a landed magic shard on the right edge. Shards
        /// already there are kept (their charges count down combo by combo) and their lifetimes refreshed; anyone else in
        /// the way is moved aside. Does nothing without three heroes, a one-tile foe and open rig tiles.</summary>
        private void DevShardComboRig()
        {
            var heroes = S.Units.FindAll(u => u.Alive && u.OnBoard && u.IsCommandable && !u.IsProne && u.W == 1 && u.H == 1);
            var foe = S.Units.Find(u => u.Alive && u.OnBoard && !u.Burrowed && u.Team == Team.Enemy && !u.IsCorpse && !u.IsRemains && !u.IsEgg && u.W == 1 && u.H == 1);
            if (heroes.Count < 3 || foe == null) return;
            var mover = heroes.Find(h => TurnRules.MayAct(S, h)) ?? heroes[0];
            heroes.Remove(mover);
            var rig = new List<Coord> { RigFoe, RigEndA, RigSupporter, RigMover, RigCommon, RigMagic, RigEndB, new Coord(RigMover.X, RigEndB.Y + 1), new Coord(RigMagic.X - 1, RigMagic.Y) };
            // A landed shard counts as a block, so the rig's own shard tiles are open when their shard is already there.
            bool OwnShard(Coord c) => (c == RigCommon || c == RigMagic) && S.Shards.Exists(sh => sh.Landed && sh.At == c);
            foreach (var c in rig) if ((!OwnShard(c) && !S.WalkableFor(c, mover)) || S.MovableAt(c) != null) return;
            var cast = new List<(Unit Who, Coord To)> { (foe, RigFoe), (heroes[0], RigEndA), (heroes[1], RigSupporter), (mover, RigMover) };
            foreach (var u in S.Units)
            {
                if (!u.Alive || !u.OnBoard || cast.Exists(x => x.Who == u) || !rig.Exists(c => u.Occupies(c))) continue;
                if (u.W != 1 || u.H != 1) return;
                var aside = DevAside(rig);
                if (aside == null) return;
                DevPlace(u, aside.Value);
            }
            foreach (var (who, to) in cast) DevPlace(who, to);
            DevLandShard(RigCommon, magic: false);
            DevLandShard(RigMagic, magic: true);
        }

        private static readonly Coord RigFoe = new Coord(2, 3), RigEndA = new Coord(1, 3), RigSupporter = new Coord(1, 4),
            RigMover = new Coord(3, 5), RigEndB = new Coord(3, 3), RigCommon = new Coord(0, 3), RigMagic = new Coord(BattleConfig.Cols - 1, 3);

        private void DevPlace(Unit u, Coord to)
        {
            if (u.Pos == to) return;
            var from = u.Pos;
            u.Pos = to;
            Emit(new DisplacedEvent { UnitId = u.Id, From = from, To = to, ByUnitId = -1 });
        }

        private Coord? DevAside(List<Coord> rig)
        {
            for (int y = BattleConfig.Rows - 1; y >= 0; y--)
                for (int x = 0; x < BattleConfig.Cols; x++)
                {
                    var c = new Coord(x, y);
                    if (!rig.Contains(c) && S.FreeToEnter(c) && !S.Shards.Exists(sh => sh.At == c)) return c;
                }
            return null;
        }

        private void DevLandShard(Coord at, bool magic)
        {
            var sh = S.Shards.Find(x => x.At == at);
            if (sh != null && sh.Magic != magic) { S.Shards.Remove(sh); Emit(new ShardExpiredEvent { ShardId = sh.Id, At = at }); sh = null; }
            if (sh == null)
            {
                sh = new Shard { Id = S.NextShardId++, At = at, Seed = 0x5A4D0 + S.NextShardId, Magic = magic, Charges = Shards.Charges(magic) };
                S.Shards.Add(sh);
            }
            sh.TurnsLeft = BattleConfig.ShardLifetime;
            if (sh.Landed) return;
            sh.Landed = true;
            Emit(new ShardLandedEvent { ShardId = sh.Id, At = at, TurnsLeft = sh.TurnsLeft, Seed = sh.Seed, Magic = magic, Charges = sh.Charges });
        }
    }
}
