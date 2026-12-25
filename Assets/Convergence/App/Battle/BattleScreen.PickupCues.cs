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
    /// GG-T2425: board pickups read as things worth a detour. The tokens a hero can reach this turn pulse (BoardView), a
    /// drag or tap-move whose walk crosses one shows what it gives at the drop tile ("+25% HP", "+100 mana"), and the first
    /// time each kind of pickup (and the Power Amplifier) is on the board a one-time coach hint names it and what it does.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private Label pickupGainTag;
        private MovePreview pickupGainFor;

        /// <summary>Called every frame after <see cref="TickCoach"/>.</summary>
        private void TickPickupCues()
        {
            if (State == null || board == null) return;
            SyncReachablePickups();
            var pv = dragging && !simulatingDrag ? preview : tapMovePreview;
            int heroId = dragging ? dragHeroId : State.ActiveHeroId;
            if (pv != pickupGainFor) { pickupGainFor = pv; ShowPickupGain(pv, heroId); }
            StartPickupLesson();
        }

        private void SyncReachablePickups()
        {
            var set = board.ReachablePickups;
            set.Clear();
            if (State.Pickups.Count == 0 || !(CanCommand() || dragging)) return;
            int steps = BattleEngine.MaxDragSteps(State);
            if (steps <= 0) return;
            bool activeOnly = TurnRules.HeroesOnTimeline(State);
            foreach (var u in State.Units)
            {
                if (!u.IsCommandable || !u.Alive || (activeOnly && u.Id != State.ActiveHeroId) || !BattleEngine.CanMove(State, u.Id)) continue;
                foreach (var p in State.Pickups)
                    if (Mathf.Abs(p.At.X - u.Pos.X) + Mathf.Abs(p.At.Y - u.Pos.Y) <= steps) set.Add(p.Id);
            }
        }

        /// <summary>What the pickups the walk collects give, at the hero's drop tile; cleared when there is no walk.</summary>
        private void ShowPickupGain(MovePreview pv, int heroId)
        {
            pickupGainTag?.RemoveFromHierarchy();
            pickupGainTag = null;
            if (pv == null || !pv.Positions.TryGetValue(heroId, out var at) || !(State.UnitById(heroId) is Unit hero)) return;
            var gains = new List<string>();
            Color tint = Palette.Gold;
            foreach (var step in pv.StepsTaken.Distinct())
            {
                if (!(State.PickupAt(step) is Pickup p) || !State.Content.Pickups.TryGetValue(p.PickupId ?? "", out var def)) continue;
                string gain = PickupGain(def);
                if (string.IsNullOrEmpty(gain)) continue;
                if (gains.Count == 0) tint = Palette.Hex(def.Color, Palette.Gold);
                gains.Add(gain);
            }
            if (gains.Count == 0) return;
            var c = BoardView.CenterOf(at);
            var tag = new Label(string.Join(" · ", gains)) { name = "pickup-gain", pickingMode = PickingMode.Ignore };
            tag.AddToClassList("shadow");
            tag.style.position = Position.Absolute;
            tag.style.width = BoardView.Tile * 2f;
            tag.style.left = c.x - BoardView.Tile;
            tag.style.top = c.y + BoardView.Tile * 0.2f; // along the drop tile's bottom edge, clear of the pincer tags on top
            tag.style.unityTextAlign = TextAnchor.MiddleCenter;
            tag.style.fontSize = TypeScale.Base;
            tag.style.color = tint;
            Fonts.UseHeavy(tag);
            board.TextLayer.Add(tag);
            pickupGainTag = tag;
        }

        /// <summary>One short line of what a pickup gives its collector.</summary>
        private string PickupGain(PickupDef def)
        {
            var parts = new List<string>();
            if (def.HealFraction > 0f) parts.Add(UiText.Get("pickup/heal", ("pct", Mathf.RoundToInt(def.HealFraction * 100f))));
            if (def.AbilityCurrency100s > 0) parts.Add(UiText.Get("mana/gain", ("mana", AbilityCurrencyText.Points(def.AbilityCurrency100s * BattleConfig.AbilityCurrencyPointsPerCost))));
            if (def.HastenU > 0f) parts.Add(UiText.Get("pickup/hasten"));
            if (State.Content.TryBuff(def.ApplyBuff) is BuffDef b) parts.Add(b.Name);
            return string.Join(" · ", parts);
        }

        /// <summary>The first time a pickup kind, or the Power Amplifier, is on the board: a one-time hint on its tile.</summary>
        private void StartPickupLesson()
        {
            if (!CoachOn || practice || TutorialActive || Coach.Active || !CanCommand() || pressing || TargetingSlot >= 0) return;
            var s = App.Save;
            foreach (var p in State.Pickups)
            {
                string id = "battle-pickup-" + p.PickupId;
                if (!Coach.Pending(s, id) || !State.Content.Pickups.TryGetValue(p.PickupId ?? "", out var def)) continue;
                int pid = p.Id;
                RunSystem(id, def.Name, UiText.Get("tutorial/system/pickup/text", ("description", def.Description)), new List<CoachStep>
                {
                    new CoachStep
                    {
                        Caption = UiText.Get("coach/pickup", ("pickup", def.Name), ("gain", PickupGain(def))), Area = () => PickupTileRect(pid), Info = true,
                        Valid = () => State.Pickups.Exists(x => x.Id == pid),
                    },
                });
                return;
            }
            if (State.Amplifier is Coord amp && Coach.Pending(s, "battle-amplifier"))
                RunSystem("battle-amplifier", UiText.Get("amp/name"),
                    UiText.Get("tutorial/system/amplifier/text", ("multiplier", BattleConfig.AmplifierDamageMultiplier.ToString("0.##"))),
                    new List<CoachStep>
                    {
                        new CoachStep { Caption = UiText.Get("coach/amplifier"), Area = () => State.Amplifier is Coord a ? TileRect(a) : null, Info = true, Valid = () => State.Amplifier.HasValue },
                    });
        }

        private Rect? PickupTileRect(int pickupId) => State.Pickups.FirstOrDefault(x => x.Id == pickupId) is Pickup p ? TileRect(p.At) : null;
    }
}
