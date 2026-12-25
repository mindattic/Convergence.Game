using System;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>One hero's Status page (§25.0, GG-T435, GG-T3820): who the hero is, HP, level and stats on one phone screen, over a row
    /// for each longer read: Bonds, Armor Sets, Proficiencies and Lore.</summary>
    internal sealed class StatusTab : HeroTab
    {
        public override string Id => "status";

        public override void BuildBody(VisualElement body)
        {
            var h = Hero;
            var def = C.Class(h.ClassId);
            var u = Progression.Preview(C, h);

            // It scrolls inside itself, so a large Text size never pushes a row off the screen (GG-T48).
            var sheet = Ui.ListPanel(body, null, "status-sheet");
            if (Features.HeroRename) HeroNameUi.StatusHeader(C, S, h, sheet); // GG-T3754
            // GG-T48: the build summary, the class and its role, read off the numbers below.
            Ui.Para(Progression.BuildSummary(C, h), sheet, "gold");
            var top = Ui.El("row", sheet);
            top.style.alignItems = Align.FlexStart;
            var artCol = Ui.El("col", top);
            artCol.style.alignItems = Align.Center;
            var art = Ui.El("thumb", artCol);
            art.name = "hero-thumb";
            art.style.width = art.style.height = Size.PortraitW;
            Ui.PortraitThumb(art, h.ClassId);
            Ui.Tappable(art, () => ArtPreview.Open(h.ClassId), null); // GG-T1804: the full art is one tap away
            // GG-T532: a class with male art can switch looks here any time (the same picker as on joining).
            if (!h.Domesticated && Art.HasMaleArt(h.ClassId))
            {
                var look = RowIcon.IconButton(UiText.Get("hero/change-look"), RowKind.Hero, () => VariantPicker.Change(h, Refresh), "btn--small", artCol);
                look.name = "hero-look";
                Ui.Margin(look, top: Space.S24);
            }
            var stats = Ui.ShrinkCol(top);
            Ui.Margin(stats, left: Space.S24);
            int hp = h.Hp > 0 ? Math.Min(h.Hp, u.MaxHp) : u.MaxHp;
            Ui.RoleBadge(Ui.RoleOf(h, def), stats).style.alignSelf = Align.FlexStart;
            var hpLine = RowIcon.Line("stat-hp", stats);
            Ui.Heading(UiText.Get("hero/hp", ("n", hp), ("max", u.MaxHp)), hpLine);
            // GG-T2748 (§34.7): a wounded hero's HP carries a "−20%" pip and the bar a dark end segment; either explains on tap.
            TrueWoundUi.Pip(hpLine, C, h, u.MaxHp);
            TrueWoundUi.Gauge(stats, C, h, hp, u.MaxHp);
            var (lvl, into) = Formulas.LevelFromTotalXp(h.TotalXp);
            Ui.Heading(UiText.Get("hero/level", ("n", lvl)), RowIcon.Line("stat-level", stats), "gold");
            Ui.Caption(UiText.Get("hero/next-xp", ("n", Formulas.XpToNext(lvl) - into)), RowIcon.Line("cur-xp", stats), "dim");

            // GG-T48: base (pre-gear) vs. gear-bought vs. total, instead of just the effective total. GG-T3631: the Skill Hex
            // column is gone; its stats are in the class's level growth, so Base carries them.
            var baseStats = u.LevelStats;
            var eff = u.Effective;
            float statCol = Size.ColumnL * 1.15f;
            var statHead = Ui.El("row", stats);
            statHead.name = "status-stat-head";
            Ui.Caption("", statHead).style.width = HeroIcons.StatColumn;
            Ui.Caption(UiText.Get("hero/base"), statHead, "dim").style.width = statCol;
            Ui.Caption(UiText.Get("hero/gear"), statHead, "dim").style.width = statCol;
            Ui.Caption(UiText.Get("hero/total"), statHead, "dim").style.width = statCol;
            void Delta(VisualElement r, float d, float w) =>
                Ui.Caption(Math.Abs(d) < 0.05f ? "—" : $"{(d > 0 ? "+" : "")}{d:0}", r, d > 0.05f ? "good" : d < -0.05f ? "bad" : "dim").style.width = w;
            void Stat(string n, float b, float t)
            {
                var r = Ui.El("row", stats);
                HeroIcons.StatLabel(n, r, HeroIcons.StatColumn);
                Ui.Caption($"{b:0}", r, "dim").style.width = statCol;
                Delta(r, t - b, statCol);
                Ui.Name($"{t:0}", r).style.width = statCol;
            }
            foreach (var (id, _) in Stats.Ids) Stat(id, baseStats.Get(id), eff.Get(id));

            string hero = h.ClassId;
            if (Bonds.HasTrust(S, hero)) // a tamed monster and a mercenary have none
                Row(sheet, "bonds", RowKind.Hero, UiText.Get("bonds/bonds"), UiText.Get("hero/page/trust", ("n", Bonds.TrustTier(S, hero))), () => new BondsPage(hero));
            Row(sheet, "armor-sets", RowKind.Item, UiText.Get("hero/armor-sets"), Ui.Count(Equipment.WornSets(C, h).Count), () => new ArmorSetsPage(hero));
            Row(sheet, "proficiencies", RowKind.Ability, UiText.Get("hero/proficiencies"), Ui.Count(Progression.KnownProficiencies(C, h).Count), () => new ProficienciesPage(hero));
            Row(sheet, "lore", RowKind.Lore, UiText.Get("hero/lore"), "", () => new LorePage(hero));
        }

        private static void Row(VisualElement list, string name, RowKind icon, string label, string value, Func<GameScreen> page)
        {
            var row = Ui.MenuRow(label, value, () => App.Router.Push(page()), list);
            row.name = "status-open-" + name;
            row.KindIcon(icon);
        }
    }
}
