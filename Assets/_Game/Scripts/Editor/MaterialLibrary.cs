using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FromNothing.EditorTools
{
    /// <summary>
    /// Shared URP PBR material library built from the CC0 Poly Haven textures fetched by
    /// Tools/AssetPipeline/polyhaven_fetch.py, plus the PBR terrain material. Materials live in
    /// Art/Materials/PBR (M_PBR_*); <see cref="ForMeshKit"/> maps the old flat palette materials onto them so every
    /// procedural mesh (house pieces, shafts, wheels, machines) picks up real surfaces without changing prefab ids.
    /// See MATERIAL_LIBRARY.md.
    /// </summary>
    public static class MaterialLibrary
    {
        public const string TexRoot = "Assets/ThirdParty/PolyHaven/Textures";
        public const string PackedDir = "Assets/_Game/Art/Textures/Packed";
        public const string PbrDir = "Assets/_Game/Art/Materials/PBR";

        private static readonly string[] TerrainIds =
            { "leafy_grass", "forest_leaves_02", "sand_01", "damp_beach_sand", "aerial_rocks_02", "brown_mud_02", "snow_02", "coast_sand_05" };

        public static bool IsTerrainTexture(string file)
        {
            foreach (var id in TerrainIds) if (file.StartsWith(id + "_")) return true;
            return false;
        }

        private sealed class Spec
        {
            public string Name, Tex, Res = "1k", Tint = "#FFFFFF";
            public float Metallic = -1f, Smoothness = 1f, Normal = 1f, Tiling = 1f;
            public bool DoubleSided = true;
        }

        // Tiling = texture repeats per metre of surface (MeshKit UVs are 1 unit = 1 m).
        private static readonly Spec[] Specs =
        {
            new Spec { Name = "Planks", Tex = "brown_planks_03", Tiling = 0.5f },
            new Spec { Name = "WeatheredWood", Tex = "weathered_planks", Tiling = 0.5f },
            new Spec { Name = "DarkWood", Tex = "weathered_planks", Tiling = 0.5f, Tint = "#8A7563" },
            new Spec { Name = "Timber", Tex = "rough_wood", Tiling = 0.6f },
            new Spec { Name = "Bark", Tex = "pine_bark", Tiling = 0.8f },
            new Spec { Name = "Thatch", Tex = "thatch_roof_angled", Tiling = 0.5f },
            new Spec { Name = "Stone", Tex = "rustic_stone_wall", Tiling = 0.5f },
            new Spec { Name = "Brick", Tex = "red_brick_03", Tiling = 0.5f },
            new Spec { Name = "Leather", Tex = "brown_leather", Tiling = 1f },
            new Spec { Name = "ClayTiles", Tex = "clay_roof_tiles", Tiling = 0.5f },
            new Spec { Name = "SteelPanel", Tex = "metal_plate_02", Tiling = 0.5f, Tint = "#9AA3AA", Smoothness = 0.9f },
            new Spec { Name = "TreadPlate", Tex = "metal_plate", Tiling = 0.5f, Smoothness = 0.9f },
            new Spec { Name = "PaintedSteel", Tex = "blue_metal_plate", Tiling = 0.5f, Tint = "#8FA3B0" },
            new Spec { Name = "IndustrialYellow", Tex = "blue_metal_plate", Tiling = 0.5f, Tint = "#CF9841", Metallic = 0.15f, Smoothness = 0.8f },
            new Spec { Name = "Galvanized", Tex = "corrugated_iron", Tiling = 0.5f },
            new Spec { Name = "CastIron", Tex = "rusty_metal_02", Tiling = 0.5f, Tint = "#7D7F80" },
            new Spec { Name = "Concrete", Tex = "concrete_floor_02", Tiling = 0.35f },
            new Spec { Name = "Rubber", Tex = "rubberized_track", Tiling = 1f, Tint = "#3A3A3A", Metallic = 0f, Smoothness = 0.6f },
            // Untextured-source metals reuse the steel panel's micro detail at low strength.
            new Spec { Name = "Copper", Tex = "metal_plate_02", Tiling = 0.5f, Tint = "#C98157", Metallic = 1f, Smoothness = 0.85f, Normal = 0.4f },
            new Spec { Name = "Bronze", Tex = "metal_plate_02", Tiling = 0.5f, Tint = "#B58E4E", Metallic = 1f, Smoothness = 0.8f, Normal = 0.4f },
            new Spec { Name = "Brass", Tex = "metal_plate_02", Tiling = 0.5f, Tint = "#C9A55A", Metallic = 1f, Smoothness = 0.9f, Normal = 0.3f },
            new Spec { Name = "Steel", Tex = "metal_plate_02", Tiling = 0.5f, Tint = "#7F8B93", Metallic = 1f, Smoothness = 0.8f, Normal = 0.5f },
        };

        /// <summary>Old palette material name → PBR library material name, for MeshKit-built geometry.</summary>
        private static readonly Dictionary<string, string> MeshKitMap = new Dictionary<string, string>
        {
            { "M_Plank", "Planks" }, { "M_WoodLight", "Timber" }, { "M_WoodDark", "DarkWood" }, { "M_Bark", "Bark" },
            { "M_Brick", "Brick" }, { "M_Rock", "Stone" }, { "M_RockDark", "Stone" },
            { "M_Iron", "CastIron" }, { "M_Steel", "Steel" }, { "M_Metal", "SteelPanel" }, { "M_MetalLight", "Galvanized" },
            { "M_Copper", "Copper" }, { "M_Bronze", "Bronze" }, { "M_Paint", "IndustrialYellow" },
        };

        private static readonly Dictionary<string, Material> Built = new Dictionary<string, Material>();

        public static Material Get(string name)
        {
            if (Built.TryGetValue(name, out var m) && m != null) return m;
            m = AssetDatabase.LoadAssetAtPath<Material>($"{PbrDir}/M_PBR_{name}.mat");
            if (m != null) Built[name] = m;
            return m;
        }

        /// <summary>PBR replacement for a palette material used by procedural meshes (or the material itself).</summary>
        public static Material ForMeshKit(Material m)
        {
            if (m == null) return null;
            if (!MeshKitMap.TryGetValue(m.name, out var pbr)) return m;
            return Get(pbr) ?? m;
        }

        [MenuItem("From Nothing/Build PBR Material Library")]
        public static void BuildAll()
        {
            ReimportTextures();
            foreach (var s in Specs) BuildMaterial(s);
            BuildTerrainMaterial();
            BuildIndustrialAtlasMaterial("M_KenneyFactory", "Assets/ThirdParty/Kenney_FactoryKit/Models/FBX format/Textures/colormap.png", "kenney_factory");
            AssetDatabase.SaveAssets();
            Debug.Log($"[MaterialLibrary] {Specs.Length} PBR materials + terrain built.");
        }

        private static void EnsureDir(string dir)
        {
            if (AssetDatabase.IsValidFolder(dir)) return;
            string parent = Path.GetDirectoryName(dir).Replace('\\', '/');
            EnsureDir(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(dir));
        }

        /// <summary>Re-applies <see cref="PbrTextureImporter"/> rules to textures imported before it existed.</summary>
        public static void ReimportTextures()
        {
            if (!AssetDatabase.IsValidFolder(TexRoot)) return;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexRoot }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                if (ti == null) continue;
                string file = Path.GetFileNameWithoutExtension(p);
                bool wantNormal = file.Contains("_nor_gl_");
                bool wantLinear = file.Contains("_arm_");
                bool ok = (ti.textureType == TextureImporterType.NormalMap) == wantNormal && (!wantLinear || !ti.sRGBTexture) && ti.anisoLevel >= 4;
                if (!ok) AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
            }
        }

        private static Texture2D Tex(string id, string map, string res)
            => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexRoot}/{id}/{id}_{map}_{res}.jpg");

        /// <summary>ARM (AO, roughness, metal) → URP Lit metallic/smoothness map: R = metal, G = AO (URP reads
        /// occlusion from G), A = 1 - roughness. The same texture serves as metallic and occlusion map.</summary>
        private static Texture2D PackedMS(string id, string res)
        {
            string outPath = $"{PackedDir}/{id}_{res}_ms.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
            if (existing != null) return existing;
            string src = $"{TexRoot}/{id}/{id}_arm_{res}.jpg";
            if (!File.Exists(src)) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            t.LoadImage(File.ReadAllBytes(src));
            var px = t.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                px[i] = new Color32(c.b, c.r, 0, (byte)(255 - c.g));
            }
            var o = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false, true);
            o.SetPixels32(px);
            EnsureDir(PackedDir);
            File.WriteAllBytes(outPath, o.EncodeToPNG());
            Object.DestroyImmediate(t); Object.DestroyImmediate(o);
            AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        }

        private static void BuildMaterial(Spec s)
        {
            EnsureDir(PbrDir);
            string path = $"{PbrDir}/M_PBR_{s.Name}.mat";
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, path); }
            m.shader = lit;
            var albedo = Tex(s.Tex, "diff", s.Res);
            var normal = Tex(s.Tex, "nor_gl", s.Res);
            var ms = PackedMS(s.Tex, s.Res);
            ColorUtility.TryParseHtmlString(s.Tint, out var tint);
            var scale = new Vector2(s.Tiling, s.Tiling);
            m.SetTexture("_BaseMap", albedo); m.SetTextureScale("_BaseMap", scale);
            m.SetColor("_BaseColor", tint);
            m.SetTexture("_BumpMap", normal); m.SetTextureScale("_BumpMap", scale);
            m.SetFloat("_BumpScale", s.Normal);
            if (normal != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
            if (s.Metallic >= 0f || ms == null)
            {
                // Explicit metalness: drop the map's metal channel, keep roughness as a constant.
                m.SetTexture("_MetallicGlossMap", null);
                m.DisableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_Metallic", Mathf.Max(0f, s.Metallic));
                m.SetFloat("_Smoothness", s.Metallic >= 0.5f ? s.Smoothness * 0.65f : 0.3f * s.Smoothness);
            }
            else
            {
                m.SetTexture("_MetallicGlossMap", ms); m.SetTextureScale("_MetallicGlossMap", scale);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_Smoothness", s.Smoothness);
            }
            m.SetFloat("_SmoothnessTextureChannel", 0f);
            if (ms != null)
            {
                m.SetTexture("_OcclusionMap", ms);
                m.SetFloat("_OcclusionStrength", 1f);
                m.EnableKeyword("_OCCLUSIONMAP");
            }
            m.SetFloat("_Cull", s.DoubleSided ? 0f : 2f);
            m.SetFloat("_EnvironmentReflections", 1f);
            m.SetFloat("_SpecularHighlights", 1f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            Built[s.Name] = m;
        }

        /// <summary>
        /// The Kenney factory kit is coloured through a 512² gradient atlas in toy colours (lavender, sky blue, pink).
        /// Re-grade it into the industrial palette (dark steel #414B53, muted yellow #CF9841, oxide red, brushed
        /// steel) and derive a metallic/smoothness mask so painted parts read as paint and bare parts as metal.
        /// The material asset (and its GUID) is kept; only its shader and textures change.
        /// </summary>
        public static void BuildIndustrialAtlasMaterial(string matName, string atlasPath, string outName)
        {
            if (!File.Exists(atlasPath)) { Debug.LogWarning($"[MaterialLibrary] atlas missing: {atlasPath}"); return; }
            EnsureDir(PackedDir);
            string albedoPath = $"{PackedDir}/{outName}_industrial.png";
            string maskPath = $"{PackedDir}/{outName}_industrial_ms.png";
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            src.LoadImage(File.ReadAllBytes(atlasPath));
            var px = src.GetPixels();
            var outPx = new Color[px.Length];
            var mask = new Color[px.Length];
            for (int i = 0; i < px.Length; i++)
            {
                Color.RGBToHSV(px[i], out float h, out float sat, out float v);
                float hueDeg = h * 360f;
                float metal, smooth;
                Color c;
                if (sat < 0.12f)
                {
                    // greys and whites: bare / brushed steel, slightly cool
                    c = Color.HSVToRGB(205f / 360f, 0.08f, Mathf.Lerp(0.22f, 0.78f, v));
                    metal = 0.85f; smooth = 0.55f;
                }
                else if (hueDeg >= 190f && hueDeg < 330f)
                {
                    // blues, purples, pinks: painted dark steel (#414B53 family), darker for the deep shades
                    c = Color.HSVToRGB(206f / 360f, 0.2f, Mathf.Lerp(0.2f, 0.52f, v));
                    metal = 0.55f; smooth = 0.45f;
                }
                else if (hueDeg >= 25f && hueDeg < 60f)
                {
                    // oranges/yellows: muted industrial yellow #CF9841
                    c = Color.HSVToRGB(37f / 360f, Mathf.Min(sat, 0.62f), Mathf.Lerp(0.55f, 0.82f, v));
                    metal = 0.1f; smooth = 0.42f;
                }
                else if (hueDeg >= 60f && hueDeg < 190f)
                {
                    // greens/teals: muted machine green
                    c = Color.HSVToRGB(Mathf.Lerp(95f, 160f, (hueDeg - 60f) / 130f) / 360f, sat * 0.4f, v * 0.75f);
                    metal = 0.1f; smooth = 0.4f;
                }
                else
                {
                    // reds / warm peach: oxide red paint, peach skin tones become copper
                    bool peach = v > 0.85f && sat < 0.45f;
                    c = peach ? Color.HSVToRGB(22f / 360f, 0.5f, 0.75f) : Color.HSVToRGB(8f / 360f, Mathf.Min(sat, 0.55f), v * 0.72f);
                    metal = peach ? 1f : 0.1f; smooth = peach ? 0.6f : 0.4f;
                }
                c.a = 1f;
                outPx[i] = c;
                mask[i] = new Color(metal, 1f, 0f, smooth); // R metal, G occlusion (none), A smoothness
            }
            var a = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
            a.SetPixels(outPx);
            File.WriteAllBytes(albedoPath, a.EncodeToPNG());
            var m2 = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false, true);
            m2.SetPixels(mask);
            File.WriteAllBytes(maskPath, m2.EncodeToPNG());
            Object.DestroyImmediate(src); Object.DestroyImmediate(a); Object.DestroyImmediate(m2);
            AssetDatabase.ImportAsset(albedoPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(maskPath, ImportAssetOptions.ForceUpdate);
            string matPath = $"Assets/_Game/Art/Materials/{matName}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, matPath); }
            m.shader = lit;
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath));
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath));
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_Smoothness", 1f);
            m.SetFloat("_SmoothnessTextureChannel", 0f);
            // Shared micro surface detail so flat panels do not look like plastic (tiles in atlas UV space;
            // atlas faces span small UV ranges, so a high tiling gives fine grain).
            var detail = Tex("metal_plate_02", "nor_gl", "1k");
            if (detail != null)
            {
                m.SetTexture("_DetailNormalMap", detail);
                m.SetTextureScale("_DetailNormalMap", new Vector2(24f, 24f));
                m.SetFloat("_DetailNormalMapScale", 0.35f);
                m.SetTexture("_DetailMask", null);
                m.EnableKeyword("_DETAIL_MULX2");
            }
            m.SetFloat("_Cull", 2f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
        }

        /// <summary>Points the existing M_Terrain (same asset / GUID) at the PBR terrain shader and layer textures.</summary>
        public static void BuildTerrainMaterial()
        {
            var sh = Shader.Find("FromNothing/TerrainPBR");
            if (sh == null) { Debug.LogError("[MaterialLibrary] FromNothing/TerrainPBR shader missing"); return; }
            string path = "Assets/_Game/Art/Materials/M_Terrain.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            string[] slots = { "Grass", "Forest", "Sand", "Wet", "Rock", "Mud", "Snow", "Sea" };
            string[] res = { "2k", "2k", "2k", "2k", "2k", "1k", "1k", "1k" };
            for (int i = 0; i < slots.Length; i++)
            {
                m.SetTexture($"_{slots[i]}Albedo", Tex(TerrainIds[i], "diff", res[i]));
                m.SetTexture($"_{slots[i]}Normal", Tex(TerrainIds[i], "nor_gl", res[i]));
                m.SetTexture($"_{slots[i]}ARM", Tex(TerrainIds[i], "arm", res[i]));
            }
            // Gentle grade toward the art-direction palette (meadow #83975B, forest #526C38, sand #D4C3A2, stone #8C918F).
            m.SetColor("_Tint0", new Color(0.86f, 1.0f, 0.8f));
            m.SetColor("_Tint1", new Color(0.88f, 0.98f, 0.8f));
            m.SetColor("_Tint2", new Color(0.96f, 0.93f, 0.87f));
            m.SetColor("_Tint3", new Color(1.0f, 0.97f, 0.9f));
            m.SetColor("_Tint4", new Color(0.95f, 0.97f, 0.97f));
            m.SetColor("_Tint5", Color.white);
            m.SetColor("_Tint6", Color.white);
            m.SetColor("_Tint7", new Color(0.85f, 0.95f, 0.92f));
            // Rendering overhaul: less straw-yellow on dry meadows, neutral saturation (lighting supplies contrast).
            m.SetColor("_DryTint", new Color(1.03f, 1.0f, 0.9f));
            var disp = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/PolyHaven/Textures/forest_leaves_02/forest_leaves_02_disp_2k.png");
            if (disp != null) m.SetTexture("_ForestDisp", disp); // POM experiment (FN_TERRAIN_POM)
            m.SetFloat("_Saturation", 0.95f);
            EditorUtility.SetDirty(m);
        }
    }
}
