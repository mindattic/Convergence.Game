using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine.UIElements;

namespace Convergence.App
{
    // ─────────────────────────────────────────────────────────────────────────────
    // Heroes: the page that hosts one of Status / Equipment / Abilities / Party (§25.0, GG-T435, GG-T3817)
    // ─────────────────────────────────────────────────────────────────────────────

    /// <summary>The body of a <see cref="HeroScreen"/> page. It renders into the screen's body column and reads and writes the
    /// screen's hero.</summary>
    public abstract class HeroTab
    {
        internal HeroScreen Host;
        /// <summary>The screen id while this tab is up (the automation `goto`/`-start` names and the camp tip stations).</summary>
        public abstract string Id { get; }
        /// <summary>The camp tip this tab shows on opening (its own <see cref="Id"/> by default); null = none.</summary>
        public virtual string TipStation => Id;
        /// <summary>Runs before the breadcrumb draws, so a page that picks its own hero (Abilities in onboarding) names it.</summary>
        public virtual void Prepare() { }
        /// <summary>Forgets per-hero picks (a previewed piece, a selected node) when another hero is picked.</summary>
        public virtual void OnHeroChanged() { }
        public abstract void BuildBody(VisualElement body);

        protected static GameApp App => GameApp.I;
        protected ContentDb C => App.Content;
        protected SaveData S => App.Save;
        protected string HeroId { get => Host.HeroId; set => Host.HeroId = value; }
        protected HeroSave Hero => Host.Hero;
        protected void Refresh() => Host.Refresh();
        protected void Done(Result r, bool persist = true, string cue = "ui.buy") => Host.TabDone(r, persist, cue);
    }

    /// <summary>
    /// One hero's Status, Equipment or Abilities page, or the Party page (GG-T3817; the tabs and roster strip of GG-T435 are gone):
    /// the breadcrumb over one <see cref="HeroTab"/>'s body. <see cref="HeroPage"/> and <see cref="HeroesPage"/> open them, and the
    /// thin wrappers below open one directly.
    /// </summary>
    public class HeroScreen : HeroTrailPage
    {
        public const int StatusTabIndex = 0, EquipTabIndex = 1, AbilitiesTabIndex = 2, PartyTabIndex = 3;

        private readonly HeroTab page;

        protected HeroScreen(int tab, string heroId = null, bool guide = false)
        {
            HeroId = heroId;
            switch (tab)
            {
                case EquipTabIndex: page = new EquipTab(); break;
                case AbilitiesTabIndex: page = new AbilitiesTab(guide); break;
                case PartyTabIndex: page = new PartyTab(); break;
                default: page = new StatusTab(); break;
            }
            page.Host = this;
        }

        private bool AllHeroes => page is PartyTab;

        /// <summary>The page's id ("status", "equip", "abilities", "party"): the automation's screen check and the camp tips key
        /// off it.</summary>
        public override string Id => page.Id;
        /// <summary>GG-T1206: the heroes shown (party and benched) load into its own Screen art scope, released when it closes.</summary>
        public override bool HoldsScreenArt => true;
        protected override string TipStation => page.TipStation;
        protected override string PageName => UiText.Get(
            page is EquipTab ? "hero/page/equipment" : page is AbilitiesTab ? "hero/page/abilities" : AllHeroes ? "hero/page/party" : "hero/page/status");
        protected override IEnumerable<Crumb> Above => AllHeroes ? new[] { RootCrumb } : new[] { RootCrumb, HeroCrumb };
        /// <summary>The stage card, the Crucible and a hero's page open Party and come back, so Back from it always does.</summary>
        protected override bool BackGoesUp => !AllHeroes;

        internal void TabDone(Result r, bool persist, string cue) => Done(r, persist, cue);

        protected override void Arrive()
        {
            page.Prepare();
            if (AllHeroes) return;
            var was = HeroId;
            HeroId = Hero?.ClassId;
            if (was != null && was != HeroId) page.OnHeroChanged(); // the hero it was opened for is gone
        }

        protected override void BuildPage(VisualElement body) => page.BuildBody(body);
    }

    /// <summary>The Heroes screens' set icons (docs/ICONS.md): a stat's icon beside its short name, an equipment slot's
    /// category icon beside its name.</summary>
    internal static class HeroIcons
    {
        /// <summary>The stat icon for a short stat name (STR, VIT, AGI, SPD, INT, WIS, LCK, HP); null for anything else.</summary>
        public static string Stat(string abbr)
        {
            if (abbr == "HP") return "stat-hp";
            var name = Stats.Ids.FirstOrDefault(s => s.Id == abbr).Name;
            return name == null ? null : "stat-" + name.ToLowerInvariant();
        }

        /// <summary>The item category icon of an equipment slot: weapon, armor or accessory.</summary>
        public static string Slot(EquipmentSlot slot) =>
            slot == EquipmentSlot.Weapon ? "itemcat-weapon" : System.Array.IndexOf(Convergence.Core.Battle.BattleEngine.ArmorSlots, slot) >= 0 ? "itemcat-armor" : "itemcat-accessory";

        /// <summary>An empty slot's icon: the plainest piece that goes there, so Head, Torso, Gloves and Boots read apart.</summary>
        public static UnityEngine.Texture2D EmptySlot(EquipmentSlot slot)
        {
            switch (slot)
            {
                case EquipmentSlot.Head: return Art.ItemIcon("eq_helm_iron");
                case EquipmentSlot.Torso: return Art.ItemIcon("eq_armor_leather");
                case EquipmentSlot.Gloves: return Art.ItemIcon("eq_gloves_leather");
                case EquipmentSlot.Boots: return Art.ItemIcon("eq_boots_leather");
                default: return Art.UiIcon(Slot(slot));
            }
        }

        /// <summary>A stat's short name led by its icon, in a line <paramref name="width"/> wide (the icon's room included).</summary>
        public static Label StatLabel(string abbr, VisualElement parent, float width, string classes = "dim")
        {
            var id = Stat(abbr);
            var line = id != null ? RowIcon.Line(id, parent) : parent;
            var label = Ui.Caption(abbr, line, classes);
            (id != null ? line : label).style.width = width;
            return label;
        }

        /// <summary>The width of a stat name column that leads with its inline icon.</summary>
        public const float StatColumn = Size.ColumnL + Size.IconInline + Space.S8;
    }

    /// <summary>Opens the <see cref="HeroScreen"/> on Status (Camp's party cards, `-start status`).</summary>
    public sealed class StatusScreen : HeroScreen
    {
        public StatusScreen(string heroId) : base(StatusTabIndex, heroId) { }
    }

    /// <summary>Opens the <see cref="HeroScreen"/> on Equip (`-start equip`).</summary>
    public sealed class EquipScreen : HeroScreen
    {
        public EquipScreen(string heroId) : base(EquipTabIndex, heroId) { }
    }

    /// <summary>Opens the <see cref="HeroScreen"/> on Abilities (`-start abilities`).</summary>
    public sealed class AbilitiesScreen : HeroScreen
    {
        /// <param name="guide">True: it opens on the hero the guided first skill is for, if one waits. False: on this hero, whatever waits.</param>
        public AbilitiesScreen(string heroId, bool guide = true) : base(AbilitiesTabIndex, heroId, guide) { }
    }

    /// <summary>Opens the <see cref="HeroScreen"/> on Party (the Crucible's "Change team", `-start party`).</summary>
    public sealed class PartyScreen : HeroScreen
    {
        public PartyScreen() : base(PartyTabIndex) { }
    }
}
