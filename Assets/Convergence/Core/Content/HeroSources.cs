using System;
using System.Collections.Generic;

namespace Convergence.Core.Content
{
    // MA:ARCH(GG-T2715 < GG-T3735) Hero sources and rumours
    //   Purpose:   every unmet hero says where to be found, read off the content that brings them in, so no hero is a dead end.
    //   Shape:     HeroSources.Of(db, class) -> HeroSource (kind, stage, item, regions).
    //   Flow:      stages, requests, dialogues, quests, mercenaries, factions -> HeroSource -> Meta HeroRumours (what this save
    //              may be told, and whether the stop is open) -> App HeroRumourCard (Codex and the Heroes screen's Party tab).
    //   Contracts: a story join is only ever hinted at: no place, no name. A stage is named only once the save can enter it.
    //   Files:     Core/Content/HeroSources.cs, Meta/HeroRumours.cs, App/UI/HeroRumourCard.cs.
    // MA:PLAN(GG-T2715) Of, Validate.

    /// <summary>How an unmet hero is found (<see cref="HeroSources.Of"/>).</summary>
    public enum HeroSourceKind { Stage, Request, Story, Wanderer, Mercenary, Summon, Keeper }

    /// <summary>Where one hero class comes from.</summary>
    public sealed class HeroSource
    {
        public HeroSourceKind Kind;
        /// <summary>Stage and Request: the campaign stage the hero is met at.</summary>
        public string StageId;
        /// <summary>Request: the item the hero asks for.</summary>
        public string ItemId;
        /// <summary>The campaign regions the hero may be met in, in campaign order (Stage, Request, Wanderer).</summary>
        public List<string> Regions = new List<string>();
    }

    public static class HeroSources
    {
        /// <summary>The surest way to find <paramref name="classId"/>, or null when no content brings the hero in.</summary>
        public static HeroSource Of(ContentDb db, string classId) => throw new NotImplementedException();

        /// <summary>Content validation: every hero in play has a source.</summary>
        public static void Validate(ContentDb db, List<string> p) => throw new NotImplementedException();
    }
}
