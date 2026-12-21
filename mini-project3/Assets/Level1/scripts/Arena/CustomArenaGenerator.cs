using System;
using System.Collections.Generic;
using UnityEngine;

[ExecuteInEditMode]
public class CustomArenaGenerator : MonoBehaviour
{
    [System.Serializable]
    public class BlockConfig
    {
        public string name = "Block";
        public Vector3 localPosition = Vector3.zero;
        public Vector3 size = new Vector3(3f, 1f, 3f);
        public Material customMaterial; // 若為空則使用 defaultBlockMaterial
    }

    [Header("場地主體設定")]
    [SerializeField] private Vector2 arenaSize = new Vector2(40f, 60f);
    [SerializeField] private float floorThickness = 1f;
    [SerializeField] private bool generateWalls = true;
    [SerializeField] private bool generateCeiling = true;
    [SerializeField] private float wallHeight = 5f;
    [SerializeField] private float wallThickness = 1f;
    [Tooltip("勾選後會將生成的地板、牆壁、天花板與障礙物設為 Static，供 Lighting 烘焙使用")]
    [SerializeField] private bool markArenaStaticForBaking = true;

    [Header("牆面火把與烘焙光源設定")]
    [SerializeField] private bool generateWallTorches = true;
    [Tooltip("拖入火把 Prefab（例如 DungeonModularPack/Prefabs/Torch_A）；若內含 Point Light 會自動設為 Baked/Mixed，沒有則自動補上")]
    [SerializeField] private GameObject torchPrefab;
    [SerializeField] private float torchSpacing = 25f;
    [SerializeField] private float torchMountHeight = 4.5f;
    [SerializeField] private float torchWallOffset = 0.25f;
    [SerializeField] private Vector3 torchRotationOffset = Vector3.zero;
    [SerializeField] private Color torchLightColor = new Color(1f, 0.56f, 0.22f, 1f);
    [SerializeField] private float torchLightRange = 28f;
    [SerializeField] private float torchLightIntensity = 55f;
    [SerializeField] private Vector3 torchLightLocalOffset = new Vector3(0f, 0.6f, 0.25f);
    [SerializeField] private bool useMixedInsteadOfBaked = false;

    [Header("地下城環境光與霧氣 (Fog)")]
    [SerializeField] private bool applyDungeonLightingAndFog = true;
    [SerializeField] private Color dungeonAmbientColor = new Color(0.15f, 0.18f, 0.26f, 1f); // #262D42
    [SerializeField] private Color dungeonFogColor = new Color(0.059f, 0.071f, 0.106f, 1f); // #0F121B
    [Range(0f, 0.05f)]
    [SerializeField] private float dungeonFogDensity = 0.005f;

    [Header("天花板主照明光源")]
    [SerializeField] private bool generateCeilingLights = true;
    [SerializeField] private int ceilingLightCols = 2;
    [SerializeField] private int ceilingLightRows = 4;
    [Tooltip("光源離地高度（會自動限制在牆高以內）")]
    [SerializeField] private float ceilingLightHeight = 35f;
    [SerializeField] private bool ceilingLightsUseSpot = true;
    [SerializeField] private Color ceilingLightColor = new Color(0.75f, 0.82f, 1f, 1f);
    [SerializeField] private float ceilingLightRange = 75f;
    [SerializeField] private float ceilingLightIntensity = 1200f;
    [Range(30f, 170f)]
    [SerializeField] private float ceilingSpotAngle = 120f;

    [Header("【自訂場景方塊清單 (掩體 / 跳台)】")]
    [SerializeField] private List<BlockConfig> blocks = new List<BlockConfig>()
    {
        // 掩體範例：較厚、貼地，阻擋彈幕
        new BlockConfig { name = "Cover_Left", localPosition = new Vector3(-6f, 1.5f, 6f), size = new Vector3(4f, 3f, 1.5f) },
        new BlockConfig { name = "Cover_Right", localPosition = new Vector3(6f, 1.5f, 6f), size = new Vector3(4f, 3f, 1.5f) },
        
        // 跑酷跳台範例：不同高度階梯，供玩家起跳墊腳
        new BlockConfig { name = "Platform_Step1", localPosition = new Vector3(-12f, 1.2f, -4f), size = new Vector3(3f, 0.6f, 3f) },
        new BlockConfig { name = "Platform_Step2", localPosition = new Vector3(-12f, 2.8f, 2f), size = new Vector3(3f, 0.6f, 3f) },
        new BlockConfig { name = "Platform_High", localPosition = new Vector3(-8f, 4.5f, 8f), size = new Vector3(4f, 0.6f, 4f) }
    };

