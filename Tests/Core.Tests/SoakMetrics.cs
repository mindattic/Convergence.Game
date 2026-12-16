using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Core.Battle;

namespace Convergence.Tests
{
    /// <summary>
    /// GG-T3337 (docs/TURN_MODES.md metrics, the Mode A re-baseline): the per-run tallies the A/B soak keeps beside the
    /// GG-T913 turn-mode metrics, read from each command's events. A party turn closes on a new-window
    /// <see cref="PlayerControlEvent"/> or the <see cref="BattleEndedEvent"/>. Foe damage and kills are credited to a pincer
    /// from a hero <see cref="PincerFormedEvent"/>, to an ability from a hero's ability <see cref="ActionBeganEvent"/> or
    /// <see cref="AbilityResolvedEvent"/> (a cast landing later on the timeline), and to "other" (burns, traps, hazards,
    /// foes' own blows) after an enemy turn, a returned control or a hero move with no pincer.
    /// </summary>
    public sealed class SoakMetrics
    {
        public const string Pincer = "pincer", Ability = "ability", Other = "other";

        public int Battles, PartyTurns, AbilityUses, AbilitiesWithMove;
        public readonly Dictionary<string, int> UsesByKind = new Dictionary<string, int>();
        public readonly Dictionary<string, int> FoeDamage = new Dictionary<string, int>();
        public readonly Dictionary<string, int> FoeKills = new Dictionary<string, int>();
        public int PipsStripped, WallsBroken, WeakHits, ResistHits, ImmuneHits;
        public readonly Dictionary<string, int> ComboRanks = new Dictionary<string, int>();
        public readonly Dictionary<string, int> AbilityCurrencyBySource = new Dictionary<string, int>();

        // The battle in play: the open party turn and who is dealing the damage now.
        private bool turnMoved;
        private int turnAbilities;
        private string credit = Other;

        /// <summary>Opens a battle: no party turn has moved, nothing is credited yet.</summary>
        public void BeginBattle()
        {
            turnMoved = false;
            turnAbilities = 0;
            credit = Other;
        }

        /// <summary>One accepted command and its events. <paramref name="useKind"/> is the kind of the slot a
        /// <see cref="UseSlotCommand"/> used ("Skill", "Spell", "Item" or "Gear"), read before the command.</summary>
        public void Command(BattleCommand cmd, List<BattleEvent> events, BattleState state, string useKind)
        {
            if (cmd is MoveCommand) turnMoved = true;
            if (cmd is UseSlotCommand)
            {
                AbilityUses++;
                turnAbilities++;
                Bump(UsesByKind, useKind ?? "?", 1);
            }
            Events(events, state);
        }

        /// <summary>Events with no command of the party's behind them (the battle's opening, a refusal never reaches here).</summary>
        public void Events(List<BattleEvent> events, BattleState state)
        {
            foreach (var e in events)
            {
                switch (e)
                {
                    case PincerFormedEvent pf:
                        credit = pf.Team == Team.Hero ? Pincer : Other;
                        break;
                    case ActionBeganEvent ab:
                        credit = ab.Id == null && IsHero(state, ab.ActorId) ? Ability : Other;
                        break;
                    case AbilityResolvedEvent ar:
                        credit = IsHero(state, ar.CasterId) ? Ability : Other;
                        break;
                    case TurnStartedEvent _:
                        credit = Other;
                        break;
                    case DamagedEvent d:
                        if (!IsFoe(state, d.TargetId)) break;
                        if (d.Amount > 0) Bump(FoeDamage, credit, d.Amount);
                        if (d.Hit == HitKind.Miss) break;
                        if (d.Effectiveness == HitEffectiveness.Weak) WeakHits++;
                        else if (d.Effectiveness == HitEffectiveness.Resist) ResistHits++;
                        else if (d.Effectiveness == HitEffectiveness.Immune) ImmuneHits++;
                        break;
                    case DiedEvent died:
                        if (died.Team != Team.Hero) Bump(FoeKills, credit, 1);
                        break;
                    case PlateHitEvent ph:
                        if (IsFoe(state, ph.UnitId)) PipsStripped += ph.Amount;
                        break;
                    case PlateBrokenEvent pb:
                        if (IsFoe(state, pb.UnitId)) WallsBroken++;
                        break;
                    case ComboEndedEvent ce:
                        Bump(ComboRanks, ce.Rank.ToString(), 1);
                        break;
                    case AbilityCurrencyGainedEvent m:
                        if (m.Kind != AbilityCurrencyGainKind.Siphon && m.Amount > 0) Bump(AbilityCurrencyBySource, AbilityCurrencySource(m.Reason), m.Amount);
                        break;
                    case PlayerControlEvent pc:
                        credit = Other;
                        if (pc.NewWindow) CloseTurn();
                        break;
                    case BattleEndedEvent _:
                        CloseTurn();
                        break;
                }
            }
        }

