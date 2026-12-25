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
    /// GUARD) turns it off. The modal lists the tile's actor, then its ground things, then its terrain (GG-T3504, GG-T3505).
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

        /// <summary>GG-T3504/GG-T3505: the tile's sections in the owner's order. 1, the actor (<see cref="ActorSection"/>);
        /// 2, every ground thing on it (<see cref="GroundSections"/>); 3, its terrain, always last (<see cref="TerrainCard"/>).</summary>
        private List<Func<VisualElement, bool>> TileInfoSections(Coord tile)
        {
            var list = new List<Func<VisualElement, bool>>();
            if (ActorSection(tile) is Func<VisualElement, bool> actor) list.Add(actor);
            list.AddRange(GroundSections(tile));
            bool blank = list.Count == 0;
            list.Add(b => TerrainCard(b, tile, blank));
            return list;
        }

        /// <summary>Section 1: the living unit on the tile (<see cref="InfoUnitCard"/>), read live each build; null when none.</summary>
        private Func<VisualElement, bool> ActorSection(Coord tile)
        {
            if (!(State.UnitAt(tile) is Unit u) || !u.Alive) return null;
            int id = u.Id;
            return b => State.UnitById(id) is Unit x && x.Alive && InfoUnitCard(b, x);
        }

        /// <summary>Section 2 (GG-T3505): every ground thing on the tile, each its own block, in the owner's order: traps first
        /// (<see cref="TrapCard"/>, GG-T3538), then queued hazards aimed at it (each one), then a Somnolith shard, then a pickup
        /// and the Power Amplifier, then a visible region mark. Empty when the ground is bare. Each card reuses its hold card's
        /// copy (rule, time or actions left).</summary>
        private List<Func<VisualElement, bool>> GroundSections(Coord tile)
        {
            var list = new List<Func<VisualElement, bool>>();
            foreach (var trap in State.Traps.Where(t => t != null && t.At == tile).ToList())
                list.Add(b => TrapCard(b, trap));
            foreach (var he in State.Timeline.Where(e => e.Kind == TimelineKind.Hazard && e.HazardTiles != null && e.HazardTiles.Contains(tile)).ToList())
                list.Add(b => BuildHazardCard(b, he));
            foreach (var sh in State.Shards.Where(x => x.At == tile).ToList())
            {
                var term = App.Content.TryTerm(sh.Landed ? "somnolith_shard" : "shard_telegraph");
                if (term != null) list.Add(b => InspectCard.Term(b, term));
            }
            if (State.PickupAt(tile) is Pickup p) list.Add(b => PickupCard(b, p));
            if (State.Amplifier == tile) list.Add(AmpCard);
            var mark = State.Region?.At(tile);
            if (RegionBoard.Sees(mark, Team.Hero)) list.Add(b => MarkCard(b, mark));
            return list;
        }

        /// <summary>Section 3, always last: the tile's terrain named from Prose (ui:terrain/&lt;id&gt; through the one lookup,
        /// <see cref="Convergence.Core.Battle.Terrain.Name"/>) with its one-line rule (ui:terrain/&lt;id&gt;-about,
        /// <see cref="Convergence.Core.Battle.Terrain.About"/>, GG-T3538); a blank tile leads with the empty-tile line and
        /// keeps the rule as a bullet.</summary>
        private bool TerrainCard(VisualElement body, Coord tile, bool blank)
        {
            var terrain = State.TerrainAt(tile);
            string about = Convergence.Core.Battle.Terrain.About(App.Content, terrain);
            return InspectCard.Explain(body, null, Convergence.Core.Battle.Terrain.Name(App.Content, terrain), UiText.Get("inspect/terrain"), Palette.Info,
                blank ? UiText.Get("inspect/empty-tile") : about, blank ? new[] { about } : Enumerable.Empty<string>());
        }

        /// <summary>GG-T3538: a trap on the tile: its name (traps.json), the Trap kind, then its damage and element, the status
        /// it applies, the engine's rule (BattleRunner.SpringTrap: a hero entering the tile springs it once; a Floating hero
        /// passes over; foes never do), who laid it, and how to clear it (<see cref="ClearBullets"/>).</summary>
        private bool TrapCard(VisualElement body, Trap trap)
        {
            if (trap?.TrapId == null) return false;
            var def = App.Content.Traps.TryGetValue(trap.TrapId, out var d) ? d : null;
            var bullets = new List<string>();
            if (def != null && def.Damage > 0) bullets.Add(UiText.Get("info/trap-damage", ("n", def.Damage), ("element", def.DamageType)));
            if (def != null && App.Content.TryBuff(def.ApplyBuff) is BuffDef buff) bullets.Add(UiText.Get("info/trap-applies", ("status", buff.Name)));
            bullets.Add(UiText.Get("info/trap-springs"));
            if (State.UnitById(trap.OwnerId) is Unit owner && !string.IsNullOrEmpty(owner.Name)) bullets.Add(UiText.Get("info/trap-laid-by", ("name", owner.Name)));
            ClearBullets(trap.TrapId, bullets);
            return InspectCard.Explain(body, null, def?.Name ?? trap.TrapId, UiText.Get("info/trap-kind"),
                def != null ? Palette.Element(def.DamageType) : Palette.Bad, null, bullets);
        }

        /// <summary>GG-T3538: how a tile holding <paramref name="id"/> (a trap or a region tile state) is cleared: the elements
        /// whose hits clear it (<see cref="ElementCounters.ElementsClearing"/>), then the cheapest Merchant consumable that does
        /// (<see cref="ElementCounters.ClearerOf"/>). Adds nothing when neither does.</summary>
        private void ClearBullets(string id, List<string> bullets)
        {
            var elements = ElementCounters.ElementsClearing(App.Content, id);
            if (elements.Count > 0) bullets.Add(UiText.Get("info/clear-elements", ("elements", string.Join(", ", elements))));
            if (ElementCounters.ClearerOf(App.Content, id) is ItemDef item) bullets.Add(UiText.Get("info/clear-item", ("item", item.Name)));
        }

        /// <summary>Opens the Info modal on <paramref name="tile"/>; false when it can't (one is already up, or nothing built).</summary>
        private bool OpenTileModal(Coord tile)
        {
            if (InfoModalOpen) return false;
            var build = TileInfoCard(tile);
            InspectCard.Hide();
            var w = infoModal = Ui.Modal(null, CloseInfoModal, "info-modal");
            w.style.width = w.style.height = Length.Percent(InfoModalPct); // GG-T3504: 90% of the screen, the body scrolls
            var scroll = Ui.List(w);
            w.style.flexBasis = Length.Percent(InfoModalPct); // GG-T3804: Ui.List gives the window a zero basis, which beat the height and left it 160 px tall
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
            if (!u.IsHero) { FoeCard(body, u); FoeAbilities(body, u); } else HeroSlots(body, u);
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
            // GG-T3506 follow-up: this battle's kills count too (the save takes them at the battle's end), as Knowledge does.
            if (State?.Results?.Kills != null && State.Results.Kills.TryGetValue(d.Id, out var now)) defeated += Math.Max(0, now);
            return UiText.Get("bestiary/hint", ("n", Math.Max(1, BestiaryKnowledge.DefeatsFor(tier) - defeated)), ("what", BestiaryKnowledge.Label(App.Content, tier)));
        }

        /// <summary>GG-T3735: what the foe does and what beats it (<see cref="BestiaryKnowledge.CardText"/>), under its sheet so its
        /// next move stays first.</summary>
        private void FoeCard(VisualElement body, Unit u)
        {
            var text = BestiaryKnowledge.CardText(u.Def, KnowsWeaknesses(u.Def));
            if (text.Length == 0) return;
            var card = GlossaryText.Create(text, "t-caption", body);
            card.name = "info-card";
            card.style.marginTop = Space.S16;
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
                AbilityRow(body, u, a, Art.AbilityIcon(a), a.Name, null);
            }
        }

        /// <summary>A hero's bar (GG-T3651): each unlocked slot a row like a foe's, an item with its stack left.</summary>
        private void HeroSlots(VisualElement body, Unit u)
        {
            InfoHead(body, UiText.Get("bestiary/abilities"), "info-abilities");
            for (int i = 0; i < u.Bar.Count && i < u.UnlockedSlots; i++)
            {
                var sl = u.Bar[i];
                if (sl.IsEmpty) continue;
                if (sl.IsItem)
                {
                    string name = App.Content.ItemName(sl.ItemId);
                    AbilityRow(body, u, null, Art.ItemIcon(sl.ItemId) ?? Art.Orb, name, UiText.Get("inspect/charges-left", ("n", sl.Charges), ("max", sl.MaxCharges)));
                    continue;
                }
                var a = BattleEngine.SlotAbility(State, u, i);
                if (a == null) continue;
                AbilityRow(body, u, a, Art.AbilityIcon(a), a.Name, null);
            }
        }

        /// <summary>One tappable ability row of the actor section: icon, name, then what it runs on under the Life rules
        /// (GG-T3629): a skill's recharge, a spell's recharge and Life cost, or <paramref name="price"/> (an item's stack).</summary>
        private void AbilityRow(VisualElement body, Unit u, AbilityDef a, Texture2D icon, string name, string price)
        {
            var row = Ui.El("row", body);
            row.name = "info-ability";
            row.style.alignItems = Align.Center;
            row.style.marginTop = Space.S8;
            var ic = Ui.El("menu-icon", row);
            ic.style.width = ic.style.height = Size.Pip;
            ic.style.marginRight = Space.S8;
            ic.style.backgroundImage = new StyleBackground(icon ?? Art.Orb);
            var t = Ui.Text(name, "t-caption", row);
            t.style.flexShrink = 1;
            t.style.whiteSpace = WhiteSpace.NoWrap; // GG-T2812: one line, the shared Marquee scrolls any overflow
            if (a != null)
            {
                if (LifeRules.Recharges(a)) PriceCaption(row, UiText.Get("info/recharge-secs", ("n", LifeRules.RechargeSeconds(a).ToString("0"))));
                if (LifeRules.CostsLife(a)) PriceCaption(row, UiText.Get("info/life-cost", ("n", LifeRules.LifeCostHp(a, u))));
            }
            else if (price != null) PriceCaption(row, price);
            if (a != null) Ui.TapTip(row, b => InspectCard.Ability(b, a, battle: State));
        }

        /// <summary>One price caption of an ability row; a spell has two, its recharge and its Life cost (GG-T3670).</summary>
        private static void PriceCaption(VisualElement row, string price)
        {
            var p = Ui.Text(price, "t-caption dim", row);
            p.name = "info-ability-price";
            p.style.marginLeft = Space.S8;
            p.style.flexShrink = 0;
            p.style.whiteSpace = WhiteSpace.NoWrap;
        }

        /// <summary>The actor's elemental weaknesses and resistances: a hero's always, a foe's through the one
        /// <see cref="KnowsWeaknesses"/> gate, else "?" and how many defeats that takes.</summary>
        private void ElementsSection(VisualElement body, Unit u)
        {
            InfoHead(body, UiText.Get("bestiary/elements"), "info-elements");
            bool known = u.IsHero || KnowsWeaknesses(u.Def);
            Ui.ElementChips(u.Def, body, known).name = "info-element-chips";
            if (!known) Ui.Text(LearnHint(u.Def, BestiaryKnowledge.Elements), "t-caption dim", body).name = "info-elements-hint";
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
