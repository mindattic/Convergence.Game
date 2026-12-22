using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>The kit's small controls (docs/DESIGN_SYSTEM.md §3, GG-T2048): icon button, chip, badge, segmented control and
    /// progress bar. Each takes its sizes from <see cref="Size"/> and its look from Theme.uss's <c>.kit-*</c> rules; a
    /// tappable one sinks on press (<see cref="Pressable{T}"/>) and shows its selection pressed in (R3).</summary>
    public static partial class Ui
    {
        /// <summary>An icon-only button (§3): a full 132 target holding <paramref name="kind"/>'s icon at
        /// <paramref name="icon"/> (an ICONS.md role: <see cref="Size.IconInline"/>, <see cref="Size.IconButton"/>,
        /// <see cref="Size.Icon"/>, <see cref="Size.IconNav"/>). A <see cref="RowKind.Confirm"/> one is select-then-confirm
        /// unless <paramref name="confirmTap"/> says otherwise.</summary>
        public static Button IconButton(RowKind kind, Action onClick, VisualElement parent, float icon = Size.IconButton,
            string classes = null, bool? confirmTap = null, Texture2D tex = null)
        {
            var b = RowIcon.IconButton("", kind, onClick, "btn--icon " + (classes ?? ""), parent, confirmTap, tex);
            var i = b.Q(className: RowIcon.Class);
            i.style.width = i.style.height = icon;
            return b;
        }

        /// <summary>A chip (§3): a pill holding an optional inline icon (<see cref="Size.IconInline"/>) and a short label. With
        /// <paramref name="onClick"/> it is a full tap target that sinks on press; <paramref name="selected"/> shows it pressed
        /// in (<see cref="SetSelected"/>). <paramref name="tone"/> colours the label (gold, dim, good, bad). <paramref name="tex"/>,
        /// a set icon (<see cref="Art.UiIcon"/>), replaces the kind's icon.</summary>
        public static VisualElement Chip(string text, VisualElement parent, RowKind? icon = null, Action onClick = null,
            bool selected = false, string tone = null, string name = null, Texture2D tex = null)
        {
            var chip = El("kit-chip", parent);
            if (name != null) chip.name = name;
            if (icon.HasValue || tex != null)
            {
                var i = chip.KindIcon(icon ?? RowKind.Status, tex);
                i.style.width = i.style.height = Size.IconInline;
                i.style.marginRight = Space.S8;
            }
            Text(text, "kit-chip__label " + (tone ?? ""), chip).pickingMode = PickingMode.Ignore;
            if (onClick != null)
            {
                chip.AddToClassList("kit-chip--tap");
                Tappable(chip, onClick);
            }
            SetSelected(chip, selected);
            return chip;
        }

        /// <summary>A class's elemental weaknesses and resistances as a wrapping row of chips, each led by its element's set
        /// icon (<see cref="RowIcon.ElementId"/>); the plain "No elemental weakness" line when it has none (GG-T2052).
        /// Until the first kill of its kind (<paramref name="known"/> false) it is one "Weakness: ?" chip whose card says how to
        /// find out (GG-T3745): eight elements each marked "?" would say no more.</summary>
        public static VisualElement ElementChips(Convergence.Core.Content.ClassDef d, VisualElement parent, bool known = true)
        {
            var c = GameApp.I.Content;
            if (!known)
            {
                var hidden = El("row", parent);
                hidden.name = "element-chips";
                TapTip(Chip(UiText.Get("bestiary/element/unknown"), hidden, tone: "dim"),
                    () => new Convergence.Core.Content.GlossaryEntry { Id = "element-unknown", Term = UiText.Get("bestiary/elements"), Text = UiText.Get("bestiary/element/unknown-tip") });
                return hidden;
            }
            var parts = Convergence.Meta.BestiaryKnowledge.ElementParts(c, d);
            if (parts.Count == 0) return Text(Convergence.Meta.BestiaryKnowledge.ElementLine(c, d), "tiny dim", parent);
            var row = El("row", parent);
            row.name = "element-chips";
            row.style.flexWrap = Wrap.Wrap;
            foreach (var p in parts)
                // GG-T2786: each chip explains its element (element-fire ... element-poison; not the Poisoned status).
                TapTip(Chip(char.ToUpperInvariant(p.Text[0]) + p.Text.Substring(1), row, tone: "dim", tex: Art.UiIcon(RowIcon.ElementId(p.Type))),
                    "element-" + p.Type.ToString().ToLowerInvariant());
            return row;
        }

        /// <summary>A badge (§3): a small count or word on a pill that takes no taps (a nav tab's count, "New").
        /// <paramref name="classes"/> adds placement (<c>kit-navtab-badge</c>) or a tone.</summary>
        public static Label Badge(string text, VisualElement parent, string classes = null)
        {
            var b = Text(text, "kit-badge " + (classes ?? ""), parent);
            b.pickingMode = PickingMode.Ignore;
            return b;
        }

        /// <summary>Shows a chip or segment selected (pressed in, R3) or not.</summary>
        public static void SetSelected(VisualElement e, bool selected)
        {
            e.EnableInClassList("kit-chip--selected", selected && e.ClassListContains("kit-chip"));
            e.EnableInClassList("kit-segment--selected", selected && e.ClassListContains("kit-segment"));
        }

        /// <summary>A segmented control (§3): one row of equal buttons sharing the width, exactly one selected and shown
        /// pressed in. A tap on another moves the selection and runs <paramref name="onPick"/>; a tap on the selected one
        /// does nothing. Each segment is named <c>seg-</c> plus its label (lower case, dashes). Returns the row.</summary>
        public static VisualElement Segmented(string[] options, int selected, Action<int> onPick, VisualElement parent, string name = null)
        {
            var row = El("kit-segmented", parent);
            if (name != null) row.name = name;
            var segs = new Button[options.Length];
            for (int i = 0; i < options.Length; i++)
            {
                int idx = i;
                var b = segs[i] = Button(options[i], null, "btn--small kit-segment", row);
                b.name = "seg-" + options[i].ToLowerInvariant().Replace(' ', '-');
                b.clicked += () =>
                {
                    if (b.ClassListContains("kit-segment--selected")) return;
                    foreach (var s in segs) SetSelected(s, s == b);
                    onPick?.Invoke(idx);
                };
                SetSelected(b, i == selected);
            }
            return row;
        }

        /// <summary>A progress bar (§3): the kit's gauge (<see cref="Gauge"/>) across the width, with an optional
        /// <paramref name="label"/> ("3 / 10") at its right. <see cref="SetProgress"/> moves it. Returns the bar.</summary>
        public static VisualElement ProgressBar(float frac, VisualElement parent, string label = null, string name = null)
        {
            var bar = El("kit-progress", parent);
            if (name != null) bar.name = name;
            Gauge(frac, bar).AddToClassList("kit-progress__gauge");
            var l = Caption(label ?? "", bar);
            l.AddToClassList("kit-progress__label");
            l.name = "progress-label";
            l.style.display = string.IsNullOrEmpty(label) ? DisplayStyle.None : DisplayStyle.Flex;
            return bar;
        }

        /// <summary>Moves a <see cref="ProgressBar"/> to <paramref name="frac"/>, and its label when one is given.</summary>
        public static void SetProgress(VisualElement bar, float frac, string label = null)
        {
            SetGauge(bar.Q(className: "gauge"), frac);
            if (label == null) return;
            var l = bar.Q<Label>("progress-label");
            l.text = label;
            l.style.display = label.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
        }

        /// <summary>A text box (§3): an ink well in a frame rim, body text at <c>--type-base</c>, a full target tall. It opens the
        /// in-game keyboard, never the phone's own (GG-T2864). <paramref name="multiline"/> wraps from the top left and scrolls (a transfer code); its caller sets the height.</summary>
        public static InputBox Input(string name, string value, VisualElement parent, int maxLength, bool multiline = false,
            bool readOnly = false)
        {
            var f = new InputBox(maxLength, multiline, readOnly) { name = name };
            f.SetValueWithoutNotify(value);
            parent?.Add(f);
            return f;
        }

        // ── Commit: highlight + thumb-reach OK (GG-T2764) ─────────────────────────────────────────────────────────────

        private sealed class CommitInfo { public Func<string> Spend; public bool Always; }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<VisualElement, CommitInfo> commits =
            new System.Runtime.CompilerServices.ConditionalWeakTable<VisualElement, CommitInfo>();
        private static VisualElement commitBar;

        /// <summary>GG-T2764: marks a select-then-confirm choice (<see cref="Button"/> or <see cref="Tappable{T}"/> with
        /// <c>confirmTap</c>, every <see cref="RowKind.Confirm"/> button) as one that commits something: buy, sell, craft,
        /// spend currency, summon, upgrade, discard. Its first tap highlights it (pressed in, <c>.tap--selected</c>) and
        /// raises the OK bar at the foot of the screen, inside the safe area where the thumb rests; OK (or a second tap on
        /// the choice) runs it, the bar's cross or a tap on another choice drops it. <paramref name="spend"/> says what OK
        /// will spend ("Spend 120 G for Iron Sword"): the bar shows it and holding OK explains it. <paramref name="always"/>
        /// asks for OK on a mouse click and a keyboard submit too (for a choice whose modal confirm this replaced); without
        /// it a mouse click runs at once as before (GG-T1942). Navigation-only rows stay one tap: don't mark them.</summary>
        public static T Commit<T>(T choice, Func<string> spend, bool always = false) where T : VisualElement
        {
            if (choice == null) return null;
            commits.Remove(choice);
            commits.Add(choice, new CommitInfo { Spend = spend, Always = always });
            return choice;
        }

        private static bool CommitAlways(VisualElement e) => e != null && commits.TryGetValue(e, out var c) && c.Always;

        private static string CommitSpend(VisualElement e)
        {
            if (e == null || !commits.TryGetValue(e, out var c) || c.Spend == null) return null;
            try { return c.Spend(); } catch (Exception ex) { Debug.LogException(ex); return null; }
        }

        /// <summary>Drops the highlighted choice and its OK bar, if any.</summary>
        public static void ClearCommit()
        {
            if (tapSelected != null)
            {
                tapSelected.RemoveFromClassList("tap--selected");
                tapSelected.UnregisterCallback<DetachFromPanelEvent>(CommitDetached);
            }
            tapSelected = null;
            commitBar?.RemoveFromHierarchy();
            commitBar = null;
        }

        private static void CommitDetached(DetachFromPanelEvent _) => ClearCommit();

        /// <summary>The OK bar for <paramref name="choice"/>: on its screen's root (which the router keeps inside the
        /// safe area, §26.5), along the bottom edge. <paramref name="focus"/> puts keyboard focus on OK.</summary>
        private static void ShowCommitBar(VisualElement choice, Action run, bool focus)
        {
            var root = choice.parent;
            while (root != null && !(root.name != null && root.name.StartsWith("screen-"))) root = root.parent;
            root ??= GameApp.I?.Router?.Current?.Root;
            if (root == null) return;
            string spend = CommitSpend(choice);
            var bar = El("commit-bar", root);
            bar.name = "commit-bar";
            bar.pickingMode = PickingMode.Position;
            var text = Text(string.IsNullOrEmpty(spend) ? UiText.Get("commit/tap-ok") : spend, "kit-text commit-bar__spend grow", bar);
            text.name = "commit-spend";
            text.style.whiteSpace = WhiteSpace.NoWrap; // one line: shrinks, then marquees (GG-T2811)
            var cancel = IconButton(RowKind.Close, ClearCommit, bar, Size.IconButton, "btn--small");
            cancel.name = "commit-cancel";
            var ok = RowIcon.IconButton(UiText.Get("common/ok"), RowKind.Confirm, () =>
            {
                bool live = choice.panel != null && choice.enabledInHierarchy && !choice.ClassListContains("btn--disabled");
                ClearCommit();
                if (live) run?.Invoke();
                else GameApp.I?.Audio?.Sfx("ui.error");
            }, "btn--primary", bar, confirmTap: false);
            ok.name = "commit-ok";
            // The tap-tip: holding OK says what it will spend, and OK does nothing on that release.
            InspectCard.Attach(ok, body => InspectCard.Explain(body, null, UiText.Get("common/ok"), UiText.Get("commit/confirm"), Palette.Term,
                string.IsNullOrEmpty(spend) ? UiText.Get("commit/confirms") : spend, Array.Empty<string>()));
            choice.RegisterCallback<DetachFromPanelEvent>(CommitDetached);
            commitBar = bar;
            if (focus) ok.Focus();
        }
    }
}
