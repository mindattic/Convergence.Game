using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Convergence.EditorTools
{
    /// <summary>
    /// Command-line entry points (Unity -batchmode -executeMethod Convergence.EditorTools.ConvergenceBuild.X).
    /// The one scene is an empty shell — GameApp builds everything at runtime — so this file is the
    /// only "scene authoring" the project has.
    /// </summary>
    public static partial class ConvergenceBuild
    {
        public const string ScenePath = "Assets/Convergence/Scenes/Main.unity";

        [MenuItem("Convergence/Ensure Main Scene")]
        public static void EnsureScene()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
                Debug.Log("[Build] created " + ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.bundleVersion = Version();
            ApplyAppIcons();
            EnsureRenderPipeline();
            AssetDatabase.SaveAssets();
        }

        public const string RenderPipelineFolder = "Assets/Convergence/Rendering/";

        /// <summary>
        /// GG-T3048: Unity 7 removed the Built-In Render Pipeline, so with no pipeline asset every camera renders nothing.
        /// The game renders on the Universal Render Pipeline: one forward renderer and its pipeline asset, made here by
        /// code (no editor work) and set as the default for Graphics and every Quality level. HDR stays on for the
        /// Somnolith and Moon rigs' bloom; no shadows, as the rigs' lights cast none.
        /// </summary>
        public static void EnsureRenderPipeline()
        {
            const string rendererPath = RenderPipelineFolder + "ConvergenceRenderer.asset";
            const string pipelinePath = RenderPipelineFolder + "ConvergenceURP.asset";
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            if (pipeline == null)
            {
                Directory.CreateDirectory(RenderPipelineFolder);
                var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                renderer.renderingMode = RenderingMode.Forward; // the satellite shader lights through the forward light loop
                AssetDatabase.CreateAsset(renderer, rendererPath);
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                pipeline.supportsHDR = true;
                pipeline.msaaSampleCount = 1;
                pipeline.supportsCameraDepthTexture = false;
                pipeline.supportsCameraOpaqueTexture = false;
                AssetDatabase.CreateAsset(pipeline, pipelinePath);
                Debug.Log("[Build] created the Universal render pipeline (" + pipelinePath + ")");
            }
            if (GraphicsSettings.defaultRenderPipeline != pipeline) GraphicsSettings.defaultRenderPipeline = pipeline;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                if (QualitySettings.renderPipeline != pipeline) QualitySettings.renderPipeline = pipeline;
            }
            QualitySettings.SetQualityLevel(current, false);
        }

        public const string AppIconFolder = "Assets/Convergence/AppIcon/";

        /// <summary>
        /// GG-T486: the app icon from Assets/Convergence/AppIcon (tools/app_icon.py, GG-T3857): the 1024 master as
        /// the default icon for every platform, and on Android each legacy, round and adaptive (background + foreground
        /// layer, plus the Android 13+ themed-icon monochrome layer) slot gets the file drawn at its own size; the TV banner slots
        /// (Unity 7, 16:9) stay empty. Uses the generic PlatformIcon API, not
        /// UnityEditor.Android.AndroidPlatformIconKind, so the editor compiles whatever the active target is (the Android
        /// extension only loads while Android is active; see EmbedAndroidSymbols). A missing file only warns.
        /// </summary>
        [MenuItem("Convergence/Apply App Icons")]
        public static void ApplyAppIcons()
        {
            Texture2D Load(string name)
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(AppIconFolder + name + ".png");
                if (t == null) Debug.LogWarning("[Build] app icon: missing " + AppIconFolder + name + ".png");
                return t;
            }

            var master = Load("app-icon-00");
            if (master != null) PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { master }, IconKind.Any);

            // GG-T3857: the Windows/desktop exe embeds each size as drawn for it (tools/app_icon.py: the framing tightens as it
            // shrinks), not the master reduced.
            var desktop = UnityEditor.Build.NamedBuildTarget.Standalone;
            var sizes = PlayerSettings.GetIconSizes(desktop, IconKind.Any);
            var drawn = new Texture2D[sizes.Length];
            for (int i = 0; i < sizes.Length; i++)
                drawn[i] = AssetDatabase.LoadAssetAtPath<Texture2D>($"{AppIconFolder}app-icon-rounded-{sizes[i]}-00.png")
                    ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{AppIconFolder}app-icon-legacy-{sizes[i]}-00.png") ?? Load("app-icon-rounded-1024-00");
            PlayerSettings.SetIcons(desktop, drawn, IconKind.Any);
            Debug.Log("[Build] desktop icon sizes: " + string.Join(" ", sizes));
            foreach (var k in PlayerSettings.GetSupportedIconKinds(UnityEditor.Build.NamedBuildTarget.iOS))
                foreach (var ic in PlayerSettings.GetPlatformIcons(UnityEditor.Build.NamedBuildTarget.iOS, k)) Debug.Log($"[Build] ios icon {k} {ic.width} layers {ic.maxLayerCount}");

            var android = UnityEditor.Build.NamedBuildTarget.Android;
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(android))
            {
                var icons = PlayerSettings.GetPlatformIcons(android, kind);
                foreach (var icon in icons)
                {
                    int s = icon.width;
                    // Unity 7's Android TV adaptive banner (16:9) shares this API; the game ships no TV banner, so its
                    // slots are cleared.
                    if (icon.width != icon.height) { icon.SetTextures(new Texture2D[icon.maxLayerCount]); continue; }
                    if (icon.maxLayerCount >= 2)
                    {
                        // Background, foreground, then (Unity 7, Android 13+ themed icons) the optional monochrome layer:
                        // SetTextures takes exactly maxLayerCount textures, and a missing monochrome stays null.
                        var layers = new Texture2D[icon.maxLayerCount];
                        layers[0] = Load($"app-icon-adaptive-back-{s}-00");
                        layers[1] = Load($"app-icon-adaptive-fore-{s}-00");
                        if (layers.Length > 2)
                            layers[2] = AssetDatabase.LoadAssetAtPath<Texture2D>($"{AppIconFolder}app-icon-adaptive-mono-{s}-00.png");
                        icon.SetTextures(layers);
                    }
                    else if (kind.ToString().IndexOf("round", StringComparison.OrdinalIgnoreCase) >= 0)
                        icon.SetTexture(Load($"app-icon-round-{s}-00"));
                    else
                        icon.SetTexture(Load($"app-icon-legacy-{s}-00"));
                }
                PlayerSettings.SetPlatformIcons(android, kind, icons);
            }

            // GG-T1533: iOS (App, Spotlight, Settings, Notification, Marketing) gets the alpha-free copies from
            // tools/app_icon.py, since the App Store rejects an icon with alpha; a size without its own file
            // takes the 1024.
            var ios = UnityEditor.Build.NamedBuildTarget.iOS;
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(ios))
            {
                var icons = PlayerSettings.GetPlatformIcons(ios, kind);
                foreach (var icon in icons)
                    icon.SetTexture(AssetDatabase.LoadAssetAtPath<Texture2D>($"{AppIconFolder}app-icon-ios-{icon.width}-00.png")
                        ?? Load("app-icon-ios-1024-00"));
                PlayerSettings.SetPlatformIcons(ios, kind, icons);
            }
            Debug.Log("[Build] app icon applied (GG-T486, GG-T1533)");
        }

        private static bool CommandLine(string flag) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), flag) >= 0;

        private static string Version()
        {
            try { return File.ReadAllText("version.txt").Trim(); } catch { return "1.0.0"; }
        }

        /// <summary>GG-T3107: the engine's version file (docs/ENGINE.md section 3), one X.Y.Z line.</summary>
        public const string EngineVersionFile = "Assets/Convergence/engine-version.txt";

        /// <summary>GG-T3107: the git-ignored copy a player build loads (<see cref="Convergence.App.Legal.EngineVersion"/>).</summary>
        public const string EngineVersionStamp = "Assets/Convergence/Resources/Generated/engine-version.txt";

        /// <summary>The engine version in <see cref="EngineVersionFile"/>; fails the build when it is missing or not X.Y.Z.</summary>
        public static string EngineVersion()
        {
            string v = File.Exists(EngineVersionFile) ? File.ReadAllText(EngineVersionFile).Trim() : "";
            if (!System.Text.RegularExpressions.Regex.IsMatch(v, @"^\d+\.\d+\.\d+$"))
                throw new UnityEditor.Build.BuildFailedException($"[Build] {EngineVersionFile} must hold one X.Y.Z line, found '{v}'");
            return v;
        }

        /// <summary>
        /// GG-T3107: copies the engine version into Resources (<see cref="EngineVersionStamp"/>) so the player can show it,
        /// and logs <c>[Build] Engine: version X.Y.Z</c>, the line tools/release.ps1 reads into release.json.
        /// </summary>
        public static void StampEngineVersion()
        {
            string v = EngineVersion();
            string old = File.Exists(EngineVersionStamp) ? File.ReadAllText(EngineVersionStamp).Trim() : null;
            if (old != v)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(EngineVersionStamp));
                File.WriteAllText(EngineVersionStamp, v + "\n");
                AssetDatabase.ImportAsset(EngineVersionStamp, ImportAssetOptions.ForceSynchronousImport);
            }
            Debug.Log($"[Build] Engine: version {v}");
        }

        [MenuItem("Convergence/Build Windows (Development)")]
        public static void BuildWindowsDev() => Build(BuildTarget.StandaloneWindows64, ArgValue("-buildOutput") ?? "Build/Windows/Convergence.exe", true);

        /// <summary>The value after <paramref name="flag"/> on the command line, or null (GG-T707: <c>-buildOutput DIR/Convergence.exe</c>
        /// builds the dev player somewhere else, so a build never has to overwrite Build/Windows while players run from it).</summary>
        private static string ArgValue(string flag)
        {
            var a = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(a, flag);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        /// <summary>GG-T3761: the Windows release player, one folder per product (<see cref="WindowsReleaseOutput"/>), so
        /// building one product never overwrites the other. tools/release_windows.ps1 packages it.</summary>
        public static void BuildWindowsRelease() => Build(BuildTarget.StandaloneWindows64, WindowsReleaseOutput, false, store: true);

        /// <summary>Build/WindowsRelease/&lt;Product&gt;/Convergence.exe, or Build/WindowsUnsigned/&lt;Product&gt;/Convergence.exe when
        /// tools/build.ps1 -AllowUnsigned (GG_UNSIGNED=1) skipped the asset sign-off: a build that must not be published
        /// never sits where a release is packaged from.</summary>
        public static string WindowsReleaseOutput =>
            $"Build/{(Environment.GetEnvironmentVariable("GG_UNSIGNED") == "1" ? "WindowsUnsigned" : "WindowsRelease")}/{ProductFileName}/Convergence.exe";

        /// <summary>The owner's own copy (tools/run.ps1, never published): the Developer Scene and Developer options are
        /// compiled in, so an effect opens alone from the Studio or tools/effects.py play. Without -profiler it is not a
        /// Unity Development build, so it runs like the release and draws no watermark.</summary>
        public static void BuildWindowsOwner() => Build(BuildTarget.StandaloneWindows64, "Build/WindowsOwner/Convergence.exe", true);

        /// <summary>Fall of Somnolith's Play package. A build takes its product's own from products.json (GG-T3079,
        /// <see cref="BuildProductDef"/>); this constant only names the full game's.</summary>
        public const string AndroidPackage = "com.mindattic.convergence";

        /// <summary>The tallest screen Android may open the game on without letterboxing it (height / width). The device
        /// matrix (tools/devices.json, docs/BIBLE.md 26.5) tops out at the Galaxy Z Fold5 cover, 23.1:9 (2.56), with the
        /// Z Flip main screen at 22:9 (2.44); a lower cap puts both in Android's own black bars.</summary>
        public const float AndroidMaxAspectRatio = 2.6f;

        /// <summary>The serialized androidSupportedAspectRatio value for "Custom" (0 legacy wide screen, 1 native, 2 custom).
        /// Unity 6 dropped the internal AspectRatioMode enum; PlayerSettings.Android.supportedAspectRatioMode is a plain
        /// internal int now.</summary>
        private const int AndroidAspectRatioModeCustom = 2;

        /// <summary>GG-T2027: the screen settings both Android builds share. A custom max aspect of
        /// <see cref="AndroidMaxAspectRatio"/> (the Custom aspect ratio mode, only settable through the serialized
        /// PlayerSettings); rendering into the display cutout (Unity writes layoutInDisplayCutoutMode shortEdges), with
        /// <c>GameApp.ApplySafeArea</c> keeping content inside <see cref="Screen.safeArea"/>; and a resizeable activity, so
        /// folding or unfolding a Fold hands the running game the new size instead of restarting or letterboxing it.</summary>
        private static void ApplyAndroidScreen()
        {
            var so = new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"));
            var mode = so.FindProperty("androidSupportedAspectRatio");
            if (mode == null)
                throw new UnityEditor.Build.BuildFailedException("[Build] Android: can't set PlayerSettings' aspect ratio mode to Custom (androidSupportedAspectRatio not found)");
            mode.intValue = AndroidAspectRatioModeCustom;
            so.ApplyModifiedPropertiesWithoutUndo();
            PlayerSettings.Android.maxAspectRatio = AndroidMaxAspectRatio;
            PlayerSettings.Android.renderOutsideSafeArea = true;
            PlayerSettings.Android.resizeableActivity = true;
            Debug.Log($"[Build] Android: max aspect {AndroidMaxAspectRatio}, cutout shortEdges, resizeable activity");
        }

        /// <summary>The development APK, Build/Android/&lt;Product&gt;.apk (GG-T3079; ARM64 only: Unity 7 dropped x86_64, so the emulator runs an ARM64 system image; tools/androidcheck.py). Debug-signed.
        /// <c>tools/build.ps1 -Platform Android -Dev</c>.</summary>
        public static void BuildAndroid()
        {
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            ApplyAndroidScreen();
            EditorUserBuildSettings.buildAppBundle = false;
            // GG-T549: the dev APK is GLES3-first. A development build labels every Vulkan object, and the Android
            // Emulator's Vulkan driver (vulkan.ranchu) crashes in vk_common_SetDebugUtilsObjectNameEXT ~3 min in, so
            // emulator testing no longer depends on the Emulator Suite hiding Vulkan. Real phones that lack GLES3 still
            // fall back to Vulkan. -vulkan: Vulkan-only test build (diagnostics). The release bundle
            // (BuildAndroidRelease) keeps Unity's automatic list.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, CommandLine("-vulkan")
                ? new[] { UnityEngine.Rendering.GraphicsDeviceType.Vulkan }
                : new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3, UnityEngine.Rendering.GraphicsDeviceType.Vulkan });
            Build(BuildTarget.Android, $"Build/Android/{ProductFileName}{(CommandLine("-vulkan") ? "-vulkan" : "")}.apk", true);
        }

        /// <summary>
        /// GG-T478: the Google Play build — an Android App Bundle, Build/AndroidRelease/&lt;Product&gt;.aab (GG-T3079), IL2CPP, ARM64 only, no development flags,
        /// target SDK = the highest installed (Play's floor rises every year), version code bumped (see
        /// <see cref="AndroidVersionCode"/>). Signed with the upload keystore named by the environment
        /// (GG_ANDROID_KEYSTORE, GG_ANDROID_KEYSTORE_PASS, GG_ANDROID_KEY_ALIAS, GG_ANDROID_KEY_PASS — tools/build.ps1
        /// loads them from the git-ignored android-signing.env); with none, Unity's debug key signs it and the log says
        /// it can't go to Play. The keystore path is put back afterwards, so ProjectSettings never records a machine's
        /// key, and the passwords are never written anywhere (Unity keeps them in memory only). docs/RELEASE_BUILD.md.
        /// <c>tools/build.ps1 -Platform Android</c>.
        /// </summary>
        public static void BuildAndroidRelease()
        {
            // A release bundle must be upload-signed: refuse up front (before any PlayerSettings change) rather than finish
            // "successfully" with a debug-signed .aab Play rejects. A deliberate local bundletool test opts in with
            // -allowDebugSigning or GG_ANDROID_ALLOW_DEBUG_SIGNING=1.
            var keystore = Environment.GetEnvironmentVariable("GG_ANDROID_KEYSTORE");
            bool allowDebugSigning = CommandLine("-allowDebugSigning") || Environment.GetEnvironmentVariable("GG_ANDROID_ALLOW_DEBUG_SIGNING") == "1";
            if ((string.IsNullOrEmpty(keystore) || !File.Exists(keystore)) && !allowDebugSigning)
                throw new UnityEditor.Build.BuildFailedException(string.IsNullOrEmpty(keystore)
                    ? "[Build] Android release: GG_ANDROID_KEYSTORE isn't set, so the bundle would be DEBUG-signed and Google Play refuses it (docs/RELEASE_BUILD.md). Pass -allowDebugSigning (or GG_ANDROID_ALLOW_DEBUG_SIGNING=1) for a local test bundle."
                    : $"[Build] Android release: GG_ANDROID_KEYSTORE '{keystore}' doesn't exist (docs/RELEASE_BUILD.md). Pass -allowDebugSigning (or GG_ANDROID_ALLOW_DEBUG_SIGNING=1) for a local test bundle.");
            var nt = UnityEditor.Build.NamedBuildTarget.Android;
            // GG-T3578: ProjectSettings.asset keeps the dev APK's min SDK and graphics APIs; this build's own are put back below.
            var oldMinSdk = PlayerSettings.Android.minSdkVersion;
            bool oldAutoApis = PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.Android);
            var oldApis = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);
            int oldCode = PlayerSettings.Android.bundleVersionCode;
            bool hadSplit = PlayerSettings.Android.splitApplicationBinary;
            bool hadCustom = PlayerSettings.Android.useCustomKeystore;
            string oldStore = PlayerSettings.Android.keystoreName, oldAlias = PlayerSettings.Android.keyaliasName;
            var store = Environment.GetEnvironmentVariable("GG_ANDROID_KEYSTORE");
            bool signed = !string.IsNullOrEmpty(store) && File.Exists(store);
            try
            {
                PlayerSettings.SetScriptingBackend(nt, ScriptingImplementation.IL2CPP);
                PlayerSettings.SetIl2CppCodeGeneration(nt, UnityEditor.Build.Il2CppCodeGeneration.OptimizeSpeed);
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
                // GG-T725: Play release floor is Android 12 (BIBLE 26.3); the dev APK (BuildAndroid) stays at 26 for BlueStacks 5.
                PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel31;
                PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
                ApplyAndroidScreen();
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, true);
                CheckPlayTargets();
                PlayerSettings.Android.bundleVersionCode = AndroidVersionCode();
                EditorUserBuildSettings.buildAppBundle = true;
                // GG-T2434 (owner 2026-12-07): the game's data ships as Unity's install-time asset pack (Play Asset Delivery), so
                // the base module holds the code and first scene and stays far under Play's 200 MB base cap as the world grows;
                // Play installs the pack with the app, and the player reads it like the base data. Off again afterwards.
                PlayerSettings.Android.splitApplicationBinary = true;
                EmbedAndroidSymbols();
                if (signed)
                {
                    PlayerSettings.Android.useCustomKeystore = true;
                    PlayerSettings.Android.keystoreName = Path.GetFullPath(store);
                    PlayerSettings.Android.keystorePass = Environment.GetEnvironmentVariable("GG_ANDROID_KEYSTORE_PASS") ?? "";
                    PlayerSettings.Android.keyaliasName = Environment.GetEnvironmentVariable("GG_ANDROID_KEY_ALIAS") ?? "upload";
                    // An empty GG_ANDROID_KEY_PASS (a blank line in android-signing.env) means "same as the keystore", like unset.
                    var keyPass = Environment.GetEnvironmentVariable("GG_ANDROID_KEY_PASS");
                    PlayerSettings.Android.keyaliasPass = string.IsNullOrEmpty(keyPass) ? PlayerSettings.Android.keystorePass : keyPass;
                    Debug.Log($"[Build] Android: signing with the upload key '{PlayerSettings.Android.keyaliasName}' from {Path.GetFileName(store)}");
                }
                else
                {
                    PlayerSettings.Android.useCustomKeystore = false;
                    Debug.LogWarning(string.IsNullOrEmpty(store)
                        ? "[Build] Android: no GG_ANDROID_KEYSTORE — the bundle is DEBUG-signed and Google Play will refuse it (docs/RELEASE_BUILD.md)"
                        : $"[Build] Android: GG_ANDROID_KEYSTORE '{store}' doesn't exist — the bundle is DEBUG-signed (docs/RELEASE_BUILD.md)");
                }
                Debug.Log($"[Build] Android: version {PlayerSettings.bundleVersion} ({PlayerSettings.Android.bundleVersionCode})");
                Build(BuildTarget.Android, $"Build/AndroidRelease/{ProductFileName}.aab", false, exitWhenDone: false, store: true);
            }
            finally
            {
                PlayerSettings.Android.keystorePass = "";
                PlayerSettings.Android.keyaliasPass = "";
                PlayerSettings.Android.useCustomKeystore = hadCustom;
                if (signed) { PlayerSettings.Android.keystoreName = oldStore; PlayerSettings.Android.keyaliasName = oldAlias; }
                PlayerSettings.Android.bundleVersionCode = oldCode;
                PlayerSettings.Android.minSdkVersion = oldMinSdk;
                PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, oldApis);
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, oldAutoApis);
                EditorUserBuildSettings.buildAppBundle = false;
                PlayerSettings.Android.splitApplicationBinary = hadSplit;
                AssetDatabase.SaveAssets();
            }
            if (Application.isBatchMode) EditorApplication.Exit(lastResult == BuildResult.Succeeded ? 0 : 1);
        }

        /// <summary>Google Play's current target API level for new apps and updates (API 36 from 31 Aug 2026; confirm on
        /// Google's "Target API level requirements" page and raise it each year).</summary>
        public const int PlayRequiredTargetSdk = 36;
        private const int PlayMinSdk = 31;

        /// <summary>
        /// GG-T1515: the release bundle's SDK levels are checked before the build, so a stale Android SDK install can't ship
        /// a bundle Play rejects. "Automatic" target SDK resolves to the highest platform installed in the SDK, so that
        /// level is logged and must reach <see cref="PlayRequiredTargetSdk"/>; min SDK must be 31 and the only ABI ARM64.
        /// </summary>
        private static void CheckPlayTargets()
        {
            if (PlayerSettings.Android.minSdkVersion != (AndroidSdkVersions)PlayMinSdk)
                throw new UnityEditor.Build.BuildFailedException($"[Build] Android release: min SDK is {PlayerSettings.Android.minSdkVersion}, expected API {PlayMinSdk}");
            if (PlayerSettings.Android.targetArchitectures != AndroidArchitecture.ARM64)
                throw new UnityEditor.Build.BuildFailedException($"[Build] Android release: architectures are {PlayerSettings.Android.targetArchitectures}, expected ARM64 only");

            int target = (int)PlayerSettings.Android.targetSdkVersion;
            if (target == 0) target = HighestInstalledPlatform();
            Debug.Log($"[Build] Android: min SDK {PlayMinSdk}, target SDK {target} (Play requires {PlayRequiredTargetSdk}), ARM64 only");
            if (target < PlayRequiredTargetSdk)
                throw new UnityEditor.Build.BuildFailedException($"[Build] Android release: target SDK {(target > 0 ? target.ToString() : "unknown (no installed platform found)")} is below Play's required API {PlayRequiredTargetSdk}. Install the Android API {PlayRequiredTargetSdk} platform in Unity Hub (or the SDK Manager) and rebuild (docs/RELEASE_BUILD.md).");
        }

        /// <summary>The highest android-N under the Android SDK's platforms folder (Unity's configured SDK, else the SDK Unity
        /// Hub installs inside the Android module, else ANDROID_SDK_ROOT / ANDROID_HOME), 0 when none.</summary>
        private static int HighestInstalledPlatform()
        {
            var roots = new[] { EditorPrefs.GetString("AndroidSdkRoot", ""), Path.Combine(BuildPipeline.GetPlaybackEngineDirectory(BuildTarget.Android, BuildOptions.None), "SDK"), Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT"), Environment.GetEnvironmentVariable("ANDROID_HOME") };
            int best = 0;
            foreach (var root in roots)
            {
                var dir = string.IsNullOrEmpty(root) ? null : Path.Combine(root, "platforms");
                if (dir == null || !Directory.Exists(dir)) continue;
                foreach (var p in Directory.GetDirectories(dir, "android-*"))
                    if (int.TryParse(Path.GetFileName(p).Substring("android-".Length), out int n) && n > best) best = n;
                if (best > 0) break;
            }
            return best;
        }

        /// <summary>
        /// GG-T484: puts IL2CPP's native symbol table inside the .aab so Google Play's Android vitals shows readable
        /// crash stacks with nothing uploaded by hand (UnityEditor.Android.UserBuildSettings.DebugSymbols: level
        /// SymbolTable, format IncludeInBundle). Reached by reflection because the Android editor extension is only
        /// referenced while Android is the active target; a missing API only warns.
        /// </summary>
        private static void EmbedAndroidSymbols()
        {
            try
            {
                var t = UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
                    .Select(a => a.GetType("UnityEditor.Android.UserBuildSettings+DebugSymbols", false))
                    .FirstOrDefault(x => x != null);
                if (t == null) { Debug.LogWarning("[Build] Android: no DebugSymbols settings; bundle without native symbols"); return; }
                const System.Reflection.BindingFlags S = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static;
                var level = t.GetProperty("level", S);
                var format = t.GetProperty("format", S);
                level?.SetValue(null, Enum.Parse(level.PropertyType, "SymbolTable"));
                format?.SetValue(null, Enum.Parse(format.PropertyType, "IncludeInBundle"));
                Debug.Log($"[Build] Android: native symbols {level?.GetValue(null)} / {format?.GetValue(null)}");
            }
            catch (Exception e) { Debug.LogWarning("[Build] Android: couldn't set debug symbols (" + e.Message + ")"); }
        }

        /// <summary>
        /// GG-T478: Google Play refuses a bundle whose version code isn't higher than every one uploaded before. It is
        /// the number of commits on the checked-out history (git rev-list --count HEAD), which only grows on main, so
        /// every build of a newer commit outranks the last with nothing to remember or commit. GG_ANDROID_VERSION_CODE
        /// overrides it (a hotfix rebuilt from an older commit). The project's own code (ProjectSettings) is left alone.
        /// </summary>
        public static int AndroidVersionCode()
        {
            var env = Environment.GetEnvironmentVariable("GG_ANDROID_VERSION_CODE");
            if (int.TryParse(env, out var forced) && forced > 0) return forced;
            // A shallow clone (CI's default fetch depth) counts only the commits it fetched: a tiny code Play rejects as
            // lower than the last upload. Refuse it rather than guess.
            if (string.Equals(Git("rev-parse --is-shallow-repository"), "true", StringComparison.OrdinalIgnoreCase))
                throw new UnityEditor.Build.BuildFailedException("[Build] no version code: the checkout is shallow, so the commit count is wrong. Fetch the full history (git fetch --unshallow) or set GG_ANDROID_VERSION_CODE");
            int.TryParse(Git("rev-list --count HEAD"), out int count);
            if (count <= 0) throw new UnityEditor.Build.BuildFailedException("[Build] no version code: git rev-list failed and GG_ANDROID_VERSION_CODE isn't set");
            return count;
        }

        /// <summary>Runs git in the project folder and returns its trimmed output, or "" when it fails.</summary>
        private static string Git(string args)
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo("git", args)
                {
                    UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true,
                    WorkingDirectory = Path.GetFullPath("."),
                };
                using var p = System.Diagnostics.Process.Start(psi);
                var text = p.StandardOutput.ReadToEnd();
                p.WaitForExit(30000);
                return text.Trim();
            }
            catch (Exception e) { Debug.LogWarning($"[Build] git {args} failed ({e.Message})"); return ""; }
        }

        /// <summary>Fall of Somnolith's App Store bundle id, the same id as its Play package; a build takes its product's
        /// own from products.json (GG-T3079).</summary>
        public const string IosBundleId = AndroidPackage;

        /// <summary>Minimum iOS (GG-T724, BIBLE 26.3: iPhone 13 / A15 and newer flagships).</summary>
        public const string IosMinimumVersion = "17.0";

        /// <summary>Width of the iOS launch screen logo as a percent of the screen's width (GG-T1533).</summary>
        public const float IosLaunchLogoFillPct = 50f;

        /// <summary>GG-T1533: the iOS launch screen matches the Android 12 splash (GG-T1519): the logo
        /// (app-icon-adaptive-fore-432-00.png) centred on the boot colour (PlayerSettings.SplashScreen.backgroundColor,
        /// #1F1F20) instead of Unity's default. The background colour and fill percent are only settable through the
        /// serialized PlayerSettings.</summary>
        private static void ApplyIosLaunchScreen()
        {
            var logo = AssetDatabase.LoadAssetAtPath<Texture2D>(SplashIconSource);
            if (logo == null) Debug.LogWarning("[Build] iOS launch screen: missing " + SplashIconSource);
            PlayerSettings.iOS.SetiPhoneLaunchScreenType(iOSLaunchScreenType.ImageAndBackgroundRelative);
            PlayerSettings.iOS.SetLaunchScreenImage(logo, iOSLaunchScreenImageType.iPhonePortraitImage);
            var so = new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"));
            var color = so.FindProperty("iOSLaunchScreenBackgroundColor");
            var fill = so.FindProperty("iOSLaunchScreenFillPct");
            if (color == null || fill == null)
                throw new UnityEditor.Build.BuildFailedException("[Build] iOS: can't set the launch screen (iOSLaunchScreenBackgroundColor or iOSLaunchScreenFillPct not found)");
            color.colorValue = PlayerSettings.SplashScreen.backgroundColor;
            fill.floatValue = IosLaunchLogoFillPct;
            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log($"[Build] iOS launch screen: logo at {IosLaunchLogoFillPct}% on #{ColorUtility.ToHtmlStringRGB(PlayerSettings.SplashScreen.backgroundColor)}");
        }

        /// <summary>GG-T3578: remembers serialized PlayerSettings properties; the returned action puts them back.</summary>
        private static Action KeepSerializedSettings(params string[] names)
        {
            SerializedObject Open() => new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"));
            var so = Open();
            var old = names.Select(n => (Name: n, Property: so.FindProperty(n))).Where(x => x.Property != null)
                .Select(x => (x.Name, Value: x.Property.boxedValue)).ToList();
            return () =>
            {
                var now = Open();
                foreach (var (name, value) in old) now.FindProperty(name).boxedValue = value;
                now.ApplyModifiedPropertiesWithoutUndo();
            };
        }

        /// <summary>
        /// GG-T479: exports the iOS player as an Xcode project folder (Build/iOS, Unity-iPhone.xcodeproj). Windows can
        /// export it; only Xcode on a Mac compiles, signs, archives and uploads it (docs/RELEASE_BUILD.md, "iOS").
        /// Bundle id and display name from the product (GG-T3079, <see cref="BuildProductDef"/>), IL2CPP (iOS's only backend; ARM64 is the only iOS architecture),
        /// iPhone only, minimum iOS <see cref="IosMinimumVersion"/>, portrait, release unless -dev or GG_IOS_DEV=1.
        /// CFBundleVersion (the build number App Store Connect requires to rise) is the commit count, like the Play
        /// version code (<see cref="AndroidVersionCode"/>; GG_IOS_BUILD_NUMBER overrides). GG_IOS_TEAM_ID (the
        /// 10-character Apple Developer Team ID) turns on automatic signing for that team in the exported project;
        /// without it Xcode asks for the team. The project's own build number and signing settings are put back
        /// afterwards, so ProjectSettings never records a team. <c>tools/build.ps1 -Platform iOS</c>.
        /// </summary>
        [MenuItem("Convergence/Export iOS Xcode Project")]
        public static void BuildIOS()
        {
            var nt = UnityEditor.Build.NamedBuildTarget.iOS;
            // GG-T3578: iOS-only settings are put back below, so an export leaves ProjectSettings.asset as it was.
            var oldDevice = PlayerSettings.iOS.targetDevice;
            var oldGestures = PlayerSettings.iOS.deferSystemGesturesMode;
            var restoreLaunchScreen = KeepSerializedSettings("iOSLaunchScreenType", "iOSLaunchScreenPortrait",
                "iOSLaunchScreenBackgroundColor", "iOSLaunchScreenFillPct");
            string oldBuild = PlayerSettings.iOS.buildNumber;
            string oldTeam = PlayerSettings.iOS.appleDeveloperTeamID;
            bool oldAuto = PlayerSettings.iOS.appleEnableAutomaticSigning;
            bool dev = CommandLine("-dev") || Environment.GetEnvironmentVariable("GG_IOS_DEV") == "1";
            try
            {
                PlayerSettings.SetScriptingBackend(nt, ScriptingImplementation.IL2CPP);
                PlayerSettings.SetIl2CppCodeGeneration(nt, UnityEditor.Build.Il2CppCodeGeneration.OptimizeSpeed);
                PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneOnly;
                PlayerSettings.iOS.targetOSVersionString = IosMinimumVersion;
                PlayerSettings.iOS.requiresFullScreen = true;
                // GG-T2027: a swipe up from the bottom edge is the game's first (a drag on the board's last row), the system's
                // only on a second swipe. GG-T2121: the home indicator is shown player-wide; HomeIndicator auto-hides it in battle.
                PlayerSettings.iOS.deferSystemGesturesMode = UnityEngine.iOS.SystemGestureDeferMode.BottomEdge;
                PlayerSettings.iOS.hideHomeButton = false;
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
                ApplyIosLaunchScreen();
                var forced = Environment.GetEnvironmentVariable("GG_IOS_BUILD_NUMBER");
                PlayerSettings.iOS.buildNumber = int.TryParse(forced, out var n) && n > 0
                    ? n.ToString()
                    : AndroidVersionCode().ToString();
                var team = Environment.GetEnvironmentVariable("GG_IOS_TEAM_ID");
                if (!string.IsNullOrEmpty(team))
                {
                    PlayerSettings.iOS.appleDeveloperTeamID = team.Trim();
                    PlayerSettings.iOS.appleEnableAutomaticSigning = true;
                    Debug.Log($"[Build] iOS: automatic signing for team {team.Trim()}");
                }
                else Debug.Log("[Build] iOS: no GG_IOS_TEAM_ID; pick the team in Xcode (Signing & Capabilities)");
                Debug.Log($"[Build] iOS: {BuildProductDef().IosBundleId} version {PlayerSettings.bundleVersion} ({PlayerSettings.iOS.buildNumber}), iOS {IosMinimumVersion}+, iPhone only");
                Build(BuildTarget.iOS, "Build/iOS", dev, exitWhenDone: false, store: !dev);
            }
            finally
            {
                PlayerSettings.iOS.buildNumber = oldBuild;
                PlayerSettings.iOS.appleDeveloperTeamID = oldTeam;
                PlayerSettings.iOS.appleEnableAutomaticSigning = oldAuto;
                PlayerSettings.iOS.targetDevice = oldDevice;
                PlayerSettings.iOS.deferSystemGesturesMode = oldGestures;
                restoreLaunchScreen();
                AssetDatabase.SaveAssets();
            }
            if (Application.isBatchMode) EditorApplication.Exit(lastResult == BuildResult.Succeeded ? 0 : 1);
        }

        public static void BuildWebGL()
        {
            // Uncompressed so any static file server (and Playwright) can serve it without special headers.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = false;
            // GG-T1783: Unity's Minimal template plus window.unityInstance (Assets/WebGLTemplates/Convergence).
            PlayerSettings.WebGL.template = "PROJECT:Convergence";
            PlayerSettings.defaultWebScreenWidth = 585;
            PlayerSettings.defaultWebScreenHeight = 1266;
            bool dev = CommandLine("-dev");
            Build(BuildTarget.WebGL, "Build/WebGL", dev, store: !dev);
        }

        /// <summary>GG-T355: true once this editor session pulled Prose text for the build in progress.</summary>
        internal static bool ProseSynced;

        /// <summary>
        /// GG-T355 (docs/PROSE.md, "Build-time pull"): pull the latest published story text from Prose into
        /// Content/Text (tools/prose-sync.ps1: kit pull + kit apply) so a build ships what Prose has published.
        /// Never fails the build: the script warns and keeps the committed snapshot when the Hub is offline. Skipped
        /// with -skipProse on the command line or GG_SKIP_PROSE=1, and when tools/build.ps1 already ran it
        /// (GG_PROSE_SYNCED=1).
        /// </summary>
        public static void SyncProse()
        {
            if (ProseSynced) return;
            ProseSynced = true;
            if (CommandLine("-skipProse") || Environment.GetEnvironmentVariable("GG_SKIP_PROSE") == "1")
            {
                Debug.Log("[Build] Prose sync skipped: committed Content/Text snapshot");
                return;
            }
            if (Environment.GetEnvironmentVariable("GG_PROSE_SYNCED") == "1") return;
            var script = Path.GetFullPath("tools/prose-sync.ps1");
            if (!File.Exists(script)) { Debug.LogWarning("[Build] no tools/prose-sync.ps1; committed Content/Text snapshot"); return; }
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo("powershell",
                    $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\"")
                {
                    UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
                    CreateNoWindow = true, WorkingDirectory = Path.GetFullPath("."),
                };
                using var p = System.Diagnostics.Process.Start(psi);
                var stdout = p.StandardOutput.ReadToEndAsync();
                var stderr = p.StandardError.ReadToEndAsync();
                if (!p.WaitForExit(5 * 60 * 1000))
                {
                    try { p.Kill(); } catch { /* already gone */ }
                    Debug.LogWarning("[Build] Prose sync timed out; committed Content/Text snapshot");
                    return;
                }
                Debug.Log("[Build] Prose sync:\n" + stdout.Result + stderr.Result);
                AssetDatabase.Refresh();
            }
            catch (Exception e) { Debug.LogWarning("[Build] Prose sync failed (" + e.Message + "); committed Content/Text snapshot"); }
        }

        /// <summary>GG-T2906: true once this editor session copied the private assets for the build in progress.</summary>
        internal static bool PrivateAssetsSynced;

        /// <summary>
        /// GG-T2906: copy the private MindAttic.Assets repo's game-ready SFX and music into the git-ignored part of
        /// Resources/Audio (tools/private-assets.ps1) so a build ships them while the public repo never holds them.
        /// Fails the build when that checkout is missing. Skipped with -skipPrivateAssets on the command line or
        /// GG_SKIP_PRIVATE_ASSETS=1 (tracked placeholder audio only), and when tools/build.ps1 already ran it
        /// (GG_PRIVATE_ASSETS_SYNCED=1).
        /// </summary>
        public static void SyncPrivateAssets()
        {
            if (PrivateAssetsSynced) return;
            PrivateAssetsSynced = true;
            if (CommandLine("-skipPrivateAssets") || Environment.GetEnvironmentVariable("GG_SKIP_PRIVATE_ASSETS") == "1")
            {
                Debug.Log("[Build] private assets skipped: tracked placeholder audio only");
                return;
            }
            if (Environment.GetEnvironmentVariable("GG_PRIVATE_ASSETS_SYNCED") == "1") return;
            var script = Path.GetFullPath("tools/private-assets.ps1");
            if (!File.Exists(script)) throw new UnityEditor.Build.BuildFailedException("[Build] no tools/private-assets.ps1");
            var psi = new System.Diagnostics.ProcessStartInfo("powershell",
                $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\"")
            {
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
                CreateNoWindow = true, WorkingDirectory = Path.GetFullPath("."),
            };
            using var p = System.Diagnostics.Process.Start(psi);
            var stdout = p.StandardOutput.ReadToEndAsync();
            var stderr = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(10 * 60 * 1000))
            {
                try { p.Kill(); } catch { /* already gone */ }
                throw new UnityEditor.Build.BuildFailedException("[Build] private assets copy timed out");
            }
            var output = stdout.Result + stderr.Result;
            if (p.ExitCode != 0)
                throw new UnityEditor.Build.BuildFailedException("[Build] private assets copy failed (set GG_SKIP_PRIVATE_ASSETS=1 to build without them):\n" + output);
            Debug.Log("[Build] private assets:\n" + output);
            AssetDatabase.Refresh();
        }

        private static BuildResult lastResult = BuildResult.Unknown;

        /// <summary>GG-T3079: the products this codebase builds (docs/PRODUCTS.md).</summary>
        public enum BuildProduct { FallOfSomnolith, Prologue }

        /// <summary>products.json, read straight from the project (no content load in the editor).</summary>
        public const string ProductsFile = "Assets/Convergence/Resources/Content/products.json";

        /// <summary>
        /// GG-T3079: the product being built, from <c>-product prologue|fallofsomnolith</c> on the Unity command line or
        /// GG_PRODUCT (tools/build.ps1 -Product), case-insensitive; "fall-of-somnolith" (the data id) also names the full
        /// game. Neither given: Fall of Somnolith. Anything else fails the build rather than ship the wrong product.
        /// </summary>
        public static BuildProduct CurrentBuildProduct
        {
            get
            {
                var raw = ArgValue("-product");
                if (string.IsNullOrWhiteSpace(raw)) raw = Environment.GetEnvironmentVariable("GG_PRODUCT");
                if (string.IsNullOrWhiteSpace(raw)) return BuildProduct.FallOfSomnolith;
                switch (raw.Trim().Replace("-", "").ToLowerInvariant())
                {
                    case "prologue": return BuildProduct.Prologue;
                    case "fallofsomnolith": return BuildProduct.FallOfSomnolith;
                    default:
                        throw new UnityEditor.Build.BuildFailedException(
                            $"[Build] unknown product '{raw}': -product (or GG_PRODUCT) is prologue or fallofsomnolith (GG-T3079, docs/PRODUCTS.md)");
                }
            }
        }

        private static bool PrologueBuild => CurrentBuildProduct == BuildProduct.Prologue;

        /// <summary>The build output's file name, without extension: Prologue or FallOfSomnolith (GG-T3079).</summary>
        public static string ProductFileName => CurrentBuildProduct.ToString();

        /// <summary>GG-T3079: the product's row in products.json (ids, launcher label, productName). A missing file or row
        /// fails the build: a store build must never fall back to the other product's identity.</summary>
        public static Convergence.Core.Content.ProductDef BuildProductDef()
        {
            string id = PrologueBuild ? Convergence.Core.Content.ProductSheet.PrologueId : Convergence.Core.Content.ProductSheet.FullGameId;
            Convergence.Core.Content.ProductSheet sheet = null;
            try { sheet = Newtonsoft.Json.JsonConvert.DeserializeObject<Convergence.Core.Content.ProductSheet>(File.ReadAllText(ProductsFile)); }
            catch (Exception e) { throw new UnityEditor.Build.BuildFailedException($"[Build] can't read {ProductsFile}: {e.Message} (GG-T3079)"); }
            var def = sheet?.Find(id);
            if (def == null || string.IsNullOrEmpty(def.AndroidPackage) || string.IsNullOrEmpty(def.IosBundleId)
                || string.IsNullOrEmpty(def.ProductName) || string.IsNullOrEmpty(def.LauncherLabel))
                throw new UnityEditor.Build.BuildFailedException($"[Build] {ProductsFile} has no complete '{id}' product (GG-T3079, docs/PRODUCTS.md)");
            return def;
        }

        /// <summary>Unity 7 dropped DEVELOPMENT_BUILD (UAC0009), so a development player gets the game's own
        /// <see cref="DevDefine"/>, which every dev-only block (automation server, scenario lander, audits) guards on.</summary>
        public const string DevDefine = "CONVERGENCE_DEV";

        /// <summary>GG-T3613: a dev player is a Unity Development build only when asked (<c>-profiler</c> or GG_PROFILER=1;
        /// tools/build.ps1 -Profiler), because Unity draws its 'Development Build' watermark on every one. Dev features ride on
        /// <see cref="DevDefine"/> (DevOptions.DevBuild); what only a Development build gives is the Profiler connection,
        /// script debugging and the dev-only profiler counters (PerfStats' GC per frame, texture memory and UI markers).</summary>
        private static bool ProfilerBuild => CommandLine("-profiler") || Environment.GetEnvironmentVariable("GG_PROFILER") == "1";

        private static string[] Defines(bool store, bool development)
        {
            var d = new System.Collections.Generic.List<string>();
            if (development) d.Add(DevDefine);
            if (store) d.Add(Convergence.App.Dev.DevOptions.StoreDefine);
            if (PrologueBuild) d.Add(Convergence.App.Product.Define);
            return d.Count > 0 ? d.ToArray() : null;
        }

        /// <param name="store">GG-T2446: a store build (every release build: Play bundle, iOS, Windows, WebGL), compiled with
        /// <see cref="Convergence.App.Dev.DevOptions.StoreDefine"/> so Settings &gt; Developer can't be unlocked.</param>
        private static void Build(BuildTarget target, string output, bool development, bool exitWhenDone = true, bool store = false)
        {
            // GG-T3765: a Windows build rewrites <Name>_Data under a player running from the output folder, which then dies
            // natively on "resources.assets is corrupted". Refuse before anything is synced or stamped.
            if (target == BuildTarget.StandaloneWindows64 && IsRunningExe(output))
            {
                Debug.LogError($"[Build] refused: a player is running from {output}; close it and build again (tools/scenario.py --replace does), or build elsewhere with -buildOutput DIR/Convergence.exe");
                lastResult = BuildResult.Failed;
                if (exitWhenDone && Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            SyncProse();
            SyncPrivateAssets();
            StampEngineVersion(); // GG-T3107
            EnsureScene();
            var outDir = Path.GetDirectoryName(Path.GetFullPath(output)) ?? ".";
            // Unity 7 (CoreCLR) refuses to build over a Mono player; a folder holding one (its MonoBleedingEdge runtime)
            // is our own stale output from Unity 6, so it is cleared first.
            if (Directory.Exists(Path.Combine(outDir, "MonoBleedingEdge")))
            {
                Debug.Log("[Build] clearing a Unity 6 (Mono) player from " + outDir);
                Directory.Delete(outDir, true);
            }
            Directory.CreateDirectory(outDir);
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = output,
                target = target,
                options = development && ProfilerBuild ? BuildOptions.Development | BuildOptions.AllowDebugging : BuildOptions.None,
                extraScriptingDefines = Defines(store, development),
            };
            if (store) Debug.Log("[Build] store build: Developer options compiled out (GG-T2446)");
            if (development) Debug.Log(ProfilerBuild ? "[Build] dev player as a Unity Development build (Profiler, debugger; GG-T3613)" : "[Build] dev player, not a Unity Development build: no watermark, no Profiler (-profiler for one; GG-T3613)");
            if (PrologueBuild) Debug.Log("[Build] Prologue build: " + Convergence.App.Product.Define + " (GG-T3078, docs/PRODUCTS.md)");
            // GG-T3079: the product's identity for this build only; ProjectSettings keeps the full game's afterwards.
            var product = BuildProductDef();
            var android = UnityEditor.Build.NamedBuildTarget.Android;
            var ios = UnityEditor.Build.NamedBuildTarget.iOS;
            string oldName = PlayerSettings.productName;
            string oldAndroid = PlayerSettings.GetApplicationIdentifier(android);
            string oldIos = PlayerSettings.GetApplicationIdentifier(ios);
            // GG-T3578: TextMesh Pro preloads its settings for the build and takes them out on a later editor tick, which a
            // batch build exits before; the SaveAssets below would then write them.
            var oldPreloaded = PlayerSettings.GetPreloadedAssets();
            BuildSummary s;
            try
            {
                PlayerSettings.productName = product.ProductName;
                PlayerSettings.SetApplicationIdentifier(android, product.AndroidPackage);
                PlayerSettings.SetApplicationIdentifier(ios, product.IosBundleId);
                Debug.Log($"[Build] product {product.Id}: '{product.ProductName}', {product.AndroidPackage} / {product.IosBundleId}, label '{product.LauncherLabel}' (GG-T3079)");
                s = BuildPipeline.BuildPlayer(options).summary;
            }
            finally
            {
                PlayerSettings.productName = oldName;
                PlayerSettings.SetApplicationIdentifier(android, oldAndroid);
                PlayerSettings.SetApplicationIdentifier(ios, oldIos);
                PlayerSettings.SetPreloadedAssets(oldPreloaded);
                AssetDatabase.SaveAssets();
            }
            Debug.Log($"[Build] {s.result} {target} → {output} size={s.totalSize} errors={s.totalErrors} warnings={s.totalWarnings} time={s.totalTime}");
            lastResult = s.result;
            if (exitWhenDone && Application.isBatchMode) EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
        }

        /// <summary>Whether <paramref name="exe"/> is a running program: Windows refuses write access to a running image.</summary>
        private static bool IsRunningExe(string exe)
        {
            if (!File.Exists(exe)) return false;
            try
            {
                using (File.Open(exe, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete)) return false;
            }
            catch (IOException) { return true; }
        }

        /// <summary>Force-reimport every Resources asset so ConvergenceImport's settings apply (run after adding art).</summary>
        public static void ReimportArt()
        {
            foreach (var guid in AssetDatabase.FindAssets("", new[] { "Assets/Convergence/Resources" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetDatabase.IsValidFolder(path)) continue;
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            Debug.Log("[Build] reimported Resources art/audio");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        /// <summary>GG-T680: renders the Somnolith rig at t = 20 s (fixed 1/30 s steps from t = 0, debris seed 1337) on
        /// black into docs/images/somnolith-unity-00.png, the frame compared with SpaceGod's (docs/SOMNOLITH_VISUAL_SPEC.md).
        /// Needs graphics: run without -nographics.</summary>
        public static void SomnolithShot()
        {
            EnsureScene();
            int code = 1;
            try
            {
                // -shotSeconds 0,2.5,8 (GG-T3854) saves artifacts/somnolith-<n>.png for each step instead, for judging the look
                var cl = System.Environment.GetCommandLineArgs();
                // -portrait 0,8,20 (GG-T3857): the body for the app icon at each second of its tumble, on black and on white,
                // artifacts/portrait-<n>-b.png and -w.png, from which tools/app_icon.py takes the colour and the alpha
                int po = System.Array.IndexOf(cl, "-portrait");
                if (po >= 0)
                {
                    int m = 0;
                    foreach (var g in cl[po + 1].Split(','))
                    {
                        float at = float.Parse(g, System.Globalization.CultureInfo.InvariantCulture);
                        SavePng(Convergence.App.SomnolithRig.RenderPortrait(2048, at, Color.black), $"artifacts/portrait-{m}-b.png");
                        SavePng(Convergence.App.SomnolithRig.RenderPortrait(2048, at, Color.white), $"artifacts/portrait-{m++}-w.png");
                    }
                    if (Application.isBatchMode) EditorApplication.Exit(0);
                    return;
                }
                int st = System.Array.IndexOf(cl, "-shotSeconds");
                if (st >= 0)
                {
                    int shot = 0;
                    foreach (var sec in cl[st + 1].Split(','))
                        SavePng(Convergence.App.SomnolithRig.RenderNow(float.Parse(sec, System.Globalization.CultureInfo.InvariantCulture), 1f / 30f, new Color(0.18f, 0.12f, 0.2f)), $"artifacts/somnolith-{shot++}.png");
                    if (Application.isBatchMode) EditorApplication.Exit(0);
                    return;
                }
                var rt = Convergence.App.SomnolithRig.RenderNow(20f, 1f / 30f, Color.black);
                if (rt == null) Debug.LogError("[Build] Somnolith model or shader missing");
                else
                {
                    var ldr = RenderTexture.GetTemporary(rt.width, rt.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    Graphics.Blit(rt, ldr);
                    var prev = RenderTexture.active;
                    RenderTexture.active = ldr;
                    var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                    tex.Apply();
                    RenderTexture.active = prev;
                    RenderTexture.ReleaseTemporary(ldr);
                    var path = System.IO.Path.GetFullPath("docs/images/somnolith-unity-00.png");
                    System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                    System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
                    Debug.Log("[Build] Somnolith shot -> " + path);
                    code = 0;
                }
            }
            catch (System.Exception e) { Debug.LogError("[Build] Somnolith shot failed: " + e); }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        private static void SavePng(RenderTexture rt, string file)
        {
            var ldr = RenderTexture.GetTemporary(rt.width, rt.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(rt, ldr);
            var prev = RenderTexture.active;
            RenderTexture.active = ldr;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(ldr);
            System.IO.File.WriteAllBytes(System.IO.Path.GetFullPath(file), tex.EncodeToPNG());
        }

        /// <summary>GG-T681: renders the stage's 3D Moon (MoonRig) on black into artifacts/moon-unity.png. Needs graphics.</summary>
        public static void MoonShot()
        {
            EnsureScene();
            int code = 1;
            try
            {
                var rt = Convergence.App.MoonRig.RenderNow(0f, Color.black);
                if (rt == null) Debug.LogError("[Build] Moon shader missing");
                else
                {
                    var ldr = RenderTexture.GetTemporary(rt.width, rt.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    Graphics.Blit(rt, ldr);
                    var prev = RenderTexture.active;
                    RenderTexture.active = ldr;
                    var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                    tex.Apply();
                    RenderTexture.active = prev;
                    RenderTexture.ReleaseTemporary(ldr);
                    var path = System.IO.Path.GetFullPath("artifacts/moon-unity.png");
                    System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                    System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
                    Debug.Log("[Build] Moon shot -> " + path);
                    code = 0;
                }
            }
            catch (System.Exception e) { Debug.LogError("[Build] Moon shot failed: " + e); }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        /// <summary>Compile-only check for CI/agents: succeeds when scripts compiled (we got here at all).</summary>
        public static void CompileCheck()
        {
            EnsureScene();
            Debug.Log("[Build] compile OK");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
    }

    /// <summary>
    /// GG-T355: a build started any other way (File > Build) still pulls Prose text (and, GG-T2906, copies the
    /// private assets) first. Builds through
    /// <see cref="ConvergenceBuild"/> have already synced, so this does nothing for them.
    /// </summary>
    public sealed class ConvergenceProsePreBuild : UnityEditor.Build.IPreprocessBuildWithReport
    {
        public int callbackOrder => -100;
        public void OnPreprocessBuild(BuildReport report)
        {
            ConvergenceBuild.SyncProse();
            ConvergenceBuild.SyncPrivateAssets(); // GG-T2906
            ConvergenceBuild.StampEngineVersion(); // GG-T3107
        }
    }

    /// <summary>Import settings by folder so no asset ever needs hand-tuning in the Inspector.</summary>
    public sealed class ConvergenceImport : AssetPostprocessor
    {
        /// <summary>Bumped whenever the rules below change, so Unity re-imports everything they touch on its own
        /// (3: GG-T499 Android overrides; 4: GG-T576 sky plates and sky bodies; 5: GG-T486 app icons).</summary>
        public override uint GetVersion() => 9; // 9: GG-T3856 skies and roads at full size; 7-8: GG-T2434 Tutorial and Vfx/Textures ASTC on Android

        private const string SomnolithFolder = "Assets/Convergence/Resources/Somnolith/";

        /// <summary>GG-T679: the Somnolith model brings only its mesh; SomnolithRig builds the material in code. GG-T3150:
        /// the mesh stays readable, since the rig grows its crystal crust from it in the player.</summary>
        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(SomnolithFolder)) return;
            var mi = (ModelImporter)assetImporter;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importAnimation = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.isReadable = false;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.meshCompression = ModelImporterMeshCompression.Medium;
        }

        private void OnPreprocessTexture()
        {
            if (assetPath.StartsWith(ConvergenceBuild.AppIconFolder))
            {
                // GG-T486: icon sources, read by the player build at their exact drawn size, so never resized or compressed.
                var icon = (TextureImporter)assetImporter;
                icon.textureType = TextureImporterType.Default;
                icon.mipmapEnabled = false;
                icon.alphaIsTransparency = true;
                icon.npotScale = TextureImporterNPOTScale.None;
                icon.maxTextureSize = 2048;
                icon.textureCompression = TextureImporterCompression.Uncompressed;
                return;
            }
            if (assetPath.StartsWith(SomnolithFolder))
            {
                // GG-T679: the satellite's PBR maps are sampled in 3D at many sizes, so mips and repeat; the normal and
                // packed metallic/smoothness maps are data, not colour.
                var m = (TextureImporter)assetImporter;
                m.textureType = assetPath.Contains("-normal-") ? TextureImporterType.NormalMap : TextureImporterType.Default;
                m.sRGBTexture = !assetPath.Contains("-normal-") && !assetPath.Contains("-metallic-");
                m.mipmapEnabled = true;
                m.alphaIsTransparency = false;
                m.wrapMode = TextureWrapMode.Repeat;
                m.filterMode = FilterMode.Trilinear;
                m.maxTextureSize = 1024;
                m.textureCompression = TextureImporterCompression.CompressedHQ;
                return;
            }
            if (assetPath.StartsWith("Assets/Convergence/Vfx/Textures/"))
            {
                // GG-T2434: effect sheets and particles (208, 24 MB at Unity's automatic ASTC 4x4) are soft, fast and
                // additive, so Android takes ASTC 6x6 at their own size; every other platform keeps its settings.
                var v = (TextureImporter)assetImporter;
                var va = v.GetPlatformTextureSettings("Android");
                va.overridden = true;
                va.maxTextureSize = v.maxTextureSize;
                va.format = TextureImporterFormat.ASTC_6x6;
                va.compressionQuality = 100;
                v.SetPlatformTextureSettings(va);
                return;
            }
            if (!assetPath.StartsWith("Assets/Convergence/Resources/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.sRGBTexture = true;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            // GG-T387: portraits are 1024 canvases (§12.1.2) and dialogue draws a person ~1.2x their pixels, so the cap must
            // never shrink one: 2048 imports every 1024 file pixel for pixel and leaves room for higher-resolution art.
            // Standalone, iOS and WebGL use this default; Android has its own override below (GG-T499).
            if (assetPath.Contains("/Portraits/")) ti.maxTextureSize = 2048;
            // GG-T353: backdrops keep the art's resolution (1536x3072 originals): 4096 so Unity never halves them.
            // Still CompressedHQ (BC7 / ASTC 4x4, ~1 byte per pixel, no mips): ~4.5 MB of texture memory each.
            else if (assetPath.Contains("/Backgrounds/")) ti.maxTextureSize = 4096;
            // GG-T576: sky plates are soft 512x1024 fills behind a split backdrop's foreground; the Somnolith (786 px),
            // its shards and the Moon are drawn at most about screen-width.
            else if (assetPath.Contains("/Skies/")) ti.maxTextureSize = 2048; // GG-T3856: painted skies, 1024x2048
            else if (assetPath.Contains("/Sky/")) ti.maxTextureSize = 1024;
            else if (assetPath.Contains("/Roads/")) ti.maxTextureSize = 4096; // GG-T3856: panorama plates, 4096x2048
            else if (assetPath.Contains("/Icons/")) { ti.maxTextureSize = 128; ti.textureCompression = TextureImporterCompression.Uncompressed; }
            // GG-T2050: the UI chrome icons (docs/ICONS.md) are 22-px pixel art at x4, so they keep hard pixels.
            if (assetPath.Contains("/UI/Icons/")) ti.filterMode = FilterMode.Point;
            AndroidOverride(ti);
        }

        /// <summary>
        /// GG-T499: Google Play caps the base module at 200 MB, and Unity's automatic Android format left the 1536x3072
        /// JPEG backdrops as raw RGB24 (13.5 MB each, 547 MB bundle). Android gets an explicit ASTC format instead:
        /// backdrops 1024x2048 ASTC 8x8 (0.5 MB; a phone shows them about 1080 px wide, so that is close to screen
        /// resolution, and soft painted skies hide 8x8 blocks), portraits stay 1024 at ASTC 6x6 (0.45 MB; looks the
        /// same as 4x4 in dialogue, and ASTC 4x4's transparent margins zip so well that 4x4 would only add ~2.5 MB to the
        /// download). Standalone is untouched. docs/RELEASE_BUILD.md has the size budget.
        /// </summary>
        private void AndroidOverride(TextureImporter ti)
        {
            var a = ti.GetPlatformTextureSettings("Android");
            if (assetPath.Contains("/Backgrounds/")) { a.maxTextureSize = 2048; a.format = TextureImporterFormat.ASTC_8x8; }
            else if (assetPath.Contains("/Portraits/")) { a.maxTextureSize = 1024; a.format = TextureImporterFormat.ASTC_6x6; }
            // GG-T576: a split backdrop's foreground plate stays under /Backgrounds/ (ASTC 8x8 keeps its alpha at the same
            // 1 bit per pixel); its sky plate is soft, so ASTC 12x12 (~0.9 bits per pixel, ~60 KB each).
            else if (assetPath.Contains("/Skies/")) { a.maxTextureSize = 2048; a.format = TextureImporterFormat.ASTC_12x12; }
            else if (assetPath.Contains("/Roads/")) { a.maxTextureSize = 2048; a.format = assetPath.Contains("-far-") ? TextureImporterFormat.ASTC_12x12 : TextureImporterFormat.ASTC_8x8; }
            else if (assetPath.Contains("/Sky/")) { a.maxTextureSize = 1024; a.format = TextureImporterFormat.ASTC_6x6; }
            // GG-T2434: the coach's lesson illustrations (about 900x990, not multiples of 4) fell back to raw RGB24 under
            // Android's automatic ETC2 (6 MB each, 42 MB for 32); ASTC takes any size.
            else if (assetPath.Contains("/Tutorial/")) { a.maxTextureSize = 1024; a.format = TextureImporterFormat.ASTC_6x6; }
            else return;
            a.overridden = true;
            a.compressionQuality = 100; // "best" ASTC search: slower import, better blocks, same size
            a.resizeAlgorithm = TextureResizeAlgorithm.Mitchell;
            ti.SetPlatformTextureSettings(a);
        }

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Convergence/Resources/Audio/")) return;
            var ai = (AudioImporter)assetImporter;
            var s = ai.defaultSampleSettings;
            if (assetPath.Contains("/Music/"))
            {
                s.loadType = AudioClipLoadType.Streaming;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.6f;
            }
            else
            {
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.ADPCM;
            }
            ai.defaultSampleSettings = s;
            if (assetPath.Contains("/Music/"))
            {
                // GG-T499: Android streams music at Vorbis 0.35 (about 75 kbps stereo, 31 MB for the 24 tracks instead of
                // 43 MB; fine on phone speakers and earbuds) to keep the Play bundle small; Standalone keeps 0.6.
                var android = s;
                android.quality = 0.35f;
                ai.SetOverrideSampleSettings("Android", android);
            }
        }
    }

#if UNITY_IOS
    /// <summary>GG-T3079: the exported Xcode project's home-screen name (CFBundleDisplayName) is the product's launcher
    /// label ("Prologue", "Convergence"; docs/PRODUCTS.md), not Unity's productName, which stays CFBundleName.</summary>
    public static class IosDisplayName
    {
        [UnityEditor.Callbacks.PostProcessBuild(101)]
        public static void OnPostprocessBuild(BuildTarget target, string pathToBuiltProject)
        {
            if (target != BuildTarget.iOS) return;
            var plistPath = Path.Combine(pathToBuiltProject, "Info.plist");
            var plist = new UnityEditor.iOS.Xcode.PlistDocument();
            plist.ReadFromFile(plistPath);
            var label = ConvergenceBuild.BuildProductDef().LauncherLabel;
            plist.root.SetString("CFBundleDisplayName", label);
            plist.WriteToFile(plistPath);
            Debug.Log($"[Build] iOS display name: {label} (GG-T3079)");
        }
    }
#endif
}
