#!/bin/zsh
# Copies the shared Fundamental Realism content into the isolated HDRP project (outside this repository) and packs
# HDRP mask maps (R metallic, G AO, B detail, A smoothness) from the Poly Haven ARM / AO+roughness maps.
set -e
SRC="/Users/feritbilgi/From Nothing"
DST="${1:-/Users/feritbilgi/FromNothing_HDRP_Experiment}"
R="$DST/Assets/Realism"
mkdir -p "$R/Runtime" "$R/Editor" "$R/FoliMesh" "$R/Textures" "$R/Terrain" "$R/Scans"
rsync -a --exclude '*.meta' "$SRC/Assets/Realism/Runtime/" "$R/Runtime/"
rsync -a --exclude '*.meta' "$SRC/Assets/Realism/Editor/" "$R/Editor/"
rsync -a --exclude '*.meta' "$SRC/Assets/Realism/FoliMesh/" "$R/FoliMesh/"
rsync -a --exclude '*.meta' "$SRC/Assets/Realism/Textures/" "$R/Textures/"
PH="$SRC/Assets/ThirdParty/PolyHaven/Textures"
for t in leafy_grass forest_leaves_02 aerial_rocks_02 brown_mud_02 sand_01; do
  d=$(ls "$PH/$t"/${t}_diff_*.jpg | head -1); n=$(ls "$PH/$t"/${t}_nor_gl_*.jpg | head -1); a=$(ls "$PH/$t"/${t}_arm_*.jpg | head -1)
  cp "$d" "$R/Terrain/${t}_diff.jpg"; cp "$n" "$R/Terrain/${t}_nor_gl.jpg"
  [ -f "$R/Terrain/${t}_mask.png" ] || magick "$a" -channel-fx "red=>green, blue=>red" \( "$a" -channel G -separate -negate \) -compose CopyOpacity -composite -fill black -channel B -evaluate set 0 +channel "$R/Terrain/${t}_mask.png"
done
M="$SRC/Assets/ThirdParty/PolyHaven/Models"
for s in fern_02 shrub_02 nettle_plant rock_moss_set_01 rock_07 rock_09 stone_01 dry_branches_medium_01 tree_stump_01 dead_tree_trunk root_cluster_01; do
  mkdir -p "$R/Scans/$s"
  cp "$M/$s/$s.fbx" "$M/$s/${s}_diff.jpg" "$M/$s/${s}_nor_gl.jpg" "$R/Scans/$s/"
  if [ -f "$M/$s/${s}_alpha.jpg" ] && [ ! -f "$R/Scans/$s/${s}_baseA.png" ]; then
    magick "$M/$s/${s}_diff.jpg" "$M/$s/${s}_alpha.jpg" -alpha off -compose CopyOpacity -composite "$R/Scans/$s/${s}_baseA.png"
  fi
  if [ ! -f "$R/Scans/$s/${s}_mask.png" ]; then
    ao="$M/$s/${s}_ao.jpg"; ro="$M/$s/${s}_rough.jpg"; sz=$(magick identify -format "%wx%h" "$M/$s/${s}_diff.jpg")
    [ -f "$ao" ] || ao="xc:white"
    magick -size $sz xc:black \( "$ao" -resize $sz! -colorspace gray \) xc:black -resize $sz! \( "$ro" -resize $sz! -colorspace gray -negate \) -channel RGBA -combine "$R/Scans/$s/${s}_mask.png" 2>/dev/null || magick -size $sz xc:"rgba(0,255,0,0.5)" "$R/Scans/$s/${s}_mask.png"
  fi
done
echo "synced to $R"; du -sh "$R"
