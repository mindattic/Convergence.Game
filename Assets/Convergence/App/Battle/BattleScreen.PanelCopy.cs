using Convergence.Core.Content;

namespace Convergence.App
{
    /// <summary>
    /// GG-T1953 (UX review #7): every instruction line the description panel shows, one verb-first line per state, in one
    /// table. The tips that used to ride on the idle line live in Info (Examine mode, GG-T1918) as <see cref="ExamineTips"/>.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private enum PanelState
        {
            NoHero, Trap, NoTrap, Acted,
            AimUnit, AimMulti, AimDirection, TapMove,
            Examine, ExamineCard,
            HintUse, HintForfeitTurnForAbilityCurrency, HintDrag, HintTrap, InfoTip,
            Resting, RestingRow,
            Vanished, VanishedRow,
        }

        /// <summary>The panel's instruction for <paramref name="s"/>. <paramref name="hero"/> and <paramref name="a"/> fill
        /// the hero's and the move's names; <paramref name="n"/> is a count (tiles walked, picks allowed).</summary>
        private static string PanelCopy(PanelState s, string hero = null, AbilityDef a = null, int n = 0, string extra = "")
        {
            switch (s)
            {
                case PanelState.NoHero: return UiText.Get("panel/no-hero");
                case PanelState.Trap: return UiText.Get("panel/trap", ("hero", hero));
                case PanelState.NoTrap: return UiText.Get("panel/no-trap", ("hero", hero));
                case PanelState.Acted: return UiText.Get("panel/acted", ("hero", hero));
                case PanelState.AimUnit: return UiText.Get("panel/aim-unit", ("noun", AimNoun(a)), ("ability", a.Name));
                case PanelState.AimMulti: return UiText.Get("panel/aim-multi", ("n", n), ("nouns", AimNouns(a)), ("ability", a.Name), ("verb", CommitVerb(a)));
                case PanelState.AimDirection: return UiText.Get("panel/aim-direction", ("ability", a.Name));
                case PanelState.TapMove: return UiText.Get(n == 1 ? "panel/tap-move-one" : "panel/tap-move", ("hero", hero), ("n", n)) + extra;
                case PanelState.Examine: return UiText.Get("panel/examine");
                case PanelState.ExamineCard: return UiText.Get("panel/examine-card");
                case PanelState.HintUse: return UiText.Get("panel/hint-use", ("hero", hero), ("ability", a.Name));
                case PanelState.HintForfeitTurnForAbilityCurrency: return UiText.Get("panel/hint-guard");
                case PanelState.HintDrag: return UiText.Get("panel/hint-drag", ("hero", hero));
                case PanelState.HintTrap: return UiText.Get("panel/hint-trap");
                case PanelState.InfoTip: return UiText.Get("panel/info-tip");
                case PanelState.Resting: return UiText.Get("panel/resting");
                case PanelState.RestingRow: return UiText.Get("panel/resting-row", ("hero", hero), ("secs", extra));
                case PanelState.Vanished: return UiText.Get("panel/vanished");
                case PanelState.VanishedRow: return UiText.Get("panel/vanished-row", ("hero", hero));
                default: return "";
            }
        }

        /// <summary>The tips Info shows under the turn rules while nothing is examined.</summary>
        private static string[] ExamineTips => new[]
        {
            UiText.Get("panel/tip/repeat"),
            UiText.Get("panel/tip/move"),
            UiText.Get("panel/tip/hold"),
        };

        /// <summary>The commit button's word, on the aim card and the Abilities sheet alike: Use for a consumable, Cast for a spell, Perform for a skill or a weapon move.</summary>
        private static string CommitVerb(AbilityDef a) => UiText.Get(a.Kind == AbilityKind.Item ? "verb/use" : a.Kind == AbilityKind.Spell ? "verb/cast" : "verb/perform");
    }
}
