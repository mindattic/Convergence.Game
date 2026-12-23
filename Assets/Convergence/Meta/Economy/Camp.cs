using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Meta
{
    // ─────────────────────────────────────────────────────────────────────────────
    // Using items at camp (potions on a hero, Tent on everyone)
    // ─────────────────────────────────────────────────────────────────────────────

    public static class Camp
    {
        public static bool UsableAtCamp(ItemDef i) => i != null && i.Type == ItemType.Consumable && i.BaseHealing > 0 && !i.Revives;

        public static bool HealsWholeParty(ItemDef i) => i != null && i.OutOfBattleOnly;

        public static Result Use(ContentDb c, SaveData s, string itemId, string heroId)
        {
            var item = c.TryItem(itemId);
            if (!UsableAtCamp(item)) return Result.Fail(c.Ui("result/cant-use-that-here"));
            if (s.Count(itemId) < 1) return Result.Fail(c.Ui("result/none-left"));
            if (HealsWholeParty(item))
            {
                if (s.Roster.All(h => Inn.MissingHp(c, s, h) == 0)) return Result.Fail(c.Ui("result/everyone-is-healthy"));
                s.HealRoster();
                ItemStacks.UseOne(c, s, itemId); // GG-T3656: one use of a stack
                return Result.Success(c.Ui("result/the-party-is-fully-rested"));
            }
            var hero = s.Hero(heroId);
            if (hero == null) return Result.Fail(c.Ui("result/pick-a-hero"));
            string heroName = HeroNames.Short(c, s, hero.ClassId);
            int max = Progression.Preview(c, hero).MaxHp;
            if (hero.Hp <= 0 || hero.Hp >= max) return Result.Fail(c.Ui("result/already-healthy", ("name", heroName)));
            int healed = Math.Min(max - hero.Hp, item.BaseHealing);
            hero.Hp += healed;
            if (hero.Hp >= max) hero.Hp = 0;
            ItemStacks.UseOne(c, s, itemId);
            return Result.Success(c.Ui("result/recovers-hp", ("name", heroName), ("n", healed)));
        }
    }
}
