using System;
using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>What a map marker points out (GG-T2053, BIBLE §28.3).</summary>
    public enum MapMarker { QuestGiver, QuestTurnIn, Bounty, Services, Waystone, Roadsign, Camp, QuestTarget }

    /// <summary>
    /// GG-T2053 (BIBLE §28.3): the region map's markers for what to look for, and the legend that explains them. A marker
    /// is a small round badge holding its UI icon, standing up and left of its node; a node with several shows them in a
    /// row. Settlements carry Services, camps Camp, and a stage a hunted bounty roams the bounty skull (<see cref="Derive"/>);
    /// a waystone's glint and a roadsign's board are <see cref="WorldMapLabels"/>' and the legend explains them too.
    /// Quest givers, targets and turn-ins come from <c>Quests.MapMarks</c> (GG-T2055); others are placed with <see cref="Add"/>. Like the plates, a badge sits at
    /// a zero-size art-pixel anchor that <see cref="WorldMapScreen"/> moves with the art's scale, keeps its own screen
    /// size, and takes no tap, so the node pin under it stays tappable.
    /// </summary>
    public static class WorldMapMarkers
    {
        /// <summary>How far up and left of its node's centre a marker row ends, in art pixels.</summary>
        public const float Offset = 8f;
        /// <summary>A badge's rim around its icon and its ring, in UI points (the kit's line sizes).</summary>
        public const float Rim = Size.Hairline, Ring = Size.Underline;

        /// <summary>The legend's entries, in the order it lists them: the icon id (<see cref="Art.UiIcon"/>), the name and
        /// the line under it.</summary>
        public static readonly (MapMarker kind, string icon, string name, string line)[] Legend =
        {
            (MapMarker.QuestGiver, "map-quest", "Quest giver", "Someone here has a job for you."),
            (MapMarker.QuestTurnIn, "chrome-confirm", "Quest turn-in", "Come back here to finish a quest and take your reward."),
            (MapMarker.QuestTarget, "map-stage", "Quest target", "A quest you have taken is worked here."),
            (MapMarker.Bounty, "map-bounty", "Bounty", "A target you are hunting roams here."),
            (MapMarker.Services, "map-settlement", "Settlement", "Traders and crafters. Their services open while you are camped."),
            (MapMarker.Waystone, "map-waystone", "Waystone glint", "A Mana Waystone only you can see. Wake it for a safe circle."),
            (MapMarker.Roadsign, "map-roadsign", "Roadsign", "A road out of this map. Take it to reach the next region."),
            (MapMarker.Camp, "map-camp", "Camp", "A place to set up camp, eat and rest until morning."),
        };

        /// <summary>The marker's UI icon id.</summary>
        public static string Icon(MapMarker kind)
        {
            foreach (var e in Legend) if (e.kind == kind) return e.icon;
            return null;
        }

        /// <summary>The markers the map shows on its own: Services on each settlement, Camp on each camp and the bounty skull
        /// on each stage a hunted bounty roams, as (node id, kind) in node order.</summary>
        public static List<(string node, MapMarker kind)> Derive(RegionDef region, ContentDb content, SaveData save)
        {
            var list = new List<(string, MapMarker)>();
            if (region == null) return list;
            foreach (var n in region.Nodes)
            {
                if (n == null || string.IsNullOrEmpty(n.Id)) continue;
                if (n.Kind == NodeKind.Settlement) list.Add((n.Id, MapMarker.Services));
                else if (n.Kind == NodeKind.Camp) list.Add((n.Id, MapMarker.Camp));
                if (content != null && save?.Bounty != null && !string.IsNullOrEmpty(n.StageId)
                    && Bounties.OnStage(content, save, n.StageId).Count > 0)
                    list.Add((n.Id, MapMarker.Bounty));
            }
            // GG-T2055: each quest's giver while it is on offer, its targets while under way, its turn-in once ready.
            if (content != null && save != null)
                foreach (var (node, mark, _) in Quests.MapMarks(content, save, region.Id))
                    list.Add((node, mark == QuestMark.Giver ? MapMarker.QuestGiver : mark == QuestMark.TurnIn ? MapMarker.QuestTurnIn : MapMarker.QuestTarget));
            return list;
        }

        /// <summary>Adds each (node id, kind) marker to the map.</summary>
        public static void Place(VisualElement map, RegionDef region, IEnumerable<(string node, MapMarker kind)> markers)
        {
            if (markers == null) return;
            foreach (var (node, kind) in markers) Add(map, region, node, kind);
        }

        /// <summary>Adds a <paramref name="kind"/> marker at <paramref name="nodeId"/>'s node, after any it already has;
        /// one of a kind per node. Returns the badge, or null when the node is not on this region's map.</summary>
        public static VisualElement Add(VisualElement map, RegionDef region, string nodeId, MapMarker kind)
        {
            var n = region?.TryNode(nodeId);
            if (map == null || n == null) return null;
            var row = Row(map, region, n);
            string name = "worldmap-marker-" + kind.ToString().ToLowerInvariant();
            var badge = row.Q(name);
            if (badge != null) return badge;
            badge = Badge(kind, row);
            badge.name = name;
            return badge;
        }

        /// <summary>A marker badge: the kind's icon on a dark round plate in a gold ring, <see cref="Size.IconInline"/> across.</summary>
        public static VisualElement Badge(MapMarker kind, VisualElement parent)
        {
            var badge = new VisualElement { pickingMode = PickingMode.Ignore };
            badge.style.flexShrink = 0;
            badge.style.backgroundColor = WorldMapLabels.PlateFill;
            badge.style.paddingLeft = badge.style.paddingRight = badge.style.paddingTop = badge.style.paddingBottom = Rim;
            badge.style.borderTopWidth = badge.style.borderBottomWidth = badge.style.borderLeftWidth = badge.style.borderRightWidth = Ring;
            badge.style.borderTopColor = badge.style.borderBottomColor = badge.style.borderLeftColor = badge.style.borderRightColor = Palette.Gold;
            badge.style.borderTopLeftRadius = badge.style.borderTopRightRadius = badge.style.borderBottomLeftRadius = badge.style.borderBottomRightRadius = Length.Percent(50);
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.style.width = icon.style.height = Size.IconInline;
            var tex = Art.UiIcon(Icon(kind));
            if (tex != null) icon.style.backgroundImage = tex;
            badge.Add(icon);
            parent?.Add(badge);
            return badge;
        }

        /// <summary>Opens the legend sheet (DESIGN_SYSTEM §4, GG-T2093): the title and the Close button on one header row, as
        /// on the kit's other sheets, then each marker's badge as it stands on the map, its name and what it means.</summary>
        public static VisualElement ShowLegend()
        {
            var sheet = Ui.Sheet("worldmap-legend");
            var head = Ui.El("row", sheet);
            head.name = "worldmap-legend-head";
            head.style.alignItems = Align.Center;
            head.style.flexShrink = 0;
            var title = Ui.Heading("Map Legend", head, "grow");
            title.style.flexShrink = 1; title.style.minWidth = 0;
            Ui.IconButton(RowKind.Close, () => Ui.CloseSheet(sheet), head).name = "worldmap-legend-close";
            var list = Ui.List(sheet);
            foreach (var e in Legend)
            {
                var row = Ui.El("row", list);
                row.name = "worldmap-legend-" + e.kind.ToString().ToLowerInvariant();
                row.style.alignItems = Align.Center;
                Ui.Margin(row, bottom: Kit.Gap);
                var badge = Badge(e.kind, row);
                Ui.Margin(badge, right: Space.S16);
                var text = Ui.El("col grow", row);
                text.style.flexShrink = 1; text.style.minWidth = 0;
                Ui.Name(e.name, text);
                Ui.Para(e.line, text, "dim").style.whiteSpace = WhiteSpace.Normal;
            }
            // GG-T2491: the wagon train and the route's ends are drawn on the land, not badges.
            var caravan = Ui.El("col grow", list);
            caravan.name = "worldmap-legend-caravan";
            Ui.Name("Caravan", caravan);
            Ui.Para("The wagon train. It travels the road from the open gold ring (A) to the filled one (B), one stop at a time. Move on sends it to the next stop.", caravan, "dim").style.whiteSpace = WhiteSpace.Normal;
            return sheet;
        }

        /// <summary>The node's marker row, made on first use at a zero-size anchor up and left of the node.</summary>
        private static VisualElement Row(VisualElement map, RegionDef region, NodeDef n)
        {
            string anchorName = "worldmap-markers-" + n.Id;
            var anchor = map.Q(anchorName);
            if (anchor != null) return anchor[0];
            float x = n.X - Offset, y = n.Y - Offset;
            anchor = new VisualElement { name = anchorName, pickingMode = PickingMode.Ignore, userData = new Rect(x, y, 0f, 0f) };
            anchor.style.position = Position.Absolute;
            anchor.style.left = x; anchor.style.top = y;
            anchor.style.width = 0; anchor.style.height = 0;
            anchor.style.overflow = Overflow.Visible;
            var row = new VisualElement { name = "worldmap-markers", pickingMode = PickingMode.Ignore };
            row.style.position = Position.Absolute;
            row.style.left = 0; row.style.top = 0;
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexShrink = 0;
            // Up and left of the node, leaning right instead near the art's left edge so it is never lost in the haze.
            float inward = WorldMapLabels.Inward(region, n.X);
            row.style.translate = new Translate(Length.Percent(inward > -50f ? 0f : -100f), Length.Percent(-100));
            anchor.Add(row);
            map.Add(anchor);
            return row;
        }
    }
}
