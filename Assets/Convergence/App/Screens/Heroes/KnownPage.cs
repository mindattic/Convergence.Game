using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>Heroes, a hero, Abilities, Known (GG-T3819): the hero's own abilities and any other it can fire, each going into the
    /// picked bar slot.</summary>
    public sealed class KnownPage : BarPickPage
    {
        public KnownPage(string heroId, int slot) : base(heroId, slot) { }

        public override string Id => "ability-known";
        protected override string PageName => UiText.Get("abilities/tab/known");

        protected override void Picks(HeroSave h, VisualElement list)
        {
            // GG-T3521: the hero's four roster abilities in unlock order, a locked one with the level it comes at; then any
            // other ability it owns and can fire (GG-T1043: a Tome's). Passives work from the Passives page, not a slot.
            var def = C.TryClass(h.ClassId);
            var roster = h.Domesticated ? new List<string>() : Progression.RosterActives(C, def);
            if (roster.Count > 0)
                Ui.Section(UiText.Get("abilities/roster-head", ("levels", string.Join(", ", roster.Select(id => Progression.UnlockLevel(C, def, id))))), list).name = "abilities-roster";
            foreach (var id in roster)
            {
                var a = C.TryAbility(id);
                if (a == null) continue;
                if (!h.Known.Contains(a.Id)) { LockedActive(a, Progression.UnlockLevel(C, def, a.Id), list); continue; }
                KnownRow(h, a, list);
            }
            var others = h.Known.Where(id => !roster.Contains(id)).Select(C.TryAbility).Where(a => a != null && AbilitySources.IsHeroUsable(a)).ToList();
            if (others.Count > 0 && roster.Count > 0) Ui.Section(UiText.Get("abilities/other-head"), list);
            foreach (var a in others) KnownRow(h, a, list);
        }

        private void KnownRow(HeroSave h, AbilityDef a, VisualElement list)
        {
            var row = Ui.MenuRow(a.Name, KindLabel(a), () => Put(a.Id), list, null, SlotOpen);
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
    }
}
