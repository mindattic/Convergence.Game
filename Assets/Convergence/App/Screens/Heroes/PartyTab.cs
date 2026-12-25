using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>The Hero screen's Party tab (§25.5, GG-T435): the active party first, then the reserve, then the party's
    /// cohesion pairs (GG-T1970). Every hero is a card; tap to select it, tap again to swap it in or out.</summary>
    internal sealed class PartyTab : HeroTab
    {
        public override string Id => "party";

        public override void BuildBody(VisualElement body)
        {
            var list = Ui.ListPanel(body, UiText.Get("party/active", ("n", S.Party.Count), ("max", Progression.MaxPartySize)), out var scroll, "party-list");
            Ui.TopAligned(scroll); // GG-T2417: cards from the top at their own pitch, never capped into the next card
            linked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // GG-T3267 (epic GG-T3238 decision 16): what the active party lends, summed ("Cheer! x1, Whetstone x2"); the tab
            // rebuilds on every swap, so the line follows the party.
            PassiveChips.PartyRow(C, S.Party.Select(C.TryClass).Where(d => d != null), list, "party-passives");
            foreach (var h in S.Party.Select(S.Hero).Where(h => h != null)) HeroCard(list, h, true);
            var reserve = S.Roster.Where(h => !S.Party.Contains(h.ClassId)).OrderBy(h => h.ClassId).ToList();
            if (reserve.Count > 0)
            {
                Ui.Section(UiText.Get("party/reserve"), list).name = "party-reserve";
                foreach (var h in reserve) HeroCard(list, h, false);
            }
            BondsUi.PairLines(C, S, list);
            Unmet(list);
        }

        /// <summary>GG-T2715: how many rumours the tab lists; the Codex holds the rest.</summary>
        private const int RumoursShown = 5;

        /// <summary>GG-T2715: the heroes still to find: the nearest rumours, each a silhouette that opens its card, then a way to
        /// the Codex, where every one of them is.</summary>
        private void Unmet(VisualElement list)
        {
            var unmet = HeroRumours.Unmet(C, S);
            if (unmet.Count == 0) return;
            Ui.Section(UiText.Get("rumour/section"), list).name = "party-unmet";
            foreach (var r in unmet.Take(RumoursShown))
            {
                var row = Ui.MenuRow(r.Line, "", () => HeroRumourCard.Open(r), list);
                row.name = "unmet-" + r.ClassId;
                HeroRumourCard.Silhouette(row.KindIcon(RowKind.Hero, r.ClassId));
            }
            if (unmet.Count <= RumoursShown) return;
            var all = Ui.MenuRow(UiText.Get("rumour/all"), Ui.Count(unmet.Count), () => App.Router.Push(new CodexScreen(CodexKinds.Character)), list);
            all.name = "unmet-all";
            all.KindIcon(RowKind.Codex);
        }

        /// <summary>Glossary terms already linked on this build of the tab (GG-T2417): each card links its first new term
        /// only, so the descriptions don't read as a wall of links.</summary>
        private HashSet<string> linked;

        private void HeroCard(VisualElement list, HeroSave h, bool active)
        {
            var u = Progression.Preview(C, h);
            var card = Ui.Card(list, h.ClassId, null, out var col);
            CosmeticLooks.DressEquippedFrame(card.Q(className: "thumb")); // GG-T1458
            var nameRow = Ui.El("row", col);
            HeroNameUi.Fit(Ui.Name(HeroNames.Short(C, S, h.ClassId), nameRow), h, row: true);
            Ui.RoleBadge(Ui.RoleOf(h, C.Class(h.ClassId)), nameRow, acts: true); // the card toggles party membership (GG-T2789)
            MercenaryCamp.Tag(S, h.ClassId, nameRow);
            var facts = Ui.El("row", col);
            facts.name = "party-facts";
            var lv = RowIcon.Line("stat-level", facts);
            Ui.Caption(UiText.Get("common/level", ("n", u.Level)), lv);
            Ui.Margin(lv, right: Space.S24);
            var hpLine = RowIcon.Line("stat-hp", facts);
            Ui.Caption(UiText.Get("party/hp", ("n", u.MaxHp)), hpLine);
            TrueWoundUi.Pip(hpLine, C, h, u.MaxHp); // GG-T2748 (§34.7): the wound pip, its own tap (not the card's)
            GlossaryText.Create(Glossary.LimitTerms(C.Class(h.ClassId).Card, linked), "kit-text dim", col);
            if (active) PartyBoards.Row(C, S, h, col); // GG-T1891: the bar, in place of the mini boards
            card.AddToClassList("card-tap");
            Ui.Tappable(card, () => Done(Party.Toggle(C, S, h.ClassId)), "ui.confirm", confirmTap: true);
            // GG-T3817: the hero's own page, the way to a reserve's gear and abilities. Its tap isn't the card's.
            string id = h.ClassId;
            var open = RowIcon.IconButton(UiText.Get("common/open"), RowKind.Enter, () => App.Router.Push(new HeroPage(id)), "btn--small", card);
            open.name = "party-open-" + id;
            open.style.flexShrink = 0;
            open.style.alignSelf = Align.Center;
            Ui.Margin(open, left: Space.S24);
            open.RegisterCallback<ClickEvent>(e => e.StopPropagation());
        }
    }
}
