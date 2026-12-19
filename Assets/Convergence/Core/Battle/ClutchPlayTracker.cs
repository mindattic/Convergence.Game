using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Core.Battle
{
    /// <summary>
    /// GG-T2858 (GG-T2829 b): spots clutch plays (<see cref="Formulas.ClutchPlays"/>) in the battle's own event stream and
    /// records them in <see cref="BattleResults.ClutchPlays"/>, capped at <see cref="Formulas.ClutchPlaysPerBattle"/> and
    /// each move once per battle. Reads unit state only from the <see cref="BattleState"/>; no Rng draw. The runner feeds it
    /// every event it emits (a <see cref="BattleEndedEvent"/> before it is added, so the toast plays ahead of the end).
    /// </summary>
    public sealed class ClutchPlayTracker
    {
        private readonly BattleState s;
        /// <summary>Foe id to the (source, crit) of the blow that dropped it to 0, for the DiedEvent that follows.</summary>
        private readonly Dictionary<int, (int Source, bool Crit)> lethal = new Dictionary<int, (int, bool)>();
        /// <summary>The hero who killed the latest real foe with a crit (-1 after any other foe death).</summary>
        private int critFinisher = -1;
        /// <summary>The hero the latest blow landed on, and whether it was at full HP when struck (Brink via Resolve).</summary>
        private int struckHero = -1;
        private bool struckAtFull;

        public ClutchPlayTracker(BattleState state) { s = state; }

        /// <summary>Observes one event; returns the plays it earned (already recorded), usually none.</summary>
        public List<ClutchPlayEvent> Observe(BattleEvent e)
        {
            var paid = new List<ClutchPlayEvent>();
            switch (e)
            {
                case DamagedEvent d:
                {
                    if (d.Hit != HitKind.Miss && d.HpAfter <= 0) lethal[d.TargetId] = (d.SourceId, d.Hit == HitKind.Critical);
                    var t = s.UnitById(d.TargetId);
                    if (t != null && t.IsHero) { struckHero = t.Id; struckAtFull = d.HpAfter + d.Amount >= t.MaxHp; }
                    break;
                }
                case ResolveEvent r:
                    if (r.UnitId == struckHero && struckAtFull) Pay(s.UnitById(r.UnitId), ClutchPlay.Brink, paid);
                    break;
                case SubstitutedEvent sub:
                {
                    // Emitted before any HP moves: the decoy took a blow of Blocked, at least the owner's HP.
                    var u = s.UnitById(sub.UnitId);
                    if (u != null && u.MaxHp > 0 && u.Hp >= u.MaxHp && sub.Blocked >= u.MaxHp) Pay(u, ClutchPlay.Brink, paid);
                    break;
                }
                case DiedEvent died:
                {
                    var u = s.UnitById(died.UnitId);
                    if (u == null || u.Team != Team.Enemy || u.IsCorpse || u.IsSnakeSegment) break;
                    if (u.IsRemains || u.IsEgg) { critFinisher = -1; break; }
                    Unit killer = null; bool crit = false;
                    if (lethal.TryGetValue(u.Id, out var blow)) { killer = s.UnitById(blow.Source); crit = blow.Crit; lethal.Remove(u.Id); }
                    bool byHero = killer != null && killer.IsHero;
                    critFinisher = byHero && crit ? killer.Id : -1;
                    if (byHero && AllyAtTheEdge(killer)) Pay(killer, ClutchPlay.Rescue, paid);
                    break;
                }
                case BattleEndedEvent end when end.Victory:
                {
                    Unit lone = null; int party = 0, standing = 0;
                    foreach (var u in s.Units)
                    {
                        if (!u.IsHero || u.IsVisitor || u.Def == null) continue;
                        party++;
                        if (u.Alive) { standing++; lone = u; }
                    }
                    if (party >= 2 && standing == 1) Pay(lone, ClutchPlay.LoneVictor, paid);
                    if (critFinisher >= 0) Pay(s.UnitById(critFinisher), ClutchPlay.CritFinale, paid);
                    break;
                }
            }
            return paid;
        }

        /// <summary>Another living hero below <see cref="Formulas.ClutchPlayRescueHpFraction"/> of max HP.</summary>
        private bool AllyAtTheEdge(Unit killer)
        {
            foreach (var u in s.Units)
                if (u != killer && u.IsHero && u.Alive && u.MaxHp > 0 && u.Hp < u.MaxHp * Formulas.ClutchPlayRescueHpFraction) return true;
            return false;
        }

        private void Pay(Unit hero, ClutchPlay play, List<ClutchPlayEvent> paid)
        {
            if (hero == null || !hero.IsHero || hero.IsVisitor || hero.Def == null) return;
            var list = s.Results.ClutchPlays;
            if (list.Count >= Formulas.ClutchPlaysPerBattle) return;
            foreach (var p in list) if (p.Play == play) return;
            list.Add((hero.Def.Id, play));
            paid.Add(new ClutchPlayEvent { UnitId = hero.Id, Play = play, Xp = Formulas.XpForPoints(hero.Level, Formulas.ClutchPlayPoints) });
        }
    }
}
