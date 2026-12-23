using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Core;

namespace Convergence.Meta
{
    /// <summary>
    /// Which learned passives a hero fights with (§25.6.4, GG-T301). A hero's class-kit passives (<see cref="ClassDef.Abilities"/>)
    /// are innate and always on. Every other Passive/Reactive in <see cref="HeroSave.Known"/> — skill-tree grants and Tomes —
    /// is learned, and only <see cref="Slots"/> of them are on at once: 2, a 3rd at level 10, a 4th at level 20. Until the
    /// player picks (<see cref="HeroSave.PassivesChosen"/>) the first learned ones are on, in the order learned; after that
    /// <see cref="HeroSave.ActivePassives"/> is the list. Meta-only passives (the proficiencies, no trigger) aren't counted.
    /// </summary>
    public static class PassiveLoadout
    {
        public const int BaseSlots = 2;
        public static readonly int[] SlotLevels = { 10, 20 };

        public static int Slots(HeroSave h)
        {
            int lvl = Progression.Level(h), n = BaseSlots;
            foreach (var at in SlotLevels) if (lvl >= at) n++;
            return n;
        }

        /// <summary>The level the next learned-passive slot opens at, or 0 when every slot is open.</summary>
        public static int NextSlotLevel(HeroSave h)
        {
            int lvl = Progression.Level(h);
            foreach (var at in SlotLevels) if (lvl < at) return at;
            return 0;
        }

        /// <summary>Class-kit passives: always on, never take a slot.</summary>
        public static List<AbilityDef> Innate(ContentDb c, HeroSave h) =>
            (c.TryClass(h.ClassId)?.Abilities ?? new List<string>()).Select(c.TryAbility).Where(RewardCatalog.Teachable).Distinct().ToList();

        public static bool IsInnate(ContentDb c, HeroSave h, string abilityId) =>
            c.TryClass(h.ClassId)?.Abilities?.Any(id => IdMatch.Same(id, abilityId)) == true;

        /// <summary>Learned battle passives, in the order the hero learned them.</summary>
        public static List<AbilityDef> Learned(ContentDb c, HeroSave h) =>
            h.Known.Where(id => !IsInnate(c, h, id)).Select(c.TryAbility).Where(RewardCatalog.Teachable).Distinct().ToList();

        /// <summary>The learned passives that fight, at most <see cref="Slots"/>.</summary>
        public static List<string> Active(ContentDb c, HeroSave h)
        {
            var learned = Learned(c, h).Select(a => a.Id).ToList();
            var on = h.PassivesChosen ? learned.Where(id => h.ActivePassives != null && h.ActivePassives.Contains(id)) : learned;
            return on.Take(Slots(h)).ToList();
        }

        public static bool IsActive(ContentDb c, HeroSave h, string abilityId) => Active(c, h).Contains(abilityId);

        /// <summary>Switches a learned passive on or off. Switching one on with every slot full fails (turn one off first).</summary>
        public static Result Toggle(ContentDb c, HeroSave h, string abilityId)
        {
            var a = c.TryAbility(abilityId);
            if (h == null || a == null || !Learned(c, h).Contains(a)) return Result.Fail(c.Ui("result/not-a-learned-passive"));
            var on = Active(c, h);
            h.PassivesChosen = true;
            h.ActivePassives = on;
            if (on.Contains(a.Id)) { on.Remove(a.Id); return Result.Success(c.Ui("result/passive-off", ("name", a.Name))); }
            if (on.Count >= Slots(h))
            {
                int next = NextSlotLevel(h);
                return Result.Fail(next > 0 ? c.Ui("result/passive-slots-full-next", ("n", Slots(h)), ("level", next)) : c.Ui("result/passive-slots-full", ("n", Slots(h))));
            }
            on.Add(a.Id);
            return Result.Success(c.Ui("result/passive-on", ("name", a.Name)));
        }

        /// <summary>A newly learned passive goes straight on when a slot is free (the automatic order already does this).</summary>
        public static void OnLearned(ContentDb c, HeroSave h, string abilityId)
        {
            if (h == null || !h.PassivesChosen || !RewardCatalog.Teachable(c.TryAbility(abilityId)) || IsInnate(c, h, abilityId)) return;
            if (h.ActivePassives == null) h.ActivePassives = new List<string>();
            if (!h.ActivePassives.Contains(abilityId) && Active(c, h).Count < Slots(h)) h.ActivePassives.Add(abilityId);
        }
    }

