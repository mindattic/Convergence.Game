using System;
using Convergence.Core.Content;

namespace Convergence.Core.Battle
{
    /// <summary>GG-T3685 (BIBLE 22.10): a lone hero that can do a foe no lasting harm, nor be worn down, tires until it falls, so the
    /// battle always ends. A starting Knight alone (Shove refused by plate and by heavy foes, Knight's Oath only wards,
    /// Regenerate knits 6% a turn) stood against one Templar forever.</summary>
    internal sealed partial class BattleRunner
    {
        /// <summary>Marks harm done to a foe while a hero stands alone. Lasting harm (its fall, a plate pip off, a new lowest HP) and a
        /// new wave start both counts over; harm it can heal back, or a buff of its own stripped or spent (a ward), only the
        /// quiet one. Not a buff that ran out by itself, nor a foe paying Life for its own spell.</summary>
        private void NoteLoneHarm(BattleEvent e)
        {
            if (S.LoneQuietSince < 0) return;
            switch (e)
            {
                case WaveStartedEvent _: RestLoneHero(true); break;
                case DiedEvent k when k.Team == Team.Enemy: RestLoneHero(true); break; // a pit takes a foe with no damage
                case PlateHitEvent p when p.Amount > 0 && IsFoe(p.UnitId): RestLoneHero(true); break;
                case BuffRemovedEvent b when b.Reason != "expired" && C.TryBuff(b.BuffId)?.Kind == BuffKind.Buff && IsFoe(b.UnitId): RestLoneHero(false); break;
                case DamagedEvent d when d.Amount > 0 && d.NoteId != "life-price" && IsFoe(d.TargetId):
                    var foe = S.UnitById(d.TargetId);
                    bool lasting = d.HpAfter < foe.LoneLowestHp;
                    if (lasting) foe.LoneLowestHp = d.HpAfter;
                    RestLoneHero(lasting);
                    break;
            }
        }

        private bool IsFoe(int unitId) => S.UnitById(unitId) is Unit u && u.Team == Team.Enemy && !u.IsCorpse;

        /// <summary>The quiet spell starts over from now, and with <paramref name="lasting"/> harm the futile one too. The tired turns
        /// are forgotten only when neither count has run out.</summary>
        private void RestLoneHero(bool lasting)
        {
            S.LoneQuietSince = S.Clock;
            if (lasting) S.LoneGainSince = S.Clock;
            if (LoneSecondsLeft() <= BattleConfig.LoneHeroTireWarning) return;
            S.LoneWarned = false;
            S.LoneTiredTurns = 0;
        }

        /// <summary>Seconds of battle time before the lone hero tires, by whichever count runs out first.</summary>
        private float LoneSecondsLeft()
        {
            float quiet = BattleConfig.LoneHeroTireSeconds - (S.Clock - S.LoneQuietSince) / (float)BattleConfig.TicksPerSecond;
            float futile = BattleConfig.LoneHeroFutileSeconds - (S.Clock - S.LoneGainSince) / (float)BattleConfig.TicksPerSecond;
            return Math.Min(quiet, futile);
        }

        /// <summary>Once per party turn, after its regen: warns, then wears down, a lone hero whose quiet spell has run on. Never in a
        /// drill (a stage with lessons) or a scripted withdrawal.</summary>
        private void TireLoneHero()
        {
            if (S.IsOver) return;
            bool taught = S.Stage != null && (S.Stage.Withdraw != null || S.Stage.Lessons != null && S.Stage.Lessons.Count > 0);
            // Alone means one hero the player commands: a wanderer or tamed beast cowering in a corner does not make two, and
            // one that still fights harms a foe, which starts the quiet spell over.
            Unit hero = null;
            int commanded = 0;
            foreach (var u in S.Units)
                if (u.IsCommandable && !u.IsRemains && u.Hp > 0 && (u.OnBoard || u.Vanished)) { hero = u; commanded++; }
            if (taught || BattleConfig.LoneHeroTireSeconds <= 0f || commanded != 1) { S.LoneQuietSince = S.LoneGainSince = -1; S.LoneWarned = false; S.LoneTiredTurns = 0; return; }
            if (S.LoneQuietSince < 0)
            {
                foreach (var u in S.Units) u.LoneLowestHp = int.MaxValue; // GG-T3779: a low mark from an earlier lone spell would hide real progress
                RestLoneHero(true);
                return;
            }
            float left = LoneSecondsLeft();
            if (!S.LoneWarned)
            {
                if (left > BattleConfig.LoneHeroTireWarning) return;
                S.LoneWarned = true; // always a turn of its own, so no HP goes before the player has read it and acted
                Callout("tiring", hero.Id, ("name", Ref(hero)));
                return;
            }
            if (left > 0f) return;
            // Each tired turn costs one step more than the last, so no healing keeps up with it.
            S.LoneTiredTurns++;
            int cost = Math.Max(1, (int)Math.Ceiling(hero.MaxHp * BattleConfig.LoneHeroTireShare * S.LoneTiredTurns));
            hero.Hp = Math.Max(0, hero.Hp - cost);
            Emit(new DamagedEvent { TargetId = hero.Id, SourceId = -1, Amount = cost, Hit = HitKind.Normal, Type = DamageType.Physical, HpAfter = hero.Hp, NoteId = "worn-out" });
            if (hero.Hp > 0) return;
            Kill(hero, null);
            CheckEnd();
        }
    }
}
