using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// The widget kit. Every screen composes these; nothing positions itself with magic pixel offsets
    /// except the battle board. All styling is in Theme.uss classes.
    /// </summary>
    public static partial class Ui
    {
        /// <summary>Rounds all four corners of <paramref name="e"/> to <paramref name="r"/>.</summary>
        public static void Round(VisualElement e, StyleLength r) =>
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;

        /// <summary>Rounds <paramref name="e"/> into a circle (an ellipse when it is not square).</summary>
        public static void Circle(VisualElement e) => Round(e, Length.Percent(50));

        public static VisualElement El(string classes = null, VisualElement parent = null)
        {
            var e = new VisualElement();
            AddClasses(e, classes);
            parent?.Add(e);
            return e;
        }

        public static void AddClasses(VisualElement e, string classes)
        {
            if (string.IsNullOrEmpty(classes)) return;
            bool heavy = false;
            foreach (var c in classes.Split(' '))
            {
                if (c.Length == 0) continue;
                e.AddToClassList(c);
                heavy |= HeavyClasses.Contains(c);
            }
            if (heavy) Fonts.UseHeavy(e);
        }

        /// <summary>Classes that used to be faux-bold in Theme.uss; they take the real Heavy cut instead (POL-A3).
        /// Fonts are runtime SDF assets, so USS can't reference them; the weight is applied here.</summary>
        private static readonly HashSet<string> HeavyClasses = new HashSet<string>
            { "t-heavy", "title", "h1", "h2", "window-title", "header-title", "btn", "tab--active", "role-badge", "pip", "kit-heading", "kit-name", "kit-section" };

        /// <summary>Heavy for elements a screen tagged with a heavy class outside these helpers, leaving any element
        /// whose font is already set inline (a Display headline) alone.</summary>
        public static void ApplyHeavy(VisualElement root)
        {
            root.Query<VisualElement>().Where(x => x.style.unityFontDefinition.keyword == StyleKeyword.Null && x.GetClasses().Any(HeavyClasses.Contains))
                .ForEach(Fonts.UseHeavy);
        }

        public static Label Text(string text, string classes = null, VisualElement parent = null)
        {
            // Content text that reaches a plain label still shows its [terms] as terms, never raw brackets (GG-T300).
            var l = new Label(GlossaryText.Highlight(text)) { enableRichText = true };
            l.pickingMode = PickingMode.Ignore;
            AddClasses(l, classes);
            parent?.Add(l);
            return l;
        }

        /// <summary>GG-T271/T305: makes a label one line that may shrink below its text; when it overflows it becomes the
        /// shared marquee (see <see cref="Convergence.App.Marquee"/>; every overflowing one-liner gets it, this only opts a
        /// label into shrinking).</summary>
        public static Label Marquee(Label label, bool grow = true) => Convergence.App.Marquee.Apply(label, grow);

        public static VisualElement Window(string title = null, VisualElement parent = null, string classes = null)
        {
            // GG-T454: a window right under a tab strip sits flush on it, so no screen has to zero its top margin.
            bool tabbed = parent != null && parent.childCount > 0 && parent[parent.childCount - 1].ClassListContains("tabs");
            var w = El("window " + (classes ?? "") + (tabbed ? " window--tabbed" : ""), parent);
            w.style.backgroundImage = new StyleBackground(Art.Window);
            TintWindow(w);
            // GG-T407: the theme's texture layer (absolute, picking-ignored, first child). A screen that clears and refills
            // a window drops it; the next geometry change (or theme apply) puts it back.
            WindowThemes.Dress(w);
            w.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                bool want = WindowThemes.Overlay(WindowThemes.Current).tex != null;
                bool has = w.hierarchy.childCount > 0 && w.hierarchy[0].ClassListContains(WindowThemes.OverlayClass);
                if (want != has) WindowThemes.Dress(w);
            });
            if (title != null) Text(title, "window-title", w);
            return w;
        }

        /// <summary>The window frame's inline colours (GG-T407, <see cref="WindowThemes.FrameSides"/>): a theme's own 1-3
        /// frame colours, or Classic's derived accent; cleared when the theme's Theme.uss block owns the frame.</summary>
        private static void TintWindow(VisualElement w)
        {
            var sides = WindowThemes.FrameSides(WindowThemes.Current, Art.ThemeAccent);
            StyleColor C(int i) => sides == null ? new StyleColor(StyleKeyword.Null) : new StyleColor(sides[i]);
            w.style.borderTopColor = C(0);
            w.style.borderLeftColor = C(1);
            w.style.borderRightColor = C(2);
            w.style.borderBottomColor = C(3);
        }

        /// <summary>
        /// Applies the active menu theme (Art.ApplyTheme) live to everything already on screen (GG-T185, GG-T407): puts the
        /// frame style's root class on <paramref name="root"/> (removing every other one) so Theme.uss's scoped
        /// <c>.theme-* .window/.tab/.btn</c> rules take over, re-tints every open window's frame, lays the theme's texture
        /// layer into every window and sets the default text colour. The gradient is repainted in place by Art.ApplyTheme.
        /// </summary>
        public static void ApplyMenuTheme(VisualElement root)
        {
            if (root == null) return;
            string mine = Art.ThemeUssClass;
            foreach (var c in WindowThemes.AllUssClasses) root.EnableInClassList(c, c == mine);
            var text = WindowThemes.TextColor;
            var stage = root.Q(className: "stage");
            if (stage != null) stage.style.color = text.HasValue ? new StyleColor(text.Value) : new StyleColor(StyleKeyword.Null);
            root.Query(className: "window").ForEach(w => { TintWindow(w); WindowThemes.Dress(w); });
        }

        /// <summary>The shared count stepper (GG-T1880): two equal square − and + buttons around the value as plain body
        /// text (GG-T2419). The caller names the buttons and enables them.</summary>
        public static Label Stepper(VisualElement parent, string value, Action onMinus, Action onPlus, out Button minus, out Button plus, string tone = null)
        {
            minus = Button("−", onMinus, "btn--small stepper-btn", parent);
            var n = Text(value, "kit-name stepper-value " + (tone ?? ""), parent);
            plus = Button("+", onPlus, "btn--small stepper-btn", parent);
            return n;
        }

        /// <summary>A button. <paramref name="confirmTap"/> makes it select-then-confirm like a menu row (GG-T1942,
        /// <see cref="ConfirmTap"/>): for a button that runs an action with no confirm step of its own.</summary>
        public static Button Button(string text, Action onClick, string classes = null, VisualElement parent = null, bool confirmTap = false)
        {
            var b = new KitButton { text = text };
            void Run() { GameApp.I?.Audio?.Sfx(confirmTap ? "ui.confirm" : "ui.click"); onClick?.Invoke(); }
            b.clickable.clickedWithEventInfo += evt =>
            {
                if (confirmTap && !ConfirmTap(b, evt, Run)) return;
                Run();
            };
            b.AddToClassList("btn");
            Fonts.UseHeavy(b);
            AddClasses(b, classes);
            Pressable(b);
            parent?.Add(b);
            return b;
        }

        /// <summary>
        /// The one press feel every tappable thing shares (owner direction 2026-10-11): on touch it sinks — drops a few
        /// pixels onto its lip, shrinks, darkens — with a soft press tick; on release it springs back. Disabled things
        /// don't sink. Styling lives in Theme.uss (.pressable / .is-pressed); this only toggles the state.
        /// </summary>
        public static T Pressable<T>(T e, bool sound = true) where T : VisualElement
        {
            if (e.ClassListContains("pressable")) return e;
            e.AddToClassList("pressable");
            void Release()
            {
                if (!e.ClassListContains("is-pressed")) return;
                e.RemoveFromClassList("is-pressed");
                e.AddToClassList("is-released");
                e.schedule.Execute(() => e.RemoveFromClassList("is-released")).StartingIn(140);
            }
            e.RegisterCallback<PointerDownEvent>(_ =>
            {
                if (!e.enabledInHierarchy || e.ClassListContains("btn--disabled") || e.ClassListContains("menu-row--disabled")) return;
                e.RemoveFromClassList("is-released");
                e.AddToClassList("is-pressed");
                if (sound) GameApp.I?.Audio?.Sfx("ui.press", 0.55f);
            }, TrickleDown.TrickleDown);
            e.RegisterCallback<PointerUpEvent>(_ => Release(), TrickleDown.TrickleDown);
            e.RegisterCallback<PointerLeaveEvent>(_ => Release());
            e.RegisterCallback<PointerCancelEvent>(_ => Release());
            e.RegisterCallback<PointerCaptureOutEvent>(_ => Release());
            return e;
        }

        /// <summary>A tappable card/cell (party card, bestiary thumb, bar cell): the shared press feel plus a click handler.
        /// <paramref name="confirmTap"/> makes it select-then-confirm (GG-T1942, <see cref="ConfirmTap"/>): for a list card
        /// whose tap runs an action.</summary>
        public static T Tappable<T>(T e, Action onClick, string sfx = "ui.click", bool confirmTap = false) where T : VisualElement
        {
            Pressable(e);
            e.RegisterCallback<ClickEvent>(click =>
            {
                try
                {
                    void Run() { if (sfx != null) GameApp.I?.Audio?.Sfx(sfx); onClick?.Invoke(); }
                    if (confirmTap && !ConfirmTap(e, click, Run)) return;
                    Run();
                }
                catch (Exception ex) { Debug.LogException(ex); }
            });
            return e;
        }

        public static void SetEnabled(Button b, bool enabled)
        {
            b.SetEnabled(enabled);
            b.EnableInClassList("btn--disabled", !enabled);
        }

        /// <summary>The page title (kit role, GG-T454): back button, title (with an optional one-line subtitle under it, e.g. a
        /// station's level), the currency strip (<see cref="Currencies"/> fills it). The bar spans the stage; its contents
        /// line up with the windows below (Kit.Gutter). <paramref name="onHome"/> adds the Home emblem button after Back (GG-T1335).</summary>
        public static VisualElement Header(string title, Action onBack, VisualElement parent, out VisualElement currencies, string subtitle = null, Action onHome = null)
        {
            var h = El("header", parent);
            // The bar spans the stage; its back button, title and gold line up with the content column (GG-T398).
            h.style.paddingLeft = h.style.paddingRight = Fit.Inset + Kit.Gutter;
            // GG-T483: under a notch the bar's band reaches up to the screen's top edge, its controls staying below the inset.
            if (GameApp.SafeTop > 0f)
            {
                h.style.marginTop = -GameApp.SafeTop;
                h.style.paddingTop = GameApp.SafeTop;
                h.style.minHeight = Kit.HeaderHeight + GameApp.SafeTop;
            }
            // GG-T738 (§26.7): the back button is the Back kind emblem, not a "‹" glyph.
            if (onBack != null) RowIcon.IconButton(null, RowKind.Back, onBack, "btn--small btn--icon", h).name = "back";
            if (onHome != null) RowIcon.IconButton(null, RowKind.Home, onHome, "btn--small btn--icon", h).name = "home";
            if (subtitle == null) Text(title, "header-title shadow", h);
            else
            {
                var titles = El("header-titles", h);
                Text(title, "header-title shadow", titles);
                var sub = Text(subtitle, "header-sub", titles);
                sub.name = "header-sub";
                Marquee(sub);
            }
            currencies = El("header-currencies", h);
            currencies.name = "header-currencies";
            return h;
        }

        /// <summary>GG-T1361: fills a header's currency strip with what <paramref name="s"/> holds. Gold is pinned last, so it sits
        /// at the header's right edge (GG-T1858); to its left come <paramref name="talk"/> (a station's Talk button), the Shards
        /// button (tapping it runs <paramref name="onShards"/>, the Shard Store) and the
        /// Summon Tickets (earned plus bought, <see cref="SummonTickets.Have"/>, the count the Summon page shows); a zero Shards or Tickets chip stays hidden unless <paramref name="showZeroShards"/> or
        /// <paramref name="showZeroTickets"/> says this page spends it (GG-T1879). The Talk button keeps its label and never folds. When the header runs short of room the chips drop to icon plus number, then fold into one "+N" chip
        /// that toasts what it holds; gold never moves. Rebuilds the strip each call, so a refresh shows the new balances.</summary>
        public static void Currencies(VisualElement bar, SaveData s, Action onShards = null, Button talk = null, bool showZeroShards = false, bool showZeroTickets = false)
        {
            if (bar == null) return;
            bar.Clear();
            if (s == null) return;
            var chips = new List<(VisualElement chip, Label label, string full, string compact, string said)>();
            if (talk != null) bar.Add(talk);
            if (DiamondExchange.Have(s) > 0 || showZeroShards)
            {
                var shards = RowIcon.IconButton(Count(DiamondExchange.Have(s)), RowKind.Diamond, onShards, "btn--small", bar, tex: Art.UiIcon("cur-shards"));
                shards.name = "header-shards";
                shards.tooltip = ShardText.Store;
                if (onShards == null) shards.pickingMode = PickingMode.Ignore;
                TapTip(shards, "aetherite_shard", acts: onShards != null); // GG-T2788: a long-press when the tap opens the store
                chips.Add((shards, shards.Q<Label>(), Count(DiamondExchange.Have(s)), Count(DiamondExchange.Have(s)), $"{ShardText.Plural} {Count(DiamondExchange.Have(s))}"));
            }
            if (SummonTickets.Have(s) > 0 || showZeroTickets)
            {
                int t = SummonTickets.Have(s);
                var tickets = RowIcon.IconButton($"{Count(t)} Ticket{(t == 1 ? "" : "s")}", RowKind.New, null, "btn--small", bar, tex: Art.UiIcon("cur-summon-tickets"));
                tickets.name = "header-tickets";
                tickets.pickingMode = PickingMode.Ignore;
                TapTip(tickets, "summon_ticket", acts: false); // GG-T2788: the chip does nothing else, so a tap tips it
                chips.Add((tickets, tickets.Q<Label>(), $"{Count(t)} Ticket{(t == 1 ? "" : "s")}", Count(t), $"{Count(t)} Ticket{(t == 1 ? "" : "s")}"));
            }
            var more = RowIcon.IconButton($"+{chips.Count}", RowKind.Menu, null, "btn--small", bar);
            more.name = "header-more";
            more.style.display = DisplayStyle.None;
            foreach (var c in chips) { var ci = c.chip.Q(className: RowIcon.Class); ci.style.width = ci.style.height = Size.IconInline; }
            GoldReadout(bar, s.Gold);

            int mode = 0;
            void Apply()
            {
                foreach (var c in chips)
                {
                    c.chip.style.display = mode == 2 ? DisplayStyle.None : DisplayStyle.Flex;
                    if (c.label != null)
                    {
                        string text = mode == 1 ? c.compact : c.full;
                        c.label.text = text;
                        c.label.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
                    }
                }
                more.style.display = mode == 2 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            more.clicked += () => GameApp.I?.Toast(string.Join("   ", chips.Select(c => c.said).Where(x => !string.IsNullOrEmpty(x))));
            float lastWidth = -1f;
            void Fit(GeometryChangedEvent _)
            {
                var h = bar.parent;
                if (h == null || float.IsNaN(h.layout.width) || h.layout.width <= 0f) return;
                if (Math.Abs(h.layout.width - lastWidth) > 0.5f) { lastWidth = h.layout.width; mode = 0; Apply(); return; }
                float budget = (h.layout.width - h.resolvedStyle.paddingLeft - h.resolvedStyle.paddingRight) * 0.6f;
                if (mode < 2 && bar.layout.width > budget) { mode++; Apply(); }
            }
            bar.RegisterCallback<GeometryChangedEvent>(Fit);
            bar.schedule.Execute(() => bar.parent?.RegisterCallback<GeometryChangedEvent>(Fit));
        }

        /// <summary>The hub's bottom nav (kit role, GG-T1590, BIBLE §11.3): Home, Journey, Heroes, Recruit and Shop off
        /// <see cref="NavBadges.Tabs"/>, sharing the stage's width, each <see cref="Kit.NavHeight"/> tall. Under a gesture
        /// bar its band reaches the screen's bottom edge, its tabs staying above the inset (like <see cref="Header"/>). The
        /// lit tab is the page directly above the hub on the stack (<paramref name="current"/> with no hub on it); a
        /// locked tab is dimmed with a padlock and its tap only toasts why.</summary>
        public static VisualElement NavBar(VisualElement parent, GameScreen current)
        {
            var app = GameApp.I;
            var bar = El("kit-navbar", parent);
            bar.name = "navbar";
            if (GameApp.SafeBottom > 0f)
            {
                bar.style.marginBottom = -GameApp.SafeBottom;
                bar.style.paddingBottom = GameApp.SafeBottom;
                bar.style.minHeight = Kit.NavHeight + GameApp.SafeBottom;
            }
            string lit = NavLit(app.Router, current);
            foreach (var tab in NavBadges.Tabs(app.Content, app.Save, app.Settings))
            {
                var t = El("kit-navtab", bar);
                t.name = "nav-" + tab.Id;
                t.EnableInClassList("kit-navtab--active", tab.Id == lit);
                t.EnableInClassList("kit-navtab--locked", !tab.Open);
                // GG-T3620: Journey is the hub button's compass here too; crossed swords mean a fight.
                var icon = t.KindIcon(NavKind(tab.Id), Art.UiIcon(tab.Id == CampMenu.Campaign ? "hub-stage-select" : "nav-" + tab.Id));
                if (!tab.Open) RowIcon.Badge(icon, RowKind.Locked, "locked", acts: true); // GG-T2767
                Marquee(Text(tab.Label, "kit-navtab-label", t));
                // GG-T2792: the "!" only flags news on the tab's screen, whose own New badges tip; the tab's tap goes there.
                if (!string.IsNullOrEmpty(tab.Badge)) NoTip(Badge(tab.Badge, t, "kit-navtab-badge"), "flags news on the tab's screen, whose New badges explain it").name = "nav-badge";
                string id = tab.Id, hint = tab.Hint;
                if (tab.Open) Tappable(t, () => NavGo(app, id));
                else Tappable(t, () => app.Toast(hint), "ui.error");
            }
            return bar;
        }

        private static RowKind NavKind(string id)
        {
            switch (id)
            {
                case CampMenu.Campaign: return RowKind.Place;
                case CampMenu.Heroes: return RowKind.Hero;
                case CampMenu.Summon: return RowKind.New;
                case CampMenu.Shop: return RowKind.Shop;
                default: return RowKind.Home;
            }
        }

        /// <summary>The tab the page directly above the hub belongs to; Home on the hub itself or a page no tab owns.</summary>
        private static string NavLit(ScreenRouter router, GameScreen current)
        {
            GameScreen above = current, prev = null;
            foreach (var s in router.Stack)
            {
                if (s is HubScreen) { above = prev; break; }
                prev = s;
            }
            switch (above)
            {
                case StageSelectScreen _: case StageConfirmScreen _: case RegionTravelScreen _: return CampMenu.Campaign;
                case HeroTrailPage _: case ItemsScreen _: return CampMenu.Heroes; // every page of the drill-down; the bag is the hero's own gear
                case SummonScreen _: case SummonHistoryScreen _: case MercenaryScreen _: return CampMenu.Summon;
                case ShopHubScreen _: case MerchantPage _: case ShopScreen _: case DiamondStoreScreen _: case SeasonPassScreen _: return CampMenu.Shop;
                default: return NavBadges.Home;
            }
        }

        /// <summary>Home goes back to the hub; every other tab opens its page one step above a fresh hub, so Back from it
        /// lands on the hub. GG-T2746: on the road (<see cref="TravelRules.OnTheRoad"/>) the hub is shut, so the region list
        /// goes under the tab's page and Back from it lands there. Nothing happens while a timed paywall job plays out
        /// (<see cref="ScreenRouter.Home"/>).</summary>
        private static void NavGo(GameApp app, string id)
        {
            var dest = NavDestination(app.Save, id);
            if (!app.Router.Home()) return;
            if (TravelRules.OnTheRoad(app.Save) && id != CampMenu.Campaign) app.Router.Push(CampaignPage(app.Content, app.Save));
            if (dest != null) app.Router.Push(dest);
        }

        /// <summary>The page a Camp destination (a <see cref="CampMenu"/> id) opens, shared by the nav tabs and the hub's
        /// tiles and group menus: Heroes opens Abilities while a skill waits to be trained, else its root; Shop opens the
        /// Merchant's vendor screen once he has joined (GG-T2223), else the Shop hub (GG-T1637). Null for a destination
        /// that is an action rather than a page (Inn, New Game+,
        /// Save &amp; Quit) or an unknown id.</summary>
        internal static GameScreen NavDestination(SaveData s, string id)
        {
            switch (id)
            {
                case CampMenu.Campaign: return CampaignPage(GameApp.I.Content, s);
                case CampMenu.Crucible: return new CrucibleScreen();
                case CampMenu.Heroes:
                    if (Training.Step(s)) return new AbilitiesScreen(Training.First(GameApp.I.Content, s)?.Hero.ClassId ?? s.Party.FirstOrDefault());
                    // GG-T2061: new gear in the bag opens on its own page, for the hero and slot it upgrades.
                    var gear = AutoEquip.FirstNew(GameApp.I.Content, s);
                    return gear != null ? new EquipItemPage(gear.Value.Hero.ClassId, gear.Value.Pick.Slot, gear.Value.Pick.Item.Id) : (GameScreen)new HeroesPage();
                case CampMenu.Summon: return !CampUnlocks.SummonOpen(s) && Mercenaries.Open(s) ? new MercenaryScreen() : (GameScreen)new SummonScreen();
                case CampMenu.Shop: // GG-T2746: the Merchant trades at camp; on the road the Shop tab opens the Shop hub
                    return CampUnlocks.NpcOpen(s, CampNpcs.Merchant) && !TravelRules.OnTheRoad(s) ? new MerchantPage() : (GameScreen)new ShopHubScreen();
                case CampMenu.Diamonds: return new DiamondStoreScreen();
                case CampMenu.Mercenaries: return new MercenaryScreen();
                case CampMenu.Items: return new ItemsScreen();
                case CampMenu.Blacksmith: return new BlacksmithPage(); // GG-T2224
                case CampMenu.Alchemist: return new AlchemistPage(); // GG-T2225
                case CampMenu.Enchantress: return new EnchantressPage(); // GG-T2226
                case CampMenu.Aetherist: return new AetheristPage(); // GG-T2225
                case CampMenu.Caravan: return new CaravanScreen();
                case CampMenu.Talk: return new TalkScreen();
                case CampMenu.Quests: return new QuestScreen();
                case CampMenu.Bounties: return new BountyScreen();
                case CampMenu.Bestiary: return new BestiaryScreen();
                case CampMenu.Codex: return new CodexScreen();
                case CampMenu.Settings: return new SettingsScreen();
                default: return null;
            }
        }

        /// <summary>GG-T1739 (BIBLE §28): what the Journey tab and the hub's Continue open: the road of the next region
        /// (<see cref="RegionScreen.NextRegion"/>), or stage select while no region is left.</summary>
        internal static GameScreen CampaignPage(ContentDb c, SaveData s)
        {
            // GG-T2608 (§34.2): the region stage list of the next entry replaces the region map; GG-T2843: its road
            // (RegionTravelScreen) replaces the list (retired, GG-T2845).
            var region = RegionScreen.NextRegion(c, s);
            return region != null ? new RegionTravelScreen(region.Id) : (GameScreen)new StageSelectScreen();
        }

        // ── The menu kit (GG-T454, Tokens.cs Kit): the builders every menu screen lays itself out with ──────────────

        /// <summary>A page's body under its <see cref="Header"/>: the centred content column, padded so each window (with its
        /// own S8 margin) sits <see cref="Kit.Gutter"/> from the stage edge and <see cref="Kit.Gap"/> from the header, the
        /// other windows and the bottom. Every menu page lays its windows into this.</summary>
        public static VisualElement PageBody(VisualElement col)
        {
            var body = El("col grow", col);
            body.name = "page-body";
            // The column is the whole stage on every aspect (GG-T550), so a tablet's windows fill its width like the hub's.
            Fit.Columnize(body, Kit.Gutter - Space.S8);
            body.style.paddingTop = body.style.paddingBottom = Kit.Gap - Space.S8;
            return body;
        }

        /// <summary>A window holding a block of content (an intro, a form, a summary). <paramref name="fill"/> = it takes the
        /// column's leftover height (and shares it evenly with any other filling window).</summary>
        public static VisualElement Panel(VisualElement parent, string title = null, bool fill = false, string name = null)
        {
            var w = Window(title, parent, fill ? "window--fill" : null);
            if (name != null) w.name = name;
            return w;
        }

        /// <summary>A window holding a scrolling list that fills the column's leftover height (two of them split it evenly).
        /// Returns the list's content container, where rows and cards go.</summary>
        public static VisualElement ListPanel(VisualElement parent, string title = null, string name = null) =>
            ListPanel(parent, title, out _, name);

        public static VisualElement ListPanel(VisualElement parent, string title, out ScrollView scroll, string name = null)
        {
            var w = Panel(parent, title, true, name);
            scroll = List(w);
            // A short list's rows grow into the panel's spare height, capped (Theme.uss .list--fill), so the screen has no
            // dead band under them (GG-T654, POL-C9); a long list scrolls as before.
            scroll.AddToClassList("list--fill");
            var sv = scroll;
            sv.contentViewport.RegisterCallback<GeometryChangedEvent>(_ => FillViewport(sv));
            // Rows added after the viewport settles (a refresh, a late-built list) still pick their spacing.
            sv.contentContainer.RegisterCallback<GeometryChangedEvent>(_ => FillViewport(sv));
            return scroll.contentContainer;
        }

        /// <summary>GG-T654: a column list's content is at least its viewport's height, so its rows have spare height to
        /// grow into (USS can't size it: a percent of the viewport didn't resolve through the ScrollView's own wrapper). A
        /// grid (row-wrap content, e.g. the Bestiary) opts out and drops the fill class, so its cells never stretch.</summary>
        private static void FillViewport(ScrollView s)
        {
            if (s.ClassListContains("list--empty") || s.ClassListContains(ListTopClass)) { s.RemoveFromClassList("list--fill"); s.contentContainer.style.minHeight = StyleKeyword.Null; return; }
            float h = s.contentViewport.layout.height;
            if (float.IsNaN(h) || h <= 0f) return;
            bool column = s.contentContainer.resolvedStyle.flexDirection == FlexDirection.Column;
            s.EnableInClassList("list--fill", column);
            s.contentContainer.style.minHeight = column ? new StyleLength(Mathf.Floor(h)) : new StyleLength(StyleKeyword.Null);
            // Rows stop growing at two targets (--row-fill-max); a list of rows too short to fill even then spreads the rest
            // evenly between them instead of leaving one dead band under the last (no effect once the list scrolls). A
            // list mixing rows with an intro, heading or note stays at its own pitch from the top (GG-T3839): spreading it
            // parted a heading from its rows and a price note from the piece it prices. A list with an empty-state message
            // and no rows stays top-aligned: that message grows into the spare height itself.
            var kids = s.contentContainer.Children().ToList();
            bool anyRow = column && kids.Any(IsFillRow);
            bool rowsOnly = anyRow && kids.All(IsFillRow);
            bool empty = kids.Any(k => k.ClassListContains("kit-empty"));
            if (anyRow && !rowsOnly && !empty) s.RemoveFromClassList("list--fill");
            s.contentContainer.style.justifyContent = rowsOnly ? new StyleEnum<Justify>(Justify.SpaceEvenly) : new StyleEnum<Justify>(StyleKeyword.Null);
        }

        /// <summary>Class of a list that opts out of <see cref="FillViewport"/> (<see cref="TopAligned"/>).</summary>
        public const string ListTopClass = "list--top";

        /// <summary>GG-T2417: a list of tall tappable cards (the Party tab) keeps its cards at the card's own 24-px pitch from
        /// the top: no spare-height spreading (a dead band under the title) and no row cap (.list--fill caps a pressable
        /// at --row-fill-max, which clipped a card's last row into the next card).</summary>
        public static void TopAligned(ScrollView s)
        {
            s.AddToClassList(ListTopClass);
            s.RemoveFromClassList("list--fill");
            s.contentContainer.style.minHeight = StyleKeyword.Null;
            s.contentContainer.style.justifyContent = StyleKeyword.Null;
        }

        private static bool IsFillRow(VisualElement e) =>
            e is Button || e.ClassListContains("menu-row") || e.ClassListContains("card") || e.ClassListContains("pressable");

        /// <summary>The detail pane under a list: as tall as what it shows, at most <see cref="Kit.DetailMaxPct"/>% of the
        /// column, then it scrolls inside itself. Returns its content container (clear and refill it on selection).</summary>
        public static VisualElement DetailPanel(VisualElement parent, string name = null)
        {
            var w = Window(null, parent, "window--detail");
            if (name != null) w.name = name;
            var sv = new ScrollView(ScrollViewMode.Vertical);
            sv.AddToClassList("list");
            sv.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            sv.touchScrollBehavior = ScrollView.TouchScrollBehavior.Clamped;
            w.Add(sv);
            return sv.contentContainer;
        }

        /// <summary>The action bar at the foot of a screen (a total, then the commit button). Returns its row.</summary>
        public static VisualElement Footer(VisualElement parent, string name = null)
        {
            var w = Window(null, parent);
            if (name != null) w.name = name;
            return El("kit-footer", w);
        }

        /// <summary>A row of buttons inside a window or card; they wrap, 24 px apart and 24 px in from the text column.</summary>
        public static VisualElement Actions(VisualElement parent) => El("kit-actions", parent);

        /// <summary>Set the margins a layout computes at build time (a grid's half gutter, an icon's gap); only the sides given change.</summary>
        public static void Margin(VisualElement e, float? left = null, float? top = null, float? right = null, float? bottom = null)
        {
            if (left.HasValue) e.style.marginLeft = left.Value;
            if (top.HasValue) e.style.marginTop = top.Value;
            if (right.HasValue) e.style.marginRight = right.Value;
            if (bottom.HasValue) e.style.marginBottom = bottom.Value;
        }

        /// <summary>GG-T1887 (X4, X7), GG-T1898: a soft dark plate behind text over the backdrop art keeps it at 4.5:1.</summary>
        public static void Scrim(Label l)
        {
            l.style.backgroundColor = Palette.Ink.WithA(0.6f);
            Ui.Pad(l, Space.S16, Space.S4, Space.S16, Space.S4);
            Round(l, Space.S8);
        }

        /// <summary>Set the padding a layout computes at build time; only the sides given change.</summary>
        public static void Pad(VisualElement e, float? left = null, float? top = null, float? right = null, float? bottom = null)
        {
            if (left.HasValue) e.style.paddingLeft = left.Value;
            if (top.HasValue) e.style.paddingTop = top.Value;
            if (right.HasValue) e.style.paddingRight = right.Value;
            if (bottom.HasValue) e.style.paddingBottom = bottom.Value;
        }

        /// <summary>A group header ("Weapon", "Under way"): caption size, gold, flush with the window's left edge.</summary>
        public static Label Section(string text, VisualElement parent)
        {
            var l = Text(text, "kit-section", parent);
            if (parent != null && parent.childCount == 1) l.AddToClassList("kit-section--first");
            return l;
        }

        /// <summary>What an empty list or pane says ("Nothing to sell."): body size, dim, centred.</summary>
        public static Label Empty(string text, VisualElement parent) => Text(text, "kit-empty", parent);

        /// <summary>GG-T1883 (POL-C9): what a <see cref="ListPanel"/> with nothing in it shows instead of one line in a
        /// full-height window: the window stops filling the column and is as tall as its content, the kind's emblem then
        /// <paramref name="text"/>. Returns the state; put its next action in <c>Ui.Actions(state)</c>.</summary>
        public static VisualElement EmptyState(VisualElement list, RowKind icon, string text, string name = null)
        {
            for (var e = list; e != null; e = e.parent)
            {
                if (e is ScrollView sv) sv.AddToClassList("list--empty");
                if (!e.ClassListContains("window--fill")) continue;
                e.RemoveFromClassList("window--fill");
                e.AddToClassList("window--empty");
                break;
            }
            var state = El("kit-empty-state", list);
            if (name != null) state.name = name;
            var line = El("kit-empty-state__line", state);
            Para(text, line);
            line.KindIcon(icon);
            return state;
        }

        /// <summary>A heading (48): a window-level or detail pane's title. <paramref name="tone"/>: gold, dim, good, bad, a rarity class.</summary>
        public static Label Heading(string text, VisualElement parent, string tone = null) => Text(text, "kit-heading " + (tone ?? ""), parent);

        /// <summary>Display text (GG-T1769): a front-door wordmark (the Title's, the Splash's fallback) or a story's title (the
        /// crawl's), in the display face (Cinzel). Not a page title: a page's title is <see cref="Header"/>.
        /// <paramref name="wordmark"/> = the wordmark size, else a story heading. <paramref name="tone"/>: shadow, gold, dim, a USS class.</summary>
        public static Label Display(string text, VisualElement parent, string tone = null, bool wordmark = true)
        {
            var l = Text(text, (wordmark ? "title " : "h1 ") + (tone ?? ""), parent);
            Fonts.UseDisplay(l);
            return l;
        }

        /// <summary>A card's name (body size, heavy).</summary>
        public static Label Name(string text, VisualElement parent, string tone = null) => Text(text, "kit-name " + (tone ?? ""), parent);

        /// <summary>A sentence or paragraph (body size, wraps). Anything that wraps is body text (POL-A2).</summary>
        public static Label Para(string text, VisualElement parent, string tone = null) => Text(text, "kit-text " + (tone ?? ""), parent);

        /// <summary>One line of meta ("Lv 3 · HP 120", "Spent 2"): caption size; a line too long for its space scrolls (marquee).</summary>
        public static Label Caption(string text, VisualElement parent, string tone = null) => Text(text, "kit-caption " + (tone ?? ""), parent);

        /// <summary>A row's note: a sentence under a menu row (an ability's description, a stage's drops), indented to the
        /// row's label. Body size, dim unless <paramref name="tone"/> says otherwise.</summary>
        public static Label Note(string text, VisualElement parent, string tone = "dim")
        {
            var l = Para(text, parent, tone);
            l.AddToClassList("kit-note");
            return l;
        }

        /// <summary>A read-only fact: a caption label in a fixed column, then its value in body text (wraps). For facts a
        /// player reads, not picks (Status gear, bestiary knowledge, a Crucible rule); a pickable line is a <see cref="MenuRow"/>.</summary>
        public static VisualElement Field(string label, string value, VisualElement parent, string tone = null, string name = null)
        {
            var row = El("kit-field", parent);
            if (name != null) row.name = name;
            Text(label, "kit-field__label", row);
            var v = Text(value ?? "", "kit-field__value " + (tone ?? ""), row);
            v.name = "value";
            return row;
        }

        /// <summary>A list card (kit role): its thumbnail (<see cref="Thumb"/>; none for
        /// a null <paramref name="classId"/>), then a column with the card's name (none for a null <paramref name="name"/>).
        /// Returns the card; <paramref name="col"/> takes its other lines. <paramref name="cls"/> adds classes to the card.</summary>
        public static VisualElement Card(VisualElement parent, string classId, string name, out VisualElement col, string cardName = null,
            string cls = null)
        {
            var card = El(cls == null ? "card kit-card" : "card kit-card " + cls, parent);
            if (cardName != null) card.name = cardName;
            if (classId != null) Thumb(classId, card);
            col = ShrinkCol(card);
            if (name != null) Name(name, col);
            return card;
        }

        /// <summary>GG-T3333: lets <paramref name="e"/> shrink below its content's width inside a row (flex-shrink 1, min-width 0),
        /// so a long line marquees or wraps instead of pushing its neighbours off the card; <paramref name="grow"/> also lets it
        /// take the row's spare width. Returns <paramref name="e"/>.</summary>
        public static T Shrink<T>(T e, bool grow = false) where T : VisualElement
        {
            if (grow) e.style.flexGrow = 1;
            e.style.flexShrink = 1; e.style.minWidth = 0;
            return e;
        }

        /// <summary>GG-T3333: the growing, shrinking column a card or row puts beside its picture (<see cref="Shrink"/>).</summary>
        public static VisualElement ShrinkCol(VisualElement parent) => Shrink(El("col grow", parent));

        public static string Gold(int g) => PlayerFormat.Gold(g);
        /// <summary>GG-T2409: the one gold readout (R1): the coin icon at the inline icon size, then the count as
        /// <see cref="Gold"/> writes it ("5,000 G") in the header-gold style. The hub and sub-page headers
        /// (<see cref="Currencies"/>) and the battle header add it the same way; returns the label so a live count can update it.</summary>
        public static Label GoldReadout(VisualElement bar, int gold)
        {
            var icon = RowIcon.SetIcon("cur-gold", "header-gold-icon");
            icon.name = "header-gold-icon";
            icon.style.width = icon.style.height = Size.IconInline;
            bar.Add(icon);
            var label = Text(Gold(gold), "header-gold shadow", bar);
            label.name = "header-gold";
            return label;
        }

        /// <summary>A whole count with thousands commas ("1,250"), the same on every device (<see cref="PlayerFormat.Count"/>).</summary>
        public static string Count(int n) => PlayerFormat.Count(n);

        /// <summary>FF-style menu row: optional icon, label, right-aligned value, flush left: no pointing-hand cursor and
        /// no gutter for one on any platform (GG-T2763); the selected row's pressed-in well is the focus mark. Select-then-confirm (GG-T1923): a tap on a row that isn't selected selects it (it shows
        /// pressed in); a tap on the selected row runs it. A mouse selects by hovering, so its click runs the row at once
        /// (automation taps are mouse events too).</summary>
        public static VisualElement MenuRow(string label, string value, Action onClick, VisualElement parent, Texture2D icon = null, bool enabled = true)
        {
            var row = El("menu-row", parent);
            if (icon != null)
            {
                var ic = El("menu-icon", row);
                ic.style.backgroundImage = new StyleBackground(icon);
            }
            var l = Text(label, "menu-label", row);
            l.name = "label";
            // The label is one line (.menu-label is nowrap, GG-T2811): TextFit shrinks it, then marquees it. A one-word
            // label ("Blacksmith", "Enchantress") keeps its width and the value beside it gives way and scrolls instead (GG-T395).
            bool oneWord = !string.IsNullOrEmpty(label) && label.IndexOf(' ') < 0;
            if (oneWord) l.style.flexShrink = 0f;
            var v = Text(value ?? "", "menu-value", row);
            v.name = "value";
            // A value (price, count, "Lv 1 · 5 waves") stays on one line: never squeezed below its text, never wider
            // than 55% of the row; longer ones scroll (GG-T271).
            Marquee(v, false);
            v.style.flexShrink = oneWord ? 1f : 0f;
            // In px from the row's width: a percent max-width on a text node resolves against the wrong base (GG-T305).
            row.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                float cap = Mathf.Floor(row.contentRect.width * 0.55f);
                if (cap > 0 && Mathf.Abs(v.resolvedStyle.maxWidth.value - cap) > 0.5f) v.style.maxWidth = cap;
            });
            row.EnableInClassList("menu-row--disabled", !enabled);
            Pressable(row);
            row.RegisterCallback<PointerEnterEvent>(e => { if (enabled && IsMouse(e.pointerType)) Select(row); });
            row.RegisterCallback<ClickEvent>(click =>
            {
                try
                {
                    if (!enabled) { Select(row); GameApp.I?.Audio?.Sfx("ui.error"); return; }
                    if (!row.ClassListContains("menu-row--selected") && !IsMouse(click.pointerType)) { Select(row); GameApp.I?.Audio?.Sfx("ui.select"); return; }
                    Select(row);
                    GameApp.I?.Audio?.Sfx("ui.confirm");
                    onClick?.Invoke();
                }
                catch (Exception e) { Debug.LogException(e); }
            });
            return row;
        }

        private static bool IsMouse(string pointerType) => pointerType == UnityEngine.UIElements.PointerType.mouse;

        private static VisualElement tapSelected;

        /// <summary>Select-then-confirm for a list card or an action button (GG-T1942), the way <see cref="MenuRow"/> does it:
        /// a tap on it while it isn't selected selects it (it shows pressed in, <c>.tap--selected</c>, with <c>ui.select</c>)
        /// and returns false; a tap on the selected one returns true, so the caller runs it. One card or button is selected
        /// at a time across the screen. A mouse click (and an automation tap, a mouse event) or a keyboard submit returns
        /// true at once. GG-T2764: given <paramref name="run"/>, the first tap also raises the thumb-reach OK bar
        /// (<see cref="Commit"/>) whose OK runs it; a commit marked <c>always</c> asks for OK on a mouse click and a keyboard
        /// submit too (it replaced a modal confirm).</summary>
        public static bool ConfirmTap(VisualElement e, EventBase evt, Action run = null)
        {
            bool always = run != null && CommitAlways(e);
            bool now = tapSelected == e || (!always && (!(evt is IPointerEvent p) || IsMouse(p.pointerType)));
            ClearCommit();
            if (now) return true;
            tapSelected = e;
            e.AddToClassList("tap--selected");
            GameApp.I?.Audio?.Sfx("ui.select");
            if (run != null) ShowCommitBar(e, run, !(evt is IPointerEvent));
            return false;
        }

        public static void Select(VisualElement row)
        {
            var p = row.parent;
            if (p != null) foreach (var sib in p.Children()) sib.RemoveFromClassList("menu-row--selected");
            row.AddToClassList("menu-row--selected");
        }

        /// <summary>Select the first enabled row of a menu container, so keyboard or gamepad focus starts there and shows
        /// as the selected row's pressed-in well (GG-T2763: no hand cursor). On touch (phone, tablet, touch browser)
        /// nothing starts selected, so a first tap always selects rather than runs the row (GG-T1923).</summary>
        public static void SelectFirst(VisualElement menu)
        {
            if (Application.isMobilePlatform) return;
            foreach (var c in menu.Children())
                if (c.ClassListContains("menu-row") && !c.ClassListContains("menu-row--disabled")) { Select(c); return; }
        }

        public static ScrollView List(VisualElement parent)
        {
            var sv = new ScrollView(ScrollViewMode.Vertical);
            sv.AddToClassList("list");
            sv.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            sv.touchScrollBehavior = ScrollView.TouchScrollBehavior.Clamped;
            parent?.Add(sv);
            // The window holding a list takes only the space left over and scrolls; it is the one that gives way
            // when a screen runs long, never the tabs or footer around it.
            if (parent != null && parent.ClassListContains("window")) parent.AddToClassList("window--scroller");
            return sv;
        }

        /// <summary>A strip of more tabs than this sets them close together (<c>tabs--many</c>).</summary>
        private const int ManyTabs = 4;

        /// <summary>A tab strip. A tab <paramref name="locked"/> says true for is dimmed and runs <paramref name="onLocked"/>
        /// with the error cue instead of picking it.</summary>
        public static VisualElement Tabs(string[] names, int active, Action<int> onPick, VisualElement parent, Func<int, bool> locked = null, Action<int> onLocked = null)
        {
            var bar = El("tabs", parent);
            // GG-T3610: a strip of many tabs gives its gaps to the words, so "Consumables" shrinks to fit instead of scrolling.
            bar.EnableInClassList("tabs--many", names.Length > ManyTabs);
            for (int i = 0; i < names.Length; i++)
            {
                int idx = i;
                var t = Text(names[i], "tab" + (i == active ? " tab--active" : ""), bar);
                t.name = "tab-" + names[i].ToLowerInvariant().Replace(' ', '-');
                t.pickingMode = PickingMode.Position;
                if (locked != null && locked(idx))
                {
                    t.AddToClassList("tab--locked");
                    Tappable(t, () => onLocked?.Invoke(idx), "ui.error");
                }
                else Tappable(t, () => onPick(idx));
            }
            return bar;
        }

        public static VisualElement Gauge(float frac, VisualElement parent, float width = -1)
        {
            var g = El("gauge", parent);
            if (width > 0) g.style.width = width;
            var f = El("gauge-fill", g);
            f.name = "fill";
            SetGauge(g, frac);
            return g;
        }

        /// <summary>A gauge at or under this share reads as mid (gauge-fill--mid) or low (gauge-fill--low).</summary>
        public const float GaugeMid = 0.5f, GaugeLow = 0.25f;

        public static void SetGauge(VisualElement gauge, float frac) => SetGaugeFill(gauge.Q("fill"), frac);

        /// <summary>Sizes a gauge's fill to <paramref name="frac"/> (clamped to 0..1) and marks it mid or low.</summary>
        public static void SetGaugeFill(VisualElement fill, float frac)
        {
            frac = Mathf.Clamp01(frac);
            fill.style.width = Length.Percent(frac * 100f);
            fill.EnableInClassList("gauge-fill--mid", frac <= GaugeMid && frac > GaugeLow);
            fill.EnableInClassList("gauge-fill--low", frac <= GaugeLow);
        }

        /// <summary>A framed card thumbnail: the class's baked thumbnail (<see cref="PortraitThumb"/>), always
        /// <see cref="Kit.Thumb"/> square (GG-T3843). A larger picture (the Status portrait, the summon reveal) is not a thumbnail:
        /// it fills its own box through <see cref="PortraitThumb"/>.
        /// Tint the art (e.g. the bestiary's unseen silhouette) on <c>t.Q(ThumbArt)</c>, not on the frame.
        /// <paramref name="thumbOnly"/> (GG-T1210): a grid of 100+ cards (hub, bestiary) draws baked thumbs only, never a
        /// full portrait, even for a class with no baked thumb (that card then shows empty).</summary>
        public static VisualElement Thumb(string classId, VisualElement parent, bool thumbOnly = false)
        {
            var t = El("thumb", parent);
            t.style.width = t.style.height = Kit.Thumb;
            PortraitThumb(t, classId, thumbOnly: thumbOnly);
            return t;
        }

        /// <summary>GG-T3843: a face used as an icon inside one line of battle text or on the timeline, where a thumbnail would push the
        /// line apart: always <see cref="Size.IconM"/> square.</summary>
        public static VisualElement FaceIcon(string classId, VisualElement parent)
        {
            var t = Thumb(classId, parent);
            t.AddToClassList("thumb--icon");
            t.style.width = t.style.height = Size.IconM;
            return t;
        }

        /// <summary>GG-T1210: the baked thumb's extra margin on every side, as a fraction of the visible (owner-framed)
        /// side. tools/make_thumbs.py (MARGIN) bakes a square of side ×(1 + 2·ThumbMargin) around the framing's centre,
        /// and <see cref="PortraitThumb"/> draws it at that size offset by −ThumbMargin, so at rest exactly the framing
        /// shows. <see cref="ThumbWobble"/> drifts the art inside this margin.</summary>
        public const float ThumbMargin = 0.1f;

        /// <summary>Name of the portrait child <see cref="PortraitThumb"/> puts in a host (tint/opacity it, not the host).</summary>
        public const string ThumbArt = "thumb-art";

        /// <summary>
        /// Fills a square host with the actor's thumbnail (BIBLE §12.1.1, GG-T713/GG-T720): its baked 256 px
        /// thumbnail (<see cref="Art.Thumb(string)"/>, the class's Thumbnail crop already in it) drawn whole. With no
        /// baked thumb, or <paramref name="useThumb"/> false (a large picture), it falls back to the full
        /// portrait zoomed and offset by its <see cref="Thumbnail"/> (GG-T221). The host clips (overflow hidden);
        /// inside it an inset-0 clip box holds the art child, sized and placed in percent of that box (width =
        /// Zoom×100%, height = Zoom×aspect×100%, left = 50% − X·width, top = 50% − Y·height), so the framing is
        /// right at any size with no layout pass. A portrait with no Thumbnail (or an id that isn't a class) shows
        /// whole, contained. Returns the art child (named <see cref="ThumbArt"/>), which callers tint.
        /// GG-T1210: the baked thumb carries <see cref="ThumbMargin"/> on every side and is drawn at 120%, offset −10%,
        /// so at rest it shows exactly the owner's framing, as the live fallback does (the portrait itself is the margin
        /// there); both framed paths get the shared handheld drift (<see cref="ThumbWobble"/>).
        /// <paramref name="thumbOnly"/>: never load the full portrait (grids of 100+); no baked thumb draws nothing.
        /// <paramref name="breed"/> (GG-T1774): a foe's rolled breed, drawn recoloured (<see cref="BreedArt"/>) through the
        /// thumb's own mask, else through the portrait's on the live framing; art with neither mask draws as it is.
        /// </summary>
        public static VisualElement PortraitThumb(VisualElement host, string classId, bool useThumb = true, bool thumbOnly = false, string breed = null)
        {
            host.style.overflow = Overflow.Hidden;
            var clip = host.Q("thumb-clip");
            if (clip == null)
            {
                clip = new VisualElement { name = "thumb-clip", pickingMode = PickingMode.Ignore };
                clip.style.position = Position.Absolute;
                clip.style.left = clip.style.top = clip.style.right = clip.style.bottom = Space.S0;
                clip.style.overflow = Overflow.Hidden;
                host.Insert(0, clip);
            }
            var art = clip.Q(ThumbArt);
            if (art == null)
            {
                art = new VisualElement { name = ThumbArt, pickingMode = PickingMode.Ignore };
                art.style.position = Position.Absolute;
                clip.Add(art);
            }
            var thumb = useThumb || thumbOnly ? Art.Thumb(classId) : null;
            Texture2D bredPortrait = null;
            if (thumb != null && !string.IsNullOrEmpty(breed))
            {
                // GG-T1774: the thumb recoloured through its own mask; a thumb with none falls back to the recoloured
                // portrait (its mask lines up with the full canvas, not the baked crop), else stays as drawn.
                var bred = BreedArt.Recolor(thumb, Art.ThumbFolder, breed);
                if (bred != null) thumb = bred;
                else if (!thumbOnly && (bredPortrait = BreedArt.Recolor(Art.Portrait(classId), Art.PortraitFolder, breed)) != null) thumb = null;
            }
            if (thumb != null)
            {
                // The crop is baked in (tools/make_thumbs.py) with ThumbMargin spare on every side: drawn at 120%,
                // offset −10%, the visible box is exactly the owner's framing. Hosts are reused, so every placement is reset.
                art.style.backgroundImage = new StyleBackground(thumb);
                art.style.left = art.style.top = Length.Percent(-ThumbMargin * 100f);
                art.style.width = art.style.height = Length.Percent((1f + 2f * ThumbMargin) * 100f);
                art.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                ThumbWobble.Track(art);
                return art;
            }
            if (thumbOnly)
            {
                art.style.backgroundImage = StyleKeyword.Null;
                ThumbWobble.Untrack(art);
                return art;
            }
            var tex = string.IsNullOrEmpty(classId) ? null : Art.Portrait(classId);
            if (tex != null && !string.IsNullOrEmpty(breed)) tex = bredPortrait ?? BreedArt.Recolor(tex, Art.PortraitFolder, breed) ?? tex; // GG-T1774
            art.style.backgroundImage = new StyleBackground(tex);
            var th = string.IsNullOrEmpty(classId) ? null : Art.ThumbnailFor(classId, tex); // the male art's own framing (GG-T532)
            if (th == null || tex == null || tex.width <= 0)
            {
                art.style.left = art.style.top = Space.S0;
                art.style.width = art.style.height = Length.Percent(100);
                art.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                art.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top); // GG-T3843
                ThumbWobble.Untrack(art);
                return art;
            }
            // The live framing: the portrait around the window is the margin the drift moves into.
            ThumbWobble.Track(art);
            float w = th.Zoom * 100f, h = w * tex.height / tex.width;
            art.style.width = Length.Percent(w);
            art.style.height = Length.Percent(h);
            art.style.left = Length.Percent(50f - th.X * w);
            art.style.top = Length.Percent(50f - th.Y * h);
            art.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            return art;
        }

        /// <summary>Most pips a cost draws (GG-T372, GG-T673): spells cost at most BattleConfig.MaxSpellCost, so every cost shows as pips.</summary>
        public const int MaxCostPips = Convergence.Core.Battle.BattleConfig.MaxSpellCost;

        /// <summary>Mana cost as pips, one per <see cref="Convergence.Core.Battle.BattleConfig.AbilityCurrencyPointsPerCost"/> points: 3 → three
        /// pips; above <see cref="MaxCostPips"/> one pip and "×N" (out of space). <paramref name="have"/> (GG-T673): whole costs the
        /// party bar holds; pips past it dim, so an unaffordable spell reads at a glance. <paramref name="max"/> (GG-T3433): the
        /// most pips drawn, the full bar's segments for a SharedBar price.</summary>
        public static VisualElement CostPips(int cost, VisualElement parent, float size = 34, int have = int.MaxValue, int max = MaxCostPips)
        {
            var row = El("row", parent);
            row.pickingMode = PickingMode.Ignore;
            row.style.alignItems = Align.Center;
            int pips = cost > max ? 1 : cost;
            for (int i = 0; i < pips; i++)
            {
                var p = Text("", "pip pip--mana", row);
                p.style.width = size; p.style.height = size; Round(p, size / 2);
                p.style.fontSize = size * 0.6f;
                if (i >= have) p.style.opacity = 0.3f;
            }
            if (cost > max)
            {
                var n = Text("×" + cost, "", row);
                n.pickingMode = PickingMode.Ignore;
                n.style.fontSize = size * 0.8f;
                n.style.marginLeft = size * 0.15f;
                n.style.color = Palette.Text;
                Fonts.UseHeavy(n);
            }
            return row;
        }

        public static string RarityClass(ItemRarity r) => "rarity-" + r;

        public static Color RoleColor(string role) => Palette.Role(role);

        /// <summary>The badge a domesticated monster wears in place of a hero role (GG-T303).</summary>
        public const string TamedRole = "Tamed";

        /// <summary>The badge for a roster member: its class's Role, or <see cref="TamedRole"/> for a domesticated monster.</summary>
        public static string RoleOf(Convergence.Meta.HeroSave h, ClassDef def) => h != null && h.Domesticated ? TamedRole : def?.Role;

        /// <summary>What each role brings to the party (§25.13), one line.</summary>
        public static string RoleBlurb(string role)
        {
            switch (role)
            {
                case "Tank": return UiText.Get("role/tank");
                case "Healer": return UiText.Get("role/healer");
                case "Mage": return UiText.Get("role/mage");
                case "Striker": return UiText.Get("role/striker");
                case "Support": return UiText.Get("role/support");
                case "Ranged": return UiText.Get("role/ranged");
                case TamedRole: return UiText.Get("role/tamed");
                default: return "";
            }
        }

        /// <summary>A coloured pill naming a hero's role, at the one GUI size (GG-T770). GG-T2789: it explains itself
        /// (<see cref="RoleEntry"/>); pass <paramref name="acts"/> true when it sits in a card whose tap already does
        /// something, so the card opens on a long-press instead. GG-T2096: the pill reads the role as named ("Tank",
        /// its glossary headword when it has one), not in capitals: COPY_STYLE 3 keeps capitals for stats.</summary>
        public static Label RoleBadge(string role, VisualElement parent, bool? acts = null)
        {
            var c = RoleColor(role);
            var entry = RoleEntry(role);
            var l = Text(entry?.Term ?? role ?? "", "role-badge", parent);
            l.style.fontSize = TypeScale.Base;
            l.style.color = c;
            l.style.borderTopColor = l.style.borderBottomColor = l.style.borderLeftColor = l.style.borderRightColor = c;
            return entry == null ? l : TapTip(l, entry, acts);
        }

        /// <summary>GG-T2789: the card a role badge opens: the role's glossary term when Prose has one (striker, healer,
        /// tamed), else <see cref="RoleBlurb"/>. Null for an unknown role.</summary>
        public static GlossaryEntry RoleEntry(string role)
        {
            if (string.IsNullOrEmpty(role)) return null;
            var term = GameApp.I?.Content?.TryTerm(role.ToLowerInvariant());
            if (term != null) return term;
            string blurb = RoleBlurb(role);
            return blurb.Length == 0 ? null : new GlossaryEntry { Id = "role-" + role.ToLowerInvariant(), Term = role, Text = blurb };
        }

        /// <summary>The seven stats in two lines: STR to SPD, then INT to LCK.</summary>
        public static string StatLine(Stats s) =>
            string.Join("  ", Stats.Ids.Take(4).Select(x => $"{x.Id} {s.Get(x.Id):0}")) + "\n"
            + string.Join("  ", Stats.Ids.Skip(4).Select(x => $"{x.Id} {s.Get(x.Id):0}"));

        public static string Delta(float now, float then)
        {
            float d = then - now;
            if (Mathf.Abs(d) < 0.5f) return $"{then:0}";
            return d > 0 ? $"{then:0} {Palette.Tag($"▲{d:0}", Palette.Good)}" : $"{then:0} {Palette.Tag($"▼{-d:0}", Palette.Bad)}";
        }

        /// <summary>An enemy's kit in a few words (§14.4) — shown on its card and in the bestiary.</summary>
        public static string KitTraits(ContentDb c, ClassDef d)
        {
            var t = new List<string>();
            if (d.Heavy) t.Add(c.Ui("kit/heavy")); // GG-T907
            if (d.MoveRange > 1) t.Add(c.Ui("kit/moves", ("n", d.MoveRange)));
            if (d.AttackRange > 1) t.Add(c.Ui("kit/shoots", ("n", d.AttackRange)));
            if (!string.IsNullOrEmpty(d.ChargeAbility)) t.Add(c.Ui("kit/casts", ("ability", c.TryAbility(d.ChargeAbility)?.Name ?? d.ChargeAbility)));
            if (c.TryBuff(c.TryAbility(d.ChargeAbility)?.ApplyBuff) is BuffDef drain && drain.Tempo < 0)
                t.Add(c.Ui("kit/drains-tempo", ("status", drain.Name)));
            if (!string.IsNullOrEmpty(d.Trap) && c.Traps.TryGetValue(d.Trap, out var tr)) t.Add(c.Ui("kit/lays", ("trap", tr.Name)));
            if (!string.IsNullOrEmpty(d.Trail) && c.Traps.TryGetValue(d.Trail, out var tl)) t.Add(c.Ui("kit/trail", ("trap", tl.Name)));
            if (!string.IsNullOrEmpty(d.OnHitBuff)) t.Add(c.Ui("kit/on-hit", ("status", c.TryBuff(d.OnHitBuff)?.Name ?? d.OnHitBuff), ("pct", Mathf.RoundToInt(d.OnHitChance * 100))));
            if (d.DeathBurst > 0) t.Add(c.Ui("kit/death-burst", ("n", d.DeathBurst)));
            foreach (var id in d.Abilities)
                if (c.TryAbility(id) is AbilityDef a && (a.Kind == AbilityKind.Passive || a.Kind == AbilityKind.Reactive) && !string.IsNullOrEmpty(a.Name))
                    t.Add(a.Trigger == null ? a.Name.ToLowerInvariant()
                        : $"{a.Name.ToLowerInvariant()} ({Convergence.Core.Rules.TriggerText.KindLabel(c, a).ToLowerInvariant()}: {Convergence.Core.Rules.TriggerText.Describe(c, a).TrimEnd('.')})"); // GG-T296
            if (d.ImmuneBuffs != null && d.ImmuneBuffs.Count > 0) t.Add(c.Ui("kit/immune", ("statuses", string.Join("/", d.ImmuneBuffs.Select(b => c.TryBuff(b)?.Name ?? b)))));
            return t.Count == 0 ? "" : char.ToUpper(t[0][0]) + string.Join(" · ", t).Substring(1);
        }

        /// <summary>
        /// A status pip: the pixel-art icon (flame, snowflake, poison bottle …) on a dark disc ringed in the status colour.
        /// Falls back to the letter only when an effect has no icon yet.
        /// </summary>
        public static VisualElement StatusPip(string iconId, string letter, Color color, float size, VisualElement parent = null)
        {
            var pip = new VisualElement { pickingMode = PickingMode.Ignore, viewDataKey = iconId };
            pip.style.width = pip.style.height = size;
            pip.style.flexShrink = 0;
            Round(pip, size / 2f);
            pip.style.borderTopWidth = pip.style.borderBottomWidth = pip.style.borderLeftWidth = pip.style.borderRightWidth = 3;
            pip.style.borderTopColor = pip.style.borderBottomColor = pip.style.borderLeftColor = pip.style.borderRightColor = color;
            pip.style.backgroundColor = Palette.Ink.WithA(0.95f);
            var tex = Art.StatusIcon(iconId);
            if (tex != null)
            {
                var img = new VisualElement { pickingMode = PickingMode.Ignore };
                img.style.position = Position.Absolute;
                img.style.left = img.style.top = img.style.right = img.style.bottom = Space.S0;
                img.style.backgroundImage = new StyleBackground(tex);
                img.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                pip.Add(img);
            }
            else
            {
                var l = new Label(letter) { pickingMode = PickingMode.Ignore };
                l.style.flexGrow = 1; l.style.unityTextAlign = TextAnchor.MiddleCenter;
                l.style.fontSize = size * 0.55f; l.style.color = color; Fonts.UseHeavy(l);
                pip.Add(l);
            }
            parent?.Add(pip);
            return pip;
        }

        /// <summary>GG-T1819 (BIBLE §9.0, §4.5): an ability-bar slot's face, icon-only. The icon fills the slot and carries
        /// a clockwise <see cref="CooldownSweep"/> with the turns left in its centre; an item shows its stack count as a
        /// corner badge; a Silenced slot the silenced pip; Locked/Empty a short state word. No ability name is ever drawn
        /// here (the description panel has it), so nothing in the bar is cut or ellipsized. Fill it with
        /// <see cref="SetAbilitySlot"/>. A spell slot shows a soft glow behind the icon while the party pool can pay it
        /// (<c>"ready"</c>); the pool itself is the one <see cref="PartyAbilityCurrencyBar"/> above the action row (GG-T1928, §3.1.0).</summary>
        public static void AbilitySlot(VisualElement slot)
        {
            var glow = El(null, slot); glow.name = "ready";
            glow.pickingMode = PickingMode.Ignore;
            glow.style.position = Position.Absolute;
            glow.style.left = glow.style.top = glow.style.right = glow.style.bottom = Space.S0;
            glow.style.backgroundImage = new StyleBackground(Art.Glow);
            glow.style.unityBackgroundImageTintColor = Palette.Mana;
            glow.style.display = DisplayStyle.None;
            var icon = El(null, slot); icon.name = "icon";
            icon.pickingMode = PickingMode.Ignore;
            icon.style.position = Position.Absolute;
            icon.style.left = icon.style.top = icon.style.right = icon.style.bottom = Space.S16;
            icon.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            icon.style.overflow = Overflow.Hidden;
            var sweep = new CooldownSweep { name = "sweep" };
            sweep.style.position = Position.Absolute;
            sweep.style.left = sweep.style.top = sweep.style.right = sweep.style.bottom = Space.S0;
            icon.Add(sweep);
            Overlay(Text("", "tiny", slot), "turns").style.unityTextAlign = TextAnchor.MiddleCenter;
            var state = Overlay(Text("", "tiny", slot), "state");
            state.style.unityTextAlign = TextAnchor.MiddleCenter;
            state.style.whiteSpace = WhiteSpace.NoWrap;
            var badge = Text("", "tiny", slot); badge.name = "badge";
            badge.pickingMode = PickingMode.Ignore;
            badge.style.position = Position.Absolute;
            badge.style.right = badge.style.bottom = Space.S8;
            badge.style.minWidth = Size.Chip;
            badge.style.paddingLeft = badge.style.paddingRight = Space.S8;
            badge.style.unityTextAlign = TextAnchor.MiddleCenter;
            badge.style.backgroundColor = Palette.Ink.WithA(0.85f);
            Round(badge, Size.Chip / 2f);
            badge.style.color = Palette.Text;
            Fonts.UseHeavy(badge);
            var silenced = StatusPip("silenced", "S", Palette.Vfx.Silenced, Size.Chip, slot);
            silenced.name = "silenced";
            silenced.style.position = Position.Absolute;
            silenced.style.left = silenced.style.top = Space.S8;
            // GG-T3629: a spell's Life cost, a rose drop-shaped chip (one sharp corner) with the number, top right.
            var life = Text("", "tiny", slot); life.name = "life-cost";
            life.pickingMode = PickingMode.Ignore;
            life.style.position = Position.Absolute;
            life.style.right = life.style.top = Space.S8;
            life.style.minWidth = Size.Chip;
            life.style.paddingLeft = life.style.paddingRight = Space.S8;
            life.style.unityTextAlign = TextAnchor.MiddleCenter;
            life.style.backgroundColor = Palette.Life;
            Round(life, Size.Chip / 2f);
            life.style.borderTopRightRadius = 0;
            life.style.color = Palette.Ink;
            Fonts.UseHeavy(life);
            life.style.display = DisplayStyle.None;
        }

        /// <summary>A centred label over the whole slot, outlined so it reads over any icon.</summary>
        private static Label Overlay(Label l, string name)
        {
            l.name = name;
            l.pickingMode = PickingMode.Ignore;
            l.style.position = Position.Absolute;
            l.style.left = l.style.top = l.style.right = l.style.bottom = Space.S0;
            l.style.color = Palette.Text;
            l.style.unityTextOutlineWidth = Size.Hairline; l.style.unityTextOutlineColor = Palette.Ink;
            Fonts.UseHeavy(l);
            return l;
        }

        /// <summary>Fill an <see cref="AbilitySlot"/> face. <paramref name="cooldown"/>: the share of the recharge still to
        /// go (0 = ready, no sweep) with <paramref name="turnsLeft"/> in its centre; <paramref name="count"/>: an item's
        /// stack (−1 = not an item, no badge); <paramref name="state"/>: a short state word ("Locked", "—") or empty;
        /// <paramref name="ready"/>: a spell the party pool can pay, glowing; <paramref name="lifeCost"/>: a spell's Life
        /// price (0 = none, no chip; GG-T3629).</summary>
        public static void SetAbilitySlot(VisualElement slot, Texture2D icon, float cooldown = 0f, int turnsLeft = 0, int count = -1,
            string state = "", bool silenced = false, bool ready = false, int lifeCost = 0)
        {
            var life = slot.Q<Label>("life-cost");
            if (life != null)
            {
                life.text = lifeCost > 0 ? lifeCost.ToString() : "";
                life.style.display = lifeCost > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            slot.Q("ready").style.display = ready ? DisplayStyle.Flex : DisplayStyle.None;
            slot.Q("icon").style.backgroundImage = icon != null ? new StyleBackground(icon) : new StyleBackground(StyleKeyword.None);
            slot.Q<CooldownSweep>("sweep").Fraction = cooldown;
            slot.Q<Label>("turns").text = cooldown > 0f && turnsLeft > 0 ? turnsLeft.ToString() : "";
            slot.Q<Label>("state").text = state ?? "";
            var badge = slot.Q<Label>("badge");
            badge.text = count >= 0 ? count.ToString() : "";
            badge.style.display = count >= 0 ? DisplayStyle.Flex : DisplayStyle.None;
            slot.Q("silenced").style.display = silenced ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }

    /// <summary>GG-T1928 (BIBLE §3.1.0, §9.0): the party's one thin mana bar, full width above [Abilities][Info][GUARD]. It
    /// fills left to right over <see cref="Capacity"/> with a tick every <see cref="TickEvery"/> points; a gain eases the
    /// fill up, a spend drains it over <see cref="DrainSeconds"/>, and while any spell is affordable (<see cref="Ready"/>)
    /// the fill brightens and a glow pulses around it. Aiming a spell sets <see cref="Price"/>: the share it would spend
    /// lights up, or the share the pool is short shows red. Under Reduce Motion the fill jumps and the glow holds still.
    /// GG-T3433: <see cref="Segmented"/> (ActionEconomy.SharedBar) draws it as cells, one per <see cref="TickEvery"/> points,
    /// where only whole cells pay and a priced spend marks the part-filled cell it drains.</summary>
    public sealed class PartyAbilityCurrencyBar : VisualElement
    {
        private static readonly Color Charging = Palette.Mana, Full = Color.Lerp(Palette.Mana, Palette.White, 0.45f);
        /// <summary>Points between two ticks (a 1-cost spell's price).</summary>
        public const int TickEvery = 100;
        /// <summary>How long a spend takes to drain the fill.</summary>
        public const float DrainSeconds = Timing.Dramatic;
        private readonly VisualElement glow, fill, cost, drain, ticks;
        private int capacity, points, price;
        private float shown, drainRate, clock;
        private bool ready, segmented;

        /// <summary>The pool's capacity in points; one tick is drawn every <see cref="TickEvery"/> points inside it.</summary>
        public int Capacity
        {
            get => capacity;
            set
            {
                value = Mathf.Max(1, value);
                if (value == capacity) return;
                capacity = value;
                BuildTicks();
                points = Mathf.Min(points, capacity);
                shown = points / (float)capacity;
                Apply();
            }
        }

        /// <summary>GG-T3433: one cell per <see cref="TickEvery"/> points with a clear gap between cells, and only whole cells
        /// count toward a <see cref="Price"/>; off, a continuous fill with thin ticks.</summary>
        public bool Segmented
        {
            get => segmented;
            set
            {
                if (segmented == value) return;
                segmented = value;
                BuildTicks();
                ApplyPrice();
            }
        }

        private void BuildTicks()
        {
            ticks.Clear();
            float w = segmented ? Space.S4 : Size.Underline;
            for (int p = TickEvery; p < capacity; p += TickEvery)
            {
                var t = new VisualElement { pickingMode = PickingMode.Ignore };
                t.style.position = Position.Absolute;
                t.style.top = t.style.bottom = Space.S0;
                t.style.width = w;
                t.style.left = Length.Percent(100f * p / capacity);
                t.style.marginLeft = -w / 2f;
                t.style.backgroundColor = segmented ? Palette.Ink : Palette.Ink.WithA(0.85f);
                ticks.Add(t);
            }
        }

        /// <summary>The pool's points, 0..<see cref="Capacity"/>: a rise eases up, a fall drains.</summary>
        public int Points
        {
            get => points;
            set
            {
                value = Mathf.Clamp(value, 0, capacity);
                if (value == points) return;
                float to = value / (float)capacity;
                if (value < points) drainRate = Mathf.Max(0f, shown - to) / DrainSeconds;
                points = value;
                if (GameApp.I?.Settings?.ReduceMotion ?? false) { shown = to; Apply(); }
                ApplyPrice();
            }
        }

        /// <summary>The aimed spell's price in points, 0 for none: the part of the fill it would spend is highlighted, or,
        /// when the pool can't pay it, the missing stretch past the fill shows red. <see cref="Segmented"/>: the cells it
        /// would spend light up and the part-filled cell the spend drains is dimmed.</summary>
        public int Price
        {
            get => price;
            set
            {
                value = Mathf.Max(0, value);
                if (value == price) return;
                price = value;
                ApplyPrice();
            }
        }

        /// <summary>Any spell can be paid from the pool: the fill brightens and the glow shows.</summary>
        public bool Ready
        {
            get => ready;
            set
            {
                if (ready == value) return;
                ready = value;
                clock = 0f;
                glow.style.display = value ? DisplayStyle.Flex : DisplayStyle.None;
                glow.style.opacity = 0.8f;
                fill.style.backgroundColor = value ? Full : Charging;
            }
        }

        /// <summary>A point on the bar at <paramref name="fraction"/> of its width, in panel coordinates (where a mote lands).</summary>
        public Vector2 PointAt(float fraction)
        {
            var b = worldBound;
            return new Vector2(b.xMin + b.width * Mathf.Clamp01(fraction), b.center.y);
        }

        public PartyAbilityCurrencyBar()
        {
            pickingMode = PickingMode.Ignore;
            float r = Size.Bar / 2f;
            glow = new VisualElement { name = "glow", pickingMode = PickingMode.Ignore };
            glow.style.position = Position.Absolute;
            glow.style.left = glow.style.right = glow.style.top = glow.style.bottom = -Space.S16;
            glow.style.backgroundImage = new StyleBackground(Art.Glow);
            glow.style.unityBackgroundImageTintColor = Palette.Mana.WithA(0.6f);
            glow.style.display = DisplayStyle.None;
            Add(glow);
            var track = new VisualElement { name = "track", pickingMode = PickingMode.Ignore };
            track.style.position = Position.Absolute;
            track.style.left = track.style.right = track.style.top = track.style.bottom = Space.S0;
            track.style.backgroundColor = Palette.Ink.WithA(0.75f);
            Ui.Round(track, r);
            track.style.overflow = Overflow.Hidden;
            Add(track);
            fill = new VisualElement { name = "fill", pickingMode = PickingMode.Ignore };
            fill.style.position = Position.Absolute;
            fill.style.left = fill.style.top = fill.style.bottom = Space.S0;
            fill.style.backgroundColor = Charging;
            track.Add(fill);
            cost = new VisualElement { name = "price", pickingMode = PickingMode.Ignore };
            cost.style.position = Position.Absolute;
            cost.style.top = cost.style.bottom = Space.S0;
            cost.style.display = DisplayStyle.None;
            track.Add(cost);
            drain = new VisualElement { name = "drain", pickingMode = PickingMode.Ignore };
            drain.style.position = Position.Absolute;
            drain.style.top = drain.style.bottom = Space.S0;
            drain.style.backgroundColor = Palette.Ink.WithA(0.6f);
            drain.style.display = DisplayStyle.None;
            track.Add(drain);
            ticks = new VisualElement { name = "ticks", pickingMode = PickingMode.Ignore };
            ticks.style.position = Position.Absolute;
            ticks.style.left = ticks.style.right = ticks.style.top = ticks.style.bottom = Space.S0;
            track.Add(ticks);
            Capacity = 1;
            schedule.Execute(Tick).Every(16);
        }

        private void Tick()
        {
            bool calm = GameApp.I?.Settings?.ReduceMotion ?? false;
            if (ready && !calm)
            {
                clock += Tween.Dt;
                glow.style.opacity = 0.55f + 0.35f * Mathf.Sin(clock * 4f);
            }
            else if (ready) glow.style.opacity = 0.8f;
            float target = points / (float)capacity;
            if (Mathf.Approximately(shown, target)) return;
            if (calm) shown = target;
            else if (shown > target) shown = Mathf.Max(target, shown - Mathf.Max(drainRate, 0.05f) * Tween.Dt);
            else
            {
                shown += (target - shown) * Mathf.Min(1f, Tween.Dt * 8f);
                if (target - shown < 0.002f) shown = target;
            }
            Apply();
        }

        private void Apply() => fill.style.width = Length.Percent(100f * shown);

        /// <summary>Shows <see cref="Points"/> at once, without easing up from empty (a bar rebuilt on a card).</summary>
        public void Snap()
        {
            shown = points / (float)capacity;
            Apply();
        }

        private void ApplyPrice()
        {
            drain.style.display = DisplayStyle.None;
            if (price <= 0) { cost.style.display = DisplayStyle.None; return; }
            int spendable = segmented ? points / TickEvery * TickEvery : points; // GG-T3434: only whole cells pay
            bool shortOf = price > spendable;
            Span(cost, shortOf ? spendable : spendable - price, Mathf.Min(capacity, shortOf ? price : spendable));
            cost.style.backgroundColor = shortOf ? Palette.Bad.WithA(0.75f) : Palette.Gold.WithA(0.55f);
            if (!shortOf && points > spendable) Span(drain, spendable, points);
        }

        private void Span(VisualElement v, int from, int to)
        {
            v.style.display = DisplayStyle.Flex;
            v.style.left = Length.Percent(100f * from / capacity);
            v.style.width = Length.Percent(100f * (to - from) / capacity);
        }
    }

    /// <summary>GG-T1819: a WoW-style cooldown sweep: a dark wedge over its box, starting at 12 o'clock and covering the
    /// <see cref="Fraction"/> of the recharge still to go, so the lit icon grows clockwise as it ticks. The wedge eases to a
    /// new fraction; under Reduce Motion it jumps (a static sweep). Drawn with <see cref="Shapes.Pie"/> (BIBLE §11.6).</summary>
    public sealed class CooldownSweep : VisualElement
    {
        private static readonly ShapeStyle Shade = ShapeStyle.Small.Tint(ShapeStyle.Ink.WithA(0.62f)).Outlined(ShapeStyle.Ink, 2f);
        private float target, shown;

        /// <summary>0..1: the share of the recharge still to go; 0 clears the sweep.</summary>
        public float Fraction
        {
            get => target;
            set
            {
                value = Mathf.Clamp01(value);
                if (Mathf.Approximately(value, target)) return;
                target = value;
                if (GameApp.I?.Settings?.ReduceMotion ?? false) shown = target;
                MarkDirtyRepaint();
            }
        }

        public CooldownSweep()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            schedule.Execute(Tick).Every(16);
        }

        private void Tick()
        {
            if (Mathf.Approximately(shown, target)) return;
            if (GameApp.I?.Settings?.ReduceMotion ?? false) shown = target;
            else
            {
                shown += (target - shown) * Mathf.Min(1f, Tween.Dt * 8f);
                if (Mathf.Abs(target - shown) < 0.002f) shown = target;
            }
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext ctx)
        {
            if (shown <= 0.001f) return;
            var r = contentRect;
            if (r.width <= 0f || r.height <= 0f) return;
            float radius = r.size.magnitude * 0.5f + 2f;
            float sweep = 360f * shown;
            Shapes.Pie(ctx.painter2D, r.center, radius, Shade, -90f + (360f - sweep), sweep);
        }
    }

    /// <summary>GG-T3614 (owner 2026-12-19: "all these big square buttons need to be half the height ... all buttons should
    /// be smaller buttons"): a kit button draws at <see cref="Kit.Button"/>, half a tap target, but takes taps over a full
    /// <see cref="Kit.Row"/> centred on it (44 pt / 48 dp, POL-C2), the way GlossaryText bleeds a term's hit area. Picking
    /// and the click both ask <see cref="ContainsPoint"/>; a clipping parent (a scroll viewport) still cuts the bleed.</summary>
    public sealed class KitButton : Button
    {
        public override bool ContainsPoint(Vector2 localPoint)
        {
            var r = new Rect(Vector2.zero, layout.size);
            float t = TapTarget.Current, dx = Mathf.Max(0f, (t - r.width) / 2f), dy = Mathf.Max(0f, (t - r.height) / 2f);
            return localPoint.x >= r.xMin - dx && localPoint.x <= r.xMax + dx && localPoint.y >= r.yMin - dy && localPoint.y <= r.yMax + dy;
        }

        /// <summary>The hit area in the same space as <paramref name="drawn"/>, the button's own drawn rect (POL-C2 measures this).</summary>
        public static Rect HitArea(Rect drawn, float scale)
        {
            float t = TapTarget.Current * scale, w = Mathf.Max(drawn.width, t), h = Mathf.Max(drawn.height, t);
            return new Rect(drawn.center.x - w / 2f, drawn.center.y - h / 2f, w, h);
        }
    }
}
