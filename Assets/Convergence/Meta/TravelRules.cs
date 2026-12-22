using System;
using Convergence.Core;
using Convergence.Core.Content;
using Convergence.Core.World;

namespace Convergence.Meta
{
    /// <summary>GG-T1785 (BIBLE §28, GG-T1705): travel replaces expeditions. The caravan is on the road whenever it is not
    /// camped (<see cref="SaveData.Camped"/>); launching a battle from camp sets out. A win on the road carries the party
    /// mana pool's points into the next battle and wounds stay; a loss falls back to camp with no mana. Camp rest (<see cref="CampRestService"/>)
    /// heals the whole roster for free, and the Medic Wagon (<see cref="MedicWagon"/>) patches wounds after each win (GG-T2058).
    /// Wired in GG-T1790: BattleFactory.Build/Commit, the Inn (camp rest) and the launcher; GG-T1786 retired the Expeditions
    /// shim and moved the App (Adventure list, results, Camp's Rest row, respec and Crucible gates) onto these. Travel has
    /// no fixed end, so no completion bonus; the Strongbox upgrade that raised one is retired (GG-T3157).</summary>
    public static class TravelRules
    {
        public static bool OnTheRoad(SaveData s) => s != null && !s.Camped;

        /// <summary>A battle launched from camp sets out: the caravan is on the road from then on.</summary>
        public static void SetOut(SaveData s)
        {
            if (s == null || !s.Camped) return;
            s.Camped = false;
            s.CarriedAbilityCurrency = 0;
        }

        /// <summary>Makes camp: off the road, nothing carried.</summary>
        public static void MakeCamp(SaveData s)
        {
            if (s == null) return;
            s.Camped = true;
            s.CarriedAbilityCurrency = 0;
        }

        /// <summary>GG-T2675 (§34.4): makes camp on a region's list after content entry <paramref name="entry"/> (the one the
        /// party stands on; -1 = the region's start): off the road, and a Camping entry placed there
        /// (<see cref="Checkpoints.Place"/>) unless one already is. Returns whether a new camp was placed. The kit and the
        /// rest are <see cref="Checkpoints.MakeCamp"/>'s.</summary>
        public static bool MakeCamp(ContentDb c, SaveData s, string regionId, int entry)
        {
            if (s == null) return false;
            MakeCamp(s);
            return Checkpoints.Place(c, s, regionId, entry);
        }

        /// <summary>Points of mana the next battle starts with: the party pool the last win on the road ended with (§3.1.0);
        /// none at camp.</summary>
        public static int StartAbilityCurrency(SaveData s) => OnTheRoad(s) ? Math.Max(0, s.CarriedAbilityCurrency) : 0;

        /// <summary>After a battle (wounds are already written by the commit): a win has the Medic Wagon patch the party,
        /// camped or not (GG-T2058). GG-T2617 (§34.3.2): nothing here heals to full; wounds carry from stage to stage until a
        /// camp or settlement rest (<see cref="Checkpoints"/>, <see cref="CampKits.MakeCamp"/>). On the road a
        /// win also carries the pool's <paramref name="abilityCurrencyLeft"/> points on, and any other ending falls back to camp with no
        /// mana. Returns the points now carried (0 at camp) and, through <paramref name="medicHealed"/>, the HP the wagon
        /// gave.</summary>
        public static int AfterBattle(ContentDb c, SaveData s, bool victory, int abilityCurrencyLeft, out int medicHealed)
        {
            medicHealed = victory ? MedicWagon.Patch(c, s) : 0;
            if (!OnTheRoad(s)) return 0;
            if (!victory)
            {
                MakeCamp(s);
                return 0;
            }
            s.CarriedAbilityCurrency = Math.Max(0, abilityCurrencyLeft);
            return s.CarriedAbilityCurrency;
        }
    }

    /// <summary>GG-T1785: the Medic Wagon's wagon medic patches up a share of each party hero's missing HP after every battle
    /// won, on the road or not (GG-T2058). The share is the upgrade level's Value, clamped to 0..1 (caravan.json "medic_wagon").
    /// GG-T2617 (§34.3.2): it is a partial patch, never a rest: it lifts no hero above <see cref="Ceiling"/> of max HP, so only
    /// a camp or settlement brings the party back to full.</summary>
    public static class MedicWagon
    {
        /// <summary>GG-T2617: the share of max HP the patch stops at. Half keeps the badly hurt in the fight without
        /// replacing camping; a hero already at or above it gets nothing.</summary>
        public const float Ceiling = 0.5f;

        public static float Share(ContentDb c, SaveData s) =>
            MathUtil.Clamp01(CaravanUpgrades.Value(c, s, CaravanUpgrades.MedicWagon));

        /// <summary>Heals each wounded, standing party hero by the share of their missing HP (rounded up), up to
        /// <see cref="Ceiling"/> of max HP; a full hero reads Hp 0, as everywhere in the save. Returns the total HP healed.</summary>
        public static int Patch(ContentDb c, SaveData s)
        {
            float share = Share(c, s);
            if (share <= 0f) return 0;
            int healed = 0;
            foreach (var id in s.Party)
            {
                var h = s.Hero(id);
                if (h == null || h.Hp <= 0) continue;
                int max = Progression.Preview(c, h).MaxHp;
                int missing = max - h.Hp;
                if (missing <= 0) { h.Hp = 0; continue; }
                int cap = Math.Min(max - 1, (int)Math.Floor(max * Ceiling));
                if (h.Hp >= cap) continue;
                int heal = Math.Min(cap - h.Hp, (int)Math.Ceiling(missing * share));
                healed += heal;
                h.Hp += heal;
            }
            return healed;
        }
    }

