using System.Collections.Generic;
using UnityEngine;
using MiniProject.Player;

namespace MiniProject.Portals
{
    /// <summary>
    /// 隱密平台傳送模組（Stealth Platform Teleporter）：
    /// 直接掛在 Level 2-1 任意平台上（或建立空物件放到平台上方），將目標平台拖進 Destination Platform 即可運作！
    ///
    /// 特色功能：
    /// 1. 零特效、零音效、同幀無縫傳送（保留玩家在平台上的相對站位與垂直速度），難以察覺自己已被傳送。
    /// 2. 內建「平台專屬濃霧控制」：可自由調整濃霧密度（Density / Linear 起訖距離）與影響半徑（Inner/Outer Radius），
    ///    玩家靠近傳送平台時霧氣會自動變濃，傳送抵達目標平台後亦會維持短暫濃霧，完美隱藏傳送痕跡！
    /// 3. 內建防回彈保護（抵達後需先離開目的地平台才會重新觸發）與全域冷卻機制。
    /// 4. Scene 視窗內建彩色 Gizmos（來源→目標連線、觸發盒、濃霧內外半徑球體），手動配置超直覺。
    /// </summary>
    public class StealthPlatformTeleporter : MonoBehaviour, LevelFogController.IFogModifier
    {
        public enum StealthTriggerMode
        {
            [Tooltip("踏上平台立即無縫傳送")]
            OnEnterPlatform,

            [Tooltip("在濃霧平台停留指定秒數後才無聲傳送")]
            OnStayDelay
        }

        [Header("1. 傳送目的地設定")]
        [Tooltip("把要傳送過去的目標平台（或空定位點）拖到這裡")]
        [SerializeField] private Transform destinationPlatform;

        [Tooltip("若目標是另一塊相同大小的平台，勾選後會保留玩家在平台上的相對位移，讓傳送幾乎完全無感")]
        [SerializeField] private bool preserveRelativeOffset = true;

        [Tooltip("若未勾選 preserveRelativeOffset，則直接傳送到目標平台中心上方此偏移高度")]
        [SerializeField] private Vector3 directArrivalOffset = new Vector3(0f, 0.7f, 0f);

        [Tooltip("是否同步套用來源與目標平台的水平旋轉差 (Yaw)")]
        [SerializeField] private bool matchDestinationYaw = false;

        [Tooltip("額外水平旋轉角度（例如設 90 或 180 可默默轉向玩家方向，增加迷宮錯亂感）")]
        [SerializeField] private float extraYawOffset = 0f;

        [Tooltip("傳送時是否保留跳躍／落下速度")]
        [SerializeField] private bool preserveVerticalVelocity = true;

        [Header("2. 觸發區域與防回彈設定")]
        [SerializeField] private StealthTriggerMode triggerMode = StealthTriggerMode.OnEnterPlatform;

        [Tooltip("OnStayDelay 模式下，停留在平台上幾秒後觸發傳送")]
        [Min(0f)]
        [SerializeField] private float stayDelaySeconds = 0.35f;

        [Tooltip("來源平台的 Collider（留空會自動抓取自身或子物件上的 Collider）")]
        [SerializeField] private Collider sourcePlatformCollider;

        [Tooltip("平台頂面往上偵測高度（公尺）")]
        [Min(0.5f)]
        [SerializeField] private float triggerHeightAbovePlatform = 2.2f;

        [Tooltip("水平向內縮減距離（公尺），越大代表玩家需要走到越靠近平台中央才觸發")]
        [Min(0f)]
        [SerializeField] private float horizontalInset = 0.25f;

        [Tooltip("傳送冷卻秒數（防止重複觸發或雙向平台來回彈跳）")]
        [Min(0.1f)]
        [SerializeField] private float teleportCooldown = 0.6f;

        [Header("3. 傳送平台濃霧控制（加大霧氣讓玩家難以察覺傳送）")]
        [Tooltip("勾選後，玩家靠近此傳送平台時霧氣會自動加濃")]
        [SerializeField] private bool boostFogOnThisPlatform = true;

