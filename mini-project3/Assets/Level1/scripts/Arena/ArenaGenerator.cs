using UnityEngine;

[ExecuteInEditMode] // 允許在編輯模式下直接預覽
public class ArenaGenerator : MonoBehaviour
{
    [Header("場地基本尺寸")]
    [SerializeField] private Vector2 arenaSize = new Vector2(40f, 60f); // X 寬度, Z 長度
    [SerializeField] private float floorThickness = 1f;

    [Header("圍牆設定")]
    [SerializeField] private bool generateWalls = true;
    [SerializeField] private float wallHeight = 5f;
    [SerializeField] private float wallThickness = 1f;

    [Header("掩體柱子設定 (阻擋彈幕用)")]
    [SerializeField] private bool generatePillars = true;
    [SerializeField] private int pillarRows = 2;
    [SerializeField] private int pillarCols = 3;
    [SerializeField] private Vector3 pillarSize = new Vector3(2f, 4f, 2f);

    [Header("跑酷階梯跳台設定")]
    [SerializeField] private bool generatePlatforms = true;
    [SerializeField] private int platformCount = 4;
    [SerializeField] private Vector3 platformSize = new Vector3(4f, 0.5f, 4f);
    [SerializeField] private float minHeight = 2f;
    [SerializeField] private float maxHeight = 6f;

    [Header("材質與圖層設定")]
    [SerializeField] private Material floorMaterial;
    [SerializeField] private Material wallMaterial;
    [SerializeField] private Material obstacleMaterial;
    [Tooltip("每幾公尺重複一次貼圖（數值越小磚塊越密；設為 0 則維持預設 UV）")]
    [SerializeField] private float textureTileWorldSize = 3f;
    [SerializeField] private string groundLayerName = "Ground"; // 必須與你專案的 Layer 名字一致

    // 存放生成的根節點
    private const string ContainerName = "Generated_Arena_Container";

    [ContextMenu("一鍵生成場景 (Generate Arena)")]
    public void GenerateArena()
    {
        ClearArena();

        int groundLayer = LayerMask.NameToLayer(groundLayerName);
        if (groundLayer == -1)
        {
            Debug.LogWarning($"[ArenaGenerator] 找不到名為 '{groundLayerName}' 的 Layer，將使用預設 Default Layer。");
            groundLayer = 0;
        }

        // 建立父節點方便管理與一鍵清除
        GameObject container = new GameObject(ContainerName);
        container.transform.SetParent(transform, false);

        // 1. 生成主地面
        CreateFloor(container.transform, groundLayer);

        // 2. 生成四面圍牆
        if (generateWalls)
        {
            CreateWalls(container.transform, groundLayer);
        }

        // 3. 生成掩體柱子
        if (generatePillars)
        {
            CreatePillars(container.transform, groundLayer);
        }

        // 4. 生成錯落跑酷平台
        if (generatePlatforms)
        {
            CreatePlatforms(container.transform, groundLayer);
        }

        Debug.Log("<color=green>[ArenaGenerator] 場景生成完成！</color>");
    }

    [ContextMenu("清空生成的場景 (Clear Arena)")]
    public void ClearArena()
    {
        Transform existing = transform.Find(ContainerName);
        if (existing != null)
        {
            if (Application.isPlaying)
            {
                Destroy(existing.gameObject);
            }
            else
            {
                DestroyImmediate(existing.gameObject);
            }
        }
    }

    private void CreateFloor(Transform parent, int layer)
    {
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Floor";
        floor.transform.SetParent(parent, false);
        floor.transform.localPosition = new Vector3(0, -floorThickness * 0.5f, 0);
        Vector3 floorScale = new Vector3(arenaSize.x, floorThickness, arenaSize.y);
        floor.transform.localScale = floorScale;
        floor.layer = layer;

        if (floorMaterial != null) floor.GetComponent<Renderer>().sharedMaterial = floorMaterial;
        ArenaMeshUVUtility.ApplyWorldScaleUV(floor, floorScale, textureTileWorldSize);
    }

