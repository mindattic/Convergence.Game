using System.Collections.Generic;

namespace Convergence.Core.Battle
{
    /// <summary>
    /// GG-T3245 (owner 2026-12-16: "sometimes shatter can have a pushback effect which might cause a swap with an actor
    /// behind them"). A plate wall that breaks shoves its foe one tile straight away from the blow. Decisions, recorded:
    /// <list type="bullet">
    /// <item>When: always on a Sundering Blow or a Shatter that breaks the wall; on a weapon strike only when it breaks the
    /// wall with strikes to spare (the blow went through). Shred never shoves. Deterministic: no Rng draw, replay-safe.</item>
    /// <item>The shove waits until the attack is over (the pincer chain, the ability, the ally's or the foe's turn), so a
    /// pincer never loses its target between two strikes.</item>
    /// <item>A unit behind swaps places with it (any team), the same swap as movement: unless that unit won't budge
    /// (Heavy, 2x2, a snake, remains), is held fast, or a standing wall on the foe's far edge refuses it ("Walled!").</item>
    /// <item>Held still: Heavy foes (owner: "Heavy foes can't be pushed but should still shatter": a "Too heavy!" read),
    /// 2x2s, snakes, rooted or braced foes, an unwalkable tile, a movable tile, or a unit behind that can't swap.</item>
    /// </list>
    /// The moves are <see cref="DisplacedEvent"/>s (the view already plays knockbacks and swaps).
    /// </summary>
    internal sealed partial class BattleRunner
    {
        /// <summary>Broken plates waiting to shove their foe once the attack is over.</summary>
        private readonly List<(Unit Foe, Coord Away, int ById)> platePushes = new List<(Unit, Coord, int)>();

        /// <summary>Called by <see cref="StripPips"/> when a wall breaks: does this break shove, and which way?</summary>
        private void QueuePlatePush(Unit target, Coord edge, int attackerId, PlateSource source, int spareStrikes)
        {
            bool shoves = source == PlateSource.Sunder || source == PlateSource.Shatter || (source == PlateSource.Strike && spareStrikes > 0);
            if (!shoves || (edge.X == 0 && edge.Y == 0)) return;
            platePushes.Add((target, new Coord(-edge.X, -edge.Y), attackerId));
        }

        /// <summary>How deep in pincer chains the runner is: a trigger's cast inside a chain must not shove its target away
        /// before the chain's next strike.</summary>
        private int pincerDepth;

        /// <summary>Shoves every foe whose plate broke in the attack that just ended, in the order the plates broke. Waits
        /// while a pincer chain is still resolving.</summary>
        private void ResolvePlatePushes()
        {
            if (platePushes.Count == 0 || pincerDepth > 0) return;
            var due = platePushes.ToArray();
            platePushes.Clear();
            foreach (var (foe, away, byId) in due)
            {
                if (S.IsOver) return;
                PlatePush(foe, away, S.UnitById(byId));
            }
        }

        private void PlatePush(Unit t, Coord away, Unit by)
        {
            if (!t.Alive || !t.OnBoard || t.IsMultiTile || t.IsSnakeMember || t.IsRemains) return;
            if (t.IsHeavy) { Callout("too-heavy", t.Id); return; } // it shatters all the same; it just doesn't move
            if (HeldFast(t, t.Pos, by)) return;
            Coord from = t.Pos, to = from + away;
            if (!S.WalkableFor(to, t) || S.MovableAt(to) != null) return;
            var other = S.UnitAt(to);
            if (other == null)
            {
                if (!Relocate(t, to)) return;
                Emit(new DisplacedEvent { UnitId = t.Id, From = from, To = to, ByUnitId = by?.Id ?? t.Id });
                Callout("knocked-back", t.Id);
                NoteShove(by, t);
                ShovePickupsUnder(t, from);
                TriggerTrap(t);
                return;
            }
            if (other.WontBudge || HeldFast(other, other.Pos, by) || !S.WalkableFor(from, other)) return;
            if (ArmorWalls.Blocks(t, to)) // GG-T3288: the unit behind would come through the foe's far edge
            {
                Emit(new StepBlockedEvent { UnitId = other.Id, At = from, Reason = "plate" });
                Callout("walled", t.Id);
                return;
            }
            t.Pos = to;
            other.Pos = from;
            Emit(new DisplacedEvent { UnitId = t.Id, From = from, To = to, ByUnitId = by?.Id ?? t.Id });
            Emit(new DisplacedEvent { UnitId = other.Id, From = to, To = from, ByUnitId = by?.Id ?? t.Id });
            Callout("knocked-back", t.Id);
            NoteShove(by, t);
            NoteShove(by, other); // GG-T571: a region danger that kills either now is a HazardKill
            TriggerTrap(t);
            if (other.Alive) TriggerTrap(other);
        }
    }
}