        [Tooltip("開始加濃霧氣的外圈半徑（公尺）")]
        [Min(1f)]
        [SerializeField] private float fogOuterRadius = 9.5f;

        [Tooltip("達到最濃霧氣的內圈半徑（公尺，涵蓋整座平台）")]
        [Min(0.5f)]
        [SerializeField] private float fogInnerRadius = 3.2f;

        [Tooltip("Exponential / ExponentialSquared 模式下的最高濃霧密度（建議 0.22 ~ 0.34）")]
        [Range(0.02f, 0.6f)]
        [SerializeField] private float peakFogDensity = 0.27f;

        [Tooltip("Linear 模式下的濃霧起始距離（公尺）")]
        [Min(0f)]
        [SerializeField] private float peakFogStartDistance = 0.6f;

        [Tooltip("Linear 模式下的濃霧最遠可視距離（公尺）")]
        [Min(1f)]
        [SerializeField] private float peakFogEndDistance = 5.2f;

        [Tooltip("傳送抵達目標平台時，是否在目標平台附近也套用相同濃霧範圍，避免一落地霧氣突變露餡")]
        [SerializeField] private bool alsoBoostFogAtDestination = true;

        [Tooltip("傳送後強制維持濃霧的緩衝秒數（秒）")]
        [Range(0f, 5f)]
        [SerializeField] private float postTeleportFogHoldSeconds = 1.2f;

        [Tooltip("是否同時微調此處霧氣顏色（預設稍微更亮更純白，營造濃郁白霧感）")]
        [SerializeField] private bool overrideFogColor = true;
        [SerializeField] private Color platformFogColor = new Color(0.93f, 0.96f, 1.0f, 1f);

        [Tooltip("霧氣優先權（預設 15，高於一般區域）")]
        [SerializeField] private int fogPriority = 15;

        [Header("4. 除錯選項")]
        [SerializeField] private bool debugLog = true;

        private static readonly Dictionary<PlayerController, float> GlobalCooldowns = new Dictionary<PlayerController, float>();

        private readonly HashSet<PlayerController> incomingPlayers = new HashSet<PlayerController>();
        private PlayerController cachedPlayer;
        private Collider resolvedCollider;
        private StealthPlatformTeleporter destinationTeleporter;
        private float stayTimer = 0f;

