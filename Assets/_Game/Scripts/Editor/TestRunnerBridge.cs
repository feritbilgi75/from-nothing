using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace FromNothing.EditorTools
{
    /// <summary>Runs test suites and writes a plain-text report (used by automation / CI and the TEST_REPORT).</summary>
    public static class TestRunnerBridge
    {
        public const string DefaultReport = "Logs/FromNothing_TestReport.txt";

        [MenuItem("From Nothing/Tests/Run EditMode Tests")]
        public static void RunEditModeFromMenu() => RunEditMode(DefaultReport);

        /// <summary>Runs EditMode tests synchronously in the current editor update (EditMode only).</summary>
        public static void RunEditModeSync(string reportPath)
        {
            if (File.Exists(reportPath)) File.Delete(reportPath);
            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            api.RegisterCallbacks(new Callbacks(reportPath));
            var settings = new ExecutionSettings(new Filter { testMode = TestMode.EditMode, assemblyNames = new[] { "FromNothing.Tests.EditMode" } })
            {
                runSynchronously = true,
            };
            api.Execute(settings);
        }

        public static void RunEditMode(string reportPath)
        {
            EditorApplication.delayCall += () =>
            {
                if (File.Exists(reportPath)) File.Delete(reportPath);
                var api = ScriptableObject.CreateInstance<TestRunnerApi>();
                api.RegisterCallbacks(new Callbacks(reportPath));
                api.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode, assemblyNames = new[] { "FromNothing.Tests.EditMode" } }));
            };
        }

        private sealed class Callbacks : ICallbacks
        {
            private readonly string _path;
            public Callbacks(string path) { _path = path; }
            public void RunStarted(ITestAdaptor testsToRun) { }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result) { }

            public void RunFinished(ITestResultAdaptor r)
            {
                var sb = new StringBuilder();
                sb.AppendLine($"RESULT pass={r.PassCount} fail={r.FailCount} skip={r.SkipCount} duration={r.Duration:F2}s");
                Walk(r, sb);
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path)));
                File.WriteAllText(_path, sb.ToString());
                Debug.Log($"[FromNothing] Tests finished: pass={r.PassCount} fail={r.FailCount}. Report: {_path}");
            }

            private static void Walk(ITestResultAdaptor r, StringBuilder sb)
            {
                if (!r.HasChildren)
                {
                    sb.AppendLine($"{r.TestStatus,-8} {r.FullName} ({r.Duration:F2}s)");
                    if (r.TestStatus == TestStatus.Failed) sb.AppendLine("    " + r.Message?.Replace("\n", "\n    "));
                }
                foreach (var c in r.Children) Walk(c, sb);
            }
        }
    }
}
