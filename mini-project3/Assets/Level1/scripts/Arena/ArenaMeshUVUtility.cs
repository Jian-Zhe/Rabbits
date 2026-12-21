using UnityEngine;

/// <summary>
/// 依物件的世界尺寸重算 Cube Mesh UV，讓不同大小方塊上的貼圖維持一致比例。
/// </summary>
public static class ArenaMeshUVUtility
{
    /// <summary>
    /// 依據方塊的實際尺寸 (size) 與每張貼圖對應的世界公尺數 (tileWorldSize) 重新映射 UV。
    /// 當 tileWorldSize 小於等於 0 時保留原始預設 UV。
    /// </summary>
    public static void ApplyWorldScaleUV(GameObject cube, Vector3 size, float tileWorldSize)
    {
        if (cube == null || tileWorldSize <= 0.001f) return;

        MeshFilter mf = cube.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;

        Mesh mesh = Object.Instantiate(mf.sharedMesh);
        mesh.name = $"{mf.sharedMesh.name}_WorldUV";

        Vector3[] vertices = mesh.vertices;
        Vector3[] normals = mesh.normals;
        Vector2[] uvs = new Vector2[vertices.Length];

        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 v = vertices[i];
            Vector3 n = normals[i];

            if (Mathf.Abs(n.y) > 0.5f)
            {
                uvs[i] = new Vector2((v.x + 0.5f) * size.x, (v.z + 0.5f) * size.z) / tileWorldSize;
            }
            else if (Mathf.Abs(n.z) > 0.5f)
            {
                uvs[i] = new Vector2((v.x + 0.5f) * size.x, (v.y + 0.5f) * size.y) / tileWorldSize;
            }
            else
            {
                uvs[i] = new Vector2((v.z + 0.5f) * size.z, (v.y + 0.5f) * size.y) / tileWorldSize;
            }
        }

        mesh.uv = uvs;
        mf.sharedMesh = mesh;
    }
}
