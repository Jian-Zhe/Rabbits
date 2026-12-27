using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using MiniProject.Altar;
using MiniProject.Player;
using MiniProject.Village;

namespace MiniProject.EditorTools
{
    /// <summary>
    /// End-to-end builder for:
    ///   1. Altar URP materials (from Assets/Models/Props/Altar/Textures/)
    ///   2. Assets/Scenes/AltarSanctuary.unity (Dungeon sanctuary hall, near-white lighting, Altar prop, Hero Rabbit)
    ///   3. BossArena.unity exit portal -> AltarSanctuary + finer Level 1 jump particles
    ///   4. Level1_Main.unity finer jump particles
    ///   5. RabbitKingdom_Night.unity VillageDialogueManager + Minimap-visible Portal -> BrokenPortalScene (Level 2-1)
    ///   6. EditorBuildSettings registration
    /// </summary>
    public static class AltarAndFlowBuilder
    {
        private const string ArmillarySplitFbxPath  = "Assets/Models/Props/ArmillarySphere/ArmillarySphere_Split.fbx";
        private const string ArmillaryPickupFbxPath = "Assets/Models/Props/ArmillarySphere/Armillary_KingRing_Pickup.fbx";
        private const string ArmillaryTexDir        = "Assets/Models/Props/ArmillarySphere/Textures";
        private const string ArmillaryMatDir        = "Assets/Models/Props/ArmillarySphere/Materials";
        private const string AltarMatDir            = "Assets/Models/Props/Altar/Materials";
        private const string AltarScenePath         = "Assets/Scenes/AltarSanctuary.unity";
        private const string BossArenaScenePath     = "Assets/Scenes/BossArena.unity";
        private const string Level1ScenePath        = "Assets/Scenes/Level1_Main.unity";
        private const string RabbitKingdomScenePath = "Assets/Scenes/RabbitKingdom_Night.unity";

        private const string DungeonPrefabDir = "Assets/External/Dungeon/Prefabs";
        private const string HeroMorphFbxPath = "Assets/PlayerModels/HeroRabbit_Morphable.fbx";
        private const string HeroIdleFbxPath  = "Assets/PlayerModels/HeroRabbit_Idle.fbx";
        private const string HeroMatPath      = "Assets/PlayerModels/Materials/Mat_HeroRabbit.mat";
        private const string HeroCtrlPath     = "Assets/PlayerModels/Animators/Ctrl_HeroRabbit.controller";
        private const string LevelPortalPrefabPath = "Assets/Level1/prefab/LevelPortal Variant.prefab";

        [MenuItem("Tools/Altar & Story Flow/Rebuild Altar Sanctuary Scene Only")]
        public static void RebuildAltarSceneOnly()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[AltarAndFlowBuilder] Please exit Play Mode first.");
                return;
            }
            Material armillaryMat = BuildArmillaryMaterial();
            BuildAltarSanctuaryScene(armillaryMat);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Altar & Story Flow/Build Altar Sanctuary And Update All Scenes")]
        public static void BuildAll()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[AltarAndFlowBuilder] Please exit Play Mode first.");
                return;
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 1. Prepare Armillary Sphere PBR URP material
            Material armillaryMat = BuildArmillaryMaterial();

            // 2. Build AltarSanctuary.unity with Armillary Sphere, loose King Ring, 3-tier dynamic decor & morphable Hero Rabbit
            BuildAltarSanctuaryScene(armillaryMat);

            // 3. Update BossArena.unity (Exit Portal -> AltarSanctuary + fine jump particles)
            UpdateLevel1AndBossScene(BossArenaScenePath, redirectExitToAltar: true);

            // 4. Update Level1_Main.unity (fine jump particles)
            UpdateLevel1AndBossScene(Level1ScenePath, redirectExitToAltar: false);

            // 5. Update RabbitKingdom_Night.unity (VillageDialogueManager + Portal to BrokenPortalScene)
            UpdateRabbitKingdomScene();

            // 6. Register AltarSanctuary in EditorBuildSettings
            UpdateBuildSettings();

