using System.Collections.Generic;
using System.Linq;
using FromNothing.Core;
using FromNothing.World;
using NUnit.Framework;
using UnityEngine;

namespace FromNothing.Tests
{
    public class WorldGenerationTests
    {
        // Legacy generator (v2) — these tests pin its behaviour so old saves keep regenerating identically.
        private static WorldGenerator Gen(ulong seed)
        {
            var s = WorldGenSettings.Default(seed);
            s.GeneratorVersion = WorldGenSettings.LegacyGeneratorVersion;
            return new WorldGenerator(s);
        }

        [Test]
        public void SameSeed_ProducesIdenticalChunks()
        {
            var a = Gen(12345).GenerateChunk(new ChunkCoord(15, 14));
            var b = Gen(12345).GenerateChunk(new ChunkCoord(15, 14));
            CollectionAssert.AreEqual(a.Heights, b.Heights);
            Assert.AreEqual(a.Features.Length, b.Features.Length);
            for (int i = 0; i < a.Features.Length; i++)
            {
                Assert.AreEqual(a.Features[i].Id, b.Features[i].Id);
                Assert.AreEqual(a.Features[i].Position, b.Features[i].Position);
            }
        }

        [Test]
        public void DifferentSeeds_ProduceDifferentGeography()
        {
            int differing = 0;
            var g1 = Gen(1); var g2 = Gen(2);
            for (int i = 0; i < 64; i++)
            {
                float x = 200 + (i % 8) * 480, z = 200 + (i / 8) * 480;
                bool land1 = g1.Sample(x, z).Height > 0, land2 = g2.Sample(x, z).Height > 0;
                if (land1 != land2) differing++;
            }
            Assert.Greater(differing, 6, "Land/sea layout should differ meaningfully between seeds");
        }

        [Test]
        public void ChunkBoundaries_AreSeamless()
        {
            var g = Gen(777);
            var left = g.GenerateChunk(new ChunkCoord(10, 12));
            var right = g.GenerateChunk(new ChunkCoord(11, 12));
            var up = g.GenerateChunk(new ChunkCoord(10, 13));
            int res = left.Resolution;
            for (int i = 0; i <= res; i++)
            {
                Assert.AreEqual(left.Heights[left.VertexIndex(res, i)], right.Heights[right.VertexIndex(0, i)], 0f);
                Assert.AreEqual(left.Heights[left.VertexIndex(i, res)], up.Heights[up.VertexIndex(i, 0)], 0f);
            }
        }

        [Test]
        public void FeatureIds_AreStableAndUnique()
        {
            var g = Gen(4242);
            var ids = new HashSet<ulong>();
            for (int cz = 12; cz < 18; cz++)
            for (int cx = 12; cx < 18; cx++)
            foreach (var f in g.GenerateFeatures(new ChunkCoord(cx, cz)))
                Assert.IsTrue(ids.Add(f.Id), $"Duplicate feature id {f.Id}");
            Assert.Greater(ids.Count, 100);

            // Regenerating a single chunk in isolation gives the same ids (no dependence on generation order).
            var again = Gen(4242).GenerateFeatures(new ChunkCoord(15, 15)).Select(f => f.Id);
            foreach (var id in again) Assert.IsTrue(ids.Contains(id));
        }

        [Test]
        public void FeaturesSitOnRenderedSurface()
        {
            var g = Gen(99);
            var c = g.GenerateChunk(new ChunkCoord(16, 15));
            foreach (var f in c.Features.Take(200))
                Assert.AreEqual(g.SurfaceHeight(f.Position.x, f.Position.z), f.Position.y, 0.01f);
        }

        [Test]
        public void SpawnIsValid_AcrossManySeeds()
        {
            var failures = new List<string>();
            for (ulong seed = 1; seed <= 40; seed++)
            {
                var gen = Gen(seed * 7919UL);
                var r = new SpawnFinder(gen).Find();
                if (!r.Valid) { failures.Add($"seed {seed * 7919UL}: {r.Report}"); continue; }
                Assert.Greater(r.Position.y, 0.5f, $"seed {seed}: spawn underwater");
            }
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [Test]
        public void LayerFilteredGeneration_MatchesFullGeneration()
        {
            var g = Gen(31337);
            var c = new ChunkCoord(14, 20);
            var full = g.GenerateFeatures(c).Where(f => f.Kind == FeatureKind.OreDeposit).Select(f => f.Id).ToList();
            var only = g.GenerateFeatures(c, FeatureKind.OreDeposit).Select(f => f.Id).ToList();
            CollectionAssert.AreEqual(full, only);
        }

        [Test]
        public void Settings_RejectUnsupportedGeneratorVersion()
        {
            var s = WorldGenSettings.Default(1);
            s.GeneratorVersion = 999;
            Assert.Throws<System.NotSupportedException>(() => new WorldGenerator(s));
        }

        [Test]
        public void MeshTriangulation_MatchesInterpolation()
        {
            var c = Gen(5).GenerateChunk(new ChunkCoord(16, 16));
            var mesh = ChunkMeshBuilder.Build(c);
            Assert.AreEqual((c.Resolution + 1) * (c.Resolution + 1), mesh.Vertices.Length);
            Assert.AreEqual(c.Resolution * c.Resolution * 6, mesh.Indices.Length);
            // Centroid of every 37th triangle must lie on the interpolated surface.
            for (int t = 0; t < mesh.Indices.Length / 3; t += 37)
            {
                var a = mesh.Vertices[mesh.Indices[t * 3]]; var b = mesh.Vertices[mesh.Indices[t * 3 + 1]]; var d = mesh.Vertices[mesh.Indices[t * 3 + 2]];
                var centroid = (a + b + d) / 3f;
                Assert.AreEqual(centroid.y, WorldGenerator.InterpolateGrid(c, centroid.x, centroid.z), 0.001f);
            }
            // Material weights are normalised.
            for (int v = 0; v < mesh.Vertices.Length; v += 53)
            {
                float sum = Vector4.Dot(mesh.Weights0[v], Vector4.one) + Vector4.Dot(mesh.Weights1[v], Vector4.one);
                Assert.AreEqual(1f, sum, 0.01f);
            }
        }

        [Test]
        public void TerrainNormals_MatchAcrossChunkBorder()
        {
            var g = Gen(5);
            var a = g.GenerateChunk(new ChunkCoord(16, 16));
            var b = g.GenerateChunk(new ChunkCoord(17, 16));
            var ma = ChunkMeshBuilder.Build(a, 1, g.SurfaceHeight);
            var mb = ChunkMeshBuilder.Build(b, 1, g.SurfaceHeight);
            int side = a.Resolution + 1;
            for (int j = 0; j < side; j += 7)
            {
                var na = ma.Normals[j * side + a.Resolution];
                var nb = mb.Normals[j * side];
                Assert.Less(Vector3.Angle(na, nb), 0.5f, $"row {j}");
            }
        }

        [Test]
        public void DeterministicRandom_IsReproducible()
        {
            var a = new DeterministicRandom(42); var b = new DeterministicRandom(42);
            for (int i = 0; i < 1000; i++) Assert.AreEqual(a.NextULong(), b.NextULong());
            Assert.AreEqual(StableHash.FromString("stone_axe"), StableHash.FromString("stone_axe"));
            Assert.AreNotEqual(StableHash.FromString("stone_axe"), StableHash.FromString("stone_pickaxe"));
        }
    }
}
