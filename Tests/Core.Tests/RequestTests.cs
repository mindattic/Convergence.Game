using System.Collections.Generic;
using System.IO;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T2757: requests (GG-T2621). <see cref="RequestCatalog.Validate"/>, the <see cref="Requests"/> state machine
    /// (Meet, Held from the bag, HandOver at the same entry on full trust, At), crafting holding an open request's item back,
    /// and the v37 -> v38 save step. requests.json ships empty, so each request is built here against the real campaign.</summary>
    public class RequestTests
    {
        private static ContentDb Fresh() =>
            ContentLoader.Load(name => { var f = Path.Combine(ContentDir, name + ".json"); return File.Exists(f) ? File.ReadAllText(f) : null; });

        /// <summary>A real valid shape: an item first dropping at Stage entry <c>source</c>, and the entry just before it.</summary>
        private static (string item, string entry, string source) LaterDrop(ContentDb db)
        {
            var order = RequestCatalog.StageOrder(db).OrderBy(kv => kv.Value).Select(kv => kv.Key).ToList();
            foreach (var item in db.Items.Keys.OrderBy(k => k, System.StringComparer.Ordinal))
            {
                int first = order.FindIndex(id => RequestCatalog.Drops(db, db.TryStage(id), item));
                if (first > 0) return (item, order[first - 1], order[first]);
            }
            Assert.Fail("no item first drops after the campaign's first Stage entry");
            return default;
        }

        private static List<string> Heroes(ContentDb db) =>
            db.Classes.Values.Where(c => c.Team == Team.Hero).Select(c => c.Id).OrderBy(id => id, System.StringComparer.Ordinal).ToList();

        private static RequestDef Valid(ContentDb db, string id = "r_test", string hero = null)
        {
            var (item, entry, source) = LaterDrop(db);
            return new RequestDef { Id = id, Hero = hero ?? Heroes(db)[0], Entry = entry, Item = item, Source = source };
        }

        private static List<string> Problems(ContentDb db, params RequestDef[] rs)
        {
            db.Requests.Clear();
            db.Requests.AddRange(rs);
            var p = new List<string>();
            RequestCatalog.Validate(db, p);
            return p;
        }

        // ── Validate ──

        [Test]
        public void A_valid_request_passes()
        {
            var db = Fresh();
            Assert.That(Problems(db, Valid(db)), Is.Empty);
            Assert.That(ContentLoader.Validate(db).Where(x => x.StartsWith("request ")), Is.Empty);
        }

        [Test]
        public void A_non_hero_class_is_rejected()
        {
            var db = Fresh();
            var foe = db.Classes.Values.First(c => c.Team == Team.Enemy).Id;
            var r = Valid(db); r.Hero = foe;
            Assert.That(Problems(db, r), Has.Some.Contains($"'{foe}' is not a hero class"));
            r.Hero = "no_such_class";
            Assert.That(Problems(db, r), Has.Some.Contains("'no_such_class' is not a hero class"));
        }

        [Test]
        public void A_hero_asks_in_one_request_at_most()
        {
            var db = Fresh();
            var a = Valid(db, "r_a");
            var b = Valid(db, "r_b", a.Hero);
            Assert.That(Problems(db, a, b), Has.Some.Contains($"request r_b: hero '{a.Hero}' already asks in request r_a"));
            Assert.That(Problems(db, a, Valid(db, "r_b", Heroes(db)[1])), Is.Empty);
        }

        [Test]
        public void Entry_and_source_must_be_campaign_Stage_entries()
        {
            var db = Fresh();
            var order = RequestCatalog.StageOrder(db);
            var off = db.Stages.Keys.FirstOrDefault(id => !order.ContainsKey(id)) ?? "no_such_stage";
            var r = Valid(db); r.Entry = off;
            Assert.That(Problems(db, r), Has.Some.Contains($"entry '{off}' is not a Stage entry"));
            r = Valid(db); r.Source = off;
            Assert.That(Problems(db, r), Has.Some.Contains($"source '{off}' is not a Stage entry"));
        }

        [Test]
        public void Source_must_come_later_than_the_entry()
        {
            var db = Fresh();
            var r = Valid(db);
            (r.Entry, r.Source) = (r.Source, r.Entry);
            Assert.That(Problems(db, r), Has.Some.Contains($"source '{r.Source}' is not later in the campaign than entry '{r.Entry}'"));
            r = Valid(db); r.Source = r.Entry;
            Assert.That(Problems(db, r), Has.Some.Contains("is not later in the campaign"));
        }

        [Test]
        public void Source_must_drop_the_item()
        {
            var db = Fresh();
            var r = Valid(db);
            var order = RequestCatalog.StageOrder(db);
            var later = order.Where(kv => kv.Value > order[r.Entry]).OrderBy(kv => kv.Value).Select(kv => kv.Key)
                .FirstOrDefault(id => !RequestCatalog.Drops(db, db.TryStage(id), r.Item));
            Assume.That(later, Is.Not.Null, "every later entry drops the item");
            r.Source = later;
            Assert.That(Problems(db, r), Has.Some.Contains($"source '{later}' never drops '{r.Item}'"));
        }

        [Test]
        public void An_item_already_dropping_at_or_before_the_entry_is_rejected()
        {
            var db = Fresh();
            // An item dropping at two Stage entries: met at the first, found again at the second.
            var order = RequestCatalog.StageOrder(db).OrderBy(kv => kv.Value).Select(kv => kv.Key).ToList();
            RequestDef r = null;
            foreach (var item in db.Items.Keys.OrderBy(k => k, System.StringComparer.Ordinal))
            {
                var at = order.Where(id => RequestCatalog.Drops(db, db.TryStage(id), item)).Take(2).ToList();
                if (at.Count == 2) { r = new RequestDef { Id = "r_test", Hero = Heroes(db)[0], Item = item, Entry = at[0], Source = at[1] }; break; }
            }
            Assume.That(r, Is.Not.Null, "no item drops at two Stage entries");
            Assert.That(Problems(db, r), Has.Some.Contains($"'{r.Item}' already drops at '{r.Entry}', not later than entry '{r.Entry}'"));
        }

        [Test]
        public void The_real_request_heroes_are_met_early_and_want_something_from_five_entries_on()
        {
            // GG-T2623: one in the Tithe Moors, one in the Reddenwood (docs/REGIONS.md order).
            var db = Fresh();
            Assert.That(ContentLoader.Validate(db).Where(x => x.StartsWith("request ")), Is.Empty);
            var expect = new Dictionary<string, string> { ["req_druidbrawler"] = "greenvalley", ["req_swordmaster"] = "bloom" };
            Assert.That(db.Requests.Select(r => r.Id), Is.EquivalentTo(expect.Keys));
            foreach (var r in db.Requests)
            {
                var region = db.Campaign.Themes.Single(t => t.Id == expect[r.Id]).Stages;
                int at = region.IndexOf(r.Entry), from = region.IndexOf(r.Source);
                Assert.That(at, Is.InRange(0, 2), $"{r.Id}: met early in the region's list");
                Assert.That(from - at, Is.GreaterThanOrEqualTo(5), $"{r.Id}: its item drops only 5+ entries further on");
                Assert.That(db.Stages[r.Entry].Waves.All(w => (w.Guests == null || w.Guests.Count == 0) && (w.Recruitables == null || w.Recruitables.Count == 0)),
                    $"{r.Id}: no guest or recruitable at the entry to keep the hero away (Wanderers.Spec)");
                Assert.That(db.DialogueOrder.Any(d => d.Trigger.Kind == DialogueTriggerKind.StageCleared && d.Trigger.Id == r.Entry
                    && d.Speakers.Any(sp => sp.Class == r.Hero)), $"{r.Id}: the hero asks after the entry's battle");
                Assert.That(db.DialogueOrder.Any(d => d.Trigger.Kind == DialogueTriggerKind.Joined && d.Trigger.Id == r.Hero), $"{r.Id}: and thanks you at camp");
            }
        }

        // ── state machine ──

        [Test]
        public void A_request_runs_NotMet_Met_Held_Joined()
        {
            var db = Fresh();
            var r = Valid(db);
            db.Requests.Clear(); // GG-T2623: the real requests stay out of the way
            db.Requests.Add(r);
            var s = new SaveData();
            Assert.That(s.Hero(r.Hero), Is.Null);

            Assert.That(Requests.State(s, r), Is.EqualTo(RequestState.NotMet));
            Assert.That(Requests.At(db, s, r.Entry), Is.SameAs(r), "an unmet request meets its hero at the entry");
            Assert.That(Requests.At(db, s, r.Source), Is.Null);

            Assert.That(Requests.Meet(s, r), Is.True);
            Assert.That(Requests.Meet(s, r), Is.False, "a second meeting changes nothing");
            Assert.That(Requests.State(s, r), Is.EqualTo(RequestState.Met));
            Assert.That(s.Requests[r.Id].Item, Is.EqualTo(r.Item));
            Assert.That(Requests.At(db, s, r.Entry), Is.Null, "met without the item, no one is met");
            Assert.That(Requests.HandOver(s, r, r.Entry, 10, 10), Is.False, "nothing to hand over");

            s.AddItem(r.Item, 2);
            Assert.That(Requests.State(s, r), Is.EqualTo(RequestState.Held));
            Assert.That(Requests.At(db, s, r.Entry), Is.SameAs(r), "the item held, the hero is met again");

            Assert.That(Requests.HandOver(s, r, r.Source, 10, 10), Is.False, "only at the same entry");
            Assert.That(Requests.HandOver(s, r, r.Entry, 9, 10), Is.False, "only with the trust gauge full");
            Assert.That(Requests.HandOver(s, r, r.Entry, 0, 0), Is.False, "a zero gauge is never full");
            Assert.That(s.Count(r.Item), Is.EqualTo(2));
            Assert.That(Requests.State(s, r), Is.EqualTo(RequestState.Held));

            Assert.That(Requests.HandOver(s, r, r.Entry, 10, 10), Is.True);
            Assert.That(s.Count(r.Item), Is.EqualTo(1), "one item leaves the bag");
            Assert.That(Requests.State(s, r), Is.EqualTo(RequestState.Joined));
            Assert.That(Requests.At(db, s, r.Entry), Is.Null, "a joined request meets no one");
            Assert.That(Requests.HandOver(s, r, r.Entry, 10, 10), Is.False, "never twice");
            Assert.That(s.Count(r.Item), Is.EqualTo(1));
        }

        [Test]
        public void An_unmet_request_whose_hero_is_already_owned_meets_no_one()
        {
            var db = Fresh();
            var r = Valid(db);
            db.Requests.Clear(); // GG-T2623: the real requests stay out of the way
            db.Requests.Add(r);
            var s = new SaveData();
            s.Roster.Add(new HeroSave { ClassId = r.Hero });
            Assert.That(Requests.At(db, s, r.Entry), Is.Null);
        }

        // ── crafting ──

        [Test]
        public void Crafting_holds_an_open_requests_item_back_until_the_hero_joins()
        {
            var db = Fresh();
            var r = Valid(db);
            var recipe = new RecipeDef { Id = "rc_test", Station = CraftStation.Forge, Result = r.Item, Inputs = { new ItemCount { Item = r.Item, Count = 1 } } };
            var based = new RecipeDef { Id = "rc_base", Station = CraftStation.Forge, Result = r.Item, BaseItem = r.Item };
            var s = new SaveData();
            s.AddItem(r.Item, 1);
            Assert.That(Crafting.HasInputs(s, recipe), Is.True, "no request yet");

            Requests.Meet(s, r);
            Assert.That(Requests.Reserved(s, r.Item), Is.EqualTo(1));
            Assert.That(Requests.Spare(s, r.Item), Is.EqualTo(0));
            Assert.That(Crafting.HasInputs(s, recipe), Is.False, "the one copy is held back");
            Assert.That(Crafting.HasInputs(s, based), Is.False, "as a base item too");

            s.AddItem(r.Item, 1);
            Assert.That(Crafting.HasInputs(s, recipe), Is.True, "a second copy is spare");
            s.AddItem(r.Item, -1);

            s.AddItem(r.Item, 1);
            Assert.That(Requests.HandOver(s, r, r.Entry, 5, 5), Is.True);
            Assert.That(s.Count(r.Item), Is.EqualTo(1));
            Assert.That(Requests.Reserved(s, r.Item), Is.EqualTo(0));
            Assert.That(Crafting.HasInputs(s, recipe), Is.True, "once joined nothing is held back");
            Assert.That(Crafting.HasInputs(s, based), Is.True);
        }

        // ── save ──

        [Test]
        public void Requests_round_trip_through_the_save()
        {
            var cur = new SaveData();
            cur.Requests["r_kept"] = new RequestSave { Item = "x", Joined = true };
            var kept = SaveSync.Sync(SaveFiles.Deserialize(SaveFiles.Serialize(cur)));
            Assert.That(kept.Requests.ContainsKey("r_kept"), Is.True);
            Assert.That(kept.Requests["r_kept"].Joined, Is.True);
        }
    }
}
