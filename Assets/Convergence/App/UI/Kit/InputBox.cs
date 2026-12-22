using System;
using UnityEngine;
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
    public sealed class InputBox : VisualElement, INotifyValueChanged<string>
    {
        /// <summary>The caret, drawn as part of the text so it follows wrapping and any font size.</summary>
        private const string CaretMark = "|";
        /// <summary>A transfer code runs to megabytes; only this many characters round the caret are laid out.</summary>
        private const int ShownMax = 4000;

        private readonly TextEntry entry;
        private readonly Label text;
        private readonly ScrollView scroll;
        private readonly bool readOnly;
        private bool focused, pressed;

        public bool Multiline { get; }

        public InputBox(int maxLength, bool multiline, bool readOnly)
        {
            entry = new TextEntry(maxLength, multiline);
            Multiline = multiline;
            this.readOnly = readOnly;
            focusable = !readOnly;
            AddToClassList("kit-input");
            text = new Label { enableRichText = false, pickingMode = PickingMode.Ignore };
            text.AddToClassList("kit-input__text");
            text.AddToClassList("fit-off");
            if (multiline)
            {
                AddToClassList("kit-input--multiline");
                scroll = new ScrollView(ScrollViewMode.Vertical);
                scroll.AddToClassList("grow");
                scroll.Add(text);
                Add(scroll);
            }
            else Add(text);
            if (readOnly) return;

            // A press opens the keys on its release: the box is lifted then, and must not slide out from under the finger.
            RegisterCallback<PointerDownEvent>(_ => pressed = true, TrickleDown.TrickleDown);
            RegisterCallback<PointerLeaveEvent>(_ => pressed = false);
            RegisterCallback<PointerCancelEvent>(_ => pressed = false);
            RegisterCallback<ClickEvent>(e => { pressed = false; Focus(); PlaceCaret(e.position); OnScreenKeyboard.Open(this); });
            RegisterCallback<FocusInEvent>(_ => { focused = true; if (Application.isMobilePlatform && !pressed) OnScreenKeyboard.Open(this); Render(); });
            RegisterCallback<FocusOutEvent>(_ => { focused = false; Render(); });
            RegisterCallback<KeyDownEvent>(OnKey);
            // Arrows, Space and Enter belong to the text here, not to moving focus or pressing.
            RegisterCallback<NavigationMoveEvent>(e =>
            {
                if (e.direction == NavigationMoveEvent.Direction.Next || e.direction == NavigationMoveEvent.Direction.Previous) return;
                e.StopPropagation();
                focusController?.IgnoreEvent(e);
            });
            RegisterCallback<NavigationSubmitEvent>(e => e.StopPropagation());
            RegisterCallback<GeometryChangedEvent>(_ => KeepCaretInView());
        }

        public string value
        {
            get => entry.Text;
            set => Edit(x => x.Set(value));
        }

        public void SetValueWithoutNotify(string newValue)
        {
            entry.Set(newValue);
            Render();
        }

        public void SelectAll() { entry.SelectAll(); Render(); }

        /// <summary>The first letter of a name: the keyboard opens on capitals there.</summary>
        internal bool AtWordStart => !Multiline && (entry.AllSelected || entry.Caret == 0 || entry.Text[entry.Caret - 1] == ' ');

        /// <summary>One edit from either keyboard: redraws, and tells the caller when the words changed.</summary>
        internal void Edit(Action<TextEntry> change)
        {
            var before = entry.Text;
            change(entry);
            Render();
            if (entry.Text == before) return;
            using (var e = ChangeEvent<string>.GetPooled(before, entry.Text))
            {
                e.target = this;
                SendEvent(e);
            }
        }

        private void OnKey(KeyDownEvent e)
        {
            bool command = e.ctrlKey || e.commandKey;
            switch (e.keyCode)
            {
                case KeyCode.Backspace: Edit(x => x.Backspace()); break;
                case KeyCode.Delete: Edit(x => x.Delete()); break;
                case KeyCode.LeftArrow: Edit(x => x.Left()); break;
                case KeyCode.RightArrow: Edit(x => x.Right()); break;
                case KeyCode.Home: Edit(x => x.MoveTo(0)); break;
                case KeyCode.End: Edit(x => x.MoveTo(x.Text.Length)); break;
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                    if (!Multiline) return; // the caller's own submit
                    Edit(x => x.Insert("\n"));
                    break;
                case KeyCode.A when command: SelectAll(); break;
                case KeyCode.V when command: Edit(x => x.Insert(GUIUtility.systemCopyBuffer)); break;
                case KeyCode.C when command: GUIUtility.systemCopyBuffer = entry.Text; break;
                default:
                    // The letter comes in its own event, with no key code. AltGr reports Ctrl and Alt together.
                    if (e.character < ' ' || (command && !e.altKey)) return;
                    Edit(x => x.Insert(e.character.ToString()));
                    break;
            }
            e.StopPropagation();
        }

        /// <summary>A tap in a one-line box puts the caret between the letters nearest it; a tap in a long text only opens the keys.</summary>
        private void PlaceCaret(Vector2 panelPoint)
        {
            if (Multiline) return;
            float x = text.WorldToLocal(panelPoint).x;
            int at = 0;
            while (at < entry.Text.Length && (WidthOf(at) + WidthOf(at + 1)) / 2f < x) at++;
            entry.MoveTo(at);
            Render();
        }

        private float WidthOf(int chars) =>
            text.MeasureTextSize(entry.Text.Substring(0, chars), 0f, MeasureMode.Undefined, 0f, MeasureMode.Undefined).x;

        internal void Render()
        {
            bool editing = !readOnly && (focused || OnScreenKeyboard.Field == this);
            EnableInClassList("kit-input--editing", editing);
            EnableInClassList("kit-input--selected", editing && entry.AllSelected);
            int from = Mathf.Clamp(entry.Caret - ShownMax / 2, 0, Mathf.Max(0, entry.Text.Length - ShownMax));
            var shown = entry.Text.Substring(from, Mathf.Min(ShownMax, entry.Text.Length - from));
            text.text = editing && !entry.AllSelected ? shown.Insert(entry.Caret - from, CaretMark) : shown;
            KeepCaretInView();
        }

        private void KeepCaretInView()
        {
            if (panel == null) return;
            if (scroll != null)
            {
                if (entry.Caret == entry.Text.Length && !readOnly)
                    schedule.Execute(() => scroll.scrollOffset = new Vector2(0f, scroll.verticalScroller.highValue));
                return;
            }
            float over = float.IsNaN(contentRect.width) ? 0f : WidthOf(entry.Caret) + Space.S16 - contentRect.width;
            text.style.translate = new Translate(-Mathf.Max(0f, over), 0f);
        }
    }
}
