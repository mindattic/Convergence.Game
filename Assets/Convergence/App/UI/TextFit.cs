using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T305 (owner: "perfect text wrapping on all things (hyphenated or word wrap as an option), and one-line things
    /// like buttons have a restarting marquee"). GG-T3849 (owner: "it should already know what needs wrapping before the screen
    /// is shown"): a text is fitted inside the layout step that first sizes it (<see cref="Watch"/>), which runs again before
    /// anything is painted, and a screen's fade lifts only once its text has settled (<see cref="Settle"/>). A slow pass over
    /// every TextElement on the panel, a few times a second, catches what changes later:
    /// <list type="bullet">
    /// <item>Wrapped text (white-space: normal) is laid out by <see cref="LineBreaker"/> against its real width and font:
    /// no lone word on the last line, no single letter ending a line, an overlong word hyphenated instead of cut
    /// mid-glyph, and with Settings → Text wrapping → Hyphenate a word that would leave a ragged line breaks at a
    /// <see cref="Hyphenation"/> point. When the engine's own greedy wrap is already clean the text is left untouched;
    /// otherwise the label gets explicit line breaks, re-laid when its width, font size, the setting or its text changes
    /// (a text that grows letter by letter must hold still for one pass first, so a typewriter is never re-flowed mid-line).</item>
    /// <item>Single-line text (white-space: nowrap) that is wider than its box becomes a <see cref="Marquee"/> (GG-T2810: the
    /// owner's cycle, held still at the left with Reduce Motion). A one-line text never falls back to wrapping: only text
    /// that is white-space: normal by its own style is ever wrapped or re-laid here.</item>
    /// <item>A word in a GlossaryText row (GG-T300) wider than the row becomes a wrapped label, so it hyphenates too.</item>
    /// </list>
    /// </summary>
    public static class TextFit
    {
        /// <summary>Pass interval, ms.</summary>
        public const long Interval = 120;
        /// <summary>Lines are fitted this much narrower than the box, so the engine never re-wraps one of ours by a hair.</summary>
        private const float Slack = 2f;

        public static bool Hyphenate { get; private set; }
        private static int generation;

        private sealed class WrapState
        {
            public string Source, Output, Seen;
            public float Width, MaxLine, FontSize, ParentWidth;
            public int Generation = -1;
            public bool Pinned, ParentKnown;
            public StyleLength PrevMinWidth;
        }

        /// <summary>
        /// Our lines are measured to fit; but a label sized to its own text would then be exactly as wide as its longest
        /// line, and the engine re-wraps a line at exactly its own width by a rounding hair. So a re-laid label keeps a
        /// minimum width of its longest line plus <see cref="Slack"/> (never more than the width it was laid out in).
        /// </summary>
        private static void Unpin(TextElement t, WrapState st)
        {
            if (!st.Pinned) return;
            t.style.minWidth = st.PrevMinWidth;
            Edited();
            st.Pinned = false;
        }

        private static readonly ConditionalWeakTable<TextElement, WrapState> wraps = new ConditionalWeakTable<TextElement, WrapState>();

        public static void Install(VisualElement root)
        {
            if (root == null) return;
            root.schedule.Execute(() => Pass(root)).Every(Interval);
        }

        /// <summary>Applies the Text wrapping setting live (and a font change): every wrapped label is re-laid on the next pass.</summary>
        public static void Configure(bool hyphenate)
        {
            Hyphenate = hyphenate;
            generation++;
        }

        /// <summary>The words an element was given (before line breaks or a marquee's hiding tag), for automation and audits.</summary>
        public static string SourceOf(TextElement e)
        {
            if (e == null) return null;
            if (wraps.TryGetValue(e, out var st) && st.Output != null && e.text == st.Output) return st.Source;
            return Marquee.SourceOf(e);
        }

        public static void Pass(VisualElement root)
        {
            // GG-T711: a new screen shape moves the shrink floor; every shrunk label is fitted again.
            if (Mathf.Abs(TypeFloor.ShrinkFloor - lastFloor) > 0.01f) { lastFloor = TypeFloor.ShrinkFloor; generation++; }
            root.Query<TextElement>().ForEach(FitLate);
        }

        // ── Before the first paint (GG-T3849) ───────────────────────────────────

        /// <summary>Most fits of one element in one frame: the layout step repeats while a fit changes a size, and the engine
        /// gives up (and warns) after ten rounds.</summary>
        private const int MaxFitsPerFrame = 5;

        private sealed class WatchState { public int Frame = -1, Fits; }

        private static readonly ConditionalWeakTable<TextElement, WatchState> watched = new ConditionalWeakTable<TextElement, WatchState>();

        /// <summary>Changes made to any text so far, and how many of them came from the slow pass, after the text was on view.</summary>
        public static int Edits { get; private set; }
        public static int LateEdits { get; private set; }
        internal static void Edited() => Edits++;

        /// <summary>Fits <paramref name="t"/> whenever the layout gives it a new size, in the same frame, before it is painted.</summary>
        public static void Watch(TextElement t)
        {
            if (t == null || watched.TryGetValue(t, out _)) return;
            watched.Add(t, new WatchState());
            t.RegisterCallback<GeometryChangedEvent>(OnLaidOut);
            t.RegisterCallback<ChangeEvent<string>>(OnRetexted);
        }

        /// <summary>Watches every text under <paramref name="root"/> (a screen just built, before its first layout).</summary>
        public static void WatchAll(VisualElement root) => root?.Query<TextElement>().ForEach(Watch);

        /// <summary>One pass over <paramref name="root"/>; true when nothing in it had to change. The router keeps a new
        /// screen behind its fade until then.</summary>
        public static bool Settle(VisualElement root)
        {
            if (root == null) return true;
            int before = Edits;
            root.Query<TextElement>().ForEach(Fit);
            return Edits == before;
        }

        private static void FitLate(TextElement t)
        {
            Watch(t);
            int before = Edits;
            Fit(t);
            LateEdits += Edits - before;
        }

        private static void OnLaidOut(GeometryChangedEvent evt)
        {
            if (evt.target is TextElement t && evt.currentTarget == t) FitNow(t);
        }

        /// <summary>New words in a box that keeps its size raise no layout event: fit them next frame, once they are laid out.</summary>
        private static void OnRetexted(ChangeEvent<string> evt)
        {
            if (evt.target is TextElement t && evt.currentTarget == t && t.panel != null && evt.newValue != null && evt.newValue.IndexOf(' ') >= 0)
                t.schedule.Execute(() => FitNow(t));
        }

        private static void FitNow(TextElement t)
        {
            if (!watched.TryGetValue(t, out var ws)) return;
            if (ws.Frame != Time.frameCount) { ws.Frame = Time.frameCount; ws.Fits = 0; }
            if (++ws.Fits > MaxFitsPerFrame) return;
            int before = Edits;
            Fit(t);
            if (Edits == before || !shrinks.TryGetValue(t, out var ss) || (!ss.Active && ss.GaveUpSource == null)) return;
            // The texts of one role in one window share a size (PeerCap): one that shrank or gave up takes the others with it, now.
            var role = RoleOf(t);
            if (refitting || role == null) return;
            refitting = true;
            try { foreach (var peer in GroupOf(t).Query<TextElement>(className: role).ToList()) if (peer != t) FitNow(peer); }
            finally { refitting = false; }
        }

        private static bool refitting;

        private static void Fit(TextElement t)
        {
            if (t.panel == null) return;
            var p = t.parent;
            if (p == null || p.ClassListContains(Marquee.BoxClass) || t.ClassListContains("fit-off")) return;
            var rs = t.resolvedStyle;
            if (rs.display == DisplayStyle.None) return;
            float w = t.contentRect.width;
            if (float.IsNaN(w) || w <= 1f) return;
            // GG-T2810: the element's own white-space decides; a nowrap text is never switched to wrapping as a fallback.
            bool wrapped = rs.whiteSpace == WhiteSpace.Normal;
            // GG-T711: shrink to fit first; wrap (or, on one line, the marquee) only below the floor.
            var glossary = GlossaryBox(t);
            if (glossary == null && Shrink(t, w, rs.fontSize, wrapped, out bool settled))
            {
                if (settled && !wrapped) Marquee.Check(t, w); // drops an overlay left from before the shrink
                return;
            }
            if (wrapped) Wrap(t, w, rs.fontSize);
            else if (!GlossaryWord(t, glossary)) Marquee.Check(t, w);
        }

        // ---------------------------------------------------------------------------------------------------------
        // GG-T711 (owner 2026-11-23: "the sheer quantity of devices is mind boggling, the scaling of text to fit boxes is
        // important it should always try scaling text to fit content before it gives up and wraps"). Shrink to fit:
        // a text whose words don't fit its box on one line takes the next size of the type scale (GG-T3851: Base, then Small,
        // nothing in between; it used to take any half pixel down to the floor); only when even Small is too wide does it go back to its own size and wrap (wrapped
        // text) or marquee (one-line text: never wrapped, never ellipsized, GG-T2810). Paragraphs never shrink (see IsParagraph).
        // ---------------------------------------------------------------------------------------------------------

        /// <summary>Opt-out class: text that must wrap at its own size by design (lore, dialogue, a long description).</summary>
        public const string NoFitClass = "no-fit";
        /// <summary>Classes that are paragraph text by role (Ui.Para / Ui.Note / Ui.Empty) and keep wrapping.</summary>
        private static readonly string[] ParagraphClasses = { NoFitClass, "kit-text", "kit-note", "kit-empty" };
        /// <summary>Wrapped text of more words than this is a sentence: it wraps at its own size instead of shrinking.</summary>
        public const int ParagraphWords = 6;
        /// <summary>Most re-fits of one text before it keeps its own size.</summary>
        private const int MaxRefits = 12;

        /// <summary>The next size of the type scale under <paramref name="size"/>, or 0 when there is none (GG-T3851).</summary>
        private static float NextSize(float size) =>
            size > TypeScale.Base + 0.5f ? TypeScale.Base : size > TypeScale.Small + 0.5f ? TypeScale.Small : 0f;

        private sealed class ShrinkState
        {
            public string Source;              // the words fitted
            public float Natural, Applied;     // the element's own size and the shrunk one
            public float ParentWidth;
            public bool ParentKnown, Active, Off, CapDriven; // CapDriven: shown at a peer's smaller size, not its own need
            public StyleLength PrevInline;     // the inline font size code had set, restored on release
            public int Generation, Refits;
            public string GaveUpSource;        // a text that doesn't fit even at the floor, for this width
            public float GaveUpWidth, GaveUpFloor;
        }

        private static readonly ConditionalWeakTable<TextElement, ShrinkState> shrinks = new ConditionalWeakTable<TextElement, ShrinkState>();
        private static float lastFloor = -1f;

        /// <summary>True when <paramref name="t"/> is paragraph text that wraps at its own size rather than shrinking.</summary>
        public static bool IsParagraph(TextElement t, string source)
        {
            foreach (var c in ParagraphClasses) if (t.ClassListContains(c)) return true;
            if (string.IsNullOrEmpty(source)) return false;
            int words = 0;
            bool inWord = false, inTag = false;
            foreach (char ch in source)
            {
                if (ch == '<') { inTag = true; continue; }
                if (inTag) { if (ch == '>') inTag = false; continue; }
                bool space = char.IsWhiteSpace(ch);
                if (!space && !inWord) words++;
                inWord = !space;
            }
            return words > ParagraphWords;
        }

        /// <summary>The font size, in design px, <paramref name="t"/> shows now (its shrunk size, or its own).</summary>
        public static float ShrunkSize(TextElement t) =>
            t != null && shrinks.TryGetValue(t, out var st) && st.Active ? st.Applied : float.NaN;

        private static void Release(TextElement t, ShrinkState st)
        {
            if (!st.Active) return;
            t.style.fontSize = st.PrevInline;
            Edited();
            version++;
            st.Active = false;
        }

        /// <summary>
        /// One shrink-to-fit pass. Returns true when the element is (or is about to be) shown shrunk to one line, so the
        /// wrap / marquee fallbacks must leave it alone this pass; <paramref name="settled"/> is true once the layout
        /// shows the shrunk size. Returns false to fall through to wrapping / the marquee at the element's own size.
        /// </summary>
        private static bool Shrink(TextElement t, float w, float fontSize, bool wrapped, out bool settled)
        {
            settled = false;
            var st = shrinks.GetValue(t, _ => new ShrinkState());
            if (st.Off || t.ClassListContains(NoFitClass)) { Release(t, st); return false; }
            string source = SourceOf(t) ?? "";
            float pw = t.parent.contentRect.width;
            float floor = TypeFloor.ShrinkFloor;

            if (st.Active)
            {
                var inline = t.style.fontSize;
                if (inline.keyword != StyleKeyword.Undefined || Mathf.Abs(inline.value.value - st.Applied) > 0.01f)
                {
                    // Code sized this text itself while it was shrunk (a tween, a counter): it owns the size from now on.
                    st.Active = false;
                    st.Off = true;
                    return false;
                }
                bool caughtUp = Mathf.Abs(fontSize - st.Applied) < 0.1f;
                // The parent's width is read once the shrunk size has laid out, so a parent sized by this label (which the
                // shrink just narrowed) is the baseline rather than a change that would undo the shrink again.
                if (caughtUp && !st.ParentKnown) { st.ParentWidth = pw; st.ParentKnown = true; }
                float cap = PeerCap(t);
                bool stale = source != st.Source || st.Generation != generation || float.IsPositiveInfinity(cap)
                             || (st.ParentKnown && Mathf.Abs(pw - st.ParentWidth) > 1f)
                             || (!float.IsNaN(cap) && cap < st.Applied - 0.01f)
                             || (st.CapDriven && (float.IsNaN(cap) || cap > st.Applied + 0.01f));
                if (stale)
                {
                    // New words, a new box, or a new type size: back to its own size, and fit again on the next pass
                    // (its natural size has to lay out before it can be measured).
                    Release(t, st);
                    if (++st.Refits > MaxRefits) st.Off = true;
                    return true;
                }
                if (!caughtUp) return true;
                if (Measure(t, source) <= w + 1f) { settled = true; return true; }
                // The estimate was a hair off (kerning, rounding): the next size down, if there is one.
                float next = NextSize(st.Applied);
                if (next > 0f)
                {
                    st.Applied = next;
                    st.CapDriven = false; // its own need now
                    version++;
                    t.style.fontSize = next;
                    Edited();
                    st.ParentKnown = false;
                    return true;
                }
                // Even the smallest size is too wide: give up and fall back at its own size.
                GiveUp(st, source, w, floor);
                Release(t, st);
                return true;
            }

            if (source.Length == 0) return false;
            if (wrapped && IsParagraph(t, source)) return false;
            if (st.GaveUpSource == source && Mathf.Abs(st.GaveUpWidth - w) <= 1f && Mathf.Abs(st.GaveUpFloor - floor) < 0.01f) return false;
            if (st.GaveUpSource != null) { st.GaveUpSource = null; version++; } // new words or a new width: it may fit now
            if (NextSize(fontSize) <= 0f) return false;
            float need = Measure(t, source);
            float peer = PeerCap(t);
            if (float.IsPositiveInfinity(peer)) return false; // GG-T3843: a peer has to scroll, so the whole list keeps its own size
            bool fits = need <= w + 0.5f || need <= 0f; // fits at its own size
            if (fits && (float.IsNaN(peer) || peer >= fontSize - 0.01f)) return false;
            // Text width scales with its font size, so one measurement says which size of the scale fits.
            float target = fontSize;
            while (!fits && target > 0f && need * target / fontSize > w - 0.5f) target = NextSize(target);
            if (target <= 0f) { GiveUp(st, source, w, floor); return false; }
            // GG-T1157: rows of one list share one size, so a list never reads ragged: a peer already shrunk smaller sets it.
            bool capDriven = !float.IsNaN(peer) && peer < target - 0.01f;
            if (capDriven) target = peer;

            UndoWrap(t);
            st.PrevInline = t.style.fontSize;
            st.Natural = fontSize;
            st.Applied = target;
            st.Source = source;
            st.Generation = generation;
            st.ParentKnown = false;
            st.Active = true;
            st.CapDriven = capDriven;
            version++;
            t.style.fontSize = target;
            Edited();
            return true;
        }

        /// <summary>
        /// GG-T1157, GG-T3851 (owner: "it needs to be one standardized system for the entire game"): the size the texts of
        /// <paramref name="t"/>'s role take in its window, NaN for their own. Every label of a list, every tab of a strip and
        /// every button of a window is one size: the smallest any of them needs. GG-T3843: one too long even at the small size
        /// scrolls at its own size, and then they all keep that size (positive infinity). Only a text's own need counts, never a
        /// size it took from the group, so the group grows back when the long one goes.
        /// </summary>
        private static float PeerCap(TextElement t)
        {
            string role = RoleOf(t);
            if (role == null) return float.NaN;
            var group = GroupOf(t);
            var roles = groupCaps.GetValue(group, _ => new Dictionary<string, GroupCap>());
            if (!roles.TryGetValue(role, out var gc)) roles[role] = gc = new GroupCap();
            if (gc.Frame == Time.frameCount && gc.Version == version) return gc.Cap;
            gc.Frame = Time.frameCount;
            gc.Version = version;
            gc.Cap = float.NaN;
            foreach (var te in group.Query<TextElement>(className: role).ToList())
            {
                if (!shrinks.TryGetValue(te, out var ps)) continue;
                if (ps.GaveUpSource != null && ps.GaveUpSource == (SourceOf(te) ?? "")) { gc.Cap = float.PositiveInfinity; break; }
                if (ps.Active && !ps.CapDriven && (float.IsNaN(gc.Cap) || ps.Applied < gc.Cap)) gc.Cap = ps.Applied;
            }
            return gc.Cap;
        }

        /// <summary>A button's words, its own text or the label beside its icon: one role, so the buttons of a window match.</summary>
        public const string ButtonTextClass = "btn-text";

        private sealed class GroupCap { public int Frame = -1, Version = -1; public float Cap = float.NaN; }

        private static readonly ConditionalWeakTable<VisualElement, Dictionary<string, GroupCap>> groupCaps = new ConditionalWeakTable<VisualElement, Dictionary<string, GroupCap>>();
        /// <summary>Counts every text that shrank, grew back or gave up: a group's size is worked out again after one.</summary>
        private static int version;

        /// <summary>The boxes whose texts of one role share a size; outside any of them, the nearest row's.</summary>
        private static readonly string[] GroupClasses = { "window", "tabs", "header", "kit-navbar" };

        private static VisualElement GroupOf(TextElement t)
        {
            for (var e = t.parent; e != null; e = e.parent)
                foreach (var c in GroupClasses) if (e.ClassListContains(c)) return e;
            return t.parent?.parent ?? t.parent;
        }

        /// <summary>GG-T2419: the role is the first of the kit's own classes (Unity's constructors add theirs first). GG-T2164: a value column has none:
        /// each row's value is its own length ("ON" beside "As launched").</summary>
        private static string RoleOf(TextElement t)
        {
            if (t.ClassListContains(ButtonTextClass)) return ButtonTextClass;
            string role = null;
            foreach (var c in t.GetClasses()) if (!c.StartsWith("unity-", System.StringComparison.Ordinal)) { role = c; break; }
            return role == "menu-value" ? null : role;
        }

        private static void GiveUp(ShrinkState st, string source, float w, float floor)
        {
            version++;
            st.GaveUpSource = source;
            st.GaveUpWidth = w;
            st.GaveUpFloor = floor;
        }

        /// <summary>Takes back GG-T305's explicit line breaks and width pin from a label that is about to shrink instead.</summary>
        private static void UndoWrap(TextElement t)
        {
            if (!wraps.TryGetValue(t, out var ws)) return;
            Unpin(t, ws);
            if (ws.Output != null && t.text == ws.Output && ws.Source != null && ws.Output != ws.Source)
                ((INotifyValueChanged<string>)t).SetValueWithoutNotify(ws.Source);
            wraps.Remove(t);
        }

        /// <summary>The GlossaryText row <paramref name="t"/> is a word of, or null.</summary>
        private static VisualElement GlossaryBox(TextElement t)
        {
            var box = t.parent;
            if (box != null && !box.ClassListContains(GlossaryText.UssClass)) box = box.parent;
            return box != null && box.ClassListContains(GlossaryText.UssClass) ? box : null;
        }

        /// <summary>A GlossaryText word wider than its whole row: let it wrap (and hyphenate) like any paragraph.</summary>
        private static bool GlossaryWord(TextElement t, VisualElement box)
        {
            if (box == null) return false;
            float row = box.contentRect.width;
            if (!float.IsNaN(row) && row > 1f && t.layout.width > row + 1f)
            {
                t.style.whiteSpace = WhiteSpace.Normal;
                t.style.flexShrink = 1f;
                t.style.maxWidth = Length.Percent(100);
            }
            return true;
        }

        private static float Measure(TextElement t, string s) =>
            t.MeasureTextSize(s ?? "", 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;

        /// <summary>
        /// GG-T2416: the width lines are fitted to. A label sized to its own text is as wide as its longest word, which can
        /// measure a rounding hair wider than the box it laid out: fitted to the box less <see cref="Slack"/>, that word was
        /// split mid-word ("Glov-es", "Boo-ts" on the Equip tiles). A word within <see cref="Slack"/> of the box already
        /// fits, so the width is never narrower than it.
        /// </summary>
        private static float BreakWidth(TextElement t, string source, float w)
        {
            float width = w - Slack;
            foreach (var word in source.Split(' ', '\n'))
            {
                if (word.Length == 0) continue;
                float m = Measure(t, word);
                if (m > width && m <= w + Slack) width = m;
            }
            return width;
        }

        private static void Wrap(TextElement t, float w, float fontSize)
        {
            var st = wraps.GetValue(t, _ => new WrapState());
            string text = t.text ?? "";
            if (st.Output == null || text != st.Output)
            {
                // Text that grows from what was here (a typewriter) waits until it holds still for one pass; any other new
                // text is wrapped at once (GG-T3849).
                bool grows = !string.IsNullOrEmpty(st.Seen) && text.Length > st.Seen.Length && text.StartsWith(st.Seen, System.StringComparison.Ordinal);
                if (grows) { st.Seen = text; return; }
                st.Seen = text;
                st.Source = text;
                st.Output = null;
            }
            float pw = t.parent.contentRect.width;
            // The parent's width is read one pass after a re-lay, so a parent sized by this label (which our pin just
            // narrowed) is the baseline rather than a change that would re-lay it again.
            if (st.Output != null && !st.ParentKnown) { st.ParentWidth = pw; st.ParentKnown = true; }
            bool stale = st.Output == null || st.Generation != generation || Mathf.Abs(st.FontSize - fontSize) > 0.1f
                         || w < st.MaxLine - 0.5f || w > st.Width + 1f || Mathf.Abs(pw - st.ParentWidth) > 1f;
            if (!stale) return;
            if (st.Pinned)
            {
                // Let it find its natural width again first; re-lay on the next pass.
                Unpin(t, st);
                st.Generation = -1;
                st.ParentKnown = true;
                st.ParentWidth = pw;
                return;
            }

            string output = st.Source;
            float maxLine = w; // untouched text: any narrowing re-checks it
            if (st.Source.Length > 0 && (st.Source.IndexOf(' ') >= 0 || Measure(t, st.Source) > w))
            {
                var r = LineBreaker.Break(st.Source, BreakWidth(t, st.Source, w), s => Measure(t, s), Hyphenate);
                if (r.Changed)
                {
                    output = string.Join("\n", r.Lines);
                    maxLine = 0f;
                    foreach (var line in r.Lines) maxLine = Mathf.Max(maxLine, Measure(t, line));
                }
            }
            st.Width = w;
            st.FontSize = fontSize;
            st.Generation = generation;
            st.MaxLine = maxLine;
            st.Output = output;
            st.Seen = output;
            st.ParentKnown = false;
            if (!ReferenceEquals(output, st.Source))
            {
                st.PrevMinWidth = t.style.minWidth;
                st.Pinned = true;
                t.style.minWidth = Mathf.Min(w, Mathf.Ceil(maxLine) + Slack);
            }
            if (t.text != output) { ((INotifyValueChanged<string>)t).SetValueWithoutNotify(output); Edited(); }
        }
    }
}