    [Header("預設材質與圖層")]
    [SerializeField] private Material defaultFloorMaterial;
    [SerializeField] private Material defaultBlockMaterial;
    [Tooltip("天花板材質（若留空則自動使用 Default Block Material 或 Default Floor Material）")]
    [SerializeField] private Material defaultCeilingMaterial;
    [Tooltip("勾選後，方塊清單中原本設為 white 的方塊在生成時會改用 Default Block Material（紅色等其他自訂材質會保留）")]
    [SerializeField] private bool replaceWhiteBlocksWithDefault = true;
    [Tooltip("每幾公尺重複一次貼圖（數值越小磚塊越密；設為 0 則維持預設 UV）")]
    [SerializeField] private float textureTileWorldSize = 3f;
    [SerializeField] private string groundLayerName = "Ground";

    private const string ContainerName = "Generated_Custom_Arena";

    [ContextMenu("一鍵生成場景 (Generate Arena)")]
    public void GenerateArena()
    {
        ClearArena();

        int groundLayer = LayerMask.NameToLayer(groundLayerName);
        if (groundLayer == -1) groundLayer = 0;

        GameObject container = new GameObject(ContainerName);
        container.transform.SetParent(transform, false);

        // 1. 生成地面
        CreateFloor(container.transform, groundLayer);

        // 2. 生成外圍圍牆
        if (generateWalls)
        {
            CreateWalls(container.transform, groundLayer);
        }

        // 2.5 生成天花板（密室封頂）
        if (generateCeiling)
        {
            CreateCeiling(container.transform, groundLayer);
        }

        // 2.6 沿牆面等距放置火把與烘焙點光源
        if (generateWallTorches)
        {
            CreateWallTorches(container.transform);
        }

        // 2.65 在場地上空均勻放置天花板主照明光源
        if (generateCeilingLights)
        {
            CreateCeilingLights(container.transform);
        }

        // 2.7 套用地下城環境光與指數平方霧氣
        if (applyDungeonLightingAndFog)
        {
            ApplyDungeonLightingAndFog();
        }

        // 3. 逐一讀取清單生成個別方塊 (統一掛載 Obstacle Tag 與 Ground Layer)
        GameObject blocksRoot = new GameObject("Custom_Blocks");
        blocksRoot.transform.SetParent(container.transform, false);

        foreach (var b in blocks)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = b.name;
            obj.tag = "Obstacle";  // 彈幕撞到會銷毀、障礙物不被推動
            obj.layer = groundLayer; // 設為 Ground，角色能起跳著地
            obj.transform.SetParent(blocksRoot.transform, false);
            obj.transform.localPosition = b.localPosition;
            obj.transform.localScale = b.size;

            Material mat = ResolveBlockMaterial(b.customMaterial);
            if (mat != null) obj.GetComponent<Renderer>().sharedMaterial = mat;
            ArenaMeshUVUtility.ApplyWorldScaleUV(obj, b.size, textureTileWorldSize);
            ApplyStaticFlag(obj);
        }

