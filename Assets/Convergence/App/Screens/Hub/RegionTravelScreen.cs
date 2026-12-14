using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T2979 (owner, GG-T2978: "in its most simple form, a scrolling list of buttons scrolling down until you defeat the
    /// boss at the end"; the world map is on the backburner): one region's road as a top-to-bottom list of full-width
    /// buttons, one per space in <see cref="RegionRoad.Positions"/> order. A space is a hand-built Stage (a major: its place
    /// icon, name and Boss / Town / Cleared tag; the next one past the party shows <see cref="RegionRoad.HiddenMajorLabel"/>),
    /// a wild space where foes may spring, or a quiet place to look around, camp and eat. The party's space is ringed and
    /// scrolled to the middle; Walk on / Back a space under the list move it one space. Every button, icon and tag explains
    /// itself on tap or long-press; tapping a space opens its sheet (RegionTravelScreen.Dots.cs / .Bars.cs).
    /// </summary>
    public sealed partial class RegionTravelScreen : HubPage
    {
        private readonly string regionId;
        private readonly string focusKey;

        /// <param name="focusKey">A position id (dot id or major key) to open scrolled to; null opens on the party's spot.</param>
        public RegionTravelScreen(string regionId, string focusKey = null) { this.regionId = regionId; this.focusKey = focusKey; }

        /// <summary>GG-T2843: the Journey tab's page, so "region" (harness, scenarios, tap-tip audit) names it; the old
        /// list ("region-list") is retired (GG-T2845).</summary>
        public override string Id => "region";
        protected override string Title => Region?.Name ?? "Journey";
        protected override string Backdrop => Region?.Id ?? HubScreen.ThemeFor(C, S);

        private ThemeDef Region => Progression.Region(C, regionId);

        /// <summary>GG-T2843: where a battle's results return to: its region's road scrolled to the stage's bar. Null when no
        /// region lists the stage. <paramref name="advance"/> (a win) is kept for the callers of <see cref="RegionScreen.After"/>, which forwards here:
        /// the road itself shows the way on past a won bar.</summary>
        public static System.Func<GameScreen> After(ContentDb c, string stageId, bool advance)
        {
            var region = stageId == null ? null : c?.ThemeOf(stageId);
            var e = region?.Entries.FirstOrDefault(x => x != null && x.Kind == EntryKind.Stage && x.Id == stageId);
            if (e == null) return null;
            string rid = region.Id, key = Progression.EntryKey(e);
            return () => new RegionTravelScreen(rid, key);
        }


        private ScrollingBackdrop road;
        private ScrollView scroll;
        private string renamedTo;
        /// <summary>Each drawn stop (dot id or major key) to its element: where the walk's marker goes (GG-T2822).</summary>
        private Dictionary<string, VisualElement> stops;
        /// <summary>GG-T2632: each major key to the quests marked there (<see cref="Quests.RoadMarks"/>).</summary>
        private Dictionary<string, List<(QuestDef quest, bool handIn)>> questMarks;

        /// <summary>The region before this one in the campaign (with entries), or null: where Back goes.</summary>
        private ThemeDef PreviousRegion
        {
            get
            {
                var themes = C?.Campaign?.Themes;
                if (themes == null) return null;
                int at = themes.FindIndex(t => t != null && string.Equals(t.Id, regionId, System.StringComparison.OrdinalIgnoreCase));
                for (int i = at - 1; i >= 0; i--)
                    if (themes[i] != null && themes[i].Entries.Count > 0) return themes[i];
                return null;
            }
        }

        /// <summary>The header's back steps to the previous region's road; the first region pops as usual.</summary>
        public override bool OnBack()
        {
            if (walking) { skipWalk = true; return false; } // GG-T2822: Back mid-walk only skips the animation
            var prev = PreviousRegion;
            if (prev == null) return true;
            App.Router.Replace(new RegionTravelScreen(prev.Id));
            return false;
        }

        /// <summary>Road plates scrolled with the road (as the old region list did); the region's painted backdrop without them.</summary>
        protected override void PaintBackdrop(VisualElement bg)
        {
            road = ScrollingBackdrop.ShowScrolled(bg, Backdrop);
            if (road == null) { base.PaintBackdrop(bg); return; }
            bg.style.unityBackgroundImageTintColor = Palette.Backdrop.Road;
            // GG-T2613 (docs/REGIONS.md rule 2): the next region's land lies over this one, unseen until the list reaches the
            // region's last stretch, where it fades in (BlendNext), so the road runs on into the next biome.
            var next = NextRegion;
            if (next == null) return;
            nextLayer = new VisualElement { name = "travel-next-land", pickingMode = PickingMode.Ignore };
            nextLayer.style.position = Position.Absolute;
            nextLayer.style.left = nextLayer.style.right = nextLayer.style.top = nextLayer.style.bottom = 0;
            nextLayer.style.opacity = 0f;
            bg.Insert(1, nextLayer);
            nextRoad = ScrollingBackdrop.ShowScrolled(nextLayer, next.Id);
            if (nextRoad == null) { nextLayer.RemoveFromHierarchy(); nextLayer = null; }
        }

        private ScrollingBackdrop nextRoad;
        private VisualElement nextLayer;
        /// <summary>GG-T2613: how much of the next region shows at most, so this region still reads underneath.</summary>
        private const float NextLandMax = 0.7f;
        /// <summary>GG-T2613: the blend spans the region's last this-many majors (stages 9-10 of 10).</summary>
        private const float NextLandSpan = 2f;

        /// <summary>The region after this one in the campaign (with entries), or null.</summary>
        private ThemeDef NextRegion
        {
            get
            {
                var themes = C?.Campaign?.Themes;
                if (themes == null) return null;
                int at = themes.FindIndex(t => t != null && string.Equals(t.Id, regionId, System.StringComparison.OrdinalIgnoreCase));
                if (at < 0) return null;
                for (int i = at + 1; i < themes.Count; i++)
                    if (themes[i] != null && themes[i].Entries.Count > 0) return themes[i];
                return null;
            }
        }

        /// <summary>GG-T2613: sets the next region's layer from where the viewport's middle sits among the majors drawn:
        /// nothing before the last <see cref="NextLandSpan"/> majors, rising to <see cref="NextLandMax"/> at the last.</summary>
        private void BlendNext(RegionRoad model)
        {
            if (nextLayer == null || scroll == null || stops == null || model == null || model.Majors.Count == 0) return;
            float mid = scroll.scrollOffset.y + scroll.contentViewport.layout.height / 2f;
            float at = -1f, prevY = float.NaN;
            for (int i = 0; i < model.Majors.Count; i++)
            {
                if (!stops.TryGetValue(model.Majors[i].Key, out var el) || el == null) break;
                float y = el.layout.center.y;
                if (float.IsNaN(y)) break;
                if (y >= mid) { at = float.IsNaN(prevY) || y <= prevY ? i : i - 1 + (mid - prevY) / (y - prevY); break; }
                prevY = y; at = i;
            }
            int last = model.Majors.Count - 1;
            float t = Mathf.Clamp01((at - (last - NextLandSpan)) / NextLandSpan);
            nextLayer.style.opacity = NextLandMax * t * t * (3f - 2f * t);
        }

        protected override void BuildBody(VisualElement body)
        {
            var region = Region;
            scroll = new ScrollView(ScrollViewMode.Vertical) { name = "travel-scroll" };
            scroll.AddToClassList("travel-scroll");
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            body.Add(scroll);
            road?.Follow(scroll);
            if (region == null) { Ui.Empty("That region is gone.", scroll); return; }
            scroll.contentContainer.style.paddingTop = scroll.contentContainer.style.paddingBottom = Space.S16;
            ShowArrivalNote(); // GG-T2821: a payout or a road fight's spoils, once back on the road

            var model = RegionRoad.Build(C, S, region.Id);
            questMarks = Quests.RoadMarks(C, S, region.Id); // GG-T2632
            var st = RegionRoad.State(S, region.Id);
            if (st.Fight != null && pending == null) body.schedule.Execute(ResumeFight); // GG-T2846
            int progress = PartyProgress(model, region);
            WoundFlag(model, progress, body); // GG-T2687 (§34.7): wounded heroes, and where they heal
            int atPos = model.PositionIndex(st.At);
            StepBar(model, region, body); // GG-T2972: under the road, one space at a time
            var byKey = stops = new Dictionary<string, VisualElement>(System.StringComparer.OrdinalIgnoreCase);

            DrawChain(model, model.Approach, st, atPos, scroll, byKey);
            for (int i = 0; i < model.Majors.Count && i <= progress + 1; i++)
            {
                var m = model.Majors[i];
                byKey[m.Key] = Bar(m, i, progress, model.Majors.Count, st, scroll);
                if (i > progress) continue;
                var leaving = i < model.Majors.Count - 1 ? (i < model.Chains.Count ? model.Chains[i] : null) : model.Trail;
                if (leaving != null) DrawChain(model, leaving, st, atPos, scroll, byKey);
            }

            VisualElement target = null;
            if (!string.IsNullOrEmpty(focusKey)) byKey.TryGetValue(focusKey, out target);
            if (target == null && !string.IsNullOrEmpty(st.At)) byKey.TryGetValue(st.At, out target);
            if (target != null)
            {
                void Centre(GeometryChangedEvent _)
                {
                    scroll.contentContainer.UnregisterCallback<GeometryChangedEvent>(Centre);
                    float y = target.worldBound.center.y - scroll.contentContainer.worldBound.y - scroll.contentViewport.layout.height / 2f;
                    float range = scroll.contentContainer.layout.height - scroll.contentViewport.layout.height;
                    if (float.IsNaN(y) || float.IsNaN(range)) return;
                    scroll.scrollOffset = new Vector2(scroll.scrollOffset.x, Mathf.Clamp(y, 0f, Mathf.Max(0f, range)));
                }
                scroll.contentContainer.RegisterCallback<GeometryChangedEvent>(Centre);
            }
            NextRegionButton(region, scroll); // GG-T2984: the way on, open once the boss falls
            if (nextRoad != null) // GG-T2613: the next region's land follows the list too, and fades in near its end
            {
                nextRoad.Follow(scroll);
                scroll.verticalScroller.valueChanged += _ => BlendNext(model);
                scroll.contentContainer.RegisterCallback<GeometryChangedEvent>(_ => BlendNext(model));
            }
            if (renamedTo != null) RenameMajor(renamedTo); // a scenario's long name survives a rebuild
            if (devSheetOn != null) // GG-T2824: a scenario's preview sheet, once the road is laid out
            {
                var open = devSheetOn;
                devSheetOn = null;
                scroll.schedule.Execute(() => OpenSheetAt(open)).StartingIn(100);
            }
            CampCoach.OnRoad(this); // GG-T2883: the one-time road lesson
        }

        /// <summary>GG-T2883 (the road lesson, <see cref="CampCoach.OnRoad"/>): the region this road draws.</summary>
        public string RegionId => regionId;
        /// <summary>GG-T2883: a bar's sheet / a dot's sheet is open; the party is mid-walk.</summary>
        public bool BarSheetOpen => barSheet != null;
        public bool DotSheetOpen => dotSheet != null;
        public bool Walking => walking;

        /// <summary>GG-T2883: scrolls the road so stop <paramref name="key"/> (a dot id or major key) is in view, so a coach
        /// box around it sits on screen.</summary>
        public void ScrollToStop(string key)
        {
            if (scroll == null || stops == null || string.IsNullOrEmpty(key) || !stops.TryGetValue(key, out var e) || e == null) return;
            scroll.ScrollTo(e);
        }

        /// <summary>The index of the first major not yet passed (<see cref="Progression.IsPassed"/> at its checkpoint anchor);
        /// all passed: the last.</summary>
        private int PartyProgress(RegionRoad model, ThemeDef region)
        {
            for (int i = 0; i < model.Majors.Count; i++)
                if (!Progression.IsPassed(C, S, region, Checkpoints.Anchor(region, model.Majors[i].Entry))) return i;
            return model.Majors.Count - 1;
        }

        /// <summary>GG-T2687 (§34.7): the flag at the top of the road while any hero carries a true wound: who is wounded
        /// (each with its max-HP pip), that a settlement heals them, and the next settlement on this road (or the next
        /// region's). One marquee line; tapping it opens the true-wound card with each hero's max HP lost.</summary>
        private void WoundFlag(RegionRoad model, int progress, VisualElement body)
        {
            var hurt = S.Roster.Where(h => h != null && h.TrueWounds > 0)
                .OrderBy(h => S.Party.Contains(h.ClassId) ? 0 : 1).ToList();
            if (hurt.Count == 0) return;
            RoadMajor next = null;
            for (int i = System.Math.Max(0, progress); i < model.Majors.Count && next == null; i++)
                if (model.Majors[i]?.Kind == RoadNodeKind.Settlement) next = model.Majors[i];
            string town = next != null ? SettlementName(next) : null;
            string where = town != null ? "Heals at a settlement: next is " + town : "Heals at a settlement: none left on this road";
            string who = string.Join(", ", hurt.Select(h => $"{C.TryClass(h.ClassId)?.Name ?? h.ClassId} {TrueWoundUi.Badge(h.TrueWounds)}"));

            var flag = new VisualElement { name = "travel-wounds" };
            flag.style.flexDirection = FlexDirection.Row;
            flag.style.alignItems = Align.Center;
            flag.style.flexShrink = 0;
            flag.style.overflow = Overflow.Hidden;
            flag.style.marginLeft = flag.style.marginRight = Space.S16;
            flag.style.marginTop = Space.S8;
            flag.style.paddingLeft = flag.style.paddingRight = Space.S16;
            flag.style.paddingTop = flag.style.paddingBottom = Space.S8;
            flag.style.borderTopLeftRadius = flag.style.borderTopRightRadius = flag.style.borderBottomLeftRadius = flag.style.borderBottomRightRadius = 12;
            flag.style.backgroundColor = new Color(0.22f, 0.05f, 0.06f, 0.9f); // TrueWoundUi's lost-HP segment
            var line = new MarqueeLabel($"Wounded: {who} · {where}") { name = "travel-wounds-line" };
            line.AddToClassList("kit-caption");
            line.AddToClassList("bad");
            flag.Add(line);
            body.Insert(0, flag);
            Ui.TapTip(flag, () =>
            {
                var lines = hurt.Select(h =>
                {
                    int max = Progression.Preview(C, h).MaxHp;
                    float scale = TrueWoundRules.Scale(h);
                    int baseMax = scale > 0f ? (int)System.Math.Round(max / scale) : max;
                    return $"{C.TryClass(h.ClassId)?.Name ?? h.ClassId}: {h.TrueWounds} wound{(h.TrueWounds == 1 ? "" : "s")}, max HP {max} of {baseMax}.";
                });
                string heal = town != null ? $"Reaching {town} heals them all." : "No settlement is left on this road: the next region's heals them.";
                return Ui.WithLive(C.TryTerm(TrueWoundUi.Term) ?? Term("True wound", "A hero knocked out takes a true wound: less max HP until a settlement heals it."),
                    string.Join(" ", lines) + " " + heal);
            }, false);
        }

        /// <summary>A settlement bar's name: its entry's, else its <see cref="SettlementDef"/>'s, else its id.</summary>
        private string SettlementName(RoadMajor m)
        {
            var e = m?.Entry;
            if (e == null) return null;
            if (!string.IsNullOrEmpty(e.Name)) return e.Name;
            return HubScreen.SettlementName(null, C.Settlements.TryGetValue(e.Id ?? "", out var t) ? t : new SettlementDef { Id = e.Id }); // GG-T2730
        }

        private string MajorName(RoadMajor m)
        {
            var e = m.Entry;
            if (e == null) return m.Key;
            if (!string.IsNullOrEmpty(e.Name)) return e.Name;
            if (m.Kind == RoadNodeKind.Battle) return C.TryStage(e.Id)?.Name ?? e.Id;
            return e.Id;
        }

        private VisualElement Bar(RoadMajor m, int index, int progress, int count, RoadSave st, VisualElement parent)
        {
            bool revealed = RegionRoad.MajorRevealed(index, progress);
            string name = revealed ? MajorName(m) : RegionRoad.HiddenMajorLabel;
            // GG-T2844: a revealed stage opens its sheet (RegionTravelScreen.Bars.cs); a hidden one only says something lies ahead.
            bool reached = index <= progress;
            bool boss = m.Kind == RoadNodeKind.Battle && index == count - 1;
            var bar = new Button(revealed ? () => OpenBarSheet(m, reached) : (System.Action)(() => App.Toast("Something lies ahead"))) { text = "", name = "travel-major-" + m.Key };
            bar.AddToClassList("travel-bar");
            if (m.Kind == RoadNodeKind.Settlement) bar.AddToClassList("travel-bar--town");
            if (boss) bar.AddToClassList("travel-bar--boss");
            bool here = string.Equals(st.At, m.Key, System.StringComparison.OrdinalIgnoreCase);
            if (here) bar.AddToClassList("travel-bar--current");
            bar.style.minHeight = Kit.Row * 1.25f;
            parent.Add(bar);
            if (here) Here(bar);
            if (!revealed)
            {
                bar.AddToClassList("travel-bar--hidden");
                var label = new MarqueeLabel(name) { name = "label" };
                label.AddToClassList("travel-bar__title");
                bar.Add(label);
                Ui.TapTip(bar, Term("What lies ahead", "Somewhere further down the road. Walk on to find out what waits there."), true);
                return bar;
            }
            // GG-T2973: the stage names its place (a town, a cave, a keep...)
            string place = RoadPlaces.Of(Region, m.Entry);
            var placeTex = string.IsNullOrEmpty(place) ? null : Art.UiIcon("place-" + place);
            VisualElement icon;
            if (placeTex != null)
            {
                icon = Ui.El("travel-bar__place", bar);
                icon.name = "travel-place";
                icon.style.backgroundImage = new StyleBackground(placeTex);
            }
            else icon = bar.KindIcon(m.Kind == RoadNodeKind.Settlement ? RowKind.Station : RowKind.Stage, Region?.Id);
            string placeName = RoadPlaces.Name(place);
            Ui.TapTip(icon, Term(m.Kind == RoadNodeKind.Settlement ? "Settlement" : string.IsNullOrEmpty(placeName) ? "Battle" : placeName,
                m.Kind == RoadNodeKind.Settlement
                    ? "A settlement on the road: rest, trade, eat and talk. Resting here makes you Well Rested."
                    : "A hand-built battle of five waves" + (string.IsNullOrEmpty(placeName) ? "" : " at a " + placeName.ToLowerInvariant()) + ". Win it to walk on past."), false);
            var title = new MarqueeLabel(name) { name = "label" };
            title.AddToClassList("travel-bar__title");
            bar.Add(title);
            Ui.TapTip(bar, Term(name, m.Kind == RoadNodeKind.Settlement ? "A settlement on this road." : boss ? "This region's boss. Beat it to open the next region." : "A battle on this road."), true);

            // the tag on the right: what this space is to the party now
            bool passed = m.Kind == RoadNodeKind.Battle && Progression.IsPassed(C, S, Region, Checkpoints.Anchor(Region, m.Entry));
            string tag = boss && !passed ? "Boss" : passed ? "Cleared" : m.Kind == RoadNodeKind.Settlement ? "Town" : reached ? "Battle" : null;
            if (tag != null)
            {
                var t = Ui.Caption(tag, bar, boss && !passed ? "bad" : passed ? "good" : "gold");
                t.AddToClassList("travel-space__tag");
                t.name = "travel-major-tag";
                Ui.TapTip(t, Term(tag, tag == "Boss" ? "The region's boss waits here. Beat it to open the next region."
                    : tag == "Cleared" ? "Won. Passing through may still spring an ambush, rarely until you rest."
                    : tag == "Town" ? "A settlement: rest, trade, eat and take quests."
                    : "A hand-built battle of five waves."));
            }
            if (questMarks != null && questMarks.TryGetValue(m.Key, out var quests) && quests.Count > 0)
            {
                // GG-T2632: a quest worked here, or a ready one to hand in at this settlement
                bool handIn = quests.Any(x => x.handIn);
                var badge = RowIcon.SetIcon("map-quest", "travel-space__badge");
                badge.name = "travel-quest";
                if (handIn) badge.AddToClassList("travel-bar__quest--ready");
                bar.Add(badge);
                string names = string.Join(", ", quests.Select(x => x.quest.Name));
                Ui.TapTip(badge, Term(handIn ? "Quest to hand in" : "Quest", handIn ? $"Hand in here: {names}." : $"Worked here: {names}."));
            }
            if (m.Camp != null)
            {
                // GG-T2960: a camp made on this stop
                var fire = RowIcon.SetIcon("map-camp", "travel-space__badge");
                bar.Add(fire);
                Ui.TapTip(fire, Term("Camp", "Your camp on this road: rest and eat here for free."));
            }
            return bar;
        }

        /// <summary>The party's space: a pin at the button's left edge (hidden while the walk's own pin moves).</summary>
        private void Here(VisualElement button)
        {
            var pin = Ui.El("travel-dot__pin", button);
            pin.pickingMode = PickingMode.Position;
            Ui.TapTip(pin, Term("You are here", "Where your party stands on this road."));
        }

        /// <summary>GG-T2984: the list's last button: the next region's road, locked (with what opens it) until this region's
        /// boss is beaten. None after the campaign's last region.</summary>
        private void NextRegionButton(ThemeDef region, VisualElement parent)
        {
            var next = Progression.NextRegion(C, region);
            if (next == null) return;
            bool open = Progression.IsRegionOpen(C, S, next);
            string nid = next.Id;
            var b = new Button(open ? () => App.Router.Replace(new RegionTravelScreen(nid)) : (System.Action)(() => App.Toast("Beat this region's boss first"))) { text = "", name = "travel-next-region" };
            b.AddToClassList("travel-bar");
            if (!open) b.AddToClassList("travel-bar--hidden");
            b.style.minHeight = Kit.Row * 1.25f;
            parent.Add(b);
            var icon = b.KindIcon(open ? RowKind.Enter : RowKind.Locked, next.Id);
            Ui.TapTip(icon, Term(open ? "Open" : "Locked", open ? "This region's road is open." : "Beat this region's boss to open the next region."), false);
            var title = new MarqueeLabel((open ? "On to " : "Beyond: ") + (next.Name ?? next.Id)) { name = "label" };
            title.AddToClassList("travel-bar__title");
            b.Add(title);
            Ui.TapTip(b, Term(next.Name ?? "Next region", open ? "Travel on to the next region's road." : "The next region. It opens when this region's boss is beaten."), true);
        }

        /// <summary>GG-T2843: a reached bar's action, as the old region list's rows were: a battle to its confirm page, a
        /// settlement arrived at the first time (<see cref="Checkpoints.Arrive"/>), rested at after (<see cref="Checkpoints.Rest"/>).
        /// Null otherwise (GG-T2844: the bar sheet then shows no action).</summary>
        private System.Action BarTap(RoadMajor m, bool reached)
        {
            var region = Region;
            var e = m.Entry;
            if (!reached || region == null || e == null) return null;
            string rid = region.Id, key = m.Key;
            if (m.Kind == RoadNodeKind.Battle)
                return C.TryStage(e.Id) is StageDef st ? () => App.Router.Push(new StageConfirmScreen(st.Id)) : (System.Action)null;
            if (m.Kind != RoadNodeKind.Settlement) return null;
            int index = region.Entries.IndexOf(e);
            if (index < 0) return null;
            return () =>
            {
                bool first = !Progression.IsSeen(S, e);
                var r = first ? Checkpoints.Arrive(C, S, rid, index) : Checkpoints.Rest(C, S, rid, e);
                // GG-T2962: the first arrival plays the settlement's crawl before the camped hub
                if (first && r.Ok && e.Id != null && C.Settlements.TryGetValue(e.Id, out var town)
                    && HubScreen.SettlementCrawl(C, town, out var mark) is CrawlDef crawl && (mark == null || !S.SeenCrawls.Contains(mark)))
                {
                    App.Persist();
                    App.Toast(r.Message ?? "The party is fully rested");
                    HubScreen.PlaySettlementCrawl(crawl, mark, true);
                    return;
                }
                RegionScreen.Rested(r, () => new RegionTravelScreen(rid, key));
            };
        }

        private void DrawChain(RegionRoad model, RoadChain chain, RoadSave st, int atPos, VisualElement parent, Dictionary<string, VisualElement> byKey)
        {
            if (chain == null || chain.Dots.Count == 0) return;
            int start = model.PositionIndex(chain.Dots[0].Id);
            int partyIndex = atPos < start - 1 || start < 0 ? int.MinValue / 2 : atPos - start;
            foreach (var d in chain.Dots)
                byKey[d.Id] = DotRow(d, partyIndex, st, parent);
        }

        private VisualElement DotRow(RoadDot d, int partyIndex, RoadSave st, VisualElement parent)
        {
            bool visited = st.Visited.Contains(d.Id);
            bool current = string.Equals(st.At, d.Id, System.StringComparison.OrdinalIgnoreCase);
            bool revealed = RegionRoad.Revealed(d.Index, partyIndex, visited);
            var row = new Button(() => OpenDotSheet(d, revealed)) { text = "", name = "travel-dot-" + d.Id };
            row.AddToClassList("travel-space");
            if (visited) row.AddToClassList("travel-space--visited");
            if (current) row.AddToClassList("travel-space--current");
            if (!revealed) row.AddToClassList("travel-space--hidden");
            row.style.minHeight = Kit.Row;
            parent.Add(row);
            if (current) Here(row);

            var icon = Ui.El("travel-space__icon", row);
            icon.name = "travel-space-icon";
            // owner: every button leads with an icon of its land (grassland, forest, rocks, a ruin...), unexplored ones too
            var tex = (string.IsNullOrEmpty(d.Terrain) ? null : Art.UiIcon("terrain-" + d.Terrain))
                ?? Art.UiIcon("place-" + (RoadPlaces.Of(Region, null) ?? "field"));
            if (tex != null) icon.style.backgroundImage = new StyleBackground(tex);
            Ui.TapTip(icon, !string.IsNullOrEmpty(d.Terrain)
                ? Term(Pretty(d.Terrain), $"The road runs through {Pretty(d.Terrain).ToLowerInvariant()} here." + (revealed ? "" : " What waits there you can't make out yet."))
                : Term("Unexplored", "A space you haven't seen yet. Walk closer to make it out."));
            var title = new MarqueeLabel(revealed ? SpaceName(d) : "Unexplored") { name = "label" };
            title.AddToClassList("travel-space__title");
            row.Add(title);
            Ui.TapTip(row, revealed ? KindTerm(d.Kind) : Term("Unexplored", "A space you haven't seen yet. Walk closer to make it out."), true);
            if (!revealed) return row;

            void Badge(string iconId, GlossaryEntry tip, string name)
            {
                var b = RowIcon.SetIcon(iconId, "travel-space__badge");
                b.name = name;
                row.Add(b);
                Ui.TapTip(b, tip);
            }
            if (d.Kind == RoadDotKind.Story) Badge(RowIcon.IconId(RowKind.Lore), KindTerm(RoadDotKind.Story), "travel-space-story");
            if (d.EncounterCapable) Badge("map-danger", Term("Wild", "Foes roam here: passing through may spring an ambush. Right after you beat them it is rare; a rest at a camp or settlement brings them back."), "travel-space-wild");
            if (d.HasCamp || string.Equals(st.Camp ?? "", d.Id, System.StringComparison.OrdinalIgnoreCase))
                Badge("map-camp", Term("Camp", "Your camp on this road: rest and eat here for free."), "travel-dot-camp-badge");
            if (d.Mystery)
            {
                var badge = new Label("?") { name = "travel-dot-mystery" };
                badge.AddToClassList("travel-dot__mystery");
                row.Add(badge);
                Ui.TapTip(badge, Term("Mystery", "Something unusual is here. Step on it to find out what."));
            }
            return row;
        }

        /// <summary>A space's button label: a stage or story beat by its own name, a quiet space by its terrain, else its kind.</summary>
        private string SpaceName(RoadDot d) =>
            d.Kind == RoadDotKind.Empty && !string.IsNullOrEmpty(d.Terrain) ? RoadStops.SpotName(C, Region?.Id, d) ?? Pretty(d.Terrain) : DotName(d);

        private static string Pretty(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            var s = id.Replace('-', ' ').Replace('_', ' ');
            return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }

        private string DotName(RoadDot d) => d.Kind == RoadDotKind.Stage && d.Entry != null && C.TryStage(d.Entry.Id) is StageDef stage && !string.IsNullOrEmpty(stage.Name)
            ? stage.Name // GG-T2886: a prologue battle reads as its stage
            : d.Kind == RoadDotKind.Story && d.Entry != null && !string.IsNullOrEmpty(d.Entry.Name) ? d.Entry.Name : KindTerm(d.Kind).Term;

        private static GlossaryEntry Term(string term, string text) => new GlossaryEntry { Id = "road-" + term.ToLowerInvariant().Replace(' ', '-'), Term = term, Text = text };

        /// <summary>The road glossary card for a dot kind (code-defined until the Prose glossary carries them).</summary>
        private static GlossaryEntry KindTerm(RoadDotKind kind)
        {
            switch (kind)
            {
                case RoadDotKind.Treasure: return Term("Treasure", "Something worth taking lies here. It can be found once.");
                case RoadDotKind.Gather: return Term("Gathering spot", "Materials grow here. It gives again after a few steps elsewhere.");
                case RoadDotKind.Grind: return Term("Training ground", "A place to sharpen your party. It pays experience again after a few steps elsewhere.");
                case RoadDotKind.SideQuest: return Term("Side road", "Someone or something here may need your help.");
                case RoadDotKind.SetPiece: return Term("Set battle", "A fight that blocks the road. Win it to pass; a win is a checkpoint.");
                case RoadDotKind.Story: return Term("Story", "Something happens here on the way.");
                case RoadDotKind.Stage: return Term("Battle", "A battle on the way. Step onto it to fight it; the story moves on once it is won."); // GG-T2886
                default: return Term("Road", "A quiet stretch of road.");
            }
        }

        /// <summary>Scenario hook: scrolls the road to <paramref name="share"/> of its range (0 the top, 1 the bottom).
        /// False until laid out with somewhere to scroll.</summary>
        public bool ScrollToShare(float share)
        {
            var sv = scroll;
            if (sv == null) return false;
            float range = sv.contentContainer.layout.height - sv.contentViewport.layout.height;
            if (float.IsNaN(range) || range <= 0f) return false;
            sv.scrollOffset = new Vector2(sv.scrollOffset.x, Mathf.Clamp01(share) * range);
            return true;
        }

        /// <summary>Scenario hook (shots only): shows <paramref name="text"/> as the name of the current open major's bar
        /// (else the first bar), so a long name can be shot scrolling. Changes only the label. False until the bars exist.</summary>
        public bool RenameMajor(string text)
        {
            var root = scroll?.contentContainer;
            if (root == null || string.IsNullOrEmpty(text)) return false;
            var bars = root.Query(className: "travel-bar").ToList().Where(b => !b.ClassListContains("travel-bar--hidden")).ToList();
            var bar = bars.LastOrDefault() ?? root.Q(className: "travel-bar");
            var label = bar?.Q<MarqueeLabel>("label");
            if (label == null) return false;
            label.text = text;
            renamedTo = text;
            return true;
        }
    }
}