    /// <summary>Reading a Tome (§25.6.4, GG-T301): the hero learns its Passive/Reactive (or, GG-T2074, its Spell) and the Tome is used up.</summary>
    public static class Tomes
    {
        /// <summary>Why <paramref name="heroId"/> can't learn this Tome, or null when it can.</summary>
        public static string WhyNot(ContentDb c, SaveData s, string itemId, string heroId)
        {
            var item = c.TryItem(itemId);
            var a = RewardCatalog.TaughtBy(c, item);
            if (a == null) return c.Ui("tome/why/not-a-tome");
            var h = s.Hero(heroId);
            var cls = c.TryClass(heroId);
            if (h == null || cls == null) return c.Ui("tome/why/no-such-hero");
            if (h.Domesticated) return c.Ui("tome/why/tamed-cant-read"); // GG-T303
            // A kit passive is innate; a kit Spell or Skill is only one the class may learn (RewardCatalog.AllowedFor reads the
            // same list), so it is known once the hero has learned it.
            bool knows = a.Kind == AbilityKind.Spell || a.Kind == AbilityKind.Skill
                ? h.Known.Contains(a.Id)
                : PassiveLoadout.IsInnate(c, h, a.Id) || h.Known.Contains(a.Id);
            if (knows) return c.Ui("tome/why/already-knows");
            if (!RewardCatalog.AllowedFor(a, cls)) return a.Kind == AbilityKind.Spell ? c.Ui("tome/why/cant-cast", ("class", cls.Name), ("name", a.Name))
                : c.Ui("tome/why/only-for", ("classes", string.Join("/", a.LearnableBy)));
            return null;
        }

        public static Result Teach(ContentDb c, SaveData s, string itemId, string heroId)
        {
            if (s.Count(itemId) <= 0) return Result.Fail(c.Ui("result/you-dont-have-that-tome"));
            var why = WhyNot(c, s, itemId, heroId);
            if (why != null) return Result.Fail(why);
            var a = RewardCatalog.TaughtBy(c, c.TryItem(itemId));
            var h = s.Hero(heroId);
            s.AddItem(itemId, -1);
            h.Known.Add(a.Id);
            Codex.Unlock(s, CodexKinds.Ability, a.Id); // GG-T929
            PassiveLoadout.OnLearned(c, h, a.Id);
            string hero = HeroNames.Short(c, s, heroId);
            bool on = !RewardCatalog.Teachable(a) || PassiveLoadout.IsActive(c, h, a.Id);
            return Result.Success(c.Ui(on ? "result/hero-learned" : "result/hero-learned-off", ("hero", hero), ("name", a.Name)));
        }

        /// <summary>The heroes a Tome could teach right now, party first.</summary>
        public static List<HeroSave> Candidates(ContentDb c, SaveData s, string itemId) =>
            s.Roster.OrderByDescending(h => s.Party.Contains(h.ClassId)).Where(h => WhyNot(c, s, itemId, h.ClassId) == null).ToList();

        /// <summary>The bots' camp (CampRoutine): read every Tome in the bag to the first party hero with a free passive slot.</summary>
        public static List<Result> AutoTeach(ContentDb c, SaveData s)
        {
            var done = new List<Result>();
            foreach (var id in s.Inventory.Where(kv => kv.Value > 0).Select(kv => kv.Key).ToList())
            {
                var a = RewardCatalog.TaughtBy(c, c.TryItem(id));
                if (a == null) continue;
                while (s.Count(id) > 0)
                {
                    var h = Candidates(c, s, id).FirstOrDefault(x => s.Party.Contains(x.ClassId) && (!RewardCatalog.Teachable(a) || PassiveLoadout.Active(c, x).Count < PassiveLoadout.Slots(x)));
                    if (h == null) break;
                    done.Add(Teach(c, s, id, h.ClassId));
                }
            }
            return done;
        }
    }

    /// <summary>
    /// Random chests (§25.6.4, GG-T301): a Chest is an item that drops from enemy drop tables like any loot (so the
    /// difficulty dial's drop multiplier scales it), and opening it rolls its own droptables.json row: every entry rolls
    /// its chance, coins roll CoinsMin..CoinsMax, and a chest never opens empty (nothing rolled = its likeliest entry).
    /// Seeded by <see cref="SaveData.ChestsOpened"/>, so a save replays its chests identically.
    /// </summary>
    public static class Chests
    {
        public sealed class Haul
        {
            public int Gold;
            public readonly Dictionary<string, int> Items = new Dictionary<string, int>();
            /// <summary>GG-T2859: XP points the chest held for each party hero (<see cref="Convergence.Core.Rules.Formulas.ChestSkillFindChance"/>;
            /// GG-T3638: was a skill point; GG-T3640: each hero's XP from its own level); 0 for none.</summary>
            public int FindPoints;
        }

