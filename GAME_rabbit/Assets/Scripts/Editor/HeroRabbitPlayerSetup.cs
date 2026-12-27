using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using MiniProject.Player;
using MiniProject.PortalPuzzle;

namespace MiniProject.Player.Editor
{
    /// <summary>
    /// Upgrades the playable Player character in BrokenPortalScene.unity and InfiniteStairsScene.unity
    /// from the white-box Cube_visual to the distinctive patterned Hero Rabbit with Idle/Walk/Sprint/Jump
    /// skeletal animations, rabbit-height CharacterController & First-Person eye camera (with V-key 3rd-person toggle),
    /// and recalibrates the BrokenPortalScene forced-perspective Solution Platform (Platform_Archipelago_06) height
    /// so the shorter Hero Rabbit aligns 100% accurately with the portal solvedViewTarget!
    /// </summary>
    public static class HeroRabbitPlayerSetup
    {
        private const string PlayerModelsDir = "Assets/PlayerModels";
        private const string PlayerMatDir = "Assets/PlayerModels/Materials";
        private const string PlayerAnimDir = "Assets/PlayerModels/Animators";

        private const string IdleFbxPath = "Assets/PlayerModels/HeroRabbit_Idle.fbx";
        private const string WalkFbxPath = "Assets/PlayerModels/HeroRabbit_Walk.fbx";
        private const string JumpFbxPath = "Assets/PlayerModels/HeroRabbit_Jump.fbx";
        private const string HeroTexPath = "Assets/PlayerModels/Textures/HeroRabbit_BaseColor.png";
        private const string FurNormalPath = "Assets/CutsceneAssets/Textures/Fur_NormalMap.png";

        // Hero Rabbit physical dimensions (adorably compact compared to the original 1.8m white-box cube)
        private const float RabbitVisualScale = 0.90f;
        private const float RabbitColliderHeight = 0.90f;
        private const float RabbitColliderRadius = 0.32f;
        private const float RabbitSkinWidth = 0.05f;
        private const float RabbitStepOffset = 0.40f;
        private const float RabbitFirstPersonEyeLocalY = 0.38f;
        // Exact grounded eye height above platform surface = FirstPersonEyeLocalY (0.38) + SkinWidth (0.05) = 0.43m!
        private const float RabbitGroundedEyeHeight = RabbitFirstPersonEyeLocalY + RabbitSkinWidth;

        [MenuItem("Tools/Player/Setup Hero Rabbit Player In Game Scenes")]
        public static void SetupHeroRabbitInAllGameScenes()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[HeroRabbitPlayerSetup] Please exit Play Mode before running setup.");
                return;
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            EnsureFolder(PlayerMatDir);
            EnsureFolder(PlayerAnimDir);

            // 1. Configure FBX rigs (Generic + CreateFromThisModel Avatar) and animation clip loop flags
            AnimationClip clipIdle = ConfigureFbxAndGetClip(IdleFbxPath, loop: true);
            AnimationClip clipWalk = ConfigureFbxAndGetClip(WalkFbxPath, loop: true);
            AnimationClip clipJump = ConfigureFbxAndGetClip(JumpFbxPath, loop: false);

            if (clipIdle == null || clipWalk == null || clipJump == null)
            {
                Debug.LogError("[HeroRabbitPlayerSetup] Missing HeroRabbit Idle/Walk/Jump FBX animation clips in Assets/PlayerModels/!");
                return;
            }

            // 2. Build AnimatorController with Idle / Walk / Sprint / Jump states
            RuntimeAnimatorController heroCtrl = BuildHeroAnimatorController(
                $"{PlayerAnimDir}/Ctrl_HeroRabbit.controller", clipIdle, clipWalk, clipJump);

            // 3. Build URP Lit Material with patterned HeroRabbit_BaseColor + Fur_NormalMap
            Material heroMat = BuildHeroRabbitMaterial($"{PlayerMatDir}/Mat_HeroRabbit.mat");

            GameObject heroPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(IdleFbxPath);
            if (heroPrefab == null)
            {
                Debug.LogError($"[HeroRabbitPlayerSetup] Could not load prefab at {IdleFbxPath}");
                return;
            }

            string originalScenePath = SceneManager.GetActiveScene().path;

