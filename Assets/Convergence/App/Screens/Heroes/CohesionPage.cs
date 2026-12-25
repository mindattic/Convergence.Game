using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>Heroes, Party, Cohesion (GG-T1970, GG-T3820): a line per party pair with a bond, strongest first.</summary>
    public sealed class CohesionPage : HeroTrailPage
    {
        public override string Id => "party-cohesion";
        protected override string PageName => UiText.Get("bonds/cohesion");
        protected override IEnumerable<Crumb> Above => new[] { RootCrumb, PartyCrumb };

        protected override void BuildPage(VisualElement body)
        {
            var list = Ui.ListPanel(body, null, "party-pairs");
            var pairs = BondsUi.Pairs(S);
            if (pairs.Count == 0) Ui.Empty(UiText.Get("bonds/none"), list);
            else BondsUi.PairLines(C, S, pairs, list);
        }
    }
}
