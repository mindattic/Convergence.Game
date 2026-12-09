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
                if (gains.Count == 0) tint = Art.HexColor(def.Color, Palette.Gold);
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
            board.FxLayer.Add(tag);
            pickupGainTag = tag;
        }

        /// <summary>One short line of what a pickup gives its collector.</summary>
        private string PickupGain(PickupDef def)
        {
            var parts = new List<string>();
            if (def.HealFraction > 0f) parts.Add($"+{Mathf.RoundToInt(def.HealFraction * 100f)}% HP");
            if (def.Orbs > 0) parts.Add($"+{def.Orbs * BattleConfig.ManaPointsPerOrb} mana");
            if (def.HastenU > 0f) parts.Add("Sooner turn");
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
                RunSystem(id, def.Name, $"{def.Description} Walk a hero over it to grab it before its ring runs out.", new List<CoachStep>
                {
                    new CoachStep
                    {
                        Caption = $"{def.Name}: {PickupGain(def)} (tap it).", Area = () => PickupTileRect(pid), Info = true,
                        Valid = () => State.Pickups.Exists(x => x.Id == pid),
                    },
                });
                return;
            }
            if (StartPowerSiteLesson(s)) return; // GG-T2442
            if (State.Amplifier is Coord amp && Coach.Pending(s, "battle-amplifier"))
                RunSystem("battle-amplifier", "Power Amplifier",
                    $"Pincer with an attacker beside the glowing diamond: the whole attack deals ×{BattleConfig.AmplifierDamageMultiplier:0.##} damage and fills the party's mana bar. Its ring shows the charge left. Walk into it to shove it into place.",
                    new List<CoachStep>
                    {
                        new CoachStep { Caption = "Pincer from a tile beside the Amplifier (tap it).", Area = () => State.Amplifier is Coord a ? TileRect(a) : null, Info = true, Valid = () => State.Amplifier.HasValue },
                    });
        }

        /// <summary>GG-T2442: the first battle with a power site on the board, a one-time hint on it.</summary>
        private bool StartPowerSiteLesson(SaveData s)
        {
            if (State.PowerSites.Count == 0 || !Coach.Pending(s, "battle-power-site")) return false;
            var site = State.PowerSites[0];
            var tile = site.Tiles[0];
            int pct = Mathf.RoundToInt(BattleConfig.PowerPlaceBonus * 100f), ley = Mathf.RoundToInt(BattleConfig.PowerLeylineBonus * 100f);
            RunSystem("battle-power-site", site.Kind == PowerSiteKind.Place ? "Place of power" : "Leyline",
                $"Stand on a glowing ring and your skills and spells hit and heal +{pct}% (a leyline's band, +{ley}%). Foes use them too: shove one off before its spell lands.",
                new List<CoachStep>
                {
                    new CoachStep { Caption = "A power site: cast from here for more (tap it).", Area = () => TileRect(tile), Info = true, Valid = () => State.PowerSites.Count > 0 },
                });
            return true;
        }

        private Rect? PickupTileRect(int pickupId) => State.Pickups.FirstOrDefault(x => x.Id == pickupId) is Pickup p ? TileRect(p.At) : null;
    }
}
