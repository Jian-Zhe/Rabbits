using System.Collections;
using UnityEngine;

public enum AttackPattern
{
    HorizontalWall, // 水平一字排
    FanSpread,      // 扇形散彈
    SineWave,       // 波浪擴散
    ExpandingConeRing // 【新增】扁平圓錐擴散環
}

public class BossBulletEmitter : MonoBehaviour
{
    [Header("目標鎖定")]
    [SerializeField] private Transform playerTarget;   // 留空會自動抓取玩家
    [SerializeField] private bool lockHorizontalOnly = true; // 是否只在水平面上朝向玩家 (忽略高度差)
    [SerializeField] private float detectionRange = 15f;     // 偵測到玩家的攻擊範圍
    [SerializeField] private bool alwaysFireIgnoreRange = false; // 勾選後忽略距離限制持續發射
    [SerializeField] private Vector3 fireOriginOffset = Vector3.zero; // 發射點位移（避免貼地發射立刻撞到地板）

    [Header("預製體引用")]
    [SerializeField] private GameObject bulletPrefab;

    [Header("彈幕模式與循環")]
    [SerializeField] private bool useRandomPattern = false; // 是否啟用隨機 Pattern
    [SerializeField] private AttackPattern currentPattern = AttackPattern.FanSpread;
    [SerializeField] private float patternCooldown = 2.5f;

    [Header("【模式 1】水平一字排設定")]
    [SerializeField] private int wallBulletCount = 5;
    [SerializeField] private float wallSpacing = 2.0f;
    [SerializeField] private float wallSpeed = 10f;

    [Header("【模式 2】扇形散彈設定")]
    [SerializeField] private int fanBulletCount = 7;
    [SerializeField] private float fanTotalAngle = 60f;
    [SerializeField] private float fanSpeed = 11f;

    [Header("【模式 3】波浪擴散設定")]
    [SerializeField] private int waveTotalBullets = 15;
    [SerializeField] private float waveMaxAngle = 40f;
    [SerializeField] private float waveInterval = 0.08f;
    [SerializeField] private float waveSpeed = 9f;

    [Header("【模式 4】扁平擴散圓錐環設定")]
    [SerializeField] private int ringCount = 3;             // 總共發射幾圈
    [SerializeField] private int baseRingBullets = 12;       // 第一圈的子彈數量
    [SerializeField] private int bulletsAddPerRing = 4;     // 後續每一圈增加的子彈數
    [SerializeField] private float baseRingAngle = 12f;      // 第一圈的擴散傾角 (度)
    [SerializeField] private float angleStepPerRing = 10f;   // 後續每一圈放大的角度
    [SerializeField] private float ringInterval = 0.25f;     // 每圈之間的發射時間間隔 (秒)
    [SerializeField] private float coneSpeed = 10f;          // 彈幕速度
    [Range(0.1f, 1f)]
    [SerializeField] private float coneFlattenRatio = 0.35f; // 高度扁平比例 (數值越小，上下越扁平)

    [Header("彈幕發射特效與音效")]
    [SerializeField] private GameObject muzzleFlashPrefab; // 拖入 WarFX 的槍口火光或能量爆發 Prefab
    [SerializeField] private AudioClip shootSoundClip;     // 拖入彈幕發射音效
    [Range(0f, 5f)]
    [SerializeField] private float shootVolume = 0.7f;

    [Header("外觀與動畫設定")]
    [SerializeField] private Animator modelAnimator;
    [SerializeField] private Transform visualRoot;
    [SerializeField] private string attackTriggerName = "Attack";
    [SerializeField] private bool rotateVisualToPlayer = true;
    [SerializeField] private float visualTurnSpeed = 8f;
    [SerializeField] private float visualYRotationOffset = 0f;
    [Tooltip("進入遊玩模式播放動畫時，額外套用的垂直位移（負值往下移，例如 -3.5）")]
    [SerializeField] private float playModeVisualOffsetY = -3.5f;

    private float timer = 0f;
    private Coroutine activePatternRoutine;

    void Start()
    {
        FindPlayerTarget();
        if (modelAnimator == null) modelAnimator = GetComponentInChildren<Animator>();
        if (visualRoot == null && modelAnimator != null) visualRoot = modelAnimator.transform;

        if (modelAnimator != null)
        {
            // 確保所有敵人從一開始（包含遠處／鏡頭外）就持續播放 Fly 動畫，不會因為被剔除而掉回靜止高度
            modelAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            modelAnimator.Update(0f);
        }

        if (visualRoot != null && visualRoot != transform)
        {
            // 場地中的 BulletSpawner 父物件有旋轉 180° (X=180)，先將視覺模型在世界座標轉回正立，避免未進攻擊範圍前倒立導致高度過低
            visualRoot.rotation = Quaternion.Euler(0f, visualRoot.eulerAngles.y, 0f);

            if (Mathf.Abs(playModeVisualOffsetY) > 0.0001f)
            {
                Vector3 worldPos = visualRoot.position;
                worldPos.y += playModeVisualOffsetY;
                visualRoot.position = worldPos;
            }
        }
    }

