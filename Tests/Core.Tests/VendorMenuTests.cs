using System;
using System.Collections.Generic;
using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>The shared vendor menu (GG-T2222, DESIGN_SYSTEM §3.1): Buy, Sell, services, Talk, Exit in that order, only
    /// the rows a vendor has, five at most; Talk dims with nothing to say and carries New on an unseen topic.</summary>
    public class VendorMenuTests
    {
        private static ContentDb Real => TestKit.Real;

        private static VendorService Service(string id) => new VendorService { Id = id, Label = id, Caption = id + " caption" };

        private static VendorMenuSpec Merchant => new VendorMenuSpec { Name = "Merchant", BuyCaption = "buy", SellCaption = "sell" };

        [Test]
        public void Rows_come_in_the_fixed_order()
        {
            var spec = new VendorMenuSpec { Name = "Blacksmith", BuyCaption = "buy", Services = { Service("forge"), Service("repair") } };
            var rows = VendorMenu.Build(spec, VendorTalk.Seen);
            Assert.That(rows.Select(r => r.Id), Is.EqualTo(new[] { VendorMenu.Buy, "forge", "repair", VendorMenu.Talk, VendorMenu.Exit }));
            Assert.That(rows.Select(r => r.Kind), Is.Ordered);
        }

        [Test]
        public void A_vendor_shows_only_the_rows_it_has()
        {
            var rows = VendorMenu.Build(new VendorMenuSpec { Name = "Alchemist", Services = { Service("brew") } }, VendorTalk.Seen);
            Assert.That(rows.Select(r => r.Id), Is.EqualTo(new[] { "brew", VendorMenu.Talk, VendorMenu.Exit }));
            Assert.That(VendorMenu.Build(Merchant, VendorTalk.Seen).Select(r => r.Id),
                Is.EqualTo(new[] { VendorMenu.Buy, VendorMenu.Sell, VendorMenu.Talk, VendorMenu.Exit }));
        }

        [Test]
        public void Exit_is_always_last()
        {
            foreach (VendorTalk t in Enum.GetValues(typeof(VendorTalk)))
                Assert.That(VendorMenu.Build(Merchant, t).Last().Kind, Is.EqualTo(VendorRowKind.Exit));
        }

        [Test]
        public void Talk_dims_with_nothing_to_say_and_badges_an_unseen_topic()
        {
            Row(VendorTalk.Hidden, out var hidden);
            Assert.That(hidden, Is.Null);
            Row(VendorTalk.Nothing, out var nothing);
            Assert.That(nothing.Enabled, Is.False);
            Assert.That(nothing.New, Is.False);
            Assert.That(nothing.Caption, Is.Null, "the App words it: ui:vendor/nothing-to-say");
            Row(VendorTalk.Seen, out var seen);
            Assert.That(seen.Enabled && !seen.New, Is.True);
            Row(VendorTalk.New, out var fresh);
            Assert.That(fresh.Enabled && fresh.New, Is.True);
        }

        private static void Row(VendorTalk t, out VendorRow talk) =>
            talk = VendorMenu.Build(Merchant, t).FirstOrDefault(r => r.Kind == VendorRowKind.Talk);

        [Test]
        public void More_than_five_rows_or_two_services_is_refused()
        {
            var six = new VendorMenuSpec { Name = "Six", BuyCaption = "b", SellCaption = "s", Services = { Service("a"), Service("b") } };
            Assert.Throws<ArgumentException>(() => VendorMenu.Build(six, VendorTalk.Seen));
            var three = new VendorMenuSpec { Name = "Three", Services = { Service("a"), Service("b"), Service("c") } };
            Assert.Throws<ArgumentException>(() => VendorMenu.Build(three, VendorTalk.Hidden));
            Assert.That(VendorMenu.Build(new VendorMenuSpec { Name = "Five", BuyCaption = "b", Services = { Service("a"), Service("b") } }, VendorTalk.New),
                Has.Count.EqualTo(VendorMenu.MaxRows));
        }

        [Test]
        public void Talk_follows_the_keepers_join_and_topic()
        {
            var s = Progression.NewGame(Real, "T");
            Assert.That(VendorMenu.TalkState(Real, s, CampNpcs.Merchant, out var none), Is.EqualTo(VendorTalk.Hidden));
            Assert.That(none, Is.Null);
            CampNpcs.JoinAll(s);
            var state = VendorMenu.TalkState(Real, s, CampNpcs.Merchant, out var topic);
            var expected = DialogueRunner.TalkTopic(Real, s, ContentLoader.NpcFlagPrefix + CampNpcs.Merchant);
            Assert.That(topic, Is.SameAs(expected));
            Assert.That(state, Is.EqualTo(expected == null ? VendorTalk.Nothing : s.SeenDialogues.Contains(expected.Id) ? VendorTalk.Seen : VendorTalk.New));
        }
    }
}
