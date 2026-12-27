using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using MiniProject.Player;

namespace MiniProject.EditorTools
{
    /// <summary>
    /// Configures import settings for HeroRabbit_StrafeLeft / StrafeRight / WalkBack FBXs
    /// and upgrades Assets/PlayerModels/Animators/Ctrl_HeroRabbit.controller IN-PLACE (preserving GUID)
    /// to a smooth 2D Freeform Directional Blend Tree (Idle / Walk / Sprint / WalkBack / StrafeLeft / StrafeRight)
    /// with cushioned crossfade transitions into and out of Jump.
    /// </summary>
    public static class HeroRabbitStrafeAnimatorBuilder
    {
        private const string IdleFbxPath        = "Assets/PlayerModels/HeroRabbit_Idle.fbx";
        private const string WalkFbxPath        = "Assets/PlayerModels/HeroRabbit_Walk.fbx";
        private const string JumpFbxPath        = "Assets/PlayerModels/HeroRabbit_Jump.fbx";
        private const string FallFbxPath        = "Assets/PlayerModels/HeroRabbit_Fall.fbx";
        private const string StrafeLeftFbxPath  = "Assets/PlayerModels/HeroRabbit_StrafeLeft.fbx";
        private const string StrafeRightFbxPath = "Assets/PlayerModels/HeroRabbit_StrafeRight.fbx";
        private const string WalkBackFbxPath    = "Assets/PlayerModels/HeroRabbit_WalkBack.fbx";
        private const string MorphableFbxPath   = "Assets/PlayerModels/HeroRabbit_Morphable.fbx";
        private const string HeroMatPath        = "Assets/PlayerModels/Materials/Mat_HeroRabbit.mat";
        private const string ControllerPath     = "Assets/PlayerModels/Animators/Ctrl_HeroRabbit.controller";

