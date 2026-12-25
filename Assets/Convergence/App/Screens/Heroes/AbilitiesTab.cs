using System;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>A hero's Abilities page (§25.6, GG-T435, GG-T3819): the battle bar (GG-T3520: any mix of abilities and items), then a
    /// row to each page under it: Known and Items, which fill the picked slot, Passives, Locked and Arrange. During onboarding step 7
    /// the guided first skill heads it (GG-T3634).</summary>
    internal sealed class AbilitiesTab : HeroTab
    {
        private int slot;
        private bool guide;

        /// <param name="guide">Open on the hero the guided first skill is for, when one waits.</param>
        public AbilitiesTab(bool guide) { this.guide = guide; }
        public override string Id => "abilities";
        /// <summary>The guided first skill's tip shows only on its own hero's page: another hero's has no Learn button to ring.</summary>
        public override string TipStation => !Training.Step(S) ? "abilities"
            : Training.First(C, S) is Training.Plan plan && plan.Hero != Hero ? null : Training.TipStation;

        /// <summary>GG-T180/GG-T1086: during onboarding step 7 the page opens on the hero the guided first skill is for, so
        /// its guided lesson shows.</summary>
        public override void Prepare()
        {
            if (!guide) return;
            var plan = Training.First(C, S);
            guide = false;
            if (plan != null) HeroId = plan.Hero.ClassId;
        }

        /// <summary>The guided first skill (GG-T180, §25.0.9, GG-T3634): free, and it goes onto the bar, with a Learn button
        /// (the camp tip's target) that teaches and slots it in one tap.</summary>
        private void GuidedLesson(Training.Plan plan, VisualElement body)
        {
            var card = Ui.Panel(body, null, false, "guided-lesson");
            var head = Ui.El("row", card);
            head.style.alignItems = Align.Center;
            head.KindIcon(RowKind.Ability, Art.AbilityIcon(plan.Skill));
            Ui.Heading(plan.Skill.Name, head, "grow");
            GlossaryText.Create(plan.Skill.Description ?? "", "kit-text dim", card);
            Ui.Para(HeroNames.Say(C, S, plan.Hero.ClassId, hero => plan.Slot >= 0 ? UiText.Get("lesson/first-slot", ("hero", hero), ("slot", plan.Slot + 1)) : UiText.Get("lesson/first", ("hero", hero))), card, "gold");
            var btn = RowIcon.IconButton(UiText.Get("lesson/learn"), RowKind.Confirm, () => { if (!App.Router.Busy) Done(Training.Teach(C, S)); }, "btn--primary", Ui.Actions(card));
            btn.name = CampTips.CraftButton;
        }

        public override void BuildBody(VisualElement body)
        {
            Prepare();
            var h = Hero;
            Abilities.PadBar(h); // GG-T2576: a short bar reads as empty slots, never past its end
            var plan = Training.First(C, S);
            if (plan != null && plan.Hero == h) GuidedLesson(plan, body);
            int unlocked = Progression.UnlockedSlots(S);
            var barW = Ui.Panel(body, UiText.Get("abilities/bar"), false, "abilities-bar");
            var bar = Ui.El("row", barW);
            // Edge = row padding + cell margin = gap between cells = 24 (POL-C8 equal gutters; POL-C3 24 px between targets).
            Ui.Pad(bar, left: Space.TargetHalfGap, right: Space.TargetHalfGap);
            for (int i = 0; i < Progression.MaxBarSlots; i++)
            {
                int idx = i;
                // R3: a kit card; the picked slot is pressed in rather than ringed in gold.
                var cell = Ui.El("card card-tap" + (i == slot ? " tap--selected" : ""), bar);
                cell.name = "bar-slot-" + i;
                cell.style.flexDirection = FlexDirection.Column;
                cell.style.alignItems = Align.Center;
                cell.style.justifyContent = Justify.Center;
                // Every bar slot shares the row with even gutters, however many slots or however wide the stage (POL-C8).
                cell.style.flexGrow = 1; cell.style.flexBasis = 0; cell.style.minHeight = Size.Cell; // GG-T1145: min, not fixed: a long name wraps to 3 lines and grows the cell instead of spilling onto the Supporter line
                Ui.Margin(cell, left: Space.TargetHalfGap, right: Space.TargetHalfGap);
                if (i >= unlocked)
                {
                    Ui.Margin(cell.KindIcon(RowKind.Locked), right: Space.S0);
                    Ui.Caption(UiText.Get("abilities/locked"), cell, "dim");
                    cell.style.opacity = Dim.Row;
                    continue;
                }
                var entry = h.Bar[i];
                var label = BarEntry.Name(C, S, entry);
                Ui.Margin(cell.KindIcon(RowKind.Ability, BarEntry.Icon(C, entry)), right: Space.S0); // GG-T750 (§26.7): an empty slot shows the Ability emblem
                if (label == null) { var t = Ui.Caption(UiText.Get("common/empty"), cell, "dim"); t.style.unityTextAlign = TextAnchor.MiddleCenter; }  // GG-T1874: filled slots are icon-only (as in battle, GG-T1819); the full name is under the bar
                InspectCard.Attach(cell, b => BarEntry.Inspect(C, b, entry));
                Ui.Tappable(cell, () => { slot = idx; Refresh(); });
            }
            Ui.Para(BarEntry.SlotLine(C, S, h, slot), barW, "gold").name = "abilities-slot-name";
            // GG-T298: what this hero does when it joins a pincer as a supporter.
            var support = GlossaryText.Create(Convergence.Core.Rules.SupportText.Describe(C, C.Class(h.ClassId).Support), "kit-text gold", barW);
            support.name = "abilities-support";
            PassiveChips.Row(C, C.Class(h.ClassId), barW, "abilities-passives"); // GG-T3266: the passives it lends, chips with tap-tips
            Ui.Para(UiText.Get("abilities/bar-hint"), barW, "dim");
            var tools = Ui.Actions(barW);
            var left = RowIcon.IconButton(UiText.Get("abilities/move-left"), RowKind.Back, () => { var r = Abilities.Swap(C, S, h, slot, slot - 1); if (r.Ok) slot--; Done(r); }, "btn--small", tools);
            left.name = "bar-move-left";
            Ui.SetEnabled(left, slot > 0 && slot < unlocked);
            var right = RowIcon.IconButton(UiText.Get("abilities/move-right"), RowKind.Enter, () => { var r = Abilities.Swap(C, S, h, slot, slot + 1); if (r.Ok) slot++; Done(r); }, "btn--small", tools);
            right.name = "bar-move-right";
            Ui.SetEnabled(right, slot + 1 < unlocked);

            // GG-T3819: while a story shows the guided lesson there is nowhere to go, so the lesson can't be left behind.
            if (S.Onboarding?.Step == OnboardingStep.Learn && !App.Router.OnHubTrail) return;
            var rows = Ui.ListPanel(body, null, "ability-rows");
            string id = h.ClassId;
            Row(rows, "tab-known", RowKind.Ability, "abilities/tab/known", h.Known.Select(C.TryAbility).Count(a => a != null && AbilitySources.IsHeroUsable(a)).ToString(), () => new KnownPage(id, slot));
            Row(rows, "tab-items", RowKind.Item, "abilities/tab/items", BarItemsPage.InBag(C, S).Count.ToString(), () => new BarItemsPage(id, slot));
            Row(rows, "tab-passives", RowKind.Ability, "abilities/tab/passives", PassiveLoadout.Active(C, h).Count + "/" + PassiveLoadout.Slots(h), () => new PassivesPage(id));
            Row(rows, "tab-locked", RowKind.Locked, "abilities/locked", "", () => new LockedPage(id));
            Row(rows, "abtree-open", RowKind.Menu, "abilities/arrange", "", () => new ArrangePage(id)); // GG-T2159: the battle Abilities sheet's folders, order and pins
        }

        private static void Row(VisualElement rows, string name, RowKind icon, string key, string value, Func<GameScreen> page)
        {
            var row = Ui.MenuRow(UiText.Get(key), value, () => App.Router.Push(page()), rows);
            row.name = name;
            row.KindIcon(icon);
        }
    }
}
