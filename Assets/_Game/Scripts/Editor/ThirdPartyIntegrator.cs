using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace FromNothing.EditorTools
{
    /// <summary>
    /// Reusable batch steps for integrating downloaded third-party (CC0) models: importer configuration, URP material
    /// creation (base, OpenGL normal, AO, metallic/smoothness packed from separate maps, alpha merged into the base map
    /// for foliage), and a validation report. Used by ScanPropBuilder (Poly Haven scans and plants) and
    /// ContentBuilder (OpenGameArt survival tools). Source files are never modified; generated textures are written next
    /// to the generated materials.
    /// </summary>
    public static class ThirdPartyIntegrator
    {
        public const string SurvivalTools = "Assets/ThirdParty/OpenGameArt/SurvivalTools";
        private const string OutMats = "Assets/_Game/Art/Materials/ThirdParty";

        /// <summary>No imported materials or animation, non-readable meshes, optional Unity 6 mesh LODs.</summary>
        public static void ConfigureModel(string path, bool meshLods)
        {
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null) return;
            bool dirty = false;
            if (imp.materialImportMode != ModelImporterMaterialImportMode.None) { imp.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
            if (imp.importAnimation) { imp.importAnimation = false; dirty = true; }
            if (imp.isReadable) { imp.isReadable = false; dirty = true; }
            if (imp.generateMeshLods != meshLods) { imp.generateMeshLods = meshLods; dirty = true; }
            if (dirty) imp.SaveAndReimport();
        }

        public static void ConfigureTexture(string path, bool normal, bool linear)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return;
            bool dirty = false;
            if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
            if (!normal && linear && ti.sRGBTexture) { ti.sRGBTexture = false; dirty = true; }
            if (dirty) ti.SaveAndReimport();
        }

        /// <summary>URP/Lit material from separate PBR maps. Any map may be null.</summary>
        public static Material PbrMaterial(string name, string baseMap, string normal, string metallic, string rough, string ao)
        {
            EnsureFolder();
            string path = $"{OutMats}/{name}.mat";
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(baseMap));
            if (normal != null)
            {
                ConfigureTexture(normal, true, true);
                m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normal));
                m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1f);
            }
            if (ao != null)
            {
                ConfigureTexture(ao, false, true);
                m.SetTexture("_OcclusionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ao));
                m.EnableKeyword("_OCCLUSIONMAP"); m.SetFloat("_OcclusionStrength", 1f);
            }
            var packed = rough != null ? PackMetallicSmoothness(name, metallic, rough) : null;
            if (packed != null)
            {
                m.SetTexture("_MetallicGlossMap", packed); m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_Smoothness", 1f); m.SetFloat("_SmoothnessTextureChannel", 0f); m.SetFloat("_Metallic", 1f);
            }
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>FromNothing/Foliage material (alpha-tested, two-sided, translucent, wind) for plant scans:
        /// the scan's separate alpha map is merged into the base map's alpha channel.</summary>
        public static Material FoliageMaterial(string name, string diffuse, string alpha, float wind)
        {
            EnsureFolder();
            string path = $"{OutMats}/{name}.mat";
            var sh = Shader.Find("FromNothing/Foliage");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetTexture("_BaseMap", MergeAlpha(name, diffuse, alpha));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Cutoff", 0.5f);
            m.SetFloat("_Smoothness", 0.2f);
            m.SetFloat("_Translucency", 0.5f);
            m.SetFloat("_WindStrength", wind);
            m.SetFloat("_Flutter", 0.01f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Texture2D PackMetallicSmoothness(string name, string metallic, string rough)
        {
            string outPath = $"{OutMats}/T_{name}_MS.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
            if (existing != null) return existing;
            var r = Load(rough);
            var mt = metallic != null ? Load(metallic) : null;
            var pr = r.GetPixels32();
            var pm = mt != null && mt.width == r.width && mt.height == r.height ? mt.GetPixels32() : null;
            for (int i = 0; i < pr.Length; i++) pr[i] = new Color32(pm != null ? pm[i].r : (byte)0, 0, 0, (byte)(255 - pr[i].r));
            return Save(outPath, r.width, r.height, pr, linear: true, r, mt);
        }

        private static Texture2D MergeAlpha(string name, string diffuse, string alpha)
        {
            string outPath = $"{OutMats}/T_{name}_BaseA.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
            if (existing != null) return existing;
            var d = Load(diffuse);
            var a = alpha != null ? Load(alpha) : null;
            var pd = d.GetPixels32();
            if (a != null && a.width == d.width && a.height == d.height)
            {
                var pa = a.GetPixels32();
                for (int i = 0; i < pd.Length; i++) pd[i].a = pa[i].r;
            }
            var tex = Save(outPath, d.width, d.height, pd, linear: false, d, a);
            var ti = (TextureImporter)AssetImporter.GetAtPath(outPath);
            ti.alphaIsTransparency = true; ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = 0.5f;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        }

        private static Texture2D Load(string path)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(path));
            return t;
        }

        private static Texture2D Save(string outPath, int w, int h, Color32[] px, bool linear, params Texture2D[] temps)
        {
            var dst = new Texture2D(w, h, TextureFormat.RGBA32, false);
            dst.SetPixels32(px); dst.Apply();
            File.WriteAllBytes(outPath, dst.EncodeToPNG());
            Object.DestroyImmediate(dst);
            foreach (var t in temps) if (t != null) Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(outPath);
            var ti = (TextureImporter)AssetImporter.GetAtPath(outPath);
            ti.sRGBTexture = !linear; ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        }

        private static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder(OutMats)) AssetDatabase.CreateFolder("Assets/_Game/Art/Materials", "ThirdParty");
        }

        /// <summary>Material for the OpenGameArt survival tools (one shared 2k PBR set), or null if not fetched.</summary>
        public static Material SurvivalToolsMaterial()
        {
            string b = $"{SurvivalTools}/SurvivalTools_Base_Color.png";
            if (!File.Exists(b)) return null;
            return PbrMaterial("M_SurvivalTools", b, $"{SurvivalTools}/SurvivalTools_Normal.png", $"{SurvivalTools}/SurvivalTools_Metallic.png",
                $"{SurvivalTools}/SurvivalTools_Roughness.png", $"{SurvivalTools}/SurvivalTools_Mixed_AO.png");
        }

        /// <summary>Validation: every scan prefab and item prefab has renderers with assigned materials and textures;
        /// reports triangle counts (LOD0) and size. Writes Docs/Benchmarks/asset_validation.md.</summary>
        [MenuItem("From Nothing/Content/Validate Third-Party Assets")]
        public static string Validate()
        {
            var sb = new StringBuilder("| prefab | LOD0 tris | size (m) | problems |\n|---|---|---|---|\n");
            int bad = 0;
            var paths = new List<string>();
            foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/Prefabs/Resources/Scan" })) paths.Add(AssetDatabase.GUIDToAssetPath(g));
            foreach (var id in new[] { "iron_axe", "iron_pickaxe", "stone_axe", "stone_pickaxe", "plant_fiber" })
                paths.Add($"Assets/_Game/Prefabs/Items/Item_{id}.prefab");
            foreach (var p in paths)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (go == null) { sb.AppendLine($"| {p} | - | - | missing |"); bad++; continue; }
                var problems = new List<string>();
                int tris = 0;
                var bounds = new Bounds(); bool first = true;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name.Contains("LOD") && !r.name.EndsWith("LOD0") && r.name != "Model") continue;
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m == null) problems.Add("null material");
                        else if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") == null && m.shader.name.Contains("Lit") && p.Contains("/Scan/")) problems.Add("no base map");
                    }
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null) tris += (int)(mf.sharedMesh.GetIndexCount(0) / 3);
                    if (first) { bounds = r.bounds; first = false; } else bounds.Encapsulate(r.bounds);
                }
                if (tris == 0) problems.Add("no mesh");
                if (problems.Count > 0) bad++;
                sb.AppendLine($"| {Path.GetFileNameWithoutExtension(p)} | {tris} | {bounds.size.x:0.00}×{bounds.size.y:0.00}×{bounds.size.z:0.00} | {string.Join(", ", problems)} |");
            }
            sb.Insert(0, $"# Third-party asset validation\n\n{paths.Count} prefabs, {bad} with problems.\n\n");
            File.WriteAllText("Docs/Benchmarks/asset_validation.md", sb.ToString());
            Debug.Log($"[AssetValidation] {paths.Count} prefabs, {bad} with problems");
            return sb.ToString();
        }
    }
}
