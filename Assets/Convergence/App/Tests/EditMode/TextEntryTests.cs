using NUnit.Framework;

namespace Convergence.App.Tests
{
    /// <summary>GG-T2864: what the keys do to the text in a box.</summary>
    public class TextEntryTests
    {
        private static TextEntry Entry(string text, int max = 10, bool multiline = false)
        {
            var e = new TextEntry(max, multiline);
            e.Set(text);
            return e;
        }

        [Test]
        public void Typing_goes_in_at_the_caret()
        {
            var e = Entry("Ada");
            e.Left();
            e.Insert("m");
            Assert.That(e.Text, Is.EqualTo("Adma"));
            Assert.That(e.Caret, Is.EqualTo(3));
        }

        [Test]
        public void The_limit_drops_what_does_not_fit()
        {
            var e = Entry("12345678");
            e.Insert("abcd");
            Assert.That(e.Text, Is.EqualTo("12345678ab"));
            Assert.That(Entry("0123456789ABC").Text, Is.EqualTo("0123456789"));
        }

        [Test]
        public void Typing_over_a_full_selection_replaces_it_and_Backspace_clears_it()
        {
            var e = Entry("Commander");
            e.SelectAll();
            e.Insert("X");
            Assert.That(e.Text, Is.EqualTo("X"));
            e.SelectAll();
            e.Backspace();
            Assert.That(e.Text, Is.Empty);
        }

        [Test]
        public void Backspace_at_the_start_and_Delete_at_the_end_do_nothing()
        {
            var e = Entry("ab");
            e.Delete();
            e.MoveTo(0);
            e.Backspace();
            Assert.That(e.Text, Is.EqualTo("ab"));
        }

        [Test]
        public void A_surrogate_pair_is_never_split()
        {
            const string face = "\uD83D\uDE00";
            var e = Entry("a" + face);
            e.Left();
            Assert.That(e.Caret, Is.EqualTo(1));
            e.Right();
            e.Backspace();
            Assert.That(e.Text, Is.EqualTo("a"));
            Assert.That(Entry("a" + face, max: 2).Text, Is.EqualTo("a"));
        }

        [Test]
        public void Line_breaks_stay_only_in_a_multiline_box()
        {
            Assert.That(Entry("a\r\nb").Text, Is.EqualTo("ab"));
            Assert.That(Entry("a\r\nb", multiline: true).Text, Is.EqualTo("a\nb"));
        }
    }
}
