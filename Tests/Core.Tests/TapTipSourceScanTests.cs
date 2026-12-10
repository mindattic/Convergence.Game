using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T2791 (BIBLE §8 item 8, docs/TAPTIP_AUDIT.md): the source-side twin of <c>harness taptip</c>. Every
    /// construction of an element the tap-tip audit tracks (a non-button <c>Ui.Chip</c>, <c>Ui.Badge</c>, <c>Ui.Gauge</c>,
    /// <c>Ui.ProgressBar</c>, <c>Ui.StatusPip</c>, a term-less <c>RowIcon.Badge</c>, and the order-pips / kind-icon badge /
    /// true-wound pip classes) in Assets/Convergence/App (Dev/ and Automation/ aside) carries its tap-tip, or its
    /// <c>Ui.NoTip</c> exception, in the same statement or the few lines after it. A site tipped some other way (a helper,
    /// its callers, an ancestor) is in <see cref="Allowed"/> with the reason; an allowlist entry no site uses fails too.</summary>
    public class TapTipSourceScanTests
    {
        /// <summary>Lines after the statement's end a tip may sit on.</summary>
        private const int Window = 6;

        /// <summary>(file name, text the site's statement holds, why it needs no tip of its own).</summary>
        private static readonly (string File, string Snippet, string Reason)[] Allowed =
        {
            ("BattleScreen.EnemyIntent.cs", "IntentChip(Ui.Chip(", "IntentChip marks both intent chips Ui.NoTip (unpickable over the board; the hero's hold card names the hit)"),
            ("BattleScreen.Hud.cs", "Ui.StatusPip(icon, letter, color, 40, row)", "StatusRow returns the pip and every caller tips it (Ui.TapTip stun, AttachStatusInspect buffs)"),
            ("BattleScreen.Vanish.cs", "Ui.StatusPip(\"vanished\"", "unpickable inside vanishedChip, whose own tap opens the Vanished card (TapTipClass)"),
        };

        private static readonly Regex Construction = new Regex(
            @"\b(Ui\.Chip|Ui\.Badge|Ui\.Gauge|Ui\.ProgressBar|Ui\.StatusPip|RowIcon\.Badge)\(|AddToClassList\(""(order-pips|kind-icon__badge|true-wound-pip)""\)");

        private static readonly Regex Tipped = new Regex(
            @"\b(TapTip|NoTip|TapTipClass)\b|InspectCard\.(Attach|ShowTerm|Tap)\(|TrueWoundUi\.(Tip|Pip)\(");

        [Test]
        public void TrackedConstructionsCarryATapTip()
        {
            string root = Path.Combine(RepoRoot, "Assets", "Convergence", "App");
            var bad = new List<string>();
            var used = new HashSet<int>();
            foreach (var path in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories).OrderBy(p => p))
            {
                string rel = path.Substring(root.Length + 1).Replace('\\', '/');
                if (rel.StartsWith("Dev/") || rel.StartsWith("Automation/") || rel.Contains("/Dev/") || rel.Contains("/Automation/")) continue;
                string src = StripComments(File.ReadAllText(path));
                foreach (Match m in Construction.Matches(src))
                {
                    if (m.Groups[1].Success)
                    {
                        var (args, commas) = Args(src, m.Index + m.Length - 1);
                        if (m.Groups[1].Value == "RowIcon.Badge" && commas >= 2) continue; // the term overload tips itself
                        if (m.Groups[1].Value == "Ui.Chip" && args.Contains("onClick")) continue; // a button: its tap is its own
                    }
                    int start = new[] { src.LastIndexOf(';', m.Index), src.LastIndexOf('{', m.Index), src.LastIndexOf('}', m.Index) }.Max() + 1;
                    int end = src.IndexOf(';', m.Index + m.Length);
                    if (end < 0) end = src.Length;
                    for (int i = 0; i < Window && end < src.Length; i++)
                    {
                        int nl = src.IndexOf('\n', end + 1);
                        end = nl >= 0 ? nl : src.Length;
                    }
                    string span = src.Substring(start, end - start);
                    if (Tipped.IsMatch(span)) continue;
                    string file = Path.GetFileName(path);
                    int allow = System.Array.FindIndex(Allowed, a => a.File == file && span.Contains(a.Snippet));
                    if (allow >= 0) { used.Add(allow); continue; }
                    int line = src.Take(m.Index).Count(ch => ch == '\n') + 1;
                    string text = src.Substring(m.Index, System.Math.Min(70, src.Length - m.Index)).Replace('\n', ' ');
                    bad.Add($"{rel}:{line} {text}");
                }
            }
            var stale = Allowed.Where((a, i) => !used.Contains(i)).Select(a => $"{a.File}: {a.Snippet}").ToList();
            Assert.That(bad, Is.Empty, "tracked elements with no Ui.TapTip / Ui.NoTip (BIBLE §8 item 8; tip it, NoTip it with a reason, or allowlist it here):\n" + string.Join("\n", bad));
            Assert.That(stale, Is.Empty, "allowlist entries no site matches any more (drop them):\n" + string.Join("\n", stale));
        }

        /// <summary>Source with /* */ and // comments blanked (newlines kept, so line numbers hold).</summary>
        private static string StripComments(string src)
        {
            src = Regex.Replace(src, @"/\*.*?\*/", m => new string('\n', m.Value.Count(ch => ch == '\n')), RegexOptions.Singleline);
            return Regex.Replace(src, @"(?<!:)//[^\n]*", "");
        }

        /// <summary>The argument text of the call whose "(" is at <paramref name="open"/>, and its top-level comma count.</summary>
        private static (string Args, int Commas) Args(string src, int open)
        {
            int depth = 0, commas = 0;
            for (int j = open; j < src.Length; j++)
            {
                char ch = src[j];
                if (ch == '(' || ch == '[' || ch == '{') depth++;
                else if (ch == ')' || ch == ']' || ch == '}')
                {
                    if (--depth == 0) return (src.Substring(open + 1, j - open - 1), commas);
                }
                else if (ch == ',' && depth == 1) commas++;
            }
            return ("", 0);
        }
    }
}
