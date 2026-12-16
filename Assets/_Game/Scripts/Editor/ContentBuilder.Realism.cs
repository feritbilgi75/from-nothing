// FROM NOTHING - Survival & Civilization 7.0: realistic primitive items assembled from the project's CC0 photogrammetry
// (Poly Haven scans already imported for MF5/AF6) instead of procedural primitives. Item ids, prefab paths (GUIDs),
// recipes, durability and gameplay are unchanged; only the "Model" child of each item prefab is rebuilt.
//   stone_axe / stone_pickaxe : flat river-stone head (rock_09 scan) lashed to a natural branch haft (dry branch scan)
//   stick : thin dry branch scan     stone : hand-sized stone scan     log : bark-textured split trunk section
//   campfire (buildable) : ring of stone scans, crossed bark logs, charred centre
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FromNothing.EditorTools
{
    public static partial class ContentBuilder
    {
        private const string ScanDir = "Assets/_Game/Prefabs/Resources/Scan";
        private const string RealismOut = "Assets/_Game/Art/Realism/Items";

        private static bool ScansAvailable =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"{ScanDir}/Scan_rock_09.prefab") != null &&
            AssetDatabase.LoadAssetAtPath<GameObject>($"{ScanDir}/Scan_dry_branches_medium_01_b.prefab") != null;

        /// <summary>Instance of a scan prefab reduced to its LOD0 renderer (no colliders/LODGroup), root at identity.</summary>
        private static GameObject ScanPart(string scan, Transform parent)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ScanDir}/Scan_{scan}.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            var lg = go.GetComponent<LODGroup>();
            Renderer keep = lg != null ? lg.GetLODs()[0].renderers[0] : go.GetComponentInChildren<Renderer>();
            if (lg != null) Object.DestroyImmediate(lg);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) if (r != keep) Object.DestroyImmediate(r.gameObject);
            keep.shadowCastingMode = ShadowCastingMode.On;
            go.name = scan;
            go.transform.SetParent(parent, false);
            return go;
        }

        private static Bounds WorldBoundsOf(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>Rotates/scales a part, then moves its bounds centre (or a bounds anchor) to a target point.</summary>
        private static void Place(GameObject part, Quaternion rot, Vector3 scale, Vector3 target, Vector3 anchor01)
        {
            part.transform.localRotation = rot;
            part.transform.localScale = scale;
            part.transform.localPosition = Vector3.zero;
            var b = WorldBoundsOf(part);
            var a = new Vector3(Mathf.Lerp(b.min.x, b.max.x, anchor01.x), Mathf.Lerp(b.min.y, b.max.y, anchor01.y), Mathf.Lerp(b.min.z, b.max.z, anchor01.z));
            part.transform.position += part.transform.parent.TransformPoint(target) - a;
        }

        private static void EnsureRealismOut()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Game/Art/Realism")) AssetDatabase.CreateFolder("Assets/_Game/Art", "Realism");
            if (!AssetDatabase.IsValidFolder(RealismOut)) AssetDatabase.CreateFolder("Assets/_Game/Art/Realism", "Items");
        }

        private static Material RealismMat(string name, System.Action<Material> setup)
        {
            EnsureRealismOut();
            string path = $"{RealismOut}/{name}.mat";
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh; setup(m); m.enableInstancing = true; EditorUtility.SetDirty(m);
            return m;
        }

        private static Material RopeMat => RealismMat("M_RopeFibre", m =>
        {
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/PolyHaven/Textures/thatch_roof_angled/thatch_roof_angled_diff_1k.jpg"));
            m.SetTextureScale("_BaseMap", new Vector2(0.15f, 2f));
            m.SetColor("_BaseColor", new Color(0.78f, 0.7f, 0.55f)); m.SetFloat("_Smoothness", 0.1f);
        });

        /// <summary>Dry straw / plant fibre: the same CC0 thatch scan, lifted to a warm straw tone (torch wraps, bedroll).</summary>
        private static Material StrawMat => RealismMat("M_DryStraw", m =>
        {
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/PolyHaven/Textures/thatch_roof_angled/thatch_roof_angled_diff_1k.jpg"));
            m.SetTextureScale("_BaseMap", new Vector2(0.12f, 1.4f));
            m.SetColor("_BaseColor", new Color(2.4f, 1.9f, 1.05f)); m.SetFloat("_Smoothness", 0.12f);
        });

        private static Material BarkMat => RealismMat("M_LogBark", m =>
        {
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/PolyHaven/Textures/pine_bark/pine_bark_diff_1k.jpg"));
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/PolyHaven/Textures/pine_bark/pine_bark_nor_gl_1k.jpg");
            if (n != null) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
            m.SetTextureScale("_BaseMap", new Vector2(1.5f, 1f)); m.SetFloat("_Smoothness", 0.08f);
        });

        private static Material EndGrainMat => RealismMat("M_LogEndGrain", m =>
        {
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/PolyHaven/Textures/rough_wood/rough_wood_diff_1k.jpg"));
            m.SetColor("_BaseColor", new Color(0.95f, 0.85f, 0.7f)); m.SetFloat("_Smoothness", 0.1f);
        });

        private static Material CharMat => RealismMat("M_CharredAsh", m =>
        {
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/PolyHaven/Textures/brown_mud_02/brown_mud_02_diff_1k.jpg"));
            m.SetColor("_BaseColor", new Color(0.18f, 0.16f, 0.15f)); m.SetFloat("_Smoothness", 0.05f);
        });

        // ------------------------------------------------------------------ simple procedural pieces

        /// <summary>Tube along a polyline (rope, log) with end caps optional; uv.x around, uv.y along (metres).</summary>
        private static Mesh TubeMesh(string name, IList<Vector3> pts, IList<float> radii, int sides, bool caps, int seed = 0, float wobble = 0f)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>(); var tc = new List<int>();
            var rnd = new System.Random(seed); var wob = new float[sides];
            for (int s = 0; s < sides; s++) wob[s] = 1f + ((float)rnd.NextDouble() - 0.5f) * wobble;
            float acc = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                var dir = (i < pts.Count - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1]).normalized;
                if (i > 0) acc += Vector3.Distance(pts[i], pts[i - 1]);
                var side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
                var other = Vector3.Cross(dir, side);
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    var o = (side * Mathf.Cos(a) + other * Mathf.Sin(a));
                    v.Add(pts[i] + o * radii[i] * wob[s % sides]); n.Add(o); uv.Add(new Vector2(s / (float)sides, acc / 0.3f));
                }
            }
            int ring = sides + 1;
            for (int i = 0; i < pts.Count - 1; i++)
                for (int s = 0; s < sides; s++)
                {
                    int a = i * ring + s, b = a + 1, c = a + ring, d = c + 1;
                    t.Add(a); t.Add(b); t.Add(c); t.Add(b); t.Add(d); t.Add(c); // outward-facing (was inside-out)
                }
            if (caps)
                foreach (int end in new[] { 0, pts.Count - 1 })
                {
                    var dir = (end == 0 ? pts[0] - pts[1] : pts[end] - pts[end - 1]).normalized;
                    int centre = v.Count; v.Add(pts[end]); n.Add(dir); uv.Add(new Vector2(0.5f, 0.5f));
                    int start = v.Count;
                    for (int s = 0; s <= sides; s++)
                    {
                        var p = v[end * ring + s]; v.Add(p); n.Add(dir);
                        var lp = (p - pts[end]) / (radii[end] * 2.2f); uv.Add(new Vector2(0.5f + lp.x + lp.z, 0.5f + lp.y));
                    }
                    for (int s = 0; s < sides; s++)
                        if (end == 0) { tc.Add(centre); tc.Add(start + s + 1); tc.Add(start + s); }
                        else { tc.Add(centre); tc.Add(start + s); tc.Add(start + s + 1); }
                }
            var m = new Mesh { name = name, subMeshCount = caps ? 2 : 1 };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); if (caps) m.SetTriangles(tc, 1);
            m.RecalculateTangents(); m.RecalculateBounds();
            return SaveMesh(m);
        }

        private static Mesh SaveMesh(Mesh m)
        {
            EnsureRealismOut();
            string path = $"{RealismOut}/{m.name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(m, path); return m; }
            existing.Clear(); EditorUtility.CopySerialized(m, existing); Object.DestroyImmediate(m); EditorUtility.SetDirty(existing);
            return existing;
        }

        private static GameObject MeshPart(string name, Transform parent, Mesh mesh, params Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = mats;
            return go;
        }

        /// <summary>Rope wraps around a haft (helix) plus crossing loops over the head.</summary>
        private static Mesh Lashing(string name, Vector3 centre, float haftRadius, float headHalfHeight, float height)
        {
            var parts = new List<CombineInstance>();
            const float rope = 0.0042f;
            var helix = new List<Vector3>(); var hr = new List<float>();
            int steps = 90; float turns = 7f;
            for (int i = 0; i <= steps; i++)
            {
                float f = i / (float)steps, a = f * turns * Mathf.PI * 2f;
                helix.Add(centre + new Vector3(Mathf.Cos(a) * (haftRadius + rope), (f - 0.5f) * height, Mathf.Sin(a) * (haftRadius + rope)));
                hr.Add(rope);
            }
            parts.Add(new CombineInstance { mesh = TubeMesh(name + "_helix", helix, hr, 5, false), transform = Matrix4x4.identity });
            // X-shaped binding: loops in planes spanned by a diagonal (in the head/haft plane) and the thickness axis Z
            foreach (float th in new[] { 50f, 130f, 60f, 120f })
            {
                var d = new Vector3(Mathf.Cos(th * Mathf.Deg2Rad), Mathf.Sin(th * Mathf.Deg2Rad), 0f);
                var loop = new List<Vector3>(); var lr = new List<float>();
                for (int i = 0; i <= 28; i++)
                {
                    float ang = i / 28f * Mathf.PI * 2f;
                    loop.Add(centre + d * Mathf.Cos(ang) * (headHalfHeight + 0.012f) + Vector3.forward * Mathf.Sin(ang) * (haftRadius + rope * 1.5f));
                    lr.Add(rope);
                }
                parts.Add(new CombineInstance { mesh = TubeMesh(name + "_loop" + th, loop, lr, 5, false), transform = Matrix4x4.identity });
            }
            var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            m.CombineMeshes(parts.ToArray(), true, true);
            m.RecalculateBounds();
            return SaveMesh(m);
        }

        // ------------------------------------------------------------------ night: torch, standing torch, bedroll

        /// <summary>Fibre-wrapped torch head: a fat twisted bundle of dry plant fibre bound to the stick, charred top.</summary>
        private static void TorchHead(Transform parent, string name, Vector3 baseCentre, float length, float radius, System.Func<float, Vector3> axis = null)
        {
            // axis(f): centre of the wood at fraction f of the wrap (follows a curved branch); default straight up
            axis ??= f => baseCentre + Vector3.up * (f * length);
            var pts = new List<Vector3>(); var rad = new List<float>();
            for (int i = 0; i <= 6; i++)
            {
                float f = i / 6f;
                pts.Add(axis(f) + new Vector3(Mathf.Sin(f * 5f) * 0.003f, 0f, Mathf.Cos(f * 4f) * 0.003f));
                rad.Add(radius * (0.72f + 0.38f * Mathf.Sin(Mathf.Clamp01(f * 1.15f) * Mathf.PI * 0.9f)));
            }
            MeshPart(name + "_Wrap", parent, TubeMesh(name + "_Wrap", pts, rad, 14, true, 11, 0.22f), StrawMat);
            var tip = new List<Vector3> { axis(0.86f), axis(1f) + (axis(1f) - axis(0.86f)).normalized * length * 0.06f };
            MeshPart(name + "_Char", parent, TubeMesh(name + "_Char", tip, new List<float> { radius * 0.95f, radius * 0.45f }, 12, true, 5, 0.3f), CharMat);
            MeshPart(name + "_Bind", parent, Lashing(name + "_Bind", axis(0f) + Vector3.up * 0.015f, radius * 0.7f, 0.012f, 0.03f), RopeMat);
        }



        /// <summary>A peeled, slightly crooked dry stick (procedural tube, bark + end-grain), used for torch hafts and poles.</summary>
        private static void DryStick(Transform parent, string name, float length, float r0, float r1, int seed)
        {
            var rnd = new System.Random(seed);
            var pts = new List<Vector3>(); var rad = new List<float>();
            for (int i = 0; i <= 8; i++)
            {
                float f = i / 8f;
                pts.Add(new Vector3(Mathf.Sin(f * 3.1f + seed) * 0.012f * length, f * length, Mathf.Sin(f * 2.3f + seed * 0.7f) * 0.008f * length));
                rad.Add(Mathf.Lerp(r0, r1, f) * (0.94f + 0.12f * (float)rnd.NextDouble()));
            }
            MeshPart(name, parent, TubeMesh(name, pts, rad, 10, true, seed, 0.12f), BarkMat, EndGrainMat);
        }

        private static void TorchItem(Transform a)
        {
            DryStick(a, "TorchItem_Haft", 0.52f, 0.019f, 0.016f, 3);
            float x = Mathf.Sin(3.1f * 1f + 3) * 0.012f * 0.52f, z = Mathf.Sin(2.3f + 3 * 0.7f) * 0.008f * 0.52f;
            var top = new Vector3(x, 0.52f, z);
            TorchHead(a, "TorchItem", top + Vector3.down * 0.15f, 0.17f, 0.042f);
            var flame = new GameObject("Flame").transform; flame.SetParent(a, false);
            flame.localPosition = top + Vector3.down * 0.03f;
        }

        /// <summary>Standing torch: a 1.5 m pole wedged in a small cairn of stones, fibre-wrapped head.</summary>
        private static void StandingTorchModel(Transform r)
        {
            if (!ScansAvailable) return;
            const float h = 1.55f;
            DryStick(r, "StandingTorch_Pole", h, 0.034f, 0.026f, 7);
            for (int i = 0; i < 5; i++)
            {
                var st = ScanPart("stone_01", r);
                float ang = i * 72f * Mathf.Deg2Rad + 0.3f;
                Place(st, Quaternion.Euler(0f, i * 61f, i * 9f), Vector3.one * (1.9f + (i % 2) * 0.5f), new Vector3(Mathf.Cos(ang) * 0.13f, -0.02f, Mathf.Sin(ang) * 0.13f), new Vector3(0.5f, 0f, 0.5f));
            }
            var top = new Vector3(Mathf.Sin(3.1f + 7) * 0.012f * h, h, Mathf.Sin(2.3f + 7 * 0.7f) * 0.008f * h);
            TorchHead(r, "StandingTorch", top + Vector3.down * 0.22f, 0.24f, 0.06f);
            var flame = new GameObject("Flame").transform; flame.SetParent(r, false);
            flame.localPosition = top + Vector3.down * 0.04f;
        }

        /// <summary>Primitive bedroll: a mat of parallel reed/fibre bundles bound by three cords, one end rolled up as a pillow.</summary>
        private static void BedrollModel(Transform r)
        {
            var root = new GameObject("Bedroll").transform; root.SetParent(r, false);
            const float len = 1.85f, width = 0.7f; int n = 24;
            for (int i = 0; i < n; i++)
            {
                float x = -width * 0.5f + (i + 0.5f) * width / n;
                var pts = new List<Vector3>(); var rad = new List<float>();
                float r0 = 0.0145f * (0.8f + 0.4f * Mathf.Abs(Mathf.Sin(i * 2.3f)));
                for (int k = 0; k <= 10; k++)
                {
                    float f = k / 10f;
                    // reeds sag slightly between the cords and lie on the ground
                    pts.Add(new Vector3(x + Mathf.Sin(f * 6f + i * 0.7f) * 0.004f, r0 + 0.004f + Mathf.Abs(Mathf.Sin(f * 9.4f + i)) * 0.003f, -len * 0.5f + f * (len - 0.22f)));
                    rad.Add(r0 * (0.9f + 0.1f * Mathf.Sin(f * 13f + i)));
                }
                MeshPart("Reed_" + i, root, TubeMesh("Bedroll_Reed_" + i, pts, rad, 6, true, i, 0.12f), StrawMat);
            }
            // rolled pillow end (a second layer of mat rolled up)
            var roll = new List<Vector3> { new Vector3(-width * 0.5f, 0.075f, len * 0.5f - 0.11f), new Vector3(0f, 0.08f, len * 0.5f - 0.115f), new Vector3(width * 0.5f, 0.075f, len * 0.5f - 0.11f) };
            MeshPart("Pillow", root, TubeMesh("Bedroll_Pillow", roll, new List<float> { 0.072f, 0.078f, 0.072f }, 18, true, 3, 0.1f), StrawMat);
            // three twisted fibre cords across the mat
            foreach (float z in new[] { -0.6f, 0.0f, 0.55f })
            {
                var cord = new List<Vector3>();
                for (int k = 0; k <= 8; k++) { float f = k / 8f; cord.Add(new Vector3(-width * 0.51f + f * width * 1.02f, 0.03f + Mathf.Sin(f * Mathf.PI) * 0.006f, z + Mathf.Sin(f * 20f) * 0.004f)); }
                var rr = new List<float>(); for (int k = 0; k <= 8; k++) rr.Add(0.0075f);
                MeshPart("Cord", root, TubeMesh("Bedroll_Cord_" + z.ToString("0.0"), cord, rr, 6, true, 1, 0.1f), RopeMat);
            }
        }

        // ------------------------------------------------------------------ gatherable plants

        /// <summary>
        /// Gatherable Fibrous Plant = stinging nettle (Poly Haven CC0 scan), the classic primitive fibre plant: tall upright
        /// stems with paired serrated leaves, a silhouette no decorative plant shares (nettle is excluded from scan decor,
        /// and the old fern model is no longer scattered as understory). Prefab paths/GUIDs, collider layer and the
        /// FeatureView stay the same, so feature ids, saves and the resource definition are untouched.
        /// </summary>
        private static void FibrePlants()
        {
            if (!ResourcePrefabs.TryGetValue("FiberPlant", out var plants)) return;
            // Each node is a small nettle patch (nettles grow in clonal stands): 3-4 stems, 0.9-1.25 m, so the plant reads
            // from a distance by its tall upright silhouette, not by colour.
            // tall / medium stems only: the small scans are basal rosettes whose leaves become oversized when scaled up
            string[] all = { "nettle_plant_tall_a", "nettle_plant_medium_a", "nettle_plant_tall_b", "nettle_plant_medium_b" };
            var rng = new System.Random(4242);
            for (int i = 0; i < plants.Length; i++)
            {
                string path = AssetDatabase.GetAssetPath(plants[i]);
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    foreach (var n in new[] { "Model", "ModelLOD1" })
                    { var old = root.transform.Find(n); if (old != null) Object.DestroyImmediate(old.gameObject); }
                    var oldLg = root.GetComponent<LODGroup>(); if (oldLg != null) Object.DestroyImmediate(oldLg);
                    var model = new GameObject("Model").transform;
                    model.SetParent(root.transform, false);
                    int stems = 3 + (i % 2);
                    for (int sIdx = 0; sIdx < stems; sIdx++)
                    {
                        var scan = AssetDatabase.LoadAssetAtPath<GameObject>($"{ScanDir}/Scan_{all[(i * 2 + sIdx) % all.Length]}.prefab");
                        if (scan == null) { Debug.LogWarning("Nettle scan missing"); return; }
                        var go = (GameObject)PrefabUtility.InstantiatePrefab(scan);
                        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                        foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                        go.transform.SetParent(model, false);
                        go.transform.localScale = Vector3.one;
                        go.transform.localRotation = Quaternion.Euler((float)rng.NextDouble() * 8f - 4f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 8f - 4f);
                        var sb = WorldBoundsOf(go);
                        float h = sIdx == 0 ? 1.2f : 0.85f + (float)rng.NextDouble() * 0.35f;
                        go.transform.localScale = Vector3.one * (h / Mathf.Max(0.01f, sb.size.y));
                        float a = sIdx * 2.4f + i, r = sIdx == 0 ? 0f : 0.16f + (float)rng.NextDouble() * 0.12f;
                        go.transform.localPosition = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                        sb = WorldBoundsOf(go);
                        go.transform.position += Vector3.up * (root.transform.position.y - sb.min.y - 0.02f);
                    }
                    foreach (var t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = root.layer;
                    foreach (var r in model.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.On;
                    var b = WorldBoundsOf(model.gameObject);
                    var box = root.GetComponent<BoxCollider>() ?? root.AddComponent<BoxCollider>();
                    // easy to target: covers the clump, slightly wider than the leaves
                    box.center = root.transform.InverseTransformPoint(b.center);
                    box.size = new Vector3(Mathf.Max(0.45f, b.size.x * 0.8f), b.size.y, Mathf.Max(0.45f, b.size.z * 0.8f));
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }

        // ------------------------------------------------------------------ items

        /// <summary>Replaces the Model child of an existing item prefab (GUID kept) with a new assembly.</summary>
        private static void RebuildItem(string id, Vector3 modelEuler, System.Action<Transform> build)
        {
            string path = $"{PrefabItems}/Item_{id}.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var old = root.transform.Find("Model");
                if (old != null) Object.DestroyImmediate(old.gameObject);
                var model = new GameObject("Model").transform;
                model.SetParent(root.transform, false);
                var assembly = new GameObject("Assembly").transform;
                assembly.SetParent(model, false);
                build(assembly);
                model.localEulerAngles = modelEuler;
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            ItemPrefabs[id] = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        /// <summary>Stone axe / pickaxe: natural branch haft (0.6 m) with a flat river-stone head through a split,
        /// bound with twisted fibre. Haft along +Y, blade toward -X (same frame as the previous procedural tools).</summary>
        private static void StoneTool(Transform a, bool axe)
        {
            var haft = ScanPart("dry_branches_medium_01_b", a);
            // branch scan: 1.04 m long along its z axis -> 0.6 m along +Y
            Place(haft, Quaternion.Euler(-90f, 0f, 0f), Vector3.one * 0.6f / 1.04f, new Vector3(0f, 0f, 0f), new Vector3(0.5f, 0f, 0.5f));
            var hb = WorldBoundsOf(haft);
            float top = hb.max.y - a.position.y;
            var headCentre = new Vector3(axe ? -0.055f : -0.01f, top - 0.06f, 0f);
            var head = ScanPart("rock_09", a);
            // rock_09: 0.07 (x) x 0.03 (y, thin) x 0.14 (z, long) m. Long axis -> X (blade direction), thin -> Z.
            if (axe) Place(head, Quaternion.LookRotation(Vector3.right, Vector3.forward), Vector3.one * 1.15f, headCentre, Vector3.one * 0.5f);
            else Place(head, Quaternion.LookRotation(Vector3.right, Vector3.forward), new Vector3(0.75f, 1.0f, 1.65f), headCentre, Vector3.one * 0.5f);
            var hh = WorldBoundsOf(head);
            var lash = Lashing(axe ? "StoneAxe_Lashing" : "StonePickaxe_Lashing", headCentre, 0.017f, hh.extents.y, 0.09f);
            MeshPart("Lashing", a, lash, RopeMat);
        }

        private static void RealismItems()
        {
            if (!ScansAvailable) return;
            RebuildItem("stone_axe", new Vector3(0, 90, 0), a => StoneTool(a, true));
            RebuildItem("stone_pickaxe", new Vector3(0, 90, 0), a => StoneTool(a, false));
            RebuildItem("stick", new Vector3(0, 20, 0), a =>
            {
                var s = ScanPart("dry_branches_medium_01_c", a);
                Place(s, Quaternion.Euler(-90f, 0f, 0f), Vector3.one * 0.55f / 0.78f, Vector3.zero, new Vector3(0.5f, 0f, 0.5f));
            });
            RebuildItem("stone", Vector3.zero, a =>
            {
                var s = ScanPart("stone_01", a);
                Place(s, Quaternion.identity, Vector3.one * 1.1f, Vector3.zero, new Vector3(0.5f, 0f, 0.5f));
            });
            RebuildItem("log", new Vector3(0, 30, 0), a =>
            {
                var pts = new List<Vector3>(); var rad = new List<float>();
                for (int i = 0; i <= 6; i++) { float f = i / 6f; pts.Add(new Vector3(Mathf.Sin(f * 2.4f) * 0.012f, 0.12f, (f - 0.5f) * 0.9f)); rad.Add(Mathf.Lerp(0.125f, 0.112f, f)); }
                MeshPart("Log", a, TubeMesh("Log_Section", pts, rad, 18, true, 7, 0.08f), BarkMat, EndGrainMat);
            });
        }

        /// <summary>Campfire buildable model: stone ring (scans), four crossed bark logs, charred centre.</summary>
        private static void CampfireModel(Transform r)
        {
            if (!ScansAvailable) { FitModel(KS + "campfire-pit.fbx", new Vector3Int(1, 1, 1), null, r, 0.95f, 0f, true); return; }
            var root = new GameObject("Model").transform; root.SetParent(r, false);
            for (int i = 0; i < 9; i++)
            {
                float ang = i / 9f * Mathf.PI * 2f;
                var s = ScanPart("stone_01", root);
                Place(s, Quaternion.Euler(0f, i * 53f, (i % 3) * 7f), Vector3.one * (2.1f + 0.35f * ((i * 7) % 3)), new Vector3(Mathf.Cos(ang) * 0.42f, -0.03f, Mathf.Sin(ang) * 0.42f), new Vector3(0.5f, 0f, 0.5f));
            }
            var ash = new List<Vector3> { new Vector3(0, -0.01f, 0), new Vector3(0, 0.015f, 0) };
            MeshPart("Ash", root, TubeMesh("Campfire_Ash", ash, new List<float> { 0.3f, 0.26f }, 16, true, 3, 0.15f), CharMat, CharMat);
            for (int k = 0; k < 4; k++)
            {
                float ang = k * Mathf.PI * 0.5f + 0.4f;
                var outer = new Vector3(Mathf.Cos(ang) * 0.3f, 0.02f, Mathf.Sin(ang) * 0.3f);
                var inner = new Vector3(Mathf.Cos(ang) * 0.03f, 0.42f, Mathf.Sin(ang) * 0.03f);
                MeshPart("Log" + k, root, TubeMesh("Campfire_Log" + k, new List<Vector3> { outer, Vector3.Lerp(outer, inner, 0.5f), inner }, new List<float> { 0.05f, 0.045f, 0.035f }, 10, true, 11 + k, 0.1f), BarkMat, CharMat);
            }
        }
    }
}
