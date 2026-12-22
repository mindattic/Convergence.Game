using System;
using System.Text;

namespace Convergence.App
{
    /// <summary>GG-T2864: the text an <see cref="InputBox"/> edits: the words, where the caret stands and whether everything is
    /// selected. Pure logic, so the edits are tested without a panel.</summary>
    public sealed class TextEntry
    {
        private readonly int max;
        private readonly bool multiline;

        public string Text { get; private set; } = "";
        /// <summary>Where the next character goes, 0..<see cref="Text"/>.Length.</summary>
        public int Caret { get; private set; }
        /// <summary>Everything is selected: the next character replaces it and Backspace clears it.</summary>
        public bool AllSelected { get; private set; }

        public TextEntry(int max, bool multiline)
        {
            this.max = max;
            this.multiline = multiline;
        }

        /// <summary>Replaces the whole text (cut at the limit) and puts the caret at its end.</summary>
        public void Set(string text)
        {
            Text = Fit(Clean(text), max);
            Caret = Text.Length;
            AllSelected = false;
        }

        /// <summary>Types or pastes <paramref name="s"/> at the caret; what goes past the limit is dropped.</summary>
        public void Insert(string s)
        {
            s = Clean(s);
            if (s.Length == 0) return;
            if (AllSelected) Clear();
            s = Fit(s, max - Text.Length);
            Text = Text.Insert(Caret, s);
            Caret += s.Length;
        }

        public void Backspace()
        {
            if (AllSelected) { Clear(); return; }
            int n = StepBack();
            Text = Text.Remove(Caret - n, n);
            Caret -= n;
        }

        public void Delete()
        {
            if (AllSelected) { Clear(); return; }
            Text = Text.Remove(Caret, StepOn());
        }

        public void Clear() => Set("");

        public void SelectAll() => AllSelected = Text.Length > 0;

        public void Left() { Caret = AllSelected ? 0 : Caret - StepBack(); AllSelected = false; }
        public void Right() { Caret = AllSelected ? Text.Length : Caret + StepOn(); AllSelected = false; }

        public void MoveTo(int at)
        {
            Caret = Math.Max(0, Math.Min(Text.Length, at));
            if (Caret > 0 && Caret < Text.Length && char.IsSurrogatePair(Text, Caret - 1)) Caret--;
            AllSelected = false;
        }

        private int StepBack() => Caret == 0 ? 0 : Caret > 1 && char.IsSurrogatePair(Text, Caret - 2) ? 2 : 1;
        private int StepOn() => Caret == Text.Length ? 0 : Caret + 1 < Text.Length && char.IsSurrogatePair(Text, Caret) ? 2 : 1;

        /// <summary>No control characters; line breaks only in a multiline box.</summary>
        private string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
                if (!char.IsControl(c) || (multiline && c == '\n')) sb.Append(c);
            return sb.ToString();
        }

        private static string Fit(string s, int room)
        {
            if (s.Length <= room) return s;
            if (room > 0 && char.IsHighSurrogate(s[room - 1])) room--;
            return s.Substring(0, Math.Max(0, room));
        }
    }
}
