using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;

namespace Convergence.App
{
    /// <summary>
    /// GG-T2926: plays any storyline (Resources/Content/storylines/&lt;id&gt;.json). The demo build runs it on
    /// <see cref="Demo.StorylineId"/>, the full game on <see cref="ContentDb.FullGameId"/> (whose chapters still play through
    /// the road and region flow). It holds the running storyline and chapter, gates the systems a chapter does not open
    /// (replacing the old Demo.Preset wiring: <see cref="DemoGate.Allows"/> is set from here), turns a chapter's card key
    /// into a crawl screen, and runs the storyline's End (the buy page, the credits or the next storyline), recording the
    /// Pioneer Pack carry-over first.
    /// </summary>
    public static class StorylineRunner
    {
        /// <summary>The storyline this build plays: the demo's in a demo build, else the full game's.</summary>
        public static string BuildStorylineId => Demo.Active ? Demo.StorylineId : ContentDb.FullGameId;

        /// <summary>The running storyline, or null before one starts.</summary>
        public static StorylineDef Storyline { get; private set; }

        /// <summary>The running chapter, or null between chapters (title, cards, the buy page).</summary>
        public static ChapterDef Chapter { get; private set; }

        /// <summary>Makes <paramref name="chapter"/> of <paramref name="storyline"/> the running one (null: between chapters)
        /// and sets the gate: in the demo, every system the chapter does not open stays shut. GG-T2947: the current save
        /// records both (<see cref="Convergence.Meta.SaveData.StorylineId"/>, <see cref="Convergence.Meta.SaveData.ChapterId"/>)
        /// so Continue and a slot Load can <see cref="Restore"/> them.</summary>
        public static void Enter(StorylineDef storyline, ChapterDef chapter)
        {
            Storyline = storyline;
            Chapter = chapter;
            DemoGate.Allows = Demo.Active ? (System.Func<StorySystem, bool>)Allows : null;
            var save = GameApp.I?.Save;
            if (save == null) return;
            save.StorylineId = storyline?.Id;
            save.ChapterId = chapter?.Id;
        }

        /// <summary>GG-T2947: Continue and a slot Load: makes <paramref name="save"/>'s recorded storyline and chapter the
        /// running ones again (the build's own storyline, between chapters, when it records none or an unknown one).</summary>
        public static void Restore(Convergence.Meta.SaveData save)
        {
            var c = GameApp.I?.Content;
            var storyline = c?.TryStoryline(save?.StorylineId) ?? c?.TryStoryline(BuildStorylineId);
            var chapter = save?.ChapterId == null ? null
                : storyline?.Chapters?.Find(ch => ch != null && string.Equals(ch.Id, save.ChapterId, System.StringComparison.OrdinalIgnoreCase));
            Enter(storyline, chapter);
        }

        /// <summary>GG-T2947: the demo title's Play: the storyline's cold open (<see cref="StorylineDef.Open"/>), then its
        /// first chapter (<see cref="Play"/>). With no chapters, the cold open then Camp. The stack resets to it.</summary>
        public static void Begin(StorylineDef storyline)
        {
            var app = GameApp.I;
            if (app == null || storyline == null) return;
            var first = Chapters(storyline).FirstOrDefault(ch => ch != null);
            var next = first == null ? new HubScreen() : Screen(first, storyline);
            app.Router.ResetTo(Card(storyline.Open, next));
        }

        /// <summary>Between chapters: the storyline stays, no chapter runs (the demo then opens nothing).</summary>
        public static void Leave() => Enter(Storyline, null);

        /// <summary>May <paramref name="system"/> open now? Always outside the demo; in it, only what the running chapter
        /// opens (nothing between chapters).</summary>
        public static bool Allows(StorySystem system) => !Demo.Active || (Chapter != null && Chapter.Allows(system));

        /// <summary>The storyline's chapter after <paramref name="chapter"/>, or null at its end.</summary>
        public static ChapterDef NextChapter(StorylineDef storyline, ChapterDef chapter)
        {
            var list = storyline?.Chapters;
            if (list == null) return null;
            int i = chapter == null ? -1 : list.IndexOf(chapter);
            return i + 1 < list.Count ? list[i + 1] : null;
        }

        /// <summary>The crawl screen for a storyline crawl key, then <paramref name="next"/>; <paramref name="next"/> itself
        /// when the key has no words yet. A campaign crawl key plays its record; a storyline's own key
        /// (<see cref="Storylines.KeyPrefix"/>) plays its Prose paragraphs.</summary>
        public static GameScreen Card(string key, GameScreen next, string backdrop = null)
        {
            if (string.IsNullOrWhiteSpace(key)) return next;
            var c = GameApp.I?.Content;
            if (c == null) return next;
            var record = c.CrawlRecord(key);
            if (record != null) return new StoryCrawlScreen(record, next);
            if (!c.StoryParagraphs.TryGetValue(key, out var paragraphs) || paragraphs == null) return next;
            var text = string.Join("\n\n", paragraphs.Where(p => !string.IsNullOrWhiteSpace(p)));
            return string.IsNullOrEmpty(text) ? next : new StoryCrawlScreen(null, text, backdrop ?? "cityruins", next);
        }

