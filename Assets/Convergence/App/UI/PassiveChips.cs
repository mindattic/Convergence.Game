using System.Collections.Generic;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T3266 (epic GG-T3238 decision 16): the "Passives" row under a hero's support sentence (the InspectCard, the
    /// Status and Abilities tabs): the label explains the [Passive] glossary term, and each passive the class lends is a
    /// chip whose tap-tip opens <see cref="InspectCard.Passive"/> (name, rule sentence, what it counters).
    /// </summary>
    public static class PassiveChips
    {
        /// <summary>The row for <paramref name="d"/>'s passives under <paramref name="parent"/>, named
        /// <paramref name="name"/>; null (nothing added) when the class lends none.</summary>
        public static VisualElement Row(ContentDb c, ClassDef d, VisualElement parent, string name)
        {
            var passives = PassiveText.Of(c, d);
            if (passives.Count == 0 || parent == null) return null;
            var row = Ui.El("row", parent);
            row.name = name;
            row.style.flexWrap = Wrap.Wrap;
            row.style.alignItems = Align.Center;
            row.style.marginTop = Space.S8;
            var label = Ui.Caption(UiText.Get("abilities/tab/passives"), row, "dim");
            label.style.marginRight = Space.S8;
            Ui.TapTip(label, "passive", acts: false);
            foreach (var p in passives)
            {
                var def = p;
                var chip = Ui.Chip(PassiveText.Name(c, p.Id), row, tone: "gold", name: "passive-chip-" + p.Id);
                Ui.TapTip(chip, body => InspectCard.Passive(body, def), acts: false);
            }
            return row;
        }

        /// <summary>GG-T3267 (decision 16): the Party tab's coverage line, "Party passives:" (<c>ui:party/passives</c>, its
        /// label tap-tips [Passive]) then one chip per passive the party lends with how many heroes lend it ("Whetstone x2"),
        /// each chip's tap-tip the passive's card (name, rule, what it counters). Null (nothing added) when none.</summary>
        public static VisualElement PartyRow(ContentDb c, IEnumerable<ClassDef> party, VisualElement parent, string name)
        {
            var coverage = PassiveText.Coverage(c, party);
            if (coverage.Count == 0 || parent == null) return null;
            var row = Ui.El("row", parent);
            row.name = name;
            row.style.flexWrap = Wrap.Wrap;
            row.style.alignItems = Align.Center;
            row.style.marginTop = Space.S8;
            row.style.flexShrink = 0;
            var label = Ui.Caption(UiText.Get("party/passives"), row, "dim");
            label.style.marginRight = Space.S8;
            Ui.TapTip(label, "passive", acts: false);
            foreach (var (p, n) in coverage)
            {
                var def = p;
                var chip = Ui.Chip(PassiveText.Count(c, p.Id, n), row, tone: "gold", name: "party-passive-" + p.Id);
                Ui.TapTip(chip, body => InspectCard.Passive(body, def), acts: false);
            }
            return row;
        }
    }
}
