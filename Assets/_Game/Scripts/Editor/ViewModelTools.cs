using System.Collections.Generic;
using System.IO;
using FromNothing.Game;
using UnityEditor;
using UnityEngine;

namespace FromNothing.EditorTools
{
    /// <summary>
    /// Builds the first-person ViewModelCatalog (per-item grip, rotation, size, use animation) and renders calibration
    /// previews through the same placement code the game uses (ViewModel.Place) at several FOVs / aspect ratios.
    /// Item prefab authoring frame: +Y = handle butt -> head, +Z = working edge.
    /// </summary>
    public static class ViewModelTools
    {
        public const string CatalogPath = "Assets/_Game/Resources/FN/ViewModelCatalog.asset";
        public static readonly Dictionary<string, Vector3> EulerOverride = new Dictionary<string, Vector3>();

        private static ViewModelCatalog.Profile P(string id, ViewModelCatalog.Pose pose, ViewModelCatalog.Use use, Vector3 pos, Vector3 euler, float grip, float length = 0f)
            => new ViewModelCatalog.Profile { ItemId = id, Pose = pose, Use = use, Position = pos, Euler = euler, Grip = grip, Length = length };

        public static List<ViewModelCatalog.Profile> Profiles()
        {
            // Long-handled tools: hand low on the right, haft rising forward, head upper right, edge facing forward-left.
            var toolPos = new Vector3(0.36f, -0.52f, 0.44f);
            var toolRot = new Vector3(10f, -70f, 12f);
            var T = ViewModelCatalog.Pose.Tool; var H = ViewModelCatalog.Pose.Held; var F = ViewModelCatalog.Pose.Food;
            var list = new List<ViewModelCatalog.Profile>
            {
                P("stone_axe", T, ViewModelCatalog.Use.Chop, toolPos, toolRot, 0.12f),
                P("iron_axe", T, ViewModelCatalog.Use.Chop, toolPos, toolRot + new Vector3(0f, 180f, 0f), 0.12f), // CC0 model: blade along -Z
                P("stone_pickaxe", T, ViewModelCatalog.Use.Mine, toolPos, toolRot, 0.12f),
                P("iron_pickaxe", T, ViewModelCatalog.Use.Mine, toolPos, toolRot, 0.12f, 0.62f),
                // torch: held upright and a little forward on the left of the right hand's tools, flame clear of the crosshair
                P("torch", H, ViewModelCatalog.Use.Place, new Vector3(0.30f, -0.36f, 0.46f), new Vector3(14f, 0f, 8f), 0.2f),
                P("fishing_rod", ViewModelCatalog.Pose.Rod, ViewModelCatalog.Use.Cast, new Vector3(0.26f, -0.36f, 0.32f), new Vector3(48f, -10f, 14f), 0.06f, 1.15f),
                P("stick", H, ViewModelCatalog.Use.Place, new Vector3(0.26f, -0.30f, 0.42f), new Vector3(55f, -20f, 20f), 0.3f),
                P("log", H, ViewModelCatalog.Use.Place, new Vector3(0.34f, -0.40f, 0.70f), new Vector3(0f, -25f, -8f), 0.5f),
                P("plank", H, ViewModelCatalog.Use.Place, new Vector3(0.24f, -0.40f, 0.55f), new Vector3(10f, -20f, 0f), 0.5f),
                P("stone", H, ViewModelCatalog.Use.Place, new Vector3(0.20f, -0.19f, 0.36f), new Vector3(0f, -25f, 0f), 0.5f),
                P("plant_fiber", H, ViewModelCatalog.Use.Place, new Vector3(0.22f, -0.26f, 0.40f), new Vector3(20f, -20f, 10f), 0.3f, 0.3f),
                P("cordage", H, ViewModelCatalog.Use.Place, new Vector3(0.22f, -0.24f, 0.40f), new Vector3(0f, -20f, 0f), 0.5f, 0.16f),
            };
            foreach (var id in new[] { "berries", "raw_fish", "cooked_fish", "raw_meat", "cooked_meat", "carrot", "bread", "milk", "wheat" })
                list.Add(P(id, F, ViewModelCatalog.Use.Eat, new Vector3(0.20f, -0.19f, 0.36f), new Vector3(0f, -25f, 0f), 0.5f, id == "wheat" ? 0.4f : 0.18f));
            foreach (var p in list) if (EulerOverride.TryGetValue(p.ItemId, out var e)) p.Euler = e;
            return list;
        }

