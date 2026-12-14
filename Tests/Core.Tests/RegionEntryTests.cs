using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T2606 (§34.2): a region's stage list (ThemeDef.Entries), its derived Stages view and the Validate rules.</summary>
    public class RegionEntryTests
    {
        private static ContentDb Real => TestKit.Real;

        private static ContentDb Db(int waves = ThemeDef.StageWaves)
        {
            var db = new ContentDb();
            db.Stages["s1"] = new StageDef { Id = "s1", Name = "S1" };
            for (int i = 0; i < waves; i++) db.Stages["s1"].Waves.Add(new WaveDef());
            db.Campaign.Themes.Add(new ThemeDef { Id = "t1", Name = "T1", HasCrawl = true });
            db.Campaign.Chapters.Add(new CrawlDef { Id = "ch01", Title = "C" });
            return db;
        }

        private static List<string> Problems(ContentDb db)
        {
            var p = new List<string>();
            ContentLoader.ValidateEntries(db, p);
            return p;
        }

        [Test]
        public void Real_regions_list_ten_stages_each_with_levels_that_never_fall()
        {
            // GG-T2640 (§34.2 items 3 and 9): ValidateRegionShape's rules, asserted on the shipped campaign.
            int last = 0;
            foreach (var t in Real.Campaign.Themes)
            {
                Assert.That(t.Stages.Count(), Is.EqualTo(ThemeDef.RegionStages), $"theme {t.Id} lists {ThemeDef.RegionStages} stages");
                foreach (var sid in t.Stages)
                {
                    var st = Real.Stages[sid];
                    Assert.That(st.LevelOverride.HasValue, $"{sid} has a LevelOverride");
                    Assert.That(st.LevelOverride.Value, Is.GreaterThanOrEqualTo(last), $"{sid}'s level never falls down the road");
                    last = st.LevelOverride.Value;
                }
            }
            Assert.That(last, Is.EqualTo(40), "the road ends near level 40 (docs/REGIONS.md rule 7)");
        }

        [Test]
        public void Real_campaign_entries_validate_and_keep_every_stage()
        {
            var p = new List<string>();
            ContentLoader.ValidateEntries(Real, p);
            Assert.That(p, Is.Empty);
            foreach (var t in Real.Campaign.Themes)
            {
                Assert.That(t.Entries.Any(e => e.Kind == EntryKind.Stage), $"theme {t.Id} has stages");
                Assert.That(t.Stages, Is.EqualTo(t.Entries.Where(e => e.Kind == EntryKind.Stage).Select(e => e.Id)));
            }
            Assert.That(Real.ThemeOf("greenvalley-03")?.Id, Is.EqualTo("greenvalley"));
        }

        [Test]
        public void Stages_view_writes_through_to_entries()
        {
            var t = new ThemeDef { Id = "t", Stages = { "a", "b" } };
            t.Entries.Insert(1, new EntryDef { Kind = EntryKind.Dialogue, Id = "d" });
            Assert.That(t.Stages, Is.EqualTo(new[] { "a", "b" }));
            t.Stages[1] = "c";
            Assert.That(t.Entries[2].Id, Is.EqualTo("c"));
            Assert.That(t.Stages.IndexOf("c"), Is.EqualTo(1));
            t.Stages.Remove("a");
            Assert.That(t.Entries.Select(e => e.Id), Is.EqualTo(new[] { "d", "c" }));
            Assert.That(ThemeDef.NewStageId("greenvalley", 7), Is.EqualTo("greenvalley-s07"));
        }

        [Test]
        public void Resolving_entries_are_clean()
        {
            var db = Db();
            db.Dialogues["d1"] = new DialogueDef { Id = "d1" };
            db.Campaign.Themes[0].Entries.AddRange(new[]
            {
                new EntryDef { Kind = EntryKind.Crawl, Id = "region/t1" },
                new EntryDef { Kind = EntryKind.Dialogue, Id = "d1" },
                new EntryDef { Kind = EntryKind.Stage, Id = "s1" },
                new EntryDef { Kind = EntryKind.Crawl, Id = "ch01" },
            });
            Assert.That(Problems(db), Is.Empty);
        }

        [Test]
        public void A_campaign_stage_needs_exactly_five_waves()
        {
            var db = Db(waves: 3);
            db.Campaign.Themes[0].Stages.Add("s1");
            Assert.That(Problems(db).Single(), Does.Contain("exactly 5 waves, has 3"));
        }

        [TestCase(EntryKind.Dialogue, "missing", "unknown dialogue")]
        [TestCase(EntryKind.Crawl, "region/nowhere", "unknown crawl")]
        [TestCase(EntryKind.Crawl, "ch99", "unknown crawl")]
        [TestCase(EntryKind.Cutscene, "c1", "no Cutscene content")]
        public void An_entry_that_does_not_resolve_is_reported(EntryKind kind, string id, string problem)
        {
            var db = Db();
            db.Campaign.Themes[0].Entries.Add(new EntryDef { Kind = kind, Id = id });
            Assert.That(Problems(db).Single(), Does.Contain(problem));
        }

        [Test]
        public void An_entry_listed_twice_is_reported()
        {
            var db = Db();
            db.Campaign.Themes[0].Entries.Add(new EntryDef { Kind = EntryKind.Crawl, Id = "ch01" });
            db.Campaign.Themes.Add(new ThemeDef { Id = "t2", Name = "T2" });
            db.Campaign.Themes[1].Entries.Add(new EntryDef { Kind = EntryKind.Crawl, Id = "ch01" });
            Assert.That(Problems(db).Single(), Does.Contain("listed twice"));

            var twice = Db();
            twice.Campaign.Themes[0].Stages.Add("s1");
            twice.Campaign.Themes[0].Stages.Add("s1");
            Assert.That(ContentLoader.Validate(twice), Has.Some.Contains("stage 's1' already belongs to theme 't1'"));
        }
    }
}
