using System.Collections.Generic;
using System.Linq;
using FromNothing.Core;
using FromNothing.World;
using NUnit.Framework;
using UnityEngine;

namespace FromNothing.Tests
{
    /// <summary>Natural geography generator (v3). Results are recorded in WORLD_GENERATION_TEST_REPORT.md.</summary>
    public class WorldGenerationV3Tests
    {
        private static readonly Dictionary<ulong, NaturalWorldGenerator> Cache = new Dictionary<ulong, NaturalWorldGenerator>();

        private static NaturalWorldGenerator Gen(ulong seed)
        {
            if (!Cache.TryGetValue(seed, out var g)) Cache[seed] = g = new NaturalWorldGenerator(WorldGenSettings.Default(seed));
            return g;
        }

        private static IEnumerable<ulong> Seeds(int n) { for (ulong i = 1; i <= (ulong)n; i++) yield return i * 104729UL + 17UL; }

        [Test]
        public void NewWorlds_UseGeneratorV3_AndLegacyStaysV2()
        {
            Assert.AreEqual(3, WorldGenSettings.Default(1).GeneratorVersion);
            Assert.IsInstanceOf<NaturalWorldGenerator>(WorldGenerators.Create(WorldGenSettings.Default(1)));
            var legacy = WorldGenSettings.Default(1); legacy.GeneratorVersion = 2;
            Assert.IsInstanceOf<WorldGenerator>(WorldGenerators.Create(legacy));
        }

        [Test]
        public void Determinism_SameSeedSameChunk_IndependentOfOrder()
        {
            var a = new NaturalWorldGenerator(WorldGenSettings.Default(555));
            var b = new NaturalWorldGenerator(WorldGenSettings.Default(555));
            // b generates a neighbour first: results must not depend on order
            b.GenerateChunk(new ChunkCoord(17, 15));
            var ca = a.GenerateChunk(new ChunkCoord(16, 15));
            var cb = b.GenerateChunk(new ChunkCoord(16, 15));
            CollectionAssert.AreEqual(ca.Heights, cb.Heights);
            Assert.AreEqual(ca.Features.Length, cb.Features.Length);
            for (int i = 0; i < ca.Features.Length; i++) Assert.AreEqual(ca.Features[i].Id, cb.Features[i].Id);
            var only = a.GenerateFeatures(new ChunkCoord(16, 15), FeatureKind.Tree).Select(f => f.Id).ToArray();
            CollectionAssert.AreEqual(ca.Features.Where(f => f.Kind == FeatureKind.Tree).Select(f => f.Id).ToArray(), only);
        }

        [Test]
        public void DifferentSeeds_DifferentLayouts()
        {
            var g1 = Gen(Seeds(2).First()); var g2 = Gen(Seeds(2).Last());
            int differing = 0;
            for (int i = 0; i < 64; i++)
            {
                float x = 200 + (i % 8) * 480, z = 200 + (i / 8) * 480;
                if ((g1.Sample(x, z).Height > 0) != (g2.Sample(x, z).Height > 0)) differing++;
            }
            Assert.Greater(differing, 6);
        }

        [Test]
        public void ChunkBoundaries_AreSeamless()
        {
            var g = Gen(777);
            var left = g.GenerateChunk(new ChunkCoord(14, 16));
            var right = g.GenerateChunk(new ChunkCoord(15, 16));
            int res = left.Resolution;
            for (int i = 0; i <= res; i++) Assert.AreEqual(left.Heights[left.VertexIndex(res, i)], right.Heights[right.VertexIndex(0, i)], 0f);
        }

