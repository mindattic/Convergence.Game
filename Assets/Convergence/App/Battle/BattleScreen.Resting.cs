using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T319, restored by GG-T3117 (owner 2026-12-15: "the portraits need to be perfect diamonds just like the 'Now'
    /// diamond just smaller"): the recovery tray at the timeline's right end. A recovering turn icon flies off the bar into
    /// it and sits there as the same diamond, at <see cref="TrayScale"/>, traced by its recover ring, in a four-slot
    /// diamond lattice (left = back on the bar soonest, then top, bottom, right) over one dark socket centred on the track.
    /// GG-T3848 (owner 2026-12-26: "it looks like the 'waiting room diamond' disappears when no one is waiting, that's
    /// wrong"): the socket and its four small diamond places always show, and an icon takes the next place in that order.
    /// Past four, a "+N" pip counts the rest.
    /// A tap lists who rests and when each returns (RestingCard).
    /// </summary>
    public sealed partial class BattleScreen
    {
        /// <summary>Icons the lattice shows (its four slots) before the rest wait in its tap card, counted by the "+N" pip.</summary>
        private const int TraySlots = 4;
        /// <summary>Room (design px) left of the lattice for the GG-T2160 vanished marker that shares the tray's row.</summary>
        private const float VanishedRoom = 240f;
        private VisualElement trayHost, restingTap, traySocket;
        private Label restingMore;
        private int restingMoreShown = -1;

        /// <summary>The tray: its socket under the icon layer and, over the icons, one tap target the lattice's size, always shown. Nothing in it moves on its own.</summary>
        private void BuildRestingTray(VisualElement frame)
        {
            restingMoreShown = -1;
            traySocket = new VisualElement { name = "tl-tray-socket", pickingMode = PickingMode.Ignore };
            traySocket.style.position = Position.Absolute;
            traySocket.style.rotate = new Rotate(45f);
            traySocket.style.backgroundColor = Palette.Ink.WithA(0.45f);
            SetBorder(traySocket, Radius.R8, 2f, Palette.TextDim.WithA(0.7f));
            // The four places: the turned socket's quarters, so each stands as a small diamond under its icon.
            for (int i = 0; i < TraySlots; i++)
            {
                var place = new VisualElement { name = "tl-tray-place-" + i, pickingMode = PickingMode.Ignore };
                place.style.position = Position.Absolute;
                float side = TrayCell / Sqrt2 - Space.S4, step = TraySocketSide / 2f - 2f;
                place.style.width = place.style.height = side;
                place.style.left = (i % 2) * step + (step - side) / 2f;
                place.style.top = (i / 2) * step + (step - side) / 2f;
                place.style.backgroundColor = Palette.Ink.WithA(0.5f);
                SetBorder(place, Radius.R4, 2f, Palette.TextDim.WithA(0.55f));
                traySocket.Add(place);
            }
            frame.Insert(frame.IndexOf(timelineIcons), traySocket);

            trayHost = new VisualElement { name = "tl-tray", pickingMode = PickingMode.Ignore };
            trayHost.style.position = Position.Absolute;
            trayHost.style.width = VanishedRoom + TrayW;
            trayHost.style.top = TrackY - TrayW / 2f; trayHost.style.height = TrayW;
            trayHost.style.flexDirection = FlexDirection.Row;
            trayHost.style.justifyContent = Justify.FlexEnd;
            trayHost.style.alignItems = Align.Center;
            frame.Add(trayHost);
            BuildVanishedMarker(trayHost);
            restingTap = new VisualElement { name = "tl-resting" };
            restingTap.style.width = restingTap.style.height = TrayW;
            restingTap.style.flexShrink = 0;
            restingTap.AddToClassList(Ui.TapTipClass); // GG-T2787: its own tap already opens RestingCard
            Ui.Tappable(restingTap, TapRestingTray);
            trayHost.Add(restingTap);
            restingMore = new Label { name = "tl-resting-more", pickingMode = PickingMode.Ignore };
            restingMore.style.position = Position.Absolute;
            // GG-T3120: centred on the lattice, where the four diamonds meet: the one place a square pip sits wholly inside
            // the socket's outline (on the right slot its corners stuck out past the socket's right tip).
            restingMore.style.left = TrayCell; restingMore.style.top = TrayW / 2f;
            restingMore.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
            restingMore.style.fontSize = TypeScale.Caption;
            restingMore.style.color = Palette.Text;
            restingMore.style.unityFontStyleAndWeight = FontStyle.Bold;
            restingMore.style.backgroundColor = Palette.Ink.WithA(0.85f);
            SetBorder(restingMore, Radius.R8, 2f, Palette.TextDim);
            restingMore.style.paddingLeft = restingMore.style.paddingRight = Space.S4;
            restingTap.Add(restingMore);
        }

        /// <summary>Centre of lattice slot <paramref name="i"/>, soonest back first: left, top, bottom, right. An icon past the
        /// four waits hidden under the right slot.</summary>
        private static (float x, float y) TraySlot(int i)
        {
            float c = TrayCell;
            var (dx, dy) = Mathf.Min(i, TraySlots - 1) switch { 0 => (c / 2f, 0f), 1 => (c, -c / 2f), 2 => (c, c / 2f), _ => (1.5f * c, 0f) };
            return (TrayX0 + dx, TrackY + dy);
        }

        /// <summary>Centres the socket on the tray, on the track.</summary>
        private void SyncTraySocket()
        {
            if (traySocket == null) return;
            float side = TraySocketSide;
            traySocket.style.width = traySocket.style.height = side;
            traySocket.style.left = TrayX0 + TrayW / 2f - side / 2f;
            traySocket.style.top = TrackY - side / 2f;
        }

        /// <summary>Counts the living in <paramref name="tray"/> (the resting entries, soonest back first) for the "+N" pip of
        /// those past the lattice's four.</summary>
        private void SyncRestingTray(System.Collections.Generic.List<TimelineEntry> tray)
        {
            if (trayHost == null || State == null) return;
            int more = Mathf.Max(0, tray.Count(e => State.UnitById(e.OwnerId) is Unit o && o.Alive) - TraySlots);
            if (more == restingMoreShown) return;
            restingMoreShown = more;
            restingMore.text = "+" + more;
            restingMore.style.display = more > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>A tap on the tray: in Examine mode the resting list fills the panel; otherwise it opens as a tap card, as a
        /// tap on any timeline diamond does.</summary>
        private void TapRestingTray()
        {
            if (State == null) return;
            if (!examining) { InspectCard.Show(restingTap, RestingCard); return; }
            ClearTapArrow();
            examineNote = null;
            examineCard = RestingCard;
            App.Audio.Sfx("ui.click");
            SyncPanel();
        }

        /// <summary>Who is resting off the bar, soonest back first: each one's thumbnail and the seconds until it rejoins.</summary>
        private bool RestingCard(VisualElement body)
        {
            if (State == null) return false;
            var rows = drawn.Values.Where(e => inTray.Contains(e.Id) && State.UnitById(e.OwnerId) is Unit o && o.Alive)
                .OrderBy(e => recoverView.TryGetValue(e.Id, out var r) ? r.left : int.MaxValue).ThenBy(e => e.Id).ToList();
            var head = Ui.Text(rows.Count > 0 ? PanelCopy(PanelState.Resting) : UiText.Get("panel/resting-none"), rows.Count > 0 ? "small gold" : "small", body);
            head.name = "resting-head";
            head.style.whiteSpace = WhiteSpace.Normal;
            head.style.marginBottom = Space.S8;
            foreach (var e in rows)
            {
                var u = State.UnitById(e.OwnerId);
                float secs = recoverView.TryGetValue(e.Id, out var r) ? r.left / (float)BattleConfig.TicksPerSecond : 0f;
                var row = Ui.El("row", body);
                row.name = "resting-unit-" + u.Id;
                row.style.alignItems = Align.Center;
                row.style.marginBottom = Space.S8;
                var t = Ui.Thumb(u.Def.Id, row);
                t.pickingMode = PickingMode.Ignore;
                t.style.marginRight = Space.S8;
                var line = Ui.Text(PanelCopy(PanelState.RestingRow, u.Name, extra: $"{secs:0.0}"), "small", row);
                line.style.whiteSpace = WhiteSpace.NoWrap; // GG-T2812: one line, the shared Marquee scrolls any overflow
                line.style.flexShrink = 1;
            }
            return true;
        }
    }
}
