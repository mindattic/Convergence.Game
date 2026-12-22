using Convergence.Core.Content;

namespace Convergence.Core.Battle
{
    internal sealed partial class BattleRunner
    {
        /// <summary>GG-T3296: a class with a <see cref="ClassDef.Cloak"/> enters wearing it. No event: it was never without it.</summary>
        private void WearCloak(Unit u)
        {
            var cloak = C.TryBuff(u.Def.Cloak);
            if (cloak != null) u.Buffs.Add(new BuffInstance { Def = cloak, Remaining = cloak.Duration, SourceId = u.Id });
        }

        /// <summary>A blow landed on <paramref name="foe"/> from beside it: its cloak burns the striker, once per action however many
        /// strikes the blow had. A foe the blow felled burns nobody. The scorch has no source unit, so it draws no counter,
        /// feeds no threat and is never guarded.</summary>
        private void Scorch(Unit striker, Unit foe)
        {
            if (S.IsOver || !striker.Alive || !foe.Alive || !striker.IsAdjacentTo(foe) || !FlameCloak.Burns(striker, foe)) return;
            if (!firedThisAction.Add(foe.Id + ":scorch:" + striker.Id)) return;
            var cloak = FlameCloak.Of(foe).Def;
            Emit(new CloakScorchEvent { UnitId = foe.Id, StrikerId = striker.Id, BuffId = cloak.Id });
            int amount = FlameCloak.ScorchDamage(cloak, striker);
            if (amount > 0) Damage(striker, amount, null, HitKind.Normal, DamageType.Fire, cloak.Name);
            var burn = C.TryBuff(cloak.ScorchBuff);
            if (burn != null && striker.Alive) ApplyBuff(striker, burn, burn.Duration, foe.Id);
        }

        /// <summary>Puts <paramref name="u"/>'s cloak out for good and leaves what it leaves behind (Wet: Lightning's opening).</summary>
        private void Snuff(Unit u, Unit by)
        {
            var worn = FlameCloak.Of(u);
            if (worn == null || !u.Alive) return;
            u.CloakSnuffed = true;
            Emit(new CloakSnuffedEvent { UnitId = u.Id, ById = by?.Id ?? -1, BuffId = worn.Def.Id });
            RemoveBuffsWhere(u, b => b == worn, "snuffed");
            var leaves = C.TryBuff(worn.Def.SnuffLeaves);
            if (leaves != null && !u.HasBuff(leaves.Id)) ApplyBuff(u, leaves, leaves.Duration, by?.Id ?? -1);
        }

        private void SnuffByDamage(Unit u, DamageType type, Unit by)
        {
            if (FlameCloak.Of(u) is BuffInstance worn && FlameCloak.SnuffedBy(worn.Def, type)) Snuff(u, by);
        }

        private void SnuffByStatus(Unit u, string buffId, int sourceId)
        {
            if (FlameCloak.Of(u) is BuffInstance worn && FlameCloak.SnuffedBy(worn.Def, buffId)) Snuff(u, sourceId >= 0 ? S.UnitById(sourceId) : null);
        }

        /// <summary>As a foe's turn starts, every cloaked unit standing in smoke or floodwater goes out.</summary>
        private void SnuffOnTiles()
        {
            if (S.Region.Tiles.Count == 0) return;
            foreach (var u in S.Units.ToArray())
                if (u.Alive && u.OnBoard && FlameCloak.Of(u) is BuffInstance worn && S.Region.At(u.Pos) is TileMark m && worn.Def.SnuffedByTiles.Contains(m.State))
                    Snuff(u, null);
        }
    }
}
