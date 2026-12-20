using System.Collections.Generic;
using System.IO;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;

namespace Convergence.BalanceSim
{
    /// <summary>GG-T3622: counts one battle's skill and spell casts per unit, with its party turns and kills (GG-T3667: is a long battle long in turns, or only on the clock?), for the ability cast budget (BALANCE_TARGETS
    /// §4.4). A skill cast is its charge emptying (<see cref="Unit.SkillCharge"/> only grows between uses, so any drop is a
    /// use); a spell cast is its Life price (<see cref="DamagedEvent"/> noted <c>life-price</c>). Heroes and foes alike.</summary>
    public sealed class CastTally
    {
        public const string Header = "stage\troad\tboss\tvictory\tseconds\tturns\tkills\theroes\theroSkills\theroSpells\tmaxHeroCasts\tfoeSkills\tfoeSpells\ttopSpell";

        readonly Dictionary<int, Dictionary<string, int>> charge = new Dictionary<int, Dictionary<string, int>>();
        readonly Dictionary<int, int> skills = new Dictionary<int, int>(), spells = new Dictionary<int, int>();
        readonly Dictionary<string, int> spellNames = new Dictionary<string, int>();

        public void Observe(BattleCommand cmd, List<BattleEvent> events, BattleState s)
        {
            var began = new Dictionary<int, string>();
            foreach (var e in events)
            {
                if (e is ActionBeganEvent a) began[a.ActorId] = a.Label;
                if (!(e is DamagedEvent d) || d.SourceId >= 0 || d.NoteId != "life-price") continue;
                Bump(spells, d.TargetId);
                if (s.UnitById(d.TargetId)?.IsHero == true && began.TryGetValue(d.TargetId, out var name) && name != null)
                    spellNames[name] = spellNames.TryGetValue(name, out var n) ? n + 1 : 1;
            }
            foreach (var u in s.Units)
            {
                if (!charge.TryGetValue(u.Id, out var was)) charge[u.Id] = was = new Dictionary<string, int>();
                foreach (var kv in u.SkillCharge)
                {
                    if (was.TryGetValue(kv.Key, out var before) && kv.Value < before
                        && s.Content?.TryAbility(kv.Key)?.Kind == AbilityKind.Skill) Bump(skills, u.Id); // GG-T3668: spells recharge too
                    was[kv.Key] = kv.Value;
                }
            }
        }

        static void Bump(Dictionary<int, int> d, int id) => d[id] = d.TryGetValue(id, out var n) ? n + 1 : 1;

        public void Write(string path, string stageId, bool road, BattleState s)
        {
            var heroes = s.Units.Where(u => u.IsHero).Select(u => u.Id).ToList();
            bool Hero(int id) => heroes.Contains(id);
            int Sum(Dictionary<int, int> d, bool hero) => d.Where(kv => Hero(kv.Key) == hero).Sum(kv => kv.Value);
            int maxHero = heroes.Count == 0 ? 0 : heroes.Max(id => (skills.TryGetValue(id, out var a) ? a : 0) + (spells.TryGetValue(id, out var b) ? b : 0));
            bool boss = s.Units.Any(u => !u.IsHero && u.Def != null && u.IsBossLike);
            var line = string.Join("\t", stageId, road ? 1 : 0, boss ? 1 : 0, s.Phase == BattlePhase.Victory ? 1 : 0,
                (s.Clock / (double)BattleConfig.TicksPerSecond).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture),
                s.Results.PartyTurns, s.Results.Kills.Values.Sum(), heroes.Count, Sum(skills, true), Sum(spells, true), maxHero, Sum(skills, false), Sum(spells, false),
                spellNames.Count == 0 ? "-" : spellNames.OrderByDescending(kv => kv.Value).Select(kv => kv.Key + ":" + kv.Value).First());
            File.AppendAllText(path, line + "\n");
        }
    }
}
