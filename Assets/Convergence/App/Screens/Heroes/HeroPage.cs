using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>One hero's page (GG-T3817): Equipment, Abilities and Status, each with what it holds now, a row that swaps the hero in
    /// or out of the party, and the loadout profiles (GG-T3397). The rows keep the old tabs' names, which the camp lessons aim at.</summary>
    public sealed class HeroPage : HeroTrailPage
    {
        public HeroPage(string heroId) { HeroId = heroId; }

        public override string Id => "hero";
        public override bool HoldsScreenArt => true;
        protected override string PageName => HeroNames.Short(C, S, Hero?.ClassId);
        protected override IEnumerable<Crumb> Above => new[] { RootCrumb };

        protected override void Arrive() => HeroId = Hero?.ClassId;

        protected override void BuildPage(VisualElement body)
        {
            var h = Hero;
            if (h == null) return;
            string id = h.ClassId;
            HeroCard(C, S, h, Ui.Panel(body, name: "hero-card"), null);

            var rows = Ui.ListPanel(body, null, "hero-rows");
            var slots = Equipment.AllSlots.ToList();
            Row(rows, "tab-equip", RowKind.Item, UiText.Get("hero/page/equipment"),
                UiText.Get("hero/page/worn", ("n", slots.Count(x => Equipment.Equipped(h, x) != null)), ("max", slots.Count)), () => new EquipScreen(id));
            int open = Math.Min(Progression.UnlockedSlots(S), Progression.MaxBarSlots);
            Row(rows, "tab-abilities", RowKind.Ability, UiText.Get("hero/page/abilities"),
                UiText.Get("hero/page/bar", ("n", h.Bar.Take(open).Count(x => x != null)), ("max", open)), () => new AbilitiesScreen(id, guide: false));
            Row(rows, "tab-status", RowKind.Hero, UiText.Get("hero/page/status"),
                UiText.Get("hero/next-xp", ("n", XpLeft(h))), () => new StatusScreen(id));
            bool active = S.Party.Contains(id);
            var party = Ui.MenuRow(UiText.Get(active ? "hero/page/swap-out" : "hero/page/swap-in"), UiText.Get(active ? "hero/page/in-party" : "party/reserve"),
                () => Done(Party.Toggle(C, S, id), cue: "ui.confirm"), rows);
            party.name = "hero-party";
            party.KindIcon(RowKind.Sync);

            // GG-T3397: not over the guided first skill, and a tamed monster has no profiles.
            if (!h.Domesticated && !Training.Step(S)) ProfilePicker.Row(C, S, h, body, Refresh);
        }

        private static int XpLeft(HeroSave h)
        {
            var (level, into) = Convergence.Core.Rules.Formulas.LevelFromTotalXp(h.TotalXp);
            return (int)(Convergence.Core.Rules.Formulas.XpToNext(level) - into);
        }

        private static void Row(VisualElement rows, string name, RowKind icon, string label, string value, Func<GameScreen> page)
        {
            var row = Ui.MenuRow(label, value, () => App.Router.Push(page()), rows);
            row.name = name;
            row.KindIcon(icon);
        }
    }
}
