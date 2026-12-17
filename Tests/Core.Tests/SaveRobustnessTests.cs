using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Convergence.Core.Content;
using Convergence.Meta;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3095: what a slot file can look like on disk and how the engine-free save path (SaveFiles, then
    /// SaveSync, the same two steps SaveStore.TryRead takes) handles it. A truncated or corrupt file reads as
    /// "unreadable" (no save, or an exception SaveStore treats as corruption and answers with the backup); missing fields
    /// take the save's defaults; unknown fields are ignored; an empty slot is no save; every slot reads back what was written.</summary>
    public class SaveRobustnessTests
    {
        private string folder;

        [SetUp]
        public void MakeFolder()
        {
            folder = Path.Combine(Path.GetTempPath(), "gg-t3095-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
        }

        [TearDown]
        public void RemoveFolder()
        {
            try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
            catch (Exception) { /* a temp folder left behind is harmless */ }
        }

        private static SaveData Game(string name = "Robust")
        {
            var s = Progression.NewGame(Real, name);
            s.Gold = 4321;
            s.Flags.Add("robust-flag");
            s.AddItem("robust-item", 3);
            return s;
        }

        private static JObject Json(SaveData s) => JObject.Parse(SaveFiles.Serialize(s));

        /// <summary>The read SaveStore.TryRead does: Deserialize, then Sync against content.</summary>
        private static SaveData Read(string text) => SaveSync.Sync(SaveFiles.Deserialize(text), Real, "Profile");

        /// <summary>Unreadable the way SaveStore needs it: no save comes back, either as null ("empty file") or as an
        /// exception that isn't one SaveStore keeps the files for (IO, access, another version), so it falls back to the
        /// slot's backup instead of leaving a broken file in charge.</summary>
        private static void AssertUnreadable(string text, string what)
        {
            SaveData s;
            try { s = Read(text); }
            catch (Exception e)
            {
                Assert.That(e, Is.Not.InstanceOf<IOException>().And.Not.InstanceOf<UnauthorizedAccessException>().And.Not.InstanceOf<SaveSync.SaveVersionException>(),
                    what + ": the failure must read as corruption, not as a reason to keep the file");
                return;
            }
            Assert.That(s, Is.Null, what + " read as a save");
        }

        // ---- truncated JSON ----

        /// <summary>A write cut off part way (a dead battery mid-save) leaves a prefix of the file: every prefix of a real
        /// save is unreadable, never a half-filled save that loads as if it were whole.</summary>
        [Test]
        public void Every_truncation_of_a_real_save_is_unreadable()
        {
            string full = SaveFiles.Serialize(Game());
            Assert.That(full.TrimEnd(), Does.EndWith("}"));
            int step = Math.Max(1, full.Length / 60);
            var cuts = new SortedSet<int> { 1, 2, full.Length - 2, full.Length - 1 };
            for (int n = step; n < full.Length; n += step) cuts.Add(n);
            foreach (int n in cuts)
                AssertUnreadable(full.Substring(0, n), $"cut at {n} of {full.Length}");
        }

        /// <summary>A truncated hero list (the file stops inside the roster) is unreadable too, not a smaller roster.</summary>
        [Test]
        public void A_file_cut_inside_the_roster_is_unreadable()
        {
            string full = SaveFiles.Serialize(Game());
            int roster = full.IndexOf("\"Roster\"", StringComparison.Ordinal);
            Assert.That(roster, Is.GreaterThan(0));
            int close = full.IndexOf(']', roster);
            Assert.That(close, Is.GreaterThan(roster));
            AssertUnreadable(full.Substring(0, close), "cut before the roster closes");
            AssertUnreadable(full.Substring(0, close + 1), "cut right after the roster closes");
        }

        // ---- corrupt JSON ----

        [Test]
        public void Corrupt_text_is_unreadable()
        {
            var cases = new Dictionary<string, string>
            {
                ["plain text"] = "this is not a save",
                ["markup"] = "<html><body>502 Bad Gateway</body></html>",
                ["an array"] = "[1, 2, 3]",
                ["a bare number"] = "12345",
                ["a bare string"] = "\"slot1\"",
                ["a doubled comma"] = "{ \"Gold\": 1,, \"Name\": \"x\" }",
                ["an unclosed string"] = "{ \"Name\": \"Lightbearer }",
                ["a text gold"] = "{ \"Gold\": \"lots\" }",
                ["a number roster"] = "{ \"Roster\": 5 }",
                ["an object party"] = "{ \"Party\": { \"a\": 1 } }",
                ["an unknown pronoun"] = "{ \"CommanderPronouns\": \"NotAPronoun\" }",
                ["a save followed by garbage"] = "{ \"Gold\": 1 } trailing garbage",
                ["two saves glued together"] = "{ \"Gold\": 1 }{ \"Gold\": 2 }",
            };
            foreach (var kv in cases) AssertUnreadable(kv.Value, kv.Key);
        }

        [Test]
        public void Random_bytes_and_zero_fill_are_unreadable()
        {
            var rng = new Random(3095);
            for (int i = 0; i < 20; i++)
            {
                var bytes = new byte[64 + rng.Next(512)];
                rng.NextBytes(bytes);
                AssertUnreadable(Encoding.Latin1.GetString(bytes), "random bytes #" + i);
                AssertUnreadable(Encoding.UTF8.GetString(bytes), "random UTF-8 #" + i);
            }
            AssertUnreadable(new string('\0', 2048), "a zero-filled block");
        }

        /// <summary>A real save with one byte flipped into something JSON can't hold where it sits is unreadable, and the
        /// same file round-trips cleanly when left alone (so the check is the corruption, not the save).</summary>
        [Test]
        public void A_real_save_with_a_damaged_byte_is_unreadable()
        {
            string full = SaveFiles.Serialize(Game());
            Assert.That(Read(full), Is.Not.Null, "the undamaged file loads");
            foreach (char structural in new[] { '{', '[', ':', ',' })
            {
                int at = OutsideStrings(full, structural, full.Length / 3);
                if (at < 0) continue;
                var broken = new StringBuilder(full) { [at] = '#' }.ToString();
                AssertUnreadable(broken, $"'{structural}' at {at} damaged");
            }
        }

        /// <summary>The first <paramref name="c"/> at or after <paramref name="from"/> that is JSON structure, not part of a
        /// string value (a ':' inside a date or a ',' inside a name), or -1.</summary>
        private static int OutsideStrings(string json, char c, int from)
        {
            bool inString = false;
            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (inString)
                {
                    if (ch == '\\') i++;
                    else if (ch == '"') inString = false;
                }
                else if (ch == '"') inString = true;
                else if (ch == c && i >= from) return i;
            }
            return -1;
        }

        /// <summary>Damage that still parses (a null roster entry, a null road, a null hero bar) is repaired on load, not
        /// refused: SaveSync drops the null entries and refills the bar.</summary>
        [Test]
        public void Damage_that_still_parses_is_repaired_on_load()
        {
            var s = Game();
            var o = Json(s);
            var roster = (JArray)o["Roster"];
            Assert.That(roster.Count, Is.GreaterThan(0));
            roster.Insert(0, JValue.CreateNull());
            ((JObject)roster[1])["Bar"] = JValue.CreateNull();
            o["Roads"] = new JObject { ["damaged-road"] = JValue.CreateNull() };
            var back = Read(o.ToString());
            Assert.That(back, Is.Not.Null);
            Assert.That(back.Roster, Has.None.Null);
            Assert.That(back.Roster.Select(h => h.ClassId), Is.EqualTo(s.Roster.Select(h => h.ClassId)));
            Assert.That(back.Roster.All(h => h.Bar != null && h.Bar.Count >= 5), Is.True, "every hero bar is refilled to 5");
            Assert.That(back.Roads.ContainsKey("damaged-road"), Is.False);
            Assert.That(back.Gold, Is.EqualTo(4321));
        }

        // ---- missing fields ----

        /// <summary>"{}" is a save with every field missing: it loads as the defaults of this build's version, with the
        /// Commander named after the profile.</summary>
        [Test]
        public void An_empty_object_loads_as_a_default_save()
        {
            var back = Read("{}");
            Assert.That(back, Is.Not.Null);
            var fresh = new SaveData();
            Assert.That(back.Version, Is.EqualTo(SaveData.CurrentVersion));
            Assert.That(back.Name, Is.EqualTo(fresh.Name));
            Assert.That(back.Gold, Is.EqualTo(0));
            Assert.That(back.Food, Is.EqualTo(fresh.Food));
            Assert.That(back.HighestClearedStage, Is.EqualTo(-1));
            Assert.That(back.CommanderName, Is.EqualTo("Profile"));
            Assert.That(back.Roster, Is.Not.Null.And.Empty);
            Assert.That(back.Inventory, Is.Not.Null);
            Assert.That(back.Bounty, Is.Not.Null);
            Assert.That(back.Quests, Is.Not.Null);
            Assert.That(back.Roads, Is.Not.Null);
            Assert.That(back.Pass, Is.Not.Null);
        }

        /// <summary>Each field of a real save, left out on its own, takes the default a new SaveData has, and the rest of
        /// the save still loads as written.</summary>
        [Test]
        public void Each_missing_field_takes_its_default_and_the_rest_still_loads()
        {
            var s = Game();
            var full = Json(s);
            var defaults = Json(new SaveData());
            // Stamped "now" when made, so a default made a moment later differs: the save's own times and the Rested regen clock.
            var clock = new HashSet<string> { nameof(SaveData.CreatedUtc), nameof(SaveData.UpdatedUtc), nameof(SaveData.Rested) };
            foreach (var prop in full.Properties().Select(p => p.Name).ToList())
            {
                var o = (JObject)full.DeepClone();
                o.Remove(prop);
                var raw = SaveFiles.Deserialize(o.ToString());
                Assert.That(raw, Is.Not.Null, prop);
                var again = Json(raw);
                if (!clock.Contains(prop))
                    Assert.That(JToken.DeepEquals(again[prop], defaults[prop]), Is.True, $"missing {prop} reads as the default ({defaults[prop]}), not {again[prop]}");
                foreach (var other in full.Properties().Where(p => p.Name != prop))
                    Assert.That(JToken.DeepEquals(again[other.Name], other.Value), Is.True, $"missing {prop} changed {other.Name}");
                SaveData synced = null;
                Assert.DoesNotThrow(() => synced = SaveSync.Sync(raw, Real, "Profile"), "missing " + prop);
                Assert.That(synced, Is.Not.Null, prop);
            }
        }

        /// <summary>An explicit null for every top-level field (a hand-edited or half-written save) is ignored like a
        /// missing field: the save still loads, with no null section left for the game to trip on.</summary>
        [Test]
        public void Null_for_every_field_still_loads_with_no_null_sections()
        {
            var o = Json(Game());
            foreach (var p in o.Properties().ToList()) p.Value = JValue.CreateNull();
            var back = Read(o.ToString());
            Assert.That(back, Is.Not.Null);
            Assert.That(back.Version, Is.EqualTo(SaveData.CurrentVersion));
            Assert.That(back.CommanderName, Is.EqualTo("Profile"));
            Assert.That(back.Roster, Is.Not.Null);
            Assert.That(back.Party, Is.Not.Null);
            Assert.That(back.Inventory, Is.Not.Null);
            Assert.That(back.Flags, Is.Not.Null);
            Assert.That(back.Bounty, Is.Not.Null);
            Assert.That(back.Quests, Is.Not.Null);
            Assert.That(back.Worn, Is.Not.Null);
            Assert.That(back.Roads, Is.Not.Null);
            Assert.That(back.Codex, Is.Not.Null);
            Assert.That(back.Pass, Is.Not.Null);
        }

        // ---- unknown fields ----

        /// <summary>Fields this build doesn't know (a removed field, the old per-slot "Settings" block, something a later
        /// build added) are ignored at every depth; the known fields read as written and the unknown ones aren't written back.</summary>
        [Test]
        public void Unknown_fields_are_ignored_at_every_depth()
        {
            var s = Game();
            var o = Json(s);
            o["ARemovedField"] = 7;
            o["AFutureSection"] = new JObject { ["Nested"] = new JArray(1, 2, 3), ["Deeper"] = new JObject { ["X"] = true } };
            o["Settings"] = new JObject { ["music"] = 0.5, ["language"] = "en" };
            ((JObject)o["Roster"][0])["AFutureHeroField"] = new JArray("a", "b");
            ((JObject)o["Bounty"])["AFutureBountyField"] = "x";

            var raw = SaveFiles.Deserialize(o.ToString());
            Assert.That(raw, Is.Not.Null);
            Assert.That(JToken.DeepEquals(Json(raw), Json(s)), Is.True, "the known fields read back exactly, the unknown ones are gone");
            var back = SaveSync.Sync(raw, Real, "Profile");
            Assert.That(back.Gold, Is.EqualTo(4321));
            Assert.That(back.Flags, Does.Contain("robust-flag"));
            Assert.That(back.Roster.Select(h => h.ClassId), Is.EqualTo(s.Roster.Select(h => h.ClassId)));
        }

        // ---- empty slot ----

        [Test]
        public void An_empty_folder_has_no_slot()
        {
            Assert.That(SaveFiles.MostRecent(folder), Is.EqualTo(-1));
            for (int i = 0; i < SaveFiles.Slots; i++)
                Assert.That(File.Exists(SaveFiles.PathFor(folder, i)), Is.False, "slot " + i);
            Assert.That(SaveFiles.MostRecent(Path.Combine(folder, "no-such-folder")), Is.EqualTo(-1), "a folder that isn't there has no slot either");
        }

        /// <summary>A slot file with nothing in it (created, never written) is no save; so is one holding only whitespace
        /// or the JSON literal null.</summary>
        [Test]
        public void An_empty_slot_file_is_no_save()
        {
            foreach (var text in new[] { "", " ", "\r\n\t  \r\n", "null" })
            {
                File.WriteAllText(SaveFiles.PathFor(folder, 0), text);
                AssertUnreadable(File.ReadAllText(SaveFiles.PathFor(folder, 0)), $"slot file \"{text.Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t")}\"");
            }
        }

        /// <summary>The empty slots around a written one don't count: MostRecent names the one slot that has a file.</summary>
        [Test]
        public void Only_the_written_slot_counts_when_the_others_are_empty()
        {
            for (int written = 0; written < SaveFiles.Slots; written++)
            {
                foreach (var f in Directory.GetFiles(folder)) File.Delete(f);
                File.WriteAllText(SaveFiles.PathFor(folder, written), SaveFiles.Serialize(Game()));
                Assert.That(SaveFiles.MostRecent(folder), Is.EqualTo(written));
            }
        }

        // ---- every slot round-trips ----

        [Test]
        public void Every_slot_has_its_own_file()
        {
            var names = Enumerable.Range(0, SaveFiles.Slots).Select(SaveFiles.FileName).ToList();
            Assert.That(names, Is.Unique);
            for (int i = 0; i < SaveFiles.Slots; i++)
            {
                Assert.That(names[i], Is.EqualTo($"slot{i + 1}.json"));
                Assert.That(SaveFiles.PathFor(folder, i), Is.EqualTo(Path.Combine(folder, names[i])));
            }
        }

        /// <summary>Each slot is written with its own save and every one reads back field for field, without bleeding into
        /// the others; the slot written last is the most recent.</summary>
        [Test]
        public void Every_slot_round_trips_through_its_file()
        {
            var written = new List<string>();
            var stamp = new DateTime(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc);
            for (int i = 0; i < SaveFiles.Slots; i++)
            {
                var s = Populated(i);
                string text = SaveFiles.Serialize(s);
                written.Add(text);
                var path = SaveFiles.PathFor(folder, i);
                File.WriteAllText(path, text);
                File.SetLastWriteTimeUtc(path, stamp.AddMinutes(i));
            }
            Assert.That(SaveFiles.MostRecent(folder), Is.EqualTo(SaveFiles.Slots - 1));

            for (int i = 0; i < SaveFiles.Slots; i++)
            {
                var raw = SaveFiles.Deserialize(File.ReadAllText(SaveFiles.PathFor(folder, i)));
                Assert.That(raw, Is.Not.Null, "slot " + i);
                Assert.That(JToken.DeepEquals(Json(raw), JObject.Parse(written[i])), Is.True, $"slot {i} reads back exactly as written");

                var back = SaveSync.Sync(raw, Real, "Profile");
                Assert.That(back.Name, Is.EqualTo("Slot " + i));
                Assert.That(back.Gold, Is.EqualTo(1000 + i));
                Assert.That(back.Flags, Does.Contain("slot-" + i));
                for (int other = 0; other < SaveFiles.Slots; other++)
                    if (other != i) Assert.That(back.Flags, Does.Not.Contain("slot-" + other), $"slot {other} bled into slot {i}");
                Assert.That(back.Count("slot-item"), Is.EqualTo(i + 1));
                Assert.That(back.Roads["road-" + i].Visited, Does.Contain("dot-" + i));
                Assert.That(back.Requests["request-" + i].Joined, Is.True);
                Assert.That(back.Restocked[CraftStation.Forge], Does.Contain("restock-" + i));
                Assert.That(back.Camps.Single().Region, Is.EqualTo("region-" + i));
                Assert.That(back.PlaySeconds, Is.EqualTo(12.25 * (i + 1)));
                Assert.That(back.ClockMinutes, Is.EqualTo(9000L + i));
            }
        }

        /// <summary>A loaded save written straight back reads the same again: load, save, load is stable, so a save
        /// doesn't drift each time the game writes it.</summary>
        [Test]
        public void A_loaded_save_written_back_reads_the_same()
        {
            for (int i = 0; i < SaveFiles.Slots; i++)
            {
                var path = SaveFiles.PathFor(folder, i);
                File.WriteAllText(path, SaveFiles.Serialize(Populated(i)));
                var first = Read(File.ReadAllText(path));
                string once = SaveFiles.Serialize(first);
                File.WriteAllText(path, once);
                var second = Read(File.ReadAllText(path));
                Assert.That(JToken.DeepEquals(Json(second), JObject.Parse(once)), Is.True, $"slot {i} drifted on its second load");
            }
        }

        /// <summary>A save with something in its nested sections, different for each slot.</summary>
        private static SaveData Populated(int slot)
        {
            var s = Progression.NewGame(Real, "Slot " + slot);
            s.Gold = 1000 + slot;
            s.Flags.Add("slot-" + slot);
            s.AddItem("slot-item", slot + 1);
            s.PlaySeconds = 12.25 * (slot + 1);
            s.ClockMinutes = 9000L + slot;
            s.Roads["road-" + slot] = new RoadSave { At = "dot-" + slot, Visited = { "dot-" + slot }, Steps = slot };
            s.Requests["request-" + slot] = new RequestSave { Item = "slot-item", Joined = true };
            s.Restocked[CraftStation.Forge] = new HashSet<string> { "restock-" + slot };
            s.Camps.Add(new PlacedCamp { Region = "region-" + slot });
            s.CreatedUtc = new DateTime(2026, 1, 1 + slot, 8, 30, 0, DateTimeKind.Utc);
            s.UpdatedUtc = s.CreatedUtc.AddHours(3);
            return s;
        }
    }
}
