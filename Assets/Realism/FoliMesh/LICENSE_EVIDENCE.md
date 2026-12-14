# FoliMesh "Free Starter Forest Pack (Oak, Birch, Spruce)" — licence evidence

| Field | Value |
|---|---|
| Source URL | https://folimesh.itch.io/free-starter-forest-pack-oak-birch-spruce |
| Download page | https://folimesh.itch.io/free-starter-forest-pack-oak-birch-spruce/purchase ("No thanks, just take me to the downloads"; payment optional) |
| Acquired by | the developer, placed in `Assets/` on 2026-12-14 21:19 (local file time) |
| Files (version as downloaded) | `oak_s67854.glb` 13 079 444 B, sha256 `8593754e734acadfe7edaeff2cedc41ff955119a1fb826264f8d897d6946dae3`; `birch_s67854.glb` 13 607 192 B, sha256 `3fdf947633703931662e1f961e4c61b245d94f2287b50e11a5168ad6daaf7b87`; `spruce_s67854.glb` 8 603 560 B, sha256 `c50cd74f109d282b375ba433cb50b3d26ae773c959ce1266fac10c1990951ff5` |
| Stated terms (page text, checked 2026-12-14) | "Free for personal and commercial projects". No named licence, no licence file, no attribution requirement stated. |
| Other page notes | AI disclosure: "AI Assisted", "AI Graphics". Payment subject to itch.io's general terms (checkout only). |

## Interpretation used in this project
* Use inside the game (including commercial distribution of the built game) is what the page states as permitted.
* **Not assumed**: permission to redistribute the raw `.glb` files or the derived meshes/textures independently of the
  game (e.g. as an asset pack, or in a public repository). Keep the repository private.
* Derived assets (`Assets/_Game/Art/Realism/Trees/**`: imported meshes, materials, baked impostor atlases) follow the
  same conditions as the originals.

## Outstanding requirement before a commercial release
Obtain written confirmation from FoliMesh (via itch.io or folimesh.com) that the pack may be shipped inside a
commercial game, given that no licence document exists. Record the reply here.

## Replacement strategy if confirmation cannot be obtained
The integration is data-driven: `RealismTrees.Supports()` only activates when `Assets/Realism/FoliMesh/<file>.glb`
exists. Removing the files and re-running *From Nothing/Realism/Apply Production Realism (B)* restores the procedural
trees (AF6) automatically. Any other authored tree with LOD0–3 meshes and bark/leaf textures (e.g. a CC0 tree or a
commissioned model) can be dropped in under the same file names; the impostor baker, LOD set-up, scale normalisation and
collider fitting are generic.
