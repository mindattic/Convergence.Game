using System.Linq;
using Convergence.Core.Content;
using Convergence.Meta;
using NUnit.Framework;

namespace Convergence.Tests
{
    /// <summary>GG-T174: Camp stations open one at a time; a closed one says when it arrives; nothing used ever relocks.</summary>
    public class CampUnlocksTests
    {
        private static SaveData Fresh() => new SaveData { HighestClearedStage = -1 };

        [Test]
        public void A_fresh_save_has_every_station_closed_until_its_keeper_or_milestone()
        {
            var s = Fresh();
            Assert.That(CampUnlocks.NpcOpen(s, CampNpcs.Merchant), Is.False);
            Assert.That(CampUnlocks.BountiesOpen(s), Is.False);
            Assert.That(CampUnlocks.SummonOpen(s), Is.False);
            Assert.That(CampUnlocks.CrucibleOpen(s), Is.False);
            Assert.That(CampUnlocks.CaravanOpen(s), Is.False);
            Assert.That(CampUnlocks.DiamondStoreOpen(s), Is.False);
        }

        /// <summary>GG-T537/GG-T2741: one at a time: the Summon Circle (with the Diamond Store), then Bounties, then the
        /// Crucible, then the Caravan, each as its region entry's beat plays.</summary>
        [Test]
        public void Milestone_stations_open_as_their_beats_play()
        {
            var s = Fresh();
            void Play(string station) => DialogueRunner.PlayHeadless(TestKit.Real, s, CampUnlocks.StationBeat(TestKit.Real, station));
            Play(CampUnlocks.Summon);
            Assert.That(CampUnlocks.SummonOpen(s) && CampUnlocks.DiamondStoreOpen(s), Is.True);
            Assert.That(CampUnlocks.BountiesOpen(s), Is.False);
            Play(CampUnlocks.Bounties);
            Assert.That(CampUnlocks.BountiesOpen(s), Is.True);
            Assert.That(CampUnlocks.CrucibleOpen(s), Is.False);
            Play(CampUnlocks.Crucible);
            Assert.That(CampUnlocks.CrucibleOpen(s), Is.True);
            Assert.That(CampUnlocks.CaravanOpen(s), Is.False);
            Play(CampUnlocks.Caravan);
            Assert.That(CampUnlocks.CaravanOpen(s), Is.True);
        }

        /// <summary>GG-T2741: each keeperless station's beat (its OpenStation effect) is a region entry, right after the stage
        /// its trigger names, so the scene, the hint and the Camp row agree.</summary>
        [Test]
        public void Each_station_beat_is_a_region_entry_after_its_stage()
        {
            var c = TestKit.Real;
            var stages = c.CampaignStages();
            // Where each beat sits is authored per region in campaign.json (GG-T2683); the count follows its stage.
            foreach (var station in new[] { CampUnlocks.Summon, CampUnlocks.Bounties, CampUnlocks.Crucible, CampUnlocks.Caravan })
            {
                var beat = CampUnlocks.StationBeat(c, station);
                Assert.That(CampUnlocks.EntryName(c, beat), Is.EqualTo(beat.Title), station + " is listed in campaign.json");
                int above = stages.FindIndex(st => Convergence.Core.IdMatch.Same(st.Id, beat.Trigger.Id)) + 1;
                Assert.That(above, Is.GreaterThan(0), station + ": its beat follows a campaign stage");
                Assert.That(CampUnlocks.StagesBeforeStation(c, station), Is.EqualTo(above), station);
            }
        }

        [Test]
        public void A_station_already_used_never_locks_again()
        {
            var s = Fresh();
            s.Bounty.Taken.Add("bounty_grimjaw");
            s.Recruits = 1;
            s.Crucible.Runs = 1;
            s.Caravan["wagon"] = 1;
            Assert.That(CampUnlocks.BountiesOpen(s) && CampUnlocks.SummonOpen(s) && CampUnlocks.CrucibleOpen(s) && CampUnlocks.CaravanOpen(s), Is.True);
            var oldWallet = DiamondExchange.Wallet;
            DiamondExchange.Wallet = new AccountWallet();
            DiamondExchange.Wallet.Granted["order-1"] = new PurchaseRecord();
            try { Assert.That(CampUnlocks.DiamondStoreOpen(Fresh()), Is.True, "a wallet that bought Diamonds keeps the store"); }
            finally { DiamondExchange.Wallet = oldWallet; }
        }

