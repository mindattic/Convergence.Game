using System;
using Convergence.Meta;

namespace Convergence.BalanceSim
{
    /// <summary>GG-T3776: the simulated player's clock, so one seed gives one campaign whenever and wherever it runs. The
    /// save's creation time (which <see cref="SaveSeeds"/> turns into the Bargain, summon, bounty, Mercenary and wanderer
    /// rolls) comes from the seed, and time passes by the modelled <see cref="SaveData.PlaySeconds"/>, never the machine's
    /// clock.</summary>
    public static class SimClock
    {
        /// <summary>Seed 0's creation time. A seed moves it by that many seconds: distinct rolls, the same season.</summary>
        public static readonly DateTime Epoch = new DateTime(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        /// <summary>Stamps a new save as created (and rested) at <paramref name="seed"/>'s time; null stays null.</summary>
        public static SaveData Pin(SaveData s, int seed)
        {
            if (s == null) return null;
            s.CreatedUtc = s.UpdatedUtc = Epoch.AddSeconds(seed);
            if (s.Rested != null) s.Rested.RegenUtc = s.CreatedUtc;
            return s;
        }

        /// <summary>The save's time now: its creation plus the modelled play time.</summary>
        public static DateTime Now(SaveData s) => s.CreatedUtc.AddSeconds(s.PlaySeconds);

        /// <summary>Restarts, from <paramref name="seed"/>, the static rolls that would otherwise start at the machine's clock
        /// and carry over from the process's earlier runs. Call it as each run begins.</summary>
        public static void PinStatics(int seed) => Crafting.SeedMasterwork(seed);
    }
}
