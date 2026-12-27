using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using MiniProject.Player;
using MiniProject.Village;

namespace MiniProject.EditorTools
{
    /// <summary>
    /// Finalizes the merged project:
    ///   1. Replaces chiikawa with the patterned Hero Rabbit (+ Idle/Walk/Sprint/Jump bridge) in Level1_Main & BossArena
    ///   2. Adds a glowing Exit Portal in BossArena leading seamlessly into BrokenPortalScene (Broken Portal)
    ///   3. Builds the standalone nighttime Rabbit Kingdom scene (Assets/Scenes/RabbitKingdom_Night.unity)
    ///      based on POLYART_Ancient Village Night with playable Hero Rabbit + 18 lively roadside Rabbit NPCs + Old King
    ///   4. Updates EditorBuildSettings with all scenes in order.
    /// </summary>
    public static class MergeAndRabbitKingdomBuilder
    {
        private const string Level1ScenePath = "Assets/Scenes/Level1_Main.unity";
        private const string BossArenaScenePath = "Assets/Scenes/BossArena.unity";
        private const string BrokenPortalScenePath = "Assets/Scenes/BrokenPortalScene.unity";
        private const string InfiniteStairsScenePath = "Assets/Scenes/InfiniteStairsScene.unity";
        private const string EndingCutsceneScenePath = "Assets/Scenes/Ending_OldKing_Cutscene.unity";
        private const string RabbitKingdomScenePath = "Assets/Scenes/RabbitKingdom_Night.unity";
        private const string SourceNightVillagePath = "Assets/External/Village/Scenes/PA_AncientVillageNight.unity";

        private const string HeroIdleFbxPath = "Assets/PlayerModels/HeroRabbit_Idle.fbx";
        private const string HeroMatPath = "Assets/PlayerModels/Materials/Mat_HeroRabbit.mat";
        private const string HeroCtrlPath = "Assets/PlayerModels/Animators/Ctrl_HeroRabbit.controller";

        private const string LevelPortalPrefabPath = "Assets/Level1/prefab/LevelPortal Variant.prefab";

        [MenuItem("Tools/Merge/Finalize Level1 Merge And Build Rabbit Kingdom")]
        public static void RunAll()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[MergeAndRabbitKingdomBuilder] Please exit Play Mode first.");
                return;
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            GameObject heroPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HeroIdleFbxPath);
            Material heroMat = AssetDatabase.LoadAssetAtPath<Material>(HeroMatPath);
            RuntimeAnimatorController heroCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(HeroCtrlPath);

            if (heroPrefab == null || heroMat == null || heroCtrl == null)
            {
                Debug.LogError("[MergeAndRabbitKingdomBuilder] Missing HeroRabbit assets in Assets/PlayerModels/!");
                return;
            }

            // 1. Upgrade Level1_Main.unity with Hero Rabbit
            UpgradeLevel1Scene(Level1ScenePath, heroPrefab, heroMat, heroCtrl, addExitPortalToBrokenPortalScene: false);

            // 2. Upgrade BossArena.unity with Hero Rabbit + Exit Portal -> BrokenPortalScene
            UpgradeLevel1Scene(BossArenaScenePath, heroPrefab, heroMat, heroCtrl, addExitPortalToBrokenPortalScene: true);

            // 3. Build standalone nighttime Rabbit Kingdom scene
            BuildRabbitKingdomNightScene(heroPrefab, heroMat, heroCtrl);

            // 4. Update EditorBuildSettings cleanly
            UpdateBuildSettings();

