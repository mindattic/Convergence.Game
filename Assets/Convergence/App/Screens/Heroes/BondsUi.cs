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
    /// <summary>Trust and cohesion as the Heroes pages show them: <see cref="BondsPage"/>'s Trust meter and top bonds, and
    /// <see cref="CohesionPage"/>'s pair lines, so every bond reads without a debug tool.</summary>
    internal static class BondsUi
    {
        private const int TopBonds = 3;

        /// <summary>A hero's Trust block (value, tier pips, the next tier's payoff) and the hero's three strongest
        /// bonds. Nothing for a hero without Trust (a domesticated monster, a mercenary).</summary>
        public static void TrustAndBonds(ContentDb c, SaveData s, string classId, VisualElement parent)
        {
            if (!Bonds.HasTrust(s, classId)) return;
            var block = Ui.El("col", parent);
            block.name = "status-trust";
            Ui.Section(UiText.Get("bonds/trust"), block);
            int trust = Bonds.Trust(s, classId), tier = Bonds.TrustTier(s, classId);
            var head = Ui.El("row", block);
            head.style.alignItems = Align.Center;
            Ui.Caption(UiText.Get("bonds/tier-trust", ("tier", tier), ("n", trust), ("max", BondsConfig.Max)), head, "gold").style.marginRight = Space.S16;
            TierPips(tier, head);
            // GG-T2786: the tier line, pips and meter explain a hero's Trust (hero-trust; glossary 'trust' is a Wanderer's).
            var trustTerm = GameApp.I?.Content?.TryTerm("hero-trust");
            Ui.TapTip(head, Ui.WithLive(trustTerm, UiText.Get("bonds/now", ("tier", tier), ("n", trust), ("max", BondsConfig.Max))));
            var gauge = Ui.TapTip(Ui.Gauge(trust / (float)BondsConfig.Max, block), Ui.WithLive(trustTerm, UiText.Get("bonds/now", ("tier", tier), ("n", trust), ("max", BondsConfig.Max))));
            var meter = gauge.Q("fill");
            meter.RemoveFromClassList("gauge-fill--mid"); meter.RemoveFromClassList("gauge-fill--low"); // low Trust is not a warning
            Ui.Para(NextTrustPayoff(tier), block, "dim").name = "status-trust-next";

            var bondsBlock = Ui.El("col", parent);
            bondsBlock.name = "status-bonds";
            Ui.Section(UiText.Get("bonds/bonds"), bondsBlock);
            var top = s.Roster.Select(x => x.ClassId)
                .Where(id => Bonds.Key(id) != Bonds.Key(classId) && Bonds.HasCohesion(s, id))
                .Select(id => (id, value: Bonds.Cohesion(s, classId, id)))
                .Where(p => p.value > 0)
                .OrderByDescending(p => p.value).ThenBy(p => p.id)
                .Take(TopBonds).ToList();
            if (top.Count == 0) { Ui.Para(UiText.Get("bonds/none"), bondsBlock, "dim"); return; }
            var row = Ui.El("row", bondsBlock);
            row.style.alignItems = Align.FlexStart;
            foreach (var (id, value) in top)
            {
                var col = Ui.El("col", row);
                col.name = "status-bond-" + id;
                col.style.flexGrow = 1; col.style.flexBasis = 0; col.style.minWidth = 0;
                col.style.alignItems = Align.Center;
                Ui.Thumb(id, col, Kit.Avatar);
                var name = Ui.Marquee(Ui.Caption(HeroNames.Short(c, s, id), col), grow: false);
                name.style.unityTextAlign = TextAnchor.MiddleCenter;
                Ui.Caption(UiText.Get("bonds/tier", ("n", Bonds.Tier(value))), col, Bonds.Tier(value) > 0 ? "gold" : "dim");
            }
        }

        /// <summary>What the next Trust tier pays, in one line (the top tier says what it holds).</summary>
        private static string NextTrustPayoff(int tier)
        {
            string perTier = UiText.Get("bonds/per-tier", ("crit", (BattleConfig.CritPerTrustTier * 100f).ToString("0")), ("evasion", (BattleConfig.EvasionPerTrustTier * 100f).ToString("0")));
            if (tier >= BondsConfig.MaxTier)
                return UiText.Get("bonds/top", ("per", perTier));
            int next = tier + 1;
            var parts = new List<string> { perTier };
            if (next == BattleConfig.ResolveTier) parts.Add(UiText.Get("bonds/resolve"));
            if (Array.IndexOf(BondsConfig.TrustSceneTiers, next) >= 0) parts.Add(UiText.Get("bonds/scene"));
            return UiText.Get("bonds/next", ("tier", next), ("n", Bonds.Floor(next)), ("payoff", string.Join(", ", parts)));
        }

        /// <summary>One pip per tier, the reached ones lit gold.</summary>
        private static void TierPips(int tier, VisualElement parent)
        {
            var row = Ui.El("row", parent);
            row.pickingMode = PickingMode.Ignore;
            for (int t = 1; t <= BondsConfig.MaxTier; t++)
            {
                var p = Ui.Text("", "pip", row);
                p.style.backgroundColor = t <= tier ? Palette.Gold : Palette.Ink.WithA(0.6f);
                if (t > tier) p.style.opacity = 0.5f;
            }
        }

        /// <summary>The party's pairs above tier 0, strongest first (GG-T1970: a grid of zeros told nobody anything).</summary>
        public static List<(string A, string B, int Tier)> Pairs(SaveData s)
        {
            var ids = s.Party.Where(id => Bonds.HasCohesion(s, id)).ToList();
            return ids.SelectMany((a, i) => ids.Skip(i + 1).Select(b => (A: a, B: b, Tier: Bonds.CohesionTier(s, a, b))))
                .Where(p => p.Tier > 0)
                .OrderByDescending(p => p.Tier).ToList();
        }

        /// <summary>The Cohesion page's lines: one per pair ("Knight + Cleric · tier 2"), gold from the Duo tier.</summary>
        public static void PairLines(ContentDb c, SaveData s, List<(string A, string B, int Tier)> pairs, VisualElement parent)
        {
            foreach (var (a, b, tier) in pairs)
            {
                var line = Ui.Caption(UiText.Get("bonds/pair", ("a", HeroNames.Short(c, s, a)), ("b", HeroNames.Short(c, s, b)), ("tier", tier), ("max", BondsConfig.MaxTier)),
                    parent, tier >= BondsConfig.DuoTier ? "gold" : "good");
                HeroNameUi.Fit(HeroNameUi.Fit(line, s.Hero(a)), s.Hero(b));
                line.name = "party-pair-" + Bonds.PairKey(a, b);
            }
        }
    }
}
