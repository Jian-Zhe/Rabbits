using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using MiniProject.Audio;
using MiniProject.Portals;

namespace MiniProject.EditorTools
{
    /// <summary>
    /// Level 2-2 & Level 2-1 Polish Builder:
    /// 1. InfiniteStairsScene (Level 2-2):
    ///    - Updates BGM volume (level2-2 = 0.62) and inspiration volume (0.30)
    ///    - Rebuilds Tower_Walls & Tower_Pillars with exact 4-fold 90-degree symmetry around the staircase center
    ///      and exact vertical period H_tp (= floor3.y - floor0.y ≈ 3.873m) so brick patterns NEVER shift on teleport!
    ///    - Aligns Directional Light straight down (90, 0, 0) for 90-degree lighting invariance
    ///    - Aligns Bot / Top layers to Mid X/Z & exact H_loop spacing, and stacks an extra full lower layer
    ///      (Penrose_Stair_base_lower + 4 torches + 4 rune stones) so descending has zero lighting/depth pop!
    /// 2. BrokenPortalScene (Level 2-1):
    ///    - Configures Level_Fog_Controller (~1-2 platform visibility) and clears fog gently on Platform_Archipelago_06
    ///    - Provides menu item to attach StealthPlatformTeleporter to any selected platform with one click.
    /// </summary>
    public static class Level2PolishBuilder
    {
        private const string BrokenPortalScenePath = "Assets/Scenes/BrokenPortalScene.unity";
        private const string InfiniteStairsPath = "Assets/Scenes/InfiniteStairsScene.unity";
        private const string TorchFireAudioPath = "Assets/Audio/torch_fire.wav";
        private const string Bgm22Path = "Assets/Audio/level2-2.wav";
        private const string InspirationPath = "Assets/Audio/inspiration.wav";

        [MenuItem("Tools/Level2/Run Level 2-1 Fog And Level 2-2 Seamless Polish")]
        public static void RunAllPolish()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[Level2PolishBuilder] Please exit Play Mode first.");
                return;
            }

            string prevScene = SceneManager.GetActiveScene().path;
            PolishInfiniteStairsScene();
            PolishBrokenPortalSceneFog();

            if (!string.IsNullOrEmpty(prevScene))
            {
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[Level2PolishBuilder] Level 2-2 seamless walls/lower-layer/audio & Level 2-1 fog setup complete!");
        }

        [MenuItem("Tools/Level2/Add Stealth Teleporter To Selected Platform")]
        public static void AddStealthTeleporterToSelection()
        {
            GameObject selected = Selection.activeGameObject;
            if (selected == null)
            {
                EditorUtility.DisplayDialog("請先選擇平台", "請在 Hierarchy 或 Scene 視窗中點選一個平台物件，再執行此選單。", "了解");
                return;
            }

            StealthPlatformTeleporter tp = selected.GetComponent<StealthPlatformTeleporter>();
            if (tp == null)
            {
                tp = Undo.AddComponent<StealthPlatformTeleporter>(selected);
            }

            if (Object.FindAnyObjectByType<LevelFogController>() == null)
            {
                GameObject fogObj = new GameObject("Level_Fog_Controller");
                Undo.RegisterCreatedObjectUndo(fogObj, "Create Level Fog Controller");
                fogObj.AddComponent<LevelFogController>();
            }

            EditorUtility.SetDirty(tp);
            Selection.activeGameObject = selected;
            Debug.Log($"[Level2PolishBuilder] 已在 '{selected.name}' 加入 StealthPlatformTeleporter！請在 Inspector 將目標平台拖入 Destination Platform 並調整霧氣密度／半徑。");
        }

