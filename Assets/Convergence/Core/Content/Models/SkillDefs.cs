namespace Convergence.Core.Content
{
    /// <summary>A stat bonus (GG-T77): <see cref="Amount"/> flat points of the stat named by
    /// <see cref="Stat"/> — one of <see cref="Names"/>, the real <see cref="Stats"/> field names.</summary>
    public sealed class StatGrantDef
    {
        public string Stat;
        public float Amount;

        public static readonly string[] Names = { "Strength", "Vitality", "Agility", "Speed", "Intelligence", "Wisdom", "Luck" };

        public static bool IsStatName(string s) => s != null && System.Array.IndexOf(Names, s) >= 0;

        /// <summary>This bonus as a <see cref="Stats"/> block (all zero but the named stat), ready to add to a hero's stats.</summary>
        public Stats ToStats()
        {
            var s = new Stats();
            switch (Stat)
            {
                case "Strength": s.Strength = Amount; break;
                case "Vitality": s.Vitality = Amount; break;
                case "Agility": s.Agility = Amount; break;
                case "Speed": s.Speed = Amount; break;
                case "Intelligence": s.Intelligence = Amount; break;
                case "Wisdom": s.Wisdom = Amount; break;
                case "Luck": s.Luck = Amount; break;
            }
            return s;
        }
    }
}
