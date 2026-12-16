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
    /// <summary>The Blacksmith's Forge (Forge and Upgrade) or Repair (Repair and Salvage), opened from his vendor menu
    /// (<see cref="BlacksmithPage"/>, GG-T2224).</summary>
    public sealed class BlacksmithScreen : HubPage
    {
        private const int ForgeTab = 0, UpgradeTab = 1, SalvageTab = 2, RepairTab = 3;
        private readonly bool forging;
        private int tab;
        private RecipeDef selected;

        public BlacksmithScreen(bool forging = false)
        {
            this.forging = forging;
            tab = forging ? ForgeTab : RepairTab;
        }

        public override string Id => forging ? "smith-forge" : "blacksmith";
        protected override string Title => forging ? UiText.Get("vendor/blacksmith/forge") : UiText.Get("vendor/blacksmith/repair");
        protected override string Backdrop => "cave";
        protected override string Subtitle => $"{Facilities.Current(C, S, CraftStation.Forge)} · {StationProgress.ShortText(S, StationKind.Blacksmith)}";
        protected override bool SubtitleInBody => true;
        /// <summary>The Forge tab has its own tip, the first forge (GG-T177), then the first armor once the weapon is made
        /// (GG-T178); Repair and Salvage keep the Blacksmith's.</summary>
        protected override string TipStation => tab == UpgradeTab ? null : tab != ForgeTab ? CampNpcs.Blacksmith
            : Forging.ArmorStep(S) ? Forging.ArmorTipStation : Forging.TipStation;

        protected override void BuildBody(VisualElement body)
        {
            // GG-T175 (§25.0.4): he joins to mend worn gear, so Repair is his only open trade at first; Forge (dimmed on his
            // menu) and Salvage are dimmed and say when they arrive.
            bool workshop = CampUnlocks.SmithWorkshopOpen(S);
            if (!workshop) tab = RepairTab;
            int[] tabs = forging && workshop ? new[] { ForgeTab, UpgradeTab } : new[] { RepairTab, SalvageTab };
            string[] names = tabs[0] == ForgeTab ? new[] { UiText.Get("vendor/blacksmith/forge"), UiText.Get("vendor/blacksmith/upgrade") } : new[] { UiText.Get("vendor/blacksmith/repair"), UiText.Get("vendor/blacksmith/salvage") };
            Ui.Tabs(names, Array.IndexOf(tabs, tab), i => { tab = tabs[i]; selected = null; Refresh(); }, body,
                i => !workshop && tabs[i] != RepairTab, _ => App.Toast(CampUnlocks.SmithWorkshopHint(App.Content)));
            var list = Ui.ListPanel(body);
            var detail = Ui.DetailPanel(body);
            // GG-T177 (§25.0.6): until the first forge is made, the Forge opens on the starter weapon its tip walks.
            // GG-T178 (§25.0.7): once it's made (the starter still selected), it moves on to the first armor piece.
            if (tab == 0 && (selected == null || (Forging.IsStarter(selected) && Forging.Done(S))))
                selected = Forging.First(C, S)?.Recipe ?? Forging.FirstArmor(C, S)?.Recipe ?? selected;
            if (tab <= 1) RecipeList(list, detail, C, S, CraftStation.Forge, tab == 1, selected, r => selected = r, this);
            else if (tab == 2) SalvageList(list, detail);
            else RepairList(list, detail);
        }

        /// <summary>The station's recipe rows over its detail pane. <paramref name="onPick"/> keeps the page's own selection in
        /// step with the row the player taps, so a Craft/Brew (which rebuilds the page) stays on that recipe — and the list
        /// scrolls back to it — instead of jumping to the first or guided one.</summary>
        internal static void RecipeList(VisualElement list, VisualElement detail, ContentDb c, SaveData s, CraftStation station, bool upgrades, RecipeDef selected, Action<RecipeDef> onPick, HubPage page)
        {
            var recipes = Crafting.Recipes(c, station).Where(r => (r.BaseItem != null) == upgrades).ToList();
            if (station == CraftStation.Enchant) recipes = Crafting.Recipes(c, station).ToList();
            // Recipe discovery (§24.6.2, GG-T36): undiscovered recipes are hidden, except a "???" tease
            // for ones the player is exactly one input away from.
            // Armor-set recipes open after the first forge (GG-T178, §25.0.7).
            // GG-T538 (§25.0.10): the Forge and Alchemy lists also grow with progress (VendorTiers.RecipeOpen).
            var visible = recipes.Where(r => Forging.ArmorOpen(c, s, r) && VendorTiers.RecipeOpen(c, s, r) && (RecipeDiscovery.IsDiscovered(s, r) || RecipeDiscovery.OneAwayMissing(s, r) != null)).ToList();
            // GG-T432 (§25.12.2): the station's next facility level, bought right here (also a card on the Caravan screen).
            if (Facilities.Next(c, s, station) is CaravanLevel nextFacility)
            {
                var build = Ui.MenuRow(UiText.Get("vendor/build-name", ("name", nextFacility.Name)), Ui.Gold(nextFacility.Cost), () => ShowFacility(detail, c, s, station, page), list); // GG-T2783: its Build commits in the detail
                build.name = "facility-build";
                build.KindIcon(RowKind.Station); // GG-T746 (§26.7)
            }
            // GG-T538: the station's next rank, in forges or brews ("Journeyman at 150 XP: 40/150, about 8 more brews").
            if (VendorTiers.Gated(recipes.FirstOrDefault()) && VendorTiers.NextRankLine(s, Crafting.StationFor(station)) is string rankLine)
                Ui.Note(rankLine, list).name = "rank-next";
            if (visible.Count == 0) Ui.Empty(UiText.Get("vendor/no-recipes"), list);
            RecipeDef sel = selected;
            // GG-T198: two discovered recipes can share a Result (the old Slime Gel brew and the new Empty Bottle
            // brew, GG-T176) and otherwise look identical in the list apart from price. When that happens, name
            // each row's key inputs so a player can tell them apart without opening both.
            var resultCounts = visible.Where(x => RecipeDiscovery.IsDiscovered(s, x)).GroupBy(x => x.Result)
                .ToDictionary(g => g.Key, g => g.Count());
            // GG-T2021: what can be made right now comes first, each with the station's verb as a chip; everything else
            // (short of inputs or gold, rank- or facility-locked, or a "???" tease) follows under one section.
            string verb = station == CraftStation.Alchemy ? UiText.Get("camp/verb/brew") : station == CraftStation.Enchant ? UiText.Get("camp/verb/enchant") : UiText.Get("camp/verb/craft");
            var ready = visible.Where(r => Crafting.CanCraftNow(c, s, r)).ToList();
            var rest = visible.Where(r => !Crafting.CanCraftNow(c, s, r)).ToList();
            foreach (var r in ready) AddRow(r, true);
            if (rest.Count > 0)
                Ui.Section(station == CraftStation.Alchemy ? UiText.Get("vendor/need-ingredients") : UiText.Get("vendor/need-materials"), list).name = "recipes-need";
            foreach (var r in rest) AddRow(r, false);
            void AddRow(RecipeDef r, bool can)
            {
                var rec = r;
                VisualElement row;
                if (RecipeDiscovery.IsDiscovered(s, r))
                {
                    var result = c.Item(r.Result);
                    bool tierLocked = !Crafting.IsUnlocked(s, r), facilityLocked = !Facilities.Allows(c, s, r);
                    bool locked = tierLocked || facilityLocked;
                    string nameOverride = resultCounts[r.Result] > 1 ? $"{result.Name} — {InputSummary(c, r)}" : null;
                    string lockLabel = tierLocked ? StationProgress.TierName(r.Tier) : Facilities.NeededName(c, r);
                    row = ItemUi.Row(result, locked ? lockLabel : Ui.Gold(r.Gold), () => { onPick?.Invoke(rec); ShowRecipe(detail, c, s, rec, page); }, list, true, false, nameOverride);
                    row.name = "recipe-" + r.Id;
                    if (locked) RowIcon.Prefix(row.Q<Label>("value"), "chrome-locked");
                    if (can) ReadyChip(row, verb);
                    else row.style.opacity = Dim.Row;
                }
                else
                {
                    var missing = RecipeDiscovery.OneAwayMissing(s, r);
                    var missingItem = c.TryItem(missing.Item);
                    row = Ui.MenuRow("???", UiText.Get("vendor/missing", ("item", missingItem?.Name ?? missing.Item)), () => { onPick?.Invoke(rec); ShowRecipe(detail, c, s, rec, page); }, list);
                    row.KindIcon(RowKind.Item); // GG-T717: an undiscovered result shows the Item emblem
                    row.style.opacity = Dim.Row;
                }
                row.AddToClassList("menu-row--compact");
                if (sel == r)
                {
                    Ui.Select(row);
                    var picked = row;
                    var scroll = list.GetFirstAncestorOfType<ScrollView>();
                    bool scrolled = false;
                    if (scroll != null)
                        scroll.RegisterCallback<GeometryChangedEvent>(_ => { if (!scrolled && picked.layout.height > 0) { scrolled = true; scroll.ScrollTo(picked); } });
                }
            }
            if (VendorTiers.Gated(recipes.FirstOrDefault())) ComingLater(list, detail, c, s, station, recipes, visible);
            if (sel != null && visible.Contains(sel)) ShowRecipe(detail, c, s, sel, page);
            else if (sel != null && !VendorTiers.RecipeOpen(c, s, sel)) ShowLocked(detail, c, s, sel, LockReason(c, s, sel));
            else if (sel != null) ShowRecipe(detail, c, s, sel, page);
            else Ui.Empty(UiText.Get("vendor/pick-recipe"), detail);
        }

        /// <summary>The "Brew" / "Craft" / "Enchant" chip at the end of a recipe row the player can make right now (GG-T2021):
        /// the kit chip with the Ready icon, its label and rim in the bright Good green, well over 4.5:1 (GG-T1863).</summary>
        internal static void ReadyChip(VisualElement row, string verb) =>
            Ui.TapTip(Ui.Chip(verb, row, RowKind.Cleared, tone: "good", name: "recipe-chip"), "recipe-ready", acts: true).AddToClassList("kit-chip--good"); // GG-T2791: the row acts, so a long-press

        /// <summary>GG-T538 (§25.0.10): the next tier, shown locked at the foot of the list. Up to
        /// <see cref="VendorTiers.PreviewRows"/> recipes from the next rank (a locked "Journeyman") and from the next progress tier
        /// (a locked "The Lantern Road III"), with a count of the rest, so the player sees what is coming and what opens it.</summary>
        private static void ComingLater(VisualElement list, VisualElement detail, ContentDb c, SaveData s, CraftStation station, List<RecipeDef> recipes, List<RecipeDef> visible)
        {
            var kind = Crafting.StationFor(station);
            int rank = StationProgress.Level(s, kind), tier = VendorTiers.ProgressTier(c, s);
            var shown = new HashSet<RecipeDef>(visible);
            // Next rank: open on the road, hidden today only because the station's rank is short.
            var byRank = recipes.Where(r => !shown.Contains(r) && Forging.ArmorOpen(c, s, r) && VendorTiers.RecipeOpen(c, s, r) && r.Tier == rank + 1).ToList();
            // Next progress tier: the first tier above this save's with anything for this list.
            int next = recipes.Where(r => !shown.Contains(r) && Forging.ArmorOpen(c, s, r) && !VendorTiers.RecipeOpen(c, s, r))
                .Select(r => VendorTiers.RecipeTier(c, r)).Where(t => t > tier).DefaultIfEmpty(0).Min();
            var byRoad = next == 0 ? new List<RecipeDef>() : recipes.Where(r => !shown.Contains(r) && Forging.ArmorOpen(c, s, r) && !VendorTiers.RecipeOpen(c, s, r) && VendorTiers.RecipeTier(c, r) == next)
                .OrderBy(r => r.Tier).ThenBy(r => r.Gold).ToList();
            if (byRank.Count == 0 && byRoad.Count == 0) return;
            Ui.Section(UiText.Get("vendor/coming-later"), list).name = "recipes-later";
            void Rows(List<RecipeDef> set, string value, string more)
            {
                foreach (var r in set.Take(VendorTiers.PreviewRows))
                {
                    var rec = r;
                    var row = ItemUi.Row(c.Item(r.Result), value, () => ShowLocked(detail, c, s, rec, LockReason(c, s, rec)), list, true, false);
                    row.name = "recipe-locked-" + r.Id;
                    RowIcon.Prefix(row.Q<Label>("value"), "chrome-locked");
                    row.AddToClassList("menu-row--compact");
                    row.style.opacity = Dim.Row;
                }
                if (set.Count > VendorTiers.PreviewRows) Ui.Note(UiText.Get("blacksmith/more", ("n", set.Count - VendorTiers.PreviewRows), ("when", more)), list);
            }
            if (byRank.Count > 0) Rows(byRank, StationProgress.TierName(rank + 1), UiText.Get("blacksmith/at-tier", ("tier", StationProgress.TierName(rank + 1))));
            if (byRoad.Count > 0)
            {
                string after = VendorTiers.OpensHint(c, next);
                Rows(byRoad, after.Substring("after ".Length), after);
            }
        }

        /// <summary>Why a previewed recipe is locked: "Opens after The Lantern Road III", "Needs a Journeyman blacksmith (40/150 XP)", or both.</summary>
        private static string LockReason(ContentDb c, SaveData s, RecipeDef r)
        {
            var kind = Crafting.StationFor(r.Station);
            var parts = new List<string>();
            if (!VendorTiers.RecipeOpen(c, s, r)) parts.Add(UiText.Get("vendor/opens", ("when", VendorTiers.OpensHint(c, VendorTiers.RecipeTier(c, r)))));
            if (!Crafting.IsUnlocked(s, r))
                parts.Add(UiText.Get("vendor/needs-rank", ("rank", StationProgress.TierName(r.Tier)), ("station", StationProgress.Id(kind)), ("level", StationProgress.LevelName(s, kind)), ("xp", StationProgress.Xp(s, kind))));
            return string.Join(". ", parts);
        }

        /// <summary>A previewed recipe's detail: what it makes, why it is locked, and what goes in (GG-T538).</summary>
        private static void ShowLocked(VisualElement w, ContentDb c, SaveData s, RecipeDef r, string reason)
        {
            w.Clear();
            ItemUi.Detail(w, c.Item(r.Result), c);
            Ui.Para(reason, RowIcon.Line("chrome-locked", w), "bad");
            Ui.Section(UiText.Get("vendor/needs"), w);
            if (r.BaseItem != null) Ui.Text($"{c.TryItem(r.BaseItem)?.Name ?? r.BaseItem} ×1", "kit-text dim", w);
            foreach (var ic in r.Inputs) Ui.Text($"{c.TryItem(ic.Item)?.Name ?? ic.Item} ×{ic.Count}", "kit-text dim", w);
            Ui.Para(Ui.Gold(r.Gold), w, "dim");
        }

        /// <summary>"Slime Gel" or "Empty Bottle + Wolf Pelt + Tattered Cloth" — the recipe's own inputs, joined,
        /// used to tell apart two recipes that share a Result (GG-T198).</summary>
        private static string InputSummary(ContentDb c, RecipeDef r) =>
            string.Join(" + ", r.Inputs.Select(ic => c.TryItem(ic.Item)?.Name ?? ic.Item));

        /// <summary>GG-T2783: what a commit spends ("Spend 120 G for Iron Sword"), or just the verb when it costs no gold.</summary>
        internal static string Spend(int gold, string what, string verb) => gold > 0 ? UiText.Get("vendor/spend", ("gold", Ui.Gold(gold)), ("what", what)) : UiText.Get("vendor/verb-what", ("verb", verb), ("what", what));

        /// <summary>The station's next facility level in the detail pane (GG-T432), with its Build button.</summary>
        private static void ShowFacility(VisualElement w, ContentDb c, SaveData s, CraftStation station, HubPage page)
        {
            w.Clear();
            var next = Facilities.Next(c, s, station);
            if (next == null) return;
            Ui.Heading(next.Name, w);
            Ui.Para($"{next.Text}.", w, "dim");
            RowIcon.HaveLine(s.Gold >= next.Cost, Ui.Gold(next.Cost), w, "gold");
            FacilityButton(w, c, s, station, page, "facility-build-detail");
        }

        /// <summary>The Build button for the station's next facility level: a commit (GG-T2783, it replaced a modal
        /// confirm) whose OK builds it.</summary>
        private static void FacilityButton(VisualElement w, ContentDb c, SaveData s, CraftStation station, HubPage page, string name)
        {
            var next = Facilities.Next(c, s, station);
            if (next == null) return;
            var b = RowIcon.IconButton(UiText.Get("vendor/build-cost", ("name", next.Name), ("gold", Ui.Gold(next.Cost))), RowKind.Confirm, () => BuildFacility(c, s, station, page), "btn--small", Ui.Actions(w));
            b.name = name;
            Ui.Commit(b, () => Spend(next.Cost, UiText.Get("vendor/the-facility", ("name", next.Name)), UiText.Get("vendor/build")), always: true);
            Ui.SetEnabled(b, s.Gold >= next.Cost);
        }

        /// <summary>Builds the station's next facility level (GG-T432): a coin cue, then the forge's clang or the still's
        /// glug as the new equipment goes in.</summary>
        private static void BuildFacility(ContentDb c, SaveData s, CraftStation station, HubPage page)
        {
            var next = Facilities.Next(c, s, station);
            if (next == null) return;
            if (s.Gold < next.Cost) { GameApp.I.Toast(UiText.Get("blacksmith/costs", ("item", next.Name), ("gold", Ui.Gold(next.Cost)))); GameApp.I.Audio.Sfx("ui.error"); return; }
            var res = Facilities.Build(c, s, station);
            GameApp.I.Toast(res.Message);
            GameApp.I.Audio.Sfx(res.Ok ? "ui.buy" : "ui.error");
            if (res.Ok)
            {
                GameApp.I.Audio.Sfx(station == CraftStation.Forge ? "battle.clang" : "battle.glug");
                GameApp.I.Persist();
            }
            page.Refresh();
        }

        internal static void ShowRecipe(VisualElement w, ContentDb c, SaveData s, RecipeDef r, HubPage page)
        {
            w.Clear();
            if (!RecipeDiscovery.IsDiscovered(s, r))
            {
                Ui.Heading("??? — Undiscovered Recipe", w, "dim");
                Ui.Para(UiText.Get("vendor/close-to-recipe"), w, "dim");
                var undiscoveredNeed = w;
                if (r.BaseItem != null)
                {
                    var b = c.TryItem(r.BaseItem);
                    int have = s.Count(r.BaseItem);
                    RowIcon.HaveLine(have >= 1, $"{b?.Name ?? r.BaseItem} ×1   (have {have})", undiscoveredNeed, b);
                }
                foreach (var ic in r.Inputs)
                {
                    var it = c.TryItem(ic.Item);
                    int have = s.Count(ic.Item);
                    RowIcon.HaveLine(have >= ic.Count, $"{it?.Name ?? ic.Item} ×{ic.Count}   (have {have})", undiscoveredNeed, it);
                }
                return;
            }
            var result = c.Item(r.Result);
            ItemUi.Detail(w, result, c);
            bool locked = !Crafting.CanMake(c, s, r);
            if (!Crafting.IsUnlocked(s, r))
            {
                var kind = Crafting.StationFor(r.Station);
                Ui.Para(UiText.Get("vendor/requires-rank", ("rank", StationProgress.TierName(r.Tier)), ("station", StationProgress.Id(kind)), ("level", StationProgress.LevelName(s, kind))), RowIcon.Line("chrome-locked", w), "bad");
            }
            if (!Facilities.Allows(c, s, r))
            {
                // GG-T432: shown locked, never hidden — the facility that works this material is named, with its price.
                Ui.Para(UiText.Get("vendor/needs-facility", ("need", Facilities.NeededName(c, r)), ("have", Facilities.Current(c, s, r.Station))), RowIcon.Line("chrome-locked", w), "bad");
                FacilityButton(w, c, s, r.Station, page, "facility-build-detail");
            }
            Ui.Section(UiText.Get("vendor/needs"), w);
            var need = w;
            if (r.BaseItem != null)
            {
                var b = c.TryItem(r.BaseItem);
                int have = s.Count(r.BaseItem);
                RowIcon.HaveLine(have >= 1, $"{b?.Name ?? r.BaseItem} ×1   (have {have})", need, b);
            }
            foreach (var ic in r.Inputs)
            {
                var it = c.TryItem(ic.Item);
                int have = s.Count(ic.Item);
                RowIcon.HaveLine(have >= ic.Count, $"{it?.Name ?? ic.Item} ×{ic.Count}   (have {have})", need, it);
            }
            RowIcon.HaveLine(s.Gold >= r.Gold, Ui.Gold(r.Gold), need, "gold");
            if (r.Station == CraftStation.Forge)
                Ui.Para($"{RulesText.Pct1(Crafting.MasterworkChance(c, s))} chance of a Masterwork result", RowIcon.Line("cur-masterwork", need), "gold");
            if (Forging.IsGuided(s, r) && Forging.SuitedHero(c, s, result) is HeroSave suited)
                Ui.Para(UiText.Get("vendor/blacksmith/first-forge", ("hero", c.TryClass(suited.ClassId)?.Name ?? suited.ClassId)), need, "gold");
            if (Forging.IsGuidedArmor(c, s, r) && Forging.SuitedWearer(c, s, result) is HeroSave wearer)
                Ui.Para(UiText.Get("vendor/blacksmith/first-armor", ("hero", c.TryClass(wearer.ClassId)?.Name ?? wearer.ClassId)), need, "gold");
            string verb = r.Station == CraftStation.Alchemy ? UiText.Get("camp/verb/brew") : r.Station == CraftStation.Enchant ? UiText.Get("camp/verb/enchant") : UiText.Get("camp/verb/craft");
            var btn = RowIcon.IconButton(verb, RowKind.Confirm, () => UpgradeGuard(c, s, r, () =>
            {
                // The guided first forge (GG-T177) and first armor (GG-T178) also equip what they make on the hero it suits.
                var res = Forging.Forge(c, s, r);
                GameApp.I.Toast(res.Message);
                GameApp.I.Audio.Sfx(res.Ok ? "ui.buy" : "ui.error");
                if (res.Ok) GameApp.I.Persist();
                page.Refresh();
            }), "btn--primary", Ui.Actions(w));
            btn.name = "craft";
            Ui.Commit(btn, () => Spend(Forging.IsGuided(s, r) ? 0 : r.Gold, result.Name, verb)); // GG-T2783
            bool canCraft = Crafting.CanCraftNow(c, s, r);
            Ui.SetEnabled(btn, canCraft);
            LuckyCraftUi.Section(w, c, s, r, canCraft, page.Refresh);

            if (r.PotencyResult != null)
            {
                var greater = c.Item(r.PotencyResult);
                Ui.Section(UiText.Get("vendor/alchemist/rarer", ("name", greater.Name)), w);
                var pneed = w;
                foreach (var ic in r.PotencyInputs)
                {
                    var it = c.TryItem(ic.Item);
                    int have = s.Count(ic.Item);
                    RowIcon.HaveLine(have >= ic.Count, $"{it?.Name ?? ic.Item} ×{ic.Count}   (have {have})", pneed, it);
                }
                var pbtn = RowIcon.IconButton($"{verb} {greater.Name}", RowKind.Confirm, () => UpgradeGuard(c, s, r, () =>
                {
                    var res = Crafting.Craft(c, s, r, potency: true);
                    GameApp.I.Toast(res.Message);
                    GameApp.I.Audio.Sfx(res.Ok ? "ui.buy" : "ui.error");
                    if (res.Ok) GameApp.I.Persist();
                    page.Refresh();
                }), null, Ui.Actions(w));
                Ui.Commit(pbtn, () => Spend(r.Gold, greater.Name, verb)); // GG-T2783
                Ui.SetEnabled(pbtn, !locked && Crafting.HasPotencyInputs(s, r) && s.Gold >= r.Gold);
            }
        }

        /// <summary>GG-T2584: an upgrade that would use up the only copies of its base item, all enchanted or
        /// Masterwork, asks first instead of silently throwing that work away.</summary>
        internal static void UpgradeGuard(ContentDb c, SaveData s, RecipeDef r, Action go)
        {
            var loss = Crafting.UpgradeLoss(c, s, r);
            if (loss == null) { go(); return; }
            var name = c.TryItem(r.BaseItem)?.Name ?? r.BaseItem;
            Confirm.Show(UiText.Get("vendor/blacksmith/upgrade-confirm", ("name", name), ("loss", loss)), UiText.Get("vendor/blacksmith/upgrade"), go);
        }

        private void SalvageList(VisualElement list, VisualElement detail)
        {
            var gear = S.Inventory.Where(kv => kv.Value > 0).Select(kv => C.TryItem(kv.Key)).Where(i => i != null && i.Type == ItemType.Equipment).ToList();
            var broken = S.Broken.Where(kv => kv.Value > 0).Select(kv => C.TryItem(kv.Key)).Where(i => i != null).ToList();
            if (gear.Count == 0 && broken.Count == 0) Ui.Empty(UiText.Get("vendor/blacksmith/salvage-empty"), list);
            Ui.Para(UiText.Get("vendor/blacksmith/salvage-help"), detail, "dim");
            foreach (var it in gear)
            {
                var item = it;
                var yield = Crafting.SalvagePreview(C, S, item.Id);
                string y = yield.Count == 0 ? "—" : string.Join(", ", yield.Select(ic => $"{C.TryItem(ic.Item)?.Name}×{ic.Count}"));
                ItemUi.Row(item, $"×{S.Count(item.Id)}", () => ShowSalvage(detail, item.Name, y, yield.Count > 0, () => Done(Crafting.Salvage(C, S, item.Id))), list, yield.Count > 0, Equipment.IsMasterwork(S, item.Id));
            }
            foreach (var it in broken)
            {
                var item = it;
                var yield = Crafting.SalvageBrokenPreview(C, S, item.Id);
                string y = yield.Count == 0 ? "—" : string.Join(", ", yield.Select(ic => $"{C.TryItem(ic.Item)?.Name}×{ic.Count}"));
                var row = Ui.MenuRow(UiText.Get("vendor/blacksmith/broken", ("name", item.Name)), $"×{S.BrokenCount(item.Id)}",
                    () => ShowSalvage(detail, UiText.Get("vendor/blacksmith/broken", ("name", item.Name)), y, yield.Count > 0, () => Done(Crafting.SalvageBroken(C, S, item.Id))), list, null, yield.Count > 0);
                row.KindIcon(RowKind.Item, Art.ItemIcon(item.Id)); // GG-T717
                row.Q<Label>("label").AddToClassList("dim");
            }
        }

        /// <summary>GG-T2783: a picked salvage row in the detail pane: what it breaks into and a Salvage commit (it replaced
        /// a modal confirm) whose OK breaks it. GG-T2785: the Repair tab's "Salvage instead" row reuses it, with its own
        /// note (the repair price it beats) and spend line.</summary>
        private static void ShowSalvage(VisualElement w, string name, string yields, bool can, Action salvage, string note = null, string line = null)
        {
            w.Clear();
            Ui.Heading(name, w);
            Ui.Para(UiText.Get("vendor/blacksmith/breaks-into", ("yields", yields)), w, "dim");
            if (note != null) Ui.Para(note, w, "dim");
            var b = RowIcon.IconButton(UiText.Get("vendor/blacksmith/salvage"), RowKind.Confirm, salvage, "btn--primary", Ui.Actions(w));
            b.name = "salvage";
            Ui.Commit(b, () => line ?? UiText.Get("vendor/blacksmith/salvage-commit", ("name", name), ("yields", yields)), always: true);
            Ui.SetEnabled(b, can);
        }

        /// <summary>The Repair tab's Repair all button (GG-T544). Not "repair-…": the Blacksmith's tip rings the first
        /// control whose name starts with that.</summary>
        public const string RepairAllButton = "smith-repair-all";

        /// <summary>How much wear the Repair tab's price hint quotes (GG-T544): "3 G per 10 wear, 5 G after this repair".</summary>
        private const int HintWear = 10;

        private void RepairList(VisualElement list, VisualElement detail)
        {
            bool salvage = CampUnlocks.SmithWorkshopOpen(S); // "Salvage instead" waits for the Salvage tab (GG-T175)
            int threshold = (int)Math.Round(CampRoutine.RepairBelowFraction * 100);
            // GG-T544: one threshold for the camp routine and the player. Each repair compounds the piece's next price, so
            // the tab says so, Repair all mends only pieces worn below the threshold, and the rest say "Cheaper to wait".
            Ui.Para(UiText.Get("vendor/blacksmith/repair-help", ("threshold", threshold))
                    + (salvage ? " " + UiText.Get("vendor/blacksmith/repair-help-salvage") : ""), detail, "dim");
            if (!Repair.CanRepairHere(C, S)) Ui.Note(UiText.Get("repair/not-here"), detail).name = "smith-repair-not-here"; // GG-T2352
            var due = Repair.DuePieces(C, S);
            int dueCost = due.Sum(p => Repair.Cost(C, S, p));
            var all = RowIcon.IconButton(due.Count == 0 ? UiText.Get("vendor/blacksmith/repair-none") : UiText.Get("vendor/blacksmith/repair-all", ("n", due.Count), ("gold", Ui.Gold(dueCost))), RowKind.Confirm,
                () => Done(Repair.RepairAll(C, S), cue: "camp.repair"), "btn--primary", Ui.Actions(detail));
            all.name = RepairAllButton;
            Ui.Commit(all, () => Spend(dueCost, UiText.Get(due.Count == 1 ? "vendor/blacksmith/repairs-on-one" : "vendor/blacksmith/repairs-on", ("n", due.Count)), UiText.Get("vendor/blacksmith/repair"))); // GG-T2783
            Ui.SetEnabled(all, due.Any(p => Repair.Cost(C, S, p) <= S.Gold));
            // GG-T2785: a picked "Salvage instead" row shows here, under Repair all, so that button stays put.
            var salvagePane = new VisualElement { name = "smith-salvage-instead" };
            detail.Add(salvagePane);
            bool any = false;
            int sound = 0, worn = 0;
            foreach (var p in Repair.Pieces(C, S))
            {
                any = true;
                var piece = p;
                int cost = Repair.Cost(C, S, p);
                if (cost <= 0) { sound++; continue; } // GG-T1865: full-durability pieces collapse into one row below
                worn++;
                bool bad = cost > 0 && Repair.IsUneconomical(p.Item, p.Durability, p.Repairs, p.Mastery);
                var row = Ui.MenuRow($"{C.Class(p.Hero.ClassId).Name} — {p.Item.Name}  {p.Durability}/{p.Max}", cost > 0 ? Ui.Gold(cost) : "OK",
                    () => Done(piece.Slot == EquipmentSlot.Weapon ? Repair.RepairWeapon(C, S, piece.Hero) : Repair.RepairArmor(C, S, piece.Hero, piece.Slot), cue: "camp.repair"),
                    list, null, cost > 0);
                row.name = p.RowName;
                row.KindIcon(RowKind.Item, Art.ItemIcon(p.Item.Id)); // GG-T746 (§26.7): the worn piece's icon, else the Item emblem
                if (p.Mastery > 1f) RowIcon.Prefix(row.Q<Label>("label"), "cur-masterwork");
                if (bad) row.Q<Label>("value").AddToClassList("warn");
                if (cost > 0) RepairPriceNote(list, p);
                if (bad && salvage) SalvageInsteadRow(list, salvagePane, p.Hero, p.Slot, p.Item, p.Durability, cost);
            }
            string soundText = UiText.Get(sound == 1 ? "vendor/blacksmith/all-sound-one" : "vendor/blacksmith/all-sound", ("n", sound));
            if (worn > 0 && sound > 0) Ui.Note(soundText, list);
            if (worn > 0) return;
            // GG-T1883: nothing to mend, so the tab is a compact note that points at the work he can do instead.
            var state = Ui.EmptyState(list, any ? RowKind.Cleared : RowKind.Craft, any ? soundText : UiText.Get("vendor/blacksmith/no-wear"), "smith-empty");
            if (!salvage) return;
            var next = Ui.Actions(state);
            if (any)
            {
                RowIcon.IconButton(UiText.Get("vendor/blacksmith/upgrade"), RowKind.Craft, () => App.Router.Replace(new BlacksmithScreen(true) { tab = UpgradeTab }), "btn--small", next);
                RowIcon.IconButton(UiText.Get("vendor/blacksmith/salvage"), RowKind.Item, () => { tab = SalvageTab; selected = null; Refresh(); }, "btn--small", next);
            }
            else RowIcon.IconButton(UiText.Get("vendor/blacksmith/forge"), RowKind.Craft, () => App.Router.Replace(new BlacksmithScreen(true)), "btn--small", next);
        }

        /// <summary>GG-T544: the line under a worn piece's repair row — "Cheaper to wait" while it's above the threshold, then
        /// how the price grows: what 10 points of wear cost now, and after this repair (1.6x per repair, BIBLE §24.5).</summary>
        private void RepairPriceNote(VisualElement list, Repair.WornPiece p)
        {
            int now = Repair.WearCost(C, S, p.Item, HintWear, p.Repairs, p.Mastery);
            int next = Repair.WearCost(C, S, p.Item, HintWear, p.Repairs + 1, p.Mastery);
            bool wait = !Repair.Due(p.Item, p.Durability, p.Repairs, p.Mastery);
            var note = Ui.Note((wait ? UiText.Get("vendor/blacksmith/cheaper-wait", ("pct", Mathf.RoundToInt(p.Fraction * 100))) + " · " : "")
                               + UiText.Get("vendor/blacksmith/wear-cost", ("now", Ui.Gold(now)), ("wear", HintWear), ("next", Ui.Gold(next))), list);
            note.name = $"wear-note-{p.Hero.ClassId}-{p.Slot}"; // not "repair-…" (the tip rings that prefix)
        }

        /// <summary>The "repair is a ripoff — salvage it instead" offer, shown right under an uneconomical
        /// repair row so both outcomes (repair cost vs. salvage yield) sit side by side (GG-T42). GG-T2785: tapping it shows
        /// the piece and its parts in the detail pane with a Salvage commit (always), like the Salvage tab, not a modal.</summary>
        private void SalvageInsteadRow(VisualElement list, VisualElement pane, HeroSave hero, EquipmentSlot slot, ItemDef item, int durability, int repairCost)
        {
            var yield = Crafting.SalvageYield(C, item, durability);
            string y = yield.Count == 0 ? "—" : string.Join(", ", yield.Select(ic => $"{C.TryItem(ic.Item)?.Name}×{ic.Count}"));
            var row = Ui.MenuRow(UiText.Get("vendor/blacksmith/salvage-instead"), y, () =>
                ShowSalvage(pane, item.Name, y, yield.Count > 0, () => Done(Crafting.SalvageEquipped(C, S, hero, slot)),
                    UiText.Get("vendor/blacksmith/salvage-over-repair", ("gold", Ui.Gold(repairCost))), UiText.Get("vendor/blacksmith/destroy-commit", ("name", item.Name), ("yields", y))), list);
            row.KindIcon(RowKind.Item, Art.ItemIcon(item.Id)); // GG-T746 (§26.7): the piece it scraps
            row.AddToClassList("kit-note"); // a sub-row of the repair above, indented under its label
            row.Q<Label>("value").AddToClassList("dim");
        }
    }
}
