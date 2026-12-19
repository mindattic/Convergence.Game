using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T3503 (owner 2026-12-19, GG-T3494): Info mode's modal. The magnifier under the board (<see cref="BuildMagnifier"/>)
    /// turns Info mode on (the old Examine mode, <see cref="ToggleExamine"/>); while it is on a tap on any tile, blank, trap,
    /// hero, foe, shard or item, comes here through <see cref="ShowTileInfo"/> and opens one kit modal for that tile; it
    /// never moves, slides or selects. The select-then-Info pick it replaces (GG-T2431) is retired. The hero-turn clock
    /// holds while Info mode is on (§2.0 "looking is free") and <see cref="CanCommand"/> stays false, the modal included.
    /// Closing the modal keeps Info mode on so the next tile can be read straight away; only the magnifier (or Abilities,
    /// GUARD) turns it off. Until GG-T3504..3506 fill it in, the modal shows the first thing found on the tile (the actor,
    /// else the ground thing) or, on a blank tile, its terrain.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private VisualElement infoModal;
        /// <summary>The tile an Info-mode press went down on; the release over the same tile reads it (null = none).</summary>
        private Coord? infoPress;

        /// <summary>The Info modal is up: the hero-turn clock holds (<see cref="TickHeroTurn"/>).</summary>
        public bool InfoModalOpen => infoModal != null && infoModal.panel != null;

        /// <summary>Info mode is on (the magnifier is lit): a board tap reads the tile and never acts.</summary>
        public bool InfoMode => examining;

        private TimelineEntry HazardAt(Coord tile) =>
            State.Timeline.FirstOrDefault(e => e.Kind == TimelineKind.Hazard && e.HazardTiles != null && e.HazardTiles.Contains(tile));

        /// <summary>GG-T3503: the one entry point for an Info-mode tile tap. Reads the tile into the description panel (the
        /// coach's steps wait on that, <see cref="ExamineTile"/>) and, outside a coach's steps, opens the tile's modal.
        /// A no-op with Info mode off, so sliding never reaches it.</summary>
        public void ShowTileInfo(Coord tile)
        {
            if (!examining || InfoModalOpen || !BattleState.InBounds(tile)) return;
            ExamineTile(tile);
            if (Coach.InSteps) return;
            OpenTileModal(tile);
        }

        /// <summary>The tile's card for the modal: the unit there (portrait and sheet), else a pickup, the Power Amplifier,
        /// a Somnolith shard, a queued hazard aimed at it, a visible region mark, else its terrain (GG-T3498).</summary>
        private Func<VisualElement, bool> TileInfoCard(Coord tile)
        {
            if (State.UnitAt(tile) is Unit u && u.Alive)
            {
                int id = u.Id;
                return b => State.UnitById(id) is Unit x && x.Alive && InfoUnitCard(b, x);
            }
            if (State.PickupAt(tile) is Pickup p) return b => PickupCard(b, p);
            if (State.Amplifier == tile) return AmpCard;
            if (State.Shards.FirstOrDefault(x => x.At == tile) is Shard sh)
            {
                var term = App.Content.TryTerm(sh.Landed ? "somnolith_shard" : "shard_telegraph");
                if (term != null) return b => InspectCard.Term(b, term);
            }
            if (HazardAt(tile) is TimelineEntry he) return b => BuildHazardCard(b, he);
            var mark = State.Region?.At(tile);
            if (RegionBoard.Sees(mark, Team.Hero)) return b => MarkCard(b, mark);
            return b => TerrainCard(b, tile);
        }

        /// <summary>A blank tile: its terrain's name (ui:terrain/&lt;id&gt;) and the empty-tile line.</summary>
        private bool TerrainCard(VisualElement body, Coord tile) =>
            InspectCard.Explain(body, null, Convergence.Core.Battle.Terrain.Name(App.Content, State.TerrainAt(tile)), UiText.Get("inspect/terrain"), Palette.Info,
                UiText.Get("inspect/empty-tile"), Enumerable.Empty<string>());

        /// <summary>Opens the Info modal on <paramref name="tile"/>; false when it can't (one is already up, or nothing built).</summary>
        private bool OpenTileModal(Coord tile)
        {
            if (InfoModalOpen) return false;
            var build = TileInfoCard(tile);
            InspectCard.Hide();
            var w = infoModal = Ui.Modal(null, CloseInfoModal, "info-modal");
            w.style.maxHeight = Length.Percent(Ui.SheetHeightPct);
            var scroll = Ui.List(w);
            scroll.name = "info-modal-body";
            scroll.style.flexShrink = 1;
            if (!build(scroll.contentContainer)) { CloseInfoModal(); return false; }
            var row = Ui.ModalActions(w);
            RowIcon.IconButton(UiText.Get("battle/close"), RowKind.Close, CloseInfoModal, "btn--primary", row).name = "info-modal-close";
            return true;
        }

        /// <summary>Closes the Info modal; Info mode stays on for the next tap.</summary>
        private void CloseInfoModal()
        {
            if (infoModal == null) return;
            Ui.CloseModal(infoModal);
            infoModal = null;
            App.Audio.Sfx("ui.cancel");
        }

        /// <summary>A unit in the modal: its portrait beside its sheet (<see cref="UnitSheet"/>: a hero's stats, statuses
        /// and skills; a foe's as far as the Bestiary knows, its next move and any spell it is charging).</summary>
        private bool InfoUnitCard(VisualElement body, Unit u)
        {
            if (u.Def != null && !FaceDownFoe(u))
            {
                var art = Ui.El("thumb", body);
                art.name = "info-portrait";
                art.style.width = art.style.height = Size.Avatar;
                art.style.alignSelf = Align.Center;
                art.style.marginBottom = Space.S16;
                Ui.PortraitThumb(art, u.Def.Id);
            }
            if (u.IsHero && u.Def != null)
            {
                // The Heroes > Status profile's role badge, its blurb and the HP gauge above the sheet.
                var badge = Ui.RoleBadge(u.Def.Role, body);
                badge.name = "info-role";
                badge.style.alignSelf = Align.Center;
                string blurb = Ui.RoleBlurb(u.Def.Role);
                if (blurb.Length > 0) Ui.Para(blurb, body, "dim");
                var hp = Ui.Gauge(Mathf.Clamp01(u.HpFraction), body);
                hp.name = "info-hp-gauge";
                Ui.TapTip(hp, () => Ui.WithLive(App.Content.TryTerm("hp"), UiText.Get("battle/now", ("n", u.Hp), ("max", u.MaxHp)))); // GG-T2787
                hp.style.marginBottom = Space.S16;
            }
            return UnitSheet(body, u);
        }

        /// <summary>The Power Amplifier explained (§1.2.6), its rule from its own numbers and its charge left (GG-T2424).</summary>
        private bool AmpCard(VisualElement body)
        {
            if (!State.Amplifier.HasValue) return false;
            int charge = State.AmplifierCharge;
            var bullets = new List<string>
            {
                UiText.Get("amp/rule", ("multiplier", BattleConfig.AmplifierDamageMultiplier.ToString("0.##"))),
                UiText.Get("amp/charge", ("max", BattleConfig.AmplifierMaxCharge)),
                UiText.Get("amp/shove"),
            };
            return InspectCard.Explain(body, null, UiText.Get("amp/name"), UiText.Get("amp/kind"), Palette.Gold,
                UiText.Get("amp/summary", ("multiplier", BattleConfig.AmplifierDamageMultiplier.ToString("0.##")), ("charge", charge)), bullets);
        }
    }
}
