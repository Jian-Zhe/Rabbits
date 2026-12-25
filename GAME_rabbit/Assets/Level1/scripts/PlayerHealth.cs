using System.Collections;
using UnityEngine;

public class PlayerHealth : MonoBehaviour
{
    [Header("生命值設定")]
    [SerializeField] private float maxHealth = 100f;
    private float currentHealth;
    private bool isInvincible = false;
    private float hitInvincibleUntil = -999f;

    [Header("受擊回饋設定")]
    [SerializeField] private float hitFlashDuration = 0.2f;
    [SerializeField] private float hitStunDuration = 0.5f;
    [SerializeField] private float hitInvincibilityDuration = 1.0f;
    [SerializeField] private Color hitFlashColor = new Color(2.0f, 0.2f, 0.2f, 1f);

    private PlayerCubeMovement playerMovement;
    private Renderer[] cachedRenderers;
    private MaterialPropertyBlock flashPropBlock;
    private Coroutine flashRoutine;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    public bool IsInvincible => isInvincible || Time.time < hitInvincibleUntil;
    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;

    public void SetMaxAndCurrentHealth(float value)
    {
        maxHealth = Mathf.Max(1f, value);
        currentHealth = maxHealth;
    }

    void Awake()
    {
        currentHealth = maxHealth;
        playerMovement = GetComponent<PlayerCubeMovement>();
        flashPropBlock = new MaterialPropertyBlock();
    }

    /// <summary>
    /// 開啟 / 關閉無敵幀狀態
    /// </summary>
    public void SetInvincible(bool state)
    {
        isInvincible = state;
    }

    /// <summary>
    /// 受到傷害的通用接口
    /// </summary>
    public bool TakeDamage(float damage)
    {
        // 無敵幀判定：若處於無敵狀態，完全抵消傷害並判定為閃避成功
        if (IsInvincible)
        {
            Debug.Log("<color=cyan>【極限閃避成功】角色處於無敵幀中，完美抵擋攻擊！</color>");
            return false; 
        }

        currentHealth -= damage;
        Debug.Log($"<color=red>[玩家受傷] 受到 {damage} 傷害，剩餘血量: {currentHealth}</color>");

        if (damage > 0f && currentHealth > 0f)
        {
            // 1. 被打到後 1 秒內無敵
            hitInvincibleUntil = Time.time + hitInvincibilityDuration;

            // 2. 被打到後 0.5 秒不能移動
            if (playerMovement != null)
            {
                playerMovement.ApplyHitStun(hitStunDuration);
            }

            // 3. 閃紅光回饋
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(FlashRedRoutine());
        }

        if (currentHealth <= 0f)
        {
            Debug.Log("<color=red>角色陣亡！</color>");
        }

        return true;
    }

    private IEnumerator FlashRedRoutine()
    {
        if (cachedRenderers == null || cachedRenderers.Length == 0)
        {
            cachedRenderers = GetComponentsInChildren<Renderer>(true);
        }

        flashPropBlock.SetColor(BaseColorId, hitFlashColor);
        flashPropBlock.SetColor(ColorId, hitFlashColor);

        for (int i = 0; i < cachedRenderers.Length; i++)
        {
            Renderer rend = cachedRenderers[i];
            if (rend == null || rend is ParticleSystemRenderer) continue;
            rend.SetPropertyBlock(flashPropBlock);
        }

        yield return new WaitForSeconds(hitFlashDuration);

        for (int i = 0; i < cachedRenderers.Length; i++)
        {
            Renderer rend = cachedRenderers[i];
            if (rend == null || rend is ParticleSystemRenderer) continue;
            rend.SetPropertyBlock(null);
        }

        flashRoutine = null;
    }
}