using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public class PlayerCubeMovement : MonoBehaviour
{
    [Header("移動速度設定")]
    [SerializeField] private float moveSpeed = 6f;
    [Tooltip("按住 Shift 跑步時的速度倍率")]
    [SerializeField] private float runSpeedMultiplier = 1.6f;
    [Tooltip("空中移動控制係數 (0 為無法轉向，1 為與地面完全相同)")]
    [SerializeField] private float airControlMultiplier = 0.4f;

    // 移動速度倍率 (預設為 1，踩到減速地板時會變成例如 0.4)
    private float speedMultiplier = 1f;

    

    [Header("衝刺設定 (Space)")]
    [SerializeField] private float dashSpeed = 16f;        // 衝刺瞬間速度
    [SerializeField] private float dashDuration = 0.2f;     // 衝刺持續時間
    [SerializeField] private float dashCooldown = 0.8f;     // 衝刺冷卻時間
    private bool isDashing = false;
    private float lastDashTime = -999f;
    private Vector3 dashDirection;

    [Header("旋轉設定")]
    [Tooltip("角色平滑轉向移動方向的速度")]
    [SerializeField] private float rotationSpeed = 15f;

    [Header("跳躍與地面檢測")]
    [SerializeField] private float jumpForce = 5f;
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private float groundCheckDepth = 0.05f;
    private float lastJumpTime = 0f;
    private const float jumpCooldown = 0.15f;

    [Header("視角參考 (留空自動抓 Main Camera)")]
    [SerializeField] private Transform cameraTransform;

    [Header("進階跳躍手感")]
    [SerializeField] private float fallMultiplier = 1.5f;        // 下落下墜重力倍率
    [SerializeField] private float lowJumpMultiplier = 2.0f;     // 輕點按鍵提早下墜倍率

    [Header("衝撞攻擊設定 (滑鼠左鍵)")]
    [SerializeField] private AttackHitbox attackHitbox;   
    [SerializeField] private float attackDashSpeed = 22f;  
    [SerializeField] private float attackDashDuration = 0.2f; 
    [SerializeField] private float hitboxDelay = 0.02f;       
    [SerializeField] private float hitboxActiveDuration = 0.35f; 
    [SerializeField] private float attackCooldown = 0.5f;     

    [Header("無敵幀設定")]
    [SerializeField] private PlayerHealth playerHealth;
    [Tooltip("衝刺開始後維持無敵的秒數 (通常略短於 dashDuration)")]
    [SerializeField] private float invincibilityDuration = 0.15f;

    [Header("【特效 1】移動音效與跑步粒子")]
    [SerializeField] private ParticleSystem runParticle;
    [SerializeField] private AudioSource movementAudioSource;

    [SerializeField] private AudioClip walkAudioClip;
    [Range(0f, 5f)] [SerializeField] private float walkVolume = 0.5f;      // 走路獨立音量

    [SerializeField] private AudioClip runAudioClip;
    [Range(0f, 5f)] [SerializeField] private float runVolume = 0.8f;       // 跑步獨立音量

    [SerializeField] private AudioClip slowWalkAudioClip;
    [Range(0f, 5f)] [SerializeField] private float slowWalkVolume = 0.7f;  // 減速區獨立音量

    [SerializeField] private float runAudioPitch = 1.35f;

    [Header("【特效 2】跳躍與衝刺單發音效")]
    [SerializeField] private ParticleSystem jumpParticle;
    [SerializeField] private AudioSource sfxAudioSource;
    
    [SerializeField] private bool playJumpSfx = false;
    [SerializeField] private bool playLandingSfx = true;
    [SerializeField] private AudioClip jumpAudioClip;
    [SerializeField] private AudioClip landAudioClip;
    [Range(0f, 5f)] [SerializeField] private float jumpVolume = 0.42f;  // 落地獨立音量

    [SerializeField] private AudioClip dashAudioClip;
    [Range(0f, 5f)] [SerializeField] private float dashVolume = 1.5f;  // 衝刺獨立音量

    [Header("【特效 3】衝刺與攻擊拖尾 (TrailRenderer)")]
    [SerializeField] private TrailRenderer dashTrailRenderer;
    [SerializeField] private Material dashTrailMaterial;
    [SerializeField] private TrailRenderer attackTrailRenderer;
    [SerializeField] private Material attackTrailMaterial;
    [SerializeField] private float actionTrailTime = 0.45f;
    [SerializeField] private float actionTrailWidth = 1.2f;
    [SerializeField] private Vector3 actionTrailOffset = new Vector3(0f, 0.5f, -0.35f);

    private bool isRunning = false;

    private bool isAttacking = false;
    private bool isAttackDashing = false;
    private float lastAttackTime = -999f;
    private Vector3 attackDirection; // 記錄本次攻擊突進方向

    private Rigidbody rb;
    private CapsuleCollider capsuleCol;
    private bool isGrounded;
    private bool wasGrounded = true;
    private bool jumpedSinceGrounded = false;
    private float airborneDuration = 0f;
    private float peakFallSpeed = 0f;

    private Vector3 initialScale;
    private float hitStunTimer = 0f;

    public bool IsStunned => hitStunTimer > 0f;

    public float DashCooldown => dashCooldown;
    public float DashCooldownRemaining => Mathf.Max(0f, (lastDashTime + dashCooldown) - Time.time);
    public float DashCooldownRatio => dashCooldown > 0.001f ? Mathf.Clamp01(DashCooldownRemaining / dashCooldown) : 0f;

    public float AttackCooldown => attackCooldown;
    public float AttackCooldownRemaining => Mathf.Max(0f, (lastAttackTime + attackCooldown) - Time.time);
    public float AttackCooldownRatio => attackCooldown > 0.001f ? Mathf.Clamp01(AttackCooldownRemaining / attackCooldown) : 0f;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        capsuleCol = GetComponent<CapsuleCollider>();

        rb.freezeRotation = true;

        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        if (sfxAudioSource != null)
        {
            sfxAudioSource.dopplerLevel = 0f;
            sfxAudioSource.pitch = 1.0f;
        }
        if (movementAudioSource != null)
        {
            movementAudioSource.dopplerLevel = 0f;
        }

        EnsureActionTrails();
    }

    private void EnsureActionTrails()
    {
        if (dashTrailRenderer == null && dashTrailMaterial != null)
        {
            dashTrailRenderer = CreateActionTrail("Player_Dash_Trail", dashTrailMaterial);
        }
        else if (dashTrailRenderer != null)
        {
            if (dashTrailMaterial != null) dashTrailRenderer.sharedMaterial = dashTrailMaterial;
            dashTrailRenderer.emitting = false;
        }

        if (attackTrailRenderer == null && attackTrailMaterial != null)
        {
            attackTrailRenderer = CreateActionTrail("Player_Attack_Trail", attackTrailMaterial);
        }
        else if (attackTrailRenderer != null)
        {
            if (attackTrailMaterial != null) attackTrailRenderer.sharedMaterial = attackTrailMaterial;
            attackTrailRenderer.emitting = false;
        }
    }

    private TrailRenderer CreateActionTrail(string childName, Material mat)
    {
        Transform existing = transform.Find(childName);
        GameObject obj = existing != null ? existing.gameObject : new GameObject(childName);
        if (existing == null)
        {
            obj.transform.SetParent(transform, false);
        }
        obj.transform.localPosition = actionTrailOffset;
        obj.transform.localRotation = Quaternion.identity;

        TrailRenderer tr = obj.GetComponent<TrailRenderer>();
        if (tr == null) tr = obj.AddComponent<TrailRenderer>();

        tr.sharedMaterial = mat;
        tr.time = actionTrailTime;
        tr.startWidth = actionTrailWidth;
        tr.endWidth = 0f;
        tr.minVertexDistance = 0.08f;
        tr.textureMode = LineTextureMode.Tile;
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tr.receiveShadows = false;
        tr.emitting = false;
        return tr;
    }

    void Awake()
    {
        initialScale = transform.localScale;
    }

    void Update()
    {
        // ESC 暫停選單已交由 UnifiedLevelUiManager 統一接管（符合 Level 2 風格）
        if (hitStunTimer > 0f)
        {
            hitStunTimer -= Time.deltaTime;
            return;
        }

        // 1. 按下空白鍵觸發往前衝刺 (冷卻判斷)
        if (Input.GetKeyDown(KeyCode.Space) && !isDashing && Time.time >= lastDashTime + dashCooldown)
        {
            StartCoroutine(PerformDash());
        }

        // 2. 著地判定
        if (Time.time > lastJumpTime + jumpCooldown)
        {
            CheckGrounded();
        }
        else
        {
            isGrounded = false;
        }

        // 落地音效判定：僅在真實跳躍或高處落下著地時播放 jump.wav（一般走路不觸發）
        if (!wasGrounded && isGrounded)
        {
            bool realJumpLand = jumpedSinceGrounded && airborneDuration > 0.12f;
            bool realDropLand = !jumpedSinceGrounded && airborneDuration > 0.32f && peakFallSpeed > 6.5f;
            if (realJumpLand || realDropLand)
            {
                PlayLandAudio();
            }
            jumpedSinceGrounded = false;
            airborneDuration = 0f;
            peakFallSpeed = 0f;
        }
        else if (!isGrounded)
        {
            airborneDuration += Time.deltaTime;
            if (rb != null && rb.linearVelocity.y < 0f)
                peakFallSpeed = Mathf.Max(peakFallSpeed, -rb.linearVelocity.y);
        }
        else
        {
            airborneDuration = 0f;
            peakFallSpeed = 0f;
            jumpedSinceGrounded = false;
        }
        wasGrounded = isGrounded;

        // 3. F 鍵起跳 (衝刺期間禁止跳躍干擾動量)
        if (isGrounded && !isDashing && Input.GetKeyDown(KeyCode.F))
        {
            lastJumpTime = Time.time;
            isGrounded = false;
            wasGrounded = false;
            jumpedSinceGrounded = true;
            airborneDuration = 0f;
            peakFallSpeed = 0f;
            
            // 清空垂直殘餘速度並施加向上衝量
            rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
            rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);

            // 觸發跳躍粒子特效 2 與跳躍音效
            PlayJumpEffects();
        }
        // 按下滑鼠左鍵觸發攻擊 (允許在衝刺中發動，但攻擊自身冷卻中不能重複按)
        if (Input.GetMouseButtonDown(0) && !isAttacking && Time.time >= lastAttackTime + attackCooldown)
        {
            // 若在衝刺中發動攻擊，立即中斷衝刺協程與衝刺狀態
            if (isDashing)
            {
                StopCoroutine(nameof(PerformDash));
                isDashing = false;
                if (dashTrailRenderer != null) dashTrailRenderer.emitting = false;
            }

            StartCoroutine(PerformTackleAttack());
        }
    }

    void FixedUpdate()
    {
        if (hitStunTimer > 0f)
        {
            UpdateMovementEffects(false, false);
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
            return;
        }

        // 1. 衝撞攻擊突進：朝角色當前朝向筆直推進，垂直速度鎖定為 0
        if (isAttackDashing)
        {
            rb.linearVelocity = new Vector3(attackDirection.x * attackDashSpeed, 0f, attackDirection.z * attackDashSpeed);
            return;
        }

        // 2. Space 水平衝刺
        if (isDashing)
        {
            rb.linearVelocity = new Vector3(dashDirection.x * dashSpeed, 0f, dashDirection.z * dashSpeed);
            return;
        }

        // 讀取 WASD
        float forwardInput = 0f;
        if (Input.GetKey(KeyCode.W)) forwardInput += 1f;
        if (Input.GetKey(KeyCode.S)) forwardInput -= 1f;

        float strafeInput = 0f;
        if (Input.GetKey(KeyCode.D)) strafeInput += 1f;
        if (Input.GetKey(KeyCode.A)) strafeInput -= 1f;

        // 計算相對於攝影機的移動方向
        Vector3 camForward = cameraTransform != null ? cameraTransform.forward : transform.forward;
        Vector3 camRight = cameraTransform != null ? cameraTransform.right : transform.right;
        camForward.y = 0f;
        camRight.y = 0f;
        camForward.Normalize();
        camRight.Normalize();

        Vector3 moveDirection = (camForward * forwardInput + camRight * strafeInput).normalized;

        if (isGrounded)
        {
            bool isMoving = moveDirection.sqrMagnitude > 0.001f;
            bool wantsToRun = isMoving && Input.GetKey(KeyCode.LeftShift);

            float activeRunMultiplier = wantsToRun ? runSpeedMultiplier : 1f;
            float currentSpeed = moveSpeed * speedMultiplier * activeRunMultiplier;
            rb.linearVelocity = new Vector3(moveDirection.x * currentSpeed, rb.linearVelocity.y, moveDirection.z * currentSpeed);

            // 同步更新：移動音效 (走路/跑步皆有) + 跑步粒子特效 (僅跑步有)
            UpdateMovementEffects(isMoving, wantsToRun);

            // 有輸入時旋轉角色朝向移動方向
            if (isMoving)
            {
                CameraController camControl = cameraTransform != null ? cameraTransform.GetComponent<CameraController>() : null;
                bool shouldRotate = (camControl == null) || (camControl.CurrentMode == CameraMode.ThirdPerson);

                if (shouldRotate)
                {
                    Quaternion targetRotation = Quaternion.LookRotation(moveDirection);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.fixedDeltaTime);
                }
            }
        }
        else
        {
            // 一旦離地（跳躍或掉落），立刻關閉跑步粒子與音效
            UpdateMovementEffects(false, false);

            // 空中微調：同步套用 speedMultiplier
            if (moveDirection.sqrMagnitude > 0.001f)
            {
                Vector3 currentHorizVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
                Vector3 targetHorizVelocity = moveDirection * (moveSpeed * speedMultiplier);
                Vector3 blendedHorizVelocity = Vector3.Lerp(currentHorizVelocity, targetHorizVelocity, airControlMultiplier * 10f * Time.fixedDeltaTime);

                rb.linearVelocity = new Vector3(blendedHorizVelocity.x, rb.linearVelocity.y, blendedHorizVelocity.z);

                Quaternion targetRotation = Quaternion.LookRotation(moveDirection);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, (rotationSpeed * 0.5f) * Time.fixedDeltaTime);
            }
        }

        // 進階重力微調
        if (!isGrounded)
        {
            // 1. 頂點開始下落時，施加額外下墜力道，避免浮空感過重
            if (rb.linearVelocity.y < 0)
            {
                rb.linearVelocity += Vector3.up * Physics.gravity.y * (fallMultiplier - 1) * Time.fixedDeltaTime;
            }
            // 2. 角色還在上升，但玩家已經放開 F 鍵（輕按小跳）
            else if (rb.linearVelocity.y > 0 && !Input.GetKey(KeyCode.F))
            {
                rb.linearVelocity += Vector3.up * Physics.gravity.y * (lowJumpMultiplier - 1) * Time.fixedDeltaTime;
            }
        }
    }

    private IEnumerator PerformTackleAttack()
    {
        UpdateMovementEffects(false, false);
        isAttacking = true;
        isAttackDashing = true;
        lastAttackTime = Time.time;

        if (attackTrailRenderer != null)
        {
            attackTrailRenderer.Clear();
            attackTrailRenderer.emitting = true;
        }

        // 1. 關閉重力，確保突進途中高度完全不掉落
        rb.useGravity = false;

        // 2. 採用角色當前面朝方向作為攻擊方向 (水平向量，避免任何垂直形變或下墜)
        attackDirection = transform.forward;
        attackDirection.y = 0f;
        attackDirection.Normalize();

        // 3. 確保攻擊起點垂直速度清零
        rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);

        // 4. 啟動攻擊判定框計時
        StartCoroutine(HandleHitboxLifecycle());

        // 5. 等待衝撞位移時間結束
        yield return new WaitForSeconds(attackDashDuration);

        // 6. 結束突進位移，恢復重力
        isAttackDashing = false;
        rb.useGravity = true;
        if (attackTrailRenderer != null)
        {
            attackTrailRenderer.emitting = false;
        }

        // 7. 等待攻擊後搖硬直結束
        float maxActionTime = Mathf.Max(attackDashDuration, hitboxDelay + hitboxActiveDuration);
        yield return new WaitForSeconds(Mathf.Max(0f, maxActionTime - attackDashDuration));

        isAttacking = false;
    }

    private IEnumerator HandleHitboxLifecycle()
    {
        // 1. 前搖等待 (若設為 0 則瞬間開啟)
        if (hitboxDelay > 0f)
        {
            yield return new WaitForSeconds(hitboxDelay);
        }

        // 2. 開啟傷害判定框
        if (attackHitbox != null)
        {
            attackHitbox.EnableHitbox();
        }

        // 3. 維持判定框有效時間
        yield return new WaitForSeconds(hitboxActiveDuration);

        // 4. 關閉傷害判定框
        if (attackHitbox != null)
        {
            attackHitbox.DisableHitbox();
        }
    }

    private IEnumerator PerformDash()
    {
        UpdateMovementEffects(false, false);
        isDashing = true;
        lastDashTime = Time.time;

        if (dashTrailRenderer != null)
        {
            dashTrailRenderer.Clear();
            dashTrailRenderer.emitting = true;
        }

        // 播放衝刺音效
        if (sfxAudioSource != null && dashAudioClip != null)
        {
            sfxAudioSource.PlayOneShot(dashAudioClip, dashVolume);
        }

        // 1. 啟用衝刺無敵幀
        if (playerHealth != null)
        {
            playerHealth.SetInvincible(true);
        }

        // 獨立計時關閉無敵幀的本地函式或協程
        StartCoroutine(DisableInvincibilityAfterDelay(invincibilityDuration));

        // 關閉重力，確保衝刺期間高度完全不掉落
        rb.useGravity = false;

        // 起衝瞬間立即將殘餘的 Y 軸下墜速度歸零
        rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);

        // 計算水平方向 (強制將 Y 軸壓平為 0)
        float forwardInput = 0f;
        if (Input.GetKey(KeyCode.W)) forwardInput += 1f;
        if (Input.GetKey(KeyCode.S)) forwardInput -= 1f;
        float strafeInput = 0f;
        if (Input.GetKey(KeyCode.D)) strafeInput += 1f;
        if (Input.GetKey(KeyCode.A)) strafeInput -= 1f;

        Vector3 camForward = cameraTransform != null ? cameraTransform.forward : transform.forward;
        Vector3 camRight = cameraTransform != null ? cameraTransform.right : transform.right;
        camForward.y = 0f;
        camRight.y = 0f;
        camForward.Normalize();
        camRight.Normalize();

        Vector3 inputDir = (camForward * forwardInput + camRight * strafeInput).normalized;
        dashDirection = (inputDir.sqrMagnitude > 0.001f) ? inputDir : transform.forward;
        dashDirection.y = 0f; // 確保方向向量無任何垂直分量
        dashDirection.Normalize();

        // 瞬間轉向衝刺方向
        transform.rotation = Quaternion.LookRotation(dashDirection);

        yield return new WaitForSeconds(dashDuration);

        // 衝刺結束：恢復重力
        rb.useGravity = true;

        // 衝刺結束強制確保無敵關閉
        if (playerHealth != null)
        {
            playerHealth.SetInvincible(false);
        }

        isDashing = false;
        if (dashTrailRenderer != null)
        {
            dashTrailRenderer.emitting = false;
        }
    }

    private IEnumerator DisableInvincibilityAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (playerHealth != null)
        {
            playerHealth.SetInvincible(false);
        }
    }

    private Vector3 GetGroundCheckPoint()
    {
        float bottomCenterOffsetY = capsuleCol.center.y - (capsuleCol.height * 0.5f - capsuleCol.radius);
        return transform.position + new Vector3(capsuleCol.center.x, bottomCenterOffsetY - groundCheckDepth, capsuleCol.center.z);
    }

    private void CheckGrounded()
    {
        Vector3 checkPoint = GetGroundCheckPoint();
        float checkRadius = capsuleCol.radius * 0.85f;
        isGrounded = Physics.CheckSphere(checkPoint, checkRadius, groundLayer, QueryTriggerInteraction.Ignore);
    }

    private void OnDrawGizmosSelected()
    {
        if (capsuleCol != null)
        {
            Gizmos.color = isGrounded ? Color.green : Color.red;
            Vector3 checkPoint = GetGroundCheckPoint();
            float checkRadius = capsuleCol.radius * 0.85f;
            Gizmos.DrawWireSphere(checkPoint, checkRadius);
        }
    }

    /// <summary>
    /// 增加玩家的跳躍力道
    /// </summary>
    public void AddJumpForce(float amount)
    {
        jumpForce += amount;
        Debug.Log($"<color=cyan>[能力提升] 破壞防護牆！當前 Jump Force 提升為: {jumpForce}</color>");
    }

    /// <summary>
    /// 直接設定為特定跳躍力道
    /// </summary>
    public void SetJumpForce(float newForce)
    {
        jumpForce = newForce;
        Debug.Log($"<color=cyan>[能力改變] 當前 Jump Force 設定為: {jumpForce}</color>");
    }

    /// <summary>
    /// 設定移動速度倍率 (例如 0.5f 代表減速 50%，1.0f 代表恢復正常)
    /// </summary>
    public void SetSpeedMultiplier(float multiplier)
    {
        speedMultiplier = Mathf.Clamp(multiplier, 0.1f, 3.0f);
    }

    /// <summary>
    /// 控制走路/跑步/減速地形音效，以及跑步專屬的粒子特效 1
    /// </summary>
    private void UpdateMovementEffects(bool isMoving, bool shouldRun)
    {
        // 1. 跑步粒子特效 1：只有「按住 Shift 跑步」時才播放
        if (shouldRun && !isRunning)
        {
            isRunning = true;
            if (runParticle != null && !runParticle.isPlaying)
            {
                runParticle.Play();
            }
        }
        else if (!shouldRun && isRunning)
        {
            isRunning = false;
            if (runParticle != null && runParticle.isPlaying)
            {
                runParticle.Stop();
            }
        }

        // 2. 地面移動音效：依序判斷「是否減速中」->「是否跑步中」->「普通走路」
        if (movementAudioSource == null) return;

        if (isMoving)
        {
            bool isSlowed = speedMultiplier < 0.99f;
            AudioClip targetClip;
            float targetPitch = 1.0f;
            float targetVolume = walkVolume; // 預設使用走路音量

            if (isSlowed && slowWalkAudioClip != null)
            {
                targetClip = slowWalkAudioClip;
                targetPitch = shouldRun ? 1.15f : 1.0f;
                targetVolume = slowWalkVolume; // 套用減速地板獨立音量
            }
            else if (shouldRun)
            {
                // 正常地面跑步
                targetClip = (runAudioClip != null) ? runAudioClip : walkAudioClip;
                targetPitch = (runAudioClip == null) ? runAudioPitch : 1.0f;
                targetVolume = runVolume;      // 套用跑步獨立音量
            }
            else
            {
                // 正常地面走路
                targetClip = walkAudioClip;
                targetPitch = 1.0f;
                targetVolume = walkVolume;     // 套用走路獨立音量
            }

            // 只要音軌不同（例如一踩進減速區或一離開減速區），立刻無縫換片並播放
            if (targetClip != null && movementAudioSource.clip != targetClip)
            {
                movementAudioSource.clip = targetClip;
                movementAudioSource.Play();
            }

            movementAudioSource.pitch = targetPitch;
            movementAudioSource.volume = targetVolume; // 即時套用對應狀態的獨立音量

            if (movementAudioSource.clip != null && !movementAudioSource.isPlaying)
            {
                movementAudioSource.Play();
            }
        }
        else
        {
            if (movementAudioSource.isPlaying)
            {
                movementAudioSource.Stop();
            }
        }
    }

    /// <summary>
    /// 播放跳躍瞬間的粒子特效 2 與單發音效
    /// </summary>
    private void PlayJumpEffects()
    {
        if (jumpParticle != null)
        {
            // 若連續跳躍時前一次粒子還沒播完，先清空再重新爆發
            jumpParticle.Clear();
            jumpParticle.Play();
        }

        if (playJumpSfx && sfxAudioSource != null && jumpAudioClip != null)
        {
            sfxAudioSource.pitch = 1.0f;
            sfxAudioSource.bypassReverbZones = true;
            sfxAudioSource.reverbZoneMix = 0f;
            sfxAudioSource.PlayOneShot(jumpAudioClip, jumpVolume);
        }
    }

    private void PlayLandAudio()
    {
        AudioClip clip = landAudioClip != null ? landAudioClip : jumpAudioClip;
        if (playLandingSfx && sfxAudioSource != null && clip != null)
        {
            sfxAudioSource.bypassReverbZones = true;
            sfxAudioSource.reverbZoneMix = 0f;
            sfxAudioSource.PlayOneShot(clip, jumpVolume);
        }
    }

    /// <summary>
    /// 外部彈跳板觸發：清空垂直慣性並施加指定向上力道
    /// </summary>
    public void LaunchJumpPad(float bounceForce)
    {
        lastJumpTime = Time.time;
        isGrounded = false;
        wasGrounded = false;
        jumpedSinceGrounded = true;
        airborneDuration = 0f;
        peakFallSpeed = 0f;

        // 若正在衝刺或突進，先關閉重力鎖定以確保能正常向上飛起
        rb.useGravity = true;

        // 清空原本 Y 軸的下墜/上升殘餘速度，確保每次彈跳高度完全一致
        rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        rb.AddForce(Vector3.up * bounceForce, ForceMode.Impulse);
        // 觸發跳躍粒子特效 2 與跳躍音效
        PlayJumpEffects();
    }

    public void ApplyHitStun(float duration)
    {
        if (duration <= 0f) return;
        hitStunTimer = Mathf.Max(hitStunTimer, duration);
        UpdateMovementEffects(false, false);
    }
}