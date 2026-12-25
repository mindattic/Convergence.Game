using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>Heroes, a hero, Status, Armor Sets (GG-T182, GG-T3820): every set this hero wears a piece of, each bonus tier lit once
    /// reached.</summary>
    public sealed class ArmorSetsPage : StatusPage
    {
        public ArmorSetsPage(string heroId) : base(heroId) { }

        public override string Id => "hero-armor-sets";
        protected override string PageName => UiText.Get("hero/armor-sets");

        protected override void BuildPage(HeroSave h, VisualElement list)
        {
            var worn = Equipment.WornSets(C, h);
            if (worn.Count == 0) { Ui.Empty(UiText.Get("hero/no-sets"), list); return; }
            foreach (var p in worn)
            {
                var set = Ui.El("col", list);
                Ui.Margin(set, bottom: Space.S24);
                ItemUi.SetLines(set, p, p.Worn);
            }
        }
    }
}
