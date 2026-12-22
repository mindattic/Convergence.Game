using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.World;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T2680 (§34.5.3): Well Rested comes from a night at a settlement Inn, lasts
    /// <see cref="CampRestConfig.WellRestedStages"/> stages fought, and a camp never gives it.</summary>
    public class WellRestedTests
    {
        private static ContentDb Db()
        {
            var db = new ContentDb();
            var t = new ThemeDef { Id = "t1", Name = "T1" };
            for (int i = 1; i <= 3; i++) t.Entries.Add(new EntryDef { Kind = EntryKind.Stage, Id = "s" + i });
            t.Entries.Add(new EntryDef { Kind = EntryKind.Settlement, Id = "town" });
            db.Campaign.Themes.Add(t);
            return db;
        }

        private static SaveData Save()
        {
            var s = new SaveData { CampKitCount = 2 };
            s.Roster.Add(new HeroSave { ClassId = "knight", Hp = 5 });
            s.Party.Add("knight");
            return s;
        }

        [Test]
        public void A_night_at_an_inn_grants_well_rested_for_the_configured_stages()
        {
            var s = Save();
            s.Food = 0;
            Assert.That(CampRestService.WellRestedAbilityCurrency(s), Is.EqualTo(0));
            Assert.That(CampRestService.InnNight(s), Is.True);
            Assert.That(s.WellRested, Is.EqualTo(new CampRestConfig().WellRestedStages));
            Assert.That(s.WellRested, Is.GreaterThan(0));
            Assert.That(CampRestService.WellRestedAbilityCurrency(s), Is.EqualTo(new CampRestConfig().WellRestedAbilityCurrency));
            Assert.That(s.Food, Is.EqualTo(0), "the Inn serves the meal");
            Assert.That(CampRestService.InnNight(s, config: new CampRestConfig { WellRestedStages = 2 }), Is.True);
            Assert.That(s.WellRested, Is.EqualTo(2), "a new night resets the count, never adds to it");
        }

        [Test]
        public void Each_stage_fought_spends_one_and_it_runs_out()
        {
            var s = Save();
            CampRestService.InnNight(s, config: new CampRestConfig { WellRestedStages = 2 });
            Assert.That(CampRestService.AfterStage(s), Is.EqualTo(1));
            Assert.That(CampRestService.WellRestedAbilityCurrency(s), Is.GreaterThan(0));
            Assert.That(CampRestService.AfterStage(s), Is.EqualTo(0));
            Assert.That(CampRestService.WellRestedAbilityCurrency(s), Is.EqualTo(0), "spent after the last stage");
            Assert.That(CampRestService.AfterStage(s), Is.EqualTo(0), "never below zero");
            Assert.That(s.WellRested, Is.EqualTo(0));
        }

        [Test]
        public void It_raises_max_hp_in_battle_by_the_configured_share_until_it_is_spent()
        {
            var c = TestKit.Real; var s = Progression.NewGame(c, "Rest");
            string stage = c.CampaignStages()[0].Id;
            int Max() => BattleEngine.Create(c, BattleFactory.Build(c, s, stage, 1), new List<BattleEvent>())
                .Units.First(u => u.IsHero && u.Def.Id == s.Party[0]).MaxHp;
            int plain = Max();
            s.WellRested = 1;
            Assert.That(Max(), Is.EqualTo((int)Math.Round(plain * (1f + new CampRestConfig().WellRestedHpBonus))));
            CampRestService.AfterStage(s);
            Assert.That(Max(), Is.EqualTo(plain));
        }

        [Test]
        public void A_settlement_with_no_inn_rests_the_party_but_grants_none()
        {
            var c = Db(); var s = Save(); var r = c.Campaign.Themes[0];
            c.Settlements["town"] = new SettlementDef { Id = "town", Inn = false };
            foreach (var id in new[] { "s1", "s2", "s3" }) { s.ClearedStages.Add(id); Progression.ClearStage(c, s, id); }
            Assert.That(Checkpoints.Arrive(c, s, r.Id, 3).Ok, Is.True);
            Assert.That(s.Roster[0].Hp, Is.EqualTo(0), "rested to full");
            Assert.That(s.WellRested, Is.EqualTo(0));
        }

        [Test]
        public void A_camp_never_grants_it()
        {
            var c = Db(); var s = Save(); var r = c.Campaign.Themes[0];
            s.ClearedStages.Add("s1");
            Progression.ClearStage(c, s, "s1");
            Assert.That(Checkpoints.MakeCamp(c, s, r.Id, 0).Ok, Is.True);
            Assert.That(CampRestService.Rest(TestKit.Real, s, out var outcome).Ok, Is.True);
            Assert.That(outcome.WellRested, Is.False);
            Assert.That(s.WellRested, Is.EqualTo(0));
            Assert.That(CampRestService.WellRestedAbilityCurrency(s), Is.EqualTo(0));
        }
    }
}
