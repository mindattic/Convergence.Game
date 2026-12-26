using System;
using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Core.Rules;

namespace Convergence.Core.Battle
{
    internal sealed partial class BattleRunner
    {
        /// <summary>
        /// An enemy turn, with its charge cooldowns counted down AFTER the turn (GG-T566). A charge with CooldownTurns = N
        /// sets the cooldown when it is queued; counting down at turn start (before PlanCast) made N=1 do nothing and N wait
        /// only N-1 turns. Now each of the next N turns is planned with the cooldown still above zero, and the turn after
        /// those can charge again. Only cooldowns already running when the turn began tick, so one set this turn doesn't.
        /// </summary>
        private void RunEnemyTurn(Unit enemy)
        {
            lifeStruck.Clear(); // GG-T3627: pincer Life is once per action
            lifeCharged.Clear();
            List<string> ticking = null;
            if (!enemy.IsRemains && !enemy.IsEgg && enemy.Cooldowns.Count > 0)
                foreach (var kv in enemy.Cooldowns)
                    if (kv.Value > 0) (ticking ??= new List<string>()).Add(kv.Key);
            RunEnemyTurnBody(enemy);
            if (ticking != null)
                foreach (var k in ticking)
                    if (enemy.Cooldowns.TryGetValue(k, out var cd) && cd > 0) enemy.Cooldowns[k] = cd - 1;
        }

        /// <summary>An enemy icon reached the trigger (§14): boss phases → skip/charge/trap/move → pincer or melee → end-of-turn ticks.</summary>
        private void RunEnemyTurnBody(Unit enemy)
        {
            MintTimeBank();
            Emit(new TurnStartedEvent { UnitId = enemy.Id });

            if (enemy.IsRemains)
            {
                if (enemy.RisesInTurns > 0) { enemy.RisesInTurns--; Callout("stirs", enemy.Id, ("name", Ref(enemy)), ("turns", enemy.RisesInTurns + 1)); return; }
                RiseAgain(enemy);
                return;
            }
            if (enemy.IsEgg) { Hatch(enemy); return; }
            enemy.TurnsTaken++;
            if (EnemyPlanner.Retreats(S, enemy) && !S.Units.Exists(u => u != enemy && u.Team == Team.Enemy && u.Alive && !u.IsRemains)) enemy.LoneRetreats++;
            firedThisAction.Clear(); // one enemy turn is one action for OncePerAction triggers (GG-T296)
            pushedThisAction.Clear(); // ...and for the one-push-per-target-per-action rule (§2.3)
            SnuffOnTiles(); // GG-T3296
            TriggersTurnStart(enemy);
            if (S.IsOver || !enemy.Alive) return;
            // A charge with CooldownTurns waits that many of the caster's own turns before it can be charged again
            // (GG-T283: templars charged Smite every turn from the board edge and never closed in). The countdown runs
            // after the turn, in RunEnemyTurn (GG-T566), so N means N full turns.

            // GG-T3725: a hatchling (NoLoot) never lays, so one naga makes at most one more per egg and no brood feeds itself.
            if (!string.IsNullOrEmpty(enemy.Def.LaysEgg) && !enemy.NoLoot && enemy.TurnsTaken % Math.Max(1, enemy.Def.EggInterval) == 0)
                LayEgg(enemy);

            var phase = AdvanceBossPhases(enemy);
            if (S.IsOver || !enemy.Alive) return;

            if (enemy.IsImmobile)
            {
                Emit(new TurnSkippedEvent { UnitId = enemy.Id, Reason = enemy.HasBuff("sleep") ? "asleep" : "immobile" });
                EndEnemyTurn(enemy);
                return;
            }

            if (enemy.IsFrightened && !enemy.IsSnakeMember && !enemy.IsRooted) { FleeTurn(enemy); return; } // GG-T916

            if (RuleBreakBeforeTurn(enemy)) return;
            if (BrainTurn(enemy)) return;

            // GG-T306 (§14.1.3): a pincer-capable foe engineers pincers — a walk that completes one now beats a charge.
            var pincerPlan = EnemyPlanner.PlanPincer(S, enemy);
            if (pincerPlan != null && pincerPlan.Kind == PincerPlanKind.Complete) { FollowPincerPlan(enemy, pincerPlan); return; }
            if (TryStrikeAfterimage(enemy)) return; // GG-T867: a Speedster's afterimage in reach draws the attack (Taunting)

            bool alreadyCasting = S.CastEntryOf(enemy.Id) != null;
            var charge = alreadyCasting ? null : EnemyPlanner.PlanCast(S, enemy, phase?.PrefersCharge ?? false);
            if (charge != null)
            {
                QueueCharge(enemy, charge);
                EndEnemyTurn(enemy);
                return;
            }

            if (TrySabotage(enemy)) return; // GG-T903: a tech gremlin turns a hero's gadget, or closes on one it can see
            if (TryBury(enemy)) { EndEnemyTurn(enemy); return; } // GG-T900: a sapper plants a buried charge on the party's way
            if (TryRune(enemy)) return; // GG-T902: a Choir singer paints, walks to or holds its rune circle
            if (TryBurrow(enemy)) { EndEnemyTurn(enemy); return; } // GG-T901: a scorpion goes under and ambushes the nearest hero
            if (TryLob(enemy)) { EndEnemyTurn(enemy); return; } // GG-T894: a slime vomits a glob instead of closing in
            if (TryLayTrap(enemy)) { EndEnemyTurn(enemy); return; }
            if (pincerPlan != null) { FollowPincerPlan(enemy, pincerPlan); return; } // set up an end or join as a supporter

            var stood = enemy.Pos;
            MarchEnemy(enemy);
            if (!enemy.Alive || S.IsOver) return;

            TurnCoilRound(enemy, enemy.Pos != stood);
            EnemyAttack(enemy);
            if (CheckEnd()) return;
            EndEnemyTurn(enemy);
        }

