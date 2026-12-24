using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class AttackHitbox : MonoBehaviour
{
    [Header("攻擊數值")]
    [SerializeField] private float damage = 25f;
    [SerializeField] private float knockbackMagnitude = 8f;

    [Header("WarFX 命中特效與音效")]
    [SerializeField] private GameObject warfxHitPrefab;   // 拖入 WarFX 特效 Prefab
    [SerializeField] private AudioClip hitSoundClip;      // 拖入命中音效檔
    [Range(0f, 5f)]
    [SerializeField] private float hitSoundVolume = 1.0f;

    [Header("鏡頭震動 (CameraShakeFX)")]
    [SerializeField] private bool enableHitCameraShake = true;
    [Range(0f, 1f)]
    [SerializeField] private float hitCameraShakeStress = 0.45f;

    [Header("Debug 視覺化設定")]
    [SerializeField] private bool showGizmos = true;          // Scene 視窗顯示開關
    [SerializeField] private bool showInGameVisual = true;    // Game 畫面即時顯示開關
    [SerializeField] private Color hitboxColor = new Color(1f, 0f, 0f, 0.4f); // 半透明紅色

    private BoxCollider boxCol;
    private MeshRenderer visualRenderer;
    private readonly HashSet<Collider> hitTargets = new HashSet<Collider>();

    void Awake()
    {
        boxCol = GetComponent<BoxCollider>();
        boxCol.isTrigger = true;
        boxCol.enabled = false;

        if (showInGameVisual)
        {
            CreateDebugMesh();
        }
    }

    /// <summary>
    /// 開啟判定框
    /// </summary>
    public void EnableHitbox()
    {
        hitTargets.Clear();
        boxCol.enabled = true;

        if (visualRenderer != null)
        {
            visualRenderer.enabled = true;
        }
    }

    /// <summary>
    /// 關閉判定框
    /// </summary>
    public void DisableHitbox()
    {
        boxCol.enabled = false;
        hitTargets.Clear();

        if (visualRenderer != null)
        {
            visualRenderer.enabled = false;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        // 避免同一次攻擊重複命中同一個目標，或打到玩家自己
        if (hitTargets.Contains(other) || other.transform.root == transform.root)
        {
            return;
        }

        // 1. 檢測是否擊中防護牆弱點
        BossWeakpoint weakpoint = other.GetComponent<BossWeakpoint>();
        if (weakpoint != null)
        {
            hitTargets.Add(other);
            weakpoint.TakeDamage(15f);
            SpawnHitVFXAndSFX(other);
            return;
        }

        // 2. 檢測是否擊中訓練假人 / 敵人
        TrainingDummy dummy = other.GetComponent<TrainingDummy>();
        if (dummy != null)
        {
            hitTargets.Add(other);
            Vector3 knockbackDir = (transform.forward + Vector3.up * 0.2f).normalized * knockbackMagnitude;
            dummy.TakeDamage(damage, knockbackDir);
            bool isBulletSpawner = dummy.GetComponent<BossBulletEmitter>() != null;
            SpawnHitVFXAndSFX(other, playHitSfx: !isBulletSpawner);
        }
    }

    /// <summary>
    /// 在碰撞接觸點生成 WarFX 粒子特效並播放音效
    /// </summary>
    private void SpawnHitVFXAndSFX(Collider targetCollider, bool playHitSfx = true)
    {
        Vector3 hitPoint = targetCollider.ClosestPoint(transform.position);

        if (warfxHitPrefab != null)
        {
            Instantiate(warfxHitPrefab, hitPoint, Quaternion.identity);
        }

        if (enableHitCameraShake && hitCameraShakeStress > 0f)
        {
            StressReceiver receiver = FindFirstObjectByType<StressReceiver>();
            if (receiver != null)
            {
                receiver.InduceStress(hitCameraShakeStress);
            }
        }

        if (playHitSfx && hitSoundClip != null)
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                AudioSource camAudio = cam.GetComponent<AudioSource>();
                if (camAudio == null)
                {
                    camAudio = cam.gameObject.AddComponent<AudioSource>();
                    camAudio.playOnAwake = false;
                    camAudio.spatialBlend = 0f;
                    camAudio.dopplerLevel = 0f;
                }
                camAudio.pitch = 1.0f;
                camAudio.PlayOneShot(hitSoundClip, hitSoundVolume);
            }
            else
            {
                AudioSource.PlayClipAtPoint(hitSoundClip, hitPoint, hitSoundVolume);
            }
        }
    }

    /// <summary>
    /// 動態生成一個與 BoxCollider 完全貼合的半透明紅色方塊，供 Game 視窗觀察
    /// </summary>
    private void CreateDebugMesh()
    {
        GameObject visualObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visualObj.name = "Hitbox_DebugVisual";
        visualObj.transform.SetParent(transform, false);

        // 同步 BoxCollider 的中心與大小
        visualObj.transform.localPosition = boxCol.center;
        visualObj.transform.localScale = boxCol.size;

        // 移除多餘的 Collider，避免干擾物理判定
        Destroy(visualObj.GetComponent<Collider>());

        visualRenderer = visualObj.GetComponent<MeshRenderer>();

        // 建立半透明材質
        Material mat = new Material(Shader.Find("Sprites/Default"));
        mat.color = hitboxColor;
        visualRenderer.material = mat;

        // 預設隱藏
        visualRenderer.enabled = false;
    }

    /// <summary>
    /// Scene 視窗專用 Gizmos (就算沒執行遊戲也能看見範圍)
    /// </summary>
    private void OnDrawGizmos()
    {
        if (!showGizmos) return;

        if (boxCol == null) boxCol = GetComponent<BoxCollider>();
        if (boxCol == null) return;

        // 將座標系轉換為 Hitbox 本地矩陣
        Gizmos.matrix = transform.localToWorldMatrix;

        // 若啟用中顯示半透明實心，未啟用顯示紅色線框
        if (boxCol.enabled)
        {
            Gizmos.color = hitboxColor;
            Gizmos.DrawCube(boxCol.center, boxCol.size);
        }
        else
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(boxCol.center, boxCol.size);
        }
    }
}