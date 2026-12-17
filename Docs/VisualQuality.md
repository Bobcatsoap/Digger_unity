# CAT 320 · PC visual pass

This pass keeps the existing PC controls, rig, keyboard/ground behavior, scene,
native importer format and topology. The cinematic Blender project was read
from a copy and was not modified. The runtime does not depend on that copy.

## Material authoring

1. Five UV0 atlases are packed around the **paint/steel shells** of the upper
   body, boom, stick, bucket and undercarriage. Small bolts, hydraulic joints,
   pipes, cab, glass, transfers, shoes, the yard and other ordinary surfaces
   keep their existing materials. The target mesh and its local pivots remain
   unchanged; only material assignment and UV attributes change.
2. The color map comes from the original Blender material graph's base-color
   output, without directional lighting baked in. The original paint finish,
   dirt, exposed steel and wear masks therefore follow the parts as they move.
3. The source evaluated mesh and its material bump networks are projected to
   the reduced target in **Cycles tangent space**. Low-confidence/back-facing
   normal projections are attenuated before the standard BC5 normal-map import.
4. A linear RGB texture is packed as **R = metallic, G = roughness, B =
   local ambient occlusion**. The Unity shader uses one minus roughness
   for smoothness and passes the texture inputs to URP's PBR lighting;
   directional lighting and contact shadows are not baked into albedo.
5. The shared crawler shoe uses a sixth 1K atlas. Its broad decks and
   straight grouser walls use properly supported normals without adding any
   triangles; bevels remain actual geometry. Worn steel stays on contact
   points. More matte dirt varies with the plate's stable instance index,
   not with the position on the ground.
6. The practice yard uses the original model's CC0
   [Quarry 02](https://polyhaven.com/a/quarry_02) as its visible 2K sky and
   glossy reflection. The master uses a -96 degree Blender world rotation,
   .78 strength for camera rays and 1.138 for illumination with a cool tint.
   The panorama and prefiltered cubemap share that orientation; the
   real-time shadow follows the measured HDR solar direction. Ambient and
   fog colors are sampled from the same image. The Cycles AgX look and
   cinematography lights aren't duplicated. The procedural sky remains a
   fallback if the panorama or profile cannot load.

Color is imported as sRGB; masks and tangent normals are linear; all use
mipmaps. Standalone import requests BC7 for color and the packed mask, BC5 for
normal and BC6H for the environment. 3 × 2K and 2 × 1K atlas sets correspond to
approximately **60 MiB with all atlas mips** on Standalone including the
shoe set, before the environment and mesh attributes. That is a format budget, not a profiler
measurement. Five additional material slots are split across the existing
renderers, with **765,634 machine triangles drawn** (including 98 shoes),
as before. There is no new per-frame simulation logic.

## Reproduce with a Blender copy

Run the Blender 4.5 LTS commands from the Unity project root; use an empty
staging directory that is **not** the Unity Assets directory:

~~~sh
mkdir -p /tmp/cat-look-stage/Docs
blender -b /path/to/CAT_320_COPY.blend -P Tools/export_digger.py -- \
  /tmp/cat-look-stage/Assets/Resources/Cat320 /tmp/cat-look-stage/BakeScene.blend
staging=/tmp/cat-look-stage/Assets/Resources/Cat320
for group in Upper Boom Stick Bucket Base; do
  blender -b /tmp/cat-look-stage/BakeScene.blend -P Tools/bake_surface.py -- \
    "$group" "$staging/PBR"
done
blender -b -P Tools/prepare_reflection.py -- \
  /tmp/cat-look-stage/quarry_02_source.hdr "$staging/PBR/QuarryReflection.hdr"
python3 Tools/repair_normal_maps.py "$staging/PBR"
python3 Tools/install_look.py "$staging" Assets/Resources/Cat320
~~~

The Python audit tools use NumPy and Pillow. Bake geometry/material provenance
and resolution reports are in [BakeProvenance.json](../Assets/Resources/Cat320/PBR/BakeProvenance.json).
The installed rig file and previous placement, labels and transfers are
retained; the installer intentionally does not copy the exported Rig.json.

## Verification and known limits

The baseline is the playable `3c8ea9d` on Windows. For this visual pass we
compared oriented triangle corners (positions, normals, vertex fallback data),
chart samples, original decal/ground files, rig bytes and a 42,000-step
kinematics run. Machine and sky vertex/fragment HLSL were compiled offline
against Unity's URP 17.7 headers with DXC (including a machine
instancing/cascaded-shadow variant). The runtime and editor C# also compiled
against Unity 6000.7.0f1 official managed references without opening the
Editor. Offline Blender side-by-side proofs use
the actual runtime mesh and baked inputs with the same camera and lighting
on each side; they do not reproduce Unity's live shadows, reflection or
frame-rate. Actual Editor asset import, Play Mode and Windows GPU
performance for this visual revision have **not** been verified on the cloud
computer.

Open `Assets/Scenes/PracticeYard.unity` and Play on Windows as before. Look
closely at the counterweight, boom and bucket on both sides; move the boom,
stick and bucket to confirm their wear follows the parts. F3 toggles the
existing performance readout.
