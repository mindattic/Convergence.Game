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
    /// GG-T2431 (owner 2026-12-04, DESIGN_SYSTEM R3 select-then-confirm): select anything on the board, then Info. A tap on
    /// a hero, foe, neutral, pickup, the Power Amplifier, a queued hazard's tile or a visible region mark picks it (the
    /// standard white selection outline; picking never acts), and Info opens one kit modal for the pick: a unit's sheet
    /// with its portrait (a foe gated by what the Bestiary knows), a pickup's definition, the Amplifier's rule, a hazard's
    /// or mark's rule. The hero-turn clock holds while it is open (§2.0 "looking is free"); Close returns to the same pick.
    /// With no pick since the last action (or under a coach's steps) Info is Examine mode, as before (GG-T1918).
    /// </summary>
    public sealed partial class BattleScreen
    {
        private enum InfoKind { None, Unit, Pickup, Amp, Hazard, Mark, PowerSite }

        private InfoKind infoKind;
        /// <summary>The picked unit's or pickup's id.</summary>
        private int infoId = -1;
        /// <summary>The picked hazard's or mark's tile.</summary>
        private Coord infoTile;
        /// <summary>The battle's <see cref="BattleResults.ActionsTaken"/> when the pick was made: an action since ends it.</summary>
        private int infoPickedAt = -1;
        private VisualElement infoModal;

        /// <summary>The Info modal is up: the hero-turn clock holds (<see cref="TickHeroTurn"/>).</summary>
        public bool InfoModalOpen => infoModal != null && infoModal.panel != null;

        /// <summary>Records what a board press landed on as the Info pick; an empty tile clears it.</summary>
        private void PickInfo(Coord tile, Unit unit)
        {
            infoKind = InfoKind.None;
            infoId = -1;
            infoPickedAt = State.Results.ActionsTaken;
            if (unit != null) { infoKind = InfoKind.Unit; infoId = unit.Id; return; }
            if (State.PickupAt(tile) is Pickup p) { infoKind = InfoKind.Pickup; infoId = p.Id; return; }
            if (State.Amplifier == tile) { infoKind = InfoKind.Amp; return; }
            infoTile = tile;
            if (HazardAt(tile) != null) infoKind = InfoKind.Hazard;
            else if (RegionBoard.Sees(State.Region?.At(tile), Team.Hero)) infoKind = InfoKind.Mark;
            else if (PowerSites.At(State, tile) != null) infoKind = InfoKind.PowerSite; // GG-T2442
        }

        private TimelineEntry HazardAt(Coord tile) =>
            State.Timeline.FirstOrDefault(e => e.Kind == TimelineKind.Hazard && e.HazardTiles != null && e.HazardTiles.Contains(tile));

        /// <summary>The live pick's card builder, or null when nothing is picked, the pick is stale (an action since) or it
        /// is gone from the board (a dead unit, a collected pickup, a spent Amplifier).</summary>
        private Func<VisualElement, bool> InfoPickCard()
        {
            if (infoKind == InfoKind.None || infoPickedAt != State.Results.ActionsTaken) return null;
            switch (infoKind)
            {
                case InfoKind.Unit:
                    if (!(State.UnitById(infoId) is Unit u) || !u.Alive) return null;
                    return b => InfoUnitCard(b, u);
                case InfoKind.Pickup:
                    if (!(State.Pickups.FirstOrDefault(x => x.Id == infoId) is Pickup p)) return null;
                    return b => PickupCard(b, p);
                case InfoKind.Amp:
                    return State.Amplifier.HasValue ? AmpCard : (Func<VisualElement, bool>)null;
                case InfoKind.Hazard:
                    var he = HazardAt(infoTile);
                    return he == null ? null : (Func<VisualElement, bool>)(b => BuildHazardCard(b, he));
                case InfoKind.Mark:
                    var mark = State.Region?.At(infoTile);
                    return RegionBoard.Sees(mark, Team.Hero) ? b => MarkCard(b, mark) : (Func<VisualElement, bool>)null;
                case InfoKind.PowerSite:
                    var site = PowerSites.At(State, infoTile);
                    return site == null ? null : (Func<VisualElement, bool>)(b => PowerSiteCard(b, site));
            }
            return null;
        }

        /// <summary>The tile a live board-item pick stands on, for the selection outline (null for a unit pick or none: the
        /// unit outline is the selected unit's own).</summary>
        private Coord? InfoTilePick
        {
            get
            {
                if (infoKind == InfoKind.None || infoKind == InfoKind.Unit || InfoPickCard() == null) return null;
                if (infoKind == InfoKind.Pickup) return State.Pickups.FirstOrDefault(x => x.Id == infoId)?.At;
                if (infoKind == InfoKind.Amp) return State.Amplifier;
                return infoTile;
            }
        }

        /// <summary>Info with a live pick: opens its modal (true). False leaves Info to Examine mode.</summary>
        private bool OpenInfoModal()
        {
            if (Coach.InSteps || !CanCommand() || InfoModalOpen) return false;
            var build = InfoPickCard();
            if (build == null) return false;
            CancelTargeting();
            ClearHint();
            EndBoardInspect();
            InspectCard.Hide();
            var w = infoModal = Ui.Modal(null, CloseInfoModal, "info-modal");
            w.style.maxHeight = Length.Percent(Ui.SheetHeightPct);
            var scroll = Ui.List(w);
            scroll.name = "info-modal-body";
            scroll.style.flexShrink = 1;
            if (!build(scroll.contentContainer)) { CloseInfoModal(); return false; }
            var row = Ui.ModalActions(w);
            RowIcon.IconButton("Close", RowKind.Close, CloseInfoModal, "btn--primary", row).name = "info-modal-close";
            App.Audio.Sfx("ui.click");
            return true;
        }

        /// <summary>Closes the Info modal; the pick stays, so Info opens it again.</summary>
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
                var hp = Ui.Gauge(u.MaxHp <= 0 ? 0f : Mathf.Clamp01(u.Hp / (float)u.MaxHp), body);
                hp.name = "info-hp-gauge";
                Ui.TapTip(hp, () => Ui.WithLive(App.Content.TryTerm("hp"), $"Now: {u.Hp} / {u.MaxHp}.")); // GG-T2787
                hp.style.marginBottom = Space.S16;
            }
            return UnitSheet(body, u);
        }

        /// <summary>GG-T2442 (BIBLE §14.26): a place of power or a leyline explained from its own numbers and school, and who
        /// stands on it now.</summary>
        private bool PowerSiteCard(VisualElement body, PowerSiteDef site)
        {
            if (site == null) return false;
            bool place = site.Kind == PowerSiteKind.Place;
            int pct = Mathf.RoundToInt((place ? BattleConfig.PowerPlaceBonus : BattleConfig.PowerLeylineBonus) * 100f);
            int school = Mathf.RoundToInt(BattleConfig.PowerSchoolBonus * 100f);
            string schoolName = site.School is DamageType t ? t.ToString() : null;
            var bullets = new List<string>
            {
                $"A skill or spell cast by whoever stands on it, hero or foe, deals and heals +{pct}%. Items, buffs and moves gain nothing.",
                schoolName != null ? $"A {schoolName} ability gains +{school}% more here (+{pct + school}% in all)." : "It favours no school: every skill and spell gains the same.",
                "Where the caster stands when the ability lands counts: shove or pull a foe off it before its spell resolves and the boost is gone.",
            };
            if (!place) bullets.Add($"A pincer whose two attackers both stand on this leyline hits +{Mathf.RoundToInt(BattleConfig.PowerLeylinePincerBonus * 100f)}% harder.");
            if (place) bullets.Add("Where a leyline crosses it, the place's bonus counts; the two never add.");
            var on = State.Units.Where(u => u.Alive && u.OnBoard && PowerSites.Under(State, u) == site).Select(u => u.Name).ToList();
            string now = on.Count == 0 ? "Nobody stands on it." : $"On it now: {string.Join(", ", on)}.";
            return InspectCard.Explain(body, null, place ? "Place of power" : "Leyline", schoolName != null ? $"Power site · {schoolName}" : "Power site",
                BoardView.PowerSiteColor(site), $"Skills and spells cast from it +{pct}%. {now}", bullets);
        }

        /// <summary>The Power Amplifier explained (§1.2.6), its rule from its own numbers and its charge left (GG-T2424).</summary>
        private bool AmpCard(VisualElement body)
        {
            if (!State.Amplifier.HasValue) return false;
            int charge = State.AmplifierCharge;
            var bullets = new List<string>
            {
                $"When a hero pincer attacker stands on a tile beside it, every hero hit in that attack, chains and supports included, deals ×{BattleConfig.AmplifierDamageMultiplier:0.##} damage and fills the party's mana bar.",
                $"Each amplified attack uses 1 charge; it's gone at 0. The ring around it shows what's left (full ring: {BattleConfig.AmplifierMaxCharge}).",
                "A hero walking into it shoves it along; a foe can't use it, but stepping into it shoves it away.",
            };
            return InspectCard.Explain(body, null, "Power Amplifier", "Board item", Palette.Gold,
                $"Supports a pincer next to it: ×{BattleConfig.AmplifierDamageMultiplier:0.##} damage to the whole attack · {charge} charge left.", bullets);
        }
    }
}