        [MenuItem("Tools/Hero Rabbit/Upgrade Animator With Smooth 2D Strafe Blend Tree")]
        public static void UpgradeController()
        {
            // 1. Configure Morphable hero & all FBX animation clips cleanly
            ConfigureMorphableHeroFbx(MorphableFbxPath);
            Avatar morphAvatar = LoadAvatarFromFbx(MorphableFbxPath);
            Avatar idleAvatar = morphAvatar != null ? morphAvatar : LoadAvatarFromFbx(IdleFbxPath);
            ConfigureLoopingFbx(StrafeLeftFbxPath, "StrafeLeft", idleAvatar);
            ConfigureLoopingFbx(StrafeRightFbxPath, "StrafeRight", idleAvatar);
            ConfigureLoopingFbx(WalkBackFbxPath, "WalkBack", idleAvatar);
            ConfigureLoopingFbx(FallFbxPath, "FallLoop", idleAvatar);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            AnimationClip rawIdle         = LoadClip(IdleFbxPath);
            AnimationClip rawWalk         = LoadClip(WalkFbxPath);
            AnimationClip rawJump         = LoadClip(JumpFbxPath);
            AnimationClip rawFall         = LoadClip(FallFbxPath);
            AnimationClip rawStrafeLeft   = LoadClip(StrafeLeftFbxPath);
            AnimationClip rawStrafeRight  = LoadClip(StrafeRightFbxPath);
            AnimationClip rawWalkBack     = LoadClip(WalkBackFbxPath);

            if (rawIdle == null || rawWalk == null || rawJump == null || rawStrafeLeft == null || rawStrafeRight == null)
            {
                Debug.LogError($"[HeroRabbitStrafeAnimatorBuilder] Missing clips! Idle={rawIdle}, Walk={rawWalk}, Jump={rawJump}, StrafeL={rawStrafeLeft}, StrafeR={rawStrafeRight}");
                return;
            }

            // Detect HeroRabbit_Morphable's exact Root_M_02 unit scale (~0.134m vs old ~13.4cm)
            float targetRootY = DetectPrefabRootBoneY(MorphableFbxPath, 0.1342f);

            // Extract ALL 7 clips normalized to HeroRabbit_Morphable's exact rig bone scale so ZERO animations ever jump 100x!
            AnimationClip clipIdle        = ExtractNormalizedAnimClip(rawIdle,        "Assets/PlayerModels/Animators/Anim_HeroRabbit_Idle.anim",        targetRootY, loop: true);
            AnimationClip clipWalk        = ExtractNormalizedAnimClip(rawWalk,        "Assets/PlayerModels/Animators/Anim_HeroRabbit_Walk.anim",        targetRootY, loop: true);
            AnimationClip clipJump        = ExtractNormalizedAnimClip(rawJump,        "Assets/PlayerModels/Animators/Anim_HeroRabbit_Jump.anim",        targetRootY, loop: false);
            AnimationClip clipStrafeLeft  = ExtractNormalizedAnimClip(rawStrafeLeft,  "Assets/PlayerModels/Animators/Anim_HeroRabbit_StrafeLeft.anim",  targetRootY, loop: true);
            AnimationClip clipStrafeRight = ExtractNormalizedAnimClip(rawStrafeRight, "Assets/PlayerModels/Animators/Anim_HeroRabbit_StrafeRight.anim", targetRootY, loop: true);
            AnimationClip clipWalkBack    = rawWalkBack != null
                ? ExtractNormalizedAnimClip(rawWalkBack, "Assets/PlayerModels/Animators/Anim_HeroRabbit_WalkBack.anim", targetRootY, loop: true)
                : clipWalk;
            AnimationClip clipFall        = rawFall != null
                ? ExtractNormalizedAnimClip(rawFall, "Assets/PlayerModels/Animators/Anim_HeroRabbit_Fall.anim", targetRootY, loop: true)
                : clipJump;

            // 2. Load existing controller IN-PLACE so its asset GUID & all scene references stay 100% intact!
            AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (ctrl == null)
            {
                ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            }

            // Clear old parameters & states cleanly
            for (int i = ctrl.parameters.Length - 1; i >= 0; i--)
                ctrl.RemoveParameter(i);

            ctrl.AddParameter("MoveX", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("MoveY", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("VerticalVelocity", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("IsSprinting", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Jump", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            foreach (var tr in sm.anyStateTransitions)
                sm.RemoveAnyStateTransition(tr);
            foreach (var st in sm.states)
                sm.RemoveState(st.state);

            // Remove any stale sub-asset BlendTrees from prior builds
            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(ControllerPath);
            foreach (Object sub in subAssets)
            {
                if (sub is BlendTree)
                    Object.DestroyImmediate(sub, true);
            }

            // 3. Build 2D Freeform Directional Locomotion Blend Tree (silky smooth omnidirectional transitions!)
            BlendTree locoTree = new BlendTree
            {
                name = "Locomotion_2D_BlendTree",
                blendType = BlendTreeType.FreeformDirectional2D,
                blendParameter = "MoveX",
                blendParameterY = "MoveY",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(locoTree, ctrl);

            // Center Idle + Cardinal Walk / Sprint / StrafeLeft / StrafeRight / WalkBack
            AddChildMotion(locoTree, clipIdle,        new Vector2( 0.0f,  0.0f), 1.00f);
            AddChildMotion(locoTree, clipWalk,        new Vector2( 0.0f,  1.0f), 1.22f);
            AddChildMotion(locoTree, clipWalk,        new Vector2( 0.0f,  1.6f), 1.85f);
            AddChildMotion(locoTree, clipWalkBack,    new Vector2( 0.0f, -1.0f), 1.05f);
            AddChildMotion(locoTree, clipStrafeLeft,  new Vector2(-1.0f,  0.0f), 1.25f);
            AddChildMotion(locoTree, clipStrafeLeft,  new Vector2(-1.6f,  0.0f), 1.78f);
            AddChildMotion(locoTree, clipStrafeRight, new Vector2( 1.0f,  0.0f), 1.25f);
            AddChildMotion(locoTree, clipStrafeRight, new Vector2( 1.6f,  0.0f), 1.78f);

            // Diagonal helper motions so W+A / W+D / S+A / S+D blend effortlessly with zero dead zones!
            AddChildMotion(locoTree, clipStrafeLeft,  new Vector2(-0.72f,  0.72f), 1.28f);
            AddChildMotion(locoTree, clipStrafeRight, new Vector2( 0.72f,  0.72f), 1.28f);

            AnimatorState locoState = sm.AddState("Locomotion", new Vector3(280f, 80f, 0f));
            locoState.motion = locoTree;
            locoState.speed = 1.0f;
            sm.defaultState = locoState;

            // 4. Jump & Fall states with ultra-smooth crossfade transitions
            AnimatorState jumpState = sm.AddState("Jump", new Vector3(240f, 220f, 0f));
            jumpState.motion = clipJump;
            jumpState.speed = 1.20f;

            AnimatorState fallState = sm.AddState("Fall", new Vector3(500f, 220f, 0f));
            fallState.motion = clipFall;
            fallState.speed = 1.15f;

            // AnyState -> Jump on Jump trigger (snappy 0.08s blend, interruptible)
            AnimatorStateTransition anyToJump = sm.AddAnyStateTransition(jumpState);
            anyToJump.AddCondition(AnimatorConditionMode.If, 0f, "Jump");
            anyToJump.hasExitTime = false;
            anyToJump.hasFixedDuration = true;
            anyToJump.duration = 0.08f;
            anyToJump.canTransitionToSelf = true;
            anyToJump.interruptionSource = TransitionInterruptionSource.Destination;

            // Jump -> Fall when descending past apex (VerticalVelocity < -1.2)
            AnimatorStateTransition jumpToFall = jumpState.AddTransition(fallState);
            jumpToFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGrounded");
            jumpToFall.AddCondition(AnimatorConditionMode.Less, -1.2f, "VerticalVelocity");
            jumpToFall.hasExitTime = false;
            jumpToFall.hasFixedDuration = true;
            jumpToFall.duration = 0.16f;
            jumpToFall.interruptionSource = TransitionInterruptionSource.Destination;

            // Locomotion -> Fall when stepping/falling off an edge (IsGrounded == false && VerticalVelocity < -1.8)
            AnimatorStateTransition locoToFall = locoState.AddTransition(fallState);
            locoToFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGrounded");
            locoToFall.AddCondition(AnimatorConditionMode.Less, -1.8f, "VerticalVelocity");
            locoToFall.hasExitTime = false;
            locoToFall.hasFixedDuration = true;
            locoToFall.duration = 0.14f;
            locoToFall.interruptionSource = TransitionInterruptionSource.Destination;

            // Fall -> Locomotion on landing (cushioned 0.18s blend directly into current MoveX/MoveY!)
            AnimatorStateTransition fallToLoco = fallState.AddTransition(locoState);
            fallToLoco.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
            fallToLoco.hasExitTime = false;
            fallToLoco.hasFixedDuration = true;
            fallToLoco.duration = 0.18f;
            fallToLoco.interruptionSource = TransitionInterruptionSource.Destination;

            // Jump -> Locomotion on landing directly from short hop
            AnimatorStateTransition jumpToLoco = jumpState.AddTransition(locoState);
            jumpToLoco.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
            jumpToLoco.hasExitTime = false;
            jumpToLoco.hasFixedDuration = true;
            jumpToLoco.duration = 0.16f;
            jumpToLoco.interruptionSource = TransitionInterruptionSource.Destination;

            // Jump -> Fall safety if Jump clip nears end while still airborne
            AnimatorStateTransition jumpEndToFall = jumpState.AddTransition(fallState);
            jumpEndToFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGrounded");
            jumpEndToFall.hasExitTime = true;
            jumpEndToFall.exitTime = 0.85f;
            jumpEndToFall.hasFixedDuration = true;
            jumpEndToFall.duration = 0.16f;
            jumpEndToFall.interruptionSource = TransitionInterruptionSource.Destination;

            EditorUtility.SetDirty(locoTree);
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            Debug.Log("[HeroRabbitStrafeAnimatorBuilder] Upgraded Ctrl_HeroRabbit.controller with 2D Strafe BlendTree + Fall state!");
        }

        [MenuItem("Tools/Hero Rabbit/Upgrade All Playable Scenes To Morphable Long-Tail Hero Rabbit")]
        public static void UpgradeAllScenesToMorphableLongTail()
        {
            GameObject morphPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MorphableFbxPath);
            Material heroMat = AssetDatabase.LoadAssetAtPath<Material>(HeroMatPath);
            RuntimeAnimatorController heroCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);

            if (morphPrefab == null || heroMat == null || heroCtrl == null)
            {
                Debug.LogError("[HeroRabbitStrafeAnimatorBuilder] Missing HeroRabbit_Morphable.fbx / Mat_HeroRabbit / Ctrl_HeroRabbit!");
                return;
            }

            string[] scenes =
            {
                "Assets/Scenes/Level1_Main.unity",
                "Assets/Scenes/BossArena.unity",
                "Assets/Scenes/RabbitKingdom_Night.unity",
                "Assets/Scenes/BrokenPortalScene.unity",
                "Assets/Scenes/InfiniteStairsScene.unity",
                "Assets/Scenes/AltarSanctuary.unity"
            };

            foreach (string sPath in scenes)
            {
                if (!System.IO.File.Exists(sPath)) continue;
                Scene sc = EditorSceneManager.OpenScene(sPath, OpenSceneMode.Single);

                Transform playerRoot = null;
                var l2 = Object.FindAnyObjectByType<PlayerController>();
                var l1 = Object.FindAnyObjectByType<PlayerCubeMovement>();
                if (l2 != null) playerRoot = l2.transform;
                else if (l1 != null) playerRoot = l1.transform;
                if (playerRoot == null) continue;

                Transform oldVis = playerRoot.Find("HeroRabbit_Visual");
                Vector3 localPos = oldVis != null ? oldVis.localPosition : Vector3.zero;
                Quaternion localRot = oldVis != null ? oldVis.localRotation : Quaternion.identity;
                Vector3 localScale = oldVis != null ? oldVis.localScale : (l1 != null ? Vector3.one * 1.08f : Vector3.one * 0.90f);
                if (oldVis != null) Object.DestroyImmediate(oldVis.gameObject);

                GameObject newVis = (GameObject)PrefabUtility.InstantiatePrefab(morphPrefab, playerRoot);
                newVis.name = "HeroRabbit_Visual";
                newVis.transform.localPosition = localPos;
                newVis.transform.localRotation = localRot;
                newVis.transform.localScale = localScale;

                foreach (Renderer r in newVis.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] ms = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int i = 0; i < ms.Length; i++) ms[i] = heroMat;
                    r.sharedMaterials = ms;
                }

                Animator anim = newVis.GetComponentInChildren<Animator>(true);
                if (anim == null) anim = newVis.AddComponent<Animator>();
                anim.runtimeAnimatorController = heroCtrl;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                var visCtrl = playerRoot.GetComponent<PlayerRabbitVisualController>();
                if (visCtrl != null)
                {
                    Transform camT = l2 != null && l2.CameraTransform != null ? l2.CameraTransform : playerRoot.Find("Main Camera");
                    visCtrl.ConfigureReferences(newVis.transform, anim, camT, visCtrl.FirstPersonCamLocalPos);
                    EditorUtility.SetDirty(visCtrl);
                }

                var l1Bridge = playerRoot.GetComponent<Level1HeroRabbitBridge>();
                if (l1Bridge != null)
                {
                    l1Bridge.Configure(newVis.transform, anim);
                    EditorUtility.SetDirty(l1Bridge);
                }

                if (playerRoot.GetComponent<HeroRabbitTailMorphController>() == null)
                    playerRoot.gameObject.AddComponent<HeroRabbitTailMorphController>();

                EditorSceneManager.MarkSceneDirty(sc);
                EditorSceneManager.SaveScene(sc, sPath);
                Debug.Log($"[HeroRabbitStrafeAnimatorBuilder] Upgraded {sPath} protagonist to HeroRabbit_Morphable (Long Tail + BlendShape)!");
            }
        }

        private static void ConfigureMorphableHeroFbx(string fbxPath)
        {
            ModelImporter mi = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (mi == null) return;
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importBlendShapes = true;
            mi.importBlendShapeNormals = ModelImporterNormals.Calculate;
            mi.importAnimation = false;
            mi.SaveAndReimport();
        }

        private static float DetectPrefabRootBoneY(string fbxPath, float fallback)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (prefab != null)
            {
                Transform r2 = prefab.transform.Find("HeroRabbit/_rootJoint/FourthGreen_01/Root_M_02");
                if (r2 != null && Mathf.Abs(r2.localPosition.y) > 0.001f)
                    return Mathf.Abs(r2.localPosition.y);
            }
            return fallback;
        }

