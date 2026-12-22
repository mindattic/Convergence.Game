using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    // MA:ARCH(GG-T3236 < GG-T3735) Stage intel
    //   Purpose:   the stage card names the armored and agile foes the party knows, so the next party brings their counter.
    //   Shape:     StageIntel.Known(c, s, stage) -> classes; Armored and Agile -> one line of text each, or null.
    //   Flow:      stage waves + class Plates and the Agile tag + BestiaryKnowledge -> StageConfirmScreen and the road's stage sheet.
    //   Contracts: a stage never fought says nothing of a foe never met.
    //   Files:     Meta/StageIntel.cs, App/Screens/Hub/StageConfirmScreen.cs, App/Screens/Hub/RegionTravelScreen.Bars.cs.
    public static class StageIntel
    {
        /// <summary>The stage's foes this save may name: each one met, or all of them once the party has lost there.</summary>
        public static List<ClassDef> Known(ContentDb c, SaveData s, StageDef stage)
        {
            if (stage == null || s == null) return new List<ClassDef>();
            bool lost = s.StageAttempts != null && s.StageAttempts.TryGetValue(stage.Id, out var tries) && tries > 0 && !s.ClearedStages.Contains(stage.Id);
            return ElementCounters.Foes(c, stage).Where(d => lost || BestiaryKnowledge.Knows(s, d.Id, BestiaryKnowledge.Description)).ToList();
        }

        /// <summary>The known foes with armor and their walls ("Templar (front 5, flanks 3, back open)"), or null.</summary>
        public static string Armored(ContentDb c, SaveData s, StageDef stage) =>
            Join(Known(c, s, stage).Where(d => d.Plates.Count > 0).Select(d => c.Ui("stage/armored-foe", ("name", d.Name), ("walls", Walls(c, d)))));

        /// <summary>The known Agile foes, by name, or null.</summary>
        public static string Agile(ContentDb c, SaveData s, StageDef stage) =>
            Join(Known(c, s, stage).Where(d => d.HasTag(ClassDef.AgileTag)).Select(d => d.Name));

        /// <summary>One entry per family: its members share a name and their walls.</summary>
        private static string Join(IEnumerable<string> foes)
        {
            var text = string.Join(", ", foes.Distinct());
            return text.Length == 0 ? null : text;
        }

        /// <summary>A class's walls by side with their pips, then the sides a blow gets through: "front 5, flanks 3, back open".</summary>
        private static string Walls(ContentDb c, ClassDef d)
        {
            string Wall(string side, PlateDef w) => c.Ui(w.Unyielding ? "stage/wall-unyielding" : "stage/wall", ("side", side), ("pips", w.Pips));
            string Side(PlateSide side) => c.Ui(side == PlateSide.Front ? "hud/side/front" : side == PlateSide.Back ? "hud/side/back"
                : side == PlateSide.Left ? "hud/side/flank-left" : "hud/side/flank-right").ToLowerInvariant();
            bool Alike(PlateDef a, PlateDef b) => a.Pips == b.Pips && a.Unyielding == b.Unyielding;
            PlateDef At(PlateSide side) => d.Plates.Find(p => p.Side == side);

            var sides = (PlateSide[])Enum.GetValues(typeof(PlateSide));
            var open = sides.Where(x => At(x) == null).ToList();
            if (open.Count == 0 && d.Plates.All(p => Alike(p, d.Plates[0]))) return Wall(c.Ui("stage/side-all"), d.Plates[0]);
            var parts = new List<string>();
            bool flanks = At(PlateSide.Left) is PlateDef left && At(PlateSide.Right) is PlateDef right && Alike(left, right);
            foreach (var side in sides)
            {
                if (!(At(side) is PlateDef w) || (flanks && side == PlateSide.Left)) continue;
                parts.Add(Wall(flanks && side == PlateSide.Right ? c.Ui("stage/side-flanks") : Side(side), w));
            }
            if (open.Count == 1) parts.Add(c.Ui("stage/side-open", ("side", Side(open[0]))));
            else if (open.Count > 1) parts.Add(c.Ui("stage/rest-open"));
            return string.Join(", ", parts);
        }
    }
}