        /// <summary>The storyline's End: records the Pioneer Pack carry-over when the storyline carries it (the wallet is
        /// persisted), then its last card, then the buy page, the credits (then the title) or the next storyline's
        /// opening card. The stack resets to it.</summary>
        public static void End(StorylineDef storyline)
        {
            var app = GameApp.I;
            if (app == null || storyline == null) return;
            if (PioneerPack.CarriesOver(storyline) && PioneerPack.RecordDemoCompleted(DiamondExchange.Wallet, System.DateTime.UtcNow))
            {
                DiamondExchange.WalletDirty = true;
                app.PersistWallet();
            }
            var end = storyline.End ?? new StoryEndDef();
            GameScreen after;
            switch (end.Action)
            {
                case StoryEndAction.BuyPage:
                    Enter(storyline, null);
                    after = new DemoBuyScreen();
                    break;
                case StoryEndAction.Next:
                    var next = app.Content?.TryStoryline(end.Next);
                    Enter(next, null);
                    after = next == null ? new TitleScreen() : Card(next.Open, new HubScreen());
                    break;
                default:
                    Enter(storyline, null);
                    after = new CreditsScreen(() => new TitleScreen());
                    break;
            }
            app.Persist(); // GG-T2947: the save records it is between chapters
            app.Router.ResetTo(Card(end.Card, after));
        }

        /// <summary>GG-T2946: plays <paramref name="chapter"/> of <paramref name="storyline"/> (the running one when null):
        /// a chapter with a preset starts from a fresh save built from it (<see cref="BuildSave"/>, named for the Commander,
        /// kept in the current slot, setting out from camp), then the chapter's card, then the launch into its start stage
        /// (<see cref="StageLauncher.Screen"/>: any crawl or beat still due, then the battle). The stack resets to it.</summary>
        public static void Play(ChapterDef chapter, StorylineDef storyline = null)
        {
            var app = GameApp.I;
            if (app == null || chapter == null) return;
            app.Router.ResetTo(Screen(chapter, storyline));
        }

        /// <summary>GG-T2947: <see cref="Play"/>'s work without the reset: builds and keeps the chapter's save, makes it the
        /// running chapter and returns its card, then the launch.</summary>
        private static GameScreen Screen(ChapterDef chapter, StorylineDef storyline)
        {
            var app = GameApp.I;
            storyline ??= Storyline;
            var c = app.Content;
            string stage = Storylines.StartStage(c, chapter);
            var save = BuildSave(c, chapter, Commander.Name(app.Save, app.Profile?.Name));
            if (save != null)
            {
                if (stage != null && c.ThemeOf(stage) != null) TravelRules.SetOut(save);
                app.Save = save;
                app.MoveToWallet(-1, save);
                app.ApplySettings();
            }
            Enter(storyline, chapter);
            app.Persist();
            GameScreen next = stage == null || app.Save == null ? new HubScreen() : StageLauncher.Screen(stage);
            return Card(chapter.Card, next);
        }

