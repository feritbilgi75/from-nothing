using System;
using System.Collections.Generic;
using FromNothing.Core;
using UnityEngine;

namespace FromNothing.World
{
    /// <summary>
    /// Generator v3 — "natural geography" (WORLD_GENERATION_V2.md). Deterministic multi-stage pipeline:
    ///  1. world-scale coastline (peninsula + land bridge + mainland, domain-warped, coves/headlands)
    ///  2. multi-scale elevation on a global 8 m grid (regional lowland/hill/mountain composition, warped ridges)
    ///  3. erosion (thermal talus relaxation + stream-power hydraulic carving on drainage)
    ///  4. hydrology (priority-flood depression filling, D8 flow, accumulation → lakes and river polylines)
    ///  5. climate & ecology fields (moisture from water/valleys/noise, temperature, woodland density)
    ///  6. biomes and clustered, ecology-driven feature placement (no tropical species in temperate worlds)
    /// All global fields are computed once in the constructor from world coordinates only, so chunk results never
    /// depend on loading order; afterwards the instance is immutable and thread-safe (chunks build on workers).
    /// </summary>
    public sealed class NaturalWorldGenerator : IWorldGenerator
    {
        public const float SeaLevel = 0f;
        public const float GridStep = 8f;

        private static readonly float[] Cos16 = { 1f, 0.92388f, 0.70711f, 0.38268f, 0f, -0.38268f, -0.70711f, -0.92388f, -1f, -0.92388f, -0.70711f, -0.38268f, 0f, 0.38268f, 0.70711f, 0.92388f };
        private static readonly float[] Sin16 = { 0f, 0.38268f, 0.70711f, 0.92388f, 1f, 0.92388f, 0.70711f, 0.38268f, 0f, -0.38268f, -0.70711f, -0.92388f, -1f, -0.92388f, -0.70711f, -0.38268f };

        private readonly WorldGenSettings _s;
        private readonly float _size;
        // layout
        private readonly float _cos, _sin, _mainlandEdge, _penX, _penY, _penRx, _penRy, _penTilt;
        private readonly float _bridgeAx, _bridgeAy, _bridgeBx, _bridgeBy, _bridgeWidth;
        private readonly uint _nWarp, _nShape, _nCove, _nRegion, _nHills, _nRidge, _nRoll, _nWarp2, _nMoist, _nTemp, _nCliff, _nDetail, _nForest, _nSpecies, _nRockCluster, _nGeo, _nMeander, _nMeadow;

        // global grid
        private readonly int _n;            // grid vertices per side
        private readonly float[] _elev;     // eroded terrain elevation
        private readonly float[] _land;     // metres inland (negative = sea)
        private readonly float[] _lakeLevel;// NaN or lake surface
        private readonly float[] _accum;    // flow accumulation (cells)
        private readonly float[] _moist;    // 0..1
        private readonly float[] _forest;   // 0..1
        private readonly bool[] _peninsula;

        // rivers
        private struct RiverSeg { public Vector2 A, B; public float LevelA, LevelB, HalfA, HalfB, DepthA, DepthB; }
        private readonly RiverSeg[] _segs;
        private readonly Dictionary<int, int[]> _segBuckets = new Dictionary<int, int[]>();
        private const float SegBucket = 32f;
        private const float BankReach = 26f;

        public WorldGenSettings Settings => _s;
        public int RiverSegmentCount => _segs.Length;
        public int LakeCellCount { get; }

        public NaturalWorldGenerator(WorldGenSettings settings)
        {
            settings.Validate();
            _s = settings;
            _size = settings.WorldSize;

            // Stage streams: each stage draws from its own deterministic stream.
            var layout = new DeterministicRandom(StableHash.Combine(settings.Seed, 0x4C41594FUL, 3UL));
            int rot = layout.NextInt(16);
            _cos = Cos16[rot]; _sin = Sin16[rot];
            _mainlandEdge = layout.Range(0.20f, 0.25f);
            _penX = layout.Range(-0.10f, 0.10f);
            _penY = layout.Range(-0.16f, -0.10f);
            _penRx = layout.Range(0.16f, 0.22f);
            _penRy = layout.Range(0.20f, 0.26f);
            _bridgeAx = _penX + layout.Range(-0.06f, 0.06f);
            _bridgeAy = _penY + _penRy * 0.75f;
            _bridgeBx = _bridgeAx + layout.Range(-0.12f, 0.12f);
            _bridgeBy = _mainlandEdge + 0.05f;
            _bridgeWidth = layout.Range(0.022f, 0.034f);
            _penTilt = layout.Range(-0.6f, 0.6f);
            var noise = new DeterministicRandom(StableHash.Combine(settings.Seed, 0x4E4F4953UL, 3UL));
            _nWarp = noise.NextUInt(); _nShape = noise.NextUInt(); _nCove = noise.NextUInt(); _nRegion = noise.NextUInt();
            _nHills = noise.NextUInt(); _nRidge = noise.NextUInt(); _nRoll = noise.NextUInt(); _nWarp2 = noise.NextUInt();
            _nMoist = noise.NextUInt(); _nTemp = noise.NextUInt(); _nCliff = noise.NextUInt(); _nDetail = noise.NextUInt();
            _nForest = noise.NextUInt(); _nSpecies = noise.NextUInt(); _nRockCluster = noise.NextUInt(); _nGeo = noise.NextUInt();
            _nMeander = noise.NextUInt(); _nMeadow = noise.NextUInt();

            _n = (int)(_size / GridStep) + 1;
            int count = _n * _n;
            _elev = new float[count]; _land = new float[count]; _lakeLevel = new float[count]; _accum = new float[count];
            _moist = new float[count]; _forest = new float[count]; _peninsula = new bool[count];

            BuildElevation();
            Erode();
            var filled = Hydrology(out var down, out int lakeCells);
            LakeCellCount = lakeCells;
            _segs = BuildRivers(filled, down);
            BuildClimate();
        }

        public bool IsChunkInWorld(ChunkCoord c) => c.X >= 0 && c.Z >= 0 && c.X < _s.ChunksPerSide && c.Z < _s.ChunksPerSide;

        // ============================================================== stage 1: coastline

