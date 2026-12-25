using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>A page under a hero's Abilities page (GG-T3819; the sub-tabs of GG-T435 are gone): Known, Items, Passives, Locked and
    /// Arrange, one job each.</summary>
    public abstract class AbilityPage : HeroTrailPage
    {
        protected AbilityPage(string heroId) { HeroId = heroId; }

        protected override IEnumerable<Crumb> Above
        {
            get
            {
                string id = HeroId;
                return new[] { RootCrumb, HeroCrumb, new Crumb("abilities", UiText.Get("hero/page/abilities"), () => new AbilitiesScreen(id, guide: false)) };
            }
        }

        protected sealed override void Arrive()
        {
            HeroId = Hero?.ClassId;
            Abilities.PadBar(Hero); // GG-T2576: a short bar reads as empty slots, never past its end
        }

        protected sealed override void BuildPage(VisualElement body) { if (Hero != null) BuildPage(Hero, body); }
        protected abstract void BuildPage(HeroSave h, VisualElement body);

        protected void Sentence(AbilityDef a, VisualElement list) => GlossaryText.Create(TriggerText.Describe(C, a), "kit-text dim", list).AddToClassList("kit-note"); // on the box, not each word

        protected void Describe(AbilityDef a, VisualElement list) => GlossaryText.Create(a.Description ?? "", "kit-text dim", list).AddToClassList("kit-note"); // on the box, not each word

        internal static string KindLabel(AbilityDef a) => a.Kind == AbilityKind.Skill ? (a.CooldownTurns > 0 ? UiText.Get("abilities/skill-cd", ("n", a.CooldownTurns)) : UiText.Get("hud/skill")) : a.CastTime > 0 ? UiText.Get("abilities/cast-secs", ("secs", FormattableString.Invariant($"{a.CastTime:0.#}"))) : UiText.Get("hud/instant");
    }

    /// <summary>A page that fills one slot of the battle bar (Known, Items): it says which slot, and a pick puts it there and goes back
    /// up to the bar, where the next slot is chosen.</summary>
    public abstract class BarPickPage : AbilityPage
    {
        protected readonly int Slot;

        protected BarPickPage(string heroId, int slot) : base(heroId) { Slot = slot; }

        protected bool SlotOpen => Slot < Math.Min(Progression.UnlockedSlots(S), Progression.MaxBarSlots);

        protected sealed override void BuildPage(HeroSave h, VisualElement body)
        {
            var list = Ui.List(Ui.Panel(body, fill: true)).contentContainer;
            Ui.Para(BarEntry.SlotLine(C, S, h, Slot), list, "gold").name = "ability-slot";
            if (SlotOpen && h.Bar[Slot] != null)
            {
                var clear = Ui.MenuRow(UiText.Get("abilities/clear-slot"), "", () => Put(null), list);
                clear.name = "ability-clear";
                clear.KindIcon(RowKind.Close);
            }
            Picks(h, list);
        }

        protected abstract void Picks(HeroSave h, VisualElement list);

        /// <summary>Puts <paramref name="entry"/> (null: nothing) in the slot. A tap while a page change is under way does nothing; a
        /// refusal stays here and shows why.</summary>
        protected void Put(string entry)
        {
            if (App.Router.Busy) return;
            var r = Abilities.Assign(C, S, Hero, Slot, entry);
            if (!r.Ok) { Done(r); return; }
            Ui.Voice(r, "ui.buy");
            App.Router.UpTo(new AbilitiesScreen(HeroId, guide: false));
        }
    }

    /// <summary>What a battle bar slot holds, an ability's id or "item:" and an item's: its name, icon and hold-to-read card.</summary>
    internal static class BarEntry
    {
        /// <summary>"Slot 2: Fireball", or that it is empty.</summary>
        public static string SlotLine(ContentDb c, SaveData s, HeroSave h, int slot)
        {
            var name = slot < Progression.UnlockedSlots(s) ? Name(c, s, h.Bar[slot]) : null;
            return name == null ? UiText.Get("abilities/slot-empty", ("n", slot + 1)) : UiText.Get("abilities/slot", ("n", slot + 1), ("name", name));
        }

        /// <summary>The hold-to-read card for a bar entry: an ability or a battle item.</summary>
        public static bool Inspect(ContentDb c, VisualElement body, string entry)
        {
            if (entry == null) return false;
            if (entry.StartsWith("item:"))
                return InspectCard.Item(body, c.TryItem(entry.Substring(5)));
            return InspectCard.Ability(body, c.TryAbility(entry));
        }

        public static string Name(ContentDb c, SaveData s, string entry)
        {
            if (entry == null) return null;
            if (entry.StartsWith("item:")) { var it = c.TryItem(entry.Substring(5)); return it == null ? null : $"{it.Name} {ItemUi.Slotted(it, s)}"; }  // GG-T711: one line, shrunk to fit the bar cell by TextFit; it wraps (GG-T701) only below the type floor
            return c.TryAbility(entry)?.Name;
        }

        public static Texture2D Icon(ContentDb c, string entry)
        {
            if (entry == null) return null;
            if (entry.StartsWith("item:")) return Art.ItemIcon(entry.Substring(5));
            return Art.AbilityIcon(c.TryAbility(entry));
        }
    }
}
