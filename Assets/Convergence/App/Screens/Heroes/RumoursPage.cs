using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>Heroes, Party, Heroes to find (GG-T2715, GG-T3820): the nearest rumours of unmet heroes, each a silhouette that opens
    /// its card, then a way to the Codex, where every one of them is.</summary>
    public sealed class RumoursPage : HeroTrailPage
    {
        /// <summary>How many rumours the page lists; the Codex holds the rest.</summary>
        private const int Shown = 5;

        public override string Id => "party-rumours";
        public override bool HoldsScreenArt => true;
        protected override string PageName => UiText.Get("rumour/section");
        protected override IEnumerable<Crumb> Above => new[] { RootCrumb, PartyCrumb };

        protected override void BuildPage(VisualElement body)
        {
            var list = Ui.ListPanel(body, null, "party-unmet");
            var unmet = HeroRumours.Unmet(C, S);
            if (unmet.Count == 0) Ui.Empty(UiText.Get("common/empty"), list);
            foreach (var r in unmet.Take(Shown))
            {
                var row = Ui.MenuRow(r.Line, "", () => HeroRumourCard.Open(r), list);
                row.name = "unmet-" + r.ClassId;
                row.Q<Label>(className: "menu-label").AddToClassList("menu-label--sentence"); // GG-T3851: a rumour is a sentence beside a face, two lines tall
                HeroRumourCard.Silhouette(row.KindIcon(RowKind.Hero, r.ClassId));
            }
            if (unmet.Count <= Shown) return;
            var all = Ui.MenuRow(UiText.Get("rumour/all"), Ui.Count(unmet.Count), () => App.Router.Push(new CodexScreen(CodexKinds.Character)), list);
            all.name = "unmet-all";
            all.KindIcon(RowKind.Codex);
        }
    }
}
