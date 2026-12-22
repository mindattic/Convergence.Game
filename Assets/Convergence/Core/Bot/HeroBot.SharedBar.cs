using System;
using System.Collections.Generic;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Core.Bot
{
    /// <summary>
    /// GG-T3342 (epic GG-T3335 decision 5): HeroBot under <see cref="ActionEconomy.SharedBar"/>. An ability spends the bar,
    /// not the turn, so the party turn is zero or more abilities, then a move (or Guard). The bot plays that one command at a
    /// time: each ability is scored as itself plus the move or Guard that still follows it, less what its segments are worth
    /// held, and the smart bot looks one ability ahead for setups (a strip or debuff that makes the next pincer land). A heal
    /// the party may need is kept in reserve. Only <see cref="TurnRules.UsesAbilityCurrency"/> calls in here, so Today decides as
    /// before. Weights are hand-tuned feel (GOLDEN RULE).
    /// </summary>
    public sealed partial class HeroBot
    {
        /// <summary>A segment held is worth about a third of a pincer: a cheap ability that beats that is not left unspent.</summary>
        public const float AbilityCurrencySegmentWorth = 3f;
        /// <summary>The share of the better pincer an ability sets up that the ability is credited with (the rest is the move's).</summary>
        public const float AbilityCurrencySetupShare = 1f;
        /// <summary>The smart bot looks ahead from this many of its best abilities (plus every one aimed at a walled or armored
        /// foe): each look is a state clone and a full drag scan.</summary>
        public const int AbilityCurrencyLookahead = 2;
        /// <summary>A hero below this share of its HP makes the party keep Momentum for a heal.</summary>
        public const float AbilityCurrencyReserveHp = 0.5f;
        /// <summary>Spending into the heal's reserve costs a downed hero (<see cref="KoHarm"/> without a substitute): only a swing
        /// that big is worth it.</summary>
        public const float AbilityCurrencyReserveBreak = 12f;

        /// <summary>Rescores the ability candidates for the Momentum arm (see the class summary). Moves keep their scores.</summary>
        private void PlanAbilityCurrency(BattleState s, List<(BattleCommand cmd, float score)> candidates)
        {
            float plainMove = float.NegativeInfinity;
            foreach (var (cmd, score) in candidates)
                if (cmd is MoveCommand) plainMove = Math.Max(plainMove, score);
            float followUp = Math.Max(0f, Math.Max(plainMove, ReadsBar ? ForfeitTurnForAbilityCurrencyValue(s) : 0f));
            int reserve = AbilityCurrencyReserve(s);
            float segmentCost = AbilityCurrencySegmentWorth * PoolHeadroom(s) / BattleConfig.AbilityCurrencySegmentPoints;
            int partial = s.PartyAbilityCurrency - s.SpendableAbilityCurrency; // GG-T3434: any spend drains it
            var setups = TimelineAware ? SetupGains(s, candidates) : null;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (!(candidates[i].cmd is UseSlotCommand u) || !(s.UnitById(u.HeroId) is Unit h)) continue;
                int price = s.SlotPrice(h, u.Slot);
                float score = candidates[i].score;
                if (reserve > 0 && !IsHeal(BattleEngine.SlotAbility(s, h, u.Slot)) && s.SpendableAbilityCurrency - price < reserve) score -= AbilityCurrencyReserveBreak;
                else score += (TurnRules.KeepsTurnOpen(s, u) ? followUp : 0f) - segmentCost * (price + (price > 0 ? partial : 0)) + (setups != null && setups.TryGetValue(i, out var gain) ? gain : 0f);
                candidates[i] = (u, score);
            }
        }

        /// <summary>The smart bot's look-ahead: for its best abilities and those aimed at a walled or armored foe, how much
        /// better the best drag is once the ability has landed (a clone plays it), times <see cref="AbilityCurrencySetupShare"/>.</summary>
        private Dictionary<int, float> SetupGains(BattleState s, List<(BattleCommand cmd, float score)> candidates)
        {
            var picks = new List<int>();
            for (int i = 0; i < candidates.Count; i++)
                if (candidates[i].cmd is UseSlotCommand) picks.Add(i);
            picks.Sort((a, b) =>
            {
                int c = candidates[b].score.CompareTo(candidates[a].score);
                return c != 0 ? c : a.CompareTo(b);
            });
            var gains = new Dictionary<int, float>();
            float? before = null;
            for (int k = 0; k < picks.Count; k++)
            {
                var u = (UseSlotCommand)candidates[picks[k]].cmd;
                var t = s.UnitAt(u.Target);
                bool walled = t != null && t.Team == Team.Enemy && (t.HasPlate || BattleEngine.IsArmored(s, t));
                if (k >= AbilityCurrencyLookahead && !walled) continue;
                var copy = s.Clone();
                List<BattleEvent> ev;
                try { ev = BattleEngine.Apply(copy, u); }
                catch (TileConflictException) { continue; }
                if (copy.IsOver || ev.Exists(e => e is AbilityRefusedEvent)) continue;
                before ??= BestDragScore(s);
                float gain = BestDragScore(copy) - before.Value;
                if (gain > 0f) gains[picks[k]] = gain * AbilityCurrencySetupShare;
            }
            return gains;
        }

        /// <summary>The best <see cref="ScoreMove"/> over every L-drag any hero can make on <paramref name="s"/> (0 with none):
        /// the board half of the look-ahead, without the bar terms Decide adds.</summary>
        private float BestDragScore(BattleState s)
        {
            float best = float.NegativeInfinity;
            int maxSteps = BattleEngine.MaxDragSteps(s, ThinkSeconds);
            foreach (var h in s.LivingList(Team.Hero))
            {
                if (maxSteps <= 0 || !BattleEngine.CanMove(s, h.Id)) continue;
                var seen = new HashSet<List<Coord>>(PathComparer.Instance);
                for (int y = 0; y < BattleConfig.Rows; y++)
                    for (int x = 0; x < BattleConfig.Cols; x++)
                    {
                        var dest = new Coord(x, y);
                        if (dest == h.Pos) continue;
                        foreach (var full in LPaths(h.Pos, dest))
                        {
                            var path = full.Count > maxSteps ? full.GetRange(0, maxSteps) : full;
                            if (!seen.Add(path) || PlateValue.Refused(s, h, path)) continue;
                            var pv = BattleEngine.PreviewMove(s, h.Id, path);
                            if (pv.StepsTaken.Count > 0) best = Math.Max(best, ScoreMove(s, pv, h));
                        }
                    }
            }
            return float.IsNegativeInfinity(best) ? 0f : best;
        }

        /// <summary>The points to keep for a heal: with a hero under <see cref="AbilityCurrencyReserveHp"/>, the dearest heal on a bar
        /// that is ready or only short of Momentum; 0 otherwise.</summary>
        private static int AbilityCurrencyReserve(BattleState s)
        {
            var heroes = s.LivingList(Team.Hero);
            if (!heroes.Exists(h => h.HpFraction < AbilityCurrencyReserveHp)) return 0;
            int reserve = 0;
            foreach (var h in heroes)
                for (int slot = 0; slot < h.Bar.Count; slot++)
                {
                    var status = BattleEngine.GetSlotStatus(s, h.Id, slot);
                    if ((status == SlotStatus.Ready || status == SlotStatus.Unaffordable) && IsHeal(BattleEngine.SlotAbility(s, h, slot)))
                        reserve = Math.Max(reserve, s.SlotPrice(h, slot));
                }
            return reserve;
        }

        private static bool IsHeal(AbilityDef a) => a != null && a.BaseHeal > 0 && a.Filter != TargetFilter.EnemyOnly;

        /// <summary>GG-T246: a debuff on a foe, valued by what it actually does rather than a flat +3.</summary>
        private static float DebuffValue(BuffDef d)
        {
            if (d.Kind != BuffKind.Debuff) return 0f;
            float v = 1f;
            if (d.HaltsTimeline || d.Immobile) v += 6f;
            if (d.TimelineSpeedMultiplier < 1f) v += 4f;
            if (d.IncomingDamageMultiplier > 1f) v += 4f;
            if (d.AccuracyMultiplier < 1f) v += 3f;
            if (d.BlocksSpells) v += 3f;
            if (d.OutgoingDamageMultiplier < 1f) v += 3f;
            if (d.DamagePerTick > 0) v += d.DamagePerTick * Math.Max(1, d.Duration) * 0.5f;
            return v;
        }

        /// <summary>GG-T246: a non-taunt buff on an ally in a close fight, valued by its numbers.</summary>
        /// <summary>GG-T3528: is a true-wound charge winding up on <paramref name="t"/> or beside it?</summary>
        private static bool WoundIncoming(BattleState s, Unit t)
        {
            foreach (var e in s.Timeline)
                if (e.Kind == TimelineKind.Cast && e.IsCharge && s.Content.TryAbility(e.AbilityId)?.TrueWound == true
                    && s.UnitById(e.TargetUnitId) is Unit aim && (aim == t || aim.IsAdjacentTo(t))) return true;
            return false;
        }

        private static float BuffValue(BuffDef d, Unit t, BattleState s)
        {
            float v = 1f;
            int turns = d.Unit == DurationUnit.Turns ? Math.Max(1, d.Duration) : 1;
            if (d.OutgoingDamageMultiplier > 1f) v += (d.OutgoingDamageMultiplier - 1f) * 10f * turns;
            bool exposed = false;
            foreach (var e in s.LivingList(Team.Enemy)) if (e.WeaponReaches(t)) { exposed = true; break; }
            if (d.IncomingDamageMultiplier < 1f) v += (1f - d.IncomingDamageMultiplier) * (exposed ? 15f : 4f);
            if (d.TakesTrueWound && WoundIncoming(s, t)) v += 8f; // GG-T3528
            if (d.HealPerTick > 0) v += d.HealPerTick * Math.Max(1, d.Duration) * 0.5f * (1f - t.HpFraction);
            if (d.TimelineSpeedMultiplier > 1f) v += (d.TimelineSpeedMultiplier - 1f) * 10f;
            if (d.AccuracyMultiplier > 1f) v += 2f;
            return v;
        }
    }
}
