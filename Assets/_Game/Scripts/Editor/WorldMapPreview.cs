using System.IO;
using System.Text;
using FromNothing.World;
using UnityEditor;
using UnityEngine;

namespace FromNothing.EditorTools
{
    /// <summary>
    /// World-generation debug maps. Each row is one seed; columns: biomes (spawn in red), shaded relief, slope,
    /// moisture, woodland density, rivers & lakes (flow accumulation), buildability. Uses the generator selected by
    /// the version (v3 natural geography by default). Menu: From Nothing → World → Render Seed Preview Maps,
    /// or the World Generation Preview window for a single seed.
    /// </summary>
    public static class WorldMapPreview
    {
        public static readonly string[] Columns = { "Biomes", "Relief", "Slope", "Moisture", "Forest", "Hydrology", "Buildable" };

        [MenuItem("From Nothing/World/Render Seed Preview Maps")]
        private static void Menu()
        {
            string report = Render("Logs/FromNothing_SeedMaps.png", new ulong[] { 1, 7919, 424242, 31337 }, 256, WorldGenSettings.CurrentGeneratorVersion);
            Debug.Log(report);
            EditorUtility.RevealInFinder("Logs/FromNothing_SeedMaps.png");
        }

        public static Color BiomeColor(in TerrainSample s)
        {
            Color c;
            switch (s.Biome)
            {
                case Biome.Ocean: c = Color.Lerp(new Color(0.45f, 0.74f, 0.83f), new Color(0.1f, 0.3f, 0.5f), Mathf.Clamp01(-s.Height / 30f)); break;
                case Biome.Lake: c = new Color(0.25f, 0.55f, 0.9f); break;
                case Biome.Beach: c = ChunkMeshBuilder.Sand; break;
                case Biome.RockyShore: c = ChunkMeshBuilder.Rock; break;
                case Biome.Forest: c = Color.Lerp(new Color(0.42f, 0.6f, 0.3f), new Color(0.18f, 0.36f, 0.18f), s.Forest); break;
                case Biome.Highland: c = ChunkMeshBuilder.HighlandGrass * 0.85f; break;
                case Biome.Mountain: c = s.Height > 160 ? new Color(0.85f, 0.85f, 0.85f) : ChunkMeshBuilder.DarkRock; break;
                case Biome.Wetland: c = new Color(0.4f, 0.5f, 0.35f); break;
                case Biome.Riverbank: c = new Color(0.55f, 0.5f, 0.35f); break;
                default: c = ChunkMeshBuilder.Grass; break;
            }
            if (s.Height > 0) c *= 0.75f + 0.25f * Mathf.Clamp01(s.Height / 120f);
            c.a = 1f;
            return c;
        }

        private static Color Ramp(float t) => Color.Lerp(Color.Lerp(new Color(0.1f, 0.15f, 0.4f), new Color(0.2f, 0.7f, 0.4f), Mathf.Clamp01(t * 2f)), new Color(0.95f, 0.9f, 0.3f), Mathf.Clamp01(t * 2f - 1f));

