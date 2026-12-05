using System.IO;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace Anatomia.EditorTools
{
    // Temporary, opt-in verification runner. Removed after the local verification completes.
    [InitializeOnLoad]
    static class VRUxVerificationRunner
    {
        static TestRunnerApi s_Runner;
        static VRUxVerificationRunner() => EditorApplication.update += Check;
        static void Check()
        {
            if (!File.Exists("Logs/vr-ux/run.request") || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            File.Delete("Logs/vr-ux/run.request");
            EditorApplication.update -= Check;
            s_Runner = ScriptableObject.CreateInstance<TestRunnerApi>();
            s_Runner.RegisterCallbacks(new Results());
            s_Runner.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode, testNames = new[] { "Anatomia.Tests.VRExperienceTests" } }) { runSynchronously = true });
        }
        sealed class Results : ICallbacks
        {
            public void RunStarted(ITestAdaptor tests) { }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result) { }
            public void RunFinished(ITestResultAdaptor result)
            {
                TestRunnerApi.SaveResultToFile(result, Path.GetFullPath("Logs/vr-ux/results.xml"));
                Debug.Log($"[Anatomia][VR UX] {result.ResultState}: {result.PassCount} passed, {result.FailCount} failed.");
            }
        }
    }
}