            AssetDatabase.SaveAssets();
            Debug.Log("[AltarAndFlowBuilder] Successfully rebuilt AltarSanctuary with Armillary Sphere and updated all scenes!");
        }

        private static Material BuildArmillaryMaterial()
        {
            if (!AssetDatabase.IsValidFolder(ArmillaryMatDir))
            {
                AssetDatabase.CreateFolder("Assets/Models/Props/ArmillarySphere", "Materials");
            }

            EnsureNormalMapImport($"{ArmillaryTexDir}/Material.001_normal.png");

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            string matPath = $"{ArmillaryMatDir}/Mat_Armillary_Bronze.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = urpLit;
            }

            Texture2D baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ArmillaryTexDir}/Material.001_basecolor.png");
            Texture2D normMap = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ArmillaryTexDir}/Material.001_normal.png");
            Texture2D metalMap = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ArmillaryTexDir}/Material.001_metallic.png");

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.80f, 0.70f, 0.54f, 1f));
            if (mat.HasProperty("_BaseMap") && baseMap != null) mat.SetTexture("_BaseMap", baseMap);
            if (mat.HasProperty("_BumpMap") && normMap != null)
            {
                mat.SetTexture("_BumpMap", normMap);
                mat.SetFloat("_BumpScale", 0.9f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mat.HasProperty("_MetallicGlossMap") && metalMap != null)
            {
                mat.SetTexture("_MetallicGlossMap", metalMap);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            // Matte antique bronze finish (low glare so sphere never washes out white!)
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.42f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.26f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            mat.DisableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);

            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static void EnsureNormalMapImport(string texPath)
        {
            TextureImporter ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (ti != null && ti.textureType != TextureImporterType.NormalMap)
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.SaveAndReimport();
            }
        }

        private static Material CreateOrUpdateUrpLitMaterial(
            string matPath,
            string diffusePath,
            string normalPath,
            string emissivePath,
            Color baseTint,
            Color emissionTint,
            float smoothness,
            float metallic)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = urpLit;
            }

            Texture2D diff = AssetDatabase.LoadAssetAtPath<Texture2D>(diffusePath);
            Texture2D norm = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            Texture2D emis = AssetDatabase.LoadAssetAtPath<Texture2D>(emissivePath);

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseTint);
            if (mat.HasProperty("_BaseMap") && diff != null) mat.SetTexture("_BaseMap", diff);
            if (mat.HasProperty("_BumpMap") && norm != null)
            {
                mat.SetTexture("_BumpMap", norm);
                mat.SetFloat("_BumpScale", 1.0f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);

            if (emis != null && mat.HasProperty("_EmissionMap"))
            {
                mat.SetTexture("_EmissionMap", emis);
                mat.SetColor("_EmissionColor", emissionTint);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void BuildAltarSanctuaryScene(Material armillaryMat)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            List<Light> torchLights = new List<Light>();
            List<GameObject> orderedTorchObjects = new List<GameObject>();

            // --- 1. Dark Moody Sanctuary Lighting & Atmosphere (Near-White Accents) ---
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.14f, 0.16f, 0.20f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.09f, 0.10f, 0.13f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.05f, 0.055f, 0.07f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.035f, 0.042f, 0.058f, 1f);
            RenderSettings.fogDensity = 0.030f;

            GameObject lightsRoot = new GameObject("Lighting_NearWhite");

            // Subtle dim cool-white directional fill so shadows stay rich and moody
            GameObject dirObj = new GameObject("Sun_NearWhite_Directional");
            dirObj.transform.SetParent(lightsRoot.transform, false);
            dirObj.transform.rotation = Quaternion.Euler(66f, 18f, 0f);
            Light dirLight = dirObj.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(0.88f, 0.92f, 1.0f);
            dirLight.intensity = 0.18f;
            dirLight.shadows = LightShadows.Soft;

            // Soft near-white overhead spotlight (balanced so bronze never blows out white)
            GameObject spotObj = new GameObject("Altar_Sacred_Spotlight");
            spotObj.transform.SetParent(lightsRoot.transform, false);
            spotObj.transform.position = new Vector3(0f, 7.65f, 6.2f);
            spotObj.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Light spotLight = spotObj.AddComponent<Light>();
            spotLight.type = LightType.Spot;
            spotLight.color = new Color(0.96f, 0.98f, 1.0f);
            spotLight.intensity = 20f;
            spotLight.range = 15f;
            spotLight.spotAngle = 52f;
            spotLight.innerSpotAngle = 22f;
            spotLight.shadows = LightShadows.Soft;

            // Subtle halo point light centered around the Armillary Sphere
            GameObject altarLightObj = new GameObject("Altar_Halo_Light");
            altarLightObj.transform.SetParent(lightsRoot.transform, false);
            altarLightObj.transform.position = new Vector3(0f, 2.15f, 6.2f);
            Light altarPointLight = altarLightObj.AddComponent<Light>();
            altarPointLight.type = LightType.Point;
            altarPointLight.color = new Color(0.92f, 0.96f, 1.0f);
            altarPointLight.intensity = 3.5f;
            altarPointLight.range = 10f;

            // Gentle low-key entrance fill so the hall reads clearly while staying dark & atmospheric
            CreateWhitePointLight(lightsRoot.transform, "Nave_WhiteFill_South", new Vector3(0f, 5.2f, -6.0f), 3.6f, 13f);

            // Cathedral audio reverb
            GameObject revObj = new GameObject("Scene_AudioReverbZone");
            AudioReverbZone rev = revObj.AddComponent<AudioReverbZone>();
            rev.reverbPreset = AudioReverbPreset.StoneCorridor;
            rev.minDistance = 40f;
            rev.maxDistance = 80f;

            // --- 2. Build Dungeon Hall Architecture ---
            GameObject archRoot = new GameObject("Dungeon_Sanctuary_Hall");
            GameObject tileA = LoadDungeonPrefab("Tile_A");
            GameObject tileB = LoadDungeonPrefab("Tile_B");
            GameObject wallA = LoadDungeonPrefab("Wall_A");
            GameObject wallB = LoadDungeonPrefab("Wall_B");
            GameObject pillarA = LoadDungeonPrefab("Pillar_A");
            GameObject archA = LoadDungeonPrefab("Arch_A");
            GameObject torchA = LoadDungeonPrefab("Torch_A");
            GameObject torchB = LoadDungeonPrefab("Torch_B");

            // Hall dimensions: X in [-8, +8] (4 tiles wide), Z in [-12, +12] (6 tiles long), Height = 8m (2 wall tiers)
            // Note: Tile_B spans [x, x+4] x [z-4, z] with top at y=0
            GameObject floorRoot = new GameObject("Floor_Tiles");
            floorRoot.transform.SetParent(archRoot.transform, false);
            for (int ix = 0; ix < 4; ix++)
            {
                float x = -8f + ix * 4f;
                for (int iz = 0; iz < 6; iz++)
                {
                    float z = -8f + iz * 4f;
                    GameObject prefab = ((ix + iz) % 2 == 0) ? tileB : (tileA != null ? tileA : tileB);
                    SpawnPrefab(prefab, floorRoot.transform, $"Floor_{ix}_{iz}", new Vector3(x, 0f, z), Quaternion.identity);
                }
            }

            // Smooth invisible floor collider for seamless foot traversal
            GameObject floorCol = new GameObject("Floor_SmoothCollider");
            floorCol.transform.SetParent(archRoot.transform, false);
            floorCol.transform.position = new Vector3(0f, -0.25f, 0f);
            BoxCollider fbc = floorCol.AddComponent<BoxCollider>();
            fbc.size = new Vector3(17f, 0.5f, 25f);

            // Raised Stone Dais at North end (Z in [2.6, 11.8], X in [-5.4, 5.4], top at Y = 0.60m)
            // Built cleanly from Dungeon Tile_B pieces + 2 wide walkable stone steps so Hero Rabbit walks right up!
            Material dungeonStoneMat = FindDungeonStoneMaterial(tileB);
            GameObject daisRoot = new GameObject("Altar_Dais");
            daisRoot.transform.SetParent(archRoot.transform, false);

            CreateStoneBlock(daisRoot.transform, "Dais_MainPlatform", new Vector3(0f, 0.30f, 7.2f), new Vector3(10.8f, 0.60f, 8.8f), dungeonStoneMat);
            CreateStoneBlock(daisRoot.transform, "Dais_Step_Lower", new Vector3(0f, 0.10f, 1.80f), new Vector3(7.6f, 0.20f, 1.0f), dungeonStoneMat);
            CreateStoneBlock(daisRoot.transform, "Dais_Step_Mid", new Vector3(0f, 0.20f, 2.35f), new Vector3(8.6f, 0.40f, 1.0f), dungeonStoneMat);

            // Perimeter Walls (2 tiers = 8m tall): 100% solid Wall_A on ALL four sides & both tiers (completely enclosed!)
            GameObject wallsRoot = new GameObject("Perimeter_Walls");
            wallsRoot.transform.SetParent(archRoot.transform, false);
            for (int tier = 0; tier < 2; tier++)
            {
                float y = tier * 4f;
                // North wall (Z = +12)
                for (int ix = 0; ix < 4; ix++)
                {
                    float x = -8f + ix * 4f;
                    SpawnPrefab(wallA, wallsRoot.transform, $"Wall_N_{tier}_{ix}",
                        new Vector3(x, y, 12f), Quaternion.identity);
                }
                // South wall (Z = -12)
                for (int ix = 0; ix < 4; ix++)
                {
                    float x = 8f - ix * 4f;
                    SpawnPrefab(wallA, wallsRoot.transform, $"Wall_S_{tier}_{ix}",
                        new Vector3(x, y, -12f), Quaternion.Euler(0f, 180f, 0f));
                }
                // West wall (X = -8)
                for (int iz = 0; iz < 6; iz++)
                {
                    float z = -12f + iz * 4f;
                    SpawnPrefab(wallA, wallsRoot.transform, $"Wall_W_{tier}_{iz}",
                        new Vector3(-8f, y, z), Quaternion.Euler(0f, -90f, 0f));
                }
                // East wall (X = +8)
                for (int iz = 0; iz < 6; iz++)
                {
                    float z = 12f - iz * 4f;
                    SpawnPrefab(wallA, wallsRoot.transform, $"Wall_E_{tier}_{iz}",
                        new Vector3(8f, y, z), Quaternion.Euler(0f, 90f, 0f));
                }
            }

            // Invisible solid perimeter colliders (South wall leaves a secret doorway opening right inside Entrance_Arch X=[-1.18..1.18]!)
            AddWallCollider(wallsRoot.transform, "Collider_N", new Vector3(0f, 4f, 12.2f), new Vector3(17f, 8.5f, 0.6f));
            AddWallCollider(wallsRoot.transform, "Collider_S_Left", new Vector3(-4.84f, 4f, -12.2f), new Vector3(7.32f, 8.5f, 0.6f));
            AddWallCollider(wallsRoot.transform, "Collider_S_Right", new Vector3(4.84f, 4f, -12.2f), new Vector3(7.32f, 8.5f, 0.6f));
            AddWallCollider(wallsRoot.transform, "Collider_S_Top", new Vector3(0f, 5.925f, -12.2f), new Vector3(2.36f, 4.65f, 0.6f));
            AddWallCollider(wallsRoot.transform, "Floor_Archway_Passage", new Vector3(0f, -0.25f, -14.5f), new Vector3(4.2f, 0.5f, 4.6f));
            AddWallCollider(wallsRoot.transform, "Collider_Archway_BackStop", new Vector3(0f, 2.5f, -16.6f), new Vector3(4.2f, 5.5f, 0.5f));
            AddWallCollider(wallsRoot.transform, "Collider_W", new Vector3(-8.2f, 4f, 0f), new Vector3(0.6f, 8.5f, 25f));
            AddWallCollider(wallsRoot.transform, "Collider_E", new Vector3(8.2f, 4f, 0f), new Vector3(0.6f, 8.5f, 25f));

            // Fully sealed stone ceiling (zero bright sky gaps)
            GameObject ceilRoot = new GameObject("Ceiling_Tiles");
            ceilRoot.transform.SetParent(archRoot.transform, false);
            for (int ix = 0; ix < 4; ix++)
            {
                float x = -8f + ix * 4f;
                for (int iz = 0; iz < 6; iz++)
                {
                    float z = -8f + iz * 4f;
                    SpawnPrefab(tileB, ceilRoot.transform, $"Ceil_{ix}_{iz}", new Vector3(x, 8.05f, z - 4f), Quaternion.Euler(180f, 0f, 0f));
                }
            }

            // Grand Colonnade Pillars + 14 Progressive Near-White Torches (ordered from Dais/Sphere outward to Entrance!)
            GameObject pillarsRoot = new GameObject("Colonnade_Pillars");
            pillarsRoot.transform.SetParent(archRoot.transform, false);

            // Pair 1 (first to ignite): Standing torches flanking the Dais steps
            if (torchB != null)
            {
                GameObject tl = SpawnPrefab(torchB, archRoot.transform, "Dais_Torch_L", new Vector3(-3.9f, 0.60f, 3.1f), Quaternion.identity);
                GameObject tr = SpawnPrefab(torchB, archRoot.transform, "Dais_Torch_R", new Vector3(3.9f, 0.60f, 3.1f), Quaternion.identity);
                tl.transform.localScale = Vector3.one * 1.35f;
                tr.transform.localScale = Vector3.one * 1.35f;
                TintTorchToNearWhite(tl, intensity: 4.2f, range: 10f, torchLights);
                TintTorchToNearWhite(tr, intensity: 4.2f, range: 10f, torchLights);
                orderedTorchObjects.Add(tl);
                orderedTorchObjects.Add(tr);
            }

            // Pair 2: North Sanctuary Back-Wall Torches framing the Armillary Sphere
            if (torchA != null)
            {
                GameObject ntl = SpawnPrefab(torchA, archRoot.transform, "NorthWall_Torch_L", new Vector3(-3.2f, 3.1f, 11.55f), Quaternion.Euler(0f, 180f, 0f));
                GameObject ntr = SpawnPrefab(torchA, archRoot.transform, "NorthWall_Torch_R", new Vector3( 3.2f, 3.1f, 11.55f), Quaternion.Euler(0f, 180f, 0f));
                TintTorchToNearWhite(ntl, intensity: 3.8f, range: 10f, torchLights);
                TintTorchToNearWhite(ntr, intensity: 3.8f, range: 10f, torchLights);
                orderedTorchObjects.Add(ntl);
                orderedTorchObjects.Add(ntr);
            }

            // Pairs 3..7: Colonnade Pillar Torches cascading from North (Z=8) back toward Entrance (Z=-8)!
            float[] pillarZs = { 8f, 4f, 0f, -4f, -8f };
            for (int i = 0; i < pillarZs.Length; i++)
            {
                float pz = pillarZs[i];
                for (int side = -1; side <= 1; side += 2)
                {
                    float px = side * 5.6f;
                    SpawnPrefab(pillarA, pillarsRoot.transform, $"Pillar_{side}_{i}_Bot", new Vector3(px, 0f, pz), Quaternion.identity);
                    SpawnPrefab(pillarA, pillarsRoot.transform, $"Pillar_{side}_{i}_Top", new Vector3(px, 4f, pz), Quaternion.identity);

                    if (torchA != null)
                    {
                        float torchX = px - side * 0.52f;
                        Quaternion rot = Quaternion.Euler(0f, side > 0 ? -90f : 90f, 0f);
                        GameObject tObj = SpawnPrefab(torchA, pillarsRoot.transform, $"Torch_NearWhite_{side}_{i}",
                            new Vector3(torchX, 2.85f, pz), rot);
                        TintTorchToNearWhite(tObj, intensity: 3.4f, range: 9.5f, torchLights);
                        orderedTorchObjects.Add(tObj);
                    }
                }
            }

            // Entrance decorative archway behind player
            if (archA != null)
            {
                GameObject backArch = SpawnPrefab(archA, archRoot.transform, "Entrance_Arch", new Vector3(0f, 0f, -11.3f), Quaternion.identity);
                backArch.transform.localScale = Vector3.one * 1.45f;
            }

            // Progressive 3-tier sanctuary decorations driven live by Armillary Sphere's Decorations Ring!
            (Transform tier1Root, Transform tier2Root, Transform tier3Root) = PopulateDynamicSanctuaryDecorations(archRoot.transform);

            // --- 3. Place the Split Interactive Armillary Sphere on the Dais Center (replaces old Altar!) ---
            GameObject armillaryFbx = AssetDatabase.LoadAssetAtPath<GameObject>(ArmillarySplitFbxPath);
            GameObject sphereStation = new GameObject("Armillary_Sphere_Station");
            sphereStation.transform.position = new Vector3(0f, 0.60f, 6.2f);

            Transform ringTail = null, ringSky = null, ringDecor = null, ringBgm = null, ringKingSocket = null;
            if (armillaryFbx != null)
            {
                GameObject sphereVis = (GameObject)PrefabUtility.InstantiatePrefab(armillaryFbx, sphereStation.transform);
                sphereVis.name = "ArmillarySphere_Model";
                sphereVis.transform.localPosition = Vector3.zero;
                sphereVis.transform.localRotation = Quaternion.Euler(0f, 20f, 0f);
                // Balanced mid-large scale (~2.04m tall) so the rabbit cannot step onto it while inner rings stay right in comfortable gaze range!
                sphereVis.transform.localScale = Vector3.one * 0.80f;

                foreach (Renderer r in sphereVis.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int m = 0; m < mats.Length; m++) mats[m] = armillaryMat;
                    r.sharedMaterials = mats;
                }

                foreach (Transform ch in sphereVis.GetComponentsInChildren<Transform>(true))
                {
                    if (ch.name == "Ring_TailLength") ringTail = ch;
                    else if (ch.name == "Ring_SkyBrightness") ringSky = ch;
                    else if (ch.name == "Ring_Decorations") ringDecor = ch;
                    else if (ch.name == "Ring_BgmVolume") ringBgm = ch;
                    else if (ch.name == "Ring_KingSocket") ringKingSocket = ch;
                }

                // Add accurate MeshColliders to each of the 4 interactive inner rings for gaze detection
                foreach (Transform rt in new[] { ringTail, ringSky, ringDecor, ringBgm })
                {
                    if (rt == null) continue;
                    MeshFilter mf = rt.GetComponentInChildren<MeshFilter>(true);
                    if (mf != null && mf.sharedMesh != null && mf.GetComponent<Collider>() == null)
                    {
                        MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh;
                    }
                }
            }
            else
            {
                Debug.LogError("[AltarAndFlowBuilder] Could not load Assets/Models/Props/ArmillarySphere/ArmillarySphere_Split.fbx!");
            }

            // Full-height player-blocking barrier placed on Ignore Raycast layer (Layer 2)
            // so the rabbit can NEVER step/climb onto the Armillary Sphere while gaze raycasts pass cleanly onto the inner rings!
            GameObject blockerObj = new GameObject("Armillary_PlayerBlocker");
            blockerObj.layer = 2; // Ignore Raycast
            blockerObj.transform.SetParent(sphereStation.transform, false);
            CapsuleCollider blockCol = blockerObj.AddComponent<CapsuleCollider>();
            blockCol.center = new Vector3(0f, 1.25f, 0f);
            blockCol.radius = 0.82f;
            blockCol.height = 2.55f;

            // Delicate floating pure-white sacred motes rising softly around the Armillary Sphere
            CreateAltarAmbientMotes(sphereStation.transform);

            // --- 3B. Rear Sanctuary Puzzle Tree + Detached Small King Ring perched high in its branches! ---
            // Placed behind the player spawn (Z = -6.2 facing +Z) so the player discovers it by turning around,
            // and must remove the tree via Ring_Decorations to make the ring fall to the floor and become reachable!
            GameObject oakPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/External/Nature/Prefabs/Trees/Oak/Oak.prefab");
            GameObject kingRingTreeObj = null;
            if (oakPrefab != null)
            {
                kingRingTreeObj = (GameObject)PrefabUtility.InstantiatePrefab(oakPrefab, archRoot.transform);
                kingRingTreeObj.name = "KingRing_Puzzle_Tree";
                kingRingTreeObj.transform.position = new Vector3(2.75f, 0.00f, -9.55f);
                kingRingTreeObj.transform.rotation = Quaternion.Euler(0f, 25f, 0f);
                kingRingTreeObj.transform.localScale = Vector3.one * 0.32f;

                MeshFilter treeMf = kingRingTreeObj.GetComponentInChildren<MeshFilter>(true);
                if (treeMf != null && treeMf.sharedMesh != null)
                {
                    MeshCollider treeMeshCol = treeMf.gameObject.AddComponent<MeshCollider>();
                    treeMeshCol.sharedMesh = treeMf.sharedMesh;
                }
                CapsuleCollider trunkCol = kingRingTreeObj.AddComponent<CapsuleCollider>();
                trunkCol.center = new Vector3(0f, 3.2f, 0f);
                trunkCol.radius = 1.15f;
                trunkCol.height = 6.8f;
            }

            GameObject pickupFbx = AssetDatabase.LoadAssetAtPath<GameObject>(ArmillaryPickupFbxPath);
            GameObject loosePickupObj = new GameObject("Loose_KingRing_Pickup");
            loosePickupObj.transform.position = new Vector3(2.04f, 3.22f, -7.25f);
            loosePickupObj.transform.rotation = Quaternion.Euler(22f, 35f, -18f);

            if (pickupFbx != null)
            {
                GameObject pVis = (GameObject)PrefabUtility.InstantiatePrefab(pickupFbx, loosePickupObj.transform);
                pVis.name = "KingRing_Mesh";
                pVis.transform.localScale = Vector3.one * 0.80f;
                MeshFilter pmf = pVis.GetComponentInChildren<MeshFilter>(true);
                Vector3 centerOff = pmf != null && pmf.sharedMesh != null ? pmf.sharedMesh.bounds.center : Vector3.zero;
                pVis.transform.localPosition = -centerOff * 0.80f;
                pVis.transform.localRotation = Quaternion.identity;
                foreach (Renderer r in pVis.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int m = 0; m < mats.Length; m++) mats[m] = armillaryMat;
                    r.sharedMaterials = mats;
                }
            }

            Rigidbody ringRb = loosePickupObj.AddComponent<Rigidbody>();
            ringRb.mass = 2.5f;
            ringRb.linearDamping = 0.45f;
            ringRb.angularDamping = 1.4f;
            ringRb.isKinematic = true;
            ringRb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            BoxCollider ringCol = loosePickupObj.AddComponent<BoxCollider>();
            ringCol.size = new Vector3(0.42f, 0.08f, 0.42f);
            ringCol.center = Vector3.zero;

            GameObject glintObj = new GameObject("LooseRing_FloorGlint");
            glintObj.transform.SetParent(loosePickupObj.transform, false);
            glintObj.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            Light floorGlint = glintObj.AddComponent<Light>();
            floorGlint.type = LightType.Point;
            floorGlint.color = new Color(1.0f, 0.84f, 0.36f);
            floorGlint.intensity = 3.5f;
            floorGlint.range = 4.8f;

            // Attach & wire ArmillarySphereController
            ArmillarySphereController armCtrl = sphereStation.AddComponent<ArmillarySphereController>();
            SerializedObject armSo = new SerializedObject(armCtrl);
            armSo.FindProperty("ringTailLength").objectReferenceValue = ringTail;
            armSo.FindProperty("ringSkyBrightness").objectReferenceValue = ringSky;
            armSo.FindProperty("ringDecorations").objectReferenceValue = ringDecor;
            armSo.FindProperty("ringBgmVolume").objectReferenceValue = ringBgm;
            armSo.FindProperty("ringKingSocket").objectReferenceValue = ringKingSocket;
            armSo.FindProperty("looseKingRingPickup").objectReferenceValue = loosePickupObj;
            armSo.FindProperty("looseRingFloorLight").objectReferenceValue = floorGlint;
            armSo.FindProperty("kingRingTree").objectReferenceValue = kingRingTreeObj != null ? kingRingTreeObj.transform : null;
            armSo.FindProperty("looseRingGroundY").floatValue = 0.08f;
            armSo.FindProperty("directionalLight").objectReferenceValue = dirLight;
            armSo.FindProperty("sphereSpotlight").objectReferenceValue = spotLight;
            armSo.FindProperty("sphereHaloLight").objectReferenceValue = altarPointLight;
            armSo.FindProperty("decorTier1Root").objectReferenceValue = tier1Root;
            armSo.FindProperty("decorTier2Root").objectReferenceValue = tier2Root;
            armSo.FindProperty("decorTier3Root").objectReferenceValue = tier3Root;

            SerializedProperty torchArrProp = armSo.FindProperty("sanctuaryTorchLights");
            torchArrProp.arraySize = torchLights.Count;
            for (int i = 0; i < torchLights.Count; i++)
                torchArrProp.GetArrayElementAtIndex(i).objectReferenceValue = torchLights[i];

            SerializedProperty torchObjProp = armSo.FindProperty("sanctuaryTorchObjects");
            torchObjProp.arraySize = orderedTorchObjects.Count;
            for (int i = 0; i < orderedTorchObjects.Count; i++)
                torchObjProp.GetArrayElementAtIndex(i).objectReferenceValue = orderedTorchObjects[i];

            AudioClip sanctuaryBgm = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/level2-1.wav")
                                  ?? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/level2-2.wav");
            AudioClip takeClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/take.wav");
            AudioClip putinClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/putin.wav");
            AudioClip selectRingClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/select_ring.wav");
            AudioClip rotateClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/rotate.wav");

            GameObject frictionAudioObj = new GameObject("Ring_Friction_AudioSource");
            frictionAudioObj.transform.SetParent(sphereStation.transform, false);
            frictionAudioObj.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            AudioSource frictionSrc = frictionAudioObj.AddComponent<AudioSource>();
            frictionSrc.clip = rotateClip;
            frictionSrc.loop = true;
            frictionSrc.playOnAwake = true;
            frictionSrc.volume = 0f;
            frictionSrc.pitch = 0.85f;
            frictionSrc.spatialBlend = 0.65f;
            frictionSrc.minDistance = 1.5f;
            frictionSrc.maxDistance = 14f;

            armSo.FindProperty("sanctuaryBgmClip").objectReferenceValue = sanctuaryBgm;
            armSo.FindProperty("pickupSfxClip").objectReferenceValue = takeClip;
            armSo.FindProperty("insertSfxClip").objectReferenceValue = putinClip;
            armSo.FindProperty("selectRingSfxClip").objectReferenceValue = selectRingClip;
            armSo.FindProperty("ringFrictionAudioSource").objectReferenceValue = frictionSrc;
            armSo.FindProperty("ringFrictionClip").objectReferenceValue = rotateClip;
            armSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(armCtrl);

            // --- 4. Spawn Playable Morphable Long-Tail Hero Rabbit Player ---
            SpawnHeroRabbitPlayer(new Vector3(0f, 0.08f, -6.2f), Quaternion.identity);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, AltarScenePath);
            Debug.Log($"[AltarAndFlowBuilder] Built and saved {AltarScenePath} with Armillary Sphere & loose King Ring cleanly.");
        }

        private static void SpawnHeroRabbitPlayer(Vector3 position, Quaternion rotation)
        {
            GameObject heroPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HeroMorphFbxPath)
                                 ?? AssetDatabase.LoadAssetAtPath<GameObject>(HeroIdleFbxPath);
            Material heroMat = AssetDatabase.LoadAssetAtPath<Material>(HeroMatPath);
            RuntimeAnimatorController heroCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(HeroCtrlPath);

            GameObject playerObj = new GameObject("Player");
            playerObj.tag = "Player";
            playerObj.transform.position = position;
            playerObj.transform.rotation = rotation;

            CharacterController cc = playerObj.AddComponent<CharacterController>();
            cc.height = 0.90f;
            cc.center = new Vector3(0f, 0.45f, 0f);
            cc.radius = 0.32f;
            cc.skinWidth = 0.05f;
            cc.stepOffset = 0.42f;

            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            camObj.transform.SetParent(playerObj.transform, false);
            camObj.transform.localPosition = new Vector3(0f, 0.42f, 0f);
            camObj.transform.localRotation = Quaternion.identity;
            Camera cam = camObj.AddComponent<Camera>();
            cam.fieldOfView = 58f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 160f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.035f, 0.05f, 1f);
            camObj.AddComponent<AudioListener>();

            if (heroPrefab != null)
            {
                GameObject rabbitVis = (GameObject)PrefabUtility.InstantiatePrefab(heroPrefab, playerObj.transform);
                rabbitVis.name = "HeroRabbit_Visual";
                rabbitVis.transform.localPosition = Vector3.zero;
                rabbitVis.transform.localRotation = Quaternion.identity;
                rabbitVis.transform.localScale = Vector3.one * 0.90f;

                if (heroMat != null)
                {
                    foreach (Renderer r in rabbitVis.GetComponentsInChildren<Renderer>(true))
                    {
                        Material[] mats = new Material[r.sharedMaterials.Length];
                        for (int i = 0; i < mats.Length; i++) mats[i] = heroMat;
                        r.sharedMaterials = mats;
                    }
                }

                Animator anim = rabbitVis.GetComponentInChildren<Animator>(true);
                if (anim == null) anim = rabbitVis.AddComponent<Animator>();
                anim.runtimeAnimatorController = heroCtrl;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            PlayerRabbitVisualController visCtrl = playerObj.AddComponent<PlayerRabbitVisualController>();
                visCtrl.ConfigureReferences(rabbitVis.transform, anim, camObj.transform, new Vector3(0f, 0.42f, 0f));
                playerObj.AddComponent<HeroRabbitTailMorphController>();
            }

            PlayerController pc = playerObj.AddComponent<PlayerController>();
            SerializedObject pcSo = new SerializedObject(pc);
            var camProp = pcSo.FindProperty("cameraTransform");
            if (camProp != null) camProp.objectReferenceValue = camObj.transform;
            pcSo.ApplyModifiedPropertiesWithoutUndo();

            CharacterVfxSfxController vfx = playerObj.AddComponent<CharacterVfxSfxController>();
            AudioClip walkClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Level1/Audio/フローリングの上を歩く2.mp3");
            AudioClip runClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Level1/Audio/畳の上を走る.mp3");
            AudioClip landClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/jump.wav");
            vfx.ConfigureSyncedAudio(walkClip, runClip, land: landClip, enableLandSfx: true, enableJumpSfx: false);
            EditorUtility.SetDirty(vfx);
        }

        private static void UpdateLevel1AndBossScene(string scenePath, bool redirectExitToAltar)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            // Refine Level 1 jumpParticle so particles are fine & delicate instead of oversized blobs
            PlayerCubeMovement l1Move = Object.FindAnyObjectByType<PlayerCubeMovement>();
            if (l1Move != null)
            {
                SerializedObject so = new SerializedObject(l1Move);
                ParticleSystem jp = so.FindProperty("jumpParticle")?.objectReferenceValue as ParticleSystem;
                if (jp != null)
                {
                    var main = jp.main;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.075f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.45f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);

                    var shape = jp.shape;
                    shape.radius = 0.22f;

                    var sol = jp.sizeOverLifetime;
                    sol.enabled = true;
                    sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.85f, 1f, 0f));

                    EditorUtility.SetDirty(jp);
                    Debug.Log($"[AltarAndFlowBuilder] Refined Level 1 jumpParticle ({jp.name}) in {scenePath}.");
                }
            }

            if (redirectExitToAltar)
            {
                GameObject exitObj = GameObject.Find("BossArena_ExitPortal_To_BrokenPortal");
                if (exitObj != null)
                {
                    GamePortal gp = exitObj.GetComponentInChildren<GamePortal>(true);
                    if (gp != null)
                    {
                        SerializedObject gpSo = new SerializedObject(gp);
                        var modeProp = gpSo.FindProperty("portalMode");
                        var targetProp = gpSo.FindProperty("targetSceneName");
                        if (modeProp != null) modeProp.enumValueIndex = (int)GamePortal.PortalMode.LoadScene;
                        if (targetProp != null) targetProp.stringValue = "AltarSanctuary";
                        gpSo.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(gp);
                        Debug.Log("[AltarAndFlowBuilder] Redirected BossArena exit portal -> AltarSanctuary.");
                    }
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
        }

        private static void UpdateRabbitKingdomScene()
        {
            Scene scene = EditorSceneManager.OpenScene(RabbitKingdomScenePath, OpenSceneMode.Single);

            // 1. Ensure VillageDialogueManager is in scene
            if (Object.FindAnyObjectByType<VillageDialogueManager>() == null)
            {
                GameObject dlgObj = new GameObject("Village_Dialogue_Manager");
                dlgObj.AddComponent<VillageDialogueManager>();
            }

            // 2. Place a clear, grounded, Minimap-visible Portal to Level 2-1 (BrokenPortalScene)
            // Directly in front of the iconic glowing Ancient Portal Shrine monument at (10.9, groundY, 0.25)
            // right on the main village plaza path where the player walks straight toward it!
            GameObject existingPortal = GameObject.Find("RabbitKingdom_Portal_To_Level2_1");
            if (existingPortal != null)
                Object.DestroyImmediate(existingPortal);

            Vector3 candidate = new Vector3(11.1f, 42.6f, 0.25f);
            if (Physics.Raycast(new Vector3(candidate.x, 70f, candidate.z), Vector3.down, out RaycastHit hit, 100f, ~0, QueryTriggerInteraction.Ignore))
            {
                candidate.y = hit.point.y + 0.05f;
            }

            GameObject portalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LevelPortalPrefabPath);
            GameObject portalObj;
            if (portalPrefab != null)
            {
                portalObj = (GameObject)PrefabUtility.InstantiatePrefab(portalPrefab);
                portalObj.name = "RabbitKingdom_Portal_To_Level2_1";
                portalObj.transform.position = candidate;
                portalObj.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                portalObj.transform.localScale = Vector3.one * 1.25f;
            }
            else
            {
                portalObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                portalObj.name = "RabbitKingdom_Portal_To_Level2_1";
                portalObj.transform.position = candidate + Vector3.up * 1.1f;
                portalObj.transform.localScale = new Vector3(2.4f, 1.1f, 2.4f);
            }

            // Ensure trigger collider is large enough for PlayerController to walk into comfortably
            Collider col = portalObj.GetComponent<Collider>();
            if (col == null)
            {
                BoxCollider bc = portalObj.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 1.1f, 0f);
                bc.size = new Vector3(2.8f, 2.6f, 2.8f);
                bc.isTrigger = true;
            }
            else
            {
                col.isTrigger = true;
            }

            GamePortal gp = portalObj.GetComponentInChildren<GamePortal>(true);
            if (gp == null) gp = portalObj.AddComponent<GamePortal>();
            SerializedObject gpSo = new SerializedObject(gp);
            var modeProp = gpSo.FindProperty("portalMode");
            var sceneProp = gpSo.FindProperty("targetSceneName");
            if (modeProp != null) modeProp.enumValueIndex = (int)GamePortal.PortalMode.LoadScene;
            if (sceneProp != null) sceneProp.stringValue = "BrokenPortalScene";
            gpSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(gp);

            // Add luminous cyan portal ring pad + rising beam particles + beacon light so it's unmistakable
            GameObject ringPad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ringPad.name = "Portal_GlowPad";
            ringPad.transform.SetParent(portalObj.transform, false);
            ringPad.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            ringPad.transform.localScale = new Vector3(2.2f, 0.04f, 2.2f);
            Object.DestroyImmediate(ringPad.GetComponent<Collider>());
            Material activePortalMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_portal_activated.mat");
            if (activePortalMat != null)
            {
                Renderer rr = ringPad.GetComponent<Renderer>();
                if (rr != null) rr.sharedMaterial = activePortalMat;
            }

            GameObject beaconObj = new GameObject("VillagePortal_BeaconLight");
            beaconObj.transform.SetParent(portalObj.transform, false);
            beaconObj.transform.localPosition = new Vector3(0f, 1.8f, 0f);
            Light l = beaconObj.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.28f, 0.90f, 1.0f);
            l.intensity = 18f;
            l.range = 14f;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, RabbitKingdomScenePath);
            Debug.Log($"[AltarAndFlowBuilder] Updated RabbitKingdom_Night with VillageDialogueManager & RabbitKingdom_Portal_To_Level2_1 at {candidate} -> BrokenPortalScene.");
        }

        private static void UpdateBuildSettings()
        {
            string[] orderedScenes =
            {
                "Assets/Scenes/BrokenPortalScene.unity",
                "Assets/Scenes/Level1_Main.unity",
                "Assets/Scenes/BossArena.unity",
                "Assets/Scenes/AltarSanctuary.unity",
                "Assets/Scenes/RabbitKingdom_Night.unity",
                "Assets/Scenes/InfiniteStairsScene.unity",
                "Assets/Scenes/Ending_OldKing_Cutscene.unity"
            };

            List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene>();
            HashSet<string> added = new HashSet<string>();

            foreach (string path in orderedScenes)
            {
                if (System.IO.File.Exists(path) && added.Add(path))
                {
                    list.Add(new EditorBuildSettingsScene(path, true));
                }
            }

            foreach (var existing in EditorBuildSettings.scenes)
            {
                if (!string.IsNullOrEmpty(existing.path) && System.IO.File.Exists(existing.path) && added.Add(existing.path))
                {
                    list.Add(existing);
                }
            }

            EditorBuildSettings.scenes = list.ToArray();
            Debug.Log($"[AltarAndFlowBuilder] Updated EditorBuildSettings ({list.Count} scenes).");
        }

        #region Dungeon Building Helpers

        private static GameObject LoadDungeonPrefab(string name)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>($"{DungeonPrefabDir}/{name}.prefab");
        }

        private static GameObject SpawnPrefab(GameObject prefab, Transform parent, string name, Vector3 pos, Quaternion rot)
        {
            if (prefab == null) return new GameObject(name);
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.position = pos;
            go.transform.rotation = rot;
            return go;
        }

        private static void AddWallCollider(Transform parent, string name, Vector3 pos, Vector3 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = size;
        }

        private static Material FindDungeonStoneMaterial(GameObject tilePrefab)
        {
            if (tilePrefab != null)
            {
                Renderer r = tilePrefab.GetComponentInChildren<Renderer>(true);
                if (r != null && r.sharedMaterial != null) return r.sharedMaterial;
            }
            return null;
        }

        private static void CreateStoneBlock(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            if (mat != null)
            {
                Renderer r = go.GetComponent<Renderer>();
                if (r != null) r.sharedMaterial = mat;
            }
        }

        private static void CreateWhitePointLight(Transform parent, string name, Vector3 pos, float intensity, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.95f, 0.97f, 1.0f);
            l.intensity = intensity;
            l.range = range;
        }

        private static void TintTorchToNearWhite(GameObject torchObj, float intensity, float range, List<Light> outLights = null)
        {
            if (torchObj == null) return;
            Color nearWhite = new Color(0.95f, 0.97f, 1.0f, 1f);

            // Compute exact torch cup/bowl center from the top 15% of mesh vertices in torch local space
            Vector3 flameLocalPos = new Vector3(0f, 0.415f, 0.258f);
            Vector3 lightLocalPos = new Vector3(0f, 0.482f, 0.258f);
            MeshFilter torchMf = torchObj.GetComponentInChildren<MeshFilter>(true);
            if (torchMf != null && torchMf.sharedMesh != null && torchMf.sharedMesh.vertexCount > 0)
            {
                Vector3[] verts = torchMf.sharedMesh.vertices;
                Vector3[] localPts = new Vector3[verts.Length];
                float maxY = float.MinValue, minY = float.MaxValue;
                for (int i = 0; i < verts.Length; i++)
                {
                    localPts[i] = torchObj.transform.InverseTransformPoint(torchMf.transform.TransformPoint(verts[i]));
                    if (localPts[i].y > maxY) maxY = localPts[i].y;
                    if (localPts[i].y < minY) minY = localPts[i].y;
                }
                float yCut = maxY - (maxY - minY) * 0.15f;
                Vector3 topSum = Vector3.zero;
                int topCount = 0;
                for (int i = 0; i < localPts.Length; i++)
                {
                    if (localPts[i].y >= yCut) { topSum += localPts[i]; topCount++; }
                }
                if (topCount > 0)
                {
                    Vector3 bowlCenter = topSum / topCount;
                    flameLocalPos = new Vector3(bowlCenter.x, bowlCenter.y - 0.038f, bowlCenter.z);
                    lightLocalPos = new Vector3(bowlCenter.x, bowlCenter.y + 0.045f, bowlCenter.z);
                }
            }

            Light[] lights = torchObj.GetComponentsInChildren<Light>(true);
            if (lights.Length > 0)
            {
                foreach (Light l in lights)
                {
                    l.color = nearWhite;
                    l.intensity = intensity;
                    l.range = range;
                    l.transform.localPosition = lightLocalPos;
                    if (outLights != null) outLights.Add(l);
                }
            }
            else
            {
                GameObject lObj = new GameObject("NearWhite_FlameLight");
                lObj.transform.SetParent(torchObj.transform, false);
                lObj.transform.localPosition = lightLocalPos;
                Light l = lObj.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = nearWhite;
                l.intensity = intensity;
                l.range = range;
                if (outLights != null) outLights.Add(l);
            }

            // Delicate wispy near-white flame particles inside the torch cage (NO solid sphere mesh!)
            Material moteMat = AssetDatabase.LoadAssetAtPath<Material>($"{ArmillaryMatDir}/Mat_Armillary_Motes.mat");
            GameObject vfxObj = new GameObject("Torch_FlameVFX");
            vfxObj.transform.SetParent(torchObj.transform, false);
            vfxObj.transform.localPosition = flameLocalPos;
            ParticleSystem fps = vfxObj.AddComponent<ParticleSystem>();
            var fMain = fps.main;
            fMain.loop = true;
            fMain.playOnAwake = true;
            fMain.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            fMain.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            fMain.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.085f);
            fMain.startColor = new Color(0.95f, 0.98f, 1.0f, 0.72f);
            fMain.gravityModifier = -0.18f;
            fMain.maxParticles = 32;
            var fEm = fps.emission;
            fEm.rateOverTime = 18f;
            var fShape = fps.shape;
            fShape.shapeType = ParticleSystemShapeType.Cone;
            fShape.angle = 12f;
            fShape.radius = 0.045f;
            fShape.rotation = new Vector3(-90f, 0f, 0f);
            var fSol = fps.sizeOverLifetime;
            fSol.enabled = true;
            fSol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.65f), new Keyframe(0.3f, 1.0f), new Keyframe(1f, 0f)));
            var fCol = fps.colorOverLifetime;
            fCol.enabled = true;
            Gradient fg = new Gradient();
            fg.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.99f, 0.95f), 0f), new GradientColorKey(new Color(0.85f, 0.94f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.8f, 0.25f), new GradientAlphaKey(0f, 1f) });
            fCol.color = new ParticleSystem.MinMaxGradient(fg);
            var fRend = vfxObj.GetComponent<ParticleSystemRenderer>();
            if (fRend != null && moteMat != null)
            {
                fRend.sharedMaterial = moteMat;
                fRend.renderMode = ParticleSystemRenderMode.Billboard;
            }

            foreach (ParticleSystem ps in torchObj.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (ps == fps) continue;
                var main = ps.main;
                main.startColor = new Color(0.92f, 0.96f, 1.0f, 0.85f);
            }
        }

        private static (Transform tier1, Transform tier2, Transform tier3) PopulateDynamicSanctuaryDecorations(Transform parent)
        {
            GameObject root = new GameObject("Sanctuary_Dynamic_Decorations");
            root.transform.SetParent(parent, false);

            GameObject t1 = new GameObject("Decor_Tier1_SparsePlants");
            t1.transform.SetParent(root.transform, false);
            GameObject t2 = new GameObject("Decor_Tier2_LushFlora");
            t2.transform.SetParent(root.transform, false);
            GameObject t3 = new GameObject("Decor_Tier3_SacredCrystals");
            t3.transform.SetParent(root.transform, false);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (!AssetDatabase.IsValidFolder(ArmillaryMatDir))
                AssetDatabase.CreateFolder("Assets/Models/Props/ArmillarySphere", "Materials");

            string foliageMatPath = $"{ArmillaryMatDir}/Mat_Sanctuary_Foliage.mat";
            Material foliageMat = AssetDatabase.LoadAssetAtPath<Material>(foliageMatPath);
            if (foliageMat == null)
            {
                foliageMat = new Material(urpLit);
                AssetDatabase.CreateAsset(foliageMat, foliageMatPath);
            }
            if (foliageMat.HasProperty("_BaseColor")) foliageMat.SetColor("_BaseColor", new Color(0.28f, 0.52f, 0.30f, 1f));
            if (foliageMat.HasProperty("_Smoothness")) foliageMat.SetFloat("_Smoothness", 0.22f);
            if (foliageMat.HasProperty("_Cull")) foliageMat.SetFloat("_Cull", 0f);
            EditorUtility.SetDirty(foliageMat);

            string crystalMatPath = $"{ArmillaryMatDir}/Mat_Sanctuary_Crystal.mat";
            Material crystalMat = AssetDatabase.LoadAssetAtPath<Material>(crystalMatPath);
            if (crystalMat == null)
            {
                crystalMat = new Material(urpLit);
                AssetDatabase.CreateAsset(crystalMat, crystalMatPath);
            }
            if (crystalMat.HasProperty("_BaseColor")) crystalMat.SetColor("_BaseColor", new Color(0.95f, 0.92f, 0.78f, 1f));
            if (crystalMat.HasProperty("_Smoothness")) crystalMat.SetFloat("_Smoothness", 0.90f);
            crystalMat.EnableKeyword("_EMISSION");
            if (crystalMat.HasProperty("_EmissionColor")) crystalMat.SetColor("_EmissionColor", new Color(1.0f, 0.94f, 0.72f) * 1.6f);
            EditorUtility.SetDirty(crystalMat);

            GameObject pFernA   = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/External/Nature/Prefabs/Foilage/Plants/Plant.prefab");
            GameObject pFernB   = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/External/Nature/Prefabs/Foilage/Plants/Plant_003.prefab");
            GameObject pFernC   = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/External/Nature/Prefabs/Foilage/Plants/Plant_006.prefab");
            GameObject pFernD   = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/External/Nature/Prefabs/Foilage/Plants/Plant_007.prefab");
            GameObject pGrassA  = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/External/Nature/Prefabs/Foilage/Grass/Grass_010.prefab");
            GameObject pGrassB  = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/External/Nature/Prefabs/Foilage/Grass/Grass_012.prefab");
            GameObject pGrassC  = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/External/Nature/Prefabs/Foilage/Grass/Grass_016.prefab");
            GameObject pFlower  = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/External/Nature/Prefabs/Foilage/Flowers/GroundFlower_001.prefab");
            GameObject pMush1   = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/External/Nature/Prefabs/Foilage/Mushrooms/Mushroom_001.prefab");
            GameObject pMush2   = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/External/Nature/Prefabs/Foilage/Mushrooms/Mushroom_002.prefab");
            GameObject pBush    = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/External/Nature/Prefabs/Trees/Bush/Bush_001.prefab");
            GameObject pClutter = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/External/Nature/Prefabs/Trees/Bush/BushClutter.prefab");
            GameObject pOak     = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/External/Nature/Prefabs/Trees/Oak/Oak.prefab");
            GameObject pBirch   = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/External/Nature/Prefabs/Trees/Birch/Birch.prefab");

            // Tier 1 (0.06..0.42): First sprouts + trees flanking the Armillary Sphere so the player immediately sees trees shrink & disappear when turning Ring_Decorations!
            SpawnDecorSet(t1.transform, foliageMat, new (GameObject, Vector3, float, float, bool)[]
            {
                (pOak,    new Vector3(-3.55f, 0.60f,  7.65f), 135f, 0.25f, false),
                (pBirch,  new Vector3( 3.55f, 0.60f,  7.40f), 215f, 0.42f, false),
                (pOak,    new Vector3( 4.10f, 0.60f,  9.65f),  35f, 0.28f, false),
                (pFernA,  new Vector3(-2.15f, 0.60f,  5.55f),  40f, 1.35f, true),
                (pFernC,  new Vector3( 2.20f, 0.60f,  5.65f), 220f, 1.35f, true),
                (pFernB,  new Vector3(-2.75f, 0.60f,  7.80f),  90f, 1.50f, true),
                (pFernD,  new Vector3( 2.80f, 0.60f,  7.90f), 265f, 1.50f, true),
                (pGrassC, new Vector3(-1.75f, 0.60f,  7.00f), 195f, 1.45f, false),
                (pGrassC, new Vector3( 1.80f, 0.60f,  7.05f),  80f, 1.45f, false),
                (pFlower, new Vector3(-2.50f, 0.60f,  4.85f),  25f, 1.50f, false),
                (pFlower, new Vector3( 2.55f, 0.60f,  4.95f), 140f, 1.50f, false),
                (pMush1,  new Vector3(-1.60f, 0.60f,  5.10f),  15f, 1.60f, false),
                (pMush2,  new Vector3( 1.65f, 0.60f,  5.15f), 205f, 1.60f, false),
                (pFernC,  new Vector3(-4.45f, 0.00f,  1.95f),  55f, 1.35f, true),
                (pFernB,  new Vector3( 4.50f, 0.00f,  2.05f), 310f, 1.35f, true),
                (pFernD,  new Vector3(-4.75f, 0.60f,  4.35f),  40f, 1.25f, true),
                (pFernA,  new Vector3( 4.70f, 0.60f,  4.45f), 245f, 1.25f, true),
                (pGrassB, new Vector3(-4.60f, 0.00f, -1.50f), 115f, 1.45f, false),
                (pGrassA, new Vector3( 4.65f, 0.00f, -1.40f),  35f, 1.50f, false),
            });

            // Tier 2 (0.35..0.75): Dramatic lush shrubs, giant ferns & tall grass sweeping across the dais & north wall!
            SpawnDecorSet(t2.transform, foliageMat, new (GameObject, Vector3, float, float, bool)[]
            {
                (pBush,    new Vector3(-3.65f, 0.60f,  9.85f),  30f, 0.38f, false),
                (pBush,    new Vector3( 3.65f, 0.60f,  9.85f), 210f, 0.38f, false),
                (pBush,    new Vector3(-1.35f, 0.60f, 10.45f),  85f, 0.34f, false),
                (pBush,    new Vector3( 1.35f, 0.60f, 10.45f), 265f, 0.34f, false),
                (pBush,    new Vector3(-4.65f, 0.60f,  7.40f), 145f, 0.30f, false),
                (pBush,    new Vector3( 4.65f, 0.60f,  7.40f), 325f, 0.30f, false),
                (pClutter, new Vector3(-3.10f, 0.60f,  6.10f),  45f, 0.50f, false),
                (pClutter, new Vector3( 3.15f, 0.60f,  6.20f), 225f, 0.50f, false),
                (pFernA,   new Vector3(-2.55f, 0.60f,  9.15f), 130f, 1.85f, true),
                (pFernB,   new Vector3( 2.55f, 0.60f,  9.15f),  25f, 1.85f, true),
                (pFernC,   new Vector3( 0.00f, 0.60f,  9.45f),  90f, 2.00f, true),
                (pGrassC,  new Vector3(-3.25f, 0.60f,  4.45f),  15f, 1.95f, false),
                (pGrassC,  new Vector3( 3.25f, 0.60f,  4.50f), 160f, 1.95f, false),
                (pGrassC,  new Vector3(-1.85f, 0.60f,  8.60f),  65f, 2.00f, false),
                (pGrassC,  new Vector3( 1.90f, 0.60f,  8.65f), 245f, 2.00f, false),
                (pFlower,  new Vector3(-1.20f, 0.60f,  8.05f), 120f, 1.85f, false),
                (pFlower,  new Vector3( 1.25f, 0.60f,  8.10f), 300f, 1.85f, false),
                (pBush,    new Vector3(-6.75f, 0.00f, 10.35f),  30f, 0.42f, false),
                (pBush,    new Vector3( 6.75f, 0.00f, 10.35f), 210f, 0.42f, false),
                (pBush,    new Vector3(-6.40f, 0.00f,  3.20f),  70f, 0.32f, false),
                (pBush,    new Vector3( 6.40f, 0.00f,  3.20f), 250f, 0.32f, false),
                (pGrassC,  new Vector3(-2.30f, 0.60f,  3.20f),  45f, 1.65f, false),
                (pGrassC,  new Vector3( 2.35f, 0.60f,  3.20f), 215f, 1.65f, false),
            });

            // Tier 3 (0.64..0.98): Full mystical overgrown garden canopy + 12 floating luminous spirit orbs!
            SpawnDecorSet(t3.transform, foliageMat, new (GameObject, Vector3, float, float, bool)[]
            {
                (pBush,   new Vector3( 0.00f, 0.60f, 10.90f),  15f, 0.48f, false),
                (pBush,   new Vector3(-5.10f, 0.60f,  9.60f), 110f, 0.46f, false),
                (pBush,   new Vector3( 5.10f, 0.60f,  9.60f), 290f, 0.46f, false),
                (pFernD,  new Vector3(-3.90f, 0.60f,  5.50f),  60f, 2.10f, true),
                (pFernA,  new Vector3( 3.90f, 0.60f,  5.50f), 240f, 2.10f, true),
                (pGrassC, new Vector3(-0.95f, 0.60f,  9.20f),  35f, 2.20f, false),
                (pGrassC, new Vector3( 0.95f, 0.60f,  9.20f), 215f, 2.20f, false),
            });

            Vector3[] crystalPositions =
            {
                new Vector3(-2.1f, 2.2f,  6.3f),
                new Vector3( 2.1f, 2.2f,  6.3f),
                new Vector3(-2.9f, 3.0f,  8.3f),
                new Vector3( 2.9f, 3.0f,  8.3f),
                new Vector3(-1.3f, 3.4f,  9.5f),
                new Vector3( 1.3f, 3.4f,  9.5f),
                new Vector3( 0.0f, 3.9f,  9.8f),
                new Vector3(-4.1f, 2.7f,  4.4f),
                new Vector3( 4.1f, 2.7f,  4.4f),
                new Vector3(-4.4f, 2.8f,  0.6f),
                new Vector3( 4.4f, 2.8f,  0.6f),
            };
            for (int i = 0; i < crystalPositions.Length; i++)
            {
                GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                orb.name = $"Sacred_SpiritOrb_{i:00}";
                orb.transform.SetParent(t3.transform, false);
                orb.transform.position = crystalPositions[i];
                orb.transform.localScale = new Vector3(0.20f, 0.32f, 0.20f);
                Object.DestroyImmediate(orb.GetComponent<Collider>());
                Renderer r = orb.GetComponent<Renderer>();
                if (r != null) r.sharedMaterial = crystalMat;
                orb.SetActive(false); // Hidden at default low decor level; emerges smoothly when rotating the Decor Ring!
            }

            // Hide Tier 2 by default in Edit Mode so sanctuary starts cleanly sparse until Decor Ring is rotated up
            for (int i = 0; i < t2.transform.childCount; i++)
                t2.transform.GetChild(i).gameObject.SetActive(false);

            return (t1.transform, t2.transform, t3.transform);
        }

        private static void SpawnDecorSet(Transform parent, Material foliageMat, (GameObject prefab, Vector3 pos, float yaw, float scale, bool forceMat)[] items)
        {
            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i];
                if (item.prefab == null) continue;
                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(item.prefab, parent);
                go.name = $"Decor_{i:00}_{item.prefab.name}";
                go.transform.position = item.pos;
                go.transform.rotation = Quaternion.Euler(0f, item.yaw, 0f);
                go.transform.localScale = Vector3.one * item.scale;

                foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
                    Object.DestroyImmediate(c);

            if (item.forceMat && foliageMat != null)
                {
                    foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                    {
                        Material[] mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                        for (int m = 0; m < mats.Length; m++) mats[m] = foliageMat;
                        r.sharedMaterials = mats;
                    }
                }
                else
                {
                    Material mushFallback = AssetDatabase.LoadAssetAtPath<Material>("Assets/External/Nature/Materials/Foilage/Mushrooms/MushroomBrown.mat")
                                         ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/External/Nature/Materials/Foilage/Mushrooms/MushroomYellow.mat")
                                         ?? foliageMat;
                    Material fallbackMat = item.prefab.name.Contains("Mushroom") ? mushFallback : foliageMat;
                    if (fallbackMat != null)
                    {
                        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                        {
                            Material[] mats = r.sharedMaterials;
                            bool changed = false;
                            if (mats == null || mats.Length == 0)
                            {
                                mats = new[] { fallbackMat };
                                changed = true;
                            }
                            else
                            {
                                for (int m = 0; m < mats.Length; m++)
                                {
                                    if (mats[m] == null || mats[m].shader == null || mats[m].shader.name == "Hidden/InternalErrorShader")
                                    {
                                        mats[m] = fallbackMat;
                                        changed = true;
                                    }
                                }
                            }
                            if (changed) r.sharedMaterials = mats;
                        }
                    }
                }
            }
        }

        private static void CreateAltarAmbientMotes(Transform altarParent)
        {
            GameObject go = new GameObject("Altar_WhiteMotes_VFX");
            go.transform.SetParent(altarParent, false);
            go.transform.localPosition = new Vector3(0f, 0.85f, 0f);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 4.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.10f, 0.28f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.022f);
            main.startColor = new Color(0.96f, 0.98f, 1.0f, 0.68f);
            main.maxParticles = 140;

            var emission = ps.emission;
            emission.rateOverTime = 26f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.15f;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            AnimationCurve bell = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(0.25f, 1f),
                new Keyframe(0.80f, 0.85f),
                new Keyframe(1f, 0f));
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, bell);

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.92f, 0.96f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.25f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = new ParticleSystem.MinMaxGradient(g);

            // Generate & save a crisp 128x128 smooth circular radial stardust texture so motes are delicate glowing specks, never blocky squares!
            if (!AssetDatabase.IsValidFolder(ArmillaryMatDir))
                AssetDatabase.CreateFolder("Assets/Models/Props/ArmillarySphere", "Materials");

            string texPath = $"{ArmillaryMatDir}/Tex_SoftMote.png";
            if (!System.IO.File.Exists(texPath))
            {
                const int sz = 128;
                Texture2D softTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
                float half = sz * 0.5f;
                for (int y = 0; y < sz; y++)
                {
                    for (int x = 0; x < sz; x++)
                    {
                        float dx = (x + 0.5f - half) / half;
                        float dy = (y + 0.5f - half) / half;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Pow(Mathf.Clamp01(1f - d), 3.0f);
                        softTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                }
                softTex.Apply();
                System.IO.File.WriteAllBytes(texPath, softTex.EncodeToPNG());
                Object.DestroyImmediate(softTex);
                AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceSynchronousImport);
                TextureImporter ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
                if (ti != null)
                {
                    ti.alphaIsTransparency = true;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.SaveAndReimport();
                }
            }
            Texture2D moteTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (s != null)
            {
                string matPath = $"{ArmillaryMatDir}/Mat_Armillary_Motes.mat";
                Material moteMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (moteMat == null)
                {
                    moteMat = new Material(s);
                    AssetDatabase.CreateAsset(moteMat, matPath);
                }
                if (moteMat.HasProperty("_BaseMap") && moteTex != null) moteMat.SetTexture("_BaseMap", moteTex);
                if (moteMat.HasProperty("_MainTex") && moteTex != null) moteMat.SetTexture("_MainTex", moteTex);
                if (moteMat.HasProperty("_BaseColor")) moteMat.SetColor("_BaseColor", new Color(0.96f, 0.98f, 1.0f, 0.80f));
                if (moteMat.HasProperty("_Surface")) moteMat.SetFloat("_Surface", 1f);
                if (moteMat.HasProperty("_Blend")) moteMat.SetFloat("_Blend", 2f); // Additive soft shimmer
                moteMat.renderQueue = 3000;
                EditorUtility.SetDirty(moteMat);

                var rend = go.GetComponent<ParticleSystemRenderer>();
                if (rend != null)
                {
                    rend.sharedMaterial = moteMat;
                    rend.renderMode = ParticleSystemRenderMode.Billboard;
                }
            }
        }

        #endregion
    }
}
