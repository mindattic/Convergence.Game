using System.Collections.Generic;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using NUnit.Framework;
using static Convergence.Tests.TestKit;

namespace Convergence.Tests
{
    /// <summary>GG-T3498: every tile reads Normal terrain unless its stage lists it, and every terrain (the reserved ones too)
    /// has its name in Prose (ui:terrain/&lt;id&gt;).</summary>
    public class TerrainTypeTests
    {
        [Test]
        public void Every_tile_is_Normal_by_default()
        {
            Assert.That((int)TerrainType.Normal, Is.EqualTo(0), "Normal is the default value");
            var s = new BattleState { Stage = new StageDef { Id = "t" } };
            for (int y = 0; y < BattleConfig.Rows; y++)
                for (int x = 0; x < BattleConfig.Cols; x++)
                    Assert.That(s.TerrainAt(new Coord(x, y)), Is.EqualTo(TerrainType.Normal));
            Assert.That(new BattleState().TerrainAt(new Coord(0, 0)), Is.EqualTo(TerrainType.Normal), "no stage");
            Assert.That(s.TerrainAt(new Coord(-1, 0)), Is.EqualTo(TerrainType.Normal), "off the board");
        }

        [Test]
        public void A_stage_tile_entry_sets_that_tile_only()
        {
            var stage = new StageDef { Id = "t", Terrain = new List<TerrainTileDef> { new TerrainTileDef { X = 1, Y = 2, Type = TerrainType.Lava } } };
            var s = new BattleState { Stage = stage };
            Assert.That(s.TerrainAt(new Coord(1, 2)), Is.EqualTo(TerrainType.Lava));
            Assert.That(s.TerrainAt(new Coord(2, 1)), Is.EqualTo(TerrainType.Normal));
        }

        [Test]
        public void Every_terrain_is_named_in_Prose()
        {
            var db = Real;
            foreach (var t in Terrain.All)
            {
                Assert.That(ProseText.UiIds, Does.Contain(Terrain.NameId(t)), t.ToString());
                var name = Terrain.Name(db, t);
                Assert.That(name, Is.Not.Null.And.Not.Empty, t.ToString());
                Assert.That(name, Is.Not.EqualTo(ProseText.Placeholder(ProseText.UiKey + Terrain.NameId(t))), t.ToString());
            }
            Assert.That(Terrain.All, Has.Count.EqualTo(System.Enum.GetValues(typeof(TerrainType)).Length), "All lists every member");
        }

        [Test]
        public void No_shipped_stage_sets_terrain_yet()
        {
            foreach (var st in Real.Stages.Values)
                Assert.That(st.Terrain, Is.Empty, st.Id + ": terrain has no gameplay effect yet; every tile is Normal");
        }
    }
}
