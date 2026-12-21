using UnityEngine;

public class PlayerStamina : MonoBehaviour
{
    [Header("精力數值設定")]
    [SerializeField] private float maxStamina = 100f;
    [SerializeField] private float staminaRegenRate = 15f; // 每秒自動回復精力量
    [SerializeField] private float slowMoDrainRate = 35f;  // 開啟時緩時每秒消耗精力量
    [SerializeField] private float regenDelayAfterUse = 0.5f; // 停止消耗後，延遲幾秒才開始回復

    private float currentStamina;
    private float lastUseTime = -999f;

    public float CurrentStamina => currentStamina;
    public float MaxStamina => maxStamina;
    public float StaminaPercentage => currentStamina / maxStamina;

    void Awake()
    {
        currentStamina = maxStamina;
    }

    void Update()
    {
        // 只有非消耗狀態且過了冷卻延遲，才使用 unscaledDeltaTime 自動回復精力
        if (Time.unscaledTime >= lastUseTime + regenDelayAfterUse)
        {
            if (currentStamina < maxStamina)
            {
                currentStamina = Mathf.Min(maxStamina, currentStamina + staminaRegenRate * Time.unscaledDeltaTime);
            }
        }
    }

    /// <summary>
    /// 嘗試在時緩期間持續扣除精力。回傳 true 代表精力充足可繼續維持，false 代表精力耗盡需中斷時緩。
    /// </summary>
    public bool TryConsumeStaminaForSlowMo()
    {
        if (currentStamina <= 0f)
        {
            return false;
        }

        // 使用 unscaledDeltaTime 確保時緩期間扣除速度不受 timeScale 減速影響
        currentStamina -= slowMoDrainRate * Time.unscaledDeltaTime;
        lastUseTime = Time.unscaledTime;

        if (currentStamina < 0f)
        {
            currentStamina = 0f;
            return false;
        }

        return true;
    }

    /// <summary>
    /// 成功極限閃避時獎勵精力或能量
    /// </summary>
    public void RestoreStamina(float amount)
    {
        currentStamina = Mathf.Min(maxStamina, currentStamina + amount);
    }
}