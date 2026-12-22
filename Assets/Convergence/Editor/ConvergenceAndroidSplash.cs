using System;
using System.IO;
using System.Linq;
using System.Security;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Android;
using UnityEngine;

namespace Convergence.EditorTools
{
    /// <summary>
    /// GG-T1519: the Android 12+ system splash (shown on every cold start; Unity's own splash is off) gets the boot
    /// background and the adaptive icon foreground. Runs on every Android build, after Unity writes the Gradle project.
    /// </summary>
    public class ConvergenceAndroidSplash : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 0;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            ConvergenceBuild.ApplyAndroidSplash(path);
            ConvergenceBuild.ApplyAndroidLabel(path);
            ConvergenceBuild.RemoveUnusedPermissions(path);
        }
    }

    public static partial class ConvergenceBuild
    {
        public const string SplashIconSource = AppIconFolder + "app-icon-adaptive-fore-432-00.png";
        public const string SplashIconName = "gg_splash_icon";

        /// <summary>
        /// Rewrites the generated unityLibrary module (<paramref name="libraryPath"/>): copies the 432 px adaptive
        /// foreground to res/drawable-nodpi, points every windowSplashScreenAnimatedIcon in values-v31/styles.xml at it,
        /// and writes PlayerSettings.SplashScreen.backgroundColor (the in-game boot colour) into
        /// staticSplashScreenBackgroundColor. Anything missing only warns.
        /// </summary>
        public static void ApplyAndroidSplash(string libraryPath)
        {
            string res = Path.Combine(libraryPath, "src", "main", "res");
            if (!File.Exists(SplashIconSource))
            {
                Debug.LogWarning("[Build] android splash: missing " + SplashIconSource);
                return;
            }
            string drawable = Path.Combine(res, "drawable-nodpi");
            Directory.CreateDirectory(drawable);
            File.Copy(SplashIconSource, Path.Combine(drawable, SplashIconName + ".png"), true);

            string styles = Path.Combine(res, "values-v31", "styles.xml");
            if (!RewriteXml(styles, "(<item name=\"android:windowSplashScreenAnimatedIcon\">)[^<]*(</item>)",
                    "${1}@drawable/" + SplashIconName + "${2}"))
                Debug.LogWarning("[Build] android splash: no windowSplashScreenAnimatedIcon in " + styles);

            string colors = Path.Combine(res, "values", "colors.xml");
            string hex = "#FF" + ColorUtility.ToHtmlStringRGB(PlayerSettings.SplashScreen.backgroundColor);
            if (!RewriteXml(colors, "(<color name=\"staticSplashScreenBackgroundColor\">)[^<]*(</color>)", "${1}" + hex + "${2}"))
                Debug.LogWarning("[Build] android splash: no staticSplashScreenBackgroundColor in " + colors);

            Debug.Log("[Build] android splash: icon " + SplashIconName + ", background " + hex + " (GG-T1519)");
        }

        /// <summary>
        /// GG-T2195, GG-T3079: the launcher label is the product's own (products.json LauncherLabel: "Convergence" for
        /// Fall of Somnolith, "Prologue" for the Prologue; docs/PRODUCTS.md), set explicitly rather than left to
        /// productName. Rewrites app_name in the launcher and unityLibrary modules' res/values/strings.xml, whichever exist.
        /// </summary>
        public static void ApplyAndroidLabel(string libraryPath)
        {
            string label = SecurityElement.Escape(BuildProductDef().LauncherLabel);
            int written = 0;
            foreach (var module in new[] { libraryPath, Path.Combine(libraryPath, "..", "launcher") })
                if (RewriteXml(Path.Combine(module, "src", "main", "res", "values", "strings.xml"),
                        "(<string name=\"app_name\">)[^<]*(</string>)", "${1}" + label + "${2}"))
                    written++;
            if (written == 0) Debug.LogWarning("[Build] android label: no app_name in strings.xml");
            else Debug.Log("[Build] android label: " + label + " (GG-T2195, GG-T3079)");
        }

        /// <summary>Permissions the Play Asset Delivery library declares for its pack download service, used only by
        /// fast-follow and on-demand packs.</summary>
        private static readonly string[] AssetDeliveryPermissions =
            { "android.permission.FOREGROUND_SERVICE", "android.permission.FOREGROUND_SERVICE_DATA_SYNC" };

        /// <summary>Unity IAP's Google Play Billing library declares this in its own manifest.</summary>
        private const string BillingPermission = "com.android.vending.BILLING";

        /// <summary>
        /// GG-T2434: the split application binary ships the game's data as one install-time asset pack, which Play
        /// installs with the app; the asset delivery library it brings still declares a data-sync foreground service's
        /// permissions for downloading later packs. Convergence has no such pack, so the launcher's manifest removes them
        /// (tools:node="remove" wins the merge): no foreground-service declaration in Play Console, and the merged manifest
        /// keeps to docs/legal/play-data-safety.md (tools/check_aab.py).
        /// GG-T3726: the billing permission goes the same way while the product sells nothing (products.json
        /// <c>Monetized</c> false). A manifest rule rather than leaving the package out: the purchase code stays compiled
        /// and checked, and turning <c>Monetized</c> on brings the permission back with no other change.
        /// </summary>
        public static void RemoveUnusedPermissions(string libraryPath)
        {
            string file = Path.Combine(libraryPath, "..", "launcher", "src", "main", "AndroidManifest.xml");
            if (!File.Exists(file)) { Debug.LogWarning("[Build] android permissions: no launcher AndroidManifest.xml"); return; }
            string xml = File.ReadAllText(file);
            if (!xml.Contains("xmlns:tools="))
                xml = Regex.Replace(xml, @"<manifest\b","<manifest xmlns:tools=\"http://schemas.android.com/tools\"", RegexOptions.None, TimeSpan.FromSeconds(1));
            var remove = BuildProductDef().Monetized ? AssetDeliveryPermissions : AssetDeliveryPermissions.Append(BillingPermission).ToArray();
            var add = new System.Text.StringBuilder();
            foreach (var perm in remove)
                if (!xml.Contains("\"" + perm + "\" tools:node=\"remove\""))
                    add.Append("  <uses-permission android:name=\"").Append(perm).Append("\" tools:node=\"remove\" />\n");
            int at = xml.IndexOf("<application", StringComparison.Ordinal);
            if (at < 0) { Debug.LogWarning("[Build] android permissions: no <application> in the launcher manifest"); return; }
            File.WriteAllText(file, xml.Insert(at, add.ToString()));
            Debug.Log("[Build] android permissions removed: " + string.Join(", ", remove) + " (GG-T2434, GG-T3726)");
        }

        private static bool RewriteXml(string file, string pattern, string replacement)
        {
            if (!File.Exists(file)) return false;
            string xml = File.ReadAllText(file);
            if (!Regex.IsMatch(xml, pattern)) return false;
            File.WriteAllText(file, Regex.Replace(xml, pattern, replacement));
            return true;
        }
    }
}
