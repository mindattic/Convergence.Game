using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>One guided first-use prompt for a Camp station (GG-T173).</summary>
    public sealed class CampTip
    {
        /// <summary>The station's screen id (HubPage.Id): "shop", "blacksmith", …</summary>
        public string Station;
        /// <summary>GG-T3330: the words come from Prose (ui:camptip/&lt;station&gt;/title and /text) through
        /// <see cref="CampTips.Resolve"/>; the table in <see cref="CampTips.All"/> holds none.</summary>
        public string Title;
        /// <summary>One sentence: the station's single most important action.</summary>
        public string Text;
        /// <summary>Name (or name prefix ending in '-') of the control the pointing hand aims at; null = none.</summary>
        public string Target;
    }

    /// <summary>
    /// The camp tutorial (GG-T173, bible §25.14): the first time the player opens a Camp station, a one-time prompt
    /// points at the thing to do there. Seen tips are kept in <see cref="SaveData.SeenCampTips"/> so they never
    /// repeat; Settings › How to play can replay them. The onboarding chain (GG-T174…T180) refines the text and the
    /// order stations open in; the words are Prose's (ui:camptip/*, GG-T3330).
    /// </summary>
    public static class CampTips
    {
        public static readonly IReadOnlyList<CampTip> All = new[]
        {
            new CampTip { Station = "shop", Target = "cart-plus-healing_potion_basic" },
            new CampTip { Station = "blacksmith", Target = "repair-" },
            new CampTip { Station = Forging.TipStation, Target = "recipe-" },
            new CampTip { Station = Forging.ArmorTipStation, Target = "recipe-" },
            new CampTip { Station = "alchemist", Target = "recipe-" },
            new CampTip { Station = "enchantress", Target = ArmorEnchanting.PieceRowPrefix },
            // GG-T2458: the Weapons tab, once, after the first armor enchant (CampTips.EnchantWeaponsTipStation).
            new CampTip { Station = EnchantWeaponsTipStation, Target = RecipeRowPrefix },
            new CampTip { Station = "abilities", Target = null },
            new CampTip { Station = Training.TipStation, Target = CraftButton },
            // GG-T539: the Summon Circle's first visit walks its one action.
            new CampTip { Station = "summon", Target = "summon-draw" },
            // GG-T2061: Heroes › Equip, the first time the bag holds an upgrade, points once at Auto-equip best (GG-T1972).
            new CampTip { Station = AutoEquipTipStation, Target = AutoEquipButton },
            new CampTip { Station = "bounties", Target = "bounty-" },
        };

        public static CampTip For(string station) => All.FirstOrDefault(t => t.Station == station);

        /// <summary>The tip to show on opening <paramref name="station"/>, or null when it has none, it's been seen,
        /// or this is a bot-played save.</summary>
        public static CampTip Pending(SaveData s, string station)
        {
            if (s == null || s.TestMode || station == null) return null;
            var tip = For(station);
            return tip != null && !s.SeenCampTips.Contains(station) ? tip : null;
        }

        /// <summary>The tip as it should read for this save right now. The Blacksmith's (GG-T175) names and points at the
        /// most worn equipped piece — the one whose wear brought him to the caravan — so the first thing done at his
        /// cart is repairing it. Every other tip is returned as written.</summary>
        public static CampTip Resolve(ContentDb c, SaveData s, CampTip tip)
        {
            if (tip == null || c == null) return tip;
            tip = Worded(c, tip);
            if (tip.Station == "alchemist") return ResolveAlchemist(c, s, tip);
            if (tip.Station == Forging.TipStation) return ResolveForge(c, s, tip);
            if (tip.Station == Forging.ArmorTipStation) return ResolveArmor(c, s, tip);
            if (tip.Station == "enchantress") return ResolveEnchantress(c, s, tip);
            // GG-T2458: the weapons tip waits until the first armor enchant is behind the player.
            if (tip.Station == EnchantWeaponsTipStation) return ArmorEnchanting.FirstDone(s) ? tip : null;
            if (tip.Station == Training.TipStation) return ResolveTraining(c, s, tip);
            if (tip.Station != "blacksmith") return tip;
            var worn = Repair.MostWorn(c, s);
            if (worn == null || worn.Durability >= worn.Max) return tip;
            string hero = HeroNames.Short(c, s, worn.Hero.ClassId);
            int pct = (int)System.Math.Round(worn.Fraction * 100);
            return new CampTip
            {
                Station = tip.Station, Title = tip.Title, Target = worn.RowName,
                Text = c.Ui("camptip/blacksmith/worn", ("hero", hero), ("item", worn.Item.Name), ("pct", pct)),
            };
        }

        /// <summary>A table tip with its Prose title and sentence (GG-T3330).</summary>
        public static CampTip Worded(ContentDb c, CampTip tip) => tip == null ? null : new CampTip
        {
            Station = tip.Station, Target = tip.Target,
            Title = c.Ui("camptip/" + tip.Station + "/title"), Text = c.Ui("camptip/" + tip.Station + "/text"),
        };

        /// <summary>"a and b and c", the joiner from Prose.</summary>
        private static string And(ContentDb c, IEnumerable<string> parts) =>
            parts.Aggregate((a, b) => c.Ui("camptip/and", ("a", a), ("b", b)));

        /// <summary>"2 more Leather": what is still short for a recipe.</summary>
        private static string More(ContentDb c, int n, string what) => c.Ui("camptip/more", ("n", n), ("item", what));

        /// <summary>The Alchemist's tip (GG-T176, §25.0.5) walks the first brew: with a bottle recipe brewable now
        /// (<see cref="Brewing.FirstBrew"/>, which his screen preselects) it names the potion and what goes in, says what
        /// buying it would cost, and points at Brew; with only the bottle missing it sends the player to the Merchant.</summary>
        private static CampTip ResolveAlchemist(ContentDb c, SaveData s, CampTip tip)
        {
            var r = Brewing.FirstBrew(c, s);
            var result = r != null ? c.TryItem(r.Result) : null;
            if (result == null) return tip;
            string loot = And(c, r.Inputs.Where(i => i.Item != ContentLoader.EmptyBottle)
                .Select(i => (i.Count > 1 ? i.Count + " " : "") + (c.ItemName(i.Item))));
            bool ready = Crafting.CanAffordNow(s, r);
            return new CampTip
            {
                Station = tip.Station, Title = tip.Title,
                Target = ready ? CraftButton : RecipeRowPrefix + r.Id,
                Text = ready
                    ? c.Ui("camptip/alchemist/ready", ("loot", loot), ("result", result.Name), ("gold", Brewing.BuyCost(c, r)))
                    : c.Ui("camptip/alchemist/no-bottle", ("loot", loot), ("result", result.Name)),
            };
        }

        /// <summary>The Forge tab's tip (GG-T177, §25.0.6) walks the first forge: the starter weapon <see cref="Forging.First"/>
        /// picks (the Forge preselects it), what goes in, and the hero it suits, who equips it on forging. With materials
        /// still to find it rings the recipe row and says what to bring back.</summary>
        private static CampTip ResolveForge(ContentDb c, SaveData s, CampTip tip)
        {
            var plan = Forging.First(c, s);
            if (plan == null) return tip;
            string Say(System.Func<string, string> line) => HeroNames.Say(c, s, plan.Hero.ClassId, line);
            string Name(ItemCount i) => c.ItemName(i.Item);
            if (plan.Ready)
            {
                string loot = And(c, plan.Recipe.Inputs.Select(i => (i.Count > 1 ? i.Count + " " : "") + Name(i)));
                return new CampTip
                {
                    Station = tip.Station, Title = tip.Title, Target = CraftButton,
                    Text = Say(hero => c.Ui("camptip/blacksmith-forge/ready", ("loot", loot), ("weapon", plan.Weapon.Name), ("hero", hero))),
                };
            }
            string missing = And(c, plan.Recipe.Inputs.Where(i => s.Count(i.Item) < i.Count)
                .Select(i => More(c, i.Count - s.Count(i.Item), Name(i))));
            return new CampTip
            {
                Station = tip.Station, Title = tip.Title, Target = RecipeRowPrefix + plan.Recipe.Id,
                Text = Say(hero => c.Ui("camptip/blacksmith-forge/short", ("weapon", plan.Weapon.Name), ("hero", hero), ("missing", missing))),
            };
        }

        /// <summary>The Forge's armor tip (GG-T178, §25.0.7), shown once the first weapon is made: it walks the first armor
        /// piece <see cref="Forging.FirstArmor"/> picks (the Forge preselects it), its set, what goes in and the hero who
        /// wears it on forging, ringing Craft; with materials or gold still short it rings the recipe row and says what's
        /// missing.</summary>
        private static CampTip ResolveArmor(ContentDb c, SaveData s, CampTip tip)
        {
            var plan = Forging.FirstArmor(c, s);
            if (plan == null) return tip;
            string Say(System.Func<string, string> line) => HeroNames.Say(c, s, plan.Hero.ClassId, line);
            string set = c.TryArmorSetOf(plan.Weapon.Id)?.Name;
            string piece = set != null && !plan.Weapon.Name.StartsWith(set) ? c.Ui("camptip/piece-of-set", ("piece", plan.Weapon.Name), ("set", set)) : plan.Weapon.Name;
            string Name(ItemCount i) => c.ItemName(i.Item);
            if (plan.Ready)
            {
                string loot = And(c, plan.Recipe.Inputs.Select(i => (i.Count > 1 ? i.Count + " " : "") + Name(i)));
                return new CampTip
                {
                    Station = tip.Station, Title = tip.Title, Target = CraftButton,
                    Text = Say(hero => c.Ui("camptip/blacksmith-armor/ready", ("loot", loot), ("piece", piece), ("hero", hero))),
                };
            }
            var short1 = plan.Recipe.Inputs.Where(i => s.Count(i.Item) < i.Count)
                .Select(i => More(c, i.Count - s.Count(i.Item), Name(i))).ToList();
            if (s.Gold < plan.Recipe.Gold) short1.Add(c.Ui("camptip/more-gold", ("n", plan.Recipe.Gold - s.Gold)));
            return new CampTip
            {
                Station = tip.Station, Title = tip.Title, Target = RecipeRowPrefix + plan.Recipe.Id,
                Text = Say(hero => c.Ui("camptip/blacksmith-armor/short", ("piece", piece), ("hero", hero), ("missing", And(c, short1)))),
            };
        }

        /// <summary>The Enchantress's tip (GG-T179, §25.0.8) walks the first armor enchant: the piece and enchant
        /// <see cref="ArmorEnchanting.First"/> picks (her Armor tab preselects both), the passive it grants and what goes
        /// in, ringing Enchant; with materials still to find it rings the enchant row and says what to bring back.</summary>
        private static CampTip ResolveEnchantress(ContentDb c, SaveData s, CampTip tip)
        {
            var plan = ArmorEnchanting.First(c, s);
            if (plan == null) return tip;
            string Say(System.Func<string, string> line) => HeroNames.Say(c, s, plan.Target.Hero.ClassId, line);
            string passive = c.TryAbility(plan.Enchant.Passive)?.Name ?? plan.Enchant.Name;
            string Name(ItemCount i) => c.ItemName(i.Item);
            if (plan.Ready)
            {
                string loot = And(c, plan.Enchant.Inputs.Select(i => (i.Count > 1 ? i.Count + " " : "") + Name(i)));
                return new CampTip
                {
                    Station = tip.Station, Title = tip.Title, Target = CraftButton,
                    Text = Say(hero => c.Ui("camptip/enchantress/ready", ("loot", loot), ("enchant", plan.Enchant.Name), ("hero", hero), ("item", plan.Target.Item.Name), ("passive", passive))),
                };
            }
            string missing = And(c, plan.Enchant.Inputs.Where(i => s.Count(i.Item) < i.Count)
                .Select(i => More(c, i.Count - s.Count(i.Item), Name(i))));
            return new CampTip
            {
                Station = tip.Station, Title = tip.Title, Target = ArmorEnchanting.EnchantRowPrefix + plan.Enchant.Id,
                Text = Say(hero => c.Ui("camptip/enchantress/short", ("enchant", plan.Enchant.Name), ("hero", hero), ("item", plan.Target.Item.Name), ("passive", passive), ("missing", missing))),
            };
        }

        /// <summary>The Learn screen's tip (GG-T180, §25.0.9), shown once the first armor enchant is bound: it introduces
        /// training and walks the guided first skill <see cref="Training.First"/> picks (the Abilities screen opens on Learn
        /// with it at the top) — the hero, the skill, that it's free and lands on the battle bar — ringing its Learn button.</summary>
        private static CampTip ResolveTraining(ContentDb c, SaveData s, CampTip tip)
        {
            var plan = Training.First(c, s);
            if (plan == null) return tip;
            string Say(System.Func<string, string> line) => HeroNames.Say(c, s, plan.Hero.ClassId, line);
            return new CampTip
            {
                Station = tip.Station, Title = tip.Title, Target = CraftButton,
                Text = Say(hero => c.Ui(plan.Slot >= 0 ? "camptip/abilities-learn/first-slot" : "camptip/abilities-learn/first", ("hero", hero), ("skill", plan.Skill.Name), ("slot", plan.Slot + 1))),
            };
        }

        /// <summary>The Equip tab's station and its Auto-equip best button (GG-T2061).</summary>
        public const string AutoEquipTipStation = "equip", AutoEquipButton = "equip-auto-best";

        /// <summary>Recipe stations' Brew/Craft button and recipe-row name prefix.</summary>
        public const string CraftButton = "craft", RecipeRowPrefix = "recipe-";
        /// <summary>GG-T2458: the Enchant screen's Weapons tab tip station.</summary>
        public const string EnchantWeaponsTipStation = "enchantress-weapons";

        public static void MarkSeen(SaveData s, string station) { if (s != null && station != null) s.SeenCampTips.Add(station); }

        /// <summary>Settings › How to play › Replay camp tips.</summary>
        public static void ResetAll(SaveData s) => s?.SeenCampTips.Clear();
    }
}
