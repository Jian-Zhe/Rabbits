using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using MiniProject.Player;

namespace MiniProject.EditorTools
{
    /// <summary>
    /// 1. Organizes Assets/ and renames bulky third-party asset folders into short clean paths under Assets/External/
    ///    using AssetDatabase.MoveAsset (preserving 100% of .meta GUID references!).
    /// 2. Syncs Level 2 (BrokenPortalScene, InfiniteStairsScene), RabbitKingdom_Night, and BossArena character SFX
    ///    with Level 1's exact AudioClips (walk, run, jump) and mutes noisy walking/landing thuds.
    /// </summary>
    public static class OrganizeAndSyncAudioTool
    {
        private const string WalkClipPath = "Assets/Level1/Audio/フローリングの上を歩く2.mp3";
        private const string RunClipPath = "Assets/Level1/Audio/畳の上を走る.mp3";
        private const string SlowClipPath = "Assets/Level1/Audio/雨で濡れた道路を歩く.mp3";
        private const string JumpClipPath = "Assets/Audio/jump.wav";
        private const string DashClipPath = "Assets/Level1/Audio/高速移動.mp3";

        [MenuItem("Tools/Project/Organize Folders And Sync Level2 Audio")]
        public static void RunAll()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[OrganizeAndSyncAudioTool] Please exit Play Mode first.");
                return;
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 1. Organize third-party asset packs under Assets/External/ with crisp short names (preserves ALL GUIDs!)
            EnsureFolder("Assets/External");
            SafeMoveAsset("Assets/Happy Little Trees - Free nature pack by Nebula", "Assets/External/Nature");
            SafeMoveAsset("Assets/POLYART_Ancient Village", "Assets/External/Village");
            SafeMoveAsset("Assets/DungeonModularPack", "Assets/External/Dungeon");
            SafeMoveAsset("Assets/JMO Assets", "Assets/External/WarFX");
            SafeMoveAsset("Assets/TAZO_3D_C", "Assets/External/Eyebat");

            // 2. Tidy up loose root models & portal shaders/materials into organized subfolders (preserves ALL GUIDs!)
            EnsureFolder("Assets/Models/Props");
            SafeMoveAsset("Assets/blockboss.fbx", "Assets/Models/Props/blockboss.fbx");
            SafeMoveAsset("Assets/Infinity_Staircase.fbx", "Assets/Models/Props/Infinity_Staircase.fbx");
            SafeMoveAsset("Assets/portal.fbx", "Assets/Models/Props/portal.fbx");
            SafeMoveAsset("Assets/TheImpossible2.fbx", "Assets/Models/Props/TheImpossible2.fbx");

            EnsureFolder("Assets/Materials/Portal");
            SafeMoveAsset("Assets/M_portal.mat", "Assets/Materials/Portal/M_portal.mat");
            SafeMoveAsset("Assets/M_portal_activated.mat", "Assets/Materials/Portal/M_portal_activated.mat");
            SafeMoveAsset("Assets/M_portal_gold.mat", "Assets/Materials/Portal/M_portal_gold.mat");
            SafeMoveAsset("Assets/Portal_shader.shadergraph", "Assets/Materials/Portal/Portal_shader.shadergraph");
            SafeMoveAsset("Assets/Portal_shader_2.shadergraph", "Assets/Materials/Portal/Portal_shader_2.shadergraph");

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 3. Sync Level 2 + RabbitKingdom + BossArena character SFX with Level 1!
            AudioClip walkClip = AssetDatabase.LoadAssetAtPath<AudioClip>(WalkClipPath);
            AudioClip runClip = AssetDatabase.LoadAssetAtPath<AudioClip>(RunClipPath);
            AudioClip slowClip = AssetDatabase.LoadAssetAtPath<AudioClip>(SlowClipPath);
            AudioClip jumpClip = AssetDatabase.LoadAssetAtPath<AudioClip>(JumpClipPath);
            AudioClip dashClip = AssetDatabase.LoadAssetAtPath<AudioClip>(DashClipPath);

            if (walkClip == null || runClip == null || jumpClip == null)
            {
                Debug.LogError("[OrganizeAndSyncAudioTool] Could not load Level 1 audio clips from Assets/Level1/Audio/!");
                return;
            }

