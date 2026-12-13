using System;
using FromNothing.Core;
using UnityEngine;

namespace FromNothing.World
{
    /// <summary>Plain mesh arrays (thread-safe to build off the main thread).</summary>
    public sealed class MeshArrays
    {
        public Vector3[] Vertices;
        public Vector3[] Normals;
        /// <summary>rgb = subtle colour variation (≈1 = texture as authored), a = moisture.</summary>
        public Color32[] Colors;
        /// <summary>Terrain layer weights: (grass, forest floor, dry sand, wet sand).</summary>
        public Vector4[] Weights0;
        /// <summary>Terrain layer weights: (rock, mud, snow, sea floor).</summary>
        public Vector4[] Weights1;
        public int[] Indices;
    }

    /// <summary>
    /// Builds smooth-shaded, indexed terrain with per-vertex material weights for the PBR terrain shader.
    /// Triangulation is the single source of truth used by <see cref="WorldGenerator.InterpolateGrid"/> so placed
    /// objects sit exactly on the rendered surface. Normals on chunk borders use <c>heightAt</c> (world-space surface
    /// height) for the outside neighbours so neighbouring chunks shade seamlessly.
    /// </summary>
    public static class ChunkMeshBuilder
    {
        // Palette (sRGB): still used by the world-map preview and as the art-direction reference colours.
        public static readonly Color Grass = Hex(0x83975B);
        public static readonly Color ForestFloor = Hex(0x526C38);
        public static readonly Color Sand = Hex(0xD4C3A2);
        public static readonly Color WetSand = Hex(0xB8A682);
        public static readonly Color SeaFloor = Hex(0x8FA89A);
        public static readonly Color DeepFloor = Hex(0x467F91);
        public static readonly Color Rock = Hex(0x8C918F);
        public static readonly Color DarkRock = Hex(0x6F7370);
        public static readonly Color HighlandGrass = Hex(0x93A06A);
        public static readonly Color Snow = Hex(0xF1F2EE);

        public static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

        /// <param name="step">Vertex stride (1 = full detail, 2/4 = lower LOD). Must divide the chunk resolution.</param>
        /// <param name="heightAt">World-space surface height, used only for normals on the chunk border (optional).</param>
        public static MeshArrays Build(ChunkData c, int step = 1, Func<float, float, float> heightAt = null)
        {
            int res = c.Resolution;
            if (step < 1 || res % step != 0) throw new ArgumentException("Invalid LOD step", nameof(step));
            int cells = res / step;
            int side = cells + 1;
            int vcount = side * side;
            var verts = new Vector3[vcount];
            var normals = new Vector3[vcount];
            var colors = new Color32[vcount];
            var w0 = new Vector4[vcount];
            var w1 = new Vector4[vcount];
            var indices = new int[cells * cells * 6];
            float cs = c.CellSize;

            for (int j = 0; j < side; j++)
            for (int i = 0; i < side; i++)
            {
                int x = i * step, z = j * step;
                int vi = j * side + i;
                verts[vi] = P(c, x, z);
                normals[vi] = Normal(c, x, z, step, heightAt);
            }
            for (int j = 0; j < side; j++)
            for (int i = 0; i < side; i++)
            {
                int vi = j * side + i;
                Weights(c, i * step, j * step, verts[vi].y, normals[vi].y, out w0[vi], out w1[vi]);
                float m = c.Moisture[c.VertexIndex(i * step, j * step)];
                colors[vi] = new Color32(255, 255, 255, (byte)(Noise.Clamp01(m) * 255f));
            }

            int t = 0;
            for (int j = 0; j < cells; j++)
            for (int i = 0; i < cells; i++)
            {
                int v00 = j * side + i, v10 = v00 + 1, v01 = v00 + side, v11 = v01 + 1;
                // Triangle A: (00, 01, 11)  Triangle B: (00, 11, 10)  -- must match InterpolateGrid.
                indices[t++] = v00; indices[t++] = v01; indices[t++] = v11;
                indices[t++] = v00; indices[t++] = v11; indices[t++] = v10;
            }
            return new MeshArrays { Vertices = verts, Normals = normals, Colors = colors, Weights0 = w0, Weights1 = w1, Indices = indices };
        }

