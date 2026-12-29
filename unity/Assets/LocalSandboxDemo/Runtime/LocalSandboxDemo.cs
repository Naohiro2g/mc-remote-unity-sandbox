using System;
using System.Collections.Generic;
using UnityEngine;

namespace Code2Create.UnitySandbox.LocalDemo
{
    [DisallowMultipleComponent]
    public sealed class LocalSandboxDemo : MonoBehaviour
    {
#if !(UNITY_WEBGL && !UNITY_EDITOR)
        private const string ChatControlName = "SandboxChatInput";
#endif
        private const int MaxChatLogLines = 80;

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void SandboxWsInstallGuards();
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void SandboxWsToggleFullscreen();
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern string SandboxWsGetInitialLanguage();
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void SandboxWsSaveLanguage(string lang);
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void SandboxWsSyncChatInputLayout(
            float nx, float ny, float nw, float nh, string placeholder, int visible);
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern int SandboxWsIsChatFocused();
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void SandboxWsFocusChat(int setSlashIfEmpty, int moveCaretToEnd);
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void SandboxWsBlurChat();
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern string SandboxWsGetChatText();
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void SandboxWsSetChatText(string text, int moveCaretToEnd);
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern string SandboxWsPopSubmittedChat();
#endif

        [SerializeField] private Vector3Int displayOrigin = new Vector3Int(100, 0, 100);
        [SerializeField, Range(1, 20)] private int columnHeight = 10;
        [SerializeField] private Font hudFont;

        private DemoPalette palette;
        private DemoBlocks blocks;
        private GameObject generated;
        private LocalSandboxWalker walker;
        private SandboxSyncClient syncClient;

        private const float DoubleTapThreshold = 0.35f;
        private const float CoordShadowOffsetPx = 0.8f;
        private const float TouchLookSensitivityDegPerPx = 0.24f;
        private const float PostTouchMouseSuppressSec = 0.18f;
        private const int NoPointerId = int.MinValue;
        private const int MousePointerId = -1;
        internal const float MaxTargetDistance = 16f;
        private const int NightGlowLightCount = 6;
        private const float NightGlowRadius = 28f;
        private const float CelestialSkyDistance = 520f;
        private const float LinearFogStartDistance = 160f;
        private const float LinearFogEndDistance = 460f;

        private static readonly string[] GalleryDyeColors =
        {
            "white", "orange", "magenta", "light_blue",
            "yellow", "lime", "pink", "gray",
            "light_gray", "cyan", "purple", "blue",
            "brown", "green", "red", "black"
        };

        private Font loadedFont;
        private GUIStyle textStyle;
        private GUIStyle coordTextStyle;
        private GUIStyle coordShadowStyle;
        private GUIStyle smallTextStyle;
        private GUIStyle chatTitleStyle;
        private GUIStyle chatLogStyle;
        private GUIStyle buttonStyle;
        private GUIStyle plotButtonStyle;
        private GUIStyle inputStyle;
        private GUIStyle darkBoxStyle;
        private GUIStyle langButtonStyle;
        private GUIStyle langMenuBoxStyle;
        private GUIStyle langItemStyle;
        private GUIStyle langItemActiveStyle;
        private Texture2D globeIconTexture;
        private Texture2D sunIconTexture;
        private Texture2D moonIconTexture;
        private Texture2D pauseIconTexture;
        private Texture2D playIconTexture;
        private GUIStyle timeReadoutStyle;
        private GUIStyle iconButtonStyle;
        private GUIStyle timeSliderStyle;
        private GUIStyle timeSliderThumbStyle;
        private GUIStyle activeToggleButtonStyle;
        private GUIStyle touchPadIdleStyle;
        private GUIStyle touchPadActiveStyle;
        private GUIStyle touchPadMutedStyle;
        private GUIStyle touchPadCenterStyle;
        private GUIStyle touchFlyIdleStyle;
        private GUIStyle touchFlyActiveStyle;
        private Texture2D darkBoxBgTexture;
        private Texture2D langMenuBgTexture;
        private Texture2D langItemActiveBgTexture;
        private Texture2D langItemHoverBgTexture;
        private Texture2D activeToggleBgTexture;
        private Texture2D touchPadIdleBgTexture;
        private Texture2D touchPadActiveBgTexture;
        private Texture2D touchPadMutedBgTexture;
        private Texture2D touchPadCenterBgTexture;
        private bool langMenuOpen;
        private bool lastCompactStyle;
        private bool lastCompactTouchStyle;

        private DemoLanguage currentLang = DemoLanguage.Ja;
        private readonly TextMesh[] plotLabelMains = new TextMesh[DemoCoordinates.PlotCount];
        private readonly TextMesh[] plotLabelShadows = new TextMesh[DemoCoordinates.PlotCount];

        private string layoutName = "材質比較：列と柱";
        private bool hudExpanded = true;
        private bool hudTargetMode;
        private bool keybindsExpanded = true;
        private bool touchControlsEnabled;
        private int dpadPointerId = NoPointerId;
        private int jumpPointerId = NoPointerId;
        private int descendPointerId = NoPointerId;
        private int lookPointerId = NoPointerId;
        private Vector2 lookLastGuiPos;
        private float virtualRight;
        private float virtualForward;
        private bool virtualJumpHeld;
        private bool virtualDescendHeld;
        private float lastTouchSeenAt = -10f;
        private float cachedTouchFlyBtnWidth = 74f;
        private readonly List<int> activeTouchIds = new List<int>(8);
        private float lastQDownTime = -10f;
#if UNITY_WEBGL && !UNITY_EDITOR
        private bool lastWebGlCaptureKeyboard = true;
#else
        private string chatInput = string.Empty;
        private bool focusChatRequested;
        private bool unfocusChatRequested;
        private bool placeCaretAtEndRequested;
        private char suppressActivationChar;
        private float suppressActivationUntil;
#endif
        private readonly List<string> chatLog = new List<string>();
        private readonly List<float> chatLineHeights = new List<float>();
        private readonly GUIContent reusableChatContent = new GUIContent();
        private readonly GUIContent reusableHudContent = new GUIContent();
        private float chatScrollOffsetPx;
        private readonly List<Rect> uiHitRects = new List<Rect>();
        private Rect chatPanelRect;
        private string activeStreamId = string.Empty;
        private bool hasOnlineSnapshot;
        private long lastAckedPoseSeq;
        private bool hasSentPoseSinceConnect;
        private bool awaitingInitialSnapshot;
        private Vector3 lastSentPos;
        private float lastSentMcYaw;
        private float lastSentMcPitch;
        private bool lastSentFlying;
        private float nextPoseSendAt;
        private GameObject targetOutlineRoot;
        private readonly LineRenderer[] targetOutlineLines = new LineRenderer[6];
        private readonly Vector3[] outlineLoopPoints = new Vector3[4];
        private readonly Vector3[] outlineEdgePoints = new Vector3[2];
        private Vector3Int? currentTargetCell;
        private readonly DemoDayNightState dayNight = new DemoDayNightState();
        private Light celestialLight;
        private GameObject sunDiscObject;
        private GameObject moonDiscObject;
        private readonly Light[] nightGlowLights = new Light[NightGlowLightCount];
        private readonly List<Vector3> luminousAnchors = new List<Vector3>(NightGlowLightCount);

        internal DemoBlocks Blocks => blocks;
        internal Camera View => walker.View;
        internal Vector3Int DisplayOrigin => displayOrigin;
        internal DemoDayNightState DayNight => dayNight;
        internal Light[] NightGlowLights => nightGlowLights;
        internal bool HasRegisteredBlockMaterial(string blockId) => palette != null && palette.HasBlockMaterial(blockId);
        internal bool IsTargetOutlineActive => targetOutlineRoot != null && targetOutlineRoot.activeSelf;
        internal Vector3Int? CurrentTargetCell => currentTargetCell;
        internal bool TouchControlsEnabled => touchControlsEnabled;
        internal bool HudExpanded => hudExpanded;
        internal bool ShowBottomPanels => !touchControlsEnabled || hudExpanded;
        internal bool ShowVirtualTouchPads => touchControlsEnabled && !hudExpanded;

        private void Awake()
        {
            Application.runInBackground = true;
        }

        private void Start()
        {
            Build();
            InitSyncClient();
        }

        internal void Build()
        {
            if (generated != null) return;
            Application.runInBackground = true;
            LoadBundledFont();
#if UNITY_WEBGL && !UNITY_EDITOR
            SandboxWsInstallGuards();
            currentLang = DemoText.ResolveLanguage(SandboxWsGetInitialLanguage());
#endif

            palette = new DemoPalette();
            generated = new GameObject("Local demo (generated)");
            generated.transform.SetParent(transform, false);

            for (int i = 0; i < DemoCoordinates.PlotCount; i++)
            {
                var origin = DemoCoordinates.PlotOrigin(i);
                var color = new Color(.85f, .9f, .75f);
                var mcP = new Vector3(origin.x + 0.5f, 63.025f, origin.z + 0.5f);
                var p = DemoCoordinates.McToUnityPos(mcP);
                Line("Origin " + i + " +X", color, .12f, new[] { p, DemoCoordinates.McToUnityPos(mcP + new Vector3(48.5f, 0f, 0f)) });
                DottedLine("Origin " + i + " -X", color, .12f, p, DemoCoordinates.McToUnityPos(mcP + new Vector3(-48.5f, 0f, 0f)), 48);
                Line("Origin " + i + " +Z", color, .12f, new[] { p, DemoCoordinates.McToUnityPos(mcP + new Vector3(0f, 0f, 48.5f)) });
                DottedLine("Origin " + i + " -Z", color, .12f, p, DemoCoordinates.McToUnityPos(mcP + new Vector3(0f, 0f, -48.5f)), 48);
                DottedLine("Origin " + i + " Y", color, .12f, p, DemoCoordinates.McToUnityPos(new Vector3(mcP.x, 96.0f, mcP.z)), 33);
                CreatePlotLabel(i, origin, color);
            }

            ConfigureQualityAndRenderSettings();

            var sunObject = new GameObject("Demo sun");
            sunObject.transform.SetParent(generated.transform, false);
            sunObject.transform.position = DemoCoordinates.McToUnityPos(new Vector3(100f, 160f, 100f));
            celestialLight = sunObject.AddComponent<Light>();
            celestialLight.type = LightType.Directional;
            celestialLight.shadows = LightShadows.Soft;
            celestialLight.shadowBias = 0.04f;
            celestialLight.shadowNormalBias = 0.45f;
            RenderSettings.sun = celestialLight;

            sunDiscObject = CreateCelestialDisc("Demo sun disc", 44f, palette.SunDisc);
            moonDiscObject = CreateCelestialDisc("Demo moon disc", 36f, palette.MoonDisc);

            for (int i = 0; i < NightGlowLightCount; i++)
            {
                var lightGo = new GameObject($"NightGlowLight_{i}");
                lightGo.transform.SetParent(generated.transform, false);
                var pt = lightGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = new Color(0.76f, 0.96f, 0.92f);
                pt.range = 18f;
                pt.shadows = LightShadows.None;
                pt.renderMode = LightRenderMode.ForcePixel;
                pt.intensity = 0f;
                pt.enabled = false;
                nightGlowLights[i] = pt;
            }

            blocks = new DemoBlocks(generated.transform, palette);
            Populate(false);

            var player = new GameObject("Feet");
            player.transform.SetParent(generated.transform, false);
            player.layer = 2; // Ignore Raycast: 自分の身体を照準に含めない。
            walker = player.AddComponent<LocalSandboxWalker>();
            walker.Initialize(displayOrigin);
            CreateTargetOutline();
            RefreshTargetOutline();

            dayNight.Reset();
            ApplyDayNightEnvironment(forceImmediate: true);

            string ver = string.IsNullOrEmpty(Application.version) ? "2400.3.0" : Application.version;
            AddChatLine(DemoText.WelcomeMessage(currentLang, ver));
        }

        private void InitSyncClient()
        {
            if (syncClient != null) return;
            syncClient = new SandboxSyncClient();
            syncClient.Connected += OnSyncConnected;
            syncClient.SnapshotReceived += OnSnapshotReceived;
            syncClient.BlockDeltaReceived += OnBlockDeltaReceived;
            syncClient.ChatReceived += OnChatReceived;
            syncClient.StreamUpdatedReceived += OnStreamUpdatedReceived;
            syncClient.PairResultReceived += OnPairResultReceived;
            syncClient.PlayerPoseReceived += OnPlayerPoseReceived;
            syncClient.PasteReceived += OnPasteReceived;
            syncClient.Start();
        }

        private void LoadBundledFont()
        {
            if (hudFont != null)
            {
                loadedFont = hudFont;
                return;
            }
            loadedFont = Resources.Load<Font>("Fonts/NotoSansJP-Subset");
            if (loadedFont == null)
            {
                loadedFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Noto Sans Mono CJK JP", "Noto Sans CJK JP", "Yu Gothic", "Hiragino Sans", "Arial" },
                    18);
            }
        }

