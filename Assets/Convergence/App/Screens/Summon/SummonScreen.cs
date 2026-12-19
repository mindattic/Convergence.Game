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
    public sealed class SummonScreen : HubPage
    {
        public override string Id => "summon";
        protected override string Title => UiText.Get("summon/recruit");
        protected override string Backdrop => "cityruins";

        /// <summary>The open tab: one per open banner (<see cref="Gacha.Open"/>), then Recruit.</summary>
        private int tab;

        /// <summary>The first visit's Tickets (GG-T1604), named under the wallet for as long as the page is open (GG-T2156).</summary>
        private int starterGrant;

        private string StarterLine => UiText.Get("summon/starter", ("tickets", TicketText.Of(starterGrant)));

        /// <summary>The Recruit tab's Summon | Mercenaries switch (GG-T1964), atop both pages; a page not open yet is
        /// locked with its unlock hint.</summary>
        internal static void RecruitTabs(VisualElement body, int active)
        {
            var app = GameApp.I;
            Func<int, string> hint = i => CampUnlocks.StationHint(app.Content, i == 0 ? CampUnlocks.Summon : CampUnlocks.Bounties);
            Ui.Tabs(new[] { UiText.Get("summon/tab/summon"), UiText.Get("camp/tile/mercenaries") }, active, i => { if (i != active) app.Router.Replace(i == 0 ? new SummonScreen() : (GameScreen)new MercenaryScreen()); }, body,
                i => i == 0 ? !CampUnlocks.SummonOpen(app.Save) : !Mercenaries.Open(app.Save), i => app.Toast(hint(i))).name = "recruit-tabs";
        }

        protected override void BuildBody(VisualElement body)
        {
            RecruitTabs(body, 0);
            bool busy = Paywall.Pending(S, PaywallKind.Summon) != null;
            int starter = SummonTickets.Starter(S); // GG-T1604: the first visit's Tickets
            if (starter > 0) { App.Persist(); starterGrant = starter; }
            var banners = Gacha.Open(C, DateTime.UtcNow);
            if (starter > 0 && banners.Count == 0) App.Toast(StarterLine);
            var names = banners.Select(TabName).Append(UiText.Get("summon/recruit")).ToArray();
            if (tab >= names.Length) tab = 0;
            Ui.Tabs(names, tab, i => { tab = i; Refresh(); }, body).name = "summon-tabs";
            if (tab < banners.Count) Banner(body, banners[tab], busy);
            else Recruit(body, busy);
        }

        private string TabName(BannerDef b) => b.Kind == BannerKind.Standard
            ? UiText.Get("summon/standard")
            : string.Join(" & ", b.Featured.Select(id => C.ClassName(id)));

        /// <summary>"3d 4h", "5h 12m", "9m 30s": the time left on a Featured banner.</summary>
        internal static string Left(TimeSpan t) =>
            t.TotalDays >= 1 ? UiText.Get("summon/left/days", ("d", (int)t.TotalDays), ("h", t.Hours))
            : t.TotalHours >= 1 ? UiText.Get("summon/left/hours", ("h", (int)t.TotalHours), ("m", t.Minutes))
            : UiText.Get("summon/left/minutes", ("m", Math.Max(0, t.Minutes)), ("s", Math.Max(0, t.Seconds)));

        /// <summary>A banner's tab (§25.10.3, GG-T1428): one window filling the column down to the pull row, its spare height
        /// the banner's art (the featured heroes' portraits, or every hero who may answer on Standard), then the odds said
        /// once, the countdown to its close and Rates and History as a pair; under it, pinned to the foot of the column, the
        /// x1 and x<see cref="BannerDef.MultiCount"/> pulls as the standard full-width action row. The balances are the
        /// header's alone (GG-T2418: no second wallet in the body).</summary>
        private void Banner(VisualElement body, BannerDef b, bool busy)
        {
            var w = Ui.Panel(body, b.Name, true, "summon-banner-" + b.Id);
            var stage = BannerArt(w, b);
            var odds = Ui.Name(RatesLine(b, Gacha.Odds(C, S, b)) + ".", w, "gold");
            odds.name = "summon-odds";
            odds.style.whiteSpace = WhiteSpace.NoWrap; // GG-T2813: one line, the shared Marquee scrolls any overflow
            var closes = Gacha.Closes(C, b, DateTime.UtcNow);
            var ends = Ui.Caption(closes is DateTime at ? UiText.Get("summon/ends-in", ("left", Left(at - DateTime.UtcNow))) : UiText.Get("summon/always-open"), w, "gold");
            ends.name = "summon-ends";
            if (closes is DateTime close)
                ends.schedule.Execute(() =>
                {
                    var left = close - DateTime.UtcNow;
                    if (left <= TimeSpan.Zero) { Refresh(); return; }
                    ends.text = UiText.Get("summon/ends-in", ("left", Left(left)));
                }).Every(1000);
            if (b.Kind != BannerKind.Featured) Ui.Para(UiText.Get("summon/echo-note", ("echo", Gacha.EchoName)), w, "dim");
            if (starterGrant > 0) Ui.Para(StarterLine, w, "gold").name = "summon-starter";
            RatesRow(w, b, stage);

            int diamonds = DiamondExchange.Have(S);
            if (!LootBoxPolicy.PaidAllowed) Ui.Para(LootBoxPolicy.OffLine(C), w, "dim").name = "summon-paid-off"; // GG-T1433
            else if (Gacha.Price(S, b, 1).shards > 0 && diamonds < b.PullShards)
            {
                Ui.Para(UiText.Get("summon/short-gold", ("shards", ShardText.Plural)), w, "dim");
                if (Features.RealMoney) // GG-T3543: no Shard Store button while no real money can be spent
                    RowIcon.IconButton(ShardText.Store, RowKind.Diamond, DiamondStores.Open, "btn--small", Ui.Actions(w)).name = "summon-diamond-store"; // GG-T750
            }

            // The standard bottom action row (Ui.Footer): x1 the one primary, the multi-pull beside it, sharing the width
            // evenly; its auto top margin pins it to the column's foot, in the thumb zone, whatever the window's height.
            var row = Ui.Footer(body, "summon-footer");
            row.parent.style.marginTop = StyleKeyword.Auto;
            PullButton(row, b, 1, busy, "btn--primary").name = "summon-draw";
            PullButton(row, b, b.MultiCount, busy, null).name = "summon-draw-multi";
        }

        /// <summary>What a pull takes, as its button names it: "1 Summon Ticket", "1,000 Mana Shards", "40 Mana Shards + 360 G".</summary>
        private string PayText(int tickets, int shards)
        {
            var parts = new List<string>();
            if (tickets > 0) parts.Add(TicketText.Of(tickets));
            if (shards > 0)
            {
                var (qd, qg) = DiamondExchange.Quote(S, shards);
                if (qd > 0) parts.Add(ShardText.Of(qd));
                if (qg > 0) parts.Add(Ui.Gold(qg));
            }
            return string.Join(" + ", parts);
        }

        /// <summary>The same, short enough that both pull buttons show at one size (GG-T2418): "10 Tickets", "100 Shards + 360 G".</summary>
        private string ShortPay(int tickets, int shards)
        {
            var parts = new List<string>();
            if (tickets > 0) parts.Add(UiText.Get(tickets == 1 ? "summon/tickets-one" : "summon/tickets", ("n", Ui.Count(tickets))));
            if (shards > 0)
            {
                var (qd, qg) = DiamondExchange.Quote(S, shards);
                if (qd > 0) parts.Add(UiText.Get(qd == 1 ? "summon/shards-one" : "summon/shards", ("n", Ui.Count(qd))));
                if (qg > 0) parts.Add(Ui.Gold(qg));
            }
            return string.Join(" + ", parts);
        }

        private Button PullButton(VisualElement row, BannerDef b, int count, bool busy, string classes)
        {
            var (tickets, shards) = Gacha.Price(S, b, count);
            string pay = PayText(tickets, shards);
            // GG-T2784: a payable pull is a commit, not a modal: its OK bar names the price, the banner and the rates. One it
            // can't pay isn't a commit: a tap refuses (or offers the store when short of Shards) before any bar.
            bool canPull = Gacha.CanPull(C, S, b, count).Ok;
            var btn = RowIcon.IconButton($"×{count} · {ShortPay(tickets, shards)}", RowKind.Confirm, () =>
            {
                var can = Gacha.CanPull(C, S, b, count);
                if (!can.Ok)
                {
                    if (shards > 0 && !DiamondExchange.CanPay(C, S, shards).Ok) DiamondStores.OfferStore(can.Message);
                    else { App.Toast(can.Message); App.Audio.Sfx("ui.error"); }
                    return;
                }
                Pull(b, count);
            }, classes, row, confirmTap: canPull);
            if (canPull)
                Ui.Commit(btn, () => UiText.Get(count == 1 ? "summon/pay-one" : "summon/pay", ("pay", pay), ("n", count), ("banner", b.Name), ("rates", RatesLine(b, Gacha.Odds(C, S, b)))), always: true);
            btn.style.flexGrow = 1; btn.style.flexShrink = 1; btn.style.flexBasis = 0; // the footer's buttons share its width
            Ui.SetEnabled(btn,!busy && !S.TestMode && Gacha.Pool(C, S, b).Count > 0 && LootBoxPolicy.Allows(C, S, b, count).Ok);
            return btn;
        }

        /// <summary>Pays and starts the pull, then reveals every result in pull order (<see cref="SummonReveal"/>) and
        /// offers the new heroes' looks.</summary>
        private void Pull(BannerDef b, int count)
        {
            List<PullRecord> pulls = null;
            TimedJobView.Begin(now =>
            {
                var r = Gacha.Pull(C, S, b, count, now, out var job);
                if (r.Ok) pulls = S.Summon.History.Take(count).Reverse().ToList();
                return (r, job);
            }, UiText.Get(count == 1 ? "summon/reaching-one" : "summon/reaching", ("n", count)), r =>
            {
                if (!r.Ok || pulls == null) { Refresh(); return; }
                SummonReveal.Show(pulls, b, () => VariantPicker.ShowPending(Refresh)); // GG-T532: then pick their look
            });
        }

        /// <summary>The next pull's odds in a line, the only place the tab says them: the featured share and each other
        /// hero's chance, or the even chance of each hero.</summary>
        private string RatesLine(BannerDef b, List<DrawOdds> odds)
        {
            if (odds.Count == 0) return UiText.Get("summon/rates/none");
            if (b.Kind == BannerKind.Featured && b.Featured.Count > 0)
            {
                int others = odds.Count(o => !b.Featured.Contains(o.ClassId, StringComparer.OrdinalIgnoreCase));
                string share = UiText.Get("summon/rates/share", ("name", TabName(b)), ("pct", RulesText.Pct1(b.FeaturedShare)));
                return others == 0 ? share : UiText.Get(others == 1 ? "summon/rates/others-one" : "summon/rates/others", ("share", share), ("n", others), ("odds", odds[odds.Count - 1].Label));
            }
            return UiText.Get(odds.Count == 1 ? "summon/rates/any-one" : "summon/rates/any", ("n", odds.Count), ("odds", odds[0].Label));
        }

        /// <summary>The banner's art in the window's spare height (GG-T2418): the featured heroes' portraits side by side,
        /// each as large as the space allows (a tap opens the full art), or on Standard every hero who may answer as a
        /// thumbnail, scrolling inside the space. Returns the stage, which the open Rates list takes over.</summary>
        private VisualElement BannerArt(VisualElement w, BannerDef b)
        {
            var stage = Ui.El("row", w);
            stage.name = "summon-stage";
            stage.style.flexGrow = 1;
            stage.style.flexShrink = 1;
            stage.style.flexBasis = 0;
            stage.style.minHeight = 0;
            stage.style.justifyContent = Justify.Center;
            var featured = b.Featured.Where(id => C.TryClass(id) != null).ToList();
            if (featured.Count > 0)
            {
                var arts = new List<VisualElement>();
                foreach (var id in featured)
                {
                    var art = Ui.El("thumb", stage);
                    art.name = "summon-featured-" + id;
                    Ui.PortraitThumb(art, id, useThumb: false);
                    Ui.Tappable(art, () => ArtPreview.Open(id), null);
                    if (arts.Count > 0) Ui.Margin(art, left: Kit.Gap);
                    arts.Add(art);
                }
                stage.RegisterCallback<GeometryChangedEvent>(_ =>
                {
                    var r = stage.contentRect;
                    float side = Mathf.Floor(Mathf.Min(r.height, (r.width - Kit.Gap * (arts.Count - 1)) / arts.Count));
                    if (side <= 0) return;
                    foreach (var art in arts) art.style.width = art.style.height = side;
                });
                return stage;
            }
            var pool = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            pool.touchScrollBehavior = ScrollView.TouchScrollBehavior.Clamped;
            pool.name = "summon-pool-art";
            pool.style.flexGrow = 1;
            pool.contentContainer.style.flexDirection = FlexDirection.Row;
            pool.contentContainer.style.flexWrap = Wrap.Wrap;
            pool.contentContainer.style.justifyContent = Justify.Center;
            stage.Add(pool);
            foreach (var id in Gacha.Pool(C, S, b))
                Ui.Margin(Ui.Thumb(id, pool.contentContainer, Kit.Thumb, thumbOnly: true), Space.S8, Space.S8, Space.S8, Space.S8);
            return stage;
        }

        /// <summary>The banner's odds, disclosed before purchase (GG-T503): under the odds line (<c>summon-odds</c>), a <b>Rates</b>
        /// button (<c>summon-odds-btn</c>) that opens the full list (<c>summon-odds-list</c>, a row <c>summon-odds-{classId}</c>
        /// per hero with its chance), all read from <see cref="Gacha.Odds"/>, the list the pull rolls from.</summary>
        private void RatesRow(VisualElement w, BannerDef b, VisualElement stage)
        {
            var odds = Gacha.Odds(C, S, b);
            // GG-T2418: Rates and History are one pair under the odds line, sharing the row's width evenly.
            var row = Ui.Actions(w);
            row.name = "summon-odds-actions";
            // A bounded scroller: every row laid out in full pushed the pull buttons off a page that doesn't scroll (GG-T494).
            // Open, it takes the banner art's place in the window's spare height and scrolls inside itself.
            var list = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            list.touchScrollBehavior = ScrollView.TouchScrollBehavior.Clamped;
            list.style.flexGrow = 1;
            list.style.flexShrink = 1;
            list.style.minHeight = 0;
            w.Add(list);
            list.name = "summon-odds-list";
            list.style.display = DisplayStyle.None;
            foreach (var o in odds)
            {
                var def = C.TryClass(o.ClassId);
                var r = Ui.El("row", list);
                r.name = $"summon-odds-{o.ClassId}";
                bool featured = b.Featured.Contains(o.ClassId, StringComparer.OrdinalIgnoreCase);
                var hero = def != null ? UiText.Get("summon/odds/hero", ("name", def.Name), ("role", def.Role)) : o.ClassId;
                Ui.Caption(featured ? UiText.Get("summon/odds/featured", ("hero", hero)) : hero, r, featured ? "gold grow" : "grow");
                Ui.Caption(o.Label, r, "dim");
            }
            Ui.Caption(UiText.Get("summon/echo-note-sp", ("echo", Gacha.EchoName), ("n", Gacha.EchoPoints)), list, "dim");
            Button toggle = null;
            toggle = RowIcon.IconButton(UiText.Get("summon/rates/show"), RowKind.Menu, () =>
            {
                bool open = list.style.display == DisplayStyle.None;
                list.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
                stage.style.display = open ? DisplayStyle.None : DisplayStyle.Flex;
                toggle.Q<Label>().text = UiText.Get(open ? "summon/rates/hide" : "summon/rates/show"); // GG-T750: the IconButton's label, not Button.text
            }, "btn--small", row);
            toggle.name = "summon-odds-btn";
            var history = RowIcon.IconButton(UiText.Get("summon/history/button"), RowKind.Menu, () => App.Router.Push(new SummonHistoryScreen()), "btn--small", row);
            history.name = "summon-history-btn";
            foreach (var btn in new[] { toggle, history }) { btn.style.flexGrow = 1; btn.style.flexShrink = 1; btn.style.flexBasis = 0; }
        }

        /// <summary>The Recruit tab: the gold chosen summon, any hero from the pool by name.</summary>
        private void Recruit(VisualElement body, bool busy)
        {
            int price = Summon.Price(C, S);
            var tag = Paywall.Tag(C, PaywallKind.Summon, S);
            var list = Ui.ListPanel(body, UiText.Get("summon/pool/title"), "summon-pool");
            Ui.Para(UiText.Get("summon/pool/intro", ("tag", tag)), list, "dim");
            foreach (var d in Summon.Pool(C, S).Where(d => Features.Offers(d.Id)))
            {
                var def = d;
                bool owned = S.Hero(d.Id) != null;
                Ui.Card(list, d.Id, d.Name, out var col);
                GlossaryText.Create(d.Card ?? d.Description ?? "", "kit-text dim", col);
                bool canRecruit = !owned && !busy && S.Gold >= price;
                var b = RowIcon.IconButton(UiText.Get(owned ? "summon/pool/joined" : "summon/recruit"), RowKind.Confirm, () =>
                    TimedJobView.Begin(now => (Summon.BeginRecruit(C, S, def.Id, now, out var job), job), UiText.Get("summon/pool/summoning", ("name", def.Name)), _ => VariantPicker.ShowPending(Refresh)), "btn--small", Ui.Actions(col), confirmTap: canRecruit); // GG-T532: then pick their look
                if (canRecruit) Ui.Commit(b, () => UiText.Get("summon/pool/pay", ("gold", Ui.Gold(price)), ("name", def.Name)), always: true); // GG-T2784: the OK bar, not a modal
                Ui.SetEnabled(b, canRecruit);
            }
        }
    }
}
