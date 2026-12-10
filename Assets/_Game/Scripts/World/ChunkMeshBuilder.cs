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
        public Color32[] Colors;
        public int[] Indices;
    }

    /// <summary>
    /// Builds flat-shaded, vertex-coloured low-poly terrain. Triangulation is the single source of truth used by
    /// <see cref="WorldGenerator.InterpolateGrid"/> so placed objects sit exactly on the rendered surface.
    /// </summary>
    public static class ChunkMeshBuilder
    {
        // Palette (sRGB). See ARCHITECTURE.md / art direction.
        public static readonly Color Grass = Hex(0x9AB86B);
        public static readonly Color ForestFloor = Hex(0x7FA45C);
        public static readonly Color Sand = Hex(0xE3D3A4);
        public static readonly Color WetSand = Hex(0xCDBB8C);
        public static readonly Color SeaFloor = Hex(0x9CC2AE);
        public static readonly Color DeepFloor = Hex(0x6E9FA6);
        public static readonly Color Rock = Hex(0x9C978E);
        public static readonly Color DarkRock = Hex(0x85827C);
        public static readonly Color HighlandGrass = Hex(0xA9B677);
        public static readonly Color Snow = Hex(0xF1F2EE);

        public static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

        /// <param name="step">Vertex stride (1 = full detail, 2/4 = lower LOD). Must divide the chunk resolution.</param>
        public static MeshArrays Build(ChunkData c, int step = 1)
        {
            int res = c.Resolution;
            if (step < 1 || res % step != 0) throw new ArgumentException("Invalid LOD step", nameof(step));
            int cells = res / step;
            int triCount = cells * cells * 2;
            var verts = new Vector3[triCount * 3];
            var normals = new Vector3[triCount * 3];
            var colors = new Color32[triCount * 3];
            var indices = new int[triCount * 3];
            int v = 0;
            float cs = c.CellSize;

            for (int z = 0; z < res; z += step)
            for (int x = 0; x < res; x += step)
            {
                Vector3 p00 = P(c, x, z), p10 = P(c, x + step, z), p01 = P(c, x, z + step), p11 = P(c, x + step, z + step);
                // Triangle A: (00, 01, 11)  Triangle B: (00, 11, 10)  -- must match InterpolateGrid.
                AddTri(c, ref v, verts, normals, colors, indices, p00, p01, p11, x, z, step, 0);
                AddTri(c, ref v, verts, normals, colors, indices, p00, p11, p10, x, z, step, 1);
            }
            return new MeshArrays { Vertices = verts, Normals = normals, Colors = colors, Indices = indices };
        }

        private static Vector3 P(ChunkData c, int x, int z) => new Vector3(x * c.CellSize, c.Heights[c.VertexIndex(x, z)], z * c.CellSize);

        private static void AddTri(ChunkData c, ref int v, Vector3[] verts, Vector3[] normals, Color32[] colors, int[] indices,
            Vector3 a, Vector3 b, Vector3 d, int x, int z, int step, int half)
        {
            Vector3 n = Vector3.Cross(b - a, d - a).normalized;
            Color col = TriangleColor(c, x, z, step, half, (a.y + b.y + d.y) / 3f, n.y);
            Color32 c32 = col.linear; // project uses linear colour space; shader consumes linear vertex colour
            for (int k = 0; k < 3; k++) { normals[v + k] = n; colors[v + k] = c32; indices[v + k] = v + k; }
            verts[v] = a; verts[v + 1] = b; verts[v + 2] = d;
            v += 3;
        }

        private static Color TriangleColor(ChunkData c, int x, int z, int step, int half, float h, float ny)
        {
            int cx = Math.Min(x + (half == 0 ? 0 : step), c.Resolution);
            int cz = Math.Min(z + (half == 0 ? step : 0), c.Resolution);
            int vi = c.VertexIndex(cx, cz);
            Biome b = c.Biomes[vi];
            float moisture = c.Moisture[vi];

            Color col;
            switch (b)
            {
                case Biome.Lake:
                    col = Color.Lerp(WetSand, SeaFloor, Noise.Clamp01(-h / 2f));
                    break;
                case Biome.Ocean:
                    col = h > -1.2f ? WetSand : Color.Lerp(SeaFloor, DeepFloor, Noise.Clamp01((-h - 2f) / 18f));
                    break;
                case Biome.Beach: col = h < 0.9f ? WetSand : Sand; break;
                case Biome.RockyShore: col = Rock; break;
                case Biome.Forest: col = Color.Lerp(Grass, ForestFloor, Noise.Clamp01((moisture - 0.5f) * 5f)); break;
                case Biome.Highland: col = HighlandGrass; break;
                case Biome.Mountain: col = h > 92f ? Snow : DarkRock; break;
                default: col = Grass; break;
            }
            // Steep faces read as exposed rock.
            if (b != Biome.Ocean && b != Biome.Lake && ny < 0.78f) col = Color.Lerp(col, h > 40f ? DarkRock : Rock, Noise.Clamp01((0.78f - ny) * 6f));

            // Subtle per-triangle variation so large flat areas do not look procedural/banded.
            uint hsh = StableHash.Lattice(c.Coord.X * 4096 + x * 2 + half, c.Coord.Z * 4096 + z, 0xC0105u);
            float jitter = ((hsh & 1023u) / 1023f - 0.5f) * 0.035f;
            return new Color(Noise.Clamp01(col.r + jitter), Noise.Clamp01(col.g + jitter), Noise.Clamp01(col.b + jitter * 0.8f), 1f);
        }
    }
}
