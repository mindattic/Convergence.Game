using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Convergence.App.Tests
{
    /// <summary>The Somnolith's bare rock and what it sheds (GG-T3845, GG-T3854).</summary>
    public class SomnolithRigTests
    {
        private readonly List<Mesh> meshes = new List<Mesh>();

        [TearDown]
        public void TearDown()
        {
            foreach (var m in meshes) Object.DestroyImmediate(m);
            meshes.Clear();
        }

        /// <summary>GG-T3153: and GG-T3845: a loose shard is a whole crystal, the same every run for its seed, reaching both ways
        /// from the point it turns about.</summary>
        [Test]
        public void LooseShards_AreSeededAndWhole()
        {
            for (int i = 0; i < ShardBits.Count; i++)
            {
                var a = ShardSculpture.Bit(i, i % 3);
                var b = ShardSculpture.Bit(i, i % 3);
                meshes.Add(a);
                meshes.Add(b);
                CollectionAssert.AreEqual(a.vertices, b.vertices);
                Assert.Greater(a.bounds.max.y, 0.4f);
                Assert.Less(a.bounds.min.y, -0.3f);
            }
        }

        [Test]
        public void SatelliteVeins_DefaultOff()
        {
            var shader = Resources.Load<Shader>("Shaders/SomnolithSatellite");
            Assert.IsNotNull(shader);
            var mat = new Material(shader);
            try
            {
                Assert.IsTrue(mat.HasProperty("_Veins"));
                Assert.AreEqual(0f, mat.GetFloat("_Veins"));
            }
            finally { Object.DestroyImmediate(mat); }
        }
    }
}
