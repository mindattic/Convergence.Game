using Convergence.Core.Content;
using NUnit.Framework;
using UnityEngine;

namespace Convergence.App.Tests
{
    /// <summary>GG-T3719: every prop a cast effect may name has a model, and every model is a real mesh of its set size.</summary>
    public class CastPropsTests
    {
        [Test]
        public void The_models_are_the_props_the_effect_sheet_names()
        {
            Assert.That(CastProps.Ids, Is.EqualTo(CastEffectSheet.Props));
        }

        [Test]
        public void Every_prop_builds_a_mesh_with_triangles_and_finite_bounds()
        {
            foreach (var id in CastProps.Ids)
            {
                var mesh = CastProps.Build(id);
                try
                {
                    Assert.That(mesh.triangles.Length, Is.GreaterThan(0), id);
                    foreach (var v in mesh.vertices)
                        Assert.That(float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z), Is.True, id + " vertex " + v);
                    var size = mesh.bounds.size;
                    Assert.That(Mathf.Max(size.x, Mathf.Max(size.y, size.z)), Is.EqualTo(CastProps.Size(id)).Within(0.001f), id + " longest side");
                }
                finally
                {
                    Object.DestroyImmediate(mesh);
                }
            }
        }
    }
}
