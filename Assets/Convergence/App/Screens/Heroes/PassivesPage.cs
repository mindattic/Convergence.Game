using System.Linq;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>Heroes, a hero, Abilities, Passives (GG-T301, §25.6.4, GG-T3819): learned passives (Tomes) with an On/Off switch, at
    /// most <see cref="PassiveLoadout.Slots"/> on; the class kit's innate ones, always on; and any Tome in the bag this hero could
    /// read.</summary>
    public sealed class PassivesPage : AbilityPage
    {
        public PassivesPage(string heroId) : base(heroId) { }

        public override string Id => "ability-passives";
        protected override string PageName => UiText.Get("abilities/tab/passives");

        protected override void BuildPage(HeroSave h, VisualElement body)
        {
            var list = Ui.List(Ui.Panel(body, fill: true)).contentContainer;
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
                var row = Ui.MenuRow(a.Name, UiText.Get(active ? "abilities/on" : "abilities/off"), () => { if (!App.Router.Busy) Done(PassiveLoadout.Toggle(C, h, ab.Id)); }, list);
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
                    var row = Ui.MenuRow(a.Name, TriggerText.KindLabel(C, a) ?? UiText.Get("abilities/innate"), null, list);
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
                    if (App.Router.Busy) return;
                    var r = Tomes.Teach(C, S, tome.Id, h.ClassId);
                    Ui.Voice(r, "battle.powerup", 2.4f);
                    Refresh();
                }, list);
                row.name = "read-" + t.Id;
                TomeUi.Preview(list, t);
            }
        }
    }
}
