using System;
using Convergence.Core.Content;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    public static partial class Ui
    {
        /// <summary>GG-T2766: the class every element wired by <see cref="TapTip(VisualElement, Func{GlossaryEntry}, bool?)"/>
        /// carries, so the dev audit (<c>Dev.TapTipAudit</c>, docs/TAPTIP_AUDIT.md) can tell explained icons from bare ones.</summary>
        public const string TapTipClass = "tappable-tip";

        /// <summary>GG-T2770: the class a deliberate tap-tip exception carries (<see cref="NoTip{T}"/>). The audit
        /// (<c>Dev.TapTipAudit</c>, <c>tools/harness.py taptip</c>) treats it as covered; docs/TAPTIP_AUDIT.md lists each use.</summary>
        public const string NoTipClass = "no-tip";

        /// <summary>GG-T2770: marks <paramref name="el"/> as shown without a tap-tip on purpose, so the tap-tip gate passes
        /// it. <paramref name="reason"/> says why (what explains it instead) and is the code's record of the exception.</summary>
        public static T NoTip<T>(T el, string reason) where T : VisualElement
        {
            el?.AddToClassList(NoTipClass);
            return el;
        }

        /// <summary>GG-T2766 (GG-T2708's one entry point): <paramref name="el"/> explains itself with the glossary card for
        /// <paramref name="glossaryKey"/> (<see cref="ContentDb.TryTerm"/>). No entry: the element stays inert and unmarked.</summary>
        public static T TapTip<T>(T el, string glossaryKey, bool? acts = null) where T : VisualElement
        {
            var entry = GameApp.I?.Content?.TryTerm(glossaryKey);
            return entry == null ? el : TapTip(el, () => entry, acts);
        }

        /// <summary>GG-T2766: <paramref name="el"/> opens <paramref name="entry"/>'s card (<see cref="InspectCard.Term"/>).</summary>
        public static T TapTip<T>(T el, GlossaryEntry entry, bool? acts = null) where T : VisualElement
            => entry == null ? el : TapTip(el, () => entry, acts);

        /// <summary>GG-T2766: the one tap-tip wrapper. <paramref name="entry"/> is read each time the card opens, so live
        /// numbers (a wound count, a stock level) stay current. When the element's tap already does something
        /// (<paramref name="acts"/>; unset: any <see cref="Button"/>) the card opens on a long-press instead
        /// (<see cref="InspectCard.Attach"/>, the press then doesn't also act); otherwise a plain tap opens it sticky
        /// (<see cref="InspectCard.ShowTerm"/>) and goes no further. Never on hover, and no pointing-hand cursor
        /// (BIBLE R4). Marks the element <see cref="TapTipClass"/>.</summary>
        public static T TapTip<T>(T el, Func<GlossaryEntry> entry, bool? acts = null) where T : VisualElement
            => entry == null ? el : TapTip(el, body => InspectCard.Term(body, SafeEntry(entry)), acts);

        /// <summary>GG-T2768: the same wrapper for an element whose card is richer than a glossary term (a live status
        /// effect with its turns left, a battle tray's list): <paramref name="card"/> fills the card's body each time it
        /// opens and returns false when there is nothing to show. Tap or long-press as for a term (<paramref name="acts"/>).</summary>
        public static T TapTip<T>(T el, Func<VisualElement, bool> card, bool? acts = null) where T : VisualElement
        {
            if (el == null || card == null) return el;
            el.AddToClassList(TapTipClass);
            if (el.pickingMode == PickingMode.Ignore) el.pickingMode = PickingMode.Position;
            bool holdOnly = acts ?? el is Button;
            if (holdOnly)
            {
                InspectCard.Attach(el, card);
                return el;
            }
            el.RegisterCallback<ClickEvent>(ev =>
            {
                // The tap reads the element; it never also acts on the row or button around it.
                ev.StopPropagation();
                InspectCard.Tap(el, card);
            });
            return el;
        }

        /// <summary>GG-T3397: <paramref name="held"/> runs once <paramref name="el"/> has been held as long as a card takes to open
        /// (<see cref="InspectCard.HoldSeconds"/>), and that press doesn't also tap it. For a control whose long-press acts; it
        /// can't carry a <see cref="TapTip{T}(T, string, bool?)"/> too, so mark it <see cref="NoTip{T}"/>.</summary>
        public static T OnHold<T>(T el, Action held) where T : VisualElement
        {
            bool pressed = false, fired = false, swallowClick = false;
            IVisualElementScheduledItem timer = null;
            void Drop() { pressed = false; timer?.Pause(); }
            el.RegisterCallback<PointerDownEvent>(_ =>
            {
                Drop();
                pressed = true; fired = false; swallowClick = false;
                timer = el.schedule.Execute(() =>
                {
                    if (!pressed || el.panel == null) return;
                    fired = true;
                    held();
                }).StartingIn((long)(InspectCard.HoldSeconds * 1000));
            }, TrickleDown.TrickleDown);
            el.RegisterCallback<PointerUpEvent>(ev =>
            {
                Drop();
                if (!fired) return;
                fired = false;
                swallowClick = true;
                el.schedule.Execute(() => swallowClick = false).StartingIn(80);
                if (el.HasPointerCapture(ev.pointerId)) el.ReleasePointer(ev.pointerId);
                ev.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
            el.RegisterCallback<PointerLeaveEvent>(_ => Drop());
            el.RegisterCallback<PointerCancelEvent>(_ => { Drop(); fired = false; });
            el.RegisterCallback<ClickEvent>(ev =>
            {
                if (!swallowClick) return;
                swallowClick = false;
                ev.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
            return el;
        }

        /// <summary>GG-T2768: <paramref name="e"/> with a live line (the stacks, turns or points it stands at now) under its
        /// definition, for a <see cref="TapTip{T}(T, Func{GlossaryEntry}, bool?)"/> whose card must show current numbers.
        /// Null when <paramref name="e"/> is.</summary>
        public static GlossaryEntry WithLive(GlossaryEntry e, string live)
        {
            if (e == null || string.IsNullOrEmpty(live)) return e;
            return new GlossaryEntry { Id = e.Id, Term = e.Term, Aliases = e.Aliases, LinkKind = e.LinkKind, LinkId = e.LinkId, Text = e.Text + " " + live };
        }

        private static GlossaryEntry SafeEntry(Func<GlossaryEntry> entry)
        {
            try { return entry(); }
            catch (Exception ex) { Debug.LogException(ex); return null; }
        }
    }
}
