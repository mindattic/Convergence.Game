using Convergence.Meta;
using UnityEngine;

namespace Convergence.App
{
    /// <summary>
    /// GG-T1330: the studio's legal links, in one place for the About screen and Settings > About. The URLs are
    /// <see cref="StoreLinks"/> (GG-T1542), placeholders until the owner confirms the host (GG-T1541).
    /// </summary>
    public static class Legal
    {
        public const string Studio = "MindAttic LLC";
        public const string PrivacyPolicyUrl = StoreLinks.PrivacyPolicy;
        public const string TermsUrl = StoreLinks.Terms;
        public const string SupportUrl = StoreLinks.Support;

        /// <summary>Resources path of the bundled third-party notices.</summary>
        public const string ThirdPartyNoticesResource = "Legal/ThirdPartyNotices";

        public static string ThirdPartyNotices() => TitledText(ThirdPartyNoticesResource) ?? "Built with Unity.";

        /// <summary>A Resources text written once for both products (tools/credits.py): {title} is the running product's
        /// full title. Null when the resource is missing.</summary>
        public static string TitledText(string resource) =>
            Resources.Load<TextAsset>(resource)?.text.Replace("{title}", GameApp.CreditsTitle);

        /// <summary>The version the player reports (version.txt via PlayerSettings) and this build's id: the first 8
        /// characters of <see cref="Application.buildGUID"/>, "editor" when run in the editor.</summary>
        public static string VersionLine()
        {
            var guid = Application.buildGUID;
            string build = string.IsNullOrEmpty(guid) ? "editor" : guid.Substring(0, Mathf.Min(8, guid.Length));
            return $"{Application.version} (build {build}{(Dev.DevOptions.DevBuild ? ", development" : "")})";
        }

        /// <summary>Resources path of the engine version a build stamps in (GG-T3107, ConvergenceBuild.StampEngineVersion).</summary>
        public const string EngineVersionResource = "Generated/engine-version";

        private static string engineVersion;

        /// <summary>
        /// GG-T3107: the engine version this build runs on (docs/ENGINE.md section 3). The editor reads
        /// Assets/Convergence/engine-version.txt itself, so it is never stale; a player reads the copy its build stamped
        /// into Resources. "?" when neither is there (a build made before the stamp existed).
        /// </summary>
        public static string EngineVersion()
        {
            if (engineVersion != null) return engineVersion;
#if UNITY_EDITOR
            try { engineVersion = System.IO.File.ReadAllText("Assets/Convergence/engine-version.txt").Trim(); }
            catch (System.Exception) { engineVersion = ""; }
#else
            engineVersion = Resources.Load<TextAsset>(EngineVersionResource)?.text.Trim() ?? "";
#endif
            if (engineVersion.Length == 0) engineVersion = "?";
            return engineVersion;
        }

        /// <summary>Opens <paramref name="url"/> in the browser; a test or demo run toasts it instead of leaving the game.</summary>
        public static void Open(string url)
        {
            if (TestMode.Active || DemoMode.Active) { GameApp.I.Toast(url); return; }
            Application.OpenURL(url);
        }
    }
}
