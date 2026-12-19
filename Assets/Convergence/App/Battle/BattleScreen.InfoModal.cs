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

        /// <summary>GG-T3504: the Info modal's share of the safe-area stage, both ways (owner: 90% of the screen).</summary>
        private const float InfoModalPct = 90f;

        /// <summary>GG-T3504: the tile's modal body, its sections in the owner's order (<see cref="TileInfoSections"/>), each in
        /// its own block under a thin rule; false when no section drew anything.</summary>
        private Func<VisualElement, bool> TileInfoCard(Coord tile)
        {
            var sections = TileInfoSections(tile);
            return body =>
            {
                bool any = false;
                foreach (var section in sections)
                {
                    var box = Ui.El("col", body);
                    box.name = "info-section";
                    if (any)
                    {
                        box.style.marginTop = box.style.paddingTop = Space.S16;
                        box.style.borderTopWidth = 2;
                        box.style.borderTopColor = Palette.Pewter;
                    }
                    if (section(box)) any = true;
                    else box.RemoveFromHierarchy();
                }
                return any;
            };
        }

        /// <summary>GG-T3504: the tile's sections in the owner's order. 1, the actor (<see cref="ActorSection"/>); 2, the ground
        /// things; 3, the terrain. GG-T3505 replaces <see cref="GroundSection"/> with the ordered list of traps, shards,
        /// pickups and marks and makes the terrain section always last; until then the ground section is the first ground
        /// thing found and the terrain shows only on a tile with nothing else.</summary>
        private List<Func<VisualElement, bool>> TileInfoSections(Coord tile)
        {
            var list = new List<Func<VisualElement, bool>>();
            if (ActorSection(tile) is Func<VisualElement, bool> actor) list.Add(actor);
            if (GroundSection(tile) is Func<VisualElement, bool> ground) list.Add(ground);
            if (list.Count == 0) list.Add(b => TerrainCard(b, tile));
            return list;
        }

        /// <summary>Section 1: the living unit on the tile (<see cref="InfoUnitCard"/>), read live each build; null when none.</summary>
        private Func<VisualElement, bool> ActorSection(Coord tile)
        {
            if (!(State.UnitAt(tile) is Unit u) || !u.Alive) return null;
            int id = u.Id;
            return b => State.UnitById(id) is Unit x && x.Alive && InfoUnitCard(b, x);
        }

        /// <summary>Sections 2 (placeholder until GG-T3505): a pickup, the Power Amplifier, a Somnolith shard, a queued hazard
        /// aimed at the tile or a visible region mark, the first found; null when the ground is bare.</summary>
        private Func<VisualElement, bool> GroundSection(Coord tile)
        {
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
            return null;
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
            w.style.width = w.style.height = Length.Percent(InfoModalPct); // GG-T3504: 90% of the screen, the body scrolls
            var scroll = Ui.List(w);
            scroll.name = "info-modal-body";
            scroll.style.flexGrow = 1;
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

        /// <summary>Section 1, the actor (GG-T3504): its portrait, then its sheet (<see cref="UnitSheet"/>: stats, statuses
        /// with the turns they have left, a hero's skills; a foe's as far as the Bestiary knows, its next move and any spell
        /// it is charging), then a foe's abilities (<see cref="FoeAbilities"/>) and its Elements (<see cref="ElementsSection"/>).</summary>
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
            if (!UnitSheet(body, u, elements: false)) return false;
            if (FaceDownFoe(u) || u.Def == null) return true;
            if (!u.IsHero) FoeAbilities(body, u);
            ElementsSection(body, u);
            return true;
        }

        /// <summary>A gold caption opening a block of the actor section.</summary>
        private static void InfoHead(VisualElement body, string text, string name)
        {
            var head = Ui.Text(text, "t-caption gold", body);
            head.name = name;
            head.style.marginTop = Space.S16;
        }

        /// <summary>"Defeat N more to learn …" toward <paramref name="tier"/> of <paramref name="d"/>'s Bestiary entry.</summary>
        private string LearnHint(ClassDef d, int tier)
        {
            int defeated = App.Save?.Bestiary != null && App.Save.Bestiary.TryGetValue(d.Id, out var e) ? Math.Max(0, e.Defeated) : 0;
            return UiText.Get("bestiary/hint", ("n", Math.Max(1, BestiaryKnowledge.DefeatsFor(tier) - defeated)), ("what", BestiaryKnowledge.Label(App.Content, tier)));
        }

        /// <summary>A foe's abilities once the Bestiary knows them, each a tap to read it; else how many defeats that takes.</summary>
        private void FoeAbilities(VisualElement body, Unit u)
        {
            InfoHead(body, UiText.Get("bestiary/abilities"), "info-abilities");
            if (Knowledge(u) < BestiaryKnowledge.Abilities) { Ui.Text(LearnHint(u.Def, BestiaryKnowledge.Abilities), "t-caption dim", body).name = "info-abilities-hint"; return; }
            foreach (var id in u.Def.Abilities)
            {
                var a = App.Content.TryAbility(id)?.ForCaster(u.Def);
                if (a == null) continue;
                var row = Ui.El("row", body);
                row.name = "info-ability";
                row.style.alignItems = Align.Center;
                row.style.marginTop = Space.S8;
                var icon = Ui.El("menu-icon", row);
                icon.style.width = icon.style.height = Size.Pip;
                icon.style.marginRight = Space.S8;
                icon.style.backgroundImage = new StyleBackground(Art.AbilityIcon(a) ?? Art.Orb);
                var t = Ui.Text(a.Name, "t-caption", row);
                t.style.flexShrink = 1;
                t.style.whiteSpace = WhiteSpace.NoWrap; // GG-T2812: one line, the shared Marquee scrolls any overflow
                Ui.TapTip(row, b => InspectCard.Ability(b, a, battle: State));
            }
        }

        /// <summary>The actor's elemental weaknesses and resistances: a hero's always, a foe's through the one
        /// <see cref="KnowsWeaknesses"/> gate, else how many defeats that takes.</summary>
        private void ElementsSection(VisualElement body, Unit u)
        {
            InfoHead(body, UiText.Get("bestiary/elements"), "info-elements");
            if (u.IsHero || KnowsWeaknesses(u.Def)) Ui.ElementChips(u.Def, body).name = "info-element-chips";
            else Ui.Text(LearnHint(u.Def, BestiaryKnowledge.Elements), "t-caption dim", body).name = "info-elements-hint";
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
