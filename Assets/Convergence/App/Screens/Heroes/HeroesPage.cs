using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    // MA:ARCH(GG-T2831 < GG-T3817) Heroes drill-down
    //   Purpose:   one job per phone page: Heroes > a hero > Equipment, Abilities or Status, and Heroes > Party.
    //   Shape:     HeroesPage (the root) -> HeroPage (one hero's rows) -> HeroScreen (hosts one HeroTab's body) -> EquipPage, AbilityPage and
    //              StatusPage (the pages under those); HeroesPage -> Party -> CohesionPage, RumoursPage.
    //   Contracts: every page extends HeroTrailPage, which draws the breadcrumb and makes Back go up one level.
    //   Files:     this, HeroPage.cs, ../HeroScreen.cs, ../../UI/Crumbs.cs, ScreenRouter.UpTo.

    /// <summary>A page of the Heroes drill-down (GG-T3817): the breadcrumb over its body, and Back going up one level even when the
    /// page was opened straight from Camp, new gear or a lesson.</summary>
    public abstract class HeroTrailPage : HubPage
    {
        /// <summary>The hero this page is about (a class id); null on the pages about them all.</summary>
        public string HeroId { get; protected internal set; }
        internal HeroSave Hero => S.HeroOrFirst(HeroId);

        /// <summary>Two heroes' pages are two places, so the router never takes one for the other.</summary>
        public override string RouteKey => HeroId == null ? Id : Id + ":" + HeroId;
        /// <summary>The page's own name: the last crumb and the header.</summary>
        protected sealed override string Title => PageName;
        protected abstract string PageName { get; }
        /// <summary>The levels above this page, the root first.</summary>
        protected abstract IEnumerable<Crumb> Above { get; }
        /// <summary>False: Back returns to the page that opened this one, whatever it is.</summary>
        protected virtual bool BackGoesUp => true;

        protected static Crumb RootCrumb => new Crumb("heroes", UiText.Get("camp/tile/heroes"), () => new HeroesPage());
        protected Crumb HeroCrumb
        {
            get
            {
                string id = Hero?.ClassId;
                return new Crumb("hero", HeroNames.Short(C, S, id), () => new HeroPage(id));
            }
        }
        protected Crumb StatusCrumb
        {
            get
            {
                string id = Hero?.ClassId;
                return new Crumb("status", UiText.Get("hero/page/status"), () => new StatusScreen(id));
            }
        }
        protected static Crumb PartyCrumb => new Crumb("party", UiText.Get("hero/page/party"), () => new PartyScreen());

        protected sealed override void BuildBody(VisualElement body)
        {
            Arrive();
            // Off the hub's trail (the guided lesson of the opening) the page has no way up, as before.
            if (Above.Any()) // GG-T3851: the first page has nowhere to go up to, and its header already names it
                Crumbs.Bar(body, Above.Append(new Crumb(Id, PageName)).ToList(), App.Router.OnHubTrail);
            BuildPage(body);
        }

        /// <summary>Runs before anything is drawn, so a page that picks its own hero names it in the breadcrumb.</summary>
        protected virtual void Arrive() { }
        protected abstract void BuildPage(VisualElement body);

        public override bool OnBack()
        {
            var up = Above.LastOrDefault();
            if (up == null || !BackGoesUp || !App.Router.OnHubTrail) return true;
            if (App.Router.Stack.Skip(1).FirstOrDefault() is HeroTrailPage) return true; // the level it was opened from is under it
            App.Router.UpTo(up.Open());
            return false;
        }

        /// <summary>A hero's card: tile, name and class, level and HP, then the hero's highest stats. <paramref name="onTap"/> null:
        /// it only shows them.</summary>
        internal static VisualElement HeroCard(ContentDb c, SaveData s, HeroSave h, VisualElement parent, Action onTap)
        {
            var u = Progression.Preview(c, h);
            var card = Ui.Card(parent, h.ClassId, null, out var col);
            CosmeticLooks.DressEquippedFrame(card.Q(className: "thumb"));
            if (onTap != null)
            {
                card.AddToClassList("card-tap"); // before the lines, so their icons tip on a long-press
                Ui.Tappable(card, onTap, "ui.select");
            }
            string name = HeroNames.Short(c, s, h.ClassId), cls = HeroNames.Title(h) ?? c.ClassName(h.ClassId);
            var nameRow = Ui.El("row", col);
            Ui.Marquee(Ui.Name(name, nameRow), grow: false);
            var role = Ui.RoleBadge(Ui.RoleOf(h, c.Class(h.ClassId)), nameRow, acts: onTap != null);
            role.style.flexShrink = 0;
            MercenaryCamp.Tag(s, h.ClassId, nameRow);
            if (cls != name) Ui.Marquee(Ui.Caption(cls, col, "dim"), grow: false); // an unnamed hero goes by its class
            var facts = Ui.El("row", col);
            Fact(facts, "stat-level", UiText.Get("common/level", ("n", u.Level)));
            var hp = Fact(facts, "stat-hp", UiText.Get("hero/hp", ("n", h.Hp > 0 ? Math.Min(h.Hp, u.MaxHp) : u.MaxHp), ("max", u.MaxHp)));
            TrueWoundUi.Pip(hp, c, h, u.MaxHp);
            var stats = Ui.El("row", col);
            foreach (var (id, _) in Stats.Ids.OrderByDescending(x => u.Effective.Get(x.Id)).Take(KeyStats))
                Fact(stats, HeroIcons.Stat(id), id + " " + Ui.Count((int)Math.Round(u.Effective.Get(id))));
            return card;
        }

        private const int KeyStats = 3;

        private static VisualElement Fact(VisualElement row, string icon, string text)
        {
            var line = RowIcon.Line(icon, row);
            Ui.Caption(text, line);
            Ui.Margin(line, right: Space.S24);
            return line;
        }
    }

    /// <summary>The Heroes root (GG-T3817): one card per party member, up to <see cref="Progression.MaxPartySize"/>, each opening that
    /// hero's page, then a row to the Party page, where the reserves are.</summary>
    public sealed class HeroesPage : HeroTrailPage
    {
        public override string Id => "heroes";
        public override bool HoldsScreenArt => true;
        protected override string PageName => UiText.Get("camp/tile/heroes");
        protected override IEnumerable<Crumb> Above => Enumerable.Empty<Crumb>();

        protected override void BuildPage(VisualElement body)
        {
            var list = Ui.ListPanel(body, null, out var scroll, "heroes-list");
            foreach (var h in S.Party.Select(S.Hero).Where(h => h != null).Take(Progression.MaxPartySize))
            {
                string id = h.ClassId;
                HeroCard(C, S, h, list, () => App.Router.Push(new HeroPage(id))).name = "hero-pick-" + id;
            }
            var party = Ui.MenuRow(UiText.Get("hero/page/party"), UiText.Get("hero/page/reserves", ("n", S.Roster.Count(h => !S.Party.Contains(h.ClassId)))),
                () => App.Router.Push(new PartyScreen()), list);
            party.name = "heroes-party";
            party.KindIcon(RowKind.Hero);
        }
    }
}
