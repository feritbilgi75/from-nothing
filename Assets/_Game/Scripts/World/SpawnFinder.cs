using System;
using System.Collections.Generic;
using FromNothing.Core;
using UnityEngine;

namespace FromNothing.World
{
    public struct SpawnResult
    {
        public bool Valid;
        public Vector3 Position;
        public string Report;
    }

    /// <summary>
    /// Finds a deterministic, validated starting location: walkable, near the coast, with wood, stone, fibre and food nearby.
    /// Freshwater validation is pending the hydrology system (see KNOWN_ISSUES.md).
    /// </summary>
    public sealed class SpawnFinder
    {
        public const float ResourceRadius = 45f;
        public const float FoodRadius = 140f;
        public const float FreshwaterRadius = 450f;
        /// <summary>Progression-critical minerals must exist on the connected landmass within this radius.</summary>
        public const float MineralRadius = 1400f;

        private readonly IWorldGenerator _gen;
        private readonly Dictionary<ChunkCoord, FeatureInstance[]> _cache = new Dictionary<ChunkCoord, FeatureInstance[]>();
        private readonly Dictionary<ChunkCoord, FeatureInstance[]> _oreCache = new Dictionary<ChunkCoord, FeatureInstance[]>();

        public SpawnFinder(IWorldGenerator gen) { _gen = gen; }

        public SpawnResult Find()
        {
            var s = _gen.Settings;
            var rng = new DeterministicRandom(StableHash.Combine(s.Seed, 0x5350574EUL /* SPWN */));
            float size = s.WorldSize;
            int rejected = 0, valid = 0;
            SpawnResult best = default; float bestScore = float.MinValue;
            // Scan candidate points in a deterministic order; prefer coastal grassland.
            for (int attempt = 0; attempt < 4000; attempt++)
            {
                float x = rng.Range(size * 0.1f, size * 0.9f), z = rng.Range(size * 0.1f, size * 0.9f);
                var t = _gen.Sample(x, z);
                if (t.Inland < 25f || t.Inland > 260f) continue;
                if (t.Biome != Biome.Grassland && t.Biome != Biome.Forest && t.Biome != Biome.Beach && t.Biome != Biome.Riverbank) continue;
                if (t.Height < 1.2f || t.Height > 22f) continue;
                if (!_gen.IsPeninsula(x, z)) continue;
                if (!IsFlat(x, z)) continue;
                if (Validate(new Vector3(x, 0, z), out string report))
                {
                    float y = _gen.SurfaceHeight(x, z);
                    var cand = new SpawnResult { Valid = true, Position = new Vector3(x, y, z), Report = $"attempt {attempt}, rejected {rejected}; {report}" };
                    // Legacy worlds (v2) keep the first valid spawn so their spawn point never changes.
                    if (s.GeneratorVersion == WorldGenSettings.LegacyGeneratorVersion) return cand;
                    float score = Score(x, z, t);
                    if (!best.Valid || score > bestScore) { best = cand; bestScore = score; best.Report += $"; score {score:F2}"; }
                    if (++valid >= 10) break;
                    continue;
                }
                rejected++;
            }
            if (best.Valid) return best;
            return new SpawnResult { Valid = false, Report = $"No valid spawn after {rejected} validated candidates" };
        }

        /// <summary>Start quality (v3): room to build, fresh water close, coast in view, open ground with woods near.</summary>
        private float Score(float x, float z, in TerrainSample t)
        {
            // buildable: height spread over a 24 m square
            float h0 = _gen.SurfaceHeight(x, z), spread = 0f;
            for (int i = 0; i < 8; i++)
            {
                float ox = ((i % 3) - 1) * 12f, oz = ((i / 3) - 1) * 12f;
                spread = Math.Max(spread, Math.Abs(_gen.SurfaceHeight(x + ox, z + oz) - h0));
            }
            float build = 1f - Math.Min(1f, spread / 4f);
            float water = FindFreshwater(new Vector3(x, 0, z), out float wd) ? 1f - Math.Min(1f, wd / FreshwaterRadius) : 0f;
            float coast = t.Inland > 35f && t.Inland < 170f ? 1f : 0.3f;
            float view = Math.Min(1f, Math.Max(0f, (t.Height - 2f) / 12f)); // a little elevation shows the landscape
            float open = 1f - Math.Abs(t.Forest - 0.3f) * 1.5f;
            return build * 2f + water * 1.5f + coast + view * 0.7f + open * 0.6f;
        }

