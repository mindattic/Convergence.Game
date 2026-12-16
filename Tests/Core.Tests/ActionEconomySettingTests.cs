using System;
using System.Collections.Generic;
using Convergence.Core;
using Convergence.Core.Battle;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>
    /// GG-T3339: the <see cref="ActionEconomy"/> setting. Today is the default, the setup's economy reaches the state, the
    /// state clone keeps it, a battle record stores it so a replay reproduces it, and a record from before it is legacy.
    /// </summary>
    public class ActionEconomySettingTests
    {
        private static BattleSetup Setup(ActionEconomy? economy = null)
        {
            var setup = new BattleSetup { Stage = Stage(("tank", 5, 7)), Seed = 7, UnlockedSlots = 5 };
            setup.Party.Add(new HeroSpec { ClassId = "knight", Start = new Coord(0, 0) });
            if (economy.HasValue) setup.ActionEconomy = economy.Value;
            return setup;
        }

        [Test]
        public void Default_is_today()
        {
            Assert.That(default(ActionEconomy), Is.EqualTo(ActionEconomy.Today));
            Assert.That(new BattleSetup().ActionEconomy, Is.EqualTo(ActionEconomy.Today));
            var s = BattleEngine.Create(Mini(), Setup(), new List<BattleEvent>());
            Assert.That(TurnRules.Economy(s), Is.EqualTo(ActionEconomy.Today));
            Assert.That(TurnRules.UsesAbilityCurrency(s), Is.False);
        }

        [TestCase(ActionEconomy.Today)]
        [TestCase(ActionEconomy.SharedBar)]
        public void Setup_economy_reaches_the_state_and_the_clone_keeps_it(ActionEconomy economy)
        {
            var s = BattleEngine.Create(Mini(), Setup(economy), new List<BattleEvent>());
            Assert.That(TurnRules.Economy(s), Is.EqualTo(economy));
            Assert.That(TurnRules.Economy(s.Clone()), Is.EqualTo(economy));
            Assert.That(TurnRules.UsesAbilityCurrency(s.Clone()), Is.EqualTo(economy == ActionEconomy.SharedBar));
        }

        [TestCase(ActionEconomy.Today)]
        [TestCase(ActionEconomy.SharedBar)]
        public void Recorded_economy_round_trips(ActionEconomy economy)
        {
            var setup = Setup(economy);
            var opening = new List<BattleEvent>();
            var s = BattleEngine.Create(Mini(), setup, opening);
            var doc = JObject.Parse(new BattleRecorder(s, setup, "test", opening).ToJson());

            Assert.That((string)doc[CommandCodec.ActionEconomyKey], Is.EqualTo(economy.ToString()), "stored by name");
            Assert.That(BattleRecorder.IsLegacy(doc), Is.False);
            var read = CommandCodec.ReadActionEconomy(doc);
            Assert.That(read, Is.EqualTo(economy));

            // A replay header written and read back gives the same economy, and a setup built from it the same state economy.
            Assert.That(CommandCodec.ReadActionEconomy(CommandCodec.WriteActionEconomy(new JObject(), economy)), Is.EqualTo(economy));
            Assert.That(TurnRules.Economy(BattleEngine.Create(Mini(), Setup(read), new List<BattleEvent>())), Is.EqualTo(economy));
        }

        [Test]
        public void An_older_record_is_legacy_and_reads_as_today()
        {
            var setup = Setup(ActionEconomy.SharedBar);
            var opening = new List<BattleEvent>();
            var s = BattleEngine.Create(Mini(), setup, opening);
            var doc = JObject.Parse(new BattleRecorder(s, setup, "test", opening).ToJson());
            doc.Remove(CommandCodec.ActionEconomyKey);
            doc[BattleRecorder.RulesVersionKey] = BattleRecorder.RulesVersion - 1;

            Assert.That(BattleRecorder.IsLegacy(doc), Is.True);
            Assert.That(CommandCodec.ReadActionEconomy(doc), Is.EqualTo(ActionEconomy.Today));
            Assert.That(CommandCodec.ReadActionEconomy(null), Is.EqualTo(ActionEconomy.Today));
        }

        [Test]
        public void An_unknown_economy_throws()
        {
            Assert.Throws<NotSupportedException>(() => CommandCodec.ReadActionEconomy(new JObject { [CommandCodec.ActionEconomyKey] = "Mana" }));
            Assert.Throws<NotSupportedException>(() => CommandCodec.ReadActionEconomy(new JObject { [CommandCodec.ActionEconomyKey] = "1" }));
        }
    }
}
