using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T2864 (DESIGN_SYSTEM R12): all typing goes through <c>Ui.Input</c> and the in-game keyboard. No App file uses
    /// UI Toolkit's TextField, which opens the phone's own keyboard, or TouchScreenKeyboard itself.</summary>
    public class InGameTypingSourceScanTests
    {
        private static readonly Regex OsTyping = new Regex(@"\bTextField\b|\bTouchScreenKeyboard\b");
        private static readonly Regex LineComment = new Regex(@"//.*");

        [Test]
        public void No_text_field_or_phone_keyboard_in_the_app()
        {
            var found = new List<string>();
            string root = Path.Combine(RepoRoot, "Assets", "Convergence", "App");
            foreach (var file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                var lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                    if (OsTyping.IsMatch(LineComment.Replace(lines[i], ""))) found.Add($"{Path.GetFileName(file)}:{i + 1} {lines[i].Trim()}");
            }
            Assert.That(found, Is.Empty, "use Ui.Input (InputBox), which types through the in-game keyboard:\n" + string.Join("\n", found));
        }
    }
}
