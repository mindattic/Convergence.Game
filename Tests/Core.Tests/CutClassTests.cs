using System.Collections.Generic;
using System.IO;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T1037 / GG-T1064: hero classes cut from the roster (<see cref="ClassDef.IsCut"/>) stay in the content for
    /// the Codex, but leave every pool, Validate keeps them out of the summon pool, guests and recruitables, and a save that
    /// holds one is refused on load.</summary>
    public class CutClassTests
    {
        /// <summary>A private copy of the real content (TestKit.Real is shared, so never mutated).</summary>
        private static ContentDb Copy() => ContentLoader.Load(name =>
        {
            var p = Path.Combine(ContentDir, name + ".json");
            return File.Exists(p) ? File.ReadAllText(p) : null;
        });

        private static List<string> CutProblems(ContentDb db) =>
            ContentLoader.Validate(db).Where(x => x.Contains("GG-T1037") || x.Contains("CutInto") || x.Contains("can be cut")).ToList();

        private static IEnumerable<string> CutIds(ContentDb db) => db.Classes.Values.Where(d => d.IsCut).Select(d => d.Id);

        private static HeroSave Hero(ContentDb c, string classId, int xp)
        {
            var h = Progression.NewHero(c, classId);
            h.TotalXp = xp;
            return h;
        }

        // ── content ──

        [Test]
        public void Every_listed_cut_class_is_cut_into_a_hero_in_play()
        {
            Assert.That(CutIds(Real), Is.Not.Empty);
            foreach (var kv in ContentLoader.CutClasses)
            {
                var d = Real.TryClass(kv.Key);
                if (d == null) continue;
                Assert.That(d.IsCut, Is.True, kv.Key);
                var into = Real.TryClass(d.CutInto);
                Assert.That(into, Is.Not.Null, kv.Key);
                Assert.That(into.Team, Is.EqualTo(Team.Hero));
                Assert.That(into.IsCut, Is.False);
            }
            Assert.That(CutProblems(Real), Is.Empty);
        }

        [Test]
        public void Validate_rejects_a_cut_class_in_the_summon_pool()
        {
            var db = Copy();
            var cut = CutIds(db).First();
            db.Classes[cut].Acquire = Acquire.Summon;
            Assert.That(CutProblems(db), Has.Some.Contains("Acquire Summon").And.Contains(cut));
        }

        [Test]
        public void Validate_rejects_a_CutInto_that_is_itself_cut()
        {
            var db = Copy();
            var cuts = CutIds(db).ToList();
            Assume.That(cuts.Count, Is.GreaterThanOrEqualTo(2));
            db.Classes[cuts[0]].CutInto = cuts[1];
            Assert.That(CutProblems(db), Has.Some.Contains($"class {cuts[0]}: CutInto"));
        }

        // ── pools ──

        [Test]
        public void Cut_classes_leave_the_wanderer_summon_and_story_pools()
        {
            var c = Real;
            var s = Progression.NewGame(c, "Cut-pools");
            var cuts = CutIds(c).ToList();
            Assert.That(Wanderers.Pool(c, s).Intersect(cuts), Is.Empty);
            Assert.That(Summon.Pool(c, s).Select(d => d.Id).Intersect(cuts), Is.Empty);
            foreach (var cut in cuts)
                Assert.That(Summon.StoryPick(c, s, cut, null), Is.Not.EqualTo(cut), $"a story JoinHero never brings the cut {cut}");
            foreach (var role in Summon.StoryRoleOrder)
                Assert.That(cuts, Does.Not.Contain(Summon.StoryPick(c, s, null, role) ?? ""), role);
        }

        // ── stale saves ──

        [Test]
        public void A_save_holding_a_cut_hero_is_refused_on_load()
        {
            var c = Real;
            var cut = c.Classes.Values.First(d => d.IsCut);
            var s = Progression.NewGame(c, "Cut-load");
            s.Roster.Add(Hero(c, cut.Id, 3000));
            Assert.Throws<SaveSync.SaveVersionException>(() => SaveSync.Sync(s, c), "no conversion: the game is unreleased");
        }
    }
}
