using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    public sealed class BestiaryScreen : HubPage
    {
        private string selected;
        public override string Id => "bestiary";
        protected override string Title => UiText.Get("camp/tile/bestiary");

        /// <summary>The creature the detail shows (GG-T925: the Codex opens a linked foe here).</summary>
        internal string Selected { get => selected; set => selected = value; }

        protected override void BuildBody(VisualElement body) => BuildGrid(body);

        /// <summary>The grid and detail into <paramref name="body"/>: this screen's own body, and the Codex's Foes tab
        /// (GG-T925), which embeds it rather than copying it. <paramref name="onPick"/> hears each creature opened;
        /// <paramref name="isNew"/> puts the New badge on a seen creature's card until it is opened.
        /// GG-T1975: grouped by region (<see cref="BestiaryRegions"/>), each headed "3/12 met"; a region's unmet foes are one
        /// "?" card with their count, never a wall of silhouettes.</summary>
        internal void BuildGrid(VisualElement body, Action<string> onPick = null, Func<string, bool> isNew = null)
        {
            bool Met(ClassDef d) => S.Bestiary.TryGetValue(d.Id, out var b) && b.Seen;
            var regions = BestiaryRegions.Group(C);
            int total = regions.Sum(r => r.Foes.Count), met = regions.Sum(r => r.Foes.Count(Met));
            var grid = Ui.ListPanel(body, UiText.Get("bestiary/met", ("n", met), ("total", total)), out var scroll, "bestiary-grid");
            var detail = Ui.DetailPanel(body);
            var sections = new List<(VisualElement Box, List<VisualElement> Cells)>();
            foreach (var (theme, foes) in regions)
            {
                string key = theme?.Id ?? "elsewhere", place = theme?.Name ?? UiText.Get("bestiary/elsewhere");
                var seen = foes.Where(Met).ToList();
                Ui.Section(UiText.Get("bestiary/region-met", ("place", place), ("n", seen.Count), ("total", foes.Count)), grid).name = "beast-region-" + key;
                var box = Ui.El(null, grid);
                box.name = "beast-cells-" + key;
                foreach (var e in seen)
                {
                    var def = e;
                    var entry = S.Bestiary[e.Id];
                    var t = Ui.Thumb(e.Id, box, thumbOnly: true); // GG-T1210: 100+ cards, baked thumbs only
                    t.name = "beast-" + e.Id;
                    if (isNew != null && isNew(e.Id)) RowIcon.Badge(t, RowKind.New, "bestiary-new", acts: true); // GG-T2791
                    t.AddToClassList("card-tap");
                    Ui.Tappable(t, () => { selected = def.Id; Show(detail, def, entry); RowIcon.ClearBadge(t); onPick?.Invoke(def.Id); });
                }
                int unmet = foes.Count - seen.Count;
                if (unmet > 0)
                {
                    var q = Ui.El("thumb", box);
                    q.name = "beast-unmet-" + key;
                    q.style.alignItems = Align.Center;
                    q.style.justifyContent = Justify.Center;
                    var count = Ui.Caption(UiText.Get("bestiary/to-meet", ("n", unmet)), q, "dim"); // GG-T3843: two centred lines fill the one thumbnail size
                    count.style.whiteSpace = WhiteSpace.Normal;
                    count.style.unityTextAlign = TextAnchor.MiddleCenter;
                    q.AddToClassList("card-tap");
                    Ui.Tappable(q, () => { selected = null; ShowUnmet(detail, place, theme != null, unmet); });
                }
                sections.Add((box, box.Children().ToList()));
            }
            var laidCols = sections.Select(_ => -1).ToArray();
            // Listen on the viewport, not the ScrollView: the vertical scroller appears only after the cells fill it,
            // shrinking the viewport without resizing the ScrollView, so a ScrollView listener never re-lays the grid.
            scroll.contentViewport.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                // The content viewport (inside the ScrollView's border, padding and scroller) is what the rows really get.
                float w = scroll.contentViewport.layout.width - grid.resolvedStyle.paddingLeft - grid.resolvedStyle.paddingRight;
                for (int i = 0; i < sections.Count; i++)
                    laidCols[i] = EvenGrid(sections[i].Box, sections[i].Cells, w, 160f, Space.S24, laidCols[i]);
            });
            if (selected != null && C.TryClass(selected) is ClassDef sel) { Show(detail, sel, S.Bestiary.TryGetValue(selected, out var se) ? se : null); onPick?.Invoke(selected); }
            else Ui.Empty(UiText.Get("bestiary/tap"), detail);
        }

        /// <summary>The detail for a region's "?" card: how many of its foes are still unmet, and where to meet them.</summary>
        private static void ShowUnmet(VisualElement w, string place, bool region, int unmet)
        {
            w.Clear();
            Ui.Heading(UiText.Get("bestiary/unknown"), w, "dim");
            Ui.Para(region ? UiText.Get(unmet == 1 ? "bestiary/unmet-region-one" : "bestiary/unmet-region", ("n", unmet), ("place", place))
                : UiText.Get(unmet == 1 ? "bestiary/unmet-outside-one" : "bestiary/unmet-outside", ("n", unmet)), w, "dim").name = "beast-unmet-text";
        }

        /// <summary>Fits as many cells of about <paramref name="target"/> px as the width allows, then stretches them so the
        /// left, right and between-cell gutters are all exactly <paramref name="gap"/> (POL-C1/C8): no ragged right edge.
        /// Cells go into explicit row containers (never wrap), so every row has exactly the same count and edges.
        /// Returns the column count laid out; a call with the same count only resizes.</summary>
        private static int EvenGrid(VisualElement grid, List<VisualElement> cells, float width, float target, float gap, int laidCols)
        {
            float w = width - grid.resolvedStyle.paddingLeft - grid.resolvedStyle.paddingRight;
            if (float.IsNaN(w) || w <= target) return laidCols;
            int cols = Mathf.Max(1, Mathf.FloorToInt((w - gap) / (target + gap)));
            // Exact (unfloored) size: flooring dumped the remainder on the right edge, a ragged gutter (POL-C8).
            float size = (w - gap * (cols + 1)) / cols - 0.01f;
            if (cols != laidCols)
            {
                grid.Clear();
                VisualElement row = null;
                for (int i = 0; i < cells.Count; i++)
                {
                    if (i % cols == 0)
                    {
                        row = new VisualElement { name = "grid-row" };
                        row.style.flexDirection = FlexDirection.Row;
                        Ui.Pad(row, left: gap / 2f, right: gap / 2f);
                        Ui.Margin(row, top: i == 0 ? gap / 2f : 0);
                        grid.Add(row);
                    }
                    row.Add(cells[i]);
                }
                // Pad a short last row with invisible fillers so its cells stay the same size as every other row's.
                for (int i = cells.Count % cols; i > 0 && i < cols; i++)
                {
                    var filler = new VisualElement { name = "grid-filler", pickingMode = PickingMode.Ignore };
                    filler.style.visibility = Visibility.Hidden;
                    filler.style.flexBasis = 0; filler.style.flexGrow = 1; filler.style.flexShrink = 1;
                    Ui.Margin(filler, left: gap / 2f, right: gap / 2f);
                    row.Add(filler);
                }
            }
            foreach (var t in cells)
            {
                // Flex shares the row exactly (equal grow, zero basis): a fixed width computed here drifted wider than the row
                // by the cells' own borders and min sizes, leaving a ragged right edge. Height follows the computed size.
                t.style.width = StyleKeyword.Auto; t.style.minWidth = 0; t.style.maxWidth = StyleKeyword.None;
                t.style.flexBasis = 0; t.style.flexGrow = 1; t.style.flexShrink = 1;
                t.style.height = size;
                Ui.Margin(t, gap / 2f, gap / 2f, gap / 2f, gap / 2f);
            }
            return cols;
        }

        /// <summary>The detail panel (§25.11, GG-T290): name and description once Seen, then each knowledge row in the order
        /// defeats unlock it — elements (first defeat, GG-T3497), Speed, HP and stats, abilities — with a locked row reading "???" and a hint
        /// naming how many more defeats the next one takes.</summary>
        private void Show(VisualElement w, ClassDef d, BestiaryEntry e)
        {
            w.Clear();
            if (e == null || !e.Seen) { Ui.Heading(UiText.Get("bestiary/unknown"), w, "dim"); return; }
            int tier = BestiaryKnowledge.Tier(e);
            var top = Ui.El("row", w);
            Ui.Heading(d.Name, top, "grow");
            Ui.Caption(UiText.Get("bestiary/defeated", ("n", e.Defeated)), top, "gold");
            if (!string.IsNullOrEmpty(d.Description)) GlossaryText.Create(d.Description, "kit-text", w);
            if (!string.IsNullOrEmpty(d.Lore) && d.Lore != d.Description) GlossaryText.Create(d.Lore, "kit-text dim", w);
            var card = BestiaryKnowledge.CardText(d, BestiaryKnowledge.KnowsWeaknesses(e) || d.RevealResistances);
            if (card.Length > 0) GlossaryText.Create(card, "kit-text", w).name = "beast-card"; // GG-T3735: what it does and what beats it, once met
            Fact(w, "beast-known", UiText.Get("bestiary/known"), Known(tier));
            if (d.Heavy) GlossaryText.Create(Convergence.Core.Rules.KeywordText.HeavyLine(C), "kit-text gold", w).name = "beast-heavy"; // GG-T892: its keyword and counters, once seen
            if (d.HasTag(Convergence.Core.Content.ClassDef.AgileTag)) GlossaryText.Create(Convergence.Core.Rules.KeywordText.AgileLine(C), "kit-text gold", w).name = "beast-agile"; // GG-T3547: it dodges pincers, and its one counter
            if (d.DropTable != null && C.DropTables.TryGetValue(d.DropTable, out var drops) && drops.Entries.Count > 0)
            {
                var names = drops.Entries.OrderByDescending(x => x.Chance).Select(de => C.TryItem(de.Item)).Where(it => it != null)
                    .Select(it => Palette.Tag(it.Name, Palette.Rarity(it.Rarity)));
                Ui.Field(UiText.Get("bestiary/drops"), string.Join(",  ", names), w, null, "beast-drops").Q<Label>("value").enableRichText = true;
            }
            Fact(w, "beast-elements", UiText.Get("bestiary/elements"), BestiaryKnowledge.KnowsWeaknesses(e) || d.RevealResistances ? BestiaryKnowledge.ElementLine(C, d) : null);
            Fact(w, "beast-speed", UiText.Get("bestiary/speed"), tier >= BestiaryKnowledge.Speed ? UiText.Get("bestiary/spd", ("n", d.BaseStats.Speed.ToString("0"))) : null);
            Fact(w, "beast-stats", UiText.Get("bestiary/stats"), tier >= BestiaryKnowledge.Stats
                ? UiText.Get("bestiary/hp-at-1", ("hp", Formulas.MaxHp(d.BaseStats, 1))) + "  ·  " + Ui.StatLine(Formulas.StatsAtLevel(d, 1)).Replace("\n", "  ") + "  ·  " + UiText.Get("bestiary/eva", ("n", Formulas.Evasion(Formulas.StatsAtLevel(d, 1)).ToString("0"))) : null);
            Fact(w, "beast-abilities", UiText.Get("bestiary/abilities"), tier >= BestiaryKnowledge.Abilities ? "" : null);
            if (tier >= BestiaryKnowledge.Abilities)
            {
                var kit = Ui.KitTraits(C, d);
                if (kit.Length > 0) GlossaryText.Create(kit, "kit-text gold", w);
                // What it does standing in a pincer chain (GG-T307, §1.2.3): every foe has its own support, read at this tier.
                GlossaryText.Create(Convergence.Core.Rules.SupportText.Describe(C, d.Support, named: true), "kit-text gold", w).name = "beast-support";
                // Its abilities as chips: hold one to read it whole (GG-T252).
                var ids = d.Abilities.Concat(string.IsNullOrEmpty(d.ChargeAbility) ? Enumerable.Empty<string>() : new[] { d.ChargeAbility }).Distinct();
                var chips = Ui.El("row", w);
                chips.style.flexWrap = Wrap.Wrap;
                foreach (var id in ids)
                {
                    if (!(C.TryAbility(id) is AbilityDef ab) || string.IsNullOrEmpty(ab.Name)) continue;
                    var chip = Ui.El("row", chips);
                    chip.name = "beast-ability-" + ab.Id;
                    chip.style.alignItems = Align.Center;
                    chip.style.minHeight = Kit.Row;
                    Ui.Margin(chip, right: Space.S24);
                    var icon = Art.AbilityIcon(ab);
                    if (icon != null) { var ic = Ui.El("menu-icon", chip); ic.style.backgroundImage = new StyleBackground(icon); }
                    Ui.Name(ab.Name, chip);
                    InspectCard.Attach(chip, b => InspectCard.Ability(b, ab), tap: true); // GG-T450: chips have no other tap
                }
                Ui.Para(Convergence.Core.Rules.EnemyPlanner.Describe(C, d.Targeting != Targeting.Auto ? d.Targeting : d.BaseStats.Intelligence >= 14 ? Targeting.Weakest : d.Tags.Contains("Sentient") ? Targeting.Threat : Targeting.Closest), w, "warn");
                Ui.Para(Convergence.Core.Rules.EnemyPlanner.DescribeBrain(C, d.Brain), w);
            }
            var hint = BestiaryKnowledge.Hint(C, e);
            if (hint != null) Ui.Para(hint, w, "dim").name = "beast-hint";
        }

        /// <summary>How much of it the Bestiary knows, by the highest tier reached.</summary>
        private static string Known(int tier) =>
            tier >= BestiaryKnowledge.Abilities ? UiText.Get("bestiary/known-all") : tier >= BestiaryKnowledge.Stats ? UiText.Get("bestiary/known-stats")
            : tier >= BestiaryKnowledge.Speed ? UiText.Get("bestiary/known-speed") : tier >= BestiaryKnowledge.Elements ? UiText.Get("bestiary/known-elements") : UiText.Get("bestiary/known-name");

        /// <summary>One knowledge row: its label, then the value, or "???" while <paramref name="value"/> is still locked (null).</summary>
        private static void Fact(VisualElement w, string name, string label, string value)
        {
            Ui.Field(label, value ?? UiText.Get("common/unknown"), w, value == null ? "dim" : null, name);
        }
    }
}
