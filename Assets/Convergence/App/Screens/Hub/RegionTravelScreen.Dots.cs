using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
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
        /// <summary>Regions whose last road fight wiped the party: the next arrival there passes rightAfterWipe.</summary>
        private static readonly HashSet<string> wiped = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);

        private VisualElement dotSheet;

        /// <summary>Where a battle's results return to, settling a road fight first: a win pays its materials
        /// (<see cref="RoadBattles.Won"/>), a retreat steps back (<see cref="RoadBattles.Retreat"/>), a wipe falls back to the
        /// road's checkpoint (<see cref="Checkpoints.Wipe"/>). Any other stage as <see cref="After(ContentDb, string, bool)"/>.</summary>
        public static System.Func<GameScreen> After(ContentDb c, string stageId, BattleReport report)
        {
            if (stageId != null && settled.stage == stageId && settled.home != null) return settled.home;
            var b = pending;
            if (b?.Stage == null || b.Stage.Id != stageId || report == null) return After(c, stageId, report?.Victory ?? false);
            pending = null;
            var app = GameApp.I;
            var s = app.Save;
            var lines = new List<string>();
            if (!string.IsNullOrEmpty(pendingNote)) lines.Add(pendingNote);
            pendingNote = null;
            if (report.Victory)
            {
                var mats = RoadBattles.Won(c, s, b);
                if (mats.Count > 0) lines.Add("Spoils: " + Items(c, mats));
            }
            else if (report.Retreated || report.Escaped || report.Withdrawn) RoadBattles.Retreat(c, s, b);
            else
            {
                RoadBattles.Retreat(c, s, b); // unregisters the stage
                Checkpoints.Wipe(c, s, b.RegionId);
                wiped.Add(b.RegionId);
            }
            app.Persist();
            arrivalNote = lines.Count > 0 ? string.Join("\n", lines) : null;
            string rid = b.RegionId, focus = RegionRoad.State(s, rid).At;
            settled = (stageId, () => new RegionTravelScreen(rid, string.IsNullOrEmpty(focus) ? null : focus));
            return settled.home;
        }

        private static string Items(ContentDb c, IEnumerable<ItemCount> items) =>
            string.Join(", ", items.Where(i => i?.Item != null).Select(i => $"{i.Count} {c.TryItem(i.Item)?.Name ?? i.Item}"));

        /// <summary>Toasts the held arrival line once the road is up again.</summary>
        private void ShowArrivalNote()
        {
            if (string.IsNullOrEmpty(arrivalNote)) return;
            App.Toast(arrivalNote);
            arrivalNote = null;
        }

        /// <summary>The party may step from where it stands onto <paramref name="to"/> (as <see cref="RegionRoad.Move"/> checks).</summary>
        private bool CanStep(RegionRoad road, ThemeDef region, string to)
        {
            var st = RegionRoad.State(S, region.Id);
            string from = road.PositionIndex(st.At) == -2 ? "" : st.At;
            return road.CanMove(from, to, id => st.Won.Contains(id),
                key => road.Major(key) is RoadMajor m && Progression.IsPassed(C, S, region, Checkpoints.Anchor(region, m.Entry)));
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
            var title = new MarqueeLabel(revealed ? DotName(d) : "Unexplored") { name = "travel-dot-sheet-title" };
            title.AddToClassList("grow");
            head.Add(title);
            Ui.TapTip(title, revealed ? KindTerm(d.Kind) : Term("Unexplored", "A spot on the road you haven't seen yet. Walk closer to make it out."));
            var close = Ui.IconButton(RowKind.Close, CloseDotSheet, head);
            close.name = "travel-dot-sheet-close";
            Ui.NoTip(close, "closes the sheet");

            var about = Ui.Para(revealed ? KindTerm(d.Kind).Text : "You can't make it out from here.", sh, "dim");
            about.style.whiteSpace = WhiteSpace.Normal;
            if (revealed && !string.IsNullOrEmpty(d.Terrain)) Ui.Caption(Pretty(d.Terrain), sh);
            if (revealed && d.Mystery && !visited) Ui.Caption("Something unusual is here.", sh, "gold");
            if (here) Ui.Caption("Your party stands here.", sh, "gold");
            else if (revealed && d.Kind == RoadDotKind.SetPiece && st.Won.Contains(d.Id)) Ui.Caption("Won: the way is open.", sh);
            else if (revealed && (d.Kind == RoadDotKind.Treasure || d.Kind == RoadDotKind.SideQuest) && st.Paid != null && st.Paid.Contains(d.Id))
                Ui.Caption("Already taken.", sh, "dim");

            var foot = Ui.El("kit-footer", sh);
            if (!here && CanStep(road, region, d.Id))
            {
                var go = RowIcon.IconButton("Travel here", RowKind.Enter, () => { CloseDotSheet(); Travel(d); }, "btn--primary", foot);
                go.name = "travel-dot-go";
                Ui.TapTip(go, Term("Travel here", "Walk to this spot. Whatever is here pays out, and a fight may spring on the way."), true);
            }
            if (revealed && d.Kind == RoadDotKind.Story && d.Entry != null)
            {
                int index = region.Entries.IndexOf(d.Entry);
                var play = index < 0 ? null : RegionScreen.BeatPlay(C, region, index, Progression.IsSeen(S, d.Entry),
                    screen => App.Router.Replace(screen), () => new RegionTravelScreen(rid, d.Id));
                if (play != null)
                {
                    var b = RowIcon.IconButton("Play", RowKind.Lore, () => { CloseDotSheet(); play(); }, null, foot);
                    b.name = "travel-dot-play";
                    Ui.TapTip(b, Term("Play", "Play what happens here (again, once seen)."), true);
                }
            }
            if (here && d.Kind == RoadDotKind.SetPiece && !st.Won.Contains(d.Id))
            {
                var fight = RowIcon.IconButton("Fight", RowKind.Enter, () =>
                {
                    CloseDotSheet();
                    var battle = RoadBattles.SetPiece(C, S, rid, d.Id);
                    if (battle == null) { App.Toast("Nothing waits here yet."); return; }
                    Fight(battle);
                }, "btn--primary", foot);
                fight.name = "travel-dot-fight";
                Ui.TapTip(fight, KindTerm(RoadDotKind.SetPiece), true);
            }
            if (here && d.CanCamp)
            {
                bool free = string.Equals(st.Camp ?? "", d.Id, System.StringComparison.OrdinalIgnoreCase)
                    || string.Equals(st.Checkpoint ?? "", d.Id, System.StringComparison.OrdinalIgnoreCase) || d.HasCamp;
                int kits = CampKits.Count(S);
                var camp = RowIcon.IconButton("Camp here", RowKind.Home, () =>
                {
                    CloseDotSheet();
                    RegionScreen.Rested(Checkpoints.MakeCampOnDot(C, S, rid, d.Id), () => new RegionTravelScreen(rid, d.Id));
                }, null, foot, confirmTap: true);
                camp.name = "travel-dot-camp";
                Ui.Commit(camp, () => free ? "Camp here again: free" : $"Spend 1 Camp Kit (you have {kits})", always: true);
                Ui.SetEnabled(camp, free || kits > 0);
                Ui.TapTip(camp, Term("Camp here", "Spend a Camp Kit to make camp on this spot: the party rests to full and a wipe brings you back here. Buying, crafting and forging stay at camp."), true);
            }
        }

        /// <summary>Walks the party onto dot <paramref name="d"/> and runs what the arrival brings (see the class summary).</summary>
        private void Travel(RoadDot d)
        {
            var region = Region;
            if (region == null) return;
            string rid = region.Id;
            var st = RegionRoad.State(S, rid);
            bool firstVisit = !st.Visited.Contains(d.Id);
            var moved = RegionRoad.Move(C, S, rid, d.Id);
            if (!moved.Ok) { App.Toast(moved.Message ?? "The road is closed that way"); App.Audio.Sfx("ui.error"); return; }
            var pay = RoadStops.Reach(C, S, rid, d.Id);
            bool afterWipe = wiped.Remove(rid);
            RoadBattle battle = d.Kind == RoadDotKind.SetPiece
                ? (st.Won.Contains(d.Id) ? null : RoadBattles.SetPiece(C, S, rid, d.Id))
                : RoadBattles.Encounter(C, S, rid, d.Id, firstVisit, afterWipe);
            App.Persist();
            string note = PayoutText(pay);
            App.Router.Replace(new RegionTravelScreen(rid, d.Id));
            if (battle != null)
            {
                pendingNote = note;
                if (!battle.SetPiece) App.Toast("Ambush!");
                Fight(battle);
                return;
            }
            if (!string.IsNullOrEmpty(note)) App.Toast(note);
            if (pay.Meeting != null) { App.Router.Replace(StoryBeats.Play(pay.Meeting, () => new RegionTravelScreen(rid, d.Id), rid)); return; }
            if (d.Kind == RoadDotKind.Story && d.Entry != null && !Progression.IsSeen(S, d.Entry))
            {
                int index = region.Entries.IndexOf(d.Entry);
                var play = index < 0 ? null : RegionScreen.BeatPlay(C, region, index, false, screen => App.Router.Replace(screen), () => new RegionTravelScreen(rid, d.Id));
                play?.Invoke();
            }
        }

        /// <summary>Launches road fight <paramref name="battle"/> over the road (Stamina-gated as library battles are).</summary>
        private static void Fight(RoadBattle battle)
        {
            var app = GameApp.I;
            if (battle?.Stage == null || app.Save == null) return;
            if (!RestedGate.Check(() => Fight(battle))) return;
            RestedGate.Spend();
            TravelRules.SetOut(app.Save);
            pending = battle;
            settled = default;
            app.Persist();
            app.Router.Push(new BattleScreen(battle.Stage.Id));
        }

        /// <summary>One line for what an arrival paid, or null for nothing.</summary>
        private string PayoutText(RoadPayout p)
        {
            if (p == null) return null;
            if (p.Taken) return "Nothing left here.";
            if (p.Regrowing) return "Picked clean. It will grow back after a few more steps.";
            var parts = new List<string>();
            if (p.Gold > 0) parts.Add(Ui.Gold(p.Gold));
            if (p.Items.Count > 0) parts.Add(Items(C, p.Items));
            if (p.XpEach > 0) parts.Add($"{p.XpEach} XP each");
            foreach (var (hero, _, to) in p.LevelUps) parts.Add($"{C.TryClass(hero)?.Name ?? hero} reached Lv {to}");
            if (p.SkillPoints > 0) parts.Add($"{p.SkillPoints} skill point{(p.SkillPoints == 1 ? "" : "s")} each");
            if (p.Request != null) parts.Add("Someone here asks for help: see Requests");
            return parts.Count == 0 ? null : "Found: " + string.Join(", ", parts);
        }
    }
}
