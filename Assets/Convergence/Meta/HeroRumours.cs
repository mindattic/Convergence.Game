using System.Collections.Generic;
using System.Linq;
using Convergence.Core;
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

    public static class HeroRumours
    {
        /// <summary>The rumour of <paramref name="classId"/> as far as this save may know it, or null for no hero.</summary>
        public static HeroRumour Of(ContentDb c, SaveData s, string classId)
        {
            var src = HeroSources.Of(c, classId);
            if (src == null) return null;
            var r = new HeroRumour { ClassId = classId, Kind = src.Kind };
            string hero = c.ClassName(classId);
            var open = src.Regions.Select(id => Progression.Region(c, id)).LastOrDefault(t => t != null && Progression.IsRegionOpen(c, s, t));
            var region = open ?? Progression.Region(c, src.Regions.FirstOrDefault());
            switch (src.Kind)
            {
                case HeroSourceKind.Stage:
                case HeroSourceKind.Request:
                    int at = c.CampaignStages().FindIndex(x => IdMatch.Same(x.Id, src.StageId));
                    if (open == null || at < 0 || !Progression.IsStageUnlocked(c, s, at)) { r.Line = c.Ui("rumour/ahead", ("hero", hero), ("region", region?.Name)); break; }
                    r.RegionId = open.Id;
                    r.StageId = src.StageId;
                    r.Line = src.Kind == HeroSourceKind.Request
                        ? c.Ui("rumour/request", ("hero", hero), ("place", c.TryStage(src.StageId).Name), ("region", open.Name), ("item", c.ItemName(src.ItemId)))
                        : c.Ui("rumour/stage", ("hero", hero), ("place", c.TryStage(src.StageId).Name), ("region", open.Name));
                    break;
                case HeroSourceKind.Wanderer:
                    r.RegionId = open?.Id;
                    r.Line = c.Ui(open != null ? "rumour/wanderer" : "rumour/ahead", ("hero", hero), ("region", region?.Name));
                    break;
                case HeroSourceKind.Mercenary:
                    if (Mercenaries.Open(s)) r.Station = CampMenu.Mercenaries;
                    r.Line = c.Ui("rumour/mercenary", ("hero", hero));
                    break;
                case HeroSourceKind.Summon:
                    if (CampUnlocks.SummonOpen(s)) r.Station = CampMenu.Summon;
                    r.Line = c.Ui("rumour/summon", ("hero", hero));
                    break;
                case HeroSourceKind.Keeper: r.Line = c.Ui("rumour/keeper"); break;
                default: r.Line = c.Ui("rumour/story"); break; // never who, nor where
            }
            return r;
        }

        /// <summary>Every hero the player may still find, those with an open Go to first.</summary>
        public static List<HeroRumour> Unmet(ContentDb c, SaveData s) =>
            c.Classes.Values.Where(d => Summon.IsPartyHero(d) && s.Hero(d.Id) == null && !Permadeath.IsLost(s, d.Id))
                .OrderBy(d => d.Id, System.StringComparer.Ordinal).Select(d => Of(c, s, d.Id)).Where(r => r != null)
                .OrderBy(r => r.CanGo ? 0 : 1).ThenBy(r => r.Kind).ToList();
    }
}