        /// <summary>GG-T3834: an idle coil's head and tail trade ends, so the head comes out where the tail lay (and strikes if a
        /// hero stands there). The body keeps its tiles, so no other unit or item is touched.</summary>
        private void TurnCoilRound(Unit head, bool moved)
        {
            if (moved || head.MoveTiles <= 0 || head.IsRooted || EnemyPlanner.HeroAdjacent(S, head)) { head.IdleTurns = 0; return; }
            head.IdleTurns++; // every foe counts: EnemyPlanner.PlanStep reads it for hazards (GG-T3835)
            // GG-T3841: every third idle turn, and the count runs on: a reset here kept a cornered coil from ever wading out.
            if (head.SnakeHeadId != head.Id || head.IdleTurns % BattleConfig.CoilTurnsRoundAfter != 0) return;
            var coil = S.Units.FindAll(u => u.Alive && u.SnakeHeadId == head.Id);
            if (coil.Count < 2) return;
            coil.Sort((a, b) => a.SnakeIndex.CompareTo(b.SnakeIndex));
            Callout("turns-round", head.Id, ("name", Ref(head)));
            var tiles = coil.ConvertAll(u => u.Pos);
            for (int i = 0; i < coil.Count; i++) coil[i].Pos = tiles[coil.Count - 1 - i];
            for (int i = 0; i < coil.Count; i++)
                if (coil[i].Pos != tiles[i]) Emit(new SteppedEvent { UnitId = coil[i].Id, From = tiles[i], To = coil[i].Pos });
            RegionEnter(head);
        }

        /// <summary>GG-T916: a frightened foe spends its turn running from its fear source - up to MoveRange steps, each
        /// on the axis that puts the most ground between them first, only ever widening the gap - then the fear is spent.
        /// No attack. Deterministic (no Rng).</summary>
        private void FleeTurn(Unit enemy)
        {
            var src = FearSourceOf(enemy);
            if (src != null)
            {
                int steps = Math.Max(0, enemy.MoveTiles);
                for (int i = 0; i < steps && enemy.Alive && !S.IsOver; i++)
                {
                    int dist = enemy.DistanceTo(src);
                    int dx = enemy.Pos.X - src.Pos.X, dy = enemy.Pos.Y - src.Pos.Y;
                    var xStep = new Coord(dx >= 0 ? 1 : -1, 0);
                    var yStep = new Coord(0, dy >= 0 ? 1 : -1);
                    var first = Math.Abs(dx) >= Math.Abs(dy) ? xStep : yStep;
                    var second = first == xStep ? yStep : xStep;
                    if (!FleeStep(enemy, src, enemy.Pos + first, dist) && !FleeStep(enemy, src, enemy.Pos + second, dist)) break;
                }
                if (!enemy.Alive || S.IsOver) return;
            }
            Callout("flees", enemy.Id, ("name", Ref(enemy)));
            RemoveBuffsWhere(enemy, b => b.Def.Frightens, "spent");
            if (CheckEnd()) return;
            EndEnemyTurn(enemy);
        }

        private bool FleeStep(Unit enemy, Unit src, Coord to, int dist)
        {
            if (!BattleState.InBounds(to)) return false;
            int after = int.MaxValue; // the footprint's distance to the source were it standing at `to`
            for (int y = 0; y < enemy.H; y++)
                for (int x = 0; x < enemy.W; x++)
                    foreach (var t in src.Tiles()) after = Math.Min(after, new Coord(to.X + x, to.Y + y).Manhattan(t));
            return after > dist && StepEnemy(enemy, to);
        }

        /// <summary>
        /// Brains that change the shape of a turn (§14.6): Skirmishers strike first and dart away; Blinkers (every 2nd
        /// turn) and Burrowers (every 3rd) vanish and reappear beside their prey, then strike. True = the turn is done.
        /// </summary>
        private bool skirmishing;

