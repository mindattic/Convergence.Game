using System.Collections.Generic;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>A page under a hero's Status page (GG-T3820): Bonds, Armor Sets, Proficiencies and Lore, one read each.</summary>
    public abstract class StatusPage : HeroTrailPage
    {
        protected StatusPage(string heroId) { HeroId = heroId; }

        protected sealed override IEnumerable<Crumb> Above => new[] { RootCrumb, HeroCrumb, StatusCrumb };
        protected sealed override void Arrive() => HeroId = Hero?.ClassId;
        protected sealed override void BuildPage(VisualElement body) { if (Hero != null) BuildPage(Hero, Ui.ListPanel(body, null, Id + "-list")); }
        protected abstract void BuildPage(HeroSave h, VisualElement list);
    }
}
