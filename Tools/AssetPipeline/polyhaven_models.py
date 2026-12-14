#!/usr/bin/env python3
"""Fetch CC0 photogrammetry models from Poly Haven's public API for From Nothing (Maximum Fidelity 5.0).

* Model ids come from https://api.polyhaven.com/assets?t=models (listed in MODELS below after review).
* For each id, /files/<id> provides the URLs (never invented): 1k FBX + 1k diffuse / GL normal / roughness / AO JPG/PNG.
* md5 of every file is verified. Raw downloads are cached in AssetCache/polyhaven_models/ (git-ignored); the files the
  game uses are copied into Assets/ThirdParty/PolyHaven/Models/<id>/.
* Writes Assets/ThirdParty/PolyHaven/polyhaven_models.json (author, licence, source, polycount) for THIRD_PARTY_ASSETS.md.
Standard library only.  Usage: python3 -I Tools/AssetPipeline/polyhaven_models.py
"""
import hashlib, json, os, shutil, time, urllib.request

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
CACHE = os.path.join(ROOT, "AssetCache", "polyhaven_models")
DEST = os.path.join(ROOT, "Assets", "ThirdParty", "PolyHaven", "Models")
UA = {"User-Agent": "FromNothingAssetFetcher/1.0 (game asset pipeline)"}
RES = "1k"
MODELS = [
    "rock_moss_set_01", "rock_moss_set_02", "rock_07", "rock_09", "stone_01", "boulder_01",
    "tree_stump_01", "tree_stump_02", "dead_tree_trunk", "dry_branches_medium_01", "root_cluster_01",
    # Asset Fidelity 6.0: understory and riverbank plants (alpha-cut foliage scans)
    "fern_02", "shrub_02", "shrub_03", "shrub_04", "nettle_plant", "weed_plant_02",
]
MAPS = {"Diffuse": "diff", "nor_gl": "nor_gl", "Rough": "rough", "AO": "ao", "Alpha": "alpha"}


def get(url, tries=4):
    for i in range(tries):
        try:
            with urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=120) as r:
                return r.read()
        except Exception as e:
            if i == tries - 1:
                raise
            print(f"  retry {i + 1} for {url}: {e}")
            time.sleep(2 * (i + 1))


def fetch(url, md5sum, path):
    if os.path.exists(path) and hashlib.md5(open(path, "rb").read()).hexdigest() == md5sum:
        return
    data = get(url)
    if hashlib.md5(data).hexdigest() != md5sum:
        raise RuntimeError(f"md5 mismatch for {url}")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    open(path, "wb").write(data)


def main():
    record = []
    for mid in MODELS:
        info = json.loads(get(f"https://api.polyhaven.com/info/{mid}"))
        files = json.loads(get(f"https://api.polyhaven.com/files/{mid}"))
        cache = os.path.join(CACHE, mid)
        dest = os.path.join(DEST, mid)
        os.makedirs(dest, exist_ok=True)
        fbx = files["fbx"][RES]["fbx"]
        fetch(fbx["url"], fbx["md5"], os.path.join(cache, os.path.basename(fbx["url"])))
        shutil.copy2(os.path.join(cache, os.path.basename(fbx["url"])), os.path.join(dest, f"{mid}.fbx"))
        for key, short in MAPS.items():
            if key not in files or RES not in files[key]:
                continue
            fmt = "jpg" if "jpg" in files[key][RES] else "png"
            f = files[key][RES][fmt]
            local = os.path.join(cache, os.path.basename(f["url"]))
            fetch(f["url"], f["md5"], local)
            shutil.copy2(local, os.path.join(dest, f"{mid}_{short}.{fmt}"))
        record.append({"id": mid, "name": info.get("name"), "authors": info.get("authors"), "license": "CC0 1.0",
                       "source": f"https://polyhaven.com/a/{mid}", "polycount": info.get("polycount"),
                       "dimensions_mm": info.get("dimensions"), "resolution": RES})
        print(f"{mid}: ok ({info.get('polycount')} tris)")
    json.dump(record, open(os.path.join(os.path.dirname(DEST), "polyhaven_models.json"), "w"), indent=2)


if __name__ == "__main__":
    main()
