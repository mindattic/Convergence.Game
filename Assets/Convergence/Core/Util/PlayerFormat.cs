using System;
using System.Globalization;

namespace Convergence.Core
{
    /// <summary>The numbers and times the player reads, written the same on every device: the phone's own culture would
    /// print "1.250" or a narrow no-break space the game font may not have.</summary>
    public static class PlayerFormat
    {
        /// <summary>A whole count with thousands commas ("1,250").</summary>
        public static string Count(int n) => n.ToString("N0", CultureInfo.InvariantCulture);

        public static string Count(long n) => n.ToString("N0", CultureInfo.InvariantCulture);

        /// <summary>A gold amount: "5,000 G".</summary>
        public static string Gold(int g) => Count(g) + " G";

        /// <summary>Play time as hours:minutes ("3:07", "31:40"): the hours keep counting past a day.</summary>
        public static string PlayTime(double seconds)
        {
            var t = TimeSpan.FromSeconds(Math.Max(0, seconds));
            return $"{(int)t.TotalHours}:{t.Minutes:00}";
        }

        /// <summary>A short wait as minutes:seconds ("4:05").</summary>
        public static string Countdown(TimeSpan t) => $"{(int)t.TotalMinutes}:{t.Seconds:00}";

        /// <summary>A moment already in the player's own time zone as "yyyy-MM-dd HH:mm" (the App converts; Meta has no
        /// time-zone policy).</summary>
        public static string Stamp(DateTime local) => local.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    }
}