        /// <summary>GG-T2210: the Merchant is open from the start: the wake joins her, scene played or not, and a loaded save
        /// gets her too.</summary>
        [Test]
        public void The_wake_opens_the_merchant()
        {
            var c = TestKit.Real;
            var s = Progression.NewGame(c, "T");
            Assert.That(CampUnlocks.NpcOpen(s, CampNpcs.Merchant), Is.False, "before the wake");
            CampUnlocks.Wake(c, s);
            Assert.That(CampUnlocks.NpcOpen(s, CampNpcs.Merchant), Is.True);
            Assert.That(CampUnlocks.NpcOpen(s, CampNpcs.Blacksmith), Is.False, "the Blacksmith still waits for his beat");
            var loaded = Progression.NewGame(c, "L");
            SaveSync.Sync(loaded, c);
            Assert.That(CampUnlocks.NpcOpen(loaded, CampNpcs.Merchant), Is.True);
        }

        [Test]
        public void Bot_and_new_game_plus_saves_see_everything()
        {
            Assert.That(CampUnlocks.CaravanOpen(new SaveData { TestMode = true, HighestClearedStage = -1 }), Is.True);
            Assert.That(CampUnlocks.NpcOpen(new SaveData { TestMode = true }, CampNpcs.Enchantress), Is.True);
            Assert.That(CampUnlocks.CaravanOpen(new SaveData { NewGamePlus = 1, HighestClearedStage = -1 }), Is.True);
        }

        [Test]
        public void Join_hints_name_the_story_beat_that_recruits_each_keeper()
        {
            var c = TestKit.Real;
            Assert.That(CampUnlocks.WakeNpcs(c), Is.EqualTo(new[] { CampNpcs.Merchant }), "GG-T2210: the Merchant is there at the wake");
            Assert.That(CampUnlocks.JoinHint(c, CampNpcs.Innkeeper), Is.EqualTo("Joins in \"The innkeeper catches up\""));
            Assert.That(CampUnlocks.JoinHint(c, CampNpcs.Blacksmith), Is.EqualTo("Joins in \"A smith who said no\""));
            Assert.That(CampUnlocks.JoinHint(c, CampNpcs.Alchemist), Is.EqualTo("Joins in \"A splice-cutter\""));
            foreach (var npc in CampNpcs.All.Except(CampUnlocks.WakeNpcs(c)))
                Assert.That(CampUnlocks.JoinHint(c, npc), Does.StartWith("Joins in \""), npc + " has no region-entry join beat");
            Assert.That(CampUnlocks.SmithWorkshopHint(c), Is.EqualTo("Opens when the Alchemist joins at A splice-cutter"));
        }

        [Test]
        public void The_blacksmith_opens_with_only_repair_until_the_alchemist_joins()
        {
            var s = Fresh();
            DialogueRunner.ApplyEffect(TestKit.Real, s, new Convergence.Core.Content.DialogueEffect { Type = Convergence.Core.Content.DialogueEffectType.JoinNpc, Id = CampNpcs.Blacksmith });
            Assert.That(CampUnlocks.NpcOpen(s, CampNpcs.Blacksmith), Is.True);
            Assert.That(CampUnlocks.SmithWorkshopOpen(s), Is.False, "Forge/Upgrade/Salvage wait");
            DialogueRunner.ApplyEffect(TestKit.Real, s, new Convergence.Core.Content.DialogueEffect { Type = Convergence.Core.Content.DialogueEffectType.JoinNpc, Id = CampNpcs.Alchemist });
            Assert.That(CampUnlocks.SmithWorkshopOpen(s), Is.True);
            Assert.That(CampUnlocks.SmithWorkshopOpen(new SaveData { TestMode = true }), Is.True);
            Assert.That(CampUnlocks.SmithWorkshopOpen(new SaveData { NewGamePlus = 1 }), Is.True);
        }

        [Test]
        public void Station_hints_name_their_region_entry()
        {
            var c = TestKit.Real;
            Assert.That(CampUnlocks.StationHint(c, CampUnlocks.Bounties), Is.EqualTo("Opens in \"Names on the board\""));
            Assert.That(CampUnlocks.StationHint(c, CampUnlocks.Summon), Is.EqualTo("Opens in \"A calling circle\""));
        }
    }
}
