#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace Convergence.EditorTools
{
    /// <summary>
    /// App Store privacy and export compliance (GG-T1532). Copies the game's privacy manifest,
    /// <c>Plugins/iOS/PrivacyInfo.xcprivacy</c>, into the app target of the exported Xcode project (Unity merges the
    /// same file into UnityFramework's manifest, where the IL2CPP code that calls the declared APIs lives); sets
    /// <c>ITSAppUsesNonExemptEncryption</c> to false, since the game only hashes (SHA-256 for save codes and the wallet)
    /// and uses the OS's HTTPS, so App Store Connect stops asking on every upload; and fails the export if it links
    /// AdSupport or AppTrackingTransparency or declares <c>NSUserTrackingUsageDescription</c>: the game does not track
    /// (docs/release/StoreReadiness.md I5), so any of those means a package started to.
    /// </summary>
    public static class IosPrivacyCompliance
    {
        private const string ManifestSource = "Assets/Convergence/Plugins/iOS/PrivacyInfo.xcprivacy";
        private const string ManifestFile = "PrivacyInfo.xcprivacy";
        private static readonly string[] TrackingFrameworks = { "AdSupport.framework", "AppTrackingTransparency.framework" };

        [PostProcessBuild(102)]
        public static void OnPostprocessBuild(BuildTarget target, string pathToBuiltProject)
        {
            if (target != BuildTarget.iOS) return;
            AddPrivacyManifest(pathToBuiltProject);
            SetExportCompliance(pathToBuiltProject);
        }

        private static void AddPrivacyManifest(string pathToBuiltProject)
        {
            File.Copy(Path.GetFullPath(ManifestSource), Path.Combine(pathToBuiltProject, ManifestFile), true);
            var projPath = PBXProject.GetPBXProjectPath(pathToBuiltProject);
            var proj = new PBXProject();
            proj.ReadFromFile(projPath);
            var mainTarget = proj.GetUnityMainTargetGuid();
            foreach (var targetGuid in new[] { mainTarget, proj.GetUnityFrameworkTargetGuid() })
                foreach (var framework in TrackingFrameworks)
                    if (proj.ContainsFramework(targetGuid, framework))
                        throw new BuildFailedException($"iOS export links {framework}, but the game declares no tracking (GG-T1532; docs/release/StoreReadiness.md I5)");
            if (string.IsNullOrEmpty(proj.FindFileGuidByProjectPath(ManifestFile)))
            {
                var fileGuid = proj.AddFile(ManifestFile, ManifestFile, PBXSourceTree.Source);
                proj.AddFileToBuildSection(mainTarget, proj.GetResourcesBuildPhaseByTarget(mainTarget), fileGuid);
                proj.WriteToFile(projPath);
            }
            UnityEngine.Debug.Log($"[Build] iOS privacy manifest in the app target ({ManifestFile}, GG-T1532)");
        }

        private static void SetExportCompliance(string pathToBuiltProject)
        {
            var plistPath = Path.Combine(pathToBuiltProject, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            if (plist.root.values.ContainsKey("NSUserTrackingUsageDescription"))
                throw new BuildFailedException("Info.plist declares NSUserTrackingUsageDescription, but the game does not track (GG-T1532)");
            plist.root.SetBoolean("ITSAppUsesNonExemptEncryption", false);
            plist.WriteToFile(plistPath);
            UnityEngine.Debug.Log("[Build] iOS export compliance: ITSAppUsesNonExemptEncryption = false (GG-T1532)");
        }
    }
}
#endif
