# HDRP reference configuration (C) — source of record

These files live in the isolated HDRP project (`/Users/feritbilgi/FromNothing_HDRP_Experiment`, Unity 6000.4.9f1,
HDRP 17.4) under `Assets/Realism/HDRP/`. They are copied here only for review/versioning; they are not compiled by the
URP game project.

Reproduce:
1. `Tools/AssetPipeline/sync_realism_hdrp.sh` — copies the shared reference code (`Assets/Realism/Runtime`, `Editor`),
   FoliMesh trees, grass atlas, Poly Haven terrain textures and scans into the HDRP project and packs HDRP mask maps.
2. Copy these two files to `Assets/Realism/HDRP/` (+ `Editor/`) in the HDRP project.
3. `Unity -batchmode -projectPath <HDRP project> -executeMethod FromNothing.Realism.EditorTools.HdrpRefBatch.Run`
   builds `Assets/Realism/Scenes/Ref_C.unity` and a development player at `Builds/RefC/RefC.app`.
4. Run the player: `RefC -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -refOut <dir> -refLabel ref_C`.
