using System;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T2078: the always-visible objective line (<see cref="Objectives.Current"/>) on the map HUD and the hub: one short
    /// window, "Objective" over the thing to do next. A tap shows its target: the world map with the target node's card
    /// open, else the quest journal for a quest with no place on the map.
    /// </summary>
    public static class ObjectiveLine
    {
        public const string Name = "objective-line";

        /// <summary>Adds the line for the save's current objective to <paramref name="parent"/>; nothing when there is none.
        /// <paramref name="onTap"/> overrides the tap (the map HUD shows the target in place).</summary>
        public static VisualElement Add(VisualElement parent, Action<Objective> onTap = null)
        {
            var app = GameApp.I;
            var o = Objectives.Current(app?.Content, app?.Save);
            if (o == null || string.IsNullOrEmpty(o.Text)) return null;
            var line = Ui.Window(null, parent);
            line.name = Name;
            line.style.flexShrink = 0;
            // GG-T2093: the line is a tap target (R7), so it is never shorter than one, whatever the text size.
            line.style.minHeight = Kit.Row;
            line.style.justifyContent = Justify.Center;
            Ui.Caption("Objective", line, "gold").name = "objective-label";
            Ui.Para(o.Text, line).name = "objective-text";
            Ui.Tappable(line, () => (onTap ?? ShowTarget)(o), "ui.select");
            return line;
        }

        /// <summary>The road at the line's stop (GG-T2632: a quest's <see cref="Quests.GoTo"/>), else its region's road; a quest
        /// with no place opens the journal instead; a line with no place to show toasts its <see cref="Objective.Hint"/>.</summary>
        public static void ShowTarget(Objective o)
        {
            var app = GameApp.I;
            if (o == null || app == null) return;
            // GG-T2633: a road stop opens its region's road at that bar.
            if (o.RoadKey != null && o.RegionId != null) { app.Router.PushOrReturn(new RegionTravelScreen(o.RegionId, o.RoadKey)); return; }
            if (o.RegionId == null && o.QuestId != null) { app.Router.PushOrReturn(new QuestScreen()); return; }
            // GG-T2888: a prologue step played off the road (the hamlet, its shop) has no place to show: no dead map tap.
            // GG-T2890: every tap answers, so it says where and how instead.
            if (o.RegionId == null) { Ui.Toast(o.Hint ?? UiText.Get("objective/default-hint"), 3f); return; }
            app.Router.PushOrReturn(new RegionTravelScreen(o.RegionId)); // GG-T2632: the road, not the old map
        }
    }
}
