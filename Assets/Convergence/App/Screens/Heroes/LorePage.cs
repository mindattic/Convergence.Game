using Convergence.Core.Rules;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>Heroes, a hero, Status, Lore (GG-T1826, GG-T3820): what the hero's class does (its role, support and the passives it
    /// lends), then its description and lore. The Bestiary has these too, the battle doesn't.</summary>
    public sealed class LorePage : StatusPage
    {
        public LorePage(string heroId) : base(heroId) { }

        public override string Id => "hero-lore";
        protected override string PageName => UiText.Get("hero/lore");

        protected override void BuildPage(HeroSave h, VisualElement list)
        {
            var def = C.Class(h.ClassId);
            Ui.Para(Ui.RoleBlurb(Ui.RoleOf(h, def)), list, "dim");
            GlossaryText.Create(SupportText.Describe(C, def.Support), "kit-text gold", list).name = "hero-support"; // GG-T298
            PassiveChips.Row(C, def, list, "hero-passives"); // GG-T3266: what it lends a pincer attacker, chips with tap-tips
            if (!string.IsNullOrEmpty(def.Description)) Gap(GlossaryText.Create(def.Description, "kit-text", list)).name = "status-description";
            if (!string.IsNullOrEmpty(def.Lore) && def.Lore != def.Description) Gap(GlossaryText.Create(def.Lore, "kit-text dim", list)).name = "status-lore";
        }

        private static VisualElement Gap(VisualElement e)
        {
            Ui.Margin(e, top: Space.S24);
            return e;
        }
    }
}
