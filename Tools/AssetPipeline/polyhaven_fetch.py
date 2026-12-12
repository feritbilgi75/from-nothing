#!/usr/bin/env python3
"""Fetch CC0 textures from Poly Haven's public API (https://api.polyhaven.com) for From Nothing.

* Reads Tools/AssetPipeline/asset_manifest.json.
* Uses URLs returned by /files/<id> (never invented), verifies md5, skips files already present.
* Downloads into AssetCache/polyhaven/ (outside Assets, git-ignored) and copies the maps the game uses into
  Assets/ThirdParty/PolyHaven/Textures/<id>/.
* Writes Assets/ThirdParty/PolyHaven/polyhaven_assets.json with author/licence/source for THIRD_PARTY_ASSETS.md.
Standard library only.  Usage: python3 Tools/AssetPipeline/polyhaven_fetch.py
"""
import hashlib, json, os, shutil, sys, time, urllib.request

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
CACHE = os.path.join(ROOT, "AssetCache", "polyhaven")
DEST = os.path.join(ROOT, "Assets", "ThirdParty", "PolyHaven", "Textures")
UA = {"User-Agent": "FromNothingAssetFetcher/1.0 (game asset pipeline)"}


def get(url, tries=4):
    for i in range(tries):
        try:
            with urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=60) as r:
                return r.read()
        except Exception as e:  # transient network errors
            if i == tries - 1:
                raise
            print(f"  retry {i + 1} for {url}: {e}")
            time.sleep(2 * (i + 1))


def md5(data):
    return hashlib.md5(data).hexdigest()


def main():
    manifest = json.load(open(os.path.join(os.path.dirname(__file__), "asset_manifest.json")))
    maps = manifest["maps"]
    record = []
    os.makedirs(CACHE, exist_ok=True)
    for entry in manifest["polyhaven_textures"]:
        aid, res = entry["id"], entry["res"]
        info = json.loads(get(f"https://api.polyhaven.com/info/{aid}"))
        files = json.loads(get(f"https://api.polyhaven.com/files/{aid}"))
        out_dir = os.path.join(DEST, aid)
        os.makedirs(out_dir, exist_ok=True)
        got = {}
        for key, short in maps.items():
            spec = files.get(key, {}).get(res, {}).get("jpg")
            if not spec:
                print(f"  {aid}: no {key} {res} jpg, skipped")
                continue
            name = f"{aid}_{short}_{res}.jpg"
            cached = os.path.join(CACHE, name)
            if not (os.path.exists(cached) and md5(open(cached, "rb").read()) == spec["md5"]):
                data = get(spec["url"])
                if md5(data) != spec["md5"]:
                    raise RuntimeError(f"md5 mismatch for {spec['url']}")
                open(cached, "wb").write(data)
                print(f"  downloaded {name} ({len(data) // 1024} KB)")
            target = os.path.join(out_dir, name)
            if not os.path.exists(target) or md5(open(target, "rb").read()) != spec["md5"]:
                shutil.copyfile(cached, target)
            got[short] = name
        record.append({
            "id": aid, "name": info.get("name"), "role": entry["role"], "resolution": res,
            "authors": list(info.get("authors", {}).keys()), "license": "CC0 1.0",
            "source": f"https://polyhaven.com/a/{aid}", "files": got,
        })
        print(f"{aid}: {', '.join(got.values())}")
    json.dump(record, open(os.path.join(DEST, "..", "polyhaven_assets.json"), "w"), indent=1)
    print(f"done: {len(record)} textures")


if __name__ == "__main__" and "--model-textures" not in sys.argv:
    sys.exit(main())


def fetch_model_textures():
    """Texture maps that ship with Poly Haven *models* (leaf / twig cards, bark). The heavy meshes are not
    downloaded: trees are generated in Unity (Editor/TreeGenerator.cs) and only borrow these CC0 textures."""
    manifest = json.load(open(os.path.join(os.path.dirname(__file__), "asset_manifest.json")))
    out = os.path.join(ROOT, "Assets", "ThirdParty", "PolyHaven", "ModelTextures")
    record = []
    for entry in manifest.get("polyhaven_model_textures", []):
        aid, res = entry["id"], entry["res"]
        info = json.loads(get(f"https://api.polyhaven.com/info/{aid}"))
        files = json.loads(get(f"https://api.polyhaven.com/files/{aid}"))
        os.makedirs(os.path.join(out, aid), exist_ok=True)
        got = []
        for key in entry["maps"]:
            fmt = files.get(key, {}).get(res, {})
            spec = fmt.get("png") if "alpha" in key else (fmt.get("jpg") or fmt.get("png"))
            if not spec:
                print(f"  {aid}: no {key} {res}")
                continue
            ext = spec["url"].rsplit(".", 1)[1]
            name = f"{aid}_{key}_{res}.{ext}"
            cached = os.path.join(CACHE, name)
            if not (os.path.exists(cached) and md5(open(cached, "rb").read()) == spec["md5"]):
                data = get(spec["url"])
                if md5(data) != spec["md5"]:
                    raise RuntimeError(f"md5 mismatch for {spec['url']}")
                open(cached, "wb").write(data)
            shutil.copyfile(cached, os.path.join(out, aid, name))
            got.append(name)
        record.append({"id": aid, "name": info.get("name"), "role": entry["role"], "authors": list(info.get("authors", {}).keys()),
                       "license": "CC0 1.0", "source": f"https://polyhaven.com/a/{aid}", "files": got})
        print(f"{aid}: {len(got)} maps")
    json.dump(record, open(os.path.join(out, "..", "polyhaven_model_textures.json"), "w"), indent=1)


if __name__ == "__main__" and "--model-textures" in sys.argv:
    fetch_model_textures()
