using Convergence.Core.Rules;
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
    /// GG-T252 (POL-D1/D2): hold-to-inspect on the battle's units, slots, statuses and timeline icons, and the outcome
    /// preview on the confirm card and the drag preview. Presentation only — every number comes from
    /// <see cref="OutcomePreviewer"/>, which runs on clones and never touches the battle.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private int inspectUnitId = -1;
        private float inspectSince;
        private bool inspectOpen;
        private readonly List<VisualElement> outcomeTags = new List<VisualElement>();

        /// <summary>How much the party knows about <paramref name="u"/> (§25.11, GG-T290): a hero is fully known; any other
        /// unit shows what the save's Bestiary has learned from defeating its class (<see cref="BestiaryKnowledge"/>), this
        /// battle's kills included (GG-T3506).</summary>
        private int Knowledge(Unit u) =>
            u.IsHero ? BestiaryKnowledge.Abilities : BestiaryKnowledge.Tier(App.Save, u.Def.Id, State?.Results?.Kills);

        /// <summary>GG-T3504: the one gate every enemy weakness/resistance line in the battle reads (the hold and tap cards,
        /// the timeline card, the Info modal's Elements section). GG-T3506: the Bestiary's first-kill rule (GG-T3497: one
        /// defeat of the kind, or a class that always shows them), counting this battle's kills too, so a first kill made
        /// mid-battle reveals the kind's weaknesses the next time a card or the Info modal opens; the save itself is only
        /// credited when the battle commits, so no kill counts twice. Heroes are always known (callers check IsHero).</summary>
        private bool KnowsWeaknesses(ClassDef d) => BestiaryKnowledge.KnowsWeaknesses(App.Save, d, State?.Results?.Kills);

        /// <summary>Whether a foe's element chips show on its card: never a hero's (its sheet is its own), else <see cref="KnowsWeaknesses"/>.</summary>
        private bool ShowsElements(Unit u) => u != null && !u.IsHero && KnowsWeaknesses(u.Def);

        /// <summary>GG-T1895: a tapped slot that can't be aimed (recharging, no mana, no target ...) still reads, in the
        /// description panel (GG-T1823); no card pops over the board (§9.0).</summary>
        private void TapSlotCard(int idx)
        {
            var hero = State.UnitById(SelectedHeroId);
            if (hero != null && BattleEngine.SlotAbility(State, hero, idx) != null) ReadSlot(idx);
        }

        /// <summary>The slot <see cref="TapSlotCard"/> last read without aiming, shown in the description panel (GG-T1823)
        /// until another hero is selected, a unit is read or an aim takes the panel.</summary>
        private int readSlot = -1, readSlotHero = -1;

        private void ReadSlot(int idx)
        {
            if (readSlot == idx && readSlotHero == SelectedHeroId && panelUnitId < 0) return;
            readSlot = idx;
            readSlotHero = SelectedHeroId;
            panelUnitId = -1;
            if (TargetingSlot < 0) SyncPanel();
        }

        /// <summary>A slot's live state (GG-T1823): items left, recharge turns, how full its mana meter is, and why it can't be
        /// used right now, one line for its card and the description panel.</summary>
        private string SlotState(Unit hero, int slot, AbilityDef a)
        {
            var parts = new List<string>();
            var sl = slot >= 0 && slot < hero.Bar.Count ? hero.Bar[slot] : null;
            if (sl != null && sl.IsItem) parts.Add(UiText.Get("inspect/charges-left", ("n", sl.Charges), ("max", sl.MaxCharges)));
            if (hero.Cooldowns.TryGetValue(a.Id, out var cd) && cd > 0) parts.Add(UiText.Get(cd == 1 ? "inspect/recharging-one" : "inspect/recharging", ("n", cd)));
            int price = State.SpellPrice(hero, slot);
            if (price > 0)
            {
                int pool = ShownPool;
                parts.Add(pool >= price ? UiText.Get("inspect/spell-cost", ("mana", AbilityCurrencyText.Points(price)), ("pool", pool))
                    : UiText.Get("inspect/spell-cost-short", ("mana", AbilityCurrencyText.Points(price)), ("pool", pool), ("short", price - pool)));
            }
            var status = BattleEngine.GetSlotStatus(State, hero.Id, slot);
            if (status == SlotStatus.Ready) { if (TargetingSlot != slot) parts.Add(UiText.Get("inspect/tap-to-aim", ("name", hero.Name))); }
            else if (status != SlotStatus.Cooldown && status != SlotStatus.Unaffordable && status != SlotStatus.OutOfCharges) parts.Add(StatusText(status));
            if (parts.Count == 0) return null;
            string line = string.Join(" · ", parts);
            return char.ToUpperInvariant(line[0]) + line.Substring(1) + (line.EndsWith(".") || line.EndsWith("!") ? "" : ".");
        }

        private void AttachTimelineInspect(VisualElement icon, TimelineEntry e)
        {
            icon.pickingMode = PickingMode.Position;
            InspectCard.Attach(icon, body => !examining && BuildTimelineCard(body, e), tap: true); // GG-T450: a tap selects and reads
        }

        /// <summary>The hold card for a timeline entry (an icon or the prominence slot): a cast's ability, else its owner.</summary>
        private bool BuildTimelineCard(VisualElement body, TimelineEntry e)
        {
            if (e.Kind == TimelineKind.Hazard) return BuildHazardCard(body, e); // GG-T359
            var owner = State.UnitById(e.OwnerId);
            if (e.Kind == TimelineKind.Cast)
                return InspectCard.Ability(body, App.Content.TryAbility(e.AbilityId)?.ForCaster(owner?.Def), // GG-T1134
                    owner == null ? UiText.Get("inspect/spell-lands") : UiText.Get("inspect/foe-spell-lands", ("name", owner.Name)), battle: State);
            return owner != null && InspectCard.Unit(body, State, owner, Knowledge(owner), ShowsElements(owner));
        }

        /// <summary>GG-T2768: a status pip in the panel tap-tips its effect (<see cref="Ui.TapTip{T}(T, Func{VisualElement, bool}, bool?)"/>)
        /// with the turns it has left read when the card opens, not when the panel was drawn.</summary>
        private void AttachStatusInspect(VisualElement pip, int unitId, BuffDef d, int remaining)
        {
            Ui.TapTip(pip, body => InspectCard.Buff(body, d,
                State?.UnitById(unitId)?.Buffs.Find(b => b.Def == d)?.Remaining ?? remaining), acts: false);
        }

        // ── Holding a unit on the board ─────────────────────────────────────────

        private void BeginBoardInspect(Unit u)
        {
            inspectUnitId = u.Id;
            inspectSince = Time.unscaledTime;
            inspectOpen = false;
        }

        private void TickBoardInspect()
        {
            if (inspectUnitId < 0 || inspectOpen || dragging) return;
            if (Time.unscaledTime - inspectSince < InspectCard.HoldSeconds) return;
            var u = State.UnitById(inspectUnitId);
            if (u == null || !u.Alive || !board.Units.TryGetValue(u.Id, out var v)) { inspectUnitId = -1; return; }
            inspectOpen = InspectCard.Show(v.Root, body => UnitSheet(body, u));
        }

        /// <summary>GG-T2440: a foe lying Prone shows only its card back; its sheet is a "?".</summary>
        private static bool FaceDownFoe(Unit u) => u.IsProne && !u.IsHero;

        /// <summary>A unit's sheet (GG-T1825, the old Party page's readout): its stats and statuses with the turns they have
        /// left (<see cref="InspectCard.Unit"/>), and for a hero its skills, each with its kind and when it is ready.</summary>
        private bool UnitSheet(VisualElement body, Unit u, bool? elements = null)
        {
            if (FaceDownFoe(u))
            {
                Ui.Heading("?", body).name = "sheet-hidden";
                Ui.Para(UiText.Get("inspect/prone"), body, "dim");
                return true;
            }
            if (!InspectCard.Unit(body, State, u, Knowledge(u), elements ?? ShowsElements(u))) return false;
            if (!u.IsHero) return true;
            IntentSheetLine(body, u);
            var head = Ui.Text(UiText.Get("inspect/skills"), "t-caption gold", body);
            head.style.marginTop = Space.S16;
            for (int i = 0; i < u.Bar.Count && i < u.UnlockedSlots; i++)
            {
                var sl = u.Bar[i];
                var a = sl.IsEmpty ? null : BattleEngine.SlotAbility(State, u, i);
                if (a == null) continue;
                var row = Ui.El("row", body);
                row.name = "sheet-skill" + i;
                row.style.alignItems = Align.Center;
                row.style.marginTop = Space.S8;
                var icon = Ui.El("menu-icon", row);
                icon.style.width = icon.style.height = Size.Pip;
                icon.style.marginRight = Space.S8;
                var tex = sl.IsItem ? Art.ItemIcon(sl.ItemId) : null;
                icon.style.backgroundImage = new StyleBackground(tex ?? Art.AbilityIcon(a) ?? Art.Orb);
                string name = sl.IsItem ? App.Content.TryItem(sl.ItemId)?.Name ?? a.Name : a.Name;
                int cd = u.Cooldowns.TryGetValue(a.Id, out var c) ? c : 0;
                int price = a.Kind == AbilityKind.Spell ? State.SpellPrice(u, i) : 0;
                string when = sl.IsItem ? UiText.Get("inspect/row-item", ("n", sl.Charges), ("max", sl.MaxCharges))
                    : a.Kind == AbilityKind.Skill ? (cd > 0 ? UiText.Get("inspect/row-skill-cd", ("n", cd)) : UiText.Get("inspect/row-skill"))
                    : price > 0 ? UiText.Get("inspect/spell-row", ("mana", AbilityCurrencyText.Points(price)), ("pool", ShownPool)) : UiText.Get("inspect/row-spell");
                var t = Ui.Text(UiText.Get("inspect/row", ("name", name), ("when", when)), "t-caption", row);
                t.style.flexShrink = 1;
                t.style.whiteSpace = WhiteSpace.NoWrap; // GG-T2812: one line, the shared Marquee scrolls any overflow
            }
            return true;
        }

        /// <summary>
        /// GG-T450: a quick tap on a foe (no drag, no hold card, released on its own tile) opens its card after whatever
        /// the tap already did. A hero's tap only selects it into the description panel (GG-T1905, BIBLE 9.0: no card over
        /// the board); its sheet is the long-press. The card stays until the next press
        /// anywhere, and that press still acts — picking the hero up to drag it closes the card and drags as before.
        /// A recruitable is left out: its tap talks to it.
        /// </summary>
        private void TapUnitCard(int unitId, Vector2 local)
        {
            var u = State.UnitById(unitId);
            if (u == null || !u.Alive || u.IsNeutral || u.IsHero || !CanCommand() || TargetingSlot >= 0) return;
            if (board.TileAt(local) != u.Pos || !board.Units.TryGetValue(u.Id, out var v) || v.Dead) return;
            InspectCard.Tap(v.Root, body => UnitSheet(body, u));
        }

        /// <summary>Ends a board hold; true when it had opened a card (the release then does nothing else).</summary>
        private bool EndBoardInspect()
        {
            bool was = inspectOpen;
            inspectUnitId = -1;
            inspectOpen = false;
            if (was) InspectCard.Hide();
            return was;
        }

        // ── Examine mode (GG-T1918, §9.0): Info, then tap anything ─────────────

        /// <summary>Examine mode is on: board and timeline taps read what they land on into the description panel and
        /// never act, and <see cref="CanCommand"/> is false, so no battle time passes until it closes.</summary>
        private bool examining;
        /// <summary>The card the last examine tap picked (null = the prompt alone); rebuilt on every panel sync so it stays live.</summary>
        private Func<VisualElement, bool> examineCard;
        private string examineNote;
        private VisualElement infoButton, examineTint;

        /// <summary>GG-T2129: Examine mode on, as the Info button turns it on; false while the battle can't take a command yet.</summary>
        public bool OpenExamine()
        {
            if (examining) return true;
            if (!CanCommand()) return false;
            ToggleExamine();
            return examining;
        }

        /// <summary>The magnifier (GG-T3503; the Info cell before it): turns Info mode (Examine mode) on, or off when it is
        /// already on.</summary>
        private void ToggleExamine()
        {
            if (examining) { ExitExamine(); App.Audio.Sfx("ui.cancel"); return; }
            if (ended || State.IsOver || dragging || Paused) { App.Audio.Sfx("ui.error"); return; }
            CancelTargeting();
            ClearTapMove();
            ClearHint();
            EndBoardInspect();
            InspectCard.Hide();
            examining = true;
            examineCard = null;
            examineNote = null;
            if (examineTint == null || examineTint.parent != board.Root)
            {
                examineTint = new VisualElement { name = "examine-tint", pickingMode = PickingMode.Ignore };
                examineTint.style.position = Position.Absolute;
                examineTint.style.left = examineTint.style.top = examineTint.style.right = examineTint.style.bottom = Space.S0;
                examineTint.style.backgroundColor = Palette.Info.WithA(0.14f);
                board.Root.Add(examineTint);
            }
            examineTint.BringToFront();
            examineTint.style.display = DisplayStyle.Flex;
            SyncInfoButton();
            App.Audio.Sfx("ui.click");
            SyncPanel();
        }

        /// <summary>Closes Examine mode (Info again, Abilities or GUARD); a no-op when it is off.</summary>
        private void ExitExamine()
        {
            if (!examining) return;
            examining = false;
            examineCard = null;
            examineNote = null;
            if (examineTint != null) examineTint.style.display = DisplayStyle.None;
            ClearTapArrow();
            SyncInfoButton();
            SyncPanel();
        }

        /// <summary>The magnifier's on state (GG-T3503): a gold edge and a gold glyph on an Info-tinted face while Info mode
        /// is on; the plain window face and a pewter glyph while it is off.</summary>
        private void SyncInfoButton()
        {
            if (infoButton == null) return;
            var edge = examining ? new StyleColor(Palette.Gold) : new StyleColor(StyleKeyword.Null);
            infoButton.style.borderTopColor = infoButton.style.borderBottomColor = infoButton.style.borderLeftColor = infoButton.style.borderRightColor = edge;
            infoButton.style.backgroundColor = examining ? new StyleColor(Palette.Info.WithA(0.35f)) : new StyleColor(StyleKeyword.Null);
            TintMagnifier(examining ? Palette.Gold : Palette.PewterLight);
        }

        /// <summary>An examine tap on the board: the unit there (its sheet, gated by the Bestiary), else a pickup, else a
        /// queued hazard aimed at the tile, else a Somnolith shard (GG-T3112), else the region mark painted on it.</summary>
        private void ExamineTile(Coord tile)
        {
            examineNote = null;
            examineCard = null;
            var u = State.UnitAt(tile);
            var mark = State.Region?.At(tile);
            if (u != null)
            {
                int id = u.Id;
                examineCard = b => State.UnitById(id) is Unit x && x.Alive && UnitSheet(b, x);
                if (!ReduceMotion && board.Units.TryGetValue(id, out var v) && !v.Dead) App.StartCoroutine(Tween.Pop(v.Root, 1.08f, Timing.Quick));
            }
            else if (State.PickupAt(tile) is Pickup p)
            {
                int pid = p.Id;
                examineCard = b => State.Pickups.FirstOrDefault(x => x.Id == pid) is Pickup q && PickupCard(b, q);
            }
            else if (State.Shards.FirstOrDefault(x => x.At == tile) is Shard sh) // GG-T3112
            {
                var term = App.Content.TryTerm(sh.Landed ? "somnolith_shard" : "shard_telegraph");
                examineCard = b => term != null && InspectCard.Term(b, term);
            }
            else if (State.Timeline.FirstOrDefault(e => e.Kind == TimelineKind.Hazard && e.HazardTiles != null && e.HazardTiles.Contains(tile)) is TimelineEntry he)
                examineCard = b => BuildHazardCard(b, he);
            else if (RegionBoard.Sees(mark, Team.Hero))
                examineCard = b => MarkCard(b, mark);
            else examineNote = UiText.Get("inspect/empty-tile");
            App.Audio.Sfx("ui.click");
            SyncPanel();
        }

        /// <summary>An examine tap on a timeline entry: the tap arrow to its owner (GG-T2118) and that turn, cast or hazard
        /// explained in the panel.</summary>
        private void ExamineTimeline(VisualElement from, TimelineEntry e)
        {
            ClearTapArrow();
            var owner = State.UnitById(e.OwnerId);
            if (owner != null && owner.Alive && board.Units.TryGetValue(owner.Id, out var v) && !v.Dead) ShowTapArrow(from, owner.Id);
            examineNote = null;
            examineCard = b => BuildTimelineCard(b, e);
            App.Audio.Sfx("ui.click");
            SyncPanel();
        }

        /// <summary>The panel in Examine mode: the prompt, then the examined card, else the turn rules, the gesture tips
        /// (GG-T1953) and the region rules in play, each a tap to read it.</summary>
        private void ExaminePanel()
        {
            var head = Ui.Text(PanelCopy(examineCard == null ? PanelState.Examine : PanelState.ExamineCard), "small gold", panel);
            head.name = "examine-prompt";
            head.style.whiteSpace = WhiteSpace.NoWrap; // GG-T2812: one line, the shared Marquee scrolls any overflow
            head.style.marginBottom = Space.S8;
            if (examineCard != null)
            {
                var card = Ui.El("col", panel);
                card.name = "examine-card";
                if (examineCard(card)) return;
                card.RemoveFromHierarchy();
                examineCard = null;
            }
            if (examineNote != null) PanelLine(panel, examineNote, "tiny dim", "examine-note");
            else
            {
                PanelLine(panel, Coach.LoopLine, "tiny dim", "examine-loop-line");
                foreach (var tip in ExamineTips) PanelLine(panel, tip, "tiny dim", "examine-tip");
            }
            var rules = State.Region?.Rules;
            if (rules == null) return;
            foreach (var id in rules)
            {
                var rule = App.Content.TryRegionRule(id);
                if (rule == null || string.IsNullOrEmpty(rule.Name)) continue;
                var row = Ui.Text(UiText.Get("inspect/rule", ("name", rule.Name)), "small", panel);
                row.name = "examine-rule";
                row.style.marginTop = Space.S8;
                Ui.Pressable(row);
                row.RegisterCallback<ClickEvent>(_ =>
                {
                    examineNote = null;
                    examineCard = b => InspectCard.Explain(b, null, rule.Name, UiText.Get("inspect/region-rule"), Palette.Info, rule.Description, Enumerable.Empty<string>());
                    App.Audio.Sfx("ui.click");
                    SyncPanel();
                });
            }
        }

        private bool PickupCard(VisualElement body, Pickup p)
        {
            App.Content.Pickups.TryGetValue(p.PickupId ?? "", out var def);
            return InspectCard.Explain(body, Art.UiIcon(def?.Icon), def?.Name ?? UiText.Get("battle/pickup"), UiText.Get("battle/pickup"), Palette.Hex(def?.Color, Palette.Gold), def?.Description,
                new[] { UiText.Get("inspect/pickup-walk"), UiText.Get(p.ActionsLeft == 1 ? "inspect/pickup-fades-one" : "inspect/pickup-fades", ("n", p.ActionsLeft)) });
        }

        /// <summary>A painted region mark: the rule that painted it and what the mark does to whoever stands on it.</summary>
        private bool MarkCard(VisualElement body, TileMark m)
        {
            var def = App.Content.TryTileState(m.State);
            var rule = App.Content.TryRegionRule(m.Rule);
            var bullets = new List<string>();
            if (m.Blocks) bullets.Add(UiText.Get("inspect/mark-blocks"));
            if (m.Hazard) bullets.Add(UiText.Get("inspect/mark-harmful"));
            if (m.Counter > 0 && def != null && def.Threshold > 0) bullets.Add(UiText.Get("inspect/mark-counter", ("n", m.Counter), ("max", def.Threshold)));
            ClearBullets(m.State, bullets); // GG-T3538: how to clear it, as a trap card says
            return InspectCard.Explain(body, null, rule?.Name ?? m.State, m.Hazard ? UiText.Get("region/hazard") : UiText.Get("inspect/marked-tile"), Palette.Hex(def?.Color, Palette.Info), rule?.Description, bullets);
        }

        // ── Outcome preview ─────────────────────────────────────────────────────

        private static string Range(int a, int b) => a == b ? a.ToString() : $"{a}–{b}";

        /// <summary>A previewed target's damage, healing and KO chance, as the parts of an outcome line.</summary>
        private static List<string> OutcomeParts(OutcomeTarget t)
        {
            var parts = new List<string>();
            if (t.DamageMax > 0) parts.Add(Palette.Tag($"−{Range(t.DamageMin, t.DamageMax)}", Palette.Bad));
            if (t.HealMax > 0) parts.Add(Palette.Tag($"+{Range(t.HealMin, t.HealMax)}", Palette.Good));
            if (t.KillChance > 0f) parts.Add(t.KillChance >= 1f ? UiText.Get("outcome/ko") : UiText.Get("outcome/ko-pct", ("pct", Mathf.RoundToInt(t.KillChance * 100))));
            return parts;
        }

        /// <summary>One line per unit the pending pick would touch: damage or heal range, KO chance, statuses, mana.</summary>
        private void OutcomeLines(VisualElement parent, AbilityDef a)
        {
            var hero = State.UnitById(SelectedHeroId);
            if (hero == null || !PendingTarget.HasValue) return;
            var p = OutcomePreviewer.Preview(State, PendingCommand(hero), 6);
            if (p.Refused) return;
            int shown = 0;
            foreach (var t in p.Targets.OrderByDescending(t => t.DamageMax + t.HealMax))
            {
                var u = State.UnitById(t.UnitId);
                if (u == null || (t.DamageMax == 0 && t.HealMax == 0 && t.StatusChance.Count == 0)) continue;
                if (++shown > 3) break;
                var parts = OutcomeParts(t);
                if (AffinityNote(a, u) is (string note, Color tone)) parts.Insert(0, Palette.Tag(note, tone));
                foreach (var kv in t.StatusChance)
                    parts.Add($"{App.Content.TryBuff(kv.Key)?.Name ?? kv.Key}{(kv.Value < 1f ? " " + RulesText.Pct(kv.Value) : "")}");
                // Each value stays whole on its line: a damage range or a status name never breaks (GG-T1903).
                var l = Ui.Text($"{u.Name}: {string.Join(" · ", parts.Select(x => $"<nobr>{x}</nobr>"))}", "t-caption", parent);
                l.name = "confirm-outcome";
                l.style.whiteSpace = WhiteSpace.Normal;
            }
            if (p.AbilityCurrencyMax > 0)
            {
                var m = Ui.Text(UiText.Get("outcome/mana", ("range", $"<nobr>+{Range(p.AbilityCurrencyMin, p.AbilityCurrencyMax)}</nobr>")) + (p.FillsMax > 0 ? " · <nobr>" + UiText.Get(p.FillsMax == 1 ? "outcome/fills-one" : "outcome/fills", ("range", Range(p.FillsMin, p.FillsMax))) + "</nobr>" : ""), "t-caption", parent);
                m.style.color = Palette.Mana;
                m.style.whiteSpace = WhiteSpace.Normal;
            }
        }

        /// <summary>Small damage tags over the foes a drop would pincer (and its KO odds), refreshed per drag step or tap-move pick.</summary>
        private void ShowDragOutcome(MovePreview pv, int heroId, List<Coord> path)
        {
            ClearOutcomeTags();
            if (pv.Pincers.Count == 0 || path.Count == 0) return;
            var p = OutcomePreviewer.Preview(State, new MoveCommand { HeroId = heroId, Path = new List<Coord>(path) }, 3);
            if (p.Refused) return;
            foreach (var t in p.Targets)
            {
                var u = State.UnitById(t.UnitId);
                if (u == null || u.IsHero || t.DamageMax <= 0) continue;
                var at = pv.Positions.TryGetValue(u.Id, out var pos) ? pos : u.Pos;
                string text = $"−{Range(t.DamageMin, t.DamageMax)}" + (t.KillChance > 0f ? " " + (t.KillChance >= 1f ? UiText.Get("outcome/ko") : UiText.Get("outcome/ko-pct", ("pct", Mathf.RoundToInt(t.KillChance * 100)))) : "");
                FoeTag(at, text, t.KillChance > 0f ? Palette.Gold : Palette.Text);
            }
        }

        /// <summary>A small line of text over the foe on <paramref name="at"/>, until <see cref="ClearOutcomeTags"/>.</summary>
        private void FoeTag(Coord at, string text, Color color)
        {
            var c = BoardView.CenterOf(at);
            var tag = new Label(text) { name = "outcome-tag", pickingMode = PickingMode.Ignore };
            tag.AddToClassList("shadow");
            tag.style.position = Position.Absolute;
            tag.style.width = BoardView.Tile * 1.6f;
            tag.style.left = c.x - BoardView.Tile * 0.8f;
            tag.style.top = c.y - BoardView.Tile * 0.46f; // inside the foe's own tile, along its top edge
            tag.style.unityTextAlign = TextAnchor.MiddleCenter;
            tag.style.fontSize = TypeScale.Base;
            tag.style.color = color;
            Fonts.UseHeavy(tag);
            board.FxLayer.Add(tag);
            outcomeTags.Add(tag);
        }

        /// <summary>GG-T3403: tags each of <paramref name="units"/> whose weakness or resistance to the aimed move is known.</summary>
        private void TagAffinities(AbilityDef a, IEnumerable<Unit> units)
        {
            foreach (var u in units.Where(u => u != null).Distinct())
                if (AffinityNote(a, u) is (string note, Color tone)) FoeTag(u.Pos, note, tone);
        }

        /// <summary>GG-T3403: how <paramref name="a"/>'s element lands on foe <paramref name="u"/> ("Weak ×1.5", "Resists", "Immune"),
        /// once the first kill of its kind has taught it (<see cref="KnowsWeaknesses"/>); null when unknown, plain or no damage.</summary>
        private (string note, Color tone)? AffinityNote(AbilityDef a, Unit u)
        {
            if (u == null || u.IsHero || u.Def == null || !(ElementCounters.DamageOf(a) is DamageType type) || FaceDownFoe(u) || !KnowsWeaknesses(u.Def)) return null;
            float m = ElementCounters.Multiplier(App.Content, u.Def, type);
            if (Mathf.Abs(m - 1f) < 0.001f) return null;
            if (m <= 0f) return (UiText.Get("aim/immune"), Palette.TextDim);
            return m > 1f ? (UiText.Get("aim/weak", ("x", m.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture))), Palette.Good) : (UiText.Get("aim/resists"), Palette.TextDim);
        }

        private void ClearOutcomeTags()
        {
            foreach (var t in outcomeTags) t.RemoveFromHierarchy();
            outcomeTags.Clear();
        }

        // ── Cancelling a drag ───────────────────────────────────────────────────

        /// <summary>A drop off the board, or back on the start tile with nothing shoved, is a cancel: no command, no clock.</summary>
        private bool DropCancels(Vector2 local)
        {
            bool offBoard = local.x < 0 || local.y < 0 || local.x > BoardView.Tile * BattleConfig.Cols || local.y > BoardView.Tile * BattleConfig.Rows;
            var hero = State.UnitById(dragHeroId);
            if (hero == null) return false;
            bool home = dragTile == hero.Pos && (preview == null || ShovePreview.Of(State, dragHeroId, preview).Displaced.Count == 0);
            return offBoard || home;
        }

        /// <summary>The seconds held that travel with a drop. A coached drag (GG-T539) never counts as running the window out:
        /// the player may take their time reading the marks. Untimed (GG-T1978) it is the human drag model's seconds for the
        /// path, kept inside the window so it is never a forced drop.</summary>
        private float HeldSeconds()
        {
            if (Untimed && !simulatingDrag)
            {
                float model = holdElapsed + BattleEngine.DragSeconds(dragPath.Count);
                return holdWindow > 0f ? Mathf.Min(model, holdWindow * 0.99f) : model;
            }
            float held = holdWindow > 0f ? Mathf.Min(holdElapsed, holdWindow) : holdElapsed;
            if ((CoachRail || coachCancelStep) && holdWindow > 0f) held = Mathf.Min(held, holdWindow * 0.9f);
            return held;
        }

        private void CancelDrag()
        {
            if (!dragging) return;
            float held = HeldSeconds();
            // A forced drop still ends the turn (§2.0), except under a coach mark (GG-T539), which never forces one.
            if (BattleEngine.IsTimeUp(State, held) && !CoachRail && !coachCancelStep) { CommitDrag(); return; }
            dragging = false;
            pressing = false;
            board.Lines.ClearLines();
            board.ClearMarks();
            ClearOutcomeTags();
            var v = board.Units[dragHeroId];
            board.Trail.Release(v.Root);
            v.Root.style.scale = new Scale(Vector2.one);
            EndHold();
            board.Place(v, State.UnitById(dragHeroId).Pos);
            dragPath.Clear();
            preview = null;
            App.Audio.Sfx("ui.cancel");
            ShowBanner(UiText.Get("inspect/move-cancelled"));
            SyncAll();
        }
    }
}
