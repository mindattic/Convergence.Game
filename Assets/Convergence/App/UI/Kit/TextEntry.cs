namespace Convergence.App
{
    /// <summary>GG-T2864: the text an <see cref="InputBox"/> edits: the words, where the caret stands and whether everything is
    /// selected. Pure logic, so the edits are tested without a panel.</summary>
    public sealed class TextEntry
    {
        // MA:PLAN(GG-T2864) Insert, Backspace, Delete, Move, Clear, SelectAll; a limit on length; surrogate pairs move whole.
    }
}
