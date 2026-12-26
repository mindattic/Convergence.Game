using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>Heroes, a hero, Abilities, Locked (GG-T388, GG-T3819): every skill that belongs to this hero and that it doesn't know
    /// yet (its own kit moves, the rest of its class list and what a Tome could teach), each with where it comes from. Read-only.</summary>
    public sealed class LockedPage : AbilityPage
    {
        public LockedPage(string heroId) : base(heroId) { }

        public override string Id => "ability-locked";
        protected override string PageName => UiText.Get("abilities/locked");

        protected override void BuildPage(HeroSave h, VisualElement body)
        {
            var list = Ui.List(Ui.Panel(body, fill: true)).contentContainer;
            var locked = LockedSkills(h);
            Ui.Para(UiText.Get("abilities/locked-hint"), list, "dim");
            if (locked.Count == 0) Ui.Empty(UiText.Get("abilities/nothing-left"), list);
            foreach (var l in locked)
            {
                var ab = l.Ability;
                var row = Ui.MenuRow(ab.Name, l.Kit ? UiText.Get("abilities/own-kit") : AbilitySources.IsHeroUsable(ab) ? KindLabel(ab) : TriggerText.KindLabel(C, ab) ?? UiText.Get("abilities/passive"), null, list);
                row.KindIcon(RowKind.Ability, Art.AbilityIcon(ab));
                row.name = "locked-" + ab.Id;
                if (l.Kit) row.Q<Label>("value")?.AddToClassList("gold");
                InspectCard.Attach(row, b => InspectCard.Ability(b, ab, wearer: C.TryClass(h.ClassId)), tap: true); // GG-T450: a read-only row reads on a tap
                foreach (var src in l.Sources) Ui.Note("· " + src, list, null);
                Describe(ab, list);
            }
        }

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
                found.Add(UiText.Get("AEIOU".IndexOf(chest.Name[0]) >= 0 ? "abilities/found-chest-an" : "abilities/found-chest", ("name", chest.Name)));
            return found;
        }
    }
}