        private bool BrainTurn(Unit enemy)
        {
            var brain = enemy.Def.Brain;
            bool heroAdjacent = EnemyPlanner.HeroAdjacent(S, enemy);
            if (brain == Brain.Skirmisher && heroAdjacent && !enemy.IsMultiTile)
            {
                // A glancing blow on the way out (×0.8), and only one tile of retreat — close enough to be punished
                // (records showed two-tile darts made skirmishers unpincerable, §22.6).
                skirmishing = true;
                EnemyAttack(enemy);
                skirmishing = false;
                if (CheckEnd() || !enemy.Alive) return true;
                var away = EnemyPlanner.PlanRetreat(S, enemy);
                if (away != enemy.Pos) StepEnemy(enemy, away);
                Callout("darts-away", enemy.Id, ("name", Ref(enemy)));
                EndEnemyTurn(enemy);
                return true;
            }
            bool blink = brain == Brain.Blinker && enemy.TurnsTaken % 2 == 0;
            bool burrow = brain == Brain.Burrower && enemy.TurnsTaken % 3 == 0;
            if ((blink || burrow) && !heroAdjacent && !enemy.IsMultiTile)
            {
                var target = EnemyPlanner.PickTarget(S, enemy);
                var spot = target == null ? null : EnemyPlanner.SurfaceBeside(S, enemy, target);
                if (spot == null) return false;
                if (RootsHold(enemy, spot.Value)) return false; // GG-T912: rooted, no blink or burrow
                var from = enemy.Pos;
                if (!Relocate(enemy, spot.Value)) return false;
                Emit(new TeleportedEvent { UnitId = enemy.Id, From = from, To = spot.Value });
                ShovePickupsUnder(enemy, from); // SurfaceBeside never picks a pickup tile; the net costs nothing
                if (burrow) Callout("bursts-up-below", enemy.Id, ("name", Ref(enemy)));
                else Callout("blinks-beside", enemy.Id, ("name", Ref(enemy)), ("target", Ref(target)));
                EnemyAttack(enemy);
                if (CheckEnd()) return true;
                EndEnemyTurn(enemy);
                return true;
            }
            return false;
        }

        /// <summary>
        /// GG-T306: walk a <see cref="PincerPlan"/> step by step — into an empty tile like any step, or swapping with the
        /// one-tile unit there (ally or hero), which takes the tile just left, exactly like a hero drag (§1.1) — then
        /// strike (closing the pincer if it now stands at an end) and end the turn.
        /// </summary>
        private void FollowPincerPlan(Unit enemy, PincerPlan plan)
        {
            if (plan.Swapped.Count > 0) Callout("maneuvers", enemy.Id, ("name", Ref(enemy)));
            foreach (var next in plan.Path)
                if (!enemy.Alive || S.IsOver || !SwapStepEnemy(enemy, next) || enemy.Pos != next) break; // GG-T869: a fall ends the walk
            if (!enemy.Alive || S.IsOver) return;
            EnemyAttack(enemy);
            if (CheckEnd()) return;
            EndEnemyTurn(enemy);
        }

        /// <summary>One cardinal step for a 1×1 foe that may swap: an empty tile is an ordinary <see cref="StepEnemy"/>;
        /// an occupied one swaps the occupant into the tile just left (the only tile this step frees, §1.1.3).</summary>
        private bool SwapStepEnemy(Unit enemy, Coord next)
        {
            var occ = S.UnitAt(next);
            if (occ == null) return StepEnemy(enemy, next);
            if (RootsHold(enemy, next) || HeldFast(occ, next, enemy)) return false; // GG-T912; GG-T882: nor a braced hero
            if (enemy.IsMultiTile || !enemy.Pos.IsCardinalNeighbor(next) || !PincerPlanner.Swappable(occ, enemy, enemy.Pos)) return false;
            var from = enemy.Pos;
            if (!Relocate(enemy, next, o => o == occ)) return false;
            Emit(new SteppedEvent { UnitId = enemy.Id, From = from, To = next });
            // The occupant takes the freed tile first, then the trail paints it (GG-T370): painted first, a blocking trail
            // would make `from` unwalkable and strand the occupant on the swapper's tile.
            if (!Relocate(occ, from)) { RegionTrail(enemy, from); return true; }
            Emit(new DisplacedEvent { UnitId = occ.Id, From = next, To = from, ByUnitId = enemy.Id });
            RegionTrail(enemy, from);
            ShovePickupsUnder(occ, next);
            if (BreaksOnMove(occ)) RemoveBuffsWhere(occ, b => b.Def.BreaksOnMove, "moved");
            TriggerTrap(occ); // a hero shoved onto a trap springs it (§14.2), as when a drag displaces it
            RegionEnter(enemy); // GG-T359
            return true;
        }

        /// <summary>A Hopper's two-tile leap (over a unit, a block or nothing).</summary>
        private bool LeapEnemy(Unit enemy, Coord dest)
        {
            var from = enemy.Pos;
            if (RootsHold(enemy, dest)) return false; // GG-T912: no leap off a rooted tile
            if (from.Manhattan(dest) != 2 || enemy.IsMultiTile || !FootprintOpen(enemy, dest)) return false; // never onto a unit or a movable
            if (!Relocate(enemy, dest)) return false;
            Emit(new SteppedEvent { UnitId = enemy.Id, From = from, To = dest });
            ShovePickupsUnder(enemy, from);
            LeaveTrail(enemy, from);
            RegionTrail(enemy, from); // GG-T370: a hazard trail on the tile it left
            RegionEnter(enemy); // GG-T359
            return true;
        }

