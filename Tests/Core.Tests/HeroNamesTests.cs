using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Core.Rules;
using Convergence.Meta;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T3753 (BIBLE 25.6.8): a hero's custom name and class title: the unlock rule, cleaning, wording and saving.</summary>
    public class HeroNamesTests
    {
        private const string Id = "alchemist";
        private static ContentDb Real => TestKit.Real;
        private static SaveData NewSave() => Progression.NewGame(Real, "Names", new[] { Id, "knight" });

        /// <summary>The abilities Tomes can teach <paramref name="cls"/> that its class doesn't have.</summary>
        private static List<string> TomesFor(ClassDef cls) =>
            Real.Items.Values.Where(i => i.Type == ItemType.Tome).Select(i => RewardCatalog.TaughtBy(Real, i))
                .Where(a => RewardCatalog.AllowedFor(a, cls) && !cls.Abilities.Contains(a.Id)).Select(a => a.Id).Distinct().ToList();

        private static void Learn(HeroSave h, int n) => h.Known.AddRange(TomesFor(Real.Class(h.ClassId)).Take(n));

        [Test]
        public void The_title_opens_at_the_threshold_and_not_one_before()
        {
            var s = NewSave();
            var h = s.Hero(Id);
            Learn(h, HeroNames.TitleAt - 1);
            Assert.That(HeroNames.OffPath(Real, h), Is.EqualTo(HeroNames.TitleAt - 1));
            Assert.That(HeroNames.TitleUnlocked(Real, h), Is.False);
            Assert.That(HeroNames.SetTitle(Real, s, Id, "The Bold").Ok, Is.False);
            Assert.That(h.CustomTitle, Is.Null);

            h.Known.Add(TomesFor(Real.Class(Id))[HeroNames.TitleAt - 1]);
            Assert.That(HeroNames.TitleUnlocked(Real, h), Is.True);
            Assert.That(HeroNames.SetTitle(Real, s, Id, "The Bold").Ok, Is.True);
            Assert.That(h.CustomTitle, Is.EqualTo("The Bold"));
        }

        [Test]
        public void Class_abilities_repeats_and_unknown_ids_do_not_count()
        {
            var h = NewSave().Hero(Id);
            h.Known.AddRange(Real.Class(Id).Abilities);
            h.Known.Add("no_such_ability");
            Assert.That(HeroNames.OffPath(Real, h), Is.Zero);
            Learn(h, 1);
            Learn(h, 1);
            Assert.That(HeroNames.OffPath(Real, h), Is.EqualTo(1));
        }

        [Test]
        public void Every_hero_class_can_reach_the_title()
        {
            foreach (var cls in Real.Classes.Values.Where(x => x.Team == Team.Hero))
                Assert.That(TomesFor(cls).Count, Is.GreaterThanOrEqualTo(HeroNames.TitleAt), cls.Id);
        }

        [Test]
        public void A_title_once_set_stays_and_stays_editable()
        {
            var s = NewSave();
            var h = s.Hero(Id);
            h.CustomTitle = "The Bold";
            Assert.That(HeroNames.OffPath(Real, h), Is.Zero);
            Assert.That(HeroNames.Full(Real, s, Id), Does.EndWith("The Bold"));
            Assert.That(HeroNames.SetTitle(Real, s, Id, "The Bolder").Ok, Is.True);
            Assert.That(h.CustomTitle, Is.EqualTo("The Bolder"));
        }

        [Test]
        public void A_tamed_monster_takes_a_name_but_no_title()
        {
            var s = NewSave();
            var h = s.Hero(Id);
            h.Domesticated = true;
            Learn(h, HeroNames.TitleAt);
            Assert.That(HeroNames.TitleUnlocked(Real, h), Is.False);
            Assert.That(HeroNames.SetTitle(Real, s, Id, "The Bold").Ok, Is.False);
            Assert.That(HeroNames.SetName(Real, s, Id, "Fang").Ok, Is.True);
            Assert.That(HeroNames.Short(Real, s, Id), Is.EqualTo("Fang"));
        }

        [TestCase("  Romina \t\n  Vale ", "Romina Vale")]
        [TestCase("<b>Romina</b>", "Romina")]
        [TestCase("Ro<mi{na}\\", "Romina")]
        [TestCase("Ro\u200Bmi\u0007na\uD83D\uDE00", "Romina")]
        [TestCase("Zo\u00EB O'Neil", "Zo\u00EB O'Neil")]
        [TestCase("<>", null)]
        [TestCase("   ", null)]
        [TestCase(null, null)]
        public void Clean_keeps_plain_text(string raw, string kept) =>
            Assert.That(HeroNames.Clean(raw, HeroNames.MaxName), Is.EqualTo(kept));

        [Test]
        public void Names_and_titles_are_capped_with_no_trailing_space()
        {
            Assert.That(HeroNames.Clean(new string('a', 50), HeroNames.MaxName), Has.Length.EqualTo(HeroNames.MaxName));
            Assert.That(HeroNames.Clean(new string('a', HeroNames.MaxName - 1) + " b", HeroNames.MaxName), Is.EqualTo(new string('a', HeroNames.MaxName - 1)));
            Assert.That(HeroNames.Clean("The Cold Blooded Killer", HeroNames.MaxTitle), Is.EqualTo("The Cold Blooded Killer"));
        }

        [Test]
        public void The_wording_follows_what_is_set_and_reset_clears_it()
        {
            var s = NewSave();
            var h = s.Hero(Id);
            string cls = Real.ClassName(Id);
            Assert.That(HeroNames.Short(Real, s, Id), Is.EqualTo(cls));
            Assert.That(HeroNames.Full(Real, s, Id), Is.EqualTo(cls));

            Assert.That(HeroNames.SetName(Real, s, Id, "Romina").Ok, Is.True);
            Assert.That(HeroNames.Short(Real, s, Id), Is.EqualTo("Romina"));
            Assert.That(HeroNames.Full(Real, s, Id), Is.EqualTo("Romina, The " + cls));

            Learn(h, HeroNames.TitleAt);
            HeroNames.SetTitle(Real, s, Id, "The Cold Blooded Killer");
            Assert.That(HeroNames.Full(Real, s, Id), Is.EqualTo("Romina, The Cold Blooded Killer"));
            Assert.That(h.ClassId, Is.EqualTo(Id));

            Assert.That(HeroNames.SetName(Real, s, Id, "<>").Ok, Is.False);
            Assert.That(h.CustomName, Is.EqualTo("Romina"), "a refused name changes nothing");
            Assert.That(HeroNames.SetName(Real, s, Id, "").Ok, Is.True);
            Assert.That(h.CustomName, Is.Null);
            HeroNames.SetName(Real, s, Id, cls);
            Assert.That(h.CustomName, Is.Null, "the class's own name is no custom name");

            h.CustomName = "Romina";
            Assert.That(HeroNames.Reset(Real, s, Id).Ok, Is.True);
            Assert.That(h.CustomName, Is.Null);
            Assert.That(h.CustomTitle, Is.Null);
            Assert.That(HeroNames.Full(Real, s, Id), Is.EqualTo(cls));
            Assert.That(HeroNames.SetName(Real, s, "nobody", "Romina").Ok, Is.False);
        }

        [Test]
        public void Saving_the_rename_page_sets_both_or_neither()
        {
            var s = NewSave();
            var h = s.Hero(Id);
            Assert.That(HeroNames.IsCustom(h), Is.False);
            Assert.That(HeroNames.Set(Real, s, Id, "Romina", "The Bold").Ok, Is.False, "the title is still locked");
            Assert.That(h.CustomName, Is.Null, "a refused title takes the name back too");
            Assert.That(HeroNames.Set(Real, s, Id, "Romina", null).Ok, Is.True, "a shut title box leaves the title alone");
            Assert.That(HeroNames.IsCustom(h), Is.True);
            Assert.That(HeroNames.Title(h), Is.Null);

            Learn(h, HeroNames.TitleAt);
            Assert.That(HeroNames.Set(Real, s, Id, "Vale", "<>").Ok, Is.False);
            Assert.That(h.CustomName, Is.EqualTo("Romina"));
            Assert.That(HeroNames.Set(Real, s, Id, "Vale", "The Bold").Message, Does.Contain("Vale, The Bold"));
            Assert.That(HeroNames.Title(h), Is.EqualTo("The Bold"));
            Assert.That(HeroNames.Set(Real, s, "nobody", "Vale", "The Bold").Ok, Is.False);
        }

        [Test]
        public void Began_takes_the_right_article()
        {
            Assert.That(HeroNames.Began(Real, Id), Is.EqualTo("began as an Alchemist"));
            Assert.That(HeroNames.Began(Real, "knight"), Is.EqualTo("began as a " + Real.ClassName("knight")));
        }

        [Test]
        public void Name_and_title_survive_a_save_round_trip()
        {
            var s = NewSave();
            s.Hero(Id).CustomName = "Romina";
            s.Hero(Id).CustomTitle = "The Cold Blooded Killer";
            var back = SaveSync.Sync(SaveFiles.Deserialize(SaveFiles.Serialize(s)), Real);
            Assert.That(HeroNames.Full(Real, back, Id), Is.EqualTo("Romina, The Cold Blooded Killer"));
            Assert.That(back.Hero("knight").CustomName, Is.Null);
        }

        /// <summary>GG-T3755: the battle shows the custom name; everything the rules read stays the class's.</summary>
        [Test]
        public void A_renamed_hero_fights_under_its_name_and_its_class_id()
        {
            var s = NewSave();
            HeroNames.SetName(Real, s, Id, "Romina Vale");
            Learn(s.Hero(Id), HeroNames.TitleAt);
            HeroNames.SetTitle(Real, s, Id, "The Bold");
            var state = BattleEngine.Create(Real, BattleFactory.Build(Real, s, Real.CampaignStages()[0].Id, 7), new List<BattleEvent>());
            foreach (var battle in new[] { state, state.Clone() })
            {
                var u = battle.Units.Single(x => x.IsHero && x.Def.Id == Id);
                Assert.That(u.Name, Is.EqualTo("Romina\u00A0Vale"), "its space doesn't break, so a wrapped line keeps it whole");
                Assert.That(u.CustomTitle, Is.EqualTo("The Bold"));
                Assert.That(u.Title, Is.Null, "a bounty's title is something else");
                Assert.That(u.Def.Name, Is.EqualTo(Real.Class(Id).Name));
                foreach (var other in battle.Units.Where(x => x != u))
                {
                    Assert.That(other.CustomName, Is.Null);
                    Assert.That(other.Name, Is.EqualTo(other.Title ?? other.Def.Name));
                }
            }
        }

        /// <summary>GG-T3756: a named hero speaks under its own name, whatever the scene calls it; the art stays the class's.</summary>
        [Test]
        public void A_renamed_hero_speaks_under_its_name_with_its_class_portrait()
        {
            var s = NewSave();
            var def = new DialogueDef { Id = "names-test", Speakers = new List<DialogueSpeaker>(), Nodes = new List<DialogueNode>() };
            var run = new DialogueRunner(Real, s, def);
            var plain = new DialogueSpeaker { Id = "a", Class = Id };
            var authored = new DialogueSpeaker { Id = "a", Class = Id, Name = "The Old Hand" };
            Assert.That(run.Resolve(plain), Is.EqualTo((Real.ClassName(Id), Real.Class(Id).Id)), "no custom name: the class");
            Assert.That(run.Resolve(authored).name, Is.EqualTo("The Old Hand"));

            HeroNames.SetName(Real, s, Id, "Romina");
            Assert.That(run.Resolve(plain), Is.EqualTo(("Romina", Real.Class(Id).Id)));
            Assert.That(run.Resolve(authored), Is.EqualTo(("Romina", Real.Class(Id).Id)), "an authored name doesn't hide it");
            Assert.That(run.Resolve(new DialogueSpeaker { Id = "b", Class = "knight" }).name, Is.EqualTo(Real.ClassName("knight")));
            Assert.That(run.Resolve(new DialogueSpeaker { Id = "smith", Name = "Blacksmith", Portrait = "tinkerer" }), Is.EqualTo(("Blacksmith", "tinkerer")));
        }

        [Test]
        public void A_sentence_drops_the_article_before_a_custom_name_only()
        {
            var s = NewSave();
            string Line(string n) => $"The {n} learns it. Tap the smith, then the {n}'s bar.";
            Assert.That(HeroNames.Say(Real, s, Id, Line), Is.EqualTo(Line(Real.ClassName(Id))));
            s.Hero(Id).CustomName = "smith";
            Assert.That(HeroNames.Say(Real, s, Id, Line), Is.EqualTo("smith learns it. Tap the smith, then smith's bar."));
        }

        [Test]
        public void An_old_save_without_the_fields_loads_with_class_names()
        {
            var s = NewSave();
            var root = JObject.Parse(SaveFiles.Serialize(s));
            foreach (JObject h in (JArray)root["Roster"]) { h.Remove("CustomName"); h.Remove("CustomTitle"); }
            var back = SaveSync.Sync(SaveFiles.Deserialize(root.ToString()), Real);
            Assert.That(back.Roster.Select(h => h.ClassId), Is.EqualTo(s.Roster.Select(h => h.ClassId)));
            Assert.That(back.Roster.All(h => h.CustomName == null && h.CustomTitle == null), Is.True);
            Assert.That(HeroNames.Full(Real, back, Id), Is.EqualTo(Real.ClassName(Id)));
        }
    }
}