        Debug.Log("<color=green>[CustomArenaGenerator] 場景方塊生成完成！</color>");
    }

    private Material ResolveBlockMaterial(Material customMaterial)
    {
        if (customMaterial == null) return defaultBlockMaterial;

        if (replaceWhiteBlocksWithDefault && defaultBlockMaterial != null && customMaterial.name == "white")
        {
            return defaultBlockMaterial;
        }

        return customMaterial;
    }

    [ContextMenu("將白色方塊改回跟隨預設材質 (Clear White Custom Material)")]
    public void ClearWhiteCustomMaterials()
    {
#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(this, "Clear White Custom Materials");
#endif
        int clearedCount = 0;
        if (blocks != null)
        {
            foreach (var b in blocks)
            {
                if (b.customMaterial != null && b.customMaterial.name == "white")
                {
                    b.customMaterial = null;
                    clearedCount++;
                }
            }
        }
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
        Debug.Log($"<color=green>[CustomArenaGenerator] 已將 {clearedCount} 個白色方塊改回跟隨 Default Block Material（紅色方塊已保留）。</color>");
    }

    [ContextMenu("清空生成的場景 (Clear Arena)")]
    public void ClearArena()
    {
        Transform existing = transform.Find(ContainerName);
        if (existing != null)
        {
            if (Application.isPlaying) Destroy(existing.gameObject);
            else DestroyImmediate(existing.gameObject);
        }
    }

    private void CreateFloor(Transform parent, int layer)
    {
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Floor";
        floor.layer = layer;
        floor.transform.SetParent(parent, false);
        floor.transform.localPosition = new Vector3(0, -floorThickness * 0.5f, 0);
        Vector3 floorScale = new Vector3(arenaSize.x, floorThickness, arenaSize.y);
        floor.transform.localScale = floorScale;
        if (defaultFloorMaterial != null) floor.GetComponent<Renderer>().sharedMaterial = defaultFloorMaterial;
        ArenaMeshUVUtility.ApplyWorldScaleUV(floor, floorScale, textureTileWorldSize);
        ApplyStaticFlag(floor);
    }

    private void CreateCeiling(Transform parent, int layer)
    {
        GameObject ceiling = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ceiling.name = "Ceiling";
        ceiling.tag = "Obstacle";
        ceiling.layer = layer;
        ceiling.transform.SetParent(parent, false);
        ceiling.transform.localPosition = new Vector3(0, wallHeight + floorThickness * 0.5f, 0);
        Vector3 ceilingScale = new Vector3(arenaSize.x, floorThickness, arenaSize.y);
        ceiling.transform.localScale = ceilingScale;

        Material mat = defaultCeilingMaterial != null
            ? defaultCeilingMaterial
            : (defaultBlockMaterial != null ? defaultBlockMaterial : defaultFloorMaterial);
        if (mat != null) ceiling.GetComponent<Renderer>().sharedMaterial = mat;
        ArenaMeshUVUtility.ApplyWorldScaleUV(ceiling, ceilingScale, textureTileWorldSize);
        ApplyStaticFlag(ceiling);
    }

    private void CreateWalls(Transform parent, int layer)
    {
        GameObject wallGroup = new GameObject("Walls");
        wallGroup.transform.SetParent(parent, false);

        float halfX = arenaSize.x * 0.5f;
        float halfZ = arenaSize.y * 0.5f;
        float posY = wallHeight * 0.5f;

        CreateWall(wallGroup.transform, new Vector3(0, posY, halfZ), new Vector3(arenaSize.x, wallHeight, wallThickness), "Wall_North", layer);
        CreateWall(wallGroup.transform, new Vector3(0, posY, -halfZ), new Vector3(arenaSize.x, wallHeight, wallThickness), "Wall_South", layer);
        CreateWall(wallGroup.transform, new Vector3(halfX, posY, 0), new Vector3(wallThickness, wallHeight, arenaSize.y), "Wall_East", layer);
        CreateWall(wallGroup.transform, new Vector3(-halfX, posY, 0), new Vector3(wallThickness, wallHeight, arenaSize.y), "Wall_West", layer);
    }

    private void CreateWall(Transform parent, Vector3 pos, Vector3 size, string name, int layer)
    {
        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = name;
        wall.tag = "Obstacle";
        wall.layer = layer;
        wall.transform.SetParent(parent, false);
        wall.transform.localPosition = pos;
        wall.transform.localScale = size;
        if (defaultBlockMaterial != null) wall.GetComponent<Renderer>().sharedMaterial = defaultBlockMaterial;
        ArenaMeshUVUtility.ApplyWorldScaleUV(wall, size, textureTileWorldSize);
        ApplyStaticFlag(wall);
    }

    private void ApplyStaticFlag(GameObject obj)
    {
        if (!markArenaStaticForBaking) return;
#if UNITY_EDITOR
        obj.isStatic = true;
#endif
    }

    private void CreateWallTorches(Transform parent)
    {
        if (torchPrefab == null)
        {
            Debug.LogWarning("[CustomArenaGenerator] 尚未指定 Torch Prefab（請將 Torch_A 拖入欄位），已略過火把生成。");
            return;
        }

        GameObject torchesRoot = new GameObject("Torches");
        torchesRoot.transform.SetParent(parent, false);

        float halfX = arenaSize.x * 0.5f;
        float halfZ = arenaSize.y * 0.5f;
        float innerOffset = wallThickness * 0.5f + torchWallOffset;
        float mountY = Mathf.Clamp(torchMountHeight, 1f, Mathf.Max(1f, wallHeight - 1f));
        float spacing = Mathf.Max(4f, torchSpacing);

        // 北牆 (Z+) 與 南牆 (Z-)
        PlaceTorchesAlongSpan(torchesRoot.transform, arenaSize.x, spacing,
            t => new Vector3(t, mountY, halfZ - innerOffset), Quaternion.Euler(0f, 180f, 0f), "Torch_North");
        PlaceTorchesAlongSpan(torchesRoot.transform, arenaSize.x, spacing,
            t => new Vector3(t, mountY, -halfZ + innerOffset), Quaternion.Euler(0f, 0f, 0f), "Torch_South");

        // 東牆 (X+) 與 西牆 (X-)
        PlaceTorchesAlongSpan(torchesRoot.transform, arenaSize.y, spacing,
            t => new Vector3(halfX - innerOffset, mountY, t), Quaternion.Euler(0f, -90f, 0f), "Torch_East");
        PlaceTorchesAlongSpan(torchesRoot.transform, arenaSize.y, spacing,
            t => new Vector3(-halfX + innerOffset, mountY, t), Quaternion.Euler(0f, 90f, 0f), "Torch_West");
    }

    private void PlaceTorchesAlongSpan(
        Transform parent,
        float wallLength,
        float spacing,
        Func<float, Vector3> getLocalPos,
        Quaternion facingRot,
        string prefix)
    {
        int count = Mathf.Max(1, Mathf.FloorToInt(wallLength / spacing));
        float step = wallLength / (count + 1);
        float start = -wallLength * 0.5f;

        for (int i = 1; i <= count; i++)
        {
            float along = start + step * i;
            GameObject torchObj = SpawnPrefabInstance(torchPrefab, parent);
            torchObj.name = $"{prefix}_{i}";
            torchObj.transform.localPosition = getLocalPos(along);
            torchObj.transform.localRotation = facingRot * Quaternion.Euler(torchRotationOffset);
            ApplyStaticFlag(torchObj);
            ConfigureTorchPointLight(torchObj);
        }
    }

    private GameObject SpawnPrefabInstance(GameObject prefab, Transform parent)
    {
#if UNITY_EDITOR
        GameObject instance = UnityEditor.PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
        if (instance != null) return instance;
#endif
        return Instantiate(prefab, parent);
    }

    private void ConfigureTorchPointLight(GameObject torchObj)
    {
        Light pointLight = torchObj.GetComponentInChildren<Light>(true);
        if (pointLight == null)
        {
            GameObject lightObj = new GameObject("Torch_PointLight");
            lightObj.transform.SetParent(torchObj.transform, false);
            lightObj.transform.localPosition = torchLightLocalOffset;
            pointLight = lightObj.AddComponent<Light>();
        }

        pointLight.type = LightType.Point;
        pointLight.color = torchLightColor;
        pointLight.range = torchLightRange;
        pointLight.intensity = torchLightIntensity;
        pointLight.shadows = LightShadows.None;

#if UNITY_EDITOR
        pointLight.lightmapBakeType = useMixedInsteadOfBaked ? LightmapBakeType.Mixed : LightmapBakeType.Baked;
#endif
    }

    private void CreateCeilingLights(Transform parent)
    {
        int cols = Mathf.Max(1, ceilingLightCols);
        int rows = Mathf.Max(1, ceilingLightRows);
        float mountY = Mathf.Clamp(ceilingLightHeight, 2f, Mathf.Max(2f, wallHeight - 1f));

        GameObject lightsRoot = new GameObject("Ceiling_Lights");
        lightsRoot.transform.SetParent(parent, false);

        float spanX = arenaSize.x * 0.6f;
        float spanZ = arenaSize.y * 0.7f;

        for (int r = 0; r < rows; r++)
        {
            float tz = (rows == 1) ? 0.5f : (float)r / (rows - 1);
            float posZ = Mathf.Lerp(-spanZ * 0.5f, spanZ * 0.5f, tz);

            for (int c = 0; c < cols; c++)
            {
                float tx = (cols == 1) ? 0.5f : (float)c / (cols - 1);
                float posX = Mathf.Lerp(-spanX * 0.5f, spanX * 0.5f, tx);

                GameObject lightObj = new GameObject($"CeilingLight_{r}_{c}");
                lightObj.transform.SetParent(lightsRoot.transform, false);
                lightObj.transform.localPosition = new Vector3(posX, mountY, posZ);
                lightObj.transform.localRotation = ceilingLightsUseSpot
                    ? Quaternion.Euler(90f, 0f, 0f)
                    : Quaternion.identity;

                Light l = lightObj.AddComponent<Light>();
                l.type = ceilingLightsUseSpot ? LightType.Spot : LightType.Point;
                l.color = ceilingLightColor;
                l.range = ceilingLightRange;
                l.intensity = ceilingLightIntensity;
                l.spotAngle = ceilingSpotAngle;
                l.shadows = LightShadows.None;

#if UNITY_EDITOR
                l.lightmapBakeType = useMixedInsteadOfBaked ? LightmapBakeType.Mixed : LightmapBakeType.Baked;
#endif
            }
        }
    }

    [ContextMenu("套用地下城環境光與霧氣 (Apply Dungeon Lighting & Fog)")]
    public void ApplyDungeonLightingAndFog()
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = dungeonAmbientColor;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = dungeonFogColor;
        RenderSettings.fogDensity = dungeonFogDensity;

        Debug.Log("<color=cyan>[CustomArenaGenerator] 已套用地下城環境光與 Exponential Squared 霧氣。</color>");
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0f, 1f, 1f, 0.7f); // 統一青色線框

        if (blocks != null)
        {
            foreach (var b in blocks)
            {
                Gizmos.DrawWireCube(b.localPosition, b.size);
            }
        }
    }
}