using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>Backgrounds at the art's own resolution, named after their story region (GG-T353, BIBLE §12.1). Owner
    /// 2026-11-07: "make sure the source files for the Backgrounds all get proper naming to identify them to their world
    /// lore counterparts". Every GridGame2026 biome backdrop is imported at 1536×3072 as <c>&lt;region&gt;_NN</c>, and
    /// each main campaign theme names its set in campaign.json.</summary>
    public class BackgroundsTests
    {
        private static string Folder => Path.Combine(RepoRoot, "Assets", "Convergence", "Resources", "Backgrounds");

        private static bool OnDisk(string resourceKey) =>
            File.Exists(Path.Combine(RepoRoot, "Assets", "Convergence", "Resources", resourceKey.Replace('/', Path.DirectorySeparatorChar) + ".jpg"))
            || File.Exists(Path.Combine(RepoRoot, "Assets", "Convergence", "Resources", resourceKey.Replace('/', Path.DirectorySeparatorChar) + ".png"));

        /// <summary>Theme id → (set, image count, source size): the eight campaign regions. The GridGame2026 biomes
        /// (Moors, RedThorns, ElectricWasteland, UnderTheBridge, CyberNecropolis less its two byte-identical duplicates)
        /// and the owner's own landscapes.</summary>
        private static readonly Dictionary<string, (string set, int count, int w, int h)> Expected = new Dictionary<string, (string, int, int, int)>
        {
            ["greenvalley"] = ("tithe-moors", 5, 1536, 3072),
            ["bloom"] = ("bloom", 8, 768, 1536), // GG-T347
            ["lanternroad"] = ("lantern-road", 4, 768, 1536), // GG-T345: the owner's four lantern-road landscapes, native size
            ["swamp"] = ("arkgrave", 5, 1536, 3072),
            ["desert"] = ("shardfall", 5, 1536, 3072),
            ["morrowsshadow"] = ("morrows-shadow", 10, 768, 1536), // GG-T348
            ["cave"] = ("anchor-wastes", 4, 1536, 3072),
            ["cityruins"] = ("halcyon", 14, 1536, 3072),
        };

        private static readonly (string, int, int, int) FreeHolds = ("free-holds", 7, 768, 1536); // GG-T346: seven Free Holds landscapes
        private static readonly (string, int, int, int) Underspire = ("underspire", 9, 768, 1536); // GG-T349: nine underspire night-market landscapes
        private static readonly (string, int, int, int) Still = ("still", 6, 768, 1536);
        private static readonly (string, int, int, int) Cathedral = ("cathedral", 4, 768, 1536); // GG-T350: four cathedral landscapes

        /// <summary>GG-T2798 (decided in GG-T2781): the folded stages keep the art of the theme they were folded from
        /// through their own <c>StageDef.Background</c> set: stage id → (set, image count, source size). The folded
        /// swamp/desert/cave-04/05 never had a set of their own and show their region's.</summary>
        private static readonly Dictionary<string, (string set, int count, int w, int h)> StageSets = new Dictionary<string, (string, int, int, int)>
        {
            ["greenvalley-04"] = FreeHolds, ["greenvalley-05"] = FreeHolds,
            ["cityruins-04"] = Underspire, ["cityruins-05"] = Underspire,
            ["still-01"] = Still, ["still-02"] = Still, ["still-03"] = Still,
            ["cathedral-01"] = Cathedral, ["cathedral-02"] = Cathedral, ["cathedral-03"] = Cathedral,
        };

        private static IEnumerable<(string set, int count, int w, int h)> AllSets => Expected.Values.Concat(StageSets.Values).Distinct();

        private static IEnumerable<ThemeDef> MainThemes => Real.Campaign.Themes.Where(t => Backdrops.BaseTheme(t.Id) == t.Id);

        private static BackdropSet Probe(string set) => Backdrops.Probe(set, OnDisk);

        private static string SetOf(string theme) => Backdrops.SetOf(Real, theme);

        private static void AssertSet((string set, int count, int w, int h) e)
        {
            var (set, count, w, h) = e;
            var s = Probe(set);
            Assert.That(s.Count, Is.EqualTo(count).And.AtLeast(4), $"{set}: every image the art gives it");
            for (int i = 0; i < s.Count; i++)
            {
                var png = Path.Combine(Folder, $"{set}-{i:00}.png");
                var file = File.Exists(png) ? png : Path.Combine(Folder, $"{set}-{i:00}.jpg");
                var size = File.Exists(png) ? PngSize(file) : JpegSize(file);
                Assert.That(size, Is.EqualTo((w, h)), $"{Path.GetFileName(file)}: the original resolution, not downscaled");
            }
            Assert.That(OnDisk(Backdrops.Key(set, count)), Is.False, $"{set} has exactly {count}");
        }

        [Test]
        public void Every_main_theme_names_a_region_set_of_at_least_four_backgrounds_at_full_size()
        {
            Assert.That(MainThemes.Select(t => t.Id), Is.EquivalentTo(Expected.Keys));
            foreach (var t in MainThemes)
            {
                Assert.That(t.Backgrounds, Is.EqualTo(Expected[t.Id].set), $"{t.Id} names its region's set");
                AssertSet(Expected[t.Id]);
            }
            Assert.That(Backdrops.Resolve("greenvalley", 4, Probe, SetOf), Is.EqualTo("Backgrounds/tithe-moors-04"), "all five, not four");
            Assert.That(Backdrops.Resolve("cityruins", 13, Probe, SetOf), Is.EqualTo("Backgrounds/halcyon-13"));
        }

        [Test]
        public void A_folded_stage_shows_its_own_set_before_its_regions()
        {
            Assert.That(Real.Stages.Values.Where(st => !string.IsNullOrEmpty(st.Background)).Select(st => st.Id), Is.EquivalentTo(StageSets.Keys),
                "only the folded stages with landscapes of their own name a set");
            foreach (var kv in StageSets)
            {
                var st = Real.Stages[kv.Key];
                Assert.That(st.Background, Is.EqualTo(kv.Value.set), $"{kv.Key} names its old set");
                AssertSet(kv.Value);
                for (int i = 0; i < kv.Value.count; i++)
                    Assert.That(Backdrops.Resolve(st.Theme, i, Probe, SetOf, st.Background), Is.EqualTo(Backdrops.Key(kv.Value.set, i)), $"{kv.Key}: its own set first");
                Assert.That(Backdrops.Resolve(st.Theme, kv.Value.count, Probe, SetOf, st.Background), Is.EqualTo($"Backgrounds/{kv.Value.set}-00"), $"{kv.Key}: wraps over its own set");
                Assert.That(Backdrops.Resolve(st.Theme, 0, Probe, SetOf), Does.StartWith($"Backgrounds/{Expected[st.Theme].set}-"), $"{kv.Key}: no stage set, the region's");
            }
            Assert.That(Backdrops.Resolve("swamp", 1, Probe, SetOf, "no-such-set"), Is.EqualTo("Backgrounds/arkgrave-01"), "a stage set with no images falls back to the theme's");
        }

        [Test]
        public void Every_background_file_is_region_named_with_a_unique_meta_and_no_legacy_names_remain()
        {
            var themeIds = new HashSet<string>(Real.Campaign.Themes.Select(t => t.Id).Where(id => !AllSets.Any(e => e.set == id)));
            var files = Directory.GetFiles(Folder).Where(f => !f.EndsWith(".meta")).Select(Path.GetFileName).ToList();
            Assert.That(files, Has.Count.EqualTo(AllSets.Sum(e => e.count)), "nothing but the region sets");
            var guids = new HashSet<string>();
            foreach (var f in files)
            {
                var m = Regex.Match(f, @"^([a-z]+(?:-[a-z]+)*)-(\d\d)\.(jpg|png)$"); // GG-T561: <region-words>-NN
                Assert.That(m.Success, $"{f}: named <region>-NN");
                Assert.That(themeIds, Does.Not.Contain(m.Groups[1].Value), $"{f}: named after its region, not a theme id");
                var meta = Path.Combine(Folder, f + ".meta");
                Assert.That(File.Exists(meta), $"{f} has its .meta");
                var guid = Regex.Match(File.ReadAllText(meta), @"(?m)^guid: ([0-9a-f]{32})").Groups[1].Value;
                Assert.That(guids.Add(guid), $"{f}: its GUID is unique");
            }
            foreach (var legacy in new[] { "greenvalley", "desert", "swamp", "cave", "cityruins" })
                Assert.That(files.Where(f => f.StartsWith(legacy + "_") || f.StartsWith(legacy + "-")), Is.Empty, $"no legacy {legacy} files");
            Assert.That(Directory.GetFiles(Folder, "*.meta").Length, Is.EqualTo(files.Count), "no orphaned .meta");
        }

        /// <summary>A PNG's pixel size, from its IHDR chunk (always first, right after the signature).</summary>
        private static (int w, int h) PngSize(string path)
        {
            var b = File.ReadAllBytes(path);
            Assert.That(b.Length > 24 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47, $"{Path.GetFileName(path)} is a PNG");
            int w = (b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19];
            int h = (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23];
            return (w, h);
        }

        /// <summary>A baseline or progressive JPEG's pixel size, from its first SOF marker.</summary>
        private static (int w, int h) JpegSize(string path)
        {
            var b = File.ReadAllBytes(path);
            Assert.That(b.Length > 4 && b[0] == 0xFF && b[1] == 0xD8, $"{Path.GetFileName(path)} is a JPEG");
            int i = 2;
            while (i + 9 < b.Length)
            {
                if (b[i] != 0xFF) { i++; continue; }
                byte marker = b[i + 1];
                if (marker == 0xFF) { i++; continue; }
                int len = (b[i + 2] << 8) | b[i + 3];
                if (marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC)
                    return ((b[i + 7] << 8) | b[i + 8], (b[i + 5] << 8) | b[i + 6]);
                i += 2 + len;
            }
            return (0, 0);
        }
    }
}
