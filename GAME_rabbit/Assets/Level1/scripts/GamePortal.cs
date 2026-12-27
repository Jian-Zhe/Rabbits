using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Collider))]
public class GamePortal : MonoBehaviour
{
    public enum PortalMode
    {
        SameLevel,  // 傳送到同一個 Scene 的其他位置
        LoadScene   // 傳送到另一個 Scene (Level)
    }

    [Header("傳送門模式")]
    [SerializeField] private PortalMode portalMode = PortalMode.SameLevel;

    [Header("【模式 1】同關卡傳送設定")]
    [Tooltip("傳送目的地 Transform（建議放另一個傳送門的 ArrivalPoint 或空物件）")]
    [SerializeField] private Transform destination;
    [Tooltip("是否讓角色朝向目的地的正面方向")]
    [SerializeField] private bool matchDestinationRotation = false;

    [Header("【模式 2】跨關卡傳送設定")]
    [Tooltip("目標場景名稱（需先加入 Build Profiles / Build Settings）")]
    [SerializeField] private string targetSceneName;

    [Header("粒子特效設定 (符合 4.A.3 要求)")]
    [Tooltip("傳送門本身持續發射的粒子系統")]
    [SerializeField] private ParticleSystem portalIdleParticle;
    [Tooltip("角色傳送完成後，在角色周圍發射的粒子特效 Prefab")]
    [SerializeField] private ParticleSystem arrivalBurstPrefab;
    [Tooltip("到達粒子的高度偏移（讓特效圍繞在角色身體周圍）")]
    [SerializeField] private Vector3 arrivalEffectOffset = new Vector3(0f, 0.8f, 0f);

    [Header("防誤觸與音效 (選填)")]
    [Tooltip("需要站在傳送門上幾秒才傳送（0 = 一踩到就立即傳送）")]
    [SerializeField] private float standDuration = 0f;
    [SerializeField] private float teleportCooldown = 0.5f;
    [SerializeField] private AudioClip teleportSfx;

    private static float nextGlobalTeleportTime = 0f;
    private Collider suppressedPlayerCollider = null;
    private float currentStandTimer = 0f;
    private bool hasTriggeredWhileStanding = false;

