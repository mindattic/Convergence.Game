using System;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    // The Inn's Respec (§25.6.3, GG-T53), on the skill board since the talent trees retired (GG-T1081, GG-T1088).

    /// <summary>The Inn's Respec: every hero with skill board nodes bought past its Start path, its price (scaling with
    /// level), and a confirm that refunds those nodes as skill points (<see cref="SkillHexProgress.Respec"/>).</summary>
    public sealed class RespecScreen : HubPage
    {
        public override string Id => "respec";
        protected override string Title => UiText.Get("respec/title");
        protected override string Npc => CampNpcs.Innkeeper;

        protected override void BuildBody(VisualElement body)
        {
            var list = Ui.ListPanel(body, UiText.Get("respec/heroes"), "respec-list");
            Ui.Para(UiText.Get("respec/intro", ("base", Ui.Gold(SkillHexProgress.RespecBaseGold)), ("per", Ui.Gold(SkillHexProgress.RespecGoldPerLevel))), list, "dim");
            string closed = SkillHexProgress.RespecClosed(C, S);
            if (closed != null) Ui.Para(closed, list, "bad");
            foreach (var h in S.Roster.OrderByDescending(x => S.Party.Contains(x.ClassId)).ThenBy(x => x.ClassId))
            {
                var hero = h;
                int nodes = SkillHexProgress.Refundable(C, hero).Count;
                int owned = HeroBoard.Owned(C, hero).Count;
                int refund = SkillHexProgress.RefundPoints(C, hero);
                int cost = SkillHexProgress.RespecCost(hero);
                string name = C.TryClass(hero.ClassId)?.Name ?? hero.ClassId;
                string value = nodes == 0 ? UiText.Get(owned == 1 ? "respec/owns-none-one" : "respec/owns-none", ("n", owned))
                    : UiText.Get("respec/value", ("sp", refund), ("gold", Ui.Gold(cost)));
                bool ok = closed == null && nodes > 0 && S.Gold >= cost;
                // GG-T698: a card (portrait, name, level, status and the class blurb) rather than a bare menu row.
                var card = Ui.Card(list, hero.ClassId, null, out var col, "respec-" + hero.ClassId);
                var title = Ui.Name(UiText.Get("respec/hero", ("name", name), ("level", Progression.Level(hero))), col);
                var status = Ui.Caption(value, nodes > 0 ? RowIcon.Line("cur-skill-points", col) : col);
                GlossaryText.Create(C.TryClass(hero.ClassId)?.Card ?? "", "kit-text dim", col);
                card.AddToClassList("card-tap");
                card.AddToClassList("card--fill");
                if (!ok) title.style.opacity = status.style.opacity = Dim.Row; // GG-T1862: the blurb keeps full colour (4.5:1)
                Ui.Tappable(card, () =>
                {
                    if (!ok) { GameApp.I?.Audio?.Sfx("ui.error"); return; }
                    Ask(C, hero,
                        UiText.Get("respec/ask", ("gold", Ui.Gold(cost)), ("name", name),
                            ("nodes", UiText.Get(nodes == 1 ? "respec/nodes-one" : "respec/nodes", ("n", nodes))),
                            ("points", UiText.Get(refund == 1 ? "respec/points-one" : "respec/points", ("n", refund)))),
                        r => Done(r), () => SkillHexProgress.Respec(C, S, hero), () => SkillHexProgress.Respec(C, S, hero, true));
                }, "ui.select");
            }
        }

        /// <summary>
        /// GG-T566 (owner: "warn and ask user"): the respec confirm. When the respec would forget a proficiency the hero's
        /// equipped weapon/armor needs, the question lists those pieces and the yes is "Unequip and respec" (they go to the
        /// bag); Cancel leaves everything as it was. Otherwise it is the plain "Pay" confirm.
        /// </summary>
        public static void Ask(ContentDb c, HeroSave hero, string question, Action<Result> done, Func<Result> respec, Func<Result> respecUnequipping)
        {
            var lost = SkillHexProgress.GearLostOnRespec(c, hero);
            if (lost.Count == 0) { Confirm.Show(question, UiText.Get("respec/pay"), () => done(respec())); return; }
            string items = string.Join(", ", lost.Select(g => c.TryItem(g.ItemId)?.Name ?? g.ItemId));
            Confirm.Show(UiText.Get("respec/gear-lost", ("question", question), ("items", items)),
                UiText.Get("respec/unequip-and-respec"), () => done(respecUnequipping()));
        }
    }
}