    void Update()
    {
        if (!IsPlayerInRange())
        {
            // 沒進範圍時重置計時（如果想一進範圍就馬上打，可改成 timer = patternCooldown;）
            timer = patternCooldown;
            return;
        }

        UpdateVisualRotation();

        timer += Time.deltaTime;
        if (timer >= patternCooldown)
        {
            timer = 0f;

            // 若勾選隨機，則在發射前動態隨機指定一個 Pattern
            if (useRandomPattern)
            {
                int patternCount = System.Enum.GetValues(typeof(AttackPattern)).Length;
                currentPattern = (AttackPattern)Random.Range(0, patternCount);
            }

            TriggerCurrentPattern();
        }
    }

    private void FindPlayerTarget()
    {
        if (playerTarget == null)
        {
            // 優先找帶有 PlayerHealth 的物件，其次找 Tag 為 Player
            PlayerHealth player = FindFirstObjectByType<PlayerHealth>();
            if (player != null)
            {
                playerTarget = player.transform;
            }
            else
            {
                GameObject pObj = GameObject.FindWithTag("Player");
                if (pObj != null) playerTarget = pObj.transform;
            }
        }
    }

    private bool IsPlayerInRange()
    {
        if (playerTarget == null)
        {
            FindPlayerTarget();
            if (playerTarget == null) return alwaysFireIgnoreRange;
        }

        if (alwaysFireIgnoreRange) return true;

        Vector3 diff = playerTarget.position - transform.position;
        if (lockHorizontalOnly)
        {
            diff.y = 0f; // 跟朝向邏輯一致，只在水平面計算距離
        }

        return diff.sqrMagnitude <= detectionRange * detectionRange;
    }

    /// <summary>
    /// 計算從發射點指向玩家的方向向量
    /// </summary>
    private Vector3 GetDirectionToPlayer(Vector3 fromPosition)
    {
        if (playerTarget == null)
        {
            FindPlayerTarget();
            if (playerTarget == null) return transform.forward; // 若場景沒有玩家則朝自身前方
        }

        Vector3 dir = playerTarget.position - fromPosition;
        if (lockHorizontalOnly)
        {
            dir.y = 0f; // 忽略高度差，維持水平前進
        }

        return dir.sqrMagnitude > 0.001f ? dir.normalized : transform.forward;
    }

    private void UpdateVisualRotation()
    {
        if (!rotateVisualToPlayer || visualRoot == null || playerTarget == null) return;

        Vector3 dir = playerTarget.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude <= 0.001f) return;

