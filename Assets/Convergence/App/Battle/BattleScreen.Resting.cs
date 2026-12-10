using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T1954 (UX review #12): the recovery tray at the timeline's right end, collapsed to one kit chip. Recovering icons
    /// hide inside it (BattleScreen.Timeline places them); a tap lists who rests and when each returns. GG-T2428 (owner: "+1
    /// resting" meant nothing): the chip shows the resting actors' faded faces, soonest back first, and when the first one
    /// rejoins the bar ("Back in 2.4s"), so it reads as "these come back" at a glance. GG-T2444 (owner 2026-12-07): the
    /// faces sit in the old top-timeline tray's diamond lattice again, four small diamonds (left soonest back, then top,
    /// bottom, right) on one dark diamond socket, with the line beside them.
    /// </summary>
    public sealed partial class BattleScreen
    {
        /// <summary>Faces the chip shows (the lattice's four slots) before the rest wait in its tap card.</summary>
        private const int RestingFacesMax = 4;
        private VisualElement trayHost, restingChip, restingFaces;
        private Label restingLabel;
        /// <summary>GG-T2444: the side of one lattice diamond (design px), set when the chip is built.</summary>
        private float restingCell;
        private const float Sqrt2Rest = 1.41421356f;
        private int restingShown = -1;
        private string restingKey = "";

        /// <summary>GG-T1954: the tray's one control, a kit chip right-aligned at the stage edge and centred on the track, hidden
        /// while nobody rests. It never moves or pulses, so Reduce Motion changes nothing.</summary>
        private void BuildRestingChip(VisualElement frame)
        {
            restingShown = -1;
            restingKey = "";
            trayHost = new VisualElement { name = "tl-tray", pickingMode = PickingMode.Ignore };
            trayHost.style.position = Position.Absolute;
            trayHost.style.width = TrayW;
            trayHost.style.top = TrackY - Kit.Row / 2f; trayHost.style.height = Kit.Row; // GG-T2403: one tap row, centred on the track
            trayHost.style.flexDirection = FlexDirection.Row;
            trayHost.style.justifyContent = Justify.FlexEnd;
            trayHost.style.alignItems = Align.Center;
            trayHost.style.display = DisplayStyle.None;
            frame.Add(trayHost);
            BuildVanishedMarker(trayHost);
            restingChip = Ui.Chip("", trayHost, onClick: TapRestingChip, name: "tl-resting");
            restingChip.AddToClassList(Ui.TapTipClass); // GG-T2787: its own tap already opens RestingCard
            restingChip.style.marginLeft = restingChip.style.marginRight = restingChip.style.marginTop = restingChip.style.marginBottom = Space.S0;
            restingChip.style.maxWidth = TrayW;
            restingChip.style.height = Kit.Row; // as tall as the tray's row, never taller when its line wraps
            restingChip.style.flexShrink = 1; // beside the GG-T2160 vanished marker it narrows
            // GG-T2444: the diamond lattice at the left, one line of words beside it. The lattice is about a quarter of
            // the tray's width, so the line keeps room (GG-T2428's three faces in a row had left it a letter wide).
            restingChip.style.flexDirection = FlexDirection.Row;
            restingChip.style.justifyContent = Justify.Center;
            restingChip.style.alignItems = Align.Center;
            restingLabel = restingChip.Q<Label>();
            restingLabel.style.whiteSpace = WhiteSpace.NoWrap; // one line; at a large type scale the shared Marquee scrolls it (GG-T2812: no ellipsis)
            restingLabel.style.overflow = Overflow.Hidden;
            restingLabel.style.unityTextAlign = TextAnchor.MiddleLeft;
            restingLabel.style.flexShrink = 1;
            restingLabel.style.fontSize = TypeScale.Caption; // the faces carry who; the line only says when
            restingChip.style.paddingLeft = restingChip.style.paddingRight = Space.S8;
            // GG-T2444: four diamonds of side a tile one diamond of side 2a, whose box is 2a * sqrt 2 square; it fits the row.
            restingCell = Mathf.Min(Size.IconS * 0.55f, (Kit.Row - 2f * Space.S4) / (2f * Sqrt2Rest));
            float box = 2f * restingCell * Sqrt2Rest;
            restingFaces = new VisualElement { name = "tl-resting-faces", pickingMode = PickingMode.Ignore };
            restingFaces.style.width = restingFaces.style.height = box;
            restingFaces.style.flexShrink = 0;
            restingFaces.style.marginRight = Space.S8;
            restingChip.Insert(0, restingFaces);
        }

        /// <summary>GG-T2444: the lattice's dark socket, one diamond under the four slots, as the old top tray drew it.</summary>
        private void AddRestingSocket()
        {
            float side = 2f * restingCell, box = side * Sqrt2Rest;
            var socket = new VisualElement { name = "tl-resting-socket", pickingMode = PickingMode.Ignore };
            socket.style.position = Position.Absolute;
            socket.style.width = socket.style.height = side;
            socket.style.left = socket.style.top = (box - side) / 2f;
            socket.style.rotate = new Rotate(45f);
            socket.style.backgroundColor = Palette.Ink.WithA(0.45f);
            socket.style.borderTopWidth = socket.style.borderBottomWidth = socket.style.borderLeftWidth = socket.style.borderRightWidth = 1f;
            socket.style.borderTopColor = socket.style.borderBottomColor = socket.style.borderLeftColor = socket.style.borderRightColor = Palette.TextDim.WithA(0.45f);
            restingFaces.Add(socket);
        }

        /// <summary>GG-T2444: lattice slot <paramref name="i"/> (0 left, the soonest back; 1 top; 2 bottom; 3 right): a
        /// diamond of side <see cref="restingCell"/> whose upright face is clipped to it, faded while it rests.</summary>
        private VisualElement AddRestingFace(Unit u, int i)
        {
            float a = restingCell, h = a / Sqrt2Rest, mid = a * Sqrt2Rest; // half a slot's diagonal; the lattice's centre
            var (dx, dy) = i switch { 0 => (-h, 0f), 1 => (0f, -h), 2 => (0f, h), _ => (h, 0f) };
            var slot = new VisualElement { name = "tl-resting-" + u.Id, pickingMode = PickingMode.Ignore };
            slot.style.position = Position.Absolute;
            slot.style.width = slot.style.height = a;
            slot.style.left = mid + dx - a / 2f;
            slot.style.top = mid + dy - a / 2f;
            slot.style.rotate = new Rotate(45f);
            slot.style.overflow = Overflow.Hidden;
            slot.style.opacity = Dim.Row; // faded: off the bar for now
            slot.style.borderTopWidth = slot.style.borderBottomWidth = slot.style.borderLeftWidth = slot.style.borderRightWidth = 1f;
            slot.style.borderTopColor = slot.style.borderBottomColor = slot.style.borderLeftColor = slot.style.borderRightColor = Palette.TextDim;
            restingFaces.Add(slot);
            float fill = a * Sqrt2Rest; // the upright face covers the whole diamond
            var face = Ui.Thumb(u.Def.Id, slot, fill);
            face.pickingMode = PickingMode.Ignore;
            face.style.position = Position.Absolute;
            face.style.left = face.style.top = (a - fill) / 2f;
            face.style.rotate = new Rotate(-45f);
            return slot;
        }

        /// <summary>Brings the chip up to date with <paramref name="tray"/> (the resting entries, soonest back first): up to
        /// <see cref="RestingFacesMax"/> faded faces in the diamond lattice, and the first one's time back.</summary>
        private void SyncRestingChip(System.Collections.Generic.List<TimelineEntry> tray)
        {
            if (trayHost == null || State == null) return;
            var shown = tray.Where(e => State.UnitById(e.OwnerId) is Unit o && o.Alive).ToList();
            float secs = shown.Count > 0 && recoverView.TryGetValue(shown[0].Id, out var r) ? r.left / (float)BattleConfig.TicksPerSecond : 0f;
            string time = $"{secs:0.0}";
            if (restingShown != shown.Count)
            {
                restingShown = shown.Count;
                restingChip.style.display = shown.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                SyncTrayHost();
            }
            if (shown.Count == 0) return;
            int more = shown.Count - Mathf.Min(shown.Count, RestingFacesMax);
            restingLabel.text = PanelCopy(PanelState.RestingChip, n: more, extra: time); // GG-T2444: "+N · back in" past the four
            string key = string.Join(",", shown.Take(RestingFacesMax).Select(e => e.OwnerId));
            if (key == restingKey) return; // the faces rebuild only when who leads the tray changes, not as the seconds tick
            restingKey = key;
            restingFaces.Clear();
            AddRestingSocket();
            for (int i = 0; i < shown.Count && i < RestingFacesMax; i++)
                AddRestingFace(State.UnitById(shown[i].OwnerId), i);
        }

        /// <summary>The tray shows while anyone rests or a hero is in the smoke (GG-T2160).</summary>
        private void SyncTrayHost() =>
            trayHost.style.display = restingShown > 0 || vanishedKey.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>A tap on the chip: in Examine mode the resting list fills the panel; otherwise it opens as a tap card, as a
        /// tap on any timeline diamond does.</summary>
        private void TapRestingChip()
        {
            if (State == null) return;
            if (!examining) { InspectCard.Show(restingChip, RestingCard); return; }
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
            if (rows.Count == 0) return false;
            var head = Ui.Text(PanelCopy(PanelState.Resting), "small gold", body);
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
                var t = Ui.Thumb(u.Def.Id, row, Size.IconS);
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
