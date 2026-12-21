using UnityEngine;

public class FallingHazardBlock : MonoBehaviour
{
    [SerializeField] private float damage = 10f;
    [SerializeField] private float staminaRewardOnDodge = 25f;

    private bool hasTriggered = false;

    // 改用 OnTriggerEnter 實現完全穿透偵測
    private void OnTriggerEnter(Collider other)
    {
        //if (hasTriggered) return;

        // 嘗試抓取受擊目標的 PlayerHealth
        PlayerHealth player = other.GetComponent<PlayerHealth>();
        if (player != null)
        {
            hasTriggered = true; // 避免同一個方塊穿透期間造成多段傷害
            
            bool damaged = player.TakeDamage(damage);

            // 若處於無敵狀態，成功極限閃避
            if (!damaged)
            {
                PlayerStamina stamina = player.GetComponent<PlayerStamina>();
                if (stamina != null)
                {
                    stamina.RestoreStamina(staminaRewardOnDodge);
                }
            }
        }
    }
}