        private static void PolishInfiniteStairsScene()
        {
            Scene scene = EditorSceneManager.OpenScene(InfiniteStairsPath, OpenSceneMode.Single);

            GameObject midStair = GameObject.Find("Penrose_Stair");
            GameObject botStair = GameObject.Find("Penrose_Stair_base");
            GameObject topStair = GameObject.Find("Penrose_Stair_base (1)");
            if (midStair == null || botStair == null || topStair == null)
            {
                Debug.LogError("[Level2PolishBuilder] Could not find Penrose_Stair / base layers in InfiniteStairsScene!");
                return;
            }

            Transform f0 = midStair.transform.Find("floor0");
            Transform f1 = midStair.transform.Find("floor");
            Transform f2 = midStair.transform.Find("floor2");
            Transform f3 = midStair.transform.Find("floor3");
            if (f0 == null || f1 == null || f2 == null || f3 == null)
            {
                Debug.LogError("[Level2PolishBuilder] Missing floor0..floor3 under Penrose_Stair!");
                return;
            }

            // 1. Exact staircase rotation center & vertical periods
            Vector3 avgFloor = (f0.position + f1.position + f2.position + f3.position) * 0.25f;
            float centerX = avgFloor.x;
            float centerZ = avgFloor.z;
            float hTeleport = Mathf.Abs(f3.position.y - f0.position.y); // Exact 3-flight vertical teleport jump (~3.873m)
            float hLoop = hTeleport * 4f / 3f;                          // Exact 4-flight full layer height (~5.164m)

            // 2. Align Bot & Top stair layers cleanly to Mid X/Z & exact +/- hLoop
            Vector3 midPos = midStair.transform.position;
            botStair.transform.position = new Vector3(midPos.x, midPos.y - hLoop, midPos.z);
            topStair.transform.position = new Vector3(midPos.x, midPos.y + hLoop, midPos.z);
            EditorUtility.SetDirty(botStair.transform);
            EditorUtility.SetDirty(topStair.transform);

            // 3. Create or update extra lower stair layer: Penrose_Stair_base_lower (at Mid - 2 * hLoop)
            GameObject lower2Stair = GameObject.Find("Penrose_Stair_base_lower");
            if (lower2Stair == null)
            {
                lower2Stair = Object.Instantiate(botStair);
                lower2Stair.name = "Penrose_Stair_base_lower";
                // Remove any teleporters from the deeper visual layer
                foreach (var tp in lower2Stair.GetComponentsInChildren<PenroseStairTeleporter>(true))
                {
                    Object.DestroyImmediate(tp);
                }
            }
            lower2Stair.transform.position = new Vector3(midPos.x, midPos.y - 2f * hLoop, midPos.z);
            lower2Stair.transform.rotation = botStair.transform.rotation;
            lower2Stair.transform.localScale = botStair.transform.localScale;
            EditorUtility.SetDirty(lower2Stair);

            // 4. Rebuild Tower_Walls & Tower_Pillars with EXACT 4-fold 90° symmetry around (centerX, centerZ)
            //    and EXACT vertical repeat period = hTeleport (~3.873m) so wall bricks NEVER shift on teleport!
            RebuildSeamlessTowerGeometry(centerX, centerZ, hTeleport, f0.position.y);

            // 5. Align Torches & RuneStones across all 4 layers (Lower2, Bot, Mid, Top)
            RebuildFourLayerProps(hLoop);

            // 6. Directional Light straight top-down (90, 0, 0) so lighting is 100% symmetric under 90° teleports
            GameObject dlObj = GameObject.Find("Directional Light");
            if (dlObj != null)
            {
                dlObj.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                EditorUtility.SetDirty(dlObj.transform);
            }

            // 7. Update Footprint Puzzle mirrorLayersBelow = 2 & exact loopVerticalHeight & inspiration volume = 0.30
            PenroseFootprintPuzzle fp = Object.FindAnyObjectByType<PenroseFootprintPuzzle>();
            if (fp != null)
            {
                SerializedObject so = new SerializedObject(fp);
                SerializedProperty mirrorBelow = so.FindProperty("mirrorLayersBelow");
                if (mirrorBelow != null) mirrorBelow.intValue = 2;
                SerializedProperty loopH = so.FindProperty("loopVerticalHeight");
                if (loopH != null) loopH.floatValue = hLoop;
                so.ApplyModifiedPropertiesWithoutUndo();

                AudioClip inspClip = AssetDatabase.LoadAssetAtPath<AudioClip>(InspirationPath);
                if (inspClip != null)
                {
                    fp.ConfigureInspirationBgm(inspClip, crossfadeSeconds: 3.0f, targetVolume: 0.30f);
                }
                EditorUtility.SetDirty(fp);
            }

            // 8. Update Level 2-2 BGM volume -> 0.62 (louder)
            LevelBgmPlayer bgm = Object.FindAnyObjectByType<LevelBgmPlayer>();
            AudioClip clip22 = AssetDatabase.LoadAssetAtPath<AudioClip>(Bgm22Path);
            if (bgm != null && clip22 != null)
            {
                bgm.Configure(clip22, targetVolume: 0.62f, gapSeconds: 6.0f, fadeSeconds: 1.2f);
                EditorUtility.SetDirty(bgm);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, InfiniteStairsPath);
            Debug.Log($"[Level2PolishBuilder] InfiniteStairsScene polished! Center=({centerX:F3}, {centerZ:F3}), H_tp={hTeleport:F3}m, H_loop={hLoop:F3}m, Lower2 layer + 4-fold symmetric walls rebuilt, BGM=0.62, inspiration=0.30.");
        }

