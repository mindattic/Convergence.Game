using System.Collections.Generic;
using System.IO;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>The Choir's Cathedral (GG-T350, BIBLE §22.3.3, STORY.md §5): the main campaign's finale at the top of
    /// Halcyon's spire, built from four landscapes the owner made; its stages (cathedral-01..03) are folded into Halcyon
    /// (<c>cityruins</c>) by the 8-region campaign (GG-T2780). The organ is the Hierarch's reservoir and the Choir
    /// sings the tithe up into it; the Hierarch is its own enemy class now, no longer the playable Vampire.</summary>
    public class CathedralTests
    {
        private static bool OnDisk(string resourceKey) =>
            File.Exists(Path.Combine(RepoRoot, "Assets", "Convergence", "Resources", resourceKey.Replace('/', Path.DirectorySeparatorChar) + ".jpg"));

        private static bool PortraitOnDisk(string id) =>
            File.Exists(Path.Combine(RepoRoot, "Assets", "Convergence", "Resources", "Portraits", id + ".png"));

        /// <summary>The Choir (cultist01-03) and the Concord: the Bulwark, the Kiln Guard, the Red Seal and its Chromed Hollow.</summary>
        private static bool CathedralFoe(string cls) =>
            cls == "hierarch" || cls == "cathedralcolossus" || cls.StartsWith("cultist") || cls.StartsWith("heavytrooper") || cls.StartsWith("ceramicknight") || cls.StartsWith("templar") || cls.StartsWith("cyberzombie");

        [Test]
        public void The_cathedral_stages_end_halcyon_and_the_campaign_and_validate()
        {
            var db = Real;
            var stages = new[] { "cathedral-01", "cathedral-02", "cathedral-03" };
            var halcyon = db.Campaign.Themes.Single(t => t.Id == "cityruins");
            Assert.That(halcyon.Stages.Skip(halcyon.Stages.Count - 3), Is.EqualTo(stages), "folded into Halcyon, last (GG-T2780)");
            Assert.That(db.Campaign.Themes.Last().Id, Is.EqualTo("cityruins"), "Halcyon is the end of the road");
            Assert.That(Story.EndingStage(db), Is.EqualTo("cathedral-03"));

            var problems = ContentLoader.Validate(db, PortraitOnDisk).Where(p => p.Contains("cathedral") || p.Contains("hierarch") || p.Contains("organ")).ToList();
            Assert.That(problems, Is.Empty, string.Join("\n", problems));

            foreach (var id in stages)
            {
                var st = db.Stages[id];
                Assert.That(st.Theme, Is.EqualTo("cityruins"), id);
                Assert.That(st.LevelOverride, Is.Not.Null, $"{id}: every region stage carries its level (GG-T2640, REGIONS.md rule 7)");
                Assert.That(st.Waves, Has.Count.EqualTo(5), id);
                foreach (var e in st.Waves.SelectMany(w => w.Enemies))
                    Assert.That(CathedralFoe(e.Class), $"{id}: {e.Class} is the Choir or the Concord");
            }
            var classes = stages.SelectMany(id => db.Stages[id].Waves).SelectMany(w => w.Enemies).Select(e => e.Class).ToList();
            Assert.That(classes, Does.Contain("cultist01").And.Contain("cultist02").And.Contain("cultist03"), "the whole Choir");
            Assert.That(classes.Any(c => c.StartsWith("heavytrooper")) && classes.Any(c => c.StartsWith("ceramicknight")) && classes.Any(c => c.StartsWith("templar")),
                "the Bulwark, the Kiln Guard and the Red Seal");
        }

        [Test]
        public void The_hierarch_is_its_own_enemy_class_on_the_mannequin_placeholder()
        {
            var db = Real;
            var h = db.Classes["hierarch"];
            Assert.That(h.Team, Is.EqualTo(Team.Enemy));
            Assert.That(h.HasTag("Boss"));
            Assert.That(db.Classes["vampire"].Team, Is.EqualTo(Team.Hero), "the Vampire stays a playable hero");
            Assert.That(db.Stages.Values.SelectMany(s => s.Waves).SelectMany(w => w.Enemies)
                .Where(e => e.RuleBreak != RuleBreak.None).Select(e => e.Class), Does.Not.Contain("vampire"), "the Vampire is no longer fielded as the boss");

            // No art yet (owner 2026-11-07, GG-T351): Art.Portrait falls back to the mannequin, so the class declares it
            // and frames the mannequin exactly as the mannequin does.
            Assert.That(PortraitOnDisk("hierarch"), Is.False);
            Assert.That(h.Portrait, Is.EqualTo("mannequin"));
            var m = db.Classes["mannequin"];
            Assert.That((h.Thumbnail.Zoom, h.Thumbnail.X, h.Thumbnail.Y), Is.EqualTo((m.Thumbnail.Zoom, m.Thumbnail.X, m.Thumbnail.Y)));
            Assert.That((h.Figure.X, h.Figure.Y, h.Figure.W, h.Figure.H), Is.EqualTo((m.Figure.X, m.Figure.Y, m.Figure.W, m.Figure.H)));

            // The kit: a drain charge, the organ's reservoir at half HP, lifesteal on every blow.
            var charge = db.Abilities[h.ChargeAbility];
            Assert.That(charge.Id, Is.EqualTo("charge_tithe_draught"));
            Assert.That((charge.Shape, charge.Filter, charge.BaseDamage > 0, charge.BaseHeal > 0), Is.EqualTo((TargetShape.AllEnemies, TargetFilter.EnemyOnly, true, true)), "a drain on the whole party");
            var phase = h.BossPhases.Single(p => p.OnEnterAbility != null);
            Assert.That(phase.HpThreshold, Is.EqualTo(0.5f));
            Assert.That(phase.PrefersCharge, Is.True);
            var pour = db.Abilities[phase.OnEnterAbility];
            Assert.That((pour.Shape, pour.BaseHeal > 0, pour.ApplyBuff, pour.HastenU > 0f), Is.EqualTo((TargetShape.Self, true, "empowered", true)));
            Assert.That(AbilitySources.IsHeroUsable(pour), Is.False, "a free boss-phase spell is never learnable");
            Assert.That(AbilitySources.IsHeroUsable(charge), Is.False);
            Assert.That(h.Abilities, Does.Contain("vampires_kiss"));
        }

        [Test]
        public void The_hierarch_rises_once_while_its_choir_still_sings()
        {
            var db = Real;
            var finale = db.Stages["cathedral-03"].Waves.Last();
            var boss = finale.Enemies.Single(e => e.RuleBreak != RuleBreak.None);
            Assert.That(boss.Class, Is.EqualTo("hierarch"));
            Assert.That(boss.RuleBreak, Is.EqualTo(RuleBreak.Undying));
            // GG-T2985: the Cathedral Colossus, the region's shaped boss, stands with it.
            Assert.That(finale.Enemies.Where(e => e.RuleBreak == RuleBreak.None && e.Class != "cathedralcolossus").Select(e => e.Class).All(c => c.StartsWith("cultist")),
                "the Choir sings beside it: silence them and it stays down");
            var intro = db.DialogueOrder.Single(d => d.Id == "boss_intro_cathedral");
            Assert.That((intro.Trigger.Kind, intro.Trigger.Id), Is.EqualTo((DialogueTriggerKind.StageStart, "cathedral-03")));
            Assert.That(intro.Speakers.Single(s => s.Id == "boss").Portrait, Is.EqualTo("mannequin"), "the Hierarch speaks with the placeholder art");
            var talk = db.DialogueOrder.Single(d => d.Id == "cathedral_party_talk");
            Assert.That((talk.Trigger.Kind, talk.Trigger.Id), Is.EqualTo((DialogueTriggerKind.StageStart, "cathedral-01")), "GG-T2780: retriggered on the folded stages' first");
            Assert.That(db.QuestOrder.Any(q => q.Unlock == "cathedral-01"), "the cathedral still opens a side quest");
        }

        [Test]
        public void Halcyon_iii_ends_on_a_kiln_guard_captain_instead_of_the_hierarch()
        {
            var db = Real;
            var finale = db.Stages["cityruins-03"].Waves.Last();
            var boss = finale.Enemies.Single(e => e.RuleBreak != RuleBreak.None);
            Assert.That((boss.Class, boss.RuleBreak), Is.EqualTo(("ceramicknight06", RuleBreak.AxisWard)));
            Assert.That(db.Stages["cityruins-03"].Waves.SelectMany(w => w.Enemies).Select(e => e.Class), Does.Not.Contain("vampire").And.Not.Contain("hierarch"));
            var intro = db.DialogueOrder.Single(d => d.Trigger.Kind == DialogueTriggerKind.StageStart && d.Trigger.Id == "cityruins-03");
            Assert.That(intro.Speakers.Any(s => s.Class == "ceramicknight06"));
            Assert.That(Story.EndingStage(db), Is.EqualTo("cathedral-03"));
        }

        [Test]
        public void The_cathedral_shows_its_four_landscapes_and_its_own_board_tile()
        {
            var set = Backdrops.Probe("cathedral", OnDisk);
            Assert.That(set.Count, Is.EqualTo(4), "cathedral-00 .. cathedral-03");
            Assert.That(Backdrops.SetOf(Real, "cathedral"), Is.EqualTo("cathedral"));
            Assert.That(Backdrops.Resolve("cathedral", 5, s => Backdrops.Probe(s, OnDisk), t => Backdrops.SetOf(Real, t)), Is.EqualTo("Backgrounds/cathedral-01"));
            Assert.That(File.Exists(Path.Combine(RepoRoot, "Assets", "Convergence", "Resources", "Tiles", "cathedral-00.png")), "the cathedral's board tile");
        }
    }
}