        /// <summary>GG-T2941: a fresh save built from <paramref name="chapter"/>'s preset (null without one): the party's
        /// classes, the drills, tutorial and onboarding done, every campaign stage before the start stage cleared and the
        /// chapter and region crawls up to it seen, each hero raised to the preset's level with its weapon and armor set
        /// worn (an optional enchant on each piece) and its true wounds, then gold, bag, recipes, skill points, Camp Kits,
        /// food, HP, a full orb bank and a full ability bar as the preset says.</summary>
        public static Convergence.Meta.SaveData BuildSave(ContentDb c, ChapterDef chapter, string name)
        {
            var p = chapter?.Preset;
            if (c == null || p == null) return null;
            var classes = p.Party.Where(h => h != null && c.TryClass(h.Class) != null).Select(h => h.Class).ToList();
            var s = Progression.NewGame(c, name, classes.Take(Progression.MaxPartySize).ToList());
            foreach (var id in classes.Skip(Progression.MaxPartySize)) Summon.Join(c, s, id);
            s.TutorialDone = true;
            Drills.MarkAllCleared(c, s);
            Onboarding.Finish(s);

            var stages = c.CampaignStages();
            string start = Storylines.StartStage(c, chapter);
            int cleared = System.Math.Max(0, stages.FindIndex(x => string.Equals(x.Id, start, System.StringComparison.OrdinalIgnoreCase)));
            for (int i = 0; i < cleared; i++) { s.ClearedStages.Add(stages[i].Id); BestiaryRegions.RecordStage(s, stages[i]); }
            s.HighestClearedStage = cleared - 1;
            for (var ch = Story.ChapterDue(c, s); ch != null; ch = Story.ChapterDue(c, s)) Story.MarkChapterSeen(c, s, ch);
            int themeIndex = c.Campaign.Themes.FindIndex(t => t != null && start != null && t.Stages.Contains(start));
            for (int i = 0; i <= themeIndex; i++)
                if (c.Campaign.Themes[i].HasCrawl) Story.MarkRegionSeen(s, c.Campaign.Themes[i]);

            int level = System.Math.Max(1, p.Level);
            foreach (var hd in p.Party)
            {
                var h = hd == null ? null : s.Hero(hd.Class);
                if (h == null) continue;
                RaiseTo(c, h, level);
                h.VariantPending = false;
                h.SkillPoints = System.Math.Max(0, p.SkillPoints);
                if (hd.Weapon != null && c.TryItem(hd.Weapon) != null) Wear(c, s, h, EquipmentSlot.Weapon, hd.Weapon);
                var set = hd.ArmorSet != null && c.ArmorSets.TryGetValue(hd.ArmorSet, out var a) ? a : null;
                foreach (var piece in set?.Pieces ?? new List<string>())
                {
                    var item = c.TryItem(piece);
                    if (item == null || !Wear(c, s, h, item.Slot, item.Id)) continue;
                    if (hd.ArmorEnchant != null && h.Armor.TryGetValue(item.Slot, out var worn) && worn != null) worn.Enchant = hd.ArmorEnchant;
                }
                h.TrueWounds = System.Math.Max(0, hd.TrueWounds);
                if (p.HpPercent < 100)
                {
                    int max = Progression.Preview(c, h).MaxHp;
                    h.Hp = System.Math.Max(1, max * System.Math.Max(0, p.HpPercent) / 100);
                }
                if (p.FullBar) FillBar(c, s, h);
            }

            s.Gold = System.Math.Max(0, p.Gold);
            foreach (var kv in p.Bag ?? new Dictionary<string, int>())
                if (c.TryItem(kv.Key) is ItemDef bagItem) s.AddItem(bagItem.Id, System.Math.Max(1, kv.Value));
            foreach (var r in p.Recipes ?? new List<string>()) if (!string.IsNullOrWhiteSpace(r)) s.DiscoveredRecipes.Add(r);
            if (p.CampKits > 0) CampKits.Earn(s, p.CampKits);
            if (p.Food > 0) s.Food = p.Food;
            if (p.FullOrbs)
            {
                TravelRules.SetOut(s);
                s.CarriedMana = Convergence.Core.Battle.BattleConfig.PartyManaCapacity;
            }
            Codex.Sync(c, s);
            (s.CodexRead ??= new HashSet<string>()).UnionWith(s.Codex);
            return s;
        }

        /// <summary>Raises a hero to <paramref name="level"/> the way leveling would (as ScenarioBuilder.RaiseTo).</summary>
        private static void RaiseTo(ContentDb c, HeroSave h, int level)
        {
            int from = Progression.Level(h);
            if (from >= level) return;
            h.TotalXp = Formulas.TotalXpForLevel(level);
            h.SkillPoints += Formulas.SkillPointsForLevelUp(from, level);
            Progression.TrainTo(c, h);
        }

        /// <summary>Puts <paramref name="itemId"/> in the bag and on <paramref name="h"/>; takes it back out when it won't go on.</summary>
        private static bool Wear(ContentDb c, Convergence.Meta.SaveData s, HeroSave h, EquipmentSlot slot, string itemId)
        {
            s.AddItem(itemId, 1);
            if (Equipment.Equip(c, s, h, slot, itemId).Ok) return true;
            s.AddItem(itemId, -1);
            return false;
        }

        /// <summary>Every empty unlocked bar slot takes the next known ability not yet on the bar.</summary>
        private static void FillBar(ContentDb c, Convergence.Meta.SaveData s, HeroSave h)
        {
            int unlocked = Progression.UnlockedSlots(s);
            var spare = h.Known.Where(id => id != null && !h.Bar.Contains(id)).ToList();
            for (int slot = 0, k = 0; slot < unlocked && k < spare.Count; slot++)
            {
                if (slot < h.Bar.Count && h.Bar[slot] != null) continue;
                while (k < spare.Count && !Abilities.Assign(c, s, h, slot, spare[k++]).Ok) { }
            }
        }

        /// <summary>The chapter ids of <paramref name="storyline"/>, in play order (empty for none).</summary>
        public static IReadOnlyList<ChapterDef> Chapters(StorylineDef storyline) =>
            (IReadOnlyList<ChapterDef>)storyline?.Chapters ?? System.Array.Empty<ChapterDef>();
    }
}