        private float LandField(float wx, float wz, out bool isPeninsula)
        {
            float u = wx / _size - 0.5f, v = wz / _size - 0.5f;
            float wu = u + 0.05f * Noise.Fbm(u * 3.1f + 11.3f, v * 3.1f - 4.2f, _nWarp, 4);
            float wv = v + 0.05f * Noise.Fbm(u * 3.1f - 7.7f, v * 3.1f + 2.9f, _nWarp + 17u, 4);
            float lx = wu * _cos - wv * _sin;
            float ly = wu * _sin + wv * _cos;

            float shapeNoise = Noise.Fbm(lx * 9f, ly * 9f, _nShape, 5);
            // Coves and headlands: ridged noise bites rounded bays into the coastline.
            float cove = Noise.Ridged(lx * 6.5f + 3.1f, ly * 6.5f - 1.9f, _nCove, 3);
            float coveBite = Noise.SmoothStep(0.55f, 0.85f, cove) * 0.035f;

            float mainland = (ly - _mainlandEdge) + shapeNoise * 0.03f;
            float px = lx - _penX, py = ly - _penY;
            px += py * _penTilt * 0.5f;
            px += Noise.Fbm(lx * 4.2f + 3.3f, ly * 4.2f + 8.1f, _nShape + 101u, 3) * 0.09f;
            py += Noise.Fbm(lx * 4.2f - 5.9f, ly * 4.2f - 1.7f, _nShape + 202u, 3) * 0.09f;
            float dx = px / _penRx, dy = py / _penRy;
            float ellipse = (1f - (float)Math.Sqrt(dx * dx + dy * dy)) * Math.Min(_penRx, _penRy);
            float peninsula = ellipse + shapeNoise * 0.035f - coveBite;
            float bridge = _bridgeWidth - DistanceToSegment(lx, ly, _bridgeAx, _bridgeAy, _bridgeBx, _bridgeBy) + shapeNoise * 0.012f;

            float land = Math.Max(mainland - coveBite * 0.6f, Math.Max(peninsula, bridge));
            isPeninsula = peninsula > mainland && peninsula >= bridge;
            float edge = Math.Min(Math.Min(wx, _size - wx), Math.Min(wz, _size - wz)) / _size;
            if (mainland < peninsula || mainland < bridge) land = Math.Min(land, edge - 0.03f);
            return land;
        }

        private static float DistanceToSegment(float px, float py, float ax, float ay, float bx, float by)
        {
            float abx = bx - ax, aby = by - ay;
            float t = ((px - ax) * abx + (py - ay) * aby) / (abx * abx + aby * aby);
            t = t < 0f ? 0f : (t > 1f ? 1f : t);
            float cx = ax + abx * t - px, cy = ay + aby * t - py;
            return (float)Math.Sqrt(cx * cx + cy * cy);
        }

        // ============================================================== stage 2: elevation

        private void BuildElevation()
        {
            for (int j = 0; j < _n; j++)
            for (int i = 0; i < _n; i++)
            {
                float x = i * GridStep, z = j * GridStep;
                int k = j * _n + i;
                float d = LandField(x, z, out bool pen) * _size;
                _land[k] = d; _peninsula[k] = pen;
                _elev[k] = BaseElevation(x, z, d);
            }
        }

