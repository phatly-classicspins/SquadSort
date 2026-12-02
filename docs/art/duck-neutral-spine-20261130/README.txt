BLUE DUCK — SPINE 4.2 REGION RIG PROTOTYPE

12 bones, 10 slots, 12 part images. Animations: idle, blink, walk, celebrate.
duck.json and duck.atlas were parsed and sampled using the official Spine 4.2.120 runtime.
review.html uses the official Spine Canvas runtime offline. GIF previews are rendered from
the evaluated Spine bone/attachment world vertices, not the earlier sprite sheet.

SPINE EDITOR
Use Import Data and select duck.json. Images are in ./images/. Save a .spine project
from Spine after import. This package does NOT contain a native .spine project; an
Editor was not available for native project validation.

UNITY
Use a matching spine-unity 4.2 runtime. Import duck.json, duck.atlas (rename to
duck.atlas.txt for Unity when needed), and duck.png; create a SkeletonDataAsset and
SkeletonAnimation via the Spine Unity import workflow. No Unity gameplay assets or
scripts have been changed by this prototype. Check the corresponding Spine runtime
and editor licensing before integrating/distributing. The bundled runtime retains
its original license and copyright notice; see runtime/LICENSE.txt.

LIMITS
This is a region-attachment cutout rig, not a weighted mesh/deform rig.
Art is reconstructed from the user's mockup using built-in image_gen, then sliced
and packed. Parts overlap to conceal joints. Contains the neutral duck for palette tinting. Body/head/wing slots are tinted from LookLibrary; face, goggles and feet keep their authored colours.
The animation data is authored directly in Spine JSON and checked by the official
runtime, not exported by an installed Spine Editor.
