using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MiniProject.Flashback.Editor
{
    /// <summary>
    /// Stages the isolated "Old King's Game Loop Flashback" filming scene at:
    ///   Assets/Scenes/Flashback_Staircase_Filming.unity
    /// without modifying InfiniteStairsScene.unity or any playable game scene.
    ///
    /// Menu: Tools > Flashback > Build Flashback Filming Scene
    /// Batch: -executeMethod MiniProject.Flashback.Editor.FlashbackStaircaseBuilder.BuildFlashbackSceneBatch
    /// </summary>
    public static class FlashbackStaircaseBuilder
    {
        private const string SourceScenePath = "Assets/Scenes/InfiniteStairsScene.unity";
        private const string FilmingScenePath = "Assets/Scenes/Flashback_Staircase_Filming.unity";
        private const string ModelsDir = "Assets/AnimationModels";
        private const string MaterialsDir = "Assets/AnimationModels/Materials";

        [MenuItem("Tools/Flashback/Build Flashback Filming Scene")]
        public static void BuildFlashbackSceneMenu()
        {
            BuildFlashbackScene(interactive: true);
        }

        public static void BuildFlashbackSceneBatch()
        {
            BuildFlashbackScene(interactive: false);
        }

        private static void BuildFlashbackScene(bool interactive)
        {
            // 1. Refresh AssetDatabase so newly exported FBX models and textures are imported
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 2. Ensure isolated filming scene exists (duplicate from InfiniteStairsScene if needed)
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(FilmingScenePath))
            {
                if (!AssetDatabase.CopyAsset(SourceScenePath, FilmingScenePath))
                {
                    Debug.LogError($"[FlashbackBuilder] Failed to duplicate {SourceScenePath} -> {FilmingScenePath}");
                    return;
                }
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }

            // 3. Open ONLY the duplicated filming scene (original game level remains untouched)
            Scene scene = EditorSceneManager.OpenScene(FilmingScenePath, OpenSceneMode.Single);

            // 4. Load exported rabbit FBX prefabs
            GameObject healthyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsDir}/Rabbit_Healthy.fbx");
            GameObject sickPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsDir}/Rabbit_Sick.fbx");
            GameObject fallenPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsDir}/Rabbit_Fallen.fbx");

            if (healthyPrefab == null || sickPrefab == null || fallenPrefab == null)
            {
                Debug.LogError("[FlashbackBuilder] Missing one or more FBX models in Assets/AnimationModels/ (Rabbit_Healthy.fbx, Rabbit_Sick.fbx, Rabbit_Fallen.fbx).");
                return;
            }

            // 5. Build / update clean URP Lit materials for Healthy & Sick rabbits
            EnsureFolder(MaterialsDir);
            Material matHealthy = CreateOrUpdateUrpMaterial(
                $"{MaterialsDir}/Mat_Rabbit_Healthy_URP.mat",
                $"{ModelsDir}/Textures/Rabbit_Healthy_BaseColor.png",
                new Color(0.98f, 0.96f, 0.91f, 1f),
                smoothness: 0.18f);

            Material matSick = CreateOrUpdateUrpMaterial(
                $"{MaterialsDir}/Mat_Rabbit_Sick_URP.mat",
                $"{ModelsDir}/Textures/Rabbit_Sick_BaseColor.png",
                new Color(0.45f, 0.42f, 0.39f, 1f),
                smoothness: 0.08f);

            // 6. Clean up previous staging root if re-running builder
            GameObject oldRoot = GameObject.Find("Flashback_Staging_Root");
            if (oldRoot != null)
                UnityEngine.Object.DestroyImmediate(oldRoot);

            GameObject stagingRoot = new GameObject("Flashback_Staging_Root");

            // 7. Unparent Main Camera cleanly BEFORE disabling gameplay/Player/HUD objects
            Camera mainCam = Camera.main;
            if (mainCam == null)
                mainCam = UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (mainCam != null)
            {
                mainCam.transform.SetParent(null, true);
                mainCam.gameObject.SetActive(true);
                mainCam.enabled = true;
            }

            DisableGameplayAndHud();

            // 8. Locate the main Penrose_Stair loop inside Infinity_Staircase
            Transform staircaseRoot = GameObject.Find("Infinity_Staircase")?.transform;
            Transform mainLoop = FindMainPenroseLoop(staircaseRoot);
            if (mainLoop == null)
            {
                Debug.LogError("[FlashbackBuilder] Could not find Penrose_Stair inside Infinity_Staircase.");
                return;
            }

            // Resolve the 4 corners of the Penrose loop in world space
            Transform tFloor0 = FindChildRecursive(mainLoop, "floor0");
            Transform tFloor1 = FindChildRecursive(mainLoop, "floor");
            Transform tFloor2 = FindChildRecursive(mainLoop, "floor2");
            Transform tFloor3 = FindChildRecursive(mainLoop, "floor3");

            Vector3 c0 = tFloor0 != null ? tFloor0.position : mainLoop.TransformPoint(new Vector3(0.056f, -2.362f, 1.202f));
            Vector3 c1 = tFloor1 != null ? tFloor1.position : mainLoop.TransformPoint(new Vector3(0.056f, -1.071f, -2.100f));
            Vector3 c2 = tFloor2 != null ? tFloor2.position : mainLoop.TransformPoint(new Vector3(3.354f, 0.210f, -2.120f));
            Vector3 c3 = tFloor3 != null ? tFloor3.position : mainLoop.TransformPoint(new Vector3(3.354f, 1.511f, 1.193f));
            // Top corner after flight 4 returns above c0 by one Penrose loop vertical pitch (~5.16m)
            Vector3 c4 = new Vector3(c0.x, c3.y + 1.29f, c0.z);

            Vector3 loopCenter = (c0 + c1 + c2 + c3) * 0.25f;

            // Collect all staircase colliders for exact surface snapping
            Collider[] stairColliders = staircaseRoot != null
                ? staircaseRoot.GetComponentsInChildren<Collider>(true)
                : Array.Empty<Collider>();

            // 9. Set somber cold blue-purple flashback lighting & fog
            SetupSomberAtmosphere(stagingRoot.transform, loopCenter, c1, c2);

            // 10. Stage Hero Sequence along the front flight (c1 -> c2)
            GameObject heroRoot = new GameObject("Hero_Sequence");
            heroRoot.transform.SetParent(stagingRoot.transform, false);

            Vector3 heroDir = (c2 - c1);
            heroDir.y = 0f;
            heroDir.Normalize();
            Quaternion heroFacing = Quaternion.LookRotation(heroDir, Vector3.up);

            // Baby (0.5x) at bottom of front flight
            Vector3 pBaby = SnapToStairSurface(Vector3.Lerp(c1, c2, 0.14f), stairColliders);
            GameObject heroBaby = SpawnRabbit("Hero_01_Baby_Rabbit", healthyPrefab, heroRoot.transform, pBaby, heroFacing, 0.5f, matHealthy);

            // Healthy adult (1.0x) in the middle of front flight
            Vector3 pHealthy = SnapToStairSurface(Vector3.Lerp(c1, c2, 0.46f), stairColliders);
            GameObject heroHealthy = SpawnRabbit("Hero_02_Healthy_Rabbit", healthyPrefab, heroRoot.transform, pHealthy, heroFacing, 1.0f, matHealthy);

            // Sick hunched adult (1.0x) near top of front flight
            Vector3 pSick = SnapToStairSurface(Vector3.Lerp(c1, c2, 0.78f), stairColliders);
            GameObject heroSick = SpawnRabbit("Hero_03_Sick_Rabbit", sickPrefab, heroRoot.transform, pSick, heroFacing, 1.0f, matSick);

            // Fallen rabbit (1.0x) collapsed at the corner landing (c2) with subtle glowing dissolution particles
            Vector3 pFallen = SnapToStairSurface(c2 + new Vector3(0.08f, 0f, 0.05f), stairColliders);
            Quaternion fallenFacing = Quaternion.LookRotation(heroDir, Vector3.up) * Quaternion.Euler(0f, 35f, 0f);
            GameObject heroFallen = SpawnRabbit("Hero_04_Fallen_Rabbit", fallenPrefab, heroRoot.transform, pFallen, fallenFacing, 1.0f, matSick);

            CreateDissolutionParticles(heroFallen.transform, pFallen + new Vector3(0f, 0.18f, 0f));

            // 11. Stage Loop Crowd (18+ additional Baby, Healthy, and Sick rabbits across ALL 4 flights!)
            GameObject crowdRoot = new GameObject("Loop_Crowd_Rabbits");
            crowdRoot.transform.SetParent(stagingRoot.transform, false);

            var flights = new (string name, Vector3 start, Vector3 end, int count)[]
            {
                ("Flight1_West",  c0, c1, 5),
                ("Flight2_Front", c1, c2, 4), // extra crowd companions on front flight edges
                ("Flight3_East",  c2, c3, 5),
                ("Flight4_Back",  c3, c4, 5),
            };

            int crowdIndex = 1;
            for (int f = 0; f < flights.Length; f++)
            {
                var fl = flights[f];
                Vector3 dir = fl.end - fl.start;
                dir.y = 0f;
                dir.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
                Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);

                for (int i = 0; i < fl.count; i++)
                {
                    // Avoid overlapping hero rabbits on Flight2_Front
                    float t = fl.name == "Flight2_Front"
                        ? (i == 0 ? 0.05f : i == 1 ? 0.30f : i == 2 ? 0.62f : 0.90f)
                        : Mathf.Lerp(0.12f, 0.88f, (float)i / Mathf.Max(1, fl.count - 1));

                    // Alternate lateral lanes so the crowd reads as an organic endless procession
                    float laneSign = (fl.name == "Flight2_Front")
                        ? ((i % 2 == 0) ? -1f : 1f) * 0.42f
                        : (((i + f) % 3) - 1) * 0.28f;

                    Vector3 rawPos = Vector3.Lerp(fl.start, fl.end, t) + right * laneSign;
                    Vector3 snappedPos = SnapToStairSurface(rawPos, stairColliders);

                    // Cycle Baby (0.5x) -> Healthy Adult (1.0x) -> Sick Adult (1.0x) along the climb
                    int stage = (i + f) % 3;
                    GameObject prefab;
                    Material mat;
                    float scale;
                    string tag;

                    if (stage == 0)
                    {
                        prefab = healthyPrefab;
                        mat = matHealthy;
                        scale = 0.5f;
                        tag = "Baby";
                    }
                    else if (stage == 1)
                    {
                        prefab = healthyPrefab;
                        mat = matHealthy;
                        scale = 1.0f;
                        tag = "Healthy";
                    }
                    else
                    {
                        prefab = sickPrefab;
                        mat = matSick;
                        scale = 1.0f;
                        tag = "Sick";
                    }

                    // Slight natural yaw variation (-8..+8 deg)
                    float yawJitter = ((crowdIndex * 37) % 17) - 8f;
                    Quaternion r = rot * Quaternion.Euler(0f, yawJitter, 0f);

                    SpawnRabbit($"Crowd_{crowdIndex:00}_{fl.name}_{tag}", prefab, crowdRoot.transform, snappedPos, r, scale, mat);
                    crowdIndex++;
                }
            }

            // 12. Set up Camera Choreography (VCam_CloseTrack + VCam_LoopOverview + FlashbackCameraDirector)
            SetupCameraChoreography(stagingRoot.transform, mainCam, pBaby, pFallen, loopCenter, heroDir);

            // 13. Save the isolated filming scene
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, FilmingScenePath);
            AssetDatabase.SaveAssets();

            Debug.Log($"[FlashbackBuilder] Successfully staged {FilmingScenePath}! Hero rabbits: 4, Crowd rabbits: {crowdIndex - 1}, Main loop: {mainLoop.name}");

            if (interactive)
            {
                EditorUtility.DisplayDialog(
                    "Flashback Filming Scene Ready",
                    $"Staged {FilmingScenePath}\n\n" +
                    $"- Hero Sequence: 4 rabbits (Baby -> Healthy -> Sick -> Fallen + Particles)\n" +
                    $"- Loop Crowd: {crowdIndex - 1} rabbits across all 4 flights\n" +
                    $"- Cameras: VCam_CloseTrack (8s) -> VCam_LoopOverview (4s pull-out)\n\n" +
                    $"Press Play to film the sequence!",
                    "OK");
            }
        }

        private static void DisableGameplayAndHud()
        {
            string[] disableNames =
            {
                "Player",
                "Game_Flow_Manager",
                "Penrose_Footprint_Manager",
                "Penrose_Central_Void",
                "Arrival_Effect"
            };

            foreach (string nm in disableNames)
            {
                GameObject obj = GameObject.Find(nm);
                if (obj != null)
                    obj.SetActive(false);
            }

            // Disable any canvases in the scene
            Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (Canvas c in canvases)
            {
                if (c != null)
                    c.gameObject.SetActive(false);
            }

            // Disable any PenroseStairTeleporter components so nothing teleports during filming
            MonoBehaviour[] allBehaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (MonoBehaviour mb in allBehaviours)
            {
                if (mb == null) continue;
                string typeName = mb.GetType().Name;
                if (typeName == "PenroseStairTeleporter" || typeName == "PlayerController" || typeName == "GameFlowManager" || typeName == "PenroseFootprintPuzzle")
                    mb.enabled = false;
            }
        }

        private static void SetupSomberAtmosphere(Transform root, Vector3 loopCenter, Vector3 heroStart, Vector3 heroEnd)
        {
            // Cold, dark blue-purple flashback fog & ambient
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.055f, 0.075f, 0.165f, 1f);
            RenderSettings.fogDensity = 0.032f;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.14f, 0.19f, 0.36f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.07f, 0.09f, 0.18f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.03f, 0.035f, 0.07f, 1f);

            // Cool down Directional Light into somber moonlight blue
            Light[] lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (Light l in lights)
            {
                if (l == null) continue;
                if (l.type == LightType.Directional)
                {
                    l.color = new Color(0.52f, 0.65f, 0.98f, 1f);
                    l.intensity = 0.65f;
                    l.transform.rotation = Quaternion.Euler(46f, -35f, 0f);
                }
                else if (l.name.Contains("TorchFlameLight"))
                {
                    // Shift warm dungeon torches into haunting cool pale blue-violet flashback embers
                    l.color = new Color(0.35f, 0.48f, 0.92f, 1f);
                    l.intensity = Mathf.Min(l.intensity, 1.4f);
                }
            }

            // Add dedicated flashback key light & ghostly rim light focused on the hero staircase flight
            GameObject lightsFolder = new GameObject("Flashback_Lights");
            lightsFolder.transform.SetParent(root, false);

            GameObject heroKeyObj = new GameObject("Flashback_HeroKeyLight");
            heroKeyObj.transform.SetParent(lightsFolder.transform, false);
            heroKeyObj.transform.position = (heroStart + heroEnd) * 0.5f + new Vector3(-0.6f, 3.2f, -2.6f);
            heroKeyObj.transform.LookAt((heroStart + heroEnd) * 0.5f + Vector3.up * 0.3f);
            Light heroKey = heroKeyObj.AddComponent<Light>();
            heroKey.type = LightType.Spot;
            heroKey.color = new Color(0.68f, 0.80f, 1.0f, 1f);
            heroKey.intensity = 18f;
            heroKey.range = 14f;
            heroKey.spotAngle = 68f;
            heroKey.shadows = LightShadows.Soft;

            GameObject overviewFillObj = new GameObject("Flashback_OverviewMoonLight");
            overviewFillObj.transform.SetParent(lightsFolder.transform, false);
            overviewFillObj.transform.position = loopCenter + new Vector3(0f, 8.5f, 0f);
            Light overFill = overviewFillObj.AddComponent<Light>();
            overFill.type = LightType.Point;
            overFill.color = new Color(0.42f, 0.52f, 0.88f, 1f);
            overFill.intensity = 22f;
            overFill.range = 18f;
            overFill.shadows = LightShadows.None;
        }

        private static void CreateDissolutionParticles(Transform parent, Vector3 worldPos)
        {
            GameObject psObj = new GameObject("Fallen_Dissolve_Particles");
            psObj.transform.SetParent(parent, true);
            psObj.transform.position = worldPos;

            ParticleSystem ps = psObj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.32f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.085f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.55f, 0.85f, 1.0f, 0.85f),
                new Color(0.72f, 0.58f, 1.0f, 0.75f));
            main.gravityModifier = -0.06f; // gently float upward as if dissolving into memory dust
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;

            var emission = ps.emission;
            emission.rateOverTime = 24f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.28f;

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.65f, 0.90f, 1.0f), 0f),
                    new GradientColorKey(new Color(0.75f, 0.62f, 1.0f), 0.6f),
                    new GradientColorKey(new Color(0.45f, 0.55f, 0.95f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.85f, 0.2f),
                    new GradientAlphaKey(0.55f, 0.7f),
                    new GradientAlphaKey(0f, 1f)
                });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.4f, 1f, 0f));

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.18f;
            noise.frequency = 0.6f;

            // URP-compatible additive glowing particle material
            Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                          ?? Shader.Find("Particles/Standard Unlit")
                          ?? Shader.Find("Sprites/Default");
            if (pShader != null)
            {
                string pMatPath = $"{MaterialsDir}/Mat_Fallen_Dissolve_Particle.mat";
                Material pMat = AssetDatabase.LoadAssetAtPath<Material>(pMatPath);
                if (pMat == null)
                {
                    pMat = new Material(pShader);
                    AssetDatabase.CreateAsset(pMat, pMatPath);
                }
                else
                {
                    pMat.shader = pShader;
                }
                pMat.SetColor("_BaseColor", new Color(0.72f, 0.88f, 1.0f, 1f));
                pMat.SetFloat("_Surface", 1f); // Transparent
                pMat.SetFloat("_Blend", 2f);   // Additive
                EditorUtility.SetDirty(pMat);

                var renderer = psObj.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = pMat;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
            }

            // Subtle pale cyan-lavender soul glow point light over the fallen rabbit
            GameObject glowObj = new GameObject("Fallen_SoulGlow_Light");
            glowObj.transform.SetParent(psObj.transform, false);
            glowObj.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            Light glow = glowObj.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(0.58f, 0.78f, 1.0f, 1f);
            glow.intensity = 2.8f;
            glow.range = 3.2f;
            glow.shadows = LightShadows.None;
        }

        private static void SetupCameraChoreography(
            Transform root,
            Camera mainCam,
            Vector3 heroStartPos,
            Vector3 heroEndPos,
            Vector3 loopCenter,
            Vector3 heroDir)
        {
            GameObject camRig = new GameObject("Flashback_Camera_Rig");
            camRig.transform.SetParent(root, false);

            // Side vector pointing outward from the front flight toward the viewer (-Z side for +X flight)
            Vector3 outward = Vector3.Cross(heroDir, Vector3.up).normalized;
            // Ensure outward points away from loopCenter
            Vector3 midHero = (heroStartPos + heroEndPos) * 0.5f;
            if (Vector3.Dot(outward, midHero - loopCenter) < 0f)
                outward = -outward;

            // Close tracking start & end waypoints gliding up alongside the hero rabbits
            GameObject trackStart = new GameObject("CloseTrack_Start");
            trackStart.transform.SetParent(camRig.transform, false);
            trackStart.transform.position = heroStartPos + outward * 1.95f - heroDir * 0.75f + Vector3.up * 0.95f;

            GameObject trackEnd = new GameObject("CloseTrack_End");
            trackEnd.transform.SetParent(camRig.transform, false);
            trackEnd.transform.position = heroEndPos + outward * 1.85f + heroDir * 0.25f + Vector3.up * 1.15f;

            GameObject lookStart = new GameObject("LookAt_Start");
            lookStart.transform.SetParent(camRig.transform, false);
            lookStart.transform.position = heroStartPos + Vector3.up * 0.22f;

            GameObject lookEnd = new GameObject("LookAt_End");
            lookEnd.transform.SetParent(camRig.transform, false);
            lookEnd.transform.position = heroEndPos + Vector3.up * 0.22f;

            // VCam_CloseTrack
            GameObject vcamClose = new GameObject("VCam_CloseTrack");
            vcamClose.transform.SetParent(camRig.transform, false);
            vcamClose.transform.position = trackStart.transform.position;
            vcamClose.transform.LookAt(lookStart.transform.position);

            // VCam_LoopOverview (high angled top-down reveal of the entire 4-flight Penrose staircase loop)
            GameObject vcamOverview = new GameObject("VCam_LoopOverview");
            vcamOverview.transform.SetParent(camRig.transform, false);
            Vector3 overviewPos = loopCenter + outward * 4.4f - heroDir * 2.2f + Vector3.up * 7.2f;
            vcamOverview.transform.position = overviewPos;
            vcamOverview.transform.LookAt(loopCenter + Vector3.up * 0.4f);

            // Attach Cinemachine components automatically if Cinemachine package is installed
            TryAttachCinemachine(mainCam, vcamClose, vcamOverview);

            // Set Main Camera initial framing to match VCam_CloseTrack
            if (mainCam != null)
            {
                mainCam.transform.SetPositionAndRotation(vcamClose.transform.position, vcamClose.transform.rotation);
                mainCam.fieldOfView = 42f;
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = new Color(0.04f, 0.055f, 0.13f, 1f);
            }

            // Attach runtime FlashbackCameraDirector (8s track + 4s pull-out reveal)
            FlashbackCameraDirector director = camRig.AddComponent<FlashbackCameraDirector>();
            director.mainCamera = mainCam;
            director.vCamCloseTrack = vcamClose.transform;
            director.vCamLoopOverview = vcamOverview.transform;
            director.trackStartPoint = trackStart.transform;
            director.trackEndPoint = trackEnd.transform;
            director.lookAtStartPoint = lookStart.transform;
            director.lookAtEndPoint = lookEnd.transform;
            director.trackDuration = 8.0f;
            director.pullOutDuration = 4.0f;
            director.closeTrackFov = 42f;
            director.overviewFov = 50f;
        }

        private static void TryAttachCinemachine(Camera mainCam, GameObject vcamClose, GameObject vcamOverview)
        {
            Type brainType = FindType("Unity.Cinemachine.CinemachineBrain") ?? FindType("Cinemachine.CinemachineBrain");
            Type vcamType = FindType("Unity.Cinemachine.CinemachineCamera") ?? FindType("Cinemachine.CinemachineVirtualCamera");
            if (brainType == null || vcamType == null)
                return;

            if (mainCam != null && mainCam.GetComponent(brainType) == null)
            {
                Component brain = mainCam.gameObject.AddComponent(brainType);
                // Set default blend duration to 4.0s to match the pull-out reveal timing
                FieldInfo blendField = brainType.GetField("DefaultBlend", BindingFlags.Public | BindingFlags.Instance)
                                    ?? brainType.GetField("m_DefaultBlend", BindingFlags.Public | BindingFlags.Instance);
                if (blendField != null)
                {
                    object blend = blendField.GetValue(brain);
                    if (blend != null)
                    {
                        FieldInfo timeField = blend.GetType().GetField("Time", BindingFlags.Public | BindingFlags.Instance)
                                           ?? blend.GetType().GetField("m_Time", BindingFlags.Public | BindingFlags.Instance);
                        if (timeField != null) timeField.SetValue(blend, 4.0f);
                        blendField.SetValue(brain, blend);
                    }
                }
            }

            vcamClose.AddComponent(vcamType);
            vcamOverview.AddComponent(vcamType);
        }

        private static GameObject SpawnRabbit(
            string name,
            GameObject prefab,
            Transform parent,
            Vector3 worldPos,
            Quaternion worldRot,
            float uniformScale,
            Material urpMat)
        {
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.name = name;
            inst.transform.position = worldPos;
            inst.transform.rotation = worldRot;
            inst.transform.localScale = Vector3.one * uniformScale;

            if (urpMat != null)
            {
                Renderer[] renderers = inst.GetComponentsInChildren<Renderer>(true);
                foreach (Renderer r in renderers)
                {
                    Material[] mats = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++)
                        mats[i] = urpMat;
                    r.sharedMaterials = mats;
                }
            }

            return inst;
        }

        private static Vector3 SnapToStairSurface(Vector3 approxPos, Collider[] stairColliders)
        {
            Ray ray = new Ray(approxPos + Vector3.up * 2.2f, Vector3.down);
            float bestY = float.NegativeInfinity;
            bool hitAny = false;

            foreach (Collider col in stairColliders)
            {
                if (col == null || !col.enabled || col.isTrigger) continue;
                if (col.Raycast(ray, out RaycastHit hit, 5.0f))
                {
                    if (hit.point.y > bestY && hit.point.y <= approxPos.y + 1.5f)
                    {
                        bestY = hit.point.y;
                        hitAny = true;
                    }
                }
            }

            if (hitAny)
                return new Vector3(approxPos.x, bestY + 0.005f, approxPos.z);

            return approxPos;
        }

        private static Transform FindMainPenroseLoop(Transform staircaseRoot)
        {
            if (staircaseRoot == null) return null;

            // Prefer the middle Penrose_Stair (exact match "Penrose_Stair") over base/top
            Transform fallback = null;
            for (int i = 0; i < staircaseRoot.childCount; i++)
            {
                Transform ch = staircaseRoot.GetChild(i);
                if (ch.name == "Penrose_Stair")
                    return ch;
                if (ch.name.Contains("Penrose_Stair") && fallback == null)
                    fallback = ch;
            }
            return fallback != null ? fallback : staircaseRoot;
        }

        private static Transform FindChildRecursive(Transform parent, string exactName)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform ch = parent.GetChild(i);
                if (ch.name == exactName) return ch;
                Transform nested = FindChildRecursive(ch, exactName);
                if (nested != null) return nested;
            }
            return null;
        }

        private static Material CreateOrUpdateUrpMaterial(string matPath, string texPath, Color fallbackTint, float smoothness)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (urpLit != null)
            {
                mat.shader = urpLit;
            }

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex != null)
            {
                mat.SetTexture("_BaseMap", tex);
                mat.SetColor("_BaseColor", Color.white);
            }
            else
            {
                mat.SetColor("_BaseColor", fallbackTint);
            }

            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            string[] parts = assetFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        private static Type FindType(string fullName)
        {
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type found = asm.GetType(fullName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
