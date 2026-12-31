using System;
using System.Collections.Generic;
using System.IO;
using DroneVision;
using RTLTMPro;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// Builds the complete WebGL-optimized Urban Tactical Strike scene for ParamotorFlight:
/// - Custom Paramotor Trike + spinning separated 4-blade rear propeller + Paraglider Wing
/// - Multi-lane Middle Eastern Urban Boulevard (asphalt, crosswalks, curbs, sidewalks, Chinar trees, palms, streetlamps, blue highway signs)
/// - Live boulevard traffic below (Yellow Taxis, White Sedans, Buses)
/// - Flanking 2-5 story Middle Eastern apartment blocks + rooftop satellite dishes/AC + sprawling secondary skyline & Dome/Minaret landmarks
/// - Fortified Enemy Military Base Compounds (Perimeter Walls & Gates, Watchtowers with Crimson Banners, Command Bunker + Radar,
///   6x6 Military Cargo Trucks, Patriot SAM Launchers, Sea Turrets, Billowing Fire/Smoke Plumes, Pulsing Red Target Reticles)
/// - Distant Zagros/Alborz Arid Mountain Horizon Panorama
/// - Naval Steering-Wheel CV + Keyboard + Touch controls & Persian RTL HUD
/// </summary>
public static class ParamotorSceneBuilder
{
    private const string ScenePath = "Assets/Scenes/ParamotorGame.unity";
    private const string MatDir = "Assets/Materials";
    private const string PrefabDir = "Assets/Prefabs";
    private const string UiDir = "Assets/UI";
    private const string EnvDir = "Assets/Models/Environment";
    private const string CityDir = "Assets/Models/UrbanCity";
    private const string CityTexDir = "Assets/Models/UrbanCity/Textures";
    private const string MilDir = "Assets/Models/MilitaryBase";
    private const string MilTexDir = "Assets/Models/MilitaryBase/Textures";
    private const string ModernMilDir = "Assets/Models/MilitaryBase/Modern";
    private const string ModernMilTexDir = "Assets/Models/MilitaryBase/Modern/Textures";
    private const string SteppeDir = "Assets/Models/SteppePlain";
    private const string SteppeTexDir = "Assets/Models/SteppePlain/Textures";

    private const float FlightAltitudeY = 12.0f;
    private const float ChunkLength = 60f;
    private const int RearStartChunkCount = 3; // 180m real sculpted steppe terrain & oak groves behind player for front Start camera!
    private const int ChunkCount = 9;          // 540m seamless endless golden-hour steppe corridor!
    private const float RoadWidthScale = 1.65f; // Widens Tehran_Road_20m to a grand 4-lane boulevard (~18m asphalt + wide sidewalks)
    private const float RoadOffsetY = 1.00f;    // Places asphalt surface cleanly at Y = 0.00m and sidewalks at Y = +0.18m
    private const float SidewalkY = 0.18f;

