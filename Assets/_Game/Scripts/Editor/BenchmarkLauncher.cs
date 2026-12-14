using FromNothing.Game;
using UnityEditor;
using UnityEngine;

namespace FromNothing.EditorTools
{
    /// <summary>
    /// Runs a queue of VisualBenchmark jobs unattended: enters Play Mode, starts the job once the session exists,
    /// the benchmark exits Play when done, then the next job starts. Queue survives domain reloads (SessionState).
    /// Job format: "seed|label|outDir|t1,t2,...". Never edit scripts while a queue is running.
    /// </summary>
    [InitializeOnLoad]
    public static class BenchmarkLauncher
    {
        private const string Key = "FN.BenchmarkQueue";
        private const string RunningKey = "FN.BenchmarkRunning";

        static BenchmarkLauncher() { EditorApplication.update += Tick; }

        public static void Queue(params string[] jobs)
        {
            string cur = SessionState.GetString(Key, "");
            foreach (var j in jobs) cur = string.IsNullOrEmpty(cur) ? j : cur + "\n" + j;
            SessionState.SetString(Key, cur);
        }

        public static string Pending => SessionState.GetString(Key, "");
        public static void Clear() { SessionState.EraseString(Key); SessionState.EraseBool(RunningKey); }

        private static void Tick()
        {
            string q = SessionState.GetString(Key, "");
            bool running = SessionState.GetBool(RunningKey, false);
            if (!EditorApplication.isPlaying)
            {
                if (running) SessionState.SetBool(RunningKey, false); // a job finished (benchmark stopped Play)
                if (!string.IsNullOrEmpty(q) && !EditorApplication.isCompiling && !EditorApplication.isPlayingOrWillChangePlaymode)
                    EditorApplication.isPlaying = true;
                return;
            }
            if (running || string.IsNullOrEmpty(q) || NetworkSession.Instance == null) return;
            if (Time.realtimeSinceStartup < 2f) return;
            int nl = q.IndexOf('\n');
            string job = nl < 0 ? q : q.Substring(0, nl);
            SessionState.SetString(Key, nl < 0 ? "" : q.Substring(nl + 1));
            var parts = job.Split('|');
            var times = System.Array.ConvertAll(parts[3].Split(','), s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture));
            VisualBenchmark.Motion = parts.Length > 4 && parts[4].Contains("motion");
            VisualBenchmark.Sweep = parts.Length > 4 && parts[4].Contains("sweep");
            VisualBenchmark.Extended = !(parts.Length > 4 && parts[4].Contains("basic"));
            SessionState.SetBool(RunningKey, true);
            VisualBenchmark.Run(ulong.Parse(parts[0]), parts[2], parts[1], times);
        }
    }
}