            // 4. Apply to InfiniteStairsScene.unity first
            UpgradeScenePlayer("Assets/Scenes/InfiniteStairsScene.unity", heroPrefab, heroMat, heroCtrl, recalibratePortalPlatform: false);

            // 5. Apply to BrokenPortalScene.unity AND recalibrate Solution Platform (Platform_Archipelago_06) height!
            UpgradeScenePlayer("Assets/Scenes/BrokenPortalScene.unity", heroPrefab, heroMat, heroCtrl, recalibratePortalPlatform: true);

            // Re-open BrokenPortalScene (or original scene) cleanly
            if (!string.IsNullOrEmpty(originalScenePath) && originalScenePath != "Assets/Scenes/BrokenPortalScene.unity")
            {
                EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[HeroRabbitPlayerSetup] Hero Rabbit player & BrokenPortalScene portal platform calibration completed cleanly!");
        }

        private static void UpgradeScenePlayer(
            string scenePath,
            GameObject heroPrefab,
            Material heroMat,
            RuntimeAnimatorController heroCtrl,
            bool recalibratePortalPlatform)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            PlayerController pc = Object.FindAnyObjectByType<PlayerController>();
            if (pc == null)
            {
                Debug.LogWarning($"[HeroRabbitPlayerSetup] No PlayerController found in {scenePath}.");
                return;
            }

            GameObject playerObj = pc.gameObject;

            // Remove old white-box Cube_visual (and any prior HeroRabbit_Visual so repeated runs stay idempotent!)
            Transform oldCube = playerObj.transform.Find("Cube_visual");
            if (oldCube != null)
            {
                Object.DestroyImmediate(oldCube.gameObject);
            }
            Transform oldRabbit = playerObj.transform.Find("HeroRabbit_Visual");
            if (oldRabbit != null)
            {
                Object.DestroyImmediate(oldRabbit.gameObject);
            }

            // Spawn HeroRabbit_Visual cleanly at feet (local 0,0,0), facing +Z!
            GameObject rabbitVis = (GameObject)PrefabUtility.InstantiatePrefab(heroPrefab, playerObj.transform);
            rabbitVis.name = "HeroRabbit_Visual";
            rabbitVis.transform.localPosition = Vector3.zero;
            rabbitVis.transform.localRotation = Quaternion.identity;
            rabbitVis.transform.localScale = Vector3.one * RabbitVisualScale;

            foreach (Renderer r in rabbitVis.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = heroMat;
                r.sharedMaterials = mats;
            }

            Animator anim = rabbitVis.GetComponentInChildren<Animator>(true);
            if (anim == null) anim = rabbitVis.AddComponent<Animator>();
            anim.runtimeAnimatorController = heroCtrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Update CharacterController to compact Hero Rabbit dimensions (feet remain at local Y = 0!)
            CharacterController cc = playerObj.GetComponent<CharacterController>();
            if (cc != null)
            {
                cc.height = RabbitColliderHeight;
                cc.center = new Vector3(0f, RabbitColliderHeight * 0.5f, 0f);
                cc.radius = RabbitColliderRadius;
                cc.skinWidth = RabbitSkinWidth;
                cc.stepOffset = RabbitStepOffset;
                EditorUtility.SetDirty(cc);
            }

            // Lower Main Camera to Hero Rabbit eye height (0.38m local Y) & tighten nearClipPlane slightly
            Transform camT = pc.CameraTransform != null ? pc.CameraTransform : playerObj.GetComponentInChildren<Camera>(true)?.transform;
            if (camT != null)
            {
                camT.localPosition = new Vector3(0f, RabbitFirstPersonEyeLocalY, 0f);
                Camera cam = camT.GetComponent<Camera>();
                if (cam != null)
                {
                    cam.nearClipPlane = 0.1f;
                    EditorUtility.SetDirty(cam);
                }
                EditorUtility.SetDirty(camT);
            }

            // Attach / configure PlayerRabbitVisualController (drives Idle/Walk/Sprint/Jump + V-key 3rd-person toggle!)
            PlayerRabbitVisualController visCtrl = playerObj.GetComponent<PlayerRabbitVisualController>();
            if (visCtrl == null) visCtrl = playerObj.AddComponent<PlayerRabbitVisualController>();
            visCtrl.ConfigureReferences(rabbitVis.transform, anim, camT, new Vector3(0f, RabbitFirstPersonEyeLocalY, 0f));
            EditorUtility.SetDirty(visCtrl);