    [MenuItem("Paramotor/Build Complete Scene")]
    public static void BuildCompleteScene()
    {
        EnsureDir(MatDir);
        EnsureDir(PrefabDir);
        EnsureDir(UiDir);
        EnsureDir(EnvDir);
        EnsureDir("Assets/Scenes");

        // 1. Apply WebGL optimizations & ensure Normal maps, foliage alpha, & wrap modes are configured first
        WebGLOptimizer.ApplyAllOptimizations();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        // 2. Generate crisp procedural UI, tactical reticle, golden-hour skybox, urban ground & soft puff textures
        Sprite wheelSprite = CreateSteeringWheelSprite($"{UiDir}/SteeringWheel_Icon.png", 256);
        Sprite panelSprite = CreateRoundedPanelSprite($"{UiDir}/RoundedPanel.png", 64);
        Texture2D targetReticleTex = CreateTargetReticleTexture($"{UiDir}/TargetReticle.png", 256);
        Texture2D urbanGroundTex = CreateUrbanGroundTexture($"{EnvDir}/UrbanGround_Albedo.png", 512);
        Texture2D softPuffTex = CreateSoftPuffTexture("Assets/VFX/Textures/SoftSmokePuff.png", 128);
        CreateGoldenSteppeSkyboxTexture($"{MatDir}/GoldenSteppe_Panoramic.png", 1024, 512);

        // Apply WebGL overrides to newly generated textures & reload live asset handles
        WebGLOptimizer.OptimizeTexturesForWebGL();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        wheelSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiDir}/SteeringWheel_Icon.png");
        panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiDir}/RoundedPanel.png");
        targetReticleTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{UiDir}/TargetReticle.png");
        urbanGroundTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{EnvDir}/UrbanGround_Albedo.png");
        softPuffTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/VFX/Textures/SoftSmokePuff.png");

        // 3. Build URP Lit PBR Materials (ALL GPU-instanced for WebGL batching!)
        var mats = BuildAllMaterials(urbanGroundTex, targetReticleTex, softPuffTex);

        // 4. Lightweight Procedural Coin Mesh
        Mesh coinMesh = BuildEnergyCoinMesh($"{EnvDir}/EnergyCoinMesh.asset");

        // 5. Create New Scene & Sunlit Hazy Middle Eastern Urban Lighting / Skybox
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SetupUrbanDaylightAndSky();

        // 6. Core Managers Hierarchy
        GameObject managersRoot = new GameObject("GameSystems");
        GameManager gameManager = managersRoot.AddComponent<GameManager>();
        DifficultyManager difficultyManager = managersRoot.AddComponent<DifficultyManager>();
        WorldMovementManager worldMovement = managersRoot.AddComponent<WorldMovementManager>();
        GameAudioController audioController = managersRoot.AddComponent<GameAudioController>();
        WireAudioClips(audioController);

        // 7. DroneVision Computer-Vision Steering Wheel Rig (exact Naval game steeringWheelMode = true!)
        GameObject visionObj = new GameObject("DroneVisionRig");
        DroneVisionInput vision = visionObj.AddComponent<DroneVisionInput>();
        vision.steeringWheelMode = true;
        vision.model = "lite";
        vision.modelDelegate = "CPU";
        vision.numPoses = 3;
        vision.maxFps = 18;
        vision.autoPreview = true;
        vision.previewMode = PreviewMode.Lobby;
        vision.previewCorner = PreviewCorner.BottomLeft;
        vision.mergeKeyboard = true;
        vision.keyboardFallback = false;

        // 8. Build Paramotor Player (with spinning separated 4-blade rear propeller & regenerating health!)
        GameObject playerObj = BuildParamotorPlayer(
            mats, gameManager, worldMovement, audioController,
            out ParamotorController paramotorCtrl,
            out ShieldController shieldCtrl,
            out SpeedPowerUpController speedCtrl,
            out ParamotorInteraction interaction,
            out PlayerHealthController healthCtrl);

        // 8b. Realistic Layered Outdoor Steppe & Flight Environment Audio (3D distant echoes + dynamic airflow!)
        EnvironmentAudioController envAudio = managersRoot.AddComponent<EnvironmentAudioController>();
        envAudio.Configure(
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/steppe_wind_loop.ogg"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/flight_airflow_loop.ogg"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/distant_combat_amb.mp3"),
            null,
            worldMovement,
            paramotorCtrl);

        // 8c. Dual-Channel Crossfading Music (Golden-Hour Home Menu Theme <-> Cinematic Tactical Action Flight Music!)
        string homeMusicPath = "Assets/Resources/Music/Home_Menu_Theme.mp3";
        string gameMusicPath = "Assets/Resources/Music/Gameplay_Action_Theme.mp3";
        EnsureMusicAudioPreloaded(homeMusicPath);
        EnsureMusicAudioPreloaded(gameMusicPath);
        AudioClip homeMusicClip = AssetDatabase.LoadAssetAtPath<AudioClip>(homeMusicPath);
        AudioClip gameMusicClip = AssetDatabase.LoadAssetAtPath<AudioClip>(gameMusicPath);
        Debug.Log($"[ParamotorSceneBuilder] Wired Music Clips | Home={(homeMusicClip != null ? $"{homeMusicClip.length:F1}s/{homeMusicClip.channels}ch/{homeMusicClip.frequency}Hz/{homeMusicClip.loadState}" : "NULL")} | Gameplay={(gameMusicClip != null ? $"{gameMusicClip.length:F1}s/{gameMusicClip.channels}ch/{gameMusicClip.frequency}Hz/{gameMusicClip.loadState}" : "NULL")}");
        GameMusicController musicCtrl = managersRoot.AddComponent<GameMusicController>();
        musicCtrl.Configure(homeMusicClip, gameMusicClip);

        // 9. Camera Rig (Hero Urban Start Camera -> Cinematic Bezier Arc Glide -> Chase Camera!)
        GameObject gameplayCamPoint = new GameObject("GameplayCameraPoint");
        gameplayCamPoint.transform.position = new Vector3(0f, FlightAltitudeY + 3.15f, -7.6f);
        gameplayCamPoint.transform.rotation = Quaternion.Euler(11.5f, 0f, 0f);

        GameObject camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        Camera cam = camObj.AddComponent<Camera>();
        cam.fieldOfView = 62f;
        cam.nearClipPlane = 0.2f;
        cam.farClipPlane = 820f;
        var urpCam = camObj.AddComponent<UniversalAdditionalCameraData>();
        urpCam.renderPostProcessing = true;
        urpCam.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        urpCam.requiresColorOption = CameraOverrideOption.Off;
        urpCam.requiresDepthOption = CameraOverrideOption.Off;
        camObj.AddComponent<AudioListener>();

        // Lightweight WebGL-safe ACES Filmic Color Grading Volume (single LUT pass -> crisp photorealistic daylight contrast!)
        SetupFilmicPostVolume();

        // Hero Close-Up Front Ground Showcase angle on Steppe_StartChunk:
        // frames the grounded Paramotor Trike + crew boldly on the LEFT AND the laid-down paraglider canopy resting on the runway behind it,
        // leaving the right side cleanly open for the Persian Start UI card!
        camObj.transform.position = new Vector3(2.85f, 2.25f, 4.75f);
        camObj.transform.LookAt(new Vector3(-1.30f, 1.10f, -0.90f));

        ParamotorCameraController camCtrl = camObj.AddComponent<ParamotorCameraController>();
        camCtrl.Configure(paramotorCtrl, cam);
        CameraTransitionController camTransition = camObj.AddComponent<CameraTransitionController>();
        camTransition.Configure(gameplayCamPoint.transform, camCtrl, gameManager, playerObj.transform);

        speedCtrl.Configure(worldMovement, gameManager, camCtrl, playerObj.transform.Find("SpeedLinesVFX")?.GetComponent<ParticleSystem>());
        healthCtrl.Configure(shieldCtrl, difficultyManager, gameManager, audioController, camCtrl);
        interaction.Configure(shieldCtrl, gameManager, audioController, camCtrl,
            GameObject.Find("HitExplosionVFX")?.GetComponent<ParticleSystem>());

        // 10. Build Distant Arid Mountain Range & Horizon City Backdrop (anchored ahead of camera!)
        BuildMountainHorizonBackdrop(camObj.transform, mats);

        // 11. Build Reusable Gameplay & Urban Prefabs
        GameObject coinPrefab = BuildCoinPrefab(coinMesh, mats.Coin);
        GameObject obstaclePrefab = BuildBombBalloonPrefab(mats.BalloonRed, mats.BombBox, mats.RigLines);
        GameObject shieldPrefab = BuildShieldBalloonPrefab(mats.BalloonBlue, mats.ShieldBox, mats.RigLines);
        GameObject boostPrefab = BuildBoostCarrierPrefab(mats.Carrier, mats.BoostBox, mats.RigLines);
        GameObject airDefensePrefab = BuildPatriotAirDefensePrefab(mats.Patriot, mats.PatriotTractor, mats.Missile, mats.TrailSmoke);

        var urbanPrefabs = BuildUrbanAndMilitaryPrefabs(mats);

        // 11b. Peaceful sky (no military gunship flyby!)

        // 12. Build Reusable Start Airstrip Chunk Prefab (Assets/Prefabs/Steppe_StartChunk.prefab) + Recycled Steppe Chunks!
        GameObject worldRoot = new GameObject("WorldChunks");
        ChunkManager chunkManager = worldRoot.AddComponent<ChunkManager>();
        WorldChunk[] chunkArr = new WorldChunk[ChunkCount];

        GameObject startChunkPrefabGo = BuildStartChunkPrefab(urbanPrefabs, mats);
        WorldChunk startChunkInstWc = null;

        for (int i = 0; i < ChunkCount; i++)
        {
            int zSlot = i - RearStartChunkCount; // -3, -2, -1, 0 (Steppe_StartChunk!), +1, +2, +3, +4, +5
            if (zSlot == 0 && startChunkPrefabGo != null)
            {
                GameObject startInst = (GameObject)PrefabUtility.InstantiatePrefab(startChunkPrefabGo, worldRoot.transform);
                startInst.name = "Steppe_StartChunk";
                startInst.transform.position = Vector3.zero;
                startChunkInstWc = startInst.GetComponent<WorldChunk>();
                chunkArr[i] = startChunkInstWc;
                continue;
            }

            bool hasEnemyCompound = (i % 2 == 1);
            float compoundSide = (i == 3) ? -1f : +1f;

            chunkArr[i] = BuildUrbanWorldChunk(
                $"UrbanChunk_{i:00}",
                new Vector3(0f, 0f, zSlot * ChunkLength),
                worldRoot.transform,
                urbanPrefabs, mats,
                coinPrefab, obstaclePrefab, shieldPrefab, boostPrefab, airDefensePrefab,
                hasEnemyCompound, compoundSide,
                seed: 200 + i * 41);
        }

        // Standby replacement steppe chunk swapped in seamlessly once the one-shot Steppe_StartChunk scrolls behind the player!
        WorldChunk startReplacementWc = BuildUrbanWorldChunk(
            "UrbanChunk_StartReplacement",
            new Vector3(0f, 0f, -999f),
            worldRoot.transform,
            urbanPrefabs, mats,
            coinPrefab, obstaclePrefab, shieldPrefab, boostPrefab, airDefensePrefab,
            hasEnemyCompound: false, compoundSide: 1f,
            seed: 555);
        startReplacementWc.gameObject.SetActive(false);

        // 12b. Build Reusable Final/Finish Landing Chunk Prefab (Assets/Prefabs/Steppe_FinishChunk.prefab) & Pre-Instantiate Inactive for Zero-Stutter WebGL!
        GameObject finishChunkPrefabGo = BuildFinishChunkPrefab(urbanPrefabs, mats, coinPrefab, softPuffTex);
        WorldChunk finishPrefabWc = finishChunkPrefabGo != null ? finishChunkPrefabGo.GetComponent<WorldChunk>() : null;
        WorldChunk finishInstWc = null;
        if (finishChunkPrefabGo != null)
        {
            GameObject finishInst = (GameObject)PrefabUtility.InstantiatePrefab(finishChunkPrefabGo, worldRoot.transform);
            finishInst.name = "Steppe_FinishChunk";
            finishInst.transform.position = new Vector3(0f, 0f, (ChunkCount - RearStartChunkCount) * ChunkLength);
            finishInst.SetActive(false);
            finishInstWc = finishInst.GetComponent<WorldChunk>();
        }
        chunkManager.Configure(
            chunkArr, playerObj.transform, worldMovement, difficultyManager,
            finishInstWc, finishPrefabWc, finishDistance: 720f,
            startInstance: startChunkInstWc, startReplacement: startReplacementWc);

        // 12c. Build Reusable Enemy Machine Gun Vehicle Prefab (Assets/Prefabs/Enemy_MGVehicle.prefab) & Pre-Instantiate Inactive!
        GameObject mgVehiclePrefab = BuildEnemyMGVehiclePrefab(mats);
        if (mgVehiclePrefab != null)
        {
            GameObject bossInst = (GameObject)PrefabUtility.InstantiatePrefab(mgVehiclePrefab);
            bossInst.name = "Enemy_MGVehicle_Boss";
            bossInst.transform.position = new Vector3(0f, 0.04f, 95f);
            bossInst.SetActive(false);
        }

        // 13. Build Complete Persian RTL UI Canvas (with Difficulty & Time Selectors, Health Bar, Countdown Timer & Victory Panel)
        BuildPersianUI(
            wheelSprite, panelSprite,
            gameManager, difficultyManager, worldMovement, paramotorCtrl, shieldCtrl, speedCtrl, camTransition, audioController, chunkManager, healthCtrl);

        // 14. Save Scene & Configure Build Settings
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[ParamotorSceneBuilder] Built complete Urban Tactical Strike WebGL scene: {ScenePath}");
    }

    public static void BuildAndVerify()
    {
        BuildCompleteScene();

        string outDir = @"C:\Users\Nima\.gemini\antigravity\brain\ec14e33e-5ce7-4113-b983-1a2b7359f6f5\scratch\unity_verify";
        Directory.CreateDirectory(outDir);

        Camera cam = Camera.main;
        if (cam != null)
        {
            Canvas canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            GameObject startP = canvas != null ? canvas.transform.Find("StartPanel")?.gameObject : null;
            GameObject hudP = canvas != null ? canvas.transform.Find("HudPanel")?.gameObject : null;
            GameObject shieldB = hudP != null ? hudP.transform.Find("ShieldBadge")?.gameObject : null;
            GameObject boostB = hudP != null ? hudP.transform.Find("BoostBadge")?.gameObject : null;

            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 2.0f;
                Canvas.ForceUpdateCanvases();
            }

            // Pre-simulate war-zone fire, smoke plumes & embers so Edit-mode verification screenshots show live battle atmosphere!
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
            {
                string n = ps.gameObject.name;
                if (n.Contains("Fire") || n.Contains("Smoke") || n.Contains("BattleAsh"))
                    ps.Simulate(2.2f, true, true);
            }

            // 1. Start Showcase View WITH Persian Start Menu UI (Grounded on Steppe_StartChunk with wing laid down behind trike!)
            CaptureCameraToPng(cam, Path.Combine(outDir, "urban_start_ui.png"), 1280, 720);

            // 2. Start Showcase View pure 3D + Side-3/4 Inspection of Grounded Trike & Laid-Down Paraglider Wing!
            if (canvas != null) canvas.gameObject.SetActive(false);
            CaptureCameraToPng(cam, Path.Combine(outDir, "urban_start_3d.png"), 1280, 720);

            Vector3 savedStartCamPos = cam.transform.position;
            Quaternion savedStartCamRot = cam.transform.rotation;
            cam.transform.position = new Vector3(5.6f, 2.35f, -1.65f);
            cam.transform.LookAt(new Vector3(0f, 0.85f, -1.45f));
            CaptureCameraToPng(cam, Path.Combine(outDir, "start_ground_side.png"), 1280, 720);
            cam.transform.SetPositionAndRotation(savedStartCamPos, savedStartCamRot);

            // Temporarily elevate ParamotorPlayer to cruise flight altitude & inflate canopy for mid-flight Chase previews!
            ParamotorController playerCtrl = UnityEngine.Object.FindFirstObjectByType<ParamotorController>();
            if (playerCtrl != null)
            {
                playerCtrl.transform.position = new Vector3(0f, FlightAltitudeY, 0f);
                playerCtrl.ApplyCanopyPose(1f);
            }

            // 3. Populate combat chunks 1..3 for Chase View & Ground Combat verification (ZERO aerial balloons!)
            WorldChunk[] chunks = UnityEngine.Object.FindObjectsByType<WorldChunk>(FindObjectsSortMode.None);
            foreach (WorldChunk wc in chunks)
            {
                if (wc.transform.position.z >= 30f && wc.transform.position.z <= 210f)
                {
                    ChunkContent cc = wc.GetComponentInChildren<ChunkContent>(true);
                    if (cc != null) cc.ApplyDifficulty(0, 0, false, false);
                    AirDefenseController ad = wc.GetComponentInChildren<AirDefenseController>(true);
                    if (ad != null) ad.gameObject.SetActive(true);
                }
            }

            // 4. Chase Gameplay Camera View (looking down the Middle Eastern urban avenue toward fortified enemy base + mountains!)
            GameObject gp = GameObject.Find("GameplayCameraPoint");
            if (gp != null)
            {
                Vector3 savedPos = cam.transform.position;
                Quaternion savedRot = cam.transform.rotation;
                cam.transform.SetPositionAndRotation(gp.transform.position, gp.transform.rotation);

                // Orient floating target markers toward chase camera for Edit-mode preview capture
                foreach (var marker in UnityEngine.Object.FindObjectsByType<EnemyBaseTarget>(FindObjectsSortMode.None))
                {
                    Transform bb = marker.transform.Find("TargetBillboard");
                    if (bb != null)
                    {
                        Vector3 toCam = cam.transform.position - bb.position;
                        bb.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
                        bb.localScale = Vector3.one * Mathf.Clamp(toCam.magnitude * 0.042f, 2.2f, 5.8f);
                    }
                }

                CaptureCameraToPng(cam, Path.Combine(outDir, "urban_chase_3d.png"), 1280, 720);

                // 5. Chase View WITH Persian HUD + Steering Wheel
                if (canvas != null)
                {
                    canvas.gameObject.SetActive(true);
                    if (startP != null) startP.SetActive(false);
                    if (hudP != null) hudP.SetActive(true);
                    if (shieldB != null) shieldB.SetActive(false);
                    if (boostB != null) boostB.SetActive(false);
                    Canvas.ForceUpdateCanvases();
                    CaptureCameraToPng(cam, Path.Combine(outDir, "urban_hud_chase.png"), 1280, 720);
                }

                // 6. Close-up Aerial Overview of the Modern Military Targets on the Golden-Hour Steppe (Chunk 1: z = 60m)
                cam.transform.position = new Vector3(-6.0f, 15.5f, 26.0f);
                cam.transform.LookAt(new Vector3(6.0f, 2.5f, 62.0f));
                if (canvas != null) canvas.gameObject.SetActive(false);
                CaptureCameraToPng(cam, Path.Combine(outDir, "modern_military_targets.png"), 1280, 720);

                // 6b. Wide High-Altitude Aerial Panorama of the Semi-Arid Steppe Plain & Oak/Eucalyptus Groves (Balloon-Free Sky!)
                cam.transform.position = new Vector3(-28.0f, 44.0f, -12.0f);
                cam.transform.LookAt(new Vector3(8.0f, 2.0f, 82.0f));
                CaptureCameraToPng(cam, Path.Combine(outDir, "steppe_aerial_overview.png"), 1280, 720);

                WorldChunk previewChunk = System.Array.Find(chunks, c => Mathf.Abs(c.transform.position.z - 60f) < 10f);

                // 6d. Final Enemy Machine Gun Vehicle Encounter Preview (Chase View + Hero Close-Up!)
                GameObject bossObj = null;
                foreach (var v in UnityEngine.Object.FindObjectsByType<EnemyMachineGunVehicle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    bossObj = v.gameObject;
                    break;
                }
                if (bossObj != null)
                {
                    bossObj.SetActive(true);
                    bossObj.transform.position = new Vector3(3.4f, 0.06f, 52.0f);
                    bossObj.transform.rotation = Quaternion.Euler(0f, -6f, 0f);
                    Transform yawP = bossObj.transform.Find("TurretYawPivot");
                    Transform pitchP = yawP != null ? yawP.Find("GunPitchPivot") : null;
                    if (yawP != null) yawP.localRotation = Quaternion.Euler(0f, 186f, 0f);
                    if (pitchP != null) pitchP.localRotation = Quaternion.Euler(-16f, 0f, 0f);
                    foreach (var ps in bossObj.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        if (ps.gameObject.name.Contains("TireDust"))
                            ps.Simulate(1.5f, true, true);
                    }

                    cam.transform.SetPositionAndRotation(gp.transform.position, gp.transform.rotation);
                    CaptureCameraToPng(cam, Path.Combine(outDir, "boss_mg_vehicle_encounter.png"), 1280, 720);

                    cam.transform.position = new Vector3(-2.4f, 4.4f, 42.5f);
                    cam.transform.LookAt(new Vector3(3.4f, 2.0f, 52.0f));
                    CaptureCameraToPng(cam, Path.Combine(outDir, "boss_mg_vehicle_closeup.png"), 1280, 720);

                    bossObj.SetActive(false);
                }

                // 7. Steppe_FinishChunk Preview Renders (Approach + Hero Close-Up + Persian Victory Panel!)
                GameObject worldChunksRoot = GameObject.Find("WorldChunks");
                Transform finishTr = worldChunksRoot != null ? worldChunksRoot.transform.Find("Steppe_FinishChunk") : null;
                if (finishTr != null)
                {
                    if (previewChunk != null) previewChunk.gameObject.SetActive(false);
                    finishTr.gameObject.SetActive(true);
                    finishTr.position = new Vector3(0f, 0f, 60f);

                    foreach (var ps in finishTr.GetComponentsInChildren<ParticleSystem>(true))
                        ps.Simulate(3.0f, true, true);

                    // 7a. Gameplay Chase Approach toward the Golden-Emerald Finish Archway
                    cam.transform.SetPositionAndRotation(gp.transform.position, gp.transform.rotation);
                    if (canvas != null) canvas.gameObject.SetActive(false);
                    CaptureCameraToPng(cam, Path.Combine(outDir, "finish_chunk_approach.png"), 1280, 720);

                    // 7b. Close-Up Hero Shot of Steppe_FinishChunk (Entry Archway, 50m Landing Strip, H Pad & Green Flares)
                    cam.transform.position = new Vector3(-7.5f, FlightAltitudeY + 5.2f, 12.0f);
                    cam.transform.LookAt(new Vector3(0.0f, 4.5f, 62.0f));
                    CaptureCameraToPng(cam, Path.Combine(outDir, "finish_chunk_closeup.png"), 1280, 720);

                    // 7c. Landed Paramotor on the H Pad of Steppe_FinishChunk with Paraglider Wing Laid Down Behind It!
                    if (playerCtrl != null)
                    {
                        Transform padTr = finishTr.Find("LandingPadCenter");
                        Vector3 landPos = padTr != null ? padTr.position : new Vector3(0f, 0.36f, 76f);
                        playerCtrl.transform.position = landPos;
                        playerCtrl.ApplyCanopyPose(0f);

                        cam.transform.position = landPos + new Vector3(4.6f, 2.55f, -5.8f);
                        cam.transform.LookAt(landPos + new Vector3(0f, 0.95f, -0.4f));
                        CaptureCameraToPng(cam, Path.Combine(outDir, "finish_chunk_landed.png"), 1280, 720);

                        // 7d. Persian Victory Panel Overlay over the Landed Paramotor on Steppe_FinishChunk!
                        if (canvas != null)
                        {
                            GameObject vicP = canvas.transform.Find("VictoryPanel")?.gameObject;
                            cam.transform.position = landPos + new Vector3(0f, 2.65f, -7.2f);
                            cam.transform.LookAt(landPos + new Vector3(0f, 1.05f, 0.5f));
                            canvas.gameObject.SetActive(true);
                            if (startP != null) startP.SetActive(false);
                            if (hudP != null) hudP.SetActive(false);
                            if (vicP != null) vicP.SetActive(true);
                            Canvas.ForceUpdateCanvases();
                            CaptureCameraToPng(cam, Path.Combine(outDir, "victory_ui_preview.png"), 1280, 720);
                            if (vicP != null) vicP.SetActive(false);
                        }
                    }
                }

                cam.transform.SetPositionAndRotation(savedPos, savedRot);
            }

            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.worldCamera = null;
            }
        }

        int missingScripts = 0;
        foreach (GameObject go in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);

        Debug.Log($"[ParamotorSceneBuilder] Urban Verification complete! Missing scripts={missingScripts}");
    }

    // =========================================================================
    // MATERIALS PALETTE
    // =========================================================================
    private class SceneMaterials
    {
        public Material Trike, Wing, PropBlade, PropHub, RigSteel, RigWeb, RigLines;
        public Material BalloonRed, BalloonBlue, BombBox, ShieldBox, BoostBox, Carrier;
        public Material Patriot, PatriotTractor, Missile;
        public Material Coin, ShieldBubble, TrailSmoke, Explosion, SpeedLine, BaseFire, BaseSmoke, TargetReticle;

        // Urban City (Tehran / Middle East)
        public Material Building01, Building02, Building03, BusStop, Dake, CityBackdrop, UrbanGround;
        public Material Asphalt, RoadMarkings, CurbWhite, CurbBlack, Sidewalk;
        public Material Nature, ChinarLeaves, DatePalm, Signage, HighwayBlue, Taxi, Peugeot206, Bus, Mountains;

        // Fortified Enemy Military Compound & Skyline Landmarks
        public Material EnemySandstone, EnemyConcrete, EnemyBanner, HormuzFortress, SeaTurret;
        public Material MilitaryOlive, MilitaryOliveDark, MilitaryCanvas, MilitarySteel, MilitaryTire, MilitaryGlass;
        public Material WindowDark, SkylineDome, SkylineGold, VehicleLight;

        // Armed Paramotor Combat Soldiers (Hunyuan 3D PBR) + Clean Ballistic Combat VFX
        public Material HunyuanGunner;
        public Material MuzzleFlash, TracerBullet, ImpactSpark, ImpactDust, LockReticle;

        // War-Zone Street Props & Combat Sky Ambience
        public Material WarSandbag, WarConcrete, WarRustSteel, WarCharred, WarHazardRed, WarOlive;
        public Material FlakFlash, FlakSmoke, EnemyAaTracer, BattleAsh, BlastScorch, FireGroundGlow, GunshipFlare;

        // Photorealistic Semi-Arid Steppe Plain, Splat-Blended Dirt Supply Roads, Hunyuan 3D Trees & Military PBR Assets!
        public Material SteppePlain, SteppeHorizon, SteppeTerrainBlend, SteppeDirtTrack, SteppeAridRock, SteppeOakBark, SteppeEucalyptusBark;
        public Material SteppeOakFoliage, SteppeEucalyptusFoliage, SteppeScrubFoliage;
        public Material HunyuanOakA, HunyuanOakB, HunyuanEucalyptus, HunyuanMilWatchtower, HunyuanMilTruck, HunyuanMilTruckCharred;
    }

    private static SceneMaterials BuildAllMaterials(Texture2D urbanGroundTex, Texture2D reticleTex, Texture2D softPuffTex)
    {
        var m = new SceneMaterials
        {
            // Paramotor Player
            Trike = BuildUrpLitMat("Mat_Paramotor_Trike",
                "Assets/Models/Paramotor/Textures/Paramotor_Trike_Albedo.png",
                "Assets/Models/Paramotor/Textures/Paramotor_Trike_Normal.png", null, Color.white, 0.22f, 0.42f),
            Wing = BuildUrpLitMat("Mat_Paraglider_Wing",
                "Assets/Models/Paramotor/Textures/Paraglider_Wing_Albedo.png",
                "Assets/Models/Paramotor/Textures/Paraglider_Wing_Normal.png", null, Color.white, 0.04f, 0.28f),
            PropBlade = BuildSolidUrpMat("Mat_Propeller_Blade", new Color(0.055f, 0.058f, 0.055f), 0.22f, 0.55f),
            PropHub = BuildSolidUrpMat("Mat_Propeller_Hub", new Color(0.17f, 0.18f, 0.15f), 0.82f, 0.62f),
            RigSteel = BuildSolidUrpMat("Mat_Rigging_Steel", new Color(0.16f, 0.17f, 0.17f), 0.88f, 0.66f),
            RigWeb = BuildSolidUrpMat("Mat_Rigging_Webbing", new Color(0.09f, 0.10f, 0.08f), 0.0f, 0.22f),
            RigLines = BuildSolidUrpMat("Mat_Rigging_Lines", new Color(0.28f, 0.27f, 0.22f), 0.0f, 0.30f),

            // Aerial Props & Air Defense
            BalloonRed = BuildUrpLitMat("Mat_Balloon_Red", "Assets/Models/AerialProps/Balloon_Red_Albedo.png", "Assets/Models/AerialProps/Balloon_Red_Normal.png", null, Color.white, 0.05f, 0.42f),
            BalloonBlue = BuildUrpLitMat("Mat_Balloon_Blue", "Assets/Models/AerialProps/Balloon_Blue_Albedo.png", "Assets/Models/AerialProps/Balloon_Blue_Normal.png", null, Color.white, 0.05f, 0.45f),
            BombBox = BuildUrpLitMat("Mat_Bomb_Box", "Assets/Models/AerialProps/Bomb_Box_Albedo.png", "Assets/Models/AerialProps/Bomb_Box_Normal.png", "Assets/Models/AerialProps/Bomb_Box_MetallicSmoothness.png", Color.white, 1.0f, 0.9f),
            ShieldBox = BuildUrpLitMat("Mat_Shield_Box", "Assets/Models/AerialProps/shield_Box_Albedo.png", "Assets/Models/AerialProps/shield_Box_Normal.png", "Assets/Models/AerialProps/shield_Box_MetallicSmoothness.png", Color.white, 1.0f, 0.9f),
            BoostBox = BuildUrpLitMat("Mat_Boost_Box", "Assets/Models/AerialProps/Boost_Box_Albedo.png", "Assets/Models/AerialProps/Boost_Box_Normal.png", "Assets/Models/AerialProps/Boost_Box_MetallicSmoothness.png", Color.white, 1.0f, 0.9f),
            Carrier = BuildUrpLitMat("Mat_Drone_Carrier", "Assets/Models/AerialProps/Drone_Carier_Albedo.png", "Assets/Models/AerialProps/Drone_Carier_Normal.png", null, Color.white, 0.35f, 0.55f),
            Patriot = BuildUrpLitMat("Mat_Patriot", "Assets/Models/AirDefense/MIM-104_D.png", null, null, Color.white, 0.25f, 0.38f),
            PatriotTractor = BuildUrpLitMat("Mat_Patriot_Tractor", "Assets/Models/AirDefense/MIM-104_TRACTOR_D.png", null, null, Color.white, 0.25f, 0.38f),
            Missile = BuildUrpLitMat("Mat_SAM_Missile", "Assets/Models/AirDefense/SAM_Missile_Albedo.png", null, null, Color.white, 0.40f, 0.55f),

            // VFX & Gameplay Pickups
            Coin = BuildSolidUrpMat("Mat_Energy_Coin", new Color(1.0f, 0.80f, 0.16f), 0.85f, 0.82f, new Color(0.45f, 0.30f, 0.02f)),
            ShieldBubble = BuildTransparentUnlitMat("Mat_Energy_Shield", new Color(0.20f, 0.88f, 1.0f, 0.22f)),
            TrailSmoke = BuildTexturedParticleMat("Mat_Missile_Smoke", softPuffTex, new Color(0.95f, 0.92f, 0.86f, 0.78f), additive: false),
            Explosion = BuildTexturedParticleMat("Mat_Explosion_Particle", softPuffTex, new Color(1.0f, 0.52f, 0.12f, 0.95f), additive: true),
            SpeedLine = BuildTexturedParticleMat("Mat_Speed_Line", softPuffTex, new Color(1.0f, 0.96f, 0.88f, 0.14f), additive: true),
            BaseFire = BuildTexturedParticleMat("Mat_Base_FirePlume", softPuffTex, new Color(1.0f, 0.56f, 0.10f, 0.96f), additive: true),
            BaseSmoke = BuildTexturedParticleMat("Mat_Base_SmokePlume", softPuffTex, new Color(0.14f, 0.13f, 0.12f, 0.84f), additive: false),
            TargetReticle = BuildBillboardUnlitMat("Mat_Target_Reticle", reticleTex, Color.white),

            // Clean Undamaged Middle Eastern Urban Buildings, Kiosks, Bus Stops, Signs & Vehicles (ZERO war damage!)
            Building01 = BuildUrpLitMat("Mat_Urban_Building01", $"{CityTexDir}/Tehran_Building01_Albedo.png", $"{CityTexDir}/Tehran_Building01_Normal.png", null, new Color(0.95f, 0.93f, 0.89f), 0.04f, 0.18f),
            Building02 = BuildUrpLitMat("Mat_Urban_Building02", $"{CityTexDir}/Tehran_Building02_Albedo.png", $"{CityTexDir}/Tehran_Building02_Normal.png", null, new Color(0.95f, 0.93f, 0.89f), 0.06f, 0.22f),
            Building03 = BuildUrpLitMat("Mat_Urban_Building03", $"{CityTexDir}/Tehran_Building03_Albedo.png", $"{CityTexDir}/Tehran_Building03_Normal.png", null, new Color(0.96f, 0.94f, 0.90f), 0.04f, 0.18f),
            BusStop = BuildUrpLitMat("Mat_Urban_BusStop", $"{CityTexDir}/Tehran_BusStop_Albedo.png", $"{CityTexDir}/Tehran_BusStop_Normal.png", null, new Color(0.94f, 0.93f, 0.91f), 0.18f, 0.42f),
            Dake = BuildUrpLitMat("Mat_Urban_Dake", $"{CityTexDir}/Tehran_Dake_Albedo.png", $"{CityTexDir}/Tehran_Dake_Normal.png", null, new Color(0.94f, 0.92f, 0.89f), 0.08f, 0.28f),
            CityBackdrop = BuildUrpLitMat("Mat_Urban_CityBackdrop", $"{CityTexDir}/Tehran_CityBackdrop_Albedo.png", null, null, new Color(0.84f, 0.80f, 0.74f), 0.0f, 0.14f),
            UrbanGround = BuildTexturedUrpMat("Mat_Urban_Ground", urbanGroundTex, new Color(0.72f, 0.63f, 0.54f), 0.0f, 0.12f, new Vector2(18f, 8f)),

            Asphalt = BuildUrpLitMat("Mat_Urban_Asphalt", $"{CityTexDir}/Tehran_Asphalt_Albedo.png", null, null, new Color(0.88f, 0.85f, 0.80f), 0.02f, 0.14f),
            RoadMarkings = BuildSolidUrpMat("Mat_Urban_RoadMarkings", new Color(0.84f, 0.80f, 0.72f), 0.0f, 0.16f),
            CurbWhite = BuildSolidUrpMat("Mat_Urban_CurbWhite", new Color(0.80f, 0.75f, 0.68f), 0.0f, 0.16f),
            CurbBlack = BuildSolidUrpMat("Mat_Urban_CurbBlack", new Color(0.18f, 0.18f, 0.19f), 0.0f, 0.18f),
            Sidewalk = BuildUrpLitMat("Mat_Urban_Sidewalk", $"{CityTexDir}/Tehran_Sidewalk_Albedo.png", null, null, new Color(0.78f, 0.72f, 0.64f), 0.0f, 0.14f),

            Nature = BuildUrpLitMat("Mat_Urban_Nature", $"{CityTexDir}/Tehran_Nature_Atlas.png", null, null, new Color(0.88f, 0.86f, 0.82f), 0.15f, 0.34f),
            ChinarLeaves = BuildAlphaClipUrpMat("Mat_Urban_ChinarLeaves", $"{CityTexDir}/Tehran_Chinar_Leaves.png", new Color(0.56f, 0.62f, 0.42f), 0.36f),
            DatePalm = BuildAlphaClipUrpMat("Mat_Urban_DatePalm", $"{CityTexDir}/DatePalm_Albedo.png", new Color(0.82f, 0.78f, 0.68f), 0.35f),
            Signage = BuildUrpLitMat("Mat_Urban_Signage", $"{CityTexDir}/Tehran_Signage_Atlas.png", null, null, new Color(0.92f, 0.92f, 0.92f), 0.14f, 0.36f),
            HighwayBlue = BuildSolidUrpMat("Mat_Urban_HighwayBlue", new Color(0.14f, 0.30f, 0.48f), 0.10f, 0.34f),
            Taxi = BuildUrpLitMat("Mat_Urban_Taxi", $"{CityTexDir}/Tehran_Taxi_Albedo.png", $"{CityTexDir}/Tehran_Taxi_Normal.png", null, new Color(0.96f, 0.94f, 0.88f), 0.22f, 0.56f),
            Peugeot206 = BuildUrpLitMat("Mat_Urban_Peugeot206", $"{CityTexDir}/Tehran_Peugeot206_Albedo.png", $"{CityTexDir}/Tehran_Peugeot206_Normal.png", null, new Color(0.95f, 0.94f, 0.92f), 0.24f, 0.58f),
            Bus = BuildUrpLitMat("Mat_Urban_Bus", $"{CityTexDir}/Tehran_Bus_Albedo.png", $"{CityTexDir}/Tehran_Bus_Normal.png", null, new Color(0.94f, 0.92f, 0.88f), 0.18f, 0.48f),
            Mountains = BuildTiledUrpLitMat("Mat_Horizon_Mountains", $"{SteppeTexDir}/Steppe_AridRock_Albedo.png", $"{SteppeTexDir}/Steppe_AridRock_Normal.png", new Color(0.86f, 0.80f, 0.74f), 0.0f, 0.04f, new Vector2(8f, 4f)),

            // Fortified Enemy Military Base & Skyline Landmarks
            EnemySandstone = BuildUrpLitMat("Mat_Enemy_Sandstone", $"{MilTexDir}/EnemyBase_Sandstone_Albedo.png", $"{MilTexDir}/HormuzFortress_Normal.png", null, Color.white, 0.0f, 0.16f),
            EnemyConcrete = BuildUrpLitMat("Mat_Enemy_Concrete", $"{MilTexDir}/EnemyBase_Sandstone_Albedo.png", null, null, new Color(0.80f, 0.78f, 0.74f), 0.04f, 0.22f),
            EnemyBanner = BuildUrpLitMat("Mat_Enemy_Banner", $"{MilTexDir}/EnemyBase_Banner_Albedo.png", null, null, Color.white, 0.0f, 0.20f),
            HormuzFortress = BuildUrpLitMat("Mat_Hormuz_Fortress", $"{MilTexDir}/HormuzFortress_Albedo.png", $"{MilTexDir}/HormuzFortress_Normal.png", null, Color.white, 0.0f, 0.18f),
            SeaTurret = BuildUrpLitMat("Mat_Compound_Turret", $"{MilTexDir}/SeaTurret_Albedo.png", $"{MilTexDir}/SeaTurret_Normal.png", null, Color.white, 0.32f, 0.45f),

            MilitaryOlive = BuildUrpLitMat("Mat_Military_Olive", $"{MilTexDir}/MilitaryTruck_Olive_Albedo.png", null, null, Color.white, 0.16f, 0.35f),
            MilitaryOliveDark = BuildUrpLitMat("Mat_Military_OliveDark", $"{MilTexDir}/MilitaryTruck_Olive_Albedo.png", null, null, new Color(0.68f, 0.70f, 0.62f), 0.22f, 0.38f),
            MilitaryCanvas = BuildSolidUrpMat("Mat_Military_Canvas", new Color(0.50f, 0.46f, 0.35f), 0.0f, 0.14f),
            MilitarySteel = BuildSolidUrpMat("Mat_Military_Steel", new Color(0.16f, 0.17f, 0.18f), 0.68f, 0.48f),
            MilitaryTire = BuildSolidUrpMat("Mat_Military_Tire", new Color(0.08f, 0.08f, 0.09f), 0.0f, 0.18f),
            MilitaryGlass = BuildSolidUrpMat("Mat_Military_Glass", new Color(0.16f, 0.26f, 0.34f), 0.25f, 0.80f),
            WindowDark = BuildSolidUrpMat("Mat_Window_Dark", new Color(0.10f, 0.12f, 0.15f), 0.10f, 0.52f),
            SkylineDome = BuildUrpLitMat("Mat_Skyline_Dome", $"{MilTexDir}/SkylineDome_Albedo.png", null, null, Color.white, 0.04f, 0.26f),
            SkylineGold = BuildSolidUrpMat("Mat_Skyline_Gold", new Color(0.84f, 0.68f, 0.30f), 0.72f, 0.65f),
            VehicleLight = BuildSolidUrpMat("Mat_Vehicle_Light", new Color(0.98f, 0.95f, 0.84f), 0.05f, 0.75f, new Color(0.45f, 0.40f, 0.25f)),

            // Photorealistic Hunyuan 3D Seated Soldiers PBR Material + Crisp Textured Ballistic Combat VFX!
            HunyuanGunner = BuildUrpLitMat("Mat_Hunyuan_Gunner",
                "Assets/Models/Paramotor/Textures/Hunyuan_Gunner_Albedo.png",
                "Assets/Models/Paramotor/Textures/Hunyuan_Gunner_Normal.png",
                null, Color.white, 0.14f, 0.34f),
            MuzzleFlash = BuildTexturedUnlitMeshMat("Mat_Muzzle_Flash",
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/VFX/Textures/War_MuzzleFlash.png"),
                new Color(1.0f, 0.92f, 0.62f, 1.0f), additive: true),
            TracerBullet = BuildTexturedUnlitMeshMat("Mat_Tracer_Bullet",
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/VFX/Textures/War_TracerStreak.png"),
                new Color(1.0f, 0.95f, 0.72f, 1.0f), additive: true),
            ImpactSpark = BuildTexturedUnlitMeshMat("Mat_Impact_Spark",
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/VFX/Textures/War_ImpactSpark.png"),
                new Color(1.0f, 0.88f, 0.45f, 1.0f), additive: true),
            ImpactDust = BuildTexturedUnlitMeshMat("Mat_Impact_Dust", softPuffTex, new Color(0.56f, 0.49f, 0.41f, 0.54f), additive: false),
            LockReticle = BuildBillboardUnlitMat("Mat_Lock_Reticle",
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/VFX/Textures/War_LockReticle.png"),
                new Color(1.0f, 0.34f, 0.14f, 1.0f)),

            // War-Zone Street Props & Aerial Combat Ambience
            WarSandbag = BuildUrpLitMat("Mat_War_Sandbag", $"{MilTexDir}/EnemyBase_Sandstone_Albedo.png", null, null, new Color(0.72f, 0.62f, 0.45f), 0.0f, 0.10f),
            WarConcrete = BuildUrpLitMat("Mat_War_Concrete", $"{MilTexDir}/EnemyBase_Sandstone_Albedo.png", null, null, new Color(0.58f, 0.55f, 0.50f), 0.04f, 0.16f),
            WarRustSteel = BuildSolidUrpMat("Mat_War_RustSteel", new Color(0.28f, 0.17f, 0.12f), 0.56f, 0.34f),
            WarCharred = BuildSolidUrpMat("Mat_War_Charred", new Color(0.11f, 0.10f, 0.10f), 0.24f, 0.22f),
            WarHazardRed = BuildSolidUrpMat("Mat_War_HazardRed", new Color(0.46f, 0.15f, 0.11f), 0.18f, 0.28f),
            WarOlive = BuildUrpLitMat("Mat_War_Olive", $"{MilTexDir}/War_ArmorDesert_Albedo.png", $"{MilTexDir}/War_ArmorDesert_Normal.png", null, new Color(0.96f, 0.94f, 0.88f), 0.24f, 0.34f),

            FlakFlash = BuildTexturedUnlitMeshMat("Mat_Flak_Flash", softPuffTex, new Color(1.0f, 0.68f, 0.18f, 1.0f), additive: true),
            FlakSmoke = BuildTexturedUnlitMeshMat("Mat_Flak_Smoke", softPuffTex, new Color(0.11f, 0.10f, 0.10f, 0.88f), additive: false),
            EnemyAaTracer = BuildTexturedUnlitMeshMat("Mat_Enemy_AA_Tracer",
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/VFX/Textures/War_EnemyAaStreak.png"),
                new Color(1.0f, 0.45f, 0.22f, 1.0f), additive: true),
            BattleAsh = BuildTexturedParticleMat("Mat_Battle_Ash", softPuffTex, new Color(1.0f, 0.62f, 0.22f, 0.85f), additive: true),
            BlastScorch = BuildGroundDecalMat("Mat_War_BlastScorch", "Assets/VFX/Textures/War_BlastScorch.png", new Color(1f, 1f, 1f, 0.88f), additive: false),
            FireGroundGlow = BuildGroundDecalMat("Mat_War_FireGroundGlow", "Assets/VFX/Textures/War_FireGroundGlow.png", new Color(1f, 0.62f, 0.18f, 0.76f), additive: true),
            GunshipFlare = BuildTexturedUnlitMeshMat("Mat_Gunship_Flare", softPuffTex, new Color(1.0f, 0.94f, 0.58f, 1.0f), additive: true),

            // Golden-Hour Sun-Baked Semi-Arid Steppe Plain + Sunlit Mediterranean Oak Foliage + Hunyuan 3D PBR!
            SteppePlain = BuildUrpLitMat("Mat_Steppe_Plain", $"{SteppeTexDir}/Steppe_Plain_Albedo.png", $"{SteppeTexDir}/Steppe_Plain_Normal.png", null, new Color(0.98f, 0.90f, 0.78f), 0.0f, 0.08f),
            SteppeHorizon = BuildTiledUrpLitMat("Mat_Steppe_Horizon", $"{SteppeTexDir}/Steppe_AridRock_Albedo.png", $"{SteppeTexDir}/Steppe_AridRock_Normal.png", new Color(0.94f, 0.85f, 0.72f), 0.0f, 0.06f, new Vector2(85f, 6f)),
            SteppeTerrainBlend = BuildSteppeTerrainBlendMat("Mat_SteppeTerrainBlend"),
            SteppeDirtTrack = BuildUrpLitMat("Mat_Steppe_DirtTrack", $"{SteppeTexDir}/Steppe_DirtTrack_Albedo.png", $"{SteppeTexDir}/Steppe_DirtTrack_Normal.png", null, new Color(1.06f, 0.98f, 0.86f), 0.0f, 0.10f),
            SteppeAridRock = BuildUrpLitMat("Mat_Steppe_AridRock", $"{SteppeTexDir}/Steppe_AridRock_Albedo.png", $"{SteppeTexDir}/Steppe_AridRock_Normal.png", null, new Color(0.92f, 0.83f, 0.71f), 0.0f, 0.12f),
            SteppeOakBark = BuildUrpLitMat("Mat_Steppe_OakBark", $"{SteppeTexDir}/Steppe_OakBark_Albedo.png", $"{SteppeTexDir}/Steppe_OakBark_Normal.png", null, new Color(0.60f, 0.52f, 0.43f), 0.0f, 0.10f),
            SteppeEucalyptusBark = BuildUrpLitMat("Mat_Steppe_EucalyptusBark", $"{SteppeTexDir}/Steppe_EucalyptusBark_Albedo.png", $"{SteppeTexDir}/Steppe_EucalyptusBark_Normal.png", null, new Color(0.70f, 0.62f, 0.52f), 0.0f, 0.12f),

            // Golden-hour sunlit Mediterranean olive oak canopies (bright golden-olive sunlit crowns + natural olive shadows!)
            SteppeOakFoliage = BuildSteppeFoliageMat("Mat_Steppe_OakFoliage", $"{SteppeTexDir}/Steppe_OakFoliage_Albedo.png", $"{SteppeTexDir}/Steppe_OakFoliage_Normal.png",
                new Color(0.78f, 0.86f, 0.46f), new Color(0.32f, 0.39f, 0.22f), new Color(0.88f, 0.80f, 0.36f), 0.38f, 0.055f),
            SteppeEucalyptusFoliage = BuildSteppeFoliageMat("Mat_Steppe_EucalyptusFoliage", $"{SteppeTexDir}/Steppe_EucalyptusFoliage_Albedo.png", $"{SteppeTexDir}/Steppe_EucalyptusFoliage_Normal.png",
                new Color(0.72f, 0.79f, 0.48f), new Color(0.30f, 0.38f, 0.24f), new Color(0.80f, 0.74f, 0.38f), 0.38f, 0.075f),
            SteppeScrubFoliage = BuildSteppeFoliageMat("Mat_Steppe_ScrubFoliage", $"{SteppeTexDir}/Steppe_ScrubFoliage_Albedo.png", $"{SteppeTexDir}/Steppe_ScrubFoliage_Normal.png",
                new Color(0.96f, 0.88f, 0.62f), new Color(0.56f, 0.50f, 0.34f), new Color(0.90f, 0.80f, 0.48f), 0.36f, 0.035f),

            // 5 Real High-Res Hunyuan 3D V3.6 PBR Assets (warm sunlit natural bark & steppe assets)
            HunyuanOakA = BuildUrpLitMat("Mat_Hunyuan_Oak_A", $"{SteppeTexDir}/Hunyuan_Oak_A_Albedo.png", $"{SteppeTexDir}/Hunyuan_Oak_A_Normal.png", $"{SteppeTexDir}/Hunyuan_Oak_A_MetallicSmoothness.png", new Color(0.78f, 0.74f, 0.58f), 0.0f, 0.22f),
            HunyuanOakB = BuildUrpLitMat("Mat_Hunyuan_Oak_B", $"{SteppeTexDir}/Hunyuan_Oak_B_Albedo.png", $"{SteppeTexDir}/Hunyuan_Oak_B_Normal.png", $"{SteppeTexDir}/Hunyuan_Oak_B_MetallicSmoothness.png", new Color(0.78f, 0.74f, 0.58f), 0.0f, 0.22f),
            HunyuanEucalyptus = BuildUrpLitMat("Mat_Hunyuan_Eucalyptus", $"{SteppeTexDir}/Hunyuan_Eucalyptus_Albedo.png", $"{SteppeTexDir}/Hunyuan_Eucalyptus_Normal.png", $"{SteppeTexDir}/Hunyuan_Eucalyptus_MetallicSmoothness.png", new Color(0.76f, 0.70f, 0.58f), 0.0f, 0.24f),
            HunyuanMilWatchtower = BuildUrpLitMat("Mat_Hunyuan_MilWatchtower", $"{MilTexDir}/Hunyuan_MilWatchtower_Albedo.png", $"{MilTexDir}/Hunyuan_MilWatchtower_Normal.png", $"{MilTexDir}/Hunyuan_MilWatchtower_MetallicSmoothness.png", new Color(0.90f, 0.87f, 0.82f), 1.0f, 0.78f),
            HunyuanMilTruck = BuildUrpLitMat("Mat_Hunyuan_MilTruck", $"{MilTexDir}/Hunyuan_MilTruck_Albedo.png", $"{MilTexDir}/Hunyuan_MilTruck_Normal.png", $"{MilTexDir}/Hunyuan_MilTruck_MetallicSmoothness.png", new Color(0.90f, 0.89f, 0.84f), 1.0f, 0.82f),
            HunyuanMilTruckCharred = BuildUrpLitMat("Mat_Hunyuan_MilTruck_Charred", $"{MilTexDir}/Hunyuan_MilTruck_Albedo.png", $"{MilTexDir}/Hunyuan_MilTruck_Normal.png", null, new Color(0.22f, 0.20f, 0.18f), 0.20f, 0.14f),
        };

        return m;
    }

    // =========================================================================
    // URBAN & MILITARY PREFABS
    // =========================================================================
    private class UrbanPrefabs
    {
        public GameObject Road20m, Crosswalk20m;
        public GameObject Building01, Building02, Building03, CityBackdropBlock;
        public GameObject ChinarTree, DatePalm, StreetLamp, StreetSignPole, HighwayGantry, BusStop, Dake;
        public GameObject Taxi, Peugeot206, Bus;
        public GameObject MilitaryTruck, Watchtower, WallGate, CommandBunker, DomeMinaret, RooftopProps, HormuzFortress, SeaTurret;
        public GameObject SandbagCheckpoint, WreckedVehicle, CheckpointArch, ConcreteRubble;
        public GameObject EnemyTank, AaGunNest, HescoBarrier, RuinedWall, AttackHeli;

        // Open Semi-Arid Steppe Terrain, Mediterranean Oak / Eucalyptus Groves & Modern Realistic Military Targets
        public GameObject SteppeTerrainChunk, OakLarge, OakMedium, EucalyptusTall, ScrubBush, FieldRock;
        public GameObject FieldRadar, FuelDepot, CamoSupplyDepot, EarthRevetment;
        public GameObject ModernT90MBT, ModernBradleyIFV, ModernBTR80APC, ModernHEMTTFuel, ModernPatriotTarget;
        public GameObject EnemyGroundSentry;
    }

    private static UrbanPrefabs BuildUrbanAndMilitaryPrefabs(SceneMaterials m)
    {
        GameObject BuildSingle(string fbxPath, string prefabName, Material mat, bool castShadows)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbx == null) { Debug.LogWarning($"[ParamotorSceneBuilder] Missing FBX: {fbxPath}"); return null; }
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < arr.Length; i++) arr[i] = mat;
                r.sharedMaterials = arr;
                r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = true;
            }
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(inst, $"{PrefabDir}/{prefabName}.prefab");
            UnityEngine.Object.DestroyImmediate(inst);
            return saved;
        }

        GameObject BuildRoad(string fbxName, string prefabName)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{CityDir}/{fbxName}.fbx");
            if (fbx == null) return null;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                Material[] orig = r.sharedMaterials;
                Material[] mapped = new Material[orig.Length];
                for (int i = 0; i < orig.Length; i++)
                {
                    string n = orig[i] != null ? orig[i].name : "";
                    if (n.Contains("Asphalt")) mapped[i] = m.Asphalt;
                    else if (n.Contains("RoadMarkings")) mapped[i] = m.RoadMarkings;
                    else if (n.Contains("CurbWhite")) mapped[i] = m.CurbWhite;
                    else if (n.Contains("CurbBlack")) mapped[i] = m.CurbBlack;
                    else mapped[i] = m.Sidewalk;
                }
                r.sharedMaterials = mapped;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = true;
            }
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(inst, $"{PrefabDir}/{prefabName}.prefab");
            UnityEngine.Object.DestroyImmediate(inst);
            return saved;
        }

        GameObject BuildChinarTree()
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{CityDir}/Tehran_Chinar_Tree.fbx");
            if (fbx == null) return null;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                Material[] orig = r.sharedMaterials;
                Material[] mapped = new Material[Mathf.Max(1, orig.Length)];
                for (int i = 0; i < mapped.Length; i++)
                {
                    string n = (i < orig.Length && orig[i] != null) ? orig[i].name : "";
                    mapped[i] = (n.IndexOf("Leave", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Foliage", StringComparison.OrdinalIgnoreCase) >= 0)
                        ? m.ChinarLeaves
                        : m.Nature;
                }
                r.sharedMaterials = mapped;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(inst, $"{PrefabDir}/Urban_ChinarTree.prefab");
            UnityEngine.Object.DestroyImmediate(inst);
            return saved;
        }

        GameObject BuildMilitaryMapped(string fbxName, string prefabName, bool castShadows = true)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{MilDir}/{fbxName}.fbx");
            if (fbx == null) { Debug.LogWarning($"[ParamotorSceneBuilder] Missing Military FBX: {fbxName}"); return null; }

            // Wrap FBX inside a clean Y-up root holder so Blender's (-90, 0, 0) FBX child rotation is ALWAYS preserved when placing prefabs!
            GameObject wrapper = new GameObject(prefabName);
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx, wrapper.transform);
            inst.name = "Mesh";

            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                Material[] orig = r.sharedMaterials;
                Material[] mapped = new Material[Mathf.Max(1, orig.Length)];
                for (int i = 0; i < mapped.Length; i++)
                {
                    string n = (i < orig.Length && orig[i] != null) ? orig[i].name : "";
                    if (n.Contains("Hunyuan_MilWatchtower")) mapped[i] = m.HunyuanMilWatchtower;
                    else if (n.Contains("Hunyuan_MilTruck")) mapped[i] = m.HunyuanMilTruck;
                    else if (n.Contains("Steppe_DirtTrack")) mapped[i] = m.SteppeDirtTrack;
                    else if (n.Contains("Steppe_Plain")) mapped[i] = m.SteppePlain;
                    else if (n.Contains("Steppe_AridRock")) mapped[i] = m.SteppeAridRock;
                    else if (n.Contains("Steppe_OakBark")) mapped[i] = m.SteppeOakBark;
                    else if (n.Contains("Steppe_EucalyptusBark")) mapped[i] = m.SteppeEucalyptusBark;
                    else if (n.Contains("Steppe_OakFoliage")) mapped[i] = m.SteppeOakFoliage;
                    else if (n.Contains("Steppe_EucalyptusFoliage")) mapped[i] = m.SteppeEucalyptusFoliage;
                    else if (n.Contains("Steppe_ScrubFoliage")) mapped[i] = m.SteppeScrubFoliage;
                    else if (n.Contains("War_Sandbag")) mapped[i] = m.WarSandbag;
                    else if (n.Contains("War_Concrete")) mapped[i] = m.WarConcrete;
                    else if (n.Contains("War_RustSteel")) mapped[i] = m.WarRustSteel;
                    else if (n.Contains("War_Charred")) mapped[i] = m.WarCharred;
                    else if (n.Contains("War_HazardRed")) mapped[i] = m.WarHazardRed;
                    else if (n.Contains("War_Olive")) mapped[i] = m.WarOlive;
                    else if (n.Contains("Banner")) mapped[i] = m.EnemyBanner;
                    else if (n.Contains("Concrete")) mapped[i] = m.EnemyConcrete;
                    else if (n.Contains("Sandstone")) mapped[i] = m.EnemySandstone;
                    else if (n.Contains("OliveDark")) mapped[i] = m.MilitaryOliveDark;
                    else if (n.Contains("Olive")) mapped[i] = m.MilitaryOlive;
                    else if (n.Contains("Canvas")) mapped[i] = m.MilitaryCanvas;
                    else if (n.Contains("Steel")) mapped[i] = m.MilitarySteel;
                    else if (n.Contains("Tire")) mapped[i] = m.MilitaryTire;
                    else if (n.Contains("Glass")) mapped[i] = m.MilitaryGlass;
                    else if (n.Contains("Window")) mapped[i] = m.WindowDark;
                    else if (n.Contains("Dome")) mapped[i] = m.SkylineDome;
                    else if (n.Contains("Gold")) mapped[i] = m.SkylineGold;
                    else if (n.Contains("Light")) mapped[i] = m.VehicleLight;
                    else mapped[i] = m.EnemySandstone;
                }
                r.sharedMaterials = mapped;
                r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = true;
            }
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(wrapper, $"{PrefabDir}/{prefabName}.prefab");
            UnityEngine.Object.DestroyImmediate(wrapper);
            return saved;
        }

        GameObject BuildHighwayGantryWithSign()
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{CityDir}/Tehran_Highway_Gantry.fbx");
            if (fbx == null) return null;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < arr.Length; i++) arr[i] = m.Signage;
                r.sharedMaterials = arr;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(inst, $"{PrefabDir}/Urban_HighwayGantry.prefab");
            UnityEngine.Object.DestroyImmediate(inst);
            return saved;
        }

        GameObject BuildWrappedSingle(string fbxPath, string prefabName, Material mat, bool castShadows)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbx == null) { Debug.LogWarning($"[ParamotorSceneBuilder] Missing FBX: {fbxPath}"); return null; }
            GameObject wrapper = new GameObject(prefabName);
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx, wrapper.transform);
            inst.name = "Mesh";
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < arr.Length; i++) arr[i] = mat;
                r.sharedMaterials = arr;
                r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = true;
            }
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(wrapper, $"{PrefabDir}/{prefabName}.prefab");
            UnityEngine.Object.DestroyImmediate(wrapper);
            return saved;
        }

        GameObject BuildSteppeMapped(string fbxName, string prefabName, bool castShadows = true)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{SteppeDir}/{fbxName}.fbx");
            if (fbx == null) { Debug.LogWarning($"[ParamotorSceneBuilder] Missing Steppe FBX: {fbxName}"); return null; }

            GameObject wrapper = new GameObject(prefabName);
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx, wrapper.transform);
            inst.name = "Mesh";

            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                Material[] orig = r.sharedMaterials;
                Material[] mapped = new Material[Mathf.Max(1, orig.Length)];
                for (int i = 0; i < mapped.Length; i++)
                {
                    string n = (i < orig.Length && orig[i] != null) ? orig[i].name : "";
                    if (n.Contains("SteppeTerrainBlend")) mapped[i] = m.SteppeTerrainBlend;
                    else if (n.Contains("Hunyuan_Oak_A")) mapped[i] = m.HunyuanOakA;
                    else if (n.Contains("Hunyuan_Oak_B")) mapped[i] = m.HunyuanOakB;
                    else if (n.Contains("Hunyuan_Eucalyptus")) mapped[i] = m.HunyuanEucalyptus;
                    else if (n.Contains("DirtTrack")) mapped[i] = m.SteppeDirtTrack;
                    else if (n.Contains("OakBark")) mapped[i] = m.SteppeOakBark;
                    else if (n.Contains("EucalyptusBark")) mapped[i] = m.SteppeEucalyptusBark;
                    else if (n.Contains("OakFoliage")) mapped[i] = m.SteppeOakFoliage;
                    else if (n.Contains("EucalyptusFoliage")) mapped[i] = m.SteppeEucalyptusFoliage;
                    else if (n.Contains("ScrubFoliage")) mapped[i] = m.SteppeScrubFoliage;
                    else if (n.Contains("AridRock")) mapped[i] = m.SteppeAridRock;
                    else mapped[i] = m.SteppePlain;
                }
                r.sharedMaterials = mapped;
                r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = true;
            }
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(wrapper, $"{PrefabDir}/{prefabName}.prefab");
            UnityEngine.Object.DestroyImmediate(wrapper);
            return saved;
        }

        GameObject BuildModernMilitary(string modelName)
        {
            string fbxPath = $"{ModernMilDir}/{modelName}.fbx";
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbx == null) { Debug.LogWarning($"[ParamotorSceneBuilder] Missing Modern Military FBX: {fbxPath}"); return null; }

            GameObject wrapper = new GameObject(modelName);
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx, wrapper.transform);
            inst.name = "Mesh";

            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                Material[] orig = r.sharedMaterials;
                Material[] mapped = new Material[Mathf.Max(1, orig.Length)];
                for (int i = 0; i < mapped.Length; i++)
                {
                    string slotName = (i < orig.Length && orig[i] != null) ? orig[i].name : $"{modelName}_Mat{i}";
                    int instSuffix = slotName.IndexOf(" (Instance)", StringComparison.Ordinal);
                    if (instSuffix > 0) slotName = slotName.Substring(0, instSuffix);

                    string albPath = $"{ModernMilTexDir}/{slotName}_Albedo.png";
                    string nrmPath = $"{ModernMilTexDir}/{slotName}_Normal.png";
                    bool hasAlb = File.Exists(albPath);
                    bool hasNrm = File.Exists(nrmPath);

                    if (hasAlb)
                    {
                        // Lift dark olive/woodland vehicle textures slightly so armor details read crisply under golden-hour sun
                        bool isDarkCamo = modelName.Contains("Bradley") || modelName.Contains("T90") || modelName.Contains("BTR80");
                        Color vehTint = isDarkCamo ? new Color(1.38f, 1.34f, 1.24f) : new Color(1.02f, 0.99f, 0.94f);
                        mapped[i] = BuildUrpLitMat(
                            $"Mat_{slotName}",
                            albPath,
                            hasNrm ? nrmPath : null,
                            null,
                            vehTint,
                            0.06f,
                            0.24f);
                    }
                    else
                    {
                        mapped[i] = m.MilitarySteel;
                    }
                }
                r.sharedMaterials = mapped;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }

            // Guarantee clean grounding at local Y = 0
            Bounds wb = ComputeBounds(wrapper);
            inst.transform.position += new Vector3(-wb.center.x, -wb.min.y, -wb.center.z);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(wrapper, $"{PrefabDir}/{modelName}.prefab");
            UnityEngine.Object.DestroyImmediate(wrapper);
            return saved;
        }

        GameObject BuildModernPatriotTarget()
        {
            GameObject patAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/AirDefense/Patriot.fbx");
            if (patAsset == null) return null;

            GameObject wrapper = new GameObject("Modern_PatriotTarget");
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(patAsset, wrapper.transform);
            inst.name = "Mesh";
            ScaleModelByHeight(inst, targetHeight: 5.2f, widthStretchX: 1f, depthScaleZ: 1f, groundAtZero: true);
            foreach (MeshRenderer mr in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool isTractor = mr.gameObject.name.ToLower().Contains("tractor") || mr.gameObject.name.ToLower().Contains("truck");
                mr.sharedMaterial = isTractor ? m.PatriotTractor : m.Patriot;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
            }
            Bounds wb = ComputeBounds(wrapper);
            inst.transform.position += new Vector3(-wb.center.x, -wb.min.y, -wb.center.z);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(wrapper, $"{PrefabDir}/Modern_PatriotTarget.prefab");
            UnityEngine.Object.DestroyImmediate(wrapper);
            return saved;
        }

        return new UrbanPrefabs
        {
            Road20m = BuildRoad("Tehran_Road_20m", "Urban_Road20m"),
            Crosswalk20m = BuildRoad("Tehran_Crosswalk_20m", "Urban_Crosswalk20m"),
            Building01 = BuildWrappedSingle($"{CityDir}/Tehran_Building01.fbx", "Urban_Building01", m.Building01, true),
            Building02 = BuildWrappedSingle($"{CityDir}/Tehran_Building02.fbx", "Urban_Building02", m.Building02, true),
            Building03 = BuildWrappedSingle($"{CityDir}/Tehran_Building03.fbx", "Urban_Building03", m.Building03, true),
            CityBackdropBlock = BuildWrappedSingle($"{CityDir}/Tehran_CityBackdrop_Block.fbx", "Urban_BackdropBlock", m.CityBackdrop, false),
            ChinarTree = BuildChinarTree(),
            DatePalm = BuildWrappedSingle($"{CityDir}/DatePalm.fbx", "Urban_DatePalm", m.DatePalm, false),
            StreetLamp = BuildWrappedSingle($"{CityDir}/Tehran_StreetLamp.fbx", "Urban_StreetLamp", m.Nature, true),
            StreetSignPole = BuildWrappedSingle($"{CityDir}/Tehran_StreetSign_Pole.fbx", "Urban_StreetSignPole", m.Signage, true),
            HighwayGantry = BuildWrappedSingle($"{CityDir}/Tehran_Highway_Gantry.fbx", "Urban_HighwayGantry", m.Signage, true),
            BusStop = BuildWrappedSingle($"{CityDir}/Tehran_BusStop.fbx", "Urban_BusStop", m.BusStop, true),
            Dake = BuildWrappedSingle($"{CityDir}/Tehran_Dake.fbx", "Urban_Dake", m.Dake, true),
            Taxi = BuildWrappedSingle($"{CityDir}/Tehran_Taxi.fbx", "Urban_Taxi", m.Taxi, true),
            Peugeot206 = BuildWrappedSingle($"{CityDir}/Tehran_Peugeot206.fbx", "Urban_Sedan206", m.Peugeot206, true),
            Bus = BuildWrappedSingle($"{CityDir}/Tehran_Bus.fbx", "Urban_Bus", m.Bus, true),

            MilitaryTruck = BuildMilitaryMapped("Hunyuan_MilTruck", "Mil_CargoTruck", true),
            Watchtower = BuildMilitaryMapped("Hunyuan_MilWatchtower", "Mil_EnemyWatchtower", true),
            WallGate = BuildMilitaryMapped("Enemy_Compound_WallGate", "Mil_CompoundWallGate", true),
            CommandBunker = BuildMilitaryMapped("Enemy_Command_Bunker", "Mil_CommandBunker", true),
            DomeMinaret = BuildMilitaryMapped("MiddleEast_Dome_Minaret", "Urban_DomeMinaret", false),
            RooftopProps = BuildMilitaryMapped("Rooftop_SatDish_AC", "Urban_RooftopProps", false),
            HormuzFortress = BuildSingle($"{MilDir}/HormuzFortress.fbx", "Mil_FortressBastion", m.HormuzFortress, true),
            SeaTurret = BuildSingle($"{MilDir}/SeaTurret.fbx", "Mil_BaseTurret", m.SeaTurret, true),

            SandbagCheckpoint = BuildMilitaryMapped("War_Sandbag_Checkpoint", "War_SandbagCheckpoint", true),
            WreckedVehicle = BuildWrappedSingle($"{MilDir}/Hunyuan_MilTruck.fbx", "War_WreckedVehicle", m.HunyuanMilTruckCharred, true),
            CheckpointArch = BuildMilitaryMapped("War_Checkpoint_Arch", "War_CheckpointArch", false),
            ConcreteRubble = BuildMilitaryMapped("War_Concrete_Rubble", "War_ConcreteRubble", false),
            EnemyTank = BuildMilitaryMapped("War_Enemy_Tank", "War_EnemyTank", true),
            AaGunNest = BuildMilitaryMapped("War_AA_Gun_Nest", "War_AAGunNest", true),
            HescoBarrier = BuildMilitaryMapped("War_Hesco_BarbedWire", "War_HescoBarrier", true),
            RuinedWall = BuildMilitaryMapped("War_Ruined_Wall", "War_RuinedWall", true),
            AttackHeli = BuildMilitaryMapped("War_Attack_Heli", "War_AttackHeli", false),

            SteppeTerrainChunk = BuildSteppeMapped("Steppe_Terrain_Chunk", "Steppe_TerrainChunk", false),
            OakLarge = BuildSteppeMapped("Hunyuan_Oak_A", "Steppe_OakLarge", true),
            OakMedium = BuildSteppeMapped("Hunyuan_Oak_B", "Steppe_OakMedium", true),
            EucalyptusTall = BuildSteppeMapped("Hunyuan_Eucalyptus", "Steppe_EucalyptusTall", true),
            ScrubBush = BuildSteppeMapped("Steppe_Scrub_Bush", "Steppe_ScrubBush", false),
            FieldRock = BuildSteppeMapped("Steppe_FieldRock", "Steppe_FieldRock", true),

            FieldRadar = BuildMilitaryMapped("Mil_FieldRadar_Station", "Mil_FieldRadarStation", true),
            FuelDepot = BuildMilitaryMapped("Mil_Fuel_Tanker_Depot", "Mil_FuelDepot", true),
            CamoSupplyDepot = BuildMilitaryMapped("Mil_Camo_SupplyDepot", "Mil_CamoSupplyDepot", true),
            EarthRevetment = BuildMilitaryMapped("Mil_Earth_Revetment", "Mil_EarthRevetment", true),

            ModernT90MBT = BuildModernMilitary("Modern_T90MBT"),
            ModernBradleyIFV = BuildModernMilitary("Modern_BradleyIFV"),
            ModernBTR80APC = BuildModernMilitary("Modern_BTR80APC"),
            ModernHEMTTFuel = BuildModernMilitary("Modern_HEMTTFuel"),
            ModernPatriotTarget = BuildModernPatriotTarget(),
            EnemyGroundSentry = BuildEnemyGroundSentryPrefab(m),
        };
    }

    private static GameObject BuildEnemyGroundSentryPrefab(SceneMaterials mats)
    {
        string fbxPath = $"{ModernMilDir}/Enemy_GroundSentry.fbx";
        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (fbx == null)
        {
            Debug.LogWarning($"[ParamotorSceneBuilder] Missing sentry FBX: {fbxPath}");
            return null;
        }

        GameObject root = new GameObject("Enemy_GroundSentry");
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
        inst.name = "SentryVisual";

        // Distinct hostile desert-khaki fatigues + dark charcoal-slate armor vest + crimson-amber visor + gunmetal rifle
        Material matFatigue = BuildSolidUrpMat("Mat_Sentry_Fatigues", new Color(0.56f, 0.48f, 0.36f), 0.04f, 0.22f);
        Material matArmor = BuildSolidUrpMat("Mat_Sentry_ArmorVest", new Color(0.15f, 0.16f, 0.17f), 0.18f, 0.34f);
        Material matVisor = BuildSolidUrpMat("Mat_Sentry_VisorRed", new Color(0.75f, 0.16f, 0.12f), 0.35f, 0.85f, new Color(0.35f, 0.06f, 0.03f));
        Material matSkin = BuildSolidUrpMat("Mat_Sentry_Skin", new Color(0.74f, 0.57f, 0.44f), 0.0f, 0.22f);
        Material matRifle = BuildSolidUrpMat("Mat_Sentry_RifleMetal", new Color(0.11f, 0.12f, 0.13f), 0.62f, 0.42f);

        foreach (MeshRenderer mr in inst.GetComponentsInChildren<MeshRenderer>(true))
        {
            Material[] orig = mr.sharedMaterials;
            Material[] mapped = new Material[Mathf.Max(1, orig.Length)];
            for (int i = 0; i < mapped.Length; i++)
            {
                string n = (i < orig.Length && orig[i] != null) ? orig[i].name : "";
                if (n.Contains("Visor")) mapped[i] = matVisor;
                else if (n.Contains("Swat_Black")) mapped[i] = matArmor;
                else if (n.Contains("Skin")) mapped[i] = matSkin;
                else if (n.Contains("Rifle")) mapped[i] = matRifle;
                else mapped[i] = matFatigue;
            }
            mr.sharedMaterials = mapped;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
        }

        Transform upperPivot = FindDeepChild(inst.transform, "Sentry_Upper");
        Transform muzzlePoint = FindDeepChild(inst.transform, "Sentry_Muzzle");

        // Crisp additive starburst muzzle flash right at sentry rifle barrel tip
        GameObject flashObj = null;
        if (muzzlePoint != null)
        {
            flashObj = new GameObject("Sentry_MuzzleFlash");
            flashObj.transform.SetParent(muzzlePoint, false);
            flashObj.transform.localPosition = Vector3.zero;
            Vector3[] rots = { Vector3.zero, new Vector3(90f, 0f, 0f), new Vector3(0f, 90f, 0f) };
            for (int i = 0; i < rots.Length; i++)
            {
                GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
                q.name = $"FlashQ_{i}";
                q.transform.SetParent(flashObj.transform, false);
                q.transform.localRotation = Quaternion.Euler(rots[i]);
                q.transform.localScale = Vector3.one * 0.45f;
                var qmr = q.GetComponent<MeshRenderer>();
                qmr.sharedMaterial = mats.MuzzleFlash;
                qmr.shadowCastingMode = ShadowCastingMode.Off;
                qmr.receiveShadows = false;
            }
            flashObj.SetActive(false);
        }

        GroundStrikeTarget tgt = root.AddComponent<GroundStrikeTarget>();
        tgt.Configure(new Vector3(0f, 1.35f, 0f), health: 4, bonusScore: 8, explodes: false, priorityShooter: true);

        AudioClip[] sentryShots = {
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/enemy_infantry_shot_1.ogg"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/enemy_infantry_shot_2.ogg"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/enemy_infantry_shot_3.ogg"),
        };
        AudioClip[] whizClips = {
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/bullet_whiz_2.ogg"),
        };
        AudioClip[] hitMetalClips = {
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/bullet_hit_metal_1.wav"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/bullet_hit_metal_2.wav"),
        };

        EnemyGroundShooter shooter = root.AddComponent<EnemyGroundShooter>();
        shooter.Configure(upperPivot, muzzlePoint, flashObj, mats.EnemyAaTracer, tgt, null, sentryShots, whizClips, hitMetalClips);

        string prefabPath = $"{PrefabDir}/Enemy_GroundSentry.prefab";
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        Debug.Log($"[ParamotorSceneBuilder] Built Enemy_GroundSentry prefab: {prefabPath}");
        return saved;
    }

    // =========================================================================
    // ENEMY MACHINE GUN VEHICLE PREFAB (Assets/Prefabs/Enemy_MGVehicle.prefab)
    // Ready-Made CC0 Armored 4x4 MRAP + Articulated Rotating Roof Heavy Machine Gun Turret!
    // =========================================================================
    private static GameObject BuildEnemyMGVehiclePrefab(SceneMaterials mats)
    {
        string fbxPath = $"{ModernMilDir}/Modern_MGVehicle.fbx";
        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (fbx == null)
        {
            Debug.LogWarning($"[ParamotorSceneBuilder] Missing MG Vehicle FBX: {fbxPath}");
            return null;
        }

        Material matVehicle = BuildUrpLitMat(
            "Mat_Modern_MGVehicle",
            $"{ModernMilTexDir}/Modern_MGVehicle_Albedo.png",
            $"{ModernMilTexDir}/Modern_MGVehicle_Normal.png",
            $"{ModernMilTexDir}/Modern_MGVehicle_MetallicSmoothness.png",
            new Color(0.95f, 0.92f, 0.86f), 1.0f, 0.85f);

        GameObject root = new GameObject("Enemy_MGVehicle");
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
        PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        inst.name = "MGVehicle_Model";

        foreach (MeshRenderer mr in inst.GetComponentsInChildren<MeshRenderer>(true))
        {
            mr.sharedMaterials = new[] { matVehicle };
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
        }

        Transform rawYaw = FindDeepChild(inst.transform, "MGVehicle_TurretYaw");
        Transform rawPitch = FindDeepChild(inst.transform, "MGVehicle_GunPitch");
        Transform rawMuzzle = FindDeepChild(inst.transform, "MGVehicle_Muzzle");

        // Wrap Blender-imported turret/gun meshes inside clean Unity Y-up pivot nodes so Euler(0, yaw, 0) & Euler(-pitch, 0, 0) aim DEAD-ON!
        GameObject yawPivotObj = new GameObject("TurretYawPivot");
        yawPivotObj.transform.SetParent(root.transform, false);
        yawPivotObj.transform.position = rawYaw != null ? rawYaw.position : new Vector3(0f, 2.65f, -0.35f);
        yawPivotObj.transform.rotation = Quaternion.identity;

        GameObject pitchPivotObj = new GameObject("GunPitchPivot");
        pitchPivotObj.transform.SetParent(yawPivotObj.transform, false);
        pitchPivotObj.transform.position = rawPitch != null ? rawPitch.position : (yawPivotObj.transform.position + new Vector3(0f, 0.28f, 0.08f));
        pitchPivotObj.transform.rotation = Quaternion.identity;

        if (rawYaw != null) rawYaw.SetParent(yawPivotObj.transform, worldPositionStays: true);
        if (rawPitch != null) rawPitch.SetParent(pitchPivotObj.transform, worldPositionStays: true);

        GameObject muzzleObj = new GameObject("MuzzlePoint");
        muzzleObj.transform.SetParent(pitchPivotObj.transform, false);
        muzzleObj.transform.position = rawMuzzle != null ? rawMuzzle.position : (pitchPivotObj.transform.position + new Vector3(0f, 0.04f, 1.15f));
        muzzleObj.transform.localRotation = Quaternion.identity;

        // 1. Bold 3-Axis Starburst Heavy Machine Gun Muzzle Flash
        GameObject flashObj = new GameObject("MG_MuzzleFlash");
        flashObj.transform.SetParent(muzzleObj.transform, false);
        Vector3[] rots = { Vector3.zero, new Vector3(90f, 0f, 0f), new Vector3(0f, 90f, 0f) };
        for (int i = 0; i < rots.Length; i++)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = $"FlashQ_{i}";
            q.transform.SetParent(flashObj.transform, false);
            q.transform.localRotation = Quaternion.Euler(rots[i]);
            q.transform.localScale = Vector3.one * 0.82f;
            var qmr = q.GetComponent<MeshRenderer>();
            qmr.sharedMaterial = mats.MuzzleFlash;
            qmr.shadowCastingMode = ShadowCastingMode.Off;
            qmr.receiveShadows = false;
        }
        flashObj.SetActive(false);

        // 2. Crimson-Amber Aim Telegraph Sight Gleam (flashes right before each 10-15 round burst!)
        GameObject telegraphObj = GameObject.CreatePrimitive(PrimitiveType.Quad);
        UnityEngine.Object.DestroyImmediate(telegraphObj.GetComponent<Collider>());
        telegraphObj.name = "MG_AimTelegraph";
        telegraphObj.transform.SetParent(muzzleObj.transform, false);
        telegraphObj.transform.localPosition = new Vector3(0f, 0f, 0.14f);
        telegraphObj.transform.localScale = Vector3.one * 0.72f;
        var tmr = telegraphObj.GetComponent<MeshRenderer>();
        tmr.sharedMaterial = mats.LockReticle;
        tmr.shadowCastingMode = ShadowCastingMode.Off;
        tmr.receiveShadows = false;
        telegraphObj.SetActive(false);

        // 3. Rear Tire Steppe Dust Trail VFX
        GameObject dustObj = new GameObject("TireDustVFX");
        dustObj.transform.SetParent(root.transform, false);
        dustObj.transform.localPosition = new Vector3(0f, 0.35f, -2.85f);
        dustObj.transform.localRotation = Quaternion.Euler(-18f, 180f, 0f);
        ParticleSystem dustPs = dustObj.AddComponent<ParticleSystem>();
        var dm = dustPs.main;
        dm.loop = true;
        dm.playOnAwake = false;
        dm.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
        dm.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, 8.5f);
        dm.startSize = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
        dm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.84f, 0.72f, 0.54f, 0.52f), new Color(0.74f, 0.62f, 0.46f, 0.28f));
        dm.maxParticles = 18;
        var dem = dustPs.emission;
        dem.rateOverTime = 14f;
        var dsh = dustPs.shape;
        dsh.shapeType = ParticleSystemShapeType.Box;
        dsh.scale = new Vector3(2.4f, 0.3f, 0.4f);
        var dpr = dustObj.GetComponent<ParticleSystemRenderer>();
        dpr.sharedMaterial = mats.ImpactDust;
        dpr.shadowCastingMode = ShadowCastingMode.Off;

        // 4. Barrel Gunsmoke Wisps VFX
        GameObject bSmokeObj = new GameObject("BarrelSmokeVFX");
        bSmokeObj.transform.SetParent(muzzleObj.transform, false);
        bSmokeObj.transform.localRotation = Quaternion.Euler(-75f, 0f, 0f);
        ParticleSystem bSmokePs = bSmokeObj.AddComponent<ParticleSystem>();
        var bsm = bSmokePs.main;
        bsm.loop = false;
        bsm.playOnAwake = false;
        bsm.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
        bsm.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 3.2f);
        bsm.startSize = new ParticleSystem.MinMaxCurve(0.45f, 1.35f);
        bsm.startColor = new Color(0.82f, 0.78f, 0.72f, 0.48f);
        bsm.maxParticles = 10;
        var bsem = bSmokePs.emission;
        bsem.rateOverTime = 0f;
        var bspr = bSmokeObj.GetComponent<ParticleSystemRenderer>();
        bspr.sharedMaterial = mats.TrailSmoke;
        bspr.shadowCastingMode = ShadowCastingMode.Off;

        // 5. Destruction Fireball, Sparks & Billowing Wreck Smoke VFX!
        GameObject expFireObj = new GameObject("ExplosionFireVFX");
        expFireObj.transform.SetParent(root.transform, false);
        expFireObj.transform.localPosition = new Vector3(0f, 1.6f, 0f);
        ParticleSystem expFirePs = expFireObj.AddComponent<ParticleSystem>();
        var efm = expFirePs.main;
        efm.loop = false;
        efm.playOnAwake = false;
        efm.duration = 0.85f;
        efm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
        efm.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 11.0f);
        efm.startSize = new ParticleSystem.MinMaxCurve(2.2f, 5.2f);
        efm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.78f, 0.22f, 1f), new Color(1f, 0.32f, 0.06f, 0.9f));
        efm.maxParticles = 24;
        var efem = expFirePs.emission;
        efem.rateOverTime = 0f;
        efem.SetBursts(new[] { new ParticleSystem.Burst(0f, 20) });
        var efsh = expFirePs.shape;
        efsh.shapeType = ParticleSystemShapeType.Sphere;
        efsh.radius = 1.3f;
        var efpr = expFireObj.GetComponent<ParticleSystemRenderer>();
        efpr.sharedMaterial = mats.BaseFire;
        efpr.shadowCastingMode = ShadowCastingMode.Off;

        GameObject expSparkObj = new GameObject("ExplosionSparkVFX");
        expSparkObj.transform.SetParent(root.transform, false);
        expSparkObj.transform.localPosition = new Vector3(0f, 1.9f, 0f);
        ParticleSystem expSparkPs = expSparkObj.AddComponent<ParticleSystem>();
        var esm = expSparkPs.main;
        esm.loop = false;
        esm.playOnAwake = false;
        esm.duration = 0.8f;
        esm.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.85f);
        esm.startSpeed = new ParticleSystem.MinMaxCurve(9f, 22f);
        esm.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
        esm.gravityModifier = 1.4f;
        esm.maxParticles = 26;
        var esem = expSparkPs.emission;
        esem.rateOverTime = 0f;
        esem.SetBursts(new[] { new ParticleSystem.Burst(0f, 24) });
        var essh = expSparkPs.shape;
        essh.shapeType = ParticleSystemShapeType.Hemisphere;
        essh.radius = 1.1f;
        var espr = expSparkObj.GetComponent<ParticleSystemRenderer>();
        espr.renderMode = ParticleSystemRenderMode.Stretch;
        espr.lengthScale = 3.2f;
        espr.sharedMaterial = mats.ImpactSpark;
        espr.shadowCastingMode = ShadowCastingMode.Off;

        GameObject wreckSmokeObj = new GameObject("WreckSmokeVFX");
        wreckSmokeObj.transform.SetParent(root.transform, false);
        wreckSmokeObj.transform.localPosition = new Vector3(0f, 1.8f, 0f);
        wreckSmokeObj.transform.localRotation = Quaternion.Euler(-85f, 0f, 0f);
        ParticleSystem wreckSmokePs = wreckSmokeObj.AddComponent<ParticleSystem>();
        var wsm = wreckSmokePs.main;
        wsm.loop = true;
        wsm.playOnAwake = false;
        wsm.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.6f);
        wsm.startSpeed = new ParticleSystem.MinMaxCurve(4.2f, 7.5f);
        wsm.startSize = new ParticleSystem.MinMaxCurve(2.6f, 6.8f);
        wsm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.12f, 0.11f, 0.11f, 0.88f), new Color(0.24f, 0.22f, 0.20f, 0.62f));
        wsm.maxParticles = 22;
        var wsem = wreckSmokePs.emission;
        wsem.rateOverTime = 10f;
        var wssh = wreckSmokePs.shape;
        wssh.shapeType = ParticleSystemShapeType.Cone;
        wssh.angle = 18f;
        wssh.radius = 1.2f;
        var wspr = wreckSmokeObj.GetComponent<ParticleSystemRenderer>();
        wspr.sharedMaterial = mats.BaseSmoke;
        wspr.shadowCastingMode = ShadowCastingMode.Off;

        // 6. Wire GroundStrikeTarget (so our paramotor crew can shoot back!) + EnemyMachineGunVehicle Controller
        GroundStrikeTarget tgt = root.AddComponent<GroundStrikeTarget>();
        tgt.Configure(new Vector3(0f, 2.2f, 0f), health: 48, bonusScore: 60, explodes: true, priorityShooter: true);

        AudioClip mgClip1 = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/heavy_mg_shot_1.ogg");
        AudioClip mgClip2 = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/heavy_mg_shot_2.ogg");
        AudioClip mgClip3 = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/heavy_mg_shot_3.ogg");
        AudioClip mgClip4 = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/heavy_mg_shot_4.mp3");
        AudioClip[] mgClips = new[] { mgClip1, mgClip2, mgClip3, mgClip4 };
        AudioClip fallbackShot = mgClip1 ?? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/ak47_shot.wav");
        AudioClip dieselEngineClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/armored_engine_loop.ogg");
        AudioClip expClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/explosion.mp3");
        AudioClip[] whizClips = new[] {
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/bullet_whiz_2.ogg"),
        };
        AudioClip[] hitMetalClips = new[] {
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/bullet_hit_metal_1.wav"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/bullet_hit_metal_2.wav"),
        };

        EnemyMachineGunVehicle boss = root.AddComponent<EnemyMachineGunVehicle>();
        boss.Configure(
            yawPivotObj.transform, pitchPivotObj.transform, muzzleObj.transform,
            flashObj, telegraphObj, tgt,
            dustPs, bSmokePs, expFirePs, expSparkPs, wreckSmokePs,
            mats.EnemyAaTracer, fallbackShot, expClip, mgClips, dieselEngineClip, whizClips, hitMetalClips);

        string prefabPath = $"{PrefabDir}/Enemy_MGVehicle.prefab";
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        Debug.Log($"[ParamotorSceneBuilder] Built Enemy_MGVehicle Boss Prefab: {prefabPath}");
        return saved;
    }

    private static float EstimateSteppeHeight(float x)
    {
        float ax = Mathf.Abs(x);
        if (ax <= 10.0f) return 0.02f;
        if (ax <= 92.0f) return 0.08f;
        float f = Mathf.Clamp01((ax - 92.0f) / 68.0f);
        return 0.10f + f * f * 3.2f;
    }

    // =========================================================================
    // OPEN SEMI-ARID STEPPE MILITARY OPERATIONS CHUNK BUILDER
    // (Rolling Dry Plain, Graded Dirt Military Road, Mediterranean Oak & Eucalyptus Groves,
    //  Strictly Military Field Outposts, Radar Stations, Fuel Depots, Tank Revetments & Convoys!)
    // =========================================================================
    private static WorldChunk BuildUrbanWorldChunk(
        string chunkName, Vector3 pos, Transform parent,
        UrbanPrefabs up, SceneMaterials mats,
        GameObject coinPrefab, GameObject obsPrefab, GameObject shieldPrefab, GameObject boostPrefab, GameObject adPrefab,
        bool hasEnemyCompound, float compoundSide,
        int seed)
    {
        UnityEngine.Random.InitState(seed);
        GameObject chunkObj = new GameObject(chunkName);
        chunkObj.transform.SetParent(parent, false);
        chunkObj.transform.position = pos;

        // 1. Sculpted Seamless 300m-Wide Rolling Semi-Arid Steppe Plain Mesh (with meandering dirt military supply track!)
        if (up.SteppeTerrainChunk != null)
        {
            GameObject terrain = (GameObject)PrefabUtility.InstantiatePrefab(up.SteppeTerrainChunk, chunkObj.transform);
            terrain.name = "SteppePlain_Terrain";
            terrain.transform.localPosition = Vector3.zero;
        }

        // Far horizon extension skirt (960m wide) seamlessly matching Steppe_Plain PBR beyond the sculpted 300m corridor
        GameObject skirt = GameObject.CreatePrimitive(PrimitiveType.Quad);
        UnityEngine.Object.DestroyImmediate(skirt.GetComponent<Collider>());
        skirt.name = "SteppeHorizonSkirt";
        skirt.transform.SetParent(chunkObj.transform, false);
        skirt.transform.localPosition = new Vector3(0f, -0.35f, 0f);
        skirt.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        skirt.transform.localScale = new Vector3(960f, ChunkLength + 0.6f, 1f);
        var skirtMr = skirt.GetComponent<MeshRenderer>();
        skirtMr.sharedMaterial = mats.SteppeHorizon;
        skirtMr.shadowCastingMode = ShadowCastingMode.Off;
        skirtMr.receiveShadows = true;

        // 2. REALISTIC MODERN MILITARY GROUND TARGETS (T-90AM Tanks, M2 Bradley IFVs, BTR-80 APCs,
        //    M978 HEMTT Fuel Tankers, Fortified Watchtowers, 6x6 Cargo Trucks & Patriot SAM Batteries!)
        //    Placed cleanly along the steppe road shoulders within the paramotor's forward firing envelope.
        GameObject milGroup = new GameObject("ModernMilitaryTargets");
        milGroup.transform.SetParent(chunkObj.transform, false);
        var reservedZones = new List<Vector2>(6);

        GroundStrikeTarget PlaceMilitaryTarget(GameObject prefab, string objName, float mx, float mz, float yawDeg, float scale, Vector3 aimOffset, int hp, int bonusScore, bool explodes)
        {
            if (prefab == null) return null;
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, milGroup.transform);
            go.name = objName;
            go.transform.localPosition = new Vector3(mx, EstimateSteppeHeight(mx) - 0.08f, mz);
            go.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            go.transform.localScale = Vector3.one * scale;
            GroundStrikeTarget gst = go.AddComponent<GroundStrikeTarget>();
            gst.Configure(aimOffset, health: hp, bonusScore: bonusScore, explodes: explodes);
            reservedZones.Add(new Vector2(mx, mz));
            return gst;
        }

        AudioClip[] sentryShotClips = {
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/enemy_infantry_shot_1.ogg"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/enemy_infantry_shot_2.ogg"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/enemy_infantry_shot_3.ogg"),
        };
        AudioClip[] bulletWhizClips = {
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/bullet_whiz_2.ogg"),
        };
        AudioClip[] bulletHitClips = {
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/bullet_hit_metal_1.wav"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/bullet_hit_metal_2.wav"),
        };

        void PlaceEnemySentry(Transform sentryParent, string objName, Vector3 localPos, float yawDeg, GroundStrikeTarget parentStructure = null)
        {
            if (up.EnemyGroundSentry == null) return;
            GameObject sGo = (GameObject)PrefabUtility.InstantiatePrefab(up.EnemyGroundSentry, sentryParent);
            sGo.name = objName;
            sGo.transform.localPosition = localPos;
            sGo.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            sGo.transform.localScale = Vector3.one;

            GroundStrikeTarget selfTgt = sGo.GetComponent<GroundStrikeTarget>();
            EnemyGroundShooter shooter = sGo.GetComponent<EnemyGroundShooter>();
            if (shooter != null && selfTgt != null)
            {
                Transform upper = FindDeepChild(sGo.transform, "Sentry_Upper");
                Transform muzzle = FindDeepChild(sGo.transform, "Sentry_Muzzle");
                Transform flashTr = FindDeepChild(sGo.transform, "Sentry_MuzzleFlash");
                shooter.Configure(upper, muzzle, flashTr != null ? flashTr.gameObject : null, mats.EnemyAaTracer, selfTgt, parentStructure, sentryShotClips, bulletWhizClips, bulletHitClips);
            }
            if (sentryParent == milGroup.transform)
                reservedZones.Add(new Vector2(localPos.x, localPos.z));
        }

        // Keep rear Start-camera chunks (z < 0) initially clear of military targets until they recycle forward into combat!
        if (pos.z < -5f)
            milGroup.SetActive(false);
        bool isStartChunk = Mathf.Abs(pos.z) < 5f;
        if (!isStartChunk)
        {
            float mainSide = ((seed / 41) % 2 == 0) ? 1f : -1f;
            int variant = Mathf.Abs(seed / 41) % 3;

            // Target 1 (Near-forward shoulder): Fortified Concrete Watchtower (+ rooftop Sentry!) OR Patriot SAM Battery
            if (variant == 1 && up.ModernPatriotTarget != null)
            {
                PlaceMilitaryTarget(
                    up.ModernPatriotTarget, "Target_PatriotBattery",
                    mainSide * 21.5f, -13.0f, mainSide > 0f ? -115f : 115f, 1.0f,
                    new Vector3(0f, 3.2f, 0f), hp: 19, bonusScore: 20, explodes: true);
            }
            else if (up.Watchtower != null)
            {
                GroundStrikeTarget wtTarget = PlaceMilitaryTarget(
                    up.Watchtower, "Target_MilitaryWatchtower",
                    mainSide * 18.5f, -14.0f, mainSide > 0f ? -95f : 95f, 0.96f,
                    new Vector3(0f, 6.2f, 0f), hp: 14, bonusScore: 12, explodes: false);

                // Standing Watchtower Rooftop Sentry firing up at the Paramotor (and targetable by our crew!)
                if (wtTarget != null)
                {
                    Vector3 rooftopWorldOffset = wtTarget.transform.localRotation * (new Vector3(-0.55f, 7.36f, 0.75f) * 0.96f);
                    PlaceEnemySentry(
                        milGroup.transform, "Sentry_Watchtower",
                        wtTarget.transform.localPosition + rooftopWorldOffset,
                        mainSide > 0f ? -135f : 135f,
                        parentStructure: wtTarget);
                }
            }

            // Ground Enemy Riflemen positioned on road shoulders beside cover firing upward at the Paramotor!
            float s1x = mainSide * 13.8f;
            float s1z = -2.5f;
            PlaceEnemySentry(milGroup.transform, "Sentry_Ground_A", new Vector3(s1x, EstimateSteppeHeight(s1x), s1z), mainSide > 0f ? -135f : 135f);

            float s2x = -mainSide * 13.6f;
            float s2z = 16.5f;
            PlaceEnemySentry(milGroup.transform, "Sentry_Ground_B", new Vector3(s2x, EstimateSteppeHeight(s2x), s2z), mainSide > 0f ? 140f : -140f);

            // Target 2 (Opposite shoulder): Modern Main Battle Tank (T-90AM) OR M2 Bradley IFV (heavy armored explosive kills!)
            bool spawnTank = (variant != 2);
            if (spawnTank && up.ModernT90MBT != null)
            {
                PlaceMilitaryTarget(
                    up.ModernT90MBT, "Target_T90_MBT",
                    -mainSide * 16.5f, 8.5f, mainSide > 0f ? 28f : -28f, 1.05f,
                    new Vector3(0f, 2.0f, 0f), hp: 18, bonusScore: 15, explodes: true);
            }
            else if (up.ModernBradleyIFV != null)
            {
                PlaceMilitaryTarget(
                    up.ModernBradleyIFV, "Target_Bradley_IFV",
                    -mainSide * 16.5f, 8.5f, mainSide > 0f ? 32f : -32f, 1.08f,
                    new Vector3(0f, 2.2f, 0f), hp: 15, bonusScore: 15, explodes: true);
            }

            // Target 3 (Secondary flank): Fuel Tanker (explodes!) vs BTR-80 APC / Cargo Truck (disabled with smoke, no explosion!)
            if (variant == 0 && up.ModernHEMTTFuel != null)
            {
                PlaceMilitaryTarget(
                    up.ModernHEMTTFuel, "Target_HEMTT_FuelTanker",
                    mainSide * 16.8f, 17.5f, mainSide > 0f ? -160f : 160f, 1.0f,
                    new Vector3(0f, 2.1f, 0f), hp: 12, bonusScore: 14, explodes: true);
            }
            else if (variant == 1 && up.ModernBTR80APC != null)
            {
                PlaceMilitaryTarget(
                    up.ModernBTR80APC, "Target_BTR80_APC",
                    -mainSide * 18.0f, -18.5f, mainSide > 0f ? 148f : -148f, 1.05f,
                    new Vector3(0f, 2.0f, 0f), hp: 14, bonusScore: 12, explodes: false);
            }
            else if (up.MilitaryTruck != null)
            {
                PlaceMilitaryTarget(
                    up.MilitaryTruck, "Target_CargoTruck6x6",
                    mainSide * 16.5f, 16.5f, mainSide > 0f ? -158f : 158f, 1.08f,
                    new Vector3(0f, 2.1f, 0f), hp: 11, bonusScore: 10, explodes: false);
            }
        }

        // 3. GOLDEN-HOUR MEDITERRANEAN OAK GROVES, SCATTERED FIELD TREES, SCRUB & ARID ROCKS
        //    (Automatically maintains 11.5m clearance around every military target so ZERO trees clip into tanks/watchtowers!)
        GameObject foliageGroup = new GameObject("SteppeTreesAndFoliage");
        foliageGroup.transform.SetParent(chunkObj.transform, false);
        GameObject[] oakPool = { up.OakLarge, up.OakMedium, up.OakLarge, up.OakMedium };

        bool IsNearMilitaryTarget(float x, float z, float minDist)
        {
            float d2 = minDist * minDist;
            for (int r = 0; r < reservedZones.Count; r++)
            {
                float dx = x - reservedZones[r].x;
                float dz = z - reservedZones[r].y;
                if (dx * dx + dz * dz < d2) return true;
            }
            return false;
        }

        for (int sideIdx = 0; sideIdx < 2; sideIdx++)
        {
            float side = sideIdx == 0 ? -1f : 1f;

            // 3a. Stately Hero Mediterranean Oaks flanking the dusty plain & curved dirt tracks (casting long golden-hour shadows!)
            float[] innerZs = { -22f, -6f, 11f, 24f };
            for (int t = 0; t < innerZs.Length; t++)
            {
                float tz = innerZs[t] + UnityEngine.Random.Range(-3.2f, 3.2f);
                // Keep outer curved dirt tracks (~26..38m) visually clear while framing both sides organically
                float txAbs = (t % 2 == 0)
                    ? UnityEngine.Random.Range(15.5f, 23.5f)
                    : UnityEngine.Random.Range(40.5f, 54.0f);
                float tx = side * txAbs;
                if (IsNearMilitaryTarget(tx, tz, 12.0f))
                {
                    txAbs = UnityEngine.Random.Range(33.0f, 44.0f);
                    tx = side * txAbs;
                }
                GameObject tSrc = oakPool[(seed + t * 3 + sideIdx) % oakPool.Length];
                if (tSrc == null) continue;

                GameObject tree = (GameObject)PrefabUtility.InstantiatePrefab(tSrc, foliageGroup.transform);
                tree.name = $"SteppeOak_{(side < 0 ? "L" : "R")}_{t}";
                tree.transform.localPosition = new Vector3(tx, EstimateSteppeHeight(tx) - 0.16f, tz);
                tree.transform.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                float sc = UnityEngine.Random.Range(0.88f, 1.24f);
                tree.transform.localScale = new Vector3(sc * UnityEngine.Random.Range(0.95f, 1.08f), sc * UnityEngine.Random.Range(0.88f, 1.04f), sc);

                // Natural companion oak forming 2-tree Mediterranean copses on alternating slots
                if ((t == 0 || t == 2) && up.OakMedium != null)
                {
                    float mx = tx + side * UnityEngine.Random.Range(5.2f, 8.8f);
                    float mz = tz + UnityEngine.Random.Range(-4.8f, 4.8f);
                    if (!IsNearMilitaryTarget(mx, mz, 11.0f))
                    {
                        GameObject mate = (GameObject)PrefabUtility.InstantiatePrefab(up.OakMedium, foliageGroup.transform);
                        mate.name = $"SteppeOakMate_{(side < 0 ? "L" : "R")}_{t}";
                        mate.transform.localPosition = new Vector3(mx, EstimateSteppeHeight(mx) - 0.16f, mz);
                        mate.transform.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                        float msc = UnityEngine.Random.Range(0.64f, 0.90f);
                        mate.transform.localScale = Vector3.one * msc;
                    }
                }

                // Low dry scrub bush tucked naturally beside hero oak roots
                if (up.ScrubBush != null)
                {
                    float bx = tx - side * UnityEngine.Random.Range(2.4f, 4.6f);
                    float bz = tz + UnityEngine.Random.Range(-3.2f, 3.2f);
                    if (!IsNearMilitaryTarget(bx, bz, 9.0f))
                    {
                        GameObject bush = (GameObject)PrefabUtility.InstantiatePrefab(up.ScrubBush, foliageGroup.transform);
                        bush.name = $"SteppeScrubRoot_{(side < 0 ? "L" : "R")}_{t}";
                        bush.transform.localPosition = new Vector3(bx, EstimateSteppeHeight(bx) - 0.08f, bz);
                        bush.transform.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                        bush.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.70f, 1.15f);
                    }
                }
            }

            // 2b. Rich Distant Agricultural Field Windbreak Groves across the sunlit outer plain (|x| = 58m .. 152m)
            for (int dt = 0; dt < 8; dt++)
            {
                float dtxAbs = (dt < 4)
                    ? UnityEngine.Random.Range(58f, 96f)
                    : UnityEngine.Random.Range(98f, 152f);
                float dtx = side * dtxAbs;
                float dtz = -26f + (dt % 4) * 16.5f + UnityEngine.Random.Range(-5.5f, 5.5f);
                GameObject dSrc = (dt == 5 && up.EucalyptusTall != null)
                    ? up.EucalyptusTall
                    : ((dt % 2 == 0) ? up.OakLarge : up.OakMedium);
                if (dSrc == null) continue;

                GameObject dTree = (GameObject)PrefabUtility.InstantiatePrefab(dSrc, foliageGroup.transform);
                dTree.name = $"DistantSteppeTree_{(side < 0 ? "L" : "R")}_{dt}";
                dTree.transform.localPosition = new Vector3(dtx, EstimateSteppeHeight(dtx) - 0.20f, dtz);
                dTree.transform.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                float dsc = UnityEngine.Random.Range(0.84f, 1.28f);
                dTree.transform.localScale = Vector3.one * dsc;
                foreach (var r in dTree.GetComponentsInChildren<Renderer>(true))
                    r.shadowCastingMode = (dtxAbs < 118f) ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }

            // 2c. Weathered arid field rocks with subtle dry scrub tucked naturally alongside (no isolated dark dots on open flat dirt!)
            if (up.FieldRock != null)
            {
                for (int rk = 0; rk < 2; rk++)
                {
                    float rx = side * (rk == 0 ? UnityEngine.Random.Range(15.5f, 25.0f) : UnityEngine.Random.Range(42.0f, 68.0f));
                    float rz = (rk == 0 ? -12f : 14f) + UnityEngine.Random.Range(-7f, 7f);
                    GameObject rock = (GameObject)PrefabUtility.InstantiatePrefab(up.FieldRock, foliageGroup.transform);
                    rock.name = $"FieldRock_{(side < 0 ? "L" : "R")}_{rk}";
                    rock.transform.localPosition = new Vector3(rx, EstimateSteppeHeight(rx) - 0.16f, rz);
                    rock.transform.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                    float rsc = UnityEngine.Random.Range(0.70f, 1.22f);
                    rock.transform.localScale = new Vector3(rsc * 1.15f, rsc * 0.78f, rsc);

                    if (up.ScrubBush != null)
                    {
                        GameObject scrub = (GameObject)PrefabUtility.InstantiatePrefab(up.ScrubBush, foliageGroup.transform);
                        scrub.name = $"RockScrub_{(side < 0 ? "L" : "R")}_{rk}";
                        float sx = rx + side * UnityEngine.Random.Range(1.2f, 2.4f);
                        float sz = rz + UnityEngine.Random.Range(-1.5f, 1.5f);
                        scrub.transform.localPosition = new Vector3(sx, EstimateSteppeHeight(sx) - 0.06f, sz);
                        scrub.transform.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                        scrub.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.85f, 1.25f);
                    }
                }
            }
        }

        // 3. Gameplay Content Container (ALL aerial balloons, crates & coins REMOVED — pure open-sky flight!)
        GameObject contentObj = new GameObject("Content");
        contentObj.transform.SetParent(chunkObj.transform, false);
        ChunkContent content = contentObj.AddComponent<ChunkContent>();

        GameObject[] coins = new GameObject[0];
        GameObject[] obstacles = new GameObject[0];
        GameObject[] shields = new GameObject[0];
        GameObject[] boosts = new GameObject[0];

        content.Configure(coins, obstacles, shields, boosts, FlightAltitudeY);

        // Pure golden-hour natural steppe corridor — NO air defenses, NO urban buildings, NO tents!
        WorldChunk wc = chunkObj.AddComponent<WorldChunk>();
        wc.Configure(ChunkLength, content, new AirDefenseController[0]);
        return wc;
    }

    // =========================================================================
    // REUSABLE START AIRSTRIP CHUNK PREFAB (Assets/Prefabs/Steppe_StartChunk.prefab)
    // Seamless 60m Golden-Hour Forward Launch Airstrip + Concrete Takeoff Pad (Y = 0.36m)
    // + Runway Edge Solar Lights + Striped Aviation Windsock + Oak Groves!
    // =========================================================================
    private static GameObject BuildStartChunkPrefab(UrbanPrefabs up, SceneMaterials mats)
    {
        UnityEngine.Random.InitState(707);

        Material matSteel = BuildSolidUrpMat("Mat_Start_DarkSteel", new Color(0.14f, 0.16f, 0.18f), 0.72f, 0.52f);
        Material matPad = BuildSolidUrpMat("Mat_Start_ConcretePad", new Color(0.58f, 0.55f, 0.49f), 0.04f, 0.18f);
        Material matWhite = BuildSolidUrpMat("Mat_Start_RunwayWhite", new Color(0.93f, 0.91f, 0.85f), 0.0f, 0.24f);
        Material matGold = BuildSolidUrpMat("Mat_Start_GoldBeacon", new Color(1.0f, 0.84f, 0.26f), 0.62f, 0.84f, new Color(1.35f, 0.92f, 0.18f));
        Material matOrange = BuildSolidUrpMat("Mat_Start_WindsockOrange", new Color(0.95f, 0.38f, 0.10f), 0.0f, 0.25f);
        Material matCrate = BuildSolidUrpMat("Mat_Start_FieldCrate", new Color(0.32f, 0.34f, 0.24f), 0.12f, 0.28f);

        GameObject root = new GameObject("Steppe_StartChunk");

        // 1. Seamless 60m Steppe Plain & Far Horizon Skirt
        if (up.SteppeTerrainChunk != null)
        {
            GameObject terrain = (GameObject)PrefabUtility.InstantiatePrefab(up.SteppeTerrainChunk, root.transform);
            terrain.name = "SteppePlain_Terrain";
            terrain.transform.localPosition = Vector3.zero;
        }

        GameObject skirt = GameObject.CreatePrimitive(PrimitiveType.Quad);
        UnityEngine.Object.DestroyImmediate(skirt.GetComponent<Collider>());
        skirt.name = "SteppeHorizonSkirt";
        skirt.transform.SetParent(root.transform, false);
        skirt.transform.localPosition = new Vector3(0f, -0.35f, 0f);
        skirt.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        skirt.transform.localScale = new Vector3(960f, ChunkLength + 0.6f, 1f);
        var skirtMr = skirt.GetComponent<MeshRenderer>();
        skirtMr.sharedMaterial = mats.SteppeHorizon;
        skirtMr.shadowCastingMode = ShadowCastingMode.Off;
        skirtMr.receiveShadows = true;

        GameObject AddBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool castShadows = true)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(box.GetComponent<Collider>());
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = pos;
            box.transform.localScale = scale;
            var mr = box.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = true;
            return box;
        }

        // 2. Concrete Takeoff Runway Pad (top flush at Y = 0.36m, matching trike wheel contact & Steppe_FinishChunk!)
        GameObject stripRoot = new GameObject("StartRunwayStrip");
        stripRoot.transform.SetParent(root.transform, false);

        AddBox(stripRoot.transform, "TakeoffRunwayPad", new Vector3(0f, 0.22f, 0f), new Vector3(20.4f, 0.28f, 54.0f), matPad, castShadows: false);
        AddBox(stripRoot.transform, "StartBorder_L", new Vector3(-9.75f, 0.368f, 0f), new Vector3(0.38f, 0.025f, 52.4f), matGold, castShadows: false);
        AddBox(stripRoot.transform, "StartBorder_R", new Vector3(9.75f, 0.368f, 0f), new Vector3(0.38f, 0.025f, 52.4f), matGold, castShadows: false);

        // Rear entry threshold bars at Z = -22m
        for (int k = 0; k < 6; k++)
        {
            float kx = -7.0f + k * 2.8f;
            AddBox(stripRoot.transform, $"StartThreshold_{k}", new Vector3(kx, 0.368f, -21.5f), new Vector3(1.25f, 0.022f, 4.6f), matWhite, castShadows: false);
        }

        // Subtle launch staging box framing the grounded Paramotor & laid-down canopy (Z = -4.8 .. +2.2m)
        AddBox(stripRoot.transform, "StagingLine_Front", new Vector3(0f, 0.369f, 2.2f), new Vector3(7.4f, 0.022f, 0.34f), matWhite, castShadows: false);
        AddBox(stripRoot.transform, "StagingLine_Back", new Vector3(0f, 0.369f, -4.8f), new Vector3(7.4f, 0.022f, 0.34f), matWhite, castShadows: false);
        AddBox(stripRoot.transform, "StagingLine_L", new Vector3(-3.55f, 0.369f, -1.3f), new Vector3(0.32f, 0.022f, 6.8f), matWhite, castShadows: false);
        AddBox(stripRoot.transform, "StagingLine_R", new Vector3(3.55f, 0.369f, -1.3f), new Vector3(0.32f, 0.022f, 6.8f), matWhite, castShadows: false);

        // Forward centerline takeoff dashes guiding the ground roll straight ahead
        float[] dashZs = { 6.5f, 13.5f, 20.5f };
        for (int d = 0; d < dashZs.Length; d++)
            AddBox(stripRoot.transform, $"TakeoffDash_{d}", new Vector3(0f, 0.368f, dashZs[d]), new Vector3(0.60f, 0.022f, 3.8f), matGold, castShadows: false);

        // 3. Low Solar Runway Edge Lights along both sides
        float[] markerZs = { -18f, -6f, 6f, 18f };
        for (int m = 0; m < markerZs.Length; m++)
        {
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1f : 1f;
                string tag = side < 0 ? "L" : "R";
                AddBox(stripRoot.transform, $"EdgePost_{m}_{tag}", new Vector3(side * 10.6f, 0.48f, markerZs[m]), new Vector3(0.22f, 0.85f, 0.22f), matSteel);
                GameObject lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                UnityEngine.Object.DestroyImmediate(lamp.GetComponent<Collider>());
                lamp.name = $"EdgeLamp_{m}_{tag}";
                lamp.transform.SetParent(stripRoot.transform, false);
                lamp.transform.localPosition = new Vector3(side * 10.6f, 0.98f, markerZs[m]);
                lamp.transform.localScale = Vector3.one * 0.34f;
                var lmr = lamp.GetComponent<MeshRenderer>();
                lmr.sharedMaterial = matGold;
                lmr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // 4. Classic Aviation Striped Windsock Pole beside the Takeoff Strip (left-forward at X = -12.6, Z = +11.5)
        GameObject sockRoot = new GameObject("AviationWindsock");
        sockRoot.transform.SetParent(root.transform, false);
        sockRoot.transform.localPosition = new Vector3(-12.6f, EstimateSteppeHeight(-12.6f), 11.5f);
        AddBox(sockRoot.transform, "WindsockPole", new Vector3(0f, 2.85f, 0f), new Vector3(0.14f, 5.7f, 0.14f), matSteel);
        for (int seg = 0; seg < 4; seg++)
        {
            float r = Mathf.Lerp(0.36f, 0.16f, seg / 3f);
            GameObject cone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            UnityEngine.Object.DestroyImmediate(cone.GetComponent<Collider>());
            cone.name = $"WindsockSeg_{seg}";
            cone.transform.SetParent(sockRoot.transform, false);
            cone.transform.localPosition = new Vector3(0.35f + seg * 0.46f, 5.45f - seg * 0.08f, -0.15f * seg);
            cone.transform.localRotation = Quaternion.Euler(0f, 18f, -80f);
            cone.transform.localScale = new Vector3(r * 2f, 0.24f, r * 2f);
            cone.GetComponent<MeshRenderer>().sharedMaterial = (seg % 2 == 0) ? matOrange : matWhite;
        }

        // Compact staging flight gear crates off the left runway edge (far clear of Start camera!)
        AddBox(stripRoot.transform, "LaunchGearCrate_A", new Vector3(-13.4f, 0.58f, -2.5f), new Vector3(1.6f, 1.0f, 1.1f), matCrate);
        AddBox(stripRoot.transform, "LaunchGearCrate_B", new Vector3(-13.8f, 0.45f, -4.1f), new Vector3(1.1f, 0.75f, 1.0f), matCrate);

        // 5. Sunlit Mediterranean Oak Trees framing the Start Airstrip (strictly outside |x| = 24m!)
        GameObject foliageGroup = new GameObject("StartSteppeTrees");
        foliageGroup.transform.SetParent(root.transform, false);
        GameObject[] oakPool = { up.OakLarge, up.OakMedium };
        for (int sideIdx = 0; sideIdx < 2; sideIdx++)
        {
            float side = sideIdx == 0 ? -1f : 1f;
            float[] treeZs = { -22f, -9f, 9f, 23f };
            for (int t = 0; t < treeZs.Length; t++)
            {
                float tx = side * (t % 2 == 0 ? UnityEngine.Random.Range(25f, 36f) : UnityEngine.Random.Range(45f, 68f));
                GameObject tSrc = oakPool[(t + sideIdx) % oakPool.Length];
                if (tSrc == null) continue;
                GameObject tree = (GameObject)PrefabUtility.InstantiatePrefab(tSrc, foliageGroup.transform);
                tree.name = $"StartOak_{(side < 0 ? "L" : "R")}_{t}";
                tree.transform.localPosition = new Vector3(tx, EstimateSteppeHeight(tx) - 0.16f, treeZs[t]);
                tree.transform.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                tree.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.90f, 1.22f);
            }

            for (int dt = 0; dt < 5; dt++)
            {
                float dtx = side * UnityEngine.Random.Range(76f, 142f);
                float dtz = -24f + dt * 12f + UnityEngine.Random.Range(-3f, 3f);
                GameObject dSrc = (dt % 2 == 0) ? up.OakLarge : up.OakMedium;
                if (dSrc == null) continue;
                GameObject dTree = (GameObject)PrefabUtility.InstantiatePrefab(dSrc, foliageGroup.transform);
                dTree.name = $"StartDistantOak_{(side < 0 ? "L" : "R")}_{dt}";
                dTree.transform.localPosition = new Vector3(dtx, EstimateSteppeHeight(dtx) - 0.20f, dtz);
                dTree.transform.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                dTree.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.88f, 1.26f);
                foreach (var r in dTree.GetComponentsInChildren<Renderer>(true))
                    r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        WorldChunk wc = root.AddComponent<WorldChunk>();
        wc.Configure(ChunkLength, null, new AirDefenseController[0]);

        string prefabPath = $"{PrefabDir}/Steppe_StartChunk.prefab";
        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        Debug.Log($"[ParamotorSceneBuilder] Built reusable Start Airstrip Chunk Prefab: {prefabPath}");
        return savedPrefab;
    }

    // =========================================================================
    // REUSABLE FINAL / FINISH CHUNK PREFAB (Assets/Prefabs/Steppe_FinishChunk.prefab)
    // Seamless 60m Golden-Hour Steppe Extraction Landing Strip:
    // Entry Archway & Landing Trigger at Z = -20m -> 50m Concrete Landing Runway -> Emerald H Touchdown Pad at Z = +16m!
    // =========================================================================
    private static GameObject BuildFinishChunkPrefab(UrbanPrefabs up, SceneMaterials mats, GameObject coinPrefab, Texture2D softPuffTex)
    {
        UnityEngine.Random.InitState(909);

        // GPU-instanced WebGL PBR & Emissive Materials dedicated to the Finish Extraction Zone
        Material matSteel = BuildSolidUrpMat("Mat_Finish_DarkSteel", new Color(0.14f, 0.16f, 0.18f), 0.72f, 0.52f);
        Material matPad = BuildSolidUrpMat("Mat_Finish_ConcretePad", new Color(0.58f, 0.55f, 0.49f), 0.04f, 0.18f);
        Material matWhite = BuildSolidUrpMat("Mat_Finish_RunwayWhite", new Color(0.93f, 0.91f, 0.85f), 0.0f, 0.24f);
        Material matGold = BuildSolidUrpMat("Mat_Finish_GoldBeacon", new Color(1.0f, 0.84f, 0.26f), 0.62f, 0.84f, new Color(1.35f, 0.92f, 0.18f));
        Material matEmerald = BuildSolidUrpMat("Mat_Finish_EmeraldGlow", new Color(0.16f, 0.96f, 0.48f), 0.12f, 0.88f, new Color(0.24f, 1.95f, 0.72f));
        Material matSmoke = BuildTexturedParticleMat("Mat_Finish_SignalSmoke", softPuffTex, new Color(0.22f, 0.92f, 0.50f, 0.74f), additive: false);
        Texture2D bannerTex = CreateFinishBannerTexture($"{UiDir}/FinishGate_Banner.png", 512, 128);
        Material matBanner = BuildTexturedUrpMat("Mat_Finish_Banner", bannerTex, Color.white, 0.08f, 0.35f, Vector2.one);
        matBanner.EnableKeyword("_EMISSION");
        matBanner.SetTexture("_EmissionMap", bannerTex);
        matBanner.SetColor("_EmissionColor", new Color(0.85f, 0.85f, 0.85f));
        EditorUtility.SetDirty(matBanner);

        GameObject root = new GameObject("Steppe_FinishChunk");

        // 1. Exact Seamless 60m Steppe Terrain & Far Horizon Skirt (identical height/profile to regular chunks -> ZERO seam!)
        if (up.SteppeTerrainChunk != null)
        {
            GameObject terrain = (GameObject)PrefabUtility.InstantiatePrefab(up.SteppeTerrainChunk, root.transform);
            terrain.name = "SteppePlain_Terrain";
            terrain.transform.localPosition = Vector3.zero;
        }

        GameObject skirt = GameObject.CreatePrimitive(PrimitiveType.Quad);
        UnityEngine.Object.DestroyImmediate(skirt.GetComponent<Collider>());
        skirt.name = "SteppeHorizonSkirt";
        skirt.transform.SetParent(root.transform, false);
        skirt.transform.localPosition = new Vector3(0f, -0.35f, 0f);
        skirt.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        skirt.transform.localScale = new Vector3(960f, ChunkLength + 0.6f, 1f);
        var skirtMr = skirt.GetComponent<MeshRenderer>();
        skirtMr.sharedMaterial = mats.SteppeHorizon;
        skirtMr.shadowCastingMode = ShadowCastingMode.Off;
        skirtMr.receiveShadows = true;

        GameObject AddBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool castShadows = true)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(box.GetComponent<Collider>());
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = pos;
            box.transform.localScale = scale;
            var mr = box.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = true;
            return box;
        }

        // 2. Ground Airfield Landing / Extraction Strip (top flush at Y = 0.36m, 52m runway for authentic glide touchdown!)
        const float gateZ = -20.0f;
        const float hPadZ = 16.0f;

        GameObject stripRoot = new GameObject("LandingZoneStrip");
        stripRoot.transform.SetParent(root.transform, false);

        AddBox(stripRoot.transform, "RunwayPad", new Vector3(0f, 0.22f, 1.0f), new Vector3(21.6f, 0.28f, 54.0f), matPad, castShadows: false);
        AddBox(stripRoot.transform, "RunwayBorder_L", new Vector3(-10.35f, 0.368f, 1.0f), new Vector3(0.42f, 0.025f, 52.4f), matGold, castShadows: false);
        AddBox(stripRoot.transform, "RunwayBorder_R", new Vector3(10.35f, 0.368f, 1.0f), new Vector3(0.42f, 0.025f, 52.4f), matGold, castShadows: false);

        // High-contrast checkered finish threshold right beneath the Entry Archway (Z = -20m)
        for (int c = 0; c < 12; c++)
        {
            float cx = -8.8f + c * 1.6f;
            AddBox(stripRoot.transform, $"FinishCheckA_{c}", new Vector3(cx, 0.372f, gateZ - 0.55f), new Vector3(1.58f, 0.024f, 1.1f), (c % 2 == 0) ? matWhite : matSteel, castShadows: false);
            AddBox(stripRoot.transform, $"FinishCheckB_{c}", new Vector3(cx, 0.372f, gateZ + 0.55f), new Vector3(1.58f, 0.024f, 1.1f), (c % 2 == 0) ? matSteel : matWhite, castShadows: false);
        }

        // Threshold piano-key white runway markings right inside the gate
        for (int k = 0; k < 6; k++)
        {
            float kx = -7.5f + k * 3.0f;
            AddBox(stripRoot.transform, $"ThresholdBar_{k}", new Vector3(kx, 0.369f, -14.2f), new Vector3(1.35f, 0.022f, 4.4f), matWhite, castShadows: false);
        }

        // Centerline dashed gold stripes guiding glide slope straight onto the H Touchdown Pad!
        float[] dashZs = { -8.0f, -1.5f, 5.0f };
        for (int d = 0; d < dashZs.Length; d++)
            AddBox(stripRoot.transform, $"CenterDash_{d}", new Vector3(0f, 0.369f, dashZs[d]), new Vector3(0.68f, 0.022f, 3.8f), matGold, castShadows: false);

        // Illuminated Extraction Landing Zone H-Pad (Z = +16.0m -> 36m past Entry Archway for silky 18-deg flare touchdown!)
        AddBox(stripRoot.transform, "LZ_FrameN", new Vector3(0f, 0.371f, hPadZ + 5.4f), new Vector3(11.4f, 0.026f, 0.50f), matEmerald, castShadows: false);
        AddBox(stripRoot.transform, "LZ_FrameS", new Vector3(0f, 0.371f, hPadZ - 5.4f), new Vector3(11.4f, 0.026f, 0.50f), matEmerald, castShadows: false);
        AddBox(stripRoot.transform, "LZ_FrameL", new Vector3(-5.45f, 0.371f, hPadZ), new Vector3(0.50f, 0.026f, 10.6f), matEmerald, castShadows: false);
        AddBox(stripRoot.transform, "LZ_FrameR", new Vector3(5.45f, 0.371f, hPadZ), new Vector3(0.50f, 0.026f, 10.6f), matEmerald, castShadows: false);
        AddBox(stripRoot.transform, "LZ_H_Left", new Vector3(-2.1f, 0.373f, hPadZ), new Vector3(0.95f, 0.026f, 6.6f), matWhite, castShadows: false);
        AddBox(stripRoot.transform, "LZ_H_Right", new Vector3(2.1f, 0.373f, hPadZ), new Vector3(0.95f, 0.026f, 6.6f), matWhite, castShadows: false);
        AddBox(stripRoot.transform, "LZ_H_Bar", new Vector3(0f, 0.373f, hPadZ), new Vector3(4.2f, 0.026f, 1.05f), matWhite, castShadows: false);

        // Exact Touchdown Anchor used by ParamotorController Landing Approach!
        GameObject landingPadCenter = new GameObject("LandingPadCenter");
        landingPadCenter.transform.SetParent(root.transform, false);
        landingPadCenter.transform.localPosition = new Vector3(0f, 0.36f, hPadZ);

        // 3. Grand Illuminated Golden-Emerald Finish Entry Archway (Z = -20m, Clear Span = 21m, Height = 22.6m)
        GameObject archRoot = new GameObject("FinishArchway");
        archRoot.transform.SetParent(root.transform, false);
        const float towerX = 11.4f;

        for (int s = 0; s < 2; s++)
        {
            float side = s == 0 ? -1f : 1f;
            string tag = side < 0 ? "L" : "R";

            AddBox(archRoot.transform, $"TowerBase_{tag}", new Vector3(side * towerX, 0.90f, gateZ), new Vector3(2.9f, 1.9f, 3.4f), matPad);
            AddBox(archRoot.transform, $"TowerColF_{tag}", new Vector3(side * towerX, 11.4f, gateZ - 0.95f), new Vector3(0.62f, 21.4f, 0.62f), matSteel);
            AddBox(archRoot.transform, $"TowerColB_{tag}", new Vector3(side * towerX, 11.4f, gateZ + 0.95f), new Vector3(0.62f, 21.4f, 0.62f), matSteel);

            for (int r = 0; r < 5; r++)
            {
                float ry = 4.0f + r * 4.0f;
                AddBox(archRoot.transform, $"TowerTie_{tag}_{r}", new Vector3(side * towerX, ry, gateZ), new Vector3(0.45f, 0.38f, 1.95f), matSteel);
            }

            AddBox(archRoot.transform, $"TowerGlowRail_{tag}", new Vector3(side * (towerX - 0.56f), 11.6f, gateZ), new Vector3(0.24f, 18.2f, 0.48f), matEmerald, castShadows: false);
            AddBox(archRoot.transform, $"TowerCrown_{tag}", new Vector3(side * towerX, 22.4f, gateZ), new Vector3(1.9f, 0.45f, 2.5f), matGold, castShadows: false);

            GameObject beacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            UnityEngine.Object.DestroyImmediate(beacon.GetComponent<Collider>());
            beacon.name = $"TowerBeacon_{tag}";
            beacon.transform.SetParent(archRoot.transform, false);
            beacon.transform.localPosition = new Vector3(side * towerX, 23.35f, gateZ);
            beacon.transform.localScale = Vector3.one * 1.35f;
            var bmr = beacon.GetComponent<MeshRenderer>();
            bmr.sharedMaterial = matEmerald;
            bmr.shadowCastingMode = ShadowCastingMode.Off;
        }

        AddBox(archRoot.transform, "GantryBottomBeam", new Vector3(0f, 20.45f, gateZ), new Vector3(24.0f, 0.62f, 2.3f), matSteel);
        AddBox(archRoot.transform, "GantryTopBeam", new Vector3(0f, 22.65f, gateZ), new Vector3(24.4f, 0.52f, 2.4f), matSteel);
        AddBox(archRoot.transform, "GantryGoldTrim", new Vector3(0f, 23.02f, gateZ), new Vector3(24.6f, 0.22f, 2.5f), matGold, castShadows: false);
        AddBox(archRoot.transform, "GantryEmeraldSoffit", new Vector3(0f, 20.06f, gateZ - 0.95f), new Vector3(21.4f, 0.24f, 0.36f), matEmerald, castShadows: false);

        GameObject frontBanner = GameObject.CreatePrimitive(PrimitiveType.Quad);
        UnityEngine.Object.DestroyImmediate(frontBanner.GetComponent<Collider>());
        frontBanner.name = "FinishBanner_Front";
        frontBanner.transform.SetParent(archRoot.transform, false);
        frontBanner.transform.localPosition = new Vector3(0f, 21.55f, gateZ - 1.18f);
        frontBanner.transform.localRotation = Quaternion.identity;
        frontBanner.transform.localScale = new Vector3(21.4f, 1.72f, 1f);
        var fbmr = frontBanner.GetComponent<MeshRenderer>();
        fbmr.sharedMaterial = matBanner;
        fbmr.shadowCastingMode = ShadowCastingMode.Off;

        GameObject backBanner = GameObject.CreatePrimitive(PrimitiveType.Quad);
        UnityEngine.Object.DestroyImmediate(backBanner.GetComponent<Collider>());
        backBanner.name = "FinishBanner_Back";
        backBanner.transform.SetParent(archRoot.transform, false);
        backBanner.transform.localPosition = new Vector3(0f, 21.55f, gateZ + 1.18f);
        backBanner.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        backBanner.transform.localScale = new Vector3(21.4f, 1.72f, 1f);
        var bbmr = backBanner.GetComponent<MeshRenderer>();
        bbmr.sharedMaterial = matBanner;
        bbmr.shadowCastingMode = ShadowCastingMode.Off;

        // 4. Descent Runway Guide Pylons lining the Landing Glide Path (Z = -6m & +6m)
        float[] pylonZs = { -6.0f, 6.0f };
        for (int p = 0; p < pylonZs.Length; p++)
        {
            float pz = pylonZs[p];
            float pHeight = p == 0 ? 7.6f : 5.2f;
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1f : 1f;
                string tag = side < 0 ? "L" : "R";
                AddBox(archRoot.transform, $"GuidePylon_{p}_{tag}", new Vector3(side * 11.4f, pHeight * 0.5f, pz), new Vector3(0.46f, pHeight, 0.46f), matSteel);
                AddBox(archRoot.transform, $"GuideGlow_{p}_{tag}", new Vector3(side * 11.12f, pHeight * 0.55f, pz), new Vector3(0.18f, pHeight * 0.72f, 0.28f), matGold, castShadows: false);

                GameObject tip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                UnityEngine.Object.DestroyImmediate(tip.GetComponent<Collider>());
                tip.name = $"GuideBeacon_{p}_{tag}";
                tip.transform.SetParent(archRoot.transform, false);
                tip.transform.localPosition = new Vector3(side * 11.4f, pHeight + 0.48f, pz);
                tip.transform.localScale = Vector3.one * 0.85f;
                var tmr = tip.GetComponent<MeshRenderer>();
                tmr.sharedMaterial = matEmerald;
                tmr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // 5. Twin Emerald Aviation Extraction Signal Smoke Flares flanking the H Landing Pad (Z = +16m!)
        for (int s = 0; s < 2; s++)
        {
            float side = s == 0 ? -1f : 1f;
            string tag = side < 0 ? "L" : "R";
            Vector3 flarePos = new Vector3(side * 13.8f, 0.40f, hPadZ);

            AddBox(archRoot.transform, $"FlareCanister_{tag}", flarePos, new Vector3(0.55f, 0.75f, 0.55f), matSteel);

            GameObject smokeObj = new GameObject($"FinishSignalSmoke_{tag}");
            smokeObj.transform.SetParent(archRoot.transform, false);
            smokeObj.transform.localPosition = flarePos + new Vector3(0f, 0.55f, 0f);
            smokeObj.transform.localRotation = Quaternion.Euler(-82f, side > 0 ? 18f : -18f, 0f);

            ParticleSystem ps = smokeObj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.6f, 3.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5.2f, 8.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(2.4f, 6.2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.24f, 0.96f, 0.54f, 0.72f), new Color(0.52f, 0.98f, 0.68f, 0.42f));
            main.maxParticles = 16;
            var em = ps.emission;
            em.rateOverTime = 5.5f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 14f;
            sh.radius = 0.55f;
            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.26f, 0.96f, 0.54f), 0f), new GradientColorKey(new Color(0.75f, 0.98f, 0.80f), 1f) },
                new[] { new GradientAlphaKey(0.80f, 0f), new GradientAlphaKey(0.60f, 0.55f), new GradientAlphaKey(0f, 1f) }
            );
            colOverLife.color = grad;
            var pr = smokeObj.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = matSmoke;
            pr.shadowCastingMode = ShadowCastingMode.Off;
        }

        // 6. Framing Sunlit Mediterranean Oak Trees well clear of the ±24m Extraction Landing Zone
        GameObject foliageGroup = new GameObject("FinishSteppeTrees");
        foliageGroup.transform.SetParent(root.transform, false);
        GameObject[] oakPool = { up.OakLarge, up.OakMedium };
        for (int sideIdx = 0; sideIdx < 2; sideIdx++)
        {
            float side = sideIdx == 0 ? -1f : 1f;
            float[] treeZs = { -23f, -8f, 12f, 24f };
            for (int t = 0; t < treeZs.Length; t++)
            {
                float tx = side * (t % 2 == 0 ? UnityEngine.Random.Range(27f, 38f) : UnityEngine.Random.Range(48f, 72f));
                GameObject tSrc = oakPool[(t + sideIdx) % oakPool.Length];
                if (tSrc == null) continue;
                GameObject tree = (GameObject)PrefabUtility.InstantiatePrefab(tSrc, foliageGroup.transform);
                tree.name = $"FinishOak_{(side < 0 ? "L" : "R")}_{t}";
                tree.transform.localPosition = new Vector3(tx, EstimateSteppeHeight(tx) - 0.16f, treeZs[t]);
                tree.transform.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                tree.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.92f, 1.24f);
            }

            for (int dt = 0; dt < 5; dt++)
            {
                float dtx = side * UnityEngine.Random.Range(78f, 145f);
                float dtz = -24f + dt * 12f + UnityEngine.Random.Range(-3f, 3f);
                GameObject dSrc = (dt % 2 == 0) ? up.OakLarge : up.OakMedium;
                if (dSrc == null) continue;
                GameObject dTree = (GameObject)PrefabUtility.InstantiatePrefab(dSrc, foliageGroup.transform);
                dTree.name = $"FinishDistantOak_{(side < 0 ? "L" : "R")}_{dt}";
                dTree.transform.localPosition = new Vector3(dtx, EstimateSteppeHeight(dtx) - 0.20f, dtz);
                dTree.transform.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                dTree.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.88f, 1.26f);
                foreach (var r in dTree.GetComponentsInChildren<Renderer>(true))
                    r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // 7. Finish Entry Trigger Volume covering the archway (initiates smooth Landing Glide onto LandingPadCenter!)
        GameObject triggerObj = new GameObject("FinishGateTrigger");
        triggerObj.transform.SetParent(root.transform, false);
        triggerObj.transform.localPosition = new Vector3(0f, FlightAltitudeY + 1.5f, gateZ);
        BoxCollider trigCol = triggerObj.AddComponent<BoxCollider>();
        trigCol.isTrigger = true;
        trigCol.size = new Vector3(26.0f, 22.0f, 6.5f);
        FinishLineTrigger flt = triggerObj.AddComponent<FinishLineTrigger>();
        flt.Configure(landingPadCenter.transform);

        // 9. WorldChunk configuration & Save Reusable Prefab Asset
        WorldChunk wc = root.AddComponent<WorldChunk>();
        wc.Configure(ChunkLength, null, new AirDefenseController[0]);

        string prefabPath = $"{PrefabDir}/Steppe_FinishChunk.prefab";
        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        Debug.Log($"[ParamotorSceneBuilder] Built reusable Final/Finish Chunk Prefab: {prefabPath}");
        return savedPrefab;
    }

    private static Texture2D CreateFinishBannerTexture(string path, int width, int height)
    {
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        Color[] cols = new Color[width * height];

        Color bgDark = new Color(0.06f, 0.11f, 0.10f, 1f);
        Color emerald = new Color(0.16f, 0.92f, 0.48f, 1f);
        Color gold = new Color(0.98f, 0.82f, 0.24f, 1f);
        Color crispWhite = new Color(0.96f, 0.96f, 0.92f, 1f);

        for (int y = 0; y < height; y++)
        {
            float v = (float)y / height;
            for (int x = 0; x < width; x++)
            {
                float u = (float)x / width;
                Color c = bgDark;

                // Top & bottom luminous gold border rails
                if (v < 0.10f || v > 0.90f)
                {
                    c = gold;
                }
                // Left & right high-contrast checkered aviation finish end-caps
                else if (u < 0.22f || u > 0.78f)
                {
                    int cx = Mathf.FloorToInt(u * 28f);
                    int cy = Mathf.FloorToInt(v * 6f);
                    c = ((cx + cy) % 2 == 0) ? crispWhite : bgDark;
                }
                else
                {
                    // Center luminous emerald aviation chevron strip pointing inward toward the finish diamond
                    float distFromCenter = Mathf.Abs(u - 0.5f);
                    float vy = Mathf.Abs(v - 0.5f) * 2.0f; // 0 at middle, 1 at edge

                    // Central glowing gold-emerald diamond emblem
                    if (distFromCenter * 5.4f + vy * 0.62f < 0.52f)
                    {
                        c = (distFromCenter * 5.4f + vy * 0.62f < 0.34f) ? gold : emerald;
                    }
                    else
                    {
                        // Symmetric chevron stripes flanking the center diamond
                        float phase = (distFromCenter * 18.0f + vy * 1.15f) % 1.0f;
                        if (phase < 0.38f && vy < 0.72f)
                            c = emerald;
                        else if (vy > 0.78f && vy < 0.86f)
                            c = new Color(0.14f, 0.55f, 0.34f, 1f);
                    }
                }

                cols[y * width + x] = c;
            }
        }

        tex.SetPixels(cols);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp != null) { imp.wrapMode = TextureWrapMode.Clamp; imp.SaveAndReimport(); }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static void BuildEnemyBaseCompound(Transform chunkParent, float side, UrbanPrefabs up, SceneMaterials mats)
    {
        // Strictly Fictional Open-Plain Forward Operating Military Base (FOB):
        // Fortified Hesco/Concrete perimeter, Watchtowers, Command Bunker, Early-Warning Radar, Fuel Tankers,
        // Camo Munitions Shelter, Main Battle Tank, AA Gun Nest & Billowing Fuel Fire — ZERO city apartments or civilian buildings!
        GameObject baseRoot = new GameObject("FieldMilitaryOutpost");
        baseRoot.transform.SetParent(chunkParent, false);
        baseRoot.transform.localPosition = new Vector3(side * 30f, 0.16f, 0f);
        float faceRoadYaw = side > 0f ? -90f : 90f;

        // 1. Tactical Low Hesco Perimeter Defenses flanking the open-plain outpost (showcase photorealistic Hunyuan Watchtower fortress clearly!)
        if (up.HescoBarrier != null)
        {
            float[] hz = { -11.5f, 11.5f };
            for (int h = 0; h < hz.Length; h++)
            {
                GameObject hBar = (GameObject)PrefabUtility.InstantiatePrefab(up.HescoBarrier, baseRoot.transform);
                hBar.name = $"Outpost_FrontHesco_{h}";
                hBar.transform.localPosition = new Vector3(-side * 14.0f, 0f, hz[h]);
                hBar.transform.localRotation = Quaternion.Euler(0f, faceRoadYaw, 0f);
                hBar.transform.localScale = Vector3.one * 1.15f;
            }
            GameObject sideBarS = (GameObject)PrefabUtility.InstantiatePrefab(up.HescoBarrier, baseRoot.transform);
            sideBarS.name = "Outpost_SouthHesco";
            sideBarS.transform.localPosition = new Vector3(-side * 3.5f, 0f, -15.5f);
            sideBarS.transform.localScale = Vector3.one * 1.20f;

            GameObject sideBarN = (GameObject)PrefabUtility.InstantiatePrefab(up.HescoBarrier, baseRoot.transform);
            sideBarN.name = "Outpost_NorthHesco";
            sideBarN.transform.localPosition = new Vector3(-side * 3.5f, 0f, 15.5f);
            sideBarN.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            sideBarN.transform.localScale = Vector3.one * 1.20f;
        }

        // 2. Twin Photorealistic Hunyuan 3D Fortified Concrete + Hesco + Sandbag Guard Watchtowers!
        if (up.Watchtower != null)
        {
            float[] wtZs = { -13.5f, 13.5f };
            for (int w = 0; w < wtZs.Length; w++)
            {
                GameObject wt = (GameObject)PrefabUtility.InstantiatePrefab(up.Watchtower, baseRoot.transform);
                wt.name = $"Outpost_Watchtower_{w}";
                wt.transform.localPosition = new Vector3(-side * 12.2f, 0f, wtZs[w]);
                wt.transform.localRotation = Quaternion.Euler(0f, faceRoadYaw + (w == 0 ? 18f : -18f), 0f);
                wt.transform.localScale = Vector3.one * 1.08f;
                wt.AddComponent<GroundStrikeTarget>().Configure(new Vector3(0f, 8.2f, 0f), health: 7, bonusScore: 8);
            }
        }

        // 3. Central Heavy Hunyuan Command Watchtower Fortress + Tall Early-Warning Field Radar Station + Armored Fuel Storage Depot + Camo Ammo Shelter!
        if (up.Watchtower != null)
        {
            GameObject cmdFort = (GameObject)PrefabUtility.InstantiatePrefab(up.Watchtower, baseRoot.transform);
            cmdFort.name = "Outpost_CommandFortress";
            cmdFort.transform.localPosition = new Vector3(side * 2.5f, 0f, -1.0f);
            cmdFort.transform.localRotation = Quaternion.Euler(0f, faceRoadYaw, 0f);
            cmdFort.transform.localScale = Vector3.one * 1.32f;
            cmdFort.AddComponent<GroundStrikeTarget>().Configure(new Vector3(0f, 7.5f, 0f), health: 9, bonusScore: 12);
        }
        if (up.FieldRadar != null)
        {
            GameObject radar = (GameObject)PrefabUtility.InstantiatePrefab(up.FieldRadar, baseRoot.transform);
            radar.name = "Outpost_FieldRadar";
            radar.transform.localPosition = new Vector3(side * 11.0f, 0f, 8.5f);
            radar.transform.localRotation = Quaternion.Euler(0f, side > 0 ? -35f : 35f, 0f);
            radar.AddComponent<GroundStrikeTarget>().Configure(new Vector3(0f, 8.5f, 0f), health: 7, bonusScore: 12);
        }
        if (up.FuelDepot != null)
        {
            GameObject fuel = (GameObject)PrefabUtility.InstantiatePrefab(up.FuelDepot, baseRoot.transform);
            fuel.name = "Outpost_FuelDepot";
            fuel.transform.localPosition = new Vector3(side * 10.5f, 0f, -9.0f);
            fuel.transform.localRotation = Quaternion.Euler(0f, faceRoadYaw, 0f);
            fuel.AddComponent<GroundStrikeTarget>().Configure(new Vector3(0f, 2.5f, 0f), health: 6, bonusScore: 12);
        }
        if (up.CamoSupplyDepot != null)
        {
            GameObject depot = (GameObject)PrefabUtility.InstantiatePrefab(up.CamoSupplyDepot, baseRoot.transform);
            depot.name = "Outpost_AmmoShelter";
            depot.transform.localPosition = new Vector3(-side * 4.5f, 0f, -10.0f);
            depot.transform.localRotation = Quaternion.Euler(0f, faceRoadYaw, 0f);
            depot.AddComponent<GroundStrikeTarget>().Configure(new Vector3(0f, 2.2f, 0f), health: 7, bonusScore: 10);
        }

        // 4. Armored Guard Tank, 6x6 Military Supply Truck, Twin-Barrel AA Gun Nest & Front Hesco Roadblock!
        if (up.EnemyTank != null)
        {
            GameObject gateTank = (GameObject)PrefabUtility.InstantiatePrefab(up.EnemyTank, baseRoot.transform);
            gateTank.name = "Outpost_GuardTank";
            gateTank.transform.localPosition = new Vector3(-side * 17.5f, -0.10f, 8.0f);
            gateTank.transform.localRotation = Quaternion.Euler(0f, side > 0 ? 152f : -152f, 0f);
            gateTank.transform.localScale = Vector3.one * 0.98f;
            gateTank.AddComponent<GroundStrikeTarget>().Configure(new Vector3(0f, 2.2f, 0f), health: 10, bonusScore: 15);
            SpawnGroundDecal(baseRoot.transform, "OutpostTankScorch", mats.BlastScorch, new Vector3(-side * 17.5f, -0.06f, 8.0f), 7.2f, 30f);
        }
        if (up.MilitaryTruck != null)
        {
            GameObject t1 = (GameObject)PrefabUtility.InstantiatePrefab(up.MilitaryTruck, baseRoot.transform);
            t1.name = "Outpost_SupplyTruck";
            t1.transform.localPosition = new Vector3(-side * 17.8f, -0.10f, -4.5f);
            t1.transform.localRotation = Quaternion.Euler(0f, side > 0 ? 18f : -18f, 0f);
            t1.transform.localScale = Vector3.one * 1.05f;
            t1.AddComponent<GroundStrikeTarget>().Configure(new Vector3(0f, 2.1f, 0f), health: 6, bonusScore: 8);
        }
        if (up.AaGunNest != null)
        {
            GameObject aaNest = (GameObject)PrefabUtility.InstantiatePrefab(up.AaGunNest, baseRoot.transform);
            aaNest.name = "Outpost_AAGunNest";
            aaNest.transform.localPosition = new Vector3(-side * 4.0f, 0f, 10.0f);
            aaNest.transform.localRotation = Quaternion.Euler(0f, side > 0 ? -55f : 55f, 0f);
            aaNest.transform.localScale = Vector3.one * 1.08f;
            aaNest.AddComponent<GroundStrikeTarget>().Configure(new Vector3(0f, 2.2f, 0f), health: 7, bonusScore: 10);
        }
        if (up.HescoBarrier != null)
        {
            GameObject hesco = (GameObject)PrefabUtility.InstantiatePrefab(up.HescoBarrier, baseRoot.transform);
            hesco.name = "Outpost_FrontHesco";
            hesco.transform.localPosition = new Vector3(-side * 16.2f, 0f, -12.5f);
            hesco.transform.localRotation = Quaternion.Euler(0f, faceRoadYaw, 0f);
            hesco.transform.localScale = Vector3.one * 1.05f;
        }

        // 5. Dramatic Billowing Oil/Fuel Fire & Thick Black Combat Smoke Column rising from hit rear fuel section!
        CreateCompoundFireAndSmokePlume(baseRoot.transform, new Vector3(side * 9.5f, 2.0f, -8.5f), mats.BaseFire, mats.BaseSmoke, scale: 1.15f);
        SpawnGroundDecal(baseRoot.transform, "OutpostFireScorch", mats.BlastScorch, new Vector3(side * 9.5f, 0.04f, -8.5f), 14.5f, 15f);
        SpawnGroundDecal(baseRoot.transform, "OutpostFireGlow", mats.FireGroundGlow, new Vector3(side * 9.5f, 0.06f, -8.5f), 19.0f, 0f);

        // 6. Pulsing Red Tactical Target Marker hovering above Field Outpost Command Bunker
        GameObject markerAnchor = new GameObject("TargetBillboard");
        markerAnchor.transform.SetParent(baseRoot.transform, false);
        markerAnchor.transform.localPosition = new Vector3(0f, 13.5f, 0f);

        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        UnityEngine.Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.name = "ReticleQuad";
        quad.transform.SetParent(markerAnchor.transform, false);
        quad.transform.localScale = Vector3.one * 1.35f;
        var qmr = quad.GetComponent<MeshRenderer>();
        qmr.sharedMaterial = mats.TargetReticle;
        qmr.shadowCastingMode = ShadowCastingMode.Off;
        qmr.receiveShadows = false;

        EnemyBaseTarget targetComp = baseRoot.AddComponent<EnemyBaseTarget>();
        targetComp.Configure(markerAnchor.transform, quad.transform);
    }

    private static void CreateCompoundFireAndSmokePlume(Transform parent, Vector3 localPos, Material fireMat, Material smokeMat, float scale = 1.0f)
    {
        // Focused realistic orange fire core + tall dramatic black oil-smoke plume rising cleanly into the pale daylight sky!
        GameObject fireObj = new GameObject("BaseFirePlume");
        fireObj.transform.SetParent(parent, false);
        fireObj.transform.localPosition = localPos;
        ParticleSystem firePs = fireObj.AddComponent<ParticleSystem>();
        var fm = firePs.main;
        fm.loop = true;
        fm.prewarm = true;
        fm.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.10f);
        fm.startSpeed = new ParticleSystem.MinMaxCurve(2.8f * scale, 5.2f * scale);
        fm.startSize = new ParticleSystem.MinMaxCurve(2.8f * scale, 5.0f * scale);
        fm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.72f, 0.18f, 0.94f), new Color(0.95f, 0.30f, 0.04f, 0.88f));
        fm.maxParticles = scale < 0.6f ? 10 : 18;
        var fem = firePs.emission;
        fem.rateOverTime = scale < 0.6f ? 7f : 12f;
        var fsh = firePs.shape;
        fsh.shapeType = ParticleSystemShapeType.Cone;
        fsh.angle = 16f;
        fsh.radius = 1.6f * scale;
        fireObj.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var fpr = fireObj.GetComponent<ParticleSystemRenderer>();
        fpr.sharedMaterial = fireMat;
        fpr.shadowCastingMode = ShadowCastingMode.Off;

        // Tall, dense, wind-drifted dark charcoal oil-smoke column (high contrast against pale daylight sky!)
        GameObject smokeObj = new GameObject("BaseSmokeColumn");
        smokeObj.transform.SetParent(parent, false);
        smokeObj.transform.localPosition = localPos + new Vector3(0f, 2.4f * scale, 0f);
        ParticleSystem smokePs = smokeObj.AddComponent<ParticleSystem>();
        var sm = smokePs.main;
        sm.loop = true;
        sm.prewarm = true;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(3.2f, 4.8f);
        sm.startSpeed = new ParticleSystem.MinMaxCurve(5.2f * scale, 8.8f * scale);
        sm.startSize = new ParticleSystem.MinMaxCurve(5.2f * scale, 13.5f * scale);
        sm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.08f, 0.08f, 0.08f, 0.86f), new Color(0.18f, 0.17f, 0.16f, 0.68f));
        sm.maxParticles = scale < 0.6f ? 16 : 28;
        var sem = smokePs.emission;
        sem.rateOverTime = scale < 0.6f ? 6f : 9.5f;
        var ssh = smokePs.shape;
        ssh.shapeType = ParticleSystemShapeType.Cone;
        ssh.angle = 18f;
        ssh.radius = 1.8f * scale;
        smokeObj.transform.localRotation = Quaternion.Euler(-78f, 22f, 0f); // Slight natural steppe crosswind lean!
        var spr = smokeObj.GetComponent<ParticleSystemRenderer>();
        spr.sharedMaterial = smokeMat;
        spr.shadowCastingMode = ShadowCastingMode.Off;
    }

    private static void BuildMountainHorizonBackdrop(Transform camTransform, SceneMaterials mats)
    {
        GameObject horizonRoot = new GameObject("MountainHorizonBackdrop");
        // Keep distant mountain range cleanly beyond the 360m active steppe corridor (NEVER clipping into active chunks!)
        horizonRoot.transform.position = new Vector3(0f, -3.0f, 405f);
        HorizonFollower follower = horizonRoot.AddComponent<HorizonFollower>();
        follower.Configure(camTransform, y: -3.0f, zOff: 405f);

        GameObject zagrosFbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{CityDir}/PG_Coast_ZagrosRange.fbx");
        if (zagrosFbx != null)
        {
            // Wide panoramic hazy mountain ridges spanning full 360-degree view from far left to far right
            float[] xs = { -520f, -210f, 95f, 405f, 680f };
            float[] zs = { 35f, 68f, 58f, 42f, 20f };
            float[] hs = { 48f, 64f, 52f, 44f, 40f };
            float[] yaws = { 10f, -3f, -8f, -15f, -22f };
            for (int i = 0; i < xs.Length; i++)
            {
                GameObject mtn = (GameObject)PrefabUtility.InstantiatePrefab(zagrosFbx, horizonRoot.transform);
                mtn.name = $"ZagrosMountain_{i}";
                mtn.transform.localPosition = new Vector3(xs[i], 0f, zs[i]);
                mtn.transform.localRotation = Quaternion.Euler(0f, yaws[i], 0f);
                ScaleModelByHeight(mtn, targetHeight: hs[i], widthStretchX: 1.45f, depthScaleZ: 0.42f, groundAtZero: true);
                foreach (var r in mtn.GetComponentsInChildren<Renderer>(true))
                {
                    var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int k = 0; k < arr.Length; k++) arr[k] = mats.Mountains;
                    r.sharedMaterials = arr;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            }

            // Gentle low sunlit rolling hills along the distant edge of the plain (well past z = 345m!)
            float[] hillXs = { -390f, -110f, 170f, 440f };
            for (int i = 0; i < hillXs.Length; i++)
            {
                GameObject hill = (GameObject)PrefabUtility.InstantiatePrefab(zagrosFbx, horizonRoot.transform);
                hill.name = $"SteppeFoothill_{i}";
                hill.transform.localPosition = new Vector3(hillXs[i], -1.5f, -26f + (i % 2 == 0 ? 12f : 0f));
                hill.transform.localRotation = Quaternion.Euler(0f, 180f + (i - 1) * 10f, 0f);
                ScaleModelByHeight(hill, targetHeight: (i % 2 == 0) ? 20f : 26f, widthStretchX: 1.65f, depthScaleZ: 0.36f, groundAtZero: true);
                foreach (var r in hill.GetComponentsInChildren<Renderer>(true))
                {
                    var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int k = 0; k < arr.Length; k++) arr[k] = mats.Mountains;
                    r.sharedMaterials = arr;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            }
        }

        // Rear Horizon Backdrop (-Z) so the front-facing Start Showcase camera sees a complete golden-hour steppe horizon & mountain range!
        GameObject rearHorizonRoot = new GameObject("RearMountainHorizonBackdrop");
        rearHorizonRoot.transform.position = new Vector3(0f, -3.0f, -395f);
        HorizonFollower rearFollower = rearHorizonRoot.AddComponent<HorizonFollower>();
        rearFollower.Configure(camTransform, y: -3.0f, zOff: -395f);

        GameObject rearSkirt = GameObject.CreatePrimitive(PrimitiveType.Quad);
        UnityEngine.Object.DestroyImmediate(rearSkirt.GetComponent<Collider>());
        rearSkirt.name = "RearSteppeHorizonExtension";
        rearSkirt.transform.SetParent(rearHorizonRoot.transform, false);
        rearSkirt.transform.localPosition = new Vector3(0f, 2.55f, 95f);
        rearSkirt.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        rearSkirt.transform.localScale = new Vector3(960f, 260f, 1f);
        var rearSkirtMr = rearSkirt.GetComponent<MeshRenderer>();
        rearSkirtMr.sharedMaterial = mats.SteppeHorizon;
        rearSkirtMr.shadowCastingMode = ShadowCastingMode.Off;
        rearSkirtMr.receiveShadows = true;

        if (zagrosFbx != null)
        {
            float[] rxs = { -460f, -150f, 155f, 460f };
            float[] rzs = { -20f, -45f, -38f, -18f };
            float[] rhs = { 46f, 60f, 52f, 44f };
            for (int i = 0; i < rxs.Length; i++)
            {
                GameObject rmtn = (GameObject)PrefabUtility.InstantiatePrefab(zagrosFbx, rearHorizonRoot.transform);
                rmtn.name = $"RearZagrosMountain_{i}";
                rmtn.transform.localPosition = new Vector3(rxs[i], 0f, rzs[i]);
                rmtn.transform.localRotation = Quaternion.Euler(0f, 180f + (i - 1.5f) * 8f, 0f);
                ScaleModelByHeight(rmtn, targetHeight: rhs[i], widthStretchX: 1.55f, depthScaleZ: 0.42f, groundAtZero: true);
                foreach (var r in rmtn.GetComponentsInChildren<Renderer>(true))
                {
                    var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int k = 0; k < arr.Length; k++) arr[k] = mats.Mountains;
                    r.sharedMaterials = arr;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            }
        }
    }

    private static void ScaleModelByHeight(GameObject root, float targetHeight, float widthStretchX, float depthScaleZ, bool groundAtZero)
    {
        Renderer[] rs = root.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        float h = Mathf.Max(0.01f, b.size.y);
        float uniform = targetHeight / h;
        Vector3 s = root.transform.localScale;
        root.transform.localScale = new Vector3(s.x * uniform * widthStretchX, s.y * uniform, s.z * uniform * depthScaleZ);
        if (groundAtZero)
        {
            Bounds b2 = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b2.Encapsulate(rs[i].bounds);
            root.transform.position -= new Vector3(0f, b2.min.y - root.transform.position.y, 0f);
        }
    }

    private static void SpawnTrafficVehicle(GameObject prefab, string name, Transform parent, Vector3 localPos, float yawDeg, float speed)
    {
        if (prefab == null) return;
        GameObject car = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        car.name = name;
        car.transform.localPosition = localPos;
        car.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
        car.transform.localScale = Vector3.one * 1.15f;
        car.AddComponent<UrbanTrafficVehicle>().Configure(speed, -28f, 28f);
    }

    // =========================================================================
    // PARAMOTOR PLAYER BUILDER
    // =========================================================================
    private static GameObject BuildParamotorPlayer(
        SceneMaterials mats, GameManager gm, WorldMovementManager wm, GameAudioController ac,
        out ParamotorController paramotorCtrl,
        out ShieldController shieldCtrl,
        out SpeedPowerUpController speedCtrl,
        out ParamotorInteraction interaction,
        out PlayerHealthController healthCtrl)
    {
        const float GroundRunwayY = 0.36f;
        GameObject playerRoot = new GameObject("ParamotorPlayer");
        playerRoot.tag = "Player";
        playerRoot.transform.position = new Vector3(0f, GroundRunwayY, 0f);

        GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Paramotor/Paramotor_Complete.fbx");
        GameObject visualRoot = new GameObject("VisualRoot");
        visualRoot.transform.SetParent(playerRoot.transform, false);

        Transform propTransform = null;
        Transform wingTransform = null;
        Transform riggingTransform = null;
        Transform canopyRigPivot = null;
        Vector3 detectedPropAxis = Vector3.up;

        if (fbxAsset != null)
        {
            GameObject modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
            PrefabUtility.UnpackPrefabInstance(modelInstance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            modelInstance.name = "Paramotor_Model";
            modelInstance.transform.SetParent(visualRoot.transform, false);
            modelInstance.transform.localPosition = Vector3.zero;
            modelInstance.transform.localScale = Vector3.one * 1.45f;

            foreach (MeshRenderer mr in modelInstance.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = mr.gameObject.name;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;

                if (n.Contains("Paramotor_Trike") || mr.gameObject == modelInstance)
                {
                    mr.sharedMaterials = new[] { mats.Trike };
                }
                else if (n.Contains("Paraglider_Wing"))
                {
                    mr.sharedMaterials = new[] { mats.Wing };
                    wingTransform = mr.transform;
                }
                else if (n.Contains("Paramotor_Propeller"))
                {
                    mr.sharedMaterials = new[] { mats.PropBlade, mats.PropHub };
                    propTransform = mr.transform;
                    MeshFilter mf = mr.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                    {
                        Vector3 sz = mf.sharedMesh.bounds.size;
                        if (sz.x <= sz.y && sz.x <= sz.z) detectedPropAxis = Vector3.right;
                        else if (sz.y <= sz.x && sz.y <= sz.z) detectedPropAxis = Vector3.up;
                        else detectedPropAxis = Vector3.forward;
                        Debug.Log($"[ParamotorSceneBuilder] Detected Propeller local bounds={sz}, exact spinAxis={detectedPropAxis}");
                    }
                }
                else if (n.Contains("Paraglider_Rigging"))
                {
                    mr.sharedMaterials = new[] { mats.RigSteel, mats.RigWeb, mats.RigLines };
                    riggingTransform = mr.transform;
                }
            }

            bool flippedY = false;
            if (propTransform != null)
            {
                float propLocalZ = playerRoot.transform.InverseTransformPoint(propTransform.position).z;
                if (propLocalZ > 0f)
                {
                    modelInstance.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * modelInstance.transform.localRotation;
                    flippedY = true;
                }
            }

            // Create Carabiner Hinge Pivot so BOTH Paraglider_Wing & Paraglider_Rigging lie cleanly on the ground behind the trike at Start/Landing,
            // and kite/inflate overhead smoothly during Takeoff!
            GameObject pivotObj = new GameObject("CanopyRigPivot");
            pivotObj.transform.SetParent(visualRoot.transform, false);
            pivotObj.transform.localPosition = new Vector3(0f, 0.78f, -0.04f);
            pivotObj.transform.localRotation = Quaternion.identity;
            pivotObj.transform.localScale = Vector3.one;
            canopyRigPivot = pivotObj.transform;

            if (wingTransform != null) wingTransform.SetParent(canopyRigPivot, worldPositionStays: true);
            if (riggingTransform != null) riggingTransform.SetParent(canopyRigPivot, worldPositionStays: true);

            // Keep legacy Paramotor_Soldiers_Holder disabled & detached; mount clean generic low-poly crew + active combat system!
            MountArmedSoldiersOnParamotor(playerRoot, visualRoot.transform, flippedY, mats);
            MountGenericCrewAndCombatSystem(playerRoot, visualRoot.transform, flippedY, mats);
        }

        Rigidbody rb = playerRoot.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        BoxCollider box = playerRoot.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 1.35f, 0f);
        box.size = new Vector3(1.55f, 2.55f, 1.65f);

        // Energy Shield Bubble Visual
        GameObject shieldObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        shieldObj.name = "ShieldBubble";
        UnityEngine.Object.DestroyImmediate(shieldObj.GetComponent<Collider>());
        shieldObj.transform.SetParent(playerRoot.transform, false);
        shieldObj.transform.localPosition = new Vector3(0f, 1.65f, 0f);
        shieldObj.transform.localScale = Vector3.zero;
        MeshRenderer shieldMr = shieldObj.GetComponent<MeshRenderer>();
        shieldMr.sharedMaterial = mats.ShieldBubble;
        shieldMr.shadowCastingMode = ShadowCastingMode.Off;
        shieldMr.receiveShadows = false;
        shieldObj.SetActive(false);

        // Speed Lines Wind VFX
        GameObject speedPsObj = new GameObject("SpeedLinesVFX");
        speedPsObj.transform.SetParent(playerRoot.transform, false);
        speedPsObj.transform.localPosition = new Vector3(0f, 1.4f, 14f);
        ParticleSystem speedPs = speedPsObj.AddComponent<ParticleSystem>();
        var smain = speedPs.main;
        smain.loop = true;
        smain.startLifetime = 0.72f;
        smain.startSpeed = 28f;
        smain.startSize = 0.075f;
        smain.maxParticles = 36;
        smain.simulationSpace = ParticleSystemSimulationSpace.Local;
        var sem = speedPs.emission;
        sem.rateOverTime = 12f;
        var sshape = speedPs.shape;
        sshape.shapeType = ParticleSystemShapeType.Box;
        sshape.scale = new Vector3(14f, 7f, 2f);
        speedPsObj.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var spr = speedPsObj.GetComponent<ParticleSystemRenderer>();
        spr.renderMode = ParticleSystemRenderMode.Stretch;
        spr.lengthScale = 5.5f;
        spr.sharedMaterial = mats.SpeedLine;
        spr.shadowCastingMode = ShadowCastingMode.Off;

        // Subtle golden-hour sunlit airborne dust motes drifting softly in the late-afternoon sunbeams
        GameObject dustMotesObj = new GameObject("GoldenDustMotesVFX");
        dustMotesObj.transform.SetParent(playerRoot.transform, false);
        dustMotesObj.transform.localPosition = new Vector3(0f, 1.2f, 16f);
        ParticleSystem dustPs = dustMotesObj.AddComponent<ParticleSystem>();
        var dm = dustPs.main;
        dm.loop = true;
        dm.prewarm = true;
        dm.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.0f);
        dm.startSpeed = new ParticleSystem.MinMaxCurve(5.0f, 10.0f);
        dm.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        dm.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.88f, 0.64f, 0.24f), new Color(1.0f, 0.78f, 0.48f, 0.14f));
        dm.maxParticles = 18;
        dm.simulationSpace = ParticleSystemSimulationSpace.Local;
        var dem = dustPs.emission;
        dem.rateOverTime = 6f;
        var dsh = dustPs.shape;
        dsh.shapeType = ParticleSystemShapeType.Box;
        dsh.scale = new Vector3(18f, 8f, 10f);
        dustMotesObj.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var dpr = dustMotesObj.GetComponent<ParticleSystemRenderer>();
        dpr.sharedMaterial = mats.SpeedLine;
        dpr.shadowCastingMode = ShadowCastingMode.Off;

        // World-space Hit Explosion VFX
        GameObject expObj = new GameObject("HitExplosionVFX");
        ParticleSystem expPs = expObj.AddComponent<ParticleSystem>();
        var emain = expPs.main;
        emain.loop = false;
        emain.playOnAwake = false;
        emain.duration = 0.65f;
        emain.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.85f);
        emain.startSpeed = new ParticleSystem.MinMaxCurve(4f, 14f);
        emain.startSize = new ParticleSystem.MinMaxCurve(0.75f, 2.2f);
        emain.maxParticles = 36;
        var eem = expPs.emission;
        eem.rateOverTime = 0f;
        eem.SetBursts(new[] { new ParticleSystem.Burst(0f, 28) });
        var eshape = expPs.shape;
        eshape.shapeType = ParticleSystemShapeType.Sphere;
        eshape.radius = 0.7f;
        var epr = expObj.GetComponent<ParticleSystemRenderer>();
        epr.sharedMaterial = mats.Explosion;
        epr.shadowCastingMode = ShadowCastingMode.Off;

        shieldCtrl = playerRoot.AddComponent<ShieldController>();
        shieldCtrl.Configure(shieldObj, new Vector3(4.3f, 4.4f, 3.4f));

        speedCtrl = playerRoot.AddComponent<SpeedPowerUpController>();
        paramotorCtrl = playerRoot.AddComponent<ParamotorController>();
        AudioClip engineClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/ParamotorEngineLoop.wav");
        paramotorCtrl.ConfigureReferences(wm, speedCtrl, wingTransform, engineClip, canopyRigPivot, GroundRunwayY, FlightAltitudeY);
        paramotorCtrl.ApplyCanopyPose(0f);

        interaction = playerRoot.AddComponent<ParamotorInteraction>();
        healthCtrl = playerRoot.AddComponent<PlayerHealthController>();

        PropellerController propCtrl = playerRoot.AddComponent<PropellerController>();
        propCtrl.Configure(propTransform, detectedPropAxis, paramotorCtrl, speedCtrl);

        return playerRoot;
    }

    // =========================================================================
    // GAMEPLAY PREFABS (Coin, Bomb Balloon, Shield, Boost, Patriot SAM)
    // =========================================================================
    private static void MountArmedSoldiersOnParamotor(GameObject playerRoot, Transform visualRoot, bool flippedY, SceneMaterials mats)
    {
        GameObject soldiersFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Paramotor/Paramotor_Soldiers.fbx");
        if (soldiersFbx == null)
        {
            Debug.LogWarning("[ParamotorSceneBuilder] Paramotor_Soldiers.fbx not found!");
            return;
        }

        // Keep holder rotation at Identity (or pure Y-180 if flipped) so we NEVER double-apply Blender's (-90 X) FBX import rotation!
        GameObject holder = new GameObject("Paramotor_Soldiers_Holder");
        holder.transform.SetParent(visualRoot, false);
        holder.transform.localPosition = Vector3.zero;
        holder.transform.localRotation = flippedY ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
        holder.transform.localScale = Vector3.one * 1.45f;

        GameObject soldiersInst = (GameObject)PrefabUtility.InstantiatePrefab(soldiersFbx, holder.transform);
        soldiersInst.name = "Paramotor_Soldiers";

        // Assign crisp 1024px WebGL PBR material (GPU-instanced across both seated Hunyuan soldiers!)
        foreach (MeshRenderer mr in soldiersInst.GetComponentsInChildren<MeshRenderer>(true))
        {
            mr.sharedMaterials = new[] { mats.HunyuanGunner };
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
        }

        Transform fPivot = FindDeepChild(soldiersInst.transform, "Soldier_Front_Pivot");
        Transform fMuzzle = FindDeepChild(soldiersInst.transform, "Soldier_Front_Muzzle");
        Transform rPivot = FindDeepChild(soldiersInst.transform, "Soldier_Rear_Pivot");
        Transform rMuzzle = FindDeepChild(soldiersInst.transform, "Soldier_Rear_Muzzle");

        // Offset rear gunner slightly right (+0.055 X) and angled +14 deg right so his M4 barrel clears the front soldier's shoulder cleanly!
        if (rPivot != null)
        {
            rPivot.localPosition += new Vector3(0.055f, 0f, 0.015f);
        }

        // Characters disabled cleanly per user request (unmanned showcase paramotor!)
        holder.SetActive(false);
        Debug.Log("[ParamotorSceneBuilder] Paramotor_Soldiers_Holder created disabled (characters hidden).");
    }

    private static void MountGenericCrewAndCombatSystem(GameObject playerRoot, Transform visualRoot, bool flippedY, SceneMaterials mats)
    {
        GameObject crewFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Paramotor/Paramotor_Crew_Generic.fbx");
        if (crewFbx == null)
        {
            Debug.LogWarning("[ParamotorSceneBuilder] Paramotor_Crew_Generic.fbx not found!");
            return;
        }

        // Exact same local transform & 1.45x scale as Paramotor_Model so both seated crew align flush in the trike seats!
        GameObject holder = new GameObject("Paramotor_Crew_Generic_Holder");
        holder.transform.SetParent(visualRoot, false);
        holder.transform.localPosition = Vector3.zero;
        holder.transform.localRotation = flippedY ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
        holder.transform.localScale = Vector3.one * 1.45f;

        GameObject crewInst = (GameObject)PrefabUtility.InstantiatePrefab(crewFbx, holder.transform);
        crewInst.name = "Paramotor_Crew_Generic";

        // Crisp WebGL PBR materials for the clean generic flight crew (olive-khaki flight suit, slate vest, glossy visor, gunmetal rifle)
        Material matSuit   = BuildSolidUrpMat("Mat_Crew_FlightSuit", new Color(0.32f, 0.35f, 0.27f), 0.04f, 0.24f);
        Material matVest   = BuildSolidUrpMat("Mat_Crew_TacticalVest", new Color(0.14f, 0.15f, 0.14f), 0.12f, 0.30f);
        Material matVisor  = BuildSolidUrpMat("Mat_Crew_HelmetVisor", new Color(0.05f, 0.07f, 0.09f), 0.35f, 0.88f);
        Material matSkin   = BuildSolidUrpMat("Mat_Crew_Skin", new Color(0.76f, 0.59f, 0.46f), 0.0f, 0.22f);
        Material matRifle  = BuildSolidUrpMat("Mat_Crew_RifleMetal", new Color(0.12f, 0.13f, 0.14f), 0.58f, 0.38f);

        foreach (MeshRenderer mr in crewInst.GetComponentsInChildren<MeshRenderer>(true))
        {
            Material[] orig = mr.sharedMaterials;
            Material[] mapped = new Material[Mathf.Max(1, orig.Length)];
            for (int i = 0; i < mapped.Length; i++)
            {
                string n = (i < orig.Length && orig[i] != null) ? orig[i].name : "";
                if (n.Contains("Visor")) mapped[i] = matVisor;
                else if (n.Contains("Swat_Black")) mapped[i] = matVest;
                else if (n.Contains("Skin")) mapped[i] = matSkin;
                else if (n.Contains("Rifle")) mapped[i] = matRifle;
                else mapped[i] = matSuit;
            }
            mr.sharedMaterials = mapped;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
        }

        Transform fUpper  = FindDeepChild(crewInst.transform, "Crew_Front_Upper");
        Transform fMuzzle = FindDeepChild(crewInst.transform, "Crew_Front_Muzzle");
        Transform rUpper  = FindDeepChild(crewInst.transform, "Crew_Rear_Upper");
        Transform rMuzzle = FindDeepChild(crewInst.transform, "Crew_Rear_Muzzle");

        GameObject fFlash = BuildMuzzleFlashStarburst("Crew_Front_MuzzleFlash", fMuzzle, mats.MuzzleFlash);
        GameObject rFlash = BuildMuzzleFlashStarburst("Crew_Rear_MuzzleFlash",  rMuzzle, mats.MuzzleFlash);

        AudioClip crewShot1 = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/crew_rifle_shot_1.ogg");
        AudioClip crewShot2 = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/crew_rifle_shot_2.ogg");
        AudioClip crewShot3 = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/crew_rifle_shot_3.ogg");
        AudioClip[] crewShots = new[] { crewShot1, crewShot2, crewShot3 };
        AudioClip shotClip = crewShot1 ?? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/ak47_shot.wav");
        AudioClip expClip1 = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/explosion.mp3");
        AudioClip expClip2 = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/explosion_heavy_2.ogg");
        AudioClip[] expClips = new[] { expClip1, expClip2 };

        ParamotorGunnerSystem gunner = playerRoot.AddComponent<ParamotorGunnerSystem>();
        gunner.Configure(
            fUpper, fUpper, fMuzzle, fFlash,
            rUpper, rUpper, rMuzzle, rFlash,
            mats.TracerBullet, mats.ImpactSpark, mats.ImpactDust,
            mats.BaseFire, mats.FlakSmoke, mats.LockReticle,
            shotClip, expClip1,
            unityYUpAxes: false,
            shotClipVariants: crewShots,
            explosionClipVariants: expClips);

        Debug.Log($"[ParamotorSceneBuilder] Mounted generic low-poly crew + ENABLED ParamotorGunnerSystem (Front={fUpper != null}, Rear={rUpper != null}).");
    }

    private static GameObject BuildMuzzleFlashStarburst(string name, Transform muzzleParent, Material flashMat)
    {
        if (muzzleParent == null) return null;
        GameObject flashRoot = new GameObject(name);
        flashRoot.transform.SetParent(muzzleParent, false);
        flashRoot.transform.localPosition = new Vector3(0f, -0.055f, 0f);

        // Clean 3-axis crossed additive textured starburst quads sized to realistic ~24cm M4 muzzle flash (inside 1.45x holder -> 0.165 * 1.45 = 0.24m!)
        Vector3[] rots =
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(90f, 0f, 0f),
            new Vector3(0f, 90f, 0f),
        };
        for (int i = 0; i < rots.Length; i++)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = $"FlashQuad_{i}";
            q.transform.SetParent(flashRoot.transform, false);
            q.transform.localRotation = Quaternion.Euler(rots[i]);
            q.transform.localScale = Vector3.one * (i == 0 ? 0.19f : 0.22f);
            var mr = q.GetComponent<MeshRenderer>();
            mr.sharedMaterial = flashMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }
        flashRoot.SetActive(false);
        return flashRoot;
    }

    private static Transform FindDeepChild(Transform parent, string targetName)
    {
        foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == targetName)
                return t;
        }
        return null;
    }

    private static Material BuildSolidUnlitMat(string name, Color col)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        Material m = new Material(sh) { enableInstancing = true };
        m.SetColor("_BaseColor", col);
        return SaveOrReplaceAsset(m, $"{MatDir}/{name}.mat");
    }

    private static GameObject BuildCoinPrefab(Mesh coinMesh, Material matCoin)
    {
        GameObject go = new GameObject("Coin");
        go.AddComponent<MeshFilter>().sharedMesh = coinMesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = matCoin;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        var col = go.AddComponent<SphereCollider>();
        col.isTrigger = true;
        col.radius = 1.05f;
        go.AddComponent<Coin>();
        go.AddComponent<FloatingObject>().Configure(0.22f, 2.4f, 0f);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/Coin.prefab");
        UnityEngine.Object.DestroyImmediate(go);
        return prefab;
    }

    private static GameObject BuildBombBalloonPrefab(Material matBalloon, Material matBomb, Material matRope)
    {
        GameObject root = new GameObject("Obstacle_BombBalloon");
        var col = root.AddComponent<BoxCollider>();
        col.isTrigger = true;
        col.center = new Vector3(0f, 0.55f, 0f);
        col.size = new Vector3(1.85f, 3.0f, 1.85f);

        // Properly proportioned aerial bomb crate + bold 2.55m-wide balloon seated FLUSH on crate top (ZERO air gap!)
        GameObject crate = InstantiateScaledFbx("Assets/Models/AerialProps/Bomb_Box_low.fbx", "BombCrate", root.transform, Vector3.zero, 1.40f, matBomb);
        Bounds crateB = CenterVisualOnOrigin(crate);

        GameObject balloon = InstantiatePropByHorizontalWidth("Assets/Models/AerialProps/Balloon_Red_low.fbx", "RedBalloon", root.transform, targetWidth: 2.55f, matBalloon);
        PlaceVisualAbove(balloon, crateB.max.y - 0.06f);

        root.AddComponent<Obstacle>().Configure(crate, balloon != null ? balloon.transform : null);
        root.AddComponent<FloatingObject>().Configure(0.32f, 1.5f, 12f);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/Obstacle_BombBalloon.prefab");
        UnityEngine.Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject BuildShieldBalloonPrefab(Material matBalloon, Material matShield, Material matRope)
    {
        GameObject root = new GameObject("Pickup_ShieldBalloon");
        var col = root.AddComponent<SphereCollider>();
        col.isTrigger = true;
        col.center = new Vector3(0f, 0.45f, 0f);
        col.radius = 1.65f;

        GameObject crate = InstantiateScaledFbx("Assets/Models/AerialProps/shield_Box_low.fbx", "ShieldCrate", root.transform, Vector3.zero, 1.32f, matShield);
        Bounds crateB = CenterVisualOnOrigin(crate);

        GameObject balloon = InstantiatePropByHorizontalWidth("Assets/Models/AerialProps/Balloon_Blue_low.fbx", "BlueBalloon", root.transform, targetWidth: 2.38f, matBalloon);
        PlaceVisualAbove(balloon, crateB.max.y - 0.06f);

        root.AddComponent<ShieldPickup>();
        root.AddComponent<FloatingObject>().Configure(0.30f, 1.9f, 28f);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/Pickup_ShieldBalloon.prefab");
        UnityEngine.Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject BuildBoostCarrierPrefab(Material matCarrier, Material matBoost, Material matRope)
    {
        GameObject root = new GameObject("Pickup_BoostCarrier");
        var col = root.AddComponent<SphereCollider>();
        col.isTrigger = true;
        col.center = new Vector3(0f, 0.45f, 0f);
        col.radius = 1.65f;

        GameObject crate = InstantiateScaledFbx("Assets/Models/AerialProps/Boost_Box_low.fbx", "BoostCrate", root.transform, Vector3.zero, 1.32f, matBoost);
        Bounds crateB = CenterVisualOnOrigin(crate);

        GameObject drone = InstantiatePropByHorizontalWidth("Assets/Models/AerialProps/Drone_Carier_low.fbx", "CarrierDrone", root.transform, targetWidth: 2.45f, matCarrier);
        PlaceVisualAbove(drone, crateB.max.y - 0.05f);

        root.AddComponent<SpeedPowerUpPickup>();
        root.AddComponent<FloatingObject>().Configure(0.28f, 2.2f, 24f);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/Pickup_BoostCarrier.prefab");
        UnityEngine.Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject InstantiatePropByHorizontalWidth(string assetPath, string objName, Transform parent, float targetWidth, Material mat)
    {
        GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        GameObject inst;
        if (src != null)
        {
            inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            inst.name = objName;
            inst.transform.SetParent(parent, false);
            inst.transform.localPosition = Vector3.zero;
            Bounds b = ComputeBounds(inst);
            float horizSpan = Mathf.Max(b.size.x, b.size.z);
            if (horizSpan > 0.001f)
                inst.transform.localScale *= (targetWidth / horizSpan);
            foreach (MeshRenderer mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                mr.sharedMaterial = mat;
        }
        else
        {
            inst = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            UnityEngine.Object.DestroyImmediate(inst.GetComponent<Collider>());
            inst.name = objName;
            inst.transform.SetParent(parent, false);
            inst.transform.localScale = Vector3.one * targetWidth;
            inst.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }
        return inst;
    }

    private static Bounds CenterVisualOnOrigin(GameObject go)
    {
        Bounds b = ComputeBounds(go);
        go.transform.position -= b.center;
        return ComputeBounds(go);
    }

    private static Bounds PlaceVisualAbove(GameObject go, float minWorldY)
    {
        Bounds b = ComputeBounds(go);
        go.transform.position += new Vector3(-b.center.x, minWorldY - b.min.y, -b.center.z);
        return ComputeBounds(go);
    }

    private static GameObject BuildPatriotAirDefensePrefab(Material matPatriot, Material matTractor, Material matMissile, Material matSmoke)
    {
        GameObject root = new GameObject("AirDefense_Patriot");
        GameObject turretHolder = new GameObject("LauncherVisual");
        turretHolder.transform.SetParent(root.transform, false);

        GameObject patAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/AirDefense/Patriot.fbx");
        if (patAsset != null)
        {
            GameObject patInst = (GameObject)PrefabUtility.InstantiatePrefab(patAsset);
            patInst.transform.SetParent(turretHolder.transform, false);
            NormalizeModelScale(patInst, targetHeight: 5.8f, groundAtZero: true);
            foreach (MeshRenderer mr in patInst.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool isTractor = mr.gameObject.name.ToLower().Contains("tractor") || mr.gameObject.name.ToLower().Contains("truck");
                mr.sharedMaterial = isTractor ? matTractor : matPatriot;
            }
        }

        GameObject radarObj = new GameObject("RadarTrigger");
        radarObj.transform.SetParent(root.transform, false);
        radarObj.transform.localPosition = new Vector3(0f, FlightAltitudeY, -46f);
        BoxCollider radarCol = radarObj.AddComponent<BoxCollider>();
        radarCol.isTrigger = true;
        radarCol.size = new Vector3(52f, 18f, 10f);
        Radar radar = radarObj.AddComponent<Radar>();

        GameObject missileObj = new GameObject("SAM_Missile");
        missileObj.transform.SetParent(root.transform, false);
        Vector3 missileStart = new Vector3(0f, 3.2f, 0f);
        Vector3 missileEuler = new Vector3(-35f, 180f, 0f);
        missileObj.transform.localPosition = missileStart;
        missileObj.transform.localRotation = Quaternion.Euler(missileEuler);

        GameObject misAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/AirDefense/SAM_Missile.obj");
        if (misAsset != null)
        {
            GameObject misInst = (GameObject)PrefabUtility.InstantiatePrefab(misAsset);
            misInst.transform.SetParent(missileObj.transform, false);
            NormalizeModelScale(misInst, targetHeight: 2.6f, groundAtZero: false);
            foreach (MeshRenderer mr in misInst.GetComponentsInChildren<MeshRenderer>(true))
                mr.sharedMaterial = matMissile;
        }

        SphereCollider misCol = missileObj.AddComponent<SphereCollider>();
        misCol.isTrigger = true;
        misCol.radius = 0.85f;

        TrailRenderer trail = missileObj.AddComponent<TrailRenderer>();
        trail.time = 0.85f;
        trail.startWidth = 0.42f;
        trail.endWidth = 0.05f;
        trail.sharedMaterial = matSmoke;
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.emitting = false;

        Missile missileComp = missileObj.AddComponent<Missile>();
        missileComp.Configure(missileStart, missileEuler, trail);
        missileObj.SetActive(false);

        AirDefenseController ad = root.AddComponent<AirDefenseController>();
        ad.Configure(radar, turretHolder.transform, missileComp);
        radar.Configure(ad);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/AirDefense_Patriot.prefab");
        UnityEngine.Object.DestroyImmediate(root);
        return prefab;
    }

    // =========================================================================
    // PERSIAN RTL UI BUILDER (Urban Tactical Mission HUD + Live Steering Wheel)
    // =========================================================================
    private static void BuildPersianUI(
        Sprite wheelSprite, Sprite panelSprite,
        GameManager gm, DifficultyManager dm, WorldMovementManager wm, ParamotorController pc,
        ShieldController sc, SpeedPowerUpController sp, CameraTransitionController ct, GameAudioController ac,
        ChunkManager cm, PlayerHealthController hc)
    {
        TMP_FontAsset fontBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Font/Vazirmatn-Bold SDF.asset");
        TMP_FontAsset fontExtra = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Font/Vazirmatn-ExtraBold SDF.asset") ?? fontBold;

        GameObject esObj = new GameObject("EventSystem");
        esObj.AddComponent<EventSystem>();
        esObj.AddComponent<InputSystemUIInputModule>();

        GameObject canvasObj = new GameObject("ParamotorCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObj.AddComponent<GraphicRaycaster>();

        // Whisper-soft cinematic edge vignette (keeps the golden-hour sky bright and airy!)
        Texture2D vigTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{UiDir}/War_CombatVignette.png");
        if (vigTex != null)
        {
            GameObject vigObj = CreateFullRect("CombatVignette", canvasObj.transform);
            RawImage vigImg = vigObj.AddComponent<RawImage>();
            vigImg.texture = vigTex;
            vigImg.color = new Color(1f, 1f, 1f, 0.24f);
            vigImg.raycastTarget = false;
        }

        Color darkCard = new Color(0.07f, 0.10f, 0.11f, 0.88f);
        Color pillIdle = new Color(0.14f, 0.17f, 0.16f, 0.92f);
        Color oliveGold = new Color(0.92f, 0.74f, 0.36f, 1f);
        Color amberActive = new Color(0.78f, 0.56f, 0.14f, 1f);
        Color tacticalGreen = new Color(0.28f, 0.56f, 0.30f, 1f);
        Color cyanShield = new Color(0.20f, 0.86f, 0.98f, 1f);
        Color crimsonAccent = new Color(0.86f, 0.24f, 0.20f, 1f);
        Color dividerCol = new Color(0.92f, 0.78f, 0.44f, 0.18f);

        // --- 1. START PANEL (Golden-Hour Steppe Tactical Card with Difficulty & Mission Duration Selectors) ---
        GameObject startPanel = CreateFullRect("StartPanel", canvasObj.transform);
        GameObject startCard = CreateCard("StartCard", startPanel.transform, panelSprite, darkCard,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-76f, 0f), new Vector2(592f, 728f));

        CreateCard("StartTopStripe", startCard.transform, panelSprite, oliveGold,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(512f, 6f));
        CreateRtlText("Title", startCard.transform, fontExtra, "پرواز پاراموتور", 48f, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(520f, 66f));
        CreateRtlText("Subtitle", startCard.transform, fontBold, "عملیات پرواز بر فراز دشت طلایی غروب", 21f, oliveGold,
            new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(520f, 34f));
        TMP_Text startBestT = CreateRtlText("StartHighScore", startCard.transform, fontBold, "رکورد برتر: 0", 22f, new Color(0.86f, 0.94f, 0.84f),
            new Vector2(0.5f, 1f), new Vector2(0f, -154f), new Vector2(460f, 34f));

        CreateCard("StartDivider1", startCard.transform, panelSprite, dividerCol,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -184f), new Vector2(500f, 2f));

        // 1a. Difficulty Selector (RTL right-to-left: آسان | متوسط | سخت)
        CreateRtlText("DifficultyHeader", startCard.transform, fontExtra, "درجه سختی پرواز", 21f, oliveGold,
            new Vector2(0.5f, 1f), new Vector2(0f, -214f), new Vector2(480f, 32f));

        Button easyDiffBtn = CreateStyledButton("DifficultyBtn_Easy", startCard.transform, panelSprite, fontExtra,
            "آسان", 23f, pillIdle, Color.white,
            new Vector2(0.5f, 1f), new Vector2(170f, -268f), new Vector2(156f, 54f));
        Button mediumDiffBtn = CreateStyledButton("DifficultyBtn_Medium", startCard.transform, panelSprite, fontExtra,
            "متوسط", 23f, amberActive, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0f, -268f), new Vector2(156f, 54f));
        Button hardDiffBtn = CreateStyledButton("DifficultyBtn_Hard", startCard.transform, panelSprite, fontExtra,
            "سخت", 23f, pillIdle, Color.white,
            new Vector2(0.5f, 1f), new Vector2(-170f, -268f), new Vector2(156f, 54f));

        TMP_Text diffDescT = CreateRtlText("DifficultyDesc", startCard.transform, fontBold,
            DifficultyManager.GetPersianDescription(DifficultyLevel.Medium), 17f, new Color(0.84f, 0.88f, 0.80f),
            new Vector2(0.5f, 1f), new Vector2(0f, -318f), new Vector2(520f, 28f));

        CreateCard("StartDivider2", startCard.transform, panelSprite, dividerCol,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -346f), new Vector2(500f, 2f));

        // 1b. Mission Countdown Duration Selector (RTL right-to-left: 30 | 60 | 90 | 120 seconds)
        CreateRtlText("DurationHeader", startCard.transform, fontExtra, "زمان پرواز تا پایان (ثانیه)", 21f, oliveGold,
            new Vector2(0.5f, 1f), new Vector2(0f, -376f), new Vector2(480f, 32f));

        float[] durationPresets = { 30f, 60f, 90f, 120f };
        float[] durationXs = { 190f, 64f, -64f, -190f };
        Button[] durationBtns = new Button[durationPresets.Length];
        for (int i = 0; i < durationPresets.Length; i++)
        {
            int secs = Mathf.RoundToInt(durationPresets[i]);
            bool isDefault = (secs == 60);
            durationBtns[i] = CreateStyledButton(
                $"DurationBtn_{secs}", startCard.transform, panelSprite, fontBold,
                $"{secs} ثانیه", 19f, isDefault ? amberActive : pillIdle, Color.white,
                new Vector2(0.5f, 1f), new Vector2(durationXs[i], -428f), new Vector2(118f, 50f));
        }

        CreateRtlText("DurationHint", startCard.transform, fontBold,
            "با پایان زمان یا عبور از دروازه پایان، ماموریت تکمیل می‌شود", 16f, new Color(0.62f, 0.90f, 0.72f),
            new Vector2(0.5f, 1f), new Vector2(0f, -476f), new Vector2(520f, 28f));

        CreateRtlText("ControlsHint", startCard.transform, fontBold, "فرمون وب‌کم | کیبورد (WASD / جهت‌ها: چپ، راست، بالا، پایین) | لمسی", 17f, new Color(0.75f, 0.82f, 0.78f),
            new Vector2(0.5f, 1f), new Vector2(0f, -522f), new Vector2(540f, 32f));

        Button startBtn = CreateStyledButton("StartButton", startCard.transform, panelSprite, fontExtra,
            "شروع پرواز", 34f, tacticalGreen, Color.white,
            new Vector2(0.5f, 0f), new Vector2(0f, 92f), new Vector2(400f, 86f));

        // --- 2. HUD PANEL ---
        GameObject hudPanel = CreateFullRect("HudPanel", canvasObj.transform);

        // Subtle translucent red full-screen damage flash overlay (pulses briefly when hit by enemy fire!)
        GameObject dmgFlashObj = CreateFullRect("DamageFlashOverlay", hudPanel.transform);
        Image damageFlashImg = dmgFlashObj.AddComponent<Image>();
        damageFlashImg.color = new Color(0.88f, 0.12f, 0.10f, 0f);
        damageFlashImg.raycastTarget = false;

        // Top-Right Tactical Score, Speed, Regenerating Health & Throttle Card
        GameObject statsCard = CreateCard("StatsCard", hudPanel.transform, panelSprite, darkCard,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -28f), new Vector2(342f, 224f));
        TMP_Text scoreT = CreateRtlText("ScoreText", statsCard.transform, fontExtra, "امتیاز: 0", 32f, oliveGold,
            new Vector2(0.5f, 1f), new Vector2(0f, -32f), new Vector2(308f, 42f));
        TMP_Text speedT = CreateRtlText("SpeedText", statsCard.transform, fontBold, "سرعت: 65 کیلومتر", 21f, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(308f, 32f));

        // Regenerating Player Health Bar (سلامت)
        TMP_Text healthT = CreateRtlText("HealthLabel", statsCard.transform, fontBold, "سلامت: 100%", 18f, new Color(0.36f, 0.96f, 0.56f),
            new Vector2(0.5f, 1f), new Vector2(0f, -108f), new Vector2(300f, 26f));
        GameObject hpBg = CreateCard("HealthBarBg", statsCard.transform, panelSprite, new Color(1f, 1f, 1f, 0.14f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -126f), new Vector2(282f, 15f));
        GameObject hpFillObj = new GameObject("HealthFill");
        hpFillObj.transform.SetParent(hpBg.transform, false);
        RectTransform hpFillRt = hpFillObj.AddComponent<RectTransform>();
        hpFillRt.anchorMin = Vector2.zero;
        hpFillRt.anchorMax = Vector2.one;
        hpFillRt.offsetMin = Vector2.zero;
        hpFillRt.offsetMax = Vector2.zero;
        Image healthFillBar = hpFillObj.AddComponent<Image>();
        healthFillBar.sprite = panelSprite;
        healthFillBar.color = new Color(0.24f, 0.90f, 0.46f, 1f);
        healthFillBar.type = Image.Type.Filled;
        healthFillBar.fillMethod = Image.FillMethod.Horizontal;
        healthFillBar.fillOrigin = 0;
        healthFillBar.fillAmount = 1.0f;

        // Throttle Bar (گاز)
        TMP_Text throtT = CreateRtlText("ThrottleLabel", statsCard.transform, fontBold, "گاز: 0%", 17f, new Color(0.84f, 0.90f, 0.84f),
            new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(280f, 24f));
        GameObject barBg = CreateCard("ThrottleBarBg", statsCard.transform, panelSprite, new Color(1f, 1f, 1f, 0.14f),
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(282f, 12f));
        GameObject barFillObj = new GameObject("ThrottleFill");
        barFillObj.transform.SetParent(barBg.transform, false);
        RectTransform barFillRt = barFillObj.AddComponent<RectTransform>();
        barFillRt.anchorMin = Vector2.zero;
        barFillRt.anchorMax = Vector2.one;
        barFillRt.offsetMin = Vector2.zero;
        barFillRt.offsetMax = Vector2.zero;
        Image throttleFillBar = barFillObj.AddComponent<Image>();
        throttleFillBar.sprite = panelSprite;
        throttleFillBar.color = oliveGold;
        throttleFillBar.type = Image.Type.Filled;
        throttleFillBar.fillMethod = Image.FillMethod.Horizontal;
        throttleFillBar.fillOrigin = 0;
        throttleFillBar.fillAmount = 0.25f;

        // Top-Left Mission Objective Banner (matching concept art!) + Pause / Mute / CV Pill
        Button pauseBtn = CreateStyledButton("PauseButton", hudPanel.transform, panelSprite, fontBold,
            "توقف", 22f, darkCard, Color.white,
            new Vector2(0f, 1f), new Vector2(92f, -52f), new Vector2(124f, 54f));
        Button muteBtn = CreateStyledButton("MuteButton", hudPanel.transform, panelSprite, fontBold,
            "صدا: وصل", 20f, darkCard, Color.white,
            new Vector2(0f, 1f), new Vector2(236f, -52f), new Vector2(142f, 54f));
        TMP_Text muteLbl = muteBtn.GetComponentInChildren<TMP_Text>();

        GameObject missionCard = CreateCard("MissionCard", hudPanel.transform, panelSprite, darkCard,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -94f), new Vector2(376f, 114f));
        CreateRtlText("MissionTitle", missionCard.transform, fontExtra, "مسیر ۱: دشت نیمه‌خشک غروب", 21f, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0f, -21f), new Vector2(346f, 30f));
        TMP_Text missionSubT = CreateRtlText("MissionSub", missionCard.transform, fontBold, "اهداف نظامی را منهدم کنید و به خط پایان برسید", 17f, oliveGold,
            new Vector2(0.5f, 1f), new Vector2(0f, -49f), new Vector2(346f, 26f));
        TMP_Text finishDistT = CreateRtlText("FinishDistanceText", missionCard.transform, fontBold, "فاصله تا پایان مسیر: 720 متر", 16f, new Color(0.55f, 0.96f, 0.68f),
            new Vector2(0.5f, 0f), new Vector2(0f, 35f), new Vector2(340f, 24f));

        GameObject progBg = CreateCard("MissionProgressBg", missionCard.transform, panelSprite, new Color(1f, 1f, 1f, 0.14f),
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 11f), new Vector2(332f, 11f));
        GameObject progFillObj = new GameObject("MissionProgressFill");
        progFillObj.transform.SetParent(progBg.transform, false);
        RectTransform progFillRt = progFillObj.AddComponent<RectTransform>();
        progFillRt.anchorMin = Vector2.zero;
        progFillRt.anchorMax = Vector2.one;
        progFillRt.offsetMin = Vector2.zero;
        progFillRt.offsetMax = Vector2.zero;
        Image missionProgressFillBar = progFillObj.AddComponent<Image>();
        missionProgressFillBar.sprite = panelSprite;
        missionProgressFillBar.color = new Color(0.24f, 0.90f, 0.50f, 1f);
        missionProgressFillBar.type = Image.Type.Filled;
        missionProgressFillBar.fillMethod = Image.FillMethod.Horizontal;
        missionProgressFillBar.fillOrigin = 0;
        missionProgressFillBar.fillAmount = 0f;

        GameObject cvPill = CreateCard("CvStatusPill", hudPanel.transform, panelSprite, new Color(0.07f, 0.10f, 0.11f, 0.70f),
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -218f), new Vector2(376f, 38f));
        TMP_Text cvT = CreateRtlText("CvStatusText", cvPill.transform, fontBold, "کنترل: WASD یا جهت‌ها (چپ/راست/بالا/پایین)", 16f, new Color(0.80f, 0.90f, 0.80f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(356f, 32f));

        // Top-Center Live Countdown Timer + Active Difficulty Card, flanked cleanly by Power-Up Badges & Missile Warning
        GameObject timerCard = CreateCard("TimerCard", hudPanel.transform, panelSprite, darkCard,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(268f, 88f));
        CreateCard("TimerTopStripe", timerCard.transform, panelSprite, oliveGold,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(224f, 4f));
        TMP_Text hudTimerT = CreateRtlText("HudTimerText", timerCard.transform, fontExtra, "زمان: 60 ثانیه", 29f, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(248f, 38f));
        TMP_Text hudDiffBadgeT = CreateRtlText("HudDifficultyBadge", timerCard.transform, fontBold, "درجه سختی: متوسط", 18f, oliveGold,
            new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(246f, 26f));

        GameObject shieldBadge = CreateCard("ShieldBadge", hudPanel.transform, panelSprite, new Color(0.08f, 0.25f, 0.34f, 0.88f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-282f, -30f), new Vector2(248f, 54f));
        TMP_Text shieldT = CreateRtlText("ShieldText", shieldBadge.transform, fontBold, "سپر دفاعی: 7 ثانیه", 21f, cyanShield,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(232f, 42f));

        GameObject boostBadge = CreateCard("BoostBadge", hudPanel.transform, panelSprite, new Color(0.32f, 0.22f, 0.05f, 0.88f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(282f, -30f), new Vector2(248f, 54f));
        TMP_Text boostT = CreateRtlText("BoostText", boostBadge.transform, fontBold, "توربو سرعت: 5 ثانیه", 21f, oliveGold,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(232f, 42f));

        GameObject warnObj = CreateCard("MissileWarning", hudPanel.transform, panelSprite, new Color(0.62f, 0.07f, 0.07f, 0.90f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -124f), new Vector2(460f, 58f));
        TMP_Text warnT = CreateRtlText("WarningText", warnObj.transform, fontExtra, "هشدار! موشک پدافندی شلیک شد!", 26f, Color.white,
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440f, 48f));

        // Bottom-Center Live Steering Wheel Indicator + Touch Steer/Gas Buttons
        GameObject wheelHolder = new GameObject("SteeringWheelHUD");
        wheelHolder.transform.SetParent(hudPanel.transform, false);
        RectTransform wheelRt = wheelHolder.AddComponent<RectTransform>();
        wheelRt.anchorMin = new Vector2(0.5f, 0f);
        wheelRt.anchorMax = new Vector2(0.5f, 0f);
        wheelRt.pivot = new Vector2(0.5f, 0.5f);
        wheelRt.anchoredPosition = new Vector2(0f, 94f);
        wheelRt.sizeDelta = new Vector2(138f, 138f);
        Image wheelImg = wheelHolder.AddComponent<Image>();
        wheelImg.sprite = wheelSprite;
        wheelImg.color = new Color(0.96f, 0.92f, 0.78f, 0.90f);
        wheelImg.raycastTarget = false;

        Button leftBtn = CreateStyledButton("TouchSteerLeft", hudPanel.transform, panelSprite, fontExtra,
            "چپ", 28f, new Color(0.08f, 0.12f, 0.13f, 0.70f), Color.white,
            new Vector2(0.5f, 0f), new Vector2(-175f, 90f), new Vector2(130f, 84f));
        leftBtn.gameObject.AddComponent<ParamotorSteerButton>().Configure(-1f, pc, throttle: false);

        Button rightBtn = CreateStyledButton("TouchSteerRight", hudPanel.transform, panelSprite, fontExtra,
            "راست", 28f, new Color(0.08f, 0.12f, 0.13f, 0.70f), Color.white,
            new Vector2(0.5f, 0f), new Vector2(175f, 90f), new Vector2(130f, 84f));
        rightBtn.gameObject.AddComponent<ParamotorSteerButton>().Configure(+1f, pc, throttle: false);

        Button upBtn = CreateStyledButton("TouchClimbUp", hudPanel.transform, panelSprite, fontExtra,
            "بالا", 24f, new Color(0.14f, 0.36f, 0.24f, 0.78f), Color.white,
            new Vector2(1f, 0f), new Vector2(-106f, 152f), new Vector2(124f, 68f));
        upBtn.gameObject.AddComponent<ParamotorSteerButton>().Configure(+1f, pc, throttle: false, vertical: true);

        Button downBtn = CreateStyledButton("TouchDiveDown", hudPanel.transform, panelSprite, fontExtra,
            "پایین", 24f, new Color(0.42f, 0.30f, 0.10f, 0.78f), oliveGold,
            new Vector2(1f, 0f), new Vector2(-106f, 70f), new Vector2(124f, 68f));
        downBtn.gameObject.AddComponent<ParamotorSteerButton>().Configure(-1f, pc, throttle: false, vertical: true);

        // --- 3. PAUSE PANEL ---
        GameObject pausePanel = CreateFullRect("PausePanel", canvasObj.transform);
        pausePanel.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);
        GameObject pauseCard = CreateCard("PauseCard", pausePanel.transform, panelSprite, darkCard,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440f, 290f));
        CreateRtlText("PauseTitle", pauseCard.transform, fontExtra, "توقف پرواز", 44f, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(380f, 64f));
        Button resumeBtn = CreateStyledButton("ResumeButton", pauseCard.transform, panelSprite, fontExtra,
            "ادامه پرواز", 30f, tacticalGreen, Color.white,
            new Vector2(0.5f, 0f), new Vector2(0f, 84f), new Vector2(290f, 76f));

        // --- 4. GAME OVER PANEL ---
        GameObject overPanel = CreateFullRect("GameOverPanel", canvasObj.transform);
        overPanel.AddComponent<Image>().color = new Color(0.04f, 0.02f, 0.02f, 0.68f);
        GameObject overCard = CreateCard("GameOverCard", overPanel.transform, panelSprite, darkCard,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540f, 468f));
        CreateRtlText("OverTitle", overCard.transform, fontExtra, "پایان پرواز!", 48f, new Color(1f, 0.36f, 0.28f),
            new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(460f, 68f));
        TMP_Text overMetaT = CreateRtlText("GameOverMeta", overCard.transform, fontBold, "درجه سختی: متوسط  |  زمان پرواز: 0 ثانیه", 20f, new Color(0.84f, 0.88f, 0.82f),
            new Vector2(0.5f, 1f), new Vector2(0f, -124f), new Vector2(480f, 36f));
        TMP_Text finalScoreT = CreateRtlText("FinalScore", overCard.transform, fontExtra, "امتیاز نهایی: 0", 34f, oliveGold,
            new Vector2(0.5f, 1f), new Vector2(0f, -184f), new Vector2(460f, 52f));
        TMP_Text finalBestT = CreateRtlText("FinalBest", overCard.transform, fontBold, "رکورد برتر: 0", 26f, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0f, -244f), new Vector2(460f, 44f));
        Button restartBtn = CreateStyledButton("RestartButton", overCard.transform, panelSprite, fontExtra,
            "پرواز مجدد", 32f, tacticalGreen, Color.white,
            new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(330f, 82f));

        // --- 5. VICTORY / MISSION COMPLETE PANEL ---
        GameObject victoryPanel = CreateFullRect("VictoryPanel", canvasObj.transform);
        victoryPanel.AddComponent<Image>().color = new Color(0.02f, 0.08f, 0.05f, 0.72f);
        GameObject vicCard = CreateCard("VictoryCard", victoryPanel.transform, panelSprite, darkCard,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(568f, 534f));
        CreateCard("VictoryTopStripe", vicCard.transform, panelSprite, new Color(0.24f, 0.90f, 0.50f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(488f, 8f));
        CreateRtlText("VictoryTitle", vicCard.transform, fontExtra, "ماموریت کامل شد!", 46f, new Color(0.36f, 0.96f, 0.56f),
            new Vector2(0.5f, 1f), new Vector2(0f, -68f), new Vector2(480f, 68f));
        CreateRtlText("VictorySubtitle", vicCard.transform, fontBold, "با موفقیت به پایان مسیر رسیدید · پاداش تکمیل مرحله افزوده شد", 19f, oliveGold,
            new Vector2(0.5f, 1f), new Vector2(0f, -126f), new Vector2(520f, 38f));
        TMP_Text vicMetaT = CreateRtlText("VictoryMeta", vicCard.transform, fontBold, "درجه سختی: متوسط  |  زمان پرواز: 60 ثانیه", 20f, new Color(0.76f, 0.94f, 0.82f),
            new Vector2(0.5f, 1f), new Vector2(0f, -168f), new Vector2(500f, 34f));
        TMP_Text vicScoreT = CreateRtlText("VictoryScore", vicCard.transform, fontExtra, "امتیاز نهایی: 0", 34f, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0f, -228f), new Vector2(460f, 52f));
        TMP_Text vicBestT = CreateRtlText("VictoryBest", vicCard.transform, fontBold, "رکورد برتر: 0", 25f, new Color(0.84f, 0.94f, 0.84f),
            new Vector2(0.5f, 1f), new Vector2(0f, -284f), new Vector2(460f, 42f));
        TMP_Text vicKillsT = CreateRtlText("VictoryKills", vicCard.transform, fontBold, "اهداف منهدم‌شده: 0", 24f, oliveGold,
            new Vector2(0.5f, 1f), new Vector2(0f, -334f), new Vector2(460f, 40f));
        Button vicRestartBtn = CreateStyledButton("VictoryRestartButton", vicCard.transform, panelSprite, fontExtra,
            "پرواز مجدد", 32f, tacticalGreen, Color.white,
            new Vector2(0.5f, 0f), new Vector2(0f, 82f), new Vector2(340f, 82f));

        startPanel.SetActive(true);
        hudPanel.SetActive(false);
        pausePanel.SetActive(false);
        overPanel.SetActive(false);
        victoryPanel.SetActive(false);
        shieldBadge.SetActive(false);
        boostBadge.SetActive(false);
        warnObj.SetActive(false);

        ParamotorUIController uiCtrl = canvasObj.AddComponent<ParamotorUIController>();
        uiCtrl.Configure(
            startPanel, hudPanel, pausePanel, overPanel,
            startBestT, scoreT, speedT, throtT,
            shieldT, boostT, warnT, cvT,
            finalScoreT, finalBestT,
            throttleFillBar, shieldBadge, boostBadge, warnObj,
            wheelRt,
            startBtn, restartBtn, pauseBtn, resumeBtn, muteBtn, muteLbl,
            gm, wm, pc, sc, sp, ct, ac);
        uiCtrl.SetMissionProgressLabel(missionSubT);
        uiCtrl.ConfigureVictoryUI(
            victoryPanel, vicScoreT, vicBestT, vicKillsT, vicRestartBtn,
            missionProgressFillBar, finishDistT, cm);
        uiCtrl.ConfigureDifficultyAndTimerUI(
            dm, easyDiffBtn, mediumDiffBtn, hardDiffBtn, diffDescT,
            durationBtns, durationPresets,
            hudTimerT, hudDiffBadgeT, vicMetaT, overMetaT);
        uiCtrl.ConfigureHealthUI(hc, healthFillBar, healthT, damageFlashImg);
    }

    // =========================================================================
    // LIGHTING, SKYBOX, PROCEDURAL TEXTURES & HELPERS
    // =========================================================================
    private static void SetupFilmicPostVolume()
    {
        EnsureDir("Assets/Settings");
        string profilePath = "Assets/Settings/SteppeFilmicProfile.asset";
        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();

        Tonemapping tm = profile.Add<Tonemapping>(true);
        tm.mode.overrideState = true;
        tm.mode.value = TonemappingMode.ACES;

        ColorAdjustments ca = profile.Add<ColorAdjustments>(true);
        ca.postExposure.overrideState = true;
        ca.postExposure.value = 0.16f;
        ca.contrast.overrideState = true;
        ca.contrast.value = 8f;
        ca.saturation.overrideState = true;
        ca.saturation.value = -4f;
        ca.colorFilter.overrideState = true;
        ca.colorFilter.value = new Color(1.0f, 0.98f, 0.94f, 1f);

        VolumeProfile saved = SaveOrReplaceAsset(profile, profilePath);
        GameObject volObj = new GameObject("PhotorealFilmicVolume");
        Volume vol = volObj.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 1f;
        vol.sharedProfile = saved;
    }

    private static void SetupUrbanDaylightAndSky()
    {
        // Golden-Hour Late-Afternoon Cross-Lighting!
        // Sun sits in the upper-right / slightly forward-right sky (~18 deg elevation, +72 deg right of +Z)
        // illuminating the sunlit right crown of every oak tree while casting dramatic long diagonal shadows toward left/back-left!
        GameObject sunObj = new GameObject("Directional Sun");
        Light sun = sunObj.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1.0f, 0.87f, 0.68f);
        sun.intensity = 2.25f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.82f;
        sun.shadowBias = 0.04f;
        sun.shadowNormalBias = 0.45f;
        sunObj.transform.rotation = Quaternion.Euler(18f, -108f, 0f);
        RenderSettings.sun = sun;

        Texture2D goldenSkyTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{MatDir}/GoldenSteppe_Panoramic.png")
                              ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{MatDir}/SteppeDaylight_Panoramic.png");
        Shader panoShader = Shader.Find("Skybox/Panoramic");
        if (panoShader != null && goldenSkyTex != null)
        {
            Material skyMat = new Material(panoShader);
            skyMat.SetTexture("_MainTex", goldenSkyTex);
            skyMat.SetColor("_Tint", new Color(0.50f, 0.50f, 0.50f, 1f));
            skyMat.SetFloat("_Exposure", 1.06f);
            skyMat.SetFloat("_Rotation", 0f);
            skyMat.SetFloat("_Mapping", 1f);
            skyMat.SetFloat("_ImageType", 0f);
            RenderSettings.skybox = SaveOrReplaceAsset(skyMat, $"{MatDir}/Mat_GoldenSteppeSky.mat");
        }

        // Cool airy sky fill + warm golden-sand horizon bounce -> rich golden highlights with clean cool-earth shadows!
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.53f, 0.60f, 0.72f);
        RenderSettings.ambientEquatorColor = new Color(0.84f, 0.74f, 0.59f);
        RenderSettings.ambientGroundColor = new Color(0.52f, 0.43f, 0.32f);

        // Luminous warm champagne-apricot atmospheric haze veiling the distant hills & mountains naturally
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.88f, 0.79f, 0.67f);
        RenderSettings.fogStartDistance = 135f;
        RenderSettings.fogEndDistance = 560f;
    }

    private static float SmoothStepRange(float edge0, float edge1, float x)
    {
        float t = Mathf.InverseLerp(edge0, edge1, x);
        return t * t * (3f - 2f * t);
    }

    private static Texture2D CreateGoldenSteppeSkyboxTexture(string path, int width, int height)
    {
        // Matches Directional Sun Euler(18, -108, 0) -> sun lies in upper-right/forward-right sky (-sun.forward)
        Vector3 sunDir = -(Quaternion.Euler(18f, -108f, 0f) * Vector3.forward).normalized;

        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[width * height];

        Color zenithCol = new Color(0.38f, 0.53f, 0.73f, 1f);      // Clear late-afternoon sky blue
        Color midSkyCol = new Color(0.68f, 0.73f, 0.80f, 1f);      // Soft misty blue-lavender transition
        Color horizonBase = new Color(0.90f, 0.81f, 0.69f, 1f);    // Warm luminous champagne-peach horizon
        Color sunHorizon = new Color(1.00f, 0.90f, 0.74f, 1f);     // Sunlit golden-apricot horizon glow
        Color groundMid = new Color(0.76f, 0.66f, 0.54f, 1f);      // Dusty golden-tan distant plain
        Color groundNadir = new Color(0.54f, 0.44f, 0.34f, 1f);    // Warm ochre ground below

        for (int y = 0; y < height; y++)
        {
            float v = (y + 0.5f) / height; // 0 = bottom (-Y), 0.5 = horizon, 1 = zenith (+Y)
            float lat = (1.0f - v) * Mathf.PI;
            float sinLat = Mathf.Sin(lat);
            float cosLat = Mathf.Cos(lat);

            for (int x = 0; x < width; x++)
            {
                float u = (x + 0.5f) / width;
                // Inverse of Unity Skybox/Panoramic ToRadialCoords: u = 0.5 - atan2(z, x)/(2*PI)
                float lon = (0.5f - u) * Mathf.PI * 2.0f;
                Vector3 dir = new Vector3(sinLat * Mathf.Cos(lon), cosLat, sinLat * Mathf.Sin(lon));

                float sunDot = Mathf.Clamp(Vector3.Dot(dir, sunDir), -1f, 1f);
                float sunAzimWarm = Mathf.Pow(Mathf.Clamp01(sunDot * 0.5f + 0.5f), 2.2f);
                Color horCol = Color.Lerp(horizonBase, sunHorizon, sunAzimWarm * 0.80f);

                Color c;
                if (dir.y >= 0f)
                {
                    float elev = Mathf.Clamp01(dir.y);
                    c = elev < 0.24f
                        ? Color.Lerp(horCol, midSkyCol, SmoothStepRange(0f, 0.24f, elev))
                        : Color.Lerp(midSkyCol, zenithCol, SmoothStepRange(0.24f, 1.0f, elev));

                    // Smooth warm atmospheric horizon veil
                    float hazeBand = Mathf.Exp(-elev * 7.2f);
                    c = Color.Lerp(c, horCol, hazeBand * (0.72f + sunAzimWarm * 0.24f));

                    // Subtle backlit golden wispy high clouds
                    float cx = dir.x / (elev + 0.28f) * 0.85f + 4.2f;
                    float cz = dir.z / (elev + 0.28f) * 0.85f + 7.1f;
                    float n1 = Mathf.PerlinNoise(cx * 0.85f, cz * 0.48f);
                    float n2 = Mathf.PerlinNoise(cx * 2.1f + 3.7f, cz * 1.3f + 1.9f);
                    float cloudMask = SmoothStepRange(0.06f, 0.22f, elev) * (1f - SmoothStepRange(0.42f, 0.85f, elev));
                    float cloud = Mathf.Clamp01((n1 * 0.68f + n2 * 0.32f - 0.55f) * 3.0f) * cloudMask;
                    Color cloudTint = Color.Lerp(new Color(0.95f, 0.89f, 0.80f), new Color(1.0f, 0.94f, 0.82f), sunAzimWarm);
                    c = Color.Lerp(c, cloudTint, cloud * 0.38f);

                    // Broad golden Mie scattering halo + soft luminous afternoon sun disc
                    float haloWide = Mathf.Pow(Mathf.Clamp01(sunDot), 5.0f) * 0.28f;
                    float haloTight = Mathf.Pow(Mathf.Clamp01(sunDot), 42.0f) * 0.45f;
                    float sunDisc = SmoothStepRange(0.9978f, 0.9995f, sunDot) * 0.95f;
                    c += new Color(1.0f, 0.86f, 0.64f) * haloWide
                       + new Color(1.0f, 0.93f, 0.78f) * haloTight
                       + new Color(1.0f, 0.98f, 0.90f) * sunDisc;
                }
                else
                {
                    float down = Mathf.Clamp01(-dir.y);
                    // Seamlessly match horCol right at y=0 so ZERO sharp horizon stripe ever appears!
                    Color horBlend = Color.Lerp(horCol, groundMid, SmoothStepRange(0.0f, 0.14f, down));
                    c = Color.Lerp(horBlend, groundNadir, Mathf.Pow(down, 0.55f));
                }

                pixels[y * width + x] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static void EnsureMusicAudioPreloaded(string assetPath)
    {
        AudioImporter imp = AssetImporter.GetAtPath(assetPath) as AudioImporter;
        if (imp == null) return;
        bool changed = false;

        var def = imp.defaultSampleSettings;
        if (!def.preloadAudioData || def.loadType != AudioClipLoadType.DecompressOnLoad)
        {
            def.preloadAudioData = true;
            def.loadType = AudioClipLoadType.DecompressOnLoad;
            imp.defaultSampleSettings = def;
            changed = true;
        }

        var web = imp.GetOverrideSampleSettings("WebGL");
        if (!web.preloadAudioData || web.loadType != AudioClipLoadType.DecompressOnLoad)
        {
            web.preloadAudioData = true;
            web.loadType = AudioClipLoadType.DecompressOnLoad;
            web.compressionFormat = AudioCompressionFormat.Vorbis;
            web.quality = 0.65f;
            imp.SetOverrideSampleSettings("WebGL", web);
            changed = true;
        }

        if (changed)
        {
            imp.loadInBackground = false;
            imp.SaveAndReimport();
        }
    }

    private static void WireAudioClips(GameAudioController ac)
    {
        AudioClip[] coins = {
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/coin_collect_1.mp3"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/coin_collect_2.mp3"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/coin_collect_3.mp3"),
        };
        ac.ConfigureClips(
            coins,
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/shield_activate.mp3"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/shield_deactivate.mp3"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/shield_shatter.wav"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/boost_activate.mp3"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/boost_deactivate.mp3"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/missile_warning.mp3"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/missile_launch.mp3"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/SFX/explosion.mp3"));
    }

    private static void CaptureCameraToPng(Camera cam, string filePath, int width, int height)
    {
        RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        RenderTexture prevTarget = cam.targetTexture;
        RenderTexture prevActive = RenderTexture.active;
        try
        {
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(filePath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log($"[ParamotorSceneBuilder] Saved verification render: {filePath}");
        }
        finally
        {
            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }
    }

    private static Bounds ComputeBounds(GameObject root)
    {
        Renderer[] rs = root.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(root.transform.position, Vector3.one);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    private static GameObject InstantiateScaledFbx(string assetPath, string objName, Transform parent, Vector3 localPos, float targetSize, Material mat)
    {
        GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        GameObject inst;
        if (src != null)
        {
            inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            inst.name = objName;
            inst.transform.SetParent(parent, false);
            inst.transform.localPosition = localPos;
            NormalizeModelScale(inst, targetHeight: targetSize, groundAtZero: false);
            foreach (MeshRenderer mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                mr.sharedMaterial = mat;
        }
        else
        {
            inst = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(inst.GetComponent<Collider>());
            inst.name = objName;
            inst.transform.SetParent(parent, false);
            inst.transform.localPosition = localPos;
            inst.transform.localScale = Vector3.one * targetSize;
            inst.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }
        return inst;
    }

    private static void NormalizeModelScale(GameObject root, float targetHeight, bool groundAtZero)
    {
        Renderer[] rs = root.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        float maxDim = Mathf.Max(b.size.x, b.size.y, b.size.z);
        if (maxDim < 0.001f) return;
        root.transform.localScale *= (targetHeight / maxDim);
        if (groundAtZero)
        {
            Bounds b2 = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b2.Encapsulate(rs[i].bounds);
            root.transform.position -= new Vector3(0f, b2.min.y - root.transform.position.y, 0f);
        }
    }

    private static void AddTetherRope(Transform parent, Vector3 p0, Vector3 p1, Material mat, float radius = 0.035f)
    {
        GameObject rope = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        UnityEngine.Object.DestroyImmediate(rope.GetComponent<Collider>());
        rope.name = "TetherRope";
        rope.transform.SetParent(parent, false);
        rope.transform.localPosition = (p0 + p1) * 0.5f;
        rope.transform.localScale = new Vector3(radius, Mathf.Max(0.05f, (p1 - p0).magnitude * 0.5f), radius);
        var mr = rope.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
    }

    private static Material BuildUrpLitMat(string name, string albedoPath, string normalPath, string metalSmoothPath, Color tint, float metallic, float smoothness)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        Material m = new Material(sh) { enableInstancing = true };
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smoothness);
        m.SetFloat("_SmoothnessTextureChannel", 0f);
        if (!string.IsNullOrEmpty(albedoPath))
        {
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
            if (tex != null) m.SetTexture("_BaseMap", tex);
        }
        if (!string.IsNullOrEmpty(normalPath))
        {
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            if (tex != null) { m.SetTexture("_BumpMap", tex); m.SetFloat("_BumpScale", 0.9f); m.EnableKeyword("_NORMALMAP"); }
        }
        if (!string.IsNullOrEmpty(metalSmoothPath))
        {
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(metalSmoothPath);
            if (tex != null) { m.SetTexture("_MetallicGlossMap", tex); m.EnableKeyword("_METALLICSPECGLOSSMAP"); }
        }
        return SaveOrReplaceAsset(m, $"{MatDir}/{name}.mat");
    }

    private static Material BuildTiledUrpLitMat(string name, string albedoPath, string normalPath, Color tint, float metallic, float smoothness, Vector2 tiling)
    {
        Material m = BuildUrpLitMat(name, albedoPath, normalPath, null, tint, metallic, smoothness);
        m.SetTextureScale("_BaseMap", tiling);
        if (m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null)
            m.SetTextureScale("_BumpMap", tiling);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material BuildSteppeTerrainBlendMat(string name)
    {
        Shader sh = Shader.Find("Custom/SteppeTerrainBlend") ?? Shader.Find("Universal Render Pipeline/Lit");
        Material m = new Material(sh) { enableInstancing = true };

        void BindTex(string prop, string path)
        {
            Texture2D t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (t != null) m.SetTexture(prop, t);
            else Debug.LogWarning($"[ParamotorSceneBuilder] Missing terrain texture: {path}");
        }

        BindTex("_PlainTex",    $"{SteppeTexDir}/Steppe_Plain_Albedo.png");
        BindTex("_PlainNormal", $"{SteppeTexDir}/Steppe_Plain_Normal.png");
        BindTex("_DirtTex",     $"{SteppeTexDir}/Steppe_DirtTrack_Albedo.png");
        BindTex("_DirtNormal",  $"{SteppeTexDir}/Steppe_DirtTrack_Normal.png");
        BindTex("_RockTex",     $"{SteppeTexDir}/Steppe_AridRock_Albedo.png");
        BindTex("_RockNormal",  $"{SteppeTexDir}/Steppe_AridRock_Normal.png");

        m.SetColor("_PlainTint",         new Color(1.04f, 0.94f, 0.79f, 1f));
        m.SetColor("_PlainDryPatchTint", new Color(0.88f, 0.78f, 0.64f, 1f));
        m.SetColor("_FieldOliveTint",    new Color(0.74f, 0.74f, 0.52f, 1f));
        m.SetColor("_DirtTint",          new Color(1.10f, 1.01f, 0.88f, 1f));
        m.SetColor("_RutTint",           new Color(0.86f, 0.77f, 0.65f, 1f));
        m.SetColor("_RockTint",          new Color(0.96f, 0.87f, 0.74f, 1f));
        m.SetFloat("_NormalStrength", 0.78f);
        m.SetFloat("_Smoothness",     0.07f);
        m.SetFloat("_EdgeNoiseAmp",   0.32f);
        m.SetFloat("_MacroAmp",       0.24f);

        return SaveOrReplaceAsset(m, $"{MatDir}/{name}.mat");
    }

    private static Material BuildSteppeFoliageMat(string name, string albedoPath, string normalPath, Color tint, Color shadowTint, Color transColor, float cutoff, float windAmp)
    {
        Shader sh = Shader.Find("Custom/SteppeFoliageLit") ?? Shader.Find("Universal Render Pipeline/Lit");
        Material m = new Material(sh) { enableInstancing = true };
        Texture2D alb = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
        Texture2D nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
        if (alb != null) m.SetTexture("_BaseMap", alb);
        if (nrm != null) m.SetTexture("_BumpMap", nrm);
        m.SetColor("_BaseColor", tint);
        m.SetColor("_ShadowTint", shadowTint);
        m.SetColor("_TranslucencyColor", transColor);
        m.SetFloat("_TranslucencyStrength", 0.26f);
        m.SetFloat("_Cutoff", cutoff);
        m.SetFloat("_NormalStrength", 0.92f);
        m.SetFloat("_WindSpeed", 1.15f);
        m.SetFloat("_WindAmp", windAmp);
        return SaveOrReplaceAsset(m, $"{MatDir}/{name}.mat");
    }

    private static Material BuildAlphaClipUrpMat(string name, string albedoPath, Color tint, float cutoff)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        Material m = new Material(sh) { enableInstancing = true };
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_Smoothness", 0.10f);
        m.SetFloat("_AlphaClip", 1f);
        m.SetFloat("_Cutoff", cutoff);
        m.SetFloat("_Cull", 0f); // Double-sided foliage!
        m.EnableKeyword("_ALPHATEST_ON");
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
        if (tex != null) m.SetTexture("_BaseMap", tex);
        return SaveOrReplaceAsset(m, $"{MatDir}/{name}.mat");
    }

    private static Material BuildTexturedUrpMat(string name, Texture2D tex, Color tint, float metallic, float smoothness, Vector2 tiling)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        Material m = new Material(sh) { enableInstancing = true };
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smoothness);
        if (tex != null) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", tiling); }
        return SaveOrReplaceAsset(m, $"{MatDir}/{name}.mat");
    }

    private static Material BuildSolidUrpMat(string name, Color col, float metallic, float smoothness, Color? emission = null)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        Material m = new Material(sh) { enableInstancing = true };
        m.SetColor("_BaseColor", col);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smoothness);
        if (emission.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission.Value); }
        return SaveOrReplaceAsset(m, $"{MatDir}/{name}.mat");
    }

    private static Material BuildTransparentUnlitMat(string name, Color col)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        Material m = new Material(sh) { enableInstancing = true };
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetColor("_BaseColor", col);
        m.renderQueue = (int)RenderQueue.Transparent;
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        return SaveOrReplaceAsset(m, $"{MatDir}/{name}.mat");
    }

    private static Material BuildTexturedParticleMat(string name, Texture2D tex, Color col, bool additive)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
        Material m = new Material(sh) { enableInstancing = true };
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", additive ? 2f : 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", 0f); // Double-sided for crossed ribbons & starburst muzzle flashes!
        m.SetColor("_BaseColor", col);
        m.renderQueue = (int)RenderQueue.Transparent;
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if (tex != null) m.SetTexture("_BaseMap", tex);
        return SaveOrReplaceAsset(m, $"{MatDir}/{name}.mat");
    }

    private static Material BuildTexturedUnlitMeshMat(string name, Texture2D tex, Color col, bool additive)
    {
        // Uses URP/Unlit (never Particle shader!) so MeshRenderer ribbons, muzzle flashes & impact billboards render 100% full brightness on WebGL!
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        Material m = new Material(sh) { enableInstancing = true };
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", additive ? 2f : 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", 0f);
        m.SetColor("_BaseColor", col);
        m.renderQueue = (int)RenderQueue.Transparent + (additive ? 20 : 10);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if (tex != null) m.SetTexture("_BaseMap", tex);
        return SaveOrReplaceAsset(m, $"{MatDir}/{name}.mat");
    }

    private static Texture2D CreateSoftPuffTexture(string path, int size)
    {
        EnsureDir(Path.GetDirectoryName(path));
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] cols = new Color[size * size];
        float c = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            float v = (float)y / size;
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size;
                float dx = (x - c) / c;
                float dy = (y - c) / c;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float n = Mathf.PerlinNoise(u * 4.5f + 2f, v * 4.5f + 5f) * 0.65f + Mathf.PerlinNoise(u * 9f, v * 9f) * 0.35f;
                // Strict circular outer border fade guarantees ZERO square quad borders on flares, smoke, flak or fire!
                float edgeMask = Mathf.Clamp01((0.94f - r) / 0.28f);
                edgeMask = edgeMask * edgeMask * (3f - 2f * edgeMask);
                float alpha = Mathf.Clamp01(1f - r * (0.98f + (0.5f - n) * 0.48f)) * edgeMask;
                alpha = alpha * alpha * (3f - 2f * alpha);
                float shade = 0.84f + n * 0.16f;
                cols[y * size + x] = new Color(shade, shade, shade, alpha);
            }
        }
        tex.SetPixels(cols);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp != null) { imp.alphaIsTransparency = true; imp.mipmapEnabled = false; imp.SaveAndReimport(); }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Material BuildBillboardUnlitMat(string name, Texture2D tex, Color col)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        Material m = new Material(sh) { enableInstancing = true };
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", 0f);
        m.SetColor("_BaseColor", col);
        if (tex != null) m.SetTexture("_BaseMap", tex);
        m.renderQueue = (int)RenderQueue.Transparent + 50;
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        return SaveOrReplaceAsset(m, $"{MatDir}/{name}.mat");
    }

    private static Material BuildGroundDecalMat(string name, string texPath, Color col, bool additive)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        Material m = new Material(sh) { enableInstancing = true };
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", additive ? 2f : 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", 0f); // Double-sided for crossed ribbons & starburst muzzle flashes!
        m.SetColor("_BaseColor", col);
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (tex != null) m.SetTexture("_BaseMap", tex);
        m.renderQueue = (int)RenderQueue.Transparent - (additive ? 15 : 25);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        return SaveOrReplaceAsset(m, $"{MatDir}/{name}.mat");
    }

    private static void SpawnGroundDecal(Transform parent, string name, Material mat, Vector3 localPos, float size, float yawDeg)
    {
        if (mat == null) return;
        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
        q.name = name;
        q.transform.SetParent(parent, false);
        q.transform.localPosition = localPos;
        q.transform.localRotation = Quaternion.Euler(90f, yawDeg, 0f);
        q.transform.localScale = new Vector3(size, size, 1f);
        var mr = q.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    private static Mesh BuildEnergyCoinMesh(string assetPath)
    {
        const int segs = 16;
        float rOuter = 0.72f, rInner = 0.56f, halfT = 0.11f;
        Mesh mesh = new Mesh { name = "EnergyCoinMesh" };
        var verts = new List<Vector3> { new Vector3(0f, 0f, halfT), new Vector3(0f, 0f, -halfT) };
        var tris = new List<int>();
        for (int i = 0; i < segs; i++)
        {
            float a = i * Mathf.PI * 2f / segs;
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            verts.Add(new Vector3(ca * rOuter, sa * rOuter, halfT * 0.65f));
            verts.Add(new Vector3(ca * rOuter, sa * rOuter, -halfT * 0.65f));
            verts.Add(new Vector3(ca * rInner, sa * rInner, halfT));
            verts.Add(new Vector3(ca * rInner, sa * rInner, -halfT));
        }
        for (int i = 0; i < segs; i++)
        {
            int n = (i + 1) % segs;
            int a0 = 2 + i * 4, b0 = 2 + n * 4;
            tris.Add(0); tris.Add(b0 + 2); tris.Add(a0 + 2);
            tris.Add(1); tris.Add(a0 + 3); tris.Add(b0 + 3);
            tris.Add(a0 + 2); tris.Add(b0 + 2); tris.Add(b0 + 0);
            tris.Add(a0 + 2); tris.Add(b0 + 0); tris.Add(a0 + 0);
            tris.Add(a0 + 0); tris.Add(b0 + 0); tris.Add(b0 + 1);
            tris.Add(a0 + 0); tris.Add(b0 + 1); tris.Add(a0 + 1);
            tris.Add(a0 + 1); tris.Add(b0 + 1); tris.Add(b0 + 3);
            tris.Add(a0 + 1); tris.Add(b0 + 3); tris.Add(a0 + 3);
        }
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return SaveOrReplaceAsset(mesh, assetPath);
    }

    private static Texture2D CreateUrbanGroundTexture(string path, int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, false);
        Color[] cols = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            float v = (float)y / size;
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size;
                float grid = ((u * 8f) % 1f < 0.03f || (v * 8f) % 1f < 0.03f) ? -0.06f : 0f;
                float n = Mathf.PerlinNoise(u * 22f, v * 22f) * 0.6f + Mathf.PerlinNoise(u * 55f + 4f, v * 55f + 9f) * 0.4f;
                float s = 0.78f + (n - 0.5f) * 0.18f + grid;
                cols[y * size + x] = new Color(0.76f * s, 0.70f * s, 0.61f * s);
            }
        }
        tex.SetPixels(cols);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp != null) { imp.wrapMode = TextureWrapMode.Repeat; imp.SaveAndReimport(); }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Texture2D CreateTargetReticleTexture(string path, int size)
    {
        // Crisp red tactical crosshair + top diamond target lock icon (matches concept art!)
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] cols = new Color[size * size];
        float c = (size - 1) * 0.5f;
        float rOuter = size * 0.34f;
        float rInner = size * 0.28f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - c;
                float dy = y - c;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float adx = Mathf.Abs(dx);
                float ady = Mathf.Abs(dy);

                bool ring = r <= rOuter && r >= rInner;
                bool crossH = ady < size * 0.028f && adx > size * 0.14f && adx < size * 0.46f;
                bool crossV = adx < size * 0.028f && ady > size * 0.14f && ady < size * 0.46f;
                bool centerDot = r < size * 0.065f;
                // Outer red diamond frame
                float diamond = (adx + ady) / (size * 0.46f);
                bool onDiamond = diamond > 0.88f && diamond < 1.0f;

                if (ring || crossH || crossV || onDiamond)
                    cols[y * size + x] = new Color(0.98f, 0.18f, 0.14f, 0.96f);
                else if (centerDot)
                    cols[y * size + x] = new Color(1.0f, 0.92f, 0.30f, 1.0f);
                else if (r < rInner)
                    cols[y * size + x] = new Color(0.95f, 0.15f, 0.12f, 0.16f);
                else
                    cols[y * size + x] = Color.clear;
            }
        }
        tex.SetPixels(cols);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp != null) { imp.alphaIsTransparency = true; imp.mipmapEnabled = false; imp.SaveAndReimport(); }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Sprite CreateSteeringWheelSprite(string path, int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] cols = new Color[size * size];
        float c = (size - 1) * 0.5f;
        float rOuter = size * 0.45f, rInner = size * 0.36f, rHub = size * 0.13f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - c, dy = y - c;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;

                bool onRim = r <= rOuter && r >= rInner;
                bool onHub = r <= rHub;
                bool onLeftSpoke = r < rInner && r > rHub * 0.7f && dx < 0f && Mathf.Abs(dy + dx * 0.15f) < size * 0.042f;
                bool onRightSpoke = r < rInner && r > rHub * 0.7f && dx > 0f && Mathf.Abs(dy - dx * 0.15f) < size * 0.042f;
                bool onBottomSpoke = r < rInner && r > rHub * 0.7f && dy < 0f && Mathf.Abs(dx) < size * 0.044f;

                if (onRim || onHub || onLeftSpoke || onRightSpoke || onBottomSpoke)
                {
                    bool topMarker = onRim && dy > 0f && Mathf.Abs(ang - 90f) < 9f;
                    cols[y * size + x] = topMarker ? new Color(1f, 0.80f, 0.22f, 1f) : new Color(0.92f, 0.95f, 0.90f, 0.95f);
                }
                else
                    cols[y * size + x] = Color.clear;
            }
        }
        tex.SetPixels(cols);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp != null)
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static Sprite CreateRoundedPanelSprite(string path, int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] cols = new Color[size * size];
        float rad = size * 0.22f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x, rad, size - 1 - rad);
                float cy = Mathf.Clamp(y, rad, size - 1 - rad);
                float dist = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                cols[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(rad - dist + 0.5f));
            }
        }
        tex.SetPixels(cols);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp != null)
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.spriteBorder = new Vector4(18, 18, 18, 18);
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static GameObject CreateFullRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        return go;
    }

    private static GameObject CreateCard(string name, Transform parent, Sprite sprite, Color color,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = pivot;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        Image img = go.AddComponent<Image>();
        img.sprite = sprite; img.type = Image.Type.Sliced; img.color = color;
        return go;
    }

    private static TMP_Text CreateRtlText(string name, Transform parent, TMP_FontAsset font, string text, float fontSize, Color color,
        Vector2 anchor, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        RTLTextMeshPro tmp = go.AddComponent<RTLTextMeshPro>();
        if (font != null) tmp.font = font;
        tmp.fontSize = fontSize; tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center; tmp.raycastTarget = false;
        tmp.text = text;
        return tmp;
    }

    private static Button CreateStyledButton(string name, Transform parent, Sprite sprite, TMP_FontAsset font,
        string label, float fontSize, Color bgColor, Color textColor,
        Vector2 anchor, Vector2 pos, Vector2 size)
    {
        GameObject go = CreateCard(name, parent, sprite, bgColor, anchor, anchor, new Vector2(0.5f, 0.5f), pos, size);
        Button btn = go.AddComponent<Button>();
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
        cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        btn.colors = cb;
        CreateRtlText("Label", go.transform, font, label, fontSize, textColor, new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(16f, 8f));
        return btn;
    }

    private static void EnsureDir(string path)
    {
        if (!Directory.Exists(path)) Directory.CreateDirectory(path);
    }

    private static T SaveOrReplaceAsset<T>(T asset, string path) where T : UnityEngine.Object
    {
        if (AssetDatabase.LoadAssetAtPath<T>(path) != null)
            AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(asset, path);
        return AssetDatabase.LoadAssetAtPath<T>(path);
    }
}
