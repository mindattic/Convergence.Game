using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// Hold any icon to read it (GG-T252, POL-D1 recognition over recall): one floating card anchored to the held
    /// element, clamped inside the stage and the safe area, shown while the finger stays down and gone on release.
    /// A press that opened the card never also fires the element's tap.
    /// GG-T450 (owner: "you need the tap-tooltip system so you can read about things you tap once on"): the same card
    /// also opens on a plain tap (<see cref="Tap"/>) wherever the tap doesn't do something else, and stays until the
    /// next press anywhere.
    /// </summary>
    public static class InspectCard
    {
        public const float HoldSeconds = 0.45f;

        private static VisualElement card;
        private static VisualElement shownFor;
        private static EventCallback<PointerUpEvent> globalUp;
        private static EventCallback<PointerDownEvent> globalDown;
        private static VisualElement globalRoot;
        // A tapped term card (GG-T300) closed by the press that re-taps its own word must not reopen on that tap's click.
        private static VisualElement closedFor;
        private static float closedAt;

        public static bool IsOpen => card != null;

        /// <summary>Makes <paramref name="e"/> hold-to-inspect. <paramref name="build"/> fills the card's body and returns
        /// false when there is nothing to show (e.g. an empty slot). <paramref name="tap"/> (GG-T450): a plain tap also
        /// opens it, as a sticky card — only for elements whose tap does nothing else that the card would hide.</summary>
        public static void Attach(VisualElement e, Func<VisualElement, bool> build, bool tap = false)
        {
            bool pressed = false, opened = false, swallowClick = false;
            IVisualElementScheduledItem timer = null;
            e.RegisterCallback<PointerDownEvent>(_ =>
            {
                pressed = true; opened = false;
                timer?.Pause();
                timer = e.schedule.Execute(() =>
                {
                    if (!pressed || e.panel == null) return;
                    opened = Show(e, build);
                }).StartingIn((long)(HoldSeconds * 1000));
            }, TrickleDown.TrickleDown);
            e.RegisterCallback<PointerUpEvent>(ev =>
            {
                pressed = false;
                timer?.Pause();
                if (!opened) return;
                opened = false;
                swallowClick = true;
                e.schedule.Execute(() => swallowClick = false).StartingIn(80);
                Hide();
                // The press read the card; it must not also act (a slot, a button, a menu row).
                if (e.HasPointerCapture(ev.pointerId)) e.ReleasePointer(ev.pointerId);
                ev.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
            e.RegisterCallback<PointerLeaveEvent>(_ => { if (!opened) { pressed = false; timer?.Pause(); } });
            e.RegisterCallback<PointerCancelEvent>(_ => { pressed = false; timer?.Pause(); if (opened) { opened = false; Hide(); } });
            e.RegisterCallback<ClickEvent>(ev =>
            {
                if (!swallowClick) return;
                swallowClick = false;
                ev.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
            if (tap) e.RegisterCallback<ClickEvent>(_ => Tap(e, build));
        }

        /// <summary>
        /// GG-T450: opens <paramref name="anchor"/>'s card on a tap. It stays after release and the next press anywhere
        /// closes it (that press still acts on what it lands on); re-tapping the same thing just closes it.
        /// </summary>
        public static bool Tap(VisualElement anchor, Func<VisualElement, bool> build)
        {
            if (anchor == null || anchor.panel == null) return false;
            if (closedFor == anchor && Time.realtimeSinceStartup - closedAt < HoldSeconds + 0.1f) { closedFor = null; return false; }
            return Show(anchor, build, true);
        }

        private static bool placeBelow;

        /// <summary>GG-T3694: opens the card below <paramref name="anchor"/> and keeps it until <see cref="Hide"/>: no press closes
        /// it, and it never takes one (the board stays pickable). For a tip that lives as long as a mode, such as an armed cast.</summary>
        public static bool Pin(VisualElement anchor, Func<VisualElement, bool> build)
        {
            if (anchor == null || anchor.panel == null) return false;
            return Show(anchor, build, false, true);
        }

        /// <summary>Opens the card at <paramref name="anchor"/> now. Returns false if <paramref name="build"/> had nothing.</summary>
        public static bool Show(VisualElement anchor, Func<VisualElement, bool> build) => Show(anchor, build, false);

        /// <summary><paramref name="sticky"/>: the card stays after release and the next press anywhere closes it (a
        /// tapped glossary term, GG-T300); otherwise it is a hold card, gone on release.</summary>
        private static bool Show(VisualElement anchor, Func<VisualElement, bool> build, bool sticky, bool pinned = false)
        {
            var app = GameApp.I;
            var layer = app?.Overlay;
            if (layer == null || anchor == null) return false;
            HideNow();

            // The kit's window (§2.5 level 4: rail rim, mana top edge).
            var c = Ui.Window(null, null, "inspect-card");
            c.name = "inspect-card";
            c.pickingMode = PickingMode.Ignore;
            c.style.position = Position.Absolute;
            c.style.width = Mathf.Min(GameApp.StageWidth - Space.S32 * 2f, 860f);
            c.style.opacity = 0f;
            c.style.visibility = Visibility.Hidden;
            if (!build(c)) return false;

            layer.Add(c);
            card = c;
            shownFor = anchor;
            placeBelow = pinned;
            c.RegisterCallback<GeometryChangedEvent>(Place);

            // A release anywhere closes it, even if the finger drifted off the held element.
            globalRoot = anchor.panel?.visualTree;
            if (pinned) { }
            else if (globalRoot != null && !sticky)
            {
                globalUp = _ => Hide();
                globalRoot.RegisterCallback(globalUp, TrickleDown.TrickleDown);
            }
            else if (globalRoot != null)
            {
                globalDown = ev => { if (OnCardRow(ev.target as VisualElement)) return; closedFor = shownFor; closedAt = Time.realtimeSinceStartup; Hide(); };
                globalRoot.RegisterCallback(globalDown, TrickleDown.TrickleDown);
            }
            app.Audio?.Sfx("ui.select", 0.5f);
            return true;
        }

        /// <summary>GG-T2626: a press on a row inside the open tapped card (an item's Where to farm entry) is that row's
        /// own tap: the card stays for its click, which closes it as it acts.</summary>
        private static bool OnCardRow(VisualElement t)
        {
            for (var e = t; e != null && card != null; e = e.parent)
            {
                if (e == card) return false;
                if (e.ClassListContains("menu-row") && IsIn(e, card)) return true;
            }
            return false;
        }

        private static bool IsIn(VisualElement e, VisualElement root)
        {
            for (var p = e; p != null; p = p.parent) if (p == root) return true;
            return false;
        }

        private static void Place(GeometryChangedEvent _)
        {
            var c = card;
            if (c == null || shownFor == null || c.parent == null) return;
            c.UnregisterCallback<GeometryChangedEvent>(Place);
            var layer = c.parent;
            var a = layer.WorldToLocal(shownFor.worldBound);
            float w = c.resolvedStyle.width, h = c.resolvedStyle.height;
            var screens = layer.parent?.Q("screens");
            float safeTop = (screens?.resolvedStyle.top ?? 0f) + Space.S16;
            float safeBottom = layer.resolvedStyle.height - (screens?.resolvedStyle.bottom ?? 0f) - Space.S16;
            float left = Mathf.Clamp(a.center.x - w / 2f, Space.S32, Mathf.Max(Space.S32, layer.resolvedStyle.width - Space.S32 - w));
            // Above the finger when it fits (the finger hides what is under it), else below.
            float top = placeBelow ? a.yMax + Space.S16 : a.yMin - h - Space.S16;
            if (top < safeTop) top = a.yMax + Space.S16;
            top = Mathf.Clamp(top, safeTop, Mathf.Max(safeTop, safeBottom - h));
            c.style.left = left;
            c.style.top = top;
            c.style.visibility = Visibility.Visible;
            GameApp.I.StartCoroutine(Appear(c));
        }

        private static IEnumerator Appear(VisualElement c)
        {
            if (Tween.Paused) { c.style.opacity = 1f; c.style.scale = new Scale(Vector2.one); yield break; }
            yield return Tween.Run(Timing.Quick, k =>
            {
                c.style.opacity = k;
                c.style.scale = new Scale(Vector2.one * Mathf.Lerp(0.92f, 1f, k));
            }, Ease.Back);
        }

        public static void Hide()
        {
            var c = card;
            DetachGlobal();
            card = null;
            shownFor = null;
            if (c == null) return;
            if (Tween.Paused || GameApp.I == null) { c.RemoveFromHierarchy(); return; }
            GameApp.I.StartCoroutine(Disappear(c));
        }

        private static void HideNow()
        {
            DetachGlobal();
            card?.RemoveFromHierarchy();
            card = null;
            shownFor = null;
        }

        private static void DetachGlobal()
        {
            if (globalRoot != null && globalUp != null) globalRoot.UnregisterCallback(globalUp, TrickleDown.TrickleDown);
            if (globalRoot != null && globalDown != null) globalRoot.UnregisterCallback(globalDown, TrickleDown.TrickleDown);
            globalRoot = null;
            globalUp = null;
            globalDown = null;
        }

        private static IEnumerator Disappear(VisualElement c)
        {
            float from = c.resolvedStyle.opacity;
            yield return Tween.Run(Timing.Instant, k => c.style.opacity = from * (1f - k));
            c.RemoveFromHierarchy();
        }

        // ─────────────────────────────────────────────────────────────────────────
        // Card bodies
        // ─────────────────────────────────────────────────────────────────────────

        /// <summary>GG-T3227, GG-T3291: a plated foe's walls on one line (it marquees, never wraps): "Plate", then each wall by
        /// its own side with one stud per pip (filled while the pip stands) and "3/5" ("Unyielding" on that wall only), then
        /// the open sides and which way the front faces: "Front 3/5 · Left 2/3 · Back open · front (facing up)". A tap opens
        /// the Plate glossary card with the walls left.</summary>
        public static VisualElement PlateRow(VisualElement parent, Unit u, string classes, Color color)
        {
            var row = Ui.El("row", parent);
            row.name = "plate-row";
            row.style.alignItems = Align.Center;
            row.style.flexWrap = Wrap.NoWrap;
            Word(row, UiText.Get("hud/plate-name"), classes, color, 4);
            var segments = PlateSegments(u);
            bool first = true;
            foreach (var (text, wall) in segments)
            {
                if (!first) Word(row, UiText.Get("hud/plate-sep"), classes, color, 3);
                first = false;
                if (wall != null)
                    for (int i = 0; i < wall.Max; i++) Stud(row, color, i < wall.Pips);
                Word(row, text, classes, color, 2);
            }
            Word(row, UiText.Get("hud/plate-sep"), classes, color, 3);
            Word(row, UiText.Get(u.Facing.Y > 0 ? "hud/side/down" : u.Facing.Y < 0 ? "hud/side/up" : u.Facing.X > 0 ? "hud/side/right" : "hud/side/left"), classes, color, 0);
            string live = UiText.Get("hud/plate-live", ("walls", string.Join(" " + UiText.Get("hud/plate-sep") + " ", segments.ConvertAll(x => x.text))));
            if (u.Walls.Exists(w => w.Standing && w.Unyielding)) live += " " + UiText.Get("hud/plate-live-unyielding");
            Ui.TapTip(row, () => Ui.WithLive(GameApp.I?.Content?.TryTerm("plate"), live), acts: false);
            return row;
        }

        /// <summary>GG-T3291: each standing wall (Front, Right, Back, Left order) as "Front 3/5", then each open side as
        /// "Back open"; the wall rides along so the row can draw its studs.</summary>
        private static List<(string text, ArmorWall wall)> PlateSegments(Unit u)
        {
            var walls = new List<(string, ArmorWall)>();
            var open = new List<(string, ArmorWall)>();
            foreach (PlateSide side in Enum.GetValues(typeof(PlateSide)))
            {
                string name = UiText.Get(side == PlateSide.Front ? "hud/side/front" : side == PlateSide.Back ? "hud/side/back"
                    : side == PlateSide.Left ? "hud/side/flank-left" : "hud/side/flank-right");
                var w = u.Walls.Find(x => x.Side == side && x.Standing);
                if (w == null) open.Add((UiText.Get("hud/plate-open", ("side", name)), null));
                else walls.Add((UiText.Get(w.Unyielding ? "hud/plate-wall-unyielding" : "hud/plate-wall", ("side", name), ("pips", w.Pips), ("max", w.Max)), w));
            }
            walls.AddRange(open);
            return walls;
        }

        private static void Word(VisualElement row, string text, string classes, Color color, float right)
        {
            var l = Ui.Text(text, classes, row);
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.color = color;
            l.style.marginRight = right;
        }

        private static void Stud(VisualElement row, Color color, bool filled)
        {
            var stud = Ui.El(null, row);
            stud.name = "plate-stud";
            stud.style.width = 8;
            stud.style.height = 8;
            stud.style.marginRight = 2;
            stud.style.borderTopLeftRadius = stud.style.borderTopRightRadius = stud.style.borderBottomLeftRadius = stud.style.borderBottomRightRadius = 4;
            stud.style.borderTopWidth = stud.style.borderBottomWidth = stud.style.borderLeftWidth = stud.style.borderRightWidth = 1;
            stud.style.borderTopColor = stud.style.borderBottomColor = stud.style.borderLeftColor = stud.style.borderRightColor = color;
            stud.style.backgroundColor = filled ? color : Color.clear;
            stud.pickingMode = PickingMode.Ignore;
        }

        private static Label Line(VisualElement parent, string text, string classes, Color? color = null)
        {
            var l = Ui.Text(text, classes, parent);
            l.style.whiteSpace = WhiteSpace.Normal;
            if (color.HasValue) l.style.color = Palette.OnWindow(color.Value); // GG-T525: readable on the card's window
            return l;
        }

        private static string Words(string camel) => Regex.Replace(camel ?? "", "(?<=[a-z])(?=[A-Z])", " ").ToLowerInvariant();

        private static VisualElement Header(VisualElement body, Texture2D icon, string name, string sub, Color subColor)
        {
            var row = Ui.El("row", body);
            row.style.alignItems = Align.FlexStart; // GG-T3843
            if (icon != null)
            {
                var ic = Ui.El("menu-icon", row);
                ic.style.width = ic.style.height = Kit.Thumb;
                ic.style.marginRight = Space.S16;
                ic.style.flexShrink = 0;
                ic.style.backgroundImage = new StyleBackground(icon);
            }
            var col = Ui.El("col grow", row);
            col.style.flexShrink = 1;
            Line(col, name, "t-h3 t-heavy");
            if (!string.IsNullOrEmpty(sub)) Line(col, sub, "t-caption", subColor);
            return col;
        }

        /// <summary>An ability, skill or battle item, in the five answers' order (§9.0): what it is (name, kind, its mana meter in
        /// points or <paramref name="state"/>, the slot's live line), what it does (its numbers and effects), how it works (its
        /// trigger and description), how it targets and who it targets. An ability that takes its caster's element (GG-T1134)
        /// reads in <paramref name="wearer"/>'s element when one is given. In a <paramref name="battle"/> played under
        /// ActionEconomy.SharedBar the kind line gives its Momentum price instead of a cooldown or a cast time.</summary>
        public static bool Ability(VisualElement body, AbilityDef a, string note = null, ClassDef wearer = null, string state = null, BattleState battle = null)
        {
            if (a == null) return false;
            a = a.ForCaster(wearer);
            var itemTex = a.Id != null && a.Id.StartsWith("item:") ? Art.ItemIcon(a.Id.Substring(5)) : null;
            bool abilityCurrency = battle != null && TurnRules.UsesAbilityCurrency(battle) && a.Kind != AbilityKind.Passive && a.Kind != AbilityKind.Reactive;
            string kind = abilityCurrency && a.SpendsTurn ? UiText.Get("inspect/kind/skill-spends-turn")
                : abilityCurrency ? UiText.Get(a.Kind == AbilityKind.Item ? "inspect/kind/item-momentum" : a.Kind == AbilityKind.Skill ? "inspect/kind/skill-momentum" : "inspect/kind/spell-momentum",
                    ("n", TurnRules.AbilityCurrencyPrice(battle, a)))
                : a.Kind == AbilityKind.Item ? UiText.Get("inspect/kind/item")
                : a.Kind == AbilityKind.Passive ? UiText.Get("inspect/kind/passive")
                : a.Kind == AbilityKind.Reactive ? UiText.Get("inspect/kind/reactive")
                : a.Kind == AbilityKind.Skill ? (a.CooldownTurns > 0 ? UiText.Get("inspect/kind/skill-recharge", ("n", a.CooldownTurns)) : UiText.Get("inspect/kind/skill-free"))
                : a.CastTime > 0 ? UiText.Get("inspect/kind/spell-charge", ("s", a.CastTime.ToString("0.#", CultureInfo.InvariantCulture))) : UiText.Get("inspect/kind/spell-instant");
            var head = Header(body, itemTex ?? Art.AbilityIcon(a), a.Name, kind, Palette.Gold);
            // Mana in points (§3.1.0): the live meter when the slot gives one, else how many points fill it.
            string meter = !string.IsNullOrEmpty(state) ? state
                : BattleConfig.AbilityCurrencyEnabled && a.Cost > 0 && a.Kind == AbilityKind.Spell ? UiText.Get("mana/from-bar", ("mana", AbilityCurrencyText.Points(a.Cost * BattleConfig.AbilityCurrencyPointsPerCost))) : null;
            if (meter != null) { var m = Line(head, meter, "t-caption", a.Kind == AbilityKind.Spell ? Palette.Mana : Palette.Gold); m.name = "ability-state"; }

            var does = new List<string>();
            if (a.BaseDamage > 0)
            {
                string dmg = Palette.Tag(UiText.Get("inspect/does/damage-amount", ("n", a.BaseDamage), ("type", a.DamageType)), Palette.ElementText(a.DamageType));
                does.Add(a.Kind == AbilityKind.Item ? UiText.Get("inspect/does/damage", ("damage", dmg))
                    : UiText.Get("inspect/does/damage-stat", ("damage", dmg), ("stat", Convergence.Core.Rules.Formulas.PowerStatId(a)))); // GG-T2968: its Skill Hex wedge's stat
            }
            if (a.BaseHeal > 0) does.Add(UiText.Get(a.Revives ? "inspect/does/revives" : "inspect/does/heals", ("n", a.BaseHeal)));
            if (a.HealMaxLifeShare > 0f) does.Add(UiText.Get("inspect/does/heals-share", ("pct", Convergence.Core.Rules.RulesText.Pct(a.HealMaxLifeShare))));
            if (!string.IsNullOrEmpty(a.ApplyBuff) && GameApp.I?.Content?.TryBuff(a.ApplyBuff) is BuffDef bd)
                does.Add(a.ApplyBuffChance < 1f ? UiText.Get("inspect/does/may-apply", ("pct", Mathf.RoundToInt(a.ApplyBuffChance * 100)), ("status", TermOf(bd.Name)), ("does", KeywordText.Buff(GameApp.I.Content, bd)))
                    : UiText.Get("inspect/does/applies", ("status", TermOf(bd.Name)), ("does", KeywordText.Buff(GameApp.I.Content, bd))));
            if (a.Knockback > 0) does.Add(UiText.Get("inspect/does/knockback", ("n", a.Knockback)));
            if (a.Pull > 0) does.Add(UiText.Get("inspect/does/pull", ("n", a.Pull)));
            if (a.SwapsPlaces) does.Add(UiText.Get("inspect/does/swap"));
            if (a.StepBack > 0) does.Add(UiText.Get("inspect/does/step-back", ("n", a.StepBack)));
            if (a.HastenU > 0)
            {
                int pts = Math.Max(1, (int)Math.Round(a.HastenU / BattleConfig.HastenUPerTempo));
                int turns = a.TempoTurns > 0 ? a.TempoTurns : BattleConfig.DefaultTempoTurns;
                does.Add(UiText.Get("inspect/does/tempo", ("n", pts), ("turns", turns)));
            }
            if (a.Pushback > 0) does.Add(UiText.Get("inspect/does/pushback", ("secs", FormattableString.Invariant($"{a.Pushback:0.##}"))));
            if (a.RemovesDebuffs) does.Add(UiText.Get("inspect/does/cleanse"));
            if (a.Vaults) does.Add(UiText.Get("inspect/does/vault")); // GG-T868
            if (a.RedirectsDebuffs) does.Add(UiText.Get("inspect/does/redirect")); // GG-T887
            if (a.Afterimage > 0) does.Add(UiText.Get("inspect/does/afterimage", ("n", a.Afterimage))); // GG-T867
            if (a.GroundsFliers) does.Add(UiText.Get("inspect/does/grounds-fliers")); // GG-T3526
            if (a.RestTurns > 0) does.Add(UiText.Get("inspect/does/rests")); // GG-T3723
            if (a.StealsBoon) does.Add(UiText.Get("inspect/does/steal-boon")); // GG-T866
            if (a.GrantsAbilityCurrency100s > 0) does.Add(UiText.Get("mana/fills", ("n", a.GrantsAbilityCurrency100s * BattleConfig.AbilityCurrencyPointsPerCost)));
            Bullets(body, does);

            // A Passive/Reactive works by its trigger, generated from the data (GG-T296, §4.1). A description that only restates
            // the numbers above ("18 Fire dmg + burning") adds nothing and is left out.
            if (a.Trigger != null) Bullets(body, new List<string> { Convergence.Core.Rules.TriggerText.Describe(GameApp.I?.Content, a) });
            if (!string.IsNullOrEmpty(a.Description) && !StatSummary.IsMatch(a.Description))
            {
                var d = GlossaryText.Create(a.Description, "t-body", body, false);
                d.style.marginTop = Space.S16;
            }

            if (a.Trigger == null)
                Bullets(body, new List<string>
                {
                    UiText.Get("inspect/how-it-targets") + Convergence.Core.Rules.TargetText.How(GameApp.I?.Content, a),
                    UiText.Get("inspect/who-it-targets") + Convergence.Core.Rules.TargetText.Who(GameApp.I?.Content, a),
                });
            if (!string.IsNullOrEmpty(note)) { var n = Line(body, note, "t-caption", Palette.TextDim); n.style.marginTop = Space.S8; }
            return true;
        }

        /// <summary>A content description that is only a stat tag, "18 Fire dmg + burning": the card's own lines already say it.</summary>
        private static readonly Regex StatSummary = new Regex(@"^\d+ \w+ dmg( \+ [\w ]+)?\.?$", RegexOptions.IgnoreCase);

        private static void Bullets(VisualElement body, List<string> lines)
        {
            if (lines.Count == 0) return;
            var box = Ui.El("col", body);
            box.style.marginTop = Space.S16;
            foreach (var f in lines) GlossaryText.Create("• " + f, "t-caption", box, false);
        }

        /// <summary>A region rule's queued event (GG-T359): the rule's name and description and when/where it lands.</summary>
        /// <summary>A HUD widget explained (GG-T405, the mana pool): a header, a paragraph, then a bulleted list.</summary>
        public static bool Explain(VisualElement body, Texture2D icon, string name, string sub, Color color, string description, IEnumerable<string> bullets, string note = null)
        {
            var head = Header(body, icon, name, sub, color);
            head.parent.style.marginBottom = Space.S8;
            if (!string.IsNullOrEmpty(description)) Line(body, description, "t-body");
            foreach (var b in bullets) { var l = Line(body, "• " + b, "t-caption"); l.style.marginTop = Space.S4; }
            if (!string.IsNullOrEmpty(note)) { var n = Line(body, note, "t-caption", Palette.TextDim); n.style.marginTop = Space.S8; }
            return true;
        }

        public static bool Hazard(VisualElement body, string name, string description, string note, Color color)
        {
            var head = Header(body, null, name, "Hazard", color);
            head.parent.style.marginBottom = Space.S8;
            if (!string.IsNullOrEmpty(description)) Line(body, description, "t-body");
            if (!string.IsNullOrEmpty(note)) { var n = Line(body, note, "t-caption", Palette.TextDim); n.style.marginTop = Space.S8; }
            return true;
        }

        /// <summary>A buff or debuff: what it does, from its own numbers, and how long it has left.</summary>
        public static bool Buff(VisualElement body, BuffDef d, int remaining = -1)
        {
            if (d == null) return false;
            var row = Ui.El("row", body);
            row.style.alignItems = Align.Center;
            var col = Palette.Hex(d.Color, d.Kind == BuffKind.Buff ? Palette.Mana : Palette.Vfx.Debuff);
            var pip = Ui.NoTip(Ui.StatusPip(d.Id, string.IsNullOrEmpty(d.Letter) ? d.Name.Substring(0, 1) : d.Letter, col, 72, row),
                "the card's own header: the name, kind and effect lines beside and under it explain it (GG-T2789)");
            pip.style.marginRight = Space.S16;
            var c = Ui.El("col grow", row);
            Line(c, d.Name, "t-h3 t-heavy");
            Line(c, UiText.Get(d.Kind == BuffKind.Buff ? "inspect/status/buff" : "inspect/status/debuff"), "t-caption", d.Kind == BuffKind.Buff ? Palette.Good : Palette.Bad);
            var what = Line(body, Capital(KeywordText.Buff(GameApp.I.Content, d)), "t-body");
            what.style.marginTop = Space.S16;
            bool turns = d.Unit == Convergence.Core.Content.DurationUnit.Turns;
            if (d.Lasts) return true; // GG-T3239: no turns to count, the effect line says how it ends
            Line(body, remaining >= 0 ? UiText.Get(turns ? "inspect/status/left-turns" : "inspect/status/left-secs", ("n", remaining))
                : UiText.Get(turns ? "inspect/status/lasts-turns" : "inspect/status/lasts-secs", ("n", d.Duration)), "t-caption", Palette.TextDim);
            return true;
        }

        /// <summary>A unit on the board: level, HP, what it's about to do (a charging foe's whole spell) and its statuses.
        /// <paramref name="knowledge"/> is the <see cref="BestiaryKnowledge"/> tier (§25.11, GG-T290): HP and stats from
        /// Stats, Speed alone from Speed, elements from Elements, its brain and abilities from Abilities.</summary>
        /// <remarks>GG-T3504: <paramref name="elements"/>, when given, says whether the element row shows (the Info modal passes
        /// false and draws its own Elements section); a foe always has one, "?" until its elements are known (GG-T3745).</remarks>
        public static bool Unit(VisualElement body, BattleState s, Unit u, int knowledge, bool? elements = null)
        {
            bool reveal = knowledge >= BestiaryKnowledge.Stats;
            if (u == null) return false;
            var head = Header(body, null, UiText.Get("inspect/unit-title", ("name", u.Name), ("level", u.Level)), u.Wanderer && u.IsHero ? UiText.Get("inspect/side/wanderer", ("role", u.Def.Role)) : u.IsIndependent ? UiText.Get(u.Domesticated ? "inspect/side/tamed-ally" : "inspect/side/tamed") : u.IsHero ? u.Def.Role : UiText.Get(u.IsNeutral ? "inspect/side/neutral" : "inspect/side/enemy"),
                // GG-T525: the team colour as text, lifted to 4.5:1 on the window (enemy red was 2.1:1, hero blue 3.5:1).
                Palette.OnWindow(u.Wanderer && u.IsHero ? Palette.Wanderer : u.IsIndependent ? Palette.Tamed : u.IsHero ? Palette.Hero : u.IsNeutral ? Palette.Neutral : Palette.Enemy));
            if (u.CustomName != null) Ui.Marquee(head.Q<Label>(), grow: false); // GG-T3755: a player's own name stays on one line
            if ((u.CustomName ?? u.CustomTitle) != null && GameApp.I?.Content is ContentDb names)
            {
                var began = Line(head, UiText.Get("heroname/tip", ("name", HeroNames.Full(names, u.Def.Id, u.CustomName, u.CustomTitle)), ("began", HeroNames.Began(names, u.Def.Id))), "t-caption", Palette.TextDim);
                began.name = "inspect-began";
                Ui.Marquee(began, grow: false);
            }
            if (u.IsBountyTarget)
            {
                // §22.4, GG-T431: the marked target says so, and where its reward waits.
                var row = Ui.El("row", head);
                row.name = "inspect-bounty";
                row.style.alignItems = Align.Center;
                var skull = BountySkull.Make(Size.Pip, row);
                skull.style.marginRight = Space.S8;
                Line(row, UiText.Get("inspect/bounty", ("kind", u.Def.Name)), "t-caption", Palette.Bad).style.flexShrink = 1;
            }
            Line(head, reveal ? UiText.Get("inspect/hp", ("hp", u.Hp), ("max", u.MaxHp)) : UiText.Get("inspect/hp-unknown"), "t-caption");
            if (reveal) Line(head, $"{Ui.StatLine(u.Effective)} · EVA {Convergence.Core.Rules.Formulas.Evasion(u):0}%", "t-caption", Palette.TextDim); // GG-T297
            else if (knowledge >= BestiaryKnowledge.Speed) Line(head, $"SPD {u.Effective.Speed:0}", "t-caption", Palette.TextDim);
            if (elements ?? !u.IsHero) Ui.ElementChips(u.Def, head, knowledge >= BestiaryKnowledge.Elements || u.Def.RevealResistances);
            // What it brings as a supporter (GG-T298, §1.2.3): every hero; a foe once its abilities are known.
            if (u.IsHero || knowledge >= BestiaryKnowledge.Abilities)
            {
                // GG-T307: every foe has its own named support, read at the Bestiary's abilities tier (10 defeats).
                var sup = GlossaryText.Create(SupportText.Describe(GameApp.I?.Content, PincerDetector.SupportOf(u), named: !u.IsHero), "t-caption", body, false);
                sup.name = "inspect-support";
                sup.style.marginTop = Space.S8;
                // GG-T3266: what the hero lends as a supporter, one chip per passive, each with its tap-tip.
                if (u.IsHero) PassiveChips.Row(GameApp.I?.Content, u.Def, body, "inspect-passives");
            }
            if (u.Wanderer && u.IsHero) TrustSection(body, u); // GG-T342: its trust gauge
            else if (u.IsIndependent) TameSection(body, u); // GG-T303: who it is now, and its bond
            if (!u.IsHero && !u.IsNeutral)
            {
                var cast = s.CastEntryOf(u.Id);
                int n = BattleEngine.ActionsUntilTurn(s, u.Id);
                var when = Line(body, UiText.Get(cast != null ? "inspect/acts/charging" : n < 0 ? "inspect/acts/frozen" : n == 0 ? "inspect/acts/next" : n == 1 ? "inspect/acts/in-one" : "inspect/acts/in", ("n", n)), "t-body", Palette.Warn);
                when.style.marginTop = Space.S16;
                if (cast != null && GameApp.I?.Content?.TryAbility(cast.AbilityId) is AbilityDef ca)
                {
                    var box = Ui.El("col", body);
                    box.style.marginTop = Space.S8;
                    box.style.paddingLeft = Space.S16;
                    box.style.borderLeftWidth = 4;
                    box.style.borderLeftColor = Palette.Warn;
                    Ability(box, ca);
                }
                if (knowledge >= BestiaryKnowledge.Abilities)
                {
                    var mind = Line(body, $"{EnemyPlanner.DescribeBrain(GameApp.I.Content, u.Def.Brain)} · {EnemyPlanner.Describe(GameApp.I.Content, EnemyPlanner.TargetingOf(u)).ToLowerInvariant()}", "t-caption", Palette.TextDim);
                    mind.style.marginTop = Space.S8;
                }
                if (u.HasPlate) PlateRow(body, u, "t-caption", Palette.OnWindow(Palette.Info));
            }
            // GG-T892 (§1.1.3, §14.2): the Heavy keyword and its counters; while it floats, that it can be moved after all.
            bool weighty = u.Def != null && (u.Def.Heavy || u.IsRaging) || u.HasHeavyBuff;
            if (weighty && !u.IsCorpse && !u.IsMultiTile)
            {
                var hv = GlossaryText.Create(u.IsFloating ? KeywordText.HeavyFloatingLine(GameApp.I.Content) : KeywordText.HeavyLine(GameApp.I.Content), "t-caption", body, false);
                hv.name = "inspect-heavy";
                hv.style.marginTop = Space.S8;
            }
            // GG-T3547: an Agile foe (ClassDef.AgileTag, GG-T3272) dodges pincer, supporter and extra blows; Cheer! is its counter.
            if (!u.IsHero && u.Def != null && u.Def.HasTag(ClassDef.AgileTag) && !u.IsCorpse)
            {
                var ag = GlossaryText.Create(KeywordText.AgileLine(GameApp.I.Content), "t-caption", body, false);
                ag.name = "inspect-agile";
                ag.style.marginTop = Space.S8;
            }
            foreach (var b in u.Buffs)
            {
                var r = Ui.El("row", body);
                r.style.marginTop = Space.S8;
                var col = Palette.Hex(b.Def.Color, b.Def.Kind == BuffKind.Buff ? Palette.Mana : Palette.Vfx.Debuff);
                var pip = Ui.NoTip(Ui.StatusPip(b.Def.Id, string.IsNullOrEmpty(b.Def.Letter) ? b.Def.Name.Substring(0, 1) : b.Def.Letter, col, 40, r),
                    "the line beside it names the status as a glossary term and says what it does (GG-T2789)");
                pip.style.marginRight = Space.S8;
                var t = GlossaryText.Create(b.Def.EndsOnAction || b.Def.Lasts ? UiText.Get("inspect/status/row", ("status", TermOf(b.Def.Name)), ("does", KeywordText.Buff(GameApp.I.Content, b.Def)))
                    : UiText.Get("inspect/status/row-left", ("status", TermOf(b.Def.Name)), ("does", KeywordText.Buff(GameApp.I.Content, b.Def)), ("n", b.Remaining)), "t-caption", r, false);
                t.style.flexShrink = 1;
            }
            return true;
        }

        /// <summary>A tamed monster's bond meter (GG-T303): bond so far out of what it needs, the turns its tame has left,
        /// and what a full bond means. A domesticated monster just says it is the party's for good.</summary>
        /// <summary>The sentence with its first letter upper case.</summary>
        private static string Capital(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        private static void TameSection(VisualElement body, Unit u)
        {
            var box = Ui.El("col", body);
            box.name = "inspect-bond";
            box.style.marginTop = Space.S16;
            if (u.Domesticated)
            {
                GlossaryText.Create(UiText.Get("inspect/tamed-for-good"), "t-caption", box, false);
                return;
            }
            var row = Ui.El("row", box);
            row.style.alignItems = Align.Center;
            var label = Line(row, UiText.Get("inspect/bond", ("n", u.Bond), ("max", u.BondNeeded)), "t-body", Palette.Tamed);
            label.style.marginRight = Space.S16;
            var g = Ui.NoTip(Ui.Gauge(u.BondNeeded <= 0 ? 0f : Mathf.Clamp01(u.Bond / (float)u.BondNeeded), row, 220),
                "inside the card already: the Bond label and the note under it explain the gauge (GG-T2789)");
            g.name = "inspect-bond-gauge";
            string note = u.Bonded ? UiText.Get("inspect/bond-full") : UiText.Get("inspect/bond-filling", ("n", u.TameTurnsLeft));
            var t = GlossaryText.Create(note, "t-caption", box, false);
            t.style.marginTop = Space.S8;
        }

        /// <summary>A wanderer's trust meter (GG-T342): trust so far out of the full gauge, and how to earn it.</summary>
        private static void TrustSection(VisualElement body, Unit u)
        {
            var box = Ui.El("col", body);
            box.name = "inspect-trust";
            box.style.marginTop = Space.S16;
            var row = Ui.El("row", box);
            row.style.alignItems = Align.Center;
            var label = Line(row, UiText.Get("inspect/trust", ("n", u.Trust), ("max", u.TrustNeeded)), "t-body", Palette.Wanderer);
            label.style.marginRight = Space.S16;
            var g = Ui.NoTip(Ui.Gauge(u.TrustNeeded <= 0 ? 0f : Mathf.Clamp01(u.Trust / (float)u.TrustNeeded), row, 220),
                "inside the card already: the Trust label and the note under it explain the gauge (GG-T2789)");
            g.name = "inspect-trust-gauge";
            string note = u.TrustFull ? UiText.Get("inspect/trust-full")
                : UiText.Get("inspect/trust-filling", ("pincer", Convergence.Core.Battle.BattleConfig.TrustPerPincer), ("heal", Convergence.Core.Battle.BattleConfig.TrustPerHeal));
            var t = GlossaryText.Create(note, "t-caption", box, false);
            t.style.marginTop = Space.S8;
        }

        /// <summary>"[name]" when the glossary knows the name (a status), so it reads as a term; else the bare name.</summary>
        private static string TermOf(string name) => GameApp.I?.Content?.TryTerm(name) != null ? $"[{name}]" : name;

        /// <summary>A tapped glossary term (GG-T300): the same card, opened by a tap, closed by the next press anywhere.</summary>
        public static void ShowTerm(VisualElement anchor, GlossaryEntry e)
        {
            if (e == null) return;
            Tap(anchor, b => Term(b, e));
        }

        /// <summary>GG-T3266 (epic GG-T3238 decision 16): a supporter passive's card, opened by its chip's tap-tip: the name,
        /// the glossary's [Reactive] headword (GG-T3860: a supporter's or pincer's effect answers something, so it is a Reactive) as its kind, the rule sentence (<see cref="PassiveText.Describe"/>) and what it
        /// counters (<c>ui:passive/&lt;id&gt;/tip</c>). All words from Prose.</summary>
        public static bool Passive(VisualElement body, PassiveDef p)
        {
            if (p == null) return false;
            var db = GameApp.I?.Content;
            var head = Header(body, null, PassiveText.Name(db, p.Id), db?.TryTerm("reactive")?.Term, Palette.Term);
            head.parent.style.marginBottom = Space.S8;
            GlossaryText.Create(PassiveText.Describe(db, p), "t-body", body, false).name = "passive-rule";
            var tip = Line(body, PassiveText.Tip(db, p.Id), "t-caption", Palette.TextDim);
            tip.name = "passive-tip";
            tip.style.marginTop = Space.S8;
            return true;
        }

        /// <summary>The term card: headword, what kind of word it is, its definition and, for a link, the live numbers.</summary>
        public static bool Term(VisualElement body, GlossaryEntry e)
        {
            if (e == null) return false;
            var db = GameApp.I?.Content;
            var buff = e.LinkKind == GlossaryLinkKind.Buff ? db?.TryBuff(e.LinkId) : null;
            string kind = buff != null ? (buff.Kind == BuffKind.Buff ? "Buff" : "Debuff")
                : e.LinkKind == GlossaryLinkKind.Stat ? "Stat"
                : e.LinkKind == GlossaryLinkKind.Ability ? "Ability"
                : Array.Exists(Glossary.ChanceBands, c => string.Equals(c.Word, e.Id, StringComparison.OrdinalIgnoreCase)) ? "Chance"
                : "Keyword";
            var head = Header(body, null, e.Term, kind, buff == null ? Palette.Term : buff.Kind == BuffKind.Buff ? Palette.Good : Palette.Bad);
            head.parent.style.marginBottom = Space.S8;
            GlossaryText.Create(e.Text, "t-body", body, false);
            if (buff != null)
            {
                var n = Line(body, UiText.Get(buff.Unit == Convergence.Core.Content.DurationUnit.Turns ? "inspect/status/does-lasts-turns" : "inspect/status/does-lasts-secs",
                    ("does", Capital(KeywordText.Buff(GameApp.I.Content, buff))), ("n", buff.Duration)), "t-caption", Palette.TextDim);
                n.style.marginTop = Space.S8;
            }
            else if (e.LinkKind == GlossaryLinkKind.Ability && db?.TryAbility(e.LinkId) is AbilityDef la)
            {
                var n = Line(body, $"{la.Name}{(la.CastTime > 0 ? FormattableString.Invariant($" · charges {la.CastTime:0.#}s") : "")}", "t-caption", Palette.TextDim);
                n.style.marginTop = Space.S8;
            }
            return true;
        }

        /// <summary>Equipment or any inventory item: rarity, slot and what it says about itself.</summary>
        public static bool Item(VisualElement body, ItemDef it)
        {
            if (it == null) return false;
            var head = Header(body, Art.ItemIcon(it.Id), it.Name, $"{it.Rarity} {Words(it.Type.ToString())}", Palette.Gold);
            head.Q<Label>()?.AddToClassList(Ui.RarityClass(it.Rarity));
            if (!string.IsNullOrEmpty(it.Description)) { var d = GlossaryText.Create(it.Description, "t-body", body, false); d.style.marginTop = Space.S16; }
            ItemUi.WhereToFarm(body, it, GameApp.I?.Content); // GG-T2626
            return true;
        }
    }
}
