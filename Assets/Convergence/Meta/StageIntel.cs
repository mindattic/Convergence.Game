using System;
using System.Collections.Generic;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    // MA:ARCH(GG-T3236 < GG-T3735) Stage intel
    //   Purpose:   the stage card names the armored and agile foes the party knows, so the next party brings their counter.
    //   Shape:     StageIntel.Known(c, s, stage) -> classes; Armored and Agile -> one line of text each, or null.
    //   Flow:      stage waves + class Plates and the Agile tag + BestiaryKnowledge -> StageConfirmScreen and the road's stage sheet.
    //   Contracts: a stage never fought says nothing of a foe never met.
    //   Files:     Meta/StageIntel.cs, App/Screens/Hub/StageConfirmScreen.cs, App/Screens/Hub/RegionTravelScreen.Bars.cs.
    // MA:PLAN(GG-T3236) Known, Armored. MA:PLAN(GG-T3273) Agile.
    public static class StageIntel
    {
        /// <summary>The stage's foes this save may name: each one met, or all of them once the party has lost there.</summary>
        public static List<ClassDef> Known(ContentDb c, SaveData s, StageDef stage) => throw new NotImplementedException();

        /// <summary>The known foes with armor and their walls ("Templar (front 5, flanks 3, back open)"), or null.</summary>
        public static string Armored(ContentDb c, SaveData s, StageDef stage) => throw new NotImplementedException();

        /// <summary>The known Agile foes, by name, or null.</summary>
        public static string Agile(ContentDb c, SaveData s, StageDef stage) => throw new NotImplementedException();
    }
}