            AssetDatabase.SaveAssets();
            Debug.Log("[MergeAndRabbitKingdomBuilder] All merged scenes, BossArena exit portal, RabbitKingdom_Night, and Build Settings updated cleanly!");
        }

        private static void UpgradeLevel1Scene(
            string scenePath,
            GameObject heroPrefab,
            Material heroMat,
            RuntimeAnimatorController heroCtrl,
            bool addExitPortalToBrokenPortalScene)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            PlayerCubeMovement playerMove = Object.FindAnyObjectByType<PlayerCubeMovement>();
            if (playerMove != null)
            {
                GameObject playerObj = playerMove.gameObject;

                // Remove old chiikawa visual (and any prior HeroRabbit_Visual for idempotency)
                for (int i = playerObj.transform.childCount - 1; i >= 0; i--)
                {
                    Transform ch = playerObj.transform.GetChild(i);
                    if (ch.name.ToLower().Contains("chiikawa") || ch.name == "HeroRabbit_Visual")
                    {
                        Object.DestroyImmediate(ch.gameObject);
                    }
                }

                // Compute exact local floor offset from CapsuleCollider so paws rest flush on ground
                CapsuleCollider cap = playerObj.GetComponent<CapsuleCollider>();
                float localFootY = cap != null ? (cap.center.y - cap.height * 0.5f) : -0.486f;

                GameObject rabbitVis = (GameObject)PrefabUtility.InstantiatePrefab(heroPrefab, playerObj.transform);
                rabbitVis.name = "HeroRabbit_Visual";
                rabbitVis.transform.localPosition = new Vector3(0f, localFootY, 0f);
                rabbitVis.transform.localRotation = Quaternion.identity;
                rabbitVis.transform.localScale = Vector3.one * 1.08f;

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

                Level1HeroRabbitBridge bridge = playerObj.GetComponent<Level1HeroRabbitBridge>();
                if (bridge == null) bridge = playerObj.AddComponent<Level1HeroRabbitBridge>();
                bridge.Configure(rabbitVis.transform, anim);
                EditorUtility.SetDirty(bridge);
            }
            else
            {
                Debug.LogWarning($"[MergeAndRabbitKingdomBuilder] No PlayerCubeMovement found in {scenePath}.");
            }

            // In BossArena, ensure there is a glowing Exit Portal leading cleanly to BrokenPortalScene (Broken Portal)!
            if (addExitPortalToBrokenPortalScene)
            {
                GameObject existingExit = GameObject.Find("BossArena_ExitPortal_To_BrokenPortal");
                if (existingExit != null)
                    Object.DestroyImmediate(existingExit);

                Vector3 portalPos = new Vector3(0f, 0.25f, 24f);
                if (Physics.Raycast(new Vector3(0f, 30f, 24f), Vector3.down, out RaycastHit hit, 80f, ~0, QueryTriggerInteraction.Ignore))
                {
                    portalPos = hit.point + Vector3.up * 0.15f;
                }

                GameObject portalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LevelPortalPrefabPath);
                GameObject portalObj;
                if (portalPrefab != null)
                {
                    portalObj = (GameObject)PrefabUtility.InstantiatePrefab(portalPrefab);
                    portalObj.name = "BossArena_ExitPortal_To_BrokenPortal";
                    portalObj.transform.position = portalPos;
                    portalObj.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                }
                else
                {
                    portalObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    portalObj.name = "BossArena_ExitPortal_To_BrokenPortal";
                    portalObj.transform.position = portalPos + Vector3.up * 1.2f;
                    portalObj.transform.localScale = new Vector3(2.8f, 1.2f, 2.8f);
                    portalObj.GetComponent<Collider>().isTrigger = true;
                }

                GamePortal gp = portalObj.GetComponentInChildren<GamePortal>(true);
                if (gp == null) gp = portalObj.AddComponent<GamePortal>();
                SerializedObject so = new SerializedObject(gp);
                var modeProp = so.FindProperty("portalMode");
                var sceneProp = so.FindProperty("targetSceneName");
                if (modeProp != null) modeProp.enumValueIndex = (int)GamePortal.PortalMode.LoadScene;
                if (sceneProp != null) sceneProp.stringValue = "BrokenPortalScene";
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(gp);

                // Add a clear cyan beacon light so the exit portal stands out across BossArena
                GameObject lightObj = new GameObject("ExitPortal_BeaconLight");
                lightObj.transform.SetParent(portalObj.transform, false);
                lightObj.transform.localPosition = new Vector3(0f, 2.4f, 0f);
                Light l = lightObj.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.25f, 0.92f, 1.0f);
                l.intensity = 12f;
                l.range = 16f;

                Debug.Log($"[MergeAndRabbitKingdomBuilder] Added BossArena_ExitPortal_To_BrokenPortal at {portalPos} -> BrokenPortalScene.");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log($"[MergeAndRabbitKingdomBuilder] Saved {scenePath} cleanly.");
        }

        private static void BuildRabbitKingdomNightScene(
            GameObject heroPrefab,
            Material heroMat,
            RuntimeAnimatorController heroCtrl)
        {
            // Open PA_AncientVillageNight and immediately save as standalone RabbitKingdom_Night.unity (original untouched!)
            Scene scene = EditorSceneManager.OpenScene(SourceNightVillagePath, OpenSceneMode.Single);
            EditorSceneManager.SaveScene(scene, RabbitKingdomScenePath);
            scene = EditorSceneManager.OpenScene(RabbitKingdomScenePath, OpenSceneMode.Single);

            // 1. Disable static demo preview camera so our Hero Rabbit Player camera takes over
            GameObject demoCam = GameObject.Find("Camera");
            if (demoCam != null)
            {
                demoCam.SetActive(false);
            }

            // 2. Enhance night atmosphere subtly with gentle moonlit fog for depth
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.035f, 0.06f, 0.13f, 1f);
            RenderSettings.fogDensity = 0.0045f;

            // 3. Spawn playable Hero Rabbit Player inside the bamboo pavilion entrance looking down the lantern-lit village avenue!
            GameObject existingPlayer = GameObject.Find("Player");
            if (existingPlayer != null) Object.DestroyImmediate(existingPlayer);

            Vector3 spawnPos = SnapToGround(new Vector3(41.5f, 50f, 0f), 44.2f) + Vector3.up * 0.06f;
            GameObject playerObj = new GameObject("Player");
            playerObj.tag = "Player";
            playerObj.transform.position = spawnPos;
            playerObj.transform.rotation = Quaternion.Euler(0f, 270f, 0f); // Facing -X down the lantern-lit village road!

            CharacterController cc = playerObj.AddComponent<CharacterController>();
            cc.height = 0.90f;
            cc.center = new Vector3(0f, 0.45f, 0f);
            cc.radius = 0.32f;
            cc.skinWidth = 0.05f;
            cc.stepOffset = 0.40f;

            // Main Camera child at Hero Rabbit eye height (with V-key 3rd-person toggle!)
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            camObj.transform.SetParent(playerObj.transform, false);
            camObj.transform.localPosition = new Vector3(0f, 0.38f, 0f);
            camObj.transform.localRotation = Quaternion.identity;
            Camera cam = camObj.AddComponent<Camera>();
            cam.fieldOfView = 55f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 600f;
            camObj.AddComponent<AudioListener>();

            // Patterned Hero Rabbit visual child
            GameObject rabbitVis = (GameObject)PrefabUtility.InstantiatePrefab(heroPrefab, playerObj.transform);
            rabbitVis.name = "HeroRabbit_Visual";
            rabbitVis.transform.localPosition = Vector3.zero;
            rabbitVis.transform.localRotation = Quaternion.identity;
            rabbitVis.transform.localScale = Vector3.one * 0.90f;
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

            PlayerController pc = playerObj.AddComponent<PlayerController>();
            SerializedObject pcSo = new SerializedObject(pc);
            var camProp = pcSo.FindProperty("cameraTransform");
            if (camProp != null) camProp.objectReferenceValue = camObj.transform;
            pcSo.ApplyModifiedPropertiesWithoutUndo();

            PlayerRabbitVisualController visCtrl = playerObj.AddComponent<PlayerRabbitVisualController>();
            visCtrl.ConfigureReferences(rabbitVis.transform, anim, camObj.transform, new Vector3(0f, 0.38f, 0f));

            // 4. Populate the nighttime Rabbit Kingdom streets & lantern plaza with 18 diverse Rabbit NPCs + the Old King!
            GameObject existingNpcs = GameObject.Find("RabbitKingdom_NPCs");
            if (existingNpcs != null) Object.DestroyImmediate(existingNpcs);

            GameObject npcsRoot = new GameObject("RabbitKingdom_NPCs");

            GameObject prefRun = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CutsceneAssets/Models/Rabbit_Run.fbx");
            GameObject prefHealthy = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AnimationModels/Rabbit_Healthy.fbx");
            GameObject prefOldKing = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CutsceneAssets/Models/OldKing_Rabbit.fbx");
            RuntimeAnimatorController ctrlStroll = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/CutsceneAssets/Animators/Ctrl_Rabbit_Run.controller");

            Material[] npcPalette =
            {
                AssetDatabase.LoadAssetAtPath<Material>("Assets/CutsceneAssets/Materials/Mat_Rabbit_Healthy.mat"),
                AssetDatabase.LoadAssetAtPath<Material>("Assets/CutsceneAssets/Materials/Mat_Rabbit_Brown.mat"),
                AssetDatabase.LoadAssetAtPath<Material>("Assets/CutsceneAssets/Materials/Mat_Rabbit_Tan.mat"),
                AssetDatabase.LoadAssetAtPath<Material>("Assets/CutsceneAssets/Materials/Mat_Rabbit_Grey.mat"),
                AssetDatabase.LoadAssetAtPath<Material>("Assets/CutsceneAssets/Materials/Mat_Rabbit_Dark.mat"),
                AssetDatabase.LoadAssetAtPath<Material>("Assets/CutsceneAssets/Materials/Mat_Rabbit_Cinnamon.mat"),
            };

            // 4A. Old King Rabbit presiding over the glowing lantern plaza (around X=15, Z=2.2)
            if (prefOldKing != null)
            {
                Vector3 kingPos = SnapToGround(new Vector3(15.2f, 52f, 2.2f), 44.0f);
                GameObject kingObj = (GameObject)PrefabUtility.InstantiatePrefab(prefOldKing, npcsRoot.transform);
                kingObj.name = "NPC_OldKing_Rabbit";
                kingObj.transform.position = kingPos;
                kingObj.transform.rotation = Quaternion.Euler(0f, 115f, 0f);
                kingObj.transform.localScale = Vector3.one * 1.12f;

                Material matKingFur = AssetDatabase.LoadAssetAtPath<Material>("Assets/CutsceneAssets/Materials/Mat_OldKing_Fur.mat");
                Material matKingCrown = AssetDatabase.LoadAssetAtPath<Material>("Assets/CutsceneAssets/Materials/Mat_OldKing_Crown.mat");
                Material matKingBeard = AssetDatabase.LoadAssetAtPath<Material>("Assets/CutsceneAssets/Materials/Mat_OldKing_Beard.mat");
                foreach (Renderer r in kingObj.GetComponentsInChildren<Renderer>(true))
                {
                    string rn = r.gameObject.name;
                    Material target = matKingFur;
                    if (rn.Contains("Crown")) target = matKingCrown;
                    else if (rn.Contains("Beard") || rn.Contains("Mustache") || rn.Contains("Eyebrow") || rn.Contains("Hair") || rn.Contains("Brow")) target = matKingBeard;
                    if (target != null)
                    {
                        Material[] mats = new Material[r.sharedMaterials.Length];
                        for (int i = 0; i < mats.Length; i++) mats[i] = target;
                        r.sharedMaterials = mats;
                    }
                }
                VillageRabbitNpc kingNpc = kingObj.AddComponent<VillageRabbitNpc>();
                kingNpc.behavior = VillageNpcBehavior.IdleLookAround;
                kingNpc.phaseOffset = 0.5f;

                // Soft warm lantern light right beside the Old King so he glows warmly at night
                AddWarmLanternLight("Plaza_King_WarmGlow", npcsRoot.transform, kingPos + new Vector3(0.6f, 1.8f, -0.6f), 4.5f, 9f);
            }

            // 4B. 6 Roadside Strolling Rabbit NPCs walking along village avenues & near houses!
            var patrolRoutes = new (Vector3 a, Vector3 b, float spd, float scale, int matIdx)[]
            {
                (new Vector3(31.0f, 52f,  2.3f), new Vector3(19.5f, 52f,  2.6f), 1.15f, 0.92f, 1),
                (new Vector3(20.0f, 52f, -2.5f), new Vector3(32.5f, 52f, -2.2f), 1.05f, 0.86f, 2),
                (new Vector3(26.0f, 52f,  9.5f), new Vector3(33.5f, 52f, 12.2f), 0.95f, 0.78f, 0),
                (new Vector3(13.5f, 52f, -6.5f), new Vector3(16.5f, 52f, -18.5f), 1.00f, 0.96f, 3),
                (new Vector3(28.5f, 52f, -4.8f), new Vector3(18.0f, 52f, -6.2f), 0.90f, 0.72f, 5),
                (new Vector3(64.0f, 36f, -2.5f), new Vector3(72.5f, 36f, -8.0f), 1.10f, 0.90f, 4),
            };
            for (int i = 0; i < patrolRoutes.Length; i++)
            {
                var rt = patrolRoutes[i];
                Vector3 pa = SnapToGround(rt.a, 44.0f);
                Vector3 pb = SnapToGround(rt.b, 44.0f);
                GameObject npcObj = SpawnVillageNpc(
                    $"NPC_Rabbit_Stroller_{i + 1:00}",
                    prefRun != null ? prefRun : prefHealthy,
                    npcsRoot.transform,
                    pa,
                    Quaternion.LookRotation((pb - pa).normalized, Vector3.up),
                    rt.scale,
                    npcPalette[rt.matIdx % npcPalette.Length],
                    ctrlStroll);
                VillageRabbitNpc npc = npcObj.AddComponent<VillageRabbitNpc>();
                npc.behavior = VillageNpcBehavior.RoadsidePatrol;
                npc.waypointA = pa;
                npc.waypointB = pb;
                npc.strollSpeed = rt.spd;
                npc.pauseDuration = 1.6f + (i % 3) * 0.7f;
                npc.phaseOffset = i * 1.1f;
            }

            // 4C. 4 Cozy Roadside Chatting Pairs (8 rabbits chatting under the night lanterns!)
            var chatPairs = new (Vector3 p1, Vector3 p2, float s1, float s2, int m1, int m2)[]
            {
                (new Vector3(33.2f, 52f,  2.8f), new Vector3(32.1f, 52f,  3.1f), 0.95f, 0.85f, 0, 2),
                (new Vector3(25.2f, 52f, -2.9f), new Vector3(24.1f, 52f, -2.4f), 0.90f, 0.74f, 3, 5),
                (new Vector3(21.5f, 52f,  3.5f), new Vector3(20.6f, 52f,  2.8f), 1.00f, 0.88f, 1, 0),
                (new Vector3(27.8f, 52f, 11.8f), new Vector3(28.9f, 52f, 11.4f), 0.92f, 0.82f, 4, 2),
            };
            for (int i = 0; i < chatPairs.Length; i++)
            {
                var cp = chatPairs[i];
                Vector3 g1 = SnapToGround(cp.p1, 44.0f);
                Vector3 g2 = SnapToGround(cp.p2, 44.0f);
                GameObject n1 = SpawnVillageNpc($"NPC_Rabbit_Chat_{i + 1}A", prefHealthy, npcsRoot.transform, g1, Quaternion.LookRotation((g2 - g1).normalized), cp.s1, npcPalette[cp.m1 % npcPalette.Length], null);
                GameObject n2 = SpawnVillageNpc($"NPC_Rabbit_Chat_{i + 1}B", prefHealthy, npcsRoot.transform, g2, Quaternion.LookRotation((g1 - g2).normalized), cp.s2, npcPalette[cp.m2 % npcPalette.Length], null);
                VillageRabbitNpc c1 = n1.AddComponent<VillageRabbitNpc>();
                c1.behavior = VillageNpcBehavior.ChattingPair;
                c1.chatPartner = n2.transform;
                c1.phaseOffset = i * 0.9f;
                VillageRabbitNpc c2 = n2.AddComponent<VillageRabbitNpc>();
                c2.behavior = VillageNpcBehavior.ChattingPair;
                c2.chatPartner = n1.transform;
                c2.phaseOffset = i * 0.9f + 1.5f;

                // Subtle warm roadside firefly/lantern pool light over each chatting group
                AddWarmLanternLight($"Roadside_LanternGlow_{i + 1}", npcsRoot.transform, (g1 + g2) * 0.5f + Vector3.up * 1.4f, 3.2f, 7.5f);
            }

            // 4D. 4 Relaxed Roadside Villagers admiring the night village
            var idleSpots = new (Vector3 pos, float yaw, float scale, int matIdx)[]
            {
                (new Vector3(36.0f, 52f, -2.1f),  45f, 0.84f, 5),
                (new Vector3(17.2f, 52f, -1.8f), 120f, 0.96f, 0),
                (new Vector3(11.8f, 52f,  2.8f), 155f, 0.70f, 2),
                (new Vector3(17.5f, 52f, -21.0f), 25f, 0.94f, 1),
            };
            for (int i = 0; i < idleSpots.Length; i++)
            {
                var id = idleSpots[i];
                Vector3 gp = SnapToGround(id.pos, 44.0f);
                GameObject n = SpawnVillageNpc($"NPC_Rabbit_Villager_{i + 1:00}", prefHealthy, npcsRoot.transform, gp, Quaternion.Euler(0f, id.yaw, 0f), id.scale, npcPalette[id.matIdx % npcPalette.Length], null);
                VillageRabbitNpc v = n.AddComponent<VillageRabbitNpc>();
                v.behavior = VillageNpcBehavior.IdleLookAround;
                v.phaseOffset = i * 1.3f;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, RabbitKingdomScenePath);
            Debug.Log($"[MergeAndRabbitKingdomBuilder] Built standalone night Rabbit Kingdom at {RabbitKingdomScenePath} with Hero Rabbit + 19 Rabbit NPCs!");
        }

        private static GameObject SpawnVillageNpc(
            string name,
            GameObject prefab,
            Transform parent,
            Vector3 pos,
            Quaternion rot,
            float scale,
            Material mat,
            RuntimeAnimatorController ctrl)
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

            if (ctrl != null)
            {
                Animator a = inst.GetComponentInChildren<Animator>(true);
                if (a == null) a = inst.AddComponent<Animator>();
                a.runtimeAnimatorController = ctrl;
                a.applyRootMotion = false;
                a.speed = 0.9f;
            }

            return inst;
        }

        private static Vector3 SnapToGround(Vector3 probePos, float fallbackY)
        {
            if (Physics.Raycast(probePos, Vector3.down, out RaycastHit hit, 80f, ~0, QueryTriggerInteraction.Ignore))
            {
                return hit.point;
            }
            Terrain activeTerrain = Terrain.activeTerrain;
            if (activeTerrain != null)
            {
                float ty = activeTerrain.SampleHeight(probePos) + activeTerrain.transform.position.y;
                return new Vector3(probePos.x, ty, probePos.z);
            }
            return new Vector3(probePos.x, fallbackY, probePos.z);
        }

        private static void AddWarmLanternLight(string name, Transform parent, Vector3 pos, float intensity, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.72f, 0.36f);
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        private static void UpdateBuildSettings()
        {
            string[] orderedPaths =
            {
                Level1ScenePath,
                BossArenaScenePath,
                BrokenPortalScenePath,
                InfiniteStairsScenePath,
                EndingCutsceneScenePath,
                RabbitKingdomScenePath
            };

            List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene>();
            foreach (string p in orderedPaths)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(p) != null)
                {
                    list.Add(new EditorBuildSettingsScene(p, true));
                }
            }
            EditorBuildSettings.scenes = list.ToArray();
            Debug.Log($"[MergeAndRabbitKingdomBuilder] Updated EditorBuildSettings with {list.Count} scenes.");
        }
    }
}