    private void CreateWalls(Transform parent, int layer)
    {
        GameObject wallsParent = new GameObject("Walls");
        wallsParent.transform.SetParent(parent, false);

        float halfX = arenaSize.x * 0.5f;
        float halfZ = arenaSize.y * 0.5f;
        float posY = wallHeight * 0.5f;

        // 北牆 (Z+)
        CreateWall(wallsParent.transform, new Vector3(0, posY, halfZ), new Vector3(arenaSize.x, wallHeight, wallThickness), "Wall_North", layer);
        // 南牆 (Z-)
        CreateWall(wallsParent.transform, new Vector3(0, posY, -halfZ), new Vector3(arenaSize.x, wallHeight, wallThickness), "Wall_South", layer);
        // 東牆 (X+)
        CreateWall(wallsParent.transform, new Vector3(halfX, posY, 0), new Vector3(wallThickness, wallHeight, arenaSize.y), "Wall_East", layer);
        // 西牆 (X-)
        CreateWall(wallsParent.transform, new Vector3(-halfX, posY, 0), new Vector3(wallThickness, wallHeight, arenaSize.y), "Wall_West", layer);
    }

    private void CreateWall(Transform parent, Vector3 localPos, Vector3 scale, string name, int layer)
    {
        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = name;
        wall.tag = "Obstacle"; // 標記為 Obstacle，彈幕撞到會銷毀
        wall.layer = layer;
        wall.transform.SetParent(parent, false);
        wall.transform.localPosition = localPos;
        wall.transform.localScale = scale;

        if (wallMaterial != null) wall.GetComponent<Renderer>().sharedMaterial = wallMaterial;
        ArenaMeshUVUtility.ApplyWorldScaleUV(wall, scale, textureTileWorldSize);
    }

    private void CreatePillars(Transform parent, int layer)
    {
        GameObject pillarsParent = new GameObject("Pillars");
        pillarsParent.transform.SetParent(parent, false);

        float stepX = (arenaSize.x * 0.7f) / Mathf.Max(1, pillarCols - 1);
        float stepZ = (arenaSize.y * 0.6f) / Mathf.Max(1, pillarRows - 1);
        float startX = -(arenaSize.x * 0.7f) * 0.5f;
        float startZ = -(arenaSize.y * 0.6f) * 0.5f;

        for (int r = 0; r < pillarRows; r++)
        {
            for (int c = 0; c < pillarCols; c++)
            {
                Vector3 pos = new Vector3(startX + c * stepX, pillarSize.y * 0.5f, startZ + r * stepZ);

                GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pillar.name = $"Pillar_{r}_{c}";
                pillar.tag = "Obstacle";
                pillar.layer = layer;
                pillar.transform.SetParent(pillarsParent.transform, false);
                pillar.transform.localPosition = pos;
                pillar.transform.localScale = pillarSize;

                if (obstacleMaterial != null) pillar.GetComponent<Renderer>().sharedMaterial = obstacleMaterial;
                ArenaMeshUVUtility.ApplyWorldScaleUV(pillar, pillarSize, textureTileWorldSize);
            }
        }
    }

    private void CreatePlatforms(Transform parent, int layer)
    {
        GameObject platformsParent = new GameObject("Platforms");
        platformsParent.transform.SetParent(parent, false);

        // 沿著場地兩側生成階梯式跳台
        for (int i = 0; i < platformCount; i++)
        {
            float t = (float)i / Mathf.Max(1, platformCount - 1);
            float height = Mathf.Lerp(minHeight, maxHeight, t);
            
            // 左右交錯分布 (避免都在同一直線上)
            float side = (i % 2 == 0) ? -1f : 1f;
            float posX = side * (arenaSize.x * 0.3f);
            float posZ = Mathf.Lerp(-arenaSize.y * 0.35f, arenaSize.y * 0.35f, t);

            Vector3 pos = new Vector3(posX, height, posZ);

            GameObject platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
            platform.name = $"Platform_{i}_H{height:F1}";
            platform.tag = "Obstacle";
            platform.layer = layer; // 設為 Ground，角色能正常起跳與著地
            platform.transform.SetParent(platformsParent.transform, false);
            platform.transform.localPosition = pos;
            platform.transform.localScale = platformSize;

            if (obstacleMaterial != null) platform.GetComponent<Renderer>().sharedMaterial = obstacleMaterial;
            ArenaMeshUVUtility.ApplyWorldScaleUV(platform, platformSize, textureTileWorldSize);
        }
    }
}