    /// <summary>GG-T1785: camp rest, which replaces the Inn's gold heal: the party eats the meal if Food allows
    /// (<see cref="CampRest.Eat"/>) and sleeps to morning (<see cref="CampRest.Sleep"/>); the whole roster wakes at full HP for
    /// free. GG-T2743 (owner rule 2026-12-09): camp rest never grants Well Rested (only a night at a settlement Inn does) and
    /// never touches true wounds. GG-T2350: the hamlet Inn rests the party
    /// without making camp, so a caravan on the road stays on it.</summary>
    public static class CampRestService
    {
        public sealed class Outcome
        {
            public bool Ate;
            public bool WellRested;
        }

        /// <summary>Points Well Rested adds to a battle's opening grant to the party mana pool (§3.1.0) while the party is
        /// Well Rested (<see cref="CampRestConfig.WellRestedAbilityCurrency"/>), else 0.</summary>
        public static int WellRestedAbilityCurrency(SaveData s, CampRestConfig config = null) =>
            s != null && s.WellRested > 0 ? Math.Max(0, (config ?? new CampRestConfig()).WellRestedAbilityCurrency) : 0;

        /// <summary>GG-T3721: what a battle's max HP is multiplied by while the party is Well Rested
        /// (1 + <see cref="CampRestConfig.WellRestedHpBonus"/>), else 1.</summary>
        public static float WellRestedHpScale(SaveData s, CampRestConfig config = null) =>
            s != null && s.WellRested > 0 ? 1f + Math.Max(0f, (config ?? new CampRestConfig()).WellRestedHpBonus) : 1f;

        /// <summary>GG-T2680 (§34.5.3): a stage was fought (any outcome) while Well Rested: one stage of it is spent. Returns
        /// the stages left (0 once it runs out, or when the party was not Well Rested).</summary>
        public static int AfterStage(SaveData s)
        {
            if (s == null || s.WellRested <= 0) return 0;
            s.WellRested--;
            return s.WellRested;
        }

        /// <summary>GG-T2771 (§34.5): a night at a settlement Inn (<see cref="CampRest.InnNight"/>): the clock runs to morning
        /// and the party is Well Rested for the next <see cref="CampRestConfig.WellRestedStages"/> stages (GG-T2680; a new night
        /// resets the count, never adds to it). <see cref="Checkpoints.Rest"/> runs it at a Settlement entry;
        /// camp rest (<see cref="Rest"/>) never does. Returns whether it was granted (false with no world).</summary>
        public static bool InnNight(SaveData s, WorldTimeConfig time = null, CampRestConfig config = null)
        {
            if (s == null) return false;
            var night = Night(s);
            var clock = Clock(s, time);
            CampRest.InnNight(night, clock, config);
            Store(s, night);
            Meals.Ate(s); // GG-T2983: the Inn serves the chosen meal
            s.ClockMinutes = clock.Minutes;
            s.WellRested = Math.Max(0, (config ?? new CampRestConfig()).WellRestedStages);
            return true;
        }

        /// <summary>The world clock at the save's minute. A new clock already stands at its config's StartHour, so it is
        /// advanced only by the difference; a save that never stored a clock (0) starts at StartHour.</summary>
        public static WorldClock Clock(SaveData s, WorldTimeConfig config = null)
        {
            var clock = new WorldClock(config);
            if (s != null && s.ClockMinutes > clock.Minutes) clock.Advance(s.ClockMinutes - clock.Minutes);
            return clock;
        }

        /// <summary>The save's camp night (GG-T2943: on SaveData, off the retired WorldSave).</summary>
        public static CampNight Night(SaveData s) =>
            new CampNight { Food = s.Food, AteMeal = s.AteMeal, SleptFrom = s.SleptFrom };

        public static void Store(SaveData s, CampNight night)
        {
            s.Food = night.Food;
            s.AteMeal = night.AteMeal;
            s.SleptFrom = night.SleptFrom;
        }

        public static Result Rest(ContentDb c, SaveData s, out Outcome outcome, WorldTimeConfig time = null, CampRestConfig config = null)
        {
            outcome = new Outcome();
            if (s == null) return Result.Fail(c.Ui("result/nowhere-to-rest"));
            // A camp rest needs a camp (the Hub and the bots make one first; an Inn night is Checkpoints.Rest).
            if (TravelRules.OnTheRoad(s)) return Result.Fail(c.Ui("result/rest-on-road"));
            var night = Night(s);
            var clock = Clock(s, time);
            outcome.Ate = night.AteMeal || CampRest.Eat(night, s.Party.Count, config);
            if (outcome.Ate) Meals.Ate(s); // GG-T2983: fed on the chosen meal
            CampRest.Sleep(night, clock, config); // GG-T2743/GG-T2680: camp sleep never touches SaveData.WellRested
            outcome.WellRested = false;
            Store(s, night);
            s.ClockMinutes = clock.Minutes;
            s.HealRoster();
            return Result.Success(c.Ui("result/the-party-is-fully-rested"));
        }
    }
}