        /// <summary>Trail kits (slime, mire, quicksand): the tile just left becomes a trap; at most 3 per enemy, oldest first.</summary>
        private void LeaveTrail(Unit enemy, Coord from)
        {
            if (string.IsNullOrEmpty(enemy.Def.Trail) || !C.Traps.ContainsKey(enemy.Def.Trail)) return;
            if (!S.FreeForItem(from)) return;
            var mine = S.Traps.FindAll(t => t.OwnerId == enemy.Id);
            if (mine.Count >= 3) S.Traps.Remove(mine[0]);
            S.Traps.Add(new Trap { At = from, TrapId = enemy.Def.Trail, OwnerId = enemy.Id });
            Emit(new TrapPlacedEvent { ById = enemy.Id, At = from, TrapId = enemy.Def.Trail });
        }

        /// <summary>Remains whose turn arrives raise their owner on the same tile at half HP, once: the risen foe pays out
        /// nothing and leaves no remains when it falls again (GG-T3683).</summary>
        private void RiseAgain(Unit remains)
        {
            var def = C.TryClass(remains.RisesAs);
            var at = remains.Pos;
            RemoveFromBoard(remains);
            if (def == null) return;
            var u = SpawnEnemy(def, remains.RisesLevel, at.X, at.Y);
            if (u == null) return;
            u.Hp = u.HalfMaxHp;
            u.NoLoot = true;
            u.AlreadyLooted = true; // GG-T3683: it rises once; its second death leaves no remains
            Emit(new RoseAgainEvent { RemainsId = remains.Id, UnitId = u.Id, At = u.Pos });
            Callout("rises-again", u.Id, ("name", Ref(u)));
        }

        /// <summary>An egg layer drops a solid egg (§14.8) on a free adjacent tile; it hatches when its own turn arrives.</summary>
        private void LayEgg(Unit layer)
        {
            var def = C.TryClass(layer.Def.LaysEgg);
            if (def == null) return;
            // Beside the layer's whole footprint, on a tile a spawn may take (no unit, movable or trap) — otherwise
            // SpawnEnemy would quietly fall back to a random tile across the board (GG-T97).
            int ew = Math.Max(1, def.Footprint?.W ?? 1), eh = Math.Max(1, def.Footprint?.H ?? 1);
            var spots = new List<Coord>();
            foreach (var t in layer.Tiles())
                foreach (var d in Coord.Cardinals)
                {
                    var c = t + d;
                    if (!layer.Occupies(c) && !spots.Contains(c) && FootprintFree(c, ew, eh)) spots.Add(c);
                }
            if (spots.Count == 0) return;
            var at = spots[S.Rng.Range(0, spots.Count)];
            var egg = SpawnEnemy(def, layer.Level, at.X, at.Y);
            if (egg == null) return;
            egg.RisesAs = layer.Def.Id;
            egg.RisesLevel = layer.Level;
            Emit(new EggLaidEvent { EggId = egg.Id, FromUnitId = layer.Id, At = egg.Pos });
            Callout("lays-egg", layer.Id, ("name", Ref(layer)));
        }

        /// <summary>An egg whose turn arrives hatches into its real enemy on the same tile, at full HP.</summary>
        private void Hatch(Unit egg)
        {
            var def = C.TryClass(egg.RisesAs);
            var at = egg.Pos;
            RemoveFromBoard(egg);
            if (def == null) return;
            var u = SpawnEnemy(def, egg.RisesLevel, at.X, at.Y);
            if (u == null) return;
            u.NoLoot = true; // GG-T3725: the layer's own kill pays; waiting on eggs is no farm
            Emit(new EggHatchedEvent { EggId = egg.Id, UnitId = u.Id, At = u.Pos });
            Callout("hatches", u.Id, ("name", Ref(u)));
        }

        /// <summary>A foe's march (GG-T3414: its turn and a TwinTurn's second one): up to MoveRange steps along
        /// <see cref="EnemyPlanner.PlanStep"/>, a two-tile plan a leap, stopping when the plan holds still or a step fails.</summary>
        private void MarchEnemy(Unit enemy)
        {
            int steps = Math.Max(0, enemy.MoveTiles);
            for (int i = 0; i < steps && enemy.Alive && !S.IsOver; i++)
            {
                var dest = EnemyPlanner.PlanStep(S, enemy);
                if (dest == enemy.Pos) break;
                if (dest.Manhattan(enemy.Pos) == 2 ? !LeapEnemy(enemy, dest) : !StepEnemy(enemy, dest)) break;
            }
        }

        private void EndEnemyTurn(Unit enemy)
        {
            ResolvePlatePushes(); // GG-T3245: a plate a counter broke this turn shoves before the foe turns its walls
            if (enemy.Alive) TurnWalls(enemy);
            // ActionEnd, then TurnEnd passives (Regenerate knits 6% of MaxHP at the end of its own turn) — GG-T296.
            if (enemy.Alive) Fire(TriggerOn.ActionEnd, enemy, new TriggerContext());
            if (enemy.Alive) Fire(TriggerOn.TurnEnd, enemy, new TriggerContext());
            if (enemy.Alive) TickTurnBuffs(enemy, false);
            CheckEnd();
        }

