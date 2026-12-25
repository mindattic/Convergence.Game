using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>Heroes, a hero, Status, Proficiencies (GG-T3820): the gear proficiencies the hero has learned.</summary>
    public sealed class ProficienciesPage : StatusPage
    {
        public ProficienciesPage(string heroId) : base(heroId) { }

        public override string Id => "hero-proficiencies";
        protected override string PageName => UiText.Get("hero/proficiencies");

        protected override void BuildPage(HeroSave h, VisualElement list)
        {
            var known = Progression.KnownProficiencies(C, h);
            if (known.Count == 0) Ui.Empty(UiText.Get("hero/no-profs"), list);
            foreach (var p in known) Ui.Para(p, RowIcon.Line("chrome-cleared", list), "good");
        }
    }
}
