namespace Convergence.Meta
{
    /// <summary>Seed parts fixed by the save itself, so a save replays the same rolls.</summary>
    public static class SaveSeeds
    {
        /// <summary>The save's creation ticks folded to 32 bits: (int)(t ^ (t &gt;&gt; 32)).</summary>
        public static int Creation(SaveData s)
        {
            long t = s.CreatedUtc.Ticks;
            return unchecked((int)(t ^ (t >> 32)));
        }
    }
}