        public Transform DestinationPlatform
        {
            get => destinationPlatform;
            set
            {
                destinationPlatform = value;
                destinationTeleporter = value != null ? value.GetComponent<StealthPlatformTeleporter>() : null;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            GlobalCooldowns.Clear();
        }

        private void OnEnable()
        {
            ResolveReferences();
            LevelFogController.RegisterModifier(this);
        }

        private void OnDisable()
        {
            LevelFogController.UnregisterModifier(this);
        }

        private void Start()
        {
            ResolveReferences();
            cachedPlayer = FindAnyObjectByType<PlayerController>();

            if (destinationPlatform == null)
            {
                Debug.LogWarning(
                    $"[StealthPlatformTeleporter] 平台 '{name}' 尚未設定 Destination Platform（目前為 None），因此踩上去不會傳送！" +
                    "請在非 Play 模式下，把目標平台拖入 Inspector 的 Destination Platform 欄位。",
                    this);
            }
        }

        private void LateUpdate()
        {
            if (Time.timeScale <= 0f) return;
            if (destinationPlatform == null) return;

            if (resolvedCollider == null) ResolveReferences();
            if (resolvedCollider == null || !resolvedCollider.enabled || !resolvedCollider.gameObject.activeInHierarchy)
                return;

            if (cachedPlayer == null)
            {
                cachedPlayer = FindAnyObjectByType<PlayerController>();
                if (cachedPlayer == null) return;
            }
            if (cachedPlayer.InputLocked) return;

            bool inside = IsPlayerOnPlatform(cachedPlayer);
            if (!inside)
            {
                incomingPlayers.Remove(cachedPlayer);
                stayTimer = 0f;
                return;
            }

            // 剛被傳送到這塊平台時，先等到玩家走出去才重新啟用
            if (incomingPlayers.Contains(cachedPlayer))
            {
                return;
            }

            if (triggerMode == StealthTriggerMode.OnStayDelay)
            {
                stayTimer += Time.deltaTime;
                if (stayTimer < stayDelaySeconds) return;
            }

            TryStealthTeleport(cachedPlayer);
        }

        public void RegisterIncomingPlayer(PlayerController player)
        {
            if (player != null)
                incomingPlayers.Add(player);
        }

        public bool EvaluateFog(
            Vector3 playerPos,
            out float weight,
            out float density,
            out float startDist,
            out float endDist,
            out bool ovColor,
            out Color color,
            out int priority)
        {
            density = peakFogDensity;
            startDist = peakFogStartDistance;
            endDist = peakFogEndDistance;
            ovColor = overrideFogColor;
            color = platformFogColor;
            priority = fogPriority;

            if (!boostFogOnThisPlatform)
            {
                weight = 0f;
                return false;
            }

            Vector3 srcCenter = resolvedCollider != null ? resolvedCollider.bounds.center : transform.position;
            float bestDist = Vector3.Distance(srcCenter, playerPos);

            if (alsoBoostFogAtDestination && destinationPlatform != null)
            {
                Collider destCol = FindBestCollider(destinationPlatform);
                Vector3 destCenter = destCol != null ? destCol.bounds.center : destinationPlatform.position;
                float destDist = Vector3.Distance(destCenter, playerPos);
                if (destDist < bestDist) bestDist = destDist;
            }

            float safeOuter = Mathf.Max(fogInnerRadius + 0.5f, fogOuterRadius);
            if (bestDist >= safeOuter)
            {
                weight = 0f;
                return false;
            }

            if (bestDist <= fogInnerRadius)
            {
                weight = 1f;
                return true;
            }

            float t = 1f - Mathf.InverseLerp(fogInnerRadius, safeOuter, bestDist);
            weight = Mathf.SmoothStep(0f, 1f, t);
            return true;
        }

        private void TryStealthTeleport(PlayerController player)
        {
            if (GlobalCooldowns.TryGetValue(player, out float lastTime) && Time.time - lastTime < teleportCooldown)
                return;

            Collider destCol = FindBestCollider(destinationPlatform);
            Vector3 srcTopCenter = GetPlatformTopCenter(transform, resolvedCollider);
            Vector3 destTopCenter = GetPlatformTopCenter(destinationPlatform, destCol);

            float yawDelta = extraYawOffset;
            if (matchDestinationYaw)
            {
                yawDelta += Mathf.DeltaAngle(transform.eulerAngles.y, destinationPlatform.eulerAngles.y);
            }
            Quaternion yawRot = Quaternion.Euler(0f, yawDelta, 0f);

            Vector3 targetWorldPos;
            float feetOffsetFromRoot = 0f;
            CharacterController cc = player.CharacterController;
            if (cc != null)
            {
                float scaleY = Mathf.Abs(player.transform.lossyScale.y);
                feetOffsetFromRoot = (cc.center.y - cc.height * 0.5f - cc.skinWidth) * scaleY;
            }

            if (preserveRelativeOffset)
            {
                Vector3 rel = player.transform.position - srcTopCenter;
                targetWorldPos = destTopCenter + yawRot * rel;
            }
            else
            {
                targetWorldPos = destTopCenter + directArrivalOffset;
            }

            // 確保傳送到移動中目標平台時，角色腳底一定高於目標平台頂面，絕不卡進平台內部
            float minSafeRootY = destTopCenter.y - feetOffsetFromRoot + 0.03f;
            if (targetWorldPos.y < minSafeRootY)
            {
                targetWorldPos.y = minSafeRootY;
            }

            if (destinationTeleporter == null && destinationPlatform != null)
                destinationTeleporter = destinationPlatform.GetComponent<StealthPlatformTeleporter>();
            if (destinationTeleporter != null)
                destinationTeleporter.RegisterIncomingPlayer(player);

            GlobalCooldowns[player] = Time.time;
            incomingPlayers.Remove(player);
            stayTimer = 0f;

            // 同幀靜默無縫傳送（零閃光、零音效）
            player.TeleportSeamless(targetWorldPos, yawDelta, preserveVerticalVelocity);

            // 抵達目的地後短暫鎖定濃霧，讓玩家難以看出畫面變化
            if (boostFogOnThisPlatform && postTeleportFogHoldSeconds > 0f && LevelFogController.Instance != null)
            {
                LevelFogController.Instance.HoldDenseFogAfterTeleport(
                    postTeleportFogHoldSeconds,
                    peakFogDensity,
                    peakFogStartDistance,
                    peakFogEndDistance,
                    overrideFogColor,
                    platformFogColor);
            }

            if (debugLog)
            {
                Debug.Log($"[StealthPlatformTeleporter] 靜默傳送：{name} -> {destinationPlatform.name} (YawDelta={yawDelta:F1}°)", this);
            }
        }

        private bool IsPlayerOnPlatform(PlayerController player)
        {
            Vector3 pPos = player.transform.position;
            float feetY = pPos.y;
            CharacterController cc = player.CharacterController;
            if (cc != null)
            {
                float scaleY = Mathf.Abs(player.transform.lossyScale.y);
                feetY = pPos.y + (cc.center.y - cc.height * 0.5f - cc.skinWidth) * scaleY;
            }

            // 若是 BoxCollider，直接以局部座標判定（完整支援旋轉平台與同幀移動中的 FloatingMotion 平台！）
            if (resolvedCollider is BoxCollider box)
            {
                Transform t = box.transform;
                Vector3 local = t.InverseTransformPoint(pPos) - box.center;
                float scaleX = Mathf.Max(0.001f, Mathf.Abs(t.lossyScale.x));
                float scaleY = Mathf.Max(0.001f, Mathf.Abs(t.lossyScale.y));
                float scaleZ = Mathf.Max(0.001f, Mathf.Abs(t.lossyScale.z));

                float worldTopY = t.TransformPoint(box.center).y + box.size.y * 0.5f * scaleY;
                float worldBotY = t.TransformPoint(box.center).y - box.size.y * 0.5f * scaleY;
                if (feetY < worldBotY - 0.45f || feetY > worldTopY + triggerHeightAbovePlatform)
                    return false;

                float worldHalfX = box.size.x * 0.5f * scaleX;
                float worldHalfZ = box.size.z * 0.5f * scaleZ;
                float maxSafeInset = Mathf.Min(worldHalfX, worldHalfZ) * 0.75f;
                float inset = Mathf.Clamp(horizontalInset, 0f, maxSafeInset);

                float localDistX = Mathf.Abs(local.x) * scaleX;
                float localDistZ = Mathf.Abs(local.z) * scaleZ;
                return localDistX <= (worldHalfX - inset) && localDistZ <= (worldHalfZ - inset);
            }

            Bounds b = resolvedCollider.bounds;
            if (b.size.sqrMagnitude < 0.0001f) return false;

            if (feetY < b.min.y - 0.45f || feetY > b.max.y + triggerHeightAbovePlatform)
                return false;

            float maxSafe = Mathf.Min(b.extents.x, b.extents.z) * 0.75f;
            float ins = Mathf.Clamp(horizontalInset, 0f, maxSafe);

            return pPos.x >= b.min.x + ins && pPos.x <= b.max.x - ins &&
                   pPos.z >= b.min.z + ins && pPos.z <= b.max.z - ins;
        }

        private void ResolveReferences()
        {
            resolvedCollider = sourcePlatformCollider != null ? sourcePlatformCollider : FindBestCollider(transform);
            if (destinationPlatform != null)
                destinationTeleporter = destinationPlatform.GetComponent<StealthPlatformTeleporter>();
        }

        private static Vector3 GetPlatformTopCenter(Transform t, Collider col)
        {
            if (col is BoxCollider box)
            {
                Transform bt = box.transform;
                Vector3 centerWorld = bt.TransformPoint(box.center);
                float halfH = box.size.y * 0.5f * Mathf.Abs(bt.lossyScale.y);
                return new Vector3(centerWorld.x, centerWorld.y + halfH, centerWorld.z);
            }
            if (col != null)
            {
                Bounds b = col.bounds;
                return new Vector3(b.center.x, b.max.y, b.center.z);
            }
            return t.position;
        }

        private static Collider FindBestCollider(Transform t)
        {
            if (t == null) return null;
            Collider c = t.GetComponent<Collider>();
            if (c != null) return c;
            return t.GetComponentInChildren<Collider>();
        }

        private void OnDrawGizmos()
        {
            Collider srcCol = sourcePlatformCollider != null ? sourcePlatformCollider : FindBestCollider(transform);
            Vector3 from = GetPlatformTopCenter(transform, srcCol) + Vector3.up * 0.35f;

            Gizmos.color = new Color(0.25f, 0.92f, 1.0f, 0.85f);
            Gizmos.DrawWireSphere(from, 0.28f);

            if (destinationPlatform != null)
            {
                Collider dstCol = FindBestCollider(destinationPlatform);
                Vector3 to = GetPlatformTopCenter(destinationPlatform, dstCol) + Vector3.up * 0.35f;

                Gizmos.color = new Color(1.0f, 0.82f, 0.25f, 0.90f);
                Gizmos.DrawLine(from, to);

                Vector3 dir = (to - from).normalized;
                if (dir.sqrMagnitude > 0.01f)
                {
                    Vector3 mid = Vector3.Lerp(from, to, 0.65f);
                    Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
                    Gizmos.DrawLine(mid, mid - dir * 0.6f + right * 0.3f);
                    Gizmos.DrawLine(mid, mid - dir * 0.6f - right * 0.3f);
                }

                Gizmos.color = new Color(0.35f, 1.0f, 0.45f, 0.90f);
                Gizmos.DrawWireSphere(to, 0.32f);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Collider srcCol = sourcePlatformCollider != null ? sourcePlatformCollider : FindBestCollider(transform);
            if (srcCol != null)
            {
                Bounds b = srcCol.bounds;
                float inset = Mathf.Clamp(horizontalInset, 0f, Mathf.Min(b.extents.x, b.extents.z) * 0.75f);
                Vector3 sz = new Vector3(
                    Mathf.Max(0.2f, b.size.x - inset * 2f),
                    triggerHeightAbovePlatform,
                    Mathf.Max(0.2f, b.size.z - inset * 2f));
                Vector3 center = new Vector3(b.center.x, b.max.y + triggerHeightAbovePlatform * 0.5f, b.center.z);

                Gizmos.color = new Color(0.15f, 0.9f, 1.0f, 0.20f);
                Gizmos.DrawCube(center, sz);
                Gizmos.color = new Color(0.15f, 0.9f, 1.0f, 0.90f);
                Gizmos.DrawWireCube(center, sz);
            }

            if (boostFogOnThisPlatform)
            {
                Vector3 fogOrigin = srcCol != null ? srcCol.bounds.center : transform.position;
                Gizmos.color = new Color(0.68f, 0.42f, 1.0f, 0.65f);
                Gizmos.DrawWireSphere(fogOrigin, fogInnerRadius);
                Gizmos.color = new Color(0.68f, 0.42f, 1.0f, 0.28f);
                Gizmos.DrawWireSphere(fogOrigin, Mathf.Max(fogInnerRadius + 0.5f, fogOuterRadius));

                if (alsoBoostFogAtDestination && destinationPlatform != null)
                {
                    Collider dstCol = FindBestCollider(destinationPlatform);
                    Vector3 dstOrigin = dstCol != null ? dstCol.bounds.center : destinationPlatform.position;
                    Gizmos.color = new Color(0.42f, 0.85f, 1.0f, 0.45f);
                    Gizmos.DrawWireSphere(dstOrigin, fogInnerRadius);
                }
            }
        }
    }
}