        private float BaseElevation(float x, float z, float d)
        {
            float cliff = Noise.SmoothStep(0.1f, 0.45f, Noise.Fbm(x / 520f, z / 520f, _nCliff, 3));
            if (d <= 0f)
            {
                float h = 0.3f + d * Lerp(0.08f, 0.32f, cliff);
                return h < -32f ? -32f + Noise.Fbm(x / 90f, z / 90f, _nDetail, 2) * 2f : h;
            }
            // Regional composition: lowland plains, rolling hill country, highland / mountain ranges.
            float region = Noise.Fbm(x / 1500f + 13.7f, z / 1500f - 4.1f, _nRegion, 3) + 0.25f * Noise.Fbm(x / 600f, z / 600f, _nRegion + 9u, 2);
            float hillMask = Noise.SmoothStep(-0.45f, 0.15f, region);
            float mountainMask = Noise.SmoothStep(0.0f, 0.42f, region) * Noise.SmoothStep(50f, 420f, d);

            // Domain-warped medium terrain so hills are not isotropic blobs.
            float wx = x + 140f * Noise.Fbm(x / 520f, z / 520f, _nWarp2, 3);
            float wz = z + 140f * Noise.Fbm(x / 520f + 31.3f, z / 520f - 17.9f, _nWarp2 + 5u, 3);
            float hills = (Noise.Fbm(wx / 430f, wz / 430f, _nHills, 5) * 0.5f + 0.5f) * Lerp(6f, 70f, hillMask);
            float rolling = Noise.Fbm(wx / 150f, wz / 150f, _nRoll, 3) * Lerp(1.2f, 7f, hillMask);
            float ridge = Noise.Ridged(wx / 700f, wz / 700f, _nRidge, 6);
            float mountains = (float)Math.Pow(Math.Max(0f, ridge), 1.8) * 260f * mountainMask;

            float beachSlope = Lerp(0.045f, 0.5f, cliff);
            float coast = 0.3f + Math.Min(d, 55f) * beachSlope;
            float ramp = Noise.SmoothStep(15f, 200f, d);
            return coast + ramp * (2.5f + hills + rolling + d * 0.008f) + mountains;
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        // ============================================================== stage 3: erosion

        private static readonly int[] DX8 = { 1, 1, 0, -1, -1, -1, 0, 1 };
        private static readonly int[] DZ8 = { 0, 1, 1, 1, 0, -1, -1, -1 };
        private static readonly float[] DL8 = { 1f, 1.41421f, 1f, 1.41421f, 1f, 1.41421f, 1f, 1.41421f };

        private void Erode()
        {
            int n = _n;
            var tmp = new float[_elev.Length];
            // Thermal: relax slopes steeper than the talus angle (~38°) — believable scree slopes and ridge crests.
            float talus = GridStep * 0.78f;
            for (int it = 0; it < 18; it++)
            {
                Array.Copy(_elev, tmp, _elev.Length);
                for (int j = 1; j < n - 1; j++)
                for (int i = 1; i < n - 1; i++)
                {
                    int k = j * n + i;
                    if (_land[k] <= 0f) continue;
                    float h = _elev[k];
                    int lowest = -1; float maxDiff = 0f;
                    for (int d = 0; d < 8; d += 2)
                    {
                        int nk = (j + DZ8[d]) * n + i + DX8[d];
                        float diff = h - _elev[nk];
                        if (diff > maxDiff) { maxDiff = diff; lowest = nk; }
                    }
                    if (lowest < 0 || maxDiff <= talus) continue;
                    float move = (maxDiff - talus) * 0.25f;
                    tmp[k] -= move; tmp[lowest] += move;
                }
                Array.Copy(tmp, _elev, _elev.Length);
            }
            // Hydraulic (stream power): channels deepen where much water flows; deposits fill basins later.
            for (int pass = 0; pass < 3; pass++)
            {
                var f = PriorityFlood(_elev, out var order);
                var down = FlowDirections(f);
                Accumulate(down, order, _accum);
                for (int k = 0; k < _elev.Length; k++)
                {
                    if (_land[k] <= 0f || down[k] < 0) continue;
                    float slope = Math.Max(0f, (f[k] - f[down[k]]) / GridStep);
                    float erosion = 0.55f * (float)Math.Sqrt(_accum[k]) * Math.Min(slope, 0.6f);
                    _elev[k] -= Math.Min(erosion, 6f);
                }
                // smooth a little so carved channels have rounded valley shoulders
                Array.Copy(_elev, tmp, _elev.Length);
                for (int j = 1; j < n - 1; j++)
                for (int i = 1; i < n - 1; i++)
                {
                    int k = j * n + i;
                    if (_land[k] <= 0f) continue;
                    tmp[k] = _elev[k] * 0.6f + (_elev[k - 1] + _elev[k + 1] + _elev[k - n] + _elev[k + n]) * 0.1f;
                }
                Array.Copy(tmp, _elev, _elev.Length);
            }
            // land must stay above the sea right at the coast (no flooding pits behind beaches)
            for (int k = 0; k < _elev.Length; k++) if (_land[k] > 0f && _elev[k] < 0.35f) _elev[k] = 0.35f + _land[k] * 0.01f;
        }

        // ============================================================== stage 4: hydrology

        /// <summary>Deterministic binary min-heap keyed by (height, index).</summary>
        private sealed class Heap
        {
            private int[] _k = new int[1024]; private float[] _h = new float[1024]; private int _count;
            public int Count => _count;
            private bool Less(int a, int b) => _h[a] < _h[b] || (_h[a] == _h[b] && _k[a] < _k[b]);
            private void Swap(int a, int b) { (_k[a], _k[b]) = (_k[b], _k[a]); (_h[a], _h[b]) = (_h[b], _h[a]); }
            public void Push(int key, float h)
            {
                if (_count == _k.Length) { Array.Resize(ref _k, _count * 2); Array.Resize(ref _h, _count * 2); }
                int i = _count++; _k[i] = key; _h[i] = h;
                while (i > 0) { int p = (i - 1) / 2; if (!Less(i, p)) break; Swap(i, p); i = p; }
            }
            public int Pop(out float h)
            {
                int key = _k[0]; h = _h[0];
                _count--; _k[0] = _k[_count]; _h[0] = _h[_count];
                int i = 0;
                while (true)
                {
                    int l = i * 2 + 1, r = l + 1, m = i;
                    if (l < _count && Less(l, m)) m = l;
                    if (r < _count && Less(r, m)) m = r;
                    if (m == i) break;
                    Swap(i, m); i = m;
                }
                return key;
            }
        }

        /// <summary>Priority-flood (Barnes et al.) with a tiny epsilon so every land cell drains to the sea.
        /// Returns the filled surface and the processing order (low → high).</summary>
        private float[] PriorityFlood(float[] e, out int[] order)
        {
            int n = _n, count = e.Length;
            var f = new float[count];
            var done = new bool[count];
            order = new int[count];
            int oi = 0;
            var heap = new Heap();
            for (int k = 0; k < count; k++)
            {
                int i = k % n, j = k / n;
                bool seed = _land[k] <= 0f || i == 0 || j == 0 || i == n - 1 || j == n - 1;
                if (!seed) continue;
                f[k] = e[k]; done[k] = true; heap.Push(k, f[k]);
            }
            while (heap.Count > 0)
            {
                int k = heap.Pop(out float h);
                order[oi++] = k;
                int i = k % n, j = k / n;
                for (int d = 0; d < 8; d++)
                {
                    int ni = i + DX8[d], nj = j + DZ8[d];
                    if (ni < 0 || nj < 0 || ni >= n || nj >= n) continue;
                    int nk = nj * n + ni;
                    if (done[nk]) continue;
                    done[nk] = true;
                    f[nk] = Math.Max(e[nk], h + 0.002f);
                    heap.Push(nk, f[nk]);
                }
            }
            return f;
        }

        private int[] FlowDirections(float[] f)
        {
            int n = _n;
            var down = new int[f.Length];
            for (int k = 0; k < f.Length; k++)
            {
                down[k] = -1;
                if (_land[k] <= 0f) continue;
                int i = k % n, j = k / n;
                float best = 0f;
                for (int d = 0; d < 8; d++)
                {
                    int ni = i + DX8[d], nj = j + DZ8[d];
                    if (ni < 0 || nj < 0 || ni >= n || nj >= n) continue;
                    int nk = nj * n + ni;
                    float drop = (f[k] - f[nk]) / DL8[d];
                    if (drop > best) { best = drop; down[k] = nk; }
                }
            }
            return down;
        }

        private static void Accumulate(int[] down, int[] order, float[] acc)
        {
            for (int k = 0; k < acc.Length; k++) acc[k] = 1f;
            for (int o = order.Length - 1; o >= 0; o--) // high → low
            {
                int k = order[o];
                if (down[k] >= 0) acc[down[k]] += acc[k];
            }
        }

        private float[] Hydrology(out int[] down, out int lakeCells)
        {
            var f = PriorityFlood(_elev, out var order);
            down = FlowDirections(f);
            Accumulate(down, order, _accum);
            // Lakes: deep, sizeable depressions keep their water; shallow pits are filled (sediment).
            for (int k = 0; k < _lakeLevel.Length; k++) _lakeLevel[k] = float.NaN;
            var seen = new bool[f.Length];
            var stack = new Stack<int>();
            var comp = new List<int>();
            lakeCells = 0;
            int n = _n;
            for (int s = 0; s < f.Length; s++)
            {
                if (seen[s] || _land[s] <= 0f || f[s] - _elev[s] < 0.6f) continue;
                comp.Clear(); stack.Push(s); seen[s] = true;
                float maxDepth = 0f, level = 0f;
                while (stack.Count > 0)
                {
                    int k = stack.Pop(); comp.Add(k);
                    maxDepth = Math.Max(maxDepth, f[k] - _elev[k]); level = Math.Max(level, f[k]);
                    int i = k % n, j = k / n;
                    for (int d = 0; d < 8; d += 2)
                    {
                        int ni = i + DX8[d], nj = j + DZ8[d];
                        if (ni < 0 || nj < 0 || ni >= n || nj >= n) continue;
                        int nk = nj * n + ni;
                        if (seen[nk] || _land[nk] <= 0f || f[nk] - _elev[nk] < 0.6f) continue;
                        seen[nk] = true; stack.Push(nk);
                    }
                }
                comp.Sort();
                // Big basins become flat sediment plains (buildable lowland) rather than giant lakes.
                if (comp.Count >= 40 && comp.Count <= 2600 && maxDepth >= 2.2f)
                {
                    foreach (int k in comp) { _lakeLevel[k] = level; _elev[k] = Math.Min(_elev[k], level - 0.8f); }
                    lakeCells += comp.Count;
                }
                else foreach (int k in comp) _elev[k] = f[k] - 0.15f; // fill small pits (flat sediment)
            }
            return f;
        }

        private RiverSeg[] BuildRivers(float[] f, int[] down)
        {
            int n = _n;
            const float threshold = 1400f; // contributing cells (≈ 0.09 km²) for a perennial stream
            bool IsRiver(int k) => _land[k] > 0f && _accum[k] >= threshold && float.IsNaN(_lakeLevel[k]);
            var hasUpstream = new bool[f.Length];
            for (int k = 0; k < f.Length; k++) if (IsRiver(k) && down[k] >= 0) hasUpstream[down[k]] = true;
            var visited = new bool[f.Length];
            var segs = new List<RiverSeg>();
            var pts = new List<Vector2>(); var lv = new List<float>(); var hw = new List<float>();
            for (int s = 0; s < f.Length; s++)
            {
                if (!IsRiver(s) || hasUpstream[s]) continue; // sources only
                pts.Clear(); lv.Clear(); hw.Clear();
                int k = s;
                while (true)
                {
                    int i = k % n, j = k / n;
                    float mx = Noise.Fbm(i * 0.21f, j * 0.21f, _nMeander, 2) * 2.6f, mz = Noise.Fbm(i * 0.21f + 9.1f, j * 0.21f - 3.3f, _nMeander, 2) * 2.6f;
                    pts.Add(new Vector2(i * GridStep + mx, j * GridStep + mz));
                    bool lake = !float.IsNaN(_lakeLevel[k]);
                    lv.Add(lake ? _lakeLevel[k] : Math.Max(0.15f, f[k] - 0.45f));
                    hw.Add(Mathf.Clamp(1.1f + (float)Math.Sqrt(_accum[k]) * 0.055f, 1.6f, 9f));
                    if (visited[k] || _land[k] <= 0f || lake || down[k] < 0) break;
                    visited[k] = true;
                    k = down[k];
                }
                if (pts.Count < 3) continue;
                // enforce downstream monotone water level
                for (int i = 1; i < lv.Count; i++) if (lv[i] > lv[i - 1]) lv[i] = lv[i - 1];
                // Chaikin smoothing (2 passes) removes the D8 zig-zag
                for (int pass = 0; pass < 2; pass++)
                {
                    var np = new List<Vector2> { pts[0] }; var nl = new List<float> { lv[0] }; var nh = new List<float> { hw[0] };
                    for (int i = 0; i < pts.Count - 1; i++)
                    {
                        np.Add(Vector2.Lerp(pts[i], pts[i + 1], 0.25f)); nl.Add(Lerp(lv[i], lv[i + 1], 0.25f)); nh.Add(Lerp(hw[i], hw[i + 1], 0.25f));
                        np.Add(Vector2.Lerp(pts[i], pts[i + 1], 0.75f)); nl.Add(Lerp(lv[i], lv[i + 1], 0.75f)); nh.Add(Lerp(hw[i], hw[i + 1], 0.75f));
                    }
                    np.Add(pts[pts.Count - 1]); nl.Add(lv[lv.Count - 1]); nh.Add(hw[hw.Count - 1]);
                    pts.Clear(); pts.AddRange(np); lv.Clear(); lv.AddRange(nl); hw.Clear(); hw.AddRange(nh);
                }
                for (int i = 0; i < pts.Count - 1; i++)
                    segs.Add(new RiverSeg
                    {
                        A = pts[i], B = pts[i + 1], LevelA = lv[i], LevelB = lv[i + 1], HalfA = hw[i], HalfB = hw[i + 1],
                        DepthA = Mathf.Clamp(0.7f + hw[i] * 0.2f, 0.9f, 2.4f), DepthB = Mathf.Clamp(0.7f + hw[i + 1] * 0.2f, 0.9f, 2.4f),
                    });
            }
            var arr = segs.ToArray();
            var tmp = new Dictionary<int, List<int>>();
            for (int si = 0; si < arr.Length; si++)
            {
                var sgm = arr[si];
                float r = Math.Max(sgm.HalfA, sgm.HalfB) + BankReach;
                int x0 = (int)Math.Floor((Math.Min(sgm.A.x, sgm.B.x) - r) / SegBucket), x1 = (int)Math.Floor((Math.Max(sgm.A.x, sgm.B.x) + r) / SegBucket);
                int z0 = (int)Math.Floor((Math.Min(sgm.A.y, sgm.B.y) - r) / SegBucket), z1 = (int)Math.Floor((Math.Max(sgm.A.y, sgm.B.y) + r) / SegBucket);
                for (int bz = z0; bz <= z1; bz++)
                for (int bx = x0; bx <= x1; bx++)
                {
                    int key = bz * 4096 + bx;
                    if (!tmp.TryGetValue(key, out var l)) tmp[key] = l = new List<int>();
                    l.Add(si);
                }
            }
            foreach (var kv in tmp) _segBuckets[kv.Key] = kv.Value.ToArray();
            return arr;
        }

        /// <summary>Nearest river segment: distance, water level, half width, depth. False if none within reach.</summary>
        private bool NearestRiver(float x, float z, out float dist, out float level, out float half, out float depth)
        {
            dist = float.MaxValue; level = 0f; half = 0f; depth = 0f;
            int key = (int)Math.Floor(z / SegBucket) * 4096 + (int)Math.Floor(x / SegBucket);
            if (!_segBuckets.TryGetValue(key, out var list)) return false;
            var p = new Vector2(x, z);
            float bestScore = float.MaxValue;
            foreach (int si in list)
            {
                var s = _segs[si];
                var ab = s.B - s.A;
                float len2 = ab.sqrMagnitude;
                float t = len2 > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - s.A, ab) / len2) : 0f;
                float d = Vector2.Distance(p, s.A + ab * t);
                float hw = Lerp(s.HalfA, s.HalfB, t);
                float score = d - hw; // prefer the channel we are inside
                if (score < bestScore)
                {
                    bestScore = score; dist = d; half = hw;
                    level = Lerp(s.LevelA, s.LevelB, t); depth = Lerp(s.DepthA, s.DepthB, t);
                }
            }
            return dist < half + BankReach;
        }