        public static string Render(string path, ulong[] seeds, int n, int version)
        {
            var sb = new StringBuilder();
            int cols = Columns.Length;
            var tex = new Texture2D(n * cols, n * seeds.Length, TextureFormat.RGB24, false);
            for (int si = 0; si < seeds.Length; si++)
            {
                var settings = WorldGenSettings.Default(seeds[si]);
                settings.GeneratorVersion = version;
                var t0 = System.Diagnostics.Stopwatch.StartNew();
                var gen = WorldGenerators.Create(settings);
                long buildMs = t0.ElapsedMilliseconds;
                var nat = gen as NaturalWorldGenerator;
                float size = settings.WorldSize, cell = size / n;
                int row = (seeds.Length - 1 - si) * n;
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float wx = (x + 0.5f) * cell, wz = (y + 0.5f) * cell;
                    var s = gen.Sample(wx, wz);
                    bool wet = s.Height < s.WaterSurface;
                    tex.SetPixel(x, row + y, BiomeColor(s));
                    // relief: hillshade from the NW
                    float hx = gen.Sample(wx + cell, wz).Height - s.Height, hz = gen.Sample(wx, wz + cell).Height - s.Height;
                    float shade = Mathf.Clamp01(0.6f + (-hx + hz) / cell * 1.5f);
                    float hv = Mathf.Clamp01(s.Height / 260f);
                    tex.SetPixel(n + x, row + y, wet ? new Color(0.2f, 0.35f, 0.6f) : new Color(0.35f + hv * 0.6f, 0.45f + hv * 0.4f, 0.3f + hv * 0.6f) * shade);
                    tex.SetPixel(2 * n + x, row + y, wet ? Color.black : Ramp(Mathf.Clamp01(s.Slope / 1.2f)));
                    tex.SetPixel(3 * n + x, row + y, wet ? Color.black : Ramp(s.Moisture));
                    tex.SetPixel(4 * n + x, row + y, wet ? Color.black : Color.Lerp(new Color(0.85f, 0.85f, 0.6f), new Color(0.05f, 0.3f, 0.08f), s.Forest));
                    Color hyd = wet ? (s.FreshWater ? new Color(0.1f, 0.5f, 1f) : new Color(0.05f, 0.1f, 0.3f)) : new Color(0.25f, 0.25f, 0.25f) * (0.5f + hv);
                    if (nat != null && !wet)
                    {
                        int gi = Mathf.Clamp(Mathf.RoundToInt(wx / NaturalWorldGenerator.GridStep), 0, nat.GridSize - 1), gj = Mathf.Clamp(Mathf.RoundToInt(wz / NaturalWorldGenerator.GridStep), 0, nat.GridSize - 1);
                        float acc = Mathf.Clamp01(Mathf.Log(nat.GridAccumulation(gi, gj) + 1f) / 9f);
                        hyd = Color.Lerp(hyd, new Color(0.4f, 0.75f, 1f), acc * acc);
                    }
                    tex.SetPixel(5 * n + x, row + y, hyd);
                    float build = wet ? 0f : 1f - Mathf.Clamp01(s.Slope / 0.25f);
                    tex.SetPixel(6 * n + x, row + y, wet ? Color.black : Color.Lerp(new Color(0.6f, 0.15f, 0.1f), new Color(0.3f, 0.85f, 0.35f), build));
                }
                var sp = new SpawnFinder(gen).Find();
                if (sp.Valid)
                {
                    int px = (int)(sp.Position.x / size * n), py = (int)(sp.Position.z / size * n);
                    for (int c = 0; c < cols; c++)
                    for (int dx = -2; dx <= 2; dx++)
                    for (int dy = -2; dy <= 2; dy++)
                        tex.SetPixel(c * n + Mathf.Clamp(px + dx, 0, n - 1), row + Mathf.Clamp(py + dy, 0, n - 1), Color.red);
                }
                string extra = nat != null ? $" rivers={nat.RiverSegmentCount} lakeCells={nat.LakeCellCount}" : "";
                sb.AppendLine($"seed {seeds[si]} v{version}: build {buildMs} ms{extra}; spawnValid={sp.Valid} {sp.Report}");
            }
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            return sb.ToString();
        }
    }

    /// <summary>Single-seed preview window (seed + generator version → the debug map strip).</summary>
    public sealed class WorldGenPreviewWindow : EditorWindow
    {
        private string _seed = "777";
        private int _version = WorldGenSettings.CurrentGeneratorVersion;
        private Texture2D _tex;
        private string _report = "";

        [MenuItem("From Nothing/World/World Generation Preview…")]
        private static void Open() => GetWindow<WorldGenPreviewWindow>("World Gen Preview");

        private void OnGUI()
        {
            _seed = EditorGUILayout.TextField("Seed", _seed);
            _version = EditorGUILayout.IntPopup("Generator", _version, new[] { "v2 (legacy)", "v3 (natural geography)" }, new[] { 2, 3 });
            if (GUILayout.Button("Generate maps") && ulong.TryParse(_seed, out ulong seed))
            {
                const string path = "Logs/FromNothing_WorldGenPreview.png";
                _report = WorldMapPreview.Render(path, new[] { seed }, 256, _version);
                if (_tex == null) _tex = new Texture2D(2, 2);
                _tex.LoadImage(File.ReadAllBytes(path));
            }
            EditorGUILayout.LabelField(string.Join(" · ", WorldMapPreview.Columns));
            EditorGUILayout.HelpBox(_report, MessageType.None);
            if (_tex != null) GUILayout.Label(_tex, GUILayout.MaxWidth(position.width - 10), GUILayout.MaxHeight((position.width - 10) / WorldMapPreview.Columns.Length));
        }
    }
}
