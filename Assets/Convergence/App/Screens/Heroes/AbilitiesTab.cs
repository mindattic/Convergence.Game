using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>The Hero screen's Abilities tab (§25.6, GG-T435): the four-slot battle bar (GG-T3520: any mix of abilities
    /// and items) over the Known / Items / Passives /
    /// Locked sub-tabs; during onboarding step 7 the guided first skill heads the tab (GG-T3634).</summary>
    internal sealed partial class AbilitiesTab : HeroTab
    {
        private int slot;
        private int tab = -1;
        private static string[] SubTabs => new[] { UiText.Get("abilities/tab/known"), UiText.Get("abilities/tab/items"), UiText.Get("abilities/tab/passives"), UiText.Get("abilities/locked") };

        public AbilitiesTab(int subTab = -1) { tab = subTab; }
        public override string Id => "abilities";
        /// <summary>The guided first skill's tip shows only on its own hero's page: another hero's has no Learn button to ring.</summary>
        public override string TipStation => !Training.Step(S) ? "abilities"
            : Training.First(C, S) is Training.Plan plan && plan.Hero != Hero ? null : Training.TipStation;

        /// <summary>GG-T180/GG-T1086: during onboarding step 7 the tab opens on the hero the guided first skill is for, so
        /// its guided lesson shows.</summary>
        public override void Prepare()
        {
            if (tab >= 0) return;
            var plan = Training.First(C, S);
            tab = 0;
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
            var btn = RowIcon.IconButton(UiText.Get("lesson/learn"), RowKind.Confirm, () => Done(Training.Teach(C, S)), "btn--primary", Ui.Actions(card));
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
                var label = EntryName(entry);
                Ui.Margin(cell.KindIcon(RowKind.Ability, EntryIcon(entry)), right: Space.S0); // GG-T750 (§26.7): an empty slot shows the Ability emblem
                if (label == null) { var t = Ui.Caption(UiText.Get("common/empty"), cell, "dim"); t.style.unityTextAlign = TextAnchor.MiddleCenter; }  // GG-T1874: filled slots are icon-only (as in battle, GG-T1819); the full name is under the bar
                InspectCard.Attach(cell, b => InspectEntry(b, entry));
                Ui.Tappable(cell, () => { slot = idx; Refresh(); });
            }
            var slotName = slot < unlocked ? EntryName(h.Bar[slot]) : null;
            Ui.Para(slotName == null ? UiText.Get("abilities/slot-empty", ("n", slot + 1)) : UiText.Get("abilities/slot", ("n", slot + 1), ("name", slotName)), barW, "gold").name = "abilities-slot-name";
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
            RowIcon.IconButton(UiText.Get("abilities/arrange"), RowKind.Menu, OpenTree, "btn--small", tools).name = "abtree-open"; // GG-T2159: the battle Abilities sheet's folders, order and pins

            Ui.Tabs(SubTabs, tab, i => { tab = i; Refresh(); }, body).name = "abilities-tabs";
            var list = Ui.List(Ui.Panel(body, fill: true)).contentContainer;
            if (tab == PassivesTab) { Passives(h, list); return; }
            if (tab == LockedTab) { Locked(h, list); return; }
            if (slot < unlocked && h.Bar[slot] != null) Ui.MenuRow(UiText.Get("abilities/clear-slot"), "", () => Done(Abilities.Assign(C, S, h, slot, null)), list).KindIcon(RowKind.Close);
            if (tab == 0)
            {
                // GG-T3521: the hero's four roster abilities in unlock order, a locked one with the level it comes at; then any
                // other ability it owns and can fire (GG-T1043: a Tome's). Passives work from the Passives tab, not a slot.
                var def = C.TryClass(h.ClassId);
                var roster = h.Domesticated ? new List<string>() : Progression.RosterActives(C, def);
                if (roster.Count > 0)
                    Ui.Section(UiText.Get("abilities/roster-head", ("levels", string.Join(", ", roster.Select(id => Progression.UnlockLevel(C, def, id))))), list).name = "abilities-roster";
                foreach (var id in roster)
                {
                    var a = C.TryAbility(id);
                    if (a == null) continue;
                    if (!h.Known.Contains(a.Id)) { LockedActive(a, Progression.UnlockLevel(C, def, a.Id), list); continue; }
                    KnownRow(h, a, unlocked, list);
                }
                var others = h.Known.Where(id => !roster.Contains(id)).Select(C.TryAbility).Where(a => a != null && AbilitySources.IsHeroUsable(a)).ToList();
                if (others.Count > 0 && roster.Count > 0) Ui.Section(UiText.Get("abilities/other-head"), list);
                foreach (var a in others) KnownRow(h, a, unlocked, list);
            }
            else if (tab == 1)
            {
                var items = S.Inventory.Where(kv => kv.Value > 0).Select(kv => C.TryItem(kv.Key)).Where(i => i != null && i.Type == ItemType.Consumable).ToList();
                if (items.Count == 0) Ui.Empty(UiText.Get("abilities/no-items"), list);
                foreach (var it in items)
                {
                    var item = it;
                    ItemUi.Row(item, ItemUi.Owned(item, S), () => Done(Abilities.Assign(C, S, h, slot, "item:" + item.Id)), list, slot < unlocked, rowName: "item-" + item.Id);
                }
            }
        }

        private void KnownRow(HeroSave h, AbilityDef a, int unlocked, VisualElement list)
        {
            var row = Ui.MenuRow(a.Name, KindLabel(a), () => Done(Abilities.Assign(C, S, h, slot, a.Id)), list, null, slot < unlocked);
            row.KindIcon(RowKind.Ability, Art.AbilityIcon(a));
            row.name = "known-" + a.Id;
            if (a.Cost > 0) Ui.CostPips(a.Cost, row);
            InspectCard.Attach(row, b => InspectCard.Ability(b, a, wearer: C.TryClass(h.ClassId)));
            Describe(a, list);
        }

        /// <summary>GG-T3521: a roster ability the hero hasn't reached yet, read-only, with the level it comes at.</summary>
        private void LockedActive(AbilityDef a, int level, VisualElement list)
        {
            var row = Ui.MenuRow(a.Name, UiText.Get("abilities/unlocks-at", ("n", level)), null, list);
            row.KindIcon(RowKind.Ability, Art.AbilityIcon(a));
            row.name = "unlocks-" + a.Id;
            row.style.opacity = Dim.Row;
            InspectCard.Attach(row, b => InspectCard.Ability(b, a, wearer: C.TryClass(Hero?.ClassId)), tap: true);
            Describe(a, list);
        }

        private const int PassivesTab = 2;
        private const int LockedTab = 3;

        /// <summary>A skill this hero lacks and where it comes from (GG-T1081: the talent-tree sources are gone).</summary>
        private sealed class LockedSkill
        {
            public AbilityDef Ability;
            public bool Kit;
            public List<string> Sources = new List<string>();
        }

        private List<LockedSkill> LockedSkills(HeroSave h)
        {
            var result = new List<LockedSkill>();
            var def = C.TryClass(h?.ClassId);
            if (def == null || h.Domesticated) return result;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void Add(string id, bool kit)
            {
                var a = C.TryAbility(id);
                if (a == null || h.Known.Contains(a.Id) || PassiveLoadout.IsInnate(C, h, a.Id) || !seen.Add(a.Id)) return;
                var sources = new List<string>();
                foreach (var tome in C.Items.Values.Where(i => i.Type == ItemType.Tome && string.Equals(i.TeachesAbility, a.Id, StringComparison.OrdinalIgnoreCase)))
                    sources.Add(UiText.Get("abilities/tome-source", ("name", tome.Name), ("where", string.Join(", ", TomeFoundAt(tome.Id).DefaultIfEmpty(UiText.Get("abilities/not-found"))))));
                int at = Progression.UnlockLevel(C, def, a.Id);
                if (at > 0) sources.Add(UiText.Get("abilities/unlocks-at", ("n", at))); // GG-T3521: an own ability comes by level
                if (sources.Count == 0) sources.Add(UiText.Get("abilities/not-taught"));
                result.Add(new LockedSkill { Ability = a, Kit = kit, Sources = sources });
            }
            foreach (var id in Progression.KitAbilities(C, def)) Add(id, true);
            foreach (var id in def.Abilities) Add(id, false);
            foreach (var item in C.Items.Values.Where(i => i.Type == ItemType.Tome && i.TeachesAbility != null).OrderBy(i => i.Id, StringComparer.Ordinal))
            {
                var a = C.TryAbility(item.TeachesAbility);
                if (a != null && RewardCatalog.AllowedFor(a, def)) Add(a.Id, false);
            }
            return result;
        }

        /// <summary>Where an item turns up: a quest or bounty reward, a theme's first clear, the Merchant, a foe's drops or a chest.</summary>
        private List<string> TomeFoundAt(string itemId)
        {
            var found = new List<string>();
            foreach (var q in C.QuestOrder) if (q.RewardItem == itemId) found.Add(UiText.Get("abilities/found-quest", ("name", q.Name)));
            foreach (var b in C.Bounties.Values.OrderBy(b => b.Id, StringComparer.Ordinal)) if (b.RewardItem == itemId) found.Add(UiText.Get("abilities/found-bounty", ("name", b.Name)));
            foreach (var t in C.Campaign.Themes) if (t.MilestoneReward == itemId) found.Add(UiText.Get("abilities/found-clearing", ("name", t.Name)));
            if (C.TryItem(itemId)?.SoldByVendor == true) found.Add(UiText.Get("abilities/found-merchant"));
            var tables = new HashSet<string>(C.DropTables.Values.Where(t => t.Entries.Any(e => e.Item == itemId)).Select(t => t.Id), StringComparer.OrdinalIgnoreCase);
            var foes = C.Classes.Values.Where(d => d.Team == Team.Enemy && d.DropTable != null && tables.Contains(d.DropTable))
                .Select(d => d.Name).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
            if (foes.Count > 0) found.Add(foes.Count > 3 ? UiText.Get("abilities/found-drops-more", ("foes", string.Join(", ", foes.Take(3))), ("n", foes.Count - 3)) : UiText.Get("abilities/found-drops", ("foes", string.Join(", ", foes))));
            foreach (var chest in C.Items.Values.Where(i => i.Type == ItemType.Chest && i.OpensTable != null && tables.Contains(i.OpensTable)).OrderBy(i => i.Id, StringComparer.Ordinal))
                found.Add(UiText.Get("abilities/found-chest", ("name", chest.Name)));
            return found;
        }

        /// <summary>The Locked tab (GG-T388): every skill this hero doesn't know yet that belongs to it — its own kit moves,
        /// the rest of its class list, its home tree and the passives a Tome could teach — each with where it comes from
        /// (the trainer's price, the tree node and its points, the Tome and where that Tome is found).</summary>
        private void Locked(HeroSave h, VisualElement list)
        {
            var locked = LockedSkills(h);
            Ui.Para(UiText.Get("abilities/locked-hint"), list, "dim");
            if (locked.Count == 0) Ui.Empty(UiText.Get("abilities/nothing-left"), list);
            foreach (var l in locked)
            {
                var ab = l.Ability;
                var row = Ui.MenuRow(ab.Name, l.Kit ? UiText.Get("abilities/own-kit") : AbilitySources.IsHeroUsable(ab) ? KindLabel(ab) : UiText.Get("abilities/passive"), null, list);
                row.KindIcon(RowKind.Ability, Art.AbilityIcon(ab));
                row.name = "locked-" + ab.Id;
                if (l.Kit) row.Q<Label>("value")?.AddToClassList("gold");
                InspectCard.Attach(row, b => InspectCard.Ability(b, ab, wearer: C.TryClass(h.ClassId)), tap: true); // GG-T450: a read-only row reads on a tap
                foreach (var src in l.Sources) Ui.Note("· " + src, list, null);
                Describe(ab, list);
            }
        }

        /// <summary>The Passives tab (GG-T301, §25.6.4): learned passives (Tomes, skill-tree grants) with an On/Off switch,
        /// at most <see cref="PassiveLoadout.Slots"/> on; the class kit's innate ones, always on; and any Tome in the bag
        /// this hero could read.</summary>
        private void Passives(HeroSave h, VisualElement list)
        {
            var learned = PassiveLoadout.Learned(C, h);
            var on = PassiveLoadout.Active(C, h);
            int slots = PassiveLoadout.Slots(h), next = PassiveLoadout.NextSlotLevel(h);
            var head = Ui.Section((next > 0 ? UiText.Get("abilities/passives-on-next", ("n", on.Count), ("max", slots), ("level", next)) : UiText.Get("abilities/passives-on", ("n", on.Count), ("max", slots))), list);
            head.name = "passive-slots";
            Ui.Para(UiText.Get("abilities/passives-hint"), list, "dim");
            if (learned.Count == 0) Ui.Empty(UiText.Get("abilities/no-passives"), list);
            foreach (var a in learned)
            {
                var ab = a;
                bool active = on.Contains(a.Id);
                var row = Ui.MenuRow(a.Name, UiText.Get(active ? "abilities/on" : "abilities/off"), () => Done(PassiveLoadout.Toggle(C, h, ab.Id)), list);
                row.KindIcon(RowKind.Ability, Art.AbilityIcon(a));
                row.name = "passive-" + a.Id;
                row.Q<Label>("value").AddToClassList(active ? "good" : "dim");
                InspectCard.Attach(row, b => InspectCard.Ability(b, ab, wearer: C.TryClass(h.ClassId)));
                Sentence(a, list);
            }
            var innate = PassiveLoadout.Innate(C, h);
            if (innate.Count > 0)
            {
                Ui.Section(UiText.Get("abilities/class-passives"), list);
                foreach (var a in innate)
                {
                    var ab = a;
                    var row = Ui.MenuRow(a.Name, UiText.Get("abilities/innate"), null, list);
                    row.KindIcon(RowKind.Ability, Art.AbilityIcon(a));
                    InspectCard.Attach(row, b => InspectCard.Ability(b, ab, wearer: C.TryClass(h.ClassId)), tap: true); // GG-T450
                    Sentence(a, list);
                }
            }
            var tomes = S.Inventory.Where(kv => kv.Value > 0).Select(kv => C.TryItem(kv.Key))
                .Where(i => i != null && i.Type == ItemType.Tome && Tomes.WhyNot(C, S, i.Id, h.ClassId) == null).ToList();
            if (tomes.Count > 0) Ui.Section(UiText.Get("abilities/tomes"), list);
            foreach (var t in tomes)
            {
                var tome = t;
                var row = ItemUi.Row(t, UiText.Get("abilities/read"), () =>
                {
                    var r = Tomes.Teach(C, S, tome.Id, h.ClassId);
                    Ui.Voice(r, "battle.powerup", 2.4f);
                    Refresh();
                }, list);
                row.name = "read-" + t.Id;
                TomeUi.Preview(list, t);
            }
        }

        private void Sentence(AbilityDef a, VisualElement list) => GlossaryText.Create(TriggerText.Describe(C, a), "kit-text dim", list).AddToClassList("kit-note"); // on the box, not each word

        private void Describe(AbilityDef a, VisualElement list) => GlossaryText.Create(a.Description ?? "", "kit-text dim", list).AddToClassList("kit-note"); // on the box, not each word

        /// <summary>The hold-to-read card for a bar entry: an ability or a battle item.</summary>
        private bool InspectEntry(VisualElement body, string entry)
        {
            if (entry == null) return false;
            if (entry.StartsWith("item:"))
                return InspectCard.Item(body, C.TryItem(entry.Substring(5)));
            return InspectCard.Ability(body, C.TryAbility(entry));
        }

        private static string KindLabel(AbilityDef a) => a.Kind == AbilityKind.Skill ? (a.CooldownTurns > 0 ? UiText.Get("abilities/skill-cd", ("n", a.CooldownTurns)) : UiText.Get("hud/skill")) : a.CastTime > 0 ? UiText.Get("abilities/cast-secs", ("secs", FormattableString.Invariant($"{a.CastTime:0.#}"))) : UiText.Get("hud/instant");

        private string EntryName(string entry)
        {
            if (entry == null) return null;
            if (entry.StartsWith("item:")) { var it = C.TryItem(entry.Substring(5)); return it == null ? null : $"{it.Name} {ItemUi.Slotted(it, S)}"; }  // GG-T711: one line, shrunk to fit the bar cell by TextFit; it wraps (GG-T701) only below the type floor
            return C.TryAbility(entry)?.Name;
        }

        private Texture2D EntryIcon(string entry)
        {
            if (entry == null) return null;
            if (entry.StartsWith("item:")) return Art.ItemIcon(entry.Substring(5));
            return Art.AbilityIcon(C.TryAbility(entry));
        }
    }
}
