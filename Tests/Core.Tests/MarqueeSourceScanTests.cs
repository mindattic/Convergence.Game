using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T2814 (BIBLE §8 item 9, §26.6 GG-T2805 amendment, DESIGN_SYSTEM R5): single-line text never wraps or
    /// cuts; it marquees. Theme.uss and Assets/Convergence/App (Dev/ and Automation/ aside) hold no ellipsis at all
    /// (<c>text-overflow: ellipsis</c>, <c>-unity-text-overflow-position</c>, <c>TextOverflow.Ellipsis</c>), and every
    /// <c>white-space: normal</c> / <c>WhiteSpace.Normal</c> is a long-form site in <see cref="Allowed"/> with the reason
    /// it wraps; an allowlist entry no site uses fails too.</summary>
    public class MarqueeSourceScanTests
    {
        /// <summary>Lines above a C# site its snippet may sit on (the nearest line wins, the site's own first).</summary>
        private const int Window = 4;

        /// <summary>(file name, text the site's line or the few before it hold — for Theme.uss the rule's exact
        /// selector, why it wraps.</summary>
        private static readonly (string File, string Snippet, string Reason)[] Allowed =
        {
            // Theme.uss rules
            ("Theme.uss", ".icon-line > .kit-text", "the paragraph beside an icon (GG-T2811)"),
            ("Theme.uss", ".toast", "a toast is a sentence in a fixed-width pane"),
            ("Theme.uss", ".kit-text", "Ui.Para body text"),
            ("Theme.uss", ".kit-empty", "Ui.Empty explains an empty list in a sentence"),
            ("Theme.uss", ".commander-card__line", "commander card description lines"),
            // Battle
            ("BattleScreen.AbilitySheet.cs", "var sum = Ui.Text(TargetText.How(App.Content, a)", "the targeting how-to sentence (GG-T2812)"),
            ("BattleScreen.cs", "private static void PanelLine(", "a description page's refusal or hint sentence"),
            ("BattleScreen.Hud.cs", "UiText.Get(\"hud/corpse\"", "the corpse explainer sentence"),
            ("BattleScreen.Hud.cs", "kt.name = \"enemy-kit\"", "the enemy's kit list, a glossary sentence"),
            ("BattleScreen.Hud.cs", "GlossaryText.Create(GameApp.I?.Content?.TryTerm(name)", "a status row's \"name — what it does\" sentence"),
            ("BattleScreen.Hud.cs", "GlossaryText.Create(a.Description", "an ability description"),
            ("BattleScreen.Hud.cs", "Palette.OnWindow(color)", "a battle log line"),
            ("BattleScreen.Inspect.cs", "l.name = \"confirm-outcome\"", "the confirm outcome line, values kept whole by <nobr>"),
            ("BattleScreen.Inspect.cs", "m.style.color = Palette.Mana", "the confirm mana outcome line, values kept whole by <nobr>"),
            ("BattleScreen.Playback.Waves.cs", "var body = Ui.Text(line, \"h2 shadow\"", "the wave banner's story line"),
            ("BattleScreen.Resting.cs", "head.name = \"resting-head\"", "the Resting panel's explainer sentence"),
            ("BattleScreen.TapMove.cs", "parts.ConvertAll(x => $\"<nobr>", "a tap-move outcome line, values kept whole by <nobr>"),
            ("BattleScreen.Tutorial.cs", "UiText.Get(\"tutorial/next-wave\"", "a tutorial body sentence"),
            ("BattleScreen.Tutorial.cs", "t.name = \"tutorial-text\"", "the tutorial lesson body"),
            ("BattleScreen.Tutorial.cs", "ex.name = \"tutorial-example\"", "the tutorial example body"),
            ("BattleScreen.Vanish.cs", "head.name = \"vanished-head\"", "the Vanished panel's explainer sentence"),
            // Screens
            ("DialogueScreen.cs", "t.pickingMode = PickingMode.Ignore", "a dialogue line"),
            ("CharacterSelectScreen.cs", "var desc = GlossaryText.Create(def.Description", "a class description"),
            ("CharacterSelectScreen.cs", "sup.style.whiteSpace", "a class's support text"),
            ("Confirm.cs", "Ui.Text(text, \"kit-text\", w)", "the confirm body"),
            ("MercenaryScreens.cs", "pitch.style.whiteSpace", "the mercenary pitch quote (GG-T1897)"),
            ("PostBattleScreen.cs", "UiText.Get(\"results/defeat-line\")", "the defeat / retreat paragraph"),
            ("PostBattleScreen.cs", "UiText.Get(\"results/ending-line\")", "the ending paragraph"),
            ("PostBattleScreen.cs", "UiText.Get(\"results/wounds-carry\")", "the wounds paragraph"),
            ("PostBattleScreen.cs", "UiText.Get(\"results/malnourished-line\")", "the malnourished paragraph"),
            ("WindowEditorScreen.cs", "UiText.Get(\"windows/preview/sample\")", "the theme preview's sample paragraph"),
            ("RegionTravelScreen.Dots.cs", "UiText.Get(\"travel/cant-make-out\")", "a travel dot's about paragraph"),
            ("BattleScreen.AbilitySheet.cs", "UiText.Get(\"abilities/gear-tip\"", "the gear-granted ability's tap-tip sentence"),
            ("BattleScreen.AbilitySheet.cs", "UiText.Get(\"abilities/price-tip\")", "the price preview's tap-tip sentence (GG-T3433)"),
            ("AbilitiesTab.Tree.cs", "UiText.Get(\"abilities/gear-tip\"", "the gear-granted ability's tap-tip sentence"),
            // App/UI
            ("Coach.cs", "captionText.style.whiteSpace", "the coach caption"),
            ("GlossaryText.cs", "plain.style.whiteSpace", "GlossaryText with no terms is a plain sentence"),
            ("InspectCard.cs", "private static Label Line(", "inspect card body lines"),
            ("LuckyCraftUi.cs", "var text = Ui.Text(\"\", \"h2\", veil)", "the lucky-craft result sentence"),
            ("TextFit.cs", "t.layout.width > row + 1f", "a glossary word wider than its whole row hyphenates (GG-T305)"),
            ("ItemsScreen.cs", "line.name = \"grants-\" + a.Id", "the item card's sentence naming the ability a piece grants"),
            ("LevelUpScreen.cs", "GlossaryText.Create(ability.Description ?? \"\", \"kit-text dim\", statColumn)", "the unlocked ability's description"),
            ("TomeUi.cs", "\"Teaches \" + Sentence", "the tome's teaches sentence"),
            ("TomeUi.cs", "if (sentence) GlossaryText.Create(Sentence(c, a), \"kit-text\", box)", "the tome card's ability sentence"),
            ("TomeUi.cs", "GlossaryText.Create(Sentence(c, a), \"kit-text dim\", box)", "the tome row's ability sentence"),
        };

        private static readonly Regex UssEllipsis = new Regex(@"text-overflow\s*:\s*ellipsis|-unity-text-overflow-position", RegexOptions.IgnoreCase);
        private static readonly Regex CsEllipsis = new Regex(@"TextOverflow\.Ellipsis|text-overflow\s*:\s*ellipsis|-unity-text-overflow-position");
        private static readonly Regex UssWrap = new Regex(@"white-space\s*:\s*normal", RegexOptions.IgnoreCase);
        /// <summary>Setting wrap, not reading it: a comparison (<c>== WhiteSpace.Normal</c>, <c>!= ...</c>) is not a site.</summary>
        private static readonly Regex CsWrap = new Regex(@"(?<![=!]=\s*)WhiteSpace\.Normal\b|white-space\s*:\s*normal");
        private static readonly Regex UssRule = new Regex(@"([^{}]+)\{([^{}]*)\}");

        [Test]
        public void SingleLineTextMarqueesNeverEllipsisNeverStrayWraps()
        {
            var ellipsis = new List<string>();
            var wraps = new List<string>();
            var used = new HashSet<int>();

            string theme = Path.Combine(RepoRoot, "Assets", "Convergence", "Resources", "UI", "Theme.uss");
            Assert.That(File.Exists(theme), Is.True, "Theme.uss not found at " + theme);
            string uss = StripComments(File.ReadAllText(theme));
            foreach (Match m in UssEllipsis.Matches(uss)) ellipsis.Add($"Theme.uss:{LineOf(uss, m.Index)} {m.Value}");
            foreach (Match rule in UssRule.Matches(uss))
            {
                if (!UssWrap.IsMatch(rule.Groups[2].Value)) continue;
                string selector = Regex.Replace(rule.Groups[1].Value, @"\s+", " ").Trim();
                int allow = System.Array.FindIndex(Allowed, a => a.File == "Theme.uss" && a.Snippet == selector);
                if (allow >= 0) { used.Add(allow); continue; }
                wraps.Add($"Theme.uss:{LineOf(uss, rule.Index + rule.Length - rule.Groups[2].Length)} {selector}");
            }

            string root = Path.Combine(RepoRoot, "Assets", "Convergence", "App");
            var files = Directory.GetFiles(root, "*.*", SearchOption.AllDirectories)
                .Where(p => p.EndsWith(".cs") || p.EndsWith(".uss") || p.EndsWith(".uxml")).OrderBy(p => p);
            foreach (var path in files)
            {
                string rel = path.Substring(root.Length + 1).Replace('\\', '/');
                if (rel.StartsWith("Dev/") || rel.StartsWith("Automation/") || rel.Contains("/Dev/") || rel.Contains("/Automation/")) continue;
                string src = StripComments(File.ReadAllText(path));
                string[] lines = src.Split('\n');
                string file = Path.GetFileName(path);
                foreach (Match m in CsEllipsis.Matches(src)) ellipsis.Add($"{rel}:{LineOf(src, m.Index)} {m.Value}");
                foreach (Match m in CsWrap.Matches(src))
                {
                    int line = LineOf(src, m.Index);
                    string own = lines[line - 1];
                    int allow = -1;
                    // Nearest line first: the site's own line, then each line above it, up to Window.
                    for (int d = 0; d <= Window && allow < 0 && line - 1 - d >= 0; d++)
                    {
                        string near = lines[line - 1 - d];
                        allow = System.Array.FindIndex(Allowed, a => a.File == file && near.Contains(a.Snippet));
                    }
                    if (allow >= 0) { used.Add(allow); continue; }
                    wraps.Add($"{rel}:{line} {own.Trim()}");
                }
            }

            var stale = Allowed.Where((a, i) => !used.Contains(i)).Select(a => $"{a.File}: {a.Snippet}").ToList();
            Assert.That(ellipsis, Is.Empty, "ellipsis found (BIBLE §8 item 9, §26.6: single-line text never wraps or cuts, it marquees; set white-space: nowrap and let TextFit/Marquee handle overflow):\n" + string.Join("\n", ellipsis));
            Assert.That(wraps, Is.Empty, "white-space: normal / WhiteSpace.Normal outside the long-form allowlist (BIBLE §8 item 9; a one-liner is nowrap and marquees, a paragraph is allowlisted here with its reason):\n" + string.Join("\n", wraps));
            Assert.That(stale, Is.Empty, "allowlist entries no site matches any more (drop them):\n" + string.Join("\n", stale));
        }

        private static int LineOf(string src, int index) => src.Take(index).Count(ch => ch == '\n') + 1;

        /// <summary>Source with /* */ and // comments blanked (newlines kept, so line numbers hold).</summary>
        private static string StripComments(string src)
        {
            src = Regex.Replace(src, @"/\*.*?\*/", m => new string('\n', m.Value.Count(ch => ch == '\n')), RegexOptions.Singleline);
            return Regex.Replace(src, @"(?<![:""])//[^\n]*", "");
        }
    }
}
