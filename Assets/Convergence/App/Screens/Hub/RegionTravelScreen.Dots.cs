using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>GG-T2821: a road dot's sheet and the travel flow. Tapping a dot opens a small sheet naming it (kind, terrain)
    /// with what can be done there: Travel here (an adjacent, open step, <see cref="RegionRoad.CanMove"/>), Play (a story
    /// dot's beat), Fight (an unwon set piece the party stands on) and Camp here (spends a Camp Kit,
    /// <see cref="Checkpoints.MakeCampOnDot"/>; buying, crafting and forging stay camp-only, in the hub it opens).
    /// Arriving runs the order RoadBattles needs: note the first visit, <see cref="RegionRoad.Move"/>,
    /// <see cref="RoadStops.Reach"/> (its payout toasted), then <see cref="RoadBattles.SetPiece"/> or
    /// <see cref="RoadBattles.Encounter"/>; a fight launches its stage and its results settle it
    /// (<see cref="After(ContentDb, string, BattleReport)"/>: Won, Retreat, or a wipe back to the checkpoint) and return
    /// to the road at the dot. Road fights go through the Stamina gate as the overworld's library battles do.</summary>
    public sealed partial class RegionTravelScreen
    {
        /// <summary>The road fight under way (launched from a dot, not yet settled by its results).</summary>
        private static RoadBattle pending;
        /// <summary>The arrival payout line held over a fight, toasted on the road when the fight is over.</summary>
        private static string pendingNote;
        /// <summary>A line to toast once the road comes back (a fight's spoils, a payout).</summary>
        private static string arrivalNote;
        /// <summary>The last settled fight (stage id and where its results go), so a results rebuild settles only once.</summary>
        private static (string stage, System.Func<GameScreen> home) settled;
        /// <summary>GG-T2993: the road encounter just won (its stage id kept), for Keep hunting on the results screen.</summary>
        private static RoadBattle lastWon;

        private VisualElement dotSheet;

        /// <summary>Where a battle's results return to, settling a road fight first: a win pays its materials
        /// (<see cref="RoadBattles.Won"/>), a retreat steps back (<see cref="RoadBattles.Retreat"/>), a wipe falls back to the
        /// road's checkpoint (<see cref="Checkpoints.Wipe"/>). Any other stage as <see cref="After(ContentDb, string)"/>.</summary>
        public static System.Func<GameScreen> After(ContentDb c, string stageId, BattleReport report)
        {
            if (stageId != null && settled.stage == stageId && settled.home != null) return settled.home;
            var b = pending;
            if (b?.Stage == null || b.Stage.Id != stageId || report == null)
            {
                // GG-T2961: a wipe on a bar stage lands where the wipe put the party (RoadSave.At, set by Checkpoints.Wipe),
                // not back at the stage's bar. The line is set when the road opens, so a Retry leaves no stray toast.
                var region = stageId == null ? null : c?.ThemeOf(stageId);
                if (report == null || report.Victory || report.Retreated || report.Escaped || report.Withdrawn || region == null)
                    return After(c, stageId);
                string wiped = region.Id;
                return () =>
                {
                    var save = GameApp.I?.Save;
                    string at = save == null ? null : RegionRoad.State(save, wiped).At;
                    arrivalNote = WokeLine(c, save, wiped);
                    return new RegionTravelScreen(wiped, string.IsNullOrEmpty(at) ? null : at);
                };
            }
            pending = null;
            var app = GameApp.I;
            var s = app.Save;
            var lines = new List<string>();
            if (!string.IsNullOrEmpty(pendingNote)) lines.Add(pendingNote);
            pendingNote = null;
            if (report.Victory)
            {
                var mats = RoadBattles.Won(c, s, b, report.Meat);
                if (mats.Count > 0) lines.Add(UiText.Get("travel/spoils", ("items", Items(c, mats))));
                if (b.MeatCarried > 0) lines.Add(UiText.Get("travel/food-carried", ("n", b.MeatCarried)));
                lastWon = b;
            }
            else if (report.Retreated || report.Escaped || report.Withdrawn) RoadBattles.Retreat(c, s, b);
            else
            {
                RoadBattles.Retreat(c, s, b); // unregisters the stage
                Checkpoints.Wipe(c, s, b.RegionId);
                RegionRoad.State(s, b.RegionId).AfterWipe = true; // GG-T2846: saved, not static
                lines.Add(WokeLine(c, s, b.RegionId));
            }
            RoadBattles.End(s, b);
            app.Persist();
            arrivalNote = lines.Count > 0 ? string.Join("\n", lines) : null;
            string rid = b.RegionId, focus = RegionRoad.State(s, rid).At;
            settled = (stageId, () => new RegionTravelScreen(rid, string.IsNullOrEmpty(focus) ? null : focus));
            return settled.home;
        }

        /// <summary>GG-T2993: the road encounter won in <paramref name="stageId"/>'s battle (settled by <see cref="After(ContentDb, string, BattleReport)"/>)
        /// when the party can Keep hunting from it, else null.</summary>
        public static RoadBattle Huntable(ContentDb c, string stageId) =>
            lastWon?.Stage?.Id == stageId && RoadBattles.CanKeepHunting(c, lastWon) ? lastWon : null;

        /// <summary>GG-T2993: Keep hunting after <paramref name="won"/>: the next link's wave at the same spot, launched in
        /// place of the results (Stamina-gated as every road fight is). False when the spot has no game left to draw.</summary>
        public static bool KeepHunting(ContentDb c, RoadBattle won)
        {
            var app = GameApp.I;
            var next = RoadBattles.KeepHunting(c, app?.Save, won);
            if (next?.Stage == null) return false;
            lastWon = null;
            Fight(next, replace: true);
            return true;
        }

        /// <summary>GG-T2981: after a wipe, where the party stands: back where it was before the fight, nothing else lost.</summary>
        private static string WokeLine(ContentDb c, SaveData s, string regionId) =>
            UiText.Get("travel/woke");

        private static string Items(ContentDb c, IEnumerable<ItemCount> items) =>
            string.Join(", ", items.Where(i => i?.Item != null).Select(i => $"{i.Count} {c.ItemName(i.Item)}"));

        /// <summary>Toasts the held arrival line once the road is up again.</summary>
        private void ShowArrivalNote()
        {
            if (string.IsNullOrEmpty(arrivalNote)) return;
            App.Toast(arrivalNote);
            arrivalNote = null;
        }

        /// <summary>GG-T2822: the stops from where the party stands to <paramref name="to"/> (a dot id or major key), in walking
        /// order and ending on it, each step legal in turn by <see cref="RegionRoad.CanMove"/> (as <see cref="RegionRoad.Move"/>
        /// checks): a walk never passes an unwon set piece, an unplayed blocking story dot or an unpassed battle. Null when the
        /// party already stands there or can't reach it.</summary>
        private List<string> WalkPath(RegionRoad road, ThemeDef region, string to)
        {
            var st = RegionRoad.State(S, region.Id);
            string from = road.PositionIndex(st.At) == -2 ? "" : st.At;
            int f = road.PositionIndex(from), t = road.PositionIndex(to);
            if (t < 0 || t == f) return null;
            var positions = road.Positions();
            int dir = t > f ? 1 : -1;
            var path = new List<string>();
            string prev = from;
            for (int i = f + dir; ; i += dir)
            {
                string next = i < 0 ? "" : positions[i];
                if (!road.CanMove(prev, next, road.Passed(S),
                        key => road.Major(key) is RoadMajor m && Progression.IsPassed(C, S, region, Checkpoints.Anchor(region, m.Entry))))
                    return null;
                path.Add(next);
                if (i == t) return path;
                prev = next;
            }
        }

        /// <summary>GG-T2972: whether <paramref name="to"/> is one legal step from where the party stands: the road is walked
        /// one space at a time, never jumped.</summary>
        private bool OneStep(RegionRoad road, ThemeDef region, string to) => WalkPath(road, region, to)?.Count == 1;

        /// <summary>GG-T2972: the stop one space on (<paramref name="dir"/> +1) or back (-1) from the party that it may step to,
        /// or null (the road's end, its start, or the way is shut: an unwon set piece, an unpassed battle).</summary>
        private string NextStep(RegionRoad road, ThemeDef region, int dir)
        {
            var positions = road.Positions();
            int f = road.PositionIndex(RegionRoad.State(S, region.Id).At);
            if (f == -2) f = -1;
            int t = f + dir;
            if (t < 0 || t >= positions.Count) return null;
            return OneStep(road, region, positions[t]) ? positions[t] : null;
        }

        /// <summary>GG-T2972: how far a stop is, in spaces, for a sheet that can't step there in one.</summary>
        private string SpacesAway(RegionRoad road, ThemeDef region, string to)
        {
            int n = WalkPath(road, region, to)?.Count ?? 0;
            return n > 1 ? UiText.Get("travel/spaces-away", ("n", n)) : null;
        }

        /// <summary>GG-T2972: the step controls under the road: Back a space on the left, Walk on (the primary) on the right.
        /// Each moves the party exactly one space and arrives there in full (payout, encounter roll).</summary>
        private void StepBar(RegionRoad road, ThemeDef region, VisualElement body)
        {
            var bar = Ui.El("row", body);
            bar.name = "travel-steps";
            bar.style.flexShrink = 0;
            bar.style.alignItems = Align.Center;
            bar.style.paddingLeft = bar.style.paddingRight = Space.S16;
            bar.style.paddingBottom = Space.S8;
            string back = NextStep(road, region, -1), on = NextStep(road, region, +1);
            var prev = RowIcon.IconButton(UiText.Get("road/back-a-space"), RowKind.Back, () => { if (back != null) Walk(back); }, null, bar);
            prev.name = "travel-step-back";
            Ui.SetEnabled(prev, back != null);
            Ui.TapTip(prev, Road("back-a-space"), true);
            Ui.El("grow", bar);
            var next = RowIcon.IconButton(UiText.Get("road/walk-on"), RowKind.Enter, () => { if (on != null) Walk(on); }, "btn--primary", bar);
            next.name = "travel-step-on";
            Ui.SetEnabled(next, on != null);
            Ui.TapTip(next, Road("walk-on", on != null ? "text" : "shut"), true);
        }

        private void CloseDotSheet()
        {
            var s = dotSheet;
            dotSheet = null;
            if (s != null) Ui.CloseSheet(s, false);
        }

        /// <summary>Opens dot <paramref name="d"/>'s sheet.</summary>
        private void OpenDotSheet(RoadDot d, bool revealed)
        {
            var region = Region;
            if (region == null || d == null) return;
            CloseDotSheet();
            VisualElement sh = null;
            sh = dotSheet = Ui.Sheet("travel-dot-sheet", () => { if (dotSheet == sh) dotSheet = null; });
            string rid = region.Id;
            var road = RegionRoad.Build(C, S, rid);
            var st = RegionRoad.State(S, rid);
            bool here = string.Equals(st.At, d.Id, System.StringComparison.OrdinalIgnoreCase);
            bool visited = st.Visited.Contains(d.Id);

            var head = Ui.El("row", sh);
            head.style.alignItems = Align.Center;
            var title = new MarqueeLabel(revealed ? SpaceName(d) : UiText.Get("road/unexplored")) { name = "travel-dot-sheet-title" };
            title.AddToClassList("grow");
            head.Add(title);
            Ui.TapTip(title, revealed ? KindTerm(d.Kind) : Road("unexplored", "spot"));
            var close = Ui.IconButton(RowKind.Close, CloseDotSheet, head);
            close.name = "travel-dot-sheet-close";
            Ui.NoTip(close, "closes the sheet");

            var about = Ui.Para(revealed ? KindTerm(d.Kind).Text : UiText.Get("travel/cant-make-out"), sh, "dim");
            about.style.whiteSpace = WhiteSpace.Normal;
            if (revealed && !string.IsNullOrEmpty(d.Terrain)) Ui.Caption(Pretty(d.Terrain), sh);
            if (revealed && d.Mystery && !visited) Ui.Caption(UiText.Get("travel/unusual"), sh, "gold");
            if (here) Ui.Caption(UiText.Get("travel/party-here"), sh, "gold");
            else if (revealed && d.Kind == RoadDotKind.SetPiece && st.Won.Contains(d.Id)) Ui.Caption(UiText.Get("travel/won-open"), sh);
            else if (revealed && (d.Kind == RoadDotKind.Treasure || d.Kind == RoadDotKind.SideQuest) && st.Paid != null && st.Paid.Contains(d.Id))
                Ui.Caption(UiText.Get("travel/taken"), sh, "dim");

            var foot = Ui.El("kit-footer", sh);
            if (!here && OneStep(road, region, d.Id)) // GG-T2972: one space at a time
            {
                var go = RowIcon.IconButton(UiText.Get("road/step-here"), RowKind.Enter, () => { CloseDotSheet(); Walk(d.Id); }, "btn--primary", foot);
                go.name = "travel-dot-go";
                Ui.TapTip(go, Road("step-here"), true);
            }
            else if (!here && SpacesAway(road, region, d.Id) is string far) Ui.Caption(far, sh, "dim").name = "travel-dot-far";
            if (revealed && d.Kind == RoadDotKind.Story && d.Entry != null)
            {
                int index = region.Entries.IndexOf(d.Entry);
                var play = index < 0 ? null : RegionScreen.BeatPlay(C, region, index, Progression.IsSeen(S, d.Entry),
                    screen => App.Router.Replace(screen), () => new RegionTravelScreen(rid, d.Id));
                if (play != null)
                {
                    var b = RowIcon.IconButton(UiText.Get("common/play"), RowKind.Lore, () => { CloseDotSheet(); play(); }, null, foot);
                    b.name = "travel-dot-play";
                    Ui.TapTip(b, Road("play"), true);
                }
            }
            if (here && d.Prologue && StoryBeats.IsPrologueStop(d.Id)) // GG-T2886: the prologue waits on this stop
            {
                var go = RowIcon.IconButton(UiText.Get(d.Kind == RoadDotKind.Stage ? "travel/fight" : "common/play"), d.Kind == RoadDotKind.Stage ? RowKind.Enter : RowKind.Lore,
                    () => { CloseDotSheet(); App.Router.Replace(StoryBeats.PrologueStop(d.Id)); }, "btn--primary", foot);
                go.name = "travel-dot-prologue";
                Ui.TapTip(go, KindTerm(d.Kind), true);
            }
            if (here && d.Kind == RoadDotKind.SetPiece && !st.Won.Contains(d.Id))
            {
                var fight = RowIcon.IconButton(UiText.Get("travel/fight"), RowKind.Enter, () =>
                {
                    CloseDotSheet();
                    var battle = RoadBattles.SetPiece(C, S, rid, d.Id);
                    if (battle == null) { App.Toast(UiText.Get("travel/nothing-waits")); return; }
                    Fight(battle);
                }, "btn--primary", foot);
                fight.name = "travel-dot-fight";
                Ui.TapTip(fight, KindTerm(RoadDotKind.SetPiece), true);
            }
            if (here && revealed && d.Kind == RoadDotKind.Empty) // GG-T2982: a quiet place: explore it, camp, or move on
            {
                bool explored = st.Paid != null && st.Paid.Contains(RoadStops.ExploredKey(d.Id));
                var look = RowIcon.IconButton(UiText.Get(explored ? "travel/explored" : "road/explore"), RowKind.Lore, () =>
                {
                    CloseDotSheet();
                    var found = RoadStops.Explore(C, S, rid, d.Id);
                    App.Persist();
                    App.Toast(found.Taken ? UiText.Get("road/explore/done") : PayoutText(found) ?? UiText.Get("travel/nothing-found"));
                    App.Router.Replace(new RegionTravelScreen(rid, d.Id));
                }, null, foot);
                look.name = "travel-dot-explore";
                Ui.SetEnabled(look, !explored);
                Ui.TapTip(look, Road("explore", explored ? "done" : "text"), true);
                if (NextStep(road, region, +1) is string onward)
                {
                    var on = RowIcon.IconButton(UiText.Get("road/move-on"), RowKind.Enter, () => { CloseDotSheet(); Walk(onward); }, "btn--primary", foot);
                    on.name = "travel-dot-move-on";
                    Ui.TapTip(on, Road("move-on"), true);
                }
            }
            if (here && d.CanCamp)
            {
                bool free = string.Equals(st.Camp ?? "", d.Id, System.StringComparison.OrdinalIgnoreCase)
                    || string.Equals(st.Checkpoint ?? "", d.Id, System.StringComparison.OrdinalIgnoreCase) || d.HasCamp;
                int kits = CampKits.Count(S);
                var camp = RowIcon.IconButton(UiText.Get("road/camp-here"), RowKind.Home, () =>
                {
                    CloseDotSheet();
                    RegionScreen.Rested(Checkpoints.MakeCampOnDot(C, S, rid, d.Id), () => new RegionTravelScreen(rid, d.Id), camp: true);
                }, null, foot, confirmTap: true);
                camp.name = "travel-dot-camp";
                // GG-T2960: the commit line names how many stops past this camp lock again
                var campRegion = Region;
                int relock = campRegion == null ? 0
                    : Checkpoints.RelockCount(C, S, campRegion, Checkpoints.RoadAnchor(campRegion, RegionRoad.Build(C, S, rid), d.Id));
                string commit = (free ? "travel/camp-free" : "travel/camp-kit") + (relock <= 0 ? "" : relock == 1 ? "-relock-one" : "-relock");
                Ui.Commit(camp, () => UiText.Get(commit, ("kits", kits), ("n", relock)), always: true);
                Ui.SetEnabled(camp, free || kits > 0);
                Ui.TapTip(camp, Road("camp-here"), true);
            }
        }

        /// <summary>What arriving at one stop of a walk brought. <see cref="Halt"/> ends the walk there.</summary>
        private sealed class Arrival
        {
            public bool Failed, Story;
            public RoadBattle Battle;
            public DialogueDef Meeting;
            /// <summary>GG-T2886: the unpassed prologue stop arrived at (its dot id), played as the walk ends.</summary>
            public string Prologue;
            /// <summary>GG-T3768: the settlement just walked into for the first time, and the rest it gave: its crawl and the
            /// camped hub follow as the walk ends.</summary>
            public EntryDef Town;
            public Result Rested;
            public bool Halt => Failed || Story || Battle != null || Meeting != null || Prologue != null || Town != null;
        }

        /// <summary>GG-T2822: seconds the marker takes from one stop to the next (short: play-anywhere).</summary>
        private const float StrideSeconds = 0.35f;

        /// <summary>A walk is under way: the sheets and Back wait for it.</summary>
        private bool walking;
        /// <summary>The player tapped (or pressed Back) during the walk: the rest of it runs without the animation.</summary>
        private bool skipWalk;

        /// <summary>GG-T2822: walks the party to <paramref name="to"/> (a dot id or major key) stop by stop along
        /// <see cref="WalkPath"/>: the marker slides from stop to stop while the road (and its plates) scroll to keep it
        /// centred, and every stop on the way is arrived at in full (<see cref="ArriveAt"/>: the move, its payout, its
        /// encounter roll). A fight, a meeting or an unplayed story beat stops the walk on that spot. A tap anywhere skips the
        /// animation (the stops still roll); Reduce Motion (and the harness) walks it at once.</summary>
        private void Walk(string to)
        {
            var region = Region;
            if (region == null || walking) return;
            var path = WalkPath(RegionRoad.Build(C, S, region.Id), region, to);
            if (path == null) { App.Toast(UiText.Get("travel/road-closed")); App.Audio.Sfx("ui.error"); return; }
            bool animate = !App.Settings.ReduceMotion && !Tween.Instant && !TestMode.Active && scroll?.panel != null && stops != null;
            // With nothing to animate the routine never yields, so it runs through here and now.
            App.StartCoroutine(WalkRoutine(region, path, animate));
        }

        private IEnumerator WalkRoutine(ThemeDef region, List<string> path, bool animate)
        {
            walking = true;
            skipWalk = false;
            string at = RegionRoad.State(S, region.Id).At ?? "";
            VisualElement veil = null, walker = null;
            if (animate)
            {
                veil = WalkVeil();
                walker = Walker(at);
            }
            var notes = new List<string>();
            Arrival last = null;
            for (int i = 0; i < path.Count; i++)
            {
                string next = path[i];
                if (walker != null && !skipWalk) yield return Stride(walker, at, next);
                last = ArriveAt(region, next, notes, i == path.Count - 1);
                if (last.Failed) break;
                at = next;
                if (last.Halt) break;
            }
            veil?.RemoveFromHierarchy();
            walker?.RemoveFromHierarchy();
            walking = false;
            if (last != null && !last.Failed) App.Audio.Sfx("road.arrive"); // GG-T2900: the party settles on its stop
            EndWalk(region, at, last, notes);
        }

        /// <summary>Arrives at stop <paramref name="id"/> as a single step always did (GG-T2821): note the first visit,
        /// <see cref="RegionRoad.Move"/> (a settlement past the checkpoint arrives on its own), then on a dot
        /// <see cref="RoadStops.Reach"/> and <see cref="RoadBattles.SetPiece"/> or <see cref="RoadBattles.Encounter"/>. Lines
        /// worth showing go on <paramref name="notes"/>; a spot already picked clean says so only at the walk's end.</summary>
        private Arrival ArriveAt(ThemeDef region, string id, List<string> notes, bool end)
        {
            string rid = region.Id;
            var st = RegionRoad.State(S, rid);
            var d = RegionRoad.Build(C, S, rid).Dot(id);
            var entry = RegionRoad.Build(C, S, rid).Major(id)?.Entry;
            bool unseen = entry != null && entry.Kind == EntryKind.Settlement && !Progression.IsSeen(S, entry);
            var moved = RegionRoad.Move(C, S, rid, id);
            if (!moved.Ok) { App.Toast(moved.Message ?? UiText.Get("travel/road-closed")); App.Audio.Sfx("ui.error"); return new Arrival { Failed = true }; }
            if (unseen && Progression.IsSeen(S, entry)) return new Arrival { Town = entry, Rested = moved }; // GG-T3768
            if (!string.IsNullOrEmpty(moved.Message)) notes.Add(moved.Message);
            if (d == null)
            {
                // GG-T2980: passing a won stage's space may spring an ambush too
                bool wiped = st.AfterWipe;
                st.AfterWipe = false;
                var ambush = RoadBattles.Encounter(C, S, rid, id, wiped);
                if (ambush != null) ambush.AfterWipe = wiped;
                return new Arrival { Battle = ambush };
            }
            if (d.Prologue && !RegionRoad.ProloguePassed(S, d.Id)) return new Arrival { Prologue = d.Id }; // GG-T2886
            var pay = RoadStops.Reach(C, S, rid, d.Id);
            bool afterWipe = st.AfterWipe; // GG-T2846: kept on the save so a restart still remembers the wipe
            st.AfterWipe = false;
            RoadBattle battle = d.Kind == RoadDotKind.SetPiece
                ? (st.Won.Contains(d.Id) ? null : RoadBattles.SetPiece(C, S, rid, d.Id))
                : RoadBattles.Encounter(C, S, rid, d.Id, afterWipe);
            if (battle != null) battle.AfterWipe = afterWipe;
            if (pay != null && (end || !(pay.Taken || pay.Regrowing)) && PayoutText(pay) is string note && note.Length > 0) notes.Add(note);
            return new Arrival
            {
                Battle = battle,
                Meeting = battle == null ? pay?.Meeting : null,
                Story = battle == null && pay?.Meeting == null && d.Kind == RoadDotKind.Story && d.Entry != null
                    && !Progression.IsSeen(S, d.Entry) && region.Entries.IndexOf(d.Entry) >= 0,
            };
        }

        /// <summary>The walk is over at <paramref name="at"/>: the road redrawn there, then what stopped it (a fight, a
        /// meeting, a story beat), the walk's finds toasted (held over a fight, as before).</summary>
        private void EndWalk(ThemeDef region, string at, Arrival last, List<string> notes)
        {
            string rid = region.Id;
            App.Persist();
            string note = notes.Count > 0 ? string.Join("\n", notes) : null;
            App.Router.Replace(new RegionTravelScreen(rid, string.IsNullOrEmpty(at) ? null : at));
            if (last?.Battle != null)
            {
                pendingNote = note;
                if (!last.Battle.SetPiece)
                    App.Toast(RoadBattles.QuestFoes(C, S)?.Invoke(last.Battle.Stage) == true
                        ? UiText.Get("travel/ambush-quest") // GG-T2974
                        : UiText.Get("travel/ambush"));
                Fight(last.Battle);
                return;
            }
            if (!string.IsNullOrEmpty(note)) App.Toast(note);
            else if (last != null && !last.Halt && RegionRoad.Build(C, S, rid).Dot(at) is RoadDot quiet && quiet.EncounterCapable)
                App.Toast(UiText.Get("travel/road-quiet")); // GG-T2972: the space's encounter roll came up empty
            if (last?.Town != null) { EnterTown(last.Town, last.Rested, true, rid, at); return; } // GG-T3768: as its bar's Arrive
            if (last?.Prologue != null) { App.Router.Replace(StoryBeats.PrologueStop(last.Prologue)); return; } // GG-T2886
            if (last?.Meeting != null) { App.Router.Replace(StoryBeats.Play(last.Meeting, () => new RegionTravelScreen(rid, at), rid)); return; }
            if (last != null && last.Story && RegionRoad.Build(C, S, rid).Dot(at) is RoadDot d)
            {
                int index = region.Entries.IndexOf(d.Entry);
                var play = index < 0 ? null : RegionScreen.BeatPlay(C, region, index, false, screen => App.Router.Replace(screen), () => new RegionTravelScreen(rid, d.Id));
                play?.Invoke();
            }
        }

        /// <summary>A clear cover over the whole page while the party walks: a tap on it skips the rest of the animation, and
        /// nothing under it (sheets, tabs, the header) can be pressed mid-walk.</summary>
        private VisualElement WalkVeil()
        {
            var veil = new VisualElement { name = "travel-walk-veil", pickingMode = PickingMode.Position };
            veil.style.position = Position.Absolute;
            veil.style.left = veil.style.top = veil.style.right = veil.style.bottom = 0;
            veil.RegisterCallback<PointerDownEvent>(e => { skipWalk = true; e.StopPropagation(); });
            scroll.panel.visualTree.Add(veil);
            return veil;
        }

        /// <summary>The party's marker for the walk, a pin over a dot-sized spot laid over the road at <paramref name="at"/>;
        /// the pin drawn on the party's dot hides while it walks.</summary>
        private VisualElement Walker(string at)
        {
            var root = scroll.contentContainer;
            foreach (var p in root.Query(className: "travel-dot__pin").ToList()) p.style.visibility = Visibility.Hidden;
            float size = Kit.Row / 2f;
            var walker = new VisualElement { name = "travel-walker", pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            walker.style.position = Position.Absolute;
            walker.style.width = walker.style.height = size;
            walker.style.left = walker.style.top = 0;
            var pin = Ui.El("travel-dot__pin", walker);
            pin.pickingMode = PickingMode.Ignore;
            root.Add(walker);
            if (Spot(at) is Vector2 p0) Place(walker, p0);
            return walker;
        }

        /// <summary>Where stop <paramref name="id"/> is drawn, in the road's content space (its centre); the start ("") is
        /// the list's top. Null when it isn't drawn.</summary>
        private Vector2? Spot(string id)
        {
            var root = scroll.contentContainer;
            if (string.IsNullOrEmpty(id)) return new Vector2(root.layout.width / 2f, 0f);
            if (stops == null || !stops.TryGetValue(id, out var el) || el?.panel == null) return null;
            var c = el.worldBound.center - root.worldBound.position;
            return float.IsNaN(c.x) || float.IsNaN(c.y) ? (Vector2?)null : c;
        }

        private static void Place(VisualElement walker, Vector2 p)
        {
            float half = walker.resolvedStyle.width / 2f;
            if (float.IsNaN(half)) half = Kit.Row / 4f;
            walker.style.translate = new Translate(p.x - half, p.y - half);
        }

        /// <summary>Slides the marker from stop <paramref name="from"/> to <paramref name="to"/> in <see cref="StrideSeconds"/>,
        /// scrolling the road to keep it centred (the road plates follow the scroll, so the land goes by); a tap ends the
        /// slide at once.</summary>
        private IEnumerator Stride(VisualElement walker, string from, string to)
        {
            var b = Spot(to);
            if (b == null) yield break;
            var a = Spot(from) ?? b.Value;
            float t = 0f;
            bool second = false;
            if (!skipWalk) App.Audio.Sfx("road.step", 0.7f); // GG-T2900: two footfalls a stride
            while (true)
            {
                float k = skipWalk ? 1f : Mathf.Clamp01(t / StrideSeconds);
                if (!second && k >= 0.5f && !skipWalk) { second = true; App.Audio.Sfx("road.step", 0.6f); }
                var p = Vector2.Lerp(a, b.Value, Ease.InOut(k));
                Place(walker, p);
                CentreOn(p.y);
                if (k >= 1f) yield break;
                IdleFrameRate.Stir();
                yield return null;
                t += Tween.Dt;
            }
        }

        /// <summary>Scrolls the list so content height <paramref name="y"/> sits mid-screen (clamped to its range).</summary>
        private void CentreOn(float y)
        {
            float view = scroll.contentViewport.layout.height;
            float range = scroll.contentContainer.layout.height - view;
            if (float.IsNaN(view) || float.IsNaN(range)) return;
            scroll.scrollOffset = new Vector2(scroll.scrollOffset.x, Mathf.Clamp(y - view / 2f, 0f, Mathf.Max(0f, range)));
        }

        /// <summary>GG-T2846: the app was closed mid-fight (the save holds a fight, nothing is pending in memory): rebuilds it
        /// and launches it again (the Stamina was spent when it first launched, so no gate). GG-T3809: a road meeting's
        /// fight (<see cref="RoadBattles.Queue"/>) is launched here too, as the road comes back from the talk; it costs no Stamina.</summary>
        private void ResumeFight()
        {
            if (pending != null || Region == null || TestMode.Active) return;
            var b = RoadBattles.Resume(C, S, Region.Id);
            if (b?.Stage == null) { App.Persist(); return; }
            pending = b;
            settled = default;
            App.Router.Push(new BattleScreen(b.Stage.Id));
        }

        /// <summary>Launches road fight <paramref name="battle"/> over the road (Stamina-gated as library battles are).</summary>
        private static void Fight(RoadBattle battle, bool replace = false)
        {
            var app = GameApp.I;
            if (battle?.Stage == null || app.Save == null) return;
            if (!RestedGate.Check(() => Fight(battle, replace))) return;
            RestedGate.Spend();
            TravelRules.SetOut(app.Save);
            pending = battle;
            settled = default;
            RoadBattles.Begin(app.Save, battle); // GG-T2846: a restart mid-fight resumes it
            app.Persist();
            if (replace) app.Router.Replace(new BattleScreen(battle.Stage.Id)); // GG-T2993: Keep hunting, over the results
            else app.Router.Push(new BattleScreen(battle.Stage.Id));
        }

        /// <summary>GG-T2824 (scenario <c>open: "road:N[/camp][/sheet]"</c>, shots only): sets this road's state directly
        /// (no payouts, fights or beats): the party on the <paramref name="dots"/>th dot (1-based, walking order) before the
        /// first major not yet passed (0 = the region's start), every dot before it visited; <paramref name="camp"/> makes
        /// the dot before it (else it) the road's camp and checkpoint; <paramref name="sheet"/> opens the next position's
        /// sheet (the preview of where the party would go). Rebuilds the road on the party. False until the road is built.</summary>
        public bool DevStandOn(int dots, bool camp, bool sheet)
        {
            var region = Region;
            if (scroll == null || region == null) return false;
            var road = RegionRoad.Build(C, S, region.Id);
            var st = RegionRoad.State(S, region.Id);
            var positions = road.Positions();
            int progress = PartyProgress(road, region);
            int limit = road.Majors.Count > 0 ? road.PositionIndex(road.Majors[progress].Key) : positions.Count;
            var reachable = positions.Take(Mathf.Max(0, limit)).Where(p => road.Dot(p) != null).ToList();
            int n = Mathf.Clamp(dots, 0, reachable.Count);
            st.Visited.Clear();
            st.Camp = null;
            st.Checkpoint = null;
            for (int i = 0; i < n; i++) st.Visited.Add(reachable[i]);
            st.At = n > 0 ? reachable[n - 1] : "";
            st.Steps = n;
            if (camp && n > 0)
            {
                var spot = road.Dot(reachable[Mathf.Max(0, n - 2)]);
                if (spot != null && !spot.CanCamp) spot = road.Dot(reachable[n - 1]);
                if (spot != null && spot.CanCamp) st.Camp = st.Checkpoint = spot.Id;
            }
            string rid = region.Id, at = st.At;
            int next = road.PositionIndex(at) + 1;
            string nextId = next >= 0 && next < positions.Count ? positions[next] : null;
            App.Router.Replace(new RegionTravelScreen(rid, string.IsNullOrEmpty(at) ? nextId : at) { devSheetOn = sheet ? nextId : null });
            return true;
        }

        /// <summary>GG-T2824: a position whose sheet opens once the road is built (<see cref="DevStandOn"/>'s sheet).</summary>
        private string devSheetOn;

        /// <summary>Opens the sheet of position <paramref name="id"/> as a tap on it would (a dot or a revealed bar).</summary>
        private void OpenSheetAt(string id)
        {
            var region = Region;
            if (region == null || string.IsNullOrEmpty(id)) return;
            var road = RegionRoad.Build(C, S, region.Id);
            var dot = road.Dot(id);
            if (dot != null)
            {
                var st = RegionRoad.State(S, region.Id);
                int start = road.PositionIndex(dot.Id) - dot.Index;
                int atPos = road.PositionIndex(st.At);
                int partyIndex = atPos < start - 1 || start < 0 ? int.MinValue / 2 : atPos - start;
                OpenDotSheet(dot, RegionRoad.Revealed(dot.Index, partyIndex, st.Visited.Contains(dot.Id)));
                return;
            }
            int m = road.Majors.FindIndex(x => string.Equals(x.Key, id, System.StringComparison.OrdinalIgnoreCase));
            int progress = PartyProgress(road, region);
            if (m >= 0 && RegionRoad.MajorRevealed(m, progress)) OpenBarSheet(road.Majors[m], m <= progress);
        }

        /// <summary>One line for what an arrival paid, or null for nothing.</summary>
        private string PayoutText(RoadPayout p)
        {
            if (p == null) return null;
            if (p.Taken) return UiText.Get("travel/nothing-left");
            if (p.Regrowing) return UiText.Get("travel/regrowing");
            var parts = new List<string>();
            if (p.Gold > 0) parts.Add(Ui.Gold(p.Gold));
            if (p.Items.Count > 0) parts.Add(Items(C, p.Items));
            if (p.XpEach > 0) parts.Add(UiText.Get("travel/xp-each", ("n", p.XpEach)));
            if (p.FindPoints > 0) parts.Add(UiText.Get("results/skill-find-value", ("n", p.FindPoints)));
            foreach (var (hero, from, to) in p.LevelUps)
            {
                parts.Add(UiText.Get("travel/reached-level", ("name", HeroNames.Short(C, S, hero)), ("level", to)));
                foreach (var id in Progression.UnlockedBetween(C, C.TryClass(hero), from, to)) parts.Add(UiText.Get("levelup/unlocked", ("name", C.TryAbility(id).Name))); // GG-T3724
            }
            if (p.Request != null) parts.Add(UiText.Get("travel/asks-help"));
            if (parts.Count == 0) return null;
            string found = UiText.Get("travel/found", ("list", string.Join(", ", parts)));
            // GG-T3793: a relic says its one line under the haul
            return p.Relic != null && C.Items.TryGetValue(p.Relic, out var relic) && !string.IsNullOrEmpty(relic.Description)
                ? found + "\n" + relic.Description : found;
        }
    }
}
