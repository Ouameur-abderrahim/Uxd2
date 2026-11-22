using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;

namespace Anatomia.EditorTools
{
    /// <summary>
    /// Lets command-line tooling drive a running editor (e.g. during a Unity Remote session).
    /// Write commands, one per line, to Temp/anatomia_command and focus the editor:
    ///   setup            → Build ▸ Everything + validation (results in the Console / Editor.log)
    ///   play [scene]     → open the scene (optional) and enter Play mode
    ///   stop             → leave Play mode
    ///   tests            → run the EditMode tests (summary in Logs/editmode-inside.txt + XML)
    ///   buildmac         → build the macOS player (Builds/macOS)
    /// A running Play session is stopped before "setup" or "play".
    /// </summary>
    [InitializeOnLoad]
    static class PlayModeRequest
    {
        const string CommandFile = "Temp/anatomia_command";
        const string LegacyFile = "Temp/anatomia_play_request";

        static PlayModeRequest() => EditorApplication.update += Poll;

        static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (File.Exists(LegacyFile))
            {
                var scene = File.ReadAllText(LegacyFile).Trim();
                File.Delete(LegacyFile);
                File.WriteAllText(CommandFile, "play " + scene);
            }
            if (!File.Exists(CommandFile)) return;
            var lines = File.ReadAllLines(CommandFile);
            if (lines.Length == 0) { File.Delete(CommandFile); return; }
            var cmd = lines[0].Trim();
            bool needsEdit = cmd == "setup" || cmd.StartsWith("play") || cmd == "tests" || cmd == "buildmac";
            if (s_TestsRunning) return;
            if (EditorApplication.isPlaying)
            {
                if (needsEdit || cmd == "stop")
                {
                    if (!EditorApplication.isPlayingOrWillChangePlaymode) return; // already exiting
                    EditorApplication.ExitPlaymode();
                    if (cmd == "stop") Consume(lines);
                }
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Consume(lines);
            if (cmd == "setup")
            {
                UnityEngine.Debug.Log("[Anatomia] Command: setup");
                AnatomiaSceneBuilder.BuildEverything();
                var issues = AnatomiaValidator.ValidateAll();
                foreach (var i in issues) UnityEngine.Debug.LogError("[Anatomia][Validation] " + i);
                UnityEngine.Debug.Log(issues.Count == 0 ? "[Anatomia][Validation] OK — 0 issues" : $"[Anatomia][Validation] {issues.Count} issue(s)");
            }
            else if (cmd == "tests")
            {
                UnityEngine.Debug.Log("[Anatomia] Command: tests");
                s_TestsRunning = true;
                var api = UnityEngine.ScriptableObject.CreateInstance<TestRunnerApi>();
                api.RegisterCallbacks(new Callbacks());
                api.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode, assemblyNames = new[] { "Anatomia.Tests.EditMode" } }));
            }
            else if (cmd == "buildmac")
            {
                UnityEngine.Debug.Log("[Anatomia] Command: buildmac");
                AnatomiaBatch.BuildMac();
            }
            else if (cmd.StartsWith("play"))
            {
                var scene = cmd.Length > 4 ? cmd.Substring(4).Trim() : "";
                if (!string.IsNullOrEmpty(scene) && EditorSceneManager.GetActiveScene().path != scene && File.Exists(scene))
                    EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
                // an explicit scene is played as is (PlayFromHome restores the Home start afterwards)
                if (!string.IsNullOrEmpty(scene)) EditorSceneManager.playModeStartScene = null;
                UnityEngine.Debug.Log("[Anatomia] Play mode requested from the command line: " + EditorSceneManager.GetActiveScene().path);
                EditorApplication.EnterPlaymode();
            }
        }

        static bool s_TestsRunning;

        class Callbacks : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun) { }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result) { }
            public void RunFinished(ITestResultAdaptor result)
            {
                s_TestsRunning = false;
                var sb = new System.Text.StringBuilder();
                sb.AppendLine($"total={result.PassCount + result.FailCount + result.SkipCount + result.InconclusiveCount} passed={result.PassCount} failed={result.FailCount} skipped={result.SkipCount}");
                void Walk(ITestResultAdaptor r)
                {
                    if (!r.HasChildren && r.TestStatus == TestStatus.Failed) sb.AppendLine("FAIL " + r.FullName + " : " + r.Message);
                    foreach (var c in r.Children) Walk(c);
                }
                Walk(result);
                Directory.CreateDirectory("Logs");
                File.WriteAllText("Logs/editmode-inside.txt", sb.ToString());
                File.WriteAllText("Logs/editmode-results.xml", result.ToXml().OuterXml);
                UnityEngine.Debug.Log("[Anatomia][Tests] " + sb.ToString().Replace("\n", " | "));
            }
        }

        static void Consume(string[] lines)
        {
            if (lines.Length <= 1) File.Delete(CommandFile);
            else File.WriteAllLines(CommandFile, lines[1..]);
        }
    }
}
