using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MiniProject.Cutscene.Editor
{
    /// <summary>
    /// Builds the polished isolated "Old King's Ending Cutscene" scene at:
    ///   Assets/Scenes/Ending_OldKing_Cutscene.unity
    /// Menu: Tools > Cutscene > Build Old King Ending Cutscene
    /// </summary>
    public static class EndingCutsceneBuilder
    {
        private const string CutsceneScenePath = "Assets/Scenes/Ending_OldKing_Cutscene.unity";
        private const string ModelsDir = "Assets/CutsceneAssets/Models";
        private const string AnimModelsDir = "Assets/AnimationModels";
        private const string TexDir = "Assets/CutsceneAssets/Textures";
        private const string ThumbDir = "Assets/CutsceneAssets/Thumbnails";
        private const string MatDir = "Assets/CutsceneAssets/Materials";
        private const string UiDir = "Assets/CutsceneAssets/UI";
        private const string AnimCtrlDir = "Assets/CutsceneAssets/Animators";

        [MenuItem("Tools/Cutscene/Build Old King Ending Cutscene")]
        public static void BuildCutsceneScene()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            EnsureFolder(MatDir);
            EnsureFolder(UiDir);
            EnsureFolder(AnimCtrlDir);

            // 1. Configure Fur Normal Map import settings so URP Lit renders rich 3D fur texture!
            Texture2D furNormal = ImportAsNormalMap($"{TexDir}/Fur_NormalMap.png");

            // 2. Configure FBX animation clip looping & generate Animator Controllers (WITH Generic Avatar!)
            RuntimeAnimatorController ctrlRun = SetupLoopingController($"{ModelsDir}/Rabbit_Run.fbx", $"{AnimCtrlDir}/Ctrl_Rabbit_Run.controller", 1.15f);
            RuntimeAnimatorController ctrlSickRun = SetupLoopingController($"{ModelsDir}/Rabbit_Sick_Run.fbx", $"{AnimCtrlDir}/Ctrl_Rabbit_Sick_Run.controller", 0.72f);
            RuntimeAnimatorController ctrlFastRun = SetupLoopingController($"{ModelsDir}/Rabbit_Run.fbx", $"{AnimCtrlDir}/Ctrl_Rabbit_FastRun.controller", 1.75f);
            RuntimeAnimatorController ctrlLifelessWalk = SetupLoopingController($"{ModelsDir}/Rabbit_Lifeless_Walk.fbx", $"{AnimCtrlDir}/Ctrl_Rabbit_Lifeless_Walk.controller", 0.85f);
            RuntimeAnimatorController ctrlLifelessLying = SetupLoopingController($"{ModelsDir}/Rabbit_Lifeless_LyingTwitch.fbx", $"{AnimCtrlDir}/Ctrl_Rabbit_Lifeless_Lying.controller", 1.05f);
            RuntimeAnimatorController ctrlWallBang = SetupLoopingController($"{ModelsDir}/Rabbit_WallBang.fbx", $"{AnimCtrlDir}/Ctrl_Rabbit_WallBang.controller", 1.05f);
            RuntimeAnimatorController ctrlMadBite = SetupLoopingController($"{ModelsDir}/Rabbit_Mad_Bite.fbx", $"{AnimCtrlDir}/Ctrl_Rabbit_MadBite.controller", 1.12f);
            RuntimeAnimatorController ctrlMadRun = SetupLoopingController($"{ModelsDir}/Rabbit_Mad_Run.fbx", $"{AnimCtrlDir}/Ctrl_Rabbit_MadRun.controller", 1.85f);

            // 3. Generate crisp procedural UI sprites, pinpoint star texture, smooth bubbles & clean composite diagram
            Sprite sprCircleMask = GenerateCircleMaskSprite($"{UiDir}/CircleMask.png", 256);
            Sprite sprCircleRing = GenerateCircleRingSprite($"{UiDir}/CircleRing.png", 256);
            Sprite sprCurvedArrow = GenerateCurvedArrowSprite($"{UiDir}/CurvedArrow.png", 256);
            Sprite sprExclamation = GenerateExclamationSprite($"{UiDir}/ExclamationBadge.png", 256);
            Texture2D texPinpointStar = GeneratePinpointStarTexture($"{UiDir}/PinpointStar.png", 128);
            Texture2D texThoughtCloud = GenerateSmoothThoughtBubbleTexture($"{UiDir}/ThoughtBubble_SmoothCloud.png", 512);
            Texture2D texSpeechBubble = GenerateRefinedSpeechBubbleTexture($"{UiDir}/SpeechBubble_Rounded.png", 512);
            Texture2D texCycleComposite = GenerateCycleDiagramComposite($"{UiDir}/Cycle_Diagram_Composite.png");

            // 4. Build URP Lit materials WITH fur textures + fur normal map!
            // Old King: Rich weathered slate-taupe fur coat so texture is unmistakably visible against his snowy-white beard!
            Material matKingFur = CreateUrpLitMat($"{MatDir}/Mat_OldKing_Fur.mat", $"{TexDir}/OldKing_BaseColor.png", furNormal, Color.white, 0.10f, 0f, 0.65f);
            Material matKingCrown = CreateUrpLitMat($"{MatDir}/Mat_OldKing_Crown.mat", null, null, new Color(0.92f, 0.70f, 0.20f), 0.78f, 0.94f, 0f);
            Material matKingBeard = CreateUrpLitMat($"{MatDir}/Mat_OldKing_Beard.mat", null, furNormal, new Color(0.94f, 0.94f, 0.96f), 0.12f, 0f, 0.35f);

            // Cohesive Life-Cycle Rabbit Fur: Healthy warm light taupe-grey -> Sick duller desaturated taupe-grey (same rabbit!)
            Material matLifeCycleHealthy = CreateUrpLitMat($"{MatDir}/Mat_Rabbit_LifeCycle_Healthy.mat", $"{TexDir}/Rabbit_LifeCycle_Healthy_BaseColor.png", furNormal, Color.white, 0.14f, 0f, 0.50f);
            Material matSick = CreateUrpLitMat($"{MatDir}/Mat_Rabbit_Sick.mat", $"{TexDir}/Rabbit_Sick_BaseColor.png", furNormal, Color.white, 0.08f, 0f, 0.50f);

            Material matHealthy = CreateUrpLitMat($"{MatDir}/Mat_Rabbit_Healthy.mat", $"{TexDir}/Rabbit_Healthy_BaseColor.png", furNormal, Color.white, 0.16f, 0f, 0.45f);
            Material matBrown = CreateUrpLitMat($"{MatDir}/Mat_Rabbit_Brown.mat", $"{TexDir}/Rabbit_Brown_BaseColor.png", furNormal, Color.white, 0.14f, 0f, 0.45f);
            Material matTan = CreateUrpLitMat($"{MatDir}/Mat_Rabbit_Tan.mat", $"{TexDir}/Rabbit_Tan_BaseColor.png", furNormal, Color.white, 0.15f, 0f, 0.45f);
            Material matGrey = CreateUrpLitMat($"{MatDir}/Mat_Rabbit_Grey.mat", $"{TexDir}/Rabbit_Grey_BaseColor.png", furNormal, Color.white, 0.15f, 0f, 0.45f);
            Material matDark = CreateUrpLitMat($"{MatDir}/Mat_Rabbit_Dark.mat", $"{TexDir}/Rabbit_Dark_BaseColor.png", furNormal, Color.white, 0.12f, 0f, 0.45f);
            Material matCinnamon = CreateUrpLitMat($"{MatDir}/Mat_Rabbit_Cinnamon.mat", $"{TexDir}/Rabbit_Cinnamon_BaseColor.png", furNormal, Color.white, 0.14f, 0f, 0.45f);

            Material matLifeless = CreateUrpLitMat($"{MatDir}/Mat_Rabbit_Lifeless.mat", $"{TexDir}/Rabbit_Lifeless_BaseColor.png", furNormal, Color.white, 0.05f, 0f, 0.45f);

            // Rabid Red-Eyed Rabbit multi-part materials (subtle controlled crimson eye glow — NOT glaring bright from afar!)
            Material matMadFur = CreateUrpLitMat($"{MatDir}/Mat_Rabbit_Mad_Fur.mat", $"{TexDir}/Rabbit_Mad_Fur_BaseColor.png", furNormal, Color.white, 0.10f, 0f, 0.55f);
            Material matMadRedEye = CreateUrpLitEmissiveTexMat($"{MatDir}/Mat_Rabbit_Mad_RedEyeGlow.mat", $"{TexDir}/Mad_RedEye_BaseColor.png", new Color(0.95f, 0.12f, 0.10f), 0.72f);
            Material matMadMouth = CreateUrpLitMat($"{MatDir}/Mat_Rabbit_Mad_MouthInner.mat", null, null, new Color(0.28f, 0.02f, 0.03f), 0.55f, 0f, 0f);
            Material matMadTeeth = CreateUrpLitMat($"{MatDir}/Mat_Rabbit_Mad_Teeth.mat", null, null, new Color(0.95f, 0.92f, 0.85f), 0.62f, 0f, 0f);
            Material matMadBrow = CreateUrpLitMat($"{MatDir}/Mat_Rabbit_Mad_Brow.mat", null, null, new Color(0.15f, 0.13f, 0.13f), 0.10f, 0f, 0f);

            Material matDreamFloor = CreateUrpLitMat($"{MatDir}/Mat_Dream_Floor.mat", null, null, new Color(0.06f, 0.065f, 0.15f), 0.68f, 0.22f, 0f);
            Material matDreamRail = CreateUrpEmissiveMat($"{MatDir}/Mat_Dream_GlowRing.mat", new Color(0.42f, 0.68f, 0.96f), new Color(0.40f, 0.72f, 1.35f));
            Material matThoughtSphere = CreateUrpTransparentMat($"{MatDir}/Mat_Thought_Bubble.mat", new Color(0.88f, 0.93f, 1.0f, 0.90f));
            Material matThoughtCloud = CreateUrpUnlitTexMat($"{MatDir}/Mat_Thought_SmoothCloud.mat", texThoughtCloud, transparent: true);
            Material matSpeechFrame = CreateUrpUnlitTexMat($"{MatDir}/Mat_Speech_RoundedFrame.mat", texSpeechBubble, transparent: true);
            Material matBubbleDiagram = CreateUrpUnlitTexMat($"{MatDir}/Mat_Bubble_CycleDiagram.mat", texCycleComposite, transparent: true);

            Material matStoneFloor = CreateUrpLitMat($"{MatDir}/Mat_Courtyard_Floor.mat", null, null, new Color(0.28f, 0.27f, 0.29f), 0.20f, 0f, 0f);
            Material matStoneWall = CreateUrpLitMat($"{MatDir}/Mat_Courtyard_Wall.mat", null, null, new Color(0.20f, 0.20f, 0.23f), 0.14f, 0f, 0f);
            Material matDais = CreateUrpLitMat($"{MatDir}/Mat_Royal_Dais.mat", null, null, new Color(0.34f, 0.31f, 0.37f), 0.28f, 0.08f, 0f);
            Material matStarParticle = CreateUrpParticleMat($"{MatDir}/Mat_Starfield_Particle.mat", texPinpointStar, new Color(0.82f, 0.90f, 1.0f, 1f), additive: true);
            Material matFineDustGlow = CreateUrpParticleMat($"{MatDir}/Mat_Fine_MorphDust.mat", texPinpointStar, new Color(0.76f, 0.92f, 1.0f, 0.95f), additive: true);
            Material matWallDust = CreateUrpParticleMat($"{MatDir}/Mat_Wall_Dust.mat", texPinpointStar, new Color(0.68f, 0.67f, 0.65f, 0.75f), additive: false);
            Material matExclamation = CreateUrpUnlitTexMat($"{MatDir}/Mat_ExclamationBadge.mat", sprExclamation.texture, transparent: true);

            // 5. Load prefabs
            GameObject prefOldKing = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsDir}/OldKing_Rabbit.fbx");
            GameObject prefRun = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsDir}/Rabbit_Run.fbx");
            GameObject prefSickRun = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsDir}/Rabbit_Sick_Run.fbx");
            GameObject prefLifelessWalk = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsDir}/Rabbit_Lifeless_Walk.fbx");
            GameObject prefLifelessLying = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsDir}/Rabbit_Lifeless_LyingTwitch.fbx");
            GameObject prefWallBang = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsDir}/Rabbit_WallBang.fbx");
            GameObject prefMadBite = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsDir}/Rabbit_Mad_Bite.fbx");
            GameObject prefMadRun = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsDir}/Rabbit_Mad_Run.fbx");
            GameObject prefHealthy = AssetDatabase.LoadAssetAtPath<GameObject>($"{AnimModelsDir}/Rabbit_Healthy.fbx");
            GameObject prefFallen = AssetDatabase.LoadAssetAtPath<GameObject>($"{AnimModelsDir}/Rabbit_Fallen.fbx");

            if (prefOldKing == null || prefRun == null || prefSickRun == null || prefLifelessWalk == null || prefLifelessLying == null ||
                prefWallBang == null || prefMadBite == null || prefMadRun == null || prefHealthy == null || prefFallen == null)
            {
                Debug.LogError("[EndingCutsceneBuilder] Missing required FBX models in Assets/CutsceneAssets/Models or Assets/AnimationModels.");
                return;
            }

            // 6. Create brand-new isolated scene with deep midnight dream skybox
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                Material skyMat = LoadOrCreateMat($"{MatDir}/Mat_Dream_Skybox.mat", skyShader);
                skyMat.SetColor("_SkyTint", new Color(0.03f, 0.035f, 0.11f, 1f));
                skyMat.SetColor("_GroundColor", new Color(0.015f, 0.015f, 0.045f, 1f));
                skyMat.SetFloat("_AtmosphereThickness", 0.22f);
                skyMat.SetFloat("_Exposure", 0.40f);
                skyMat.SetFloat("_SunSize", 0f);
                EditorUtility.SetDirty(skyMat);
                RenderSettings.skybox = skyMat;
            }

            // Main Camera
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            Camera mainCam = camObj.AddComponent<Camera>();
            mainCam.clearFlags = CameraClearFlags.Skybox;
            mainCam.backgroundColor = new Color(0.03f, 0.035f, 0.11f, 1f);
            mainCam.nearClipPlane = 0.08f;
            mainCam.farClipPlane = 200f;
            mainCam.fieldOfView = 45f;
            camObj.AddComponent<AudioListener>();
            Type urpCamDataType = FindType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData");
            if (urpCamDataType != null) camObj.AddComponent(urpCamDataType);

            // Directional Light
            GameObject sunObj = new GameObject("Directional Light");
            Light sun = sunObj.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(0.62f, 0.70f, 0.96f);
            sun.intensity = 0.75f;
            sun.shadows = LightShadows.Soft;
            sunObj.transform.rotation = Quaternion.Euler(46f, -32f, 0f);

            // Master Director
            GameObject directorObj = new GameObject("Ending_Cutscene_Director");
            EndingCutsceneDirector dir = directorObj.AddComponent<EndingCutsceneDirector>();
            dir.mainCamera = mainCam;
            dir.directionalLight = sun;

            // =================================================================
            // SET A (0, 0, 0): DREAM SUBSPACE WITH STARFIELD PARTICLES (NO CUBES/SPHERES!) + SMOOTH THOUGHT BUBBLE
            // =================================================================
            GameObject setA = new GameObject("SetA_DreamSubspace");
            Vector3 originA = Vector3.zero;

            CreatePrimitive("Dream_Platform", PrimitiveType.Cylinder, setA.transform,
                originA + new Vector3(0f, -0.1f, 0f), Quaternion.identity, new Vector3(9.5f, 0.1f, 9.5f), matDreamFloor);

            // Rich deep-space twinkling starfield particles in the background (replaces cubes & spheres!)
            ParticleSystem psStars = CreateDreamStarfieldParticles("Dream_Starfield_Bg", setA.transform, originA + new Vector3(0f, 2.8f, 7.5f), new Vector3(18f, 9f, 7f), 600, 0.045f, 0.14f, matStarParticle);
            ParticleSystem psDust = CreateDreamStarfieldParticles("Dream_FineStardust_Mid", setA.transform, originA + new Vector3(0f, 1.6f, 1.8f), new Vector3(9f, 4.5f, 6f), 200, 0.016f, 0.045f, matFineDustGlow);
            psStars.Simulate(8f, true, true);
            psDust.Simulate(8f, true, true);

            // Old King Rabbit with rich silver-pewter fur texture + fur normal map
            GameObject kingDream = SpawnOldKing("OldKing_Dream", prefOldKing, setA.transform,
                originA, Quaternion.Euler(0f, 180f, 0f), 1.05f, matKingFur, matKingCrown, matKingBeard);
            kingDream.AddComponent<CutsceneRabbitActor>().mode = RabbitBehaviorMode.IdleBreathing;
            dir.oldKingDream = kingDream.transform;

            AddSpotLight("Dream_King_SpotLight", setA.transform, originA + new Vector3(-1.3f, 2.6f, -2.2f), originA + Vector3.up * 0.42f,
                new Color(0.90f, 0.92f, 1.0f), 2.6f, 12f, 52f);

            // Thought Bubble Trail (3 subtle small spheres strictly OUTSIDE & BEHIND the cloud bubble so they NEVER cover the content!)
            GameObject bubbleGroup = new GameObject("OldKing_ThoughtBubble_Group");
            bubbleGroup.transform.SetParent(setA.transform, false);
            Transform[] trailSpheres = new Transform[3];
            Vector3[] trailPos =
            {
                new Vector3(0.15f, 0.64f, 0.18f),
                new Vector3(0.22f, 0.76f, 0.19f),
                new Vector3(0.30f, 0.90f, 0.20f)
            };
            for (int i = 0; i < 3; i++)
            {
                GameObject sp = CreatePrimitive($"Thought_Trail_{i + 1}", PrimitiveType.Sphere, bubbleGroup.transform,
                    originA + trailPos[i], Quaternion.identity, Vector3.one * (0.045f + i * 0.023f), matThoughtSphere);
                trailSpheres[i] = sp.transform;
            }
            dir.thoughtTrailSpheres = trailSpheres;

            // Smooth Gentle-Curved Thought Bubble (positioned cleanly up-right of trail spheres; diagram centered dead-on root!)
            GameObject thoughtRoot = new GameObject("Thought_Bubble_Main");
            thoughtRoot.transform.SetParent(bubbleGroup.transform, false);
            thoughtRoot.transform.localPosition = originA + new Vector3(0.76f, 1.40f, 0.10f);

            CreatePrimitive("Thought_SmoothCloud_Bg", PrimitiveType.Quad, thoughtRoot.transform,
                thoughtRoot.transform.position + new Vector3(0f, 0f, 0.012f), Quaternion.identity,
                new Vector3(1.44f, 1.16f, 1f), matThoughtCloud);

            // Cycle diagram sized cleanly to 0.76 inside the 1.44x1.16 smooth cloud, dead-center on thoughtRoot!
            CreatePrimitive("Thought_MemoryPreview", PrimitiveType.Quad, thoughtRoot.transform,
                thoughtRoot.transform.position - new Vector3(0f, 0f, 0.012f), Quaternion.identity,
                new Vector3(0.76f, 0.76f, 1f), matBubbleDiagram);
            dir.thoughtBubbleRoot = thoughtRoot.transform;

            dir.dreamCamStart = CreateCameraMarker("DreamCam_Start", setA.transform,
                originA + new Vector3(0.28f, 0.95f, -2.85f), originA + new Vector3(0.32f, 0.86f, 0.05f));
            dir.dreamCamBubbleZoom = CreateCameraMarker("DreamCam_BubbleZoom", setA.transform,
                thoughtRoot.transform.position + new Vector3(0f, 0f, -0.52f), thoughtRoot.transform.position);

            // =================================================================
            // SET B (60, 0, 0): INFINITE MEMORY RUNWAY + TEXTURED RUNNING MORPH + FINE STARDUST PARTICLES
            // =================================================================
            GameObject setB = new GameObject("SetB_LifeCycleRunway");
            Vector3 originB = new Vector3(60f, 0f, 0f);

            CreatePrimitive("Memory_Runway_Floor", PrimitiveType.Cube, setB.transform,
                originB + new Vector3(11f, -0.1f, 0f), Quaternion.identity, new Vector3(28f, 0.2f, 2.8f), matDreamFloor);
            CreatePrimitive("Memory_Runway_Rail_N", PrimitiveType.Cube, setB.transform,
                originB + new Vector3(11f, 0.02f, 1.38f), Quaternion.identity, new Vector3(28f, 0.04f, 0.045f), matDreamRail);
            CreatePrimitive("Memory_Runway_Rail_S", PrimitiveType.Cube, setB.transform,
                originB + new Vector3(11f, 0.02f, -1.38f), Quaternion.identity, new Vector3(28f, 0.04f, 0.045f), matDreamRail);

            // Rich Cosmic Starfield background behind the entire runway (matching Set A's dream cosmos!)
            ParticleSystem psRunStarsFar = CreateDreamStarfieldParticles("Runway_CosmicStars_Far", setB.transform, originB + new Vector3(11f, 3.6f, 8.8f), new Vector3(36f, 13f, 7f), 950, 0.055f, 0.16f, matStarParticle);
            ParticleSystem psRunStarsMid = CreateDreamStarfieldParticles("Runway_CosmicStars_Mid", setB.transform, originB + new Vector3(11f, 1.9f, 3.8f), new Vector3(34f, 8f, 5f), 380, 0.025f, 0.072f, matFineDustGlow);
            ParticleSystem psRunStarsLow = CreateDreamStarfieldParticles("Runway_CosmicStars_Low", setB.transform, originB + new Vector3(11f, -2.2f, 7.2f), new Vector3(36f, 6f, 6f), 320, 0.045f, 0.12f, matStarParticle);
            psRunStarsFar.Simulate(8f, true, true);
            psRunStarsMid.Simulate(8f, true, true);
            psRunStarsLow.Simulate(8f, true, true);

            for (int i = 0; i < 4; i++)
                AddPointLight($"Runway_Light_{i}", setB.transform, originB + new Vector3(i * 7.5f, 2.8f, -1.6f), new Color(0.86f, 0.90f, 1.0f), 7.5f, 14f);

            GameObject runStartObj = new GameObject("Runway_Start");
            runStartObj.transform.SetParent(setB.transform, false);
            runStartObj.transform.position = originB;

            GameObject runEndObj = new GameObject("Runway_End");
            runEndObj.transform.SetParent(setB.transform, false);
            runEndObj.transform.position = originB + new Vector3(21f, 0f, 0f);

            dir.runwayStart = runStartObj.transform;
            dir.runwayEnd = runEndObj.transform;

            // Cohesive warm light taupe-grey coat for Baby & Adult -> closely matches duller desaturated taupe-grey Sick & Fallen!
            GameObject stageBaby = SpawnRabbitWithAnim("Stage0_Baby_Runner", prefRun, setB.transform,
                runStartObj.transform.position, Quaternion.Euler(0f, 90f, 0f), 0.50f, matLifeCycleHealthy, ctrlRun, 1.25f);
            GameObject stageAdult = SpawnRabbitWithAnim("Stage1_Adult_Runner", prefRun, setB.transform,
                runStartObj.transform.position, Quaternion.Euler(0f, 90f, 0f), 1.0f, matLifeCycleHealthy, ctrlRun, 1.15f);
            GameObject stageSick = SpawnRabbitWithAnim("Stage2_Sick_Runner", prefSickRun, setB.transform,
                runStartObj.transform.position, Quaternion.Euler(0f, 90f, 0f), 1.0f, matSick, ctrlSickRun, 0.75f);
            GameObject stageFallen = SpawnSimpleRabbit("Stage3_Fallen_Death", prefFallen, setB.transform,
                runEndObj.transform.position, Quaternion.Euler(0f, 115f, 0f), 1.0f, matSick);
            stageFallen.AddComponent<CutsceneRabbitActor>().mode = RabbitBehaviorMode.FallenStatic;

            dir.stageBabyRunner = stageBaby;
            dir.stageAdultRunner = stageAdult;
            dir.stageSickRunner = stageSick;
            dir.stageFallenActor = stageFallen;
            stageAdult.SetActive(false);
            stageSick.SetActive(false);
            stageFallen.SetActive(false);

            // Ultra-fine high-craft morph stardust & delicate rising dissolve dust!
            dir.morphRippleParticles = CreateFineMorphBurstParticles("Morph_FineStardust_FX", setB.transform, runStartObj.transform.position, matFineDustGlow);
            dir.fallenDissolveParticles = CreateFineDissolveParticles("Runway_FineDissolve_FX", setB.transform, runEndObj.transform.position, matFineDustGlow);

            // =================================================================
            // SET C (120, 0, 0): RABBIT KINGDOM COURTYARD (ACT 3 REVELATION + ACT 4 DESPAIR/MADNESS)
            // =================================================================
            GameObject setC = new GameObject("SetC_KingdomCourtyard");
            Vector3 originC = new Vector3(120f, 0f, 0f);

            CreatePrimitive("Courtyard_Floor", PrimitiveType.Cube, setC.transform,
                originC + new Vector3(0f, -0.15f, 0f), Quaternion.identity, new Vector3(16f, 0.3f, 16f), matStoneFloor);
            CreatePrimitive("Courtyard_Wall_North", PrimitiveType.Cube, setC.transform,
                originC + new Vector3(0f, 2.2f, 7.6f), Quaternion.identity, new Vector3(16f, 4.4f, 0.6f), matStoneWall);
            CreatePrimitive("Courtyard_Wall_West", PrimitiveType.Cube, setC.transform,
                originC + new Vector3(-7.6f, 2.2f, 0f), Quaternion.identity, new Vector3(0.6f, 4.4f, 16f), matStoneWall);
            CreatePrimitive("Courtyard_Wall_East", PrimitiveType.Cube, setC.transform,
                originC + new Vector3(7.6f, 2.2f, 0f), Quaternion.identity, new Vector3(0.6f, 4.4f, 16f), matStoneWall);

            CreatePrimitive("Royal_Dais_Base", PrimitiveType.Cylinder, setC.transform,
                originC + new Vector3(0f, 0.20f, 3.6f), Quaternion.identity, new Vector3(2.8f, 0.20f, 2.8f), matDais);
            CreatePrimitive("Royal_Dais_Top", PrimitiveType.Cylinder, setC.transform,
                originC + new Vector3(0f, 0.45f, 3.6f), Quaternion.identity, new Vector3(1.9f, 0.15f, 1.9f), matDais);

            Light warmKey = AddSpotLight("Courtyard_WarmKeyLight", setC.transform,
                originC + new Vector3(-2.5f, 6.2f, -2.5f), originC + new Vector3(0f, 0.6f, 1.5f),
                new Color(1.0f, 0.90f, 0.76f), 18f, 24f, 78f);
            dir.courtyardWarmKeyLight = warmKey;

            // --- ACT 3: OLD KING + REFINED SPEECH BUBBLE + COLORFUL DIVERSE CROWD WITH VARIED REACTIONS ---
            GameObject act3Root = new GameObject("Act3_KingdomRevelation_Cast");
            act3Root.transform.SetParent(setC.transform, false);
            dir.act3CrowdRoot = act3Root;

            GameObject kingCourtyard = SpawnOldKing("OldKing_Courtyard", prefOldKing, act3Root.transform,
                originC + new Vector3(0f, 0.60f, 3.6f), Quaternion.Euler(0f, 180f, 0f), 1.08f, matKingFur, matKingCrown, matKingBeard);
            kingCourtyard.AddComponent<CutsceneRabbitActor>().mode = RabbitBehaviorMode.IdleBreathing;

            // Refined Smooth Rounded Speech Bubble (replaces crude cube!) with Cycle Diagram fitted comfortably INSIDE!
            GameObject speechBubble = new GameObject("OldKing_SpeechBubble");
            speechBubble.transform.SetParent(act3Root.transform, false);
            speechBubble.transform.position = originC + new Vector3(1.10f, 1.90f, 3.55f);

            CreatePrimitive("SpeechBubble_RoundedFrame", PrimitiveType.Quad, speechBubble.transform,
                speechBubble.transform.position + new Vector3(0f, 0f, 0.01f), Quaternion.identity,
                new Vector3(1.78f, 1.62f, 1f), matSpeechFrame);
            // Inner diagram centered symmetrically inside the 1.78x1.62 rounded bubble above curved tail
            CreatePrimitive("SpeechBubble_Diagram", PrimitiveType.Quad, speechBubble.transform,
                speechBubble.transform.position + new Vector3(0f, 0.10f, -0.015f), Quaternion.identity,
                new Vector3(0.98f, 0.98f, 1f), matBubbleDiagram);
            dir.kingSpeechBubble = speechBubble.transform;

            // 18 Diverse Crowd Rabbits with 6 DISTINCT fur colors & varied sizes & 3 VARIED reactions (Shocked / Whispering Pairs / StunnedLook)
            Material[] crowdPalette = { matHealthy, matBrown, matTan, matGrey, matDark, matCinnamon };
            float[] crowdSizes = { 0.54f, 0.80f, 1.02f, 1.15f, 0.62f, 0.94f, 1.06f, 0.58f, 0.88f };
            List<CutsceneRabbitActor> crowdList = new List<CutsceneRabbitActor>();

            Vector3 kingPosC = originC + new Vector3(0f, 0.6f, 3.6f);
            int rows = 3;
            int cols = 6;
            int idx = 0;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    float xOff = (c - (cols - 1) * 0.5f) * 1.12f + ((r % 2 == 0) ? -0.22f : 0.22f);
                    float zOff = 1.45f - r * 1.32f + (((idx * 19) % 7) - 3) * 0.07f;
                    Vector3 pos = originC + new Vector3(xOff, 0f, zOff);

                    Vector3 lookDir = kingPosC - pos;
                    lookDir.y = 0f;
                    Quaternion rot = Quaternion.LookRotation(lookDir.normalized, Vector3.up);

                    // Shuffle palette across rows so neighboring rabbits always contrast strongly in fur color!
                    Material furMat = crowdPalette[(idx + r * 2) % crowdPalette.Length];
                    float sz = crowdSizes[idx % crowdSizes.Length];

                    GameObject cr = SpawnSimpleRabbit($"CrowdRabbit_{idx + 1:00}", prefHealthy, act3Root.transform, pos, rot, sz, furMat);
                    CutsceneRabbitActor act = cr.AddComponent<CutsceneRabbitActor>();
                    act.mode = RabbitBehaviorMode.IdleBreathing;
                    act.phaseOffset = idx * 0.43f;

                    // Assign VARIED reactions:
                    // Columns 0-1 in rows 0 & 2 and cols 4-5 in row 1 -> Whispering pairs!
                    // Only 5 select rabbits get Shocked with "!" exclamation badge!
                    // Remaining rabbits -> StunnedLook (glancing nervously left/right, no "!")!
                    bool isWhisperPair = (r == 0 && (c == 0 || c == 1)) || (r == 1 && (c == 4 || c == 5)) || (r == 2 && (c == 2 || c == 3));
                    bool isShockedWithBadge = (r == 0 && c == 3) || (r == 0 && c == 5) || (r == 1 && c == 1) || (r == 1 && c == 2) || (r == 2 && c == 0);

                    if (isWhisperPair)
                    {
                        act.reactionModeOnReveal = RabbitBehaviorMode.Whispering;
                    }
                    else if (isShockedWithBadge)
                    {
                        act.reactionModeOnReveal = RabbitBehaviorMode.Shocked;
                        GameObject badge = CreatePrimitive("Shock_ExclamationBadge", PrimitiveType.Quad, cr.transform,
                            pos + Vector3.up * (0.68f * sz + 0.16f), Quaternion.identity, Vector3.one * 0.26f, matExclamation);
                        badge.SetActive(false);
                        act.shockBadge = badge;
                    }
                    else
                    {
                        act.reactionModeOnReveal = RabbitBehaviorMode.StunnedLook;
                    }

                    crowdList.Add(act);
                    idx++;
                }
            }

            // Link whisper pairs so neighboring rabbits lean toward EACH OTHER and chatter!
            int[,] whisperPairs = { { 0, 1 }, { 10, 11 }, { 14, 15 } };
            for (int p = 0; p < whisperPairs.GetLength(0); p++)
            {
                int a = whisperPairs[p, 0];
                int b = whisperPairs[p, 1];
                crowdList[a].whisperPartner = crowdList[b].transform;
                crowdList[b].whisperPartner = crowdList[a].transform;
            }
            dir.crowdRabbits = crowdList.ToArray();

            dir.act3CamKingReveal = CreateCameraMarker("Act3Cam_KingReveal", setC.transform,
                originC + new Vector3(-2.3f, 2.05f, -1.75f), originC + new Vector3(0.45f, 1.45f, 3.4f));
            dir.act3CamCrowdReaction = CreateCameraMarker("Act3Cam_CrowdReaction", setC.transform,
                originC + new Vector3(0.25f, 1.55f, 2.75f), originC + new Vector3(0f, 0.35f, -0.35f));

            // --- ACT 4: BLEAK DESPAIR (MOVING & LYING-TWITCHING HOLLOW RABBITS + WALL-BANG CLOSE-UP + RED-EYED MADNESS) ---
            GameObject act4Root = new GameObject("Act4_DespairAndMadness_Cast");
            act4Root.transform.SetParent(setC.transform, false);
            dir.act4ChaosRoot = act4Root;

            List<CutsceneRabbitActor> act4List = new List<CutsceneRabbitActor>();

            // 4A. Foreground Hero: Hollow grey-white-eyed rabbit LYING ON ITS SIDE WEAKLY TWITCHING PAWS/LEGS!
            Vector3 lyingHeroPos = originC + new Vector3(0.05f, 0f, -2.0f);
            GameObject heroLying = SpawnRabbitWithAnim("Act4_Hero_Hollow_LyingTwitch", prefLifelessLying, act4Root.transform,
                lyingHeroPos, Quaternion.Euler(0f, 158f, 0f), 1.05f, matLifeless, ctrlLifelessLying, 0.90f);
            CutsceneRabbitActor hlAct = heroLying.GetComponent<CutsceneRabbitActor>();
            hlAct.mode = RabbitBehaviorMode.LifelessLyingTwitch;
            act4List.Add(hlAct);

            // Eerie cool face light on the hollow-eyed lying rabbit
            AddPointLight("Act4_HollowEye_KeyLight", act4Root.transform, lyingHeroPos + new Vector3(0.42f, 0.55f, -0.82f),
                new Color(0.72f, 0.78f, 0.88f), 2.8f, 4.0f);

            // 4A-2. Slow, aimlessly shambling hollow-eyed rabbits walking through frame!
            var wanderDefs = new (Vector3 start, Vector3 end, float speed, float scale)[]
            {
                (originC + new Vector3(-2.4f, 0f, -0.7f), originC + new Vector3( 2.2f, 0f, -0.5f), 0.34f, 1.00f),
                (originC + new Vector3( 2.4f, 0f,  0.6f), originC + new Vector3(-2.1f, 0f,  0.9f), 0.28f, 0.92f),
                (originC + new Vector3(-1.2f, 0f, -2.9f), originC + new Vector3(-1.8f, 0f, -0.4f), 0.24f, 0.85f),
                (originC + new Vector3( 1.9f, 0f, -2.2f), originC + new Vector3( 1.1f, 0f,  0.2f), 0.30f, 1.02f),
            };
            for (int i = 0; i < wanderDefs.Length; i++)
            {
                var wd = wanderDefs[i];
                GameObject wObj = SpawnRabbitWithAnim($"Act4_Hollow_Walking_{i + 1}", prefLifelessWalk, act4Root.transform,
                    wd.start, Quaternion.LookRotation((wd.end - wd.start).normalized, Vector3.up), wd.scale, matLifeless, ctrlLifelessWalk, 0.72f);
                CutsceneRabbitActor wAct = wObj.GetComponent<CutsceneRabbitActor>();
                wAct.mode = RabbitBehaviorMode.LifelessWander;
                wAct.wanderStart = wd.start;
                wAct.wanderEnd = wd.end;
                wAct.wanderSpeed = wd.speed;
                wAct.phaseOffset = i * 1.4f;
                act4List.Add(wAct);
            }

            // 4B. Rigged Skeletal Wall-Banging Despairing Rabbits (full armature wind-up, forehead slam & recoil!)
            var wallBangers = new (Vector3 pos, Quaternion rot, Vector3 wallDir, float freq)[]
            {
                (originC + new Vector3(-6.88f, 0f,  0.4f), Quaternion.Euler(0f, -90f, 0f), Vector3.left,  1.05f),
                (originC + new Vector3(-6.88f, 0f, -0.9f), Quaternion.Euler(0f, -90f, 0f), Vector3.left,  0.92f),
                (originC + new Vector3( 6.88f, 0f,  0.5f), Quaternion.Euler(0f,  90f, 0f), Vector3.right, 1.12f),
            };
            for (int i = 0; i < wallBangers.Length; i++)
            {
                var wb = wallBangers[i];
                GameObject wObj = SpawnRabbitWithAnim($"Act4_WallBanger_{i + 1}", prefWallBang, act4Root.transform,
                    wb.pos, wb.rot, 1.02f, matLifeless, ctrlWallBang, wb.freq);
                CutsceneRabbitActor wAct = wObj.GetComponent<CutsceneRabbitActor>();
                wAct.mode = RabbitBehaviorMode.WallBanging;
                wAct.wallImpactDirection = wb.wallDir;
                wAct.bangFrequency = wb.freq;
                wAct.phaseOffset = i * 0.37f;
                wAct.wallDustParticles = CreateDustBurstParticles($"WallImpactDust_{i + 1}", act4Root.transform,
                    wb.pos + wb.wallDir * 0.36f + Vector3.up * 0.28f, matWallDust);
                act4List.Add(wAct);
            }
            // Dedicated moody rim spotlight on the West Wall wall-bangers so their close-up looks dramatic!
            AddSpotLight("Act4_WallBang_SpotLight", act4Root.transform,
                originC + new Vector3(-4.2f, 2.4f, -2.0f), originC + new Vector3(-7.0f, 0.35f, -0.2f),
                new Color(0.68f, 0.72f, 0.80f), 10f, 10f, 55f);

            // 4C-1. Dedicated Close-Up Hero: Red-Eyed Rabid Rabbit snarling, glaring & snapping jaws trying to bite!
            Vector3 madBitePos = originC + new Vector3(2.9f, 0f, -2.7f);
            Quaternion madBiteRot = Quaternion.Euler(0f, 198f, 0f);
            GameObject madHero = SpawnMadRabbitWithAnim("Act4_Hero_MadRedEyed_Biting", prefMadBite, act4Root.transform,
                madBitePos, madBiteRot, 1.06f, matMadFur, matMadRedEye, matMadMouth, matMadTeeth, matMadBrow, ctrlMadBite, 1.12f);
            CutsceneRabbitActor mhAct = madHero.GetComponent<CutsceneRabbitActor>();
            mhAct.mode = RabbitBehaviorMode.MadBitingCloseUp;
            act4List.Add(mhAct);
            // Subtle dim directional key on its snout & fangs so the close-up reads clearly without washing out red eye glow
            AddPointLight("Act4_MadBite_FaceKey", act4Root.transform, madBitePos + (madBiteRot * new Vector3(-0.30f, 0.44f, 0.78f)),
                new Color(0.84f, 0.78f, 0.78f), 1.45f, 2.2f);

            // 4C-2. Frenzied Red-Eyed Attackers chasing fleeing rabbits (NO giant red PointLights — subtle glowing eyes only!)
            Vector3 chaseHub = originC + new Vector3(0.4f, 0f, 2.2f);
            for (int i = 0; i < 3; i++)
            {
                float baseAng = i * (Mathf.PI * 2f / 3f);
                float rx = 3.2f + i * 0.55f;
                float rz = 2.1f + (i % 2) * 0.45f;
                float spd = 1.65f + i * 0.18f;

                GameObject vic = SpawnRabbitWithAnim($"Act4_Fleeing_Rabbit_{i + 1}", prefRun, act4Root.transform,
                    chaseHub, Quaternion.identity, 0.85f + (i % 2) * 0.12f, crowdPalette[i % crowdPalette.Length], ctrlFastRun, 1.75f);
                CutsceneRabbitActor vAct = vic.GetComponent<CutsceneRabbitActor>();
                vAct.mode = RabbitBehaviorMode.FleeingVictim;
                vAct.chaseCenter = chaseHub;
                vAct.chaseRadiusX = rx;
                vAct.chaseRadiusZ = rz;
                vAct.chaseAngularSpeed = spd;
                vAct.chaseAngleOffset = baseAng + 0.42f;
                vAct.phaseOffset = i * 0.7f;
                act4List.Add(vAct);

                GameObject mad = SpawnMadRabbitWithAnim($"Act4_MadRedEyed_Attacker_{i + 1}", prefMadRun, act4Root.transform,
                    chaseHub, Quaternion.identity, 1.05f, matMadFur, matMadRedEye, matMadMouth, matMadTeeth, matMadBrow, ctrlMadRun, 1.85f);
                CutsceneRabbitActor mAct = mad.GetComponent<CutsceneRabbitActor>();
                mAct.mode = RabbitBehaviorMode.MadChaser;
                mAct.chaseCenter = chaseHub;
                mAct.chaseRadiusX = rx;
                mAct.chaseRadiusZ = rz;
                mAct.chaseAngularSpeed = spd;
                mAct.chaseAngleOffset = baseAng;
                mAct.phaseOffset = i * 0.5f;
                act4List.Add(mAct);
            }
            dir.act4Actors = act4List.ToArray();
            act4Root.SetActive(false);

            // Act 4 Cameras:
            // 4A: Close-up on hollow lying-twitching + shambling lifeless rabbits
            dir.act4CamHollowStart = CreateCameraMarker("Act4Cam_HollowStart", setC.transform,
                lyingHeroPos + new Vector3(0.85f, 0.62f, -1.65f), lyingHeroPos + new Vector3(0f, 0.22f, 0.15f));
            dir.act4CamHollowClose = CreateCameraMarker("Act4Cam_HollowClose", setC.transform,
                lyingHeroPos + new Vector3(0.36f, 0.42f, -0.82f), lyingHeroPos + new Vector3(0f, 0.18f, 0.05f));

            // 4B: Dedicated Close-Up on rigged Wall-Banging rabbits slamming into West Wall!
            Vector3 wbFocus = originC + new Vector3(-7.0f, 0.30f, -0.20f);
            dir.act4CamWallBangStart = CreateCameraMarker("Act4Cam_WallBangStart", setC.transform,
                originC + new Vector3(-4.6f, 0.78f, -2.05f), wbFocus);
            dir.act4CamWallBangClose = CreateCameraMarker("Act4Cam_WallBangClose", setC.transform,
                originC + new Vector3(-5.55f, 0.52f, -1.05f), originC + new Vector3(-7.1f, 0.28f, 0.15f));

            // 4C-1: Dramatic Tight Close-Up of Red-Eyed Rabbit's glowing crimson eyes & snapping jaws trying to bite!
            Vector3 biteFaceTarget = madBitePos + (madBiteRot * new Vector3(0f, 0.36f, 0.24f));
            dir.act4CamMadBiteStart = CreateCameraMarker("Act4Cam_MadBiteStart", setC.transform,
                madBitePos + (madBiteRot * new Vector3(-0.22f, 0.44f, 1.05f)), biteFaceTarget);
            dir.act4CamMadBiteClose = CreateCameraMarker("Act4Cam_MadBiteClose", setC.transform,
                madBitePos + (madBiteRot * new Vector3(-0.08f, 0.37f, 0.68f)), biteFaceTarget);

            // 4C-2: Sweeping Chaos Reveal (red-eyed chases + wall-bangers + lifeless wanderers)
            dir.act4CamChaosStart = CreateCameraMarker("Act4Cam_ChaosStart", setC.transform,
                originC + new Vector3(-3.6f, 2.3f, -5.6f), originC + new Vector3(-2.0f, 0.45f, 0.8f));
            dir.act4CamChaosPan = CreateCameraMarker("Act4Cam_ChaosPan", setC.transform,
                originC + new Vector3(3.4f, 3.1f, -5.8f), originC + new Vector3(0.4f, 0.45f, 1.8f));

            // =================================================================
            // CUTSCENE UI CANVAS (CLEAN CYCLE RING — NO SUBTITLE, NO YELLOW RING, COLORED 20:00->0:00 ARROW ONLY!)
            // =================================================================
            BuildCutsceneUiCanvas(dir, sprCircleMask, sprCircleRing, sprCurvedArrow);

            mainCam.transform.SetPositionAndRotation(dir.dreamCamStart.position, dir.dreamCamStart.rotation);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.03f, 0.035f, 0.11f, 1f);
            RenderSettings.fogDensity = 0.024f;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, CutsceneScenePath);
            AssetDatabase.SaveAssets();

            Debug.Log($"[EndingCutsceneBuilder] Polished {CutsceneScenePath} built cleanly!");
        }

        private static void BuildCutsceneUiCanvas(
            EndingCutsceneDirector dir,
            Sprite sprCircleMask,
            Sprite sprCircleRing,
            Sprite sprCurvedArrow)
        {
            GameObject canvasObj = new GameObject("Canvas_CutsceneUI");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObj.AddComponent<GraphicRaycaster>();

            Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // 1. Subtle Corner Running Clock (Act 2A)
            GameObject clockObj = new GameObject("RunningClock_HUD", typeof(RectTransform));
            clockObj.transform.SetParent(canvasObj.transform, false);
            CanvasGroup clockCg = clockObj.AddComponent<CanvasGroup>();
            clockCg.alpha = 0f;
            RectTransform clockRt = clockObj.GetComponent<RectTransform>();
            clockRt.anchorMin = new Vector2(0.5f, 1f);
            clockRt.anchorMax = new Vector2(0.5f, 1f);
            clockRt.pivot = new Vector2(0.5f, 1f);
            clockRt.anchoredPosition = new Vector2(0f, -48f);
            clockRt.sizeDelta = new Vector2(240f, 76f);

            Image clockBg = clockObj.AddComponent<Image>();
            clockBg.color = new Color(0.04f, 0.06f, 0.14f, 0.65f);

            GameObject clockTxtObj = new GameObject("ClockText", typeof(RectTransform));
            clockTxtObj.transform.SetParent(clockObj.transform, false);
            Text clockTxt = clockTxtObj.AddComponent<Text>();
            clockTxt.font = uiFont;
            clockTxt.fontSize = 44;
            clockTxt.fontStyle = FontStyle.Bold;
            clockTxt.alignment = TextAnchor.MiddleCenter;
            clockTxt.color = new Color(0.80f, 0.92f, 1.0f, 1f);
            clockTxt.text = "0:00";
            StretchFull(clockTxt.rectTransform);
            dir.runningClockGroup = clockCg;
            dir.runningClockText = clockTxt;

            // 2. Act 2B Clean Cycle Ring Overlay (NO center "ENDLESS CYCLE" subtitle!)
            GameObject diagObj = new GameObject("Cycle_Diagram_Panel", typeof(RectTransform));
            diagObj.transform.SetParent(canvasObj.transform, false);
            CanvasGroup diagCg = diagObj.AddComponent<CanvasGroup>();
            diagCg.alpha = 0f;
            Image diagBg = diagObj.AddComponent<Image>();
            diagBg.color = new Color(0.025f, 0.035f, 0.09f, 0.95f);
            StretchFull(diagObj.GetComponent<RectTransform>());
            dir.cycleDiagramGroup = diagCg;

            string[] thumbPaths =
            {
                $"{ThumbDir}/Thumb_01_Baby.png",
                $"{ThumbDir}/Thumb_02_Adult.png",
                $"{ThumbDir}/Thumb_03_Sick.png",
                $"{ThumbDir}/Thumb_04_Fallen.png"
            };
            string[] timeLabels = { "0:00", "3:00", "15:00", "20:00" };
            Vector2[] nodePos =
            {
                new Vector2(0f, 300f),     // Top (0:00)
                new Vector2(360f, 0f),     // Right (3:00)
                new Vector2(0f, -300f),    // Bottom (15:00)
                new Vector2(-360f, 0f)     // Left (20:00)
            };
            Vector2[] timeOffsets =
            {
                new Vector2(180f, 20f),
                new Vector2(185f, 0f),
                new Vector2(185f, -15f),
                new Vector2(-185f, 0f)
            };

            RectTransform[] nodeRts = new RectTransform[4];
            Image[] nodeRings = new Image[4];
            Text[] tsTexts = new Text[4];

            for (int i = 0; i < 4; i++)
            {
                GameObject node = new GameObject($"CycleNode_{i}_{timeLabels[i].Replace(":", "")}", typeof(RectTransform));
                node.transform.SetParent(diagObj.transform, false);
                RectTransform nRt = node.GetComponent<RectTransform>();
                nRt.anchoredPosition = nodePos[i];
                nRt.sizeDelta = new Vector2(210f, 210f);
                nodeRts[i] = nRt;

                GameObject maskObj = new GameObject("CircleMask", typeof(RectTransform));
                maskObj.transform.SetParent(node.transform, false);
                Image maskImg = maskObj.AddComponent<Image>();
                maskImg.sprite = sprCircleMask;
                Mask mask = maskObj.AddComponent<Mask>();
                mask.showMaskGraphic = false;
                StretchFull(maskObj.GetComponent<RectTransform>());

                GameObject imgObj = new GameObject("Thumbnail", typeof(RectTransform));
                imgObj.transform.SetParent(maskObj.transform, false);
                RawImage raw = imgObj.AddComponent<RawImage>();
                raw.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(thumbPaths[i]);
                StretchFull(raw.rectTransform);

                GameObject ringObj = new GameObject("GlowRing", typeof(RectTransform));
                ringObj.transform.SetParent(node.transform, false);
                Image ringImg = ringObj.AddComponent<Image>();
                ringImg.sprite = sprCircleRing;
                ringImg.color = new Color(0.62f, 0.84f, 0.98f, 0.92f);
                RectTransform rRt = ringObj.GetComponent<RectTransform>();
                rRt.sizeDelta = new Vector2(226f, 226f);
                nodeRings[i] = ringImg;

                GameObject tsObj = new GameObject("Timestamp", typeof(RectTransform));
                tsObj.transform.SetParent(node.transform, false);
                Text ts = tsObj.AddComponent<Text>();
                ts.font = uiFont;
                ts.fontSize = 48;
                ts.fontStyle = FontStyle.Bold;
                ts.alignment = TextAnchor.MiddleCenter;
                ts.color = new Color(0.92f, 0.96f, 1.0f, 1f);
                ts.text = timeLabels[i];
                RectTransform tsRt = ts.rectTransform;
                tsRt.anchoredPosition = timeOffsets[i];
                tsRt.sizeDelta = new Vector2(180f, 70f);
                tsTexts[i] = ts;
            }
            dir.cycleNodes = nodeRts;
            dir.cycleNodeRings = nodeRings;
            dir.cycleTimestampTexts = tsTexts;

            Vector2[] arrowPos =
            {
                new Vector2(235f, 215f),
                new Vector2(235f, -215f),
                new Vector2(-235f, -215f),
                new Vector2(-235f, 215f)
            };
            float[] arrowAngles = { 0f, -90f, -180f, -270f };
            Image[] arrows = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                GameObject aObj = new GameObject($"CycleArrow_{i}", typeof(RectTransform));
                aObj.transform.SetParent(diagObj.transform, false);
                Image aImg = aObj.AddComponent<Image>();
                aImg.sprite = sprCurvedArrow;
                // Distinct coral-red color ONLY on the Death (20:00) -> Baby (0:00) arrow!
                aImg.color = (i == 3) ? new Color(0.98f, 0.44f, 0.32f, 0.95f) : new Color(0.68f, 0.84f, 1.0f, 0.90f);
                RectTransform aRt = aObj.GetComponent<RectTransform>();
                aRt.anchoredPosition = arrowPos[i];
                aRt.sizeDelta = new Vector2(180f, 180f);
                aRt.localRotation = Quaternion.Euler(0f, 0f, arrowAngles[i]);
                arrows[i] = aImg;
            }
            dir.cycleArrows = arrows;

            // 3. Fullscreen Transition Fade Overlay
            GameObject fadeObj = new GameObject("Screen_Fade_Overlay", typeof(RectTransform));
            fadeObj.transform.SetParent(canvasObj.transform, false);
            CanvasGroup fadeCg = fadeObj.AddComponent<CanvasGroup>();
            fadeCg.alpha = 0f;
            fadeCg.blocksRaycasts = false;
            Image fadeImg = fadeObj.AddComponent<Image>();
            fadeImg.color = Color.black;
            StretchFull(fadeObj.GetComponent<RectTransform>());
            dir.fadeOverlay = fadeCg;
            dir.fadeImage = fadeImg;
        }

        // =====================================================================
        // PROCEDURAL SMOOTH BUBBLES, PINPOINT STARS & CLEAN CYCLE DIAGRAM
        // =====================================================================
        private static Texture2D GeneratePinpointStarTexture(string assetPath, int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    // Crisp bright star core + delicate soft outer halo
                    float core = Mathf.Exp(-d * d * 18f);
                    float halo = Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d) * 0.35f;
                    float a = Mathf.Clamp01(core + halo);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return SaveAsTexture(tex, assetPath, true);
        }

        private static Texture2D GenerateSmoothThoughtBubbleTexture(string assetPath, int size)
        {
            // Smooth, gently scalloped cloud silhouette (low-amplitude gentle curves, NOT bumpy/jagged!)
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f - half) / (half * 0.90f);
                    float ny = (y + 0.5f - half) / (half * 0.86f);
                    float ang = Mathf.Atan2(ny, nx);
                    float r = Mathf.Sqrt(nx * nx + ny * ny);

                    // Very gentle 7-lobe cloud wave (amplitude only 0.045 -> sleek, soft, smooth contour!)
                    float boundary = 0.92f + 0.042f * Mathf.Cos(ang * 7f) + 0.015f * Mathf.Sin(ang * 4f);
                    float dist = boundary - r;

                    if (dist > 0f)
                    {
                        float alpha = Mathf.Clamp01(dist * 32f);
                        bool isBorder = dist < 0.032f;
                        // Soft translucent luminous ice-white cloud fill with gentle pale blue edge glow
                        Color fill = Color.Lerp(new Color(0.86f, 0.92f, 1.0f, 0.88f), new Color(0.95f, 0.97f, 1.0f, 0.92f), Mathf.Clamp01(1f - r));
                        Color border = new Color(0.68f, 0.84f, 1.0f, 0.96f);
                        Color c = isBorder ? border : fill;
                        c.a *= alpha;
                        tex.SetPixel(x, y, c);
                    }
                    else
                    {
                        tex.SetPixel(x, y, new Color(0, 0, 0, 0));
                    }
                }
            }
            tex.Apply();
            return SaveAsTexture(tex, assetPath, true);
        }

        private static Texture2D GenerateRefinedSpeechBubbleTexture(string assetPath, int size)
        {
            // Elegant rounded-pill speech bubble with graceful curved pointer tail at bottom-left + thin gold-silver rim
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color clear = new Color(0, 0, 0, 0);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f; // -1..+1
                    float ny = (y + 0.5f) / size * 2f - 1f; // -1..+1

                    // Main rounded-rectangle SDF centered slightly above bottom tail (cy = +0.12)
                    float bx = 0.82f, by = 0.68f, cornerR = 0.30f;
                    float qx = Mathf.Abs(nx) - (bx - cornerR);
                    float qy = Mathf.Abs(ny - 0.12f) - (by - cornerR);
                    float sdfBox = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f))
                                 + Mathf.Min(Mathf.Max(qx, qy), 0f) - cornerR;

                    // Graceful curved pointer tail descending bottom-left toward the Old King
                    Vector2 p = new Vector2(nx, ny);
                    float sdfTail = PointToTriangleSdf(p, new Vector2(-0.48f, -0.45f), new Vector2(-0.18f, -0.48f), new Vector2(-0.68f, -0.92f));
                    float sdf = Mathf.Min(sdfBox, sdfTail);

                    if (sdf < 0.015f)
                    {
                        float alpha = Mathf.Clamp01((-sdf + 0.01f) * 45f);
                        bool outerRim = sdf > -0.032f;
                        bool innerAccent = sdf <= -0.032f && sdf > -0.048f;

                        Color fill = new Color(0.94f, 0.95f, 0.98f, 0.94f);
                        Color rim = new Color(0.78f, 0.72f, 0.56f, 0.98f); // subtle royal gold-champagne border
                        Color inner = new Color(0.62f, 0.76f, 0.92f, 0.55f);

                        Color c = outerRim ? rim : (innerAccent ? Color.Lerp(fill, inner, 0.4f) : fill);
                        c.a *= alpha;
                        tex.SetPixel(x, y, c);
                    }
                    else
                    {
                        tex.SetPixel(x, y, clear);
                    }
                }
            }
            tex.Apply();
            return SaveAsTexture(tex, assetPath, true);
        }

        private static float PointToTriangleSdf(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            Vector2 e0 = b - a, e1 = c - b, e2 = a - c;
            Vector2 v0 = p - a, v1 = p - b, v2 = p - c;
            Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
            Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
            Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));
            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            Vector2 d = Vector2.Min(Vector2.Min(
                new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
            return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
        }

        private static Texture2D GenerateCycleDiagramComposite(string assetPath)
        {
            // Clean transparent circular diagram: uniform pale-blue rings on ALL 4 thumbnails (NO yellow circle!),
            // and ONLY the Death (20:00) -> Baby (0:00) arrow has a distinct warm coral-red color!
            int S = 512;
            Texture2D comp = new Texture2D(S, S, TextureFormat.RGBA32, false);
            float half = S * 0.5f;
            float outerR = S * 0.485f;
            Color bg = new Color(0.05f, 0.07f, 0.16f, 0.94f);
            Color clear = new Color(0f, 0f, 0f, 0f);

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float d = Mathf.Sqrt((x - half) * (x - half) + (y - half) * (y - half));
                    if (d <= outerR)
                    {
                        float edgeA = Mathf.Clamp01((outerR - d) * 0.5f);
                        comp.SetPixel(x, y, new Color(bg.r, bg.g, bg.b, bg.a * edgeA));
                    }
                    else
                    {
                        comp.SetPixel(x, y, clear);
                    }
                }
            }

            // Ring segments: Top-Left quadrant (20:00 -> 0:00, angle 90..180 deg) colored distinct warm coral-red!
            float ringR = S * 0.30f;
            Color normalArc = new Color(0.60f, 0.84f, 1.0f, 1f);
            Color resetArc = new Color(0.98f, 0.44f, 0.32f, 1f);
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = x - half;
                    float dy = y - half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (Mathf.Abs(d - ringR) < 6f)
                    {
                        float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                        bool isDeathToBabyArc = (ang >= 90f && ang <= 180f);
                        comp.SetPixel(x, y, isDeathToBabyArc ? resetArc : normalArc);
                    }
                }
            }

            string[] paths =
            {
                $"{ThumbDir}/Thumb_01_Baby.png",
                $"{ThumbDir}/Thumb_02_Adult.png",
                $"{ThumbDir}/Thumb_03_Sick.png",
                $"{ThumbDir}/Thumb_04_Fallen.png"
            };
            Vector2[] centers =
            {
                new Vector2(half, half + ringR),
                new Vector2(half + ringR, half),
                new Vector2(half, half - ringR),
                new Vector2(half - ringR, half)
            };
            int thumbR = 74;

            for (int i = 0; i < 4; i++)
            {
                string diskPath = Path.Combine(Directory.GetCurrentDirectory(), paths[i]);
                if (!File.Exists(diskPath)) continue;
                Texture2D src = new Texture2D(2, 2);
                src.LoadImage(File.ReadAllBytes(diskPath));
                Vector2 c = centers[i];
                for (int dy = -thumbR - 5; dy <= thumbR + 5; dy++)
                {
                    for (int dx = -thumbR - 5; dx <= thumbR + 5; dx++)
                    {
                        int px = Mathf.RoundToInt(c.x + dx);
                        int py = Mathf.RoundToInt(c.y + dy);
                        if (px < 0 || px >= S || py < 0 || py >= S) continue;
                        float dist = Mathf.Sqrt(dx * dx + dy * dy);
                        if (dist <= thumbR)
                        {
                            float u = (dx + thumbR) / (2f * thumbR);
                            float v = (dy + thumbR) / (2f * thumbR);
                            comp.SetPixel(px, py, src.GetPixelBilinear(u, v));
                        }
                        else if (dist <= thumbR + 4.5f)
                        {
                            // Uniform clean cool-blue ring on all 4 thumbnails (no yellow circle!)
                            comp.SetPixel(px, py, normalArc);
                        }
                    }
                }
                UnityEngine.Object.DestroyImmediate(src);
            }

            // 4 Arrowheads: index 3 (135 deg = Death -> Baby) uses warm coral-red!
            float[] arrowAngs = { 45f, -45f, -135f, 135f };
            for (int i = 0; i < 4; i++)
            {
                float rad = arrowAngs[i] * Mathf.Deg2Rad;
                Vector2 tip = new Vector2(half + Mathf.Cos(rad) * ringR, half + Mathf.Sin(rad) * ringR);
                Vector2 tan = new Vector2(Mathf.Sin(rad), -Mathf.Cos(rad)).normalized;
                Vector2 nrm = new Vector2(-tan.y, tan.x);
                Color aCol = (i == 3) ? resetArc : normalArc;
                DrawFilledTriangle(comp, tip + tan * 14f, tip - tan * 13f + nrm * 12f, tip - tan * 13f - nrm * 12f, aCol);
            }

            comp.Apply();
            return SaveAsTexture(comp, assetPath, true);
        }

        // =====================================================================
        // PARTICLE SYSTEMS (STARFIELD + FINE HIGH-CRAFT MORPH DUST)
        // =====================================================================
        private static ParticleSystem CreateDreamStarfieldParticles(string name, Transform parent, Vector3 pos, Vector3 boxSize, int maxStars, float minSize, float maxSize, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 12f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.06f);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.maxParticles = maxStars;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.75f, 0.86f, 1.0f, 0.90f),
                new Color(0.95f, 0.90f, 1.0f, 0.78f));

            var em = ps.emission;
            em.rateOverTime = maxStars / 8f;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = boxSize;

            // Gentle twinkling fade in & fade out over star lifetime
            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.25f), new GradientAlphaKey(0.75f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = mat;
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        private static ParticleSystem CreateFineMorphBurstParticles(string name, Transform parent, Vector3 pos, Material mat)
        {
            // Ultra-fine delicate stardust swirl when Baby -> Adult -> Sick -> Fallen transitions occur!
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.85f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 1.05f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.010f, 0.028f); // ultra-fine high-craft particles!
            main.gravityModifier = -0.06f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.78f, 0.94f, 1.0f, 0.95f),
                new Color(0.98f, 0.90f, 0.72f, 0.85f));
            main.maxParticles = 160;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 72) });

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.24f;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.28f;
            noise.frequency = 1.6f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.65f, 0.85f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);

            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            return ps;
        }

        private static ParticleSystem CreateFineDissolveParticles(string name, Transform parent, Vector3 pos, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.010f, 0.026f); // ultra-fine ascending soul motes!
            main.gravityModifier = -0.07f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.72f, 0.92f, 1f, 0.90f),
                new Color(0.80f, 0.68f, 1f, 0.78f));

            var em = ps.emission;
            em.rateOverTime = 42f;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.26f;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.14f;
            noise.frequency = 0.8f;

            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            return ps;
        }

        private static ParticleSystem CreateDustBurstParticles(string name, Transform parent, Vector3 pos, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.50f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.30f, 0.95f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.065f);
            main.startColor = new Color(0.66f, 0.66f, 0.68f, 0.72f);
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 20) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.10f;
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            return ps;
        }

        // =====================================================================
        // STANDARD HELPERS
        // =====================================================================
        private static Texture2D ImportAsNormalMap(string assetPath)
        {
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null && ti.textureType != TextureImporterType.NormalMap)
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static RuntimeAnimatorController SetupLoopingController(string fbxPath, string controllerPath, float speed)
        {
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer != null)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                var clips = importer.clipAnimations;
                if (clips == null || clips.Length == 0)
                    clips = importer.defaultClipAnimations;
                if (clips != null && clips.Length > 0)
                {
                    for (int i = 0; i < clips.Length; i++)
                    {
                        clips[i].loopTime = true;
                        clips[i].loopPose = true;
                    }
                    importer.clipAnimations = clips;
                }
                importer.SaveAndReimport();
            }

            AnimationClip clipFound = null;
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    clipFound = clip;
                    break;
                }
            }

            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            var sm = ctrl.layers[0].stateMachine;
            var state = sm.AddState("LoopMotion");
            state.motion = clipFound;
            state.speed = speed;
            sm.defaultState = state;
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        private static GameObject SpawnOldKing(string name, GameObject prefab, Transform parent, Vector3 pos, Quaternion rot, float scale,
            Material matFur, Material matCrown, Material matBeard)
        {
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.name = name;
            inst.transform.SetPositionAndRotation(pos, rot);
            inst.transform.localScale = Vector3.one * scale;

            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
            {
                string rn = r.gameObject.name;
                Material target = matFur;
                if (rn.Contains("Crown")) target = matCrown;
                else if (rn.Contains("Beard") || rn.Contains("Mustache") || rn.Contains("Eyebrow") || rn.Contains("Hair") || rn.Contains("Brow")) target = matBeard;

                Material[] mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = target;
                r.sharedMaterials = mats;
            }
            return inst;
        }

        private static GameObject SpawnMadRabbitWithAnim(
            string name, GameObject prefab, Transform parent, Vector3 pos, Quaternion rot, float scale,
            Material matFur, Material matRedEye, Material matMouth, Material matTeeth, Material matBrow,
            RuntimeAnimatorController ctrl, float animSpeed)
        {
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.name = name;
            inst.transform.SetPositionAndRotation(pos, rot);
            inst.transform.localScale = Vector3.one * scale;

            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
            {
                string rn = r.gameObject.name;
                Material[] mats = new Material[r.sharedMaterials.Length];
                if (rn.Contains("EyeGlow"))
                {
                    for (int i = 0; i < mats.Length; i++) mats[i] = matRedEye;
                }
                else if (rn.Contains("Teeth"))
                {
                    for (int i = 0; i < mats.Length; i++) mats[i] = matTeeth;
                }
                else if (rn.Contains("Mouth") || rn.Contains("Tongue"))
                {
                    for (int i = 0; i < mats.Length; i++) mats[i] = matMouth;
                }
                else if (rn.Contains("Brow"))
                {
                    for (int i = 0; i < mats.Length; i++) mats[i] = matBrow;
                }
                else
                {
                    // Body mesh: match original FBX material slot name so fur vs inner-mouth NEVER swaps!
                    for (int i = 0; i < mats.Length; i++)
                    {
                        string origMatName = (r.sharedMaterials[i] != null) ? r.sharedMaterials[i].name : "";
                        mats[i] = origMatName.Contains("Mouth") ? matMouth : matFur;
                    }
                }
                r.sharedMaterials = mats;
            }

            Animator anim = inst.GetComponentInChildren<Animator>(true);
            if (anim == null) anim = inst.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.speed = animSpeed;

            CutsceneRabbitActor actor = inst.AddComponent<CutsceneRabbitActor>();
            actor.mode = RabbitBehaviorMode.MadChaser;
            actor.animSpeedMultiplier = animSpeed;
            return inst;
        }

        private static GameObject SpawnRabbitWithAnim(string name, GameObject prefab, Transform parent, Vector3 pos, Quaternion rot,
            float scale, Material mat, RuntimeAnimatorController ctrl, float animSpeed)
        {
            GameObject inst = SpawnSimpleRabbit(name, prefab, parent, pos, rot, scale, mat);
            Animator anim = inst.GetComponentInChildren<Animator>(true);
            if (anim == null) anim = inst.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.speed = animSpeed;

            CutsceneRabbitActor actor = inst.AddComponent<CutsceneRabbitActor>();
            actor.mode = RabbitBehaviorMode.RunningAlongTrack;
            actor.animSpeedMultiplier = animSpeed;
            return inst;
        }

        private static GameObject SpawnSimpleRabbit(string name, GameObject prefab, Transform parent, Vector3 pos, Quaternion rot,
            float scale, Material mat)
        {
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.name = name;
            inst.transform.SetPositionAndRotation(pos, rot);
            inst.transform.localScale = Vector3.one * scale;

            if (mat != null)
            {
                foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] mats = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                    r.sharedMaterials = mats;
                }
            }
            return inst;
        }

        private static GameObject CreatePrimitive(string name, PrimitiveType type, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            Collider col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static Transform CreateCameraMarker(string name, Transform parent, Vector3 pos, Vector3 lookAt)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.LookAt(lookAt);
            return go.transform;
        }

        private static Light AddSpotLight(string name, Transform parent, Vector3 pos, Vector3 lookAt, Color col, float intensity, float range, float angle)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.LookAt(lookAt);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.spotAngle = angle;
            l.shadows = LightShadows.Soft;
            return l;
        }

        private static Light AddPointLight(string name, Transform parent, Vector3 pos, Color col, float intensity, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        private static Sprite GenerateCircleMaskSprite(string assetPath, int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size * 0.5f;
            float r = half - 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - half) * (x + 0.5f - half) + (y + 0.5f - half) * (y + 0.5f - half));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((r - d) * 0.7f + 0.5f)));
                }
            tex.Apply();
            return SaveAsSprite(tex, assetPath);
        }

        private static Sprite GenerateCircleRingSprite(string assetPath, int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size * 0.5f;
            float rOuter = half - 3f;
            float rInner = half - 13f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - half) * (x + 0.5f - half) + (y + 0.5f - half) * (y + 0.5f - half));
                    float a = Mathf.Clamp01((rOuter - d) * 0.6f + 0.5f) * Mathf.Clamp01((d - rInner) * 0.6f + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            return SaveAsSprite(tex, assetPath);
        }

        private static Sprite GenerateCurvedArrowSprite(string assetPath, int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color clear = new Color(1f, 1f, 1f, 0f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    tex.SetPixel(x, y, clear);

            float cx = size * 0.08f;
            float cy = size * 0.08f;
            float rad = size * 0.72f;
            float thick = size * 0.042f;

            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                    if (ang >= 18f && ang <= 76f)
                    {
                        float a = Mathf.Clamp01((thick - Mathf.Abs(d - rad)) * 0.8f + 0.5f);
                        if (a > 0f) tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                }

            float tipAng = 14f * Mathf.Deg2Rad;
            Vector2 tip = new Vector2(cx + Mathf.Cos(tipAng) * rad, cy + Mathf.Sin(tipAng) * rad);
            Vector2 tangent = new Vector2(Mathf.Sin(tipAng), -Mathf.Cos(tipAng)).normalized;
            Vector2 normal = new Vector2(-tangent.y, tangent.x);
            DrawFilledTriangle(tex, tip, tip - tangent * (size * 0.14f) + normal * (size * 0.09f), tip - tangent * (size * 0.14f) - normal * (size * 0.09f), Color.white);

            tex.Apply();
            return SaveAsSprite(tex, assetPath);
        }

        private static Sprite GenerateExclamationSprite(string assetPath, int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half, ny = (y - half) / half;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    Color col = new Color(0, 0, 0, 0);
                    if (d < 0.92f)
                    {
                        float edge = Mathf.Clamp01((0.92f - d) * 18f);
                        col = d > 0.80f ? new Color(1f, 0.95f, 0.8f, edge) : new Color(0.98f, 0.32f, 0.24f, edge);
                        bool inBar = (Mathf.Abs(nx) < 0.14f && ny > -0.18f && ny < 0.58f);
                        bool inDot = (Mathf.Sqrt(nx * nx + (ny + 0.44f) * (ny + 0.44f)) < 0.15f);
                        if (inBar || inDot) col = new Color(1f, 1f, 1f, edge);
                    }
                    tex.SetPixel(x, y, col);
                }
            tex.Apply();
            return SaveAsSprite(tex, assetPath);
        }

        private static void DrawFilledTriangle(Texture2D tex, Vector2 a, Vector2 b, Vector2 c, Color col)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
            int maxX = Mathf.Min(tex.width - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
            int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
            int maxY = Mathf.Min(tex.height - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float d1 = (p - a).x * (b - a).y - (p - a).y * (b - a).x;
                    float d2 = (p - b).x * (c - b).y - (p - b).y * (c - b).x;
                    float d3 = (p - c).x * (a - c).y - (p - c).y * (a - c).x;
                    if (!(((d1 < 0) || (d2 < 0) || (d3 < 0)) && ((d1 > 0) || (d2 > 0) || (d3 > 0))))
                        tex.SetPixel(x, y, col);
                }
        }

        private static Texture2D SaveAsTexture(Texture2D tex, string assetPath, bool alphaTransparency)
        {
            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null && alphaTransparency)
            {
                ti.alphaIsTransparency = true;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Sprite SaveAsSprite(Texture2D tex, string assetPath)
        {
            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.alphaIsTransparency = true;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Material CreateUrpLitMat(string matPath, string texPath, Texture2D normalMap, Color baseCol, float smoothness, float metallic, float bumpScale)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = LoadOrCreateMat(matPath, s);
            Texture2D tex = !string.IsNullOrEmpty(texPath) ? AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) : null;
            if (tex != null)
            {
                m.SetTexture("_BaseMap", tex);
                m.SetColor("_BaseColor", Color.white);
            }
            else
            {
                m.SetColor("_BaseColor", baseCol);
            }
            if (normalMap != null && bumpScale > 0f)
            {
                m.SetTexture("_BumpMap", normalMap);
                m.SetFloat("_BumpScale", bumpScale);
                m.EnableKeyword("_NORMALMAP");
            }
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material CreateUrpEmissiveMat(string matPath, Color baseCol, Color emissionCol)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = LoadOrCreateMat(matPath, s);
            m.SetColor("_BaseColor", baseCol);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emissionCol);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material CreateUrpLitEmissiveTexMat(string matPath, string texPath, Color emissionTint, float smoothness)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = LoadOrCreateMat(matPath, s);
            Texture2D tex = !string.IsNullOrEmpty(texPath) ? AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) : null;
            if (tex != null)
            {
                m.SetTexture("_BaseMap", tex);
                m.SetTexture("_EmissionMap", tex);
            }
            m.SetColor("_BaseColor", Color.white);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emissionTint);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material CreateUrpTransparentMat(string matPath, Color col)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = LoadOrCreateMat(matPath, s);
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Smoothness", 0.35f);
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.renderQueue = 3000;
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material CreateUrpUnlitTexMat(string matPath, Texture2D tex, bool transparent = false)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
            Material m = LoadOrCreateMat(matPath, s);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            if (transparent)
            {
                m.SetFloat("_Surface", 1f);
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.renderQueue = 3000;
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material CreateUrpParticleMat(string matPath, Texture2D tex, Color col, bool additive)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            Material m = LoadOrCreateMat(matPath, s);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetInt("_ZWrite", 0);
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material LoadOrCreateMat(string matPath, Shader shader)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, matPath);
            }
            else if (shader != null)
            {
                m.shader = shader;
            }
            return m;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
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
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var found = asm.GetType(fullName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
