using UnityEngine;

[RequireComponent(typeof(Collider))]
public class BarrierWall : MonoBehaviour
{
    [Header("擊破獎勵")]
    [Tooltip("破壞此面牆時，賦予玩家額外增加的跳躍力道")]
    [SerializeField] private float jumpForceBonus = 5.0f;

    [Header("瓦解特效 (可選)")]
    [SerializeField] private GameObject breakEffectPrefab;

    void Awake()
    {
        Collider col = GetComponent<Collider>();
        col.isTrigger = false;
    }

    /// <summary>
    /// 弱點擊毀時呼叫，整面牆體解除瓦解並提升玩家跳躍力道
    /// </summary>
    public void BreakBarrier()
    {
        // 1. 尋找場景中的玩家並提升其 jumpForce
        PlayerCubeMovement playerMovement = FindFirstObjectByType<PlayerCubeMovement>();
        if (playerMovement != null)
        {
            playerMovement.AddJumpForce(jumpForceBonus);
        }

        // 2. 播放特效
        if (breakEffectPrefab != null)
        {
            Instantiate(breakEffectPrefab, transform.position, transform.rotation);
        }

        // 3. 銷毀整面防護牆
        Destroy(gameObject);
    }
}