            // Recalibrate BrokenPortalScene's forced-perspective viewing platform height for the shorter Hero Rabbit!
            if (recalibratePortalPlatform)
            {
                RecalibrateBrokenPortalScenePortalPlatform();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log($"[HeroRabbitPlayerSetup] Upgraded Player to patterned Hero Rabbit in {scenePath} (EyeHeight={RabbitGroundedEyeHeight:F2}m).");
        }

        private static void RecalibrateBrokenPortalScenePortalPlatform()
        {
            PerspectivePortalTestLogic puzzle = Object.FindAnyObjectByType<PerspectivePortalTestLogic>();
            PerspectivePlatformGenerator gen = Object.FindAnyObjectByType<PerspectivePlatformGenerator>();

            if (puzzle == null || puzzle.solvedViewTarget == null)
            {
                Debug.LogWarning("[HeroRabbitPlayerSetup] Could not find PortalPuzzle solvedViewTarget in BrokenPortalScene.");
                return;
            }

            Vector3 solvedPos = puzzle.solvedViewTarget.position;
            float solvedYaw = puzzle.solvedViewTarget.eulerAngles.y;

            // Find the viewing platform right under solvedViewTarget (Platform_Archipelago_06 or closest matching platform)
            GameObject floatingRoot = GameObject.Find("Floating_Platforms");
            Transform solutionPlatform = null;

            if (floatingRoot != null)
            {
                Transform exactByName = floatingRoot.transform.Find("Platform_Archipelago_06");
                if (exactByName != null)
                {
                    solutionPlatform = exactByName;
                }
                else
                {
                    float bestScore = float.MaxValue;
                    for (int i = 0; i < floatingRoot.transform.childCount; i++)
                    {
                        Transform child = floatingRoot.transform.GetChild(i);
                        float horizDist = Vector2.Distance(
                            new Vector2(child.position.x, child.position.z),
                            new Vector2(solvedPos.x, solvedPos.z));
                        float yawDiff = Mathf.Abs(Mathf.DeltaAngle(child.eulerAngles.y, solvedYaw));
                        float score = horizDist + yawDiff * 0.05f;
                        if (horizDist < 2.5f && score < bestScore)
                        {
                            bestScore = score;
                            solutionPlatform = child;
                        }
                    }
                }
            }

            if (solutionPlatform != null)
            {
                float halfThickness = solutionPlatform.lossyScale.y * 0.5f;
                float newTopSurfaceY = solvedPos.y - RabbitGroundedEyeHeight;
                float newCenterY = newTopSurfaceY - halfThickness;

                Vector3 oldPos = solutionPlatform.position;
                solutionPlatform.position = new Vector3(oldPos.x, newCenterY, oldPos.z);
                EditorUtility.SetDirty(solutionPlatform);

                Debug.Log(
                    $"[HeroRabbitPlayerSetup] Recalibrated '{solutionPlatform.name}' height for shorter Hero Rabbit: " +
                    $"CenterY {oldPos.y:F4} -> {newCenterY:F4} (TopSurfaceY={newTopSurfaceY:F4}, " +
                    $"RabbitEyeY={newTopSurfaceY + RabbitGroundedEyeHeight:F4} == SolvedCamY={solvedPos.y:F4})!");
            }
            else
            {
                Debug.LogWarning("[HeroRabbitPlayerSetup] Solution viewing platform not found under Floating_Platforms!");
            }

            // Also sync PerspectivePlatformGenerator's serialized eye height fields so future regenerations match!
            if (gen != null)
            {
                SerializedObject so = new SerializedObject(gen);
                var propManual = so.FindProperty("manualEyeHeight");
                var propCalc = so.FindProperty("calculatedEyeHeight");
                if (propManual != null) propManual.floatValue = RabbitGroundedEyeHeight;
                if (propCalc != null) propCalc.floatValue = RabbitGroundedEyeHeight;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(gen);
            }
        }

