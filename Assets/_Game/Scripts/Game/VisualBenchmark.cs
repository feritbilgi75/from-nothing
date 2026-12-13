#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using FromNothing.Core;
using FromNothing.World;
using Unity.Profiling;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// Reproducible rendering benchmark on the real procedural game (development only). For one seed it starts a
    /// singleplayer world, derives representative viewpoints deterministically from the generator (coast, forest
    /// interior, open meadow, elevated view, spawn/settlement), teleports the local player there, forces the time of
    /// day (via the replicated world clock) and clear weather, waits for streaming, then renders the gameplay
    /// camera at a fixed resolution and records frame timing, draw calls and SetPass calls.
    /// Same seed + same code = same camera transforms, so baseline and improved captures are directly comparable.
    /// </summary>
    public sealed class VisualBenchmark : MonoBehaviour
    {
        public struct View { public string Name; public Vector3 Position; public float Yaw, Pitch; }

        public static VisualBenchmark Active { get; private set; }
        public static string LastReport { get; private set; } = "";
        public bool Done { get; private set; }
        /// <summary>Editor: exit Play Mode when the run is written (default).</summary>
        public static bool StopPlayWhenDone = true;

        private ulong _seed;
        private string _outDir, _label;
        private float[] _times;
        private int _width, _height;
        private readonly StringBuilder _log = new StringBuilder();

        /// <summary>Runs from the main menu in Play Mode. times: time-of-day values (0.5 noon, 0.25 sunrise...).</summary>
        public static VisualBenchmark Run(ulong seed, string outDir, string label, float[] times, int width = 1600, int height = 900)
        {
            if (Active != null) Destroy(Active.gameObject);
            var go = new GameObject("VisualBenchmark");
            var b = go.AddComponent<VisualBenchmark>();
            b._seed = seed; b._outDir = outDir; b._label = label; b._times = times; b._width = width; b._height = height;
            Active = b;
            b.StartCoroutine(b.Routine());
            return b;
        }

        private IEnumerator Routine()
        {
            Directory.CreateDirectory(_outDir);
            var session = NetworkSession.Instance;
            if (session.Mode == SessionMode.None) session.StartSingleplayer(_seed);
            float t0 = Time.realtimeSinceStartup;
            while ((PlayerNetwork.Local == null || GameContext.Current == null || !GameContext.Current.WorldReady) && Time.realtimeSinceStartup - t0 < 60f) yield return null;
            var ctx = GameContext.Current;
            if (PlayerNetwork.Local == null) { Finish("player never spawned"); yield break; }
            SetClearWeather(true);
            var views = FindViews(ctx.Generator, ctx.SpawnPoint);
            _log.AppendLine($"# Visual benchmark {_label} seed {_seed} (generator v{ctx.Generator.Settings.GeneratorVersion})");
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            var camData = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(PlayerNetwork.Local.Controller.Camera);
            _log.AppendLine($"Render target {_width}x{_height}, render scale {(urp != null ? urp.renderScale : 1f)}, AA {camData.antialiasing}/{camData.antialiasingQuality}, " +
                            $"FOV {PlayerNetwork.Local.Controller.Camera.fieldOfView:F0}, preset {GraphicsQuality.Preset}, weather forced clear, editor Play Mode on {SystemInfo.graphicsDeviceName}.");
            _log.AppendLine();
            _log.AppendLine("| view | position | yaw/pitch | time | avg ms | p95 ms | draw calls | setpass | batches |");
            _log.AppendLine("|---|---|---|---|---|---|---|---|---|");
            var pl = PlayerNetwork.Local.Controller;
            if (pl.ViewModel != null) pl.ViewModel.gameObject.SetActive(false);
            foreach (var v in views)
            {
                pl.Motor.Teleport(v.Position);
                pl.SetLook(v.Yaw, v.Pitch);
                float w0 = Time.realtimeSinceStartup;
                while (!ctx.Streamer.IsReadyAt(v.Position) && Time.realtimeSinceStartup - w0 < 30f) yield return null;
                // Let features / decor / far terrain stream in and shaders compile.
                yield return new WaitForSecondsRealtime(6f);
                foreach (float tod in _times)
                {
                    SetTimeOfDay(ctx, tod);
                    pl.Motor.Teleport(v.Position);
                    pl.SetLook(v.Yaw, v.Pitch);
                    yield return new WaitForSecondsRealtime(1.5f);
                    if (v.Name == "animal") AimAtNearestAnimal(pl, v.Position);
                    else pl.SetLook(v.Yaw, v.Pitch);
                    yield return null;
                    var perf = new List<float>();
                    using var dc = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
                    using var sp = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
                    using var bc = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
                    long dcs = 0, sps = 0, bcs = 0; int n = 0;
                    for (int f = 0; f < 90; f++)
                    {
                        yield return null;
                        perf.Add(Time.unscaledDeltaTime * 1000f);
                        dcs += dc.LastValue; sps += sp.LastValue; bcs += bc.LastValue; n++;
                    }
                    perf.Sort();
                    float avg = 0; foreach (var p in perf) avg += p; avg /= perf.Count;
                    float p95 = perf[Mathf.Min(perf.Count - 1, (int)(perf.Count * 0.95f))];
                    string file = $"{_label}_s{_seed}_{v.Name}_t{Mathf.RoundToInt(tod * 1000):000}.jpg";
                    Capture(pl.Camera, Path.Combine(_outDir, file));
                    _log.AppendLine($"| {v.Name} | {v.Position.x:F0},{v.Position.y:F1},{v.Position.z:F0} | {v.Yaw:F0}/{v.Pitch:F0} | {tod:F3} | {avg:F2} | {p95:F2} | {dcs / Mathf.Max(1, n)} | {sps / Mathf.Max(1, n)} | {bcs / Mathf.Max(1, n)} |");
                }
            }
            if (pl.ViewModel != null) pl.ViewModel.gameObject.SetActive(true);
            SetClearWeather(false);
            Finish(null);
        }

        private void Finish(string error)
        {
            if (error != null) _log.AppendLine("ERROR: " + error);
            LastReport = _log.ToString();
            File.WriteAllText(Path.Combine(_outDir, $"{_label}_s{_seed}.md"), LastReport);
            Done = true;
#if UNITY_EDITOR
            // Leave Play Mode as soon as the run is written: scripts must never be edited while Play is running.
            if (StopPlayWhenDone) UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        private static void AimAtNearestAnimal(PlayerController pl, Vector3 from)
        {
            FeatureView best = null; float bd = 60f * 60f;
            foreach (var fv in FindObjectsByType<FeatureView>(FindObjectsInactive.Exclude))
            {
                if (fv.Feature.Kind != FeatureKind.WildAnimal) continue;
                float d = (fv.transform.position - from).sqrMagnitude;
                if (d < bd) { bd = d; best = fv; }
            }
            if (best == null) return;
            var dir = best.transform.position - pl.Camera.transform.position;
            float pitch = -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
            pl.SetLook(Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, pitch);
        }

        /// <summary>Sets the replicated clock so the given time of day is reached (host only).</summary>
        private static void SetTimeOfDay(GameContext ctx, float tod)
        {
            double day = System.Math.Floor(ctx.WorldTime / GameContext.DayLengthSeconds);
            double t = (day + ((tod - 0.32) % 1.0 + 1.0) % 1.0) * GameContext.DayLengthSeconds;
            var server = NetworkSession.Instance.Server;
            if (server != null) server.WorldTime = t; else ctx.WorldTime = t;
        }

        /// <summary>Forces clear weather if this build has a weather model (reflection keeps the benchmark usable on
        /// older revisions for baselines).</summary>
        private static void SetClearWeather(bool on)
        {
            var env = typeof(EnvironmentController);
            var field = env.GetField("WeatherOverride", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            var stateType = env.Assembly.GetType("FromNothing.Game.WeatherState");
            if (field == null || stateType == null) return;
            if (!on) { field.SetValue(null, null); return; }
            var clear = System.Activator.CreateInstance(stateType);
            stateType.GetField("CloudCover").SetValue(clear, 0.3f);
            field.SetValue(null, clear);
        }

        private void Capture(Camera cam, string path)
        {
            var rt = RenderTexture.GetTemporary(_width, _height, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = prev;
            var active = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(_width, _height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, _width, _height), 0, 0);
            tex.Apply();
            RenderTexture.active = active;
            File.WriteAllBytes(path, tex.EncodeToJPG(88));
            Destroy(tex);
            RenderTexture.ReleaseTemporary(rt);
        }

        // ------------------------------------------------------------------ deterministic viewpoints

        public static List<View> FindViews(IWorldGenerator gen, Vector3 spawn)
        {
            var views = new List<View>();
            float best;
            Vector3 bestP;
            float bestYaw;

            // Coast: dry land 0.8-4 m above the sea, 6-40 m from the shoreline, looking seaward.
            best = float.MaxValue; bestP = Vector3.zero; bestYaw = 0;
            Scan(gen, spawn, 900f, (p, s) =>
            {
                if (s.Height < 0.8f || s.Height > 4f || s.Inland < 6f || s.Inland > 40f || s.FreshWater) return;
                float score = (p - spawn).magnitude;
                if (score >= best) return;
                float gx = gen.Sample(p.x + 8, p.z).Inland - gen.Sample(p.x - 8, p.z).Inland;
                float gz = gen.Sample(p.x, p.z + 8).Inland - gen.Sample(p.x, p.z - 8).Inland;
                best = score; bestP = p; bestYaw = Mathf.Atan2(-gx, -gz) * Mathf.Rad2Deg;
            });
            if (best < float.MaxValue) views.Add(new View { Name = "coast", Position = Ground(gen, bestP), Yaw = bestYaw + 25f, Pitch = 3f });

            // Forest interior: densest woodland on gentle ground.
            best = float.MinValue;
            Scan(gen, spawn, 700f, (p, s) =>
            {
                if (s.Biome != Biome.Forest || s.Slope > 0.2f) return;
                float score = s.Forest - (p - spawn).magnitude * 0.0004f;
                if (score > best) { best = score; bestP = p; }
            });
            if (best > float.MinValue) views.Add(new View { Name = "forest", Position = Ground(gen, bestP), Yaw = Hash01(bestP) * 360f, Pitch = 2f });

            // Open meadow: grassland, little woodland, flat; look across the longest open stretch.
            best = float.MinValue;
            Scan(gen, spawn, 700f, (p, s) =>
            {
                if (s.Biome != Biome.Grassland || s.Forest > 0.15f || s.Slope > 0.12f) return;
                float score = -s.Forest * 4f - s.Slope * 3f - (p - spawn).magnitude * 0.001f;
                if (score > best) { best = score; bestP = p; }
            });
            if (best > float.MinValue)
            {
                float yaw = 0, far = -1;
                for (int a = 0; a < 16; a++)
                {
                    float ang = a * 22.5f;
                    var dir = Quaternion.Euler(0, ang, 0) * Vector3.forward;
                    float d = 0;
                    for (; d < 300f; d += 10f) { var s = gen.Sample(bestP.x + dir.x * d, bestP.z + dir.z * d); if (s.Forest > 0.35f || s.Height < 0.3f) break; }
                    if (d > far) { far = d; yaw = ang; }
                }
                views.Add(new View { Name = "meadow", Position = Ground(gen, bestP), Yaw = yaw, Pitch = 1f });
            }

            // Elevated: highest walkable point near spawn, looking back toward the spawn.
            best = float.MinValue;
            Scan(gen, spawn, 800f, (p, s) =>
            {
                if (s.Slope > 0.55f || s.Height < 5f) return;
                float score = s.Height - (p - spawn).magnitude * 0.02f;
                if (score > best) { best = score; bestP = p; }
            });
            if (best > float.MinValue)
            {
                var d = spawn - bestP;
                views.Add(new View { Name = "elevated", Position = Ground(gen, bestP), Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Pitch = 9f });
            }

            // Animal encounter: nearest generated wild animal, viewed from ~8 m (re-aimed at capture time).
            {
                float bestD = float.MaxValue; Vector3 a = Vector3.zero;
                var cc = ChunkCoord.FromWorld(spawn.x, spawn.z, gen.Settings.ChunkSize);
                for (int dz = -2; dz <= 2; dz++)
                for (int dx = -2; dx <= 2; dx++)
                {
                    var c = new ChunkCoord(cc.X + dx, cc.Z + dz);
                    if (!gen.IsChunkInWorld(c)) continue;
                    foreach (var f in gen.GenerateFeatures(c, FeatureKind.WildAnimal))
                    {
                        float d = (f.Position - spawn).sqrMagnitude;
                        if (d < bestD) { bestD = d; a = f.Position; }
                    }
                }
                if (bestD < float.MaxValue)
                {
                    var p = a + new Vector3(6f, 0, 5f);
                    var d = a - p;
                    views.Add(new View { Name = "animal", Position = Ground(gen, p), Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Pitch = 6f });
                }
            }

            // Spawn / settlement area.
            views.Add(new View { Name = "spawn", Position = Ground(gen, spawn), Yaw = Hash01(spawn) * 360f, Pitch = 4f });
            return views;
        }

        private static void Scan(IWorldGenerator gen, Vector3 c, float radius, System.Action<Vector3, TerrainSample> visit)
        {
            for (float z = -radius; z <= radius; z += 12f)
            for (float x = -radius; x <= radius; x += 12f)
            {
                if (x * x + z * z > radius * radius) continue;
                var p = new Vector3(c.x + x, 0, c.z + z);
                if (p.x < 64 || p.z < 64 || p.x > gen.Settings.WorldSize - 64 || p.z > gen.Settings.WorldSize - 64) continue;
                visit(p, gen.Sample(p.x, p.z));
            }
        }

        private static Vector3 Ground(IWorldGenerator gen, Vector3 p) => new Vector3(p.x, gen.SurfaceHeight(p.x, p.z) + 0.15f, p.z);
        private static float Hash01(Vector3 p) => Mathf.Repeat(Mathf.Sin(p.x * 12.9898f + p.z * 78.233f) * 43758.5453f, 1f);
    }
}
#endif