        private static void AddChildMotion(BlendTree tree, Motion motion, Vector2 pos, float timeScale)
        {
            tree.AddChild(motion, pos);
            ChildMotion[] children = tree.children;
            int idx = children.Length - 1;
            children[idx].timeScale = timeScale;
            tree.children = children;
        }

        private static Avatar LoadAvatarFromFbx(string fbxPath)
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is Avatar av) return av;
            }
            return null;
        }

        private static void ConfigureLoopingFbx(string fbxPath, string clipName, Avatar sourceAvatar)
        {
            ModelImporter mi = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (mi == null)
            {
                Debug.LogWarning($"[HeroRabbitStrafeAnimatorBuilder] ModelImporter not found for {fbxPath}");
                return;
            }

            mi.animationType = ModelImporterAnimationType.Generic;
            if (sourceAvatar != null)
            {
                mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                mi.sourceAvatar = sourceAvatar;
            }
            mi.importAnimation = true;
            mi.resampleCurves = true;

            ModelImporterClipAnimation[] clips = mi.defaultClipAnimations;
            if (clips != null && clips.Length > 0)
            {
                for (int i = 0; i < clips.Length; i++)
                {
                    clips[i].name = clipName;
                    clips[i].loopTime = true;
                    clips[i].loopPose = true;
                    clips[i].cycleOffset = 0f;
                }
                mi.clipAnimations = clips;
            }

            mi.SaveAndReimport();
        }

        private static AnimationClip ExtractNormalizedAnimClip(AnimationClip srcClip, string dstAssetPath, float targetRootY, bool loop)
        {
            AnimationClip dst = AssetDatabase.LoadAssetAtPath<AnimationClip>(dstAssetPath);
            if (dst == null)
            {
                dst = new AnimationClip();
                AssetDatabase.CreateAsset(dst, dstAssetPath);
            }
            else
            {
                dst.ClearCurves();
            }

            dst.frameRate = srcClip.frameRate;

            // Automatically normalize Root_M_02 position scale (cm ~13.4 vs m ~0.134) to match targetRootY!
            float rootPosScale = 1f;
            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(srcClip);
            for (int i = 0; i < bindings.Length; i++)
            {
                var b = bindings[i];
                if (b.path.EndsWith("Root_M_02") && b.propertyName == "m_LocalPosition.y")
                {
                    AnimationCurve c = AnimationUtility.GetEditorCurve(srcClip, b);
                    if (c != null && c.length > 0)
                    {
                        float srcY = Mathf.Abs(c.keys[0].value);
                        if (srcY > 2.0f && targetRootY < 1.0f)
                            rootPosScale = 0.01f;
                        else if (srcY > 0.01f && srcY < 1.5f && targetRootY > 2.0f)
                            rootPosScale = 100f;
                    }
                    break;
                }
            }

            for (int i = 0; i < bindings.Length; i++)
            {
                var b = bindings[i];
                // Skip armature root object curves (HeroRabbit) so prefab's exact transform stays untouched!
                if (b.path == "HeroRabbit" || string.IsNullOrEmpty(b.path))
                    continue;

                bool isRotation = b.propertyName.StartsWith("m_LocalRotation");
                bool isRootPos  = b.path.EndsWith("Root_M_02") && b.propertyName.StartsWith("m_LocalPosition");

                if (!isRotation && !isRootPos)
                    continue;

                AnimationCurve srcCurve = AnimationUtility.GetEditorCurve(srcClip, b);
                if (srcCurve == null) continue;

                AnimationCurve newCurve = new AnimationCurve();
                Keyframe[] keys = srcCurve.keys;
                for (int k = 0; k < keys.Length; k++)
                {
                    Keyframe kf = keys[k];
                    if (isRootPos && !Mathf.Approximately(rootPosScale, 1f))
                    {
                        kf.value *= rootPosScale;
                        kf.inTangent *= rootPosScale;
                        kf.outTangent *= rootPosScale;
                    }
                    newCurve.AddKey(kf);
                }
                AnimationUtility.SetEditorCurve(dst, b, newCurve);
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(dst);
            settings.loopTime = loop;
            settings.loopBlend = loop;
            settings.cycleOffset = 0f;
            AnimationUtility.SetAnimationClipSettings(dst, settings);

            EditorUtility.SetDirty(dst);
            return dst;
        }

        private static AnimationClip LoadClip(string fbxPath)
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                    return clip;
            }
            return null;
        }
    }
}
