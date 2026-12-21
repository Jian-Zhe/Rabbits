using UnityEngine;

public class FallingBlockSpawner : MonoBehaviour
{
    [Header("生成設定")]
    [SerializeField] private GameObject blockPrefab;   // 可留空，腳本會自動動態建立預設 Cube
    [SerializeField] private float spawnInterval = 0.5f; // 生成間隔 (秒)
    [SerializeField] private float spawnHeight = 10f;   // 生成高度 (相對於 Spawner 或地表)
    [SerializeField] private Vector2 spawnAreaSize = new Vector2(12f, 12f); // 水平生成範圍 (X, Z)

    [Header("方塊生命週期")]
    [SerializeField] private float blockLifeTime = 5f;  // 生成幾秒後自動銷毀，避免塞滿場景

    private float timer = 0f;

    void Update()
    {
        timer += Time.deltaTime;
        if (timer >= spawnInterval)
        {
            timer = 0f;
            SpawnFallingBlock();
        }
    }

    private void SpawnFallingBlock()
    {
        // 在設定的範圍內隨機計算 X 與 Z 偏移
        float randomX = Random.Range(-spawnAreaSize.x * 0.5f, spawnAreaSize.x * 0.5f);
        float randomZ = Random.Range(-spawnAreaSize.y * 0.5f, spawnAreaSize.y * 0.5f);
        Vector3 spawnPosition = transform.position + new Vector3(randomX, spawnHeight, randomZ);

        GameObject block;

        if (blockPrefab != null)
        {
            block = Instantiate(blockPrefab, spawnPosition, Random.rotation);
        }
        else
        {
            // 若未指定 Prefab，自動建立帶有 Rigidbody 的基礎 Cube
            block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.transform.position = spawnPosition;
            block.transform.rotation = Random.rotation;

            Rigidbody rb = block.AddComponent<Rigidbody>();
            rb.mass = 1f;
        }

        // 超過生命週期自動銷毀
        Destroy(block, blockLifeTime);
    }

    private void OnDrawGizmosSelected()
    {
        // 在 Scene 視窗以黃色線框標記生成範圍
        Gizmos.color = Color.yellow;
        Vector3 center = transform.position + Vector3.up * spawnHeight;
        Gizmos.DrawWireCube(center, new Vector3(spawnAreaSize.x, 0.5f, spawnAreaSize.y));
    }
}