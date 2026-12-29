using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Code2Create.UnitySandbox.LocalDemo
{
    public static class DemoEditor
    {
        private const string MainScenePath = "Assets/LocalSandboxDemo/Scenes/LocalSandboxDemo.unity";

        [MenuItem("Tools/Local Sandbox/Create Demo Scene")]
        public static void CreateScene()
        {
            CheckPipeline();
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Local Sandbox Demo").AddComponent<LocalSandboxDemo>();
            Directory.CreateDirectory("Assets/LocalSandboxDemo/Scenes");
            string path = Application.isBatchMode
                ? MainScenePath
                : AssetDatabase.GenerateUniqueAssetPath(MainScenePath);
            EditorSceneManager.SaveScene(scene, path);
            Selection.activeObject = GameObject.Find("Local Sandbox Demo");
            if (SceneView.lastActiveSceneView != null)
                SceneView.lastActiveSceneView.LookAt(
                    DemoCoordinates.McToUnityPos(new Vector3(100.5f, 64f, 100.5f)),
                    Quaternion.Euler(25, 0, 0),
                    25);
            Debug.Log("デモシーンを作成しました。Playで開始します: " + path);
        }

        [MenuItem("Tools/Local Sandbox/Build WebGL")]
        public static void BuildWebGL()
        {
            CheckPipeline();
            EnsureAlwaysIncludedShader("Standard");
            EnsureAlwaysIncludedShader("Sprites/Default");
            EnsureAlwaysIncludedShader("LocalSandbox/EmissiveStandard");
            EnsureLinearFogShaderStripping();

            if (!File.Exists(MainScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                new GameObject("Local Sandbox Demo").AddComponent<LocalSandboxDemo>();
                Directory.CreateDirectory("Assets/LocalSandboxDemo/Scenes");
                EditorSceneManager.SaveScene(scene, MainScenePath);
            }

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MainScenePath, true)
            };

            PlayerSettings.runInBackground = true;
            string versionFile = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "VERSION"));
            if (File.Exists(versionFile))
            {
                string versionText = File.ReadAllText(versionFile).Trim();
                if (!string.IsNullOrEmpty(versionText))
                {
                    PlayerSettings.bundleVersion = versionText;
                }
            }
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Minimal);
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;

            string outputDir = Environment.GetEnvironmentVariable("UNITY_WEBGL_BUILD_PATH");
            if (string.IsNullOrWhiteSpace(outputDir))
            {
                outputDir = Path.GetFullPath("Builds/WebGL");
            }
            Directory.CreateDirectory(outputDir);

            var buildOptions = new BuildPlayerOptions
            {
                scenes = new[] { MainScenePath },
                locationPathName = outputDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };

            var report = BuildPipeline.BuildPlayer(buildOptions);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new InvalidOperationException($"WebGL build failed: {report.summary.result}, errors={report.summary.totalErrors}");
            }

            ApplyResponsiveWebGlLayout(outputDir);
            ApplyWebGlFavicons(outputDir);
            ApplyWebGlOgpMeta(outputDir);
            Debug.Log($"LOCAL_SANDBOX_WEBGL_BUILD_PASS: {outputDir} ({report.summary.totalSize} bytes)");
        }

        private static void ApplyResponsiveWebGlLayout(string outputDir)
        {
            string indexPath = Path.Combine(outputDir, "index.html");
            if (!File.Exists(indexPath)) return;
            string html = File.ReadAllText(indexPath);
            bool modified = false;

            if (!html.Contains("<meta name=\"viewport\""))
            {
                html = html.Replace(
                    "</head>",
                    "    <meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0, viewport-fit=cover\">\n  </head>");
                modified = true;
            }

            const string marker = "<!-- unity-sandbox-responsive -->";
            if (!html.Contains(marker))
            {
                const string responsiveCss =
                    "    " + marker + "\n" +
                    "    <style>\n" +
                    "      html, body { width: 100%; height: 100%; margin: 0; padding: 0; overflow: hidden; overscroll-behavior: none; background: #1e242b; }\n" +
                    "      #unity-container, #unity-container.unity-desktop, #unity-container.unity-mobile { position: fixed; inset: 0; width: 100% !important; height: 100% !important; left: 0; top: 0; transform: none; }\n" +
                    "      #unity-fullscreen-container, #unity-canvas { width: 100% !important; height: 100% !important; display: block; touch-action: none; -webkit-user-select: none; user-select: none; -webkit-touch-callout: none; outline: none; }\n" +
                    "      #unity-footer { display: none; }\n" +
                    "    </style>\n";
                html = html.Replace("</head>", responsiveCss + "  </head>");
                modified = true;
            }

            const string dprMarker = "config.devicePixelRatio = 1;";
            const string uncommentedDprLine = "// config.devicePixelRatio = 1;";
            if (html.Contains(uncommentedDprLine))
            {
                html = html.Replace(uncommentedDprLine, "// devicePixelRatio enforced unconditionally below");
                modified = true;
            }
            if (!html.Contains(dprMarker))
            {
                const string createNeedle = "createUnityInstance(canvas, config,";
                if (html.Contains(createNeedle))
                {
                    html = html.Replace(createNeedle, "config.devicePixelRatio = 1;\n        " + createNeedle);
                    modified = true;
                }
            }

            if (modified)
            {
                File.WriteAllText(indexPath, html);
            }
        }

        private static void ApplyWebGlFavicons(string outputDir)
        {
            string webAssetsDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "WebAssets"));
            string[] assetNames = { "favicon.svg", "favicon.ico", "apple-touch-icon.png", "ogp.jpg" };
            foreach (string name in assetNames)
            {
                string src = Path.Combine(webAssetsDir, name);
                if (!File.Exists(src))
                {
                    throw new FileNotFoundException($"Missing WebGL favicon asset: {src}", src);
                }
                File.Copy(src, Path.Combine(outputDir, name), overwrite: true);
            }

            string templateDataDir = Path.Combine(outputDir, "TemplateData");
            if (Directory.Exists(templateDataDir))
            {
                File.Copy(
                    Path.Combine(webAssetsDir, "favicon.ico"),
                    Path.Combine(templateDataDir, "favicon.ico"),
                    overwrite: true);
            }

            string indexPath = Path.Combine(outputDir, "index.html");
            if (!File.Exists(indexPath)) return;
            string html = File.ReadAllText(indexPath);
            const string marker = "<!-- unity-sandbox-favicons -->";
            if (html.Contains(marker)) return;

            const string faviconLinks =
                "    " + marker + "\n" +
                "    <link rel=\"icon\" href=\"favicon.svg\" type=\"image/svg+xml\">\n" +
                "    <link rel=\"icon\" href=\"favicon.ico\" sizes=\"32x32\">\n" +
                "    <link rel=\"apple-touch-icon\" href=\"apple-touch-icon.png\" sizes=\"180x180\">";
            const string defaultShortcutLink = "    <link rel=\"shortcut icon\" href=\"TemplateData/favicon.ico\">";
            if (html.Contains(defaultShortcutLink))
            {
                html = html.Replace(defaultShortcutLink, faviconLinks);
            }
            else if (html.Contains("<link rel=\"shortcut icon\" href=\"TemplateData/favicon.ico\">"))
            {
                html = html.Replace("<link rel=\"shortcut icon\" href=\"TemplateData/favicon.ico\">", faviconLinks);
            }
            else
            {
                html = html.Replace("</head>", faviconLinks + "\n  </head>");
            }
            File.WriteAllText(indexPath, html);
        }

        private static void ApplyWebGlOgpMeta(string outputDir)
        {
            string indexPath = Path.Combine(outputDir, "index.html");
            if (!File.Exists(indexPath)) return;
            string html = File.ReadAllText(indexPath);
            const string marker = "<!-- unity-sandbox-ogp -->";
            if (html.Contains(marker)) return;

            const string ogpMeta =
                "    " + marker + "\n" +
                "    <meta name=\"description\" content=\"ブラウザですぐ試せる3D箱庭（アカウント不要・Scratch / Python / Rust 対応）。 / 3D browser sandbox for mc-remote — no account needed, works with Scratch, Python &amp; Rust.\" />\n" +
                "    <meta property=\"og:type\" content=\"website\" />\n" +
                "    <meta property=\"og:site_name\" content=\"mc-remote (マイクラリモコン)\" />\n" +
                "    <meta property=\"og:title\" content=\"Unity Webアプリ (.NET箱庭) | mc-remote Unity Web App\" />\n" +
                "    <meta property=\"og:description\" content=\"ブラウザですぐ試せる3D箱庭（アカウント不要・Scratch / Python / Rust 対応）。 / 3D browser sandbox for mc-remote — no account needed, works with Scratch, Python &amp; Rust.\" />\n" +
                "    <meta property=\"og:url\" content=\"https://unity-app.mc-remote.com/\" />\n" +
                "    <meta property=\"og:image\" content=\"https://unity-app.mc-remote.com/ogp.jpg\" />\n" +
                "    <meta property=\"og:image:width\" content=\"1200\" />\n" +
                "    <meta property=\"og:image:height\" content=\"630\" />\n" +
                "    <meta property=\"og:image:alt\" content=\"Unity Webアプリ (.NET箱庭) — mc-remote Unity Web App 3D Browser Sandbox\" />\n" +
                "    <meta name=\"twitter:card\" content=\"summary_large_image\" />\n" +
                "    <meta name=\"twitter:title\" content=\"Unity Webアプリ (.NET箱庭) | mc-remote Unity Web App\" />\n" +
                "    <meta name=\"twitter:description\" content=\"ブラウザですぐ試せる3D箱庭（アカウント不要・Scratch / Python / Rust 対応）。 / 3D browser sandbox for mc-remote — no account needed, works with Scratch, Python &amp; Rust.\" />\n" +
                "    <meta name=\"twitter:image\" content=\"https://unity-app.mc-remote.com/ogp.jpg\" />\n";
            html = html.Replace("</head>", ogpMeta + "  </head>");
            File.WriteAllText(indexPath, html);
        }

        [MenuItem("Tools/Local Sandbox/Validate Demo")]
        public static void Validate()
        {
            CheckPipeline();
            // 利用者の編集中のシーンを保存・破棄せず、独立したsceneで検証する。
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject("Validation demo");
                SceneManager.MoveGameObjectToScene(root, scene);
                var demo = root.AddComponent<LocalSandboxDemo>();
                demo.Build();
                Require(DemoCoordinates.Cell(DemoCoordinates.McToUnityPos(new Vector3(-.01f, 63, -1.01f))) == new Vector3Int(-1, 63, -2), "negative floor");
                Require(DemoCoordinates.Center(new Vector3Int(-1, 62, -1)) == new Vector3(-.5f, 62.5f, .5f), "cell center");
                Require(DemoCoordinates.PlotOrigin(0) == new Vector3Int(-200, 0, -200), "plot 0");
                Require(DemoCoordinates.PlotOrigin(12) == Vector3Int.zero, "plot 12");
                Require(DemoCoordinates.PlotOrigin(18) == new Vector3Int(100, 0, 100), "plot 18");
                Require(DemoCoordinates.PlotOrigin(24) == new Vector3Int(200, 0, 200), "plot 24");
                Require(DemoCoordinates.Relative(new Vector3Int(120, 63, 130), demo.DisplayOrigin) == new Vector3Int(20, 63, 30), "relative coordinates");
                Require(demo.Blocks.Count == 120, "six materials, ten in row and ten in column");
                Physics.SyncTransforms();
                var physics = scene.GetPhysicsScene();
                Require(physics.Raycast(DemoCoordinates.McToUnityPos(new Vector3(-.01f, 80, -1.01f)), Vector3.down, out var ground, 30), "ground collider");
                Require(DemoCoordinates.HitCell(ground) == new Vector3Int(-1, 62, -2), "ground top y=62");
                var body = demo.GetComponentInChildren<CharacterController>();
                body.Move(Vector3.down * 2);
                Require(DemoCoordinates.Cell(body.transform.position).y == 63, "feet at ground: " + body.transform.position);

                // Dug grass reveals dirt at y=61
                demo.Blocks.ApplyBox(new Vector3Int(0, 62, 0), new Vector3Int(0, 62, 0), "minecraft:air", trackPlacement: false, countAsModified: false);
                Physics.SyncTransforms();
                Require(physics.Raycast(DemoCoordinates.McToUnityPos(new Vector3(0.5f, 70, 0.5f)), Vector3.down, out var dugHit, 20), "dug cell hits dirt");
                Require(DemoCoordinates.HitCell(dugHit) == new Vector3Int(0, 61, 0), "dug cell reveals y=61 dirt");

                // Restore terrain and test replace/remove invariants
                demo.Populate(false);
                var cell = new Vector3Int(-10, 64, -10);
                demo.Blocks.Put(cell, DemoMaterial.Gold);
                var replacement = demo.Blocks.Put(cell, DemoMaterial.Iron);
                Require(demo.Blocks.Count == 121, "replace keeps count");
                Physics.SyncTransforms();
                foreach (var normal in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                {
                    Require(physics.Raycast(DemoCoordinates.Center(cell) + normal * 2, -normal, out var hit, 2), "six faces ray");
                    Require(hit.collider.gameObject == replacement, "replacement collider");
                    Require(DemoCoordinates.HitCell(hit) == cell, "six faces cell");
                }
                Require(demo.Blocks.Remove(cell) && !demo.Blocks.Remove(cell), "remove and missing cell");
                demo.Populate(true);
                Require(demo.Blocks.Count == 150, "wall and staircase");
                demo.Populate(false);
                Require(demo.Blocks.Count == 120, "scene reset");

                // Warp to plot landing facing North in flying mode
                var walker = demo.GetComponentInChildren<LocalSandboxWalker>();
                Require(walker != null, "walker exists");
                walker.WarpToPlot(12);
                Require(walker.IsFlying, "warp enables flying");
                Require(DemoCoordinates.Cell(walker.transform.position) == new Vector3Int(5, 96, 40), "warp plot 12 pos");
                Vector3 toPlot12Origin = (DemoCoordinates.McToUnityPos(new Vector3(0.5f, 96f, 0.5f)) - demo.View.transform.position).normalized;
                Require(Vector3.Dot(demo.View.transform.forward, toPlot12Origin) > 0.999f, "warp plot 12 look at origin");
                walker.WarpToPlot(0);
                Require(DemoCoordinates.Cell(walker.transform.position) == new Vector3Int(-195, 96, -160), "warp plot 0 pos");
                walker.WarpToPlot(24);
                Require(DemoCoordinates.Cell(walker.transform.position) == new Vector3Int(205, 96, 240), "warp plot 24 pos");
                walker.ResetPose();
                Require(!walker.IsFlying, "reset clears flying");

                // Placement highlight stays for 0.5s and honors on/off toggle
                Require(demo.Blocks.HighlightEnabled, "highlight enabled by default");
                var hlCell = new Vector3Int(10, 64, 10);
                demo.Blocks.ApplyBox(hlCell, hlCell, "minecraft:gold_block", trackPlacement: true, countAsModified: true);
                Require(demo.Blocks.IsHighlightActive, "highlight shown on placement");
                demo.Blocks.UpdateHighlight(0.4f);
                Require(demo.Blocks.IsHighlightActive, "highlight active at 0.4s");
                demo.Blocks.UpdateHighlight(0.2f);
                Require(!demo.Blocks.IsHighlightActive, "highlight expires after 0.5s");
                demo.Blocks.HighlightEnabled = false;
                var hlCell2 = new Vector3Int(11, 64, 10);
                demo.Blocks.ApplyBox(hlCell2, hlCell2, "minecraft:iron_block", trackPlacement: true, countAsModified: true);
                Require(!demo.Blocks.IsHighlightActive && demo.Blocks.LastPlacedCell == hlCell2, "highlight off suppresses glow but tracks cell");
                demo.Blocks.HighlightEnabled = true;
                demo.Populate(false);

                ValidateTargetHud(demo, physics);
                ValidatePlayerPoseJson();
                ValidateWorldBoundsWallAndVoidRespawn(demo, physics);
                ValidateRightHandedOrientationAndNorthCamera(demo);
                ValidateIncremental20kBlockCoalescing(demo, physics);
                ValidateDayNightAndLighting(demo);
                ValidateTouchControls(demo);

                Debug.Log("LOCAL_SANDBOX_VALIDATION_PASS: right-handed north view, negative/relative coordinates, 5x5 plots, 800x800 XZ wall & Y=-100 respawn, playerPose JSON, 38-material palette, 20k coalescing, warp, highlight, dug terrain, six hit faces, ground, replace/remove, 16m HUD target, day/night/shadow/fog/sea_lantern glow, switchable touch controls, scene reset");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static void ValidateTargetHud(LocalSandboxDemo demo, PhysicsScene physics)
        {
            // Grass top must be completely matte to avoid plastic specular glare
            Material grassTopMat = null;
            foreach (var r in demo.GetComponentsInChildren<Renderer>(true))
            {
                if (r.gameObject.name == "Grass top")
                {
                    grassTopMat = r.sharedMaterial;
                    break;
                }
            }
            Require(grassTopMat != null, "grass top material found");
            Require(grassTopMat.GetFloat("_Metallic") == 0f && grassTopMat.GetFloat("_Glossiness") <= 0.05f, "grass top is matte");

            // Distance limit (16m) for McRemote-aligned target raycast & hairline outline (camera south facing north)
            var targetCell = new Vector3Int(20, 64, 5);
            demo.Blocks.ApplyBox(targetCell, targetCell, "minecraft:gold_block", trackPlacement: false, countAsModified: false);
            Physics.SyncTransforms();
            Vector3 northRayDir = DemoCoordinates.McToUnityDir(Vector3.back); // McRemote -Z = North = Unity +Z
            Require(
                physics.Raycast(DemoCoordinates.McToUnityPos(new Vector3(20.5f, 64.5f, 19.0f)), northRayDir, out var nearHit, LocalSandboxDemo.MaxTargetDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                DemoCoordinates.HitCell(nearHit) == targetCell,
                "target hit within 16m");
            Require(
                !physics.Raycast(DemoCoordinates.McToUnityPos(new Vector3(20.5f, 64.5f, 22.5f)), northRayDir, out _, LocalSandboxDemo.MaxTargetDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                "target miss beyond 16m");

            demo.View.transform.position = DemoCoordinates.McToUnityPos(new Vector3(20.5f, 64.5f, 19.0f));
            demo.View.transform.rotation = Quaternion.LookRotation(northRayDir, Vector3.up);
            demo.RefreshTargetOutline();
            Require(demo.IsTargetOutlineActive && demo.CurrentTargetCell == targetCell, "hairline outline active within 16m");

            demo.View.transform.position = DemoCoordinates.McToUnityPos(new Vector3(20.5f, 64.5f, 22.5f));
            demo.RefreshTargetOutline();
            Require(!demo.IsTargetOutlineActive && demo.CurrentTargetCell == null, "hairline outline hidden beyond 16m");

            var walker = demo.GetComponentInChildren<LocalSandboxWalker>();
            if (walker != null) walker.ResetPose();

            // McRemote-aligned target/origin missing coordinate formatting
            LocalSandboxDemo.FormatHudCoordinates(null, demo.DisplayOrigin, relativeOriginAvailable: true, out string missAbs, out string missRel);
            Require(missAbs == "[-]" && missRel == "[-]", "target miss paired format");

            LocalSandboxDemo.FormatHudCoordinates(new Vector3Int(110, 63, 120), demo.DisplayOrigin, relativeOriginAvailable: false, out string legsAbs, out string noOriginRel);
            Require(legsAbs == "110 63 120" && noOriginRel == "[ - - - ]", "unpaired legs format");

            LocalSandboxDemo.FormatHudCoordinates(null, demo.DisplayOrigin, relativeOriginAvailable: false, out string bothMissAbs, out string bothMissRel);
            Require(bothMissAbs == "[-]" && bothMissRel == "[ - - - ]", "target miss without origin format");

            demo.Populate(false);
            Physics.SyncTransforms();
            Require(demo.Blocks.Count == 120, "scene reset after HUD validation");
        }

        private static void ValidatePlayerPoseJson()
        {
            string json = SandboxSyncClient.BuildPlayerPoseJson("viewer-\"test\"\\1", new Vector3(100.5f, 63.04f, 114.5f), -180f, 8f, 42);
            Require(
                SandboxSyncClient.TryParsePlayerPoseJsonForValidation(json, out string viewer, out long seq, out Vector3 pos, out float yaw, out float pitch),
                "parse valid playerPose json: " + json);
            Require(viewer == "viewer-\"test\"\\1" && seq == 42, "playerPose viewer & seq roundtrip");
            Require(Vector3.Distance(pos, new Vector3(100.5f, 63.04f, 114.5f)) < 0.001f, "playerPose pos roundtrip");
            Require(Mathf.Abs(yaw - (-180f)) < 0.001f && Mathf.Abs(pitch - 8f) < 0.001f, "playerPose yaw & pitch roundtrip");

            string negZeroJson = SandboxSyncClient.BuildPlayerPoseJson("v2", new Vector3(-0f, -12.25f, 399.5f), 0f, -30.25f, 7);
            Require(
                SandboxSyncClient.TryParsePlayerPoseJsonForValidation(negZeroJson, out _, out _, out Vector3 pos2, out float yaw2, out float pitch2),
                "parse negative playerPose json: " + negZeroJson);
            Require(!negZeroJson.Contains("-0,"), "negative zero normalized to 0");
            Require(Mathf.Abs(pos2.x) < 0.001f && Mathf.Abs(yaw2) < 0.001f && Mathf.Abs(pitch2 - (-30.25f)) < 0.001f, "playerPose fractional pitch roundtrip");
        }

        private static void ValidateIncremental20kBlockCoalescing(LocalSandboxDemo demo, PhysicsScene physics)
        {
            demo.Blocks.Clear();
            // Place 20,000 (40 x 5 x 100) adjacent 1x1x1 blocks incrementally and verify 16x16x16 chunk coalescing
            for (int x = 180; x < 220; x++)
            for (int y = 63; y < 68; y++)
            for (int z = 150; z < 250; z++)
            {
                var cell = new Vector3Int(x, y, z);
                demo.Blocks.ApplyBox(cell, cell, "minecraft:stone_bricks", trackPlacement: false, countAsModified: true, deferFlush: true);
            }
            demo.Blocks.FlushDirtyChunks();
            Physics.SyncTransforms();

            Require(demo.Blocks.Count == 20000, $"20k blocks count expected 20000, got {demo.Blocks.Count}");
            Require(demo.Blocks.NonTerrainBoxCount <= 64, $"20k incremental blocks coalesced to {demo.Blocks.NonTerrainBoxCount} boxes (expected <= 64)");
            Require(physics.Raycast(DemoCoordinates.McToUnityPos(new Vector3(200.5f, 80f, 200.5f)), Vector3.down, out var hit, 25f), "20k coalesced box raycast hit");
            Require(DemoCoordinates.HitCell(hit) == new Vector3Int(200, 67, 200), "20k coalesced box top cell");

            demo.Populate(false);
            Physics.SyncTransforms();
            Require(demo.Blocks.Count == 120, "scene reset after 20k coalescing validation");
        }

        private static void ValidateWorldBoundsWallAndVoidRespawn(LocalSandboxDemo demo, PhysicsScene physics)
        {
            // 150-block outer dirt margin around 5x5 plots [-250, 250) -> [-400, 400)
            Require(physics.Raycast(DemoCoordinates.McToUnityPos(new Vector3(300.5f, 70f, 300.5f)), Vector3.down, out var outerHit, 20f), "outer margin east-south dirt collider");
            Require(DemoCoordinates.HitCell(outerHit) == new Vector3Int(300, 61, 300), "outer margin dirt top y=61");
            Require(physics.Raycast(DemoCoordinates.McToUnityPos(new Vector3(-399.5f, 70f, -399.5f)), Vector3.down, out var minCornerHit, 20f), "outer margin min corner dirt collider");
            Require(DemoCoordinates.HitCell(minCornerHit) == new Vector3Int(-400, 61, -400), "outer margin min corner y=61");

            var walker = demo.GetComponentInChildren<LocalSandboxWalker>();
            Require(walker != null, "walker exists for bounds validation");

            // XZ wall clamps without killing/resetting
            walker.ApplyRemotePose(true, new Vector3(405f, 70f, -405f), false, 0f, 0f);
            walker.EnforceWorldBoundsAndRespawn();
            walker.GetMinecraftPose(out Vector3 clampedPos, out _, out _);
            Require(Mathf.Abs(clampedPos.x - DemoCoordinates.PlayerMaxX) < 0.01f, "XZ max wall clamp");
            Require(Mathf.Abs(clampedPos.z - DemoCoordinates.PlayerMinZ) < 0.01f, "XZ min wall clamp");
            Require(Mathf.Abs(clampedPos.y - 70f) < 0.01f, "XZ wall keeps Y without respawn");

            // Y above -100 does not respawn; Y <= -100 respawns to initial North-facing spawn
            walker.ApplyRemotePose(true, new Vector3(12f, -99.5f, 12f), true, -90f, 15f);
            walker.EnforceWorldBoundsAndRespawn();
            walker.GetMinecraftPose(out Vector3 aboveVoidPos, out _, out _);
            Require(Mathf.Abs(aboveVoidPos.y - (-99.5f)) < 0.01f, "Y=-99.5 does not respawn");

            walker.ApplyRemotePose(true, new Vector3(12f, -100.0f, 12f), true, -90f, 15f);
            walker.EnforceWorldBoundsAndRespawn();
            walker.GetMinecraftPose(out Vector3 respawnedPos, out float respawnedYaw, out float respawnedPitch);
            Require(Vector3.Distance(respawnedPos, new Vector3(100.5f, 63.04f, 114.5f)) < 0.01f, "Y<=-100 respawns to initial spawn");
            Require(Mathf.Abs(Mathf.DeltaAngle(respawnedYaw, -180f)) < 0.01f && Mathf.Abs(respawnedPitch - 8f) < 0.01f, "Y<=-100 respawn faces North");
            Require(!walker.IsFlying, "Y<=-100 respawn clears flying");
        }

        private static void ValidateRightHandedOrientationAndNorthCamera(LocalSandboxDemo demo)
        {
            var walker = demo.GetComponentInChildren<LocalSandboxWalker>();
            Require(walker != null, "walker exists for orientation validation");
            walker.ResetPose();

            // 1. Initial camera spawns south of Plot 8 facing due North (mcYaw = -180, HUD azimuth 0 / 北)
            Require(DemoCoordinates.Cell(walker.transform.position) == new Vector3Int(100, 63, 114), "initial spawn cell (100, 63, 114)");
            walker.GetMinecraftPose(out Vector3 initMcPos, out float initMcYaw, out float initMcPitch);
            Require(Vector3.Distance(initMcPos, new Vector3(100.5f, 63.04f, 114.5f)) < 0.01f, "initial spawn exact pos");
            Require(Mathf.Abs(Mathf.DeltaAngle(initMcYaw, -180f)) < 0.01f, "initial camera yaw is -180 (North)");
            Require(Mathf.Abs(initMcPitch - 8f) < 0.01f, "initial camera pitch is 8");
            Vector3 initMcFwd = DemoCoordinates.UnityToMcDir(walker.transform.forward);
            Require(Vector3.Dot(initMcFwd, Vector3.back) > 0.999f, "initial forward is McRemote -Z (North)");
            demo.BuildMcRemoteHudLines(out _, out string initHud);
            Require(initHud.Contains("#北#") || initHud.Contains("#N#"), "initial HUD shows North: " + initHud);

            // 2. Right-handed screen projection checks for all 4 cardinal headings around Plot 4 center (0.5, 63.04, 0.5)
            demo.View.aspect = 16f / 9f;
            Vector3 pivot = new Vector3(0.5f, 63.04f, 0.5f);
            Vector3 eyeMc = pivot + Vector3.up * 1.6f;

            var cardinalCases = new[]
            {
                (mcYaw: -180f, name: "North", expectedJa: "#北#", expectedEn: "#N#", expectedDir: new Vector3(0f, 0f, -1f), expectedMcRight: new Vector3(1f, 0f, 0f)),
                (mcYaw: -90f,  name: "East",  expectedJa: "#東#", expectedEn: "#E#", expectedDir: new Vector3(1f, 0f, 0f),  expectedMcRight: new Vector3(0f, 0f, 1f)),
                (mcYaw: 0f,    name: "South", expectedJa: "#南#", expectedEn: "#S#", expectedDir: new Vector3(0f, 0f, 1f),  expectedMcRight: new Vector3(-1f, 0f, 0f)),
                (mcYaw: 90f,   name: "West",  expectedJa: "#西#", expectedEn: "#W#", expectedDir: new Vector3(-1f, 0f, 0f), expectedMcRight: new Vector3(0f, 0f, -1f)),
            };

            foreach (var c in cardinalCases)
            {
                walker.ApplyRemotePose(true, pivot, true, c.mcYaw, 0f);
                walker.GetMinecraftPose(out Vector3 roundPos, out float roundYaw, out float roundPitch);
                Require(Vector3.Distance(roundPos, pivot) < 0.001f, c.name + " pose pos roundtrip");
                Require(Mathf.Abs(Mathf.DeltaAngle(roundYaw, c.mcYaw)) < 0.01f, c.name + " pose yaw roundtrip");
                Require(Mathf.Abs(roundPitch) < 0.01f, c.name + " pose pitch roundtrip");

                Vector3 actualMcDir = DemoCoordinates.UnityToMcDir(demo.View.transform.forward);
                Require(Vector3.Distance(actualMcDir, c.expectedDir) < 0.001f, c.name + " direction vector " + actualMcDir);
                Vector3 actualMcRight = DemoCoordinates.UnityToMcDir(demo.View.transform.right);
                Require(Vector3.Distance(actualMcRight, c.expectedMcRight) < 0.001f, c.name + " right vector " + actualMcRight);

                demo.BuildMcRemoteHudLines(out _, out string hudLine);
                Require(hudLine.Contains(c.expectedJa) || hudLine.Contains(c.expectedEn), c.name + " HUD compass: " + hudLine);

                Vector3 unityFrontRight = DemoCoordinates.McToUnityPos(eyeMc + c.expectedDir * 10f + c.expectedMcRight * 4f);
                Vector3 unityFrontLeft = DemoCoordinates.McToUnityPos(eyeMc + c.expectedDir * 10f - c.expectedMcRight * 4f);
                Vector3 vpRight = demo.View.WorldToViewportPoint(unityFrontRight);
                Vector3 vpLeft = demo.View.WorldToViewportPoint(unityFrontLeft);
                Require(vpRight.z > 0f && vpRight.x > 0.55f, c.name + " right target must appear on right of screen: " + vpRight);
                Require(vpLeft.z > 0f && vpLeft.x < 0.45f, c.name + " left target must appear on left of screen: " + vpLeft);
            }

            // 3. Oblique yaw/pitch forward vector must match (-sin(yaw)*cos(pitch), -sin(pitch), cos(yaw)*cos(pitch))
            float testYaw = -135f;
            float testPitch = 25f;
            walker.ApplyRemotePose(true, pivot, true, testYaw, testPitch);
            Vector3 obliqueActual = DemoCoordinates.UnityToMcDir(demo.View.transform.forward);
            float yr = testYaw * Mathf.Deg2Rad;
            float pr = testPitch * Mathf.Deg2Rad;
            Vector3 obliqueExpected = new Vector3(-Mathf.Sin(yr) * Mathf.Cos(pr), -Mathf.Sin(pr), Mathf.Cos(yr) * Mathf.Cos(pr));
            Require(Vector3.Distance(obliqueActual, obliqueExpected) < 0.001f, "oblique direction formula match");

            // 4. Plot labels and +Z South guide line colors/orientation
            Color expectedPaleGreen = new Color(.85f, .9f, .75f);
            var generatedRoot = demo.transform.Find("Local demo (generated)");
            Require(generatedRoot != null, "generated root exists");
            for (int i = 0; i < DemoCoordinates.PlotCount; i++)
            {
                var labelObj = generatedRoot.Find($"PlotLabel_{i}");
                Require(labelObj != null, $"PlotLabel_{i} exists");
                var tm = labelObj.GetComponent<TextMesh>();
                Require(tm != null && Vector4.Distance(tm.color, expectedPaleGreen) < 0.01f, $"PlotLabel_{i} is pale green");
                Require(Quaternion.Angle(labelObj.rotation, Quaternion.identity) < 0.01f, $"PlotLabel_{i} faces South (readable when looking North)");
            }
            var origin12Z = generatedRoot.Find("Origin 12 +Z");
            Require(origin12Z != null, "Origin 12 +Z guide exists");
            var lr = origin12Z.GetComponent<LineRenderer>();
            Require(lr != null && lr.GetPosition(1).z < -40f, "Origin 12 +Z points South (-uZ)");

            walker.ResetPose();
        }

        // -executeMethod ...DemoEditor.CapturePreview -demoPreview /absolute/path.png
        public static void CapturePreview()
        {
            CheckPipeline();
            var scene = EditorSceneManager.NewPreviewScene();
            RenderTexture target = null;
            Texture2D image = null;
            var previousTarget = RenderTexture.active;
            try
            {
                var root = new GameObject("Preview");
                SceneManager.MoveGameObjectToScene(root, scene);
                var demo = root.AddComponent<LocalSandboxDemo>();
                demo.Build();
                demo.View.scene = scene;
                demo.View.transform.position = DemoCoordinates.McToUnityPos(new Vector3(100.5f, 90f, 145f));
                demo.View.transform.LookAt(DemoCoordinates.McToUnityPos(new Vector3(100.5f, 66f, 97f)));
                target = new RenderTexture(1440, 900, 24);
                demo.View.targetTexture = target;
                demo.View.Render();
                RenderTexture.active = target;
                image = new Texture2D(1440, 900, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, 1440, 900), 0, 0);
                image.Apply();
                var args = Environment.GetCommandLineArgs();
                int flag = Array.IndexOf(args, "-demoPreview");
                if (flag < 0 || flag + 1 >= args.Length) throw new ArgumentException("-demoPreview <path.png> が必要です。");
                File.WriteAllBytes(args[flag + 1], image.EncodeToPNG());
                Debug.Log("LOCAL_SANDBOX_PREVIEW_SAVED: " + args[flag + 1]);
            }
            finally
            {
                RenderTexture.active = previousTarget;
                if (image != null) UnityEngine.Object.DestroyImmediate(image);
                if (target != null) { target.Release(); UnityEngine.Object.DestroyImmediate(target); }
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static void EnsureLinearFogShaderStripping()
        {
            var settings = GraphicsSettings.GetGraphicsSettings();
            if (settings == null) return;
            var so = new SerializedObject(settings);
            var stripping = so.FindProperty("m_FogStripping");
            var keepLinear = so.FindProperty("m_FogKeepLinear");
            var keepExp = so.FindProperty("m_FogKeepExp");
            var keepExp2 = so.FindProperty("m_FogKeepExp2");
            bool changed = false;
            if (stripping != null && stripping.intValue != 1) { stripping.intValue = 1; changed = true; }
            if (keepLinear != null && keepLinear.intValue != 1) { keepLinear.intValue = 1; changed = true; }
            if (keepExp != null && keepExp.intValue != 0) { keepExp.intValue = 0; changed = true; }
            if (keepExp2 != null && keepExp2.intValue != 0) { keepExp2.intValue = 0; changed = true; }
            if (changed)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }
        }

        private static void ValidateDayNightAndLighting(LocalSandboxDemo demo)
        {
            // Clock mapping and wrap
            DemoDayNight.TickToClockHm(0f, out int h0, out int m0);
            Require(h0 == 6 && m0 == 0, $"tick 0 clock expected 06:00, got {h0:D2}:{m0:D2}");
            DemoDayNight.TickToClockHm(1000f, out int h1, out int m1);
            Require(h1 == 7 && m1 == 0, $"tick 1000 clock expected 07:00, got {h1:D2}:{m1:D2}");
            DemoDayNight.TickToClockHm(6000f, out int h6, out int m6);
            Require(h6 == 12 && m6 == 0, $"tick 6000 clock expected 12:00, got {h6:D2}:{m6:D2}");
            DemoDayNight.TickToClockHm(12000f, out int h12, out int m12);
            Require(h12 == 18 && m12 == 0, $"tick 12000 clock expected 18:00, got {h12:D2}:{m12:D2}");
            DemoDayNight.TickToClockHm(18000f, out int h18, out int m18);
            Require(h18 == 0 && m18 == 0, $"tick 18000 clock expected 00:00, got {h18:D2}:{m18:D2}");
            Require(Mathf.Abs(DemoDayNight.WrapTick(-1000f) - 23000f) < 0.01f, "negative tick wrap");
            Require(Mathf.Abs(DemoDayNight.WrapTick(25000f) - 1000f) < 0.01f, "overflow tick wrap");

            // 55 deg southern culmination for sun at noon and moon at midnight
            float elevRad = DemoDayNight.CulminationAltitudeDeg * Mathf.Deg2Rad;
            var noonSample = DemoDayNight.SampleSky(DemoDayNight.TickNoon);
            Require(Mathf.Abs(noonSample.McSunDir.y - Mathf.Sin(elevRad)) < 0.001f &&
                    Mathf.Abs(noonSample.McSunDir.z - Mathf.Cos(elevRad)) < 0.001f,
                    "noon sun 55 deg southern culmination");
            var nightSample = DemoDayNight.SampleSky(DemoDayNight.TickNight);
            Require(Mathf.Abs(nightSample.McMoonDir.y - Mathf.Sin(elevRad)) < 0.001f &&
                    Mathf.Abs(nightSample.McMoonDir.z - Mathf.Cos(elevRad)) < 0.001f,
                    "midnight moon 55 deg southern culmination");

            // 20-tick shadow quantization while running
            var qState = new DemoDayNightState { Tick = 1019.5f, IsRunning = true, ForceShadowSync = false };
            Require(Mathf.Abs(qState.QuantizeShadowTick() - 1000f) < 0.01f, "shadow tick quantizes down to 20-tick step");
            qState.Tick = 1020.0f;
            Require(Mathf.Abs(qState.QuantizeShadowTick() - 1020f) < 0.01f, "shadow tick advances at 20-tick boundary");

            // Shadow distance, pixel lights, linear fog, and shadow casting exclusions
            Require(QualitySettings.shadowDistance >= 200f, $"shadowDistance expected >= 200, got {QualitySettings.shadowDistance}");
            Require(QualitySettings.pixelLightCount >= 6, $"pixelLightCount expected >= 6, got {QualitySettings.pixelLightCount}");
            Require(RenderSettings.fog && RenderSettings.fogMode == FogMode.Linear, "linear fog enabled");

            var generatedRoot = demo.transform.Find("Local demo (generated)");
            Require(generatedRoot != null, "generated root exists for shadow check");
            var plotLabel0 = generatedRoot.Find("PlotLabel_0");
            Require(plotLabel0 != null && plotLabel0.GetComponent<Renderer>().shadowCastingMode == ShadowCastingMode.Off,
                "PlotLabel_0 shadow casting off");
            foreach (var r in demo.GetComponentsInChildren<Renderer>(true))
            {
                if (r.gameObject.name == "Grass top")
                {
                    Require(r.shadowCastingMode == ShadowCastingMode.Off, "Grass top shadow casting off");
                    break;
                }
            }

            // Vanilla alignment: unstable TNT emits NO light and NO _EMISSION; only sea_lantern glows at night
            Material unstableTntMat = null;
            Material lanternMat = null;
            demo.Blocks.Clear();
            var tntCell = new Vector3Int(100, 64, 108);
            demo.Blocks.ApplyBox(tntCell, tntCell, "minecraft:tnt", unstable: true, trackPlacement: false, countAsModified: true);
            foreach (var r in demo.GetComponentsInChildren<Renderer>(true))
            {
                if (r.gameObject.name == "minecraft:tnt") unstableTntMat = r.sharedMaterial;
            }
            Require(unstableTntMat != null && !unstableTntMat.IsKeywordEnabled("_EMISSION"), "unstable TNT has no _EMISSION keyword");

            demo.SetTimeOfDay(DemoDayNight.TickNight, isRunning: false);
            int activeWithOnlyTnt = 0;
            foreach (var pt in demo.NightGlowLights)
            {
                if (pt != null && pt.enabled && pt.intensity > 0f) activeWithOnlyTnt++;
            }
            Require(activeWithOnlyTnt == 0, $"unstable TNT must activate 0 PointLights at night, got {activeWithOnlyTnt}");

            var lanternCell = new Vector3Int(102, 64, 108);
            demo.Blocks.ApplyBox(lanternCell, lanternCell, "minecraft:sea_lantern", trackPlacement: false, countAsModified: true);
            foreach (var r in demo.GetComponentsInChildren<Renderer>(true))
            {
                if (r.gameObject.name == "minecraft:sea_lantern") lanternMat = r.sharedMaterial;
            }
            Require(lanternMat != null && lanternMat.IsKeywordEnabled("_EMISSION"), "sea_lantern has _EMISSION enabled");

            demo.SetTimeOfDay(DemoDayNight.TickNoon, isRunning: false);
            float noonEm = lanternMat.GetColor("_EmissionColor").maxColorComponent;
            int activeAtNoon = 0;
            foreach (var pt in demo.NightGlowLights)
            {
                if (pt != null && pt.enabled && pt.intensity > 0f) activeAtNoon++;
            }
            Require(activeAtNoon == 0, $"sea_lantern must activate 0 PointLights at noon, got {activeAtNoon}");

            demo.SetTimeOfDay(DemoDayNight.TickNight, isRunning: false);
            float nightEm = lanternMat.GetColor("_EmissionColor").maxColorComponent;
            Require(nightEm > noonEm * 3f, $"sea_lantern night emission ({nightEm}) must exceed noon ({noonEm}) * 3");
            int activeWithLantern = 0;
            foreach (var pt in demo.NightGlowLights)
            {
                if (pt != null && pt.enabled && pt.intensity > 0f) activeWithLantern++;
            }
            Require(activeWithLantern == 1, $"expected 1 active PointLight for nearby sea_lantern, got {activeWithLantern}");

            // Localization non-empty check across all 12 locales
            foreach (string s in DemoText.EnumerateAllStringsForValidation())
            {
                Require(!string.IsNullOrEmpty(s), "localized string must not be empty");
            }

            // Restore defaults
            demo.Populate(false);
            demo.SetTimeOfDay(DemoDayNight.DefaultStartTick, isRunning: true);
        }

        private static void ValidateTouchControls(LocalSandboxDemo demo)
        {
            Require(!demo.TouchControlsEnabled && demo.ShowBottomPanels && !demo.ShowVirtualTouchPads, "initial touch state off with panels visible");

            demo.SetTouchControlsEnabled(true);
            Require(demo.TouchControlsEnabled && !demo.HudExpanded && !demo.ShowBottomPanels && demo.ShowVirtualTouchPads, "touch on auto-collapses panels and shows pads");

            var viewports = new[]
            {
                (w: 1280f, h: 720f),
                (w: 1024f, h: 768f),
                (w: 768f, h: 1024f),
                (w: 390f, h: 844f)
            };
            foreach (var vp in viewports)
            {
                demo.ComputeTouchControlRects(
                    vp.w, vp.h, 74f,
                    out Rect dpadOuter, out _, out _, out _, out _, out _,
                    out Rect jumpBtn, out Rect flyBtn, out Rect descendBtn, out Rect actionsHit);
                Require(jumpBtn.width >= 50f && jumpBtn.height >= 50f, $"jump touch target >= 50px at {vp.w}x{vp.h}");
                Require(descendBtn.width >= 50f && descendBtn.height >= 50f, $"descend touch target >= 50px at {vp.w}x{vp.h}");
                Require(flyBtn.height >= 44f, $"fly touch target >= 44px at {vp.w}x{vp.h}");
                Require(!dpadOuter.Overlaps(actionsHit), $"dpad and action pads must not overlap at {vp.w}x{vp.h}");
                Require(dpadOuter.xMin >= 18f && dpadOuter.yMax <= vp.h - 20f, $"dpad within thumb-safe bounds at {vp.w}x{vp.h}");
                Require(actionsHit.xMax <= vp.w - 14f && actionsHit.yMax <= vp.h - 16f, $"actions within thumb-safe bounds at {vp.w}x{vp.h}");
                if (vp.w >= 768f)
                {
                    Require(dpadOuter.xMin >= 40f && actionsHit.xMax <= vp.w - 36f, $"tablet thumb inset applied at {vp.w}x{vp.h}");
                }
            }

            var walker = demo.GetComponentInChildren<LocalSandboxWalker>();
            Require(walker != null, "walker exists for touch validation");
            walker.ResetPose();
            Physics.SyncTransforms();

            walker.GetMinecraftPose(out Vector3 startPos, out float startYaw, out float startPitch);
            Require(Mathf.Abs(Mathf.DeltaAngle(startYaw, -180f)) < 0.01f && Mathf.Abs(startPitch - 8f) < 0.01f, "touch test start pose");

            // Forward virtual movement advances North (-mcZ)
            walker.SetVirtualInput(0f, 1f, false, false, false);
            walker.StepWithInput(0.25f, 0f, 0f, false, false, false, false);
            walker.GetMinecraftPose(out Vector3 movedPos, out _, out _);
            Require(movedPos.z < startPos.z - 0.5f, $"virtual forward moves north ({startPos.z} -> {movedPos.z})");

            // Grounded virtual jump initiates upward motion
            walker.ClearVirtualInput();
            walker.StepWithInput(0.05f, 0f, 0f, false, false, false, false);
            walker.GetMinecraftPose(out Vector3 groundedPos, out _, out _);
            walker.SetVirtualInput(0f, 0f, false, true, false);
            walker.StepWithInput(0.10f, 0f, 0f, false, false, false, false);
            walker.GetMinecraftPose(out Vector3 jumpedPos, out _, out _);
            Require(jumpedPos.y > groundedPos.y + 0.1f, $"virtual jump lifts player ({groundedPos.y} -> {jumpedPos.y})");

            // Flight toggle + ascend / descend
            walker.ClearVirtualInput();
            walker.ToggleFlying();
            Require(walker.IsFlying, "touch toggle enables flying");
            walker.GetMinecraftPose(out Vector3 flyStart, out _, out _);
            walker.SetVirtualInput(0f, 0f, true, false, false);
            walker.StepWithInput(0.25f, 0f, 0f, false, false, false, false);
            walker.GetMinecraftPose(out Vector3 ascendedPos, out _, out _);
            Require(ascendedPos.y > flyStart.y + 0.5f, $"virtual ascend raises Y ({flyStart.y} -> {ascendedPos.y})");

            walker.SetVirtualInput(0f, 0f, false, false, true);
            walker.StepWithInput(0.25f, 0f, 0f, false, false, false, false);
            walker.GetMinecraftPose(out Vector3 descendedPos, out _, out _);
            Require(descendedPos.y < ascendedPos.y - 0.5f, $"virtual descend lowers Y ({ascendedPos.y} -> {descendedPos.y})");

            // Look drag delta updates yaw and pitch cleanly
            walker.ApplyLookDeltaDegrees(45f, 10f);
            walker.GetMinecraftPose(out _, out float lookedYaw, out float lookedPitch);
            Require(Mathf.Abs(Mathf.DeltaAngle(lookedYaw, -135f)) < 0.05f, $"touch look yaw expected -135, got {lookedYaw}");
            Require(Mathf.Abs(lookedPitch - 18f) < 0.05f, $"touch look pitch expected 18, got {lookedPitch}");

            demo.SetTouchControlsEnabled(false);
            walker.ResetPose();
            Require(!demo.TouchControlsEnabled && demo.HudExpanded && demo.ShowBottomPanels && !demo.ShowVirtualTouchPads, "touch off restores desktop panels");
        }

        private static void EnsureAlwaysIncludedShader(string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) return;

            var settings = GraphicsSettings.GetGraphicsSettings();
            if (settings == null) return;
            var so = new SerializedObject(settings);
            var prop = so.FindProperty("m_AlwaysIncludedShaders");
            if (prop == null) return;

            for (int i = 0; i < prop.arraySize; i++)
            {
                if (prop.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                {
                    return;
                }
            }

            prop.InsertArrayElementAtIndex(prop.arraySize);
            prop.GetArrayElementAtIndex(prop.arraySize - 1).objectReferenceValue = shader;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        private static void CheckPipeline()
        {
            if (GraphicsSettings.defaultRenderPipeline != null)
                throw new InvalidOperationException("この試作は3D (Built-in Render Pipeline)用です。");
        }

        private static void Require(bool condition, string check)
        {
            if (!condition) throw new InvalidOperationException("Local sandbox validation failed: " + check);
        }
    }
}