        private static Vector3 P(ChunkData c, int x, int z) => new Vector3(x * c.CellSize, c.Heights[c.VertexIndex(x, z)], z * c.CellSize);

        private static float H(ChunkData c, int x, int z, Func<float, float, float> heightAt)
        {
            int res = c.Resolution;
            if (x >= 0 && z >= 0 && x <= res && z <= res) return c.Heights[c.VertexIndex(x, z)];
            if (heightAt != null) return heightAt(c.Origin.x + x * c.CellSize, c.Origin.z + z * c.CellSize);
            return c.Heights[c.VertexIndex(Math.Max(0, Math.Min(res, x)), Math.Max(0, Math.Min(res, z)))];
        }

        /// <summary>Central-difference normal; identical on both sides of a chunk border when heightAt is given.</summary>
        private static Vector3 Normal(ChunkData c, int x, int z, int step, Func<float, float, float> heightAt)
        {
            float hl = H(c, x - step, z, heightAt), hr = H(c, x + step, z, heightAt);
            float hd = H(c, x, z - step, heightAt), hu = H(c, x, z + step, heightAt);
            float d = 2f * step * c.CellSize;
            return new Vector3(hl - hr, d, hd - hu).normalized;
        }

        private static void Weights(ChunkData c, int x, int z, float h, float ny, out Vector4 w0, out Vector4 w1)
        {
            int vi = c.VertexIndex(x, z);
            Biome b = c.Biomes[vi];
            float moisture = c.Moisture[vi];
            float forestCover = c.Forest != null ? c.Forest[vi] : (b == Biome.Forest ? 0.7f : 0f);
            float grass = 0, forest = 0, sand = 0, wet = 0, rock = 0, mud = 0, snow = 0, sea = 0;
            switch (b)
            {
                case Biome.Ocean:
                    wet = Noise.SmoothStep(-2.5f, -0.6f, h);
                    sea = 1f - wet;
                    break;
                case Biome.Lake:
                    mud = Noise.SmoothStep(-1.5f, 0f, h);
                    sea = 1f - mud;
                    break;
                case Biome.Beach:
                    wet = Noise.SmoothStep(1.4f, 0.5f, h);
                    sand = 1f - wet;
                    break;
                case Biome.RockyShore:
                    rock = 0.75f; wet = 0.25f;
                    break;
                case Biome.Forest:
                    // leaf litter under the canopy, grass only where it opens up
                    forest = c.Forest != null ? Noise.SmoothStep(0.4f, 0.75f, forestCover) * 0.85f + 0.15f : Noise.Clamp01(0.55f + (moisture - 0.5f) * 2.5f);
                    grass = 1f - forest;
                    break;
                case Biome.Highland:
                    grass = 0.65f; rock = 0.2f; forest = 0.15f; // thin mountain soil
                    break;
                case Biome.Riverbank:
                    mud = 0.45f; wet = 0.2f; grass = 0.35f; // mud and gravelly wet margins
                    break;
                case Biome.Wetland:
                    mud = 0.4f; grass = 0.35f; forest = 0.25f;
                    break;
                case Biome.Mountain:
                    snow = Noise.SmoothStep(86f, 96f, h);
                    rock = 1f - snow;
                    break;
                default:
                    // Meadow; forest edges pick up litter, damp lowland a little too.
                    forest = Noise.Clamp01((moisture - 0.6f) * 1.5f + Noise.SmoothStep(0.25f, 0.5f, forestCover) * 0.45f);
                    grass = 1f - forest;
                    break;
            }
            // Steep faces read as exposed rock (not under water).
            if (b != Biome.Ocean && b != Biome.Lake)
            {
                float steep = Noise.SmoothStep(0.86f, 0.70f, ny);
                if (steep > 0f)
                {
                    float keep = 1f - steep;
                    grass *= keep; forest *= keep; sand *= keep; wet *= keep; mud *= keep; snow *= keep;
                    rock = rock * keep + steep;
                }
            }
            w0 = new Vector4(grass, forest, sand, wet);
            w1 = new Vector4(rock, mud, snow, sea);
        }
    }
}
