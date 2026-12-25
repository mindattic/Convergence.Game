using Convergence.Core.Rules;
using System.Collections.Generic;
using Convergence.Core.Battle;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T1947 (UX review §1.4 #4, §6 item 5, §9.0): enemy intent. While the party's window is open, each of the next two
    /// foes on the bar that would hurt a hero gets a thin red Bezier arrow (Shapes, filled and outlined) from its tile to
    /// the hero it would hit hardest, with a damage pill on the hero it points at (GG-T2421): the range (and KO odds) from
    /// <see cref="OutcomePreviewer.Intent"/>, the foes' own brains run on clones. It hides while dragging and while a
    /// timeline diamond's tap arrow shows, so the two never cross. Nothing moves, so Reduce Motion changes nothing.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private const int IntentActors = 2;
        /// <summary>How far each end stops short of its tile's centre, as a share of a tile.</summary>
        private const float IntentTrim = 0.3f;

        private VisualElement intentLayer;
        /// <summary>GG-T3802: the damage pills, on the board's text layer so no outline or arrow covers a number.</summary>
        private VisualElement intentPills;
        private readonly List<(int from, int to)> intentArrows = new List<(int, int)>();
        private int intentKey;

        /// <summary>30 Hz from the timeline pulse: shows or hides the arrows, re-predicting only when the board changed.</summary>
        private void TickEnemyIntent()
        {
            if (intentLayer == null || intentLayer.parent != board.CueLayer)
            {
                intentLayer = new VisualElement { name = "enemy-intent", pickingMode = PickingMode.Ignore };
                intentLayer.style.position = Position.Absolute;
                intentLayer.style.left = intentLayer.style.top = intentLayer.style.right = intentLayer.style.bottom = Space.S0;
                intentLayer.generateVisualContent += DrawEnemyIntent;
                board.CueLayer.Add(intentLayer);
                intentPills = new VisualElement { name = "enemy-intent-pills", pickingMode = PickingMode.Ignore };
                intentPills.style.position = Position.Absolute;
                intentPills.style.left = intentPills.style.top = intentPills.style.right = intentPills.style.bottom = Space.S0;
                board.TextLayer.Insert(0, intentPills);
                intentKey = 0;
            }
            bool show = PartyWindowOpen(ActiveHeroEntry()) && !dragging && tapArrowFrom == null;
            if (!show)
            {
                intentLayer.style.display = intentPills.style.display = DisplayStyle.None;
                return;
            }
            int key = unchecked(PincerSpotsKey(-1, 0) * 31 + board.Units.Count);
            if (key != intentKey)
            {
                intentKey = key;
                PredictIntent();
            }
            intentLayer.style.display = intentPills.style.display = intentArrows.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>One foe's predicted hit on the hero its arrow points at.</summary>
        private struct IntentHit
        {
            public int FoeId, Min, Max;
            public float Ko;
        }

        /// <summary>The current prediction by target hero id (GG-T2421), read by the hero's sheet.</summary>
        private readonly Dictionary<int, IntentHit> intentHits = new Dictionary<int, IntentHit>();

        /// <summary>A predicted hit as the pill shows it (GG-T2421): "7", "4–7", or "0–7" when it may whiff (min 0; the game
        /// font has no less-or-equal sign).</summary>
        private static string IntentAmount(int min, int max) => Range(Mathf.Max(0, min), max);

        /// <summary>Runs the prediction and rebuilds the arrows and their damage pills.</summary>
        private void PredictIntent()
        {
            intentArrows.Clear();
            intentHits.Clear();
            intentPills.Clear();
            var pillsOn = new Dictionary<int, int>();
            foreach (var intent in OutcomePreviewer.Intent(State, IntentActors))
            {
                OutcomeTarget top = null;
                foreach (var t in intent.Targets)
                    if (t.DamageMax > 0 && (top == null || t.DamageMax > top.DamageMax)) top = t;
                if (top == null || !IntentBend(intent.ActorId, top.UnitId, out var b0, out var b1, out var b2, out var b3)) continue;
                intentArrows.Add((intent.ActorId, top.UnitId));
                if (!intentHits.ContainsKey(top.UnitId))
                    intentHits[top.UnitId] = new IntentHit { FoeId = intent.ActorId, Min = top.DamageMin, Max = top.DamageMax, Ko = top.KillChance };
                var mid = (b0 + 3f * b1 + 3f * b2 + b3) / 8f;
                pillsOn.TryGetValue(top.UnitId, out int n);
                pillsOn[top.UnitId] = n + 1;
                IntentPill(intent.ActorId, top, mid, n);
            }
            intentLayer.MarkDirtyRepaint();
        }

        /// <summary>
        /// GG-T2421: the damage pill, on the target hero, not mid-arrow: a solid kit chip (dark plate, foe-red rim) holding
        /// the predicted hit, and under it a skull chip with the KO odds when the hit can drop the hero. It sits centred on the
        /// token's top corner on the side away from the arrow's bow, so the arrow never runs under its text; a second foe on
        /// the same hero takes the other corner. Long-press the hero for the words ("Next hit: up to 7 damage").
        /// </summary>
        private void IntentPill(int foeId, OutcomeTarget top, Vector2 arrowMid, int nth)
        {
            if (!board.Units.TryGetValue(top.UnitId, out var tv)) return;
            var c = tv.Center();
            float halfW = tv.W * BoardView.Tile / 2f, halfH = tv.H * BoardView.Tile / 2f;
            bool left = (arrowMid.x >= c.x) == (nth % 2 == 0);
            var pill = new VisualElement { name = "intent-badge-" + foeId, pickingMode = PickingMode.Ignore };
            pill.style.position = Position.Absolute;
            pill.style.flexDirection = FlexDirection.Column;
            pill.style.alignItems = Align.Center;
            pill.style.left = left ? c.x - halfW : c.x + halfW;
            pill.style.top = c.y - halfH;
            pill.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
            IntentChip(Ui.Chip(IntentAmount(top.DamageMin, top.DamageMax), pill, tone: "bad", name: "intent-damage"));
            if (top.KillChance > 0f)
                IntentChip(Ui.Chip(top.KillChance >= 1f ? UiText.Get("outcome/ko") : RulesText.Pct(top.KillChance), pill, RowKind.Bounty, tone: "gold", name: "intent-ko"));
            intentPills.Add(pill);
        }

        private static void IntentChip(VisualElement chip)
        {
            chip.style.borderLeftColor = chip.style.borderRightColor = chip.style.borderTopColor = chip.style.borderBottomColor = Palette.TeamFoe;
            chip.pickingMode = PickingMode.Ignore;
            Ui.NoTip(chip, "unpickable over the board so a board tap is never swallowed: the threatened hero's hold card names the hit"); // GG-T2770
            foreach (var l in chip.Query<Label>().ToList()) Fonts.UseHeavy(l);
        }

        /// <summary>GG-T2421: the hero's sheet says what its pill means, once, in words.</summary>
        private void IntentSheetLine(VisualElement body, Unit u)
        {
            if (!intentHits.TryGetValue(u.Id, out var hit) || intentLayer == null || intentLayer.style.display == DisplayStyle.None) return;
            string amount = hit.Min <= 0 ? UiText.Get("intent/up-to", ("n", hit.Max)) : Range(hit.Min, hit.Max);
            string foe = State.UnitById(hit.FoeId)?.Name ?? UiText.Get("intent/a-foe");
            string ko = hit.Ko >= 1f ? " · " + UiText.Get("intent/will-ko") : hit.Ko > 0f ? " · " + UiText.Get("intent/ko-chance", ("pct", Mathf.RoundToInt(hit.Ko * 100))) : "";
            var line = Ui.Text(UiText.Get("intent/next-hit", ("amount", amount), ("foe", foe), ("ko", ko)), "t-caption bad", body);
            line.name = "sheet-intent";
            line.style.marginTop = Space.S8;
            line.style.whiteSpace = WhiteSpace.NoWrap; // GG-T2812: one line, the shared Marquee scrolls any overflow
        }

        /// <summary>The arrow's control points in board space, bowed above the chord like the tap arrow; false when either
        /// end's token is gone.</summary>
        private bool IntentBend(int fromId, int toId, out Vector2 b0, out Vector2 b1, out Vector2 b2, out Vector2 b3)
        {
            b0 = b1 = b2 = b3 = default;
            if (!board.Units.TryGetValue(fromId, out var fv) || fv.Dead || !board.Units.TryGetValue(toId, out var tv) || tv.Dead) return false;
            var a = fv.Center();
            var b = tv.Center();
            var span = b - a;
            if (span.sqrMagnitude < 1f) return false;
            var trim = span.normalized * (BoardView.Tile * IntentTrim);
            b0 = a + trim; b3 = b - trim;
            span = b3 - b0;
            float bow = b3.x >= b0.x ? -TapArrowBow : TapArrowBow;
            var off = new Vector2(-span.y, span.x).normalized * (span.magnitude * bow);
            b1 = b0 + span / 3f + off; b2 = b0 + span * (2f / 3f) + off;
            return true;
        }

        private void DrawEnemyIntent(MeshGenerationContext mgc)
        {
            var style = ShapeStyle.Indicator.Tint(Palette.TeamFoe);
            foreach (var (from, to) in intentArrows)
                if (IntentBend(from, to, out var b0, out var b1, out var b2, out var b3)) Shapes.BezierArrow(mgc.painter2D, b0, b1, b2, b3, style);
        }
    }
}