        public static Haul Roll(ContentDb c, DropTableDef t, Rng rng)
        {
            var haul = new Haul();
            if (t == null) return haul;
            void Add(string id, int n) { haul.Items.TryGetValue(id, out var v); haul.Items[id] = v + n; }
            foreach (var e in t.Entries)
                if (rng.Chance(e.Chance)) Add(e.Item, rng.Range(e.Min, e.Max + 1));
            if (haul.Items.Count == 0 && t.Entries.Count > 0)
            {
                var best = t.Entries.OrderByDescending(e => e.Chance).First();
                Add(best.Item, best.Min);
            }
            if (t.CoinsMax > 0) haul.Gold = rng.Range(t.CoinsMin, t.CoinsMax + 1);
            return haul;
        }

        /// <summary>Opens one chest from the bag: its haul goes into the save (stack caps auto-sell like battle loot).</summary>
        public static Result Open(ContentDb c, SaveData s, string itemId, out Haul haul)
        {
            haul = null;
            var item = c.TryItem(itemId);
            if (item == null || item.Type != ItemType.Chest || !c.DropTables.TryGetValue(item.OpensTable ?? "", out var table)) return Result.Fail(c.Ui("result/cant-be-opened"));
            if (s.Count(itemId) <= 0) return Result.Fail(c.Ui("result/you-dont-have-one"));
            s.AddItem(itemId, -1);
            var rng = SaveSeeds.Roll(s.ChestsOpened, SaveSeeds.Prime10K, itemId, ignoreCase: false);
            s.ChestsOpened++;
            haul = Roll(c, table, rng);
            // GG-T2859 (GG-T2829 c): a rare XP find, rolled after the haul on the same seeded stream so the haul is unchanged.
            if (rng.Chance(Convergence.Core.Rules.Formulas.ChestSkillFindChance))
            {
                haul.FindPoints = Convergence.Core.Rules.Formulas.FoundPoints;
                foreach (var hid in s.Party)
                    if (s.Hero(hid) is HeroSave h)
                    {
                        int xp = Convergence.Core.Rules.Formulas.XpForPoints(Progression.Level(h), haul.FindPoints);
                        BalanceLog.GrantXp(c, s, h, xp, xp, "find", itemId);
                    }
            }
            s.Gold += haul.Gold;
            BalanceLog.GoldEarned(c, s, haul.Gold, "passive", itemId);
            var rep = new BattleReport();
            BattleFactory.GrantItems(c, s, rep, haul.Items);
            var names = haul.Items.Select(kv => (c.ItemName(kv.Key)) + (kv.Value > 1 ? $" ×{kv.Value}" : "")).ToList();
            if (haul.Gold > 0) names.Insert(0, $"{haul.Gold} G");
            if (haul.FindPoints > 0) names.Add("a find: " + c.Ui("results/skill-find-value", ("n", haul.FindPoints)));
            return Result.Success(c.Ui("result/opened", ("name", item.Name), ("list", string.Join(", ", names))));
        }

        /// <summary>The bots' camp (CampRoutine): open every chest in the bag.</summary>
        public static List<Result> OpenAll(ContentDb c, SaveData s)
        {
            var done = new List<Result>();
            foreach (var id in s.Inventory.Where(kv => kv.Value > 0 && c.TryItem(kv.Key)?.Type == ItemType.Chest).Select(kv => kv.Key).ToList())
                while (s.Count(id) > 0) { var r = Open(c, s, id, out _); done.Add(r); if (!r.Ok) break; }
            return done;
        }
    }

    /// <summary>Campaign milestones (§25.6.4, GG-T301): a theme's <see cref="ThemeDef.MilestoneReward"/> is paid once, the
    /// first time its last stage is won.</summary>
    public static class Milestones
    {
        /// <summary>Pays the milestone a victory on <paramref name="stageId"/> earns, into <paramref name="rep"/>; returns the theme or null.</summary>
        public static ThemeDef Pay(ContentDb c, SaveData s, BattleReport rep, string stageId)
        {
            var t = c.ThemeOf(stageId);
            if (t == null || t.MilestoneReward == null || t.Stages.Count == 0) return null;
            if (!IdMatch.Same(t.Stages[t.Stages.Count - 1], stageId)) return null;
            if (s.Milestones == null) s.Milestones = new HashSet<string>();
            if (!s.Milestones.Add(t.Id)) return null;
            var paid = new BattleReport();
            BattleFactory.GrantOne(c, s, paid, t.MilestoneReward);
            rep.Merge(paid);
            rep.Milestone = t.Name;
            rep.MilestoneItem = t.MilestoneReward;
            return t;
        }
    }
}