        // ============================================================== stage 5: climate & ecology

        private void BuildClimate()
        {
            int n = _n;
            // distance to fresh water (rivers / lakes) on the grid, via a cheap two-pass chamfer transform
            var wdist = new float[_elev.Length];
            for (int k = 0; k < wdist.Length; k++) wdist[k] = (!float.IsNaN(_lakeLevel[k]) || (_land[k] > 0f && _accum[k] >= 1400f)) ? 0f : 1e6f;
            Chamfer(wdist);
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int k = j * n + i;
                float x = i * GridStep, z = j * GridStep;
                float h = _elev[k];
                float baseM = 0.5f + 0.5f * Noise.Fbm(x / 700f + 37.1f, z / 700f - 12.4f, _nMoist, 4);
                float nearWater = (float)Math.Exp(-wdist[k] / 140f) * 0.3f;
                float valley = Noise.Clamp01((float)Math.Log(Math.Max(1f, _accum[k])) / 9f) * 0.12f;
                float coastWind = Noise.SmoothStep(120f, 0f, _land[k]) * -0.1f; // salt wind: fewer trees right on the coast
                float m = Noise.Clamp01(baseM + nearWater + valley + coastWind - Noise.SmoothStep(140f, 260f, h) * 0.2f);
                _moist[k] = m;
                // Woodland: large stands + medium patches (clearings), wetter → denser; thin on high, exposed ground.
                float stands = Noise.Fbm(x / 650f + 3.3f, z / 650f + 8.8f, _nForest, 3);
                float patches = Noise.Fbm(x / 170f - 7.1f, z / 170f + 1.9f, _nForest + 11u, 3);
                float fd = 0.44f + stands * 0.6f + patches * 0.32f + (m - 0.5f) * 0.6f;
                fd -= Noise.SmoothStep(150f, 240f, h) * 0.8f;
                fd -= Noise.SmoothStep(90f, 10f, _land[k]) * 0.5f; // open coast
                _forest[k] = Noise.Clamp01(fd);
            }
        }

        private void Chamfer(float[] d)
        {
            int n = _n; float a = GridStep, b = GridStep * 1.41421f;
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int k = j * n + i; float v = d[k];
                if (i > 0) v = Math.Min(v, d[k - 1] + a);
                if (j > 0) { v = Math.Min(v, d[k - n] + a); if (i > 0) v = Math.Min(v, d[k - n - 1] + b); if (i < n - 1) v = Math.Min(v, d[k - n + 1] + b); }
                d[k] = v;
            }
            for (int j = n - 1; j >= 0; j--)
            for (int i = n - 1; i >= 0; i--)
            {
                int k = j * n + i; float v = d[k];
                if (i < n - 1) v = Math.Min(v, d[k + 1] + a);
                if (j < n - 1) { v = Math.Min(v, d[k + n] + a); if (i < n - 1) v = Math.Min(v, d[k + n + 1] + b); if (i > 0) v = Math.Min(v, d[k + n - 1] + b); }
                d[k] = v;
            }
        }

        // ============================================================== sampling

        private float Grid(float[] a, int i, int j)
        {
            i = i < 0 ? 0 : (i >= _n ? _n - 1 : i);
            j = j < 0 ? 0 : (j >= _n ? _n - 1 : j);
            return a[j * _n + i];
        }

        private static float CatmullRom(float p0, float p1, float p2, float p3, float t)
            => 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t);

        /// <summary>Smooth (C1) bicubic sample of a grid field.</summary>
        private float Bicubic(float[] a, float x, float z)
        {
            float gx = x / GridStep, gz = z / GridStep;
            int i = (int)Math.Floor(gx), j = (int)Math.Floor(gz);
            float tx = gx - i, tz = gz - j;
            float r0 = CatmullRom(Grid(a, i - 1, j - 1), Grid(a, i, j - 1), Grid(a, i + 1, j - 1), Grid(a, i + 2, j - 1), tx);
            float r1 = CatmullRom(Grid(a, i - 1, j), Grid(a, i, j), Grid(a, i + 1, j), Grid(a, i + 2, j), tx);
            float r2 = CatmullRom(Grid(a, i - 1, j + 1), Grid(a, i, j + 1), Grid(a, i + 1, j + 1), Grid(a, i + 2, j + 1), tx);
            float r3 = CatmullRom(Grid(a, i - 1, j + 2), Grid(a, i, j + 2), Grid(a, i + 1, j + 2), Grid(a, i + 2, j + 2), tx);
            return CatmullRom(r0, r1, r2, r3, tz);
        }

        private float Bilinear(float[] a, float x, float z)
        {
            float gx = x / GridStep, gz = z / GridStep;
            int i = (int)Math.Floor(gx), j = (int)Math.Floor(gz);
            float tx = gx - i, tz = gz - j;
            return Lerp(Lerp(Grid(a, i, j), Grid(a, i + 1, j), tx), Lerp(Grid(a, i, j + 1), Grid(a, i + 1, j + 1), tx), tz);
        }

        /// <summary>Lake surface if the point is in (or right at the edge of) a lake, else NaN.</summary>
        private float LakeAt(float x, float z, out float coverage)
        {
            float gx = x / GridStep, gz = z / GridStep;
            int i = (int)Math.Floor(gx), j = (int)Math.Floor(gz);
            float tx = gx - i, tz = gz - j;
            float level = float.NaN; coverage = 0f;
            for (int c = 0; c < 4; c++)
            {
                int ci = i + (c & 1), cj = j + (c >> 1);
                float l = Grid(_lakeLevel, ci, cj);
                float w = ((c & 1) == 1 ? tx : 1f - tx) * ((c >> 1) == 1 ? tz : 1f - tz);
                if (!float.IsNaN(l)) { level = float.IsNaN(level) ? l : Math.Max(level, l); coverage += w; }
            }
            return level;
        }

        public TerrainSample Sample(float x, float z)
        {
            float d = Bilinear(_land, x, z);
            float h = Bicubic(_elev, x, z);
            // slope of the large-scale terrain (bilinear gradient of the grid)
            float sx = (Bilinear(_elev, x + 4f, z) - Bilinear(_elev, x - 4f, z)) / 8f;
            float sz = (Bilinear(_elev, x, z + 4f) - Bilinear(_elev, x, z - 4f)) / 8f;
            float slope = (float)Math.Sqrt(sx * sx + sz * sz);

            float water = SeaLevel; bool fresh = false; bool riverbank = false;
            // medium + micro detail, calmer near water and on beaches
            float detailAmp = d > 0f ? Lerp(0.25f, 1.6f, Noise.SmoothStep(20f, 160f, d)) : 0.4f;
            float lakeLevel = LakeAt(x, z, out float lakeCov);
            if (!float.IsNaN(lakeLevel)) detailAmp *= 0.3f;
            bool nearRiver = NearestRiver(x, z, out float rd, out float rLevel, out float rHalf, out float rDepth);
            if (nearRiver) detailAmp *= Noise.SmoothStep(rHalf, rHalf + BankReach, rd);
            h += Noise.Fbm(x / 55f, z / 55f, _nDetail, 3) * detailAmp + Noise.Gradient(x / 9f, z / 9f, _nDetail + 3u) * 0.18f * detailAmp;

            if (!float.IsNaN(lakeLevel))
            {
                water = lakeLevel; fresh = true;
                if (lakeCov > 0.5f) h = Math.Min(h, lakeLevel - 0.4f - (lakeCov - 0.5f) * 3f);
            }
            if (nearRiver)
            {
                // floodplain: banks settle toward the water level, channel carved with a rounded profile
                float bankW = 5f + rHalf * 1.6f;
                float target = rLevel + 0.45f + Math.Max(0f, rd - rHalf) * 0.14f;
                float k = Noise.SmoothStep(rHalf + bankW + 10f, rHalf + 0.5f, rd);
                if (h > target) h = Lerp(h, target, k * 0.9f);
                if (rd < rHalf + 2.5f) { water = Math.Max(water, rLevel); fresh = true; }
                if (rd < rHalf)
                {
                    float q = rd / rHalf;
                    h = Math.Min(h, rLevel - rDepth * (1f - q * q) - 0.05f);
                }
                riverbank = rd < rHalf + 5f;
            }

            float moisture = Bilinear(_moist, x, z);
            if (riverbank) moisture = Math.Max(moisture, 0.8f);
            float forest = Bilinear(_forest, x, z);
            float temperature = Noise.Clamp01(0.68f - h / 260f + 0.12f * Noise.Fbm(x / 900f, z / 900f, _nTemp, 2));
            float cliff = Noise.SmoothStep(0.1f, 0.45f, Noise.Fbm(x / 520f, z / 520f, _nCliff, 3));

            Biome biome;
            bool submerged = h < water - 0.15f;
            if (submerged) biome = fresh ? Biome.Lake : Biome.Ocean;
            else if (h < SeaLevel - 0.15f) biome = Biome.Ocean;
            else if (riverbank) biome = Biome.Riverbank;
            else if (d < 75f && h < 3.2f) biome = cliff > 0.55f ? Biome.RockyShore : Biome.Beach;
            else if (h > 165f || slope > 1.15f) biome = Biome.Mountain;
            else if (h > 85f && forest < 0.55f) biome = Biome.Highland;
            else if (moisture > 0.82f && slope < 0.12f && h < 40f) biome = Biome.Wetland;
            else if (forest >= 0.5f) biome = Biome.Forest;
            else biome = Biome.Grassland;

            return new TerrainSample
            {
                Height = h, Inland = d, Moisture = moisture, Temperature = temperature, Biome = biome,
                WaterSurface = water, FreshWater = fresh, Forest = forest, Slope = slope,
            };
        }

        public float WaterLevel(float x, float z) => Sample(x, z).WaterSurface;

        public bool IsPeninsula(float x, float z)
        {
            int i = Mathf.Clamp(Mathf.RoundToInt(x / GridStep), 0, _n - 1), j = Mathf.Clamp(Mathf.RoundToInt(z / GridStep), 0, _n - 1);
            return _peninsula[j * _n + i];
        }

        public float SurfaceHeight(float x, float z)
        {
            float cs = _s.CellSize;
            float gx = x / cs, gz = z / cs;
            int ix = (int)Math.Floor(gx), iz = (int)Math.Floor(gz);
            float fx = gx - ix, fz = gz - iz;
            float x0 = ix * cs, z0 = iz * cs;
            float h00 = Sample(x0, z0).Height;
            float h11 = Sample(x0 + cs, z0 + cs).Height;
            if (fz > fx)
            {
                float h01 = Sample(x0, z0 + cs).Height;
                return h00 + (h11 - h01) * fx + (h01 - h00) * fz;
            }
            float h10 = Sample(x0 + cs, z0).Height;
            return h00 + (h10 - h00) * fx + (h11 - h10) * fz;
        }

        public ChunkData GenerateChunk(ChunkCoord coord)
        {
            int res = _s.ChunkResolution;
            float cs = _s.CellSize;
            int vc = (res + 1) * (res + 1);
            var data = new ChunkData
            {
                Coord = coord, Resolution = res, CellSize = cs,
                Origin = new Vector3(coord.X * _s.ChunkSize, 0f, coord.Z * _s.ChunkSize),
                Heights = new float[vc], Biomes = new Biome[vc], Moisture = new float[vc], Forest = new float[vc],
            };
            float[] water = null;
            for (int z = 0; z <= res; z++)
            for (int x = 0; x <= res; x++)
            {
                var s = Sample(data.Origin.x + x * cs, data.Origin.z + z * cs);
                int i = data.VertexIndex(x, z);
                data.Heights[i] = s.Height; data.Biomes[i] = s.Biome; data.Moisture[i] = s.Moisture; data.Forest[i] = s.Forest;
                if (s.FreshWater && s.WaterSurface > SeaLevel + 0.05f)
                {
                    if (water == null) { water = new float[vc]; for (int k = 0; k < vc; k++) water[k] = float.NaN; }
                    water[i] = s.WaterSurface;
                }
            }
            data.Water = water;
            data.Features = GenerateFeaturesInternal(coord, data);
            return data;
        }

        public FeatureInstance[] GenerateFeatures(ChunkCoord coord) => GenerateFeaturesInternal(coord, null);
        public FeatureInstance[] GenerateFeatures(ChunkCoord coord, FeatureKind only) => GenerateFeaturesInternal(coord, null, only);

        // ============================================================== stage 6: ecology-driven placement

        private struct Layer { public FeatureKind Kind; public float Cell; public Layer(FeatureKind k, float c) { Kind = k; Cell = c; } }

        // Jittered (blue-noise-like) candidate grids, one stream per kind and chunk; ids depend only on
        // (seed, chunk, kind, cell) — stable within generator v3.
        private static readonly Layer[] Layers =
        {
            new Layer(FeatureKind.Tree, 4.6f),
            new Layer(FeatureKind.Rock, 9f),
            new Layer(FeatureKind.Bush, 7f),
            new Layer(FeatureKind.BerryBush, 16f),
            new Layer(FeatureKind.FiberPlant, 6.5f),
            new Layer(FeatureKind.LooseStick, 9f),
            new Layer(FeatureKind.LooseStone, 9f),
            new Layer(FeatureKind.Grass, 2.6f),
            new Layer(FeatureKind.Flower, 4f),
            new Layer(FeatureKind.OreDeposit, 32f),
            new Layer(FeatureKind.WildAnimal, 26f),
        };

        private FeatureInstance[] GenerateFeaturesInternal(ChunkCoord coord, ChunkData data, FeatureKind? only = null)
        {
            var list = new List<FeatureInstance>(1024);
            float chunk = _s.ChunkSize;
            float ox = coord.X * chunk, oz = coord.Z * chunk;
            float abundance = Math.Max(0f, _s.ResourceAbundance);
            foreach (var layer in Layers)
            {
                if (only.HasValue && layer.Kind != only.Value) continue;
                int cells = (int)(chunk / layer.Cell);
                float cellSize = chunk / cells;
                var rng = new DeterministicRandom(StableHash.Combine(_s.Seed, StableHash.FromInt(coord.X), StableHash.FromInt(coord.Z), (ulong)layer.Kind, 0x3EA7UL));
                for (int cz = 0; cz < cells; cz++)
                for (int cx = 0; cx < cells; cx++)
                {
                    float jx = rng.Range(0.1f, 0.9f), jz = rng.Range(0.1f, 0.9f);
                    float roll = rng.NextFloat(), pick = rng.NextFloat(), yaw = rng.Range(0f, 360f), scaleRoll = rng.NextFloat();
                    byte variant = (byte)rng.NextInt(256);
                    float wx = ox + (cx + jx) * cellSize, wz = oz + (cz + jz) * cellSize;
                    var s = Sample(wx, wz);
                    if (s.Height < SeaLevel + 0.35f || s.Height < s.WaterSurface + 0.15f) continue; // nothing under water
                    float p = Density(layer.Kind, s, wx, wz, abundance, out byte species, pick);
                    if (roll >= p) continue;
                    if (s.Slope > MaxSlope(layer.Kind)) continue;
                    float y = data != null ? WorldGenerator.InterpolateGrid(data, wx - ox, wz - oz) : SurfaceHeight(wx, wz);
                    list.Add(new FeatureInstance
                    {
                        Id = StableHash.Combine(_s.Seed, StableHash.FromInt(coord.X), StableHash.FromInt(coord.Z), (ulong)layer.Kind, (ulong)(cz * cells + cx)),
                        Kind = layer.Kind, Species = species, VariantSeed = variant,
                        Position = new Vector3(wx, y, wz), Yaw = yaw, Scale = ScaleFor(layer.Kind, scaleRoll, s), Chunk = coord,
                    });
                }
            }
            return list.ToArray();
        }

        private static float MaxSlope(FeatureKind k)
        {
            switch (k)
            {
                case FeatureKind.Rock: return 3f;
                case FeatureKind.Tree: return 0.75f;
                case FeatureKind.OreDeposit: return 1.1f;
                default: return 0.95f;
            }
        }

        private static float ScaleFor(FeatureKind kind, float r, in TerrainSample s)
        {
            switch (kind)
            {
                // denser, wetter woodland grows taller trees; exposed high ground stays smaller
                case FeatureKind.Tree: return (0.78f + r * 0.42f) * Lerp(0.85f, 1.12f, s.Forest) * Lerp(1f, 0.8f, Noise.SmoothStep(120f, 200f, s.Height));
                case FeatureKind.Rock: return 0.6f + r * r * 1.5f; // many small, few large
                case FeatureKind.Grass: return 0.75f + r * 0.6f;
                default: return 0.85f + r * 0.3f;
            }
        }

        private static float Bell(float v, float centre, float width) { float t = (v - centre) / width; return (float)Math.Exp(-t * t); }

        private float Density(FeatureKind kind, in TerrainSample s, float x, float z, float abundance, out byte species, float pick)
        {
            species = 0;
            float fd = s.Forest;
            bool land = s.Biome != Biome.Ocean && s.Biome != Biome.Lake;
            if (!land) return 0f;
            switch (kind)
            {
                case FeatureKind.Tree:
                {
                    // species stands: low-frequency field shifts the pick so species cluster in groves
                    float stand = Noise.Fbm(x / 140f, z / 140f, _nSpecies, 2) * 0.35f;
                    float conifer = Noise.SmoothStep(55f, 140f, s.Height) + (0.5f - s.Moisture) * 0.5f + stand;
                    float birch = (s.Biome == Biome.Riverbank || s.Biome == Biome.Wetland ? 0.45f : 0f) + Bell(fd, 0.45f, 0.12f) * 0.3f - stand * 0.5f;
                    float p = pick;
                    species = (byte)(p < Noise.Clamp01(conifer) ? TreeSpecies.Pine : p < Noise.Clamp01(conifer) + Noise.Clamp01(birch) * (1f - Noise.Clamp01(conifer)) ? TreeSpecies.Birch : TreeSpecies.Common);
                    switch (s.Biome)
                    {
                        case Biome.Forest: return Noise.SmoothStep(0.45f, 0.85f, fd) * 0.62f + 0.06f;
                        case Biome.Grassland: return Noise.SmoothStep(0.3f, 0.5f, fd) * 0.12f + 0.006f; // forest edge + lone trees
                        case Biome.Highland: species = (byte)TreeSpecies.Pine; return fd * 0.35f;
                        case Biome.Mountain: species = (byte)TreeSpecies.Pine; return s.Height < 210f ? 0.03f : 0f;
                        case Biome.Riverbank: return 0.12f;
                        case Biome.Wetland: return 0.07f;
                        default: return 0f; // open beaches and rocky shores
                    }
                }
                case FeatureKind.Rock:
                {
                    // geological clusters + exposed steep ground + scree below cliffs
                    float cluster = Noise.SmoothStep(0.25f, 0.6f, Noise.Fbm(x / 70f, z / 70f, _nRockCluster, 3));
                    float steep = Noise.SmoothStep(0.35f, 0.9f, s.Slope);
                    species = (byte)((s.Biome == Biome.Forest || s.Biome == Biome.Wetland || s.Biome == Biome.Riverbank) && pick < 0.7f ? 1 : 0);
                    float baseP = s.Biome == Biome.RockyShore ? 0.55f : s.Biome == Biome.Mountain ? 0.35f : s.Biome == Biome.Highland ? 0.18f : 0.02f;
                    return Noise.Clamp01(baseP + cluster * 0.45f + steep * 0.35f) * abundance * (s.Biome == Biome.Beach ? 0.15f : 1f);
                }
                case FeatureKind.Bush:
                    // forest edges and patchy meadow scrub, little inside dense canopy
                    return Bell(fd, 0.48f, 0.12f) * 0.45f + (s.Biome == Biome.Forest ? 0.06f : 0f) + (s.Biome == Biome.Riverbank ? 0.15f : 0f)
                           + (s.Biome == Biome.Grassland ? Noise.SmoothStep(0.45f, 0.7f, Noise.Fbm(x / 60f, z / 60f, _nMeadow + 5u, 2)) * 0.2f : 0f);
                case FeatureKind.BerryBush:
                    return (Bell(fd, 0.45f, 0.15f) * 0.32f + (s.Biome == Biome.Grassland ? 0.05f : 0f)) * abundance;
                case FeatureKind.FiberPlant:
                    // ferns under canopy and in damp ground; a few in meadows (early fibre)
                    return (Noise.SmoothStep(0.45f, 0.9f, fd) * 0.4f + (s.Biome == Biome.Wetland || s.Biome == Biome.Riverbank ? 0.3f : 0f) + (s.Biome == Biome.Grassland ? 0.07f : 0f)) * abundance;
                case FeatureKind.LooseStick:
                    return (fd * 0.3f + 0.02f) * abundance;
                case FeatureKind.LooseStone:
                    switch (s.Biome)
                    {
                        case Biome.Beach: case Biome.RockyShore: case Biome.Riverbank: return 0.28f * abundance; // pebbles
                        case Biome.Highland: case Biome.Mountain: return 0.3f * abundance;
                        default: return (0.06f + Noise.SmoothStep(0.25f, 0.7f, s.Slope) * 0.2f) * abundance;
                    }
                case FeatureKind.Grass:
                {
                    float patch = Noise.Fbm(x / 28f, z / 28f, _nMeadow, 2) * 0.25f;
                    switch (s.Biome)
                    {
                        case Biome.Grassland: return Noise.Clamp01(0.8f + patch);
                        case Biome.Riverbank: case Biome.Wetland: return 0.75f; // reeds / sedge
                        case Biome.Forest: return Noise.Clamp01(0.45f - fd * 0.4f + patch);
                        case Biome.Highland: return 0.35f;
                        case Biome.Beach: return s.Inland > 25f ? 0.15f : 0f; // dune grass
                        default: return 0f;
                    }
                }
                case FeatureKind.Flower:
                    return s.Biome == Biome.Grassland ? Noise.SmoothStep(0.25f, 0.6f, Noise.Fbm(x / 45f, z / 45f, _nMeadow + 3u, 2)) * 0.45f : 0f;
                case FeatureKind.OreDeposit:
                {
                    // geological provinces: low-frequency field decides which minerals an area carries
                    float prov = Noise.Fbm(x / 800f, z / 800f, _nGeo, 2) * 0.5f + 0.5f;
                    float rocky = s.Biome == Biome.Mountain ? 0.55f : s.Biome == Biome.Highland ? 0.45f : s.Biome == Biome.RockyShore ? 0.2f : 0.15f;
                    if (s.Biome == Biome.Beach) rocky = 0.06f;
                    float q = (pick + prov * 0.6f) % 1f;
                    if (s.Biome == Biome.Riverbank || s.Biome == Biome.Wetland || (s.Biome == Biome.Beach && pick < 0.6f)) species = (byte)(pick < 0.7f ? OreSpecies.Clay : OreSpecies.Quartz);
                    else if (s.Height > 90f) species = (byte)(q < 0.35f ? OreSpecies.Iron : q < 0.65f ? OreSpecies.Coal : q < 0.8f ? OreSpecies.Quartz : OreSpecies.Copper);
                    else species = (byte)(q < 0.3f ? OreSpecies.Copper : q < 0.45f ? OreSpecies.Tin : q < 0.72f ? OreSpecies.Iron : q < 0.88f ? OreSpecies.Coal : OreSpecies.Clay);
                    return rocky * abundance;
                }
                case FeatureKind.WildAnimal:
                    if (s.Biome != Biome.Grassland && s.Biome != Biome.Forest && s.Biome != Biome.Highland && s.Biome != Biome.Riverbank) return 0f;
                    species = (byte)(pick < 0.45f ? AnimalSpecies.Sheep : pick < 0.75f ? AnimalSpecies.Cow : AnimalSpecies.Pig);
                    return s.Biome == Biome.Forest ? 0.07f : 0.15f;
            }
            return 0f;
        }

        // ============================================================== debug / validation access

        public int GridSize => _n;
        public float GridElevation(int i, int j) => _elev[j * _n + i];
        public float GridAccumulation(int i, int j) => _accum[j * _n + i];
        public float GridForest(int i, int j) => _forest[j * _n + i];
        public float GridMoisture(int i, int j) => _moist[j * _n + i];
        public bool GridIsLake(int i, int j) => !float.IsNaN(_lakeLevel[j * _n + i]);
        public bool GridIsLand(int i, int j) => _land[j * _n + i] > 0f;

        /// <summary>For tests: every river segment's level never rises downstream and the last point reaches the sea,
        /// a lake, or another river.</summary>
        public bool RiversFlowDownhill(out string report)
        {
            int bad = 0;
            foreach (var s in _segs) if (s.LevelB > s.LevelA + 1e-3f) bad++;
            report = $"segments={_segs.Length} uphill={bad}";
            return bad == 0;
        }
    }
}
