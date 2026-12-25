using System;

namespace Convergence.Core.Battle
{
    /// <summary>
    /// GG-T3407 (§1.2.8): what a battle's combos add to a win. The <see cref="BattleConfig.ComboBonusBest"/> best combo ranks
    /// each look up <see cref="BattleConfig.ComboBonusTable"/>; their percents are summed and capped. Pure arithmetic on
    /// <see cref="BattleResults.ComboRanks"/> (no Rng), paid by the meta layer on a victory only.
    /// </summary>
    public sealed class ComboBonus
    {
        public int XpPercent, GoldPercent;
        /// <summary>The XP added for each hero and the gold added, from the percents.</summary>
        public int Xp, Gold;

        /// <summary>The percents one combo ending at <paramref name="rank"/> adds; (0, 0) for a rank not in the table.</summary>
        public static (int xp, int gold) Of(ComboRank rank)
        {
            foreach (var row in BattleConfig.ComboBonusTable)
                if (row.Rank == rank) return (row.Xp, row.Gold);
            return (0, 0);
        }

        /// <summary>The capped percents for a battle whose combos ended <paramref name="ranks"/> times at each rank.</summary>
        public static (int xp, int gold) Percents(int[] ranks)
        {
            int xp = 0, gold = 0, left = BattleConfig.ComboBonusBest;
            for (int i = ranks.Length - 1; i > 0 && left > 0; i--)
            {
                int n = Math.Min(left, ranks[i]);
                var (x, g) = Of((ComboRank)i);
                xp += x * n;
                gold += g * n;
                left -= n;
            }
            return (Math.Min(xp, BattleConfig.ComboBonusXpCap), Math.Min(gold, BattleConfig.ComboBonusGoldCap));
        }

        /// <summary>The bonus on a win worth <paramref name="xpEach"/> XP a hero and <paramref name="gold"/> gold, or null when
        /// it adds nothing.</summary>
        public static ComboBonus For(int[] ranks, int xpEach, int gold)
        {
            var (xpPct, goldPct) = Percents(ranks);
            var b = new ComboBonus { XpPercent = xpPct, GoldPercent = goldPct, Xp = Share(xpEach, xpPct), Gold = Share(gold, goldPct) };
            return b.Xp > 0 || b.Gold > 0 ? b : null;
        }

        /// <summary><paramref name="percent"/> of <paramref name="amount"/>, rounded up so a small battle still pays what the line promises.</summary>
        private static int Share(int amount, int percent) => amount <= 0 ? 0 : (int)(((long)amount * percent + 99) / 100);
    }
}
