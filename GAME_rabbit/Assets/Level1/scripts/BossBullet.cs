using UnityEngine;

[RequireComponent(typeof(Collider))]
public class BossBullet : MonoBehaviour
{
    [Header("彈幕數值")]
    [SerializeField] private float speed = 12f;
    [SerializeField] private float damage = 15f;
    [SerializeField] private float lifeTime = 6f; // 生存時間 (秒)
    [SerializeField] private float staminaRewardOnDodge = 200f;

    [Header("圖層判定 (可留空使用 Tag 或 Component 判定)")]
    [SerializeField] private LayerMask obstacleLayer; // 障礙物圖層 (如遮蔽物/牆壁)

    [Header("WarFX 受擊特效與音效")]
    [SerializeField] private GameObject warfxBulletHitPrefab; // 拖入 WarFX 爆炸特效 Prefab
    [SerializeField] private AudioClip bulletHitSoundClip;    // 拖入玩家中彈爆炸音效
    [Range(0f, 5f)]
    [SerializeField] private float hitSoundVolume = 1.0f;

    [Header("子彈擦身飛過音效")]
    [SerializeField] private AudioClip flybySoundClip;        // 拖入子彈靠近玩家時的飛過音效
    [Range(0f, 5f)]
    [SerializeField] private float flybySoundVolume = 0.7f;
    [SerializeField] private float flybyTriggerDistance = 3.5f;

    private Vector3 moveDirection = Vector3.forward;
    private bool hasHit = false;
    private bool hasPlayedFlyby = false;
    private Transform playerTransform;
    private static Transform cachedPlayerTransform;

    void Awake()
    {
        // 強制確保 Collider 為 Trigger，保證不會推擠任何實體障礙物
        Collider col = GetComponent<Collider>();
        col.isTrigger = true;

        // 若身上有 Rigidbody，關閉重力並設為 Kinematic
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.useGravity = false;
            rb.isKinematic = true;
        }
    }

    void Start()
    {
        // 超過生存時間自動自我銷毀
        Destroy(gameObject, lifeTime);

        if (cachedPlayerTransform == null)
        {
            PlayerHealth player = FindFirstObjectByType<PlayerHealth>();
            if (player != null)
            {
                cachedPlayerTransform = player.transform;
            }
        }
        playerTransform = cachedPlayerTransform;
    }

    /// <summary>
    /// 初始化彈幕方向與速度
    /// </summary>
    public void Initialize(Vector3 direction, float customSpeed = -1f)
    {
        moveDirection = direction.normalized;
        if (customSpeed > 0f)
        {
            speed = customSpeed;
        }

        // 旋轉彈幕朝向前進方向
        if (moveDirection.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(moveDirection);
        }
    }

    void Update()
    {
        // 依照設定方向不受重力勻速直線前進
        transform.position += moveDirection * (speed * Time.deltaTime);

        if (!hasHit && !hasPlayedFlyby && flybySoundClip != null && playerTransform != null)
        {
            float sqrDist = (transform.position - playerTransform.position).sqrMagnitude;
            if (sqrDist <= flybyTriggerDistance * flybyTriggerDistance)
            {
                hasPlayedFlyby = true;
                PlayOneShot2D(flybySoundClip, flybySoundVolume, transform.position);
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (hasHit) return;

        // 1. 排除同類彈幕彼此碰撞
        if (other.GetComponent<BossBullet>() != null) return;

        // 2. 檢測是否擊中玩家
        PlayerHealth player = other.GetComponent<PlayerHealth>();
        if (player == null)
        {
            // 嘗試往父層抓取 (例如子物件 Collider 觸發)
            player = other.GetComponentInParent<PlayerHealth>();
        }

        if (player != null)
        {
            hasHit = true;
            bool tookDamage = player.TakeDamage(damage);

            if (tookDamage)
            {
                // 確實擊中玩家並扣血：在接觸點生成 WarFX 特效與中彈音效
                Vector3 hitPoint = other.ClosestPoint(transform.position);
                SpawnBulletHitEffects(hitPoint);
            }
            else
            {
                // 若在無敵幀中被擊中，判定為極限閃避並回補精力
                PlayerStamina stamina = player.GetComponent<PlayerStamina>();
                if (stamina != null)
                {
                    stamina.RestoreStamina(staminaRewardOnDodge);
                }
            }

            Destroy(gameObject);
            return;
        }

        // 3. 檢測是否撞到障礙物/牆壁/遮蔽物 (透過 Layer 或 Tag 判定)
        bool isObstacle = false;

        // 檢查 LayerMask
        if (obstacleLayer.value != 0 && ((1 << other.gameObject.layer) & obstacleLayer.value) != 0)
        {
            isObstacle = true;
        }

        if (isObstacle)
        {
            hasHit = true;
            // 若希望子彈撞牆也有小火花，可在此處也呼叫 SpawnBulletHitEffects(transform.position);
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// 生成彈幕命中特效與音效
    /// </summary>
    private void SpawnBulletHitEffects(Vector3 position)
    {
        if (warfxBulletHitPrefab != null)
        {
            Instantiate(warfxBulletHitPrefab, position, Quaternion.identity);
        }

        if (bulletHitSoundClip != null)
        {
            PlayOneShot2D(bulletHitSoundClip, hitSoundVolume, position);
        }
    }

    private static void PlayOneShot2D(AudioClip clip, float volume, Vector3 fallbackPos)
    {
        // 使用主攝影機上的常駐 2D AudioSource 即時播放，避免 PlayClipAtPoint 動態建置物件造成延遲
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
            camAudio.PlayOneShot(clip, volume);
        }
        else
        {
            AudioSource.PlayClipAtPoint(clip, fallbackPos, volume);
        }
    }
}