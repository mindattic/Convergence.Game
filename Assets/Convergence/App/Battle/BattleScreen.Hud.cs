using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Bot;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using MindAttic.Media.Capture;
using MindAttic.Media.Capture.Unity;
using MindAttic.Telemetry;
using MindAttic.Telemetry.Unity;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    public sealed partial class BattleScreen
    {
        public override bool RebuildOnResize => false; // ApplyStageLayout re-lays the HUD out in place

        // Layout (design pixels). Vertical positions are fixed from the top; horizontal ones follow the live stage
        // width (bible §26.3) so a wider phone centres the board and stretches the timeline instead of leaving a gap.
        // §9.0 (GG-T1822; GG-T3500, owner 2026-12-19): fixed rows, top to bottom, a gutter apart and nothing stacked between them:
        // 1 the top bar (pause left, gold right), 2 the announcement row, 3 the board, 4 the magnifier row (right-aligned),
        // 5 the party mana strip over the action row, 6 the timeline, 7 the description panel, which stretches to the safe
        // bottom and so alone absorbs a taller stage (§26.3). The board's 180-px tiles never shrink: sliding is the game.
        private static float BoardTop => BannerTop + BannerViewportHeight + Space.S8;
        private static float BoardLeft => (GameApp.StageWidth - BoardView.Tile * BattleConfig.Cols) / 2f;
        // The timeline's geometry lives with it in BattleScreen.Timeline.cs (GG-T287).

        /// <summary>The description panel's page (§9.0): the selected unit, its skills and the ability/confirm card draw here
        /// (a ScrollView, so Add/Clear reach its content).</summary>
        private VisualElement panel;
        /// <summary>Where the announcement overlay sits (§9.0, GG-T1824): GG-T3500 gives it its own row between the top bar and
        /// the board, an empty anchor the billboard reads its place from, so a line no longer covers the board's top row; it
        /// takes no input.</summary>
        private VisualElement bannerViewport;
        // Row heights (§9.0, GG-T1894): the top bar hugs the safe top and every gap between rows is tightened, so the description
        // panel gets the height back (the board keeps its 180-px tiles). GG-T1921: the action row's buttons are one tap
        // target tall, so the description panel takes the rest.
        private const float TopBarTop = Space.S8;
        /// <summary>GG-T2158: the action row is one live tap target tall (<see cref="Kit.Row"/>, 48 dp / 44 pt on this screen); the
        /// description panel, which stretches to the bottom, gives the height. The board's tiles do not change.</summary>
        private static float BarHeight => Kit.Row;
        /// <summary>GG-T2402 (owner): the top bar is one header row (R1) whose three boxes, the hamburger, the stage line and the
        /// gold, are exactly this tall and share one vertical centre: one live tap target (<see cref="Kit.Row"/>, the hamburger's
        /// own height), or the title line (the type size, which grows on a narrow phone, GG-T2114) over the boss gauge (boss waves,
        /// GG-T1952) if that is ever taller. The GG-T1943 turn strip under it is gone. The board and the rows under it move down by
        /// what it grows; the description panel, which stretches to the bottom, gives the height.</summary>
        private static float TopBarHeight => Mathf.Max(Kit.Row, Mathf.Ceil(TitleLineHeight + Size.Bar + Space.S4 + Space.S4 + Space.S8 + Space.S8));
        /// <summary>GG-T2166: one title line as the text actually lays out (the type size plus its glyph padding, not 1.25x), so the
        /// boss name and its HP bar each own a band and the board's top edge never lands on the title.</summary>
        private static float TitleLineHeight => TypeScale.Base * 1.6f;
        /// <summary>Row 2 (GG-T3500): the announcement row, a gutter under the top bar.</summary>
        private static float BannerTop => TopBarTop + TopBarHeight + Space.S8;
        /// <summary>One announcement line's height; the billboard stacks up to <see cref="BillboardMaxLines"/> of them.</summary>
        private const float BannerViewportHeight = Size.Target - Space.S24;
        private static float BoardBottom => BoardTop + BoardView.Tile * BattleConfig.Rows;
        /// <summary>Row 4 (GG-T3500): the magnifier row, a gutter under the board, one tap target tall; its host is right-aligned
        /// and empty until GG-T3503 puts the magnifier in it.</summary>
        private static float MagnifierRowTop => BoardBottom + Space.S8;
        private static float MagnifierRowHeight => Kit.Row;
        /// <summary>Row 5 (GG-T1921, GG-T3500): the thin party mana strip, a gutter under the magnifier row, then the action row a
        /// gutter under it, both across the HUD column.</summary>
        private static float AbilityCurrencyStripTop => MagnifierRowTop + MagnifierRowHeight + Space.S8;
        private const float AbilityCurrencyStripHeight = Size.Bar;
        private static float BarTop => AbilityCurrencyStripTop + AbilityCurrencyStripHeight + Space.S8;
        private static float BarBottom => BarTop + BarHeight;
        // GG-T706 (owner 2026-11-23): the ability bar is always a row under the board. GG-T523's side columns beside the
        // board on a 2:3 / 3:4 stage are gone: those shapes are now letterboxed at 9:16 (bible §26.3), so no stage is wide
        // enough for them. Row 6, the timeline, sits a gutter under the action row (BattleScreen.Timeline.cs).
        /// <summary>Row 7: the description panel starts 16 px under the timeline frame (GG-T1894, GG-T3500); the frame keeps its
        /// own gap-hint line, so the panel never covers it.</summary>
        private static float DescriptionTop => TimelineBottom + Space.S16;
        /// <summary>GG-T3837: the panel's height in its own row. The rows above it are fixed, so on a 19.5:9 phone almost nothing is
        /// left; under <see cref="DescriptionShallow"/> its buttons would not fit.</summary>
        private static float DescriptionHeight => DescriptionBottom - DescriptionTop;
        /// <summary>The panel's bottom edge: the screen is the stage less the notch and home-bar insets.</summary>
        private static float DescriptionBottom => GameApp.StageHeight - GameApp.SafeTop - GameApp.SafeBottom - Space.S16;
        private static bool DescriptionShallow => DescriptionHeight < 2f * Kit.Row + Space.S32;
        /// <summary>GG-T3837: what the player is choosing right now needs its buttons. A shallow panel rises to show them: over the
        /// timeline while aiming (the action row stays free to switch moves), and over the action row too for the confirm card.
        /// It never covers the board.</summary>
        private float DescriptionTopNow =>
            !DescriptionShallow || examining ? DescriptionTop
            : TargetingSlot >= 0 ? (PendingTarget.HasValue ? AbilityCurrencyStripTop : BarBottom + Space.S8)
            : TapMoving ? AbilityCurrencyStripTop
            : DescriptionTop;

        /// <summary>GG-T3837: places the description panel for what is being chosen, and hides it when its row is only a sliver.</summary>
        private void LayoutDescription()
        {
            if (!(Root?.Q("description-panel") is VisualElement desc)) return;
            float top = DescriptionTopNow;
            desc.style.top = top;
            desc.style.display = DescriptionBottom - top < Kit.Row ? DisplayStyle.None : DisplayStyle.Flex;
        }
        private Label waveLabel, coinLabel, timerLabel;
        private VisualElement bossBox, bossHpFill;
        private Label stageName, bossName;
        /// <summary>GG-T1951: the stage name and the goal take turns on the stage-name line, this long each.</summary>
        private const int StageLineSwapMs = 4000;
        private bool stageLineShowsGoal;
        private int bossBarId = -1;
        private float bossBarFraction = -1f;

        private VisualElement shake;
        private VisualElement boardHost;
        /// <summary>Stage-sized layers inside the board: the cut-in cards, over board.Lines and under the text, and the veil
        /// that dims the board behind them, under board.Lines (GG-T128, GG-T3802).</summary>
        private VisualElement cutInLayer, cutInVeilLayer;

        // ─────────────────────────────────────────────────────────────────────────
        // HUD construction
        // ─────────────────────────────────────────────────────────────────────────

        private VisualElement menuHit;

        private void BuildTopBar(VisualElement root)
        {
            var bar = Ui.El("row", root);
            bar.style.position = Position.Absolute;
            bar.style.left = Fit.Edge; bar.style.right = Fit.Edge; bar.style.top = TopBarTop; bar.style.height = TopBarHeight;
            bar.style.alignItems = Align.Center;
            // GG-T2158: the pause button's hit area is a full tap target; a tap on the margin around the icon opens the menu too.
            // GG-T2402: the button is the bar's height, so it, the stage line and the gold line up edge for edge.
            menuHit = Ui.El("col center", bar);
            menuHit.name = "menu-hit";
            menuHit.style.width = menuHit.style.height = TopBarHeight;
            menuHit.RegisterCallback<ClickEvent>(e => { if (e.target == menuHit) OpenMenu(); });
            RowIcon.HamburgerButton(OpenMenu, menuHit).style.height = TopBarHeight; // GG-T754: icon-only pause
            // §9.0 row 1: the stage name and "Wave n/m" small on one line between the hamburger and the gold; the name
            // shrinks to the floor, then scrolls (GG-T1143), the wave never does. GG-T2402: the line is drawn at full text colour,
            // and the GG-T1943 turn strip under it is gone (owner: greyed-out heroes and the timeline's YOU slot already say it).
            var col = Ui.El("col grow", bar);
            col.name = "stage-line";
            col.style.alignItems = Align.Stretch; col.style.justifyContent = Justify.Center;
            col.style.minWidth = Space.S0; col.style.flexShrink = 1;
            col.style.marginLeft = col.style.marginRight = Space.S16;
            HeaderBox(col);
            var mid = Ui.El("row", col);
            mid.style.alignItems = Align.Center; mid.style.justifyContent = Justify.Center;
            mid.style.minWidth = Space.S0;
            stageName = Ui.Marquee(Ui.Text(State.Stage.Name, "small shadow", mid), grow: false);
            stageName.style.color = Palette.Text;
            stageName.style.flexShrink = 1; stageName.style.minWidth = Space.S0; stageName.style.unityTextAlign = TextAnchor.MiddleCenter;
            // GG-T1951 (§9.0): a stage's own goal (what ends a scripted fight, or the Crucible's) takes turns with the stage name
            // on the same line, so it costs the bar no third line. A plain swap, nothing slides. GG-T2402 (owner): the default
            // goal, "Defeat every foe", is every fight's goal, so it is never shown.
            stageLineShowsGoal = false;
            if (HasOwnGoal) stageName.schedule.Execute(SwapStageLine).Every(StageLineSwapMs).StartingIn(StageLineSwapMs);
            var sep = Ui.Text("·", "small shadow", mid);
            sep.style.flexShrink = 0; sep.style.marginLeft = sep.style.marginRight = Space.S8;
            sep.style.color = Palette.Text;
            // Full-colour, not .dim: the LivingBackdrop's drifting shards pass behind the top bar, and dim grey "1/5"
            // vanished against a pale shard so the label read as just "Wave" (GG-T666).
            waveLabel = Ui.Text("", "small shadow", mid);
            waveLabel.style.flexShrink = 0;
            waveLabel.style.color = Palette.Text;
            // GG-T1952 (§9.0): during a boss wave the stage name gives way to the boss's name over a thin HP bar, so the boss
            // costs no row of its own.
            bossBox = Ui.El("col", mid);
            bossBox.name = "boss-bar";
            bossBox.style.flexShrink = 1; bossBox.style.flexGrow = 1; bossBox.style.minWidth = Space.S0;
            bossBox.style.justifyContent = Justify.Center;
            bossBox.style.display = DisplayStyle.None;
            bossBox.PlaceBehind(sep);
            bossName = Ui.Marquee(Ui.Text("", "small shadow", bossBox), grow: false);
            bossName.style.unityTextAlign = TextAnchor.MiddleCenter;
            bossName.style.color = Palette.TeamBoss;
            var gauge = Ui.El("gauge", bossBox);
            gauge.style.height = Size.Bar + Space.S4; gauge.style.marginTop = Space.S4; gauge.style.flexShrink = 0;
            bossHpFill = Ui.El("gauge-fill", gauge);
            bossHpFill.style.overflow = Overflow.Hidden;
            bossHpFill.Add(new LifeSheen()); // GG-T3629
            bossBarId = -1;
            // GG-T2402 (R1): gold top-right in the header's own currency style (Ui.Currencies): the coin icon, then the count with
            // thousands separators. It counts the purse plus this battle's drops, so it is built here, not from the save. Its box
            // matches the stage line's (owner: the hamburger, the gold and the stage line share one height).
            var currencies = Ui.El("header-currencies", bar);
            currencies.name = "header-currencies";
            HeaderBox(currencies);
            coinLabel = Ui.GoldReadout(currencies, 0); // GG-T2409: the one gold readout; SyncCoins writes the live count
        }

        private string GoalText => InCrucible ? UiText.Get("hud/crucible-goal") : State.Stage.GoalText(App.Content);

        /// <summary>GG-T2402 (owner): whether this fight's goal is its own (a scripted withdrawal, the Crucible); the default,
        /// "Defeat every foe", is never shown on the stage line or the first wave's billboard.</summary>
        private bool HasOwnGoal => InCrucible || State.Stage.Withdraw != null;

        /// <summary>GG-T2402: one of the top bar's boxes (the stage line, the gold): the bar's exact height, centred on it, on the
        /// shade plate that keeps its text readable over the drifting backdrop shards (GG-T2149).</summary>
        private static void HeaderBox(VisualElement box)
        {
            box.style.height = TopBarHeight;
            box.style.backgroundColor = Palette.Shade;
            Ui.Pad(box, Space.S16, Space.S0, Space.S16, Space.S0);
            Ui.Round(box, Radius.R8);
        }

        private void SwapStageLine()
        {
            if (State == null) return;
            stageLineShowsGoal = !stageLineShowsGoal && !ended;
            stageName.text = stageLineShowsGoal ? GoalText : State.Stage.Name;
        }

        /// <summary>The announcement anchor (§9.0, GG-T1824): an empty, input-free box on the board's top edge where the
        /// billboard's fading lines stack. The drag timer's seconds sit in the timeline row beside the NOW diamond, above the
        /// track, so nothing of the drag covers the board.</summary>
        private void BuildAnnouncementBand(VisualElement root)
        {
            bannerViewport = Ui.El("", root);
            bannerViewport.name = "banner-viewport";
            bannerViewport.pickingMode = PickingMode.Ignore;
            bannerViewport.style.position = Position.Absolute;
            bannerViewport.style.left = bannerViewport.style.right = Fit.Edge; bannerViewport.style.top = BannerTop; bannerViewport.style.height = BannerViewportHeight;
            timerLabel = Ui.Text("", "h2 shadow warn", root);
            timerLabel.name = "drag-timer";
            Ui.Scrim(timerLabel); // GG-T1898
            timerLabel.pickingMode = PickingMode.Ignore;
            timerLabel.style.position = Position.Absolute;
            timerLabel.style.left = Fit.Edge + SlotSpan + Space.S8;
            timerLabel.style.top = TimelineY - TimelineFrameHeight / 2f; timerLabel.style.height = TrackY - IconSpan / 2f;
            timerLabel.style.unityTextAlign = TextAnchor.MiddleLeft;
        }

        /// <summary>A stage-sized layer inside the board, lined up with the stage by <see cref="ApplyStageLayout"/>.</summary>
        private static VisualElement CutInLayer(string name)
        {
            var l = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            l.style.position = Position.Absolute;
            l.style.top = -BoardTop;
            return l;
        }

        /// <summary>Re-applies the positions that depend on the stage width (build time and on resize).</summary>
        private void ApplyStageLayout()
        {
            if (boardHost == null) return;
            boardHost.style.left = BoardLeft;
            cutInLayer.style.left = cutInVeilLayer.style.left = -BoardLeft;
            // The rows under the board (magnifier row, mana strip, action row, description panel) keep to the centred content column, so on a
            // tablet they don't stretch past usefulness; the board centres and the timeline spans the stage (GG-T398).
            float inset = Fit.Inset;
            LayoutAbilityBar(inset);
            if (menuHit != null) menuHit.style.width = menuHit.style.height = TopBarHeight;
            if (Root?.Q("description-panel") is VisualElement desc)
            {
                desc.style.left = desc.style.right = inset + Fit.Edge;
                LayoutDescription();
            }
            cutInLayer.style.width = cutInVeilLayer.style.width = GameApp.StageWidth;
            cutInLayer.style.height = cutInVeilLayer.style.height = GameApp.StageHeight;
            LayoutTimelineFrame();
        }

        private void OnStageResized()
        {
            ApplyStageLayout();
            SyncAll();
        }

        /// <summary>The action row (named "abilitybar") under the board: four ability slot cells, then GUARD (§9.0, GG-T1921;
        /// GG-T3503 moved Info to the magnifier; GG-T3552 swapped the Abilities cell for the slot cells).</summary>
        private VisualElement abilityBar;
        /// <summary>The host of the party mana bar (GG-T1928): a thin full-width strip above the action row.</summary>
        private VisualElement partyAbilityCurrencyHost;
        /// <summary>The party's one mana bar (§3.1.0), filled by <see cref="SyncPartyAbilityCurrency"/>.</summary>
        private PartyAbilityCurrencyBar partyAbilityCurrencyBar;
        /// <summary>Row 4's host (GG-T3500), named "magnifier-row": right-aligned, it holds the magnifier (GG-T3503,
        /// <see cref="BuildMagnifier"/>). It takes no input itself, so its empty width never swallows a tap.</summary>
        private VisualElement magnifierRow;
        /// <summary>A hero's bar slots, which the tutorial and automation still address by index (<see cref="TapSlot"/>).</summary>
        private const int BarSlots = Progression.MaxBarSlots;

        /// <summary>Lays the magnifier row under the board, the mana strip under it and the action row's cells as one row under
        /// that, all inside the HUD column (GG-T3500).</summary>
        private void LayoutAbilityBar(float inset)
        {
            if (abilityBar == null) return;
            if (magnifierRow != null)
            {
                magnifierRow.style.top = MagnifierRowTop; magnifierRow.style.height = MagnifierRowHeight;
                magnifierRow.style.left = magnifierRow.style.right = inset + Fit.Edge;
            }
            if (partyAbilityCurrencyHost != null)
            {
                partyAbilityCurrencyHost.style.top = AbilityCurrencyStripTop; partyAbilityCurrencyHost.style.height = AbilityCurrencyStripHeight;
                partyAbilityCurrencyHost.style.left = partyAbilityCurrencyHost.style.right = inset + Fit.Edge;
            }
            var bar = abilityBar;
            bar.style.top = BarTop; bar.style.height = BarHeight;
            // Row padding + each cell's 12-px margin: cells sit 24 px apart (POL-C3), the row's edge equals that gap
            // (POL-C8), and the cells still line up with the description panel at inset + Fit.Edge (GG-T651, GG-T656).
            bar.style.left = bar.style.right = inset + Fit.Edge - 2 * Space.TargetHalfGap;
            bar.style.paddingLeft = bar.style.paddingRight = Space.TargetHalfGap;
            foreach (var cell in bar.Children()) LayCell(cell);
        }

        /// <summary>A cell's share of the row: an even split, a gutter either side.</summary>
        private static void LayCell(VisualElement cell)
        {
            cell.style.flexGrow = 1;
            cell.style.flexBasis = 0;
            cell.style.height = BarHeight;
            cell.style.marginLeft = cell.style.marginRight = Space.TargetHalfGap;
            cell.style.marginTop = cell.style.marginBottom = Space.S0;
        }

        private void BuildAbilityBar(VisualElement root)
        {
            var mag = magnifierRow = Ui.El("row", root);
            mag.name = "magnifier-row";
            mag.pickingMode = PickingMode.Ignore;
            mag.style.position = Position.Absolute;
            mag.style.top = MagnifierRowTop; mag.style.height = MagnifierRowHeight; // left/right: ApplyStageLayout (the HUD column)
            mag.style.justifyContent = Justify.FlexEnd; mag.style.alignItems = Align.Center;
            var strip = partyAbilityCurrencyHost = Ui.El(null, root);
            strip.name = "party-mana";
            strip.pickingMode = PickingMode.Ignore;
            strip.style.position = Position.Absolute;
            strip.style.top = AbilityCurrencyStripTop; strip.style.height = AbilityCurrencyStripHeight; // left/right: ApplyStageLayout
            partyAbilityCurrencyBar = new PartyAbilityCurrencyBar { name = "party-mana-bar" };
            partyAbilityCurrencyBar.style.position = Position.Absolute;
            partyAbilityCurrencyBar.style.left = partyAbilityCurrencyBar.style.right = partyAbilityCurrencyBar.style.top = partyAbilityCurrencyBar.style.bottom = Space.S0;
            strip.Add(partyAbilityCurrencyBar);
            // GG-T2787: a tap on the bar reads its term with the pool it holds now.
            // GG-T3433: under SharedBar the cells are the reading; no x/y numbers.
            Ui.TapTip(partyAbilityCurrencyBar, () => TurnRules.UsesAbilityCurrency(State) ? App.Content.TryTerm("mana_bar")
                : Ui.WithLive(App.Content.TryTerm("mana_bar"), UiText.Get("battle/now", ("n", ShownPool), ("max", State.PartyAbilityCurrencyCapacity))));
            var bar = abilityBar = Ui.El("row", root);
            bar.name = "abilitybar";
            bar.style.position = Position.Absolute;
            // GG-T1921 (owner 2026-11-28, §9.0): big thumb buttons share the row evenly, four ability slots then GUARD
            // (GG-T3552; GG-T3503: Info is the magnifier now); even
            // gutters on the space scale, and the cells, not the gaps, take a wider stage (POL-C1/C8). Laid out by
            // LayoutAbilityBar.
            bar.style.top = BarTop; bar.style.height = BarHeight; // left/right: ApplyStageLayout (the HUD column)
            bar.style.justifyContent = Justify.FlexStart;
            BuildSlotCells(bar);
            BuildForfeitTurnForAbilityCurrencyCell(bar);
            BuildMagnifier(mag);
            // GG-T3629: no mana strip while the team bar is off (the resource rework); switched off, not deleted.
            if (!BattleConfig.AbilityCurrencyEnabled) strip.style.display = DisplayStyle.None;
            // GG-T3629: skills recharge on the battle clock, so their rings move between events.
            bar.schedule.Execute(TickSlotRecharge).Every(100);
        }

        /// <summary>GG-T3607 (owner 2026-12-19, GG-T3520): the action row's loadout cells, one per bar slot.</summary>
        private const int SlotCells = BarSlots;
        /// <summary>The loadout cells, named "slot0".."slot3" by the bar slot they show, so the coach and automation find an
        /// ability, a spell or an item stack under the same name.</summary>
        private readonly VisualElement[] slotCells = new VisualElement[SlotCells];
        /// <summary>Cell k's bar index for the selected hero (<see cref="SyncSlotCells"/>), or −1 when the cell is empty.</summary>
        private readonly int[] slotCellBar = { -1, -1, -1, -1 };
        /// <summary>GG-T3629: each cell's last recharge (1 = ready) and whose it was, so a ring that fills pops once.</summary>
        private readonly float[] slotCellRecharge = { 1f, 1f, 1f, 1f };
        private readonly int[] slotCellHero = { -1, -1, -1, -1 };

        /// <summary>GG-T3552 (owner 2026-12-19, GG-T3501): four icon-only cells ahead of GUARD, cell k the selected hero's bar
        /// slot k (GG-T3607): an ability or spell, or an item stack with its count, as a <see cref="Ui.AbilitySlot"/> face (no
        /// name: the description panel has it, so no words are drawn). A tap takes it through <see cref="OnSlot"/>: a ready
        /// move or item aims (or uses one at once, Auto), any other is read with the reason.</summary>
        private void BuildSlotCells(VisualElement bar)
        {
            for (int k = 0; k < SlotCells; k++)
            {
                int cellIndex = k;
                var cell = slotCells[k] = HudCell(bar);
                cell.name = "slot" + k;
                cell.AddToClassList("ability-slot");
                Ui.Pressable(cell);
                var face = Ui.El(null, cell);
                face.name = "ability-face";
                face.pickingMode = PickingMode.Ignore;
                face.style.position = Position.Absolute;
                face.style.left = face.style.top = face.style.right = face.style.bottom = Space.S0;
                Ui.AbilitySlot(face);
                cell.RegisterCallback<ClickEvent>(_ =>
                {
                    ExitExamine();
                    int slot = slotCellBar[cellIndex];
                    if (slot >= 0) OnSlot(slot);
                });
                InspectCard.Attach(cell, body => BuildSlotTip(body, slotCellBar[cellIndex]));
                bool hovering = false;
                cell.RegisterCallback<PointerEnterEvent>(e =>
                {
                    if (e.pointerType != UnityEngine.UIElements.PointerType.mouse || TargetingSlot >= 0 || slotCellBar[cellIndex] < 0) return;
                    hovering = InspectCard.Show(cell, body => BuildSlotTip(body, slotCellBar[cellIndex]));
                });
                cell.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    if (!hovering) return;
                    hovering = false;
                    if (TargetingSlot < 0) InspectCard.Hide();
                });
            }
        }

        /// <summary>GG-T3691: set while the armed ability's tip is up (<see cref="ShowSlotTip"/>), so a hover leaving a cell never
        /// closes it.</summary>
        private bool slotTipUp;

        /// <summary>GG-T3691: the loadout cell's tooltip (hover on a mouse, a hold on touch, and while the ability is armed): name,
        /// kind and recharge or cost, then the description, its glossary words tappable (<see cref="InspectCard.Ability"/>).</summary>
        private bool BuildSlotTip(VisualElement body, int slot)
        {
            var hero = State?.UnitById(SelectedHeroId);
            var a = hero == null || slot < 0 ? null : BattleEngine.SlotAbility(State, hero, slot);
            return a != null && InspectCard.Ability(body, a, state: SlotState(hero, slot, a), battle: State);
        }

        /// <summary>GG-T3691, GG-T3694: pins the armed ability's tip under its cell (over the timeline, clear of the board) until the
        /// cast resolves, is cancelled or another slot is armed; presses do not close it and it never takes one.</summary>
        private void ShowSlotTip(int slot)
        {
            var cell = SlotCell(slot);
            if (cell == null) return;
            if (DescriptionShallow) { InspectCard.Hide(); return; } // GG-T3837: the risen panel carries the same card, under its buttons
            slotTipUp = InspectCard.Pin(cell, body => BuildSlotTip(body, slot));
        }

        private void HideSlotTip()
        {
            if (!slotTipUp) return;
            slotTipUp = false;
            InspectCard.Hide();
        }

        /// <summary>The slot cell showing bar slot <paramref name="barIndex"/> of the selected hero, or null.</summary>
        private VisualElement SlotCell(int barIndex)
        {
            if (barIndex < 0) return null;
            for (int k = 0; k < SlotCells; k++)
                if (slotCellBar[k] == barIndex) return slotCells[k];
            return null;
        }

        /// <summary>Fills cell k with the selected hero's bar slot k (<see cref="HasSlotCell"/>): an ability, a spell or an item
        /// stack and its count; a cell whose slot isn't Ready (<see cref="BattleEngine.GetSlotStatus"/>, an empty stack
        /// OutOfCharges) is greyed, and an empty or locked slot is a dim empty cell.</summary>
        private void SyncSlotCells()
        {
            if (slotCells[0] == null) return;
            var hero = State.UnitById(SelectedHeroId);
            for (int k = 0; k < SlotCells; k++) SyncSlotCell(hero, k);
            if (AbilitiesOpen) RenderSheet();
        }

        private void SyncSlotCell(Unit hero, int k)
        {
            var cell = slotCells[k];
            bool shown = hero != null && HasSlotCell(hero, k);
            cell.EnableInClassList("item-slot", shown && hero.Bar[k].IsItem);
            if (shown)
            {
                slotCellBar[k] = k;
                bool ready = SlotCellReady(hero, k, out var status);
                var face = cell.Q("ability-face");
                FillMoveFace(face, hero, k, status, out var edge);
                // GG-T2099: only the picture and the edge fade while it can't be used. The plate stays solid and the seconds
                // left stay bright, so the countdown reads over any battlefield (it was 2.9:1).
                face.Q("icon").style.opacity = ready ? 1f : 0.35f;
                if (!ready) edge = edge.WithA(edge.a * 0.4f);
                cell.style.borderTopColor = cell.style.borderBottomColor = cell.style.borderLeftColor = cell.style.borderRightColor = edge;
                cell.style.opacity = 1f;
                PopWhenRecharged(cell, hero, k);
                return;
            }
            slotCellBar[k] = -1;
            slotCellRecharge[k] = 1f;
            Ui.SetAbilitySlot(cell.Q("ability-face"), null);
            cell.style.borderTopColor = cell.style.borderBottomColor = cell.style.borderLeftColor = cell.style.borderRightColor = StyleKeyword.Null;
            cell.style.opacity = 0.4f;
        }

        /// <summary>GG-T3629: refreshes the cells on a short timer while skills recharge (the battle clock moves without an
        /// event), so a ring fills smoothly and greys or lights as it crosses ready. Off with the team bar on.</summary>
        private void TickSlotRecharge()
        {
            if (!LifeRules.On || State == null || slotCells[0] == null) return;
            var hero = State.UnitById(SelectedHeroId);
            if (hero == null) return;
            for (int k = 0; k < SlotCells; k++) SyncSlotCell(hero, k);
        }

        /// <summary>GG-T3629: a skill ring that just filled pops its cell once, subtly (Tween.Pop holds still under Reduce
        /// Motion). A hero change resets the memory, so switching heroes never pops.</summary>
        private void PopWhenRecharged(VisualElement cell, Unit hero, int k)
        {
            float now = BattleEngine.SlotResource(State, hero.Id, k).Recharge;
            bool pop = slotCellHero[k] == hero.Id && slotCellRecharge[k] < 1f && now >= 1f;
            slotCellRecharge[k] = now;
            slotCellHero[k] = hero.Id;
            if (pop) App.StartCoroutine(RechargePop(cell));
        }

        private IEnumerator RechargePop(VisualElement cell)
        {
            App.Audio.Sfx("battle.pickup", 0.35f, 1.6f);
            yield return Tween.Pop(cell, 1.06f, Timing.Quick);
            cell.style.scale = StyleKeyword.Null; // scale belongs to the stylesheet (press / targeting states)
        }

        /// <summary>GG-T3607: the one rule for whether a loadout cell is lit or greyed: the engine's slot status
        /// (<see cref="BattleEngine.GetSlotStatus"/>; an item stack at 0 reads OutOfCharges, a skill still recharging
        /// Recharging and a spell whose Life cost is not under current Life NotEnoughLife, GG-T3629).</summary>
        private bool SlotCellReady(Unit hero, int slot, out SlotStatus status)
        {
            status = BattleEngine.GetSlotStatus(State, hero.Id, slot);
            return status == SlotStatus.Ready;
        }

        /// <summary>The magnifier glyph's ring and handle, tinted by <see cref="TintMagnifier"/>.</summary>
        private VisualElement magnifierRing, magnifierHandle;

        /// <summary>GG-T3503 (owner 2026-12-19): the magnifier, one square tap target at the right end of the magnifier row
        /// under the board, named "magnifier" for the coach and automation. A tap toggles Info mode (<see cref="ToggleExamine"/>:
        /// board taps then read a tile, <see cref="ShowTileInfo"/>); a long-press reads what it does. Lit while on
        /// (<see cref="SyncInfoButton"/>). It replaces the action row's Info cell; no art in UI/Icons is a magnifier, so the
        /// glyph is drawn: a ring and a handle at 45 degrees.</summary>
        private void BuildMagnifier(VisualElement row)
        {
            var b = infoButton = Ui.El("col center", row);
            b.name = "magnifier";
            b.style.width = b.style.height = MagnifierRowHeight;
            b.style.flexShrink = 0;
            Ui.Round(b, Radius.R18);
            b.style.borderTopWidth = b.style.borderBottomWidth = b.style.borderLeftWidth = b.style.borderRightWidth = 4;
            b.style.backgroundImage = new StyleBackground(Art.Window);
            Ui.Pressable(b);
            float lens = MagnifierRowHeight * 0.42f, stroke = Mathf.Max(3f, lens * 0.14f);
            var glyph = new VisualElement { name = "magnifier-glyph", pickingMode = PickingMode.Ignore };
            glyph.style.width = glyph.style.height = lens * 1.5f;
            b.Add(glyph);
            var ring = magnifierRing = new VisualElement { name = "magnifier-ring", pickingMode = PickingMode.Ignore };
            ring.style.position = Position.Absolute;
            ring.style.left = ring.style.top = Space.S0;
            ring.style.width = ring.style.height = lens;
            Ui.Round(ring, Length.Percent(50));
            ring.style.borderTopWidth = ring.style.borderBottomWidth = ring.style.borderLeftWidth = ring.style.borderRightWidth = stroke;
            glyph.Add(ring);
            var handle = magnifierHandle = new VisualElement { name = "magnifier-handle", pickingMode = PickingMode.Ignore };
            handle.style.position = Position.Absolute;
            handle.style.width = lens * 0.62f; handle.style.height = stroke * 1.4f;
            handle.style.left = lens * 0.78f; handle.style.top = lens * 0.92f;
            handle.style.transformOrigin = new TransformOrigin(0, Length.Percent(50));
            handle.style.rotate = new Rotate(45f);
            Ui.Round(handle, stroke);
            glyph.Add(handle);
            b.RegisterCallback<ClickEvent>(_ => ToggleExamine());
            // A long-press reads it (the tap already toggles); its words are Prose's (ui:battle/magnifier, -tip).
            Ui.TapTip(b, body => InspectCard.Explain(body, null, UiText.Get("battle/magnifier"), UiText.Get("battle/info"), Palette.Info,
                UiText.Get("battle/magnifier-tip"), Enumerable.Empty<string>()), acts: true);
            SyncInfoButton();
        }

        private void TintMagnifier(Color c)
        {
            if (magnifierRing != null)
                magnifierRing.style.borderTopColor = magnifierRing.style.borderBottomColor = magnifierRing.style.borderLeftColor = magnifierRing.style.borderRightColor = c;
            if (magnifierHandle != null) magnifierHandle.style.backgroundColor = c;
        }

        /// <summary>The GUARD cell for <see cref="SyncForfeitTurnForAbilityCurrencyCall"/>'s gold call and Guard's mana motes (<see cref="MintFrom"/>).</summary>
        private VisualElement forfeitTurnForAbilityCurrencyButton;
        /// <summary>The GUARD cell's resting edge: pewter on the dark window, apart from the skills' plain frames.</summary>
        private static readonly Color GuardEdge = Palette.PewterLight;

        /// <summary>GG-T1904 (owner 2026-11-28, §9.0): GUARD at the right end of the bottom action row, in thumb reach, built
        /// apart from the other cells (GG-T1914). Its checked shield (battle-guard, GG-T2052) fills the cell above the GUARD
        /// caption, laid out as every cell is (<see cref="CellFace"/>).</summary>
        private void BuildForfeitTurnForAbilityCurrencyCell(VisualElement bar)
        {
            var cell = forfeitTurnForAbilityCurrencyButton = HudCell(bar);
            cell.name = "shield";
            cell.AddToClassList("guard");
            cell.style.backgroundImage = new StyleBackground(Art.WindowDark);
            cell.style.borderTopColor = cell.style.borderBottomColor = cell.style.borderLeftColor = cell.style.borderRightColor = GuardEdge;
            Ui.Pressable(cell);
            cell.RegisterCallback<ClickEvent>(_ => { ExitExamine(); if (CanCommand()) Commit(new ForfeitTurnForAbilityCurrencyCommand()); });
            var icon = new VisualElement { name = "icon" };
            icon.style.backgroundImage = new StyleBackground(Art.UiIcon("battle-guard"));
            CellFace(cell, icon, UiText.Get("lore/forfeit-turn-for-ability-currency-caps")).name = "guard-label"; // GG-T3431
        }

        /// <summary>GG-T2403: the one layout of an action-row cell: <paramref name="icon"/> centred in the room above one
        /// label line, the label centred on the cell's bottom padding, so every captioned cell shares a baseline at any
        /// type size and no label sits on the rim.</summary>
        private static Label CellFace(VisualElement cell, VisualElement icon, string word)
        {
            cell.style.justifyContent = Justify.FlexEnd;
            cell.style.alignItems = Align.Stretch;
            Ui.Pad(cell, Space.S0, Space.S4, Space.S0, Space.S4);
            if (icon.parent != cell) cell.Insert(0, icon);
            icon.pickingMode = PickingMode.Ignore;
            icon.style.flexGrow = 1; icon.style.flexShrink = 1; icon.style.flexBasis = 0;
            icon.style.width = icon.style.height = StyleKeyword.Auto;
            icon.style.minHeight = Space.S0;
            icon.style.marginLeft = icon.style.marginRight = icon.style.marginTop = icon.style.marginBottom = Space.S0;
            icon.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            var label = Ui.Text(word, "tiny shadow", cell);
            label.pickingMode = PickingMode.Ignore;
            label.style.flexShrink = 0;
            label.style.height = TitleLineHeight;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            Fonts.UseHeavy(label);
            return label;
        }

        /// <summary>One cell of the action row: a window-framed column that takes an even share of the row.</summary>
        private static VisualElement HudCell(VisualElement bar)
        {
            var cell = Ui.El("col center", bar);
            cell.style.flexGrow = 1; cell.style.flexBasis = 0; cell.style.height = BarHeight;
            cell.style.marginLeft = cell.style.marginRight = Space.S8;
            Ui.Round(cell, Radius.R18);
            cell.style.borderTopWidth = cell.style.borderBottomWidth = cell.style.borderLeftWidth = cell.style.borderRightWidth = 4;
            cell.style.backgroundImage = new StyleBackground(Art.Window);
            return cell;
        }

        // ─────────────────────────────────────────────────────────────────────────
        // Sync views ← state (the safety net after every playback)
        // ─────────────────────────────────────────────────────────────────────────

        public void SyncAll()
        {
            SyncTempo();
            bool revealed = false;
            foreach (var u in State.Units)
            {
                if (!board.Units.TryGetValue(u.Id, out var v))
                {
                    if (!u.Alive) continue;
                    v = board.Add(u);
                }
                if (!u.Alive)
                {
                    if (!v.Dead) { v.Root.RemoveFromHierarchy(); v.Dead = true; }
                    continue;
                }
                if (v.Dead) { board.UnitLayer.Add(v.Root); v.Dead = false; }
                board.Place(v, u.Pos);
                v.Root.style.opacity = 1; v.Root.style.scale = new Scale(Vector2.one); v.Root.style.translate = new Translate(0, 0);
                v.SetHp(u.Hp, u.MaxHp);
                v.SetBuffs(u, Colorblind, State.TurnEntryOf(u.Id)?.StunTicks > 0);
                v.SetWalls(u); // GG-T3290: every standing wall on its own edge
                revealed |= WeaknessBadge.Sync(v, u, KnowsWeaknesses(u.Def)); // GG-T3745
                var weaponDef = u.IsHero && u.WeaponId != null ? App.Content.TryItem(u.WeaponId) : null;
                v.SetWeaponCracked(weaponDef != null && weaponDef.Durability > 0 && u.WeaponDurability == 1, !ReduceMotion);
                bool sel = u.Id == SelectedHeroId;
                var aura = AuraFor(u);
                if (sel) v.SetGlow(Palette.Vfx.SelectGlow, 0.65f);
                else if (aura.a > 0f && !ReduceMotion) v.SetGlow(aura, 0.45f);
                else v.SetGlow(Palette.White, 0f);
            }
            if (revealed) App.Audio.Sfx("battle.reveal", HitFeel.ChimeGain); // GG-T3404: one chime, however many of the kind flip
            board.SyncTraps(State);
            SyncShards(); // GG-T3112
            board.SyncRegion(State); // GG-T359
            board.SyncBlocks(State.Blocks);
            board.SyncAmplifier(State.Amplifier);
            board.SetAmpCharge(State.AmplifierCharge);
            board.SyncPickups(State);
            ShowFocusMark(State.FocusId);
            SyncTimeline(null);
            SyncBar();
            SyncPanel();
            int wave = Math.Min(State.Wave + 1, State.Stage.Waves.Count);
            waveLabel.text = InCrucible ? UiText.Get("hud/crucible-wave", ("wave", wave)) : UiText.Get("hud/wave", ("wave", wave), ("total", State.Stage.Waves.Count));
            if (shownCoins < 0) SyncCoins();
        }

        /// <summary>GG-T1952 (§9.0): the top bar's named boss HP bar. The first living boss on the board (Unit.IsBossLike, lowest
        /// id) swaps in for the stage name; its fill follows the boss token's own gauge, so it drops with playback's beats.</summary>
        private void SyncBossBar()
        {
            if (bossBox == null || State == null) return;
            Unit boss = null;
            UnitView bv = null;
            foreach (var u in State.Units)
                if (u.Team == Team.Enemy && u.OnBoard && u.IsBossLike && (boss == null || u.Id < boss.Id)
                    && board.Units.TryGetValue(u.Id, out var v) && !v.Dead) { boss = u; bv = v; }
            int id = boss?.Id ?? -1;
            if (id != bossBarId)
            {
                bossBarId = id;
                bossBarFraction = -1f;
                bossBox.style.display = boss != null ? DisplayStyle.Flex : DisplayStyle.None;
                VisualElement nameHost = stageName; // the marquee may have wrapped the name in a clip
                while (nameHost.parent != null && nameHost.parent != bossBox.parent) nameHost = nameHost.parent;
                nameHost.style.display = boss != null ? DisplayStyle.None : DisplayStyle.Flex;
                if (boss != null) bossName.text = boss.Name;
            }
            if (bv == null || Mathf.Approximately(bv.HpFraction, bossBarFraction)) return;
            float f = bossBarFraction = bv.HpFraction;
            Ui.SetGaugeFill(bossHpFill, f);
        }

        /// <summary>Linger effect (bible §6.2 stage 4): units carrying a strong status glow its color.</summary>
        private static Color AuraFor(Unit u)
        {
            foreach (var b in u.Buffs)
                switch (b.Def.Id)
                {
                    case "burning":
                    case "flamecloak": return Palette.Vfx.Burning; // GG-T3296
                    case "frozen": return Palette.Vfx.Frozen;
                    case "poisoned": return Palette.Vfx.Poisoned;
                    case "regen": return Palette.Good;
                    case "sleep": return Palette.Vfx.Sleep;
                    case "taunting": return Palette.Vfx.Threat;
                    case "empowered": return Palette.Buff;
                }
            return Palette.Clear;
        }

        /// <summary>The effect that stops this unit's clock or turn, if any: buffs that halt/immobilise, else pushback stun.</summary>
        private static (string icon, string letter, Color color, string name)? StatusOf(Unit u, TimelineEntry turn)
        {
            foreach (var b in u.Buffs)
                if (b.Def.HaltsTimeline || b.Def.Immobile)
                    return (b.Def.Id, string.IsNullOrEmpty(b.Def.Letter) ? b.Def.Name.Substring(0, 1) : b.Def.Letter, Palette.Hex(b.Def.Color, Palette.Vfx.Sky), b.Def.Name);
            if (turn != null && turn.StunTicks > 0) return ("stunned", "!", Palette.Gold, UiText.Get("status/stunned"));
            if (u.Vanished) return ("vanished", "S", Palette.Vfx.Smoke, UiText.Get("status/vanished")); // GG-T1916: in the smoke until this turn comes
            return null;
        }

        // ── Pending casts ──────────────────────────────────────────────────────

        private Dictionary<int, float> lastAt;
        private int castCycle;

        /// <summary>
        /// A cast time shows only on the caster's timeline entry (BIBLE §9.0, GG-T1817, owner 2026-11-27): nothing is drawn on
        /// board tiles for a pending cast. This keeps each queued hero cast's ghost at its place on the bar.
        /// </summary>
        private void SyncCastGhosts(Dictionary<int, float> at)
        {
            foreach (var g in castGhosts.Values)
            {
                if (at != null && at.TryGetValue(g.EntryId, out var u)) g.U = u;
                else if (State.Timeline.FirstOrDefault(x => x.Id == g.EntryId) is TimelineEntry e) g.U = BattleEngine.BarU(State, e);
            }
        }

        /// <summary>The shared 1.2 s beat: overlapping timeline circles and status slots each show their next item.</summary>
        private void CycleBeat()
        {
            if (Paused) return; // the 1.2 s beat is game time too (GG-T126)
            castCycle++;
            if (State == null || board == null || lastAt == null) return;
            SyncCastGhosts(lastAt);
            LayoutIcons(lastAt);
            SyncTimelineStatus();
            foreach (var v in board.Units.Values) v.NextStatus();
        }

        /// <summary>Dev hook (automation): queue a pending enemy cast on a unit so its timeline entry can be checked.</summary>
        public int DevQueueCast(int targetId, string abilityId, int ticks)
        {
            var target = State.UnitById(targetId);
            var caster = State.Units.FirstOrDefault(u => u.Alive && !u.IsHero);
            if (target == null || caster == null || App.Content.TryAbility(abilityId) == null) return -1;
            State.Timeline.Add(new TimelineEntry { Id = State.NextEntryId++, Kind = TimelineKind.Cast, OwnerId = caster.Id, AbilityId = abilityId, CasterTeam = Team.Enemy, TargetUnitId = target.Id, TargetTile = target.Pos, TotalCastTicks = ticks, RemainingTicks = ticks, IsCharge = true });
            SyncAll();
            return caster.Id;
        }

        private static void SetBorder(VisualElement e, float radius, float width, Color c)
        {
            Ui.Round(e, radius);
            e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = width;
            e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = c;
        }

        private void SyncBar() { SyncSlotCells(); SyncPartyAbilityCurrency(); }

        /// <summary>Fills one move's <see cref="Ui.AbilitySlot"/> face (an Abilities sheet row's or detail page's icon): the
        /// recharge sweep for a skill, the spell's readiness fill (<see cref="SpellFill"/>), an item's stack. Returns whether
        /// the spell is still charging; <paramref name="border"/> is the kind's frame colour.</summary>
        private bool FillMoveFace(VisualElement v, Unit hero, int i, SlotStatus status, out Color border)
        {
            border = Palette.Text.WithA(0.75f);
            var sl = hero.Bar[i];
            var a = BattleEngine.SlotAbility(State, hero, i);
            bool silenced = status == SlotStatus.Silenced;
            if (sl.IsItem)
            {
                border = Palette.Vfx.EdgeBronze;
                Ui.SetAbilitySlot(v, Art.ItemIcon(sl.ItemId) ?? Art.AbilityIcon(a) ?? Art.Orb, count: sl.Charges, silenced: silenced);
                return false;
            }
            if (a == null) { Ui.SetAbilitySlot(v, null, silenced: silenced); return false; }
            float sweep = 0f, abilityCurrency = -1f; int left = 0, lifeCost = 0;
            if (a.Kind == AbilityKind.Skill)
            {
                border = Palette.Vfx.Helpful;
                if (status == SlotStatus.Cooldown && hero.Cooldowns.TryGetValue(a.Id, out left) && left > 0)
                    sweep = (float)left / Mathf.Max(left, a.CooldownTurns);
                else if (LifeRules.Recharges(a))
                {
                    // GG-T3629: the ring fills over the battle-time recharge, the seconds left in its centre.
                    sweep = 1f - LifeRules.RechargeFraction(hero, a);
                    left = Mathf.CeilToInt(LifeRules.SecondsUntilReady(hero, a));
                }
            }
            else
            {
                border = Palette.Mana;
                lifeCost = BattleEngine.SlotResource(State, hero.Id, i).LifeCost; // GG-T3629: the spell's price in Life
                if (LifeRules.Recharges(a)) // GG-T3668: a spell's recharge rides the same ring
                {
                    sweep = 1f - LifeRules.RechargeFraction(hero, a);
                    left = Mathf.CeilToInt(LifeRules.SecondsUntilReady(hero, a));
                }
                abilityCurrency = LifeRules.CostsLife(a) ? (status == SlotStatus.Ready ? 1f : -1f) : SpellFill(hero, i);
            }
            if (status == SlotStatus.OutOfCharges) { sweep = 1f; left = 0; } // GG-T3672: the battle's casts are spent, the ring stays full
            Ui.SetAbilitySlot(v, Art.AbilityIcon(a) ?? Art.Orb, sweep, left, silenced: silenced, ready: abilityCurrency >= 1f && !silenced, lifeCost: lifeCost);
            return abilityCurrency >= 0f && abilityCurrency < 1f;
        }

        private int panelUnitId = -1;

        private void SyncPanel()
        {
            panel.Clear();
            LayoutDescription();
            var u = State.UnitById(panelUnitId >= 0 ? panelUnitId : SelectedHeroId);
            if (u == null || !u.Alive) u = State.UnitById(SelectedHeroId);
            if (refusal != null) PanelLine(panel, refusal, "small warn", "refusal");
            if (examining) { ExaminePanel(); return; }
            if (TargetingSlot >= 0 && State.UnitById(SelectedHeroId) is Unit caster)
            {
                var ab = BattleEngine.SlotAbility(State, caster, TargetingSlot);
                if (ab != null) { AbilityInfo(caster, TargetingSlot, ab); return; }
            }
            if (TapMoving && State.UnitById(tapMoveHeroId) is Unit mover) { TapMoveCard(mover); return; }
            CommanderCard(panel);
            // A slot read without aiming (a hold, or a tap on one that can't aim) stays in the panel until a unit is read or
            // another hero is selected (GG-T1823).
            if (panelUnitId >= 0 || readSlotHero != SelectedHeroId) readSlot = -1;
            if (readSlot >= 0 && State.UnitById(SelectedHeroId) is Unit reader && BattleEngine.SlotAbility(State, reader, readSlot) is AbilityDef read)
            {
                InspectCard.Ability(panel, read, state: SlotState(reader, readSlot, read), battle: State);
                return;
            }
            // A running lesson is the panel's content (§9.0, GG-T1827) until an aim, a held slot or a unit the player reads needs it,
            // or while the coach's popup or caption teaches it (GG-T2404: one tutorial surface, never two with duplicate buttons).
            if (TutorialActive && panelUnitId < 0 && !Coach.Active)
            {
                TutorialCard(panel);
                return;
            }
            if (u == null)
            {
                if (CanCommand() && BattleEngine.HeroesLeftToAct(State).Count > 0) IdlePrompt(PanelCopy(PanelState.NoHero));
                return;
            }
            // Idle (§9.0): one verb-first line for the selected hero (GG-T1953), then its skills and its card.
            if (u.Id == SelectedHeroId && u.IsHero && u.IsCommandable && CanCommand())
            {
                var left = BattleEngine.HeroesLeftToAct(State);
                var s = !left.Contains(u) ? (left.Count > 0 ? PanelState.Acted : (PanelState?)null)
                    : BattleEngine.CanMove(State, u.Id) && HasPincerSpots(u) ? PanelState.Trap : PanelState.NoTrap;
                if (s.HasValue) IdlePrompt(PanelCopy(s.Value, u.Name));
            }
            // GG-T2111: a commandable hero's skills come right under the instruction, so a short panel (9:20, 3:4) shows the
            // instruction and the first skill and scrolls to the hero's card, instead of clipping the skills below it.
            bool skillsFirst = u.IsHero && u.IsCommandable;
            if (skillsFirst) SkillReadout(u);
            var row = Ui.El("row", panel);
            row.style.alignItems = Align.FlexStart;
            if (skillsFirst) row.style.marginTop = Space.S8;
            Ui.Thumb(u.Def.Id, row).style.marginRight = Space.S16;
            var col = Ui.El("col grow", row);
            col.style.flexShrink = 1;
            var top = Ui.El("row", col);
            top.style.alignItems = Align.Center;
            var nm = Ui.Text(u.Name, "h2 grow", top);
            nm.style.flexShrink = 1;
            if (u.CustomName != null) Ui.Marquee(nm).style.flexBasis = 0f; // GG-T3755: one line in the room the badge and level leave
            if (u.IsIndependent && !u.Wanderer) Ui.RoleBadge(Ui.TamedRole, top); // GG-T303
            else if (u.Wanderer && !string.IsNullOrEmpty(u.Def.Role)) Ui.RoleBadge(u.Def.Role, top); // a wanderer is a hero class (GG-T342)
            else if (u.IsHero && !string.IsNullOrEmpty(u.Def.Role)) Ui.RoleBadge(u.Def.Role, top);
            Ui.Text(UiText.Get("hud/level", ("level", u.Level)), "h2 gold", top);
            // What the Bestiary has learned from defeating its class gates the numbers (§25.11, GG-T290).
            int know = Knowledge(u);
            // FF-style plain numbers, no bar (owner 2026-11-21): "HEALTH"/"AETHER" are the same width, so those labels
            // line up instead of "HP"/"MP". A hero's MANA is the party bar and how many of its spells it can pay (§3.1.0).
            var hpRow = Ui.El("row", col);
            Ui.Text(UiText.Get("hud/health"), "tiny dim", hpRow).style.marginRight = Space.S8;
            Ui.Text(know >= BestiaryKnowledge.Stats ? $"{u.Hp}/{u.MaxHp}" : UiText.Get("hud/unknown-hp"), "small", hpRow);
            if (u.IsHero && BattleConfig.AbilityCurrencyEnabled) // GG-T3629: no team bar to picture while it is off
            {
                var aetherRow = Ui.El("row", col);
                aetherRow.style.alignItems = Align.Center;
                Ui.Text(UiText.Get("hud/mana"), "tiny dim", aetherRow).style.marginRight = Space.S8;
                // GG-T3433: the party bar as a small picture, cells under SharedBar, no x/y numbers.
                var mini = new PartyAbilityCurrencyBar { name = "card-mana-bar", Segmented = TurnRules.UsesAbilityCurrency(State), Capacity = State.PartyAbilityCurrencyCapacity, Points = State.PartyAbilityCurrency };
                mini.Snap();
                mini.style.position = Position.Relative;
                mini.style.flexGrow = 1;
                mini.style.maxWidth = Space.S96 * 2f;
                mini.style.height = Size.Bar;
                aetherRow.Add(mini);
                Ui.TapTip(mini, "mana_bar");
                int spells = 0, payable = 0;
                for (int i = 0; i < u.Bar.Count && !TurnRules.UsesAbilityCurrency(State); i++)
                {
                    if (State.SpellPrice(u, i) <= 0) continue;
                    spells++;
                    if (State.SpellReady(u, i)) payable++;
                }
                if (spells > 0)
                {
                    var ready = Ui.Text(UiText.Get("hud/spells-ready", ("n", payable), ("total", spells)), "small", aetherRow);
                    ready.style.marginLeft = Space.S8;
                    ready.style.whiteSpace = WhiteSpace.NoWrap;
                }
            }
            if (know >= BestiaryKnowledge.Stats) Ui.Text(Ui.StatLine(u.Effective) + "  ·  " + UiText.Get("hud/evasion", ("pct", Convergence.Core.Rules.Formulas.Evasion(u).ToString("0"))), "tiny dim", col); // GG-T297
            else if (know >= BestiaryKnowledge.Speed) Ui.Text(UiText.Get("hud/speed-only", ("speed", u.Effective.Speed.ToString("0"))), "tiny dim", col);
            if (!u.IsHero) Ui.ElementChips(u.Def, col, KnowsWeaknesses(u.Def));
            if (!u.IsHero)
            {
                int n = BattleEngine.ActionsUntilTurn(State, u.Id);
                var cast = State.CastEntryOf(u.Id);
                Ui.Text(cast != null ? UiText.Get("hud/charging", ("ability", App.Content.TryAbility(cast.AbilityId)?.Name)) : n < 0 ? UiText.Get("hud/frozen") : n == 0 ? UiText.Get("hud/acts-next") : UiText.Get("hud/acts-in", ("n", n)), "small warn", col);
                if (know >= BestiaryKnowledge.Abilities)
                {
                    var mind = Ui.Text($"{EnemyPlanner.DescribeBrain(App.Content, u.Def.Brain)} · {EnemyPlanner.Describe(App.Content, EnemyPlanner.TargetingOf(u)).ToLowerInvariant()}", "tiny dim", col);
                    mind.name = "enemy-brain";
                    mind.style.whiteSpace = WhiteSpace.NoWrap; // GG-T2812: one line, the shared Marquee scrolls any overflow
                }
                if (u.HasPlate) InspectCard.PlateRow(col, u, "tiny", Palette.Info); // GG-T3227
                if (u.IsCorpse) { var co = Ui.Text(UiText.Get("hud/corpse", ("class", App.Content.TryClass(u.CorpseOf)?.Name ?? UiText.Get("hud/corpse-foe")), ("n", u.DecayIn)), "tiny dim", col); co.style.whiteSpace = WhiteSpace.Normal; }
                var kit = Ui.KitTraits(App.Content, u.Def);
                if (kit.Length > 0) { var kt = GlossaryText.Create(kit, "tiny gold", col); kt.name = "enemy-kit"; kt.style.whiteSpace = WhiteSpace.Normal; }
            }
            // What the flashing status slot on the tile means, one line per effect.
            var statusTurn = State.TurnEntryOf(u.Id);
            if (statusTurn != null && statusTurn.StunTicks > 0) Ui.TapTip(StatusRow(col, "stunned", "!", Palette.Gold, UiText.Get("status/stunned"), UiText.Get("status/stunned-text")), "stun", acts: false); // GG-T2768
            foreach (var b in u.Buffs)
            {
                var pip = StatusRow(col, b.Def.Id, string.IsNullOrEmpty(b.Def.Letter) ? b.Def.Name.Substring(0, 1) : b.Def.Letter,
                    Palette.Hex(b.Def.Color, b.Def.Kind == BuffKind.Buff ? Palette.Mana : Palette.Vfx.Debuff),
                    b.Def.Name, b.Def.Lasts ? KeywordText.Buff(App.Content, b.Def) : UiText.Get(b.Def.Unit == Convergence.Core.Content.DurationUnit.Turns ? "hud/buff-turns" : "hud/buff-secs", ("text", KeywordText.Buff(App.Content, b.Def)), ("n", b.Remaining)));
                AttachStatusInspect(pip, u.Id, b.Def, b.Remaining);
            }
        }

        private void IdlePrompt(string text)
        {
            var idle = Ui.Text(text, "small gold", panel);
            idle.name = "idle-prompt";
            idle.style.whiteSpace = WhiteSpace.NoWrap; // GG-T2812: one line, the shared Marquee scrolls any overflow
            idle.style.marginBottom = Space.S8;
        }

        private static VisualElement StatusRow(VisualElement parent, string icon, string letter, Color color, string name, string what)
        {
            var row = Ui.El("row", parent);
            var pip = Ui.StatusPip(icon, letter, color, 40, row);
            pip.style.marginRight = Space.S8;
            var t = GlossaryText.Create(GameApp.I?.Content?.TryTerm(name) != null ? $"[{name}] — {what}" : $"{name} — {what}", "tiny", row);
            t.style.whiteSpace = WhiteSpace.Normal; t.style.flexShrink = 1;
            return pip;
        }

        /// <summary>
        /// The aimed ability in the description panel (§9.0, GG-T1823). While aiming: one prompt line ("Fireball: tap a
        /// highlighted foe", GG-T1906); once a target is picked, the confirm card takes the top: on whom and the outcome preview
        /// across the panel's full width, then Cancel and Cast on their own row under it (GG-T1903). Under either, the full card.
        /// </summary>
        private void AbilityInfo(Unit hero, int slot, AbilityDef a)
        {
            bool confirm = PendingTarget.HasValue && TargetingSlot >= 0;
            var col = Ui.El("col", panel);
            col.name = "aim-card";
            col.style.marginBottom = Space.S16;
            if (!confirm)
            {
                var ask = Ui.Text(AimPrompt(a), "small gold", col);
                ask.name = "aim-prompt";
                ask.style.whiteSpace = WhiteSpace.NoWrap; // GG-T2812: one line, the shared Marquee scrolls any overflow
                // GG-T3552: Cancel drops the aim; the move stays on its slot cell.
                var back = RowIcon.IconButton(UiText.Get("battle/cancel"), RowKind.Close, CancelByPlayer, "btn--small", col);
                back.name = "aim-cancel";
                back.style.alignSelf = Align.FlexStart;
                back.style.marginTop = Space.S8;
            }
            else
            {
                var hits = PendingHits(hero, a);
                string who = hits.Count == 0 ? (a.IsTeleport ? UiText.Get("hud/teleport") : UiText.Get("hud/no-one"))
                    : hits.Count == 1 ? (hits[0] == hero ? UiText.Get("hud/on-self", ("name", hero.Name)) : UiText.Get("hud/on", ("names", hits[0].Name)))
                    : UiText.Get("hud/on", ("names", string.Join(", ", hits.Take(3).Select(h => h.Name)) + (hits.Count > 3 ? $" +{hits.Count - 3}" : "")));
                if (a.Mode == TargetMode.PickMulti) who += $" ({multiPicks.Count}/{a.MaxPicks})"; // GG-T2141: the pick counter
                var summary = Ui.Text(who, "small", col);
                summary.name = "confirm-summary";
                summary.style.whiteSpace = WhiteSpace.NoWrap; // GG-T2812: one line, the shared Marquee scrolls any overflow
                OutcomeLines(col, a);
                // Cancel left, Cast right (L7), on their own row under the outcome so it keeps the full width.
                var btns = Ui.El("row", col);
                btns.name = "confirm-buttons";
                btns.style.justifyContent = Justify.SpaceBetween;
                btns.style.marginTop = Space.S8;
                var cancel = RowIcon.IconButton(UiText.Get("battle/cancel"), RowKind.Close, CancelByPlayer, "btn--small", btns);
                cancel.name = "confirm-cancel";
                var ok = RowIcon.IconButton(CommitVerb(a), RowKind.Confirm, ConfirmPending, "btn--primary", btns, confirmTap: false, Art.UiIcon(RowIcon.CommitId(a.Kind)));
                ok.name = "confirm-action";
            }
            InspectCard.Ability(panel, a, state: SlotState(hero, slot, a), battle: State);
        }

        /// <summary>What the aim prompt asks the player to tap: a foe, an ally, a unit or a tile.</summary>
        private static string AimNoun(AbilityDef a) =>
            UiText.Get(!TargetResolver.PicksUnit(a) ? "aim/tile"
            : a.Filter == TargetFilter.EnemyOnly ? "aim/foe"
            : a.Filter == TargetFilter.AllyOnly ? "aim/ally"
            : "aim/unit");

        /// <summary>The same, more than one.</summary>
        private static string AimNouns(AbilityDef a) =>
            UiText.Get(!TargetResolver.PicksUnit(a) ? "aim/tiles"
            : a.Filter == TargetFilter.EnemyOnly ? "aim/foes"
            : a.Filter == TargetFilter.AllyOnly ? "aim/allies"
            : "aim/units");

        /// <summary>The aim prompt line (GG-T1906), per aim mode (GG-T2141).</summary>
        private static string AimPrompt(AbilityDef a)
        {
            switch (TargetResolver.AimOf(a))
            {
                case Aim.Multi: return PanelCopy(PanelState.AimMulti, a: a, n: a.MaxPicks);
                case Aim.Direction: return PanelCopy(PanelState.AimDirection, a: a);
                default: return PanelCopy(PanelState.AimUnit, a: a);
            }
        }

        /// <summary>Every unit the pending pick touches: a PickMulti's picked units (GG-T2141), else the area's catch.</summary>
        private List<Unit> PendingHits(Unit hero, AbilityDef a)
        {
            if (a.Mode != TargetMode.PickMulti || multiPicks.Count == 0) return TargetResolver.Collect(State, a, hero, PendingTarget.Value);
            var hits = new List<Unit>();
            foreach (var c in multiPicks)
            {
                var u = State.UnitAt(c);
                if (u != null && !hits.Contains(u)) hits.Add(u);
            }
            return hits;
        }

        // ─────────────────────────────────────────────────────────────────────────
        // The description panel (§9.0, GG-T1822): from a gutter under the ability bar to the safe bottom
        // ─────────────────────────────────────────────────────────────────────────

        private ScrollView logPage;
        /// <summary>Every combat line this battle (newest last, capped), so the Log survives a rebuild.</summary>
        private const int LogCap = 200;
        private readonly List<(string text, Color color, Texture2D icon)> logLines = new List<(string, Color, Texture2D)>();

        /// <summary>The panel holds one page: the aimed or read ability, a running lesson, or the unit. The Party · Lore · Log tab strip
        /// and window are gone (owner 2026-11-27): the Log page is built and filled off the layout and shown by the pause
        /// menu's Battle log (GG-T1825); a unit's lore lives in the hub's Bestiary and hero sheet (GG-T1826).</summary>
        private void BuildDescriptionPanel(VisualElement root)
        {
            var host = Ui.El("col description-panel", root);
            host.name = "description-panel";
            host.style.position = Position.Absolute;
            host.style.top = DescriptionTop; host.style.bottom = Space.S16; // left/right/top: ApplyStageLayout (the HUD column)
            var win = Ui.Window(null, host, "window--compact description-panel__window");
            win.name = "description-window";
            panel = InfoPage(win, "description");
            // The combat log keeps the old feed's name, so automation that looks for "feed" finds it on the pause menu's Battle log.
            logPage = InfoPage(null, "feed");
            foreach (var (text, color, icon) in logLines) AddLogLine(text, color, icon);
        }

        private static ScrollView InfoPage(VisualElement win, string name)
        {
            var sv = new ScrollView(ScrollViewMode.Vertical) { name = name };
            sv.AddToClassList("list");
            sv.AddToClassList("description-panel__page");
            sv.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            sv.touchScrollBehavior = ScrollView.TouchScrollBehavior.Clamped;
            win?.Add(sv);
            return sv;
        }

        /// <summary>The Party page's skill readout under a hero's card: each bar slot's icon, name, cost or recharge,
        /// and its description. Holding a row reads it in full, like holding the slot.</summary>
        private void SkillReadout(Unit hero)
        {
            if (hero == null || !hero.IsHero) return;
            var head = Ui.Text(UiText.Get("hud/skills"), "small gold", panel);
            head.style.marginTop = Space.S8;
            for (int i = 0; i < hero.Bar.Count && i < BarSlots; i++)
            {
                if (i >= hero.UnlockedSlots || hero.Bar[i].IsEmpty) continue;
                var sl = hero.Bar[i];
                var a = BattleEngine.SlotAbility(State, hero, i);
                if (a == null) continue;
                var row = Ui.El("row", panel);
                row.name = "skill" + i;
                row.style.alignItems = Align.FlexStart;
                row.style.marginBottom = Space.S8;
                var icon = Ui.El("menu-icon", row);
                icon.style.width = icon.style.height = Size.IconM;
                icon.style.marginRight = Space.S16;
                var tex = sl.IsItem ? Art.ItemIcon(sl.ItemId) : null;
                icon.style.backgroundImage = new StyleBackground(tex ?? Art.AbilityIcon(a) ?? Art.Orb);
                var col = Ui.El("col grow", row);
                col.style.flexShrink = 1;
                var line = Ui.El("row", col);
                line.style.alignItems = Align.Center;
                var nm = Ui.Text(sl.IsItem ? App.Content.TryItem(sl.ItemId)?.Name ?? a.Name : a.Name, "small", line);
                nm.style.flexShrink = 1;
                if (a.Kind != AbilityKind.Skill && a.Cost > 0)
                {
                    var abilityCurrency = Ui.Text(AbilityCurrencyText.Points(a.Cost * BattleConfig.AbilityCurrencyPointsPerCost), "small", line);
                    abilityCurrency.style.color = Palette.OnWindow(Palette.Mana);
                    abilityCurrency.style.marginLeft = Space.S8;
                    abilityCurrency.style.flexShrink = 0;
                }
                int cd = hero.Cooldowns.TryGetValue(a.Id, out var c) ? c : 0;
                string when = sl.IsItem ? UiText.Get("hud/item-left", ("n", sl.Charges), ("max", sl.MaxCharges))
                    : a.Kind == AbilityKind.Skill ? (cd > 0 ? UiText.Get("hud/skill-ready-in", ("n", cd)) : a.CooldownTurns > 0 ? UiText.Get("hud/skill-recharge", ("n", a.CooldownTurns)) : UiText.Get("hud/skill"))
                    : a.CastTime > 0 ? UiText.Get("hud/spell-charges", ("secs", a.CastTime.ToString("0.#"))) : UiText.Get("hud/instant");
                var w = Ui.Text(when, "small gold", line);
                w.style.marginLeft = Space.S16;
                w.style.flexShrink = 0;
                if (!string.IsNullOrEmpty(a.Description))
                {
                    var d = GlossaryText.Create(a.Description, "small dim", col);
                    d.style.whiteSpace = WhiteSpace.Normal;
                }
                var ab = a;
                int idx = i;
                InspectCard.Attach(row, body => InspectCard.Ability(body, ab, state: SlotState(hero, idx, ab), battle: State));
            }
        }

        private void AddLogLine(string text, Color color, Texture2D icon = null)
        {
            if (logPage == null) return;
            VisualElement host = logPage;
            if (icon != null)
            {
                // GG-T3564: a line with a lead icon (a DoT tick's skull) is a row: the icon, then the wrapping text.
                host = Ui.El("row", logPage);
                host.style.alignItems = Align.FlexStart;
                var ic = Ui.El("", host);
                ic.pickingMode = PickingMode.Ignore;
                ic.style.width = ic.style.height = Size.IconS;
                ic.style.flexShrink = 0;
                ic.style.marginRight = Space.S8;
                ic.style.backgroundImage = new StyleBackground(icon);
                ic.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            }
            var l = Ui.Text(text, "small", host);
            if (icon != null) { l.style.flexShrink = 1; l.style.flexGrow = 1; }
            // GG-T525: a line's colour (a team's, an element's, mana blue) is lifted until it reads at 4.5:1 on the window.
            l.style.color = Palette.OnWindow(color);
            l.style.whiteSpace = WhiteSpace.Normal;
            l.style.marginBottom = Space.S4;
            while (logPage.contentContainer.childCount > LogCap) logPage.contentContainer.RemoveAt(0);
        }

        /// <summary>Newest at the bottom: pin the log to its end once the new line has been laid out.</summary>
        private void ScrollLogToEnd()
        {
            if (logPage == null) return;
            logPage.schedule.Execute(() => logPage.scrollOffset = new Vector2(0f, Mathf.Max(0f, logPage.contentContainer.layout.height - logPage.contentViewport.layout.height)));
        }
    }
}
