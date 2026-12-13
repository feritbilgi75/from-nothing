using System;
using System.Collections.Generic;
using FromNothing.Core;
using UnityEngine;

namespace FromNothing.World
{
    /// <summary>
    /// LEGACY generator (version 2) — kept unchanged so worlds saved with it regenerate identically.
    /// New worlds use <see cref="NaturalWorldGenerator"/> (v3).
    /// Deterministic, thread-safe (immutable after construction) coastal peninsula generator.
    /// Layout: a mainland band along one side of the map, an organic peninsula in the middle of the sea,
    /// and a natural land bridge joining them. The whole layout is rotated/offset per seed.
    /// </summary>
    public sealed class WorldGenerator : IWorldGenerator
    {
        // 16 rotations of 22.5 degrees, precomputed so no platform trig is involved.
        private static readonly float[] Cos16 = { 1f, 0.92388f, 0.70711f, 0.38268f, 0f, -0.38268f, -0.70711f, -0.92388f, -1f, -0.92388f, -0.70711f, -0.38268f, 0f, 0.38268f, 0.70711f, 0.92388f };
        private static readonly float[] Sin16 = { 0f, 0.38268f, 0.70711f, 0.92388f, 1f, 0.92388f, 0.70711f, 0.38268f, 0f, -0.38268f, -0.70711f, -0.92388f, -1f, -0.92388f, -0.70711f, -0.38268f };

        public const float SeaLevel = 0f;

        private readonly WorldGenSettings _s;
        private readonly float _size;
        private readonly float _cos, _sin;
        private readonly float _mainlandEdge;
        private readonly float _penX, _penY, _penRx, _penRy;
        private readonly float _penTilt;
        private readonly float _bridgeAx, _bridgeAy, _bridgeBx, _bridgeBy, _bridgeWidth;
        private readonly uint _nWarp, _nShape, _nHills, _nRidge, _nMount, _nMoist, _nTemp, _nCliff, _nDetail, _nLake;

        public WorldGenSettings Settings => _s;

        public WorldGenerator(WorldGenSettings settings)
        {
            settings.Validate();
            _s = settings;
            _size = settings.WorldSize;

            var rng = new DeterministicRandom(StableHash.Combine(settings.Seed, 0x4C41594FUL /* "LAYO" */));
            int rot = rng.NextInt(16);
            _cos = Cos16[rot];
            _sin = Sin16[rot];
            _mainlandEdge = rng.Range(0.20f, 0.25f);
            _penX = rng.Range(-0.10f, 0.10f);
            _penY = rng.Range(-0.16f, -0.10f);
            _penRx = rng.Range(0.15f, 0.21f);
            _penRy = rng.Range(0.19f, 0.25f);
            _bridgeAx = _penX + rng.Range(-0.06f, 0.06f);
            _bridgeAy = _penY + _penRy * 0.75f;
            _bridgeBx = _bridgeAx + rng.Range(-0.12f, 0.12f);
            _bridgeBy = _mainlandEdge + 0.05f;
            _bridgeWidth = rng.Range(0.018f, 0.03f);
            _penTilt = rng.Range(-0.6f, 0.6f);

            _nWarp = rng.NextUInt(); _nShape = rng.NextUInt(); _nHills = rng.NextUInt(); _nRidge = rng.NextUInt();
            _nMount = rng.NextUInt(); _nMoist = rng.NextUInt(); _nTemp = rng.NextUInt(); _nCliff = rng.NextUInt();
            _nDetail = rng.NextUInt();
            _nLake = rng.NextUInt();
        }

        public bool IsChunkInWorld(ChunkCoord c) => c.X >= 0 && c.Z >= 0 && c.X < _s.ChunksPerSide && c.Z < _s.ChunksPerSide;

        /// <summary>Approximate signed distance to coast in normalized map units (positive = land).</summary>
        private float LandField(float wx, float wz) => LandField(wx, wz, out _);

        /// <summary>True if the position belongs to the starting peninsula (or its land bridge) rather than the mainland.</summary>
        public bool IsPeninsula(float x, float z)
        {
            LandField(x, z, out bool peninsula);
            return peninsula;
        }

