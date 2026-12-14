using System.IO;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>The Ashfells (GG-T348, BIBLE §22.3.4, STORY.md §5): the campaign's sixth region
    /// (docs/REGIONS.md), between the Ember Reach and the Hoarfrost, from the owner's ten
    /// landscapes of a colossal moon over cracked plains with floating rocks. Where Morrow hangs lowest and its pull lifts
    /// stone: the Nearing made visible. Void Sentinels, the Ember (Infernalists, Hellspawn) and moon-changed Wild; the
    /// Demon Lord stands in as its boss until the owner makes a unique one.</summary>
    public class MorrowsShadowTests
    {
        /// <summary>The hand-crafted Ashfells stages the dark and roster checks cover.</summary>
        private static readonly string[] Stages = { "morrowsshadow-01", "morrowsshadow-02", "morrowsshadow-03" };

        /// <summary>The region's campaign order: the Demon Lord's stage (morrowsshadow-03) comes last.</summary>
        private static readonly string[] RegionStages =
        {
            "morrowsshadow-01", "morrowsshadow-02", "morrowsshadow-04", "morrowsshadow-05", "morrowsshadow-06",
            "morrowsshadow-07", "morrowsshadow-08", "morrowsshadow-09", "morrowsshadow-10", "morrowsshadow-03",
        };

        private static bool OnDisk(string resourceKey) =>
            File.Exists(Path.Combine(RepoRoot, "Assets", "Convergence", "Resources", resourceKey.Replace('/', Path.DirectorySeparatorChar) + ".jpg"))
            || File.Exists(Path.Combine(RepoRoot, "Assets", "Convergence", "Resources", resourceKey.Replace('/', Path.DirectorySeparatorChar) + ".png"));

        private static bool PortraitOnDisk(string id) =>
            File.Exists(Path.Combine(RepoRoot, "Assets", "Convergence", "Resources", "Portraits", id + ".png"));

        /// <summary>GG-T2655 (docs/REGIONS.md 6): hellspawn, infernalists, reapers, wraith knights, void sentinels and cultists
        /// under the ash, the Ember Reach's beasts on its first stages, the Hoarfrost's yetis and ice maulers on its last.</summary>
        private static bool ShadowFoe(string cls) =>
            cls == "voidsentinel" || cls == "demonlord" || cls == "ashfelltyrant" || cls.StartsWith("infernalist") || cls.StartsWith("hellspawn")
            || cls.StartsWith("cultist") || cls.StartsWith("wraithknight") || cls == "reaper"
            || cls == "scorpion" || cls == "sandmaw" || cls.StartsWith("skelepede") || cls == "yeti" || cls == "icemauler"
            || DarkMonsters.Contains(cls) || cls == "duskmimic"; // GG-T365, GG-T379

        private static readonly string[] DarkMonsters = { "lampsnuffer", "duskstalker", "gloommender" };

        [Test]
        public void Morrows_shadow_is_fought_in_the_dark_by_its_own_monsters()
        {
            var db = Real;
            var rule = db.TryRegionRule("morrows-dark");
            Assert.That(rule.Hooks.Single(h => h.On == RuleHook.BattleStart).Effects.Single().Flag, Is.EqualTo(RuleFlags.Darkness));
            Assert.That(db.TryTileState("brazier-light").Lights, Is.True);
            foreach (var id in Stages)
            {
                Assert.That(RegionRuleCatalog.ActiveFor(db, db.Stages[id]).Select(r => r.Id), Is.EqualTo(new[] { "morrows-dark" }), id);
                var classes = db.Stages[id].Waves.SelectMany(w => w.Enemies).Select(e => e.Class).ToList();
                foreach (var m in DarkMonsters) Assert.That(classes, Does.Contain(m), $"{id} fields the {m}");
            }
            Assert.That(db.TryAbility(db.Classes["lampsnuffer"].ChargeAbility).RuleEffects.Single().Kind, Is.EqualTo(RuleEffectKind.ClearTiles));
            Assert.That(db.Classes["duskstalker"].OnDeathRule.Single().State, Is.EqualTo("brazier-light"));
            // GG-T377: Holy power lights the ground in a rule of its own (painting it never brings Morrow's dark elsewhere).
            Assert.That(db.TryTileState("holy-light").Lights, Is.True);
            Assert.That(db.TileStateRule["holy-light"], Is.EqualTo("holy-light"));
            foreach (var a in new[] { "aegisguard_judgment_of_warding", "flask_holy_burst" })
                Assert.That(db.TryAbility(a).RuleEffects.Single().State, Is.EqualTo("holy-light"), a);
            // GG-T379: the mimic.
            Assert.That(db.Classes["duskmimic"].HasTag(RegionBoard.MimicTag), Is.True);
            Assert.That(new[] { "morrowsshadow-01", "morrowsshadow-02" }.All(id =>
                db.Stages[id].Waves.SelectMany(w => w.Enemies).Any(e => e.Class == "duskmimic")), Is.True);
            foreach (var m in DarkMonsters)
                Assert.That(db.Classes[m].Portrait, Is.EqualTo("mannequin"), $"{m}: placeholder art until its portrait lands");
        }

        [Test]
        public void In_the_dark_a_foe_is_hidden_out_of_every_heros_sight_unless_it_stands_in_light()
        {
            var db = Real;
            var (s, _) = Battle(db, db.Stages["morrowsshadow-01"], ("knight", 1, 7), ("cleric", 4, 7));
            Assert.That(s.Region.HasFlag(RuleFlags.Darkness), Is.True, "the battle opens dark");
            foreach (var foe in s.Units.Where(u => u.Alive && u.Team == Team.Enemy))
            {
                bool near = s.Units.Any(h => h.Alive && h.IsHero && foe.Tiles().Any(t => t.Manhattan(h.Pos) <= RegionBoard.DarkSight));
                bool lit = foe.Tiles().Any(t => db.TryTileState(s.Region.At(t)?.State)?.Lights == true);
                Assert.That(RegionBoard.Hidden(s, foe), Is.EqualTo(!near && !lit), foe.Def.Id);
            }
            Assert.That(s.Units.Where(u => u.IsHero).All(h => !RegionBoard.Hidden(s, h)), "heroes are never hidden");
        }

        [Test]
        public void The_ashfells_is_the_sixth_region_ten_stages_long_and_validates()
        {
            var db = Real;
            var ids = db.Campaign.Themes.Select(t => t.Id).ToList();
            Assert.That(ids.IndexOf("morrowsshadow"), Is.EqualTo(5), "the sixth region of docs/REGIONS.md");
            Assert.That(ids[4], Is.EqualTo("desert"), "right after the Ember Reach");
            Assert.That(ids[6], Is.EqualTo("cave"), "right before the Hoarfrost");

            var t = db.Campaign.Themes.Single(x => x.Id == "morrowsshadow");
            Assert.That(t.Name, Is.EqualTo("The Ashfells"));
            Assert.That(t.Backgrounds, Is.EqualTo("morrows-shadow"));
            Assert.That(t.MilestoneReward, Is.EqualTo("chest_gilded"));
            Assert.That(t.Stages, Is.EqualTo(RegionStages), "ten stages, the Demon Lord's (morrowsshadow-03) last");
            Assert.That(Storylines.ChapterCrawlStage(db, "ch03"), Is.EqualTo("morrowsshadow-03"), "the chapter crawl follows the region's last stage");

            foreach (var id in RegionStages)
            {
                var st = db.Stages[id];
                Assert.That(st.Theme, Is.EqualTo("morrowsshadow"), id);
                Assert.That(st.Waves, Has.Count.EqualTo(5), id);
                Assert.That(st.Waves.SelectMany(w => w.Enemies).All(e => e.RuleBreak == RuleBreak.None), $"{id}: rule-breakers are main finales only");
            }

            var problems = ContentLoader.Validate(db, PortraitOnDisk).Where(p => p.Contains("morrowsshadow")).ToList();
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        [Test]
        public void Its_stages_are_its_own_ash_foes_ending_on_the_demon_lord_and_the_tyrant()
        {
            var db = Real;
            foreach (var id in Stages)
            {
                var st = db.Stages[id];
                Assert.That(st.Theme, Is.EqualTo("morrowsshadow"), id);
                Assert.That(st.Waves, Has.Count.EqualTo(5), id);
                Assert.That(st.Blocks, Is.Not.Empty, $"{id}: fallen moon-rock as blocks");
                foreach (var e in st.Waves.SelectMany(w => w.Enemies))
                {
                    Assert.That(ShadowFoe(e.Class), $"{id}: {e.Class} belongs under Morrow");
                    Assert.That(e.RuleBreak, Is.EqualTo(RuleBreak.None), $"{id}: rule-breakers are main finales only");
                }
            }
            var classes = Stages.SelectMany(id => db.Stages[id].Waves).SelectMany(w => w.Enemies).Select(e => e.Class).ToList();
            Assert.That(classes, Does.Contain("voidsentinel"));
            Assert.That(classes.Any(c => c.StartsWith("infernalist")) && classes.Any(c => c.StartsWith("hellspawn")), "the Ember");
            Assert.That(classes.Any(c => c == "yeti" || c == "icemauler"), "the Hoarfrost showing at the Guardian's gate");

            var finale = db.Stages["morrowsshadow-03"].Waves.Last().Enemies.Select(e => e.Class).ToList();
            Assert.That(finale, Is.SupersetOf(new[] { "ashfelltyrant", "demonlord", "voidsentinel" }), "the Guardian: the Demon Lord with the Ashfell Tyrant and his Sentinels");

            var talk = db.DialogueOrder.Single(d => d.Id == "morrowsshadow_party_talk");
            Assert.That((talk.Trigger.Kind, talk.Trigger.Id), Is.EqualTo((DialogueTriggerKind.ThemeStart, "morrowsshadow")));
        }

        [Test]
        public void Morrows_shadow_shows_its_ten_landscapes_and_its_own_board_tile()
        {
            var set = Backdrops.Probe("morrows-shadow", OnDisk);
            Assert.That(set.Count, Is.EqualTo(10), "morrows-shadow-00 .. morrows-shadow-09");
            Assert.That(Backdrops.Resolve("morrowsshadow", 13, s => Backdrops.Probe(s, OnDisk), t => Backdrops.SetOf(Real, t)), Is.EqualTo("Backgrounds/morrows-shadow-03"));
            Assert.That(File.Exists(Path.Combine(RepoRoot, "Assets", "Convergence", "Resources", "Tiles", "morrowsshadow-00.png")), "its board tile");
        }
    }
}
