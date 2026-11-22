using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Anatomia.EditorTools
{
    /// <summary>
    /// macOS requires NSCameraUsageDescription in Info.plist before an app may open the webcam
    /// (otherwise the OS terminates it). Unity does not add it for standalone builds, so it is
    /// inserted after each macOS build.
    /// </summary>
    public class MacCameraPermissionPostprocess : IPostprocessBuildWithReport
    {
        public int callbackOrder => 100;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.StandaloneOSX) return;
            var plist = Path.Combine(report.summary.outputPath, "Contents", "Info.plist");
            if (!File.Exists(plist)) { Debug.LogWarning("[Anatomia] Info.plist not found: " + plist); return; }
            var text = File.ReadAllText(plist);
            if (!InsertCameraUsage(ref text, AnatomiaProjectSetup.CameraUsage)) return;
            File.WriteAllText(plist, text);
            Debug.Log("[Anatomia] NSCameraUsageDescription added to " + plist);
        }

        /// <summary>Adds the key before the root dict closes. Returns false if already present.</summary>
        public static bool InsertCameraUsage(ref string plist, string description)
        {
            if (plist.Contains("NSCameraUsageDescription")) return false;
            int idx = plist.LastIndexOf("</dict>", System.StringComparison.Ordinal);
            if (idx < 0) return false;
            var escaped = System.Security.SecurityElement.Escape(description);
            plist = plist.Insert(idx, "\t<key>NSCameraUsageDescription</key>\n\t<string>" + escaped + "</string>\n");
            return true;
        }
    }
}
