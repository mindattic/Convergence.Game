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
    public sealed class CrucibleScreen : HubPage
    {
        public override string Id => "crucible";
        protected override string Title => UiText.Get("camp/tile/crucible");
        protected override string Backdrop => HubScreen.ThemeFor(C, S);

        protected override void BuildBody(VisualElement body)
        {
            // GG-T454 (the menu kit): the rules and the record in one scrolling list, the team under it, and the primary action
            // in the footer at the bottom of the screen, where the thumb is (POL-C4); nothing can push Enter off a phone (GG-T439).
            var list = Ui.ListPanel(body, UiText.Get("crucible/title"), "crucible-intro");
            Ui.Para(UiText.Get("crucible/intro"), list);
            int start = Crucible.PartyLevel(S);
            Ui.Field(UiText.Get("crucible/first-wave"), UiText.Get("crucible/first-wave-value", ("lv", start), ("step", Crucible.LevelStep)), list);
            Ui.Field(UiText.Get("crucible/horde"), UiText.Get("crucible/horde-value", ("first", Crucible.FirstWaveEnemies), ("max", Crucible.MaxWaveEnemies), ("wave", BattleConfig.CrucibleFirstEliteWave + 1)), list);
            Ui.Field(UiText.Get("crucible/pay"), UiText.Get("crucible/pay-value", ("gold", Ui.Gold(Crucible.WaveGold(0))), ("n", BattleConfig.CrucibleWaveGoldPerWave)), list, "gold");
            var fams = Crucible.Families(C, S);
            Ui.Field(UiText.Get("crucible/foes"), UiText.Get(fams.Count == 1 ? "crucible/families-one" : "crucible/families", ("n", fams.Count)), list);
            if (fams.Count > 0)
            {
                var names = Ui.Para(string.Join(", ", fams.Select(f => f[0].Name)), list, "dim");
                names.style.display = DisplayStyle.None;
                Button toggle = null;
                toggle = Ui.Button(UiText.Get("crucible/show-names"), () =>
                {
                    bool show = names.style.display == DisplayStyle.None;
                    names.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                    toggle.text = show ? UiText.Get("crucible/hide-names") : UiText.Get("crucible/show-names");
                }, "btn--small", list);
                toggle.name = "crucible-foes-toggle";
                toggle.style.flexGrow = 0f; // the list stretches its rows; a small button stays small
                toggle.style.alignSelf = Align.FlexStart;
            }
            var rec = Ui.El("col", list);
            rec.name = "crucible-record";
            Ui.Section(UiText.Get("crucible/record"), rec);
            bool ran = S.Crucible.Runs > 0;
            var mode = TurnModeSetting.Resolve(S, App.Settings); // GG-T945: the record of the mode the next run plays
            Ui.Field(UiText.Get("crucible/best"), ran ? UiText.Get("crucible/best-value", ("n", S.Crucible.BestFor(mode)), ("gold", Ui.Gold(S.Crucible.BestGoldFor(mode)))) : UiText.Get("crucible/none-yet"), rec, "gold");
            Ui.Field(UiText.Get("crucible/runs"), ran ? UiText.Get("crucible/runs-value", ("n", S.Crucible.Runs), ("waves", S.Crucible.TotalWaves)) : "0", rec);

            // GG-T430: you pick one team before the run (the active party, up to the party-size cap) and it fights
            // every wave; "Change team" swaps it on the Party page and comes straight back here.
            var team = Ui.Panel(body, UiText.Get("crucible/team", ("n", S.Party.Count), ("max", Progression.MaxPartySize)), false, "crucible-team");
            // GG-T658: the faces share the row evenly (each cell grows from the avatar's width), with the edge equal to
            // the gap (row padding + cell margins = 24 each), instead of piling up at the left edge (POL-C8).
            var faces = Ui.El("row", team);
            faces.style.flexWrap = Wrap.Wrap;
            faces.style.paddingLeft = faces.style.paddingRight = Space.TargetHalfGap;
            foreach (var id in S.Party)
            {
                var h = S.Hero(id);
                if (h == null) continue;
                var cell = Ui.El("col", faces);
                cell.style.alignItems = Align.Center;
                cell.style.flexGrow = 1; cell.style.flexShrink = 0; cell.style.flexBasis = Kit.Avatar;
                Ui.Margin(cell, left: Space.TargetHalfGap, right: Space.TargetHalfGap);
                Ui.Thumb(id, cell, Kit.Avatar).style.marginRight = Space.S0;
                Ui.Caption(UiText.Get("hud/level", ("level", Progression.Level(h))), cell);
            }
            RowIcon.IconButton(UiText.Get("crucible/change-team"), RowKind.Hero, () => App.Router.Push(new PartyScreen()), "btn--small", Ui.Actions(team)).name = "crucible-team-change"; // GG-T750

            bool can = Crucible.CanLaunch(C, S, out var why);
            var foot = Ui.Footer(body, "crucible-footer");
            var costCol = Ui.El("col grow", foot);
            if (!can) Ui.Para(why, costCol, "bad");
            if (!RestedPool.Exempt(S)) Ui.Caption(UiText.Get("crucible/cost", ("n", RestedPool.LaunchCost), ("max", RestedPool.Max), ("min", (int)RestedPool.RegenEvery.TotalMinutes)), costCol, "dim");
            var enter = RowIcon.IconButton(UiText.Get("crucible/enter"), RowKind.Enter, () => CrucibleLauncher.Launch(false), "btn--primary", foot);
            enter.name = "crucible-enter";
            Ui.SetEnabled(enter, can);
        }
    }
}
