using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using Newtonsoft.Json;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T3396: loadout profiles: saving, Last used, applying and what an apply leaves out.</summary>
    public class LoadoutProfileTests
    {
        private const string A = "knight", B = "alchemist";
        private static ContentDb C => TestKit.Real;

        private static SaveData NewSave()
        {
            var s = Progression.NewGame(C, "Profiles", new[] { A, B });
            foreach (var id in new[] { A, B })
            {
                Progression.RaiseTo(C, s.Hero(id), 30);
                foreach (var slot in Equipment.AllSlots) Equipment.Unequip(C, s, s.Hero(id), slot);
            }
            return s;
        }

        /// <summary>Two torso pieces both heroes can wear, none owned.</summary>
        private static (string first, string second) Torsos(SaveData s)
        {
            var ids = C.Items.Values.Where(i => Equipment.Fits(C, s.Hero(A), i, EquipmentSlot.Torso) && Equipment.Fits(C, s.Hero(B), i, EquipmentSlot.Torso)
                && s.Count(i.Id) == 0).Select(i => i.Id).OrderBy(i => i, System.StringComparer.Ordinal).Take(2).ToList();
            Assert.That(ids.Count, Is.EqualTo(2));
            return (ids[0], ids[1]);
        }

        /// <summary>The knight in <c>first</c> with that saved as "Anti-armor", then changed to <c>second</c> with the bar reversed.</summary>
        private static (SaveData s, HeroSave h, string first, string second, List<string> bar) SavedThenChanged()
        {
            var s = NewSave();
            var h = s.Hero(A);
            var (first, second) = Torsos(s);
            s.AddItem(first, 1);
            s.AddItem(second, 1);
            Assert.That(Equipment.Equip(C, s, h, EquipmentSlot.Torso, first).Ok, Is.True);
            h.Bar = Progression.RosterActives(C, C.Class(A)).Take(Progression.MaxBarSlots).ToList();
            Abilities.PadBar(h);
            var bar = h.Bar.ToList();
            Assert.That(LoadoutProfiles.Save(h, 0, "Anti-armor"), Is.True);
            Assert.That(Equipment.Equip(C, s, h, EquipmentSlot.Torso, second).Ok, Is.True);
            h.Bar.Reverse();
            return (s, h, first, second, bar);
        }

        [Test]
        public void A_save_puts_the_gear_and_the_bar_back()
        {
            var (s, h, first, second, bar) = SavedThenChanged();
            var done = LoadoutProfiles.Apply(C, s, h, ProfileKind.Save1);
            Assert.That(done.Applied, Is.True);
            Assert.That(done.Skipped, Is.Empty);
            Assert.That(Equipment.Equipped(h, EquipmentSlot.Torso), Is.EqualTo(first));
            Assert.That(h.Bar, Is.EqualTo(bar));
            Assert.That(s.Count(second), Is.EqualTo(1), "the piece taken off is back in the bag");
            Assert.That(s.Count(first), Is.Zero);
        }

        [Test]
        public void The_profile_a_hero_is_on_is_the_one_an_apply_would_not_change()
        {
            var (s, h, _, _, _) = SavedThenChanged();
            Assert.That(LoadoutProfiles.Current(C, s, h), Is.Not.EqualTo(ProfileKind.Save1), "changed since the save");
            LoadoutProfiles.Apply(C, s, h, ProfileKind.Save1);
            Assert.That(LoadoutProfiles.Current(C, s, h), Is.EqualTo(ProfileKind.Save1));
            LoadoutProfiles.NoteUsed(h);
            Assert.That(LoadoutProfiles.Current(C, s, h), Is.EqualTo(ProfileKind.Save1), "a save is named before Last used");
        }

        [Test]
        public void A_save_of_nothing_is_never_the_profile_a_hero_is_on()
        {
            var s = NewSave();
            var h = s.Hero(A);
            h.Bar.Clear();
            Assert.That(LoadoutProfiles.Save(h, 0), Is.True);
            Assert.That(LoadoutProfiles.Current(C, s, h), Is.Not.EqualTo(ProfileKind.Save1));
        }

        [Test]
        public void Gear_on_another_hero_is_listed_and_not_taken()
        {
            var (s, h, first, second, bar) = SavedThenChanged();
            Assert.That(Equipment.Equip(C, s, s.Hero(B), EquipmentSlot.Torso, first).Ok, Is.True);
            var skip = LoadoutProfiles.Apply(C, s, h, ProfileKind.Save1).Skipped.Single();
            Assert.That(skip.Reason, Is.EqualTo(ProfileSkipReason.WornElsewhere));
            Assert.That(skip.Id, Is.EqualTo(first));
            Assert.That(skip.WornBy, Is.EqualTo(B));
            Assert.That(Equipment.Equipped(s.Hero(B), EquipmentSlot.Torso), Is.EqualTo(first));
            Assert.That(Equipment.Equipped(h, EquipmentSlot.Torso), Is.EqualTo(second), "a skipped slot keeps what it had");
            Assert.That(h.Bar, Is.EqualTo(bar), "the rest still applies");
        }

        [Test]
        public void Missing_and_broken_gear_are_told_apart()
        {
            var (s, h, first, _, _) = SavedThenChanged();
            s.AddItem(first, -1);
            Assert.That(LoadoutProfiles.Apply(C, s, h, ProfileKind.Save1).Skipped.Single().Reason, Is.EqualTo(ProfileSkipReason.Missing));
            s.AddBroken(first, 1);
            Assert.That(LoadoutProfiles.Apply(C, s, h, ProfileKind.Save1).Skipped.Single().Reason, Is.EqualTo(ProfileSkipReason.Broken));
        }

        [Test]
        public void An_ability_no_longer_known_is_skipped()
        {
            var (s, h, _, _, bar) = SavedThenChanged();
            h.Known.Remove(bar[0]);
            h.Bar = new List<string> { null, null, null, null };
            var skip = LoadoutProfiles.Apply(C, s, h, ProfileKind.Save1).Skipped.Single();
            Assert.That(skip.Reason, Is.EqualTo(ProfileSkipReason.NotLearned));
            Assert.That(skip.Id, Is.EqualTo(bar[0]));
            Assert.That(h.Bar[0], Is.Null);
            Assert.That(h.Bar.Skip(1), Is.EqualTo(bar.Skip(1)));
        }

        [Test]
        public void An_item_is_slotted_only_while_the_bag_holds_one()
        {
            var s = NewSave();
            var h = s.Hero(A);
            string potion = CampRoutine.StopgapPotion, entry = "item:" + potion;
            s.AddItem(potion, 1 - s.Count(potion));
            h.Bar = new List<string> { entry, null, null, null };
            LoadoutProfiles.Save(h, 1);
            h.Bar[0] = null;
            Assert.That(LoadoutProfiles.Apply(C, s, h, ProfileKind.Save2).Skipped, Is.Empty);
            Assert.That(h.Bar[0], Is.EqualTo(entry));
            h.Bar[0] = null;
            s.AddItem(potion, -1);
            Assert.That(LoadoutProfiles.Apply(C, s, h, ProfileKind.Save2).Skipped.Single().Id, Is.EqualTo(potion));
            Assert.That(h.Bar[0], Is.Null);
        }

        [Test]
        public void Battle_start_writes_last_used()
        {
            var (s, h, _, second, _) = SavedThenChanged();
            Assert.That(h.Profiles.LastUsed, Is.Null);
            BattleFactory.Build(C, s, C.CampaignStages()[0], 1);
            Assert.That(h.Profiles.LastUsed.Gear[EquipmentSlot.Torso], Is.EqualTo(second));
            Assert.That(h.Profiles.LastUsed.Bar, Is.EqualTo(h.Bar));
            Assert.That(h.Profiles.LastUsed.Bar, Is.Not.SameAs(h.Bar));
        }

        [Test]
        public void Recommended_sets_the_class_bar_and_keeps_the_gear()
        {
            var (s, h, _, second, _) = SavedThenChanged();
            h.Bar = new List<string> { null, null, null, null };
            var done = LoadoutProfiles.Apply(C, s, h, ProfileKind.Recommended);
            Assert.That(done.Applied, Is.True);
            Assert.That(done.Skipped, Is.Empty);
            Assert.That(Equipment.Equipped(h, EquipmentSlot.Torso), Is.EqualTo(second));
            Assert.That(h.Bar.Where(e => e != null), Is.Unique);
            Assert.That(h.Bar.Count(e => e != null && !e.StartsWith("item:")), Is.GreaterThanOrEqualTo(3));
        }

        [Test]
        public void Names_are_optional_kept_on_overwrite_and_cleaned()
        {
            var h = NewSave().Hero(A);
            Assert.That(LoadoutProfiles.Save(h, 0), Is.True);
            Assert.That(h.Profiles.Saves[0].Name, Is.Null);
            Assert.That(LoadoutProfiles.Rename(h, 0, "  <b>Anti-armor</b> "), Is.True);
            LoadoutProfiles.Save(h, 0);
            Assert.That(h.Profiles.Saves[0].Name, Is.EqualTo("Anti-armor"));
            LoadoutProfiles.Save(h, 0, "");
            Assert.That(h.Profiles.Saves[0].Name, Is.Null);
            Assert.That(LoadoutProfiles.Rename(h, 1, "Empty"), Is.False);
            Assert.That(LoadoutProfiles.Save(h, LoadoutProfiles.SaveSlots), Is.False);
        }

        [Test]
        public void An_empty_profile_changes_nothing()
        {
            var s = NewSave();
            var h = s.Hero(A);
            var bar = h.Bar.ToList();
            Assert.That(LoadoutProfiles.Apply(C, s, h, ProfileKind.Save2).Applied, Is.False);
            Assert.That(LoadoutProfiles.Apply(C, s, h, ProfileKind.LastUsed).Applied, Is.False);
            Assert.That(h.Bar, Is.EqualTo(bar));
        }

        [Test]
        public void Profiles_survive_the_save_file_and_an_older_save_loads_without_them()
        {
            var (_, h, first, _, _) = SavedThenChanged();
            var back = JsonConvert.DeserializeObject<HeroSave>(JsonConvert.SerializeObject(h), ContentLoader.Settings);
            LoadoutProfiles.Sanitize(back);
            Assert.That(back.Profiles.Saves.Length, Is.EqualTo(LoadoutProfiles.SaveSlots));
            Assert.That(back.Profiles.Saves[0].Name, Is.EqualTo("Anti-armor"));
            Assert.That(back.Profiles.Saves[0].Gear[EquipmentSlot.Torso], Is.EqualTo(first));

            var old = new HeroSave { ClassId = A, Profiles = null };
            LoadoutProfiles.Sanitize(old);
            Assert.That(old.Profiles.Saves, Is.EqualTo(new LoadoutProfile[] { null, null }));
        }

        [Test]
        public void A_save_named_for_a_known_foe_answers_its_stage()
        {
            var s = NewSave();
            var h = s.Hero(A);
            var armored = C.CampaignStages().First(st => ElementCounters.Foes(C, st).Any(d => d.Plates.Count > 0));
            LoadoutProfiles.Save(h, 1, "Anti-Armor");
            s.ClearedStages.Remove(armored.Id);
            s.StageAttempts = new Dictionary<string, int> { [armored.Id] = 1 }; // lost there once: its foes are known
            Assert.That(LoadoutProfiles.ForStage(C, s, h, armored), Is.EqualTo(ProfileKind.Save2));
            LoadoutProfiles.Rename(h, 1, "Healing");
            Assert.That(LoadoutProfiles.ForStage(C, s, h, armored), Is.Null);
        }

        private sealed class Sink : IBalanceLog
        {
            public readonly List<IReadOnlyDictionary<string, object>> Applies = new List<IReadOnlyDictionary<string, object>>();
            public void Record(string name, IReadOnlyDictionary<string, object> fields) { if (name == "profile.apply") Applies.Add(fields); }
        }

        [Test]
        public void Each_apply_is_counted_by_kind()
        {
            var (s, h, _, _, _) = SavedThenChanged();
            var sink = new Sink();
            var before = BalanceLog.Sink;
            BalanceLog.Sink = sink;
            try
            {
                LoadoutProfiles.Apply(C, s, h, ProfileKind.Save1);
                LoadoutProfiles.Apply(C, s, h, ProfileKind.Recommended);
                LoadoutProfiles.Apply(C, s, h, ProfileKind.Save2); // empty: not an apply
            }
            finally { BalanceLog.Sink = before; }
            Assert.That(sink.Applies.Select(e => e["kind"]), Is.EqualTo(new[] { "Save1", "Recommended" }));
        }
    }
}
