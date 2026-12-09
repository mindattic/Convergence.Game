using System;
using Convergence.Core.Content;
using Convergence.Core.World;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T2492 (BIBLE 28.15.1): Move on. The wagon train sets out for the next waypoint on its route and rolls along the
    /// leg's computed path (through the canyons, along the rivers to their crossings, GG-T2513) over a few seconds, the
    /// road ahead dotted and shrinking behind it, with the travel bed playing; on arrival the save records it
    /// (<see cref="CaravanRoute.Arrive"/>, <see cref="WorldSaveAdapter.Store"/>, <see cref="Quests.RecordArrival"/>) and the
    /// new waypoint's card opens. Refused, in words, by <see cref="CaravanRoute.CanAdvance"/>. Under Reduce Motion it
    /// arrives at once. Input is held while it moves; leaving the map mid-leg lands the caravan at the waypoint.
    /// </summary>
    public sealed partial class WorldMapScreen
    {
        /// <summary>How fast the wagons roll on screen, in art pixels a second, and the shortest and longest a leg may take.</summary>
        public const float TrekPixelsPerSecond = 220f, TrekMinSeconds = 1.5f, TrekMaxSeconds = 6f;

        private bool moving, leaving;
        private Action finishMove;

        /// <summary>The caravan's place on this map's route, or null when it isn't on it.</summary>
        private RouteProgress RouteHere() => WorldSaveAdapter.Progress(App.Save?.World, region);

        /// <summary>Null when Move on may go, else why not.</summary>
        private string MoveOnBlocked(RouteProgress p)
        {
            var s = App.Save;
            if (s?.World == null || region == null) return "No caravan on this map.";
            if (p == null) return region.Route != null && region.Route.Count >= 2 ? "The caravan isn't on this map's road." : "This land has no road for the caravan.";
            return CaravanRoute.CanAdvance(region, p, id => s.ClearedStages.Contains(id), !s.World.PartyAway);
        }

        /// <summary>The map header's Move on and a waypoint card's: sends the wagon train on to the next waypoint.</summary>
        private void MoveOn()
        {
            if (moving || map == null) return;
            var s = App.Save;
            var p = RouteHere();
            var why = MoveOnBlocked(p);
            if (why != null)
            {
                App.Toast(why, 2.4f);
                App.Audio.Sfx("ui.error");
                return;
            }
            string from = CaravanRoute.Current(region, p), to = CaravanRoute.Next(region, p);
            var a = region.TryNode(from);
            var b = region.TryNode(to);
            var line = Paths()?.Leg(from, to)?.Points;
            if (line == null || line.Length < 2) line = new[] { new WorldPoint { X = a.X, Y = a.Y }, new WorldPoint { X = b.X, Y = b.Y } };
            bool partyAlong = !s.World.PartyAway;
            CloseCard();
            moving = true;
            App.Audio.Sfx("ui.confirm");
            if (App.Settings.ReduceMotion)
            {
                ArriveAt(p, to, partyAlong);
                return;
            }
            float seconds = Mathf.Clamp(RoutePaths.LengthOf(line) / TrekPixelsPerSecond, TrekMinSeconds, TrekMaxSeconds);
            float start = Time.realtimeSinceStartup;
            App.Audio.TravelLoop(true);
            IVisualElementScheduledItem tick = null;
            finishMove = () =>
            {
                finishMove = null;
                tick?.Pause();
                App.Audio.TravelLoop(false);
                ArriveAt(p, to, partyAlong);
            };
            tick = map.schedule.Execute(() =>
            {
                float t = Mathf.Clamp01((Time.realtimeSinceStartup - start) / seconds);
                float e = t * t * (3f - 2f * t); // ease in and out: the wagons pull away and draw up
                var at = RoutePaths.PointAt(line, e);
                WorldMapCaravan.Move(map, at, RoutePaths.PointAt(line, Mathf.Min(1f, e + 0.03f)));
                if (partyAlong) WorldMapMarks.MovePin(map, at);
                WorldMapPaths.ShowWay(map, region, RoutePaths.Ahead(line, e));
                if (t >= 1f) finishMove?.Invoke();
            }).Every(16);
        }

        /// <summary>Records the arrival at <paramref name="to"/>, stands the train (and the party, if it came along) there and
        /// opens the waypoint's card.</summary>
        private void ArriveAt(RouteProgress p, string to, bool partyAlong)
        {
            moving = false;
            var c = App.Content;
            var s = App.Save;
            CaravanRoute.Arrive(region, p);
            WorldSaveAdapter.Store(s.World, region, p);
            Quests.RecordArrival(c, s, region.Id, to);
            App.Persist();
            var n = region.TryNode(to);
            if (n == null) return;
            var here = new WorldPoint { X = n.X, Y = n.Y };
            var next = region.TryNode(CaravanRoute.Next(region, p));
            WorldMapCaravan.Move(map, here, next != null ? new WorldPoint { X = next.X, Y = next.Y } : null);
            if (partyAlong) WorldMapMarks.MovePin(map, here);
            caravanAt = here;
            tripAhead = null;
            WorldMapPaths.ClearWay(map);
            App.Audio.Sfx("camp.caravan");
            if (leaving || map?.panel == null) return; // left mid-leg: saved, nothing to show
            RefreshQuestMarkers();
            ShowCard(n);
        }

        /// <summary>Called as the map leaves the screen: a leg still rolling lands at its waypoint.</summary>
        private void FinishMoveOnLeave()
        {
            leaving = true;
            finishMove?.Invoke();
        }
    }
}
