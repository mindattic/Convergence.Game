using System;
using Convergence.Core.Content;
using Convergence.Core.World;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T1724 (BIBLE §28): the overworld region map. The region's painted relief art, cut by tools/world_map.py into
    /// scroll tiles (Resources/&lt;RegionDef.Art&gt;/tiles.json + one PNG per tile), laid out at native resolution (one art
    /// pixel on one device pixel, never upscaled) inside a zoom-off <see cref="PanZoomView"/>, so it scrolls and flings
    /// like the Skill Hex. The edges never show as a border: a haze falloff fades the land into the haze colour that also
    /// fills the screen behind the art, so the region never visibly ends at the scroll limits. GG-T1729: <see cref="WorldMapSky"/>
    /// adds drifting cloud shadows, the hour's day/night grade and the region's weather. Nodes, roadsigns, markers
    /// and the route line come later (GG-T1725 on).
    /// </summary>
    public sealed partial class WorldMapScreen : GameScreen
    {
        public override string Id => "worldmap";

        /// <summary>How deep the haze reaches in from each edge, as a fraction of the art's shorter side.</summary>
        public const float HazeDepth = 0.16f;

        private static readonly PanZoomState State = new PanZoomState();
        private static Texture2D hazeRamp;

        private readonly string regionId;
        /// <summary>GG-T2078: a node whose card opens, centred, as the map comes up (the objective line's target).</summary>
        private readonly string focus;
        private VisualElement map;
        private VisualElement card;
        /// <summary>GG-T2594: the node <see cref="Focus"/> holds centred until the player touches the map, and its view.</summary>
        private VisualElement focusHit;
        private PanZoomView focusView;
        private RegionDef region;
        /// <summary>GG-T2513: the region's computed paths (null with no cost grid), built off the first frame; the caravan's
        /// point along them; and the trip still ahead of it while travelling, which the map shows when no card is open.</summary>
        private RoutePaths paths;
        private bool pathsTried;
        private WorldPoint caravanAt;
        private WorldPoint[] tripAhead;

        /// <summary>A node's hit area on the map, in art pixels (its pin is drawn smaller inside it).</summary>
        public const float NodeHit = 56f;
        private WorldMapSky sky;

        /// <summary><paramref name="regionId"/> null shows the caravan's region (<c>SaveData.World.RegionId</c>), else
        /// the first region in world.json. <paramref name="focus"/> names a node to centre with its card open (GG-T2078).</summary>
        public WorldMapScreen(string regionId = null, string focus = null) { this.regionId = regionId; this.focus = focus; }

        protected override void Build(VisualElement root)
        {
            var c = App.Content;
            region = c?.Region(regionId ?? App.Save?.World?.RegionId) ?? (c?.World?.Regions.Count > 0 ? c.World.Regions[0] : null);

            var col = Ui.El("fill col", root);
            col.style.backgroundColor = Palette.Scene.MapHaze;
            // GG-T2093: the title is the region's own name, as it is lettered on the land.
            Ui.Header(region != null ? WorldMapLabels.RegionName(c, region) ?? Title(region.Id) : "Map", () => App.Router.Back(), col, out var bar);
            if (region == null) { Ui.Para("No map yet.", Ui.PageBody(col)); return; }
            // GG-T2053: the legend explains every marker on the map.
            RowIcon.IconButton("Legend", RowKind.Document, () => WorldMapMarkers.ShowLegend(), "btn--small", bar).name = "worldmap-legend-open";
            // GG-T2492: Move on, when the caravan is on this map's route.
            if (region.Route != null && region.Route.Count >= 2 && RouteHere() != null)
                RowIcon.IconButton("Move on", RowKind.Enter, MoveOn, "btn--small", bar).name = "worldmap-moveon";

            // GG-T1729: the stage frames the viewport so the weather overlay sits over it in screen space.
            var stage = new VisualElement { name = "worldmap-stage" };
            stage.style.flexGrow = 1;
            col.Add(stage);
            var view = new PanZoomView(State, zoomOff: true) { name = "worldmap-view" };
            view.style.flexGrow = 1;
            stage.Add(view);
            map = new VisualElement { name = "worldmap-art", pickingMode = PickingMode.Position };
            view.Add(map);
            sky = new WorldMapSky(stage, App.Settings.ReduceMotion, App.Content?.Sky?.MapClouds);
            var whole = new Rect(0, 0, region.Width, region.Height);
            BuildTiles(map, region);
            sky.AddClouds(map, whole);
            BuildHaze(map, region);
            // GG-T1725: the region's and the open roads' lore names, lettered on the land (under the hour's grade).
            WorldMapLabels.AddLand(map, region, App.Content, App.Save);
            // GG-T1722: the open roads and the you-are-here pin, at a constant screen width and size.
            WorldMapMarks.Add(map, region, App.Save);
            BuildNodes(map, region);
            // GG-T1731: the location card floats over the map; tapping a node fills it, Close empties it. GG-T2093: it spans
            // the content column at the bottom, in the thumb zone (DESIGN_SYSTEM §5), on the page body's gutter and gap.
            card = new VisualElement { name = "worldmap-card", pickingMode = PickingMode.Ignore };
            card.style.position = Position.Absolute;
            card.style.left = card.style.right = Fit.Inset + Kit.Gutter - Space.S8;
            card.style.bottom = Kit.Gap - Space.S8;
            col.Add(card);
            // GG-T2078: the objective line floats over the map's top-left; a tap shows its target here. GG-T2093: on the same
            // gutter and gap, as wide as its text up to the content column, so a short objective leaves the map clear.
            var hud = new VisualElement { name = "worldmap-objective", pickingMode = PickingMode.Ignore };
            hud.style.position = Position.Absolute;
            hud.style.left = hud.style.right = Fit.Inset + Kit.Gutter - Space.S8;
            hud.style.top = Kit.Gap - Space.S8;
            hud.style.alignItems = Align.FlexStart;
            stage.Add(hud);
            ObjectiveLine.Add(hud, o => ShowObjective(view, o));
            if (region.TryNode(focus) is NodeDef target) Focus(view, target);
            sky.AddGrade(map, whole);
            // GG-T2491: the wagon train and the route's A and B ends, over the grade.
            WorldMapCaravan.Add(map, region, App.Save);
            // GG-T1725: name plates, roadsigns and waystone glints, over the grade so they stay legible at night.
            WorldMapLabels.AddMarks(map, region, App.Content, App.Save, App.Settings.ReduceMotion);
            // GG-T2053: what to look for (services, camps, bounties, quests), over the grade too.
            PlaceMarkers();
            var w = App.Save?.World;
            sky.Show(w != null ? WorldSaveAdapter.Clock(w) : new Convergence.Core.World.WorldClock(), w?.WildSeed ?? 0, region.Id);
            // The ground beyond the art wears the hour's grade too, so the graded art meets it without a seam.
            var ground = WorldMapSky.Graded(Palette.Scene.MapHaze, sky.Grade);
            col.style.backgroundColor = ground;
            view.style.backgroundColor = ground;
            // Native resolution: the art's pixels map 1:1 onto the device's, whatever the panel's scaling.
            // GG-T2513: the winding paths are computed after the map's first frame (BIBLE 30's budgets).
            map.schedule.Execute(StartPaths).ExecuteLater(50);
            map.RegisterCallback<AttachToPanelEvent>(_ => Size());
            map.RegisterCallback<DetachFromPanelEvent>(_ => FinishMoveOnLeave());
            view.RegisterCallback<GeometryChangedEvent>(_ => Size());
        }

        /// <summary>The region's paths, built once on first use; null when the region has no cost grid.</summary>
        private RoutePaths Paths()
        {
            if (!pathsTried && region != null)
            {
                pathsTried = true;
                paths = WorldMapPaths.For(region, App.Save);
            }
            return paths;
        }

        /// <summary>GG-T2513 (BIBLE 28.15.1): while the caravan is on the road, it stands at its share of the way along the
        /// computed line (through the canyons, along the rivers to their crossings), and the dots show the road ahead.</summary>
        private void StartPaths()
        {
            var w = App.Save?.World;
            if (w == null || region == null || !string.Equals(w.RegionId, region.Id, StringComparison.OrdinalIgnoreCase)) return;
            caravanAt = WorldMapMarks.Caravan(region, w);
            if (w.Route == null || w.Route.Count < 2 || Paths() == null) return;
            var travel = WorldSaveAdapter.Travel(w, region);
            var trip = paths.Trip(w.Route);
            if (travel == null || trip == null) return;
            double share = travel.TotalLength > 0 ? travel.DistanceTravelled / travel.TotalLength : 0;
            caravanAt = RoutePaths.PointAt(trip, share);
            WorldMapMarks.MovePin(map, caravanAt);
            tripAhead = RoutePaths.Ahead(trip, share);
            if (card == null || card.childCount == 0) WorldMapPaths.ShowWay(map, region, tripAhead);
        }

        /// <summary>GG-T2513: the way from the caravan to <paramref name="n"/>, winding with the land, dotted on the map;
        /// computed a frame after the card opens so the tap answers at once.</summary>
        private void ShowWayTo(NodeDef n)
        {
            var w = App.Save?.World;
            if (map == null || n == null || w == null || !string.Equals(w.RegionId, region?.Id, StringComparison.OrdinalIgnoreCase)) return;
            map.schedule.Execute(() =>
            {
                if (card == null || card.childCount == 0 || Paths() == null) return;
                bool onRoad = w.Route != null && w.Route.Count >= 2;
                if (!onRoad && string.Equals(w.NodeId, n.Id, StringComparison.OrdinalIgnoreCase)) { WorldMapPaths.ClearWay(map); return; }
                var at = caravanAt ?? WorldMapMarks.Caravan(region, w);
                var line = onRoad || region.TryNode(w.NodeId) == null ? paths.From(at, n.Id)?.Points : paths.Leg(w.NodeId, n.Id)?.Points;
                WorldMapPaths.ShowWay(map, region, line);
            });
        }

        /// <summary>The derived markers (GG-T2053) and, like a quest giver, each hero waiting to be met (GG-T1756).</summary>
        private void PlaceMarkers()
        {
            WorldMapMarkers.Place(map, region, WorldMapMarkers.Derive(region, App.Content, App.Save));
            foreach (var m in SideStories.Meetings(App.Content, App.Save, region.Id)) WorldMapMarkers.Add(map, region, m.Trigger.Node, MapMarker.QuestGiver);
        }

        /// <summary>GG-T2452: after a hand-in the quest badges are taken down and stood again from the save, so the turn-in
        /// mark goes and the next quest of the chain shows its giver.</summary>
        private void RefreshQuestMarkers()
        {
            if (map == null || region == null) return;
            foreach (var kind in new[] { MapMarker.QuestGiver, MapMarker.QuestTarget, MapMarker.QuestTurnIn })
                foreach (var b in map.Query("worldmap-marker-" + kind.ToString().ToLowerInvariant()).ToList()) b.RemoveFromHierarchy();
            PlaceMarkers();
        }

        /// <summary>UI points per art pixel: one art pixel on one device pixel.</summary>
        public static float PointsPerArtPixel(float scaledPixelsPerPoint) => scaledPixelsPerPoint > 0f ? 1f / scaledPixelsPerPoint : 1f;

        private void Size()
        {
            if (map == null || region == null) return;
            float k = PointsPerArtPixel(map.scaledPixelsPerPoint);
            float w = region.Width * k, h = region.Height * k;
            if (Mathf.Approximately(map.resolvedStyle.width, w) && Mathf.Approximately(map.resolvedStyle.height, h)) return;
            map.style.width = w;
            map.style.height = h;
            foreach (var child in map.Children())
                if (child.userData is Rect r)
                {
                    child.style.left = r.x * k; child.style.top = r.y * k;
                    child.style.width = r.width * k; child.style.height = r.height * k;
                }
        }

        [Serializable] private sealed class TileSet { public int Width, Height; public TileDef[] Tiles; }
        [Serializable] private sealed class TileDef { public int X, Y, W, H; public string File; }

        private static void BuildTiles(VisualElement map, RegionDef r)
        {
            var json = Resources.Load<TextAsset>(r.Art + "/tiles");
            var set = json != null ? JsonUtility.FromJson<TileSet>(json.text) : null;
            if (set?.Tiles == null) return;
            foreach (var t in set.Tiles)
            {
                if (t == null || string.IsNullOrEmpty(t.File)) continue;
                var tex = Resources.Load<Texture2D>(r.Art + "/" + System.IO.Path.GetFileNameWithoutExtension(t.File));
                if (tex == null) continue;
                var tile = Place(map, "worldmap-tile", new Rect(t.X, t.Y, t.W, t.H));
                tile.style.backgroundImage = tex;
            }
        }

        /// <summary>Four edge strips, each the haze colour fading from solid at the art's edge to clear inward.</summary>
        private static void BuildHaze(VisualElement map, RegionDef r)
        {
            float d = Mathf.Max(32f, Mathf.Min(r.Width, r.Height) * HazeDepth);
            var ramp = HazeRamp;
            Strip(new Rect(0, 0, r.Width, d), 180f);              // top: solid at the top edge
            Strip(new Rect(0, r.Height - d, r.Width, d), 0f);     // bottom
            Strip(new Rect(0, 0, d, r.Height), 90f);              // left
            Strip(new Rect(r.Width - d, 0, d, r.Height), -90f);   // right

            void Strip(Rect rect, float angle)
            {
                // The ramp runs solid (bottom row) to clear (top row); rotate a square holder so its solid side faces out.
                var s = Place(map, "worldmap-haze", rect);
                s.pickingMode = PickingMode.Ignore;
                var img = new VisualElement { pickingMode = PickingMode.Ignore };
                img.style.position = Position.Absolute;
                img.style.width = Length.Percent(100);
                img.style.height = Length.Percent(100);
                img.style.left = 0; img.style.top = 0;
                img.style.backgroundImage = ramp;
                img.style.unityBackgroundImageTintColor = Palette.Scene.MapHaze;
                if (Mathf.Abs(angle) == 90f)
                {
                    // Sideways: laid out unrotated with swapped extents, then turned about its centre (+90 puts the
                    // ramp's solid bottom on the left, -90 on the right).
                    s.RegisterCallback<GeometryChangedEvent>(_ =>
                    {
                        float w = s.resolvedStyle.width, h = s.resolvedStyle.height;
                        img.style.width = h; img.style.height = w;
                        img.style.left = (w - h) / 2f; img.style.top = (h - w) / 2f;
                    });
                }
                img.style.rotate = new Rotate(angle);
                s.Add(img);
            }
        }

        private static VisualElement Place(VisualElement parent, string name, Rect artRect)
        {
            var e = new VisualElement { name = name, userData = artRect };
            e.style.position = Position.Absolute;
            e.style.left = artRect.x; e.style.top = artRect.y;
            e.style.width = artRect.width; e.style.height = artRect.height;
            parent.Add(e);
            return e;
        }

        /// <summary>A white vertical ramp: alpha 1 at the bottom row easing (smoothstep) to 0 at the top.</summary>
        private static Texture2D HazeRamp
        {
            get
            {
                if (hazeRamp != null) return hazeRamp;
                const int n = 64;
                var t = new Texture2D(1, n, TextureFormat.RGBA32, false) { name = "worldmap-haze", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
                for (int y = 0; y < n; y++) t.SetPixel(0, y, new Color(1f, 1f, 1f, HazeAlpha(y / (float)(n - 1))));
                t.Apply();
                return hazeRamp = t;
            }
        }

        /// <summary>Haze opacity at <paramref name="inward"/> (0 at the art's edge, 1 at the haze's inner limit): solid at
        /// the edge, gone by the inner limit, eased so no band shows.</summary>
        public static float HazeAlpha(float inward)
        {
            float u = 1f - Mathf.Clamp01(inward);
            return u * u * (3f - 2f * u);
        }

        /// <summary>A tappable pin per node (GG-T1731); a tap that turns into a drag pans instead (<see cref="PanZoomView"/>).
        /// Name plates and kind glyphs are GG-T1725's.</summary>
        private void BuildNodes(VisualElement map, RegionDef r)
        {
            foreach (var n in r.Nodes)
            {
                if (n == null || string.IsNullOrEmpty(n.Id)) continue;
                var node = n;
                var hit = Place(map, "worldmap-node-" + n.Id, new Rect(n.X - NodeHit / 2f, n.Y - NodeHit / 2f, NodeHit, NodeHit));
                hit.pickingMode = PickingMode.Position;
                hit.style.alignItems = Align.Center;
                hit.style.justifyContent = Justify.Center;
                var pin = new VisualElement { pickingMode = PickingMode.Ignore };
                pin.style.width = Length.Percent(40); pin.style.height = Length.Percent(40);
                pin.style.backgroundColor = Palette.Gold;
                pin.style.borderTopLeftRadius = pin.style.borderTopRightRadius = pin.style.borderBottomLeftRadius = pin.style.borderBottomRightRadius = Length.Percent(50);
                pin.style.borderTopWidth = pin.style.borderBottomWidth = pin.style.borderLeftWidth = pin.style.borderRightWidth = 2;
                pin.style.borderTopColor = pin.style.borderBottomColor = pin.style.borderLeftColor = pin.style.borderRightColor = Palette.Ink;
                hit.Add(pin);
                hit.RegisterCallback<ClickEvent>(_ => ShowCard(node));
            }
        }

        /// <summary>The location card (BIBLE §28.3, GG-T1731): illustration, name, kind, lore lines and, for a battle, its
        /// Challenge rating; Enter opens the node's stage through <see cref="StageLauncher"/> once it is unlocked.</summary>
        private void ShowCard(NodeDef n)
        {
            if (card == null || moving) return; // GG-T2492: input is held while the wagons roll
            card.Clear();
            card.pickingMode = PickingMode.Position;
            var c = App.Content;
            var s = App.Save;
            var stage = n.Kind == NodeKind.Stage ? c?.TryStage(n.StageId) : null;

            var panel = Ui.Panel(card, null, false, "worldmap-card-panel");
            ShowWayTo(n);
            var art = new VisualElement { name = "worldmap-card-art", pickingMode = PickingMode.Ignore };
            art.style.height = Convergence.App.Size.RegionStrip; // the kit's backdrop band over a card, as on Stage select
            art.style.backgroundImage = new StyleBackground(Art.Background(IllustrationTheme(c, n, region)));
            art.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            Ui.Margin(art, bottom: Space.S8);
            panel.Add(art);
            Ui.Heading(LocationName(n, stage), panel, "gold").name = "worldmap-card-name";
            // GG-T2093: the kind is a chip led by the icon its node wears in the legend, never text alone.
            Ui.Chip(KindLabel(n.Kind), panel, tone: "dim", name: "worldmap-card-kind", tex: Art.UiIcon(KindIconId(n.Kind)));
            if (!string.IsNullOrWhiteSpace(n.Lore)) Ui.Para(n.Lore.Trim(), panel).name = "worldmap-card-lore";

            bool can = false;
            string why = null;
            if (stage != null)
            {
                var stages = c.CampaignStages();
                int index = stages.FindIndex(x => x.Id == stage.Id);
                int recommended = stage.LevelOverride ?? Progression.RecommendedLevel(Math.Max(0, index));
                string rating = Challenge(recommended, PartyLevel(s));
                Ui.Field("Challenge", $"{rating} · Lv {recommended}", panel, rating == "Hard" ? "bad" : rating == "Easy" ? "good" : null, "worldmap-card-challenge");
                can = s == null || index < 0 || Progression.IsStageUnlocked(c, s, index);
                if (!can) why = LockedReason(s, stages, index);
                else if (s != null && s.Party.Count == 0) { can = false; why = "Put someone in the party first."; }
            }

            var foot = Ui.Footer(card, "worldmap-card-footer");
            RowIcon.IconButton("Close", RowKind.Close, CloseCard, "btn--small", foot).name = "worldmap-card-close";
            var mid = Ui.El("col grow", foot);
            mid.style.flexShrink = 1; mid.style.minWidth = 0;
            if (SideStories.Meeting(c, s, region?.Id, n.Id) is DialogueDef meet)
            {
                // GG-T1756: the hero waiting here; meeting them starts their side story, then the map comes back.
                RowIcon.IconButton($"Meet {c.TryClass(meet.Trigger.Id)?.Name ?? meet.Trigger.Id}", RowKind.Talk, () =>
                {
                    CloseCard();
                    App.Router.Push(DialogueScreen.ForRunner(SideStories.Begin(c, s, meet), () => null));
                }, "btn--primary", foot).name = "worldmap-card-meet";
            }
            // GG-T2452: quests ready to hand in whose giver stands here. Each gets a line; Hand in pays the first, and the
            // card comes back with the next. Away from the node the line says to come here (Quests.AtGiver).
            QuestDef ready = null;
            foreach (var (node, mark, quest) in Quests.MapMarks(c, s, region?.Id))
            {
                if (mark != QuestMark.TurnIn || !string.Equals(node, n.Id, StringComparison.OrdinalIgnoreCase)) continue;
                bool here = Quests.AtGiver(c, s, quest);
                Ui.Para(here ? $"{quest.Name} is ready. Reward: {Quests.RewardText(c, quest)}" : $"{quest.Name} is ready. Hand it in when the caravan is here.", panel, "good").name = "worldmap-card-quest-" + quest.Id;
                if (here && ready == null) ready = quest;
            }
            if (ready != null)
            {
                var q = ready;
                RowIcon.IconButton("Hand in", RowKind.Quest, () => HandIn(n, q), "btn--primary", foot, confirmTap: true).name = "worldmap-card-turnin";
            }
            // GG-T2492: the next waypoint's card offers Move on (primary when nothing else here is).
            var route = RouteHere();
            if (route != null && string.Equals(CaravanRoute.Next(region, route), n.Id, StringComparison.OrdinalIgnoreCase))
            {
                var go = RowIcon.IconButton("Move on", RowKind.Enter, MoveOn, foot.Q(className: "btn--primary") == null ? "btn--primary" : null, foot);
                go.name = "worldmap-card-moveon";
                var blocked = MoveOnBlocked(route);
                if (blocked != null) Ui.Para(blocked, mid, "dim").name = "worldmap-card-moveon-why";
            }
            if (stage == null) return;
            if (!can && !string.IsNullOrEmpty(why)) Ui.Para(why, mid, "bad").name = "worldmap-card-why";
            string stageId = stage.Id;
            // GG-T2093: one primary button on the card (POL-C7): Enter yields it to Meet or Hand in when one is here.
            var enter = RowIcon.IconButton("Enter", RowKind.Enter, () => StageLauncher.Launch(stageId, false), foot.Q(className: "btn--primary") == null ? "btn--primary" : null, foot);
            enter.name = "worldmap-card-enter";
            Ui.SetEnabled(enter, can);
        }

        /// <summary>GG-T2452: hands <paramref name="q"/> in at its giver's node (<see cref="Quests.TurnIn"/>): the reward
        /// toast and fanfare as in the journal, then the node's card and the quest badges are rebuilt from the save.</summary>
        private void HandIn(NodeDef n, QuestDef q)
        {
            var r = Quests.TurnIn(App.Content, App.Save, q.Id);
            App.Toast(r.Message, 2.6f);
            App.Audio.Sfx(r.Ok ? "story.quest_complete" : "ui.error");
            if (r.Ok) App.Persist();
            RefreshQuestMarkers();
            ShowCard(n);
        }

        /// <summary>GG-T2078: the objective's node on this map gets its card and is centred; one elsewhere opens its own map.</summary>
        private void ShowObjective(PanZoomView view, Objective o)
        {
            if (o?.NodeId != null && (o.RegionId == null || string.Equals(o.RegionId, region?.Id, StringComparison.OrdinalIgnoreCase))
                && region?.TryNode(o.NodeId) is NodeDef n)
                Focus(view, n);
            else if (o?.NodeId != null) App.Router.Push(new WorldMapScreen(o.RegionId, o.NodeId));
            else ObjectiveLine.ShowTarget(o);
        }

        /// <summary>Opens <paramref name="n"/>'s card and pans it to the viewport's centre once the map has laid it out.</summary>
        // GG-T2594: a centre made on the map's first layout was undone by the view's own first fit (pan back to the corner)
        // and by the map's resize to native resolution, so the node stayed off screen behind its card. The focus is now
        // held and re-applied on every layout change of the view, the map and the node until the player first touches
        // the map, and once more a frame later.
        private void Focus(PanZoomView view, NodeDef n)
        {
            ShowCard(n);
            focusHit = map?.Q("worldmap-node-" + n.Id);
            if (focusHit == null || view == null) return;
            if (focusView != view)
            {
                focusView = view;
                EventCallback<GeometryChangedEvent> again = _ => Recenter();
                view.RegisterCallback(again);
                map.RegisterCallback(again);
                view.RegisterCallback<PointerDownEvent>(_ => focusHit = null, TrickleDown.TrickleDown);
                view.RegisterCallback<WheelEvent>(_ => focusHit = null, TrickleDown.TrickleDown);
            }
            focusHit.RegisterCallback<GeometryChangedEvent>(_ => Recenter());
            Recenter();
            view.schedule.Execute(Recenter);
        }

        /// <summary>GG-T2594: centres the held focus node, once it and the view are laid out.</summary>
        private void Recenter()
        {
            var hit = focusHit;
            if (hit == null || focusView == null) return;
            if (float.IsNaN(hit.layout.width) || hit.layout.width <= 0f) return;
            if (float.IsNaN(focusView.layout.width) || focusView.layout.width <= 0f) return;
            focusView.CenterOn(hit);
        }

        private void CloseCard()
        {
            if (card == null) return;
            card.Clear();
            card.pickingMode = PickingMode.Ignore;
            // GG-T2513: back to the trip ahead while travelling, else no way.
            if (tripAhead != null) WorldMapPaths.ShowWay(map, region, tripAhead);
            else WorldMapPaths.ClearWay(map);
        }

        /// <summary>The card's art: the backdrop of the stage's region for a battle, else of the map's own region.</summary>
        private static string IllustrationTheme(ContentDb c, NodeDef n, RegionDef r) =>
            (n.Kind == NodeKind.Stage && n.StageId != null ? c?.ThemeOf(n.StageId)?.Id : null) ?? r?.Id;

        /// <summary>The node's own name, else its stage's, else its id.</summary>
        public static string LocationName(NodeDef n, StageDef stage) =>
            !string.IsNullOrWhiteSpace(n?.Name) ? n.Name : !string.IsNullOrWhiteSpace(stage?.Name) ? stage.Name : n?.Id ?? "";

        /// <summary>The kind as the card says it, sentence case (COPY_STYLE §3): Settlement, Ruin, Camp…; a stage node is a
        /// Battleground.</summary>
        public static string KindLabel(NodeKind k) => k == NodeKind.Stage ? "Battleground" : k.ToString();

        /// <summary>The kind's map icon id (<see cref="Art.UiIcon"/>, docs/ICONS.md): map-stage, map-settlement, map-camp…</summary>
        public static string KindIconId(NodeKind k) => "map-" + k.ToString().ToLowerInvariant();

        /// <summary>Why a stage's Enter is closed (COPY_STYLE §9: say what unlocks it, never "Locked" alone): the stage before
        /// it when that is still to clear, else the slice's closed road.</summary>
        public static string LockedReason(SaveData s, System.Collections.Generic.IReadOnlyList<StageDef> stages, int index) =>
            s != null && stages != null && index > 0 && index < stages.Count && !Progression.IsStageUnlocked(s, index)
                ? $"Unlocks after {stages[index - 1].Name}."
                : Convergence.Core.World.Roadsigns.SliceClosedReason + ".";

        /// <summary>Easy / Medium / Hard: the stage's recommended level against the party's (two or more levels under is
        /// Easy, two or more over is Hard).</summary>
        public static string Challenge(int recommended, int partyLevel)
        {
            int d = recommended - partyLevel;
            return d <= -2 ? "Easy" : d >= 2 ? "Hard" : "Medium";
        }

        /// <summary>The active party's mean level, rounded; 1 with no party or save.</summary>
        public static int PartyLevel(SaveData s)
        {
            if (s?.Party == null) return 1;
            int sum = 0, count = 0;
            foreach (var id in s.Party)
            {
                var h = s.Hero(id);
                if (h == null) continue;
                sum += Progression.Level(h);
                count++;
            }
            return count == 0 ? 1 : Mathf.Max(1, Mathf.RoundToInt(sum / (float)count));
        }

        private static string Title(string id) => string.IsNullOrEmpty(id) ? "Map" : char.ToUpperInvariant(id[0]) + id.Substring(1);
    }
}
