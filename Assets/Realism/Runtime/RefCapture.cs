// FROM NOTHING - Fundamental Realism: deterministic capture of the reference environment. Same component in the URP
// project and the isolated HDRP project. For every lighting preset it renders the six RefWorld viewpoints (first-person
// camera), measures frame timing at each, records a moving-camera sequence, writes JPGs + a Markdown table, then quits.
// Command line (players): -refOut <dir> -refLabel <name> [-refPresets midday,rain] [-refFrames 90]
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Profiling;
using UnityEngine;

namespace FromNothing.Realism
{
    public sealed class RefCapture : MonoBehaviour
    {
        public string OutDir = "";
        public string Label = "ref";
        public string PresetList = "midday,morning,golden,overcast,rain,night";
        public int MeasureFrames = 90;
        public bool MovingSequence = true;
        public bool QuitWhenDone = true;
        public float Fov = 75f;

        private readonly StringBuilder _md = new StringBuilder();
        private Camera _cam;

        private static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        private IEnumerator Start()
        {
            OutDir = Arg("-refOut") ?? OutDir;
            Label = Arg("-refLabel") ?? Label;
            PresetList = Arg("-refPresets") ?? PresetList;
            if (int.TryParse(Arg("-refFrames"), out int mf)) MeasureFrames = mf;
            if (string.IsNullOrEmpty(OutDir)) OutDir = Path.Combine(Application.persistentDataPath, "RefCapture");
            Directory.CreateDirectory(OutDir);
            _cam = GetComponent<Camera>();
            Debug.developerConsoleVisible = false;
            Debug.developerConsoleEnabled = false;
            _cam.fieldOfView = Fov;
            var lighting = FindAnyObjectByType<RefLighting>();
            FrameTimingManager.IsFeatureEnabled();

            _md.AppendLine($"# Reference capture: {Label}");
            _md.AppendLine();
            _md.AppendLine($"{SystemInfo.graphicsDeviceName} / {SystemInfo.graphicsDeviceType}, {Screen.width}x{Screen.height}, pipeline {(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline ? UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.GetType().Name : "builtin")}, editor={Application.isEditor}, lighting {(lighting ? lighting.Describe() : "none")}");
            int inst = 0; foreach (var d in FindObjectsByType<RefDecor>()) inst += d.InstanceCount;
            _md.AppendLine($"Instanced decor: {inst}; renderers in scene: {FindObjectsByType<Renderer>().Length}");
            _md.AppendLine();
            _md.AppendLine("| preset | view | avg ms | median | p95 | p99 | 1% low fps | cpu main ms | cpu render ms | gpu ms* | draw calls | setpass | tris (M) |");
            _md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            yield return new WaitForSecondsRealtime(2.5f);

            foreach (var preset in PresetList.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0))
            {
                if (lighting) lighting.Apply(preset);
                foreach (var v in RefWorld.Views)
                {
                    transform.SetPositionAndRotation(v.Position, Quaternion.Euler(v.Pitch, v.Yaw, 0f));
                    yield return new WaitForSecondsRealtime(preset == PresetList.Split(',')[0] && v.Name == RefWorld.Views[0].Name ? 3f : 0.8f);
                    yield return Measure(preset, v.Name);
                    yield return Shot($"{Label}_{preset}_{v.Name}.jpg");
                }
                if (MovingSequence && preset == "midday") yield return Moving();
            }
            File.WriteAllText(Path.Combine(OutDir, $"{Label}.md"), _md.ToString());
            Debug.Log("[RefCapture] done: " + OutDir);
            if (QuitWhenDone)
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        }

        private IEnumerator Moving()
        {
            const float seconds = 10f;
            var dts = new List<float>();
            float t0 = Time.realtimeSinceStartup;
            int shot = 0;
            while (true)
            {
                float t = (Time.realtimeSinceStartup - t0) / seconds;
                if (t > 1f) break;
                RefWorld.Path(t, out var pos, out float yaw);
                transform.SetPositionAndRotation(pos, Quaternion.Euler(4f, yaw, 0f));
                yield return null;
                dts.Add(Time.unscaledDeltaTime * 1000f);
                if (t * 8f >= shot + 1) { shot++; yield return Shot($"{Label}_moving_{shot:00}.jpg"); }
            }
            var s = Stats(dts);
            _md.AppendLine($"| midday | moving camera ({dts.Count} frames) | {s.avg:F2} | {s.med:F2} | {s.p95:F2} | {s.p99:F2} | {s.low:F0} | | | | | | |");
        }

        private (float avg, float med, float p95, float p99, float low) Stats(List<float> dts)
        {
            var s = dts.OrderBy(x => x).ToList();
            float P(float q) => s[Mathf.Clamp(Mathf.CeilToInt(q * s.Count) - 1, 0, s.Count - 1)];
            int n1 = Mathf.Max(1, s.Count / 100);
            float worst = s.Skip(s.Count - n1).Average();
            return (s.Average(), P(0.5f), P(0.95f), P(0.99f), 1000f / worst);
        }

        private IEnumerator Measure(string preset, string view)
        {
            var dts = new List<float>(MeasureFrames);
            double cpuMain = 0, cpuRender = 0, gpu = 0; int ft = 0;
            using var draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            using var setp = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            using var tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            long dc = 0, sp = 0, tr = 0;
            var timings = new FrameTiming[1];
            for (int i = 0; i < MeasureFrames; i++)
            {
                yield return null;
                dts.Add(Time.unscaledDeltaTime * 1000f);
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timings) > 0)
                {
                    cpuMain += timings[0].cpuMainThreadFrameTime; cpuRender += timings[0].cpuRenderThreadFrameTime; gpu += timings[0].gpuFrameTime; ft++;
                }
                dc = Math.Max(dc, draws.LastValue); sp = Math.Max(sp, setp.LastValue); tr = Math.Max(tr, tris.LastValue);
            }
            var s = Stats(dts);
            string f(double x) => ft > 0 ? (x / ft).ToString("F2") : "n/a";
            _md.AppendLine($"| {preset} | {view} | {s.avg:F2} | {s.med:F2} | {s.p95:F2} | {s.p99:F2} | {s.low:F0} | {f(cpuMain)} | {f(cpuRender)} | {f(gpu)} | {dc} | {sp} | {tr / 1e6:F2} |");
        }

        private IEnumerator Shot(string file)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToJPG(92));
            Destroy(tex);
        }
    }
}
