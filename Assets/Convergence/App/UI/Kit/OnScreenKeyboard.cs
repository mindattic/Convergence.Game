using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>GG-T2864: the in-game keyboard (MA:ARCH in InputBox.cs). It stands along the foot of the stage, in the thumb zone, over
    /// whatever is there; the rest of the screen stays live. Ten letters across make a key 39 pt wide on a 390-pt phone, so the
    /// keys are taller than <see cref="TapTarget"/> to give each one a full target's area, and they touch, so no tap falls
    /// between two.</summary>
    public static class OnScreenKeyboard
    {
        private const string Digits = "1234567890";
        private static readonly string[] Letters = { "qwertyuiop", "asdfghjkl", "zxcvbnm" };
        private static readonly string[] Symbols = { "!@#$%&*()?", "-_+=/\\:;\"", "',.[]{}~" };
        private const float KeyShare = 10f, WideKey = 1.5f;
        /// <summary>Hold Delete this long and it repeats, this often.</summary>
        private const long RepeatAfterMs = (long)(Timing.Emphasis * 1000), RepeatEveryMs = (long)(Timing.Instant * 1000);

        private enum Case { Lower, Once, Locked }

        private static VisualElement board, lifted;
        private static Case letterCase;
        private static bool symbols;
        private static Label shiftCap;
        private static readonly List<(Label cap, char c)> letterCaps = new List<(Label, char)>();

        /// <summary>The box being typed into, or null when the keys are down.</summary>
        public static InputBox Field { get; private set; }

        public static void Open(InputBox field)
        {
            if (field == null || field == Field || GameApp.I?.Overlay == null) return;
            Close();
            Field = field;
            symbols = false;
            letterCase = field.AtWordStart ? Case.Once : Case.Lower;
            board = Ui.El("kit-keyboard", GameApp.I.Overlay);
            board.name = "keyboard";
            board.pickingMode = PickingMode.Position;
            board.style.paddingBottom = GameApp.SafeBottom + Space.S8;
            board.style.paddingLeft = GameApp.SafeLeft;
            board.style.paddingRight = GameApp.SafeRight;
            Build();
            board.RegisterCallback<GeometryChangedEvent>(Lift);
            field.RegisterCallback<DetachFromPanelEvent>(FieldGone);
            GameApp.I.Stage.RegisterCallback<PointerUpEvent>(TappedElsewhere, TrickleDown.TrickleDown);
            GameApp.I.Audio?.Sfx("ui.menu.open");
            if (!Tween.Calm)
            {
                board.AddToClassList("kit-keyboard--down");
                board.schedule.Execute(() => board?.RemoveFromClassList("kit-keyboard--down"));
            }
            field.Render();
        }

        /// <summary>Takes the keys down and puts the screen back. False when they were not up.</summary>
        public static bool Close()
        {
            if (Field == null) return false;
            var was = Field;
            Field = null;
            was.UnregisterCallback<DetachFromPanelEvent>(FieldGone);
            GameApp.I.Stage.UnregisterCallback<PointerUpEvent>(TappedElsewhere, TrickleDown.TrickleDown);
            board.RemoveFromHierarchy();
            board = null;
            if (lifted != null) lifted.style.translate = StyleKeyword.Null;
            lifted = null;
            if (Application.isMobilePlatform) was.Blur(); // on PC the hardware keyboard goes on typing
            was.Render();
            GameApp.I.Audio?.Sfx("ui.menu.close");
            return true;
        }

        // A box leaves the panel in the middle of a rebuild; the overlay is only touched once that is over.
        private static void FieldGone(DetachFromPanelEvent e)
        {
            var gone = e.target;
            board.schedule.Execute(() => { if (Field == gone && Field.panel == null) Close(); });
        }

        // After the tap has landed: closing moves the lifted screen, and the button under the finger must not slide away first.
        private static void TappedElsewhere(PointerUpEvent e)
        {
            var on = e.target as VisualElement;
            var field = Field;
            if (on == null || on == board || on == field || board.Contains(on) || field.Contains(on)) return;
            board.schedule.Execute(() => { if (Field == field) Close(); });
        }

        /// <summary>Raises the screen or window holding the box just enough to clear the keys, never past the safe top.</summary>
        private static void Lift(GeometryChangedEvent _)
        {
            if (Field?.panel == null || board.layout.height <= 0f) return;
            var app = GameApp.I;
            if (lifted == null)
            {
                var screens = app.Stage.Q("screens");
                lifted = Field;
                while (lifted.parent != null && lifted.parent != screens && lifted.parent != app.Overlay) lifted = lifted.parent;
                if (!Tween.Calm) lifted.AddToClassList("kit-lift");
            }
            var box = app.Overlay.WorldToLocal(Field.worldBound);
            float up = -lifted.resolvedStyle.translate.y; // what an earlier pass already raised
            float over = box.yMax + up + Space.S24 - (GameApp.StageHeight - board.layout.height);
            float room = box.yMin + up - GameApp.SafeTop - Space.S24;
            lifted.style.translate = new Translate(0f, -Mathf.Max(0f, Mathf.Min(over, room, board.layout.height)));
        }

        private static void Build()
        {
            board.Clear();
            letterCaps.Clear();
            shiftCap = null;
            Row(Digits);
            var rows = symbols ? Symbols : Letters;
            Row(rows[0]);
            Row(rows[1]);
            var last = Row(null);
            if (!symbols)
            {
                shiftCap = Key(last, "", "key-shift", WideKey, Shift).Q<Label>();
            }
            Characters(last, rows[2]);
            Key(last, UiText.Get("keyboard/delete"), "key-delete", WideKey, () => Type(x => x.Backspace()), repeat: true);

            var foot = Row(null);
            Key(foot, UiText.Get(symbols ? "keyboard/letters" : "keyboard/symbols"), "key-page", WideKey, () =>
            {
                symbols = !symbols;
                board.schedule.Execute(Build); // next frame: this key is still handling its own press
            });
            Key(foot, UiText.Get("keyboard/clear"), "key-clear", WideKey, () => Type(x => x.Clear()));
            Key(foot, UiText.Get("keyboard/space"), "key-space", Field.Multiline ? 3.5f : 5f, () => Type(x => x.Insert(" ")));
            if (Field.Multiline) Key(foot, UiText.Get("keyboard/enter"), "key-enter", WideKey, () => Type(x => x.Insert("\n")));
            // On release: the keys must not vanish under a finger that is still down, or its release would press what is behind.
            var done = Key(foot, UiText.Get("common/done"), "key-done", 2f, null);
            done.AddToClassList("kit-key--done");
            done.RegisterCallback<ClickEvent>(_ => Close());
            ShowCase();
        }

        private static VisualElement Row(string characters)
        {
            var row = Ui.El("row kit-keyboard__row", board);
            row.style.height = TapTarget.Current + Space.S24;
            if (characters != null) Characters(row, characters);
            return row;
        }

        private static void Characters(VisualElement row, string characters)
        {
            foreach (char c in characters)
            {
                char key = c;
                var cap = Key(row, c.ToString(), "key-" + c, 1f, () => Type(x => x.Insert(Cased(key).ToString()))).Q<Label>();
                if (char.IsLetter(c)) letterCaps.Add((cap, c));
            }
        }

        /// <summary>One key: the cell takes the tap edge to edge, the cap inside it is what shows. It acts on the way down, so quick
        /// typing with two thumbs loses nothing.</summary>
        private static VisualElement Key(VisualElement row, string label, string name, float width, Action press, bool repeat = false)
        {
            var key = Ui.Pressable(Ui.El("kit-key", row));
            key.name = name;
            key.style.width = Length.Percent(width * 100f / KeyShare);
            Ui.Text(label, "kit-key__cap", key);
            Ui.NoTip(key, "a key says what it types or does; a hold on Delete repeats");
            IVisualElementScheduledItem again = null;
            key.RegisterCallback<PointerDownEvent>(e =>
            {
                key.focusController?.IgnoreEvent(e); // the box keeps the focus, for a hardware keyboard
                if (repeat) again = key.schedule.Execute(press).StartingIn(RepeatAfterMs).Every(RepeatEveryMs);
                press?.Invoke();
            });
            key.RegisterCallback<PointerUpEvent>(_ => again?.Pause());
            key.RegisterCallback<PointerLeaveEvent>(_ => again?.Pause());
            key.RegisterCallback<PointerCancelEvent>(_ => again?.Pause());
            return key;
        }

        private static void Type(Action<TextEntry> edit)
        {
            Field.Edit(edit);
            if (Field == null || symbols || letterCase == Case.Locked) return;
            var next = Field.AtWordStart ? Case.Once : Case.Lower;
            if (next == letterCase) return;
            letterCase = next;
            ShowCase();
        }

        private static char Cased(char c) => letterCase == Case.Lower ? c : char.ToUpperInvariant(c);

        /// <summary>One capital, then locked, then small letters.</summary>
        private static void Shift()
        {
            letterCase = letterCase == Case.Lower ? Case.Once : letterCase == Case.Once ? Case.Locked : Case.Lower;
            ShowCase();
        }

        private static void ShowCase()
        {
            foreach (var (cap, c) in letterCaps) cap.text = Cased(c).ToString();
            if (shiftCap == null) return;
            shiftCap.text = UiText.Get(letterCase == Case.Locked ? "keyboard/caps" : "keyboard/shift");
            shiftCap.parent.EnableInClassList("kit-key--on", letterCase != Case.Lower);
        }
    }
}
