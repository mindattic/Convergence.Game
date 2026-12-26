using System;
using Convergence.Core.Content;

namespace Convergence.Core.Battle
{
    /// <summary>GG-T3685, GG-T3833 (BIBLE 22.10): a hero left alone has <see cref="BattleConfig.LoneHeroTireSeconds"/> to fell a foe, or it
    /// tires until it falls. A lone hero can't pincer, so without this a lost battle ran on for hundreds of turns.</summary>
    internal sealed partial class BattleRunner
    {
        /// <summary>A foe's fall (not a hatchling's), a plate pip off or a new wave starts the lone hero's count over. Harm alone does not: scratching a
        /// foe to one new low after another kept a lost battle going without winning it.</summary>
        private void NoteLoneHarm(BattleEvent e)
        {
            if (S.LoneQuietSince < 0) return;
            switch (e)
            {
                case WaveStartedEvent _:
                case DiedEvent k when k.Team == Team.Enemy && S.UnitById(k.UnitId)?.NoLoot != true: // a pit takes a foe with no damage; a hatchling is no progress (GG-T3834)
                case PlateHitEvent p when p.Amount > 0 && IsFoe(p.UnitId):
                    RestLoneHero(); break;
            }
        }

        private bool IsFoe(int unitId) => S.UnitById(unitId) is Unit u && u.Team == Team.Enemy && !u.IsCorpse;

        private void RestLoneHero()
        {
            S.LoneQuietSince = S.Clock;
            S.LoneWarned = false;
            S.LoneTiredTurns = 0;
        }

        /// <summary>Seconds of battle time before the lone hero tires.</summary>
        private float LoneSecondsLeft() =>
            BattleConfig.LoneHeroTireSeconds - (S.Clock - S.LoneQuietSince) / (float)BattleConfig.TicksPerSecond;

        /// <summary>Once per party turn, after its regen: warns, then wears down, a lone hero whose count has run out. Never in a
        /// drill (a stage with lessons) or a scripted withdrawal.</summary>
        private void TireLoneHero()
        {
            if (S.IsOver) return;
            bool taught = S.Stage != null && (S.Stage.Withdraw != null || S.Stage.Lessons != null && S.Stage.Lessons.Count > 0);
            // Alone means one hero the player commands: a wanderer or tamed beast cowering in a corner does not make two, and
            // one that still fights fells a foe, which starts the count over.
            Unit hero = null;
            int commanded = 0;
            foreach (var u in S.Units)
                if (u.IsCommandable && !u.IsRemains && u.Hp > 0 && (u.OnBoard || u.Vanished)) { hero = u; commanded++; }
            if (taught || BattleConfig.LoneHeroTireSeconds <= 0f || commanded != 1) { S.LoneQuietSince = -1; S.LoneWarned = false; S.LoneTiredTurns = 0; return; }
            if (S.LoneQuietSince < 0) { RestLoneHero(); return; }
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