        private BossPhaseDef AdvanceBossPhases(Unit enemy)
        {
            var phases = enemy.Def.BossPhases;
            if (phases == null || phases.Count == 0) return null;
            while (enemy.BossPhase + 1 < phases.Count && enemy.HpFraction <= phases[enemy.BossPhase + 1].HpThreshold)
            {
                enemy.BossPhase++;
                var ph = phases[enemy.BossPhase];
                Emit(new BossPhaseEvent { UnitId = enemy.Id, Phase = enemy.BossPhase, Text = ph.Announce });
                if (!string.IsNullOrEmpty(ph.Announce)) Announce(ph.Announce, enemy.Id);
                var a = C.TryAbility(ph.OnEnterAbility);
                if (a != null) ResolveAbility(enemy, a, enemy.Pos, enemy);
                if (S.IsOver || !enemy.Alive) return null;
            }
            return enemy.BossPhase >= 0 ? phases[enemy.BossPhase] : null;
        }

        /// <summary>GG-T3645 (RESOURCE_REWORK decision 6): a foe pays for an ability as it starts, as a hero does: under the Life
        /// rules a skill's charge empties and a spell's Life cost leaves it (<see cref="PayResource"/>, the life-price float), so a
        /// boss that casts visibly weakens itself; with the team bar on, its CooldownTurns countdown starts as before.</summary>
        private void FoePays(Unit enemy, AbilityDef a)
        {
            if (LifeRules.On) PayResource(enemy, a);
            else if (a.CooldownTurns > 0) enemy.Cooldowns[a.Id] = a.CooldownTurns;
        }

        /// <summary>GG-T3645: a foe's kit (its charge and class abilities) recharges from its first tick on the board, from
        /// <see cref="BattleConfig.SkillStartCharge"/> as a hero's slotted skills do; its charge from <see cref="BattleConfig.FoeChargeStart"/>.</summary>
        private void TrackFoeKit(Unit foe)
        {
            if (foe?.Def == null) return;
            if (!string.IsNullOrEmpty(foe.Def.ChargeAbility)) LifeRules.Track(foe, C.TryAbility(foe.Def.ChargeAbility));
            if (foe.Def.Abilities != null)
                foreach (var id in foe.Def.Abilities) LifeRules.Track(foe, C.TryAbility(id));
        }

        private void QueueCharge(Unit enemy, ChargePlan plan)
        {
            int ticks = Formulas.SecondsToTicks(plan.Ability.CastTime > 0f ? plan.Ability.CastTime : BattleConfig.DefaultChargeCastSeconds);
            var entry = new TimelineEntry
            {
                Id = S.NextEntryId++,
                Kind = TimelineKind.Cast,
                OwnerId = enemy.Id,
                AbilityId = plan.Ability.Id,
                CasterTeam = Team.Enemy,
                TargetUnitId = plan.Target.Id,
                TargetTile = plan.Target.Pos,
                TotalCastTicks = ticks,
                RemainingTicks = ticks,
                IsCharge = true,
                ChargeShape = plan.Shape,
                LineTiles = plan.Shape == ChargeShape.Line ? plan.Line : null,
            };
            S.Timeline.Add(entry);
            NoteRecover(enemy, plan.Ability); // GG-T318: winding up a heavy charge costs its recovery now
            FoePays(enemy, plan.Ability);
            Emit(new CastQueuedEvent { EntryId = entry.Id, CasterId = enemy.Id, AbilityId = plan.Ability.Id, Ticks = ticks, IsCharge = true, LineTiles = entry.LineTiles, TargetUnitId = plan.Target.Id, TargetTile = plan.Target.Pos });
            Callout("charging", enemy.Id, ("name", Ref(enemy)), ("ability", plan.Ability.Name));
        }

        /// <summary>GG-T894 (§14.23): the foe lobs its glob (<see cref="EnemyPlanner.PlanLob"/>) onto a free tile near the
        /// party: the ability resolves there at once (its rule effects paint the mark) and starts its cooldown.</summary>
        private bool TryLob(Unit enemy)
        {
            var plan = EnemyPlanner.PlanLob(S, enemy);
            if (plan == null) return false;
            var (a, at) = plan.Value;
            FoePays(enemy, a);
            Callout("ability-called", enemy.Id, ("ability", a.Name));
            ResolveAbility(enemy, a, at, null);
            return true;
        }

        /// <summary>GG-T900 (§14.23): the sapper plants its buried charge (<see cref="EnemyPlanner.PlanBury"/>) on a hero's
        /// approach lane: the ability resolves there at once (its rule effects paint the mark, owned by the foes' side, seen
        /// by all for its VisibleSeconds and then by the foes only) and starts its cooldown.</summary>
        private bool TryBury(Unit enemy)
        {
            var plan = EnemyPlanner.PlanBury(S, enemy);
            if (plan == null) return false;
            var (a, at) = plan.Value;
            FoePays(enemy, a);
            Callout("ability-called", enemy.Id, ("ability", a.Name));
            ResolveAbility(enemy, a, at, null);
            return true;
        }

