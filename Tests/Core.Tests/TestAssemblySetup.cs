using Convergence.Core.Battle;
using NUnit.Framework;

// A fresh fixture instance per test and fixtures run side by side, as the suite ran under xUnit.
[assembly: FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
[assembly: Parallelizable(ParallelScope.Fixtures)]

/// <summary>
/// Assembly-wide setup (no namespace, so NUnit runs it once before every fixture): the whole suite plays with
/// <see cref="BattleEngine.StrictTiles"/> on, so any tile two actors share throws at the boundary it happened
/// instead of being quietly self-healed by the release net (GG-T97). Never toggled per test — fixtures run in parallel.
/// The suite also plays with the team bar on (<see cref="BattleConfig.AbilityCurrencyEnabled"/>, GG-T3646): it ships off,
/// but the pool, Momentum, the Guard bank, spell meters and turn cooldowns are kept and every older fixture was written
/// against them. A fixture that checks the shipped Life rules (<see cref="LifeRules"/>) turns the bar off in its SetUp, puts
/// it back in its TearDown and is [NonParallelizable], so no parallel fixture sees the flag move.
/// </summary>
[SetUpFixture]
public sealed class ConvergenceTestAssemblySetup
{
    [OneTimeSetUp]
    public void StrictBoard()
    {
        BattleEngine.StrictTiles = true;
        BattleConfig.AbilityCurrencyEnabled = true;
    }
}
