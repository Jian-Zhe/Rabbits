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
    [Range(0f, 1f)]
    [SerializeField] private float hitSoundVolume = 1.0f;

    private Vector3 moveDirection = Vector3.forward;
    private bool hasHit = false;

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
            // 對齊主攝影機播放，確保第三人稱視角拉遠時音效依然清楚響亮
            Vector3 audioPos = Camera.main != null ? Camera.main.transform.position : position;
            AudioSource.PlayClipAtPoint(bulletHitSoundClip, audioPos, hitSoundVolume);
        }
    }
}