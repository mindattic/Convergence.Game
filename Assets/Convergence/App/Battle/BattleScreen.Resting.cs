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
    /// rejoins the bar ("Back in 2.4s"), so it reads as "these come back" at a glance.
    /// </summary>
    public sealed partial class BattleScreen
    {
        /// <summary>Faces the chip shows before the rest wait in its tap card.</summary>
        private const int RestingFacesMax = 3;
        private VisualElement trayHost, restingChip, restingFaces;
        private Label restingLabel, restingMore;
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
            restingChip.style.marginLeft = restingChip.style.marginRight = restingChip.style.marginTop = restingChip.style.marginBottom = Space.S0;
            restingChip.style.maxWidth = TrayW;
            restingChip.style.height = Kit.Row; // as tall as the tray's row, never taller when its line wraps
            restingChip.style.flexShrink = 1; // beside the GG-T2160 vanished marker it narrows
            // GG-T2428: faces above, one line of words under them. Side by side, three faces left the label about one
            // character wide in the tray's width, so it wrapped a letter per line down the stage edge.
            restingChip.style.flexDirection = FlexDirection.Column;
            restingChip.style.justifyContent = Justify.Center;
            restingChip.style.alignItems = Align.Center;
            restingLabel = restingChip.Q<Label>();
            restingLabel.style.whiteSpace = WhiteSpace.NoWrap; // one line; a large type scale ends it with an ellipsis
            restingLabel.style.overflow = Overflow.Hidden;
            restingLabel.style.textOverflow = TextOverflow.Ellipsis;
            restingLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            restingLabel.style.maxWidth = Length.Percent(100);
            restingLabel.style.fontSize = TypeScale.Caption; // the faces carry who; the line only says when
            restingChip.style.paddingLeft = restingChip.style.paddingRight = Space.S8;
            restingFaces = new VisualElement { name = "tl-resting-faces", pickingMode = PickingMode.Ignore };
            restingFaces.style.flexDirection = FlexDirection.Row;
            restingFaces.style.flexShrink = 0;
            restingFaces.style.marginBottom = Space.S4;
            restingChip.Insert(0, restingFaces);
        }

        /// <summary>Brings the chip up to date with <paramref name="tray"/> (the resting entries, soonest back first): up to
        /// <see cref="RestingFacesMax"/> faded faces, overlapped like the vanished marker's, and the first one's time back.</summary>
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
            restingLabel.text = PanelCopy(PanelState.RestingChip, n: 0, extra: time);
            int more = shown.Count - Mathf.Min(shown.Count, RestingFacesMax);
            if (restingMore == null)
            {
                restingMore = new Label { name = "tl-resting-more", pickingMode = PickingMode.Ignore };
                restingMore.AddToClassList("kit-text");
                restingMore.style.fontSize = TypeScale.Caption;
                restingMore.style.marginLeft = Space.S4;
                restingMore.style.unityTextAlign = TextAnchor.MiddleLeft;
            }
            restingMore.text = more > 0 ? $"+{more}" : "";
            string key = string.Join(",", shown.Take(RestingFacesMax).Select(e => e.OwnerId));
            if (key == restingKey) return; // the faces rebuild only when who leads the tray changes, not as the seconds tick
            restingKey = key;
            restingFaces.Clear();
            for (int i = 0; i < shown.Count && i < RestingFacesMax; i++)
            {
                var u = State.UnitById(shown[i].OwnerId);
                var face = Ui.Thumb(u.Def.Id, restingFaces, Size.IconS);
                face.name = "tl-resting-" + u.Id;
                face.pickingMode = PickingMode.Ignore;
                face.style.opacity = Dim.Row; // faded: off the bar for now
                if (i > 0) face.style.marginLeft = -Size.IconS / 3f;
            }
            restingFaces.Add(restingMore); // GG-T2428: "+N" beside the faces, past the chip's three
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
                line.style.whiteSpace = WhiteSpace.Normal;
                line.style.flexShrink = 1;
            }
            return true;
        }
    }
}
