using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Convergence.Core.Battle;

namespace Convergence.BalanceSim
{
    /// <summary>GG-T3834: for <c>--stuck</c>, who stood where and what the last commands did when a battle hit its action cap
    /// with no winner, or as it passed <see cref="Long"/> party turns.</summary>
    public sealed class StuckLog
    {
        const int Kept = 60, Long = 500;
        readonly string path, stageId;
        readonly int seed;
        bool told;
        readonly Queue<string> last = new Queue<string>();

        public StuckLog(string path, string stageId, int seed) { this.path = path; this.stageId = stageId; this.seed = seed; }

        public void Observe(BattleCommand cmd, List<BattleEvent> events, BattleState s)
        {
            string Name(int id) => s.UnitById(id) is Unit u ? $"{u.Def?.Id}#{id}" : "-";
            var parts = new List<string> { cmd?.GetType().Name ?? "start" };
            foreach (var e in events)
            {
                if (e is DamagedEvent d) parts.Add($"{Name(d.SourceId)}>{Name(d.TargetId)} {d.Amount} {d.Hit} {d.NoteId}={d.HpAfter}");
                else if (e is HealedEvent h) parts.Add($"heal {Name(h.TargetId)} {h.Amount}");
                else if (e is ActionBeganEvent a) parts.Add($"{Name(a.ActorId)}:{a.Label}");
                else if (e is AnnounceEvent n) parts.Add("!" + n.Id);
                else parts.Add(e.ToString());
            }
            last.Enqueue(string.Join(" | ", parts));
            if (last.Count > Kept) last.Dequeue();
            if (!told && s.Results.PartyTurns >= Long) { told = true; Write(s); }
        }

        public void Write(BattleState s)
        {
            if (s.IsOver) return;
            var lines = new List<string> { $"== {stageId} seed {seed} turns {s.Results.PartyTurns}" };
            lines.AddRange(s.Units.Where(u => u.Hp > 0).Select(u => $"{(u.IsHero ? "hero" : "foe ")} {u.Def?.Id}#{u.Id} L{u.Level} {u.Hp}/{u.MaxHp} at {u.Pos} board={u.OnBoard} casts={u.AbilityCasts} turns={u.TurnsTaken} [{string.Join(",", u.Buffs.Select(b => b.Def.Id))}]"));
            lines.AddRange(last);
            File.AppendAllLines(path, lines);
        }
    }
}