        private bool IsFlat(float x, float z)
        {
            float h = _gen.SurfaceHeight(x, z);
            for (int i = 0; i < 4; i++)
            {
                float ox = (i & 1) == 0 ? 3f : -3f, oz = (i & 2) == 0 ? 3f : -3f;
                if (Math.Abs(_gen.SurfaceHeight(x + ox, z + oz) - h) > 1.6f) return false;
            }
            return true;
        }

        public bool Validate(Vector3 p, out string report)
        {
            int trees = 0, stone = 0, sticks = 0, fiber = 0, food = 0;
            float r2 = ResourceRadius * ResourceRadius, f2 = FoodRadius * FoodRadius;
            float cs = _gen.Settings.ChunkSize;
            int minX = (int)Math.Floor((p.x - FoodRadius) / cs), maxX = (int)Math.Floor((p.x + FoodRadius) / cs);
            int minZ = (int)Math.Floor((p.z - FoodRadius) / cs), maxZ = (int)Math.Floor((p.z + FoodRadius) / cs);
            for (int cz = minZ; cz <= maxZ; cz++)
            for (int cx = minX; cx <= maxX; cx++)
            {
                var cc = new ChunkCoord(cx, cz);
                if (!_gen.IsChunkInWorld(cc)) continue;
                if (!_cache.TryGetValue(cc, out var feats)) { feats = _gen.GenerateFeatures(cc); _cache[cc] = feats; }
                foreach (var f in feats)
                {
                    float dx = f.Position.x - p.x, dz = f.Position.z - p.z, d2 = dx * dx + dz * dz;
                    if (f.Kind == FeatureKind.BerryBush && d2 < f2) food++;
                    if (d2 > r2) continue;
                    switch (f.Kind)
                    {
                        case FeatureKind.Tree: trees++; break;
                        case FeatureKind.Rock: case FeatureKind.LooseStone: stone++; break;
                        case FeatureKind.LooseStick: sticks++; break;
                        case FeatureKind.FiberPlant: fiber++; break;
                    }
                }
            }
            bool water = FindFreshwater(p, out float waterDist);
            bool local = trees >= 4 && stone >= 4 && sticks >= 2 && fiber >= 2 && food >= 1 && water;
            string minerals = "";
            bool mineralsOk = local && HasMinerals(p, out minerals);
            report = $"trees={trees} stone={stone} sticks={sticks} fiber={fiber} berryBushes={food} freshwater={(water ? waterDist.ToString("F0") + "m" : "none")} minerals[{minerals}]";
            return local && mineralsOk;
        }

        /// <summary>Checks that every ore species needed for progression exists on land within reach.</summary>
        public bool HasMinerals(Vector3 p, out string summary)
        {
            var found = new int[6];
            float cs = _gen.Settings.ChunkSize, r2 = MineralRadius * MineralRadius;
            int minX = (int)Math.Floor((p.x - MineralRadius) / cs), maxX = (int)Math.Floor((p.x + MineralRadius) / cs);
            int minZ = (int)Math.Floor((p.z - MineralRadius) / cs), maxZ = (int)Math.Floor((p.z + MineralRadius) / cs);
            for (int cz = minZ; cz <= maxZ; cz++)
            for (int cx = minX; cx <= maxX; cx++)
            {
                var cc = new ChunkCoord(cx, cz);
                if (!_gen.IsChunkInWorld(cc)) continue;
                if (!_oreCache.TryGetValue(cc, out var feats)) { feats = _gen.GenerateFeatures(cc, FeatureKind.OreDeposit); _oreCache[cc] = feats; }
                foreach (var f in feats)
                {
                    float dx = f.Position.x - p.x, dz = f.Position.z - p.z;
                    if (dx * dx + dz * dz <= r2) found[f.Species]++;
                }
            }
            summary = $"cu={found[0]} sn={found[1]} fe={found[2]} coal={found[3]} clay={found[4]} quartz={found[5]}";
            foreach (int n in found) if (n == 0) return false;
            return true;
        }

        /// <summary>Searches rings around the point for a lake sample (freshwater).</summary>
        public bool FindFreshwater(Vector3 p, out float distance)
        {
            for (float r = 20f; r <= FreshwaterRadius; r += 20f)
            {
                int steps = Math.Max(8, (int)(r / 12f));
                for (int i = 0; i < steps; i++)
                {
                    // Search-only trig: the host computes the spawn and replicates the result, so ULP differences are harmless.
                    float a = (float)(i * 2.0 * Math.PI / steps);
                    float x = p.x + r * (float)Math.Cos(a), z = p.z + r * (float)Math.Sin(a);
                    var s = _gen.Sample(x, z);
                    if (s.Biome == Biome.Lake || (s.FreshWater && s.Height < s.WaterSurface - 0.2f)) { distance = r; return true; }
                }
            }
            distance = 0f;
            return false;
        }
    }
}