        Quaternion targetRot = Quaternion.LookRotation(dir.normalized) * Quaternion.Euler(0f, visualYRotationOffset, 0f);
        visualRoot.rotation = Quaternion.Slerp(visualRoot.rotation, targetRot, Time.deltaTime * visualTurnSpeed);
    }

    public void TriggerCurrentPattern()
    {
        if (modelAnimator != null && !string.IsNullOrEmpty(attackTriggerName))
        {
            modelAnimator.SetTrigger(attackTriggerName);
        }

        if (activePatternRoutine != null)
        {
            StopCoroutine(activePatternRoutine);
        }

        switch (currentPattern)
        {
            case AttackPattern.HorizontalWall:
                FireHorizontalWall();
                break;
            case AttackPattern.FanSpread:
                FireFanSpread();
                break;
            case AttackPattern.SineWave:
                activePatternRoutine = StartCoroutine(FireSineWaveRoutine());
                break;
            case AttackPattern.ExpandingConeRing:
                activePatternRoutine = StartCoroutine(FireExpandingConeRingsRoutine());
                break;
        }
    }

    private void SpawnBullet(Vector3 position, Vector3 direction, float speed)
    {
        GameObject bulletObj;
        
        if (bulletPrefab != null)
        {
            bulletObj = Instantiate(bulletPrefab, position, Quaternion.LookRotation(direction));
        }
        else
        {
            bulletObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bulletObj.transform.position = position;
            bulletObj.transform.localScale = new Vector3(0.6f, 0.6f, 0.6f);

            Renderer rend = bulletObj.GetComponent<Renderer>();
            if (rend != null) rend.material.color = Color.magenta;

            Collider col = bulletObj.GetComponent<Collider>();
            if (col != null) col.isTrigger = true;

            Rigidbody rb = bulletObj.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = true;
        }

        BossBullet bullet = bulletObj.GetComponent<BossBullet>();
        if (bullet == null)
        {
            bullet = bulletObj.AddComponent<BossBullet>();
        }

        bullet.Initialize(direction, speed);
    }

    private Vector3 GetFireOrigin()
    {
        return transform.position + fireOriginOffset;
    }

    #region 模式 1：朝玩家發射一字排
    public void FireHorizontalWall()
    {
        Vector3 origin = GetFireOrigin();
        Vector3 forward = GetDirectionToPlayer(origin);
        // 算出垂直於朝向玩家方向的橫向切線向量 (Right)
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

        float totalWidth = (wallBulletCount - 1) * wallSpacing;
        float startOffset = -totalWidth * 0.5f;

        for (int i = 0; i < wallBulletCount; i++)
        {
            float offset = startOffset + (i * wallSpacing);
            Vector3 spawnPos = origin + (right * offset);
            SpawnBullet(spawnPos, forward, wallSpeed);
        }
    }
    #endregion

    #region 模式 2：以玩家為中心發射扇形散彈
    public void FireFanSpread()
    {
        Vector3 origin = GetFireOrigin();
        Vector3 forward = GetDirectionToPlayer(origin);

        float angleStep = (fanBulletCount > 1) ? fanTotalAngle / (fanBulletCount - 1) : 0f;
        float startAngle = -fanTotalAngle * 0.5f;

        for (int i = 0; i < fanBulletCount; i++)
        {
            float currentAngle = startAngle + (i * angleStep);
            Quaternion rot = Quaternion.AngleAxis(currentAngle, Vector3.up);
            Vector3 bulletDir = rot * forward;

            SpawnBullet(origin, bulletDir, fanSpeed);
        }
    }
    #endregion

    #region 模式 3：以玩家為中心左右擺動噴射波浪
    private IEnumerator FireSineWaveRoutine()
    {
        Vector3 origin = GetFireOrigin();
        // 記錄發射起點時玩家的方向，整波掃射以此方向為中心線進行左右搖擺
        Vector3 baseForward = GetDirectionToPlayer(origin);

        for (int i = 0; i < waveTotalBullets; i++)
        {
            float progress = (float)i / (waveTotalBullets - 1);
            float currentAngle = Mathf.Sin(progress * Mathf.PI * 2f) * waveMaxAngle;

            Quaternion rot = Quaternion.AngleAxis(currentAngle, Vector3.up);
            Vector3 bulletDir = rot * baseForward;

            SpawnBullet(origin, bulletDir, waveSpeed);

            yield return new WaitForSeconds(waveInterval);
        }

        activePatternRoutine = null;
    }
    #endregion

    #region 模式 4：一圈圈向外擴大的扁平圓錐彈幕
    private IEnumerator FireExpandingConeRingsRoutine()
    {
        Vector3 origin = GetFireOrigin();
        // 取得面向玩家的主前進方向向量
        Vector3 baseForward = GetDirectionToPlayer(origin);

        // 建立相對於 baseForward 的局部正交座標系 (Right 與 Up)
        Vector3 baseRight = Vector3.Cross(Vector3.up, baseForward).normalized;
        if (baseRight.sqrMagnitude < 0.001f) baseRight = Vector3.right;
        Vector3 baseUp = Vector3.Cross(baseForward, baseRight).normalized;

        for (int ringIndex = 0; ringIndex < ringCount; ringIndex++)
        {
            // 每一圈的角度擴大，子彈數同步增加
            float currentConeAngle = baseRingAngle + (ringIndex * angleStepPerRing);
            int currentBulletCount = baseRingBullets + (ringIndex * bulletsAddPerRing);

            // 圓周上的等距步長 (360度分佈)
            float angleStep = 360f / currentBulletCount;

            // 計算當前圓錐半徑的 tan 值
            float coneRadius = Mathf.Tan(currentConeAngle * Mathf.Deg2Rad);

            for (int i = 0; i < currentBulletCount; i++)
            {
                float circleAngle = i * angleStep * Mathf.Deg2Rad;

                // 在與前進方向垂直的切面上計算圓周向量
                float x = Mathf.Cos(circleAngle) * coneRadius;
                // 乘以 coneFlattenRatio 壓低垂直高度，形成扁平錐體
                float y = Mathf.Sin(circleAngle) * coneRadius * coneFlattenRatio;

                // 合成 3D 偏移方向並正規化
                Vector3 bulletDir = (baseForward + (baseRight * x) + (baseUp * y)).normalized;

                SpawnBullet(origin, bulletDir, coneSpeed);
            }

            // 等待下一圈發射的時間差
            yield return new WaitForSeconds(ringInterval);
        }

        activePatternRoutine = null;
    }
    #endregion

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Vector3 pos = GetFireOrigin();
        Vector3 forward = (playerTarget != null) ? GetDirectionToPlayer(pos) : transform.forward;

        Quaternion leftRot = Quaternion.AngleAxis(-fanTotalAngle * 0.5f, Vector3.up);
        Quaternion rightRot = Quaternion.AngleAxis(fanTotalAngle * 0.5f, Vector3.up);

        Gizmos.DrawRay(pos, leftRot * forward * 4f);
        Gizmos.DrawRay(pos, rightRot * forward * 4f);
        Gizmos.DrawRay(pos, forward * 4.5f);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(pos, detectionRange);
    }
}