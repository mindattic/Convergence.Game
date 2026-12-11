using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T2970 (owner, GG-T2969: the horizontal road map replaces GG-T2842's top-to-bottom list): one region's road laid
    /// left to right in <see cref="RegionRoad.Positions"/> order on a strip the player swipes sideways, over its road plates.
    /// The Approach spaces, then each major as a large round node (revealed: its type icon, with its one-line marquee name
    /// under it; the next one past the party: <see cref="RegionRoad.HiddenMajorLabel"/>, dimmed), then the chain of spaces
    /// leaving it while the party has reached it. A space is a small circle raised or lowered off the strip's middle by
    /// <see cref="RoadDot.Bend"/>, so the path winds; one line runs through every stop in order. Visited spaces in the accent
    /// colour, the party's spot pinned and scrolled to the middle.
    /// Every bar, dot, icon and badge explains itself on tap or long-press. Tapping a dot opens its sheet (GG-T2821,
    /// RegionTravelScreen.Dots.cs); tapping a revealed bar opens its sheet (GG-T2844, RegionTravelScreen.Bars.cs) with
    /// the old region list's row info and actions (that list retired, GG-T2845): a reached battle enters <see cref="StageConfirmScreen"/>, a
    /// settlement arrives or rests. Back goes to the region before this one, when there is one.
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

        /// <summary>Share of the strip's height a full bend moves a space off its middle (each way).</summary>
        private const float BendPct = 28f;
        /// <summary>GG-T2970: a space's column width and a major's, as shares of the tap row.</summary>
        private const float DotColumn = 1.1f, MajorColumn = 2.6f, MajorNode = 1.5f;

        private ScrollingBackdrop road;
        private ScrollView scroll;
        private string renamedTo;
        /// <summary>Each drawn stop (dot id or major key) to its element: where the walk's marker goes (GG-T2822).</summary>
        private Dictionary<string, VisualElement> stops;
        /// <summary>GG-T2970: the drawn stops in road order, for the path line through them.</summary>
        private List<VisualElement> stopOrder;
        private VisualElement pathLine;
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
        }

        protected override void BuildBody(VisualElement body)
        {
            var region = Region;
            scroll = new ScrollView(ScrollViewMode.Horizontal) { name = "travel-scroll" };
            scroll.AddToClassList("travel-scroll");
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            body.Add(scroll);
            road?.Follow(scroll);
            if (region == null) { Ui.Empty("That region is gone.", scroll); return; }
            var strip = scroll.contentContainer;
            strip.style.flexDirection = FlexDirection.Row;
            strip.style.height = Length.Percent(100);
            strip.style.paddingLeft = strip.style.paddingRight = Space.S32;
            stopOrder = new List<VisualElement>();
            pathLine = PathLine(strip);
            RoadRelief.Add(strip, body, C, S, region.Id); // GG-T2971: the region's map and its clouds under the road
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
                stopOrder.Add(byKey[m.Key] = Bar(m, i, progress, st, scroll));
                if (i > progress) continue;
                var leaving = i < model.Majors.Count - 1 ? (i < model.Chains.Count ? model.Chains[i] : null) : model.Trail;
                if (leaving != null) DrawChain(model, leaving, st, atPos, scroll, byKey);
            }
            // GG-T2960: the spot a wipe brings the party back to, marked with a waystone
            string checkpoint = Checkpoints.RoadCheckpoint(C, S, region, model);
            if (!string.IsNullOrEmpty(checkpoint) && byKey.TryGetValue(checkpoint, out var checkpointAt)) MarkCheckpoint(checkpointAt);

            VisualElement target = null;
            if (!string.IsNullOrEmpty(focusKey)) byKey.TryGetValue(focusKey, out target);
            if (target == null && !string.IsNullOrEmpty(st.At)) byKey.TryGetValue(st.At, out target);
            if (target != null)
            {
                void Centre(GeometryChangedEvent _)
                {
                    scroll.contentContainer.UnregisterCallback<GeometryChangedEvent>(Centre);
                    float x = target.worldBound.center.x - scroll.contentContainer.worldBound.x - scroll.contentViewport.layout.width / 2f;
                    float range = scroll.contentContainer.layout.width - scroll.contentViewport.layout.width;
                    if (float.IsNaN(x) || float.IsNaN(range)) return;
                    scroll.scrollOffset = new Vector2(Mathf.Clamp(x, 0f, Mathf.Max(0f, range)), scroll.scrollOffset.y);
                }
                scroll.contentContainer.RegisterCallback<GeometryChangedEvent>(Centre);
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
            return C.Settlements.TryGetValue(e.Id ?? "", out var t) && !string.IsNullOrEmpty(t?.Name) ? t.Name : e.Id;
        }

        private string MajorName(RoadMajor m)
        {
            var e = m.Entry;
            if (e == null) return m.Key;
            if (!string.IsNullOrEmpty(e.Name)) return e.Name;
            if (m.Kind == RoadNodeKind.Battle) return C.TryStage(e.Id)?.Name ?? e.Id;
            return e.Id;
        }

        /// <summary>GG-T2960: badges the road's checkpoint (a dot or a bar) with a waystone.</summary>
        private void MarkCheckpoint(VisualElement at)
        {
            at.AddToClassList("travel-checkpoint");
            var stone = RowIcon.SetIcon("map-waystone", "travel-checkpoint__icon");
            stone.name = "travel-checkpoint";
            at.Add(stone);
            Ui.TapTip(stone, Term("Checkpoint", "Checkpoint: a wipe brings you back here, every hero healed to full."));
        }

        private VisualElement Bar(RoadMajor m, int index, int progress, RoadSave st, VisualElement parent)
        {
            bool revealed = RegionRoad.MajorRevealed(index, progress);
            string name = revealed ? MajorName(m) : RegionRoad.HiddenMajorLabel;
            // GG-T2844: a revealed bar opens its sheet (RegionTravelScreen.Bars.cs); a hidden one only says something lies ahead.
            bool reached = index <= progress;
            // GG-T2970: a column holding a large round node, its name on one marquee line under it
            var column = Ui.El("travel-major", parent);
            column.style.width = Kit.Row * MajorColumn;
            column.pickingMode = PickingMode.Ignore;
            var bar = new Button(revealed ? () => OpenBarSheet(m, reached) : (System.Action)(() => App.Toast("Something lies ahead"))) { text = "", name = "travel-major-" + m.Key };
            bar.AddToClassList("travel-bar");
            if (m.Kind == RoadNodeKind.Settlement) bar.AddToClassList("travel-bar--town");
            if (string.Equals(st.At, m.Key, System.StringComparison.OrdinalIgnoreCase)) bar.AddToClassList("travel-bar--current");
            bar.style.width = bar.style.height = Kit.Row * MajorNode;
            column.Add(bar);
            var title = new MarqueeLabel(name) { name = "label" };
            title.AddToClassList("travel-bar__title");
            title.style.width = Kit.Row * MajorColumn - Space.S8;
            bar.Add(title);
            if (revealed)
            {
                // GG-T2973: the node names its place (a town, a cave, a keep...), its icon drawn large in the circle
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
                        ? "A settlement on the road: rest, trade and talk. Reaching one is a checkpoint."
                        : (place == "lair" ? "The lair of this region's strongest foe: a hand-built battle of five waves. Win it to walk on past."
                            : "A hand-built battle of five waves" + (string.IsNullOrEmpty(placeName) ? "" : " at a " + placeName.ToLowerInvariant()) + ". Win it to walk on past.")), false);
                Ui.TapTip(bar, Term(name, m.Kind == RoadNodeKind.Settlement ? "A settlement on this road." : "A battle on this road."), true);
                if (questMarks != null && questMarks.TryGetValue(m.Key, out var quests) && quests.Count > 0)
                {
                    // GG-T2632: a quest worked here, or a ready one to hand in at this settlement
                    bool handIn = quests.Any(x => x.handIn);
                    var badge = RowIcon.SetIcon("map-quest", "travel-bar__quest");
                    badge.name = "travel-quest";
                    if (handIn) badge.AddToClassList("travel-bar__quest--ready");
                    bar.Add(badge);
                    string names = string.Join(", ", quests.Select(x => x.quest.Name));
                    Ui.TapTip(badge, Term(handIn ? "Quest to hand in" : "Quest", handIn
                        ? $"Hand in here: {names}."
                        : $"Worked here: {names}."));
                }
                if (m.Camp != null)
                {
                    // GG-T2960: a camp made on this bar
                    var fire = RowIcon.SetIcon("map-camp", "travel-bar__camp");
                    bar.Add(fire);
                    Ui.TapTip(fire, Term("Camp", "Your camp on this road: rest here for free, and a wipe brings you back here."));
                }
            }
            else
            {
                bar.AddToClassList("travel-bar--hidden");
                Ui.TapTip(bar, Term("What lies ahead", "Somewhere further down the road. Walk on to find out what waits there."), true);
            }
            return bar;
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
                stopOrder?.Add(byKey[d.Id] = DotRow(d, partyIndex, st, parent));
        }

        private VisualElement DotRow(RoadDot d, int partyIndex, RoadSave st, VisualElement parent)
        {
            var row = Ui.El("travel-dot-row", parent); // GG-T2970: a column of the sideways strip
            row.style.width = Kit.Row * DotColumn;
            row.pickingMode = PickingMode.Ignore;

            bool visited = st.Visited.Contains(d.Id);
            bool current = string.Equals(st.At, d.Id, System.StringComparison.OrdinalIgnoreCase);
            bool revealed = RegionRoad.Revealed(d.Index, partyIndex, visited);
            float tap = Kit.Row / 2f;

            var dot = new Button(() => OpenDotSheet(d, revealed)) { text = "", name = "travel-dot-" + d.Id };
            dot.AddToClassList("travel-dot");
            dot.style.width = dot.style.height = tap;
            dot.style.top = Length.Percent(50f + d.Bend * BendPct);
            dot.style.left = Length.Percent(50f);
            dot.style.marginLeft = -tap / 2f;
            row.Add(dot);
            var circle = Ui.El("travel-dot__base", dot);
            circle.pickingMode = PickingMode.Ignore;
            circle.AddToClassList(visited ? "travel-dot__base--visited" : "travel-dot__base--unvisited");
            if (current)
            {
                dot.AddToClassList("travel-dot--current");
                var pin = Ui.El("travel-dot__pin", dot);
                Ui.TapTip(pin, Term("You are here", "Where your party stands on this road."));
            }
            Ui.TapTip(dot, revealed ? KindTerm(d.Kind) : Term("Unexplored", "A spot on the road you haven't seen yet. Walk closer to make it out."), true);
            if (d.HasCamp || string.Equals(st.Camp ?? "", d.Id, System.StringComparison.OrdinalIgnoreCase))
            {
                // GG-T2824: the road's camp (a Camp Kit's, or a placed camp's) marked on its dot
                dot.AddToClassList("travel-dot--camp");
                var tent = RowIcon.SetIcon(RowIcon.IconId(RowKind.Home), "travel-dot__camp");
                dot.Add(tent);
                Ui.TapTip(tent, Term("Camp", "Your camp on this road: rest here for free, and a wipe brings you back here."));
            }

            if (!revealed) return dot;
            if (d.Kind == RoadDotKind.Story)
            {
                var story = RowIcon.SetIcon(RowIcon.IconId(RowKind.Lore), "travel-dot__story");
                dot.Add(story);
                Ui.TapTip(story, KindTerm(RoadDotKind.Story));
            }
            var tex = string.IsNullOrEmpty(d.Terrain) ? null : Art.UiIcon("terrain-" + d.Terrain);
            if (tex != null)
            {
                var terrain = Ui.El("travel-dot__terrain", row);
                terrain.style.backgroundImage = new StyleBackground(tex);
                terrain.style.top = Length.Percent(50f + d.Bend * BendPct);
                terrain.style.left = Length.Percent(50f);
                terrain.style.marginLeft = -28f; // half its 56px width: centred under the space
                terrain.style.marginTop = tap / 2f + Space.S8;
                Ui.TapTip(terrain, Term(Pretty(d.Terrain), $"The road runs through {Pretty(d.Terrain).ToLowerInvariant()} here."));
            }
            if (d.Mystery)
            {
                var badge = new Label("?") { name = "travel-dot-mystery" };
                badge.AddToClassList("travel-dot__mystery");
                dot.Add(badge);
                Ui.TapTip(badge, Term("Mystery", "Something unusual is here. Step on it to find out what."));
            }
            return dot;
        }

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

        /// <summary>Scenario hook: scrolls the road to <paramref name="share"/> of its range (0 the start, 1 the far end).
        /// False until laid out with somewhere to scroll.</summary>
        public bool ScrollToShare(float share)
        {
            var sv = scroll;
            if (sv == null) return false;
            float range = sv.contentContainer.layout.width - sv.contentViewport.layout.width;
            if (float.IsNaN(range) || range <= 0f) return false;
            sv.scrollOffset = new Vector2(Mathf.Clamp01(share) * range, sv.scrollOffset.y);
            return true;
        }

        /// <summary>GG-T2970: the road's line, drawn behind the stops through each one's centre in road order (a dark edge
        /// under a pale track; up to the party's spot in the accent colour). Redrawn whenever the strip lays out.</summary>
        private VisualElement PathLine(VisualElement strip)
        {
            var line = new VisualElement { name = "travel-path", pickingMode = PickingMode.Ignore };
            line.style.position = Position.Absolute;
            line.style.left = line.style.top = line.style.right = line.style.bottom = 0;
            strip.Add(line);
            line.generateVisualContent += ctx =>
            {
                if (stopOrder == null || stopOrder.Count < 2) return;
                var pts = new List<Vector2>();
                int party = -1;
                string at = Region == null ? null : RegionRoad.State(S, Region.Id).At;
                foreach (var el in stopOrder)
                {
                    var dot = el?.panel == null ? null : el;
                    if (dot == null) continue;
                    var c = dot.worldBound.center - line.worldBound.position;
                    if (float.IsNaN(c.x) || float.IsNaN(c.y)) continue;
                    if (stops != null && at != null && stops.TryGetValue(at, out var here) && here == el) party = pts.Count;
                    pts.Add(c);
                }
                if (pts.Count < 2) return;
                var p = ctx.painter2D;
                p.lineJoin = LineJoin.Round;
                p.lineCap = LineCap.Round;
                void Stroke(int from, int to, Color color, float width)
                {
                    if (to - from < 1) return;
                    p.strokeColor = color;
                    p.lineWidth = width;
                    p.BeginPath();
                    p.MoveTo(pts[from]);
                    for (int i = from + 1; i <= to; i++) p.LineTo(pts[i]);
                    p.Stroke();
                }
                Stroke(0, pts.Count - 1, new Color(0.05f, 0.05f, 0.07f, 0.85f), 12f);
                Stroke(0, pts.Count - 1, new Color(0.92f, 0.88f, 0.78f, 0.55f), 6f);
                if (party > 0) Stroke(0, party, Palette.Gold, 6f);
            };
            strip.RegisterCallback<GeometryChangedEvent>(_ => line.MarkDirtyRepaint());
            return line;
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
