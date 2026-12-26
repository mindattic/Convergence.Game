using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// GG-T3845 (owner 2026-12-26: "the falling shards of somnolith need to be those same generated shards just small self
    /// contained bits"): the loose pieces of the Somnolith in the sky, each a small whole crystal
    /// (<see cref="ShardSculpture.Bit"/>) on the body's own crust material, tumbling live. One off-screen rig draws
    /// <see cref="Count"/> of them side by side in a 3x3 sheet; a backdrop piece shows one cell (<see cref="Attach"/>).
    /// </summary>
    public sealed class ShardBits : OffscreenRig<ShardBits>
    {
        public const int Layer = 26; // CastCinematic 27, ShardRig 28, MoonRig 29, SomnolithRig 30, VfxPrefabLayer 31
        public const int Side = 3, Count = Side * Side;
        /// <summary>The share of its cell a crystal's longest reach fills; the rest is room for its glow, so none of it
        /// bleeds into the next cell.</summary>
        public const float Fill = 0.8f;
        private const int Seed = 3845, TexSize = 384;
        private const float OffsetX = -80000f, Bloom = 1f, SpinMin = 14f, SpinMax = 40f;

        private readonly Transform[] bits = new Transform[Count];
        private readonly Quaternion[] start = new Quaternion[Count];
        private readonly Vector3[] axis = new Vector3[Count];
        private readonly float[] rate = new float[Count];
        private Material mat;

        protected override int CullLayer => Layer;

        /// <summary>Shows loose shard <paramref name="i"/> (any number; they repeat) as <paramref name="e"/>'s background,
        /// one square cell; false when the crystal shader is missing.</summary>
        public static bool Attach(VisualElement e, int i)
        {
            if (!Attach(Ensure(), e)) return false;
            i = (i % Count + Count) % Count;
            int col = i % Side, row = i / Side;
            e.style.backgroundSize = new BackgroundSize(Length.Percent(100f * Side), Length.Percent(100f * Side));
            e.style.backgroundPositionX = new BackgroundPosition(col == 0 ? BackgroundPositionKeyword.Left : col == 1 ? BackgroundPositionKeyword.Center : BackgroundPositionKeyword.Right);
            e.style.backgroundPositionY = new BackgroundPosition(row == 0 ? BackgroundPositionKeyword.Top : row == 1 ? BackgroundPositionKeyword.Center : BackgroundPositionKeyword.Bottom);
            return true;
        }

        private static ShardBits Ensure()
        {
            if (instance != null) return instance;
            var shader = Resources.Load<Shader>("Shaders/ShardCrystal");
            if (shader == null) return null;
            Spawn("ShardBits", OffsetX).Build(shader);
            return instance;
        }

        private void Build(Shader shader)
        {
            BuildCamera("Shard bits", 30f, 0.5f, 5f, -62f, TexSize).Threshold = Bloom;
            cam.orthographic = true;
            cam.orthographicSize = 1f; // the sheet is 2 units square
            mat = SomnolithRig.CrystalMaterial(shader);
            var rng = new System.Random(Seed);
            float R() => (float)rng.NextDouble();
            const float cell = 2f / Side;
            for (int i = 0; i < Count; i++)
            {
                var go = new GameObject("Bit" + i) { layer = Layer };
                bits[i] = go.transform;
                bits[i].SetParent(transform, false);
                bits[i].localPosition = new Vector3((i % Side + 0.5f) * cell - 1f, 1f - (i / Side + 0.5f) * cell, 0f);
                var mesh = ShardSculpture.Bit(Seed + i, 1 + i % 3);
                float reach = 1e-5f; // the farthest point from the middle it turns about, so no pose leaves its cell
                foreach (var v in mesh.vertices) reach = Mathf.Max(reach, v.magnitude);
                bits[i].localScale = Vector3.one * (cell * 0.5f * Fill / reach);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                NoShadows(r);
                start[i] = Quaternion.Euler(R() * 360f, R() * 360f, R() * 360f);
                axis[i] = (new Vector3(R(), R(), R()) * 2f - Vector3.one + Vector3.up * 0.1f).normalized;
                rate[i] = Mathf.Lerp(SpinMin, SpinMax, R()) * (R() < 0.5f ? -1f : 1f);
            }
            Pose();
        }

        private void Pose()
        {
            mat.SetFloat("_Phase", t);
            for (int i = 0; i < Count; i++) bits[i].localRotation = Quaternion.AngleAxis(rate[i] * t, axis[i]) * start[i];
        }

        protected override void Step(float dt)
        {
            t += dt;
            Pose();
        }
    }
}
