using System.Collections.Generic;
using System.IO;
using FromNothing.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FromNothing.EditorTools
{
    /// <summary>
    /// Turns the CC0 Poly Haven scans in Assets/ThirdParty/PolyHaven/Models (fetched by
    /// Tools/AssetPipeline/polyhaven_models.py) into game-ready prefabs: URP/Lit materials (diffuse, GL normal, AO,
    /// smoothness packed from the roughness scan), pivots at the ground contact point, LODGroups from the scans' own
    /// LOD0-3 meshes or Unity's importer Mesh LOD for single-mesh scans, simple box colliders on large props, and a
    /// ScanPropCatalog in Resources. Source meshes are never modified.
    /// </summary>
    public static class ScanPropBuilder
    {
        private const string Src = "Assets/ThirdParty/PolyHaven/Models";
        private const string OutPrefabs = "Assets/_Game/Prefabs/Resources/Scan";
        private const string OutMats = "Assets/_Game/Art/Materials/Scan";
        private const string CatalogPath = "Assets/_Game/Prefabs/Resources/FN/ScanPropCatalog.asset";

        private struct Spec { public string Model; public ScanPropCatalog.Category Cat; public float Min, Max, Sink; public bool Collider, Plant, NoDecor; }

        private static readonly Spec[] Specs =
        {
            new Spec { Model = "rock_moss_set_01", Cat = ScanPropCatalog.Category.MossRock, Min = 0.45f, Max = 0.8f, Sink = 0.3f, Collider = true },
            new Spec { Model = "rock_moss_set_02", Cat = ScanPropCatalog.Category.MossRock, Min = 0.5f, Max = 0.9f, Sink = 0.25f, Collider = true },
            new Spec { Model = "boulder_01", Cat = ScanPropCatalog.Category.Boulder, Min = 0.8f, Max = 1.5f, Sink = 0.2f, Collider = true },
            new Spec { Model = "rock_07", Cat = ScanPropCatalog.Category.SmallRock, Min = 0.8f, Max = 2.2f, Sink = 0.2f },
            new Spec { Model = "rock_09", Cat = ScanPropCatalog.Category.Pebble, Min = 0.9f, Max = 2.5f, Sink = 0.15f },
            new Spec { Model = "stone_01", Cat = ScanPropCatalog.Category.Pebble, Min = 0.9f, Max = 2.5f, Sink = 0.2f },
            new Spec { Model = "tree_stump_01", Cat = ScanPropCatalog.Category.Stump, Min = 0.7f, Max = 1.0f, Sink = 0.12f, Collider = true },
            new Spec { Model = "tree_stump_02", Cat = ScanPropCatalog.Category.Stump, Min = 0.7f, Max = 1.0f, Sink = 0.12f, Collider = true },
            new Spec { Model = "dead_tree_trunk", Cat = ScanPropCatalog.Category.Log, Min = 0.9f, Max = 1.3f, Sink = 0.25f, Collider = true },
            new Spec { Model = "dry_branches_medium_01", Cat = ScanPropCatalog.Category.Branches, Min = 0.8f, Max = 1.2f, Sink = 0.05f },
            new Spec { Model = "root_cluster_01", Cat = ScanPropCatalog.Category.Roots, Min = 0.5f, Max = 0.75f, Sink = 0.35f },
            // Asset Fidelity 6.0: understory and riverbank plants (alpha-cut scans, FromNothing/Foliage material).
            // Scan heights: fern 0.2-0.43 m, shrub_02 1.6-1.9 m, nettle 0.06-0.22 m, shrub_03/04 0.2-0.4 m,
            // weed rosettes 0.05-0.07 m, sorrel 0.03-0.06 m (small specimens) - herbs are scaled to mature sizes.
            new Spec { Model = "fern_02", Cat = ScanPropCatalog.Category.Fern, Min = 1.3f, Max = 2.0f, Sink = 0.02f, Plant = true },
            new Spec { Model = "shrub_02", Cat = ScanPropCatalog.Category.Shrub, Min = 0.6f, Max = 1.0f, Sink = 0.03f, Plant = true },
            new Spec { Model = "shrub_03", Cat = ScanPropCatalog.Category.Herb, Min = 1.6f, Max = 2.4f, Sink = 0.02f, Plant = true },
            new Spec { Model = "shrub_04", Cat = ScanPropCatalog.Category.Herb, Min = 1.8f, Max = 2.6f, Sink = 0.02f, Plant = true },
            // Nettle = the gatherable Fibrous Plant (ContentBuilder.FibrePlants); prefabs are built but never scattered as decoration.
            new Spec { Model = "nettle_plant", Cat = ScanPropCatalog.Category.Herb, Min = 3.2f, Max = 4.2f, Sink = 0.02f, Plant = true, NoDecor = true },
            new Spec { Model = "weed_plant_02", Cat = ScanPropCatalog.Category.Herb, Min = 1.5f, Max = 2.2f, Sink = 0.01f, Plant = true },
        };

        [MenuItem("From Nothing/Content/Build Scan Props")]
        public static ScanPropCatalog Build()
        {
            Ensure("Assets/_Game/Prefabs/Resources", "Scan");
            Ensure("Assets/_Game/Art/Materials", "Scan");
            var entries = new List<ScanPropCatalog.Entry>();
            foreach (var spec in Specs)
            {
                string dir = $"{Src}/{spec.Model}";
                string fbx = $"{dir}/{spec.Model}.fbx";
                ConfigureImporter(fbx);
                var mat = spec.Plant
                    ? ThirdPartyIntegrator.FoliageMaterial($"M_Plant_{spec.Model}", $"{dir}/{spec.Model}_diff.jpg", $"{dir}/{spec.Model}_alpha.jpg", 0.4f)
                    : Material(spec.Model, dir);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                if (model == null) { Debug.LogWarning("Scan missing: " + fbx); continue; }
                // Group meshes by name without the _LODn suffix: "x_LOD0..3" is one prop with LODs, while
                // "x_a_LOD0", "x_b_LOD0" (plant scans) are separate variants.
                var groups = new SortedDictionary<string, List<MeshFilter>>(System.StringComparer.Ordinal);
                foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    int k = f.name.LastIndexOf("_LOD", System.StringComparison.Ordinal);
                    string key = k > 0 ? f.name.Substring(0, k) : f.name;
                    if (!groups.TryGetValue(key, out var l)) groups[key] = l = new List<MeshFilter>();
                    l.Add(f);
                }
                foreach (var g in groups)
                {
                    var e = MakePrefab(spec, groups.Count == 1 && g.Value.Count > 1 ? spec.Model : g.Key, Sorted(g.Value.ToArray()), mat);
                    if (!spec.NoDecor) entries.Add(e);
                }
            }
            // Ready-made understory from the Essential Nature Pack (Unity Asset Store, imported by the developer into
            // Assets/Polyeler): low-poly URP plants with their own LODGroups, used as-is when present.
            foreach (var (file, c, min, max) in new[]
            {
                ("Mugwort", ScanPropCatalog.Category.Herb, 0.8f, 1.2f), ("ViolaGrypoceras", ScanPropCatalog.Category.Herb, 0.8f, 1.1f),
                ("JapaneseLaurel", ScanPropCatalog.Category.Shrub, 0.8f, 1.2f), ("JapaneseEurya", ScanPropCatalog.Category.Shrub, 0.8f, 1.2f),
            })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Polyeler/EssentialNaturePack/Prefabs/{file}.prefab");
                if (prefab == null) continue;
                var bounds = new Bounds(); bool first = true;
                foreach (var r in prefab.GetComponentsInChildren<Renderer>()) { if (first) { bounds = r.bounds; first = false; } else bounds.Encapsulate(r.bounds); }
                entries.Add(new ScanPropCatalog.Entry
                {
                    Id = "enp_" + file, Prefab = prefab, Category = c, MinScale = min, MaxScale = max, Sink = 0.02f,
                    Radius = Mathf.Max(bounds.size.x, bounds.size.z) * 0.5f,
                });
            }
            var cat = AssetDatabase.LoadAssetAtPath<ScanPropCatalog>(CatalogPath);
            if (cat == null) { cat = ScriptableObject.CreateInstance<ScanPropCatalog>(); AssetDatabase.CreateAsset(cat, CatalogPath); }
            cat.Entries = entries.ToArray();
            EditorUtility.SetDirty(cat);
            AssetDatabase.SaveAssets();
            Debug.Log($"[ScanProps] {entries.Count} prefabs");
            return cat;
        }

        private static MeshFilter[] Sorted(MeshFilter[] f)
        {
            var l = new List<MeshFilter>(f);
            l.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return l.ToArray();
        }

        private static void Ensure(string parent, string name) { if (!AssetDatabase.IsValidFolder($"{parent}/{name}")) AssetDatabase.CreateFolder(parent, name); }

        private static void ConfigureImporter(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null) return;
            bool dirty = false;
            if (imp.materialImportMode != ModelImporterMaterialImportMode.None) { imp.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
            if (imp.importAnimation) { imp.importAnimation = false; dirty = true; }
            if (imp.isReadable) { imp.isReadable = false; dirty = true; }
            // Single-mesh scans (stumps, trunk, roots, moss-rock pieces): Unity 6 importer Mesh LOD (non-destructive).
            if (!imp.generateMeshLods) { imp.generateMeshLods = true; dirty = true; }
            if (dirty) imp.SaveAndReimport();
        }

        private static Material Material(string id, string dir)
        {
            string path = $"{OutMats}/M_Scan_{id}.mat";
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{id}_diff.jpg"));
            var nrmPath = File.Exists($"{dir}/{id}_nor_gl.jpg") ? $"{dir}/{id}_nor_gl.jpg" : $"{dir}/{id}_nor_gl.png";
            var ti = AssetImporter.GetAtPath(nrmPath) as TextureImporter;
            if (ti != null && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath);
            if (nrm != null) { m.SetTexture("_BumpMap", nrm); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1f); }
            var ao = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{id}_ao.jpg");
            if (ao != null) { m.SetTexture("_OcclusionMap", ao); m.EnableKeyword("_OCCLUSIONMAP"); m.SetFloat("_OcclusionStrength", 1f); }
            var packed = PackSmoothness(id, dir);
            if (packed != null) { m.SetTexture("_MetallicGlossMap", packed); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 1f); m.SetFloat("_SmoothnessTextureChannel", 0f); }
            else m.SetFloat("_Smoothness", 0.2f);
            m.SetColor("_BaseColor", Color.white);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>URP metallic/smoothness map: R = 0 (dielectric), A = 1 - roughness scan.</summary>
        private static Texture2D PackSmoothness(string id, string dir)
        {
            string rough = $"{dir}/{id}_rough.jpg";
            string outPath = $"{OutMats}/T_Scan_{id}_MS.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(outPath) != null) return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
            if (!File.Exists(rough)) return null;
            var src = new Texture2D(2, 2); src.LoadImage(File.ReadAllBytes(rough));
            var px = src.GetPixels32();
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(0, 0, 0, (byte)(255 - px[i].r));
            var dst = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
            dst.SetPixels32(px); dst.Apply();
            File.WriteAllBytes(outPath, dst.EncodeToPNG());
            Object.DestroyImmediate(src); Object.DestroyImmediate(dst);
            AssetDatabase.ImportAsset(outPath);
            var ti = (TextureImporter)AssetImporter.GetAtPath(outPath);
            ti.sRGBTexture = false; ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        }

        private static Bounds WorldBounds(Transform t, Mesh m)
        {
            var bb = m.bounds;
            var r = new Bounds(t.TransformPoint(bb.center), Vector3.zero);
            for (int k = 0; k < 8; k++)
                r.Encapsulate(t.TransformPoint(bb.center + Vector3.Scale(bb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1))));
            return r;
        }

        private static ScanPropCatalog.Entry MakePrefab(Spec spec, string name, MeshFilter[] lods, Material mat)
        {
            var mesh0 = lods[0].sharedMesh;
            var b = mesh0.bounds;
            var root = new GameObject($"Scan_{name}");
            Bounds pivot = default;
            var renderers = new List<Renderer>();
            for (int i = 0; i < lods.Length; i++)
            {
                var src = lods[i];
                var child = new GameObject(i == 0 ? "Model" : $"ModelLOD{i}");
                child.transform.SetParent(root.transform, false);
                // Pivot: centre of the footprint, bottom of the mesh (in the source mesh's local frame).
                child.transform.localRotation = src.transform.localRotation;
                child.transform.localScale = src.transform.lossyScale;
                child.AddComponent<MeshFilter>().sharedMesh = src.sharedMesh;
                var mr = child.AddComponent<MeshRenderer>();
                // Pivot from the rotated, scaled mesh in prop space (bounds of LOD0, shared by all LODs): footprint
                // centre at ground level. Works for scans whose source transforms are tilted (plant sets).
                if (i == 0) { child.transform.localPosition = Vector3.zero; pivot = WorldBounds(child.transform, mesh0); }
                child.transform.localPosition = -new Vector3(pivot.center.x, pivot.min.y, pivot.center.z);
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = spec.Plant && i > 0 ? ShadowCastingMode.Off : ShadowCastingMode.On;
                renderers.Add(mr);
            }
            var group = root.AddComponent<LODGroup>();
            if (renderers.Count > 1)
            {
                var levels = new LOD[renderers.Count];
                float[] h = { 0.35f, 0.15f, 0.06f, 0.015f };
                for (int i = 0; i < renderers.Count; i++) levels[i] = new LOD(i < h.Length ? h[i] : 0.01f, new[] { renderers[i] });
                group.SetLODs(levels);
            }
            else group.SetLODs(new[] { new LOD(spec.Plant ? 0.02f : spec.Cat == ScanPropCatalog.Category.Pebble ? 0.01f : 0.004f, renderers.ToArray()) });
            group.RecalculateBounds();
            var size = Vector3.Scale(b.size, lods[0].transform.lossyScale);
            var worldSize = renderers[0].bounds.size;
            if (spec.Collider)
            {
                var box = root.AddComponent<BoxCollider>();
                box.center = new Vector3(0, worldSize.y * 0.5f, 0);
                box.size = new Vector3(worldSize.x * 0.8f, worldSize.y * 0.9f, worldSize.z * 0.8f);
            }
            string path = $"{OutPrefabs}/Scan_{name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return new ScanPropCatalog.Entry
            {
                Id = name, Prefab = prefab, Category = spec.Cat, MinScale = spec.Min, MaxScale = spec.Max, Sink = spec.Sink,
                Radius = Mathf.Max(worldSize.x, worldSize.z) * 0.5f,
            };
        }
    }
}