        private float LandField(float wx, float wz, out bool isPeninsula)
        {
            float u = wx / _size - 0.5f, v = wz / _size - 0.5f;
            // Domain warp gives organic coastlines.
            float wu = u + 0.045f * Noise.Fbm(u * 3.1f + 11.3f, v * 3.1f - 4.2f, _nWarp, 4);
            float wv = v + 0.045f * Noise.Fbm(u * 3.1f - 7.7f, v * 3.1f + 2.9f, _nWarp + 17u, 4);
            // Rotate into layout space.
            float lx = wu * _cos - wv * _sin;
            float ly = wu * _sin + wv * _cos;

            float shapeNoise = Noise.Fbm(lx * 9f, ly * 9f, _nShape, 4);

            float mainland = (ly - _mainlandEdge) + shapeNoise * 0.025f;

            // Peninsula: a tilted ellipse whose input is strongly warped by low-frequency noise, giving lobes,
            // headlands and bays instead of a round island.
            float px = lx - _penX, py = ly - _penY;
            px += py * _penTilt * 0.5f;
            float lobeX = Noise.Fbm(lx * 4.2f + 3.3f, ly * 4.2f + 8.1f, _nShape + 101u, 3);
            float lobeY = Noise.Fbm(lx * 4.2f - 5.9f, ly * 4.2f - 1.7f, _nShape + 202u, 3);
            px += lobeX * 0.085f;
            py += lobeY * 0.085f;
            float dx = px / _penRx, dy = py / _penRy;
            float ellipse = (1f - (float)Math.Sqrt(dx * dx + dy * dy)) * Math.Min(_penRx, _penRy);
            float peninsula = ellipse + shapeNoise * 0.03f;

            float bridge = _bridgeWidth - DistanceToSegment(lx, ly, _bridgeAx, _bridgeAy, _bridgeBx, _bridgeBy) + shapeNoise * 0.012f;

            float land = Math.Max(mainland, Math.Max(peninsula, bridge));
            isPeninsula = peninsula > mainland && peninsula >= bridge;

            // Keep a band of ocean around the non-mainland map edges so the world reads as bounded by sea.
            float edge = Math.Min(Math.Min(wx, _size - wx), Math.Min(wz, _size - wz)) / _size;
            if (mainland < peninsula || mainland < bridge)
                land = Math.Min(land, edge - 0.03f);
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

        public TerrainSample Sample(float x, float z)
        {
            float d = LandField(x, z) * _size; // metres inland
            float h;
            float cliff = Noise.SmoothStep(0.15f, 0.45f, Noise.Fbm(x / 520f, z / 520f, _nCliff, 3));
            if (d <= 0f)
            {
                h = 0.3f + d * Lerp(0.10f, 0.35f, cliff);
                if (h < -32f) h = -32f + Noise.Fbm(x / 90f, z / 90f, _nDetail, 2) * 2f;
            }
            else
            {
                float beachSlope = Lerp(0.05f, 0.45f, cliff);
                float coast = 0.3f + Math.Min(d, 40f) * beachSlope;
                float inlandRamp = Noise.SmoothStep(30f, 260f, d);
                float hills = (Noise.Fbm(x / 340f, z / 340f, _nHills, 5) * 0.5f + 0.5f) * 16f;
                float mountainMask = Noise.SmoothStep(-0.25f, 0.2f, Noise.Fbm(x / 1100f, z / 1100f, _nMount, 2));
                float ridges = Noise.Ridged(x / 520f, z / 520f, _nRidge, 5);
                float mountains = ridges * ridges * 120f * mountainMask * Noise.SmoothStep(140f, 520f, d);
                h = coast + inlandRamp * (2f + hills + d * 0.006f) + mountains;

                // Inland lakes: basins carved below sea level, filled by the water surface (freshwater).
                float lake = Noise.SmoothStep(0.22f, 0.38f, Noise.Fbm(x / 340f + 51.7f, z / 340f - 23.3f, _nLake, 3))
                             * Noise.SmoothStep(110f, 230f, d) * (1f - mountainMask * Noise.SmoothStep(300f, 600f, d) * 0.9f);
                if (lake > 0f) h = Lerp(h, -2.5f, lake);
            }
            h += Noise.Gradient(x / 23f, z / 23f, _nDetail + 3u) * 0.35f;

            float moisture = Noise.Clamp01(0.5f + 0.6f * Noise.Fbm(x / 620f + 37.1f, z / 620f - 12.4f, _nMoist, 4));
            float temperature = Noise.Clamp01(0.65f - h / 160f + 0.15f * Noise.Fbm(x / 900f, z / 900f, _nTemp, 2));

            Biome biome;
            if (h < -0.15f) biome = d > 60f ? Biome.Lake : Biome.Ocean;
            else if (d < 70f && h < 2.8f) biome = cliff > 0.6f ? Biome.RockyShore : Biome.Beach;
            else if (h > 58f) biome = Biome.Mountain;
            else if (h > 30f) biome = Biome.Highland;
            else if (moisture > 0.53f) biome = Biome.Forest;
            else biome = Biome.Grassland;

            return new TerrainSample
            {
                Height = h, Inland = d, Moisture = moisture, Temperature = temperature, Biome = biome,
                WaterSurface = SeaLevel, FreshWater = biome == Biome.Lake, Forest = biome == Biome.Forest ? Noise.Clamp01(0.6f + (moisture - 0.53f) * 2f) : 0f,
            };
        }

        public float WaterLevel(float x, float z) => SeaLevel;

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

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

        /// <summary>Triangle interpolation matching <see cref="ChunkMeshBuilder"/> triangulation exactly.</summary>
        public static float InterpolateGrid(ChunkData c, float localX, float localZ)
        {
            float gx = localX / c.CellSize, gz = localZ / c.CellSize;
            int ix = Math.Min(Math.Max((int)Math.Floor(gx), 0), c.Resolution - 1);
            int iz = Math.Min(Math.Max((int)Math.Floor(gz), 0), c.Resolution - 1);
            float fx = gx - ix, fz = gz - iz;
            float h00 = c.Heights[c.VertexIndex(ix, iz)];
            float h11 = c.Heights[c.VertexIndex(ix + 1, iz + 1)];
            if (fz > fx)
            {
                float h01 = c.Heights[c.VertexIndex(ix, iz + 1)];
                return h00 + (h11 - h01) * fx + (h01 - h00) * fz;
            }
            float h10 = c.Heights[c.VertexIndex(ix + 1, iz)];
            return h00 + (h10 - h00) * fx + (h11 - h10) * fz;
        }

        public ChunkData GenerateChunk(ChunkCoord coord)
        {
            int res = _s.ChunkResolution;
            float cs = _s.CellSize;
            var data = new ChunkData
            {
                Coord = coord, Resolution = res, CellSize = cs,
                Origin = new Vector3(coord.X * _s.ChunkSize, 0f, coord.Z * _s.ChunkSize),
                Heights = new float[(res + 1) * (res + 1)],
                Biomes = new Biome[(res + 1) * (res + 1)],
                Moisture = new float[(res + 1) * (res + 1)],
                Forest = new float[(res + 1) * (res + 1)],
            };
            for (int z = 0; z <= res; z++)
            for (int x = 0; x <= res; x++)
            {
                var s = Sample(data.Origin.x + x * cs, data.Origin.z + z * cs);
                int i = data.VertexIndex(x, z);
                data.Heights[i] = s.Height;
                data.Biomes[i] = s.Biome;
                data.Moisture[i] = s.Moisture;
                data.Forest[i] = s.Forest;
            }
            data.Features = GenerateFeaturesInternal(coord, data);
            return data;
        }

        public FeatureInstance[] GenerateFeatures(ChunkCoord coord) => GenerateFeaturesInternal(coord, null);

        /// <summary>Generates only one feature layer (cheap; ids identical to full generation).</summary>
        public FeatureInstance[] GenerateFeatures(ChunkCoord coord, FeatureKind only) => GenerateFeaturesInternal(coord, null, only);

        // ----------------------------------------------------------------------------------------------------
        // Feature placement: one jittered grid per category with its own deterministic random stream per chunk.
        // The generated ID depends only on (seed, chunk, kind, cell index) so it survives unrelated changes.
        // ----------------------------------------------------------------------------------------------------

        private struct Layer
        {
            public FeatureKind Kind;
            public float Cell;
            public Layer(FeatureKind k, float cell) { Kind = k; Cell = cell; }
        }

        private static readonly Layer[] Layers =
        {
            new Layer(FeatureKind.Tree, 7f),
            new Layer(FeatureKind.Rock, 15f),
            new Layer(FeatureKind.Bush, 11f),
            new Layer(FeatureKind.BerryBush, 22f),
            new Layer(FeatureKind.FiberPlant, 11f),
            new Layer(FeatureKind.LooseStick, 10f),
            new Layer(FeatureKind.LooseStone, 10f),
            new Layer(FeatureKind.Grass, 3.2f),
            new Layer(FeatureKind.Flower, 6f),
            new Layer(FeatureKind.OreDeposit, 32f),
            new Layer(FeatureKind.WildAnimal, 26f),
        };

        private FeatureInstance[] GenerateFeaturesInternal(ChunkCoord coord, ChunkData data, FeatureKind? only = null)
        {
            var list = new List<FeatureInstance>(512);
            float chunk = _s.ChunkSize;
            float ox = coord.X * chunk, oz = coord.Z * chunk;
            float abundance = Math.Max(0f, _s.ResourceAbundance);

            foreach (var layer in Layers)
            {
                if (only.HasValue && layer.Kind != only.Value) continue;
                int cells = (int)(chunk / layer.Cell);
                float cellSize = chunk / cells;
                var rng = new DeterministicRandom(StableHash.Combine(_s.Seed, StableHash.FromInt(coord.X), StableHash.FromInt(coord.Z), (ulong)layer.Kind, 0xFEA7UL));
                for (int cz = 0; cz < cells; cz++)
                for (int cx = 0; cx < cells; cx++)
                {
                    // Always draw the same number of values per cell so every cell's stream is independent of rejections.
                    float jx = rng.Range(0.12f, 0.88f), jz = rng.Range(0.12f, 0.88f);
                    float roll = rng.NextFloat(), pick = rng.NextFloat(), yaw = rng.Range(0f, 360f), scaleRoll = rng.NextFloat();
                    byte variant = (byte)rng.NextInt(256);

                    float wx = ox + (cx + jx) * cellSize, wz = oz + (cz + jz) * cellSize;
                    var s = Sample(wx, wz);
                    if (s.Height < 0.35f) continue;

                    float p = Density(layer.Kind, s, abundance, out byte species, pick);
                    if (roll >= p) continue;

                    float y = data != null ? InterpolateGrid(data, wx - ox, wz - oz) : SurfaceHeight(wx, wz);
                    if (!IsGentleEnough(layer.Kind, wx, wz, s.Height)) continue;

                    int cellIndex = cz * cells + cx;
                    list.Add(new FeatureInstance
                    {
                        Id = StableHash.Combine(_s.Seed, StableHash.FromInt(coord.X), StableHash.FromInt(coord.Z), (ulong)layer.Kind, (ulong)cellIndex),
                        Kind = layer.Kind,
                        Species = species,
                        VariantSeed = variant,
                        Position = new Vector3(wx, y, wz),
                        Yaw = yaw,
                        Scale = ScaleFor(layer.Kind, scaleRoll),
                        Chunk = coord,
                    });
                }
            }
            return list.ToArray();
        }

        private bool IsGentleEnough(FeatureKind kind, float x, float z, float h)
        {
            if (kind == FeatureKind.Rock) return true;
            float hx = Sample(x + 1.5f, z).Height, hz = Sample(x, z + 1.5f).Height;
            float slope = (Math.Abs(hx - h) + Math.Abs(hz - h)) / 1.5f;
            return slope < (kind == FeatureKind.Tree ? 0.9f : 1.2f);
        }

        private static float ScaleFor(FeatureKind kind, float r)
        {
            switch (kind)
            {
                case FeatureKind.Tree: return 0.85f + r * 0.45f;
                case FeatureKind.Rock: return 0.8f + r * 0.9f;
                case FeatureKind.Grass: return 0.8f + r * 0.6f;
                default: return 0.85f + r * 0.3f;
            }
        }

        private static float Density(FeatureKind kind, in TerrainSample s, float abundance, out byte species, float pick)
        {
            species = 0;
            switch (kind)
            {
                case FeatureKind.Tree:
                    switch (s.Biome)
                    {
                        case Biome.Forest:
                            species = (byte)(pick < 0.55f ? TreeSpecies.Common : pick < 0.82f ? TreeSpecies.Birch : TreeSpecies.Pine);
                            return 0.42f + 0.25f * Noise.Clamp01((s.Moisture - 0.53f) * 4f);
                        case Biome.Grassland: species = (byte)(pick < 0.8f ? TreeSpecies.Common : TreeSpecies.Birch); return 0.04f;
                        case Biome.Highland: species = (byte)TreeSpecies.Pine; return 0.18f;
                        case Biome.Beach: species = (byte)TreeSpecies.Palm; return s.Inland > 12f ? 0.07f : 0f;
                        default: return 0f;
                    }
                case FeatureKind.Rock:
                    species = (byte)(s.Biome == Biome.Forest && pick < 0.6f ? 1 : 0); // 1 = mossy
                    switch (s.Biome)
                    {
                        case Biome.Highland: return 0.45f * abundance;
                        case Biome.Mountain: return 0.55f * abundance;
                        case Biome.RockyShore: return 0.5f * abundance;
                        case Biome.Beach: return 0.06f * abundance;
                        default: return 0.12f * abundance;
                    }
                case FeatureKind.Bush:
                    return s.Biome == Biome.Forest ? 0.35f : s.Biome == Biome.Grassland ? 0.14f : 0f;
                case FeatureKind.BerryBush:
                    return (s.Biome == Biome.Grassland || s.Biome == Biome.Forest) ? 0.22f * abundance : 0f;
                case FeatureKind.FiberPlant:
                    return s.Biome == Biome.Grassland ? 0.3f * abundance : s.Biome == Biome.Forest ? 0.16f * abundance : 0f;
                case FeatureKind.LooseStick:
                    return s.Biome == Biome.Forest ? 0.32f * abundance : s.Biome == Biome.Grassland ? 0.07f * abundance : s.Biome == Biome.Beach ? 0.05f * abundance : 0f;
                case FeatureKind.LooseStone:
                    switch (s.Biome)
                    {
                        case Biome.Beach: case Biome.RockyShore: return 0.18f * abundance;
                        case Biome.Highland: case Biome.Mountain: return 0.25f * abundance;
                        case Biome.Ocean: return 0f;
                        default: return 0.08f * abundance;
                    }
                case FeatureKind.OreDeposit:
                    switch (s.Biome)
                    {
                        case Biome.Mountain:
                            species = (byte)(pick < 0.4f ? OreSpecies.Iron : pick < 0.7f ? OreSpecies.Coal : pick < 0.85f ? OreSpecies.Quartz : OreSpecies.Copper);
                            return 0.55f * abundance;
                        case Biome.Highland:
                            species = (byte)(pick < 0.3f ? OreSpecies.Copper : pick < 0.5f ? OreSpecies.Tin : pick < 0.75f ? OreSpecies.Coal : pick < 0.9f ? OreSpecies.Iron : OreSpecies.Quartz);
                            return 0.45f * abundance;
                        case Biome.RockyShore:
                            species = (byte)(pick < 0.4f ? OreSpecies.Copper : pick < 0.7f ? OreSpecies.Tin : OreSpecies.Quartz);
                            return 0.18f * abundance;
                        case Biome.Beach:
                            species = (byte)(pick < 0.6f ? OreSpecies.Clay : OreSpecies.Quartz);
                            return 0.08f * abundance;
                        case Biome.Grassland:
                        case Biome.Forest:
                            species = (byte)(s.Moisture > 0.55f && pick < 0.35f ? OreSpecies.Clay : pick < 0.5f ? OreSpecies.Copper : pick < 0.62f ? OreSpecies.Tin : pick < 0.86f ? OreSpecies.Iron : OreSpecies.Coal);
                            return 0.15f * abundance;
                        default: return 0f;
                    }
                case FeatureKind.WildAnimal:
                    if (s.Biome != Biome.Grassland && s.Biome != Biome.Forest && s.Biome != Biome.Highland) return 0f;
                    species = (byte)(pick < 0.45f ? AnimalSpecies.Sheep : pick < 0.75f ? AnimalSpecies.Cow : AnimalSpecies.Pig);
                    return s.Biome == Biome.Forest ? 0.09f : 0.16f;
                case FeatureKind.Grass:
                    return s.Biome == Biome.Grassland ? 0.75f : s.Biome == Biome.Forest ? 0.4f : s.Biome == Biome.Highland ? 0.2f : 0f;
                case FeatureKind.Flower:
                    return s.Biome == Biome.Grassland ? 0.22f : s.Biome == Biome.Forest ? 0.05f : 0f;
            }
            return 0f;
        }
    }
}