        /// <summary>GG-T903 (§14.23): the tech gremlin's sabotage turn (<see cref="EnemyPlanner.PlanSabotage"/>): beside a
        /// gadget of the party's it turns it (the ability resolves on it at once and starts its cooldown); otherwise it walks
        /// toward one it can see (re-planning each step, up to MoveRange) and turns it if it gets there, else a walker still
        /// strikes an adjacent hero. True = the turn is done.</summary>
        private bool TrySabotage(Unit enemy)
        {
            var plan = EnemyPlanner.PlanSabotage(S, enemy);
            if (plan == null) return false;
            int steps = Math.Max(1, enemy.MoveTiles);
            for (int i = 0; i < steps && plan != null && plan.Kind == SabotagePlanKind.Walk && enemy.Alive && !S.IsOver; i++)
            {
                if (!StepEnemy(enemy, plan.At)) break;
                plan = EnemyPlanner.PlanSabotage(S, enemy);
            }
            if (!enemy.Alive || S.IsOver) return true;
            if (plan != null && plan.Kind == SabotagePlanKind.Sabotage)
            {
                var a = plan.Ability;
                FoePays(enemy, a);
                Callout("foe-ability", enemy.Id, ("name", Ref(enemy)), ("ability", a.Name));
                ResolveAbility(enemy, a, plan.At, null);
            }
            else EnemyAttack(enemy);
            if (CheckEnd()) return true;
            EndEnemyTurn(enemy);
            return true;
        }

        private bool TryLayTrap(Unit enemy)
        {
            if (enemy.Def.Trap == null || !C.Traps.TryGetValue(enemy.Def.Trap, out var trap)) return false;
            if (EnemyPlanner.HeroAdjacent(S, enemy)) return false;
            if (!S.Rng.Chance(trap.LayChance)) return false;
            var spots = new List<Coord>();
            foreach (var d in Coord.Cardinals)
            {
                var c = enemy.Pos + d;
                if (S.FreeForItem(c)) spots.Add(c);
            }
            if (spots.Count == 0) return false;
            var at = spots[S.Rng.Range(0, spots.Count)];
            S.Traps.Add(new Trap { At = at, TrapId = trap.Id, OwnerId = enemy.Id });
            Emit(new TrapPlacedEvent { ById = enemy.Id, At = at, TrapId = trap.Id });
            return true;
        }

        /// <summary>One cardinal step. 1×1 enemies step into free tiles; multi-tile bosses shove heroes behind them (§1.5 rule 3); snake bodies follow the head.</summary>
        private bool StepEnemy(Unit enemy, Coord dest)
        {
            var delta = dest - enemy.Pos;
            if (Math.Abs(delta.X) + Math.Abs(delta.Y) != 1) return false;
            if (RootsHold(enemy, dest)) return false; // GG-T912
            var from = enemy.Pos;

            if (enemy.IsMultiTile)
            {
                if (!EnemyPlanner.FootprintStepLegal(S, enemy, dest)) return false;
                // Heroes in the entered tiles are swapped to the tile the body vacates on that lane.
                var shoves = new List<(Unit hero, Coord to)>();
                for (int dy = 0; dy < enemy.H; dy++)
                    for (int dx = 0; dx < enemy.W; dx++)
                    {
                        var entered = new Coord(dest.X + dx, dest.Y + dy);
                        if (enemy.Occupies(entered)) continue;
                        var occ = S.UnitAt(entered);
                        if (occ == null) continue;
                        if (!occ.IsHero) return false;
                        if (HeldFast(occ, entered, enemy)) return false; // GG-T912: a rooted (GG-T882: or braced) hero holds the body off
                        shoves.Add((occ, VacatedTile(enemy, from, delta, entered)));
                    }
                // Each shoved hero (and movable) takes the tile the body vacates on its own lane: one entered tile per
                // lane, one vacated tile per lane, so no two of them can ever be sent to the same tile (GG-T97).
                var shoved = new HashSet<Unit>();
                foreach (var sh in shoves) shoved.Add(sh.hero);
                if (!Relocate(enemy, dest, shoved.Contains, movablesYield: true)) return false;
                Emit(new SteppedEvent { UnitId = enemy.Id, From = from, To = dest });
                foreach (var mv in S.Movables.ToArray())
                    if (enemy.Occupies(mv.Pos) && !OccupiedBefore(enemy, from, mv.Pos))
                        ShoveMovable(mv, VacatedTile(enemy, from, delta, mv.Pos), enemy);
                // A pickup on an entered tile goes to the tile vacated on its own lane, like a movable (GG-T228).
                ShovePickupsUnder(enemy, from, t => VacatedTile(enemy, from, delta, t));
                foreach (var (hero, to) in shoves)
                {
                    var hf = hero.Pos;
                    if (!Relocate(hero, to)) continue;
                    Emit(new DisplacedEvent { UnitId = hero.Id, From = hf, To = to, ByUnitId = enemy.Id });
                    if (BreaksOnMove(hero)) RemoveBuffsWhere(hero, b => b.Def.BreaksOnMove, "moved");
                    TriggerTrap(hero);
                }
                RegionEnter(enemy); // GG-T359
                return true;
            }

            if (S.UnitAt(dest) != null || !S.Walkable(dest)) return false;
            var pushedTile = S.MovableAt(dest);
            if (!Relocate(enemy, dest, movablesYield: true)) return false;
            Emit(new SteppedEvent { UnitId = enemy.Id, From = from, To = dest });
            // A movable is pushed like an actor, into the tile just left - for a snake, the tile its tail just left,
            // since the body slides into every tile the head vacates (GG-T97: it used to land under segment 1).
            var vacated = enemy.SnakeHeadId == enemy.Id ? FollowSnake(enemy, from) : from;
            if (pushedTile != null) ShoveMovable(pushedTile, vacated, enemy);
            ShovePickupsUnder(enemy, vacated); // a pickup is shoved exactly like the movable (GG-T228)
            LeaveTrail(enemy, from);
            RegionTrail(enemy, from); // GG-T370: a hazard trail on the tile it left
            RegionEnter(enemy); // GG-T359
            return true;
        }

