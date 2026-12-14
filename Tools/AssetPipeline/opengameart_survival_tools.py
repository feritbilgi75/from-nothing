#!/usr/bin/env python3
"""Fetch the CC0 "Survival Tools" set (hatchet, pickaxe, hammer; 2k PBR) by Gar5546x from OpenGameArt.

Source page (licence CC0 checked 2026-12-14): https://opengameart.org/content/survival-tools
The 7z is cached in AssetCache/opengameart/ (git-ignored) and verified against the sha256 recorded on first download;
the "General" FBX + OpenGL-normal textures are copied to Assets/ThirdParty/OpenGameArt/SurvivalTools/.
Needs bsdtar (macOS built-in) for 7z.  Usage: python3 -I Tools/AssetPipeline/opengameart_survival_tools.py
"""
import hashlib, json, os, shutil, subprocess, tempfile, urllib.request

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
URL = "https://opengameart.org/sites/default/files/survivaltools.7z"
CACHE = os.path.join(ROOT, "AssetCache", "opengameart", "survivaltools.7z")
DEST = os.path.join(ROOT, "Assets", "ThirdParty", "OpenGameArt", "SurvivalTools")
KEEP = ["Hatchet.fbx", "Pickaxe.fbx", "Hammer.fbx", "SurvivalTools_Base_Color.png", "SurvivalTools_Normal.png",
        "SurvivalTools_Metallic.png", "SurvivalTools_Roughness.png", "SurvivalTools_Mixed_AO.png"]
SHA_FILE = os.path.join(os.path.dirname(__file__), "opengameart_survival_tools.sha256")


def main():
    if not os.path.exists(CACHE):
        os.makedirs(os.path.dirname(CACHE), exist_ok=True)
        req = urllib.request.Request(URL, headers={"User-Agent": "FromNothingAssetFetcher/1.0 (game asset pipeline)"})
        open(CACHE, "wb").write(urllib.request.urlopen(req, timeout=300).read())
    digest = hashlib.sha256(open(CACHE, "rb").read()).hexdigest()
    if os.path.exists(SHA_FILE):
        if open(SHA_FILE).read().strip() != digest:
            raise RuntimeError("sha256 mismatch: the upstream archive changed; review it before updating the hash")
    else:
        open(SHA_FILE, "w").write(digest + "\n")
    with tempfile.TemporaryDirectory() as tmp:
        subprocess.check_call(["bsdtar", "-xf", CACHE, "-C", tmp])
        os.makedirs(DEST, exist_ok=True)
        for f in KEEP:
            shutil.copy2(os.path.join(tmp, "General", f), os.path.join(DEST, f))
    json.dump({"name": "Survival Tools", "author": "Gar5546x", "license": "CC0 1.0", "source": "https://opengameart.org/content/survival-tools",
               "sha256": digest, "files": KEEP}, open(os.path.join(DEST, "survival_tools.json"), "w"), indent=2)
    print("survival tools ok", digest)


if __name__ == "__main__":
    main()
