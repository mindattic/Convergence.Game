using System;
using System.Collections.Generic;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>GG-T2715: what the player hears of one unmet hero (MA:ARCH in Core <see cref="HeroSources"/>).</summary>
    public sealed class HeroRumour
    {
        public string ClassId;
        public HeroSourceKind Kind;
        /// <summary>The rumour, from Prose (ui:rumour/*).</summary>
        public string Line;
        /// <summary>The region Go to opens, null when nothing there is open yet; <see cref="StageId"/> is the stop it scrolls to.</summary>
        public string RegionId;
        public string StageId;
        /// <summary>The camp station Go to opens (<see cref="CampMenu"/> id), null for a place on the road or a shut station.</summary>
        public string Station;
        public bool CanGo => RegionId != null || Station != null;
    }

    // MA:PLAN(GG-T2715) Of, Unmet.
    public static class HeroRumours
    {
        /// <summary>The rumour of <paramref name="classId"/> as far as this save may know it, or null for no hero.</summary>
        public static HeroRumour Of(ContentDb c, SaveData s, string classId) => throw new NotImplementedException();

        /// <summary>Every hero the player may still find, those with an open Go to first.</summary>
        public static List<HeroRumour> Unmet(ContentDb c, SaveData s) => throw new NotImplementedException();
    }
}
