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
    /// <summary>The Party page (§25.5, GG-T435, GG-T3820): the active party first, then the reserve, then rows to the party's cohesion
    /// pairs and the heroes still to find. A tap on a hero's card opens that hero's page; the card's button swaps it in or out.</summary>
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
            // GG-T3820: the pair lines and the rumours took the screen from the roster, so each is a page.
            int pairs = BondsUi.Pairs(S).Count, unmet = HeroRumours.Unmet(C, S).Count;
            if (pairs > 0) Row(list, "party-cohesion", RowKind.Hero, UiText.Get("bonds/cohesion"), pairs, () => new CohesionPage());
            if (unmet > 0) Row(list, "party-rumours", RowKind.Codex, UiText.Get("rumour/section"), unmet, () => new RumoursPage());
        }

        private static void Row(VisualElement list, string name, RowKind icon, string label, int count, Func<GameScreen> page)
        {
            var row = Ui.MenuRow(label, Ui.Count(count), () => App.Router.Push(page()), list);
            row.name = name;
            row.KindIcon(icon);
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
            Ui.RoleBadge(Ui.RoleOf(h, C.Class(h.ClassId)), nameRow, acts: true); // the card opens the hero (GG-T2789)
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
            string id = h.ClassId;
            card.name = "party-hero-" + id;
            Ui.Tappable(card, () => App.Router.PushOrReturn(new HeroPage(id)), "ui.select"); // GG-T3820: the way to a reserve's gear and abilities
            // The swap's tap isn't the card's.
            var swap = RowIcon.IconButton(UiText.Get(active ? "hero/page/swap-out" : "hero/page/swap-in"), RowKind.Sync,
                () => { if (!App.Router.Busy) Done(Party.Toggle(C, S, id), cue: "ui.confirm"); }, "btn--small", card);
            swap.name = "party-swap-" + id;
            swap.style.flexShrink = 0;
            swap.style.alignSelf = Align.Center;
            Ui.Margin(swap, left: Space.S24);
            swap.RegisterCallback<ClickEvent>(e => e.StopPropagation());
        }
    }
}
