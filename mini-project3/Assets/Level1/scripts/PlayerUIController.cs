using UnityEngine;
using UnityEngine.UI;

public class PlayerUIController : MonoBehaviour
{
    [Header("資料來源引用")]
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private PlayerStamina playerStamina;

    [Header("UI Slider 組件")]
    [SerializeField] private Slider healthSlider;
    [SerializeField] private Slider staminaSlider;

    [Header("表現動畫")]
    [SerializeField] private float smoothSpeed = 10f; // 條狀平滑過渡速率

    void Start()
    {
        // 若未手動指派，自動抓取場景中的組件
        if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();
        if (playerStamina == null) playerStamina = FindFirstObjectByType<PlayerStamina>();

        // 初始化 Slider 範圍
        if (healthSlider != null && playerHealth != null)
        {
            healthSlider.minValue = 0f;
            healthSlider.maxValue = 1f;
            healthSlider.value = playerHealth.CurrentHealth / 100f; // 依初始血量設置
        }

        if (staminaSlider != null && playerStamina != null)
        {
            staminaSlider.minValue = 0f;
            staminaSlider.maxValue = 1f;
            staminaSlider.value = playerStamina.StaminaPercentage;
        }
    }

    void Update()
    {
        UpdateHealthBar();
        UpdateStaminaBar();
    }

    private void UpdateHealthBar()
    {
        if (healthSlider == null || playerHealth == null) return;

        // 計算目標百分比 (假設最大血量為 100)
        float targetHealthRatio = Mathf.Clamp01(playerHealth.CurrentHealth / 100f);

        // 使用 unscaledDeltaTime，確保進入時緩時血條跳動依然維持流暢
        healthSlider.value = Mathf.Lerp(healthSlider.value, targetHealthRatio, smoothSpeed * Time.unscaledDeltaTime);
    }

    private void UpdateStaminaBar()
    {
        if (staminaSlider == null || playerStamina == null) return;

        float targetStaminaRatio = Mathf.Clamp01(playerStamina.StaminaPercentage);

        staminaSlider.value = Mathf.Lerp(staminaSlider.value, targetStaminaRatio, smoothSpeed * Time.unscaledDeltaTime);
    }
}