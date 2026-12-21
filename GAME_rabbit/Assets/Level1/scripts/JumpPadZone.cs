using UnityEngine;

[RequireComponent(typeof(Collider))]
public class JumpPadZone : MonoBehaviour
{
    [Header("彈跳設定")]
    [Tooltip("向上彈跳的力道 (建議比一般 jumpForce 高，例如 12 ~ 18)")]
    [SerializeField] private float bounceForce = 14f;

    [Tooltip("防連觸冷卻時間 (避免單次踩踏連續觸發兩次疊加)")]
    [SerializeField] private float triggerCooldown = 0.2f;

    private float lastTriggerTime = -999f;

    void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (Time.time < lastTriggerTime + triggerCooldown) return;

        PlayerCubeMovement player = other.GetComponent<PlayerCubeMovement>();
        if (player != null)
        {
            lastTriggerTime = Time.time;
            player.LaunchJumpPad(bounceForce);
        }
    }
}