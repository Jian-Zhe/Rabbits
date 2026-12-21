using System.Collections;
using UnityEngine;

public class PlayerHealth : MonoBehaviour
{
    [Header("生命值設定")]
    [SerializeField] private float maxHealth = 100f;
    private float currentHealth;
    private bool isInvincible = false;

    public bool IsInvincible => isInvincible;
    public float CurrentHealth => currentHealth;

    void Awake()
    {
        currentHealth = maxHealth;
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
        if (isInvincible)
        {
            Debug.Log("<color=cyan>【極限閃避成功】角色處於無敵幀中，完美抵擋攻擊！</color>");
            return false; 
        }

        currentHealth -= damage;
        Debug.Log($"<color=red>[玩家受傷] 受到 {damage} 傷害，剩餘血量: {currentHealth}</color>");

        if (currentHealth <= 0f)
        {
            Debug.LogError("角色陣亡！");
        }

        return true;
    }
}