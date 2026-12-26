# Somnolith visual spec (shared: Convergence.Unity and SpaceGod)

One spec for the Somnolith / Midnight Geode satellite, so Convergence (Unity, GG-T679) and SpaceGod (Unreal, US-T458)
draw the same thing. This file is meant to be identical in both repos (GG-T680). Change a value here and in the
other repo in the same breath.

Reference frame: `docs/images/somnolith-unity-00.png` (Unity, t = 20 s, black background). SpaceGod's matching
frame goes beside it. **Pending re-render (GG-T2190):** the Debris section below shrank the shards and dropped the
chunk bursts, so this frame is stale until `SomnolithShot` re-renders it.

## Units and frames

- **D** = the satellite's longest bounding-box edge, as the mesh is imported, measured at its rest pose. Every
  distance below is in D, so the spec holds at any scale. Convergence scales the model so D = 1 unit.
- The mesh is centred on its bounding-box centre. All rotation and emission happen about that centre.
- **View space**, used for light directions: +x right, +y up, +z toward the viewer (right-handed, OpenGL-style).
  Unity converts to world space with z negated, because its camera looks down +z. Unreal converts to its own axes.
- Angles are degrees. Times are seconds.

## Source asset

- Meshy "Midnight Geode" (2026-11-22): the FBX plus base colour, metallic, roughness and normal PNGs (2048²).
- The source mesh has 1,218,020 polygons and is about 1.901 x 1.164 x 1.162 in Blender units. Convergence ships a
  decimated copy: 40,000 triangles (Blender Decimate, collapse), with the textures at 1024².
  - Unity: `Resources/Somnolith/somnolith-satellite-00.fbx` and `-00.png` (base), `-normal-00.png`, and
    `-metallic-00.png`. The last one is packed: R = metallic, A = smoothness = 1 − roughness.

## Tumble (closed form, so it is the same at any frame rate)

```
pose(t) = Euler(pitch 15, yaw 0, roll 25)                  // start pose
        * AngleAxis(|w| * t, w / |w|)                       // w = (3.0, 7.0, 1.7) deg/s about local X, Y, Z
        * Euler(x = 4 * sin(2*pi*t / 40), 0, 0)            // precession wobble, ±4° on X over 40 s
```

- A constant angular velocity in the body frame. This is exactly what "rotate by (3, 7, 1.7)·dt in local space
  every frame" converges to. |w| = 7.8 deg/s.
- Unity's `Quaternion.Euler(15, 0, 25)` applies Z, then X, then Y. Unreal's `FRotator(pitch, yaw, roll)` has its
  own order and its own axis signs, so the start pose is approximate across engines. The rates and the wobble
  carry over exactly.

## Material

- PBR with the Meshy maps as-is: base colour (sRGB), metallic and roughness (linear), and the normal map at
  strength 1.0.
- A Fresnel rim adds emission: `MANA_BLUE * 1.5 * pow(1 − saturate(dot(V, N)), 3)`, with N taken after the
  normal map. Nothing else is emissive.
- **MANA_BLUE = #7590C8** (sRGB; linear ≈ 0.178, 0.279, 0.578). It is Convergence's Manapunk theme accent, "the
  Somnolith's blue", sampled from the Somnolith art (GG-T678).

## Debris

