using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BarrierWallBrickBuilder
{
    private const string BrickFbxPath = "Assets/DestructibleWallGenerator/Example/Prefabs/Brick.fbx";
    private const string ContainerName = "DestructibleBricks";

    [MenuItem("Tools/RabbitGame/將所有 BarrierWall 替換為可碎裂磚塊牆")]
    public static void BuildAllBarrierWalls()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[BarrierWallBrickBuilder] 請先退出 Play Mode 再執行。");
            return;
        }

        BarrierWall[] walls = Object.FindObjectsByType<BarrierWall>(FindObjectsSortMode.None);
        if (walls.Length == 0)
        {
            Debug.LogWarning("[BarrierWallBrickBuilder] 目前場景找不到任何 BarrierWall。");
            return;
        }

        GameObject brickPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BrickFbxPath);
        Mesh brickMesh = null;
        if (brickPrefab != null)
        {
            MeshFilter mf = brickPrefab.GetComponentInChildren<MeshFilter>();
            if (mf != null) brickMesh = mf.sharedMesh;
        }

        int builtWalls = 0;
        foreach (BarrierWall wall in walls)
        {
            if (wall == null) continue;
            BuildSingleWall(wall, brickMesh);
            builtWalls++;
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log($"<color=green>[BarrierWallBrickBuilder] 已為 {builtWalls} 面 BarrierWall 建立可碎裂磚塊牆！請按 Ctrl+S 儲存場景。</color>");
    }

    private static void BuildSingleWall(BarrierWall wall, Mesh brickMesh)
    {
        Transform oldContainer = wall.transform.Find(ContainerName);
        if (oldContainer != null)
        {
            Undo.DestroyObjectImmediate(oldContainer.gameObject);
        }

        MeshRenderer wallRenderer = wall.GetComponent<MeshRenderer>();
        Material wallMat = wallRenderer != null ? wallRenderer.sharedMaterial : null;
        if (wallRenderer != null)
        {
            Undo.RecordObject(wallRenderer, "Hide BarrierWall MeshRenderer");
            wallRenderer.enabled = false;
        }

        GameObject container = new GameObject(ContainerName);
        Undo.RegisterCreatedObjectUndo(container, "Create DestructibleBricks");
        container.transform.SetParent(wall.transform, false);
        container.transform.localPosition = Vector3.zero;
        container.transform.localRotation = Quaternion.identity;

        // 補償父物件的 Scale (例如 100, 100, 5)，讓子磚塊在本地 [-0.5, 0.5] 立方空間內整齊排列
        Vector3 parentScale = wall.transform.lossyScale;
        float safeX = Mathf.Max(0.01f, Mathf.Abs(parentScale.x));
        float safeY = Mathf.Max(0.01f, Mathf.Abs(parentScale.y));
        float safeZ = Mathf.Max(0.01f, Mathf.Abs(parentScale.z));

        // 以實際世界尺寸決定磚塊數量（每塊約 5m 寬 x 4m 高，讓玩家視角明顯看出磚塊碎裂）
        int cols = Mathf.Clamp(Mathf.RoundToInt(safeX / 5f), 6, 24);
        int rows = Mathf.Clamp(Mathf.RoundToInt(safeY / 4f), 6, 28);

        float cellW = 1f / cols;
        float cellH = 1f / rows;
        float gap = 0.08f; // 較明顯的磚縫比例

        Mesh fallbackCube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        Mesh targetMesh = brickMesh != null ? brickMesh : fallbackCube;
        Vector3 meshBoundsSize = targetMesh != null ? targetMesh.bounds.size : Vector3.one;
        Vector3 meshBoundsCenter = targetMesh != null ? targetMesh.bounds.center : Vector3.zero;

        // 檢查 Brick.fbx 軸向比例，確保磚塊填滿每個格子
        float sx = (cellW * (1f - gap)) / Mathf.Max(0.001f, meshBoundsSize.x);
        float sy = (cellH * (1f - gap)) / Mathf.Max(0.001f, meshBoundsSize.y);
        float sz = 0.96f / Mathf.Max(0.001f, meshBoundsSize.z);

        for (int r = 0; r < rows; r++)
        {
            float yCenter = -0.5f + (r + 0.5f) * cellH;
            float rowOffset = (r % 2 == 1) ? cellW * 0.5f : 0f;

            for (int c = 0; c < cols; c++)
            {
                float xCenter = -0.5f + (c + 0.5f) * cellW + rowOffset;
                if (xCenter > 0.5f) xCenter -= 1f;

                GameObject brick = new GameObject($"Brick_{r}_{c}");
                brick.transform.SetParent(container.transform, false);
                brick.transform.localPosition = new Vector3(
                    xCenter - meshBoundsCenter.x * sx,
                    yCenter - meshBoundsCenter.y * sy,
                    -meshBoundsCenter.z * sz);
                brick.transform.localRotation = Quaternion.identity;
                brick.transform.localScale = new Vector3(sx, sy, sz);
                brick.layer = wall.gameObject.layer;

                MeshFilter mf = brick.AddComponent<MeshFilter>();
                mf.sharedMesh = targetMesh;

                MeshRenderer mr = brick.AddComponent<MeshRenderer>();
                if (wallMat != null) mr.sharedMaterial = wallMat;

                BoxCollider bc = brick.AddComponent<BoxCollider>();
                bc.center = meshBoundsCenter;
                bc.size = meshBoundsSize;
                bc.enabled = false; // 擊破前由外層 BarrierWall 負責阻擋，擊破時由 BarrierWall.cs 啟用

                Rigidbody rb = brick.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.mass = 1f;
            }
        }
    }
}
