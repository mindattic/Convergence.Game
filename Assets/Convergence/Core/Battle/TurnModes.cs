using System.Collections.Generic;
using Convergence.Core.Content;

namespace Convergence.Core.Battle
{
    /// <summary>
    /// The turn modes a battle may be played in (bible §2.13). Since GG-T2445 (owner 2026-12-07) that is Mode A alone; the
    /// Settings and New Game pickers are gone, and <see cref="TurnModeSetting.Resolve"/> turns any retired mode into
    /// <see cref="Default"/>. A mode's name and one-line explanation are its glossary entry (Content/glossary.json).
    /// </summary>
    public static class TurnModes
    {
        /// <summary>The one mode the game plays (owner 2026-12-07, GG-T2445): Mode A, any hero every turn. PartyWindow,
        /// UnmovedThisRound and HeroTimeline are retired from play; their rules stay in <see cref="TurnRules"/> only so
        /// recorded battles and the core tests still replay.</summary>
        public const TurnMode Default = TurnMode.AnyHeroEveryTurn;

        /// <summary>The modes a battle may be played in: only <see cref="Default"/> since GG-T2445 (the pickers are gone).</summary>
        public static readonly IReadOnlyList<TurnMode> Available = new[] { Default };

        /// <summary>Whether <paramref name="mode"/> can be played and picked (the one check the pickers use).</summary>
        public static bool IsBuilt(TurnMode mode)
        {
            for (int i = 0; i < Available.Count; i++) if (Available[i] == mode) return true;
            return false;
        }

        /// <summary>The available mode after <paramref name="mode"/>, wrapping; one that isn't built goes to the first.</summary>
        public static TurnMode Next(TurnMode mode)
        {
            for (int i = 0; i < Available.Count; i++)
                if (Available[i] == mode) return Available[(i + 1) % Available.Count];
            return Available[0];
        }

        /// <summary>The glossary entry that names and explains <paramref name="mode"/>.</summary>
        public static string GlossaryId(TurnMode mode) => "turn_mode_" + Snake(mode.ToString());

        /// <summary>The owner's test letter for <paramref name="mode"/> (GG-T1216): A, B or C; "" for PartyWindow, the
        /// original default, which stays unlettered.</summary>
        public static string Letter(TurnMode mode) => mode switch
        {
            TurnMode.AnyHeroEveryTurn => "A",
            TurnMode.UnmovedThisRound => "B",
            TurnMode.HeroTimeline => "C",
            _ => "",
        };

        /// <summary>The mode's display name: its glossary term, else the enum name, led by "Mode A: " etc. when it has a
        /// <see cref="Letter"/>.</summary>
        public static string Name(ContentDb db, TurnMode mode)
        {
            var term = db?.TryTerm(GlossaryId(mode))?.Term ?? mode.ToString();
            var letter = Letter(mode);
            return letter.Length == 0 ? term : $"Mode {letter}: {term}";
        }

        /// <summary>The mode's one-line explanation (its glossary definition, term brackets removed); "" when it has none.</summary>
        public static string Describe(ContentDb db, TurnMode mode)
        {
            var text = db?.TryTerm(GlossaryId(mode))?.Text;
            return string.IsNullOrEmpty(text) ? "" : Glossary.Plain(text);
        }

        private static string Snake(string pascal)
        {
            var sb = new System.Text.StringBuilder(pascal.Length + 4);
            for (int i = 0; i < pascal.Length; i++)
            {
                char c = pascal[i];
                if (char.IsUpper(c) && i > 0) sb.Append('_');
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }
    }
}