        /// <summary>Closes the battle: its party turns (<see cref="BattleResults.PartyTurns"/>).</summary>
        public void EndBattle(BattleState state)
        {
            Battles++;
            PartyTurns += state.Results?.PartyTurns ?? 0;
        }

        private void CloseTurn()
        {
            if (turnMoved) AbilitiesWithMove += turnAbilities;
            turnMoved = false;
            turnAbilities = 0;
        }

        /// <summary>The mana buckets of the A/B: pincer, kill, Guard, weak hit, and everything else.</summary>
        public static string AbilityCurrencySource(string reason)
        {
            switch (reason)
            {
                case "pincer": return "pincer";
                case "kill": return "kill";
                case "guard": return "guard";
                case "weak": return "weak";
                default: return Other;
            }
        }

        private static bool IsHero(BattleState s, int id) => s?.UnitById(id) is Unit u && u.IsHero;
        private static bool IsFoe(BattleState s, int id) => s?.UnitById(id) is Unit u && !u.IsHero;

        private static void Bump(Dictionary<string, int> d, string key, int by) => d[key] = (d.TryGetValue(key, out var v) ? v : 0) + by;

        public int Of(Dictionary<string, int> d, string key) => d.TryGetValue(key, out var v) ? v : 0;

        public void Add(SoakMetrics o)
        {
            Battles += o.Battles; PartyTurns += o.PartyTurns; AbilityUses += o.AbilityUses; AbilitiesWithMove += o.AbilitiesWithMove;
            PipsStripped += o.PipsStripped; WallsBroken += o.WallsBroken;
            WeakHits += o.WeakHits; ResistHits += o.ResistHits; ImmuneHits += o.ImmuneHits;
            foreach (var (into, from) in new[] { (UsesByKind, o.UsesByKind), (FoeDamage, o.FoeDamage), (FoeKills, o.FoeKills), (ComboRanks, o.ComboRanks), (AbilityCurrencyBySource, o.AbilityCurrencyBySource) })
                foreach (var kv in from) Bump(into, kv.Key, kv.Value);
        }

        public float PartyTurnsPerBattle => Battles > 0 ? (float)PartyTurns / Battles : 0f;
        public float AbilitiesPerPartyTurn => PartyTurns > 0 ? (float)AbilityUses / PartyTurns : 0f;
        public float FoeDamageShare(string source)
        {
            int total = FoeDamage.Values.Sum();
            return total > 0 ? 100f * Of(FoeDamage, source) / total : 0f;
        }

        /// <summary>The JSON members (no braces) a soak row appends, named in the docs/TURN_MODES.md metrics table.</summary>
        public string JsonMembers()
        {
            var usesPerTurn = new Dictionary<string, float>();
            foreach (var kv in UsesByKind) usesPerTurn[kv.Key] = PartyTurns > 0 ? (float)kv.Value / PartyTurns : 0f;
            return $"\"partyTurns\":{PartyTurns},\"partyTurnsPerBattle\":{F(PartyTurnsPerBattle)}," +
                   $"\"usesByKind\":{Obj(UsesByKind)},\"abilityUses\":{AbilityUses},\"abilitiesPerPartyTurn\":{F(AbilitiesPerPartyTurn)}," +
                   $"\"usesPerPartyTurn\":{Obj(usesPerTurn)},\"abilitiesWithMove\":{AbilitiesWithMove}," +
                   $"\"foeDamage\":{Obj(FoeDamage)},\"foeDamagePincerPct\":{F(FoeDamageShare(Pincer))},\"foeDamageAbilityPct\":{F(FoeDamageShare(Ability))}," +
                   $"\"foeKills\":{Obj(FoeKills)},\"pipsStripped\":{PipsStripped},\"wallsBroken\":{WallsBroken}," +
                   $"\"weakHits\":{WeakHits},\"resistHits\":{ResistHits},\"immuneHits\":{ImmuneHits}," +
                   $"\"comboRanks\":{Obj(ComboRanks)},\"abilityCurrencyBySource\":{Obj(AbilityCurrencyBySource)}";
        }

        private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        private static string Obj(Dictionary<string, int> d) =>
            "{" + string.Join(",", d.OrderBy(kv => kv.Key).Select(kv => $"\"{kv.Key}\":{kv.Value}")) + "}";
        private static string Obj(Dictionary<string, float> d) =>
            "{" + string.Join(",", d.OrderBy(kv => kv.Key).Select(kv => $"\"{kv.Key}\":{F(kv.Value)}")) + "}";
    }
}