        private void SetLanguage(DemoLanguage lang)
        {
            if (currentLang == lang) return;
            currentLang = lang;
#if UNITY_WEBGL && !UNITY_EDITOR
            SandboxWsSaveLanguage(DemoText.LanguageCode(currentLang));
#endif
            RefreshPlotLabels();
        }

        private void RefreshPlotLabels()
        {
            for (int i = 0; i < DemoCoordinates.PlotCount; i++)
            {
                string labelText = DemoText.PlotBillboardLabel(currentLang, i, DemoCoordinates.PlotOrigin(i));
                if (plotLabelMains[i] != null) plotLabelMains[i].text = labelText;
                if (plotLabelShadows[i] != null) plotLabelShadows[i].text = labelText;
            }
        }

        private void CreatePlotLabel(int index, Vector3Int origin, Color color)
        {
            string labelText = DemoText.PlotBillboardLabel(currentLang, index, origin);

            var labelGo = new GameObject($"PlotLabel_{index}");
            labelGo.transform.SetParent(generated.transform, false);
            labelGo.transform.position = DemoCoordinates.McToUnityPos(new Vector3(origin.x + 0.5f, 100f, origin.z + 0.5f));
            labelGo.transform.rotation = Quaternion.identity;
            var textMesh = labelGo.AddComponent<TextMesh>();
            textMesh.text = labelText;
            textMesh.fontSize = 72;
            textMesh.characterSize = 0.22f;
            textMesh.anchor = TextAnchor.MiddleCenter;
            textMesh.alignment = TextAlignment.Center;
            textMesh.color = color;
            plotLabelMains[index] = textMesh;
            var mainRenderer = labelGo.GetComponent<MeshRenderer>();
            if (loadedFont != null)
            {
                textMesh.font = loadedFont;
                if (mainRenderer != null && loadedFont.material != null)
                {
                    mainRenderer.sharedMaterial = loadedFont.material;
                }
            }
            if (mainRenderer != null)
            {
                mainRenderer.sortingOrder = 1;
                mainRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mainRenderer.receiveShadows = false;
            }

            var shadowGo = new GameObject("Shadow");
            shadowGo.transform.SetParent(labelGo.transform, false);
            shadowGo.transform.localPosition = new Vector3(0.08f, -0.08f, 0.02f);
            var shadowMesh = shadowGo.AddComponent<TextMesh>();
            shadowMesh.text = labelText;
            shadowMesh.fontSize = 72;
            shadowMesh.characterSize = 0.22f;
            shadowMesh.anchor = TextAnchor.MiddleCenter;
            shadowMesh.alignment = TextAlignment.Center;
            shadowMesh.color = new Color(0f, 0f, 0f, 0.88f);
            plotLabelShadows[index] = shadowMesh;
            var shadowRenderer = shadowGo.GetComponent<MeshRenderer>();
            if (loadedFont != null)
            {
                shadowMesh.font = loadedFont;
                if (shadowRenderer != null && loadedFont.material != null)
                {
                    shadowRenderer.sharedMaterial = loadedFont.material;
                }
            }
            if (shadowRenderer != null)
            {
                shadowRenderer.sortingOrder = 0;
                shadowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                shadowRenderer.receiveShadows = false;
            }
        }

        private static void ConfigureQualityAndRenderSettings()
        {
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowDistance = 200f;
            QualitySettings.pixelLightCount = Mathf.Max(QualitySettings.pixelLightCount, NightGlowLightCount);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = LinearFogStartDistance;
            RenderSettings.fogEndDistance = LinearFogEndDistance;
        }

        private GameObject CreateCelestialDisc(string name, float size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(generated.transform, false);
            go.transform.localScale = new Vector3(size, size, 1f);
            go.layer = 2;
            var col = go.GetComponent<Collider>();
            if (col != null) DemoPalette.Release(col);
            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return go;
        }

        internal void SetTimeOfDay(float tick, bool? isRunning = null)
        {
            dayNight.SetTick(tick);
            if (isRunning.HasValue)
            {
                dayNight.IsRunning = isRunning.Value;
                dayNight.ForceShadowSync = true;
            }
            ApplyDayNightEnvironment(forceImmediate: true);
        }

