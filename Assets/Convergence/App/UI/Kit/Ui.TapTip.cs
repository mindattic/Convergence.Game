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
        {
            if (el == null || entry == null) return el;
            el.AddToClassList(TapTipClass);
            if (el.pickingMode == PickingMode.Ignore) el.pickingMode = PickingMode.Position;
            bool holdOnly = acts ?? el is Button;
            if (holdOnly)
            {
                InspectCard.Attach(el, body => InspectCard.Term(body, SafeEntry(entry)));
                return el;
            }
            el.RegisterCallback<ClickEvent>(ev =>
            {
                // The tap reads the element; it never also acts on the row or button around it.
                ev.StopPropagation();
                InspectCard.ShowTerm(el, SafeEntry(entry));
            });
            return el;
        }

        private static GlossaryEntry SafeEntry(Func<GlossaryEntry> entry)
        {
            try { return entry(); }
            catch (Exception ex) { Debug.LogException(ex); return null; }
        }
    }
}
