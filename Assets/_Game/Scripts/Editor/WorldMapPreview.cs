using System.IO;
using System.Text;
using FromNothing.World;
using UnityEditor;
using UnityEngine;

namespace FromNothing.EditorTools
{
    /// <summary>Renders top-down biome maps for seeds, with the validated spawn marked in red.</summary>
    public static class WorldMapPreview
    {
        [MenuItem("From Nothing/World/Render Seed Preview Maps")]
        private static void Menu()
        {
            string report = Render("Logs/FromNothing_SeedMaps.png", new ulong[] { 1, 7919, 424242, 31337 }, 256);
            Debug.Log(report);
            EditorUtility.RevealInFinder("Logs/FromNothing_SeedMaps.png");
        }

        public static Color BiomeColor(in TerrainSample s)
        {
            Color c;
            switch (s.Biome)
            {
                case Biome.Ocean: c = Color.Lerp(new Color(0.45f, 0.74f, 0.83f), new Color(0.1f, 0.3f, 0.5f), Mathf.Clamp01(-s.Height / 30f)); break;
                case Biome.Lake: c = new Color(0.3f, 0.62f, 0.86f); break;
                case Biome.Beach: c = ChunkMeshBuilder.Sand; break;
                case Biome.RockyShore: c = ChunkMeshBuilder.Rock; break;
                case Biome.Forest: c = new Color(0.35f, 0.55f, 0.3f); break;
                case Biome.Highland: c = ChunkMeshBuilder.HighlandGrass * 0.85f; break;
                case Biome.Mountain: c = s.Height > 92 ? Color.white : ChunkMeshBuilder.DarkRock; break;
                default: c = ChunkMeshBuilder.Grass; break;
            }
            if (s.Height > 0) c *= 0.75f + 0.25f * Mathf.Clamp01(s.Height / 80f);
            c.a = 1f;
            return c;
        }

        public static string Render(string path, ulong[] seeds, int n)
        {
            var sb = new StringBuilder();
            var tex = new Texture2D(n * seeds.Length, n, TextureFormat.RGB24, false);
            for (int si = 0; si < seeds.Length; si++)
            {
                var gen = new WorldGenerator(WorldGenSettings.Default(seeds[si]));
                float size = gen.Settings.WorldSize;
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    tex.SetPixel(si * n + x, y, BiomeColor(gen.Sample((x + 0.5f) * size / n, (y + 0.5f) * size / n)));
                var sp = new SpawnFinder(gen).Find();
                if (sp.Valid)
                {
                    int px = (int)(sp.Position.x / size * n), py = (int)(sp.Position.z / size * n);
                    for (int dx = -2; dx <= 2; dx++)
                    for (int dy = -2; dy <= 2; dy++)
                        tex.SetPixel(si * n + Mathf.Clamp(px + dx, 0, n - 1), Mathf.Clamp(py + dy, 0, n - 1), Color.red);
                }
                sb.AppendLine($"seed {seeds[si]}: spawnValid={sp.Valid} {sp.Report}");
            }
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            return sb.ToString();
        }
    }
}