        /// <summary>
        /// A movable tile is displaced like an actor: it takes the tile its pusher just left (§1.1.2). Two items never
        /// share a tile (§1.1.3, GG-T129), so if that tile holds a pickup (only a hero-swap worst case since GG-T228 —
        /// no unit stands on a pickup) the movable slides on to the nearest open, item-free tile instead.
        /// </summary>
        private void ShoveMovable(MovableTile mv, Coord to, Unit by)
        {
            if (!PickupBlocksMovable(to) && MoveMovable(mv, to, by)) return;
            // Its own lane is taken by a pickup (or, a bug, by a unit): never leave it under a unit or on another item.
            var best = NearestMovableSpot(mv, to);
            if (best != null) MoveMovable(mv, best.Value, by);
            else S.Movables.Remove(mv);
        }

        private static bool OccupiedBefore(Unit u, Coord anchor, Coord c) =>
            c.X >= anchor.X && c.X < anchor.X + u.W && c.Y >= anchor.Y && c.Y < anchor.Y + u.H;

        /// <summary>For a footprint stepping by <paramref name="delta"/>, the tile it vacates on the same lane as <paramref name="entered"/>.</summary>
        private static Coord VacatedTile(Unit u, Coord from, Coord delta, Coord entered)
        {
            if (delta.X > 0) return new Coord(from.X, entered.Y);
            if (delta.X < 0) return new Coord(from.X + u.W - 1, entered.Y);
            if (delta.Y > 0) return new Coord(entered.X, from.Y);
            return new Coord(entered.X, from.Y + u.H - 1);
        }

        /// <summary>Body segments slide into the tile ahead of them; returns the last tile vacated (the tail's old tile).</summary>
        private Coord FollowSnake(Unit head, Coord headFrom)
        {
            var members = new List<Unit>();
            foreach (var u in S.Units)
                if (u.Alive && u.SnakeHeadId == head.Id && u.SnakeIndex > 0) members.Add(u);
            members.Sort((a, b) => a.SnakeIndex.CompareTo(b.SnakeIndex));
            var trail = headFrom;
            foreach (var m in members)
            {
                var prev = m.Pos;
                if (!FootprintOpen(m, trail) || !Relocate(m, trail)) break;
                Emit(new SteppedEvent { UnitId = m.Id, From = prev, To = trail });
                trail = prev;
            }
            return trail;
        }

        /// <summary>Sentient enemies resolve any pincer they're part of; otherwise melee the adjacent hero their personality picks.</summary>
        private void EnemyAttack(Unit enemy)
        {
            if (enemy.CanPincer && !enemy.IsMultiTile)
            {
                var pincers = PincerDetector.Detect(S, Team.Enemy, enemy);
                bool any = false;
                foreach (var p in pincers) if (p.A == enemy || p.B == enemy) any = true;
                if (any)
                {
                    Callout("pincers", enemy.Id, ("name", Ref(enemy)));
                    ResolvePincers(Team.Enemy, enemy, enemy);
                    return;
                }
            }
            var adjacent = new List<Unit>();
            foreach (var h in S.Units)
                if (h.Alive && h.IsHero && enemy.IsAdjacentTo(h)) adjacent.Add(h);
            var target = EnemyPlanner.PickFrom(S, enemy, adjacent);
            if (target == null && enemy.IsRanged)
            {
                var shot = EnemyPlanner.RangedTarget(S, enemy);
                if (shot != null)
                {
                    Strike(enemy, shot, 1f, BlowKind.Ranged);
                }
                return;
            }
            if (target == null) return;
            // One melee swing through the shared blow (GG-T296): Counter Attack, Lifesteal and Double Attack's
            // follow-up are its triggers, not code here.
            Strike(enemy, target, 1f, BlowKind.Melee);
        }

        // ── GG-T897 (§14.18): the Herd's rage - a raging Gorer's Bull Rush carries the bull down its line ──

