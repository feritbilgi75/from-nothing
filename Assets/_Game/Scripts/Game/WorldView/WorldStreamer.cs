using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FromNothing.Core;
using FromNothing.Gameplay;
using FromNothing.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace FromNothing.Game
{
    /// <summary>
    /// Streams terrain chunks, interactable features and instanced decor around an observer.
    /// Generation (heights, biomes, features, mesh arrays) runs on worker threads; Unity objects are created on the
    /// main thread under per-frame budgets. Purely presentation: gameplay authority never depends on what is loaded.
    /// </summary>
    public sealed class WorldStreamer : MonoBehaviour
    {
        [Header("Radii (chunks, Chebyshev distance)")]
        [SerializeField] private int _terrainRadius = 3;
        [SerializeField] private int _featureRadius = 2;
        [SerializeField] private float _decorDistance = 110f;

        [Header("Budgets")]
        [SerializeField] private int _maxConcurrentJobs = 4;
        [SerializeField] private int _maxChunkBuildsPerFrame = 1;
        [SerializeField] private int _featureSpawnBudget = 220;

        private sealed class DecorBatch
        {
            public Mesh Mesh;
            public Material[] Materials;
            public readonly List<Matrix4x4[]> Arrays = new List<Matrix4x4[]>();
            /// <summary>Dense near-field ground cover tile (own bounds, short draw distance, shrink fade).</summary>
            public bool Near;
            /// <summary>Small ground details (pebbles, twigs): shorter draw distance.</summary>
            public bool Detail;
            /// <summary>Cheaper mesh used beyond the near-LOD distance (grass patches).</summary>
            public Mesh FarMesh;
            /// <summary>Per-draw properties (tile moisture for the grass palette); null = shared cover props.</summary>
            public MaterialPropertyBlock Props;
            /// <summary>Blade grass: drawn with object motion vectors (wind deformation).</summary>
            public bool Grass;
            public Bounds Bounds;
        }

        private sealed class ChunkView
        {
            public ChunkCoord Coord;
            public Task<(ChunkData data, MeshArrays mesh)> Job;
            public ChunkData Data;
            public GameObject Go;
            public Mesh Mesh;
            public bool Built;
            public bool FeaturesActive;
            public int NextFeature;
            public readonly List<FeatureView> Views = new List<FeatureView>();
            public readonly List<DecorBatch> Decor = new List<DecorBatch>();
            /// <summary>Cosmetic photogrammetry props (ScanPropCatalog) for this chunk.</summary>
            public readonly List<GameObject> Scans = new List<GameObject>();
            public Bounds Bounds;
        }

        private GameContext _ctx;
        private IWorldGenerator _gen;
        private CanopyField _canopy;
        private readonly Dictionary<GameObject, float> _crownRadius = new Dictionary<GameObject, float>();
        private readonly List<CanopyField.Tree> _canopyTrees = new List<CanopyField.Tree>();
        private Transform _observer;
        private readonly Dictionary<ChunkCoord, ChunkView> _chunks = new Dictionary<ChunkCoord, ChunkView>();
        private readonly Dictionary<ulong, FeatureView> _views = new Dictionary<ulong, FeatureView>();
        private readonly Dictionary<ulong, ChunkCoord> _featureChunk = new Dictionary<ulong, ChunkCoord>();
        private readonly Dictionary<GameObject, Stack<FeatureView>> _pool = new Dictionary<GameObject, Stack<FeatureView>>();
        private readonly Dictionary<GameObject, (Mesh mesh, Material[] mats, Matrix4x4 local)> _decorCache = new Dictionary<GameObject, (Mesh, Material[], Matrix4x4)>();
        private readonly List<ChunkCoord> _desired = new List<ChunkCoord>();
        private ChunkCoord _lastCenter = new ChunkCoord(int.MinValue, int.MinValue);
        private Transform _root, _poolRoot;
        private int _runningJobs;

        public int LoadedChunkCount => _chunks.Count;
        public int ActiveFeatureCount => _views.Count;
        public float LastBuildMs { get; private set; }

        public void Begin(GameContext ctx)
        {
            End();
            _ctx = ctx;
            _gen = ctx.Generator;
            _canopy = new CanopyField(_gen);
            _ctx.WorldState.NodeChanged += OnNodeChanged;
            if (_ctx.Factory != null) { _ctx.Factory.EntityAdded += OnEntityChanged; _ctx.Factory.EntityRemoved += OnEntityChanged; }
            GraphicsQuality.Changed += OnQualityChanged;
            _decorDistance = GraphicsQuality.Current.DecorDistance;
            _root = new GameObject("World").transform;
            _poolRoot = new GameObject("FeaturePool").transform;
            _poolRoot.gameObject.SetActive(false);
            StartFarTerrain();
        }

        // ------------------------------------------------------------------ far terrain (whole-world vista)

        private const float FarStep = 32f;
        private Task<(Vector3[] v, Vector3[] n, Color32[] c, Vector4[] w0, Vector4[] w1, int[] t, float[] moist)> _farJob;
        private Texture2D _moistureMap;
        private static readonly int MoistureMapId = Shader.PropertyToID("_FN_MoistureMap");
        private static readonly int MoistureParamsId = Shader.PropertyToID("_FN_MoistureParams");
        private Mesh _farMesh;
        private Material _farMaterial;

        /// <summary>The whole world as one coarse mesh sampled from the real generator (not a backdrop): distant
        /// mountains, coasts and woodland (canopy tint) stay visible while detailed chunks stream around the player.
        /// Lowered slightly and clipped near the camera where detailed chunks exist.</summary>
        private void StartFarTerrain()
        {
            var gen = _gen;
            int n = (int)(gen.Settings.WorldSize / FarStep) + 1;
            _farJob = Task.Run(() =>
            {
                var v = new Vector3[n * n]; var nn = new Vector3[n * n]; var c = new Color32[n * n];
                var w0 = new Vector4[n * n]; var w1 = new Vector4[n * n];
                var h = new float[n * n];
                var moistMap = new float[n * n];
                for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    var s = gen.Sample(i * FarStep, j * FarStep);
                    int k = j * n + i;
                    // Biome-weighted soil moisture for the grass palette (one world texture instead of per-tile
                    // property blocks, which fragmented batches and doubled SetPass calls in MF4).
                    moistMap[k] = Mathf.Clamp01(s.Moisture * (s.Biome == Biome.Riverbank || s.Biome == Biome.Wetland ? 1.3f : s.Biome == Biome.Highland ? 0.7f : 1f) * (0.85f + s.Forest * 0.3f));
                    h[k] = Mathf.Max(s.Height, -40f) - 1.5f;
                    v[k] = new Vector3(i * FarStep, h[k], j * FarStep);
                    byte tint = (byte)(255 - s.Forest * 120f);
                    c[k] = new Color32((byte)(tint * 0.9f), tint, (byte)(tint * 0.85f), (byte)(Mathf.Clamp01(s.Moisture) * 255));
                    float grass = 0, forest = 0, sand = 0, wet = 0, rock = 0, mud = 0, snow = 0, sea = 0;
                    switch (s.Biome)
                    {
                        case Biome.Ocean: case Biome.Lake: sea = 1; break;
                        case Biome.Beach: sand = 1; break;
                        case Biome.RockyShore: case Biome.Mountain: rock = s.Height > 190f ? 0.4f : 1f; snow = s.Height > 190f ? 0.6f : 0f; break;
                        case Biome.Highland: grass = 0.6f; rock = 0.4f; break;
                        case Biome.Riverbank: case Biome.Wetland: mud = 0.5f; grass = 0.5f; break;
                        case Biome.Forest: forest = 0.8f; grass = 0.2f; break;
                        default: grass = 1f; break;
                    }
                    w0[k] = new Vector4(grass, forest, sand, wet); w1[k] = new Vector4(rock, mud, snow, sea);
                }
                for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float hl = h[j * n + Mathf.Max(0, i - 1)], hr = h[j * n + Mathf.Min(n - 1, i + 1)];
                    float hd = h[Mathf.Max(0, j - 1) * n + i], hu = h[Mathf.Min(n - 1, j + 1) * n + i];
                    var nv = new Vector3(hl - hr, 2f * FarStep, hd - hu).normalized;
                    nn[j * n + i] = nv;
                    // Distant mountains: steep faces and high ground expose rock instead of a smooth green skin.
                    int k2 = j * n + i;
                    if (w1[k2].w < 0.5f)
                    {
                        float rockF = Mathf.Clamp01((0.86f - nv.y) / 0.16f);
                        rockF = Mathf.Max(rockF, Mathf.Clamp01((h[k2] - 110f) / 90f) * 0.7f);
                        if (rockF > 0f)
                        {
                            var a0 = w0[k2] * (1f - rockF); var a1 = w1[k2] * (1f - rockF);
                            a1.x += rockF;
                            w0[k2] = a0; w1[k2] = a1;
                        }
                    }
                }
                var t = new int[(n - 1) * (n - 1) * 6]; int q = 0;
                for (int j = 0; j < n - 1; j++)
                for (int i = 0; i < n - 1; i++)
                {
                    int a = j * n + i;
                    t[q++] = a; t[q++] = a + n; t[q++] = a + n + 1; t[q++] = a; t[q++] = a + n + 1; t[q++] = a + 1;
                }
                return (v, nn, c, w0, w1, t, moistMap);
            });
        }

        private void CompleteFarTerrain()
        {
            if (_farJob == null || !_farJob.IsCompleted) return;
            var job = _farJob; _farJob = null;
            if (job.IsFaulted) { Debug.LogException(job.Exception); return; }
            var r = job.Result;
            int mn = Mathf.RoundToInt(Mathf.Sqrt(r.moist.Length));
            _moistureMap = new Texture2D(mn, mn, TextureFormat.RFloat, false, true) { name = "FN_MoistureMap", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _moistureMap.SetPixelData(r.moist, 0);
            _moistureMap.Apply(false, true);
            Shader.SetGlobalTexture(MoistureMapId, _moistureMap);
            // uv = worldXZ * x + y  (texel centres at multiples of FarStep)
            Shader.SetGlobalVector(MoistureParamsId, new Vector4(1f / (FarStep * mn), 0.5f / mn, 1f, 0f));
            _farMesh = new Mesh { name = "FarTerrain", indexFormat = IndexFormat.UInt32 };
            _farMesh.SetVertices(r.v); _farMesh.SetNormals(r.n); _farMesh.SetColors(r.c);
            _farMesh.SetUVs(0, r.w0); _farMesh.SetUVs(1, r.w1);
            _farMesh.SetTriangles(r.t, 0);
            _farMesh.RecalculateBounds();
            _farMaterial = new Material(_ctx.Database.TerrainMaterial) { name = "M_TerrainFar" };
            _farMaterial.SetFloat("_FarClipRadius", (_terrainRadius - 0.25f) * _gen.Settings.ChunkSize);
            var go = new GameObject("FarTerrain");
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = _farMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _farMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off; // distant: no shadow-map cost
            if (Camera.main != null) Camera.main.farClipPlane = Mathf.Max(Camera.main.farClipPlane, 5000f);
        }

        public void SetObserver(Transform observer) => _observer = observer;

        public void End()
        {
            if (_ctx != null && _ctx.WorldState != null) _ctx.WorldState.NodeChanged -= OnNodeChanged;
            if (_ctx != null && _ctx.Factory != null) { _ctx.Factory.EntityAdded -= OnEntityChanged; _ctx.Factory.EntityRemoved -= OnEntityChanged; }
            GraphicsQuality.Changed -= OnQualityChanged;
            _decorDirty.Clear();
            _farTrees.Clear(); _farPending.Clear(); while (_farDone.TryDequeue(out _)) { } _farGen++; _farRunning = 0;
            foreach (var c in _chunks.Values) DestroyChunk(c, false);
            _chunks.Clear();
            // Generation tasks still running for the old world are abandoned with their views; forget them, otherwise
            // the concurrency cap stays "full" forever and the next world never streams (seen when joining while the
            // menu backdrop was still loading).
            _runningJobs = 0;
            _desired.Clear();
            _views.Clear();
            _animals.Clear();
            _featureChunk.Clear();
            _pool.Clear();
            if (_root != null) Destroy(_root.gameObject);
            if (_poolRoot != null) Destroy(_poolRoot.gameObject);
            _farJob = null;
            if (_farMesh != null) { Destroy(_farMesh); _farMesh = null; }
            if (_riverMat != null) { Destroy(_riverMat); _riverMat = null; }
            if (_moistureMap != null) { Destroy(_moistureMap); _moistureMap = null; Shader.SetGlobalVector(MoistureParamsId, Vector4.zero); }
            if (_farMaterial != null) { Destroy(_farMaterial); _farMaterial = null; }
            _canopy?.Dispose(); _canopy = null;
            _gen = null;
            _ctx = null;
            _lastCenter = new ChunkCoord(int.MinValue, int.MinValue);
        }

        private void OnDestroy() => End();

        public bool IsReadyAt(Vector3 p)
        {
            if (_gen == null) return false;
            var c = ChunkCoord.FromWorld(p.x, p.z, _gen.Settings.ChunkSize);
            return _chunks.TryGetValue(c, out var v) && v.Built;
        }

        public bool TryGetView(ulong id, out FeatureView view) => _views.TryGetValue(id, out view);

        private void Update()
        {
            if (_gen == null) return;
            CompleteFarTerrain();
            Vector3 obs = _observer != null ? _observer.position : _ctx.SpawnPoint;
            float cs = _gen.Settings.ChunkSize;
            var center = ChunkCoord.FromWorld(obs.x, obs.z, cs);

            if (center != _lastCenter)
            {
                _lastCenter = center;
                RebuildDesired(center);
                UnloadFar(center);
            }

            ScheduleJobs();
            CompleteJobs();
            UpdateFeatures(center);
            UpdateAnimals();
            RebuildDirtyDecor();
            DrawDecor(obs);
            UpdateFarTrees(center);
            if (_canopy != null)
            {
                _canopy.Strength = GraphicsQuality.Preset >= GraphicsPreset.Medium ? 0.55f : 0f;
                _canopy.Tick(obs, CanopyTrees);
            }
        }

        public float CanopyCoverAt(Vector3 p) => _canopy != null ? _canopy.CoverAt(p) : -1f;

        /// <summary>Nearest standing (not depleted) tree feature in the built chunks (tests / benchmark).</summary>
        public bool NearestStandingTree(Vector3 p, out FeatureInstance tree) => NearestStanding(p, FeatureKind.Tree, out tree);

        /// <summary>Nearest non-depleted feature of a kind in the built chunks.</summary>
        public bool NearestStanding(Vector3 p, FeatureKind kind, out FeatureInstance tree)
        {
            tree = default; float best = float.MaxValue;
            foreach (var v in _chunks.Values)
            {
                if (!v.Built || v.Data == null || !v.FeaturesActive) continue;
                foreach (var f in v.Data.Features)
                {
                    if (f.Kind != kind) continue;
                    if (_ctx.WorldState.TryGet(f.Id, out var st) && st.Depleted) continue;
                    float d = (f.Position - p).sqrMagnitude;
                    if (d < best) { best = d; tree = f; }
                }
            }
            return best < float.MaxValue;
        }

        /// <summary>Standing trees (with crown radius) of the built chunks inside a rectangle, for the canopy field.</summary>
        private List<CanopyField.Tree> CanopyTrees(Vector2 min, Vector2 max)
        {
            var list = new List<CanopyField.Tree>(2048);
            foreach (var v in _chunks.Values)
            {
                if (!v.Built || v.Data == null) continue;
                foreach (var f in v.Data.Features)
                {
                    if (f.Kind != FeatureKind.Tree) continue;
                    if (f.Position.x < min.x - 8f || f.Position.x > max.x + 8f || f.Position.z < min.y - 8f || f.Position.z > max.y + 8f) continue;
                    if (_ctx.WorldState.TryGet(f.Id, out var st) && st.Depleted) continue;
                    float r = CrownRadius(f);
                    if (r > 0f) list.Add(new CanopyField.Tree { Pos = new Vector2(f.Position.x, f.Position.z), Radius = r });
                }
            }
            return list;
        }

        private float CrownRadius(in FeatureInstance f)
        {
            var entry = _ctx.Database.Visuals.Find(f.Kind, f.Species);
            if (entry == null || entry.Prefabs.Length == 0) return 0f;
            var prefab = entry.Prefabs[f.VariantSeed % entry.Prefabs.Length];
            if (!_crownRadius.TryGetValue(prefab, out float r))
            {
                var lg = prefab.GetComponent<LODGroup>();
                r = lg != null ? lg.size * 0.36f : 3f;
                _crownRadius[prefab] = r;
            }
            return r * f.Scale * entry.BaseScale;
        }

        private int Distance(ChunkCoord a, ChunkCoord b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Z - b.Z));

        private void RebuildDesired(ChunkCoord center)
        {
            _desired.Clear();
            for (int dz = -_terrainRadius; dz <= _terrainRadius; dz++)
            for (int dx = -_terrainRadius; dx <= _terrainRadius; dx++)
            {
                var c = new ChunkCoord(center.X + dx, center.Z + dz);
                if (_gen.IsChunkInWorld(c)) _desired.Add(c);
            }
            _desired.Sort((a, b) =>
            {
                int da = (a.X - center.X) * (a.X - center.X) + (a.Z - center.Z) * (a.Z - center.Z);
                int db = (b.X - center.X) * (b.X - center.X) + (b.Z - center.Z) * (b.Z - center.Z);
                return da.CompareTo(db);
            });
        }

        private readonly List<ChunkCoord> _toRemove = new List<ChunkCoord>();

        private void UnloadFar(ChunkCoord center)
        {
            _toRemove.Clear();
            foreach (var kv in _chunks)
                if (Distance(kv.Key, center) > _terrainRadius + 1 && kv.Value.Job == null) _toRemove.Add(kv.Key);
            foreach (var c in _toRemove)
            {
                DestroyChunk(_chunks[c], true);
                _chunks.Remove(c);
            }
        }

        private void ScheduleJobs()
        {
            foreach (var c in _desired)
            {
                if (_runningJobs >= _maxConcurrentJobs) return;
                if (_chunks.ContainsKey(c)) continue;
                var gen = _gen;
                var view = new ChunkView { Coord = c };
                view.Job = Task.Run(() =>
                {
                    var data = gen.GenerateChunk(c);
                    return (data, ChunkMeshBuilder.Build(data, 1, gen.SurfaceHeight));
                });
                _chunks[c] = view;
                _runningJobs++;
            }
        }

        private void CompleteJobs()
        {
            int built = 0;
            foreach (var c in _desired)
            {
                if (built >= _maxChunkBuildsPerFrame) break;
                if (!_chunks.TryGetValue(c, out var v) || v.Job == null || !v.Job.IsCompleted) continue;
                var job = v.Job;
                v.Job = null;
                _runningJobs--;
                if (job.IsFaulted) { Debug.LogException(job.Exception); continue; }
                float t0 = Time.realtimeSinceStartup;
                BuildChunk(v, job.Result.data, job.Result.mesh);
                LastBuildMs = (Time.realtimeSinceStartup - t0) * 1000f;
                built++;
            }
            // Jobs for chunks that left the desired set still complete; reclaim them here.
            if (_runningJobs > 0)
            {
                _toRemove.Clear();
                foreach (var kv in _chunks)
                    if (kv.Value.Job != null && kv.Value.Job.IsCompleted && !_desired.Contains(kv.Key)) _toRemove.Add(kv.Key);
                foreach (var c in _toRemove) { _chunks.Remove(c); _runningJobs--; }
            }
        }

        private void BuildChunk(ChunkView v, ChunkData data, MeshArrays arrays)
        {
            v.Data = data;
            var mesh = new Mesh { name = $"Terrain {v.Coord}", indexFormat = arrays.Vertices.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(arrays.Vertices);
            mesh.SetNormals(arrays.Normals);
            mesh.SetColors(arrays.Colors);
            mesh.SetUVs(0, arrays.Weights0);
            mesh.SetUVs(1, arrays.Weights1);
            mesh.SetIndices(arrays.Indices, MeshTopology.Triangles, 0);
            mesh.RecalculateBounds();
            v.Mesh = mesh;

            var go = new GameObject($"Chunk {v.Coord.X},{v.Coord.Z}");
            go.layer = gameObject.layer;
            go.transform.SetParent(_root, false);
            go.transform.position = data.Origin;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _ctx.Database.TerrainMaterial;
            mr.shadowCastingMode = ShadowCastingMode.On;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.isStatic = false;
            if (data.Water != null) BuildInlandWater(go.transform, data);
            v.Go = go;
            v.Bounds = new Bounds(data.Origin + mesh.bounds.center, mesh.bounds.size);
            v.Built = true;
            _canopy?.MarkAllDirty();

            _ctx.FeatureLookup.Prime(v.Coord, data.Features);
            BuildDecor(v);
        }

        /// <summary>River / lake surface above sea level (generator v3): quads over every grid cell that has water at
        /// three or more corners, at the local water level. Terrain occludes the margin, so banks follow the carved
        /// channel. Child of the chunk object, so it is released with it.</summary>
        private void BuildInlandWater(Transform parent, ChunkData c)
        {
            int res = c.Resolution;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var map = new Dictionary<int, int>();
            int Vert(int x, int z, float fallback)
            {
                int vi = c.VertexIndex(x, z);
                if (map.TryGetValue(vi, out int idx)) return idx;
                float w = c.Water[vi];
                if (float.IsNaN(w)) w = fallback;
                map[vi] = verts.Count;
                verts.Add(new Vector3(x * c.CellSize, w, z * c.CellSize));
                return verts.Count - 1;
            }
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                float a = c.Water[c.VertexIndex(x, z)], b = c.Water[c.VertexIndex(x + 1, z)];
                float d = c.Water[c.VertexIndex(x, z + 1)], e = c.Water[c.VertexIndex(x + 1, z + 1)];
                int n = 0; float sum = 0f;
                foreach (var w in new[] { a, b, d, e }) if (!float.IsNaN(w)) { n++; sum += w; }
                if (n < 3) continue;
                float avg = sum / n;
                int i00 = Vert(x, z, avg), i10 = Vert(x + 1, z, avg), i01 = Vert(x, z + 1, avg), i11 = Vert(x + 1, z + 1, avg);
                tris.Add(i00); tris.Add(i01); tris.Add(i11);
                tris.Add(i00); tris.Add(i11); tris.Add(i10);
            }
            if (tris.Count == 0) return;
            // Flow map (AF6): downhill direction of the water surface per vertex (rg) and speed from its slope (b);
            // lakes are flat and get speed ~0. Visual only: hydrology and gameplay water levels are untouched.
            var cols = new Color[verts.Count];
            foreach (var kv in map)
            {
                int vi = kv.Key, x = vi % (res + 1), z = vi / (res + 1);
                float W(int xx, int zz)
                {
                    xx = Mathf.Clamp(xx, 0, res); zz = Mathf.Clamp(zz, 0, res);
                    float w = c.Water[c.VertexIndex(xx, zz)];
                    return float.IsNaN(w) ? verts[kv.Value].y : w; // margin vertices have no water level of their own
                }
                float gx = (W(x + 1, z) - W(x - 1, z)) / (2f * c.CellSize), gz = (W(x, z + 1) - W(x, z - 1)) / (2f * c.CellSize);
                if (float.IsNaN(gx) || float.IsInfinity(gx)) gx = 0f;
                if (float.IsNaN(gz) || float.IsInfinity(gz)) gz = 0f;
                var dir = new Vector2(-gx, -gz);
                float slope = dir.magnitude;
                dir = slope > 1e-5f ? dir / slope : Vector2.zero;
                cols[kv.Value] = new Color(dir.x * 0.5f + 0.5f, dir.y * 0.5f + 0.5f, Mathf.Clamp01(slope * 25f), 1f);
            }
            var mesh = new Mesh { name = "InlandWater" };
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.SetColors(cols);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject("InlandWater");
            go.layer = 4; // Water
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = RiverMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private Material _riverMat;
        /// <summary>Freshwater variant of the water material: flow-mapped ripples, murkier green-brown body, thin
        /// broken foam instead of the ocean shore band, no swell.</summary>
        private Material RiverMaterial
        {
            get
            {
                if (_riverMat != null) return _riverMat;
                _riverMat = new Material(_ctx.Database.WaterMaterial) { name = "M_RiverRuntime" };
                _riverMat.SetFloat("_River", 1f);
                // Fundamental Realism (configuration B): clear shallow fresh water, visible bed, darker body, faint
                // local foam only (no milky tint, no white bank outline).
                _riverMat.SetFloat("_FoamDistance", 0.12f);
                _riverMat.SetColor("_FoamColor", new Color(0.8f, 0.83f, 0.82f, 0.6f));
                _riverMat.SetColor("_ScatterColor", new Color(0.035f, 0.07f, 0.05f));
                _riverMat.SetColor("_ShallowTint", new Color(0.34f, 0.4f, 0.3f));
                _riverMat.SetVector("_Absorption", new Vector4(0.42f, 0.24f, 0.22f, 0f));
                _riverMat.SetFloat("_Clarity", 0.85f);
                _riverMat.SetFloat("_DetailStrength", 0.6f);
                return _riverMat;
            }
        }

        // ------------------------------------------------------------------ features

        private void UpdateFeatures(ChunkCoord center)
        {
            int budget = _featureSpawnBudget;
            foreach (var c in _desired)
            {
                if (!_chunks.TryGetValue(c, out var v) || !v.Built) continue;
                bool want = Distance(c, center) <= _featureRadius;
                if (want && budget > 0) budget = SpawnFeatures(v, budget);
            }
            foreach (var v in _chunks.Values)
                if (v.FeaturesActive && Distance(v.Coord, center) > _featureRadius + 1) DespawnFeatures(v);
        }

        private int SpawnFeatures(ChunkView v, int budget)
        {
            v.FeaturesActive = true;
            var feats = v.Data.Features;
            while (v.NextFeature < feats.Length && budget > 0)
            {
                var f = feats[v.NextFeature++];
                if (f.IsDecor) continue;
                _featureChunk[f.Id] = v.Coord;
                var view = CreateView(f);
                if (view != null) v.Views.Add(view);
                budget--;
            }
            return budget;
        }

        private readonly List<FeatureView> _animals = new List<FeatureView>();

        private void UpdateAnimals()
        {
            float dt = Time.deltaTime;
            double t = _ctx.WorldTime;
            for (int i = _animals.Count - 1; i >= 0; i--)
            {
                var a = _animals[i];
                if (a == null || !a.gameObject.activeInHierarchy || a.Feature.Kind != FeatureKind.WildAnimal) { _animals.RemoveAt(i); continue; }
                a.TickAnimal(t, _gen, dt);
            }
        }

        private FeatureView CreateView(in FeatureInstance f)
        {
            var entry = _ctx.Database.Visuals.Find(f.Kind, f.Species);
            if (entry == null || entry.InstancedDecor || entry.Prefabs.Length == 0) return null;
            var def = _ctx.Database.Resources.For(f.Kind, f.Species);
            bool depleted = _ctx.WorldState.TryGet(f.Id, out var st) && st.Depleted;
            GameObject prefab;
            if (depleted)
            {
                if (entry.DepletedPrefab == null) return null;
                prefab = entry.DepletedPrefab;
            }
            else prefab = entry.Prefabs[f.VariantSeed % entry.Prefabs.Length];

            var view = Rent(prefab);
            view.Bind(f, def, depleted, entry.BaseScale);
            view.transform.SetParent(_root, true);
            _views[f.Id] = view;
            if (f.Kind == FeatureKind.WildAnimal && !depleted && !_animals.Contains(view)) _animals.Add(view);
            return view;
        }

        private void DespawnFeatures(ChunkView v)
        {
            foreach (var view in v.Views)
            {
                if (view == null) continue;
                if (_views.TryGetValue(view.Feature.Id, out var cur) && cur == view) _views.Remove(view.Feature.Id);
                Return(view);
            }
            v.Views.Clear();
            v.NextFeature = 0;
            v.FeaturesActive = false;
        }

        private FeatureView Rent(GameObject prefab)
        {
            if (_pool.TryGetValue(prefab, out var stack) && stack.Count > 0)
            {
                var pooled = stack.Pop();
                pooled.transform.SetParent(_root, false);
                pooled.gameObject.SetActive(true);
                return pooled;
            }
            var go = Instantiate(prefab, _root);
            var view = go.GetComponent<FeatureView>() ?? go.AddComponent<FeatureView>();
            view.SourcePrefab = prefab;
            return view;
        }

        private void Return(FeatureView view)
        {
            view.ResetVisual();
            view.gameObject.SetActive(false);
            view.transform.SetParent(_poolRoot, false);
            if (!_pool.TryGetValue(view.SourcePrefab, out var stack)) _pool[view.SourcePrefab] = stack = new Stack<FeatureView>();
            stack.Push(view);
        }

        /// <summary>Applies replicated node state to the visible world.</summary>
        private void OnNodeChanged(ulong id, NodeState? state)
        {
            if (!_featureChunk.TryGetValue(id, out var chunk) || !_chunks.TryGetValue(chunk, out var cv) || !cv.FeaturesActive) return;
            bool depleted = state.HasValue && state.Value.Depleted;
            _views.TryGetValue(id, out var view);

            if (view != null && depleted && !view.ShowingDepleted)
            {
                Vector3 obs = _observer != null ? _observer.position : view.transform.position + Vector3.back;
                var f = view.Feature;
                if (f.Kind == FeatureKind.Tree)
                {
                    _canopy?.MarkDirty(f.Position, CrownRadius(f) + 1f); // newly exposed ground gets its sky light back
                    _ctx.Audio?.Play(SfxId.TreeFall, f.Position);
                    // Keep the falling tree, spawn the stump immediately underneath.
                    _views.Remove(id);
                    cv.Views.Remove(view);
                    var stump = CreateView(f);
                    if (stump != null) cv.Views.Add(stump);
                    view.PlayFall(view.transform.position - obs, () => Return(view));
                }
                else if (view.Definition != null && view.Definition.Interaction == NodeInteraction.Pickup)
                {
                    _views.Remove(id);
                    cv.Views.Remove(view);
                    view.PlayCollect(obs + Vector3.up * 1.2f, () => Return(view));
                }
                else Replace(cv, view, f);
            }
            else if (view != null && !depleted && view.ShowingDepleted) Replace(cv, view, view.Feature);
            else if (view == null && !depleted)
            {
                // Regrown node that had no depleted visual: find its generated data and show it again.
                foreach (var f in cv.Data.Features)
                    if (f.Id == id) { var v = CreateView(f); if (v != null) cv.Views.Add(v); break; }
            }
            else if (view != null && !depleted && state.HasValue)
            {
                view.PlayHit(view.transform.position - (_observer != null ? _observer.position : Vector3.zero));
            }
        }

        private void Replace(ChunkView cv, FeatureView old, FeatureInstance f)
        {
            _views.Remove(f.Id);
            cv.Views.Remove(old);
            Return(old);
            var v = CreateView(f);
            if (v != null) cv.Views.Add(v);
        }

        // ------------------------------------------------------------------ decor (GPU instanced)

        private void BuildDecor(ChunkView v)
        {
            v.Decor.Clear();
            var blocked = BlockedCells(v);
            var groups = new Dictionary<GameObject, List<Matrix4x4>>();
            foreach (var f in v.Data.Features)
            {
                if (!f.IsDecor) continue;
                // The layered blade grass replaces the old card tufts (decor only: no gameplay or save effect).
                if (f.Kind == FeatureKind.Grass && GraphicsQuality.Current.GroundCoverSpacing > 0f && GrassMaterial != null) continue;
                if (blocked != null && blocked.Contains(CellKey(Mathf.FloorToInt(f.Position.x), Mathf.FloorToInt(f.Position.z)))) continue;
                var entry = _ctx.Database.Visuals.Find(f.Kind, f.Species);
                if (entry == null || entry.Prefabs.Length == 0) continue;
                var prefab = entry.Prefabs[f.VariantSeed % entry.Prefabs.Length];
                if (!groups.TryGetValue(prefab, out var list)) groups[prefab] = list = new List<Matrix4x4>();
                var (_, _, local) = DecorMesh(prefab);
                list.Add(Matrix4x4.TRS(f.Position, Quaternion.Euler(0, f.Yaw, 0), Vector3.one * f.Scale * entry.BaseScale) * local);
            }
            foreach (var kv in groups)
            {
                var (mesh, mats, _) = DecorMesh(kv.Key);
                if (mesh == null || mats == null) continue;
                var batch = new DecorBatch { Mesh = mesh, Materials = mats, Bounds = v.Bounds };
                for (int i = 0; i < kv.Value.Count; i += 1023)
                    batch.Arrays.Add(kv.Value.GetRange(i, Math.Min(1023, kv.Value.Count - i)).ToArray());
                v.Decor.Add(batch);
            }
            BuildGroundCover(v, blocked);
            DestroyScans(v);
            SpawnScanProps(v, blocked);
        }

        // ------------------------------------------------------------------ dense near-field ground cover (cosmetic)

        private const float CoverTile = 16f;
        private readonly HashSet<ChunkCoord> _decorDirty = new HashSet<ChunkCoord>();
        private readonly List<ChunkCoord> _dirtyScratch = new List<ChunkCoord>();
        private MaterialPropertyBlock _coverProps;

        private static long CellKey(int x, int z) => ((long)x << 32) ^ (uint)z;

        /// <summary>1 m cells covered by placed buildables (plus a small margin) inside this chunk: no grass grows
        /// through floors, machines or walls. Null when nothing is built nearby.</summary>
        private HashSet<long> BlockedCells(ChunkView v)
        {
            var f = _ctx.Factory;
            if (f == null || f.Entities.Count == 0) return null;
            float cs = _gen.Settings.ChunkSize;
            float x0 = v.Data.Origin.x - 2f, z0 = v.Data.Origin.z - 2f, x1 = x0 + cs + 4f, z1 = z0 + cs + 4f;
            HashSet<long> set = null;
            foreach (var e in f.Entities.Values)
            {
                if (e.Def == null) continue;
                var size = FromNothing.Simulation.BuildGrid.RotatedSize(e.Def.Size, e.Rotation);
                int ex0 = e.Origin.x - 1, ez0 = e.Origin.z - 1, ex1 = e.Origin.x + Mathf.Max(1, size.x), ez1 = e.Origin.z + Mathf.Max(1, size.z);
                if (ex1 < x0 || ex0 > x1 || ez1 < z0 || ez0 > z1) continue;
                set ??= new HashSet<long>();
                for (int z = ez0; z <= ez1; z++)
                for (int x = ex0; x <= ex1; x++) set.Add(CellKey(x, z));
            }
            return set;
        }

        private void OnEntityChanged(FromNothing.Simulation.Entity e)
        {
            if (_gen == null || e?.Def == null) return;
            float cs = _gen.Settings.ChunkSize;
            var size = FromNothing.Simulation.BuildGrid.RotatedSize(e.Def.Size, e.Rotation);
            var a = ChunkCoord.FromWorld(e.Origin.x - 2, e.Origin.z - 2, cs);
            var b = ChunkCoord.FromWorld(e.Origin.x + size.x + 2, e.Origin.z + size.z + 2, cs);
            for (int z = a.Z; z <= b.Z; z++)
            for (int x = a.X; x <= b.X; x++) _decorDirty.Add(new ChunkCoord(x, z));
        }

        private void OnQualityChanged()
        {
            _decorDistance = GraphicsQuality.Current.DecorDistance;
            foreach (var c in _chunks.Keys) _decorDirty.Add(c);
        }

        /// <summary>Rebuilds decor of chunks touched by building changes or new quality settings (nearest first,
        /// one per frame).</summary>
        private void RebuildDirtyDecor()
        {
            if (_decorDirty.Count == 0) return;
            _dirtyScratch.Clear();
            _dirtyScratch.AddRange(_decorDirty);
            var center = _lastCenter;
            _dirtyScratch.Sort((p, q) => Distance(p, center).CompareTo(Distance(q, center)));
            var c = _dirtyScratch[0];
            _decorDirty.Remove(c);
            if (_chunks.TryGetValue(c, out var v) && v.Built && v.Data != null) BuildDecor(v);
        }

        /// <summary>Layered ground cover (VEGETATION_ARCHITECTURE.md): blade-geometry grass in four height classes
        /// (short sward incl. 3-8 cm micro blades, medium, tall clusters, reeds), plus pebbles and twigs. Density comes
        /// from the chunk's biome, woodland, moisture, slope and water fields and from the shared ground-cover field
        /// (FN_GroundCover.hlsl), so bare soil in the terrain shader and gaps in the grass coincide. Skips water, steep
        /// ground and building footprints. No GameObjects or colliders: GPU instancing in 32 m tiles with a far LOD.</summary>
        private void BuildGroundCover(ChunkView v, HashSet<long> blocked)
        {
            float spacing = GraphicsQuality.Current.GroundCoverSpacing;
            if (spacing <= 0f || GrassMaterial == null) return;
            var d = v.Data;
            int res = d.Resolution;
            float cell = d.CellSize, size = res * cell;
            int tiles = Mathf.Max(1, Mathf.RoundToInt(size / CoverTile));
            float tileSize = size / tiles;
            int per = Mathf.Max(1, Mathf.FloorToInt(tileSize / spacing));
            float step = tileSize / per;
            ulong seed = _gen.Settings.Seed;
            var lists = new List<Matrix4x4>[GroundCoverMeshes.KindCount];
            for (int k = 0; k < lists.Length; k++) lists[k] = new List<Matrix4x4>();
            var pebbles = new List<Matrix4x4>(); var twigs = new List<Matrix4x4>();
            var flowerE = _ctx.Database.Visuals.Find(FeatureKind.Flower, -1);
            var flowers = new Dictionary<GameObject, List<Matrix4x4>>();
            // AF6 forest understory: saplings (young-variant LOD1 meshes), herbs (bush meshes), ferns, mushrooms.
            var under = new Dictionary<(Mesh, Material[]), (List<Matrix4x4> list, bool detail)>();
            var bushE = _ctx.Database.Visuals.Find(FeatureKind.Bush, -1);
            // SC7 fix: the gatherable Fibrous Plant model is never reused as non-interactive understory decoration.
            FeatureVisualCatalog.Entry fernE = null;
            var saplingPrefabs = SaplingPrefabs();
            for (int ty = 0; ty < tiles; ty++)
            for (int tx = 0; tx < tiles; tx++)
            {
                foreach (var l in lists) l.Clear();
                pebbles.Clear(); twigs.Clear(); flowers.Clear(); under.Clear();
                float minY = float.MaxValue, maxY = float.MinValue;
                for (int j = 0; j < per; j++)
                for (int i = 0; i < per; i++)
                {
                    float lx = tx * tileSize + (i + 0.5f) * step, lz = ty * tileSize + (j + 0.5f) * step;
                    float wx0 = d.Origin.x + lx, wz0 = d.Origin.z + lz;
                    ulong h = FromNothing.Core.StableHash.Combine(seed, 0xC0FE12UL, (ulong)(long)Mathf.FloorToInt(wx0 * 4f), (ulong)(long)Mathf.FloorToInt(wz0 * 4f));
                    float u0 = (h & 0xFFFF) / 65535f, u1 = ((h >> 16) & 0xFFFF) / 65535f, u2 = ((h >> 32) & 0xFFFF) / 65535f, u3 = ((h >> 48) & 0xFFFF) / 65535f;
                    lx = Mathf.Clamp(lx + (u0 - 0.5f) * step * 0.95f, 0f, size - 0.01f);
                    lz = Mathf.Clamp(lz + (u1 - 0.5f) * step * 0.95f, 0f, size - 0.01f);
                    float fx = lx / cell, fz = lz / cell;
                    int ix = Mathf.Min(res - 1, (int)fx), iz = Mathf.Min(res - 1, (int)fz);
                    float ax = fx - ix, az = fz - iz;
                    int i00 = d.VertexIndex(ix, iz), i10 = d.VertexIndex(ix + 1, iz), i01 = d.VertexIndex(ix, iz + 1), i11 = d.VertexIndex(ix + 1, iz + 1);
                    float h00 = d.Heights[i00], h10 = d.Heights[i10], h01 = d.Heights[i01], h11 = d.Heights[i11];
                    // Exact height on the mesh triangle (diagonal 00-11 as in ChunkMeshBuilder) so roots never float.
                    float y = ax >= az ? h00 + (h10 - h00) * ax + (h11 - h10) * az : h00 + (h01 - h00) * az + (h11 - h01) * ax;
                    float slope = Mathf.Max(Mathf.Abs(h10 - h00), Mathf.Abs(h01 - h00), Mathf.Abs(h11 - h10)) / cell;
                    if (slope > 0.8f || y < 0.3f) continue;
                    float waterAbove = float.NaN;
                    if (d.Water != null)
                    {
                        float wl = d.Water[i00];
                        if (!float.IsNaN(wl)) { if (y < wl + 0.15f) continue; waterAbove = y - wl; }
                    }
                    int near = ax < 0.5f ? (az < 0.5f ? i00 : i01) : (az < 0.5f ? i10 : i11);
                    var biome = d.Biomes[near];
                    float forest = d.Forest != null ? d.Forest[near] : 0f;
                    float moist = d.Moisture != null ? d.Moisture[near] : 0.5f;
                    float wx = d.Origin.x + lx, wz = d.Origin.z + lz;
                    if (blocked != null && blocked.Contains(CellKey(Mathf.FloorToInt(wx), Mathf.FloorToInt(wz)))) continue;
                    float cover = GroundCoverField.Cover(wx, wz);
                    float steep = Mathf.Clamp01(1.2f - slope * 1.4f);
                    // Probabilities per class.
                    float pShort = 0, pMed = 0, pTall = 0, pReed = 0, pPebble = 0, pTwig = 0;
                    float tallPatch = GroundCoverField.Noise(wx / 13f + 71.3f, wz / 13f + 9.2f);
                    switch (biome)
                    {
                        case Biome.Grassland:
                            pShort = 0.72f + 0.28f * cover; pMed = 0.12f + 0.4f * cover * moist;
                            pTall = tallPatch > 0.62f ? (tallPatch - 0.62f) * 2.6f * (0.4f + moist) : 0f;
                            pPebble = 0.02f; break;
                        case Biome.Riverbank: case Biome.Wetland:
                            pShort = 0.5f; pMed = 0.6f; pTall = 0.25f;
                            pReed = !float.IsNaN(waterAbove) && waterAbove < 1.3f ? 0.75f : (biome == Biome.Wetland ? 0.2f : 0f);
                            pPebble = 0.04f; break;
                        case Biome.Forest:
                            float open = 1f - forest;
                            pShort = 0.18f + 0.5f * open * cover; pMed = 0.08f + 0.3f * open * cover; pTall = open > 0.5f && tallPatch > 0.7f ? 0.3f : 0f;
                            pTwig = 0.05f + forest * 0.07f; pPebble = 0.015f; break;
                        case Biome.Highland:
                            pShort = 0.35f + 0.35f * cover; pMed = 0.12f; pTall = tallPatch > 0.75f ? 0.25f : 0f; pPebble = 0.08f; break;
                        case Biome.Beach:
                            pTall = d.Heights[near] > 2.5f && tallPatch > 0.55f ? 0.18f : 0f; pPebble = 0.02f; break;
                        case Biome.RockyShore: case Biome.Mountain:
                            pShort = biome == Biome.Mountain && y < 150f ? 0.15f * cover : 0f; pPebble = 0.12f; break;
                    }
                    pShort *= steep; pMed *= steep; pTall *= steep;
                    var rot = Quaternion.Euler(0, u0 * 360f, 0);
                    var pos = new Vector3(wx, y - 0.01f, wz);
                    float roll = u2;
                    if (pReed > 0 && roll < pReed) { lists[(int)GroundCoverMeshes.Kind.Reed].Add(Matrix4x4.TRS(pos, rot, Vector3.one * Mathf.Lerp(0.8f, 1.2f, u3))); }
                    else if (pTall > 0 && roll < pTall) { lists[(int)GroundCoverMeshes.Kind.Tall].Add(Matrix4x4.TRS(pos, rot, Vector3.one * Mathf.Lerp(0.75f, 1.25f, u3))); }
                    else if (roll < pTall + pMed) { lists[(int)GroundCoverMeshes.Kind.Medium].Add(Matrix4x4.TRS(pos, rot, new Vector3(1, Mathf.Lerp(0.7f, 1.3f, u3), 1))); }
                    else if (roll < pTall + pMed + pShort) { lists[(int)GroundCoverMeshes.Kind.Short].Add(Matrix4x4.TRS(pos, rot, new Vector3(1, Mathf.Lerp(0.6f, 1.25f, u3) * (0.6f + 0.4f * moist), 1))); }
                    else continue;
                    minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
                    // Sparse extras on top of the grass instance (independent rolls from the same hash).
                    float e = ((h >> 8) & 0xFFFF) / 65535f;
                    if (e < pPebble) pebbles.Add(Matrix4x4.TRS(pos + new Vector3(0.2f, 0f, -0.1f), Quaternion.Euler(0, u3 * 360f, (u1 - 0.5f) * 20f), Vector3.one * Mathf.Lerp(0.6f, 1.8f, u0)));
                    else if (e < pPebble + pTwig) twigs.Add(Matrix4x4.TRS(pos + new Vector3(-0.15f, 0f, 0.2f), Quaternion.Euler(0, u1 * 360f, 0), Vector3.one * Mathf.Lerp(0.6f, 1.4f, u2)));
                    if (biome == Biome.Forest && forest > 0.3f)
                    {
                        float e2 = ((h >> 24) & 0xFFFF) / 65535f;
                        float shade = forest, damp = Mathf.Lerp(0.5f, 1.2f, moist);
                        // (rolled only on cells that also grow grass, ~1 in 3 in woodland, hence the higher rates)
                        float pSap = 0.006f * shade, pHerb = 0.06f * shade * damp, pFern = 0.06f * shade * damp, pMush = 0.035f * shade * damp;
                        if (e2 < pSap && saplingPrefabs.Count > 0)
                            AddUnder(under, LodMesh(saplingPrefabs[(int)(h >> 44) % saplingPrefabs.Count]), pos, Quaternion.Euler(0, u2 * 360f, 0), Mathf.Lerp(0.38f, 0.62f, u3), false);
                        else if (e2 < pSap + pHerb && bushE != null && bushE.Prefabs.Length > 0)
                            AddUnder(under, DecorMesh(bushE.Prefabs[(int)(h >> 44) % bushE.Prefabs.Length]), pos, Quaternion.Euler(0, u2 * 360f, 0), Mathf.Lerp(0.3f, 0.55f, u3), true);
                        else if (e2 < pSap + pHerb + pFern && fernE != null && fernE.Prefabs.Length > 0)
                            AddUnder(under, DecorMesh(fernE.Prefabs[(int)(h >> 44) % fernE.Prefabs.Length]), pos, Quaternion.Euler(0, u2 * 360f, 0), Mathf.Lerp(0.55f, 0.85f, u3), true);
                        else if (e2 < pSap + pHerb + pFern + pMush && GroundCoverMeshes.MushroomMaterials != null)
                        {
                            // small clusters of 1-3
                            int count = 1 + (int)((h >> 50) % 3);
                            for (int q = 0; q < count; q++)
                                AddUnder(under, (GroundCoverMeshes.Mushroom, GroundCoverMeshes.MushroomMaterials, Matrix4x4.identity),
                                         pos + new Vector3((q - 1) * 0.07f, 0, ((q * 7) % 3 - 1) * 0.06f), Quaternion.Euler((u0 - 0.5f) * 14f, u1 * 360f, 0), Mathf.Lerp(0.7f, 1.4f, (u3 + q * 0.37f) % 1f), true);
                        }
                    }
                    if (flowerE != null && flowerE.Prefabs.Length > 0 && biome == Biome.Grassland && cover > 0.6f
                        && GroundCoverField.Noise(wx / 37f + 5.1f, wz / 37f + 2.9f) > 0.6f && e > 0.93f)
                    {
                        var fp = flowerE.Prefabs[(int)(h >> 40) % flowerE.Prefabs.Length];
                        if (!flowers.TryGetValue(fp, out var fl)) flowers[fp] = fl = new List<Matrix4x4>();
                        var (_, _, local) = DecorMesh(fp);
                        fl.Add(Matrix4x4.TRS(pos, rot, Vector3.one * Mathf.Lerp(0.7f, 1.0f, u3)) * local);
                    }
                }
                if (minY > maxY) continue;
                var tb = new Bounds(new Vector3(d.Origin.x + (tx + 0.5f) * tileSize, (minY + maxY) * 0.5f + 0.5f, d.Origin.z + (ty + 0.5f) * tileSize),
                                    new Vector3(tileSize + 2f, maxY - minY + 3f, tileSize + 2f));
                for (int k = 0; k < lists.Length; k++)
                {
                    if (lists[k].Count == 0) continue;
                    var batch = new DecorBatch { Mesh = GroundCoverMeshes.Get((GroundCoverMeshes.Kind)k, false), FarMesh = GroundCoverMeshes.Get((GroundCoverMeshes.Kind)k, true),
                                                 Materials = new[] { GrassMaterial }, Near = true, Bounds = tb, Grass = true };
                    AddArrays(batch, lists[k]);
                    v.Decor.Add(batch);
                }
                AddExtra(v, tb, pebbles, GroundCoverMeshes.Pebble, PebbleMaterial);
                AddExtra(v, tb, twigs, GroundCoverMeshes.Twig, TwigMaterial);
                foreach (var kv in under)
                {
                    var (mesh, mats) = kv.Key;
                    if (mesh == null || mats == null || kv.Value.list.Count == 0) continue;
                    var batch = new DecorBatch { Mesh = mesh, Materials = mats, Near = true, Detail = kv.Value.detail, Bounds = tb };
                    AddArrays(batch, kv.Value.list);
                    v.Decor.Add(batch);
                }
                foreach (var kv in flowers)
                {
                    var (mesh, mats, _) = DecorMesh(kv.Key);
                    if (mesh == null || mats == null) continue;
                    var batch = new DecorBatch { Mesh = mesh, Materials = mats, Near = true, Bounds = tb };
                    AddArrays(batch, kv.Value);
                    v.Decor.Add(batch);
                }
            }
        }

        private static void AddUnder(Dictionary<(Mesh, Material[]), (List<Matrix4x4> list, bool detail)> under,
            (Mesh mesh, Material[] mats, Matrix4x4 local) m, Vector3 pos, Quaternion rot, float scale, bool detail)
        {
            if (m.mesh == null || m.mats == null) return;
            var key = (m.mesh, m.mats);
            if (!under.TryGetValue(key, out var e)) under[key] = e = (new List<Matrix4x4>(), detail);
            e.list.Add(Matrix4x4.TRS(pos, rot, Vector3.one * scale) * m.local);
        }

        private List<GameObject> _saplings;
        /// <summary>Young-tree variants (index 6) of the woodland species, used as cosmetic saplings.</summary>
        private List<GameObject> SaplingPrefabs()
        {
            if (_saplings != null) return _saplings;
            _saplings = new List<GameObject>();
            foreach (var sp in new[] { TreeSpecies.Common, TreeSpecies.Birch, TreeSpecies.Pine })
            {
                var e = _ctx.Database.Visuals.Find(FeatureKind.Tree, (int)sp);
                if (e != null && e.Prefabs.Length > 6) _saplings.Add(e.Prefabs[6]);
            }
            return _saplings;
        }

        private readonly Dictionary<GameObject, (Mesh, Material[], Matrix4x4)> _lodCache = new Dictionary<GameObject, (Mesh, Material[], Matrix4x4)>();
        private (Mesh, Material[], Matrix4x4) LodMesh(GameObject prefab)
        {
            if (_lodCache.TryGetValue(prefab, out var c)) return c;
            var t = prefab.transform.Find("ModelLOD1") ?? prefab.transform.Find("Model");
            var r = t != null && t.TryGetComponent<MeshFilter>(out var mf) && t.TryGetComponent<MeshRenderer>(out var mr)
                ? (mf.sharedMesh, mr.sharedMaterials, prefab.transform.worldToLocalMatrix * t.localToWorldMatrix)
                : ((Mesh)null, (Material[])null, Matrix4x4.identity);
            _lodCache[prefab] = r;
            return r;
        }

        private static void AddArrays(DecorBatch batch, List<Matrix4x4> list)
        {
            for (int k = 0; k < list.Count; k += 1023)
                batch.Arrays.Add(list.GetRange(k, Math.Min(1023, list.Count - k)).ToArray());
        }

        private void AddExtra(ChunkView v, Bounds tb, List<Matrix4x4> list, Mesh mesh, Material mat)
        {
            if (list.Count == 0 || mat == null) return;
            var batch = new DecorBatch { Mesh = mesh, Materials = new[] { mat }, Near = true, Detail = true, Bounds = tb };
            AddArrays(batch, list);
            v.Decor.Add(batch);
        }

        private Material _grassMat, _pebbleMat, _twigMat;
        // Fundamental Realism: photographic clump cards (M_GrassCards, FromNothing/Foliage) when present; blade grass otherwise.
        private Material GrassMaterial
        {
            get
            {
                if (_grassMat != null) return _grassMat;
                _grassMat = GroundCoverMeshes.PhotoCards ? Resources.Load<Material>("FN/M_GrassCards") : null;
                if (_grassMat == null) { GroundCoverMeshes.PhotoCards = false; _grassMat = Resources.Load<Material>("FN/M_GrassBlades"); }
                return _grassMat;
            }
        }
        private Material PebbleMaterial => _pebbleMat != null ? _pebbleMat : (_pebbleMat = FirstMaterial(FeatureKind.LooseStone));
        private Material TwigMaterial => _twigMat != null ? _twigMat : (_twigMat = FirstMaterial(FeatureKind.LooseStick));

        private Material FirstMaterial(FeatureKind kind)
        {
            var e = _ctx.Database.Visuals.Find(kind, -1);
            if (e == null || e.Prefabs.Length == 0) return null;
            var (_, mats, _) = DecorMesh(e.Prefabs[0]);
            return mats != null && mats.Length > 0 ? mats[0] : null;
        }

        /// <summary>Test hook: grass instances whose root lies inside any built entity's footprint.</summary>
        public int CountCoverInsideEntities(out int entities)
        {
            entities = 0; int n = 0;
            var f = _ctx?.Factory;
            if (f == null) return 0;
            var cells = new HashSet<long>();
            foreach (var e in f.Entities.Values)
            {
                if (e.Def == null) continue;
                entities++;
                var size = FromNothing.Simulation.BuildGrid.RotatedSize(e.Def.Size, e.Rotation);
                for (int z = 0; z < Mathf.Max(1, size.z); z++)
                for (int x = 0; x < Mathf.Max(1, size.x); x++) cells.Add(CellKey(e.Origin.x + x, e.Origin.z + z));
            }
            foreach (var v in _chunks.Values)
            foreach (var b in v.Decor)
            {
                if (!b.Near) continue;
                foreach (var arr in b.Arrays)
                foreach (var m in arr)
                    if (cells.Contains(CellKey(Mathf.FloorToInt(m.m03), Mathf.FloorToInt(m.m23)))) n++;
            }
            return n;
        }

        /// <summary>Test hook: grass-blade instances within a radius (xz) of a point.</summary>
        public int CountCoverNear(Vector3 p, float radius)
        {
            int n = 0; float r2 = radius * radius;
            foreach (var v in _chunks.Values)
            foreach (var b in v.Decor)
            {
                if (!b.Grass) continue;
                foreach (var arr in b.Arrays)
                foreach (var m in arr)
                {
                    float dx = m.m03 - p.x, dz = m.m23 - p.z;
                    if (dx * dx + dz * dz <= r2) n++;
                }
            }
            return n;
        }

        // ------------------------------------------------------------------ distant tree impostors (cosmetic)

        private sealed class FarTreeChunk { public readonly List<(Mesh mesh, Material[] mats, Matrix4x4[] arr)> Batches = new List<(Mesh, Material[], Matrix4x4[])>(); public Bounds Bounds; }
        private readonly Dictionary<ChunkCoord, FarTreeChunk> _farTrees = new Dictionary<ChunkCoord, FarTreeChunk>();
        private readonly HashSet<ChunkCoord> _farPending = new HashSet<ChunkCoord>();
        private readonly System.Collections.Concurrent.ConcurrentQueue<(ChunkCoord c, FeatureInstance[] f, int gen)> _farDone = new System.Collections.Concurrent.ConcurrentQueue<(ChunkCoord, FeatureInstance[], int)>();
        private readonly Dictionary<GameObject, (Mesh mesh, Material[] mats, Matrix4x4 local)> _farMeshCache = new Dictionary<GameObject, (Mesh, Material[], Matrix4x4)>();
        private int _farGen, _farRunning;
        private readonly List<ChunkCoord> _farScratch = new List<ChunkCoord>();

        public int FarTreeInstanceCount { get { int n = 0; foreach (var c in _farTrees.Values) foreach (var b in c.Batches) n += b.arr.Length; return n; } }

        private (Mesh, Material[], Matrix4x4) FarMesh(GameObject prefab)
        {
            if (_farMeshCache.TryGetValue(prefab, out var c)) return c;
            var far = prefab.transform.Find("ModelFar");
            var r = far != null && far.TryGetComponent<MeshFilter>(out var mf) && far.TryGetComponent<MeshRenderer>(out var mr)
                ? (mf.sharedMesh, mr.sharedMaterials, prefab.transform.worldToLocalMatrix * far.localToWorldMatrix)
                : ((Mesh)null, (Material[])null, Matrix4x4.identity);
            _farMeshCache[prefab] = r;
            return r;
        }

        /// <summary>Deterministic distant forest: the generator's own tree features (same positions, species and
        /// variants as the real trees) drawn as ~40-triangle impostor meshes, instanced per 128 m chunk, only where real
        /// tree GameObjects are not streamed. Chopped trees (world state) are skipped. Generation runs on worker threads.</summary>
        private void UpdateFarTrees(ChunkCoord center)
        {
            int radius = GraphicsQuality.Current.FarTreeChunks;
            if (radius <= _featureRadius) { _farTrees.Clear(); return; }
            // integrate finished jobs (one per frame)
            if (_farDone.TryDequeue(out var done))
            {
                _farRunning--;
                _farPending.Remove(done.c);
                if (done.gen == _farGen && Distance(done.c, center) <= radius + 1) _farTrees[done.c] = BuildFarChunk(done.c, done.f);
            }
            // drop far-away chunks
            _farScratch.Clear();
            foreach (var c in _farTrees.Keys) if (Distance(c, center) > radius + 1) _farScratch.Add(c);
            foreach (var c in _farScratch) _farTrees.Remove(c);
            // schedule missing chunks, nearest first, max 2 concurrent jobs
            if (_farRunning < 2)
            {
                ChunkCoord best = default; int bestD = int.MaxValue;
                for (int dz = -radius; dz <= radius; dz++)
                for (int dx = -radius; dx <= radius; dx++)
                {
                    var c = new ChunkCoord(center.X + dx, center.Z + dz);
                    int dd = Math.Max(Math.Abs(dx), Math.Abs(dz));
                    if (dd <= _featureRadius || dd >= bestD || _farTrees.ContainsKey(c) || _farPending.Contains(c) || !_gen.IsChunkInWorld(c)) continue;
                    best = c; bestD = dd;
                }
                if (bestD != int.MaxValue)
                {
                    _farPending.Add(best); _farRunning++;
                    var gen = _gen; int token = _farGen; var c2 = best;
                    Task.Run(() =>
                    {
                        FeatureInstance[] f;
                        try { f = gen.GenerateFeatures(c2, FeatureKind.Tree); } catch { f = Array.Empty<FeatureInstance>(); }
                        _farDone.Enqueue((c2, f, token));
                    });
                }
            }
            // draw
            foreach (var kv in _farTrees)
            {
                int dd = Distance(kv.Key, center);
                if (dd <= _featureRadius) continue;
                if (_chunks.TryGetValue(kv.Key, out var cv) && cv.FeaturesActive) continue; // real trees present
                foreach (var b in kv.Value.Batches)
                    for (int sub = 0; sub < b.mesh.subMeshCount && sub < b.mats.Length; sub++)
                    {
                        if (b.mats[sub] == null) continue;
                        var rp = new RenderParams(b.mats[sub]) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, worldBounds = kv.Value.Bounds, layer = gameObject.layer };
                        for (int i = 0; i < b.arr.Length; i += 1023)
                            Graphics.RenderMeshInstanced(rp, b.mesh, sub, b.arr, Math.Min(1023, b.arr.Length - i), i);
                    }
            }
        }

        private FarTreeChunk BuildFarChunk(ChunkCoord c, FeatureInstance[] features)
        {
            var chunk = new FarTreeChunk();
            var groups = new Dictionary<Mesh, (Material[] mats, List<Matrix4x4> list)>();
            float minY = float.MaxValue, maxY = float.MinValue;
            foreach (var f in features)
            {
                if (f.Kind != FeatureKind.Tree) continue;
                // Every tree: the distant representation is the tree's own impostor (2 triangles, Fundamental Realism).
                if (_ctx.WorldState.TryGet(f.Id, out var st) && st.Depleted) continue;
                var entry = _ctx.Database.Visuals.Find(f.Kind, f.Species);
                if (entry == null || entry.Prefabs.Length == 0) continue;
                var (mesh, mats, local) = FarMesh(entry.Prefabs[f.VariantSeed % entry.Prefabs.Length]);
                if (mesh == null) continue;
                if (!groups.TryGetValue(mesh, out var g)) groups[mesh] = g = (mats, new List<Matrix4x4>());
                g.list.Add(Matrix4x4.TRS(f.Position, Quaternion.Euler(0, f.Yaw, 0), Vector3.one * f.Scale * entry.BaseScale) * local);
                minY = Mathf.Min(minY, f.Position.y); maxY = Mathf.Max(maxY, f.Position.y);
            }
            float cs = _gen.Settings.ChunkSize;
            if (minY > maxY) { minY = 0; maxY = 0; }
            chunk.Bounds = new Bounds(new Vector3((c.X + 0.5f) * cs, (minY + maxY) * 0.5f + 10f, (c.Z + 0.5f) * cs), new Vector3(cs + 20f, maxY - minY + 40f, cs + 20f));
            foreach (var kv in groups) chunk.Batches.Add((kv.Key, kv.Value.mats, kv.Value.list.ToArray()));
            return chunk;
        }

        // ------------------------------------------------------------------ photogrammetry props (cosmetic)

        private ScanPropCatalog _scanCatalog;
        private bool _scanLoaded;
        private Dictionary<ScanPropCatalog.Category, List<(ScanPropCatalog.Entry e, float height)>> _scanByCat;

        private void DestroyScans(ChunkView v)
        {
            foreach (var go in v.Scans) if (go != null) Destroy(go);
            v.Scans.Clear();
        }

        private bool LoadScans()
        {
            if (!_scanLoaded)
            {
                _scanLoaded = true;
                _scanCatalog = Resources.Load<ScanPropCatalog>("FN/ScanPropCatalog");
                if (_scanCatalog != null)
                {
                    _scanByCat = new Dictionary<ScanPropCatalog.Category, List<(ScanPropCatalog.Entry, float)>>();
                    foreach (var e in _scanCatalog.Entries)
                    {
                        if (e?.Prefab == null) continue;
                        float h = 0.3f;
                        var r = e.Prefab.GetComponentInChildren<Renderer>();
                        if (r != null) h = r.bounds.size.y;
                        if (!_scanByCat.TryGetValue(e.Category, out var l)) _scanByCat[e.Category] = l = new List<(ScanPropCatalog.Entry, float)>();
                        l.Add((e, h));
                    }
                }
            }
            return _scanCatalog != null && _scanByCat != null && _scanByCat.Count > 0;
        }

        /// <summary>Deterministic, ecology-driven placement of CC0 scan props: moss rocks, stumps, fallen trunks,
        /// branches and roots in woodland; boulders and rock fragments on highland, rocky shores and open ground;
        /// pebbles on beaches and banks. Keeps 2.5 m away from generated resources and trees (never on gameplay
        /// positions) and out of building footprints. Large props get box colliders; nothing is networked or saved.</summary>
        private void SpawnScanProps(ChunkView v, HashSet<long> blocked)
        {
            if (!GraphicsQuality.Current.ScanProps || !LoadScans()) return;
            var d = v.Data;
            int res = d.Resolution;
            float cell = d.CellSize, size = res * cell;
            var reserved = new HashSet<long>();
            foreach (var f in d.Features)
            {
                if (f.IsDecor) continue; // grass/flower decor is not a gameplay position
                int fx = Mathf.FloorToInt(f.Position.x / 2f), fz = Mathf.FloorToInt(f.Position.z / 2f);
                for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++) reserved.Add(CellKey(fx + dx, fz + dz));
            }
            const float step = 6f;
            int n = Mathf.FloorToInt(size / step);
            ulong seed = _gen.Settings.Seed;
            var cats = new List<(ScanPropCatalog.Category c, float p)>(6);
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                float lx = (i + 0.5f) * step, lz = (j + 0.5f) * step;
                ulong h = FromNothing.Core.StableHash.Combine(seed, 0x5CA9EUL, (ulong)(long)Mathf.FloorToInt(d.Origin.x + lx), (ulong)(long)Mathf.FloorToInt(d.Origin.z + lz));
                float u0 = (h & 0xFFFF) / 65535f, u1 = ((h >> 16) & 0xFFFF) / 65535f, u2 = ((h >> 32) & 0xFFFF) / 65535f, u3 = ((h >> 48) & 0xFFFF) / 65535f;
                lx = Mathf.Clamp(lx + (u0 - 0.5f) * step * 0.9f, 0f, size - 0.01f);
                lz = Mathf.Clamp(lz + (u1 - 0.5f) * step * 0.9f, 0f, size - 0.01f);
                float fx = lx / cell, fz = lz / cell;
                int ix = Mathf.Min(res - 1, (int)fx), iz = Mathf.Min(res - 1, (int)fz);
                float ax = fx - ix, az = fz - iz;
                int i00 = d.VertexIndex(ix, iz), i10 = d.VertexIndex(ix + 1, iz), i01 = d.VertexIndex(ix, iz + 1), i11 = d.VertexIndex(ix + 1, iz + 1);
                float h00 = d.Heights[i00], h10 = d.Heights[i10], h01 = d.Heights[i01], h11 = d.Heights[i11];
                float y = ax >= az ? h00 + (h10 - h00) * ax + (h11 - h10) * az : h00 + (h01 - h00) * az + (h11 - h01) * ax;
                float slope = Mathf.Max(Mathf.Abs(h10 - h00), Mathf.Abs(h01 - h00), Mathf.Abs(h11 - h10)) / cell;
                if (y < 0.15f) continue;
                if (d.Water != null) { float wl = d.Water[i00]; if (!float.IsNaN(wl) && y < wl + 0.1f) continue; }
                int near = ax < 0.5f ? (az < 0.5f ? i00 : i01) : (az < 0.5f ? i10 : i11);
                var biome = d.Biomes[near];
                float forest = d.Forest != null ? d.Forest[near] : 0f;
                float scanMoist = d.Moisture != null ? Mathf.Clamp01(d.Moisture[near]) : 0.5f;
                cats.Clear();
                switch (biome)
                {
                    case Biome.Forest:
                        if (forest > 0.4f)
                        {
                            cats.Add((ScanPropCatalog.Category.MossRock, 0.03f)); cats.Add((ScanPropCatalog.Category.Stump, 0.02f));
                            cats.Add((ScanPropCatalog.Category.Log, 0.012f)); cats.Add((ScanPropCatalog.Category.Branches, 0.08f));
                            cats.Add((ScanPropCatalog.Category.Roots, 0.01f)); cats.Add((ScanPropCatalog.Category.SmallRock, 0.03f));
                            cats.Add((ScanPropCatalog.Category.Fern, 0.2f * (0.5f + scanMoist))); cats.Add((ScanPropCatalog.Category.Shrub, 0.05f));
                            cats.Add((ScanPropCatalog.Category.Herb, 0.08f * (0.3f + scanMoist)));
                        }
                        else
                        {
                            cats.Add((ScanPropCatalog.Category.Branches, 0.03f)); cats.Add((ScanPropCatalog.Category.SmallRock, 0.03f));
                            cats.Add((ScanPropCatalog.Category.Shrub, 0.07f)); cats.Add((ScanPropCatalog.Category.Fern, 0.06f)); cats.Add((ScanPropCatalog.Category.Herb, 0.05f));
                        }
                        break;
                    case Biome.Grassland:
                        cats.Add((ScanPropCatalog.Category.Boulder, 0.006f)); cats.Add((ScanPropCatalog.Category.SmallRock, 0.03f)); cats.Add((ScanPropCatalog.Category.Pebble, 0.04f));
                        cats.Add((ScanPropCatalog.Category.Shrub, 0.015f)); cats.Add((ScanPropCatalog.Category.Herb, 0.04f * scanMoist)); break;
                    case Biome.Highland: case Biome.Mountain:
                        cats.Add((ScanPropCatalog.Category.Boulder, 0.03f)); cats.Add((ScanPropCatalog.Category.MossRock, 0.03f));
                        cats.Add((ScanPropCatalog.Category.SmallRock, 0.07f)); cats.Add((ScanPropCatalog.Category.Pebble, 0.07f)); break;
                    case Biome.RockyShore:
                        cats.Add((ScanPropCatalog.Category.Boulder, 0.05f)); cats.Add((ScanPropCatalog.Category.SmallRock, 0.08f)); cats.Add((ScanPropCatalog.Category.Pebble, 0.1f)); break;
                    case Biome.Beach:
                        cats.Add((ScanPropCatalog.Category.Pebble, 0.05f)); cats.Add((ScanPropCatalog.Category.SmallRock, 0.015f)); cats.Add((ScanPropCatalog.Category.Log, 0.004f)); break;
                    case Biome.Riverbank: case Biome.Wetland:
                        // Bank vegetation: shrubs, nettles/weeds and ferns soften the water's edge (AF6).
                        cats.Add((ScanPropCatalog.Category.SmallRock, 0.04f)); cats.Add((ScanPropCatalog.Category.Pebble, 0.06f)); cats.Add((ScanPropCatalog.Category.Log, 0.008f));
                        cats.Add((ScanPropCatalog.Category.Shrub, 0.16f)); cats.Add((ScanPropCatalog.Category.Herb, 0.3f)); cats.Add((ScanPropCatalog.Category.Fern, 0.1f)); break;
                }
                float acc = 0f; ScanPropCatalog.Category? pick = null;
                foreach (var (c, p) in cats) { acc += p; if (u2 < acc) { pick = c; break; } }
                if (pick == null || !_scanByCat.TryGetValue(pick.Value, out var options)) continue;
                var (entry, height) = options[(int)(h >> 40) % options.Count];
                bool big = pick == ScanPropCatalog.Category.Boulder || pick == ScanPropCatalog.Category.MossRock || pick == ScanPropCatalog.Category.Log
                           || pick == ScanPropCatalog.Category.Stump || pick == ScanPropCatalog.Category.Roots;
                if (big && slope > 0.6f) continue;
                float wx = d.Origin.x + lx, wz = d.Origin.z + lz;
                float scale = Mathf.Lerp(entry.MinScale, entry.MaxScale, u3);
                int r = Mathf.CeilToInt(entry.Radius * scale);
                bool clash = false;
                for (int dz = -r; dz <= r && !clash; dz++)
                for (int dx = -r; dx <= r && !clash; dx++)
                {
                    int cx = Mathf.FloorToInt(wx) + dx, cz = Mathf.FloorToInt(wz) + dz;
                    if (blocked != null && blocked.Contains(CellKey(cx, cz))) clash = true;
                    if (big && reserved.Contains(CellKey(Mathf.FloorToInt(cx / 2f), Mathf.FloorToInt(cz / 2f)))) clash = true;
                }
                if (!big && reserved.Contains(CellKey(Mathf.FloorToInt(wx / 2f), Mathf.FloorToInt(wz / 2f)))) clash = true;
                if (clash) continue;
                float tilt = big ? 0f : 18f;
                var rot = Quaternion.Euler((u0 - 0.5f) * tilt, u1 * 360f, (u3 - 0.5f) * tilt);
                var go = Instantiate(entry.Prefab, new Vector3(wx, y - height * scale * entry.Sink, wz), rot, _root);
                go.transform.localScale = Vector3.one * scale;
                v.Scans.Add(go);
            }
        }

        public int ScanPropCount { get { int n = 0; foreach (var v in _chunks.Values) n += v.Scans.Count; return n; } }

        public int NearCoverInstanceCount
        {
            get
            {
                int n = 0;
                foreach (var v in _chunks.Values) foreach (var b in v.Decor) if (b.Near) foreach (var a in b.Arrays) n += a.Length;
                return n;
            }
        }

        private (Mesh, Material[], Matrix4x4) DecorMesh(GameObject prefab)
        {
            if (_decorCache.TryGetValue(prefab, out var cached)) return cached;
            var mf = prefab.GetComponentInChildren<MeshFilter>();
            var mr = prefab.GetComponentInChildren<MeshRenderer>();
            var result = mf != null && mr != null
                ? (mf.sharedMesh, mr.sharedMaterials, prefab.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix)
                : ((Mesh)null, (Material[])null, Matrix4x4.identity);
            _decorCache[prefab] = result;
            return result;
        }

        private void DrawDecor(Vector3 observer)
        {
            float maxDist = _decorDistance + _gen.Settings.ChunkSize * 0.75f;
            float coverDist = GraphicsQuality.Current.GroundCoverDistance;
            _coverProps ??= new MaterialPropertyBlock();
            _coverProps.SetFloat("_CoverFade", coverDist);
            float tileReach = coverDist + CoverTile * 0.75f;
            float lodDist = GraphicsQuality.Current.GrassLod0Distance + CoverTile * 0.5f;
            float detailReach = Mathf.Min(coverDist, 38f) + CoverTile * 0.6f;
            foreach (var v in _chunks.Values)
            {
                if (!v.Built || v.Decor.Count == 0) continue;
                Vector3 c = v.Bounds.center; c.y = observer.y;
                if ((c - observer).sqrMagnitude > maxDist * maxDist) continue;
                foreach (var b in v.Decor)
                {
                    var mesh = b.Mesh;
                    if (b.Near)
                    {
                        Vector3 tc = b.Bounds.center; tc.y = observer.y;
                        float sq = (tc - observer).sqrMagnitude;
                        float reach = b.Detail ? detailReach : tileReach;
                        if (sq > reach * reach) continue;
                        if (b.FarMesh != null && sq > lodDist * lodDist) mesh = b.FarMesh;
                    }
                    for (int sub = 0; sub < mesh.subMeshCount && sub < b.Materials.Length; sub++)
                    {
                        if (b.Materials[sub] == null) continue;
                        var rp = new RenderParams(b.Materials[sub])
                        {
                            shadowCastingMode = ShadowCastingMode.Off,
                            receiveShadows = true,
                            worldBounds = b.Near ? b.Bounds : v.Bounds,
                            layer = gameObject.layer,
                            matProps = b.Props ?? (b.Near ? _coverProps : null),
                            motionVectorMode = b.Grass ? MotionVectorGenerationMode.Object : MotionVectorGenerationMode.Camera,
                        };
                        foreach (var arr in b.Arrays) Graphics.RenderMeshInstanced(rp, mesh, sub, arr);
                    }
                }
            }
        }

        private void DestroyChunk(ChunkView v, bool pool)
        {
            if (pool) DespawnFeatures(v);
            else foreach (var view in v.Views) if (view != null) Destroy(view.gameObject);
            foreach (var f in v.Data?.Features ?? Array.Empty<FeatureInstance>()) _featureChunk.Remove(f.Id);
            if (v.Go != null)
            {
                var water = v.Go.transform.Find("InlandWater");
                if (water != null) Destroy(water.GetComponent<MeshFilter>().sharedMesh);
                Destroy(v.Go);
            }
            if (v.Mesh != null) Destroy(v.Mesh);
            DestroyScans(v);
        }
    }
}