        private static void RebuildSeamlessTowerGeometry(float centerX, float centerZ, float tierHeight, float anchorY)
        {
            GameObject wallsRoot = GameObject.Find("Tower_Walls");
            GameObject pillarsRoot = GameObject.Find("Tower_Pillars");
            GameObject collidersRoot = GameObject.Find("Tower_Wall_Colliders");
            if (wallsRoot == null || pillarsRoot == null) return;

            // Capture templates from existing wall & pillar children before rebuilding
            GameObject wallTemplate = wallsRoot.transform.childCount > 0 ? Object.Instantiate(wallsRoot.transform.GetChild(0).gameObject) : null;
            GameObject pillarTemplate = pillarsRoot.transform.childCount > 0 ? Object.Instantiate(pillarsRoot.transform.GetChild(0).gameObject) : null;
            if (wallTemplate == null || pillarTemplate == null)
            {
                if (wallTemplate != null) Object.DestroyImmediate(wallTemplate);
                if (pillarTemplate != null) Object.DestroyImmediate(pillarTemplate);
                return;
            }

            // Clear old asymmetric walls & pillars
            for (int i = wallsRoot.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(wallsRoot.transform.GetChild(i).gameObject);
            for (int i = pillarsRoot.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(pillarsRoot.transform.GetChild(i).gameObject);

            float halfW = 4.0f; // 8m x 8m tower (two 4m Wall_A panels per side)
            float scaleY = tierHeight / 4.0f; // Wall_A & Pillar_A native height = 4.0m -> scaled to exact H_tp (~3.873m)

            // Stack tiers cleanly from well below Lower2 (-14m) up to well above Top (+24m)
            int minTier = -5;
            int maxTier = 5;
            float baseY = anchorY; // Align tier seam cleanly with floor0 Y

            for (int k = minTier; k <= maxTier; k++)
            {
                float y = baseY + k * tierHeight;

                // 4-fold 90° rotationally identical walls around (centerX, centerZ):
                // Wall_A local mesh spans X:[0..+4], Y:[0..+4], Z:[-0.1..+0.1]
                // North (rotY=0°, +X -> +X): (-4,+4) and (0,+4)
                SpawnTile(wallTemplate, wallsRoot.transform, $"Wall_N1_T{k}", new Vector3(centerX - halfW, y, centerZ + halfW), 0f, scaleY);
                SpawnTile(wallTemplate, wallsRoot.transform, $"Wall_N2_T{k}", new Vector3(centerX, y, centerZ + halfW), 0f, scaleY);

                // East (rotY=90°, +X -> -Z): (+4,+4) and (+4,0)
                SpawnTile(wallTemplate, wallsRoot.transform, $"Wall_E1_T{k}", new Vector3(centerX + halfW, y, centerZ + halfW), 90f, scaleY);
                SpawnTile(wallTemplate, wallsRoot.transform, $"Wall_E2_T{k}", new Vector3(centerX + halfW, y, centerZ), 90f, scaleY);

                // South (rotY=180°, +X -> -X): (+4,-4) and (0,-4)
                SpawnTile(wallTemplate, wallsRoot.transform, $"Wall_S1_T{k}", new Vector3(centerX + halfW, y, centerZ - halfW), 180f, scaleY);
                SpawnTile(wallTemplate, wallsRoot.transform, $"Wall_S2_T{k}", new Vector3(centerX, y, centerZ - halfW), 180f, scaleY);

                // West (rotY=270°, +X -> +Z): (-4,-4) and (-4,0)
                SpawnTile(wallTemplate, wallsRoot.transform, $"Wall_W1_T{k}", new Vector3(centerX - halfW, y, centerZ - halfW), 270f, scaleY);
                SpawnTile(wallTemplate, wallsRoot.transform, $"Wall_W2_T{k}", new Vector3(centerX - halfW, y, centerZ), 270f, scaleY);

                // 4-fold 90° rotationally identical corner pillars
                SpawnTile(pillarTemplate, pillarsRoot.transform, $"Pillar_NW_T{k}", new Vector3(centerX - halfW, y, centerZ + halfW), 0f, scaleY);
                SpawnTile(pillarTemplate, pillarsRoot.transform, $"Pillar_NE_T{k}", new Vector3(centerX + halfW, y, centerZ + halfW), 90f, scaleY);
                SpawnTile(pillarTemplate, pillarsRoot.transform, $"Pillar_SE_T{k}", new Vector3(centerX + halfW, y, centerZ - halfW), 180f, scaleY);
                SpawnTile(pillarTemplate, pillarsRoot.transform, $"Pillar_SW_T{k}", new Vector3(centerX - halfW, y, centerZ - halfW), 270f, scaleY);
            }

            Object.DestroyImmediate(wallTemplate);
            Object.DestroyImmediate(pillarTemplate);

            // Re-center outer wall colliders on exact tower center and extend vertically to cover Lower2
            if (collidersRoot != null)
            {
                float colMidY = baseY;
                float colH = (maxTier - minTier + 2) * tierHeight;
                SetWallCollider(collidersRoot.transform.Find("Tower_Collider_West"), new Vector3(centerX - halfW - 0.15f, colMidY, centerZ), new Vector3(0.4f, colH, 8.6f));
                SetWallCollider(collidersRoot.transform.Find("Tower_Collider_East"), new Vector3(centerX + halfW + 0.15f, colMidY, centerZ), new Vector3(0.4f, colH, 8.6f));
                SetWallCollider(collidersRoot.transform.Find("Tower_Collider_South"), new Vector3(centerX, colMidY, centerZ - halfW - 0.15f), new Vector3(8.6f, colH, 0.4f));
                SetWallCollider(collidersRoot.transform.Find("Tower_Collider_North"), new Vector3(centerX, colMidY, centerZ + halfW + 0.15f), new Vector3(8.6f, colH, 0.4f));
            }
        }

        private static void SpawnTile(GameObject template, Transform parent, string name, Vector3 pos, float rotY, float scaleY)
        {
            GameObject go = Object.Instantiate(template, parent);
            go.name = name;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
            go.transform.localScale = new Vector3(1f, scaleY, 1f);
            EditorUtility.SetDirty(go);
        }

        private static void SetWallCollider(Transform t, Vector3 pos, Vector3 boxSize)
        {
            if (t == null) return;
            t.position = pos;
            BoxCollider bc = t.GetComponent<BoxCollider>();
            if (bc != null)
            {
                bc.center = Vector3.zero;
                bc.size = boxSize;
                EditorUtility.SetDirty(bc);
            }
            EditorUtility.SetDirty(t);
        }

        private static void RebuildFourLayerProps(float hLoop)
        {
            AudioClip torchClip = AssetDatabase.LoadAssetAtPath<AudioClip>(TorchFireAudioPath);

            // Torches: clone & align Lower2, Bot, Top from Mid's 4 canonical torches
            GameObject torchesRoot = GameObject.Find("Tower_Torches");
            if (torchesRoot != null)
            {
                RebuildLayeredGroup(torchesRoot.transform, "StairTorch_Mid_", new (string prefix, float yOffset)[]
                {
                    ("StairTorch_Lower2_", -2f * hLoop),
                    ("StairTorch_Bot_", -1f * hLoop),
                    ("StairTorch_Top_", 1f * hLoop),
                }, torchClip);
            }

            // RuneStones: clone & align Lower2, Bot, Top from Mid's 4 canonical rune stones
            GameObject runesRoot = GameObject.Find("Tower_RuneStones");
            if (runesRoot != null)
            {
                RebuildLayeredGroup(runesRoot.transform, "RuneStone_Mid_", new (string prefix, float yOffset)[]
                {
                    ("RuneStone_Lower2_", -2f * hLoop),
                    ("RuneStone_Bot_", -1f * hLoop),
                    ("RuneStone_Top_", 1f * hLoop),
                }, null);
            }
        }

        private static void RebuildLayeredGroup(
            Transform root,
            string midPrefix,
            (string prefix, float yOffset)[] targetLayers,
            AudioClip optionalTorchClip)
        {
            List<Transform> midItems = new List<Transform>();
            List<GameObject> toDestroy = new List<GameObject>();

            for (int i = 0; i < root.childCount; i++)
            {
                Transform ch = root.GetChild(i);
                if (ch.name.StartsWith(midPrefix))
                    midItems.Add(ch);
                else
                    toDestroy.Add(ch.gameObject);
            }

            if (midItems.Count == 0) return;

            for (int i = 0; i < toDestroy.Count; i++)
                Object.DestroyImmediate(toDestroy[i]);

            foreach (var layer in targetLayers)
            {
                foreach (Transform mid in midItems)
                {
                    string suffix = mid.name.Substring(midPrefix.Length);
                    GameObject copy = Object.Instantiate(mid.gameObject, root);
                    copy.name = layer.prefix + suffix;
                    copy.transform.position = mid.position + Vector3.up * layer.yOffset;
                    copy.transform.rotation = mid.rotation;
                    copy.transform.localScale = mid.localScale;

                    if (optionalTorchClip != null)
                    {
                        DungeonTorchLight dtl = copy.GetComponentInChildren<DungeonTorchLight>(true);
                        if (dtl != null)
                        {
                            TorchFireAudio tfa = dtl.GetComponent<TorchFireAudio>();
                            if (tfa == null) tfa = dtl.gameObject.AddComponent<TorchFireAudio>();
                            tfa.Configure(optionalTorchClip, targetVolume: 0.65f, minDist: 1.0f, maxDist: 7.5f);
                            EditorUtility.SetDirty(tfa);
                        }
                    }
                    EditorUtility.SetDirty(copy);
                }
            }
        }

        private static void PolishBrokenPortalSceneFog()
        {
            Scene scene = EditorSceneManager.OpenScene(BrokenPortalScenePath, OpenSceneMode.Single);

            // 1. Ensure Level_Fog_Controller exists with ~1-2 platform visibility
            GameObject fogObj = GameObject.Find("Level_Fog_Controller");
            if (fogObj == null)
                fogObj = new GameObject("Level_Fog_Controller");

            LevelFogController fogCtrl = fogObj.GetComponent<LevelFogController>();
            if (fogCtrl == null) fogCtrl = fogObj.AddComponent<LevelFogController>();

            Color mistColor = new Color(0.86f, 0.90f, 0.96f, 1f);
            fogCtrl.ConfigureBaseFog(
                FogMode.ExponentialSquared,
                mistColor,
                density: 0.115f,
                startDistance: 2.5f,
                endDistance: 13.0f,
                blendSpeed: 3.2f);
            EditorUtility.SetDirty(fogCtrl);

            // 2. Add gentle fog-clearing zone on Platform_Archipelago_06 so the forced-perspective Broken Portal is clearly visible from the solution spot!
            GameObject solPlat = GameObject.Find("Platform_Archipelago_06");
            if (solPlat != null)
            {
                FogDensityZone clearZone = solPlat.GetComponent<FogDensityZone>();
                if (clearZone == null) clearZone = solPlat.AddComponent<FogDensityZone>();
                clearZone.Configure(
                    innerRad: 2.2f,
                    outerRad: 4.8f,
                    density: 0.026f,
                    startDist: 4.0f,
                    endDist: 38.0f,
                    zonePriority: 25);
                EditorUtility.SetDirty(clearZone);
            }

            // 3. Sync RenderSettings, soft misty Ambient Light & Camera background color in editor view too
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = mistColor;
            RenderSettings.fogDensity = 0.115f;
            RenderSettings.fogStartDistance = 2.5f;
            RenderSettings.fogEndDistance = 13.0f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.32f, 0.36f, 0.42f, 1f);

            Camera mainCam = Camera.main;
            if (mainCam != null && mainCam.clearFlags == CameraClearFlags.SolidColor)
            {
                mainCam.backgroundColor = mistColor;
                EditorUtility.SetDirty(mainCam);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, BrokenPortalScenePath);
            Debug.Log("[Level2PolishBuilder] BrokenPortalScene (Level 2-1) mist configured (~1-2 platforms visibility) + Platform_Archipelago_06 reveal zone ready!");
        }
    }
}
