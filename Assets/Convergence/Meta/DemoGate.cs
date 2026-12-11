using System;
using System.Collections.Generic;
using Convergence.Core.Content;

namespace Convergence.Meta
{
    /// <summary>
    /// GG-T2920 (docs/DEMO.md section 4): the demo build's "no access to the rest of the game", engine-free. App's
    /// StorylineRunner.Enter sets <see cref="Allows"/> while the demo runs (Demo.Active: the running chapter's
    /// <see cref="ChapterDef.Allows"/>, nothing between chapters): on Play, at the storyline's End, and (GG-T2947) on
    /// Continue and a slot Load, which restore the chapter the save records (SaveData.StorylineId/ChapterId);
    /// null in the full game, where everything stays as it is. <see cref="Apply"/> closes the Camp rows a chapter does not
    /// open; App's ScreenRouter refuses the matching screens, so every other entry point (a vendor page, a quest link, a
    /// coach) is shut by the same rule.
    /// </summary>
    public static class DemoGate
    {
        /// <summary>The hint and toast of a destination the demo keeps shut.</summary>
        public const string Hint = "Not in the demo";

        /// <summary>The running chapter's rule, or null outside the demo (everything open).</summary>
        public static Func<StorySystem, bool> Allows;

        public static bool Active => Allows != null;

        /// <summary>True outside the demo, or when the running chapter opens <paramref name="system"/>.</summary>
        public static bool Open(StorySystem system) => Allows == null || Allows(system);

        /// <summary>Whether a Camp destination (a <see cref="CampMenu"/> id) may open in the demo. The world list, the
        /// Crucible, the caravan, bounties and New Game+ never open (no demo chapter opens them); reading rows
        /// (heroes, items, talk, codex, settings) always do.</summary>
        public static bool DestinationOpen(string id)
        {
            if (Allows == null) return true;
            switch (id)
            {
                case CampMenu.Campaign: case CampMenu.Crucible: case CampMenu.Caravan: case CampMenu.Bounties:
                case CampMenu.NewGamePlus: case CampMenu.Respec:
                    return false;
                case CampMenu.Inn: return Open(StorySystem.Inn) || Open(StorySystem.Camp); // the Rest row: inn bed or camp rest
                case CampMenu.Summon: case CampMenu.Mercenaries: return Open(StorySystem.Summon);
                case CampMenu.Shop: case CampMenu.Diamonds: return Open(StorySystem.Shop);
                case CampMenu.Blacksmith: case CampMenu.Alchemist: case CampMenu.Aetherist: case CampMenu.Enchantress:
                    return Open(StorySystem.Forge);
                default: return true;
            }
        }

        /// <summary>Closes, in place, every destination the running chapter keeps shut: dimmed with <see cref="Hint"/>,
        /// no badge. A no-op outside the demo.</summary>
        public static void Apply(List<CampDestination> menu)
        {
            if (Allows == null || menu == null) return;
            foreach (var d in menu)
            {
                if (d == null || !d.Open || DestinationOpen(d.Id)) continue;
                d.Open = false;
                d.Hint = Hint;
                d.Badge = false;
                d.Value = "";
            }
        }
    }
}
