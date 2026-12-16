using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>Where a Camp destination sits on the hub (GG-T1346, docs/design/hub-navigation): the two pillars, the Camp
    /// tiles that open a screen directly, the Craft and Journal group menus, and the System rows.</summary>
    public enum CampGroup { Campaign, Crucible, Heroes, Summon, Shop, Craft, Journal, System }

    /// <summary>One Camp destination: what the row or tile reads, whether it opens, why not, and what waits there.</summary>
    public sealed class CampDestination
    {
        /// <summary>Stable id, the hub-navigation design's screen id ("blacksmith", "codex", "quit").</summary>
        public string Id;
        public string Label;
        public CampGroup Group;
        /// <summary>False: shown dimmed with <see cref="Hint"/> and not tappable.</summary>
        public bool Open;
        /// <summary>Why a closed destination is closed (e.g. "Joins after The Tithe Moors III").</summary>
        public string Hint = "";
        /// <summary>GG-T2746: shut only because the caravan is on the road (<see cref="TravelRules.OnTheRoad"/>); a camp or
        /// settlement rest opens it, and <see cref="Hint"/> says to make camp.</summary>
        public bool WaitsForCamp;
        /// <summary>The row's value text ("3 new", "2 pts", "Stage 4"), empty when there's nothing to say.</summary>
        public string Value = "";
        /// <summary>Something is waiting there (skill points, a bounty to collect, a quest to hand in, unread Codex pages):
        /// the tile or group carries a badge.</summary>
        public bool Badge;
        /// <summary>The keeper whose face leads the row (a <see cref="CampNpcs"/> id), or null.</summary>
        public string Npc;
    }

    /// <summary>
    /// The Camp hub's destinations as one list (GG-T1346), lifted out of HubScreen.Build's inline rows so the hub root,
    /// its group menus and the tests read the same open/locked state, unlock hints and badges. Engine-free: the App
    /// layer maps <see cref="CampDestination.Id"/> to a screen and an icon. Release-scope switches that are off
    /// (<see cref="Features"/>) leave their destination out; everything else is listed, open or locked, in hub order.
    /// </summary>
    public static class CampMenu
    {
        public const string Campaign = "campaign", Crucible = "crucible", Heroes = "heroes", Items = "items", Inn = "inn",
            Respec = "respec", Summon = "summon", Mercenaries = "mercenaries", Shop = "shop", Diamonds = "diamonds",
            Blacksmith = "blacksmith", Alchemist = "alchemist", Enchantress = "enchantress", Aetherist = "aetherist",
            Caravan = "caravan", Talk = "talk", Quests = "quests", Bounties = "bounties", Bestiary = "bestiary",
            Codex = "codex", Settings = "settings", NewGamePlus = "newgameplus", Quit = "quit";

        /// <summary>GG-T1786: the Rest row's value: "Set up camp" on the road, else the Food on hand, and "no meal" when it
        /// can't feed the party tonight (rest still heals).</summary>
        public static string RestValue(ContentDb c, SaveData s)
        {
            if (TravelRules.OnTheRoad(s)) return c.Ui("camp/value/set-up-camp");
            int food = s.Food;
            bool fed = s.AteMeal || food >= Convergence.Core.World.CampRest.MealCost(s.Party.Count);
            string have = c.Ui("camp/value/food", ("n", food));
            return fed ? have : have + " · " + c.Ui("camp/value/no-meal");
        }

        public static List<CampDestination> Build(ContentDb c, SaveData s, SettingsSave settings)
        {
            var list = new List<CampDestination>();
            CampDestination Add(string id, string label, CampGroup group, bool open = true, string hint = "", string value = "", bool badge = false, string npc = null)
            {
                var d = new CampDestination { Id = id, Label = label, Group = group, Open = open, Hint = open ? "" : hint ?? "", Value = value ?? "", Badge = open && badge, Npc = npc };
                list.Add(d);
                return d;
            }
            // GG-T2746 (§34.3.1): vendors and crafting wait for camp; a keeper who has joined waits for camp on the road.
            bool road = TravelRules.OnTheRoad(s);
            void Keeper(string id, string label, CampGroup group, string npc, bool campOnly = false)
            {
                bool joined = CampUnlocks.NpcOpen(s, npc);
                if (joined && campOnly && road) Add(id, label, group, false, c.Ui("camp/hint/make-camp"), npc: npc).WaitsForCamp = true;
                else Add(id, label, group, joined, CampUnlocks.JoinHint(c, npc), npc: npc);
            }

            Add(Campaign, c.Ui("camp/tile/journey"), CampGroup.Campaign, value: c.Ui("camp/value/stage", ("n", Math.Min(s.HighestClearedStage + 2, c.CampaignStages().Count))));
            if (Features.Crucible)
            {
                if (CampUnlocks.CrucibleOpen(s))
                {
                    bool canLaunch = Convergence.Meta.Crucible.CanLaunch(c, s, out var why);
                    Add(Crucible, c.Ui("camp/tile/crucible"), CampGroup.Crucible, canLaunch, why, canLaunch ? CrucibleRecord(c, s, TurnModeSetting.Resolve(s, settings)) : "");
                }
                else Add(Crucible, c.Ui("camp/tile/crucible"), CampGroup.Crucible, false, CampUnlocks.StationHint(c, CampUnlocks.Crucible));
            }

            int partyPoints = s.Party.Select(s.Hero).Where(h => h != null).Sum(h => h.SkillPoints);
            bool training = Training.Step(s);
            string heroesValue = training ? c.Ui("camp/value/train") : NextAbility.ReadyInParty(c, s) ? c.Ui("camp/value/ability-ready") : partyPoints > 0 ? c.Ui("camp/value/points", ("n", partyPoints)) : "";
            Add(Heroes, c.Ui("camp/tile/heroes"), CampGroup.Heroes, value: heroesValue, badge: training || partyPoints > 0);
            if (CampUnlocks.NpcOpen(s, CampNpcs.Innkeeper))
            {
                // GG-T1786: the Inn row is camp rest (CampRestService), free: the party eats a meal from Food if it can and
                // sleeps to morning. On the road it reads "Set up camp" (resting makes camp first); the respec waits for camp.
                bool camped = !TravelRules.OnTheRoad(s);
                bool hurt = s.Roster.Any(h => Convergence.Meta.Inn.MissingHp(c, s, h) > 0);
                Add(Inn, c.Ui("camp/tile/rest"), CampGroup.Heroes, value: RestValue(c, s), badge: hurt, npc: CampNpcs.Innkeeper);
                if (Features.InnRespecRow && camped) Add(Respec, c.Ui("camp/tile/respec"), CampGroup.Heroes, npc: CampNpcs.Innkeeper);
            }
            else Keeper(Inn, c.Ui("camp/tile/inn"), CampGroup.Heroes, CampNpcs.Innkeeper);

            Add(Summon, c.Ui("camp/tile/summon-circle"), CampGroup.Summon, CampUnlocks.SummonOpen(s), CampUnlocks.StationHint(c, CampUnlocks.Summon));

            Keeper(Shop, c.Ui("vendor/merchant/name"), CampGroup.Shop, CampNpcs.Merchant, true);
            if (Features.DiamondStore)
                Add(Diamonds, ShardText.Store, CampGroup.Shop, CampUnlocks.DiamondStoreOpen(s), CampUnlocks.StationHint(c, CampUnlocks.Summon),
                    $"{Count(DiamondExchange.Have(s))} {ShardText.Plural}");

            Add(Items, c.Ui("camp/tile/items"), CampGroup.Craft);
            Keeper(Blacksmith, c.Ui("vendor/blacksmith/name"), CampGroup.Craft, CampNpcs.Blacksmith, true);
            Keeper(Alchemist, c.Ui("vendor/alchemist/name"), CampGroup.Craft, CampNpcs.Alchemist, true);
            Keeper(Aetherist, c.Ui("vendor/aetherist/name"), CampGroup.Craft, CampNpcs.Aetherist, true);
            if (Features.Enchanter) Keeper(Enchantress, c.Ui("vendor/enchantress/name"), CampGroup.Craft, CampNpcs.Enchantress, true);
            if (Features.Caravan)
            {
                int levels = c.Caravan.Keys.Sum(k => CaravanUpgrades.Level(s, k));
                bool built = CampUnlocks.CaravanOpen(s);
                Add(Caravan, c.Ui("camp/tile/caravan"), CampGroup.Craft, built && !road, built ? c.Ui("camp/hint/make-camp") : CampUnlocks.StationHint(c, CampUnlocks.Caravan), levels > 0 ? c.Ui("camp/value/upgrades", ("n", levels)) : "")
                    .WaitsForCamp = built && road;
            }

            if (c.QuestOrder.Any(q => Convergence.Meta.Quests.State(c, s, q) != QuestState.Locked))
            {
                int ready = Convergence.Meta.Quests.ReadyCount(c, s);
                Add(Quests, c.Ui("camp/tile/quests"), CampGroup.Journal, value: ready > 0 ? c.Ui("camp/value/to-hand-in", ("n", ready)) : c.Ui("camp/value/under-way", ("n", s.Quests.Active.Count)), badge: ready > 0);
            }
            if (Features.Bounties)
                Add(Bounties, c.Ui("camp/tile/bounties"), CampGroup.Journal, CampUnlocks.BountiesOpen(s), CampUnlocks.StationHint(c, CampUnlocks.Bounties),
                    s.Bounty.Slain.Count > 0 ? c.Ui("camp/value/to-collect", ("n", s.Bounty.Slain.Count)) : s.Bounty.Taken.Count > 0 ? c.Ui("camp/value/hunting", ("n", s.Bounty.Taken.Count)) : "", s.Bounty.Slain.Count > 0);
            Add(Mercenaries, c.Ui("camp/tile/mercenaries"), CampGroup.Summon, Convergence.Meta.Mercenaries.Open(s), CampUnlocks.StationHint(c, CampUnlocks.Bounties),
                s.Mercenaries.Contracts.Count > 0 ? c.Ui("camp/value/hired", ("n", s.Mercenaries.Contracts.Count)) : "");
            int newTalks = DialogueRunner.NewTalkCount(c, s);
            Add(Talk, c.Ui("camp/tile/talk"), CampGroup.Journal, value: newTalks > 0 ? c.Ui("camp/value/new", ("n", newTalks)) : "", badge: newTalks > 0);
            int codexNew = Convergence.Meta.Codex.UnreadCount(c, s);
            Add(Codex, c.Ui("camp/tile/codex"), CampGroup.Journal, value: codexNew > 0 ? c.Ui("camp/value/new", ("n", codexNew)) : "", badge: codexNew > 0);
            Add(Bestiary, c.Ui("camp/tile/bestiary"), CampGroup.Journal);

            Add(Settings, c.Ui("camp/tile/settings"), CampGroup.System);
            if (Progression.CanStartNewGamePlus(c, s)) Add(NewGamePlus, c.Ui("camp/tile/new-game-plus", ("n", s.NewGamePlus + 1)), CampGroup.System);
            Add(Quit, c.Ui("camp/tile/quit"), CampGroup.System);
            DemoGate.Apply(c, list); // GG-T2920: the demo shuts the rows its running segment does not open
            return list;
        }

        /// <summary>The destinations in <paramref name="group"/>, in hub order.</summary>
        public static List<CampDestination> In(IEnumerable<CampDestination> menu, CampGroup group) => menu.Where(d => d.Group == group).ToList();

        /// <summary>A group's tile: open if any destination in it is open, else dimmed with its first hint; badged if any
        /// open destination is.</summary>
        public static bool GroupOpen(IEnumerable<CampDestination> menu, CampGroup group) => menu.Any(d => d.Group == group && d.Open);
        public static string GroupHint(IEnumerable<CampDestination> menu, CampGroup group) =>
            GroupOpen(menu, group) ? "" : menu.FirstOrDefault(d => d.Group == group && !string.IsNullOrEmpty(d.Hint))?.Hint ?? "";
        public static bool GroupBadge(IEnumerable<CampDestination> menu, CampGroup group) => menu.Any(d => d.Group == group && d.Badge);

        /// <summary>The Crucible row's record: "Endless waves" before the first run, then "Best: 12 waves" for this turn mode.</summary>
        public static string CrucibleRecord(ContentDb c, SaveData s, Convergence.Core.Battle.TurnMode mode)
        {
            if (s.Crucible == null || s.Crucible.Runs == 0) return c.Ui("camp/value/endless");
            int best = s.Crucible.BestFor(mode);
            return c.Ui(best == 1 ? "camp/value/best-one" : "camp/value/best", ("n", best));
        }

        private static string Count(int n) => n.ToString("N0", CultureInfo.InvariantCulture);
    }
}
