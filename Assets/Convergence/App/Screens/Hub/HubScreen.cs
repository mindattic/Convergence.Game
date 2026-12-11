using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    public sealed partial class HubScreen : GameScreen
    {
        public override string Id => "hub";
        /// <summary>GG-T456: the Camp's peaceful track, redrawn after each trip to the field.</summary>
        public override string Music => App.Playlist.Hub(App.Content.Campaign) ?? "minstrel-guild-00";
        /// <summary>The bottom nav shows on the hub root too, Home lit (BIBLE §11.3, GG-T1963).</summary>
        public override bool ShowsNav => true;

        // Caravan travel bed (GG-T2470): on while this is the shown screen and the caravan is on the road. Build runs it
        // too, because making camp (Rest) refreshes the hub in place rather than changing screen. The router calls
        // OnHidden only when a screen leaves the stack, so a screen pushed over the hub (a battle, a station) is seen
        // through Router.Changed instead.
        private bool shown;
        public override void OnShown() { SetShown(true); }
        public override void OnHidden() { SetShown(false); }
        private void OnScreenChanged(GameScreen top) { if (top != this) SetShown(false); }
        private void SetShown(bool on)
        {
            shown = on;
            App.Router.Changed -= OnScreenChanged;
            if (on) App.Router.Changed += OnScreenChanged;
            ScrollingBackdrop.Bumped -= OnRoadBump; // the backdrop's jolt (GG-T2469) and its thump land together
            if (on) ScrollingBackdrop.Bumped += OnRoadBump;
            SyncTravelLoop();
        }
        private static void OnRoadBump() => App.Audio.TravelBump();
        private void SyncTravelLoop() => App.Audio.TravelLoop(shown && App.Save != null && TravelRules.OnTheRoad(App.Save));

        protected override void Build(VisualElement root)
        {
            var c = App.Content; var s = App.Save;
            SyncTravelLoop();
            // Paywall jobs left running when the app closed land now (§25.18), unless one is playing out on screen.
            if (App.Overlay.Q(TimedJobView.VeilName) == null)
                foreach (var done in Paywall.FinishReady(c, s, DateTime.UtcNow)) { App.Toast(done.Message ?? "Done"); App.Persist(); }
            var bg = Ui.El("fill", root);
            // GG-T2469: a theme with road plates shows the road going by (moving only on the road); any other keeps its backdrop.
            string theme = ThemeFor(c, s);
            bool onRoadPlates = ScrollingBackdrop.Show(bg, theme, TravelRules.OnTheRoad(s));
            if (!onRoadPlates) LivingBackdrop.Show(bg, theme, 2);
            // The hub pages' tint: gold and captions on the backdrop keep 4.5:1 (GG-T2085). GG-T2473: a road gets the lighter
            // Backdrop.Road, the painted land being the point of it; the text over it sits on its own dark edge and drop.
            var wash = onRoadPlates ? Palette.Backdrop.Road : Palette.Backdrop.Hub;
            bg.style.unityBackgroundImageTintColor = wash;
            CosmeticLooks.DressBackdrop(bg, wash);

            var frame = Ui.El("fill col", root);
            var col = Ui.El("col grow", frame);
            // Camp's header is a corner bar, not a title bar: the hamburger top-left, gold (and shards) top-right (GG-T1845);
            // its windows keep the kit's gutters (Kit.Gutter at the sides, Kit.Gap at the bottom).
            col.style.paddingTop = Space.S8; col.style.paddingLeft = col.style.paddingRight = Kit.Gutter - Space.S8; col.style.paddingBottom = Kit.Gap - Space.S8;

            var corners = Ui.El("row", col);
            corners.name = "camp-corners";
            corners.style.alignItems = Align.Center;
            corners.style.flexShrink = 0;
            corners.style.justifyContent = Justify.SpaceBetween;
            RowIcon.HamburgerButton(() => OpenMenu(), corners);
            var currencies = Ui.El("header-currencies", corners);
            currencies.name = "header-currencies";
            Ui.Currencies(currencies, s, () => App.Router.PushOrReturn(ShopHubScreen.OnShards()));

            // Party strip (UX review §2.2, GG-T1962): one row of hero thumbnails with an HP ring each; a tap opens that hero's
            // Status. Full art waits for a tap there (R9), so the strip stays a single short row at any party size.
            var party = Ui.El("row", col);
            party.name = "camp-party";
            party.style.flexShrink = 0;
            party.style.justifyContent = Justify.SpaceEvenly;
            party.style.marginTop = party.style.marginBottom = Space.S8;
            foreach (var id in s.Party)
            {
                var h = s.Hero(id);
                if (h == null) continue;
                var u = Progression.Preview(c, h);
                int hp = h.Hp > 0 ? Math.Min(h.Hp, u.MaxHp) : u.MaxHp;
                var slot = Ui.El("col", party);
                slot.name = "camp-hero-" + id;
                slot.style.alignItems = Align.Center;
                var ring = Ui.El(null, slot);
                ring.style.width = ring.style.height = Size.Thumb + 2 * Space.S16;
                var thumb = Ui.Thumb(id, ring, Size.Thumb);
                thumb.style.position = Position.Absolute;
                thumb.style.left = thumb.style.top = Space.S16;
                ring.Add(new HpRing(hp / (float)u.MaxHp, thumb, Space.S16));
                Ui.Caption($"Lv {u.Level}", slot, "gold");
                MercenaryCamp.Tag(s, id, slot);
                Ui.Tappable(slot, () => App.Router.Push(new StatusScreen(id)), "ui.select");
            }

            var dests = CampMenu.Build(c, s, App.Settings);
            CampDestination Dest(string id) => dests.FirstOrDefault(d => d.Id == id);

            // The body's windows are one stack a Kit.Gap apart (each window's own margin), anchored to the bottom of the body,
            // so the NEXT card's one filled Fight button sits in the thumb zone above the Craft/Journal row and the nav
            // (DESIGN_SYSTEM §5); the spare height is the backdrop above the stack, never a band inside it (GG-T2413). A short
            // screen scrolls instead of clipping.
            var body = new ScrollView();
            body.style.flexGrow = 1;
            col.Add(body);
            var page = body.contentContainer;
            page.style.justifyContent = Justify.FlexEnd;
            body.contentViewport.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                float vh = body.contentViewport.layout.height;
                if (!float.IsNaN(vh) && vh > 0f) page.style.minHeight = Mathf.Floor(vh);
            });

            // Mode banner (GG-T1962): names the road-or-camp mode (TravelRules) in one line and carries its one action, the
            // Inn's rest: "Set up camp" on the road, "Rest" once camped (GG-T1612, GG-T1786). Respec lives on Talents (GG-T2085).
            bool road = TravelRules.OnTheRoad(s);
            int wounded = s.Party.Select(s.Hero).Count(h => h != null && Convergence.Meta.Inn.MissingHp(c, s, h) > 0);
            var inn = Dest(CampMenu.Inn);
            var respec = Dest(CampMenu.Respec);
            var banner = Ui.Window(null, page);
            banner.name = "camp-mode";
            banner.style.flexShrink = 0;
            var modeRow = Ui.El("row", banner);
            modeRow.style.alignItems = Align.Center;
            var mode = Ui.Para(ModeLine(s, wounded, inn != null && inn.Open, respec != null), modeRow);
            mode.name = "camp-travel";
            mode.style.flexGrow = 1; mode.style.flexShrink = 1; mode.style.minWidth = 0;
            if (inn != null && inn.Open)
            {
                // GG-T2771 (§34.5): camped at a settlement the rest is a night at its Inn, which leaves the party Well Rested.
                bool innHere = !road && SettlementHere(c, s) != null;
                var rest = RowIcon.IconButton(road ? "Set up camp" : innHere ? "Rest at the Inn" : "Rest", RowKind.Station, Rest, "btn--small", modeRow, true, Art.UiIcon("hub-inn"));
                rest.name = "camp-inn";
                rest.style.marginLeft = Space.S16;
                // GG-T2740 (§34.3): setting up camp on the road spends a Camp Kit; with none the button is dimmed (no tap,
                // no hand) and a plain line under the banner says why and how to get one.
                if (road && CampKits.Count(s) <= 0)
                {
                    Ui.SetEnabled(rest, false);
                    Ui.Note(NoKitLine, banner).name = "camp-no-kit";
                }
            }
            if (inn != null && !inn.Open && !string.IsNullOrEmpty(inn.Hint)) Ui.Note(inn.Hint, banner).name = "locked-inn";
            MealLine(c, s, banner); // GG-T2983
            HuntLine(c, s, banner); // GG-T2986
            // GG-T2771: while Well Rested the banner says so; a tap opens the glossary:well-rested card.
            bool wellRested = CampRestService.WellRestedMana(s) > 0;
            if (wellRested)
            {
                var rested = Ui.Note($"Well Rested: {s.WellRested} stage{(s.WellRested == 1 ? "" : "s")} left", banner); // GG-T2680: counted per stage fought
                rested.name = "camp-well-rested";
                TermTip(rested, "well-rested");
            }
            else if (inn != null && inn.Open && !road && SettlementHere(c, s) != null)
            {
                var innTip = Ui.Note("A night at the Inn leaves the party Well Rested", banner);
                innTip.name = "camp-inn-tip";
                TermTip(innTip, "well-rested");
            }
            // GG-T2618 (§34.3.1): camped, the visit ends with Break camp: the caravan takes the road and the region list opens.
            if (!road && RegionScreen.NextRegion(c, s) != null)
            {
                var brk = RowIcon.IconButton("Break camp", RowKind.Place, BreakCamp, "btn--small", modeRow, true, Art.UiIcon("hub-stage-select"));
                brk.name = "camp-break";
                brk.style.marginLeft = Space.S16;
            }
            ObjectiveLine.Add(page); // GG-T2078: the one thing to do next; a tap shows it on the map

            // GG-T75 (§25.12.1): once the Caravan station is open, a rotating one-line crew bark at the top of the body.
            if (Features.Caravan && CampUnlocks.CaravanOpen(s))
            {
                var gossip = Ui.Panel(page, null, false, "camp-gossip");
                Ui.Caption("Around the wagons", gossip, "dim");
                CaravanScreen.BarkLine(c, s, gossip);
            }

            if (!road) CastWindow(page, dests); // GG-T2684: camped, the caravan is home and its vendors are its cast
            if (!road) SettlementWindow(page, c, s); // GG-T2679: camped at a settlement, its people and offers (HubScreen.Settlement.cs)

            // Season pass row (GG-T1463): once the Shop is open and a season runs, its tier and the rewards ready to claim.
            var season = SeasonPass.Current(c, DateTime.UtcNow);
            if (season != null && CampMenu.GroupOpen(dests, CampGroup.Shop))
            {
                int ready = SeasonPass.Claimable(c, s, DiamondExchange.Wallet, DateTime.UtcNow);
                int tier = s.Pass != null && string.Equals(s.Pass.Season, season.Id, StringComparison.OrdinalIgnoreCase) ? SeasonPass.Tier(season, s.Pass.Xp) : 0;
                var card = Ui.Window(null, page);
                var row = Ui.MenuRow("Season Pass", ready > 0 ? $"! {ready} to claim" : $"Tier {tier}/{season.Tiers.Count}", () => App.Router.Push(new SeasonPassScreen()), card);
                row.name = "camp-season-pass";
                var icon = row.KindIcon(RowKind.Quest);
                if (ready > 0) RowIcon.Badge(icon, RowKind.New, "camp-new"); // GG-T2767
                row.AddToClassList("menu-row--compact");
            }

            // Crucible card (§22.10): endless waves; closed mid-expedition or before its milestone, it shrinks to one compact
            // disabled row whose value says why (GG-T2413).
            var crucible = Dest(CampMenu.Crucible);
            if (crucible != null)
            {
                var card = Ui.Window(null, page);
                var row = Ui.MenuRow(crucible.Label, crucible.Open ? crucible.Value : crucible.Hint, crucible.Open ? (Action)(() => App.Router.Push(new CrucibleScreen())) : null, card, null, crucible.Open);
                row.name = crucible.Open ? "camp-crucible" : "locked-crucible";
                row.KindIcon(crucible.Open ? RowKind.Crucible : RowKind.Locked);
                row.EnableInClassList("menu-row--compact", !crucible.Open);
            }

            var campaign = Ui.Window(null, page);
            campaign.name = "camp-campaign";
            string next = NextStage(c, s);
            var adv = Dest(CampMenu.Campaign);
            var st = next != null ? c.TryStage(next) : null;
            Ui.Section("Next", campaign);
            if (st != null)
            {
                var title = Ui.Heading(st.Name, campaign);
                title.name = "camp-next";
                Ui.Caption($"Recommended Lv {Progression.StageRecommendedLevel(c, s, st)}", campaign, "dim");
            }
            Ui.Caption($"{TimeSpan.FromSeconds(s.PlaySeconds):h\\:mm\\:ss} · Cleared {s.ClearedStages.Count(id => c.Stages.ContainsKey(id) && !c.Stage(id).IsTest)}/{c.CampaignStages().Count}", campaign, "dim");
            if (s.NewGamePlus > 0) Ui.Caption($"New Game+ {s.NewGamePlus}", campaign, "gold");
            var ngp = Dest(CampMenu.NewGamePlus);
            if (ngp != null)
            {
                var ngpRow = Ui.MenuRow(ngp.Label, "", () => Confirm.Show("Start New Game+? Keep your heroes, gear and gold; the campaign restarts with enemies 10 levels stronger.", "Begin", () =>
                {
                    var r = Progression.StartNewGamePlus(App.Content, App.Save);
                    App.Toast(r.Message);
                    if (r.Ok) { App.Persist(); Refresh(); }
                }), campaign);
                ngpRow.name = "camp-newgameplus";
                ngpRow.KindIcon(RowKind.NewGamePlus).parent.Q<Label>("label").AddToClassList("gold");
            }
            // Rested shows here only while it gates: below full, its meter, timer and refills (§25.18).
            if (!RestedPool.Exempt(s) && RestedPool.Points(s, DateTime.UtcNow) < RestedPool.Max) RestedGate.PanelIn(campaign, Refresh);
            // The card's one filled button closes it, lowest on the body, so it sits in the thumb zone (GG-T2085).
            // GG-T1739: while a region map places the next stage, Continue opens that map (its node card enters the stage).
            bool fight = next != null && RegionScreen.NextRegion(c, s) == null; // GG-T2608: Continue opens the region list
            var cont = RowIcon.IconButton(fight ? "Fight" : adv?.Label ?? "Journey", fight ? RowKind.Enter : RowKind.Place, () =>
            {
                if (fight) StageLauncher.Launch(next, false);
                else App.Router.Push(Ui.CampaignPage(App.Content, App.Save));
            }, "btn--primary", campaign, false, Art.UiIcon(fight ? "hub-continue" : "hub-stage-select"));
            cont.name = "camp-continue";
            cont.style.marginTop = Space.S16;
            if (fight && !RestedPool.Exempt(s))
                Ui.Caption($"Costs {RestedPool.LaunchCost} Stamina", campaign, "dim").name = "camp-fight-cost";

            // The tiles are the two groups the nav has no tab for (GG-T1963): Craft and Journal, each opening a CampGroupScreen of
            // its members (GG-T1613). Every destination keeps its old Camp row name as a hidden full-size marker, so camp tips,
            // the coach and the harness still find it on the hub: inside its group tile, or over the nav tab that now opens it.
            //   camp-craft:   camp-items, camp-blacksmith, camp-alchemist, camp-manasmith, camp-enchantress, camp-caravan
            //   camp-journal: camp-quests, camp-bounties, camp-talk, camp-codex, camp-bestiary
            //   nav-campaign: camp-adventure;  nav-heroes: camp-heroes;  nav-summon: camp-summon-circle, camp-mercenaries;
            //   nav-shop: camp-merchant, camp-diamonds
            // (each locked-<name> while that member is closed).
            // Craft and Journal are secondary buttons in the kit's standard style, a Kit.Gap apart and on the windows' edges.
            var grid = Ui.El("row", page);
            grid.name = "camp-tiles";
            grid.style.flexShrink = 0;
            grid.style.marginLeft = grid.style.marginRight = grid.style.marginBottom = Space.S8;
            grid.style.marginTop = Kit.Gap - Space.S8;
            var nav = Ui.NavBar(frame, this);
            var groups = new Dictionary<CampGroup, VisualElement>();
            foreach (var d in dests)
            {
                VisualElement host;
                if (d.Group == CampGroup.Craft || d.Group == CampGroup.Journal)
                {
                    if (!groups.TryGetValue(d.Group, out host)) groups[d.Group] = host = GroupButton(grid, dests, d.Group, groups.Count > 0);
                }
                else
                {
                    string tab = d.Id == CampMenu.Campaign ? CampMenu.Campaign : d.Id == CampMenu.Heroes ? CampMenu.Heroes : d.Group == CampGroup.Summon ? CampMenu.Summon : d.Group == CampGroup.Shop ? CampMenu.Shop : null;
                    host = tab != null ? nav.Q("nav-" + tab) : null;
                    if (host == null) continue;
                }
                var marker = Ui.El(null, host);
                marker.name = d.Id == CampMenu.Campaign ? "camp-adventure" : TileName(d);
                marker.style.position = Position.Absolute;
                marker.style.left = marker.style.top = marker.style.right = marker.style.bottom = Space.S0;
                marker.style.visibility = Visibility.Hidden;
                marker.pickingMode = PickingMode.Ignore;
            }

            MercenaryCamp.OnCamp(this);
            CampCoach.OnHub(this); // GG-T539: a vendor who just joined, or a first piece of gear to put on, gets its lesson
        }

        /// <summary>The hamburger's menu (GG-T1845): Settings and Save &amp; Quit, kept off the tile grid so the hub fits one screen
        /// and Quit is out of the thumb sweep. A veil on the global Overlay, closed by Resume.</summary>
        private void OpenMenu()
        {
            if (App.Overlay.Q("camp-menu-veil") != null) return;
            var veil = Ui.El("fill veil col center", App.Overlay);
            veil.name = "camp-menu-veil";
            veil.pickingMode = PickingMode.Position;
            Ui.SafeArea(veil); // GG-T2835
            var w = Ui.Window("Menu", veil);
            w.style.width = Length.Percent(72);
            void Close() => veil.RemoveFromHierarchy();
            var settings = Ui.MenuRow("Settings", "", () => { Close(); App.Router.Push(new SettingsScreen()); }, w);
            settings.name = "camp-settings";
            settings.KindIcon(RowKind.Settings);
            var quit = Ui.MenuRow("Save & Quit", "", () => { Close(); Confirm.Show("Save and return to the title?", "Quit", ToTitle); }, w);
            quit.name = "camp-save-&-quit";
            quit.KindIcon(RowKind.Quit);
            Ui.MenuRow("Resume", "", Close, w).KindIcon(RowKind.Enter);
            Ui.Select(settings);
        }

        /// <summary>The stage Continue launches (GG-T2607, §34.2): the first open stage entry not yet cleared, read from the
        /// region entries in order; failing that, the first uncleared campaign stage.</summary>
        internal static string NextStage(ContentDb c, SaveData s)
        {
            var stages = c.CampaignStages();
            for (int i = 0; i < stages.Count; i++)
                if (!s.ClearedStages.Contains(stages[i].Id) && Progression.IsStageUnlocked(c, s, i)) return stages[i].Id;
            return stages.FirstOrDefault(st => !s.ClearedStages.Contains(st.Id))?.Id;
        }

        /// <summary>GG-T1786: "On the road · N mana carried": the caravan has set out and has not made camp.</summary>
        internal static string TravelLine(SaveData s)
        {
            int n = TravelRules.StartMana(s);
            return "On the road · " + (n == 0 ? "no mana carried" : $"{n} mana carried");
        }

        /// <summary>GG-T1962: the mode banner's line. On the road, wounds carry; once camped, the Inn is open and Respec waits
        /// on Talents (GG-T2085).</summary>
        internal static string ModeLine(SaveData s, int wounded, bool innOpen, bool respecOpen)
        {
            // GG-T2618: camped names the visit's way out; existing callers read the "Camped" lead.
            if (!TravelRules.OnTheRoad(s)) return respecOpen ? "Camped · Respec heroes on Talents" : "Camped · Break camp to take the road";
            if (wounded > 0) return $"On the road · {wounded} {(wounded == 1 ? "hero" : "heroes")} wounded" + (innOpen ? " · Set up camp to heal" : "");
            int n = TravelRules.StartMana(s);
            return "On the road · " + (n == 0 ? "wounds carry" : $"{n} mana carried · wounds carry");
        }

        /// <summary>GG-T1962: the party strip's HP ring around a thumbnail: a pewter track and a run for the HP left,
        /// good, warn or bad by how much is left (the run's length carries it too, never colour alone). GG-T2474: the
        /// ring is the thumbnail's own rounded square, not a circle: its corner is the thumbnail's corner offset by the
        /// gap between them (Radius.Offset), so the two outlines are parallel at any size. The run starts at the top
        /// centre and goes clockwise.</summary>
        private sealed class HpRing : VisualElement
        {
            public HpRing(float frac, VisualElement thumb, float margin)
            {
                frac = Mathf.Clamp01(frac);
                pickingMode = PickingMode.Ignore;
                style.position = Position.Absolute;
                style.left = style.top = style.right = style.bottom = Space.S0;
                generateVisualContent += ctx =>
                {
                    var r = contentRect;
                    var st = ShapeStyle.Small.Thick(Size.Track);
                    float inset = st.Width / 2f + st.Outline;
                    var line = new Rect(r.x + inset, r.y + inset, r.width - 2f * inset, r.height - 2f * inset);
                    if (line.width <= 0f || line.height <= 0f) return;
                    float corner = thumb.resolvedStyle.borderTopLeftRadius;
                    float radius = Mathf.Min(Radius.Offset(float.IsNaN(corner) ? Radius.R16 : corner, margin - inset), Mathf.Min(line.width, line.height) / 2f);
                    Shapes.RoundedRect(ctx.painter2D, line, radius, st.Tint(Palette.PewterDark));
                    if (frac <= 0f) return;
                    var tone = frac > 0.5f ? Palette.Good : frac > 0.25f ? Palette.Warn : Palette.Bad;
                    if (frac >= 1f) { Shapes.RoundedRect(ctx.painter2D, line, radius, st.Tint(tone)); return; }
                    // RoundedRect measures from the end of the top-left corner: the top centre is half the top's straight run on.
                    float top = line.width - 2f * radius, total = 2f * top + 2f * (line.height - 2f * radius) + 2f * Mathf.PI * radius;
                    Shapes.RoundedRect(ctx.painter2D, line, radius, st.Tint(tone), start: top / 2f / total, portion: frac);
                };
            }
        }

        /// <summary>GG-T2684: the vendors who travel with the caravan, in hub order: (destination id, role, the service
        /// they unlock). A UI label each; the keeper's own blurb (Prose <c>npc:&lt;id&gt;</c>) is the card's long-press.</summary>
        internal static readonly (string Dest, string Role, string Service)[] Cast =
        {
            (CampMenu.Shop, "Lantern Road trader", "Buy and sell"),
            (CampMenu.Blacksmith, "Free Hold armourer", "Forge and mend"),
            (CampMenu.Alchemist, "Splice-cutter", "Brew potions"),
            (CampMenu.Aetherist, "Choir defector", "Refine shards"),
            (CampMenu.Enchantress, "Choir runaway", "Enchant gear"),
        };

        /// <summary>GG-T2684: the camped hub's caravan window: a cast card per vendor (portrait, name, role, service) that
        /// opens their page once joined; a vendor not yet met is a dark silhouette reading "Joins at &lt;entry&gt;".</summary>
        private static void CastWindow(VisualElement page, List<CampDestination> dests)
        {
            var c = App.Content;
            var w = Ui.Window(null, page);
            w.name = "camp-cast";
            w.style.flexShrink = 0;
            Ui.Section("The caravan", w);
            var grid = Ui.El("row", w);
            grid.style.flexWrap = Wrap.Wrap;
            foreach (var (destId, role, service) in Cast)
            {
                var d = dests.FirstOrDefault(x => x.Id == destId);
                if (d == null || d.Npc == null) continue;
                bool joined = CampUnlocks.NpcOpen(App.Save, d.Npc);
                var card = Ui.El("row", grid);
                card.name = (joined ? "cast-" : "cast-unmet-") + d.Npc;
                card.style.width = Length.Percent(50);
                card.style.alignItems = Align.Center;
                card.style.paddingTop = card.style.paddingBottom = Space.S8;
                var thumb = Ui.Thumb(d.Npc + "-00", card, Size.Thumb);
                thumb.style.flexShrink = 0;
                thumb.style.marginRight = Space.S16;
                var art = thumb.Q(Ui.ThumbArt);
                if (!joined && art != null) art.style.unityBackgroundImageTintColor = Palette.Grey(0f);
                var text = Ui.El("col", card);
                text.style.flexGrow = 1; text.style.flexShrink = 1; text.style.minWidth = 0;
                Ui.Heading(joined ? d.Label : "???", text);
                if (joined)
                {
                    Ui.Caption(role, text, "dim");
                    Ui.Caption(d.Open ? service : d.Hint, text, "gold");
                    string id = d.Id, npc = d.Npc, label = d.Label;
                    Ui.Tappable(card, () =>
                    {
                        if (!d.Open) { App.Toast(d.Hint); return; }
                        var dest = Ui.NavDestination(App.Save, id);
                        if (dest != null) App.Router.PushOrReturn(dest);
                    }, "ui.select");
                    if (c.NpcBlurbs.TryGetValue(npc, out var blurb))
                        Ui.TapTip(card, new GlossaryEntry { Id = "npc:" + npc, Term = label, Text = blurb }, acts: true);
                }
                else
                {
                    Ui.Caption(CampUnlocks.JoinHint(c, d.Npc), text, "dim");
                    string hint = CampUnlocks.JoinHint(c, d.Npc);
                    Ui.Tappable(card, () => App.Toast(hint), "ui.error");
                }
            }
        }

        /// <summary>A destination's tile name: camp-&lt;old row&gt; when open, locked-&lt;old row&gt; when closed.</summary>
        internal static string TileName(CampDestination d) =>
            (d.Open ? "camp-" : "locked-") + (d.Id == CampMenu.Diamonds ? "diamonds" : d.Label.ToLowerInvariant().Replace(' ', '-'));

        /// <summary>One destination's tile in <paramref name="grid"/>: opens its screen, or toasts why it's closed.</summary>
        internal static VisualElement Tile(VisualElement grid, CampDestination d)
        {
            var tile = Ui.El("kit-tile", grid);
            tile.name = TileName(d);
            tile.EnableInClassList("kit-tile--locked", !d.Open);
            var icon = d.Id != CampMenu.Shop && d.Npc != null ? tile.KindIcon(RowKind.Keeper, d.Npc + "-00") : tile.KindIcon(TileKind(d.Id), Art.UiIcon(TileIcon(d.Id)));
            // GG-T2767: the tile opens its place on a tap, so its badge explains itself on a long-press.
            if (!d.Open) RowIcon.Badge(icon, RowKind.Locked, "locked", acts: true);
            else if (d.Badge) RowIcon.Badge(icon, RowKind.New, "camp-new", acts: true);
            Ui.Marquee(Ui.Text(d.Label, "kit-tile-label", tile));
            if (!string.IsNullOrEmpty(d.Value)) Ui.Text(d.Value, "kit-tile-value", tile).name = "value";
            else if (!d.Open && !string.IsNullOrEmpty(d.Hint)) Ui.Text(d.Hint, "kit-tile-value", tile).name = "hint";
            string id = d.Id, hint = d.Hint;
            if (d.Open) Ui.Tappable(tile, () => { var dest = Ui.NavDestination(App.Save, id); if (dest != null) App.Router.PushOrReturn(dest); }, "ui.select");
            else Ui.Tappable(tile, () => App.Toast(hint), "ui.error");
            return tile;
        }

        /// <summary>The Craft or Journal button (GG-T2413: the kit's standard secondary button, not a tile): open if any member
        /// is, badged if any member waits, else padlocked and its tap toasts the group's first hint; it opens the group's
        /// <see cref="CampGroupScreen"/>. <paramref name="after"/> sets it a Kit.Gap from the button before it.</summary>
        private static VisualElement GroupButton(VisualElement row, List<CampDestination> dests, CampGroup group, bool after)
        {
            bool open = CampMenu.GroupOpen(dests, group);
            string label = group == CampGroup.Craft ? "Craft" : "Journal", hint = CampMenu.GroupHint(dests, group);
            var b = RowIcon.IconButton(label, group == CampGroup.Craft ? RowKind.Craft : RowKind.Codex,
                open ? (Action)(() => App.Router.PushOrReturn(new CampGroupScreen(group))) : () => App.Toast(hint),
                null, row, false, Art.UiIcon(group == CampGroup.Craft ? "hub-craft" : "hub-journal"));
            b.name = (open ? "camp-" : "locked-") + label.ToLowerInvariant();
            b.style.flexGrow = 1; b.style.flexBasis = 0; b.style.minWidth = 0;
            b.style.paddingLeft = b.style.paddingRight = Space.S16;
            b.style.marginLeft = after ? Kit.Gap : Space.S0;
            b.style.marginRight = b.style.marginTop = b.style.marginBottom = Space.S0;
            var icon = b.Q(className: RowIcon.Class);
            if (!open) RowIcon.Badge(icon, RowKind.Locked, "locked", acts: true); // GG-T2767
            else if (CampMenu.GroupBadge(dests, group)) RowIcon.Badge(icon, RowKind.New, "camp-new", acts: true);
            return b;
        }

        /// <summary>A destination's icon in the menu set (docs/ICONS.md, hub tiles and stations).</summary>
        internal static string TileIcon(string id)
        {
            switch (id)
            {
                case CampMenu.Campaign: return "hub-stage-select";
                case CampMenu.Diamonds: return "hub-diamond-store";
                case CampMenu.NewGamePlus: return "hub-new-game-plus";
                case CampMenu.Quit: return "hub-quit-to-title";
                case CampMenu.Blacksmith: case CampMenu.Alchemist: case CampMenu.Enchantress: case CampMenu.Aetherist: case CampMenu.Caravan:
                    return "station-" + id;
                default: return "hub-" + id;
            }
        }

        private static RowKind TileKind(string id)
        {
            switch (id)
            {
                case CampMenu.Shop: return RowKind.Shop;
                case CampMenu.Heroes: case CampMenu.Mercenaries: return RowKind.Hero;
                case CampMenu.Items: return RowKind.Item;
                case CampMenu.Talk: return RowKind.Talk;
                case CampMenu.Bounties: return RowKind.Bounty;
                case CampMenu.Quests: return RowKind.Quest;
                case CampMenu.Diamonds: return RowKind.Diamond;
                case CampMenu.Bestiary: return RowKind.Bestiary;
                case CampMenu.Codex: return RowKind.Codex;
                case CampMenu.Settings: return RowKind.Settings;
                case CampMenu.Summon: return RowKind.Summon;
                default: return RowKind.Station;
            }
        }

        /// <summary>GG-T2740: why Set up camp is refused on the road with no Camp Kit, in plain words.</summary>
        internal const string NoKitLine = "No Camp Kit, so you can't set up camp out here. You get one the first time you enter a region, " +
            "one for clearing every 5th stage of a region, and sometimes one from replaying a stage you've cleared.";

        /// <summary>GG-T2771: the Settlement entry the party is camped at in the region it travels, else null.</summary>
        private static EntryDef SettlementHere(ContentDb c, SaveData s)
        {
            var region = RegionScreen.NextRegion(c, s);
            return region != null ? Checkpoints.SettlementHere(c, s, region) : null;
        }

        /// <summary>GG-T2771: a tap on <paramref name="el"/> opens the glossary card for <paramref name="term"/> (none: inert).</summary>
        private static void TermTip(VisualElement el, string term) => Ui.TapTip(el, term, acts: false); // GG-T2766

        /// <summary>The banner's Rest. GG-T2740 (§34.3): on the road it places a camp first (<see cref="CampKits.MakeCamp"/>,
        /// spending a kit; refused with none); at a camp already made it is free. Then the party eats and sleeps
        /// (<see cref="CampRestService"/>: the meal; no Well Rested, that is a settlement Inn's).</summary>
        private void Rest()
        {
            var s = App.Save;
            bool placing = TravelRules.OnTheRoad(s);
            if (placing)
            {
                // GG-T2744 (§34.4): the camp is a checkpoint placed after the entry the party stands on in its region
                // (Checkpoints.MakeCamp: a new camp spends a kit, one already there is a free rest).
                var c = App.Content;
                var region = RegionScreen.NextRegion(c, s);
                var k = region != null ? Checkpoints.MakeCamp(c, s, region.Id, Checkpoints.StandingOn(c, s, region)) : CampKits.MakeCamp(s);
                if (!k.Ok) { App.Toast(NoKitLine, 3.5f); App.Audio.Sfx("ui.error"); return; }
            }
            // GG-T2771 (§34.5): camped at a settlement, the rest is a night at its Inn (Checkpoints.Rest: Well Rested too).
            var settlement = placing ? null : SettlementHere(App.Content, s);
            var r = settlement != null
                ? Checkpoints.Rest(App.Content, s, RegionScreen.NextRegion(App.Content, s).Id, settlement)
                : CampRestService.Rest(s, out _);
            // GG-T2687: the Inn's lead keeps what the rest said after it (the true wounds healed, what was restocked)
            if (settlement != null && r.Ok)
                r = Result.Success("A night at the Inn: the party is fully rested and Well Rested"
                    + (r.Message != null && r.Message.StartsWith(Checkpoints.RestedLine) ? r.Message.Substring(Checkpoints.RestedLine.Length) : ""));
            int left = CampKits.Count(s);
            App.Toast(placing && r.Ok ? $"Camp made ({left} Camp Kit{(left == 1 ? "" : "s")} left). {r.Message}" : r.Message);
            App.Audio.Sfx(r.Ok ? "battle.heal" : "ui.error");
            if (r.Ok) { App.Persist(); Refresh(); }
        }

        /// <summary>GG-T2618: ends the camp visit: the caravan sets out (<see cref="TravelRules.SetOut"/>) and the region list
        /// opens over a fresh hub.</summary>
        private void BreakCamp()
        {
            var (rid, nextKey) = NextStopAfter(App.Content, App.Save); // GG-T2679: leaving a settlement, the road opens on the stop after it
            TravelRules.SetOut(App.Save);
            App.Persist();
            App.Audio.Sfx("ui.select");
            if (App.Router.Home()) App.Router.Push(rid != null ? new RegionTravelScreen(rid, nextKey) : Ui.CampaignPage(App.Content, App.Save));
        }

        /// <summary>GG-T1335: Back at the hub root asks before it saves and goes to the Title; a second Back answers Cancel.</summary>
        public override bool OnBack()
        {
            Confirm.Show("Return to the title? Your progress is saved.", "Title", ToTitle);
            return false;
        }

        internal static void ToTitle()
        {
            App.Persist(); App.Save = null; App.Slot = -1; App.Router.ResetTo(new TitleScreen());
        }

        public static string ThemeFor(ContentDb c, SaveData s)
        {
            var list = c.CampaignStages();
            if (list.Count == 0) return "greenvalley";
            var st = list[Mathf.Clamp(s.HighestClearedStage + 1, 0, list.Count - 1)];
            return st.Theme ?? "greenvalley";
        }
    
        /// <summary>GG-T2983: the banner's meal line: what the party will eat at its next rest (a tap picks another), what it
        /// is fed on now, and Malnourished when it has gone too long without.</summary>
        private void MealLine(ContentDb c, SaveData s, VisualElement banner)
        {
            if (c == null || s == null || c.MealOrder.Count == 0) return;
            var fed = Meals.Fed(c, s);
            var chosen = Meals.Chosen(c, s);
            string text = Meals.Malnourished(s) ? $"Malnourished · next meal: {chosen?.Name}"
                : fed != null ? $"Fed: {fed.Name} ({s.FedBattles} battle{(s.FedBattles == 1 ? "" : "s")}) · next: {chosen?.Name}"
                : $"Next meal: {chosen?.Name}";
            var line = new Button(() => MealSheet(c, s)) { text = text, name = "camp-meal" };
            line.AddToClassList("btn");
            if (Meals.Malnourished(s)) line.AddToClassList("warn");
            banner.Add(line);
            Ui.TapTip(line, new GlossaryEntry { Id = "meal", Term = "Meals", Text = $"The party eats its chosen meal at each rest with Food (an Inn feeds it free). A meal's edge lasts {Meals.FedBattles} battles; {Meals.MalnourishedAfter} battles without one leaves the party Malnourished (-2 to every stat). Tap to choose the next meal." }, true);
        }

        /// <summary>GG-T2986: Hunt, while camped: up to <see cref="Hunting.MaxFights"/> fights against the region's game for
        /// meat (Food) and common materials, once per camp stay.</summary>
        private void HuntLine(ContentDb c, SaveData s, VisualElement banner)
        {
            var region = RegionScreen.NextRegion(c, s);
            if (TravelRules.OnTheRoad(s) || region == null) return;
            bool can = Hunting.CanHunt(c, s, region);
            if (!can && !s.HuntedSinceRest) return; // no game in this region
            var hunt = new Button(() =>
            {
                var stage = Hunting.NextFight(c, s, region);
                if (stage == null) { App.Toast("No game to be found here."); return; }
                App.Persist();
                App.Router.Push(new BattleScreen(stage.Id));
            }) { text = can ? "Hunt" : "Hunted: rest to hunt again", name = "camp-hunt" };
            hunt.AddToClassList("btn");
            Ui.SetEnabled(hunt, can);
            banner.Add(hunt);
            Ui.TapTip(hunt, new GlossaryEntry { Id = "hunt", Term = "Hunt", Text = $"Go after the region's game: up to {Hunting.MaxFights} fights against beasts for meat and pelts, claws and other common materials. The party can carry {Hunting.CarryLimit(s)} meat back as Food; the rest is left behind. One hunt per camp stay." }, true);
        }

        /// <summary>GG-T2983: picks the meal for the next rest.</summary>
        private void MealSheet(ContentDb c, SaveData s)
        {
            var sheet = Ui.Sheet("camp-meal-sheet");
            Ui.Para("Choose the next meal", sheet, "heading");
            foreach (var m in c.MealOrder)
            {
                string id = m.Id;
                bool picked = string.Equals(Meals.Chosen(c, s)?.Id, id, System.StringComparison.OrdinalIgnoreCase);
                var row = Ui.MenuRow(m.Name, picked ? "Chosen" : m.Effect, () =>
                {
                    Meals.Choose(s, id);
                    App.Persist();
                    Ui.CloseSheet(sheet);
                    App.Router.Replace(new HubScreen());
                }, sheet);
                row.name = "camp-meal-" + id;
                Ui.TapTip(row, new GlossaryEntry { Id = "meal-" + id, Term = m.Name, Text = m.Effect + $". Eaten at the next rest; lasts {Meals.FedBattles} battles." }, true);
            }
        }
}
}
