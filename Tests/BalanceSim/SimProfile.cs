using System;
using Convergence.Meta;

namespace Convergence.BalanceSim
{
    /// <summary>GG-T3090: how the simulated player spends at camp and handles a loss (<c>--profile casual|steady|greedy</c>).
    /// Every profile plays battles with the same HeroBot and spends through the same <see cref="CampRoutine"/>; only the habits
    /// around it differ:
    /// <list type="bullet">
    /// <item><b>casual</b>: lets the routine spend the whole purse but never stocks the next stage's counters, only stops at
    /// camp after a loss or when the party is hurt, and retries a lost stage two more times than usual before farming.</item>
    /// <item><b>steady</b> (default): GG-T3089's loop unchanged, camp after every battle, counters stocked, Test Mode's retry rule.</item>
    /// <item><b>greedy</b>: camps after every battle but shows the routine only half the purse (hoards the rest), stocks
    /// counters, and steps back to farm after the first loss.</item>
    /// </list></summary>
    public sealed class SimProfile
    {
        public string Name;
        /// <summary>The share of the purse <see cref="CampRoutine.Run"/> may see (the rest is held back and handed back after).</summary>
        public float SpendShare = 1f;
        /// <summary>Stock the Merchant's counters for the next stage (CampRoutine's <c>counters</c>).</summary>
        public bool Counters = true;
        /// <summary>Camp after every battle; false: only after a loss or when <see cref="CampRoutine.NeedsCamp"/>.</summary>
        public bool CampEveryBattle = true;
        /// <summary>Added to the loss streak <see cref="TestLoop.PickStage"/> and <see cref="TestLoop.Walks"/> see once there is a
        /// loss: negative retries the lost stage longer before farming, positive farms sooner.</summary>
        public int LossOffset;

        public static readonly string[] Names = { "casual", "steady", "greedy" };

        public static SimProfile Parse(string name)
        {
            switch ((name ?? "steady").Trim().ToLowerInvariant())
            {
                case "casual": return new SimProfile { Name = "casual", SpendShare = 1f, Counters = false, CampEveryBattle = false, LossOffset = -2 };
                case "steady": return new SimProfile { Name = "steady" };
                case "greedy": return new SimProfile { Name = "greedy", SpendShare = 0.5f, Counters = true, CampEveryBattle = true, LossOffset = TestLoop.LossesBeforeStepBack - 1 };
                default: throw new ArgumentException($"--profile must be one of {string.Join("|", Names)}, not '{name}'");
            }
        }

        /// <summary>The loss streak the stage pick sees for <paramref name="losses"/> real losses in a row.</summary>
        public int Streak(int losses) => losses <= 0 ? 0 : Math.Max(0, losses + LossOffset);
    }
}
