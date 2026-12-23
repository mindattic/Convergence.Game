using System;
using System.Collections;
using System.Collections.Generic;
using Convergence.Core;
using Convergence.Core.Battle;
using Convergence.Core.Content;
using Convergence.Meta;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>
    /// The whole app is constructed here, in code, at startup — the scene file is an empty shell.
    /// Owns the services (content, saves, audio), the UI Toolkit panel, the adaptive stage
    /// (GG-LAW-8, bible §26) and the screen router.
    /// </summary>
    public sealed class GameApp : MonoBehaviour
    {
        /// <summary>GG-T2195: the shipping title is the series name plus this entry's subtitle. The title screen,
        /// credits and About read these. GG-T3106: they are the running product's row in products.json
        /// (<see cref="Product.Current"/>), never literals here; before content loads (or in the editor) they fall back to
        /// Unity's productName, which has no subtitle (on Windows it names the save folder and PlayerPrefs key, GG-T2249).</summary>
        public static string Series => Product.Current?.Series ?? Application.productName;
        public static string Subtitle => Product.Current?.Subtitle ?? "";
        public static string Title => Product.Current?.Title ?? Application.productName;
        /// <summary>GG-T3106: the credits roll's title (products.json CreditsTitle, else the product's name).</summary>
        public static string CreditsTitle => Product.Current?.Credits ?? Title;

        /// <summary>The minimum stage: every screen is laid out to fit at least this (19.5:9 portrait).</summary>
        public const int DesignWidth = 1170;
        public const int DesignHeight = 2532;
        /// <summary>The widest (9:16, 2532*9/16) and tallest (1170:3000, just past 9:23, so the Z Fold5 cover fits) shape the stage grows to fill edge to edge;
        /// beyond them (tablets, opened foldables, desktop windows) it is letterboxed at the nearest valid shape inside the
        /// blue mystic fog (GG-T706, owner 2026-11-23, bible §26.3; GG-T398's 3:4 fill is withdrawn).</summary>
        public const int MaxStageWidth = 1424;
        public const int MaxStageHeight = 3000;
        /// <summary>Design-pixel margin around a framed stage, so its outline is fully on screen.</summary>
        private const float FramePad = 36f;

        /// <summary>The live stage size in design pixels; never below DesignWidth×DesignHeight.</summary>
        public static float StageWidth { get; private set; } = DesignWidth;
        public static float StageHeight { get; private set; } = DesignHeight;
        /// <summary>Design px of the stage covered by the device's notch / home bar (§26.5).</summary>
        public static float SafeTop { get; private set; }
        public static float SafeBottom { get; private set; }
        /// <summary>Left / right insets in stage px (a landscape notch); 0 on a portrait phone (GG-T2833).</summary>
        public static float SafeLeft { get; private set; }
        public static float SafeRight { get; private set; }
        /// <summary>Raised when any of the four insets changed (rotation, Thumb margin, the safearea endpoint); <see cref="Ui.SafeArea"/> listens.</summary>
        public static event Action SafeAreaChanged;
        /// <summary>Raised after the stage is re-fit to a new screen: a new resolution, safe area or density (a Fold folding
        /// or unfolding, a Flip, a window or harness resize, GG-T2028), a new stage size or new insets.</summary>
        public static event Action StageResized;
        /// <summary>How many times <see cref="StageResized"/> has fired (automation <c>resize</c> waits on it, GG-T2028).</summary>
        public static int Relayouts { get; private set; }

        public static GameApp I { get; private set; }

        public ContentDb Content { get; private set; }
        /// <summary>The active player profile's save slots (Profiles/&lt;Name&gt;/Saves, GG-T99).</summary>
        public SaveStore Saves { get; private set; }
        /// <summary>Cloud save (§15.2, GG-T608): Play Games Saved Games on Android; a no-op everywhere else.</summary>
        public CloudSaves Cloud { get; private set; } = new CloudSaves(null);
        /// <summary>The active player profile and its settings (bible §15.4, GG-T99).</summary>
        public ProfileSession Profile { get; private set; }
        /// <summary>The active profile's settings — the same whichever save slot is loaded, and on the title screen.</summary>
        public SettingsSave Settings => Profile?.Settings ?? fallbackSettings;
        private readonly SettingsSave fallbackSettings = new SettingsSave();
        public Audio Audio { get; private set; }
        /// <summary>GG-T456: which track plays: a shuffle bag per region, one draw per stage, and the Camp's draw.</summary>
        public Convergence.Meta.MusicPlaylist Playlist { get; } = new Convergence.Meta.MusicPlaylist(System.Environment.TickCount);
        public ScreenRouter Router { get; private set; }
        public VisualElement Stage { get; private set; }
        public VisualElement Overlay { get; private set; }
        public UIDocument Document { get; private set; }

        /// <summary>GG-T702: where the account wallet lives (beside the profiles); its wallet is bound as
        /// <see cref="DiamondExchange.Wallet"/>.</summary>
        public AccountWalletStore WalletStore { get; private set; }
        /// <summary>The store login the wallet belongs to: null (this device's wallet) until the store names one.</summary>
        public string WalletLogin { get; private set; }

        /// <summary>The save being played (null on the title screen).</summary>
        public SaveData Save { get; set; }
        public int Slot { get; set; } = -1;

        public List<string> ContentProblems { get; private set; } = new List<string>();
        public event Action<float> Ticked;

        private VisualElement letterbox;
        private VisualElement stageFrame;
        private MysticFog fog;
        /// <summary>GG-T3525: in the tour, the pillarbox sides show the current screen's backdrop art over the fog.</summary>
        private VisualElement tourSides;
        private Vector2 lastScreen;
        private Rect lastSafe;
        private float lastDpi; // GG-T551: a density change alone (Android display size) moves the type floor
        /// <summary>Settings → UI scale and Thumb margin (GG-T1222), set by <see cref="ApplySettings"/>; the stage fit
        /// reruns when either differs from what it last laid out with.</summary>
        private int uiScale = 100, thumbMargin, lastUiScale = 100, lastThumbMargin;
        /// <summary>A faked notch / gesture bar in screen px (top, bottom), from <c>-safeArea</c> or the automation
        /// <c>safearea</c> endpoint (GG-T483); null = the device's own <see cref="Screen.safeArea"/>.</summary>
        private Vector4? fakeInsets; // top, bottom, left, right (GG-T2836 added left/right)
        private bool fakeInsetsParsed;
        private float playClock;

        /// <summary>
        /// GG-T566: one number format for the whole app. Every thread (and this one) formats and parses with the invariant
        /// culture, so a device set to a comma-decimal or other locale no longer shows "1,5s" battle timers or regional digit
        /// grouping in the Diamond store. Runs as early as Unity allows, before any scene, save or content is touched.
        /// Dates the player sees are formatted explicitly (the save-slot list shows "yyyy-MM-dd HH:mm" local time).
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void UseInvariantCulture()
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            System.Globalization.CultureInfo.DefaultThreadCurrentCulture = inv;
            System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = inv;
            System.Globalization.CultureInfo.CurrentCulture = inv;
            System.Globalization.CultureInfo.CurrentUICulture = inv;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            UseInvariantCulture(); // again on the boot frame, in case anything reset the main thread's culture in between
            if (I != null) return;
            var go = new GameObject("GameApp");
            DontDestroyOnLoad(go);
            go.AddComponent<GameApp>();
        }

        private void Awake()
        {
            I = this;
            CrashReporter.Install(); // GG-T484: first, so a boot failure is caught too
            // GG-T1125: Unity.Shared's bootstraps (HeadlessBootstrap, ProfilesBootstrap) read --headless / -muted / MINDATTIC_* in any build, before this runs;
            // a release player without -enableDebugOptions undoes what they set (mute, run-in-background) so it ignores debug flags like every other one (GG-T566).
            if (!CommandLine.DebugOptionsAllowed)
            {
                SessionAudio.Discard();
                Application.runInBackground = false;
            }
            if (DemoMode.Tour) Application.runInBackground = true; // GG-T3525: the recorder takes focus mid-tour; the game plays on
            QualitySettings.vSyncCount = 0;
            projectQualityLevel = QualitySettings.GetQualityLevel();

            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Black;
            cam.cullingMask = 0;

            Content = LoadContent();
            Art.IndexSpells(Content.Abilities.Keys);
            OpenProfiles();
            OpenWallet(); // GG-T702: every slot moved into the wallet before the real-money store connects
            DiamondStores.Warm(); // (only when Features.RealMoney is on)
            Cloud = CloudSaves.Create();
            Cloud.Start();
            Audio = Audio.Create(transform);

            if (CommandLine.Has("-allfeatures")) Convergence.Meta.Features.EnableAll(); // GG-T392: every hidden system back on
            BuildPanel();
            Router = new ScreenRouter(Stage.Q("screens"), Stage.Q("fade"));
            Router.Changed += VariantPicker.OnScreen; // GG-T532: a hero who joined is asked female/male at the next quiet screen
            Router.Changed += HomeIndicator.OnScreen; // GG-T2121: the iOS home indicator auto-hides in battle only
            TextFit.Install(Document.rootVisualElement); // GG-T305: every wrapped line and every overflowing one-liner
            ApplySettings(); // the profile's settings hold on the title screen too, before any save is loaded
            IdleFrameRate.Install(this); // GG-T1547
            Dev.PerfStats.Install(this); // GG-T2101: the perf route's window and the Developer perf HUD

            // GG-T775: `-turnMode <name>` plays that mode this run (TurnModeSetting.LaunchOverride; never saved to settings.json). A save's New Game lock still wins.
            var turnModeArg = CommandLine.Value("-turnMode");
            if (turnModeArg != null)
            {
                if (TurnModeSetting.TryParseBuilt(turnModeArg, out var launchMode, out var turnModeError)) TurnModeSetting.LaunchOverride = launchMode;
                else Debug.LogError($"[CommandLine] -turnMode ignored: {turnModeError}");
            }
            // GG-T1635: `-storefront XX` is the loot-box storefront country this run (any build); else release Android/iOS resolve it.
            var storefrontArg = CommandLine.Value("-storefront");
            if (storefrontArg != null) StorefrontCountry.Override(storefrontArg);
            StorefrontCountry.Resolve();

            if (CommandLine.Has("-noDiagonalSlip")) BattleConfig.DiagonalSlipEnabled = false;
            var skill = CommandLine.Value("-skill");
            if (skill != null && InvariantParse.TryFloat(skill, out var skillLevel)) BotSkillProfile.Level = skillLevel;
            BotSkillProfile.TelemetryEnabled = CommandLine.Has("-telemetry");

            var start = CommandLine.Value("-start");
            if (TestMode.Active) TestMode.Start();
            else if (DemoMode.Active) DemoMode.Start();
            else if (Dev.ScenarioMode.Active) Dev.ScenarioMode.Start(); // GG-T1801
            else if (!string.IsNullOrEmpty(start) && Automation.StartScreens.TryGet(start, out var startScreen)) Router.ResetTo(startScreen);
            else if (CommandLine.DebugOptionsAllowed && global::Unity.Shared.Core.Headless.IsActive) StartHeadlessSession(); // GG-T566: release needs -enableDebugOptions
            else if (CommandLine.Has("-automation")) Router.ResetTo(new TitleScreen());
            else Router.ResetTo(new SplashScreen()); // GG-T1322: the studio logo, then the Title (GG-T1345: Create Profile on a first run)

#if CONVERGENCE_DEV || UNITY_EDITOR
            Automation.AutomationServer.TryStart(this);
            Automation.AutomationServer.TryStartWebBridge(); // GG-T1783: name taps for tools/webcheck.mjs in the browser
#endif
        }

        /// <summary>
        /// GG-T323: the shared <c>--headless</c> mode (Unity.Shared, MAU-T18) skips the title and the menus straight into a
        /// normal session: a fresh game with the starting party on a throwaway save (slot -1, never written), at the Hub,
        /// for a script to drive over automation. -testmode, -demo and -start still take precedence.
        /// </summary>
        private void StartHeadlessSession()
        {
            Save = Progression.NewGame(Content, "Headless");
            Slot = -1;
            Router.ResetTo(new HubScreen());
            Debug.Log("[GameApp] headless: new game on a throwaway save, at the Hub");
        }

        private ContentDb LoadContent()
        {
            var db = ContentLoader.Load(name => Resources.Load<TextAsset>("Content/" + name)?.text);
            ContentProblems = ContentLoader.Validate(db, file => Art.Exists(Art.PortraitFolder + file));
            StoreCatalog.UseOffers(db);
            ContentProblems.AddRange(Offers.Validate(db)); // GG-T2580: Meta's offers.json checks (Core can't see the catalogue)
            ContentProblems.AddRange(PioneerPack.Validate(db, CosmeticLooks.All)); // GG-T2937: pack items and frame (Meta)
            db.HasBreedMask = classId => BreedArt.ClassHasMask(db, classId); // GG-T1774: only masked art rolls a breed
            foreach (var p in ContentProblems) Debug.LogWarning("[Content] " + p);
            Debug.Log($"[GameApp] content: {db.Classes.Count} classes, {db.Abilities.Count} abilities, {db.Items.Count} items, {db.Stages.Count} stages");
            return db;
        }

        private void BuildPanel()
        {
            var settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.name = "ConvergencePanel";
            settings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("UI/ConvergenceTheme");
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(DesignWidth, DesignHeight);
            settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            settings.clearColor = true;
            settings.colorClearValue = Palette.Black;

            var docGo = new GameObject("UI");
            docGo.transform.SetParent(transform, false);
            docGo.SetActive(false);
            Document = docGo.AddComponent<UIDocument>();
            Document.panelSettings = settings;
            docGo.SetActive(true);

            var root = Document.rootVisualElement;
            root.styleSheets.Add(Resources.Load<StyleSheet>("UI/Theme"));
            root.style.backgroundColor = Palette.Black;
            Fonts.UseBody(root);

            letterbox = new VisualElement();
            letterbox.AddToClassList("fill");
            letterbox.AddToClassList("letterbox");
            root.Add(letterbox);

            fog = new MysticFog(); // GG-T706: fills the out-of-bounds area while the stage is letterboxed
            letterbox.Add(fog);

            if (DemoMode.Tour)
            {
                tourSides = new VisualElement { name = "tour-sides", pickingMode = PickingMode.Ignore };
                tourSides.AddToClassList("fill");
                tourSides.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                tourSides.style.unityBackgroundImageTintColor = Palette.BackdropDim;
                letterbox.Add(tourSides);
                LivingBackdrop.Painted += tex => tourSides.style.backgroundImage = new StyleBackground(tex);
            }

            stageFrame = new VisualElement { name = "stage-frame", pickingMode = PickingMode.Ignore };
            stageFrame.AddToClassList("stage-frame");
            letterbox.Add(stageFrame);

            Stage = new VisualElement { name = "stage" };
            Stage.AddToClassList("stage");
            letterbox.Add(Stage);

            var screens = new VisualElement { name = "screens" };
            screens.AddToClassList("fill");
            Stage.Add(screens);

            Overlay = new VisualElement { name = "overlay", pickingMode = PickingMode.Ignore };
            Overlay.AddToClassList("fill");
            Stage.Add(Overlay);

            var fade = new VisualElement { name = "fade", pickingMode = PickingMode.Ignore };
            fade.AddToClassList("fill");
            fade.AddToClassList("fade");
            Stage.Add(fade);
            Dev.DevOptions.SyncBadge(Stage); // GG-T1938: DEV in the corner while Developer cheats are on

            FitStage();
#if CONVERGENCE_DEV
            if (CommandLine.Has("-traceInput"))
            {
                root.RegisterCallback<PointerDownEvent>(e => Debug.Log($"[Input] down at {e.position} target={(e.target as VisualElement)?.name}/{(e.target as VisualElement)?.GetType().Name} id={e.pointerId}"), TrickleDown.TrickleDown);
                root.RegisterCallback<PointerUpEvent>(e => Debug.Log($"[Input] up at {e.position} target={(e.target as VisualElement)?.name}/{(e.target as VisualElement)?.GetType().Name} id={e.pointerId}"), TrickleDown.TrickleDown);
                root.RegisterCallback<ClickEvent>(e =>
                {
                    var sb = new System.Text.StringBuilder();
                    for (var v = e.target as VisualElement; v != null; v = v.parent)
                        sb.Append($" > {v.GetType().Name}#{v.name}[{string.Join(".", v.GetClasses())}]{v.worldBound}");
                    Debug.Log("[Input] click path" + sb);
                }, TrickleDown.TrickleDown);
            }
#endif
        }

        /// <summary>Size of the stage for a screen aspect (width/height): never below the design size, grows the
        /// spare axis up to the widest (9:16) / tallest (9:23) supported shape, never scales non-uniformly (bible §26.3).</summary>
        public static Vector2 StageSizeFor(float screenAspect)
        {
            const float designAspect = DesignWidth / (float)DesignHeight;
            if (screenAspect >= designAspect)
                return new Vector2(Mathf.Clamp(Mathf.Round(DesignHeight * screenAspect), DesignWidth, MaxStageWidth), DesignHeight);
            return new Vector2(DesignWidth, Mathf.Clamp(Mathf.Round(DesignWidth / screenAspect), DesignHeight, MaxStageHeight));
        }

        /// <summary>Fit the stage inside the screen: every shape from 9:23 to 9:16 fills it edge to edge; shapes outside
        /// that range get the nearest supported stage, centered and framed in the mystic fog (GG-T706). Never stretched.</summary>
        private void FitStage()
        {
            var screen = new Vector2(Screen.width, Screen.height);
            var safeNow = SafeAreaPx();
            if (screen == lastScreen && safeNow == lastSafe && Screen.dpi == lastDpi && uiScale == lastUiScale
                && thumbMargin == lastThumbMargin && Stage.Q("screens") != null) return;
            // GG-T2028: a new screen shape or density on a live app (fold / unfold, Flip, resize) re-lays out the current
            // screen even when the stage size it maps to is unchanged, since its scale and type floor moved.
            bool screenChanged = lastScreen != Vector2.zero && (screen != lastScreen || Screen.dpi != lastDpi);
            lastScreen = screen;
            lastSafe = safeNow;
            lastDpi = Screen.dpi;
            lastUiScale = uiScale;
            lastThumbMargin = thumbMargin;
            float screenAspect = screen.x / Mathf.Max(1f, screen.y);
            var size = StageSizeFor(screenAspect);
            bool resized = size.x != StageWidth || size.y != StageHeight;
            StageWidth = size.x; StageHeight = size.y;

            // Out of the phone range the stage is framed; leave room so the whole outline is visible on every side.
            float exactW = DesignHeight * screenAspect, exactH = DesignWidth / screenAspect;
            // GG-T1222: a UI scale under 100% draws the stage smaller than the screen, framed in the fog like an off shape.
            bool framed = exactW > MaxStageWidth + 2f || exactH > MaxStageHeight + 2f || uiScale < 100;
            // GG-T3525: the filming tour fills the window's short axis with no frame margin; the sides show backdrop art.
            bool tourFill = framed && DemoMode.Tour;
            float pad = framed && !tourFill ? FramePad : 0f;
            var fit = new Vector2(size.x + pad * 2f, size.y + pad * 2f) * (100f / uiScale);

            // Scale by the limiting axis so the whole stage (and frame) is visible.
            bool widthLimits = screen.x / fit.x <= screen.y / fit.y;
            Document.panelSettings.referenceResolution = new Vector2Int((int)fit.x, (int)fit.y);
            Document.panelSettings.match = widthLimits ? 0f : 1f;
            float logicalW = widthLimits ? fit.x : fit.y * screenAspect;
            float logicalH = widthLimits ? fit.x / screenAspect : fit.y;
            // GG-T770: the one GUI text size from this scale, dpi and stage width (GG-T551 legibility floor included).
            GuiType.SetScreen(Document.rootVisualElement, widthLimits ? screen.x / fit.x : screen.y / fit.y, Screen.dpi, size.x);
            // GG-T2144: rows and buttons at least 48 dp / 44 pt at this scale.
            TapTarget.SetScreen(Document.rootVisualElement, widthLimits ? screen.x / fit.x : screen.y / fit.y, Screen.dpi);

            Stage.style.width = size.x; Stage.style.height = size.y;
            Stage.style.left = (logicalW - size.x) / 2f;
            Stage.style.top = (logicalH - size.y) / 2f;

            stageFrame.EnableInClassList("hidden", !framed || tourFill);
            fog.SetActive(framed);
            if (tourSides != null) tourSides.style.display = tourFill ? DisplayStyle.Flex : DisplayStyle.None;
            const float gap = 10f;
            stageFrame.style.left = (logicalW - size.x) / 2f - gap;
            stageFrame.style.top = (logicalH - size.y) / 2f - gap;
            stageFrame.style.width = size.x + gap * 2f;
            stageFrame.style.height = size.y + gap * 2f;

            bool insetsChanged = ApplySafeArea(logicalW, logicalH, safeNow);
            // A new notch / gesture bar (a rotation to upside-down portrait, the automation endpoint) changes the usable
            // height Fit.H reads, so the current screen rebuilds as it does for a new stage size (GG-T483).
            if (resized || insetsChanged || screenChanged)
            {
                Relayouts++;
                StageResized?.Invoke();
            }
        }

        /// <summary>The safe area in screen px (bottom-left origin, like <see cref="Screen.safeArea"/>): the device's own, or
        /// the faked insets when <c>-safeArea top,bottom</c> or the automation <c>safearea</c> endpoint set some (GG-T483).</summary>
        private Rect SafeAreaPx()
        {
            if (!fakeInsetsParsed)
            {
                fakeInsetsParsed = true;
                // -safeArea <topPx>,<bottomPx>: a notch / gesture bar on desktop, in window px.
                var ov = CommandLine.Value("-safeArea");
                if (!string.IsNullOrEmpty(ov))
                {
                    var parts = ov.Split(',');
                    // top,bottom or top,bottom,left,right (GG-T2836).
                    var v = new float[4];
                    bool ok = parts.Length == 2 || parts.Length == 4;
                    for (int i = 0; ok && i < parts.Length; i++)
                        ok = InvariantParse.TryFloat(parts[i], out v[i]);
                    if (ok) fakeInsets = new Vector4(Mathf.Max(0f, v[0]), Mathf.Max(0f, v[1]), Mathf.Max(0f, v[2]), Mathf.Max(0f, v[3]));
                }
            }
            if (fakeInsets is Vector4 f)
                return new Rect(f.z, f.y, Mathf.Max(1f, Screen.width - f.z - f.w), Mathf.Max(1f, Screen.height - f.x - f.y));
            return Cutouts.Clear(Screen.safeArea, Cutouts.Device(), new Vector2(Screen.width, Screen.height));
        }

        /// <summary>Fakes a notch of <paramref name="topPx"/> and a gesture bar of <paramref name="bottomPx"/> (window px), or
        /// goes back to the device's own safe area when both are negative (automation <c>safearea</c>, GG-T483). Applies on
        /// the next frame.</summary>
        public void FakeSafeArea(float topPx, float bottomPx, float leftPx = 0f, float rightPx = 0f)
        {
            fakeInsetsParsed = true;
            fakeInsets = topPx < 0f && bottomPx < 0f ? (Vector4?)null
                : new Vector4(Mathf.Max(0f, topPx), Mathf.Max(0f, bottomPx), Mathf.Max(0f, leftPx), Mathf.Max(0f, rightPx));
        }

        /// <summary>Insets the screens where the safe area (notch / home bar) overlaps the stage (bible §26.5). Each screen's
        /// backdrop still bleeds under the insets (<see cref="GameScreen.BleedBackdrops"/>). True when the insets changed.</summary>
        private bool ApplySafeArea(float logicalW, float logicalH, Rect safe)
        {
            if (Screen.width <= 0 || Screen.height <= 0) return false;
            float k = logicalH / Screen.height;
            float stageTop = (logicalH - StageHeight) / 2f, stageBottom = stageTop + StageHeight;
            // GG-T1222: Settings → Thumb margin keeps extra room clear above the safe area's bottom edge (phones only).
            float safeTop = (Screen.height - safe.yMax) * k, safeBottom = logicalH - safe.yMin * k - thumbMargin;
            var screens = Stage.Q("screens");
            float top = Mathf.Round(Mathf.Max(0f, safeTop - stageTop)), bottom = Mathf.Round(Mathf.Max(0f, stageBottom - safeBottom));
            float stageLeft = (logicalW - StageWidth) / 2f, stageRight = stageLeft + StageWidth, kx = logicalW / Screen.width;
            float left = Mathf.Round(Mathf.Max(0f, safe.xMin * kx - stageLeft)), right = Mathf.Round(Mathf.Max(0f, stageRight - safe.xMax * kx));
            bool changed = top != SafeTop || bottom != SafeBottom || left != SafeLeft || right != SafeRight;
            SafeTop = top;
            SafeBottom = bottom;
            SafeLeft = left;
            SafeRight = right;
            if (changed) SafeAreaChanged?.Invoke();
            screens.style.top = SafeTop;
            screens.style.bottom = SafeBottom;
            screens.style.left = SafeLeft;
            screens.style.right = SafeRight;
            return changed;
        }

        private void Update()
        {
            FitStage();
            Tween.Advance();
            float dt = Tween.Dt;
            if (Save != null) { playClock += dt; if (playClock >= 1f) { Save.PlaySeconds += playClock; playClock = 0f; } }
            if (!Router.Preparing) Router.Current?.Tick(dt); // GG-T1205: a screen still loading is not mounted yet
            Ticked?.Invoke(dt);

            // The Input System reports Android's back button (and back gesture) as the Escape key.
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (DemoMode.Tour) Application.Quit();
                else HardwareBack();
            }
        }

        // ── App lifecycle (GG-T480) ────────────────────────────────────────────────

        private bool suspended;
        private VisualElement quitVeil;

        /// <summary>Phones pause the game when it leaves the foreground; the desktop build keeps running unfocused (the
        /// harness drives it in the background) unless <c>-pauseOnFocusLoss</c> asks it to behave like a phone.</summary>
        private static bool PausesInBackground => Application.isMobilePlatform || CommandLine.Has("-pauseOnFocusLoss");

        /// <summary>Back with nowhere to go back to: on Android it asks to quit (a second Back cancels the question).</summary>
        private void HardwareBack()
        {
            if (OnScreenKeyboard.Close()) return;
            if (quitVeil != null && quitVeil.parent != null) { quitVeil.RemoveFromHierarchy(); quitVeil = null; return; }
            if (ModalSwallowsBack()) return;
            if (Router.Back()) return;
            if (Application.platform != RuntimePlatform.Android) return;
            quitVeil = Confirm.Show(UiText.Get("app/quit-ask"), UiText.Get("app/quit"), () => { Persist(); Application.Quit(); });
        }

        /// <summary>Modal overlays that play out on their own or need their own answer: while one is up, Back must not
        /// navigate the screen beneath it (a finishing Rested refill would then launch a battle from the wrong screen).</summary>
        private static readonly string[] BackBlockingOverlays =
            { TimedJobView.VeilName, VariantPicker.VeilName, "lucky-reveal", "summon-reveal", ErasingVeil };

        /// <summary>Over every screen while Delete all game data waits on the cloud (GG-T2575).</summary>
        private const string ErasingVeil = "erasing-data";

        /// <summary>True when an overlay took the Back press: a Confirm question is answered Cancel; a paywall job, a
        /// reveal, the look picker or a coach lesson (outside the battle, whose Back opens Pause) swallow it.</summary>
        private bool ModalSwallowsBack()
        {
            if (Overlay == null) return false;
            if (Confirm.CancelTop()) return true;
            if (ArtPreview.Close()) return true;
            foreach (var n in BackBlockingOverlays) if (Overlay.Q(n) != null) return true;
            if (Coach.Active && Overlay.Q("coach") != null && !(Router.Current is BattleScreen)) return true;
            return false;
        }

        /// <summary>Home button, an incoming call, the app switcher: the save is written first (Android may kill a
        /// backgrounded app without warning), then the battle stops on its pause menu and every sound holds.</summary>
        private void OnApplicationPause(bool paused)
        {
            if (paused) Suspend(true);
            else ResumeFromBackground();
        }

        /// <summary>Focus loss without a pause (the notification shade, a system dialog) holds the game too, without the
        /// disk write.</summary>
        private void OnApplicationFocus(bool focused)
        {
            if (!focused) Suspend(false);
            else ResumeFromBackground();
        }

        /// <summary>GG-T3116: the dev player was seen to vanish with no log line. Every orderly quit (Back-confirm, the
        /// automation "quit", the endless demo's end, the OS closing the window) now leaves this line, so a log that ends
        /// without it means the process was killed from outside (the OS or a memory guard under low RAM, or a harness
        /// taskkill), not that the game quit itself.</summary>
        private void OnApplicationQuit() { Debug.Log("[App] quitting (orderly: the process was asked to exit)"); Persist(); Cloud?.Flush(); }

        private void Suspend(bool flushSave)
        {
            if (flushSave && Save != null) { Save.PlaySeconds += playClock; playClock = 0f; Persist(); Cloud?.Flush(); }
            if (!PausesInBackground || suspended || Router == null) return;
            suspended = true;
            if (!Router.Preparing) Router.Current?.OnAppSuspended();
            AudioListener.pause = true; // music and every ringing effect hold mid-clip and carry on from there
        }

        /// <summary>Sound comes back; the battle stays on its pause menu until the player taps Resume.</summary>
        private void ResumeFromBackground()
        {
            if (!suspended) return;
            suspended = false;
            AudioListener.pause = false;
        }

        // ── Session helpers ─────────────────────────────────────────────────────────

        public void Persist()
        {
            // GG-T702: the wallet first. A save written while its wallet isn't could hold what a spend bought while the
            // wallet on disk still holds the Diamonds, so the save waits for the next try.
            if (!PersistWallet()) { if (Save != null && Slot >= 0) Toast(UiText.Get("save/failed")); return; }
            if (Save == null || Slot < 0) return;
            // SaveStore.Write never throws — it logs and reports failure via its return value (GG-T146).
            if (!Saves.Write(Slot, Save)) { Toast(UiText.Get("save/failed")); return; }
            Cloud?.Saved(Profile?.Name, Slot, Save); // GG-T608: uploaded at most once a minute, and on pause/quit
        }

        /// <summary>The kit's toast (<see cref="Ui.Toast"/>).</summary>
        public void Toast(string text, float seconds = 1.8f) => Ui.Toast(text, seconds);

        /// <summary>The quality level the player booted with, for <see cref="SettingsSave.QualityLevel"/> -1.</summary>
        private int projectQualityLevel;

        public void ApplySettings()
        {
            var st = Settings;
            Audio?.Apply(st);
            // GG-T1221 Graphics: quality level (-1 = the project's own) and vsync; GG-T2102 Display: the frame rate, 60 or 120.
            int quality = st.QualityLevel >= 0 && st.QualityLevel < QualitySettings.names.Length ? st.QualityLevel : projectQualityLevel;
            if (QualitySettings.GetQualityLevel() != quality) QualitySettings.SetQualityLevel(quality, true);
            // GG-T1240: on mobile vsync is not a setting.
            bool mobileGfx = Application.isMobilePlatform;
            int cap = Convergence.Meta.GameSettings.ClampFrameRateCap(st.FrameRateCap);
            QualitySettings.vSyncCount = !mobileGfx && st.VSync ? 1 : 0;
            // GG-T1548: the frame rate and Effects amount go through the thermal step-down, which only ever lowers them.
            ThermalStepDown.Apply(cap, Mathf.Clamp01(st.VfxAmount));
            Tween.ShakeScale = Mathf.Clamp01(st.ScreenShake);
            Tween.Speed = Dev.DevOptions.BattleSpeed(st.BattleSpeed); // GG-T1938: up to x8 from the pause menu with Cheats on
            // GG-T392: with the look presets hidden (Features.LookPresets off) every profile draws with the defaults.
            bool presets = Convergence.Meta.Features.LookPresets;
            Art.ApplyTheme(presets ? st.MenuTheme : Convergence.Meta.SettingsSave.DefaultMenuTheme);
            Ui.ApplyMenuTheme(Document?.rootVisualElement);
            Fonts.ApplyFont(presets ? st.FontName : Convergence.Meta.SettingsSave.DefaultFontName);
            TextFit.Configure(presets && st.Hyphenate);
            // GG-T495 accessibility: text size scales the one GUI size (GG-T770, --type-base), reduce motion for every shared tween.
            TextSize.Apply(Document?.rootVisualElement, st.TextScale);
            // GG-T1222: UI scale and the phone's thumb margin take effect in the next stage fit (FitStage).
            uiScale = Convergence.Meta.GameSettings.ClampUiScale(st.UiScale);
            thumbMargin = Application.isMobilePlatform ? Convergence.Meta.GameSettings.ClampThumbMargin(st.ThumbMargin) : 0;
            ApplyDisplay(st);
            Tween.Calm = st.ReduceMotion;
            // GG-T525: Colorblind palette swaps the team marks to a blue/orange pair: Palette for marks drawn in code
            // (timeline icons, cast rings), a root class for the board keylines in USS (Theme.uss .colorblind).
            Palette.Colorblind = st.ColorblindMode;
            Document?.rootVisualElement?.EnableInClassList("colorblind", st.ColorblindMode);
        }

        /// <summary>Display → Window mode and Resolution (GG-T1222), desktop players only: the window is left as launched
        /// until the player picks one, and is only reset when it differs from what they picked.</summary>
        private static void ApplyDisplay(Convergence.Meta.SettingsSave st)
        {
            if (Application.isMobilePlatform || Application.isEditor || Application.platform == RuntimePlatform.WebGLPlayer) return;
            bool sized = st.ResolutionWidth > 0 && st.ResolutionHeight > 0;
            if (st.FullScreen < 0 && !sized) return;
            var mode = st.FullScreen < 0 ? Screen.fullScreenMode : st.FullScreen == 1 ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            int w, h;
            if (sized) { w = st.ResolutionWidth; h = st.ResolutionHeight; }
            else if (mode == FullScreenMode.Windowed && Screen.fullScreenMode != FullScreenMode.Windowed)
            {
                // Coming from fullscreen the current size is the desktop's: a window that big spills off-screen, so use 80% of it.
                w = Mathf.Max(960, Screen.width * 4 / 5); h = Mathf.Max(540, Screen.height * 4 / 5);
            }
            else { w = Screen.width; h = Screen.height; }
            // A borderless fullscreen window always fills the desktop, so only its mode is compared, not the size.
            bool sizeDiffers = mode != FullScreenMode.FullScreenWindow && (w != Screen.width || h != Screen.height);
            if (mode != Screen.fullScreenMode || sizeDiffers) Screen.SetResolution(w, h, mode);
        }

        /// <summary>Writes the active profile's settings to its settings.json (a settings change, bible §15.2).</summary>
        public void SaveSettings()
        {
            if (Profile == null) return;
            if (!Profile.SaveSettings()) Toast(UiText.Get("settings/save-failed"));
            SaveStore.SyncFiles();
        }

        // ── Player profiles (bible §15.4, GG-T99) ──────────────────────────────────

        /// <summary>Name of the profile `-demo` / `-testmode` play under, in a throwaway folder outside the real profiles.</summary>
        public const string ThrowawayProfile = "Throwaway";

        /// <summary>
        /// GG-T2248: on Windows, copies the old product's data folder and Developer PlayerPrefs (registry, read with reg.exe
        /// since PlayerPrefs only sees the current product) into this product's, once, when productName has changed
        /// (<see cref="ProductRenameMigration"/>). The old folder and registry key are left as they were.
        /// </summary>
        private static void MigrateProductRename()
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer && Application.platform != RuntimePlatform.WindowsEditor) return;
            try
            {
                var m = ProductRenameMigration.Run(Application.persistentDataPath);
                if (!m.Ran) return;
                Debug.Log($"[Profiles] copied {m.Copied.Count} files from {m.From}, kept {m.Skipped.Count} already here; the old folder is untouched (GG-T2248)");
                string oldKey = $@"HKCU\Software\{Application.companyName}\{ProductRenameMigration.OldProductName}";
                foreach (var key in Dev.DevOptions.PrefKeys)
                {
                    if (PlayerPrefs.HasKey(key)) continue;
                    var value = ProductRenameMigration.ParseRegDword(RegQuery(oldKey, ProductRenameMigration.PrefValueName(key)));
                    if (value == null) continue;
                    PlayerPrefs.SetInt(key, value.Value);
                    Debug.Log($"[Profiles] PlayerPrefs {key} = {value.Value} copied from {oldKey}");
                }
                PlayerPrefs.Save();
            }
            catch (Exception e) { Debug.LogError("[Profiles] product-rename migration failed (the old folder is untouched): " + e.Message); }
        }

        private static string RegQuery(string key, string valueName)
        {
            var info = new System.Diagnostics.ProcessStartInfo("reg", $"query \"{key}\" /v \"{valueName}\"")
            {
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
            };
            using var p = System.Diagnostics.Process.Start(info);
            string output = p.StandardOutput.ReadToEnd();
            p.WaitForExit(5000);
            return output;
        }

        /// <summary>
        /// Picks the Profiles folder and the profile, then points <see cref="Saves"/> at that profile's slots:
        /// `-saveRoot DIR` (harness/tests) keeps everything under DIR/Profiles; Unity.Shared's `-profiles-root DIR` /
        /// MINDATTIC_PROFILES_ROOT name the folder outright; `-demo` / `-testmode` use a throwaway folder under the
        /// temp cache. Only the real folder (persistentDataPath/Profiles) gets the one-time legacy and product-rename migrations.
        /// `-profile NAME` selects (or creates) that profile; otherwise the last one used.
        /// </summary>
        private void OpenProfiles()
        {
            var saveRoot = CommandLine.Value("-saveRoot");
            bool throwaway = DemoMode.Active || TestMode.Active || Dev.ScenarioMode.Active;
            Unity.Shared.Core.ProfileStore store;
            if (!string.IsNullOrEmpty(saveRoot)) store = Unity.Shared.Core.Profiles.UseRoot(System.IO.Path.Combine(saveRoot, Unity.Shared.Core.ProfileStore.FolderName));
            else if (CommandLine.DebugOptionsAllowed && Unity.Shared.Core.Profiles.OverrideRoot() != null) store = Unity.Shared.Core.Profiles.UseDataPath(Application.persistentDataPath);
            else if (throwaway)
            {
                var dir = System.IO.Path.Combine(Application.temporaryCachePath, "ThrowawayProfiles");
                try { if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true); }
                catch (Exception e) { Debug.LogWarning("[Profiles] couldn't clear the throwaway folder: " + e.Message); }
                store = Unity.Shared.Core.Profiles.UseRoot(dir);
            }
            else
            {
                GameDataErase.FinishLogs(Application.persistentDataPath, (p, e) => Debug.LogWarning($"[Profiles] couldn't erase {p} yet: {e.Message}")); // GG-T3771
                MigrateProductRename();
                // GG-T566: UseDataPath honours the -profiles-root / MINDATTIC_PROFILES_ROOT override itself; a release build
                // without -enableDebugOptions pins the real folder instead.
                store = CommandLine.DebugOptionsAllowed
                    ? Unity.Shared.Core.Profiles.UseDataPath(Application.persistentDataPath)
                    : Unity.Shared.Core.Profiles.UseRoot(System.IO.Path.Combine(Application.persistentDataPath, Unity.Shared.Core.ProfileStore.FolderName));
                try
                {
                    var m = LegacySaveMigration.Run(Application.persistentDataPath, store);
                    if (m.Ran) Debug.Log($"[Profiles] migrated legacy saves into '{Unity.Shared.Core.ProfileStore.DefaultName}': copied [{string.Join(", ", m.Copied)}], kept [{string.Join(", ", m.Skipped)}], settings from slot {m.SeededFromSlot + 1}, old folder now {m.MovedTo}");
                }
                catch (Exception e) { Debug.LogError("[Profiles] legacy save migration failed (the old Saves folder is untouched): " + e.Message); }
            }

            var requested = CommandLine.Value("-profile") ?? (Dev.ScenarioMode.Active ? Dev.ScenarioMode.Profile : throwaway ? ThrowawayProfile : null);
            try { Profile = new ProfileSession(store, requested); }
            catch (ArgumentException e)
            {
                Debug.LogError($"[Profiles] -profile \"{requested}\": {e.Message} Using the last profile instead.");
                Profile = new ProfileSession(store);
            }
            Saves = new SaveStore(Profile.SavesFolder, Profile.Name);
            SaveStore.SyncFiles();
            Debug.Log($"[Profiles] profile '{Profile.Name}' ({store.Root})");
        }

        // ── Account wallet (§25.18.1, GG-T702) ─────────────────────────────────────

        /// <summary>Binds this device's account wallet before the real-money store connects, so a re-delivered order and
        /// every spender see one balance.</summary>
        private void OpenWallet()
        {
            var profiles = Profile?.Store;
            if (profiles == null) return;
            try
            {
                WalletStore = AccountWalletStore.For(profiles);
                DiamondExchange.Wallet = WalletStore.Load(WalletLogin);
                DiamondExchange.WalletDirty = false;
                CarryPrologueOver(profiles.Root);
                Debug.Log($"[Wallet] {WalletStore.PathFor(WalletLogin)}: {DiamondExchange.Wallet.Diamonds} Diamonds, {DiamondExchange.Wallet.Granted.Count} purchases");
            }
            catch (Exception e) { Debug.LogError("[Wallet] couldn't open the account wallet: " + e.Message); }
        }

        /// <summary>GG-T3726 (docs/PRODUCTS.md section 4): on Windows the full game reads, never writes, the Prologue's wallet
        /// in the sibling data folder, so finishing the Prologue there earns the Pioneer Pack here. Only a game on its real
        /// profiles folder looks: a harness or test root has no Prologue beside it.</summary>
        private void CarryPrologueOver(string profilesRoot)
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer || Demo.Active || DiamondExchange.Wallet.DemoCompletedUtc != null) return;
            var data = Application.persistentDataPath;
            var real = System.IO.Path.GetFullPath(System.IO.Path.Combine(data, Unity.Shared.Core.ProfileStore.FolderName));
            if (!string.Equals(System.IO.Path.GetFullPath(profilesRoot).TrimEnd('\\', '/'), real, StringComparison.OrdinalIgnoreCase)) return;
            var prologue = AccountWalletStore.Beside(data, Content?.Products?.Prologue?.ProductName);
            if (prologue == null || !PioneerPack.CarryOver(DiamondExchange.Wallet, prologue.Load(WalletLogin), DateTime.UtcNow)) return;
            DiamondExchange.WalletDirty = true;
            PersistWallet();
            Debug.Log("[Wallet] the Prologue was finished on this PC: the Pioneer Pack is due");
        }

        /// <summary>Writes the account wallet if a spend or grant changed it. True when it is on disk (or unchanged).</summary>
        public bool PersistWallet()
        {
            if (!DiamondExchange.WalletDirty || WalletStore == null || DiamondExchange.Wallet == null) return true;
            if (!WalletStore.Save(DiamondExchange.Wallet)) { Debug.LogError("[Wallet] write failed"); return false; }
            DiamondExchange.WalletDirty = false;
            return true;
        }

        /// <summary>Makes <paramref name="name"/> the active profile: its settings apply at once and its slots replace the old ones.</summary>
        public void SwitchProfile(string name)
        {
            Save = null; Slot = -1;
            Profile.Switch(name);
            ProfileChanged();
        }

        public void CreateProfile(string name) { Profile.Create(name); SaveStore.SyncFiles(); }

        public void RenameProfile(string name, string newName)
        {
            Profile.Rename(name, newName);
            ProfileChanged(); // the active profile's folder may have moved
        }

        public void DeleteProfile(string name)
        {
            Profile.Delete(name);
            ProfileChanged();
        }

        /// <summary>Delete all game data (§15, GG-T1580): every profile's cloud slots (when the cloud is signed in), then
        /// everything under the profiles folder on this device: each profile, <c>.trash</c>, the account wallet
        /// (<c>.account</c>: Shards, owned products, cosmetics) and <c>current.txt</c>, plus, when the profiles folder is the
        /// real one, every other file the game writes (<see cref="GameDataErase"/>: error log, battle records, old saves,
        /// Windows logs and crash reports; GG-T3771) and the PlayerPrefs. The app then starts over on a fresh
        /// Default profile at the title screen. <paramref name="done"/> gets true when nothing failed to delete.</summary>
        public void DeleteAllData(Action<bool> done)
        {
            var store = Profile?.Store;
            if (store == null) { done?.Invoke(false); return; }
            // GG-T2575: from here no save is loaded, so nothing may navigate (Back would rebuild the hub on a null save)
            // until the title screen replaces the stack; the veil takes every tap and Back until then.
            var veil = Overlay != null ? Ui.El("fill veil", Overlay) : null;
            if (veil != null) { veil.name = ErasingVeil; veil.pickingMode = PickingMode.Position; }
            Save = null; Slot = -1;
            DiamondExchange.WalletDirty = false;
            var names = new List<string>(store.List());
            void Erase(int cloudFailed)
            {
                bool local = false;
                try
                {
                    local = EraseLocalData(store);
                    Profile = new ProfileSession(store);
                    ProfileChanged();
                    if (WalletStore != null) DiamondExchange.Wallet = WalletStore.Load(WalletLogin);
                    DiamondExchange.WalletDirty = false;
                }
                catch (Exception e) { local = false; Debug.LogException(e); }
                finally
                {
                    // GG-T3780: whatever failed, the title replaces the stack and the veil goes; it takes every tap while it is up.
                    try { Router.ResetTo(new TitleScreen()); }
                    finally { veil?.RemoveFromHierarchy(); } // the router's fade covers the way to the title from here
                }
                Debug.Log($"[Profiles] deleted all game data: {names.Count} profiles, {cloudFailed} cloud deletes failed, local {(local ? "erased" : "partly left")}");
                done?.Invoke(local && cloudFailed == 0);
            }
            if (Cloud != null && Cloud.Active) Cloud.DeleteAll(this, names, Erase);
            else Erase(0);
        }

        /// <summary>Erases the profiles folder's contents (every profile, the trash, the account wallet, current.txt), and
        /// the game's other files (<see cref="GameDataErase"/>) and PlayerPrefs only when it is persistentDataPath/Profiles.
        /// False if any is left.</summary>
        private static bool EraseLocalData(Unity.Shared.Core.ProfileStore store)
        {
            bool ok = true;
            void Remove(string path)
            {
                try
                {
                    if (System.IO.Directory.Exists(path)) System.IO.Directory.Delete(path, true);
                    else if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
                }
                catch (Exception e) { ok = false; Debug.LogError($"[Profiles] couldn't delete {path}: {e.Message}"); }
            }
            foreach (var name in store.List()) Remove(System.IO.Path.Combine(store.Root, name));
            Remove(System.IO.Path.Combine(store.Root, Unity.Shared.Core.ProfileStore.TrashFolderName));
            Remove(System.IO.Path.Combine(store.Root, AccountWalletStore.FolderName));
            Remove(store.CurrentFile);
            var data = Application.persistentDataPath;
            var real = System.IO.Path.Combine(data, Unity.Shared.Core.ProfileStore.FolderName);
            if (string.Equals(System.IO.Path.GetFullPath(store.Root).TrimEnd('\\', '/'), System.IO.Path.GetFullPath(real).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)
                && System.IO.Directory.Exists(data))
            {
                ok &= CrashReporter.Hold(() => GameDataErase.Run(data, Application.temporaryCachePath,
                    (p, e) => Debug.LogError($"[Profiles] couldn't delete {p}: {e.Message}")));
                PlayerPrefs.DeleteAll();
                PlayerPrefs.Save();
            }
            return ok;
        }

        private void ProfileChanged()
        {
            Saves = new SaveStore(Profile.SavesFolder, Profile.Name);
            SaveStore.SyncFiles();
            ApplySettings();
        }
    }

    /// <summary>
    /// The game's launch flags (-allfeatures, -start, -saveRoot, -profile, -testmode, -demo, -skill, -telemetry, -automation,
    /// -autobattle, ...). Every one of them is a debug/automation option. GG-T566 (owner: "in release mode the debug options
    /// have to be specified explicitly"): in a non-development player they are all ignored — <see cref="Has"/> is false and
    /// <see cref="Value"/> null — unless <c>-enableDebugOptions</c> is also on the command line (Android passes intent extras
    /// as command-line args, so a release APK could otherwise be launched into them). Editor and development builds are
    /// unchanged. One log line says when a release build ignored them.
    /// </summary>
    public static class CommandLine
    {
        public const string EnableDebugOptions = "-enableDebugOptions";
        private static bool? allowed;

        /// <summary>True in the Editor and development builds; in a release build only with <see cref="EnableDebugOptions"/>.</summary>
        public static bool DebugOptionsAllowed
        {
            get
            {
                if (allowed.HasValue) return allowed.Value;
#if UNITY_EDITOR || CONVERGENCE_DEV
                allowed = true;
#else
                allowed = RawHas(EnableDebugOptions);
                if (!allowed.Value)
                {
                    var flags = new List<string>();
                    foreach (var a in Environment.GetCommandLineArgs())
                        if (a.Length > 1 && a[0] == '-') flags.Add(a);
                    if (flags.Count > 0)
                        Debug.Log($"[CommandLine] release build: ignoring debug launch options ({string.Join(" ", flags)}); add {EnableDebugOptions} to use them");
                }
                else Debug.Log($"[CommandLine] release build: debug launch options enabled by {EnableDebugOptions}");
#endif
                return allowed.Value;
            }
        }

        public static string Value(string flag) => DebugOptionsAllowed ? RawValue(flag) : null;

        public static bool Has(string flag) => DebugOptionsAllowed && RawHas(flag);

        internal static string RawValue(string flag)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }

        internal static bool RawHas(string flag)
        {
            foreach (var a in Environment.GetCommandLineArgs())
                if (string.Equals(a, flag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }

    /// <summary>
    /// `-demo`: boots straight into a scripted self-play loop (new game → battle, autoplayed → next
    /// stage → …, looping with a fresh save when the campaign ends or nothing is launchable) — this
    /// is the tour, the same flag name used for it in every MindAttic Unity project. The same name
    /// tools/harness.py campaign drives over HTTP. (The narrower, pre-existing meaning of "auto-resolve
    /// the current battle" was renamed to `-autobattle` — see BattleScreen.AutoPlay.)
    /// </summary>
    public static class DemoMode
    {
        public static bool Active => Tour || CommandLine.Has("-demo");
        /// <summary>`--tour` (the filming tour, every MindAttic game): the same loop, read raw so a release build needs no
        /// debug options; Esc quits.</summary>
        public static bool Tour => CommandLine.RawHas("--tour");
        /// <summary>`-demo -endless` (GG-T57): see <see cref="EndlessDemo"/>.</summary>
        public static bool Endless => Active && CommandLine.Has("-endless");

        public static void Start()
        {
            if (Endless) { EndlessDemo.Start(); return; }
            GameApp.I.Router.ResetTo(new TitleScreen());
            Restart();
        }

        /// <summary>Called from PostBattleScreen once the results are up: does whatever a human would click next.</summary>
        public static void AfterBattle(BattleReport report, string stageId)
        {
            if (Endless) { EndlessDemo.AfterBattle(report, stageId); return; }
            var app = GameApp.I;
            var c = app.Content;
            if (!report.Victory && !report.Withdrawn) // GG-T2070: a scripted withdrawal goes on like a win
            {
                StageLauncher.Launch(stageId, true); // GG-T1786: a loss falls back to camp; the retry sets out again
                return;
            }
            var next = PostBattleScreen.NextBattle(c, stageId);
            if (next != null)
            {
                StageLauncher.Launch(next, true);
                return;
            }
            Restart(); // campaign complete, or nothing left to launch — loop with a fresh save
        }

        /// <summary>Unlocks every class and shows the fighting-game-style select screen, which drives itself
        /// in demo mode: random tiles, so each run shows a different cross-section of the roster.</summary>
        private static void Restart()
        {
            GameApp.I.Router.Push(new CharacterSelectScreen(BeginRun, auto: true));
        }

        private static void BeginRun(List<string> party)
        {
            var app = GameApp.I;
            app.Save = Progression.NewGame(app.Content, "Demo", party);
            app.Slot = -1;
            // ResetTo fades out the still-visible CharacterSelectScreen before its mutate actually applies
            // (ScreenRouter.Go only mutates the stack synchronously when nothing is on screen yet), so pushing
            // the first stage immediately after would race it and land on top of the stale stack, then get wiped
            // out when the delayed Hub mutate finally runs. Wait for Hub to actually land before launching.
            void OnShown(GameScreen shown)
            {
                if (shown is not HubScreen) return;
                app.Router.Changed -= OnShown;
                var stages = app.Content.CampaignStages();
                if (stages.Count > 0) StageLauncher.Launch(stages[0].Id, false);
            }
            app.Router.Changed += OnShown;
            app.Router.ResetTo(new HubScreen());
        }
    }

    /// <summary>
    /// `-demo -endless` (GG-T57): an endless stream of fresh synthetic encounters with no Title, Hub, Camp or crawl —
    /// generate an encounter (<see cref="EncounterGenerator"/>, GG-T55) and a level-appropriate geared party for it
    /// (<see cref="EncounterParty"/>, GG-T56) → autoplayed battle → results (auto-advance) → the next encounter,
    /// forever. `-seed S` sets the base seed (default: the clock) and encounter i (0-based) uses seed S+i, so a run
    /// is reproducible encounter by encounter; `-count N` stops cleanly (quits) after N encounters. Every encounter
    /// runs on its own throwaway in-memory save on slot -1 (Persist never writes it, so no real slot is touched),
    /// and each synthetic `endless-` stage is pruned from the live ContentDb once it's done (the GG-T23 rule: a
    /// throwaway stage must never pile up in, or be borrowed back out of, the content).
    /// </summary>
    public static class EndlessDemo
    {
        /// <summary>Encounters finished (results reached).</summary>
        public static int Completed { get; private set; }
        private static int baseSeed;
        private static int? count;

        public static void Start()
        {
            var seedArg = CommandLine.Value("-seed");
            baseSeed = seedArg != null && int.TryParse(seedArg, out var s) ? s : Environment.TickCount;
            var countArg = CommandLine.Value("-count");
            count = countArg != null && int.TryParse(countArg, out var n) && n > 0 ? n : (int?)null;
            Completed = 0;
            Debug.Log($"[EndlessDemo] started: base seed {baseSeed}, {(count.HasValue ? count + " encounters" : "endless")}");
            Next();
        }

        /// <summary>Called from PostBattleScreen once the results are up.</summary>
        public static void AfterBattle(BattleReport report, string stageId)
        {
            Completed++;
            // GG-T61: an encounter the stall guard ended (EndlessStability) reports "stalled", not a defeat.
            Debug.Log($"[EndlessDemo] encounter {Completed} ({stageId}): {(EndlessStability.IsStalled(report) ? "stalled" : report.Victory ? "victory" : report.Escaped ? "escaped" : report.Retreated ? "retreated" : report.Withdrawn ? "withdrawn" : "defeat")}");
            if (count.HasValue && Completed >= count.Value) { Stop(); return; }
            Next();
        }

        private static void Next()
        {
            var app = GameApp.I;
            var c = app.Content;
            int seed = unchecked(baseSeed + Completed);
            // GG-T64: the same pure seed -> encounter build a headless Core replay uses (EndlessEncounter.Replay), so
            // `-demo -endless -seed S -count 1` reproduces exactly the encounter a record/report flagged with seed S.
            // Build prunes the previous encounter's stage first — safe now: its results screen reads name/theme from the report.
            var setup = EndlessEncounter.Build(c, seed, TurnModeSetting.Resolve(null, app.Settings)); // §2.13 (GG-T773): the profile's mode
            var stage = setup.Stage;

            // A fresh throwaway save per encounter: BattleFactory.Commit has somewhere to land (so the results screen
            // shows), nothing accumulates across encounters, and slot -1 means Persist never writes it.
            app.Save = Progression.NewGame(c, "Endless");
            app.Slot = -1;
            // The view's own randomness (the simulated cursor's overshoot/slip rolls) starts from the encounter seed too.
            UnityEngine.Random.InitState(seed);
            Debug.Log($"[EndlessDemo] encounter {Completed + 1} seed {seed}: {stage.Id} ({stage.Name}) Lv {stage.LevelOverride ?? 1} | party {string.Join(", ", setup.Party.ConvertAll(h => h.ClassId))}");
            // ResetTo, not Push: the stack never grows however long this runs. The autoplay bot's RNG is seeded from
            // the encounter seed (GG-T64), so its decisions match EndlessEncounter.Bot(seed) in a headless replay.
            app.Router.ResetTo(new BattleScreen(setup) { BotSeed = seed });
        }

        private static void Stop()
        {
            EndlessEncounter.Prune(GameApp.I.Content);
            Debug.Log($"[EndlessDemo] done: {Completed} encounters");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }

    /// <summary>
    /// `-testmode` (GG-T93, bot-only): self-plays the whole mechanical loop with no story, crawl, overworld
    /// or tutorial, to verify the game end to end — throwaway save on slot -1 (Persist never writes it) with
    /// the starting party → launch a stage → autoplayed battle → results → back to the Hub → CampRoutine
    /// (repair, Inn, potions, forge/equip, learn/assign) → launch again, forever. Unlike `-demo`, it visits
    /// camp and spends between every fight. Enemy level follows the party (Progression.StageRecommendedLevel)
    /// and stage choice lives in Meta (TestLoop.PickStage); this class only drives screens and logs one
    /// "[TestMode] cycle N | …" line per cycle (stage, party/enemy level, result, XP, gold, mats, camp actions).
    /// </summary>
    public static class TestMode
    {
        public static bool Active => CommandLine.Has("-testmode");
        /// <summary>Cycles finished (camp done and logged) — reported by the automation state dump.</summary>
        public static int Completed { get; private set; }
        public static string LastLine { get; private set; }
        private static TestCycle current;
        private static int losses;
        private static bool learned;
        /// <summary>The last road walk ended in a wipe: the next walk's first arrival passes rightAfterWipe (GG-T2850).</summary>
        private static bool wiped;

        public static void Start()
        {
            var app = GameApp.I;
            app.Save = TestLoop.NewSave(app.Content);
            app.Slot = -1;
            app.Settings.BattleSpeed = 3f; // the throwaway profile's settings, in memory only
            app.ApplySettings();
            Debug.Log($"[TestMode] started: throwaway save (slot -1), party {string.Join(", ", app.Save.Party)}, {app.Save.Gold}g");
            GoToCamp(runRoutine: false);
        }

        /// <summary>Called from PostBattleScreen once the results are up.</summary>
        public static void AfterBattle(BattleReport report, string stageId)
        {
            var app = GameApp.I;
            current?.Battle(app.Content, app.Save, report);
            losses = report.Victory || report.Withdrawn ? 0 : losses + 1;
            GoToCamp(runRoutine: true);
        }

        private static void GoToCamp(bool runRoutine)
        {
            var app = GameApp.I;
            void OnShown(GameScreen shown)
            {
                if (shown is not HubScreen hub) return;
                app.Router.Changed -= OnShown;
                app.StartCoroutine(Camp(hub, runRoutine));
            }
            app.Router.Changed += OnShown;
            app.Router.ResetTo(new HubScreen());
        }

        private static IEnumerator Camp(HubScreen hub, bool runRoutine)
        {
            var app = GameApp.I;
            yield return new WaitForSecondsRealtime(Timing.TestModeSettle);
            if (runRoutine && current != null)
            {
                current.RunCamp(app.Content, app.Save);
                LastLine = current.ToString();
                Completed++;
                Debug.Log(LastLine);
                learned |= TestLoop.LearnedAnAbility(current.Camp);
                if (!learned && Completed == TestLoop.CyclesThatMustLearnAnAbility)
                    Debug.LogWarning($"[TestMode] check failed: {Completed} cycles and camp never learned an ability (GG-T100)");
                if (app.Router.Current == hub) hub.Refresh();
                yield return new WaitForSecondsRealtime(Timing.TestModeRead);
            }
            if (app.Router.Current != hub) yield break; // something else took over the screen; don't fight it
            Launch();
        }

        private static void Launch()
        {
            var app = GameApp.I;
            var c = app.Content; var s = app.Save;
            string stageId = TestLoop.PickStage(c, s, losses);
            if (stageId == null) { Debug.LogError("[TestMode] no launchable stage"); return; }
            current = TestCycle.Begin(c, s, stageId, Completed + 1);
            // GG-T2850: walk the road to the stage first (headless bot road fights); a farm pick replays from the list.
            if (TestLoop.Walks(c, s, stageId, losses))
            {
                var walk = TestLoop.Walk(c, s, stageId, seed: current.Number, rightAfterWipe: wiped);
                wiped = walk.Wiped;
                foreach (var line in walk.Log) Debug.Log($"[TestMode] cycle {current.Number} {line}");
                if (walk.Lost)
                {
                    // A lost road fight counts as a loss (PickStage's step-back counter) and ends the cycle without the stage.
                    losses++;
                    current.Battle(c, s, new BattleReport());
                    Debug.Log($"[TestMode] cycle {current.Number} road to {stageId} lost{(walk.Wiped ? " (wiped)" : "")} after {walk.Steps} steps, {walk.Fights} fights | losses {losses} | stage not launched");
                    GoToCamp(runRoutine: true);
                    return;
                }
                // A blocked road (not Arrived, not Lost) still launches from the list, so the loop never stalls.
                if (!walk.Arrived) Debug.LogWarning($"[TestMode] cycle {current.Number} road to {stageId} stopped short after {walk.Steps} steps; launching from the list");
            }
            Debug.Log($"[TestMode] cycle {current.Number} launch {stageId} | party Lv {current.PartyLevel} | enemy Lv {current.EnemyMin}-{current.EnemyMax}");
            StageLauncher.Launch(stageId, false);
        }
    }
}
