#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using FromNothing.Core;
using FromNothing.World;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// Command-line automation for development builds (never in release builds):
    ///   -fnBench &lt;seed&gt; &lt;outDir&gt; &lt;label&gt; &lt;t1,t2&gt; [-fnBasic]   standalone VisualBenchmark, then quit
    ///   -fnHost &lt;seed&gt; &lt;reportPath&gt;                        host, build a few structures, wait for a client, report, quit
    ///   -fnJoin &lt;address&gt; &lt;reportPath&gt;                     join, wait for the replicated world, report, quit
    ///   -fnLoad &lt;worldId&gt; &lt;reportPath&gt;                     load an existing save, report, quit (no save)
    /// The host and client reports contain the same fields so they can be diffed (seed, world time, terrain hash,
    /// generated-feature id hash, structure ids/positions, grass instances inside footprints).
    /// </summary>
    public sealed class DevAutomation : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Application.isEditor) return;
            var a = Environment.GetCommandLineArgs();
            if (!a.Any(x => x == "-fnBench" || x == "-fnUi" || x == "-fnNight" || x == "-fnSleepHost" || x == "-fnSleepJoin" || x == "-fnHost" || x == "-fnJoin" || x == "-fnLoad")) return;
            var go = new GameObject("DevAutomation");
            DontDestroyOnLoad(go);
            go.AddComponent<DevAutomation>();
        }

        private static string Arg(string key, int offset)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length; i++) if (a[i] == key && i + offset < a.Length) return a[i + offset];
            return null;
        }

        private IEnumerator Start()
        {
            float t0 = Time.realtimeSinceStartup;
            while (NetworkSession.Instance == null && Time.realtimeSinceStartup - t0 < 30f) yield return null;
            yield return new WaitForSecondsRealtime(2f);
            // -fnPreset <0..4>: graphics preset for this run (not saved to the player's settings file).
            if (Arg("-fnPreset", 1) != null && int.TryParse(Arg("-fnPreset", 1), out int preset))
            {
                GameSettings.Current.GraphicsPreset = preset;
                GraphicsQuality.ApplyFromSettings();
            }
            if (Arg("-fnBench", 1) != null) yield return Bench();
            else if (Arg("-fnUi", 1) != null) yield return Ui();
            else if (Arg("-fnNight", 1) != null) yield return HostThen(Arg("-fnNight", 1), NightCheck.RunSingle(Arg("-fnNight", 2)));
            else if (Arg("-fnSleepHost", 1) != null) yield return HostThen(Arg("-fnSleepHost", 1), NightCheck.SleepHost(Arg("-fnSleepHost", 2)));
            else if (Arg("-fnSleepJoin", 1) != null) yield return SleepJoin();
            else if (Arg("-fnHost", 1) != null) yield return Host();
            else if (Arg("-fnJoin", 1) != null) yield return Join();
            else if (Arg("-fnLoad", 1) != null) yield return Load();
            Application.Quit();
        }

        private IEnumerator Bench()
        {
            ulong seed = ulong.Parse(Arg("-fnBench", 1));
            string dir = Arg("-fnBench", 2), label = Arg("-fnBench", 3);
            var times = Arg("-fnBench", 4).Split(',').Select(s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            VisualBenchmark.Extended = !Environment.GetCommandLineArgs().Contains("-fnBasic");
            VisualBenchmark.Motion = false;
            VisualBenchmark.Sweep = Environment.GetCommandLineArgs().Contains("-fnSweep");
            var b = VisualBenchmark.Run(seed, dir, label, times, Screen.width, Screen.height);
            while (!b.Done) yield return null;
        }

        /// <summary>-fnUi seed outDir: UiGameplayCheck in a fresh host world (viewmodel, fibre plant, pause menu sizes).</summary>
        private IEnumerator Ui()
        {
            NetworkSession.Instance.StartHost(ulong.Parse(Arg("-fnUi", 1)), NetworkSession.DefaultPort);
            while (PlayerNetwork.Local == null) yield return null;
            yield return new WaitForSecondsRealtime(3f);
            yield return UiGameplayCheck.Run(Arg("-fnUi", 2));
            NetworkSession.Instance.Leave();
        }

        private IEnumerator HostThen(string seed, IEnumerator run)
        {
            NetworkSession.Instance.StartHost(ulong.Parse(seed), NetworkSession.DefaultPort);
            while (PlayerNetwork.Local == null) yield return null;
            yield return new WaitForSecondsRealtime(3f);
            yield return run;
            NetworkSession.Instance.Leave();
        }

        private IEnumerator SleepJoin()
        {
            yield return new WaitForSecondsRealtime(6f);
            NetworkSession.Instance.StartClient(Arg("-fnSleepJoin", 1), NetworkSession.DefaultPort);
            float w = Time.realtimeSinceStartup;
            while ((GameContext.Current == null || !GameContext.Current.WorldReady || PlayerNetwork.Local == null) && Time.realtimeSinceStartup - w < 90f) yield return null;
            yield return new WaitForSecondsRealtime(4f);
            yield return NightCheck.SleepJoin(Arg("-fnSleepJoin", 2));
        }

        private IEnumerator Host()
        {
            ulong seed = ulong.Parse(Arg("-fnHost", 1));
            string report = Arg("-fnHost", 2);
            NetworkSession.Instance.StartHost(seed, NetworkSession.DefaultPort);
            while (PlayerNetwork.Local == null) yield return null;
            var ctx = GameContext.Current;
            yield return new WaitForSecondsRealtime(3f);
            DevTools.UnlockAll();
            var sp = ctx.SpawnPoint;
            int cx = Mathf.RoundToInt(sp.x / 2f) * 2 + 6, cz = Mathf.RoundToInt(sp.z / 2f) * 2 + 6;
            var log = new StringBuilder();
            foreach (var (id, x, z) in new[] { ("foundation_wood", cx, cz), ("foundation_wood", cx + 2, cz), ("foundation_wood", cx, cz + 2), ("campfire", cx + 6, cz), ("workbench", cx + 6, cz + 3) })
            {
                var def = ctx.Database.Items.GetBuildable(id);
                foreach (var c in def.Cost) if (c.Item != null) DevTools.Give(c.Item.Id, c.Count);
                log.AppendLine("place " + DevTools.Place(id, x, z, 0));
            }
            float w = Time.realtimeSinceStartup;
            while (NetworkSession.Instance.Net.ConnectedClientsIds.Count < 2 && Time.realtimeSinceStartup - w < 120f) yield return null;
            log.AppendLine($"clients connected: {NetworkSession.Instance.Net.ConnectedClientsIds.Count}");
            yield return new WaitForSecondsRealtime(25f); // let the client stream and receive state
            File.WriteAllText(report, log + Report("host"));
            yield return new WaitForSecondsRealtime(8f);    // client writes its report while we are still up
            NetworkSession.Instance.Leave();
        }

        private IEnumerator Join()
        {
            string addr = Arg("-fnJoin", 1), report = Arg("-fnJoin", 2);
            yield return new WaitForSecondsRealtime(6f); // host world generation
            NetworkSession.Instance.StartClient(addr, NetworkSession.DefaultPort);
            float w = Time.realtimeSinceStartup;
            while ((GameContext.Current == null || !GameContext.Current.WorldReady || PlayerNetwork.Local == null) && Time.realtimeSinceStartup - w < 90f) yield return null;
            yield return new WaitForSecondsRealtime(20f);
            File.WriteAllText(report, Report("client"));
        }

        /// <summary>Loads an existing save (singleplayer) and reports what was restored. Does not save on exit.</summary>
        private IEnumerator Load()
        {
            string id = Arg("-fnLoad", 1), report = Arg("-fnLoad", 2);
            bool ok = NetworkSession.Instance.LoadWorld(id, false);
            float w = Time.realtimeSinceStartup;
            while (ok && (PlayerNetwork.Local == null || !GameContext.Current.WorldReady) && Time.realtimeSinceStartup - w < 60f) yield return null;
            yield return new WaitForSecondsRealtime(8f);
            File.WriteAllText(report, $"load {id}: {(ok ? "ok" : "FAILED")}\n" + (ok ? Report("load") : ""));
        }

        private static string Report(string role)
        {
            var ctx = GameContext.Current;
            var sb = new StringBuilder();
            sb.AppendLine($"role={role}");
            if (ctx == null || !ctx.WorldReady) { sb.AppendLine("world not ready"); return sb.ToString(); }
            var gen = ctx.Generator;
            sb.AppendLine($"seed={gen.Settings.Seed} generator=v{gen.Settings.GeneratorVersion}");
            sb.AppendLine($"worldTime={ctx.WorldTime:F1} timeOfDay={ctx.TimeOfDay:F4}");
            var w = WeatherModel.Evaluate(ctx.WorldTime, gen.Settings.Seed);
            sb.AppendLine($"weather cover={w.CloudCover:F2} overcast={w.Overcast:F2} rain={w.Rain:F2}");
            // Terrain + generated feature identity around the spawn.
            ulong th = 0, fh = 0; int features = 0;
            var sp = ctx.SpawnPoint;
            for (int z = -64; z <= 64; z += 8) for (int x = -64; x <= 64; x += 8)
                th = StableHash.Combine(th, (ulong)Mathf.RoundToInt(gen.SurfaceHeight(sp.x + x, sp.z + z) * 100f));
            var cc = ChunkCoord.FromWorld(sp.x, sp.z, gen.Settings.ChunkSize);
            foreach (var f in gen.GenerateFeatures(cc)) { fh = StableHash.Combine(fh, f.Id); features++; }
            sb.AppendLine($"spawn={sp} terrainHash={th:X16} spawnChunkFeatures={features} featureIdHash={fh:X16}");
            var ents = ctx.Factory.Entities.Values.OrderBy(e => e.Id).ToList();
            sb.AppendLine($"entities={ents.Count}");
            foreach (var e in ents) sb.AppendLine($"  #{e.Id} {e.Def.Id} @{e.Origin} r{e.Rotation}");
            int inside = ctx.Streamer.CountCoverInsideEntities(out int checkedEnts);
            sb.AppendLine($"grassInsideFootprints={inside} (entities checked {checkedEnts})");
            sb.AppendLine($"preset={GraphicsQuality.Preset} aa={GraphicsQuality.Aa} screen={Screen.width}x{Screen.height}");
            return sb.ToString();
        }
    }
}
#endif
