using UnityEngine;

[RequireComponent(typeof(Collider))]
public class SlowFloorZone : MonoBehaviour
{
    [Header("減速設定")]
    [Tooltip("速度倍率 (0.4 代表移動速度降為原本的 40%)")]
    [Range(0.1f, 0.9f)]
    [SerializeField] private float slowMultiplier = 0.4f;

    void Awake()
    {
        // 確保這個偵測區是 Trigger
        GetComponent<Collider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        PlayerCubeMovement player = other.GetComponent<PlayerCubeMovement>();
        if (player != null)
        {
            player.SetSpeedMultiplier(slowMultiplier);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        PlayerCubeMovement player = other.GetComponent<PlayerCubeMovement>();
        if (player != null)
        {
            player.SetSpeedMultiplier(1.0f); // 離開地板，恢復 100% 速度
        }
    }
}