        /// <summary>
        /// A raging caster (<see cref="Unit.IsRaging"/>) of a marked line charge runs the line itself instead of only
        /// trampling it: it charges from its tile along the marked tiles to the board's edge, stopping in front of the
        /// first barricade (<see cref="RegionBoard.StopsCharge"/>, which takes its knock as ever), stone (a block or any
        /// unwalkable tile), Heavy or immovable unit, or any unit that isn't a hero. Every hero in its path is trampled
        /// (the charge's ordinary blow) and knocked aside to a free tile beside the line (left of the run first, then
        /// right); a hero who can't be knocked aside (Rooted, Heavy, or boxed in) is trampled and stops the bull in front
        /// of it. A Rooted bull can't start the run (the plain trample resolves instead). False (nothing done) when the
        /// rush doesn't apply, so the caller resolves the charge as usual.
        /// </summary>
        private bool RagingRush(Unit caster, AbilityDef a, TimelineEntry cast)
        {
            if (cast.ChargeShape != ChargeShape.Line || cast.LineTiles == null || cast.LineTiles.Count == 0) return false;
            if (!caster.Alive || !caster.IsRaging || caster.IsMultiTile || caster.IsSnakeMember) return false;
            if (RootsHold(caster, caster.Pos)) return false; // a rooted bull can't start the run
            var dir = cast.LineTiles[0] - caster.Pos;
            if (Math.Abs(dir.X) + Math.Abs(dir.Y) != 1) return false; // shoved off its line since it was marked
            var path = new List<Coord>();
            var victims = new List<Unit>();
            Coord? wall = null;
            var expect = caster.Pos;
            foreach (var tile in cast.LineTiles)
            {
                if (tile != expect + dir) break; // the marked line stops being a straight run from here
                expect = tile;
                if (RegionBoard.StopsCharge(S, tile)) { wall = tile; break; }
                if (!S.Walkable(tile)) break; // stone
                var u = S.UnitAt(tile);
                if (u != null)
                {
                    if (!u.IsHero || !u.Alive) break; // a Heavy foe, a crewmate, a corpse: it pulls up short
                    if (!u.IsProne) victims.Add(u); // GG-T2573: a prone hero is knocked aside (or stops the bull) untrampled
                    if (RushAside(u, dir) == null) // it can't be knocked aside: trampled, and the bull stops
                    {
                        if (AnchorStance.BracedBy(S, u, caster) != null) Callout("braced", u.Id); // GG-T882: held by an Anchor Stance
                        break;
                    }
                }
                path.Add(tile);
            }
            var from = caster.Pos;
            var resolved = new AbilityResolvedEvent { CasterId = caster.Id, AbilityId = a.Id, Anchor = cast.TargetTile };
            foreach (var t in path) resolved.Tiles.Add(t);
            foreach (var v in victims) if (!path.Contains(v.Pos)) resolved.Tiles.Add(v.Pos);
            foreach (var v in victims) resolved.Targets.Add(v.Id);
            Emit(resolved);
            Emit(new RampagedEvent { UnitId = caster.Id, AbilityId = a.Id, From = from, Path = new List<Coord>(path), Trampled = victims.ConvertAll(v => v.Id) });
            Callout("rampage", caster.Id);
            if (wall.HasValue) BashWall(wall.Value, caster);
            if (victims.Count > 0) TrampleVictims(caster, a, victims);
            foreach (var tile in path)
            {
                if (S.IsOver || !caster.Alive || caster.IsRooted) break;
                var occ = S.UnitAt(tile);
                if (occ != null)
                {
                    if (!occ.IsHero || !occ.Alive) break;
                    var aside = RushAside(occ, dir);
                    if (aside == null) break;
                    var hf = occ.Pos;
                    if (!Relocate(occ, aside.Value)) break;
                    Emit(new DisplacedEvent { UnitId = occ.Id, From = hf, To = aside.Value, ByUnitId = caster.Id });
                    Callout("knocked-aside", occ.Id);
                    NoteShove(caster, occ);
                    ShovePickupsUnder(occ, hf);
                    if (BreaksOnMove(occ)) RemoveBuffsWhere(occ, b => b.Def.BreaksOnMove, "moved");
                    TriggerTrap(occ);
                    if (S.IsOver || !caster.Alive || S.UnitAt(tile) != null) break;
                }
                if (!StepEnemy(caster, tile) || caster.Pos != tile) break;
            }
            if (victims.Count == 0 && path.Count == 0 && !wall.HasValue) Callout("dodged", caster.Id);
            return true;
        }

        /// <summary>GG-T897: the free tile beside a raging bull's line (running along <paramref name="dir"/>) that the
        /// hero <paramref name="h"/> is knocked aside to - its left first, then its right - or null when it can't be
        /// moved (Rooted, Heavy, immovable, GG-T882: braced beside an Anchor Stance) or both sides are stone, wall, a unit,
        /// a movable or a hole.</summary>
        private Coord? RushAside(Unit h, Coord dir)
        {
            if (h == null || !h.Alive || h.WontBudge || h.IsRooted || AnchorStance.BracedBy(S, h) != null) return null;
            foreach (var side in new[] { new Coord(-dir.Y, dir.X), new Coord(dir.Y, -dir.X) })
            {
                var c = h.Pos + side;
                var m = S.Region.At(c);
                if (!S.FreeToEnter(c) || (m != null && m.Blocks)) continue;
                return c;
            }
            return null;
        }
    }
}