        [Test]
        public void Geography_HasRelief_Rivers_AndAConnectedPeninsula_Over20Seeds()
        {
            var problems = new List<string>();
            foreach (var seed in Seeds(20))
            {
                var g = Gen(seed);
                int n = g.GridSize; float max = float.MinValue; double sum = 0, sum2 = 0; int land = 0;
                for (int j = 0; j < n; j += 2)
                for (int i = 0; i < n; i += 2)
                {
                    float h = g.GridElevation(i, j);
                    if (float.IsNaN(h) || float.IsInfinity(h)) { problems.Add($"{seed}: invalid height"); goto next; }
                    if (!g.GridIsLand(i, j)) continue;
                    land++; sum += h; sum2 += h * h; max = Mathf.Max(max, h);
                }
                double mean = sum / land, sd = System.Math.Sqrt(sum2 / land - mean * mean);
                if (max < 80f || max > 420f) problems.Add($"{seed}: max height {max:F0} m");
                if (sd < 10f) problems.Add($"{seed}: too flat (sd {sd:F1} m)");
                if (!g.RiversFlowDownhill(out string rr)) problems.Add($"{seed}: {rr}");
                if (g.RiverSegmentCount < 30) problems.Add($"{seed}: few rivers ({g.RiverSegmentCount} segments)");
                next:;
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void Vegetation_IsDryLand_Temperate_AndSpaced()
        {
            var g = Gen(2024);
            for (int cz = 14; cz < 19; cz++)
            for (int cx = 14; cx < 19; cx++)
            {
                var c = new ChunkCoord(cx, cz);
                if (!g.IsChunkInWorld(c)) continue;
                var trees = new List<Vector3>();
                foreach (var f in g.GenerateFeatures(c))
                {
                    var s = g.Sample(f.Position.x, f.Position.z);
                    Assert.GreaterOrEqual(s.Height, s.WaterSurface, $"{f.Kind} under water at {f.Position}");
                    if (f.Kind != FeatureKind.Tree) continue;
                    Assert.AreNotEqual((byte)TreeSpecies.Palm, f.Species, "no palms in temperate v3 worlds");
                    trees.Add(f.Position);
                }
                for (int i = 0; i < trees.Count; i++)
                for (int k = i + 1; k < trees.Count; k++)
                    Assert.Greater(Vector2.Distance(new Vector2(trees[i].x, trees[i].z), new Vector2(trees[k].x, trees[k].z)), 0.8f, "trees overlap");
            }
        }

        [Test]
        public void Spawn_IsValid_Dry_AndOnConnectedLand_Over20Seeds()
        {
            var failures = new List<string>();
            foreach (var seed in Seeds(20))
            {
                var g = Gen(seed);
                var r = new SpawnFinder(g).Find();
                if (!r.Valid) { failures.Add($"seed {seed}: {r.Report}"); continue; }
                var s = g.Sample(r.Position.x, r.Position.z);
                if (s.Height < s.WaterSurface + 0.3f) failures.Add($"seed {seed}: spawn in water");
                // the peninsula reaches the mainland over land (grid flood fill)
                int n = g.GridSize;
                int si = Mathf.RoundToInt(r.Position.x / NaturalWorldGenerator.GridStep), sj = Mathf.RoundToInt(r.Position.z / NaturalWorldGenerator.GridStep);
                var seen = new bool[n * n]; var q = new Queue<int>(); q.Enqueue(sj * n + si); seen[sj * n + si] = true;
                bool mainland = false;
                while (q.Count > 0 && !mainland)
                {
                    int k = q.Dequeue(); int i = k % n, j = k / n;
                    if (!g.IsPeninsula(i * NaturalWorldGenerator.GridStep, j * NaturalWorldGenerator.GridStep)) mainland = true;
                    for (int d = 0; d < 4; d++)
                    {
                        int ni = i + (d == 0 ? 1 : d == 1 ? -1 : 0), nj = j + (d == 2 ? 1 : d == 3 ? -1 : 0);
                        if (ni < 0 || nj < 0 || ni >= n || nj >= n) continue;
                        int nk = nj * n + ni;
                        if (seen[nk] || !g.GridIsLand(ni, nj)) continue;
                        seen[nk] = true; q.Enqueue(nk);
                    }
                }
                if (!mainland) failures.Add($"seed {seed}: peninsula not connected to the mainland");
            }
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }
    }
}