    // 確保關閉 Domain Reload 時，每次按 Play 都會重置 static 冷卻時間
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        nextGlobalTeleportTime = 0f;
    }

    private void Awake()
    {
        Collider col = GetComponent<Collider>();
        col.isTrigger = true;
    }

    private void OnEnable()
    {
        suppressedPlayerCollider = null;
        currentStandTimer = 0f;
        hasTriggeredWhileStanding = false;
    }

    private void Start()
    {
        if (portalIdleParticle != null && !portalIdleParticle.isPlaying)
        {
            portalIdleParticle.Play();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsValidPlayer(other, out Transform playerRoot, out PlayerCubeMovement l1Player, out MiniProject.Player.PlayerController l2Player)) return;

        currentStandTimer = 0f;
        hasTriggeredWhileStanding = false;

        if (standDuration <= 0f)
        {
            TryTeleport(other, playerRoot, l1Player, l2Player);
        }
    }

    private void OnTriggerStay(Collider other)
    {
        if (hasTriggeredWhileStanding) return;
        if (!IsValidPlayer(other, out Transform playerRoot, out PlayerCubeMovement l1Player, out MiniProject.Player.PlayerController l2Player)) return;

        if (standDuration <= 0f)
        {
            TryTeleport(other, playerRoot, l1Player, l2Player);
            return;
        }

        currentStandTimer += Time.deltaTime;
        if (currentStandTimer >= standDuration)
        {
            TryTeleport(other, playerRoot, l1Player, l2Player);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other == suppressedPlayerCollider)
        {
            suppressedPlayerCollider = null;
        }

        if (!other.isTrigger &&
            (other.GetComponentInParent<PlayerCubeMovement>() != null ||
             other.GetComponentInParent<MiniProject.Player.PlayerController>() != null))
        {
            currentStandTimer = 0f;
            hasTriggeredWhileStanding = false;
        }
    }

    private bool IsValidPlayer(
        Collider other,
        out Transform playerRoot,
        out PlayerCubeMovement l1Player,
        out MiniProject.Player.PlayerController l2Player)
    {
        playerRoot = null;
        l1Player = null;
        l2Player = null;

        // 忽略像 AttackHitbox 這類的 Trigger，只認玩家本體 Collider
        if (other.isTrigger) return false;

        l1Player = other.GetComponentInParent<PlayerCubeMovement>();
        if (l1Player != null)
        {
            playerRoot = l1Player.transform;
        }
        else
        {
            l2Player = other.GetComponentInParent<MiniProject.Player.PlayerController>();
            if (l2Player != null)
                playerRoot = l2Player.transform;
        }

        if (playerRoot == null) return false;
        if (other == suppressedPlayerCollider) return false;
        if (Time.time < nextGlobalTeleportTime) return false;
        return true;
    }

    private void TryTeleport(
        Collider playerCollider,
        Transform playerRoot,
        PlayerCubeMovement l1Player,
        MiniProject.Player.PlayerController l2Player)
    {
        if (portalMode == PortalMode.SameLevel)
        {
            if (destination == null)
            {
                Debug.LogWarning($"[GamePortal] {name} 未設定 Destination！");
                return;
            }

            hasTriggeredWhileStanding = true;
            nextGlobalTeleportTime = Time.time + teleportCooldown;

            GamePortal targetPortal = destination.GetComponentInParent<GamePortal>();
            if (targetPortal != null && targetPortal != this)
            {
                targetPortal.SuppressUntilExit(playerCollider);
            }

            if (l1Player != null)
                TeleportPlayerInScene(l1Player);
            else if (l2Player != null)
                l2Player.Teleport(destination.position, matchDestinationRotation ? Quaternion.Euler(0f, destination.eulerAngles.y, 0f) : l2Player.transform.rotation);
        }
        else if (portalMode == PortalMode.LoadScene)
        {
            if (string.IsNullOrEmpty(targetSceneName))
            {
                Debug.LogWarning($"[GamePortal] {name} 未設定 Target Scene Name！");
                return;
            }

            hasTriggeredWhileStanding = true;
            nextGlobalTeleportTime = Time.time + teleportCooldown;

            if (teleportSfx != null)
            {
                AudioSource.PlayClipAtPoint(teleportSfx, playerRoot.position);
            }

            if (targetSceneName == "BrokenPortalScene" || targetSceneName == "SampleScene")
            {
                MiniProject.GameFlow.GameFlowManager.SkipMainMenuOnNextSceneLoad();
            }
            else if (targetSceneName == "AltarSanctuary")
            {
                MiniProject.GameFlow.GameProgressState.NextAltarVisitStage = MiniProject.GameFlow.AltarVisitStage.Act1_TailOnly;
                MiniProject.GameFlow.GameProgressState.HasExplicitAltarVisitStage = true;
            }

            SceneManager.LoadScene(targetSceneName);
        }
    }

    private void TeleportPlayerInScene(PlayerCubeMovement player)
    {
        Vector3 targetPos = destination.position;
        Debug.Log($"[GamePortal] {name} 傳送玩家到 {destination.name} ({targetPos})");

        Rigidbody rb = player.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position = targetPos;
        }

        player.transform.position = targetPos;

        if (matchDestinationRotation)
        {
            player.transform.rotation = Quaternion.Euler(0f, destination.eulerAngles.y, 0f);
        }

        Physics.SyncTransforms();

        if (arrivalBurstPrefab != null)
        {
            ParticleSystem burst = Instantiate(
                arrivalBurstPrefab,
                targetPos + arrivalEffectOffset,
                Quaternion.identity,
                player.transform
            );
            burst.Play();
            Destroy(burst.gameObject, 3f);
        }

        if (teleportSfx != null)
        {
            AudioSource.PlayClipAtPoint(teleportSfx, targetPos);
        }
    }

    public void SuppressUntilExit(Collider playerCollider)
    {
        suppressedPlayerCollider = playerCollider;
    }
    public bool IsLoadSceneMode => portalMode == PortalMode.LoadScene;
    public string TargetSceneName => targetSceneName;

    public void ConfigureLoadScene(string sceneName)
    {
        portalMode = PortalMode.LoadScene;
        targetSceneName = sceneName;
    }
}