        private void ApplyDayNightEnvironment(bool forceImmediate)
        {
            DemoSkySample sample = DemoDayNight.SampleSky(dayNight.Tick);

            if (View != null)
            {
                View.backgroundColor = sample.SkyColor;
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = sample.SkyColor;
            RenderSettings.fogStartDistance = LinearFogStartDistance;
            RenderSettings.fogEndDistance = LinearFogEndDistance;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = sample.AmbientSkyColor;
            RenderSettings.ambientEquatorColor = sample.AmbientEquatorColor;
            RenderSettings.ambientGroundColor = sample.AmbientGroundColor;
            RenderSettings.reflectionIntensity = sample.ReflectionIntensity;

            if (celestialLight != null)
            {
                celestialLight.color = sample.LightColor;
                celestialLight.intensity = sample.LightIntensity;
                celestialLight.shadowStrength = sample.ShadowStrength;

                float shadowTick = forceImmediate ? DemoDayNight.WrapTick(dayNight.Tick) : dayNight.QuantizeShadowTick();
                if (forceImmediate || dayNight.ForceShadowSync || Mathf.Abs(shadowTick - dayNight.LastShadowTick) >= 0.5f)
                {
                    DemoSkySample shadowSample = DemoDayNight.SampleSky(shadowTick);
                    celestialLight.transform.rotation = DemoDayNight.DirectionalLightRotation(in shadowSample);
                    dayNight.LastShadowTick = shadowTick;
                    dayNight.ForceShadowSync = false;
                }
            }

            if (View != null)
            {
                Vector3 eyePos = View.transform.position;
                if (sunDiscObject != null)
                {
                    bool showSun = sample.McSunDir.y > -0.18f;
                    if (sunDiscObject.activeSelf != showSun) sunDiscObject.SetActive(showSun);
                    if (showSun)
                    {
                        sunDiscObject.transform.position = eyePos + sample.UnitySunDir * CelestialSkyDistance;
                        sunDiscObject.transform.rotation = Quaternion.LookRotation(
                            sample.UnitySunDir,
                            DemoDayNight.SafeUp(sample.UnitySunDir, sample.UnityOrbitPoleUp));
                    }
                }
                if (moonDiscObject != null)
                {
                    bool showMoon = sample.McMoonDir.y > -0.18f;
                    if (moonDiscObject.activeSelf != showMoon) moonDiscObject.SetActive(showMoon);
                    if (showMoon)
                    {
                        moonDiscObject.transform.position = eyePos + sample.UnityMoonDir * CelestialSkyDistance;
                        moonDiscObject.transform.rotation = Quaternion.LookRotation(
                            sample.UnityMoonDir,
                            DemoDayNight.SafeUp(sample.UnityMoonDir, sample.UnityOrbitPoleUp));
                    }
                }
            }

            if (palette != null && (forceImmediate || Mathf.Abs(sample.NightFactor - dayNight.LastAppliedNightFactor) > 0.005f))
            {
                dayNight.LastAppliedNightFactor = sample.NightFactor;
                palette.UpdateNightGlow(sample.LanternEmissionScale);
            }

            bool emitPointLights = sample.NightFactor > 0.04f && blocks != null && View != null;
            if (emitPointLights)
            {
                blocks.CollectNearbySeaLanternAnchors(View.transform.position, NightGlowRadius, luminousAnchors, NightGlowLightCount);
            }
            else
            {
                luminousAnchors.Clear();
            }

            for (int i = 0; i < NightGlowLightCount; i++)
            {
                var pt = nightGlowLights[i];
                if (pt == null) continue;
                if (emitPointLights && i < luminousAnchors.Count)
                {
                    pt.transform.position = luminousAnchors[i];
                    pt.intensity = sample.PointLightIntensity;
                    if (!pt.enabled) pt.enabled = true;
                }
                else
                {
                    pt.intensity = 0f;
                    if (pt.enabled) pt.enabled = false;
                }
            }
        }

        private void PlaceGalleryCube(Vector3Int minCell, string blockId, bool snowy = false, bool unstable = false)
        {
            blocks.ApplyBox(
                minCell,
                minCell + Vector3Int.one,
                blockId,
                snowy: snowy,
                unstable: unstable,
                trackPlacement: false,
                countAsModified: true);
        }

        internal void Populate(bool alternate)
        {
            PopulateMode(alternate ? 1 : 0);
        }

        internal void PopulateMode(int mode)
        {
            blocks.Clear();
            var origin = new Vector3Int(100, 63, 100); // 配置用。HUDの原点設定とは独立。

            if (mode == 2)
            {
                layoutName = "全38種ブロック見本（基本・透過特殊・レンガ7種・ウール16色）";
                string[] basicIds =
                {
                    "minecraft:grass_block", "minecraft:dirt", "minecraft:stone",
                    "minecraft:gold_block", "minecraft:iron_block", "minecraft:sea_lantern",
                    "minecraft:glass", "minecraft:diamond_block", "minecraft:tnt"
                };
                for (int i = 0; i < basicIds.Length; i++)
                {
                    bool unstable = basicIds[i] == "minecraft:tnt";
                    PlaceGalleryCube(origin + new Vector3Int(-14 + i * 3, 0, -6), basicIds[i], unstable: unstable);
                }
                PlaceGalleryCube(origin + new Vector3Int(13, 0, -6), "minecraft:grass_block", snowy: true);

                string[] translucentAndSpecialIds =
                {
                    "minecraft:tinted_glass",
                    "minecraft:ice", "minecraft:packed_ice", "minecraft:blue_ice",
                    "minecraft:slime_block", "minecraft:honey_block"
                };
                for (int i = 0; i < translucentAndSpecialIds.Length; i++)
                {
                    PlaceGalleryCube(origin + new Vector3Int(-10 + i * 4, 1, -2), translucentAndSpecialIds[i]);
                }

                string[] brickIds =
                {
                    "minecraft:bricks", "minecraft:stone_bricks", "minecraft:deepslate_bricks",
                    "minecraft:mud_bricks", "minecraft:quartz_bricks", "minecraft:prismarine_bricks",
                    "minecraft:end_stone_bricks"
                };
                for (int i = 0; i < brickIds.Length; i++)
                {
                    PlaceGalleryCube(origin + new Vector3Int(-12 + i * 4, 2, 2), brickIds[i]);
                }

                for (int i = 0; i < GalleryDyeColors.Length; i++)
                {
                    string dye = GalleryDyeColors[i];
                    PlaceGalleryCube(origin + new Vector3Int(-15 + i * 2, 3, 6), $"minecraft:{dye}_wool");
                }

                Physics.SyncTransforms();
                return;
            }

            bool alternate = mode == 1;
            layoutName = alternate ? "壁・階段" : "材質比較：列と柱";
            for (int m = 0; m < 6; m++)
            {
                var kind = (DemoMaterial)m;
                var start = origin + new Vector3Int(-36 + m * 12, 0, 0);
                if (!alternate)
                {
                    for (int x = 0; x < 10; x++) blocks.Put(start + new Vector3Int(x, 0, 0), kind);
                    for (int y = 0; y < columnHeight; y++) blocks.Put(start + new Vector3Int(4, y, -4), kind);
                }
                else
                {
                    for (int x = 0; x < 5; x++)
                    for (int y = 0; y < 3; y++) blocks.Put(start + new Vector3Int(x, y, 0), kind);
                    for (int step = 0; step < 4; step++)
                    for (int y = 0; y <= step; y++) blocks.Put(start + new Vector3Int(step, y, -5), kind);
                }
            }
            Physics.SyncTransforms();
        }

        private void OnSyncConnected()
        {
            hasSentPoseSinceConnect = false;
            awaitingInitialSnapshot = true;
            nextPoseSendAt = 0f;
            lastAckedPoseSeq = 0;
        }

        private void OnPlayerPoseReceived(SyncPlayerPosePayload pose)
        {
            if (pose == null) return;
            awaitingInitialSnapshot = false;
            lastAckedPoseSeq = pose.PoseSeq;
            if (walker == null) return;

            walker.ApplyRemotePose(pose.HasPos, pose.Pos, pose.HasRotation, pose.Yaw, pose.Pitch, pose.HasFlying, pose.Flying);
            Physics.SyncTransforms();
            SendCurrentPoseImmediate();
        }

        private void OnSnapshotReceived(SyncSnapshotPayload snap)
        {
            hasOnlineSnapshot = true;
            awaitingInitialSnapshot = false;
            blocks.RebuildInitialTerrain();
            for (int i = 0; i < snap.Regions.Count; i++)
            {
                var r = snap.Regions[i];
                blocks.ApplyBox(r.Min, r.Max, r.BlockId, r.Snowy, r.Unstable, trackPlacement: false, countAsModified: true, deferFlush: true);
            }
            blocks.FlushDirtyChunks();
            Physics.SyncTransforms();
            ApplyActiveStream(snap.ActiveStream);
            layoutName = $"同期ワールド (epoch {snap.WorldEpoch} / seq {snap.Seq})";
            AddChatLine(DemoText.SnapshotReceivedMessage(currentLang, snap.Regions.Count));
        }

        private void OnBlockDeltaReceived(SyncBlockDeltaPayload delta)
        {
            if (delta.Region == null) return;
            var r = delta.Region;
            blocks.ApplyBox(r.Min, r.Max, r.BlockId, r.Snowy, r.Unstable, trackPlacement: true, countAsModified: true, deferFlush: true);
            layoutName = $"同期ワールド (epoch {delta.WorldEpoch} / seq {delta.Seq})";
        }

        private void OnChatReceived(SyncChatPayload chat)
        {
            string tag = string.IsNullOrEmpty(chat.StreamId) ? "chat" : chat.StreamId;
            AddChatLine($"[{tag}] {chat.Message}");
        }

        private void OnStreamUpdatedReceived(SyncActiveStream stream)
        {
            bool changed = stream != null &&
                           (displayOrigin != stream.Origin ||
                            !string.Equals(activeStreamId, stream.StreamId ?? string.Empty, StringComparison.Ordinal));
            ApplyActiveStream(stream);
            if (changed)
            {
                AddChatLine(DemoText.OriginSyncedMessage(currentLang, stream.Origin));
            }
        }

        private void OnPasteReceived(string pastedText)
        {
            string cleaned = (pastedText ?? string.Empty).Replace("\r", string.Empty).Replace("\n", string.Empty).Trim();
            if (string.IsNullOrEmpty(cleaned)) return;

#if UNITY_WEBGL && !UNITY_EDITOR
            string current = SandboxWsGetChatText() ?? string.Empty;
            string next = string.Equals(current, "/mcremote pair ", StringComparison.OrdinalIgnoreCase) &&
                          !cleaned.StartsWith("/", StringComparison.Ordinal)
                ? current + cleaned
                : cleaned;
            if (next.Length > 160) next = next.Substring(0, 160);
            SandboxWsSetChatText(next, 1);
            SandboxWsFocusChat(0, 1);
            if (walker != null) walker.IsTypingChat = true;
            WebGLInput.captureAllKeyboardInput = false;
            lastWebGlCaptureKeyboard = false;
#else
            if (string.Equals(chatInput, "/mcremote pair ", StringComparison.OrdinalIgnoreCase) &&
                !cleaned.StartsWith("/", StringComparison.Ordinal))
            {
                chatInput = chatInput + cleaned;
            }
            else
            {
                chatInput = cleaned;
            }

            if (chatInput.Length > 160) chatInput = chatInput.Substring(0, 160);
            if (walker != null) walker.IsTypingChat = true;
            focusChatRequested = true;
            placeCaretAtEndRequested = true;
#endif
        }

        private void OnPairResultReceived(SyncPairResultPayload res)
        {
            if (res.Approved)
            {
                ApplyActiveStream(res.ActiveStream);
                AddChatLine(DemoText.PairSucceededMessage(currentLang, res.PairCode));
            }
            else
            {
                AddChatLine(DemoText.PairFailedMessage(currentLang, res.Reason, res.RemainingAttempts));
            }
        }

        private void ApplyActiveStream(SyncActiveStream stream)
        {
            if (stream == null)
            {
                activeStreamId = string.Empty;
                return;
            }
            activeStreamId = stream.StreamId ?? string.Empty;
            displayOrigin = stream.Origin;
        }

        private void Line(string name, Color color, float width, Vector3[] points)
        {
            var go = new GameObject(name);
            go.transform.SetParent(generated.transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = palette.Guide;
            line.startColor = line.endColor = color;
            line.startWidth = line.endWidth = width;
            line.positionCount = points.Length;
            line.SetPositions(points);
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void DottedLine(string name, Color color, float width, Vector3 start, Vector3 end, int segments)
        {
            var go = new GameObject(name);
            go.transform.SetParent(generated.transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = palette.GuideDotted;
            line.textureMode = LineTextureMode.RepeatPerSegment;
            line.startColor = line.endColor = color;
            line.startWidth = line.endWidth = width;
            int count = Mathf.Max(2, segments + 1);
            var points = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                points[i] = Vector3.Lerp(start, end, (float)i / (count - 1));
            }
            line.positionCount = count;
            line.SetPositions(points);
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void Update()
        {
            dayNight.Step(Time.unscaledDeltaTime);
            blocks?.UpdateHighlight(Time.unscaledDeltaTime);
            syncClient?.Tick(Time.unscaledTime);
            if (blocks != null && blocks.FlushDirtyChunks())
            {
                Physics.SyncTransforms();
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            string submitted;
            while (!string.IsNullOrEmpty(submitted = SandboxWsPopSubmittedChat()))
            {
                SendOrHandleChatText(submitted);
            }

            bool webChatFocused = SandboxWsIsChatFocused() != 0;
            bool wantCaptureAll = !webChatFocused;
            if (wantCaptureAll != lastWebGlCaptureKeyboard)
            {
                WebGLInput.captureAllKeyboardInput = wantCaptureAll;
                lastWebGlCaptureKeyboard = wantCaptureAll;
            }
            if (walker != null)
            {
                walker.IsTypingChat = webChatFocused;
            }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
            if (walker != null)
            {
                if (Input.touchCount > 0)
                {
                    lastTouchSeenAt = Time.unscaledTime;
                }
                bool touchActiveOrRecent = Input.touchCount > 0 || (Time.unscaledTime - lastTouchSeenAt) < PostTouchMouseSuppressSec;

                if (!touchActiveOrRecent && Input.GetMouseButtonDown(0))
                {
                    Vector2 guiPos = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
                    bool overUi = IsPointOverUi(guiPos);
#if UNITY_WEBGL && !UNITY_EDITOR
                    if ((webChatFocused || walker.IsTypingChat) && !chatPanelRect.Contains(guiPos))
                    {
                        SandboxWsBlurChat();
                        walker.IsTypingChat = false;
                        if (lastWebGlCaptureKeyboard != true)
                        {
                            WebGLInput.captureAllKeyboardInput = true;
                            lastWebGlCaptureKeyboard = true;
                        }
                    }
#else
                    if (walker.IsTypingChat && !chatPanelRect.Contains(guiPos))
                    {
                        walker.IsTypingChat = false;
                        unfocusChatRequested = true;
                    }
#endif
                    if (!overUi && !touchControlsEnabled)
                    {
                        walker.LockCursor();
                    }
                }

                ProcessTouchAndVirtualControls(touchActiveOrRecent);

                if (!walker.IsTypingChat)
                {
#if !(UNITY_WEBGL && !UNITY_EDITOR)
                    bool slashDown = Input.GetKeyDown(KeyCode.Slash) ||
                                     Input.GetKeyDown(KeyCode.KeypadDivide) ||
                                     Input.inputString.IndexOf('/') >= 0;
                    if (slashDown)
                    {
                        chatInput = string.IsNullOrEmpty(chatInput) ? "/" : chatInput;
                        suppressActivationChar = '/';
                        suppressActivationUntil = Time.unscaledTime + 0.08f;
                        walker.IsTypingChat = true;
                        focusChatRequested = true;
                        placeCaretAtEndRequested = true;
                    }
                    else if (Input.GetKeyDown(KeyCode.T) || Input.GetKeyDown(KeyCode.Return))
                    {
                        if (Input.GetKeyDown(KeyCode.T))
                        {
                            suppressActivationChar = 't';
                            suppressActivationUntil = Time.unscaledTime + 0.08f;
                        }
                        walker.IsTypingChat = true;
                        focusChatRequested = true;
                        placeCaretAtEndRequested = true;
                    }
                    else
                    {
#endif
                        if (Input.GetKeyDown(KeyCode.Q))
                        {
                            if (Time.unscaledTime - lastQDownTime <= DoubleTapThreshold)
                            {
                                hudTargetMode = !hudTargetMode;
                                lastQDownTime = -10f;
                            }
                            else
                            {
                                lastQDownTime = Time.unscaledTime;
                            }
                        }

                        if (Input.GetKeyDown(KeyCode.Alpha1) && !hasOnlineSnapshot) PopulateMode(0);
                        if (Input.GetKeyDown(KeyCode.Alpha2) && !hasOnlineSnapshot) PopulateMode(1);
                        if (Input.GetKeyDown(KeyCode.Alpha3) && !hasOnlineSnapshot) PopulateMode(2);
#if !(UNITY_WEBGL && !UNITY_EDITOR)
                    }
#endif
                }
            }
#endif
        }

        private void CreateTargetOutline()
        {
            targetOutlineRoot = new GameObject("Target block outline");
            targetOutlineRoot.transform.SetParent(generated.transform, false);
            targetOutlineRoot.layer = 2; // Ignore Raycast
            var outlineColor = new Color(0.02f, 0.03f, 0.05f, 0.80f);

            for (int i = 0; i < targetOutlineLines.Length; i++)
            {
                var lineGo = new GameObject("Edge_" + i);
                lineGo.transform.SetParent(targetOutlineRoot.transform, false);
                lineGo.layer = 2;
                var lr = lineGo.AddComponent<LineRenderer>();
                lr.sharedMaterial = palette.Guide;
                lr.useWorldSpace = true;
                lr.loop = i < 2;
                lr.positionCount = i < 2 ? 4 : 2;
                lr.startColor = lr.endColor = outlineColor;
                lr.startWidth = lr.endWidth = 0.01f;
                lr.numCornerVertices = 2;
                lr.numCapVertices = 2;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                targetOutlineLines[i] = lr;
            }

            targetOutlineRoot.SetActive(false);
        }

        internal void RefreshTargetOutline()
        {
            if (walker == null || View == null || targetOutlineRoot == null) return;

            var physicsScene = gameObject.scene.GetPhysicsScene();
            var ray = View.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (!physicsScene.Raycast(ray.origin, ray.direction, out var hit, MaxTargetDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                currentTargetCell = null;
                if (targetOutlineRoot.activeSelf) targetOutlineRoot.SetActive(false);
                return;
            }

            Vector3Int cell = DemoCoordinates.HitCell(hit);
            currentTargetCell = cell;

            float dist = Vector3.Distance(View.transform.position, DemoCoordinates.Center(cell));
            float width = Mathf.Clamp(dist * 0.0024f, 0.003f, 0.042f);
            float pad = Mathf.Max(0.004f, width * 0.55f);

            bool isGrassBlock = hit.collider != null &&
                string.Equals(hit.collider.gameObject.name, "minecraft:grass_block", StringComparison.Ordinal);
            bool restsOnGrass = !isGrassBlock &&
                physicsScene.Raycast(DemoCoordinates.Center(cell), Vector3.down, out var belowHit, 0.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                belowHit.collider != null &&
                string.Equals(belowHit.collider.gameObject.name, "minecraft:grass_block", StringComparison.Ordinal);

            float minX = cell.x - pad;
            float maxX = cell.x + 1f + pad;
            float minZ = -(cell.z + 1f) - pad;
            float maxZ = -cell.z + pad;
            float minY = restsOnGrass ? (cell.y + 0.01f + pad * 0.5f) : (cell.y - pad);
            float maxY = isGrassBlock ? (cell.y + 1.01f + pad) : (cell.y + 1f + pad);

            for (int i = 0; i < targetOutlineLines.Length; i++)
            {
                targetOutlineLines[i].startWidth = targetOutlineLines[i].endWidth = width;
            }

            outlineLoopPoints[0] = new Vector3(minX, maxY, minZ);
            outlineLoopPoints[1] = new Vector3(maxX, maxY, minZ);
            outlineLoopPoints[2] = new Vector3(maxX, maxY, maxZ);
            outlineLoopPoints[3] = new Vector3(minX, maxY, maxZ);
            targetOutlineLines[0].SetPositions(outlineLoopPoints);

            outlineLoopPoints[0] = new Vector3(minX, minY, minZ);
            outlineLoopPoints[1] = new Vector3(maxX, minY, minZ);
            outlineLoopPoints[2] = new Vector3(maxX, minY, maxZ);
            outlineLoopPoints[3] = new Vector3(minX, minY, maxZ);
            targetOutlineLines[1].SetPositions(outlineLoopPoints);

            SetOutlineVerticalEdge(2, minX, minY, maxY, minZ);
            SetOutlineVerticalEdge(3, maxX, minY, maxY, minZ);
            SetOutlineVerticalEdge(4, maxX, minY, maxY, maxZ);
            SetOutlineVerticalEdge(5, minX, minY, maxY, maxZ);

            if (!targetOutlineRoot.activeSelf) targetOutlineRoot.SetActive(true);
        }

        private void SetOutlineVerticalEdge(int lineIndex, float x, float minY, float maxY, float z)
        {
            outlineEdgePoints[0] = new Vector3(x, minY, z);
            outlineEdgePoints[1] = new Vector3(x, maxY, z);
            targetOutlineLines[lineIndex].SetPositions(outlineEdgePoints);
        }

        private void LateUpdate()
        {
            if (walker == null) return;
            RefreshTargetOutline();
            ApplyDayNightEnvironment(forceImmediate: false);
            if (syncClient == null || !syncClient.IsConnected || awaitingInitialSnapshot) return;
            if (Time.unscaledTime < nextPoseSendAt) return;

            walker.GetMinecraftPose(out Vector3 pos, out float mcYaw, out float mcPitch);
            bool isFlying = walker.IsFlying;
            if (!hasSentPoseSinceConnect ||
                (pos - lastSentPos).sqrMagnitude > 0.000001f ||
                Mathf.Abs(Mathf.DeltaAngle(mcYaw, lastSentMcYaw)) > 0.01f ||
                Mathf.Abs(mcPitch - lastSentMcPitch) > 0.01f ||
                isFlying != lastSentFlying)
            {
                SendPose(pos, mcYaw, mcPitch, isFlying);
            }
        }

        private void SendCurrentPoseImmediate()
        {
            if (walker == null || syncClient == null || !syncClient.IsConnected) return;
            walker.GetMinecraftPose(out Vector3 pos, out float mcYaw, out float mcPitch);
            SendPose(pos, mcYaw, mcPitch, walker.IsFlying);
        }

        private void SendPose(Vector3 pos, float mcYaw, float mcPitch, bool flying)
        {
            if (syncClient != null && syncClient.SendPlayerPose(pos, mcYaw, mcPitch, lastAckedPoseSeq, flying))
            {
                lastSentPos = pos;
                lastSentMcYaw = mcYaw;
                lastSentMcPitch = mcPitch;
                lastSentFlying = flying;
                hasSentPoseSinceConnect = true;
                nextPoseSendAt = Time.unscaledTime + 0.05f;
            }
        }

        internal void SetTouchControlsEnabled(bool enabled)
        {
            touchControlsEnabled = enabled;
            ResetTouchPointers();
            if (enabled)
            {
                walker?.UnlockCursor();
                BlurAndHideChatIfNeeded();
                hudExpanded = false;
            }
            else
            {
                hudExpanded = true;
            }
        }

        private void BlurAndHideChatIfNeeded()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            SandboxWsBlurChat();
            SandboxWsSyncChatInputLayout(0f, 0f, 0f, 0f, string.Empty, 0);
            if (walker != null) walker.IsTypingChat = false;
            if (lastWebGlCaptureKeyboard != true)
            {
                WebGLInput.captureAllKeyboardInput = true;
                lastWebGlCaptureKeyboard = true;
            }
#else
            if (walker != null) walker.IsTypingChat = false;
            unfocusChatRequested = true;
#endif
        }

        private void CollapsePanelsForTouchIfActive()
        {
            if (!touchControlsEnabled) return;
            ResetTouchPointers();
            BlurAndHideChatIfNeeded();
            hudExpanded = false;
        }

        private void ResetTouchPointers()
        {
            dpadPointerId = NoPointerId;
            jumpPointerId = NoPointerId;
            descendPointerId = NoPointerId;
            lookPointerId = NoPointerId;
            virtualRight = 0f;
            virtualForward = 0f;
            virtualJumpHeld = false;
            virtualDescendHeld = false;
            walker?.ClearVirtualInput();
        }

        private void ReleasePointerById(int pointerId)
        {
            if (pointerId == dpadPointerId)
            {
                dpadPointerId = NoPointerId;
                virtualRight = 0f;
                virtualForward = 0f;
            }
            if (pointerId == jumpPointerId)
            {
                jumpPointerId = NoPointerId;
                virtualJumpHeld = false;
            }
            if (pointerId == descendPointerId)
            {
                descendPointerId = NoPointerId;
                virtualDescendHeld = false;
            }
            if (pointerId == lookPointerId)
            {
                lookPointerId = NoPointerId;
            }
        }

        internal void ComputeTouchControlRects(
            float screenW,
            float screenH,
            float touchFlyBtnWidth,
            out Rect dpadOuter,
            out Rect dpadUp,
            out Rect dpadLeft,
            out Rect dpadCenter,
            out Rect dpadRight,
            out Rect dpadDown,
            out Rect jumpBtn,
            out Rect flyBtn,
            out Rect descendBtn,
            out Rect actionsHit)
        {
            bool compactTouch = screenW < 700f || screenH < 500f;
            float cell = compactTouch ? 50f : 58f;
            float gap = compactTouch ? 4f : 5f;
            float sideInset = Mathf.Clamp(Mathf.Round(screenW * 0.055f), 18f, 68f);
            float bottomInset = Mathf.Clamp(Mathf.Round(screenH * 0.065f), 20f, 64f);
            float dpadSize = cell * 3f + gap * 2f;

            dpadOuter = new Rect(sideInset, screenH - bottomInset - dpadSize, dpadSize, dpadSize);
            dpadUp = new Rect(dpadOuter.x + cell + gap, dpadOuter.y, cell, cell);
            dpadLeft = new Rect(dpadOuter.x, dpadOuter.y + cell + gap, cell, cell);
            dpadCenter = new Rect(dpadOuter.x + cell + gap, dpadOuter.y + cell + gap, cell, cell);
            dpadRight = new Rect(dpadOuter.x + (cell + gap) * 2f, dpadOuter.y + cell + gap, cell, cell);
            dpadDown = new Rect(dpadOuter.x + cell + gap, dpadOuter.y + (cell + gap) * 2f, cell, cell);

            float actGap = compactTouch ? 6f : 8f;
            float flyH = compactTouch ? 44f : 48f;
            float flyW = Mathf.Max(compactTouch ? 64f : 74f, touchFlyBtnWidth);
            float actCenterX = screenW - sideInset - Mathf.Max(cell, flyW) * 0.5f;

            descendBtn = new Rect(Mathf.Round(actCenterX - cell * 0.5f), screenH - bottomInset - cell, cell, cell);
            flyBtn = new Rect(Mathf.Round(actCenterX - flyW * 0.5f), descendBtn.y - actGap - flyH, flyW, flyH);
            jumpBtn = new Rect(Mathf.Round(actCenterX - cell * 0.5f), flyBtn.y - actGap - cell, cell, cell);

            float hitMinX = Mathf.Min(jumpBtn.xMin, flyBtn.xMin, descendBtn.xMin) - 4f;
            float hitMaxX = Mathf.Max(jumpBtn.xMax, flyBtn.xMax, descendBtn.xMax) + 4f;
            float hitMinY = jumpBtn.yMin - 4f;
            float hitMaxY = descendBtn.yMax + 4f;
            actionsHit = Rect.MinMaxRect(hitMinX, hitMinY, hitMaxX, hitMaxY);
        }

        private void ApplyDpadGuiPoint(Vector2 guiPos, Rect dpadOuter)
        {
            float halfW = Mathf.Max(1f, dpadOuter.width * 0.5f);
            float halfH = Mathf.Max(1f, dpadOuter.height * 0.5f);
            float dx = (guiPos.x - dpadOuter.center.x) / halfW;
            float dy = (guiPos.y - dpadOuter.center.y) / halfH;
            const float deadzone = 0.22f;
            virtualRight = dx > deadzone ? 1f : (dx < -deadzone ? -1f : 0f);
            virtualForward = dy < -deadzone ? 1f : (dy > deadzone ? -1f : 0f);
        }

#if ENABLE_LEGACY_INPUT_MANAGER
        private void ProcessTouchAndVirtualControls(bool touchActiveOrRecent)
        {
            ComputeTouchControlRects(
                Screen.width, Screen.height, cachedTouchFlyBtnWidth,
                out Rect dpadOuter, out _, out _, out _, out _, out _,
                out Rect jumpBtn, out Rect flyBtn, out Rect descendBtn, out _);

            bool jumpJustPressedThisFrame = false;
            bool showPads = ShowVirtualTouchPads;

            if (Input.touchCount > 0)
            {
                activeTouchIds.Clear();
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch t = Input.GetTouch(i);
                    int id = t.fingerId;
                    Vector2 guiPos = new Vector2(t.position.x, Screen.height - t.position.y);

                    if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                    {
                        ReleasePointerById(id);
                        continue;
                    }

                    activeTouchIds.Add(id);
                    if (t.phase == TouchPhase.Began)
                    {
                        if (walker.IsTypingChat && !chatPanelRect.Contains(guiPos))
                        {
                            BlurAndHideChatIfNeeded();
                        }
                        if (showPads)
                        {
                            if (dpadOuter.Contains(guiPos) && dpadPointerId == NoPointerId)
                            {
                                dpadPointerId = id;
                                ApplyDpadGuiPoint(guiPos, dpadOuter);
                            }
                            else if (jumpBtn.Contains(guiPos) && jumpPointerId == NoPointerId)
                            {
                                jumpPointerId = id;
                                virtualJumpHeld = true;
                                jumpJustPressedThisFrame = true;
                            }
                            else if (flyBtn.Contains(guiPos))
                            {
                                walker.ToggleFlying();
                            }
                            else if (descendBtn.Contains(guiPos) && descendPointerId == NoPointerId)
                            {
                                descendPointerId = id;
                                virtualDescendHeld = true;
                            }
                            else if (!IsPointOverUi(guiPos) && lookPointerId == NoPointerId)
                            {
                                lookPointerId = id;
                                lookLastGuiPos = guiPos;
                            }
                        }
                        else if (!IsPointOverUi(guiPos) && lookPointerId == NoPointerId)
                        {
                            lookPointerId = id;
                            lookLastGuiPos = guiPos;
                        }
                    }
                    else if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
                    {
                        if (id == dpadPointerId)
                        {
                            ApplyDpadGuiPoint(guiPos, dpadOuter);
                        }
                        else if (id == lookPointerId)
                        {
                            Vector2 delta = guiPos - lookLastGuiPos;
                            lookLastGuiPos = guiPos;
                            if (delta.sqrMagnitude > 0.0001f)
                            {
                                walker.ApplyLookDeltaDegrees(
                                    delta.x * TouchLookSensitivityDegPerPx,
                                    delta.y * TouchLookSensitivityDegPerPx);
                            }
                        }
                    }
                }

                // Sweep any finger IDs missing from Input.touches so lost touchcancel events never stick.
                if (dpadPointerId >= 0 && !activeTouchIds.Contains(dpadPointerId)) ReleasePointerById(dpadPointerId);
                if (jumpPointerId >= 0 && !activeTouchIds.Contains(jumpPointerId)) ReleasePointerById(jumpPointerId);
                if (descendPointerId >= 0 && !activeTouchIds.Contains(descendPointerId)) ReleasePointerById(descendPointerId);
                if (lookPointerId >= 0 && !activeTouchIds.Contains(lookPointerId)) ReleasePointerById(lookPointerId);
            }
            else
            {
                if (dpadPointerId >= 0) ReleasePointerById(dpadPointerId);
                if (jumpPointerId >= 0) ReleasePointerById(jumpPointerId);
                if (descendPointerId >= 0) ReleasePointerById(descendPointerId);
                if (lookPointerId >= 0) ReleasePointerById(lookPointerId);

                if (!touchActiveOrRecent && touchControlsEnabled && Cursor.lockState != CursorLockMode.Locked)
                {
                    Vector2 mouseGui = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
                    if (Input.GetMouseButtonDown(0))
                    {
                        if (showPads)
                        {
                            if (dpadOuter.Contains(mouseGui) && dpadPointerId == NoPointerId)
                            {
                                dpadPointerId = MousePointerId;
                                ApplyDpadGuiPoint(mouseGui, dpadOuter);
                            }
                            else if (jumpBtn.Contains(mouseGui) && jumpPointerId == NoPointerId)
                            {
                                jumpPointerId = MousePointerId;
                                virtualJumpHeld = true;
                                jumpJustPressedThisFrame = true;
                            }
                            else if (flyBtn.Contains(mouseGui))
                            {
                                walker.ToggleFlying();
                            }
                            else if (descendBtn.Contains(mouseGui) && descendPointerId == NoPointerId)
                            {
                                descendPointerId = MousePointerId;
                                virtualDescendHeld = true;
                            }
                            else if (!IsPointOverUi(mouseGui) && lookPointerId == NoPointerId)
                            {
                                lookPointerId = MousePointerId;
                                lookLastGuiPos = mouseGui;
                            }
                        }
                        else if (!IsPointOverUi(mouseGui) && lookPointerId == NoPointerId)
                        {
                            lookPointerId = MousePointerId;
                            lookLastGuiPos = mouseGui;
                        }
                    }
                    else if (Input.GetMouseButton(0))
                    {
                        if (dpadPointerId == MousePointerId)
                        {
                            ApplyDpadGuiPoint(mouseGui, dpadOuter);
                        }
                        else if (lookPointerId == MousePointerId)
                        {
                            Vector2 delta = mouseGui - lookLastGuiPos;
                            lookLastGuiPos = mouseGui;
                            if (delta.sqrMagnitude > 0.0001f)
                            {
                                walker.ApplyLookDeltaDegrees(
                                    delta.x * TouchLookSensitivityDegPerPx,
                                    delta.y * TouchLookSensitivityDegPerPx);
                            }
                        }
                    }

                    if (Input.GetMouseButtonUp(0))
                    {
                        ReleasePointerById(MousePointerId);
                    }
                }
                else
                {
                    ReleasePointerById(MousePointerId);
                }
            }

            walker.SetVirtualInput(virtualRight, virtualForward, virtualJumpHeld, jumpJustPressedThisFrame, virtualDescendHeld);
        }
#endif

        private bool IsPointOverUi(Vector2 guiPoint)
        {
            for (int i = 0; i < uiHitRects.Count; i++)
            {
                if (uiHitRects[i].Contains(guiPoint)) return true;
            }
            return false;
        }

        private void AddChatLine(string line)
        {
            chatLog.Add(line);
            while (chatLog.Count > MaxChatLogLines) chatLog.RemoveAt(0);
            chatScrollOffsetPx = 0f;
        }

        private void SendOrHandleChatText(string rawText)
        {
            string text = (rawText ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(text)) return;

            if (syncClient != null && syncClient.IsConnected)
            {
                syncClient.SendChat(text);
            }
            else
            {
                AddChatLine(DemoText.LocalChatPrefix(currentLang) + text);
                if (text.StartsWith("/mcremote pair", StringComparison.OrdinalIgnoreCase))
                {
                    AddChatLine(DemoText.PairOfflineHint(currentLang));
                }
            }
        }

#if !(UNITY_WEBGL && !UNITY_EDITOR)
        private void SubmitChatOrPair()
        {
            string raw = chatInput;
            chatInput = string.Empty;
            walker.IsTypingChat = true;
            focusChatRequested = true;
            placeCaretAtEndRequested = true;
            suppressActivationChar = '\0';
            SendOrHandleChatText(raw);
        }
#endif

        private void EnsureStyles()
        {
            bool compact = Screen.width <= 840;
            bool compactTouch = Screen.width < 700 || Screen.height < 500;
            if (textStyle != null && activeToggleButtonStyle != null && touchPadIdleStyle != null &&
                compact == lastCompactStyle && compactTouch == lastCompactTouchStyle) return;
            lastCompactStyle = compact;
            lastCompactTouchStyle = compactTouch;
            if (loadedFont == null) LoadBundledFont();
            int fontSize = compact ? 14 : 16;

            textStyle = new GUIStyle(GUI.skin.label) { font = loadedFont, fontSize = fontSize, wordWrap = true, richText = true };
            textStyle.normal.textColor = Color.white;

            coordTextStyle = new GUIStyle(GUI.skin.label)
            {
                font = loadedFont,
                fontSize = compact ? 16 : 20,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                richText = true,
                margin = new RectOffset(2, 2, 1, 1),
                padding = new RectOffset(1, 1, 1, 1)
            };
            coordTextStyle.normal.textColor = Color.white;

            coordShadowStyle = new GUIStyle(coordTextStyle) { richText = false };
            coordShadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.72f);

            smallTextStyle = new GUIStyle(GUI.skin.label)
            {
                font = loadedFont,
                fontSize = compact ? 11 : 12,
                wordWrap = true,
                richText = true,
                margin = new RectOffset(2, 2, 1, 1),
                padding = new RectOffset(1, 1, 0, 0)
            };
            smallTextStyle.normal.textColor = new Color(.92f, .96f, 1f);

            chatTitleStyle = new GUIStyle(GUI.skin.label)
            {
                font = loadedFont,
                fontSize = compact ? 11 : 12,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                richText = false,
                margin = new RectOffset(0, 0, 0, 0),
                padding = new RectOffset(1, 1, 0, 0)
            };
            chatTitleStyle.normal.textColor = new Color(.96f, .98f, 1f);

            chatLogStyle = new GUIStyle(GUI.skin.label)
            {
                font = loadedFont,
                fontSize = compact ? 11 : 12,
                wordWrap = true,
                richText = false,
                margin = new RectOffset(0, 0, 0, 0),
                padding = new RectOffset(1, 1, 1, 1)
            };
            chatLogStyle.normal.textColor = new Color(.92f, .96f, 1f);

            buttonStyle = new GUIStyle(GUI.skin.button)
            {
                font = loadedFont,
                fontSize = compact ? 11 : 12,
                margin = new RectOffset(2, 2, 2, 2),
                padding = new RectOffset(4, 4, 2, 2)
            };
            plotButtonStyle = new GUIStyle(buttonStyle)
            {
                fontSize = compact ? 10 : 11,
                wordWrap = false,
                margin = new RectOffset(1, 1, 1, 1),
                padding = new RectOffset(2, 2, 2, 2)
            };
            inputStyle = new GUIStyle(GUI.skin.textField) { font = loadedFont, fontSize = compact ? 12 : 13 };

            if (darkBoxStyle == null)
            {
                darkBoxBgTexture = MakeSolidTexture(new Color(.08f, .1f, .14f, .55f));
                darkBoxStyle = new GUIStyle(GUI.skin.box);
                darkBoxStyle.normal.background = darkBoxBgTexture;
            }

            if (globeIconTexture == null)
            {
                globeIconTexture = CreateGlobeIconTexture(24);
            }
            if (sunIconTexture == null) sunIconTexture = CreateSunIconTexture(16);
            if (moonIconTexture == null) moonIconTexture = CreateMoonIconTexture(16);
            if (pauseIconTexture == null) pauseIconTexture = CreatePauseIconTexture(16);
            if (playIconTexture == null) playIconTexture = CreatePlayIconTexture(16);

            timeReadoutStyle = new GUIStyle(smallTextStyle)
            {
                alignment = TextAnchor.MiddleLeft,
                imagePosition = ImagePosition.ImageLeft,
                wordWrap = false,
                richText = false
            };
            timeReadoutStyle.normal.textColor = new Color(.95f, .97f, 1f);

            iconButtonStyle = new GUIStyle(buttonStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(2, 2, 2, 2)
            };

            timeSliderStyle = new GUIStyle(GUI.skin.horizontalSlider)
            {
                margin = new RectOffset(4, 4, 6, 4)
            };
            timeSliderThumbStyle = new GUIStyle(GUI.skin.horizontalSliderThumb);

            if (langMenuBgTexture == null)
            {
                langMenuBgTexture = MakeSolidTexture(new Color(.08f, .11f, .16f, .96f));
            }
            if (langItemActiveBgTexture == null)
            {
                langItemActiveBgTexture = MakeSolidTexture(new Color(.19f, .40f, .66f, .95f));
            }
            if (langItemHoverBgTexture == null)
            {
                langItemHoverBgTexture = MakeSolidTexture(new Color(.24f, .31f, .42f, .90f));
            }

            langButtonStyle = new GUIStyle(GUI.skin.button)
            {
                font = loadedFont,
                fontSize = compact ? 11 : 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                imagePosition = ImagePosition.ImageLeft,
                wordWrap = false,
                margin = new RectOffset(0, 0, 0, 0),
                padding = new RectOffset(6, 6, 2, 2)
            };
            langButtonStyle.normal.textColor = new Color(.96f, .98f, 1f);
            langButtonStyle.hover.textColor = Color.white;
            langButtonStyle.active.textColor = Color.white;

            langMenuBoxStyle = new GUIStyle(GUI.skin.box);
            langMenuBoxStyle.normal.background = langMenuBgTexture;
            langMenuBoxStyle.border = new RectOffset(1, 1, 1, 1);

            langItemStyle = new GUIStyle(GUI.skin.label)
            {
                font = loadedFont,
                fontSize = compact ? 11 : 12,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                margin = new RectOffset(0, 0, 0, 0),
                padding = new RectOffset(8, 8, 2, 2)
            };
            langItemStyle.normal.textColor = new Color(.92f, .96f, 1f);
            langItemStyle.hover.background = langItemHoverBgTexture;
            langItemStyle.hover.textColor = Color.white;
            langItemStyle.active.background = langItemActiveBgTexture;
            langItemStyle.active.textColor = Color.white;

            langItemActiveStyle = new GUIStyle(langItemStyle)
            {
                fontStyle = FontStyle.Bold
            };
            langItemActiveStyle.normal.background = langItemActiveBgTexture;
            langItemActiveStyle.normal.textColor = Color.white;

            if (activeToggleBgTexture == null)
            {
                activeToggleBgTexture = MakeSolidTexture(new Color(0.15f, 0.39f, 0.92f, 0.90f));
            }
            if (touchPadIdleBgTexture == null)
            {
                touchPadIdleBgTexture = MakeSolidTexture(new Color(0.06f, 0.09f, 0.16f, 0.56f));
            }
            if (touchPadActiveBgTexture == null)
            {
                touchPadActiveBgTexture = MakeSolidTexture(new Color(0.23f, 0.51f, 0.96f, 0.78f));
            }
            if (touchPadMutedBgTexture == null)
            {
                touchPadMutedBgTexture = MakeSolidTexture(new Color(0.06f, 0.09f, 0.16f, 0.28f));
            }
            if (touchPadCenterBgTexture == null)
            {
                touchPadCenterBgTexture = MakeSolidTexture(new Color(0.06f, 0.09f, 0.16f, 0.36f));
            }

            activeToggleButtonStyle = new GUIStyle(buttonStyle)
            {
                fontStyle = FontStyle.Bold
            };
            activeToggleButtonStyle.normal.background = activeToggleBgTexture;
            activeToggleButtonStyle.hover.background = activeToggleBgTexture;
            activeToggleButtonStyle.active.background = activeToggleBgTexture;
            activeToggleButtonStyle.normal.textColor = Color.white;
            activeToggleButtonStyle.hover.textColor = Color.white;
            activeToggleButtonStyle.active.textColor = Color.white;

            int padFontSize = compactTouch ? 18 : 20;
            int flyFontSize = compactTouch ? 12 : 14;
            touchPadIdleStyle = new GUIStyle(GUI.skin.box)
            {
                font = loadedFont,
                fontSize = padFontSize,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                richText = false
            };
            touchPadIdleStyle.normal.background = touchPadIdleBgTexture;
            touchPadIdleStyle.normal.textColor = new Color(0.97f, 0.98f, 1f, 0.96f);

            touchPadActiveStyle = new GUIStyle(touchPadIdleStyle);
            touchPadActiveStyle.normal.background = touchPadActiveBgTexture;
            touchPadActiveStyle.normal.textColor = Color.white;

            touchPadMutedStyle = new GUIStyle(touchPadIdleStyle);
            touchPadMutedStyle.normal.background = touchPadMutedBgTexture;
            touchPadMutedStyle.normal.textColor = new Color(0.90f, 0.93f, 0.98f, 0.48f);

            touchPadCenterStyle = new GUIStyle(GUI.skin.box);
            touchPadCenterStyle.normal.background = touchPadCenterBgTexture;

            touchFlyIdleStyle = new GUIStyle(touchPadIdleStyle)
            {
                fontSize = flyFontSize
            };
            touchFlyActiveStyle = new GUIStyle(touchPadActiveStyle)
            {
                fontSize = flyFontSize
            };
        }

        private static Texture2D MakeSolidTexture(Color color)
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateGlobeIconTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            float center = (size - 1) * 0.5f;
            float radius = size * 0.40f;
            float stroke = Mathf.Max(1.0f, size * 0.055f);
            float meridianRx = radius * 0.48f;
            float latOffset = radius * 0.48f;

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = y - center;
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);

                    // 淡い水色の海塗り（球面内側）
                    float fillMask = Mathf.Clamp01((radius - r + 0.5f) / 1.0f);
                    float fillAlpha = 0.36f * fillMask;

                    // 外円・緯線・経線の水色ストローク
                    float strokeAlpha = 0f;
                    float dCircle = Mathf.Abs(r - radius);
                    strokeAlpha = Mathf.Max(strokeAlpha, StrokeAlpha(dCircle, stroke));

                    if (r <= radius + stroke * 0.6f)
                    {
                        // 赤道と中央経線
                        strokeAlpha = Mathf.Max(strokeAlpha, StrokeAlpha(Mathf.Abs(dy), stroke * 0.9f));
                        strokeAlpha = Mathf.Max(strokeAlpha, StrokeAlpha(Mathf.Abs(dx), stroke * 0.9f));

                        // 緯線（±latOffset）
                        strokeAlpha = Mathf.Max(strokeAlpha, StrokeAlpha(Mathf.Abs(Mathf.Abs(dy) - latOffset), stroke * 0.8f));

                        // 楕円経線（(dx/meridianRx)^2 + (dy/radius)^2 = 1 の近似距離）
                        float nx = dx / meridianRx;
                        float ny = dy / radius;
                        float eVal = nx * nx + ny * ny;
                        float eGrad = Mathf.Sqrt((2f * nx / meridianRx) * (2f * nx / meridianRx) +
                                                 (2f * ny / radius) * (2f * ny / radius));
                        float dEllipse = eGrad > 0.0001f ? Mathf.Abs(eVal - 1f) / eGrad : stroke * 2f;
                        strokeAlpha = Mathf.Max(strokeAlpha, StrokeAlpha(dEllipse, stroke * 0.85f));
                    }

                    // 円の外側にはみ出さないようにトリミングして水色塗り＋線色を合成
                    float insideMask = Mathf.Clamp01((radius + stroke * 0.8f - r) / 1.0f);
                    float sa = Mathf.Clamp01(strokeAlpha * insideMask);
                    float outA = sa + fillAlpha * (1f - sa);
                    if (outA > 0.0001f)
                    {
                        float outR = (0.38f * sa + 0.12f * fillAlpha * (1f - sa)) / outA;
                        float outG = (0.82f * sa + 0.50f * fillAlpha * (1f - sa)) / outA;
                        float outB = (1.00f * sa + 0.82f * fillAlpha * (1f - sa)) / outA;
                        pixels[y * size + x] = new Color(outR, outG, outB, outA);
                    }
                    else
                    {
                        pixels[y * size + x] = new Color(0f, 0f, 0f, 0f);
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static float StrokeAlpha(float distance, float halfWidth)
        {
            return Mathf.Clamp01(1.0f - (distance - halfWidth * 0.55f) / 0.85f);
        }

        private static Texture2D CreateSunIconTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float c = (size - 1) * 0.5f;
            float rCore = size * 0.24f;
            Color sunCol = new Color(1.00f, 0.85f, 0.30f, 1f);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - c;
                float dy = y - c;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01((rCore + 0.6f - r) / 0.9f);
                for (int i = 0; i < 8; i++)
                {
                    float ang = i * (Mathf.PI * 0.25f);
                    float ux = Mathf.Cos(ang);
                    float uy = Mathf.Sin(ang);
                    float proj = dx * ux + dy * uy;
                    float perp = Mathf.Abs(dx * -uy + dy * ux);
                    if (proj >= rCore + 1.1f && proj <= size * 0.45f)
                    {
                        a = Mathf.Max(a, Mathf.Clamp01(1.05f - perp));
                    }
                }
                pixels[y * size + x] = new Color(sunCol.r, sunCol.g, sunCol.b, a);
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateMoonIconTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float c = (size - 1) * 0.5f;
            float rOuter = size * 0.36f;
            float rCut = size * 0.30f;
            Color moonCol = new Color(0.84f, 0.91f, 1.00f, 1f);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - c;
                float dy = y - c;
                float dOuter = Mathf.Sqrt(dx * dx + dy * dy);
                float dCut = Mathf.Sqrt((dx - size * 0.16f) * (dx - size * 0.16f) + (dy - size * 0.10f) * (dy - size * 0.10f));
                float aOuter = Mathf.Clamp01((rOuter + 0.5f - dOuter) / 0.9f);
                float aCut = Mathf.Clamp01((dCut - (rCut - 0.5f)) / 0.9f);
                pixels[y * size + x] = new Color(moonCol.r, moonCol.g, moonCol.b, aOuter * aCut);
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D CreatePauseIconTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Point;
            var clear = new Color(0f, 0f, 0f, 0f);
            var fg = new Color(0.95f, 0.98f, 1f, 1f);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool inY = y >= 3 && y <= size - 4;
                bool leftBar = x >= 4 && x <= 6;
                bool rightBar = x >= size - 7 && x <= size - 5;
                pixels[y * size + x] = (inY && (leftBar || rightBar)) ? fg : clear;
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D CreatePlayIconTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float c = (size - 1) * 0.5f;
            float left = 4f;
            float right = size - 3.5f;
            float halfH = size * 0.34f;
            Color fg = new Color(0.95f, 0.98f, 1f, 1f);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float t = Mathf.Clamp01((x - left) / Mathf.Max(1f, right - left));
                float maxDist = halfH * (1f - t);
                float dy = Mathf.Abs(y - c);
                float insideX = (x >= left - 0.5f && x <= right + 0.5f) ? 1f : 0f;
                float a = insideX * Mathf.Clamp01((maxDist + 0.45f - dy) / 0.85f);
                pixels[y * size + x] = new Color(fg.r, fg.g, fg.b, a);
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static void ReleaseTexture(ref Texture2D tex)
        {
            if (tex == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(tex);
            else UnityEngine.Object.DestroyImmediate(tex);
            tex = null;
        }

        private float CalcButtonWidth(string label, float minWidth)
        {
            reusableHudContent.text = label;
            float needed = buttonStyle.CalcSize(reusableHudContent).x + 10f;
            return Mathf.Max(minWidth, needed);
        }

        internal void BuildMcRemoteHudLines(out string richLine, out string plainLine)
        {
            string absHex;
            string relHex;
            bool relativeOriginAvailable = !hasOnlineSnapshot || !string.IsNullOrEmpty(activeStreamId);
            Vector3Int? absCell = null;

            if (!hudTargetMode)
            {
                absCell = DemoCoordinates.Cell(walker.transform.position);
                absHex = ColorUtility.ToHtmlStringRGB(Color.HSVToRGB(40f / 360f, 0.40f, 0.90f));
                relHex = ColorUtility.ToHtmlStringRGB(Color.HSVToRGB(320f / 360f, 0.40f, 0.90f));
            }
            else
            {
                absHex = ColorUtility.ToHtmlStringRGB(Color.HSVToRGB(40f / 360f, 0.90f, 0.95f));
                relHex = ColorUtility.ToHtmlStringRGB(Color.HSVToRGB(320f / 360f, 0.48f, 1.00f));
                absCell = currentTargetCell;
            }

            FormatHudCoordinates(absCell, displayOrigin, relativeOriginAvailable, out string absText, out string relText);

            float compassDeg = DemoCoordinates.CompassAzimuthDegrees(walker.transform.forward);
            int dirIdx = Mathf.FloorToInt((compassDeg + 22.5f) / 45f) % 8;
            string dirLabel = DemoText.CompassDir(currentLang, dirIdx);
            string dirHex = ColorUtility.ToHtmlStringRGB(Color.HSVToRGB(compassDeg / 360f, 0.40f, 0.90f));
            string markHex = ColorUtility.ToHtmlStringRGB(Color.HSVToRGB(compassDeg / 360f, 0.75f, 1.00f));
            string modeHex = hudTargetMode ? "FFD166" : "B8E1FF";
            string targetLabel = DemoText.CoordTargetName(currentLang, hudTargetMode);

            plainLine = $"{targetLabel} {absText} / {relText} / #{dirLabel}#";
            richLine = $"<color=#{modeHex}>{targetLabel}</color> " +
                       $"<color=#{absHex}>{absText}</color> <color=#B0B8C0>/</color> " +
                       $"<color=#{relHex}>{relText}</color> <color=#B0B8C0>/</color> " +
                       $"<color=#{markHex}>#</color><color=#{dirHex}>{dirLabel}</color><color=#{markHex}>#</color>";
        }

        internal static void FormatHudCoordinates(
            Vector3Int? absoluteCell,
            Vector3Int origin,
            bool relativeOriginAvailable,
            out string absText,
            out string relText)
        {
            absText = absoluteCell.HasValue
                ? $"{absoluteCell.Value.x} {absoluteCell.Value.y} {absoluteCell.Value.z}"
                : "[-]";
            if (!relativeOriginAvailable)
            {
                relText = "[ - - - ]";
            }
            else if (!absoluteCell.HasValue)
            {
                relText = "[-]";
            }
            else
            {
                var rel = DemoCoordinates.Relative(absoluteCell.Value, origin);
                relText = $"{rel.x} {rel.y} {rel.z}";
            }
        }

        private void OnGUI()
        {
            if (walker == null) return;
            EnsureStyles();
            uiHitRects.Clear();

#if !(UNITY_WEBGL && !UNITY_EDITOR)
            if (unfocusChatRequested)
            {
                GUI.FocusControl(null);
                GUIUtility.keyboardControl = 0;
                walker.IsTypingChat = false;
                unfocusChatRequested = false;
                suppressActivationChar = '\0';
            }

            // チャット入力フォーカス中ならEnterで送信、Escapeでキャンセル、起動キー重複を抑制
            if (walker.IsTypingChat && Event.current.type == EventType.KeyDown)
            {
                if (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter)
                {
                    SubmitChatOrPair();
                    Event.current.Use();
                    return;
                }
                if (Event.current.keyCode == KeyCode.Escape)
                {
                    walker.IsTypingChat = false;
                    GUI.FocusControl(null);
                    GUIUtility.keyboardControl = 0;
                    suppressActivationChar = '\0';
                    Event.current.Use();
                    return;
                }
                if (suppressActivationChar != '\0')
                {
                    if (Time.unscaledTime > suppressActivationUntil)
                    {
                        suppressActivationChar = '\0';
                    }
                    else if (Event.current.character != '\0')
                    {
                        char low = char.ToLowerInvariant(Event.current.character);
                        char expected = suppressActivationChar;
                        suppressActivationChar = '\0';
                        if (low == expected)
                        {
                            Event.current.Use();
                            return;
                        }
                    }
                }
            }
#endif

            bool narrow = Screen.width <= 840;
            float margin = narrow ? 6f : 8f;

            // 右上常時表示：水色地球儀アイコン + 固定 "Language" + 現在選択中の言語表示（全12ロケール共通）
            string langBtnLabel = " " + DemoText.LanguageButtonText(currentLang, langMenuOpen);
            var langBtnContent = new GUIContent(langBtnLabel, globeIconTexture);
            float langBtnMinW = narrow ? 148f : 164f;
            float langBtnMaxW = Mathf.Max(langBtnMinW, Mathf.Min(280f, Screen.width * 0.46f));
            float langBtnW = Mathf.Clamp(langButtonStyle.CalcSize(langBtnContent).x + 12f, langBtnMinW, langBtnMaxW);
            float langBtnH = narrow ? 28f : 32f;
            var langBtnRect = new Rect(Screen.width - langBtnW - margin, margin, langBtnW, langBtnH);

            float langMenuW = Mathf.Max(narrow ? 168f : 186f, langBtnW);
            float langRowH = narrow ? 22f : 24f;
            float langMenuPad = 4f;
            float langMenuH = DemoText.AllLanguages.Length * langRowH + langMenuPad * 2f;
            var langMenuRect = new Rect(
                Screen.width - langMenuW - margin,
                langBtnRect.yMax + 4f,
                langMenuW,
                langMenuH);

            // 左上：常時表示の大きめ太字等幅座標行＋（展開時のみ）詳細ステータス・操作ボタン・個人版時刻行
            bool ultraNarrow = Screen.width < 580;
            float topY = ultraNarrow ? (langBtnRect.yMax + 4f) : margin;
            float topMaxW = ultraNarrow
                ? Mathf.Max(220f, Screen.width - margin * 2f)
                : Mathf.Max(220f, Screen.width - langBtnW - margin * 3f);
            float topWidth = Mathf.Min(narrow ? 690f : 800f, topMaxW);

            BuildMcRemoteHudLines(out string hudRich, out string hudPlain);
            reusableHudContent.text = hudPlain;
            float coordNeededW = coordShadowStyle.CalcSize(reusableHudContent).x + 6f;

            string targetBtnLabel = DemoText.TargetToggleButton(currentLang, hudTargetMode);
            float targetBtnW = CalcButtonWidth(targetBtnLabel, narrow ? 92f : 104f);
            string speedBtnLabel = DemoText.SpeedButton(currentLang, walker.IsFastSpeed);
            float speedBtnW = CalcButtonWidth(speedBtnLabel, narrow ? 54f : 62f);
            string touchBtnLabel = DemoText.TouchToggleButton(currentLang, touchControlsEnabled);
            float touchBtnW = CalcButtonWidth(touchBtnLabel, narrow ? 68f : 78f);
            string expandBtnLabel = DemoText.ExpandButton(currentLang, hudExpanded);
            float expandBtnW = CalcButtonWidth(expandBtnLabel, narrow ? 48f : 56f);
            float row1ButtonsW = targetBtnW + speedBtnW + touchBtnW + expandBtnW + 18f;
            bool wrapRow1Buttons = coordNeededW + row1ButtonsW > topWidth - 16f;
            float row1BtnH = narrow ? 24f : 26f;

            SyncStatusKind statusKind = syncClient != null ? syncClient.StatusKind : SyncStatusKind.LocalOnly;
            string topDetailText = DemoText.TopDetailLine(currentLang, statusKind, activeStreamId, blocks.Count, walker.IsFlying);
            float detailExtraH = 0f;
            if (hudExpanded)
            {
                float resyncReserveW = (syncClient != null && syncClient.IsConnected)
                    ? CalcButtonWidth(DemoText.ResyncButton(currentLang), narrow ? 52f : 60f) + 6f
                    : 0f;
                float fullReserveW = CalcButtonWidth(DemoText.FullscreenButton(currentLang), narrow ? 48f : 56f) + 6f;
                float detailAvailW = Mathf.Max(80f, topWidth - 16f - resyncReserveW - fullReserveW);
                reusableHudContent.text = topDetailText;
                detailExtraH = Mathf.Max(0f, smallTextStyle.CalcHeight(reusableHudContent, detailAvailW) - 18f);
            }

            float presetMinW = narrow ? 30f : 34f;
            float presetsTotalW = 0f;
            for (int i = 0; i < DemoDayNight.PresetTicks.Length; i++)
            {
                presetsTotalW += CalcButtonWidth(DemoText.TimePresetButton(currentLang, i), presetMinW) + 4f;
            }
            float readoutW = narrow ? 104f : 116f;
            float playBtnW = narrow ? 26f : 28f;
            bool splitTimeRow = topWidth < 480f || (readoutW + playBtnW + 76f + presetsTotalW > topWidth - 16f);
            float wrapExtraH = wrapRow1Buttons ? (row1BtnH + 2f) : 0f;
            float topHeight = (hudExpanded ? (splitTimeRow ? 124f : (narrow ? 94f : 104f)) : (narrow ? 38f : 44f)) + wrapExtraH + detailExtraH;
            var topRect = new Rect(margin, topY, topWidth, topHeight);

            bool showBottomPanels = ShowBottomPanels;
            bool showTouchPads = ShowVirtualTouchPads;

            // 右下：下端固定でキーバインド説明を上へ折りたたみ、5×5区画ボタンの縦幅を拡大する
            float rightWidth = ultraNarrow ? Mathf.Max(220f, Screen.width - margin * 2f) : (narrow ? 324f : 376f);
            float plotBtnH = narrow ? 24f : 28f;
            float keybindContentW = rightWidth - 16f;
            float keybindBlockH = 8f;
            if (keybindsExpanded)
            {
                reusableHudContent.text = DemoText.KeybindLine1(currentLang);
                keybindBlockH += smallTextStyle.CalcHeight(reusableHudContent, keybindContentW);
                reusableHudContent.text = DemoText.KeybindLine2(currentLang);
                keybindBlockH += smallTextStyle.CalcHeight(reusableHudContent, keybindContentW);
                reusableHudContent.text = DemoText.KeybindLine3(currentLang);
                keybindBlockH += smallTextStyle.CalcHeight(reusableHudContent, keybindContentW);
                reusableHudContent.text = DemoText.KeybindLine4(currentLang);
                keybindBlockH += smallTextStyle.CalcHeight(reusableHudContent, keybindContentW);
                keybindBlockH += 10f;
            }
            float baseRightHeight = 5f * plotBtnH + (narrow ? 36f : 38f) + (hasOnlineSnapshot ? 0f : (narrow ? 28f : 30f));
            float rightHeight = baseRightHeight + (keybindsExpanded ? keybindBlockH : 0f);
            var rightRect = new Rect(Screen.width - rightWidth - margin, Screen.height - rightHeight - margin, rightWidth, rightHeight);

            Rect chatRect;
            if (ultraNarrow)
            {
                float chatWidth = rightWidth;
                float availAboveRight = Mathf.Max(96f, rightRect.y - topRect.yMax - margin * 2f);
                float chatHeight = Mathf.Min(136f, availAboveRight);
                chatRect = new Rect(margin, rightRect.y - margin - chatHeight, chatWidth, chatHeight);
            }
            else
            {
                float chatWidth = narrow
                    ? Mathf.Max(220f, Screen.width - rightWidth - margin * 3f)
                    : Mathf.Min(540f, Screen.width - rightWidth - margin * 3f);
                float chatHeight = narrow ? 228f : 252f;
                chatRect = new Rect(margin, Screen.height - chatHeight - margin, chatWidth, chatHeight);
            }
            chatPanelRect = showBottomPanels ? chatRect : Rect.zero;

            string flyLabel = DemoText.TouchFlyButton(currentLang);
            reusableHudContent.text = flyLabel;
            cachedTouchFlyBtnWidth = touchFlyIdleStyle.CalcSize(reusableHudContent).x + 18f;

            uiHitRects.Add(topRect);
            uiHitRects.Add(langBtnRect);
            if (langMenuOpen) uiHitRects.Add(langMenuRect);
            if (showBottomPanels)
            {
                uiHitRects.Add(rightRect);
                uiHitRects.Add(chatRect);
            }

            Rect dpadOuter = default, dpadUp = default, dpadLeft = default, dpadCenter = default, dpadRight = default, dpadDown = default;
            Rect jumpBtn = default, flyBtn = default, descendBtn = default, actionsHit = default;
            if (showTouchPads)
            {
                ComputeTouchControlRects(
                    Screen.width, Screen.height, cachedTouchFlyBtnWidth,
                    out dpadOuter, out dpadUp, out dpadLeft, out dpadCenter, out dpadRight, out dpadDown,
                    out jumpBtn, out flyBtn, out descendBtn, out actionsHit);
                uiHitRects.Add(dpadOuter);
                uiHitRects.Add(actionsHit);
            }

            if (langMenuOpen && Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            {
                langMenuOpen = false;
                Event.current.Use();
            }

            if (Event.current.type == EventType.MouseDown && Event.current.button == 0)
            {
                if (langMenuOpen && !langBtnRect.Contains(Event.current.mousePosition) && !langMenuRect.Contains(Event.current.mousePosition))
                {
                    langMenuOpen = false;
                }
#if UNITY_WEBGL && !UNITY_EDITOR
                if (!showBottomPanels || !chatRect.Contains(Event.current.mousePosition))
                {
                    if (SandboxWsIsChatFocused() != 0 || walker.IsTypingChat)
                    {
                        SandboxWsBlurChat();
                        walker.IsTypingChat = false;
                        if (lastWebGlCaptureKeyboard != true)
                        {
                            WebGLInput.captureAllKeyboardInput = true;
                            lastWebGlCaptureKeyboard = true;
                        }
                    }
                }
                else if (Event.current.mousePosition.y < chatRect.yMax - 5f - (narrow ? 22f : 24f))
                {
                    walker.IsTypingChat = true;
                    if (lastWebGlCaptureKeyboard != false)
                    {
                        WebGLInput.captureAllKeyboardInput = false;
                        lastWebGlCaptureKeyboard = false;
                    }
                    SandboxWsFocusChat(0, 1);
                }
#else
                if (!showBottomPanels || !chatRect.Contains(Event.current.mousePosition))
                {
                    if (walker.IsTypingChat)
                    {
                        GUI.FocusControl(null);
                        GUIUtility.keyboardControl = 0;
                        walker.IsTypingChat = false;
                        suppressActivationChar = '\0';
                    }
                }
                else
                {
                    bool alreadyFocused = GUI.GetNameOfFocusedControl() == ChatControlName;
                    walker.IsTypingChat = true;
                    if (!alreadyFocused || Event.current.mousePosition.y < chatRect.yMax - (narrow ? 28f : 30f))
                    {
                        focusChatRequested = true;
                        if (!alreadyFocused) placeCaretAtEndRequested = true;
                    }
                }
#endif
            }

            if (showBottomPanels && Event.current.type == EventType.ScrollWheel && chatRect.Contains(Event.current.mousePosition))
            {
                chatScrollOffsetPx = Mathf.Max(0f, chatScrollOffsetPx - Event.current.delta.y * 18f);
                Event.current.Use();
            }

            // 左上パネル描画
            GUI.Box(topRect, GUIContent.none, darkBoxStyle);
            GUILayout.BeginArea(new Rect(topRect.x + 6f, topRect.y + 4f, topRect.width - 12f, topRect.height - 8f));

            GUILayout.BeginHorizontal();
            reusableHudContent.text = hudPlain;
            Rect coordRect = GUILayoutUtility.GetRect(reusableHudContent, coordShadowStyle);
            GUI.Label(
                new Rect(coordRect.x + CoordShadowOffsetPx, coordRect.y + CoordShadowOffsetPx, coordRect.width + 4f, coordRect.height),
                hudPlain,
                coordShadowStyle);
            GUI.Label(
                new Rect(coordRect.x, coordRect.y, coordRect.width + 4f, coordRect.height),
                hudRich,
                coordTextStyle);
            GUILayout.FlexibleSpace();
            if (wrapRow1Buttons)
            {
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal(GUILayout.Height(row1BtnH));
            }
            if (GUILayout.Button(targetBtnLabel, buttonStyle, GUILayout.Width(targetBtnW)))
            {
                hudTargetMode = !hudTargetMode;
            }
            if (GUILayout.Button(speedBtnLabel, buttonStyle, GUILayout.Width(speedBtnW)))
            {
                walker.IsFastSpeed = !walker.IsFastSpeed;
            }
            if (GUILayout.Button(touchBtnLabel, touchControlsEnabled ? activeToggleButtonStyle : buttonStyle, GUILayout.Width(touchBtnW)))
            {
                SetTouchControlsEnabled(!touchControlsEnabled);
            }
            if (GUILayout.Button(expandBtnLabel, buttonStyle, GUILayout.Width(expandBtnW)))
            {
                hudExpanded = !hudExpanded;
                if (touchControlsEnabled)
                {
                    ResetTouchPointers();
                    if (!hudExpanded) BlurAndHideChatIfNeeded();
                }
            }
            if (wrapRow1Buttons) GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            if (hudExpanded)
            {
                GUILayout.Space(2f);
                GUILayout.BeginHorizontal();
                GUILayout.Label(topDetailText, smallTextStyle);
                GUILayout.FlexibleSpace();
                string resyncBtnLabel = DemoText.ResyncButton(currentLang);
                if (syncClient != null && syncClient.IsConnected && GUILayout.Button(resyncBtnLabel, buttonStyle, GUILayout.Width(CalcButtonWidth(resyncBtnLabel, narrow ? 52f : 60f))))
                {
                    syncClient.RequestResync();
                }
                string fullBtnLabel = DemoText.FullscreenButton(currentLang);
                if (GUILayout.Button(fullBtnLabel, buttonStyle, GUILayout.Width(CalcButtonWidth(fullBtnLabel, narrow ? 48f : 56f))))
                {
#if UNITY_WEBGL && !UNITY_EDITOR
                    SandboxWsToggleFullscreen();
#endif
                }
                GUILayout.EndHorizontal();

                GUILayout.Space(2f);
                int displayTick = dayNight.DisplayTickInt;
                DemoDayNight.TickToClockHm(displayTick, out int clockH, out int clockM);
                Texture2D clockIcon = DemoDayNight.IsNightClockIcon(displayTick) ? moonIconTexture : sunIconTexture;
                string clockText = $" {clockH:D2}:{clockM:D2} ({displayTick})";
                float rowH = narrow ? 22f : 24f;

                GUILayout.BeginHorizontal(GUILayout.Height(rowH));
                GUILayout.Label(new GUIContent(clockText, clockIcon), timeReadoutStyle, GUILayout.Width(readoutW), GUILayout.Height(rowH));
                if (GUILayout.Button(dayNight.IsRunning ? pauseIconTexture : playIconTexture, iconButtonStyle, GUILayout.Width(playBtnW), GUILayout.Height(rowH)))
                {
                    dayNight.ToggleRunning();
                    ApplyDayNightEnvironment(forceImmediate: true);
                }
                bool prevChanged = GUI.changed;
                GUI.changed = false;
                float sliderVal = GUILayout.HorizontalSlider(
                    displayTick,
                    0f,
                    23999f,
                    timeSliderStyle,
                    timeSliderThumbStyle,
                    GUILayout.MinWidth(52f),
                    GUILayout.ExpandWidth(true));
                if (GUI.changed)
                {
                    SetTimeOfDay(Mathf.Round(sliderVal));
                }
                GUI.changed = prevChanged;

                if (!splitTimeRow)
                {
                    for (int i = 0; i < DemoDayNight.PresetTicks.Length; i++)
                    {
                        string label = DemoText.TimePresetButton(currentLang, i);
                        if (GUILayout.Button(label, buttonStyle, GUILayout.Width(CalcButtonWidth(label, presetMinW)), GUILayout.Height(rowH)))
                        {
                            SetTimeOfDay(DemoDayNight.PresetTicks[i]);
                        }
                    }
                }
                GUILayout.EndHorizontal();

                if (splitTimeRow)
                {
                    GUILayout.BeginHorizontal(GUILayout.Height(rowH));
                    for (int i = 0; i < DemoDayNight.PresetTicks.Length; i++)
                    {
                        string label = DemoText.TimePresetButton(currentLang, i);
                        if (GUILayout.Button(label, buttonStyle, GUILayout.Width(CalcButtonWidth(label, presetMinW)), GUILayout.Height(rowH)))
                        {
                            SetTimeOfDay(DemoDayNight.PresetTicks[i]);
                        }
                    }
                    GUILayout.FlexibleSpace();
                    GUILayout.EndHorizontal();
                }
            }

            GUILayout.EndArea();

            if (showBottomPanels)
            {
            // 右下：キー操作案内（開閉可）＋区画5×5ワープ＋（オフライン見本）＋直前のブロックへ／発光切替／操作開閉（最下行下端をチャット下端と揃える）
            GUI.Box(rightRect, GUIContent.none, darkBoxStyle);
            GUILayout.BeginArea(new Rect(rightRect.x + 6f, rightRect.y + 5f, rightRect.width - 12f, rightRect.height - 10f));
            GUILayout.FlexibleSpace();

            if (keybindsExpanded)
            {
                GUILayout.Label(DemoText.KeybindLine1(currentLang), smallTextStyle);
                GUILayout.Label(DemoText.KeybindLine2(currentLang), smallTextStyle);
                GUILayout.Label(DemoText.KeybindLine3(currentLang), smallTextStyle);
                GUILayout.Label(DemoText.KeybindLine4(currentLang), smallTextStyle);
                GUILayout.Space(4f);
            }

            for (int row = 0; row < DemoCoordinates.PlotGridSize; row++)
            {
                GUILayout.BeginHorizontal();
                for (int col = 0; col < DemoCoordinates.PlotGridSize; col++)
                {
                    int plotIdx = row * DemoCoordinates.PlotGridSize + col;
                    if (GUILayout.Button(DemoText.PlotButtonLabel(currentLang, plotIdx), plotButtonStyle, GUILayout.Height(plotBtnH)))
                    {
                        walker.WarpToPlot(plotIdx);
                        CollapsePanelsForTouchIfActive();
                    }
                }
                GUILayout.EndHorizontal();
            }

            if (!hasOnlineSnapshot)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(DemoText.PresetButton(currentLang, 0), buttonStyle)) { PopulateMode(0); CollapsePanelsForTouchIfActive(); }
                if (GUILayout.Button(DemoText.PresetButton(currentLang, 1), buttonStyle)) { PopulateMode(1); CollapsePanelsForTouchIfActive(); }
                if (GUILayout.Button(DemoText.PresetButton(currentLang, 2), buttonStyle)) { PopulateMode(2); CollapsePanelsForTouchIfActive(); }
                if (GUILayout.Button(DemoText.PresetButton(currentLang, 3), buttonStyle)) { walker.ResetPose(); CollapsePanelsForTouchIfActive(); }
                GUILayout.EndHorizontal();
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(DemoText.LastBlockButton(currentLang), buttonStyle, GUILayout.ExpandWidth(true)))
            {
                if (blocks.LastPlacedCell.HasValue) walker.WarpNearCell(blocks.LastPlacedCell.Value);
                else walker.WarpToPlot(DemoCoordinates.DefaultIntroPlotIndex);
                CollapsePanelsForTouchIfActive();
            }
            string glowBtnLabel = DemoText.HighlightToggleButton(currentLang, blocks.HighlightEnabled);
            if (GUILayout.Button(glowBtnLabel, buttonStyle, GUILayout.Width(CalcButtonWidth(glowBtnLabel, narrow ? 68f : 78f))))
            {
                blocks.HighlightEnabled = !blocks.HighlightEnabled;
            }
            string keysBtnLabel = DemoText.KeybindToggleButton(currentLang, keybindsExpanded);
            if (GUILayout.Button(keysBtnLabel, buttonStyle, GUILayout.Width(CalcButtonWidth(keysBtnLabel, narrow ? 54f : 62f))))
            {
                keybindsExpanded = !keybindsExpanded;
            }
            GUILayout.EndHorizontal();

            GUILayout.EndArea();

            // 左下 チャット & ペアリング入力パネル（タイトル／スクロール可能ログ領域／固定入力行を完全分離）
            GUI.Box(chatRect, GUIContent.none, darkBoxStyle);

            float innerX = chatRect.x + 6f;
            float innerW = Mathf.Max(40f, chatRect.width - 12f);
            float headerH = narrow ? 18f : 20f;
            float inputRowH = narrow ? 22f : 24f;

            var headerRect = new Rect(innerX, chatRect.y + 5f, innerW, headerH);
            var inputRowRect = new Rect(innerX, chatRect.yMax - 5f - inputRowH, innerW, inputRowH);
            float logTop = headerRect.yMax + 3f;
            float logBottom = inputRowRect.y - 4f;
            var logViewportRect = new Rect(innerX, logTop, innerW, Mathf.Max(20f, logBottom - logTop));

            GUI.Label(headerRect, DemoText.ChatTitle(currentLang), chatTitleStyle);

            chatLineHeights.Clear();
            float contentWidth = Mathf.Max(40f, logViewportRect.width - 4f);
            float totalLogHeight = 0f;
            for (int i = 0; i < chatLog.Count; i++)
            {
                reusableChatContent.text = chatLog[i];
                float lineH = Mathf.Max(chatLogStyle.lineHeight, chatLogStyle.CalcHeight(reusableChatContent, contentWidth));
                chatLineHeights.Add(lineH);
                totalLogHeight += lineH;
            }
            float maxScroll = Mathf.Max(0f, totalLogHeight - logViewportRect.height);
            chatScrollOffsetPx = Mathf.Clamp(chatScrollOffsetPx, 0f, maxScroll);

            GUI.BeginGroup(logViewportRect);
            float drawY = totalLogHeight <= logViewportRect.height
                ? 0f
                : logViewportRect.height - totalLogHeight + chatScrollOffsetPx;
            for (int i = 0; i < chatLog.Count; i++)
            {
                float lineH = chatLineHeights[i];
                if (drawY + lineH > 0f && drawY < logViewportRect.height)
                {
                    GUI.Label(new Rect(0f, drawY, contentWidth, lineH), chatLog[i], chatLogStyle);
                }
                drawY += lineH;
            }
            GUI.EndGroup();

#if UNITY_WEBGL && !UNITY_EDITOR
            GUILayout.BeginArea(inputRowRect);
            GUILayout.BeginHorizontal();
            string pairAssistLabel = DemoText.PairAssistButton(currentLang);
            if (GUILayout.Button(pairAssistLabel, buttonStyle, GUILayout.Width(CalcButtonWidth(pairAssistLabel, narrow ? 62f : 76f))))
            {
                string cur = SandboxWsGetChatText() ?? string.Empty;
                if (!cur.StartsWith("/mcremote pair", StringComparison.OrdinalIgnoreCase))
                {
                    SandboxWsSetChatText("/mcremote pair ", 1);
                }
                walker.IsTypingChat = true;
                if (lastWebGlCaptureKeyboard != false)
                {
                    WebGLInput.captureAllKeyboardInput = false;
                    lastWebGlCaptureKeyboard = false;
                }
                SandboxWsFocusChat(0, 1);
            }

            Rect localFieldRect = GUILayoutUtility.GetRect(
                GUIContent.none,
                inputStyle,
                GUILayout.Height(inputRowH),
                GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint && Screen.width > 0 && Screen.height > 0)
            {
                float sx = inputRowRect.x + localFieldRect.x;
                float sy = inputRowRect.y + 1f;
                float sw = Mathf.Max(40f, localFieldRect.width);
                float sh = Mathf.Max(16f, inputRowRect.height - 2f);
                SandboxWsSyncChatInputLayout(
                    sx / Screen.width,
                    sy / Screen.height,
                    sw / Screen.width,
                    sh / Screen.height,
                    DemoText.ChatPlaceholder(currentLang),
                    1);
            }

            string sendBtnLabel = DemoText.SendButton(currentLang);
            if (GUILayout.Button(sendBtnLabel, buttonStyle, GUILayout.Width(CalcButtonWidth(sendBtnLabel, narrow ? 46f : 56f))))
            {
                string raw = SandboxWsGetChatText();
                SandboxWsSetChatText(string.Empty, 1);
                SendOrHandleChatText(raw);
                walker.IsTypingChat = true;
                if (lastWebGlCaptureKeyboard != false)
                {
                    WebGLInput.captureAllKeyboardInput = false;
                    lastWebGlCaptureKeyboard = false;
                }
                SandboxWsFocusChat(0, 1);
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
#else
            GUILayout.BeginArea(inputRowRect);
            GUILayout.BeginHorizontal();
            string pairAssistLabel = DemoText.PairAssistButton(currentLang);
            if (GUILayout.Button(pairAssistLabel, buttonStyle, GUILayout.Width(CalcButtonWidth(pairAssistLabel, narrow ? 62f : 76f))))
            {
                if (!chatInput.StartsWith("/mcremote pair", StringComparison.OrdinalIgnoreCase))
                {
                    chatInput = "/mcremote pair ";
                }
                walker.IsTypingChat = true;
                focusChatRequested = true;
                placeCaretAtEndRequested = true;
            }

            GUI.SetNextControlName(ChatControlName);
            chatInput = GUILayout.TextField(chatInput ?? string.Empty, 160, inputStyle, GUILayout.Height(inputRowH));
            if (focusChatRequested)
            {
                GUI.FocusControl(ChatControlName);
                if (Event.current.type == EventType.Repaint && GUI.GetNameOfFocusedControl() == ChatControlName)
                {
                    focusChatRequested = false;
                }
            }
            if (GUI.GetNameOfFocusedControl() == ChatControlName)
            {
                walker.IsTypingChat = true;
                if (placeCaretAtEndRequested)
                {
                    if (GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl) is TextEditor editor)
                    {
                        int len = (chatInput ?? string.Empty).Length;
                        editor.cursorIndex = len;
                        editor.selectIndex = len;
                    }
                    if (Event.current.type == EventType.Repaint)
                    {
                        placeCaretAtEndRequested = false;
                    }
                }
            }

            string sendBtnLabel = DemoText.SendButton(currentLang);
            if (GUILayout.Button(sendBtnLabel, buttonStyle, GUILayout.Width(CalcButtonWidth(sendBtnLabel, narrow ? 46f : 56f))))
            {
                SubmitChatOrPair();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
#endif
            }
            else
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                if (Event.current.type == EventType.Repaint)
                {
                    SandboxWsSyncChatInputLayout(0f, 0f, 0f, 0f, string.Empty, 0);
                }
#endif
            }

            if (showTouchPads)
            {
                // Draw virtual pads with GUI.Box so multi-touch is tracked by fingerId without IMGUI single-pointer contention.
                GUI.Box(dpadUp, "▲", virtualForward > 0.25f ? touchPadActiveStyle : touchPadIdleStyle);
                GUI.Box(dpadLeft, "◀", virtualRight < -0.25f ? touchPadActiveStyle : touchPadIdleStyle);
                GUI.Box(dpadCenter, GUIContent.none, touchPadCenterStyle);
                GUI.Box(dpadRight, "▶", virtualRight > 0.25f ? touchPadActiveStyle : touchPadIdleStyle);
                GUI.Box(dpadDown, "▼", virtualForward < -0.25f ? touchPadActiveStyle : touchPadIdleStyle);

                GUI.Box(jumpBtn, "▲", virtualJumpHeld ? touchPadActiveStyle : touchPadIdleStyle);
                GUI.Box(flyBtn, flyLabel, walker.IsFlying ? touchFlyActiveStyle : touchFlyIdleStyle);
                GUIStyle descendStyle = virtualDescendHeld
                    ? touchPadActiveStyle
                    : (walker.IsFlying ? touchPadIdleStyle : touchPadMutedStyle);
                GUI.Box(descendBtn, "▼", descendStyle);
            }

            // 画面中央レティクル（黒・太め・大きめ）
            float cx = Mathf.Round(Screen.width * 0.5f);
            float cy = Mathf.Round(Screen.height * 0.5f);
            Color prevGuiColor = GUI.color;
            GUI.color = new Color(0.05f, 0.05f, 0.05f, 0.92f);
            GUI.DrawTexture(new Rect(cx - 11f, cy - 1.5f, 22f, 3f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx - 1.5f, cy - 11f, 3f, 22f), Texture2D.whiteTexture);
            GUI.color = prevGuiColor;

            // 右上常時表示 Language ボタン & フローティング言語一覧（最前面描画）
            GUI.Box(langBtnRect, GUIContent.none, darkBoxStyle);
            if (GUI.Button(langBtnRect, langBtnContent, langButtonStyle))
            {
                langMenuOpen = !langMenuOpen;
            }

            if (langMenuOpen)
            {
                GUI.Box(langMenuRect, GUIContent.none, langMenuBoxStyle);
                float itemX = langMenuRect.x + langMenuPad;
                float itemW = langMenuRect.width - langMenuPad * 2f;
                for (int i = 0; i < DemoText.AllLanguages.Length; i++)
                {
                    DemoLanguage lang = DemoText.AllLanguages[i];
                    bool active = lang == currentLang;
                    var itemRect = new Rect(itemX, langMenuRect.y + langMenuPad + i * langRowH, itemW, langRowH);
                    string prefix = active ? "* " : "  ";
                    if (GUI.Button(itemRect, prefix + DemoText.NativeLanguageName(lang), active ? langItemActiveStyle : langItemStyle))
                    {
                        SetLanguage(lang);
                        langMenuOpen = false;
                    }
                }
            }
        }

        private void OnDestroy()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLInput.captureAllKeyboardInput = true;
            lastWebGlCaptureKeyboard = true;
            SandboxWsSyncChatInputLayout(0f, 0f, 0f, 0f, string.Empty, 0);
#endif
            ReleaseTexture(ref globeIconTexture);
            ReleaseTexture(ref sunIconTexture);
            ReleaseTexture(ref moonIconTexture);
            ReleaseTexture(ref pauseIconTexture);
            ReleaseTexture(ref playIconTexture);
            ReleaseTexture(ref darkBoxBgTexture);
            ReleaseTexture(ref langMenuBgTexture);
            ReleaseTexture(ref langItemActiveBgTexture);
            ReleaseTexture(ref langItemHoverBgTexture);
            ReleaseTexture(ref activeToggleBgTexture);
            ReleaseTexture(ref touchPadIdleBgTexture);
            ReleaseTexture(ref touchPadActiveBgTexture);
            ReleaseTexture(ref touchPadMutedBgTexture);
            ReleaseTexture(ref touchPadCenterBgTexture);
            syncClient?.Dispose();
            blocks?.Dispose();
            DemoPalette.Release(generated);
            palette?.Dispose();
        }
    }

    internal sealed class DemoOwnedMaterial : MonoBehaviour
    {
        internal Material Value;
        private void OnDestroy() => DemoPalette.Release(Value);
    }
}
