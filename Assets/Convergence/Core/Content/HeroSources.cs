using System;
using System.Collections.Generic;
using System.Linq;

namespace Convergence.Core.Content
{
    // MA:ARCH(GG-T2715 < GG-T3735) Hero sources and rumours
    //   Purpose:   every unmet hero says where to be found, read off the content that brings them in, so no hero is a dead end.
    //   Shape:     HeroSources.Of(db, class) -> HeroSource (kind, stage, item, regions).
    //   Flow:      stages, requests, dialogues, quests, mercenaries, factions -> HeroSource -> Meta HeroRumours (what this save
    //              may be told, and whether the stop is open) -> App HeroRumourCard (Codex and the Heroes screen's Party tab).
    //   Contracts: a story join is only ever hinted at: no place, no name. A stage is named only once the save can enter it.
    //   Files:     Core/Content/HeroSources.cs, Meta/HeroRumours.cs, App/UI/HeroRumourCard.cs.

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
        public static HeroSource Of(ContentDb db, string classId)
        {
            var d = db.TryClass(classId);
            if (d == null || d.Team != Team.Hero) return null;
            bool Is(string id) => string.Equals(id, d.Id, StringComparison.OrdinalIgnoreCase);
            var request = db.Requests.Find(r => r != null && Is(r.Hero));
            if (request != null) return At(db, HeroSourceKind.Request, request.Entry, request.Item);
            foreach (var theme in db.Campaign.Themes)
                foreach (var id in theme.Stages)
                    if (db.TryStage(id) is StageDef st && st.Waves.Exists(w => w.Recruitables.Exists(r => Is(r.Class)) || w.Guests.Exists(g => Is(g.Class))))
                        return At(db, HeroSourceKind.Stage, st.Id, null);
            if (db.Mercenaries.Any(m => m != null && Is(m.Class))) return new HeroSource { Kind = HeroSourceKind.Mercenary };
            switch (d.Acquire)
            {
                case Acquire.Wanderer:
                case Acquire.Starter: // one a custom party left behind walks the road
                    var roams = db.FactionOf(d.Id)?.Regions ?? new List<string>();
                    var all = db.Campaign.Themes.Select(t => t.Id).ToList();
                    var regions = all.Where(t => roams.Exists(r => string.Equals(r, t, StringComparison.OrdinalIgnoreCase))).ToList();
                    if (regions.Count == 0) regions = all;
                    return regions.Count == 0 && d.Acquire == Acquire.Wanderer ? null : new HeroSource { Kind = HeroSourceKind.Wanderer, Regions = regions };
                case Acquire.Summon: return new HeroSource { Kind = HeroSourceKind.Summon };
                case Acquire.CampNpc: return new HeroSource { Kind = HeroSourceKind.Keeper };
            }
            bool story = db.Dialogues.Values.Any(x => x.AllEffects().Any(e => (e.Type == DialogueEffectType.JoinHero || e.Type == DialogueEffectType.RecruitHero) && Is(e.Id)))
                || db.QuestOrder.Any(q => q != null && Is(q.RewardHero));
            return story ? new HeroSource { Kind = HeroSourceKind.Story } : null;
        }

        private static HeroSource At(ContentDb db, HeroSourceKind kind, string stageId, string itemId)
        {
            var theme = db.ThemeOf(stageId);
            if (theme == null) return null; // no region holds the stop, so nobody can walk to it
            return new HeroSource { Kind = kind, StageId = stageId, ItemId = itemId, Regions = { theme.Id } };
        }

        /// <summary>Content validation: every hero in play has a source.</summary>
        public static void Validate(ContentDb db, List<string> p)
        {
            foreach (var d in db.Classes.Values)
                if (d.Team == Team.Hero && !d.IsCut && d.Acquire != Acquire.None && Of(db, d.Id) == null)
                    p.Add($"class {d.Id}: marked {d.Acquire}, but no content the player can reach brings the hero in (GG-T2715)");
        }
    }
}
