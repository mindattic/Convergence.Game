using UnityEngine.UIElements;

namespace Convergence.App
{
    // MA:ARCH(GG-T2864 < GG-T3734) In-game typing
    //   Purpose:   every word the player types goes through one themed keyboard; the phone's own keyboard never opens.
    //   Shape:     InputBox (the box, what callers hold) -> TextEntry (the edits) <- OnScreenKeyboard (the keys, one at a time).
    //   Flow:      a tap on a box, or focus on a phone -> OnScreenKeyboard.Open(box) -> keys edit the box -> Done, Back, a tap
    //              elsewhere, a screen change or the box leaving the panel closes it.
    //   Contracts: a hardware keyboard types into the focused box whether or not the keys are up. The box is lifted clear of
    //              the keys. InputBox raises ChangeEvent<string> as a TextField did. No TextField or TouchScreenKeyboard
    //              anywhere in the App (InGameTypingSourceScanTests).
    //   Files:     this, TextEntry.cs, OnScreenKeyboard.cs, Theme.uss (.kit-input, .kit-keyboard, .kit-key).

    /// <summary>GG-T2864: the kit's text box (<see cref="Ui.Input"/>).</summary>
    public sealed class InputBox : VisualElement
    {
        // MA:PLAN(GG-T2864) INotifyValueChanged<string>, the caret, hardware keys, copy and paste, tap to place the caret.
    }
}
