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

        private struct Spec { public string Model; public ScanPropCatalog.Category Cat; public float Min, Max, Sink; public bool Collider; }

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
                var mat = Material(spec.Model, dir);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                if (model == null) { Debug.LogWarning("Scan missing: " + fbx); continue; }
                var filters = model.GetComponentsInChildren<MeshFilter>(true);
                bool hasLods = filters.Length > 1 && System.Array.TrueForAll(filters, f => f.name.Contains("_LOD"));
                if (hasLods)
                    entries.Add(MakePrefab(spec, spec.Model, Sorted(filters), mat));
                else
                    foreach (var f in filters)
                        entries.Add(MakePrefab(spec, f.name, new[] { f }, mat));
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

        private static ScanPropCatalog.Entry MakePrefab(Spec spec, string name, MeshFilter[] lods, Material mat)
        {
            var mesh0 = lods[0].sharedMesh;
            var b = mesh0.bounds;
            var root = new GameObject($"Scan_{name}");
            var renderers = new List<Renderer>();
            for (int i = 0; i < lods.Length; i++)
            {
                var src = lods[i];
                var child = new GameObject(i == 0 ? "Model" : $"ModelLOD{i}");
                child.transform.SetParent(root.transform, false);
                // Pivot: centre of the footprint, bottom of the mesh (in the source mesh's local frame).
                child.transform.localRotation = src.transform.localRotation;
                child.transform.localScale = src.transform.lossyScale;
                var centre = child.transform.TransformVector(new Vector3(b.center.x, b.min.y, b.center.z));
                child.transform.localPosition = -centre;
                child.AddComponent<MeshFilter>().sharedMesh = src.sharedMesh;
                var mr = child.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.On;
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
            else group.SetLODs(new[] { new LOD(spec.Cat == ScanPropCatalog.Category.Pebble ? 0.01f : 0.004f, renderers.ToArray()) });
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