        /// <summary>Fire / smoke particle materials as assets in Resources (keeps the URP particle shader in builds).</summary>
        public static void BuildFireMaterials()
        {
            Directory.CreateDirectory("Assets/_Game/Resources/FN");
            const string texPath = "Assets/_Game/Resources/FN/FireSoft.png";
            if (!File.Exists(texPath))
            {
                var t = FireFx.MakeSoftTexture();
                File.WriteAllBytes(texPath, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(texPath);
                var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
                ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = true; ti.sRGBTexture = true;
                ti.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            foreach (var (name, make) in new (string, System.Func<Texture2D, Material>)[] { ("FireFlame", FireFx.MakeFlameMaterial), ("FireSmoke", FireFx.MakeSmokeMaterial) })
            {
                string path = $"Assets/_Game/Resources/FN/{name}.mat";
                var m = make(tex);
                var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (existing != null) { existing.shader = m.shader; existing.CopyPropertiesFromMaterial(m); EditorUtility.SetDirty(existing); Object.DestroyImmediate(m); }
                else AssetDatabase.CreateAsset(m, path);
            }
            AssetDatabase.SaveAssets();
        }

        public static ViewModelCatalog BuildCatalog()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CatalogPath));
            var cat = AssetDatabase.LoadAssetAtPath<ViewModelCatalog>(CatalogPath);
            if (cat == null) { cat = ScriptableObject.CreateInstance<ViewModelCatalog>(); AssetDatabase.CreateAsset(cat, CatalogPath); }
            BuildFireMaterials();
            cat.Profiles = Profiles().ToArray();
            cat.Fallback = new ViewModelCatalog.Profile { ItemId = "", Pose = ViewModelCatalog.Pose.Held, Use = ViewModelCatalog.Use.Place, Position = new Vector3(0.24f, -0.28f, 0.45f), Euler = new Vector3(0f, -20f, 0f), Grip = 0.5f, Length = 0.28f };
            EditorUtility.SetDirty(cat);
            AssetDatabase.SaveAssets();
            return cat;
        }

        /// <summary>
        /// Renders each item as the game places it (hand anchor at the profile position, ViewModel.Place) over a ground
        /// plane, at the given resolution and vertical FOV. Returns per item the visible fraction of viewport height.
        /// </summary>
        public static string Preview(string dir, int w, int h, float fov, IEnumerable<string> ids, string suffix = "", float swingAngle = 0f)
        {
            Directory.CreateDirectory(dir);
            var cat = BuildCatalog();
            var sb = new System.Text.StringBuilder();
            var origin = new Vector3(0, 500, 0);
            var camGo = new GameObject("VMPreviewCam");
            var cam = camGo.AddComponent<Camera>();
            cam.transform.position = origin;
            cam.transform.rotation = Quaternion.Euler(8f, 0f, 0f);
            cam.fieldOfView = fov; float kf = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(37.5f * Mathf.Deg2Rad); cam.nearClipPlane = 0.02f; cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.62f, 0.74f, 0.82f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.position = origin + new Vector3(0, -1.7f, 0); ground.transform.localScale = Vector3.one * 20f;
            var gm = new Material(Shader.Find("Universal Render Pipeline/Lit")); gm.color = new Color(0.36f, 0.42f, 0.24f);
            ground.GetComponent<Renderer>().sharedMaterial = gm;
            var lightGo = new GameObject("VMPreviewLight"); var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.6f; lightGo.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
            var anchor = new GameObject("Anchor").transform; anchor.SetParent(cam.transform, false);
            var db = AssetDatabase.LoadAssetAtPath<FromNothing.Items.ItemDatabase>("Assets/_Game/Data/ItemDatabase.asset");
            var rt = new RenderTexture(w, h, 24); cam.targetTexture = rt;
            foreach (var id in ids)
            {
                var def = db != null ? db.Get(db.GetId(id)) : null;
                if (def == null || def.WorldModel == null) { sb.AppendLine(id + ": no model"); continue; }
                var p = cat.For(id);
                anchor.localPosition = p.Position * kf; anchor.localScale = Vector3.one * kf;
                anchor.localRotation = swingAngle != 0f ? Quaternion.AngleAxis(swingAngle, new Vector3(1f, 0f, -0.35f).normalized) : Quaternion.identity;
                var go = (GameObject)Object.Instantiate(def.WorldModel, anchor);
                foreach (var lg in go.GetComponentsInChildren<LODGroup>()) lg.ForceLOD(0);
                ViewModel.Place(go.transform, p);
                // visible height fraction
                float minY = 1f, maxY = 0f;
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    var b = r.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                        var v = cam.WorldToViewportPoint(c);
                        minY = Mathf.Min(minY, v.y); maxY = Mathf.Max(maxY, v.y);
                    }
                }
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes($"{dir}/{id}{suffix}.png", tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(go);
                float vis = Mathf.Clamp01(maxY) - Mathf.Clamp01(minY);
                sb.AppendLine($"{id}{suffix}: visible height {(vis * 100f):F0}% (top {(maxY * 100f):F0}%)");
            }
            cam.targetTexture = null;
            Object.DestroyImmediate(rt); Object.DestroyImmediate(camGo); Object.DestroyImmediate(ground); Object.DestroyImmediate(lightGo); Object.DestroyImmediate(gm);
            return sb.ToString();
        }
    }
}
