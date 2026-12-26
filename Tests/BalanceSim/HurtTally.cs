using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;

namespace Convergence.BalanceSim
{
    /// <summary>GG-T3788: what one battle's foes did to the party, for <c>--calibrate</c>: a stage nobody loses is either out-hit
    /// or out-healed, and the two want different fixes. Damage and healing are in whole-party health bars.</summary>
    public sealed class HurtTally
    {
        public const string Header = "blows\tmissed\tblow\thurt\tfield\thealed\tlevel\tfoeLevel";

        int blows, missed;
        double blowSum, hurt, field, healed;
        readonly HashSet<int> foes = new HashSet<int>();
        double foeLevels;

        public void Observe(BattleCommand cmd, List<BattleEvent> events, BattleState s)
        {
            double party = Math.Max(1, s.Units.Where(u => u.IsHero).Sum(u => (double)u.MaxHp));
            foreach (var u in s.Units) if (!u.IsHero && foes.Add(u.Id)) foeLevels += u.Level;
            foreach (var e in events)
            {
                if (e is HealedEvent h && s.UnitById(h.TargetId)?.IsHero == true) healed += h.Amount / party;
                if (!(e is DamagedEvent d) || d.NoteId == "life-price") continue;
                var t = s.UnitById(d.TargetId);
                if (t?.IsHero != true) continue;
                var from = s.UnitById(d.SourceId);
                if (from == null || from.IsHero) { field += d.Amount / party; continue; }
                blows++;
                if (d.Hit == HitKind.Miss) { missed++; continue; }
                blowSum += d.Amount / (double)Math.Max(1, t.MaxHp);
                hurt += d.Amount / party;
            }
        }

        /// <summary>blow: a landed blow's share of its target's full health. hurt, field, healed: foes' blows, everything else that
        /// hurt (tiles, statuses) and healing, each as a multiple of the party's full health.</summary>
        public string Line(BattleState s) => FormattableString.Invariant(
            $"{blows}\t{missed}\t{(blows > missed ? blowSum / (blows - missed) : 0):0.000}\t{hurt:0.00}\t{field:0.00}\t{healed:0.00}\t{s.Units.Where(u => u.IsHero).Average(u => u.Level):0.0}\t{(foes.Count == 0 ? 0 : foeLevels / foes.Count):0.0}");
    }
}
