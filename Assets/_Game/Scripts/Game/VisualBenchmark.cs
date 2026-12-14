#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using FromNothing.Core;
using FromNothing.World;
using FromNothing.Gameplay;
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
        public struct View { public string Name; public Vector3 Position; public float Yaw, Pitch; public float ForcedTime; public bool Rain; }

        public static VisualBenchmark Active { get; private set; }
        public static string LastReport { get; private set; } = "";
        public bool Done { get; private set; }
        /// <summary>Adds close-range grass, held tool/food and a built settlement (with suppression test).</summary>
        public static bool Extended = true;
        /// <summary>Per-feature sweep: each experimental rendering feature toggled alone at a few views.</summary>
        public static bool Sweep = false;

        private IEnumerator FeatureSweep(GameContext ctx, PlayerController pl, List<View> views)
        {
            var basis = GraphicsQuality.Current;
            var preset = GraphicsQuality.Preset;
            if (pl.ViewModel != null) pl.ViewModel.gameObject.SetActive(false);
            var feats = new (string name, System.Func<GraphicsQuality.Profile, GraphicsQuality.Profile> f)[]
            {
                ("base", p => { p.VolumetricLight = p.Ssgi = p.WaterSsr = p.VolumetricClouds = p.Pom = false; return p; }),
                ("vollight", p => { p.VolumetricLight = true; return p; }),
                ("ssgi", p => { p.Ssgi = true; return p; }),
                ("ssr", p => { p.WaterSsr = true; return p; }),
                ("vclouds", p => { p.VolumetricClouds = true; return p; }),
                ("pom", p => { p.Pom = true; return p; }),
                ("ao_off", p => { p.Ssao = false; return p; }),
                ("shafts_off", p => { p.SunShafts = false; return p; }),
                ("fartrees_off", p => { p.FarTreeChunks = 0; return p; }),
                ("rain", p => p), // weather response: wetness, puddles, rain particles, fog (handled below)
                ("base_again", p => { p.VolumetricLight = p.Ssgi = p.WaterSsr = p.VolumetricClouds = p.Pom = false; return p; }), // order-effect control
            };
            _log.AppendLine();
            _log.AppendLine("## Feature sweep (each feature alone over 'base' = all MF5 experiments off)");
            _log.AppendLine("| view | feature | avg ms | median ms | p95 ms | p99 ms | setpass |");
            _log.AppendLine("|---|---|---|---|---|---|---|");
            foreach (var v in views)
            {
                if (v.Name != "forest" && v.Name != "coast" && v.Name != "meadow" && v.Name != "elevated") continue;
                pl.Motor.Teleport(v.Position); pl.SetLook(v.Yaw, v.Pitch);
                yield return new WaitForSecondsRealtime(4f);
                _log.AppendLine($"| {v.Name} | (counts) far impostors {ctx.Streamer.FarTreeInstanceCount}, near cover {ctx.Streamer.NearCoverInstanceCount}, scans {ctx.Streamer.ScanPropCount} | | | | |");
                var basisOff = feats[0].f(basis);
                // Freeze the player so every feature is captured from the identical transform (no sliding on slopes).
                var frozenPos = pl.transform.position;
                foreach (var (name, f) in feats)
                {
                    pl.transform.position = frozenPos;
                    GraphicsQuality.Apply(preset, f(basisOff), false);
                    if (name == "base_again") GraphicsQuality.Apply(preset, basisOff, false);
                    EnvironmentController.WeatherOverride = name == "rain"
                        ? new WeatherState { CloudCover = 0.95f, Overcast = 1f, Rain = 0.85f, Fog = 0.5f, Wetness = 1f }
                        : new WeatherState { CloudCover = 0.3f };
                    pl.SetLook(v.Yaw, v.Pitch);
                    yield return new WaitForSecondsRealtime(1.2f);
                    var perf = new List<float>();
                    using var sp = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
                    long sps = 0; int frames = Application.isEditor ? 90 : 240;
                    for (int k = 0; k < frames; k++) { pl.transform.position = frozenPos; yield return null; perf.Add(Time.unscaledDeltaTime * 1000f); sps += sp.LastValue; }
                    pl.transform.position = frozenPos;
                    perf.Sort();
                    float avg = 0; foreach (var x in perf) avg += x; avg /= perf.Count;
                    _log.AppendLine($"| {v.Name} | {name} | {avg:F2} | {perf[perf.Count / 2]:F2} | {perf[(int)(perf.Count * 0.95f)]:F2} | {perf[Mathf.Min(perf.Count - 1, (int)(perf.Count * 0.99f))]:F2} | {sps / frames} |");
                    Capture(pl.Camera, Path.Combine(_outDir, $"{_label}_s{_seed}_{v.Name}_{name}.jpg"));
                }
            }
            EnvironmentController.WeatherOverride = new WeatherState { CloudCover = 0.3f };
            GraphicsQuality.Apply(preset, basis, false);
        }

        /// <summary>Records SMAA vs TAA frame sequences of a strafing camera at the forest view.</summary>
        public static bool Motion = false;

        private static void SelectHeld(PlayerController pl, string itemId)
        {
            DevTools.Give(itemId, 1);
            var ctx = GameContext.Current;
            for (int slot = 0; slot < SessionServer.HotbarSlots; slot++)
            {
                pl.SelectSlot(slot);
                if (pl.HeldItem != null && pl.HeldItem.Id == itemId) return;
            }
        }

        private static string PlaceFree(GameContext ctx, string buildId, int x, int z, int rot)
        {
            var def = ctx.Database.Items.GetBuildable(buildId);
            if (def == null) return buildId + ": unknown";
            foreach (var c in def.Cost) if (c.Item != null) DevTools.Give(c.Item.Id, c.Count);
            return DevTools.Place(buildId, x, z, rot);
        }

        /// <summary>Fells the nearest tree through the authoritative server gather path and checks depletion and the
        /// localized canopy-field update (Fundamental Realism production integration).</summary>
        private IEnumerator HarvestTest(GameContext ctx, PlayerController pl)
        {
            var server = NetworkSession.Instance != null ? NetworkSession.Instance.Server : null;
            if (server == null || ctx.Streamer == null) { _log.AppendLine("Harvest test: skipped (no host session)"); yield break; }
            PlayerRecord p = null; foreach (var r in server.Players) { p = r; break; }
            if (p == null || !ctx.Streamer.NearestStandingTree(pl.transform.position, out var tree)) { _log.AppendLine("Harvest test: no tree"); yield break; }
            pl.Motor.Teleport(tree.Position + new Vector3(1.6f, 0f, 0f));
            DevTools.Give("stone_axe", 1);
            yield return new WaitForSecondsRealtime(1.5f);
            int slot = -1;
            for (int i = 0; i < p.Inventory.SlotCount; i++) if (!p.Inventory[i].IsEmpty && ctx.Database.Items.Get(p.Inventory[i].ItemId)?.Id == "stone_axe") { slot = i; break; }
            float before = ctx.Streamer.CanopyCoverAt(tree.Position);
            int hits = 0; GatherStatus last = default;
            for (; hits < 60; hits++)
            {
                var o = server.Gather(p, tree.Id, tree.Chunk, tree.Position + new Vector3(1.6f, 0f, 0f), slot);
                last = o.Status;
                if (o.Status == GatherStatus.Depleted || !o.Success) break;
            }
            yield return new WaitForSecondsRealtime(4f); // fall animation + canopy re-stamp on a worker thread
            bool depleted = ctx.WorldState.TryGet(tree.Id, out var st) && st.Depleted;
            float after = ctx.Streamer.CanopyCoverAt(tree.Position);
            _log.AppendLine($"Harvest test: tree {tree.Id} slot {slot} hits {hits + 1} last {last} depleted={depleted}; canopy cover at the trunk {before:F2} -> {after:F2}");
        }

        private IEnumerator BuildSettlement(GameContext ctx, PlayerController pl, View meadow, List<View> views)
        {
            DevTools.UnlockAll();
            var fwd = Quaternion.Euler(0, meadow.Yaw, 0) * Vector3.forward;
            var c = meadow.Position + fwd * 12f;
            int cx = Mathf.RoundToInt(c.x / 2f) * 2, cz = Mathf.RoundToInt(c.z / 2f) * 2;
            pl.Motor.Teleport(new Vector3(cx - 3, ctx.Generator.SurfaceHeight(cx - 3, cz - 3) + 0.2f, cz - 3));
            yield return new WaitForSecondsRealtime(1f);
            for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
                _log.AppendLine("place: " + PlaceFree(ctx, "foundation_wood", cx + i * 2, cz + j * 2, 0));
            _log.AppendLine("place: " + PlaceFree(ctx, "wall_wood", cx, cz + 4, 0));
            _log.AppendLine("place: " + PlaceFree(ctx, "campfire", cx + 8, cz + 1, 0));
            _log.AppendLine("place: " + PlaceFree(ctx, "workbench", cx + 8, cz + 4, 0));
            _log.AppendLine("place: " + PlaceFree(ctx, "windmill", cx - 6, cz + 2, 0));
            yield return new WaitForSecondsRealtime(3f); // decor rebuild (one chunk per frame)
            var f = ctx.Factory;
            int inside = ctx.Streamer.CountCoverInsideEntities(out int checkedEntities);
            _log.AppendLine($"Grass suppression with real structures: {checkedEntities} entities, {inside} grass instances inside footprints (expected 0).");
            // Removal: grass must come back where a building was removed.
            ulong removeId = 0; Vector3Int ro = default;
            foreach (var e in f.Entities.Values) if (e.Def.Id == "workbench") { removeId = e.Id; ro = e.Origin; }
            if (removeId != 0)
            {
                var server = NetworkSession.Instance.Server;
                var rec = server.ForClient(NetworkSession.Instance.Net.LocalClientId);
                var rr = server.Remove(rec, removeId, new Vector3(ro.x, ro.y, ro.z));
                yield return new WaitForSecondsRealtime(3f);
                int back = ctx.Streamer.CountCoverNear(new Vector3(ro.x + 0.5f, 0, ro.z + 0.5f), 1.0f);
                _log.AppendLine($"Removed workbench ({rr}); grass instances within 1 m of its former footprint now: {back} (expected > 0 on grassland).");
            }
            _log.AppendLine();
            var target = new Vector3(cx + 2, 0, cz + 2);
            var eye = target - fwd * 11f + Quaternion.Euler(0, 90, 0) * fwd * 4f;
            var d = target - eye;
            views.Add(new View { Name = "settlement", Position = Ground(ctx.Generator, eye), Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Pitch = 10f });
            views.Add(new View { Name = "settlement_night", Position = Ground(ctx.Generator, eye), Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Pitch = 10f, ForcedTime = 0.02f });
            // Machinery close-up: the windmill placed above (mechanical power source).
            var mill = new Vector3(cx - 6 + 1, 0, cz + 2 + 1);
            var meye = mill + new Vector3(5f, 0, -6f);
            var md = mill - meye;
            views.Add(new View { Name = "machinery", Position = Ground(ctx.Generator, meye), Yaw = Mathf.Atan2(md.x, md.z) * Mathf.Rad2Deg, Pitch = -12f });
        }

        /// <summary>Strafes the player 3 m sideways over 45 frames for SMAA and TAA and saves frames 15/30/45 of the
        /// actual screen output (with history), for ghosting / shimmer inspection.</summary>
        private IEnumerator MotionTest(GameContext ctx, PlayerController pl, View v)
        {
            var settings = GameSettings.Current;
            int oldAa = settings.AntiAliasing;
            foreach (var mode in new[] { AaMode.Smaa, AaMode.Taa })
            {
                settings.AntiAliasing = (int)mode;
                GraphicsQuality.ApplyFromSettings();
                pl.Motor.Teleport(v.Position);
                pl.SetLook(v.Yaw, v.Pitch);
                yield return new WaitForSecondsRealtime(1f);
                var right = Quaternion.Euler(0, v.Yaw + 90f, 0) * Vector3.forward;
                var start = v.Position;
                for (int fIdx = 1; fIdx <= 45; fIdx++)
                {
                    var p = start + right * (3f * fIdx / 45f);
                    pl.transform.position = new Vector3(p.x, ctx.Generator.SurfaceHeight(p.x, p.z) + 0.15f, p.z);
                    yield return new WaitForEndOfFrame();
                    if (fIdx % 15 == 0)
                    {
                        var tex = ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(_outDir, $"{_label}_s{_seed}_motion_{mode}_f{fIdx:00}.jpg"), tex.EncodeToJPG(90));
                        Destroy(tex);
                    }
                }
                _log.AppendLine($"Motion test {mode}: strafe 3 m / 45 frames at {v.Name}, screen {Screen.width}x{Screen.height}.");
            }
            settings.AntiAliasing = oldAa;
            GraphicsQuality.ApplyFromSettings();
        }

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
            // Re-apply the active preset once the world exists (camera/light data are created with the player).
            GraphicsQuality.Apply(GraphicsQuality.Preset, GraphicsQuality.Current, false);
            var views = FindViews(ctx.Generator, ctx.SpawnPoint);
            _log.AppendLine($"# Visual benchmark {_label} seed {_seed} (generator v{ctx.Generator.Settings.GeneratorVersion})");
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            var camData = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(PlayerNetwork.Local.Controller.Camera);
            _log.AppendLine($"Window {Screen.width}x{Screen.height} (measured frames render at this size), capture target {_width}x{_height}, render scale {(urp != null ? urp.renderScale : 1f)}, AA {camData.antialiasing}/{camData.antialiasingQuality}, " +
                            $"FOV {PlayerNetwork.Local.Controller.Camera.fieldOfView:F0}, preset {GraphicsQuality.Preset}, weather forced clear, {(Application.isEditor ? "editor Play Mode" : "standalone development build")} on {SystemInfo.graphicsDeviceName}.");
            _log.AppendLine();
            _log.AppendLine("| view | position | yaw/pitch | time | avg ms | p95 ms | draw calls | setpass | batches | median ms | p99 ms | 1% low fps | cpu ms | gpu ms |");
            _log.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            var pl = PlayerNetwork.Local.Controller;
            if (pl.ViewModel != null) pl.ViewModel.gameObject.SetActive(false);
            if (Extended)
            {
                var forestV = views.Find(x => x.Name == "forest");
                if (forestV.Name != null)
                    views.Add(new View { Name = "forest_floor", Position = forestV.Position, Yaw = forestV.Yaw + 90f, Pitch = 16f });
                if (forestV.Name != null)
                {
                    views.Add(new View { Name = "scan_near", Position = forestV.Position, Yaw = 0, Pitch = 8f });
                    views.Add(new View { Name = "scan_far", Position = forestV.Position, Yaw = 0, Pitch = 4f });
                }
                var meadow = views.Find(x => x.Name == "meadow");
                if (meadow.Name != null)
                {
                    // Close-range views at the meadow.
                    views.Add(new View { Name = "grass_close", Position = meadow.Position, Yaw = meadow.Yaw + 40f, Pitch = 32f });
                    views.Add(new View { Name = "held_tool", Position = meadow.Position, Yaw = meadow.Yaw, Pitch = 12f });
                    views.Add(new View { Name = "held_food", Position = meadow.Position, Yaw = meadow.Yaw, Pitch = 12f });
                    views.Add(new View { Name = "held_fibre", Position = meadow.Position, Yaw = meadow.Yaw, Pitch = 12f });
                    views.Add(new View { Name = "held_iron_axe", Position = meadow.Position, Yaw = meadow.Yaw, Pitch = 12f });
                    views.Add(new View { Name = "held_iron_pickaxe", Position = meadow.Position, Yaw = meadow.Yaw, Pitch = 12f });
                    views.Add(new View { Name = "meadow_rain", Position = meadow.Position, Yaw = meadow.Yaw, Pitch = meadow.Pitch, Rain = true });
                    // A real player-built settlement (host-authoritative placement) + grass suppression check.
                    yield return BuildSettlement(ctx, pl, meadow, views);
                }
            }
            _log.AppendLine($"Scan props in loaded chunks: {ctx.Streamer.ScanPropCount}; far tree impostors: {ctx.Streamer.FarTreeInstanceCount}; near-cover instances: {ctx.Streamer.NearCoverInstanceCount}");
            foreach (var v in views)
            {
                bool held = v.Name.StartsWith("held_");
                if (pl.ViewModel != null) pl.ViewModel.gameObject.SetActive(held);
                if (held) SelectHeld(pl, v.Name == "held_tool" ? "stone_axe" : v.Name == "held_fibre" ? "plant_fiber"
                    : v.Name == "held_iron_axe" ? "iron_axe" : v.Name == "held_iron_pickaxe" ? "iron_pickaxe" : "berries");
                EnvironmentController.WeatherOverride = v.Rain
                    ? new WeatherState { CloudCover = 0.95f, Overcast = 1f, Rain = 0.85f, Fog = 0.5f, Wetness = 1f }
                    : new WeatherState { CloudCover = 0.3f };
                pl.Motor.Teleport(v.Position);
                pl.SetLook(v.Yaw, v.Pitch);
                float w0 = Time.realtimeSinceStartup;
                while (!ctx.Streamer.IsReadyAt(v.Position) && Time.realtimeSinceStartup - w0 < 30f) yield return null;
                // Let features / decor / far terrain stream in and shaders compile.
                yield return new WaitForSecondsRealtime(6f);
                foreach (float tod0 in (v.ForcedTime > 0f ? new[] { v.ForcedTime } : _times))
                {
                    float tod = tod0;
                    SetTimeOfDay(ctx, tod);
                    pl.Motor.Teleport(v.Position);
                    pl.SetLook(v.Yaw, v.Pitch);
                    yield return new WaitForSecondsRealtime(1.5f);
                    if (v.Name == "animal") AimAtNearestAnimal(pl, v.Position);
                    else if (v.Name.StartsWith("scan_")) { yield return FrameScanProp(pl, v.Position, v.Name == "scan_near" ? 4.5f : 14f); }
                    else pl.SetLook(v.Yaw, v.Pitch);
                    yield return null;
                    var perf = new List<float>();
                    using var dc = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
                    using var sp = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
                    using var bc = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
                    long dcs = 0, sps = 0, bcs = 0; int n = 0;
                    double cpuSum = 0, gpuSum = 0; int timingN = 0;
                    var timings = new FrameTiming[1];
                    int frames = Application.isEditor ? 90 : 300;
                    for (int f = 0; f < frames; f++)
                    {
                        yield return null;
                        perf.Add(Time.unscaledDeltaTime * 1000f);
                        dcs += dc.LastValue; sps += sp.LastValue; bcs += bc.LastValue; n++;
                        FrameTimingManager.CaptureFrameTimings();
                        if (FrameTimingManager.GetLatestTimings(1, timings) > 0 && timings[0].gpuFrameTime > 0)
                        { cpuSum += timings[0].cpuMainThreadFrameTime; gpuSum += timings[0].gpuFrameTime; timingN++; }
                    }
                    perf.Sort();
                    float avg = 0; foreach (var p in perf) avg += p; avg /= perf.Count;
                    float p95 = perf[Mathf.Min(perf.Count - 1, (int)(perf.Count * 0.95f))];
                    float med = perf[perf.Count / 2];
                    float p99 = perf[Mathf.Min(perf.Count - 1, (int)(perf.Count * 0.99f))];
                    int worst = Mathf.Max(1, perf.Count / 100); float worstAvg = 0;
                    for (int k = perf.Count - worst; k < perf.Count; k++) worstAvg += perf[k];
                    float low1 = 1000f / (worstAvg / worst);
                    string cpuMs = timingN > 0 ? (cpuSum / timingN).ToString("F2") : "n/a", gpuMs = timingN > 0 ? (gpuSum / timingN).ToString("F2") : "n/a";
                    string file = $"{_label}_s{_seed}_{v.Name}_t{Mathf.RoundToInt(tod * 1000):000}.jpg";
                    Capture(pl.Camera, Path.Combine(_outDir, file));
                    _log.AppendLine($"| {v.Name} | {v.Position.x:F0},{v.Position.y:F1},{v.Position.z:F0} | {v.Yaw:F0}/{v.Pitch:F0} | {tod:F3} | {avg:F2} | {p95:F2} | {dcs / Mathf.Max(1, n)} | {sps / Mathf.Max(1, n)} | {bcs / Mathf.Max(1, n)} | {med:F2} | {p99:F2} | {low1:F0} | {cpuMs} | {gpuMs} |");
                }
            }
            if (pl.ViewModel != null) pl.ViewModel.gameObject.SetActive(true);
            if (Sweep) yield return FeatureSweep(ctx, pl, views);
            yield return HarvestTest(ctx, pl);
            if (Motion)
            {
                var meadow = views.Find(x => x.Name == "forest");
                if (meadow.Name == null) meadow = views[0];
                yield return MotionTest(ctx, pl, meadow);
            }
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

        /// <summary>Teleports next to the nearest large photogrammetry prop (moss rock, boulder, stump, trunk, roots)
        /// and frames it, so scan integration is visible in a reproducible capture.</summary>
        private IEnumerator FrameScanProp(PlayerController pl, Vector3 from, float dist)
        {
            Transform best = null; float bd = float.MaxValue;
            foreach (var lg in FindObjectsByType<LODGroup>(FindObjectsInactive.Exclude))
            {
                var n = lg.name;
                if (!n.StartsWith("Scan_rock_moss") && !n.StartsWith("Scan_boulder") && !n.StartsWith("Scan_tree_stump") && !n.StartsWith("Scan_dead_tree") && !n.StartsWith("Scan_root")) continue;
                float d = (lg.transform.position - from).sqrMagnitude;
                if (d < bd) { bd = d; best = lg.transform; }
            }
            if (best == null) { _log.AppendLine("scan view: no large scan prop loaded"); yield break; }
            var gen = GameContext.Current.Generator;
            var p = best.position + new Vector3(dist * 0.8f, 0, dist * 0.6f);
            p.y = gen.SurfaceHeight(p.x, p.z) + 0.15f;
            pl.Motor.Teleport(p);
            yield return new WaitForSecondsRealtime(2f);
            var dir = best.position + Vector3.up * 0.6f - pl.Camera.transform.position;
            pl.SetLook(Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg);
            _log.AppendLine($"scan view {dist} m: {best.name} at {best.position}");
            yield return null;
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

            // River valley: dry bank 5-12 m from flowing fresh water (not a lake), looking across/along the water.
            {
                float bestR = float.MaxValue; Vector3 bank = Vector3.zero, water = Vector3.zero;
                Scan(gen, spawn, 2500f, (p, s) =>
                {
                    // Submerged river channels are classified Biome.Lake by the generator, so detect flowing water by
                    // the slope of the water surface instead of by biome (lakes are flat).
                    if (!s.FreshWater || s.Height > s.WaterSurface - 0.3f) return;
                    var sa = gen.Sample(p.x + 6f, p.z); var sb = gen.Sample(p.x, p.z + 6f);
                    if (Mathf.Max(Mathf.Abs(sa.WaterSurface - s.WaterSurface), Mathf.Abs(sb.WaterSurface - s.WaterSurface)) / 6f < 0.0015f) return;
                    float dsp = (p - spawn).sqrMagnitude;
                    if (dsp >= bestR) return;
                    for (int a = 0; a < 8; a++)
                    {
                        var q = p + Quaternion.Euler(0, a * 45f, 0) * Vector3.forward * 9f;
                        var qs = gen.Sample(q.x, q.z);
                        if (qs.Height > qs.WaterSurface + 0.4f && qs.Slope < 0.35f) { bestR = dsp; bank = q; water = p; return; }
                    }
                });
                if (bestR < float.MaxValue)
                {
                    var dw = water - bank;
                    views.Add(new View { Name = "river", Position = Ground(gen, bank), Yaw = Mathf.Atan2(dw.x, dw.z) * Mathf.Rad2Deg + 25f, Pitch = 8f });
                }
            }

            // Riverbank / wetland vegetation (AF6 bank plants): nearest dry riverbank or wetland sample, looking downhill.
            {
                float bestB = float.MaxValue; Vector3 bankP = Vector3.zero;
                Scan(gen, spawn, 2500f, (p, s) =>
                {
                    if ((s.Biome != Biome.Riverbank && s.Biome != Biome.Wetland) || s.Height < s.WaterSurface + 0.3f || s.Slope > 0.3f) return;
                    float dsp = (p - spawn).sqrMagnitude;
                    if (dsp < bestB) { bestB = dsp; bankP = p; }
                });
                if (bestB < float.MaxValue)
                {
                    var c = gen.Sample(bankP.x, bankP.z);
                    var e = gen.Sample(bankP.x + 6f, bankP.z);
                    var n = gen.Sample(bankP.x, bankP.z + 6f);
                    var down = new Vector3(c.Height - e.Height, 0f, c.Height - n.Height);
                    float yaw = down.sqrMagnitude > 1e-4f ? Mathf.Atan2(down.x, down.z) * Mathf.Rad2Deg : 0f;
                    views.Add(new View { Name = "riverbank", Position = Ground(gen, bankP - down.normalized * 4f), Yaw = yaw, Pitch = 10f });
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