**Amended 2026-11-29 (GG-T2190; owner: the falling debris read as literal rock chunks, "significantly smaller... in
fact none" as discrete chunks, more like a comet's tail):** the steady shards shrank and thickened and the periodic
chunk bursts are gone outright, so the shed mass reads as one soft, continuous trailing tail, not individual falling
rocks, while still being the same disintegrating-mass particles.

| Item | Value |
|---|---|
| Steady rate | 16 shards/s |
| Spawn | random points on a sphere of radius 0.45 D about the centre (the shell only) |
| Shard size | 0.003 to 0.012 D across, uniform random |
| Start velocity | outward (radial) at 0.02 D/s ±50% (0.01 to 0.03) |
| Fall | 0.05 D/s², constant. Convergence: screen-down. SpaceGod: toward the planet |
| Spin | 30 to 180 deg/s about a random axis |
| Life | 6 s, with alpha 1 until 4.5 s, then linear to 0 at 6 s |
| Dark shards (80%) | albedo = the base texture's average colour × 0.5 = **#342E42**, lit, no emission |
| Glowing shards (20%) | the same albedo plus MANA_BLUE emission × 2 |
| Chunk bursts | none (removed, GG-T2190): the bigger periodic chunks were the literal-rock-fall read; the steady shards above carry the whole effect now |
| Shape | irregular low-poly rocks: icosahedra with each vertex radius jittered ×0.75 to 1.15 and the rock squashed (1, 0.6 to 1, 0.7 to 1). 4 variants |
| Seed | 1337 for every random stream |
| Simulation space | world: shards don't follow the tumble once they leave |

**Amended 2026-12-26 (owner, GG-T3845), Convergence only:** the dark shards and the splinters are both small whole
crystals (`ShardSculpture.Bit`) on the `ShardCrystal` material, shrinking away at the end of their life; the rock
fragments are the fallback when that shader is missing.

Convergence only (GG-T3153): the dark shards stay as above, and the glowing ones leave as crystal splinters
instead, at 0.3 of the shard rate since GG-T3154 (see [Crystal crust](#crystal-crust-convergence-only-gg-t3114)). SpaceGod keeps the table as written.

## Lighting (where the engine controls it)

- Key: a white directional light at intensity 1, from view-space direction (-0.5, 0.7, 0.5), i.e. upper left,
  toward the viewer.
- Rim/back: a MANA_BLUE directional light at intensity 0.4, from view-space (0.4, 0.3, -1), i.e. behind the
  satellite and to the upper right. The original spec gave no direction for it, so this one is chosen here.
- Bloom: threshold 1.0, intensity 1.
- Ambient is whatever the scene has. In Convergence it is Unity's default ambient (not set by the rig).

## Framing (UI)

- The camera has a 30° vertical FOV and sits 1 / 0.7 / (2·tan 15°) = 2.666 D from the centre, so D spans 70% of
  the frame height.
- Convergence: a square 768² frame. The backdrop scales the frame by 1/0.7, so the satellite keeps the on-screen size
  of the old flat art. Shards fade in the last 12% toward each frame edge so they never cut off hard (Convergence
  only, since it frames the satellite in a box).

## Reference frame

- t = 20 s, reached in fixed 1/30 s steps from t = 0, seed 1337, on a black background.
- Unity at that moment: 96 shards alive (16/s × 6 s, the steady state). No chunk bursts (removed, GG-T2190): the
  shed mass is one continuous trailing tail of small shards, not periodic rocks.
- Each engine's own RNG decides the positions, sizes and spins, so expect the same counts and the same look, not
  the same pixels.
- Unity re-renders it with `tools/unity.ps1 -Method Convergence.EditorTools.ConvergenceBuild.SomnolithShot` (needs
  graphics, not `-nographics`). The log prints the live counts.

## Crystal crust (Convergence only, GG-T3114)

**Amended 2026-12-16 (GG-T3114; owner: "the Somnolith needs to be enhanced with this shard look; mix the organix and
the crystaline"):** in Convergence the Geode is grown over with the battle shards' crystal (BIBLE 14.26), its roots
wrapped in flesh, its rock laced with pulsing veins, and its wake sheds crystal splinters. SpaceGod's copy (US-T458)
has **no crust**, so the cross-engine [reference frame](#reference-frame) compares the bare body: veins, crust and
splinters off. Built in `App/UI/SomnolithCrust.cs` (anchors, clusters, collars) and `App/UI/SomnolithRig.cs`
(materials, veins, splinters), on the battle shards' `ShardSculpture` and `ShardCrystal` shader; there is no second
crystal system.

Values below are the code consts by name, **as tuned in GG-T3154** (crust tuning and device budget). If a value here
disagrees with the const, the const wins and this table is stale.

**Anchors** (`SomnolithCrust.Anchors`, GG-T3149, GG-T3194). Computed once when the rig is built, no per-frame cost.

| Const | Behaviour | Value (GG-T3154 tunes) |
|---|---|---|
| `Seed` | the anchors' own stream, so every picture shows the same crust | `SomnolithRig.Seed + 1` = 1338 |
| `Count`, `MaxTries` | anchors wanted; candidate points tried before giving up | 30, 4000 |
| (sampling) | candidates are area-weighted points on the fitted model's triangles | |
| `BaseKeep`, seams | a candidate on open rock is kept at `BaseKeep`; the deeper the concave seam, the likelier it is kept | 0.25 |
| `MinSpacing` | the least distance between anchors (spatial hash) | 0.13 D |
| `SizeMin`..`SizeMax` | each anchor's cluster size, pushed toward `SizeMax` by its seam depth (`SeamGrowth`) | 0.16..0.3 D (seam growth 0.5) |
| `HeroCount`, `HeroSize` | the first anchors kept grow to hero size, so a few crystals read across the screen at phone size | 3 at 0.42 D |

**Clusters** (`SomnolithCrust.BuildMesh`, GG-T3150). Each anchor grows one `ShardSculpture.Cluster(seed)`: a core
spire, embedded root and branches as one mesh (no hanging spire or orbit fragments), scaled to the anchor's size and
stood up its surface normal with a seeded twist.

| Const | Behaviour | Value (GG-T3154 tunes) |
|---|---|---|
| `RootSink` | share of the cluster's height (from its base) sunk into the rock | 0.18 |
| `MaxLean`, `SeamUpright` | the most a cluster leans off its normal; anchors deeper in a seam than `SeamUpright` stand straight | 18°, 0.6 |
| `MaxVertices` | the crust's vertex budget: the smallest clusters are dropped past it, so the mesh always keeps 16-bit (UInt16) indices, which Android GPUs draw fastest (GG-T3154; was 90,000 with UInt32 past 65,535) | 65,535 |

**Flesh collars** (`SomnolithCrust.Collar`, GG-T3151). Each root is ringed with lumps of flesh, combined into the same
crust mesh, so the whole crust stays one draw call.

| Const | Behaviour | Value (GG-T3154 tunes) |
|---|---|---|
| `LumpsMin`..`LumpsMax` | lumps per collar | 5..8 |
| lump shape | a jittered (each vertex ×0.85..1.12), squashed icosahedron with smooth normals, half sunk, overlapping the core | |
| lump radius, ring | ×0.85..1.25 and ×1..1.45 the core radius (`CoreRadius` 0.2 of the cluster's scale) | |
| collar UV | uv.y 0, so the flesh band covers it wholly | |

**Crust material** (`SomnolithRig`, one `ShardCrystal` instance). The battle shards' common colours
(`ShardRig.CommonDeep`, `CommonInner`, `CommonFilm`), rim MANA_BLUE, `_Phase` on the rig clock. The flesh band is a
`ShardCrystal` feature that is off by default (`_Flesh` 0 skips it, so the battle shards are unchanged).

| Const | Behaviour | Value (GG-T3154 tunes) |
|---|---|---|
| `FleshBand` (`_Flesh`) | how high up each cluster (uv.y) the flesh creeps, with a value-noise edge, a thin dark rim and the inner light leaking along it | 0.4 |
| `FleshLit`, `FleshDeep` | the flesh's wrap-lit colour over its deep colour (plum between) | red-violet **#974B72** over **#2D346C** |
| `CrustGlow`, `CrustVeins`, `CrustFilmMix`, `CrustCeiling` | the crystal's inner light, its own vein strength, thin-film mix and light ceiling (battle shard defaults untouched) | 1.8, 0.9, 0.45, 1.6 |
| `_Breathe` | the crystal's breathing rate (the shader default; inner light 0.8 + 0.2 sin) | 0.35 breaths/s |

**Veins and pulse** (`SomnolithSatellite` shader, GG-T3152). Off by default (`_Veins` 0 skips them, so `MoonRig` is
unchanged). Cellular F2−F1 edges in object space after one domain-warp step, thinned on a slow field so the net
branches; a wider rounded ridge tilts the normal-mapped normal by its slope, so the sun lights raised ridges.
The slope is the analytic object-space gradient of F2−F1 (the unit vectors to the two nearest seeds, carried through
the warp's Jacobian), exact per pixel; the first version used `ddx`/`ddy`, which is constant per 2x2 pixel quad and read
as dotted outlines (GG-T3154). The tilt is `0.1 * _Veins` in cell units, so it is scale-free. Emission
is `_VeinColor * vein * (0.35 + 0.65 * pulse)`, stronger in dark creases; the rim reads the unbumped normal. ALU only,
no textures and no draws.

| Const | Behaviour | Value (GG-T3154 tunes) |
|---|---|---|
| `BodyVeins` (`_Veins`) | vein strength on the rock | 1 |
| `VeinCells` (`_VeinScale`) | cells across the model's longest edge (7 before GG-T3154) | 6 |
| `VeinLight` (`_VeinColor`) | the veins' light | `FleshLit` × 0.9 (0.7 before GG-T3154) |
| line width | the line is 0.24 wide (0.16 before GG-T3154), thinned on the slow field, plus its own `fwidth` footprint; a sub-pixel line fades to half strength instead of breaking into dots | 0.24 |
| ridge | 3x the line width (at least 0.2) | |
| `_Pulse` | the crust's `_Breathe`, so rock and crystal pulse together | 0.35/s |

**Splinters** (`SomnolithRig.Splinters`, GG-T3153). The glowing share of the debris is shed as crystal: a second
ParticleSystem built like the dark shards, emitting `ShardSculpture.Build(SplinterSeed)` fragments (all but the first
two meshes) on a second `ShardCrystal` instance with the crust's colours, film, veins and ceiling but no flesh. The
dark debris keeps only its rock.

| Const | Behaviour | Value (GG-T3154 tunes) |
|---|---|---|
| rate | `ShardsPerSecond × SplinterShare`, scaled by the approach like the debris (`GlowShare` 0.2 is gone) | 16 × 0.3 = 4.8/s |
| `SplinterMin`..`SplinterMax` | size across | 0.006..0.016 D |
| `SplinterGlow`, `SplinterCeiling` | the splinters' inner light and their own light ceiling, above the crust's 1.6 so they glint as a sparse trail | 4, 2.4 |
| `SplinterSeed` | the splinters' own stream (fragment shapes and particles) | 3153 |
| fade | size shrinks to 0 over the last `FadeSeconds` of `Life` (the opaque shader ignores particle alpha) | the last 1.5 s of 6 s |

**Reduce Motion.** One clock drives it all: `Pose` sets `_Phase` on the crust, the body and the splinters from the
rig's `t`, so holding `t` holds the tumble, the crystals' breathing and the veins' pulse together, and `Hold` pauses
the splinters with the debris and dust. The wake is pixel-still (GG-T3153).

**Budget.** Two extra draw calls: the crust (one mesh: clusters and collars) and the splinters. Veins cost shader ALU
only. Built once at rig start, 274-298 ms. On the title (GG-T3154): 30 anchors, 29 clusters, 64,674 vertices, 24,502
triangles, inside the 65,535-vertex `MaxVertices` budget so the indices stay UInt16 (an EditMode test checks it); it was
66,753 vertices on UInt32 before. The Geode itself stays 40k triangles. Draws are one for the crust (one mesh, one merged
submesh, one material) and one for the splinters, by construction.

**Sky sizes.** Checked at the smallest and largest sizes in `sky.json` (GG-T3154, ticket note 35454): `greenvalley` at
0.1 and `cityruins` at 0.78, where the Somnolith sits behind the board. At 0.1 the crust reads as a crusted lump with
blue glints; at 0.78 there are no white-clipped crystals and no over-bloom. `TexSize` stays 768 and the crust's
`CrustCeiling` stays 1.6.

**Import.** The crust is grown from the Geode's mesh in the player, so the mesh must be readable. `ConvergenceBuild`'s
`OnPreprocessModel` for `Resources/Somnolith/` sets `isReadable = true` (it had set it false, undoing the GG-T3149
meta change on every import). If the mesh is still unreadable or the `ShardCrystal` shader is missing, the rig logs
once and shows the bare Geode.

## The Moon (Convergence, GG-T2430)

The ordinary Moon hangs beside the Somnolith in every sky. It is **not Earth's moon** (owner, 2026-12-04): no maria,
no craters, no ray systems, no grey regolith. It is one body, the same model and look in every backdrop (title, hub,
battle, results, dialogue, map); `LivingBackdrop` places it from `sky.json`'s single `Moon` entry, as it places the
Somnolith. Built in code by `App/UI/MoonRig.cs` from seed 4217; there is no flat image (the old `Sky/moon-00.png`
sprite is retired).

| Part | Value |
|---|---|
| Body | a sphere of diameter D = 1, pale pearl lilac (`Palette.Scene.MoonPearl`, darker plates toward `MoonPlate`) |
| Plates | 26 crystal plates (a spherical Voronoi on a jittered Fibonacci sphere), each its own shade, tilted up to 0.12 and stepped ±0.01 D, so the facets catch the key light differently |
| Seams | grooves 0.035 rad wide, 0.012 D deep, lit faint mana blue (`MoonVein`) along their floor |
| Rift | one fracture along a 110° great-circle arc, up to 0.09 rad wide in its middle, tapering to nothing at its ends, 0.045 D deep, jagged by two sines, glowing `MoonVein` at its floor: the Moon's signature mark |
| Material | the Somnolith's PBR shader: not metallic, smoothness 0.35, normal strength 0.8, mana-blue rim at intensity 0.6 (power 4), quieter kin to the Somnolith's 1.5 |
| Ring | 56 small Somnolith-rock shards (`SomnolithRock`, 20% glowing mana blue ×1.5) in a thin annulus 0.66 to 0.9 D from the centre, ±0.015 D thick, tilted 14° toward the viewer and rolled 8° |
| Motion | the body turns 0.8°/s about an axis tilted 6.7°; the ring turns 2.5°/s about its own normal. Reduce Motion holds both still |
| Lighting | the Somnolith's key light (one sun for both bodies); no rim light |
| Framing | 20° FOV; D fills 48% of the square 320² frame (the ring fills most of the rest); the backdrop scales the frame by 1/0.48 so the body keeps sky.json's `Moon.Size` |
| Memory | one 320² ARGBHalf render target and 512×256 albedo + normal maps with mips: about 2 MB |

**Model hook.** If `Resources/Moon/moon-model` exists (an imported model, with optional `moon-00`, `moon-metallic-00`
and `moon-normal-00` maps in the same layout as `Somnolith/somnolith-satellite-*`), MoonRig loads it in place of the
procedural sphere, scaled so its longest edge is D, with the same shader, rim, light and ring. A Meshy.ai model drops
in with no code change. Unity re-renders the Moon alone with `ConvergenceBuild` `MoonShot` (artifacts/moon-unity.png).
