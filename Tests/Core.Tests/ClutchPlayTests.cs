using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T2858 (GG-T2829 b): clutch plays are spotted from the battle's events, capped, and paid at commit.</summary>
    public class ClutchPlayTests
    {
        private static (BattleState s, Unit knight, Unit cleric, Unit mage, Unit foe) Setup()
        {
            var (s, _) = Battle(Mini(), Stage(("goblin", 4, 4), ("goblin", 6, 6)), ("knight", 0, 0), ("cleric", 1, 0), ("mage", 2, 0));
            var foe = s.Units.First(u => u.Team == Team.Enemy);
            return (s, Hero(s, "knight"), Hero(s, "cleric"), Hero(s, "mage"), foe);
        }

        private static List<ClutchPlayEvent> Kill(ClutchPlayTracker t, Unit foe, Unit by, HitKind hit = HitKind.Normal)
        {
            int amount = foe.Hp;
            foe.Hp = 0;
            var paid = t.Observe(new DamagedEvent { TargetId = foe.Id, SourceId = by.Id, Amount = amount, Hit = hit, HpAfter = 0 });
            paid.AddRange(t.Observe(new DiedEvent { UnitId = foe.Id, Team = Team.Enemy }));
            return paid;
        }

        [Test]
        public void Every_move_has_a_why_and_a_distinct_id()
        {
            var all = System.Enum.GetValues(typeof(ClutchPlay)).Cast<ClutchPlay>().ToList();
            Assert.That(Formulas.ClutchPlays.Select(p => p.Play), Is.EquivalentTo(all));
            Assert.That(Formulas.ClutchPlays.All(p => !string.IsNullOrWhiteSpace(p.Why)), Is.True);
            Assert.That(all.Select(ClutchPlays.Id).Distinct().Count(), Is.EqualTo(all.Count));
            Assert.That(ClutchPlays.GlossaryId(ClutchPlay.Rescue), Is.EqualTo("clutch_play_rescue"));
        }

        [Test]
        public void Rescue_pays_the_killer_when_an_ally_is_under_ten_percent()
        {
            var (s, knight, cleric, _, foe) = Setup();
            var t = new ClutchPlayTracker(s);
            cleric.Hp = (int)(cleric.MaxHp * 0.05f);
            if (cleric.Hp == 0) cleric.Hp = 1;
            var paid = Kill(t, foe, knight);
            Assert.That(paid.Select(p => (p.UnitId, p.Play)), Is.EqualTo(new[] { (knight.Id, ClutchPlay.Rescue) }));
            Assert.That(s.Results.ClutchPlays, Is.EqualTo(new[] { ("knight", ClutchPlay.Rescue) }));
        }

        [Test]
        public void No_rescue_when_every_ally_is_healthy_or_the_killer_alone_is_low()
        {
            var (s, knight, _, _, foe) = Setup();
            var t = new ClutchPlayTracker(s);
            knight.Hp = 1; // the killer's own low HP is not a rescue
            Assert.That(Kill(t, foe, knight), Is.Empty);
        }

        [Test]
        public void Lone_victor_pays_the_one_hero_standing()
        {
            var (s, knight, cleric, mage, _) = Setup();
            var t = new ClutchPlayTracker(s);
            cleric.Hp = 0; mage.Hp = 0;
            var paid = t.Observe(new BattleEndedEvent { Victory = true });
            Assert.That(paid.Select(p => (p.UnitId, p.Play)), Is.EqualTo(new[] { (knight.Id, ClutchPlay.LoneVictor) }));
            Assert.That(new ClutchPlayTracker(s).Observe(new BattleEndedEvent { Victory = false }), Is.Empty, "a defeat is no win");
        }

        [Test]
        public void Crit_finale_pays_a_crit_kill_on_the_last_foe_only()
        {
            var (s, knight, _, mage, foe) = Setup();
            var other = s.Units.Last(u => u.Team == Team.Enemy);
            var t = new ClutchPlayTracker(s);
            Kill(t, foe, mage, HitKind.Critical);
            Kill(t, other, knight); // the last foe fell to a normal blow: no finale
            Assert.That(t.Observe(new BattleEndedEvent { Victory = true }), Is.Empty);

            var (s2, knight2, _, _, foe2) = Setup();
            var t2 = new ClutchPlayTracker(s2);
            Kill(t2, foe2, knight2, HitKind.Critical);
            var paid = t2.Observe(new BattleEndedEvent { Victory = true });
            Assert.That(paid.Select(p => (p.UnitId, p.Play)), Is.EqualTo(new[] { (knight2.Id, ClutchPlay.CritFinale) }));
        }

        [Test]
        public void Brink_pays_a_full_hp_hero_whose_lethal_blow_was_blocked()
        {
            var (s, knight, cleric, _, foe) = Setup();
            var t = new ClutchPlayTracker(s);
            // Substitution: the decoy took a blow at least the hero's full HP.
            var paid = t.Observe(new SubstitutedEvent { UnitId = knight.Id, AttackerId = foe.Id, Blocked = knight.MaxHp });
            Assert.That(paid.Select(p => p.Play), Is.EqualTo(new[] { ClutchPlay.Brink }));

            // Resolve from full HP: the blow took it to 1 and Resolve held.
            var (s2, knight2, _, _, foe2) = Setup();
            var t2 = new ClutchPlayTracker(s2);
            int full = knight2.MaxHp;
            knight2.Hp = 1;
            t2.Observe(new DamagedEvent { TargetId = knight2.Id, SourceId = foe2.Id, Amount = full - 1, Hit = HitKind.Normal, HpAfter = 1 });
            Assert.That(t2.Observe(new ResolveEvent { UnitId = knight2.Id, HpAfter = 1 }).Select(p => p.Play), Is.EqualTo(new[] { ClutchPlay.Brink }));

            // Resolve from a wounded start is not a full-HP block.
            var (s3, knight3, _, _, foe3) = Setup();
            var t3 = new ClutchPlayTracker(s3);
            knight3.Hp = 1;
            t3.Observe(new DamagedEvent { TargetId = knight3.Id, SourceId = foe3.Id, Amount = 5, Hit = HitKind.Normal, HpAfter = 1 });
            Assert.That(t3.Observe(new ResolveEvent { UnitId = knight3.Id, HpAfter = 1 }), Is.Empty);
        }

        [Test]
        public void Each_move_pays_once_and_the_battle_caps_the_total()
        {
            var (s, knight, cleric, mage, foe) = Setup();
            var other = s.Units.Last(u => u.Team == Team.Enemy);
            var t = new ClutchPlayTracker(s);
            Assert.That(t.Observe(new SubstitutedEvent { UnitId = knight.Id, Blocked = knight.MaxHp }), Has.Count.EqualTo(1));
            Assert.That(t.Observe(new SubstitutedEvent { UnitId = knight.Id, Blocked = knight.MaxHp }), Is.Empty, "Brink again");
            cleric.Hp = 1;
            Assert.That(Kill(t, foe, knight), Has.Count.EqualTo(1)); // Rescue
            Kill(t, other, mage, HitKind.Critical);
            cleric.Hp = 0; knight.Hp = 0;
            var end = t.Observe(new BattleEndedEvent { Victory = true }); // LoneVictor fits, CritFinale is the 4th
            Assert.That(end.Select(p => p.Play), Is.EqualTo(new[] { ClutchPlay.LoneVictor }));
            Assert.That(s.Results.ClutchPlays, Has.Count.EqualTo(Formulas.ClutchPlaysPerBattle));
        }

        [Test]
        public void Commit_pays_xp_per_recorded_play()
        {
            var (s, _, _, _, _) = Setup();
            s.Results.ClutchPlays.Add(("knight", ClutchPlay.Rescue));
            s.Results.ClutchPlays.Add(("knight", ClutchPlay.Brink));
            s.Results.ClutchPlays.Add(("ghost", ClutchPlay.LoneVictor)); // not on the roster: skipped
            int start = Formulas.TotalXpForLevel(2) - 1; // the first play levels the knight, the second pays at Lv 2 (GG-T3640)
            var save = new SaveData { Roster = { new HeroSave { ClassId = "knight", TotalXp = start } } };
            var rep = new BattleReport();
            BattleFactory.PayClutchPlays(Real, save, s, rep);
            int paid = Formulas.XpForPoints(1, Formulas.ClutchPlayPoints) + Formulas.XpForPoints(2, Formulas.ClutchPlayPoints);
            Assert.That(save.Hero("knight").TotalXp, Is.EqualTo(start + paid));
            Assert.That(rep.ClutchPlays.Sum(p => p.xp), Is.EqualTo(paid), "the report shows what each play paid");
            Assert.That(rep.LevelUps.Count(l => l.classId == "knight"), Is.EqualTo(1), "both plays' levels show as one level-up");
            Assert.That(rep.ClutchPlays, Has.Count.EqualTo(2));
        }
    }
}
