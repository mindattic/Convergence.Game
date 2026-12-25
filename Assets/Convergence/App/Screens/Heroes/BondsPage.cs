using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>Heroes, a hero, Status, Bonds (GG-T3820): the Trust meter and the hero's strongest bonds.</summary>
    public sealed class BondsPage : StatusPage
    {
        public BondsPage(string heroId) : base(heroId) { }

        public override string Id => "hero-bonds";
        public override bool HoldsScreenArt => true;
        protected override string PageName => UiText.Get("bonds/bonds");

        protected override void BuildPage(HeroSave h, VisualElement list)
        {
            if (Bonds.HasTrust(S, h.ClassId)) BondsUi.TrustAndBonds(C, S, h.ClassId, list); // GG-T1299
            else Ui.Empty(UiText.Get("bonds/none"), list);
        }
    }
}
