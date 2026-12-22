using Convergence.Core.Content;

namespace Convergence.App
{
    /// <summary>GG-T3715: the two cues a cast effect plays: one as it starts, one as it lands. The battle and the Developer
    /// Scene both ask here, so an effect sounds the same in either.</summary>
    public static class CastSounds
    {
        /// <summary>The start: the element's own cast cue (GG-T2899), a dash for a blow, the plain cast for the rest.</summary>
        public static string Start(AbilityDef a)
        {
            if (a == null) return "battle.cast";
            if (a.Kind == AbilityKind.Item) return "battle.pickup";
            if (a.DamageType == DamageType.Physical && a.BaseDamage > 0) return a.AdjacentOnly ? "battle.dash" : "battle.whoosh";
            if (a.BaseHeal > 0 || a.BaseDamage <= 0) return "battle.cast";
            switch (a.DamageType)
            {
                case DamageType.Fire: return "cast.fire";
                case DamageType.Ice: return "cast.ice";
                case DamageType.Lightning: return "cast.lightning";
                case DamageType.Poison: return "cast.poison";
                case DamageType.Holy: return "cast.holy";
                case DamageType.Arcane: return "cast.arcane";
                case DamageType.Dark: return "cast.shadow";
                default: return "battle.cast";
            }
        }

        /// <summary>The landing: the element's hit, the heal chime, a debuff's or a boon's cue.</summary>
        public static string Impact(AbilityDef a)
        {
            if (a == null) return "battle.hit";
            if (a.BaseHeal > 0 || a.HealMaxLifeShare > 0f || a.Revives) return "battle.heal";
            if (a.BaseDamage > 0)
                switch (a.DamageType)
                {
                    case DamageType.Fire: return "element.fire";
                    case DamageType.Ice: return "element.ice";
                    case DamageType.Lightning: return "element.lightning";
                    case DamageType.Poison: return "element.poison";
                    case DamageType.Physical: return a.AdjacentOnly ? "battle.hit.slam" : "battle.hit";
                    default: return "element.arcane";
                }
            return a.ApplyBuff != null && a.Filter == TargetFilter.EnemyOnly && a.Shape != TargetShape.Self ? "status.debuff" : "battle.powerup";
        }
    }
}