            string originalScene = SceneManager.GetActiveScene().path;

            SyncCharacterControllerScene("Assets/Scenes/BrokenPortalScene.unity", walkClip, runClip, jumpClip);
            SyncCharacterControllerScene("Assets/Scenes/InfiniteStairsScene.unity", walkClip, runClip, jumpClip);
            SyncCharacterControllerScene("Assets/Scenes/RabbitKingdom_Night.unity", walkClip, runClip, jumpClip);
            SyncBossArenaAudio("Assets/Scenes/BossArena.unity", walkClip, runClip, slowClip, jumpClip, dashClip);

            if (!string.IsNullOrEmpty(originalScene) && AssetDatabase.LoadAssetAtPath<SceneAsset>(originalScene) != null)
            {
                EditorSceneManager.OpenScene(originalScene, OpenSceneMode.Single);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[OrganizeAndSyncAudioTool] Folders reorganized & Level 2 / RabbitKingdom / BossArena character SFX synced with Level 1!");
        }

        private static void SyncCharacterControllerScene(string scenePath, AudioClip walkClip, AudioClip runClip, AudioClip jumpClip)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null) return;

            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            PlayerController pc = Object.FindAnyObjectByType<PlayerController>();
            if (pc != null)
            {
                CharacterVfxSfxController vfx = pc.GetComponent<CharacterVfxSfxController>();
                if (vfx == null) vfx = pc.gameObject.AddComponent<CharacterVfxSfxController>();
                vfx.ConfigureSyncedAudio(walkClip, runClip, jumpClip, enableLandSfx: true, enableJumpSfx: false);
                EditorUtility.SetDirty(vfx);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log($"[OrganizeAndSyncAudioTool] Synced Level 1 character SFX on {scenePath} (land SFX muted).");
        }

        private static void SyncBossArenaAudio(string scenePath, AudioClip walkClip, AudioClip runClip, AudioClip slowClip, AudioClip jumpClip, AudioClip dashClip)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null) return;

            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            PlayerCubeMovement l1 = Object.FindAnyObjectByType<PlayerCubeMovement>();
            if (l1 != null)
            {
                AudioSource[] sources = l1.GetComponents<AudioSource>();
                AudioSource moveSrc = sources.Length > 0 ? sources[0] : l1.gameObject.AddComponent<AudioSource>();
                AudioSource sfxSrc = sources.Length > 1 ? sources[1] : l1.gameObject.AddComponent<AudioSource>();
                moveSrc.playOnAwake = false; moveSrc.loop = true; moveSrc.spatialBlend = 0f;
                sfxSrc.playOnAwake = false; sfxSrc.loop = false; sfxSrc.spatialBlend = 0f;

                SerializedObject so = new SerializedObject(l1);
                SetObjProp(so, "movementAudioSource", moveSrc);
                SetObjProp(so, "sfxAudioSource", sfxSrc);
                SetObjProp(so, "walkAudioClip", walkClip);
                SetObjProp(so, "runAudioClip", runClip);
                SetObjProp(so, "slowWalkAudioClip", slowClip);
                SetObjProp(so, "jumpAudioClip", jumpClip);
                SetObjProp(so, "dashAudioClip", dashClip);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(l1);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log($"[OrganizeAndSyncAudioTool] Synced Level 1 character SFX on {scenePath}.");
        }

        private static void SetObjProp(SerializedObject so, string propName, Object val)
        {
            var p = so.FindProperty(propName);
            if (p != null) p.objectReferenceValue = val;
        }

        private static void SafeMoveAsset(string oldPath, string newPath)
        {
            if (!AssetDatabase.IsValidFolder(oldPath) && AssetDatabase.LoadAssetAtPath<Object>(oldPath) == null)
                return;
            if (AssetDatabase.IsValidFolder(newPath) || AssetDatabase.LoadAssetAtPath<Object>(newPath) != null)
                return;

            string err = AssetDatabase.MoveAsset(oldPath, newPath);
            if (!string.IsNullOrEmpty(err))
                Debug.LogWarning($"[OrganizeAndSyncAudioTool] MoveAsset({oldPath} -> {newPath}): {err}");
            else
                Debug.Log($"[OrganizeAndSyncAudioTool] Moved {oldPath} -> {newPath}");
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
