using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class EyeballSpawnerSetupTool
{
    private const string EyebatPrefabPath = "Assets/External/Eyebat/Creature/Egg_Minions/eyeball/Prefab/eyebat.prefab";
    private const string EyebatTexturePath = "Assets/External/Eyebat/Creature/Egg_Minions/eyeball/Material/eyebat.png";
    private const string FlyAnimFbxPath = "Assets/External/Eyebat/Creature/Egg_Minions/eyeball/Animation/eye@fly.FBX";
    private const string AttackAnimFbxPath = "Assets/External/Eyebat/Creature/Egg_Minions/eyeball/Animation/eye@atk01.FBX";

    private const string OutputControllerPath = "Assets/Level1/Animation/EyeballSpawner.controller";
    private const string OutputMaterialPath = "Assets/Level1/Material/M_Eyebat_URP.mat";
    private const string VisualChildName = "EyeballVisual";

    [MenuItem("Tools/RabbitGame/將所有 BulletSpawner 替換為 Eyeball Monster")]
    public static void ReplaceAllBulletSpawners()
    {
        GameObject eyebatPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EyebatPrefabPath);
        if (eyebatPrefab == null)
        {
            Debug.LogError($"[EyeballSpawnerSetupTool] 找不到 Eyeball Prefab: {EyebatPrefabPath}");
            return;
        }

        AnimatorController controller = CreateOrUpdateAnimatorController();
        Material urpMaterial = CreateOrLoadUrpMaterial();

        BossBulletEmitter[] emitters = Object.FindObjectsByType<BossBulletEmitter>(FindObjectsSortMode.None);
        if (emitters.Length == 0)
        {
            Debug.LogWarning("[EyeballSpawnerSetupTool] 目前場景中沒有找到任何 BossBulletEmitter。");
            return;
        }

        int replacedCount = 0;
        foreach (BossBulletEmitter emitter in emitters)
        {
            ReplaceSingleEmitter(emitter, eyebatPrefab, controller, urpMaterial);
            replacedCount++;
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        Debug.Log($"<color=green>[EyeballSpawnerSetupTool] 已成功將 {replacedCount} 個 BulletSpawner 替換為 Eyeball Monster！請按 Ctrl+S 儲存場景。</color>");
    }

    private static void ReplaceSingleEmitter(
        BossBulletEmitter emitter,
        GameObject eyebatPrefab,
        AnimatorController controller,
        Material urpMaterial)
    {
        MeshRenderer capsuleRenderer = emitter.GetComponent<MeshRenderer>();
        if (capsuleRenderer != null)
        {
            Undo.RecordObject(capsuleRenderer, "Hide BulletSpawner MeshRenderer");
            capsuleRenderer.enabled = false;
        }

        Transform existingVisual = emitter.transform.Find(VisualChildName);
        if (existingVisual != null)
        {
            Undo.DestroyObjectImmediate(existingVisual.gameObject);
        }

        GameObject visual = PrefabUtility.InstantiatePrefab(eyebatPrefab, emitter.transform) as GameObject;
        if (visual == null)
        {
            visual = Object.Instantiate(eyebatPrefab, emitter.transform);
        }

        Undo.RegisterCreatedObjectUndo(visual, "Create EyeballVisual");
        visual.name = VisualChildName;
        visual.transform.localPosition = new Vector3(0f, -0.75f, 0f);
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = new Vector3(0.055f, 0.055f, 0.055f);

        if (urpMaterial != null)
        {
            foreach (SkinnedMeshRenderer smr in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.sharedMaterial = urpMaterial;
            }
        }

        Animator animator = visual.GetComponent<Animator>();
        if (animator == null)
        {
            animator = visual.AddComponent<Animator>();
        }
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        SerializedObject so = new SerializedObject(emitter);
        SerializedProperty animProp = so.FindProperty("modelAnimator");
        SerializedProperty rootProp = so.FindProperty("visualRoot");
        SerializedProperty triggerProp = so.FindProperty("attackTriggerName");

        if (animProp != null) animProp.objectReferenceValue = animator;
        if (rootProp != null) rootProp.objectReferenceValue = visual.transform;
        if (triggerProp != null) triggerProp.stringValue = "Attack";

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(emitter);
    }

    private static AnimatorController CreateOrUpdateAnimatorController()
    {
        string folder = Path.GetDirectoryName(OutputControllerPath);
        if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
        {
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
        }

        AnimationClip flyClip = LoadClipFromFbx(FlyAnimFbxPath);
        AnimationClip atkClip = LoadClipFromFbx(AttackAnimFbxPath);

        if (flyClip == null || atkClip == null)
        {
            Debug.LogWarning("[EyeballSpawnerSetupTool] 無法從 FBX 讀取 fly 或 atk01 動畫片段，請檢查 Animation 資料夾。");
        }

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(OutputControllerPath);
        controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine rootSm = controller.layers[0].stateMachine;

        AnimatorState flyState = rootSm.AddState("Fly");
        flyState.motion = flyClip;
        rootSm.defaultState = flyState;

        AnimatorState attackState = rootSm.AddState("Attack");
        attackState.motion = atkClip;

        AnimatorStateTransition toAttack = flyState.AddTransition(attackState);
        toAttack.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
        toAttack.hasExitTime = false;
        toAttack.duration = 0.1f;

        AnimatorStateTransition backToFly = attackState.AddTransition(flyState);
        backToFly.hasExitTime = true;
        backToFly.exitTime = 0.9f;
        backToFly.duration = 0.15f;

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static Material CreateOrLoadUrpMaterial()
    {
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(OutputMaterialPath);
        if (existing != null) return existing;

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
        {
            Debug.LogWarning("[EyeballSpawnerSetupTool] 找不到 Universal Render Pipeline/Lit Shader，將保留原本材質。");
            return null;
        }

        Material mat = new Material(urpLit);
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(EyebatTexturePath);
        if (tex != null)
        {
            mat.SetTexture("_BaseMap", tex);
        }
        mat.SetFloat("_Smoothness", 0.35f);
        mat.SetFloat("_Metallic", 0f);

        AssetDatabase.CreateAsset(mat, OutputMaterialPath);
        return mat;
    }

    private static AnimationClip LoadClipFromFbx(string assetPath)
    {
        foreach (Object obj in AssetDatabase.LoadAllAssetsAtPath(assetPath))
        {
            if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__"))
            {
                return clip;
            }
        }
        return null;
    }
}
