using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>The save's gold: the one afford-then-spend check every vendor, upgrade and hire shares (GG-T3415).</summary>
    public static class Purse
    {
        /// <summary>The save holds at least <paramref name="cost"/> gold.</summary>
        public static bool Covers(SaveData s, int cost) => s != null && s.Gold >= cost;

        /// <summary>Fails with <paramref name="shortMessage"/> (default "not enough gold") when the gold isn't there; takes nothing.</summary>
        public static Result CanPay(ContentDb c, SaveData s, int cost, string shortMessage = null) =>
            s.Gold < cost ? Result.Fail(shortMessage ?? c.Ui("result/not-enough-gold")) : Result.Success();

        /// <summary>Takes <paramref name="cost"/> gold, or fails as <see cref="CanPay"/> and takes nothing.</summary>
        public static Result Pay(ContentDb c, SaveData s, int cost, string shortMessage = null)
        {
            var ok = CanPay(c, s, cost, shortMessage);
            if (ok.Ok) s.Gold -= cost;
            return ok;
        }
    }
}
