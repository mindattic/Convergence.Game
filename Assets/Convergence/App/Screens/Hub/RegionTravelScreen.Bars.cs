using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>GG-T2844: a revealed major bar's sheet, carrying what the old region list's row showed. A battle: its
    /// level and waves (or Replay once cleared), its farmable drops (<see cref="RegionScreen.StageDrops"/>), any open request
    /// tied to it, and Enter (<see cref="StageConfirmScreen"/>) once reached. A settlement: Arrive the first time, Rest after
    /// (<see cref="RegionScreen.Rested(Result, System.Func{GameScreen})"/>). A camp placed at the bar: Rest there free; standing
    /// on a passed battle with no camp: Make camp (a Camp Kit). Travel here when the party stands next to it
    /// (<see cref="RegionRoad.CanMove"/>, then <see cref="RegionRoad.Move"/>). Every control explains itself on tap.</summary>
    public sealed partial class RegionTravelScreen
    {
        /// <summary>Most drop icons the sheet shows before "+n".</summary>
        private const int BarDropIcons = 4;

        private VisualElement barSheet;

        private void CloseBarSheet()
        {
            var s = barSheet;
            barSheet = null;
            if (s != null) Ui.CloseSheet(s, false);
        }

        /// <summary>Opens revealed major <paramref name="m"/>'s sheet; <paramref name="reached"/>: the party has got this far
        /// (its index is at or before the party's progress).</summary>
        private void OpenBarSheet(RoadMajor m, bool reached)
        {
            var region = Region;
            if (region == null || m == null) return;
            CloseDotSheet();
            CloseBarSheet();
            VisualElement sh = null;
            sh = barSheet = Ui.Sheet("travel-bar-sheet", () => { if (barSheet == sh) barSheet = null; });
            string rid = region.Id, key = m.Key;
            var e = m.Entry;
            var road = RegionRoad.Build(C, S, rid);
            var st = RegionRoad.State(S, rid);
            bool here = string.Equals(st.At, key, System.StringComparison.OrdinalIgnoreCase);
            bool battle = m.Kind == RoadNodeKind.Battle;
            var stage = battle && e != null ? C.TryStage(e.Id) : null;
            string name = MajorName(m);

            var head = Ui.El("row", sh);
            head.style.alignItems = Align.Center;
            var kindTerm = battle
                ? Term("Battle", "A battle on the road. Win it to walk on past.")
                : Term("Settlement", "A settlement on the road: rest, trade and talk. Reaching one is a checkpoint.");
            var icon = head.KindIcon(battle ? RowKind.Stage : RowKind.Station, rid);
            Ui.TapTip(icon, kindTerm, false);
            var title = new MarqueeLabel(name) { name = "travel-bar-sheet-title" };
            title.AddToClassList("grow");
            head.Add(title);
            Ui.TapTip(title, Term(name, battle ? "A battle on this road." : "A settlement on this road."));
            var close = Ui.IconButton(RowKind.Close, CloseBarSheet, head);
            close.name = "travel-bar-sheet-close";
            Ui.NoTip(close, "closes the sheet");

            if (stage != null) StageInfo(stage, reached, sh);
            else if (!battle)
            {
                bool seen = e != null && Progression.IsSeen(S, e);
                var line = Line(seen ? "Visited: rest here again for free." : "Not yet reached.", sh, "dim");
                Ui.TapTip(line, Term("Settlement", "A town on the road. Reaching it rests the party to full and makes it this region's checkpoint; resting here again is free."));
            }
            if (here) Ui.TapTip(Line("Your party stands here.", sh, "gold"), Term("You are here", "Where your party stands on this road."));
            if (m.Camp != null) Ui.TapTip(Line("A camp is made here.", sh), Term("Camp", "Your camp on this road: rest here for free, and a wipe brings you back here."));

            var foot = Ui.El("kit-footer", sh);
            if (!here && OneStep(road, region, key)) // GG-T2972: one space at a time
            {
                var go = RowIcon.IconButton("Step here", RowKind.Enter, () => { CloseBarSheet(); Walk(m.Key); }, "btn--primary", foot);
                go.name = "travel-bar-go";
                Ui.TapTip(go, Term("Step here", "Step onto this stop of the road."), true);
            }
            else if (!here && SpacesAway(road, region, key) is string far) Ui.TapTip(Line(far, sh, "dim"), Term("Walk on", "The road is walked one space at a time: use Walk on under the road."));
            var act = BarTap(m, reached);
            if (act != null && stage != null)
            {
                bool cleared = S.ClearedStages.Contains(stage.Id);
                var enter = RowIcon.IconButton(cleared ? "Replay" : "Enter", RowKind.Stage, () => { CloseBarSheet(); act(); }, "btn--primary", foot);
                enter.name = "travel-bar-enter";
                Ui.TapTip(enter, Term(cleared ? "Replay" : "Enter",
                    cleared ? "Fight this battle again: full XP, gold and drops again." : "Look over this battle and start it."), true);
            }
            else if (act != null && !battle)
            {
                bool seen = Progression.IsSeen(S, e);
                // GG-T2677: a rest again asks first, naming how many stops past it lock again
                var arrive = RowIcon.IconButton(seen ? "Rest" : "Arrive", RowKind.Station, () =>
                {
                    CloseBarSheet();
                    if (seen) ConfirmRest(e, "at " + name, act);
                    else act();
                }, "btn--primary", foot);
                arrive.name = "travel-bar-arrive";
                Ui.TapTip(arrive, Term(seen ? "Rest" : "Arrive", seen
                    ? "Rest here for free: every hero to full, and this becomes the checkpoint."
                    : "Arrive at the settlement: the party rests to full and it becomes this region's checkpoint."), true);
            }
            CampButton(m, reached, here, region, foot);
        }

        /// <summary>GG-T2747/GG-T2845 (scenario <c>open: "camp"</c>, shots only): the bar sheet's Make camp, taken where the
        /// party stands (<see cref="Checkpoints.StandingOn"/>): a Camp Kit spent, the party rested, home to the camped hub.
        /// False until the road is built, or when there is no kit or that spot can't take a camp (a settlement, a camp
        /// already there).</summary>
        public bool DevMakeCamp()
        {
            var region = Region;
            if (scroll == null || region == null || CampKits.Count(S) <= 0) return false;
            int index = Checkpoints.StandingOn(C, S, region);
            if (index < 0 || index >= region.Entries.Count) return false;
            var at = region.Entries[index];
            if (at == null || at.Kind == EntryKind.Settlement || Checkpoints.HasCamp(S, region.Id, Progression.EntryKey(at))) return false;
            string rid = region.Id, key = Progression.EntryKey(at);
            CloseBarSheet();
            RegionScreen.Rested(Checkpoints.MakeCamp(C, S, rid, index), () => new RegionTravelScreen(rid, key));
            return true;
        }

        /// <summary>GG-T2677: Rest here asks first (<see cref="Confirm"/>), naming how many stops past the rested entry lock
        /// again (<see cref="Checkpoints.RelockCount"/>); Rest runs <paramref name="rest"/>.</summary>
        private void ConfirmRest(EntryDef at, string where, System.Action rest)
        {
            var region = Region;
            if (region == null || at == null) return;
            int n = Checkpoints.RelockCount(C, S, region, Checkpoints.Anchor(region, at));
            string locks = n <= 0 ? "Nothing past it locks again."
                : n == 1 ? "1 stop past it locks again." : $"{n} stops past it lock again.";
            Confirm.Show($"Rest {where}? Every hero heals to full and it becomes the checkpoint. {locks}", "Rest", rest);
        }

        /// <summary>The bar's camp control: Rest at a camp placed there (free), or Make camp on a passed battle the party stands
        /// on (a Camp Kit, <see cref="Checkpoints.MakeCamp"/>). Settlements are camps already: none.</summary>
        private void CampButton(RoadMajor m, bool reached, bool here, ThemeDef region, VisualElement foot)
        {
            if (!reached || m.Entry == null) return;
            string rid = region.Id, key = m.Key;
            if (m.Camp != null)
            {
                var camp = m.Camp;
                var rest = RowIcon.IconButton("Rest at camp", RowKind.Home, () =>
                {
                    CloseBarSheet();
                    ConfirmRest(camp, "at camp", () => RegionScreen.Rested(Checkpoints.Rest(C, S, rid, camp), () => new RegionTravelScreen(rid, key)));
                }, null, foot);
                rest.name = "travel-bar-rest";
                Ui.TapTip(rest, Term("Rest at camp", "Rest at your camp for free: every hero to full, and it becomes the checkpoint."), true);
                return;
            }
            if (m.Kind != RoadNodeKind.Battle || !here) return;
            int index = region.Entries.IndexOf(m.Entry);
            if (index < 0 || !Progression.IsPassed(C, S, region, index)) return;
            int kits = CampKits.Count(S);
            var make = RowIcon.IconButton("Make camp", RowKind.Home, () =>
            {
                CloseBarSheet();
                RegionScreen.Rested(Checkpoints.MakeCamp(C, S, rid, index), () => new RegionTravelScreen(rid, key));
            }, null, foot, confirmTap: true);
            make.name = "travel-bar-camp";
            Ui.Commit(make, () => $"Spend 1 Camp Kit (you have {kits})", always: true);
            Ui.SetEnabled(make, kits > 0);
            Ui.TapTip(make, Term("Make camp", "Spend a Camp Kit to make camp here: the party rests to full and a wipe brings you back here."), true);
        }

        /// <summary>A battle's row info: level and waves (Replay once cleared), its drops and any open request.</summary>
        private void StageInfo(StageDef stage, bool reached, VisualElement sh)
        {
            var stages = C.CampaignStages();
            int index = stages.FindIndex(x => x.Id == stage.Id);
            bool cleared = S.ClearedStages.Contains(stage.Id);
            bool can = reached && Progression.IsStageUnlocked(C, S, index);
            int level = stage.LevelOverride ?? Progression.RecommendedLevel(index);
            var lv = Line(cleared ? $"Replay · Lv {level}" : $"Lv {level} · {stage.Waves.Count} waves", sh, !cleared && can ? "gold" : null);
            lv.name = "travel-bar-level";
            Ui.TapTip(lv, () => C.TryTerm("recommended-level")
                ?? Term("Recommended level", "The level your party should be to win this battle comfortably."));
            var state = Line(cleared ? "Cleared" : can ? "New" : "Locked", sh, "dim");
            state.name = "travel-bar-state";
            Ui.TapTip(state, () => C.TryTerm(cleared ? "cleared" : can ? "new" : "locked")
                ?? Term(cleared ? "Cleared" : can ? "New" : "Locked", cleared ? "Won before: replay it for its rewards again."
                    : can ? "Not won yet." : "Walk on to this battle to open it."));
            RequestLine(stage.Id, sh);
            if (can) DropsLine(stage, sh);
        }

        /// <summary>One open request (met, not joined) tied to the stage: where its hero waits, or where its item drops.</summary>
        private void RequestLine(string stageId, VisualElement sh)
        {
            foreach (var r in C.Requests)
            {
                if (r == null) continue;
                bool entry = string.Equals(r.Entry, stageId, System.StringComparison.OrdinalIgnoreCase);
                bool source = string.Equals(r.Source, stageId, System.StringComparison.OrdinalIgnoreCase);
                if (!entry && !source) continue;
                var rs = Requests.State(S, r);
                if (rs == RequestState.NotMet || rs == RequestState.Joined) continue;
                string hero = C.TryClass(r.Hero)?.Name ?? r.Hero, item = C.TryItem(r.Item)?.Name ?? r.Item;
                var row = Ui.El("row", sh);
                row.style.alignItems = Align.Center;
                row.name = entry ? "request-entry" : "request-source";
                var qi = RowIcon.SetIcon(RowIcon.IconId(RowKind.Quest));
                row.Add(qi);
                var label = new MarqueeLabel(entry ? $"{hero} waits here" : $"{item} drops here") { name = "travel-bar-request" };
                label.AddToClassList("grow");
                row.Add(label);
                var term = Term($"{hero}'s request", entry
                    ? (rs == RequestState.Held
                        ? $"You carry {item}. {hero} waits here: win with {hero} standing and their trust full to hand it over, and they join."
                        : $"{hero} waits here for {item}. Find it further on the road, then bring it back.")
                    : $"{item} drops here. {hero} asked for it: carry it back to where you met them.");
                Ui.TapTip(qi, term);
                Ui.TapTip(label, term);
                return;
            }
        }

        /// <summary>The stage's farmable drops (<see cref="RegionScreen.StageDrops"/>): "Drops", item icons (tap: the item
        /// card), "+n" for the rest (tap: their names).</summary>
        private void DropsLine(StageDef stage, VisualElement sh)
        {
            var ids = RegionScreen.StageDrops(C, stage);
            if (ids.Count == 0) return;
            var strip = Ui.El("row", sh);
            strip.name = "drops-" + stage.Id;
            strip.style.alignItems = Align.Center;
            var cap = Ui.Caption("Drops", strip, "dim");
            cap.style.marginRight = Space.S8;
            Ui.TapTip(cap, () => C.TryTerm("drops") ?? Term("Drops", "Materials this battle's foes can drop: worth farming."));
            int shown = System.Math.Min(ids.Count, BarDropIcons);
            for (int k = 0; k < shown; k++)
            {
                var it = C.TryItem(ids[k]);
                if (it == null) continue;
                var ic = Ui.El(null, strip);
                ic.name = "drop-" + it.Id;
                ic.style.width = Size.Icon; ic.style.height = Size.Icon;
                ic.style.marginRight = Space.S8;
                ic.style.backgroundImage = Art.ItemIcon(it.Id) ?? Art.UiIcon(RowIcon.IconId(RowKind.Item));
                Ui.TapTip(ic, b => InspectCard.Item(b, it));
            }
            if (shown < ids.Count)
            {
                var rest = ids.Skip(shown).Select(id => C.TryItem(id)?.Name ?? id).ToList();
                var more = Ui.Caption($"+{rest.Count}", strip, "dim");
                more.name = "drops-more";
                Ui.TapTip(more, Term("Also drops", string.Join(", ", rest) + "."));
            }
        }

        /// <summary>A one-line marquee caption under the sheet's title.</summary>
        private static MarqueeLabel Line(string text, VisualElement parent, string tone = null)
        {
            var l = new MarqueeLabel(text);
            l.AddToClassList("kit-caption");
            if (!string.IsNullOrEmpty(tone)) l.AddToClassList(tone);
            parent.Add(l);
            return l;
        }
    }
}