        private static AnimationClip ConfigureFbxAndGetClip(string fbxPath, bool loop)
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
                        clips[i].loopTime = loop;
                        clips[i].loopPose = loop;
                    }
                    importer.clipAnimations = clips;
                }
                importer.SaveAndReimport();
            }

            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                    return clip;
            }
            return null;
        }

        private static RuntimeAnimatorController BuildHeroAnimatorController(
            string ctrlPath, AnimationClip clipIdle, AnimationClip clipWalk, AnimationClip clipJump)
        {
            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("IsSprinting", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Jump", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            AnimatorState stIdle = sm.AddState("Idle");
            stIdle.motion = clipIdle;
            stIdle.speed = 1.0f;

            AnimatorState stWalk = sm.AddState("Walk");
            stWalk.motion = clipWalk;
            stWalk.speed = 1.20f;

            AnimatorState stSprint = sm.AddState("Sprint");
            stSprint.motion = clipWalk;
            stSprint.speed = 1.85f;

            AnimatorState stJump = sm.AddState("Jump");
            stJump.motion = clipJump;
            stJump.speed = 1.25f;

            sm.defaultState = stIdle;

            // Idle <-> Walk
            var tIdleToWalk = stIdle.AddTransition(stWalk);
            tIdleToWalk.hasExitTime = false;
            tIdleToWalk.duration = 0.12f;
            tIdleToWalk.AddCondition(AnimatorConditionMode.Greater, 0.2f, "Speed");

            var tWalkToIdle = stWalk.AddTransition(stIdle);
            tWalkToIdle.hasExitTime = false;
            tWalkToIdle.duration = 0.14f;
            tWalkToIdle.AddCondition(AnimatorConditionMode.Less, 0.2f, "Speed");

            // Walk <-> Sprint
            var tWalkToSprint = stWalk.AddTransition(stSprint);
            tWalkToSprint.hasExitTime = false;
            tWalkToSprint.duration = 0.10f;
            tWalkToSprint.AddCondition(AnimatorConditionMode.If, 0f, "IsSprinting");

            var tSprintToWalk = stSprint.AddTransition(stWalk);
            tSprintToWalk.hasExitTime = false;
            tSprintToWalk.duration = 0.12f;
            tSprintToWalk.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsSprinting");

            var tSprintToIdle = stSprint.AddTransition(stIdle);
            tSprintToIdle.hasExitTime = false;
            tSprintToIdle.duration = 0.14f;
            tSprintToIdle.AddCondition(AnimatorConditionMode.Less, 0.2f, "Speed");

            // AnyState -> Jump on Jump trigger!
            var tAnyToJump = sm.AddAnyStateTransition(stJump);
            tAnyToJump.hasExitTime = false;
            tAnyToJump.canTransitionToSelf = true;
            tAnyToJump.duration = 0.06f;
            tAnyToJump.AddCondition(AnimatorConditionMode.If, 0f, "Jump");

            // Jump -> Idle / Walk / Sprint upon landing (IsGrounded == true)
            var tJumpToIdle = stJump.AddTransition(stIdle);
            tJumpToIdle.hasExitTime = false;
            tJumpToIdle.duration = 0.10f;
            tJumpToIdle.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
            tJumpToIdle.AddCondition(AnimatorConditionMode.Less, 0.2f, "Speed");

            var tJumpToWalk = stJump.AddTransition(stWalk);
            tJumpToWalk.hasExitTime = false;
            tJumpToWalk.duration = 0.10f;
            tJumpToWalk.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
            tJumpToWalk.AddCondition(AnimatorConditionMode.Greater, 0.2f, "Speed");
            tJumpToWalk.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsSprinting");

            var tJumpToSprint = stJump.AddTransition(stSprint);
            tJumpToSprint.hasExitTime = false;
            tJumpToSprint.duration = 0.10f;
            tJumpToSprint.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
            tJumpToSprint.AddCondition(AnimatorConditionMode.Greater, 0.2f, "Speed");
            tJumpToSprint.AddCondition(AnimatorConditionMode.If, 0f, "IsSprinting");

            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        private static Material BuildHeroRabbitMaterial(string matPath)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null)
            {
                m = new Material(s);
                AssetDatabase.CreateAsset(m, matPath);
            }
            else
            {
                m.shader = s;
            }

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(HeroTexPath);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);

            Texture2D nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(FurNormalPath);
            if (nrm != null)
            {
                m.SetTexture("_BumpMap", nrm);
                m.SetFloat("_BumpScale", 0.45f);
                m.EnableKeyword("_NORMALMAP");
            }

            m.SetFloat("_Smoothness", 0.18f);
            m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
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
    }
}
