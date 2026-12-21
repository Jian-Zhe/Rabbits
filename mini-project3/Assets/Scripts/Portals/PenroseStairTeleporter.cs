using System;
using System.Collections.Generic;
using UnityEngine;
using MiniProject.Player;

namespace MiniProject.Portals
{
    /// <summary>
    /// 潘洛斯階梯（Penrose Stairs）無縫傳送腳本：
    /// 掛在頂端地板（或任何物件並指定 Source Floor Collider）上，當玩家踏入頂端地板的 BoxCollider 上方區域時，
    /// 會在同一幀畫面渲染前（LateUpdate）以精確的相對位置與水平旋轉差（保留相機 Pitch 與垂直速度）無縫傳送至底端地板。
    ///
    /// 為何採用世界空間 Collider 偵測而非單純依賴 OnTriggerEnter：
    /// 1. 地板本身的 BoxCollider 無論是實體 (isTrigger=false) 或 Trigger (isTrigger=true) 都能直接觸發，玩家不會掉穿地板。
    /// 2. 不受 .dae / .fbx 模型軸向旋轉、非等比縮放、CharacterController SkinWidth 浮空或 AutoSyncTransforms=false 影響。
    /// 3. 內建雙向循環保護（抵達後需離開底端地板才會重新啟用）與冷卻機制，避免來回彈跳。
    /// </summary>
    public class PenroseStairTeleporter : MonoBehaviour
    {
        public enum TriggerMode
        {
            [Tooltip("玩家一踏入頂端地板範圍立即無縫傳送（最直覺，預設）")]
            OnEnter,

            [Tooltip("玩家沿著此地板的 Forward (藍色軸) 方向跨越中心線時才觸發（適合精準中線切換）")]
            OnCrossCenterPlane
        }

        public enum AlignmentMode
        {
            [Tooltip("以兩塊地板的 Transform 軸心為基準計算相對偏移（當頂端與底端是同一款地板/階梯模組時最精準）")]
            TransformPivot,

            [Tooltip("自動對齊兩塊地板 Collider 的世界頂面高度（適合兩塊地板厚度或軸心不同時）")]
            FloorTopSurface
        }

        [Header("1. 地板與傳送目的地設定")]
        [Tooltip("頂端地板的 Collider（留空會自動抓取此物件或其子物件上的 BoxCollider）")]
        [SerializeField] private Collider sourceFloorCollider;

        [Tooltip("要無縫傳送過去的目標底端地板 Transform")]
        [SerializeField] private Transform destinationFloor;

        [Header("2. 觸發區域設定")]
        [Tooltip("地板頂面往上多少公尺內算踏在地板上（預設 2.5m，足以涵蓋行走與加速跳躍）")]
        [SerializeField] private float triggerHeightAboveFloor = 2.5f;

        [Tooltip("水平向內縮減距離（公尺）。設 0 代表一碰到邊緣就觸發")]
        [Min(0f)]
        [SerializeField] private float horizontalInset = 0.05f;

        [Tooltip("是否計入角色碰撞半徑（CharacterController.radius），防止貼著樓梯內角走時中心點繞過地板邊角而漏觸發")]
        [SerializeField] private bool includePlayerRadius = true;

        [Tooltip("觸發時機：OnEnter（踏入即傳送）或 OnCrossCenterPlane（跨越中心線時傳送）")]
        [SerializeField] private TriggerMode triggerMode = TriggerMode.OnEnter;

        [Header("3. 無縫對齊設定")]
        [Tooltip("位置對齊基準：TransformPivot 適合相同模組；FloorTopSurface 適合不同厚度地板")]
        [SerializeField] private AlignmentMode alignmentMode = AlignmentMode.TransformPivot;

        [Tooltip("是否自動套用頂端與底端地板之間的水平旋轉差 (Yaw)，讓轉角階梯也能無縫銜接")]
        [SerializeField] private bool matchDestinationYaw = true;

        [Tooltip("額外水平旋轉角度微調（度，例如 0 / 90 / 180 / -90）")]
        [SerializeField] private float extraYawOffset = 0f;

        [Tooltip("額外位置微調偏移（世界座標）")]
        [SerializeField] private Vector3 extraPositionOffset = Vector3.zero;

        [Tooltip("傳送時是否保留玩家跳躍/落下的垂直速度")]
        [SerializeField] private bool preserveVerticalVelocity = true;

        [Header("4. 防重複觸發與除錯")]
        [Tooltip("同一玩家兩次傳送之間的最小間隔（秒），防止短時間內來回彈跳")]
        [SerializeField] private float teleportCooldown = 0.2f;

        [Tooltip("是否在 Console 顯示傳送與初始化除錯訊息")]
        [SerializeField] private bool debugLog = true;

        // 全域冷卻紀錄：避免雙向或相鄰傳送點在極短時間內連續觸發
        private static readonly Dictionary<PlayerController, float> GlobalLastTeleportTime = new Dictionary<PlayerController, float>();

        /// <summary>
        /// 玩家完成潘洛斯無縫傳送時觸發：(player, sourceRefPoint, destRefPoint, yawDeltaDegrees)
        /// 供足跡系統同步平移/旋轉既有足跡，維持 100% 無縫錯覺。
        /// </summary>
        public static event Action<PlayerController, Vector3, Vector3, float> OnAnyPlayerTeleported;

        // 記錄剛被傳送到此地板的玩家，在完全離開此地板範圍前不再反傳回去
        private readonly HashSet<PlayerController> incomingPlayers = new HashSet<PlayerController>();

        // OnCrossCenterPlane 模式用：記錄玩家上一幀在中心線的哪一側
        private readonly Dictionary<PlayerController, float> playerPreviousSide = new Dictionary<PlayerController, float>();

        private PlayerController cachedPlayer;
        private Collider resolvedSourceCollider;
        private PenroseStairTeleporter destinationTeleporter;
        private bool hasLastPlayerPos = false;
        private Vector3 lastPlayerPos;

        public Transform DestinationFloor => destinationFloor;
        public Collider SourceCollider => resolvedSourceCollider;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            GlobalLastTeleportTime.Clear();
        }

        private void Awake()
        {
            ResolveReferences();
        }

        private void Start()
        {
            ResolveReferences();
            cachedPlayer = FindAnyObjectByType<PlayerController>();

            if (resolvedSourceCollider == null)
            {
                Debug.LogError(
                    $"[PenroseStairTeleporter] '{name}' 找不到任何 Collider！" +
                    "請確認頂端地板有 BoxCollider，或手動將頂端地板的 BoxCollider 拖入 Source Floor Collider 欄位。",
                    this
                );
            }

            if (destinationFloor == null)
            {
                Debug.LogWarning(
                    $"[PenroseStairTeleporter] '{name}' 尚未指定 Destination Floor（底端地板），因此無法傳送！",
                    this
                );
            }
            else if (debugLog && resolvedSourceCollider != null)
            {
                Debug.Log(
                    $"[PenroseStairTeleporter] 已就緒：'{resolvedSourceCollider.name}' → '{destinationFloor.name}' " +
                    $"(偵測範圍 Bounds: {resolvedSourceCollider.bounds.center:F2}, Size: {resolvedSourceCollider.bounds.size:F2})",
                    this
                );
            }
        }

        private void LateUpdate()
        {
            if (Time.timeScale <= 0f) return;

            if (resolvedSourceCollider == null || !resolvedSourceCollider.enabled || !resolvedSourceCollider.gameObject.activeInHierarchy)
            {
                return;
            }

            if (cachedPlayer == null)
            {
                cachedPlayer = FindAnyObjectByType<PlayerController>();
                if (cachedPlayer == null) return;
            }

            if (cachedPlayer.InputLocked) return;

            Vector3 currentPos = cachedPlayer.transform.position;
            bool isInside = IsPlayerSegmentInFloorZone(cachedPlayer, currentPos);

            if (!isInside)
            {
                incomingPlayers.Remove(cachedPlayer);
                playerPreviousSide.Remove(cachedPlayer);
                lastPlayerPos = currentPos;
                hasLastPlayerPos = true;
                return;
            }

            // 若玩家剛從其他傳送點抵達這塊地板，等到他走出去之前都不反傳
            if (incomingPlayers.Contains(cachedPlayer))
            {
                lastPlayerPos = currentPos;
                hasLastPlayerPos = true;
                return;
            }

            if (triggerMode == TriggerMode.OnEnter)
            {
                TryTeleport(cachedPlayer);
            }
            else
            {
                float currentSide = GetSignedForwardDistance(currentPos);
                if (!playerPreviousSide.TryGetValue(cachedPlayer, out float prevSide))
                {
                    playerPreviousSide[cachedPlayer] = currentSide;
                    lastPlayerPos = currentPos;
                    hasLastPlayerPos = true;
                    return;
                }

                if (prevSide < 0f && currentSide >= 0f)
                {
                    TryTeleport(cachedPlayer);
                }
                else
                {
                    playerPreviousSide[cachedPlayer] = currentSide;
                }
            }

            lastPlayerPos = cachedPlayer.transform.position;
            hasLastPlayerPos = true;
        }

        private void ResolveReferences()
        {
            if (sourceFloorCollider != null)
            {
                resolvedSourceCollider = sourceFloorCollider;
            }
            else
            {
                resolvedSourceCollider = FindBestCollider(transform);
            }

            if (destinationFloor != null)
            {
                destinationTeleporter = destinationFloor.GetComponent<PenroseStairTeleporter>();
            }
        }

        /// <summary>
        /// 以連續線段取樣檢查玩家（從上一幀到本幀的移動路徑）是否經過此地板 Collider 上方，
        /// 防止衝刺或貼著內角斜切時在單幀內跨過邊角而漏觸發。
        /// </summary>
        private bool IsPlayerSegmentInFloorZone(PlayerController player, Vector3 currentPos)
        {
            if (IsPositionInFloorZone(player, currentPos))
            {
                return true;
            }

            if (!hasLastPlayerPos) return false;

            float moveDist = Vector3.Distance(lastPlayerPos, currentPos);
            if (moveDist < 0.05f || moveDist > 5.0f) return false;

            int steps = Mathf.Clamp(Mathf.CeilToInt(moveDist / 0.15f), 2, 8);
            for (int i = 1; i < steps; i++)
            {
                float t = i / (float)steps;
                Vector3 samplePos = Vector3.Lerp(lastPlayerPos, currentPos, t);
                if (IsPositionInFloorZone(player, samplePos))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 以世界空間檢查指定角色位置（含角色膠囊半徑）是否位於此地板 Collider 的上方覆蓋區內。
        /// 支援實體或 Trigger BoxCollider、任意模型軸向旋轉與任意縮放。
        /// </summary>
        private bool IsPositionInFloorZone(PlayerController player, Vector3 playerPos)
        {
            Bounds worldBounds = resolvedSourceCollider.bounds;
            if (worldBounds.size.sqrMagnitude < 0.00001f) return false;

            // 計算玩家腳底的世界 Y 與膠囊半徑
            float playerFeetY = playerPos.y;
            float playerRadius = 0.45f;
            CharacterController cc = player.CharacterController;
            if (cc != null)
            {
                float scaleY = Mathf.Abs(player.transform.lossyScale.y);
                float scaleXZ = Mathf.Max(Mathf.Abs(player.transform.lossyScale.x), Mathf.Abs(player.transform.lossyScale.z));
                playerFeetY = playerPos.y + (cc.center.y - cc.height * 0.5f) * scaleY;
                playerRadius = cc.radius * scaleXZ;
            }

            // 1. 垂直範圍檢查：只偵測踏在地板上方的玩家（避免走到地板下方時誤觸）
            float zoneMinY = worldBounds.min.y - 0.35f;
            float zoneMaxY = worldBounds.max.y + triggerHeightAboveFloor;
            if (playerFeetY < zoneMinY || playerFeetY > zoneMaxY)
            {
                return false;
            }

            // 2. 水平覆蓋範圍檢查：計入角色半徑，貼內角行走也能穩定觸發
            float sampleY = Mathf.Clamp(playerFeetY, worldBounds.min.y, worldBounds.max.y);
            float effectiveMargin = (includePlayerRadius ? playerRadius : 0f) - horizontalInset;

            if (resolvedSourceCollider is BoxCollider || resolvedSourceCollider is SphereCollider ||
                resolvedSourceCollider is CapsuleCollider ||
                (resolvedSourceCollider is MeshCollider mc && mc.convex))
            {
                if (effectiveMargin >= 0f)
                {
                    // 只要角色水平中心距離地板邊界 <= effectiveMargin（亦即角色身體與地板重疊），即判定踏入
                    return GetHorizontalDistanceToCollider(resolvedSourceCollider, playerPos.x, sampleY, playerPos.z) <= effectiveMargin;
                }

                float inset = Mathf.Min(-effectiveMargin, Mathf.Min(worldBounds.extents.x, worldBounds.extents.z) * 0.6f);
                if (GetHorizontalDistanceToCollider(resolvedSourceCollider, playerPos.x, sampleY, playerPos.z) > 0.02f)
                {
                    return false;
                }

                if (inset > 0.001f)
                {
                    if (GetHorizontalDistanceToCollider(resolvedSourceCollider, playerPos.x + inset, sampleY, playerPos.z) > 0.02f ||
                        GetHorizontalDistanceToCollider(resolvedSourceCollider, playerPos.x - inset, sampleY, playerPos.z) > 0.02f ||
                        GetHorizontalDistanceToCollider(resolvedSourceCollider, playerPos.x, sampleY, playerPos.z + inset) > 0.02f ||
                        GetHorizontalDistanceToCollider(resolvedSourceCollider, playerPos.x, sampleY, playerPos.z - inset) > 0.02f)
                    {
                        return false;
                    }
                }

                return true;
            }

            // 非凸面 MeshCollider 退回使用世界 AABB 判斷
            return playerPos.x >= worldBounds.min.x - effectiveMargin &&
                   playerPos.x <= worldBounds.max.x + effectiveMargin &&
                   playerPos.z >= worldBounds.min.z - effectiveMargin &&
                   playerPos.z <= worldBounds.max.z + effectiveMargin;
        }

        private static float GetHorizontalDistanceToCollider(Collider col, float x, float y, float z)
        {
            Vector3 sample = new Vector3(x, y, z);
            Vector3 closest = col.ClosestPoint(sample);
            float dx = sample.x - closest.x;
            float dz = sample.z - closest.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// 執行無縫傳送（含冷卻檢查與目的地抵達登記）
        /// </summary>
        private void TryTeleport(PlayerController player)
        {
            if (destinationFloor == null)
            {
                if (debugLog)
                {
                    Debug.LogWarning($"[PenroseStairTeleporter] '{name}' 尚未指定 Destination Floor！", this);
                }
                return;
            }

            if (GlobalLastTeleportTime.TryGetValue(player, out float lastTime))
            {
                if (Time.time - lastTime < teleportCooldown)
                {
                    return;
                }
            }

            Transform sourceTransform = resolvedSourceCollider != null ? resolvedSourceCollider.transform : transform;

            // 計算兩塊地板的水平旋轉差 (Yaw)
            float yawDeltaDegrees = extraYawOffset;
            if (matchDestinationYaw)
            {
                yawDeltaDegrees += Mathf.DeltaAngle(sourceTransform.eulerAngles.y, destinationFloor.eulerAngles.y);
            }
            Quaternion yawDeltaRot = Quaternion.Euler(0f, yawDeltaDegrees, 0f);

            // 計算基準參考點（世界公尺單位，不受縮放扭曲）
            Vector3 sourceRefPoint = GetFloorReferencePoint(sourceTransform, resolvedSourceCollider);
            Collider destCollider = FindBestCollider(destinationFloor);
            Vector3 destRefPoint = GetFloorReferencePoint(destinationFloor, destCollider);

            Vector3 relativeOffset = player.transform.position - sourceRefPoint;
            Vector3 rotatedOffset = yawDeltaRot * relativeOffset;
            Vector3 targetWorldPos = destRefPoint + rotatedOffset + extraPositionOffset;

            // 先登記目的地為「剛抵達玩家」，防止雙向配置立即彈回
            if (destinationTeleporter == null)
            {
                destinationTeleporter = destinationFloor.GetComponent<PenroseStairTeleporter>();
            }
            if (destinationTeleporter != null)
            {
                destinationTeleporter.RegisterIncomingPlayer(player);
            }

            GlobalLastTeleportTime[player] = Time.time;
            playerPreviousSide.Remove(player);
            incomingPlayers.Remove(player);

            player.TeleportSeamless(targetWorldPos, yawDeltaDegrees, preserveVerticalVelocity);
            OnAnyPlayerTeleported?.Invoke(player, sourceRefPoint, destRefPoint, yawDeltaDegrees);

            if (debugLog)
            {
                Debug.Log(
                    $"<color=cyan>[PenroseStairTeleporter] 無縫傳送成功！'{sourceTransform.name}' → '{destinationFloor.name}' | " +
                    $"Offset: {relativeOffset:F3} | YawDelta: {yawDeltaDegrees:F1}° | NewPos: {targetWorldPos:F3}</color>",
                    this
                );
            }
        }

        /// <summary>
        /// 登記由其他地板剛傳送抵達的玩家，直到其離開此地板前不觸發反向傳送
        /// </summary>
        public void RegisterIncomingPlayer(PlayerController player)
        {
            if (player != null)
            {
                incomingPlayers.Add(player);
            }
        }

        /// <summary>
        /// 動態連結目標地板（供程式生成關卡時呼叫）
        /// </summary>
        public void SetDestinationFloor(Transform targetFloor)
        {
            destinationFloor = targetFloor;
            destinationTeleporter = targetFloor != null ? targetFloor.GetComponent<PenroseStairTeleporter>() : null;
        }

        /// <summary>
        /// 動態配置傳送點（供雙向潘洛斯無限階梯串接使用）
        /// </summary>
        public void Configure(Transform targetFloor, float yawOffsetDegrees, float triggerHeight = 2.0f)
        {
            destinationFloor = targetFloor;
            extraYawOffset = yawOffsetDegrees;
            matchDestinationYaw = true;
            triggerHeightAboveFloor = triggerHeight;
            horizontalInset = 0.05f;
            includePlayerRadius = true;
            preserveVerticalVelocity = true;
            teleportCooldown = 0.2f;
            ResolveReferences();
        }

        /// <summary>
        /// 若玩家目前正站在此傳送地板上（例如剛讀檔或出生），登記為 incoming 避免當幀誤觸傳送
        /// </summary>
        public void RegisterIncomingIfInside(PlayerController player)
        {
            if (player == null) return;
            ResolveReferences();
            if (resolvedSourceCollider == null) return;

            if (IsPositionInFloorZone(player, player.transform.position))
            {
                RegisterIncomingPlayer(player);
                lastPlayerPos = player.transform.position;
                hasLastPlayerPos = true;
            }
        }

        private Vector3 GetFloorReferencePoint(Transform floorTransform, Collider floorCollider)
        {
            if (alignmentMode == AlignmentMode.FloorTopSurface && floorCollider != null)
            {
                Bounds b = floorCollider.bounds;
                return new Vector3(b.center.x, b.max.y, b.center.z);
            }

            return floorTransform.position;
        }

        private static Collider FindBestCollider(Transform target)
        {
            if (target == null) return null;

            // 1. 優先找自身上的 BoxCollider
            BoxCollider ownBox = target.GetComponent<BoxCollider>();
            if (ownBox != null) return ownBox;

            // 2. 其次找自身上的任何 Collider
            Collider ownCol = target.GetComponent<Collider>();
            if (ownCol != null) return ownCol;

            // 3. 最後往子物件尋找 BoxCollider 或其他 Collider
            BoxCollider childBox = target.GetComponentInChildren<BoxCollider>();
            if (childBox != null) return childBox;

            return target.GetComponentInChildren<Collider>();
        }

        private float GetSignedForwardDistance(Vector3 worldPos)
        {
            Transform refTransform = resolvedSourceCollider != null ? resolvedSourceCollider.transform : transform;
            Vector3 flatForward = Vector3.ProjectOnPlane(refTransform.forward, Vector3.up).normalized;
            if (flatForward.sqrMagnitude < 0.0001f)
            {
                flatForward = Vector3.forward;
            }
            return Vector3.Dot(worldPos - refTransform.position, flatForward);
        }

        private void OnDrawGizmos()
        {
            if (destinationFloor == null) return;

            Collider previewCol = sourceFloorCollider != null ? sourceFloorCollider : FindBestCollider(transform);
            Vector3 from = previewCol != null ? previewCol.bounds.center + Vector3.up * 0.5f : transform.position + Vector3.up * 0.5f;
            Vector3 to = destinationFloor.position + Vector3.up * 0.5f;

            Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.85f);
            Gizmos.DrawLine(from, to);
            Gizmos.DrawWireSphere(from, 0.2f);

            Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.9f);
            Gizmos.DrawWireSphere(to, 0.25f);
        }

        private void OnDrawGizmosSelected()
        {
            Collider previewCol = sourceFloorCollider != null ? sourceFloorCollider : FindBestCollider(transform);
            if (previewCol == null) return;

            Bounds b = previewCol.bounds;
            float maxSafeInset = Mathf.Min(b.extents.x, b.extents.z) * 0.6f;
            float effectiveInset = Mathf.Clamp(horizontalInset, 0f, maxSafeInset);

            Vector3 zoneSize = new Vector3(
                Mathf.Max(0.1f, b.size.x - effectiveInset * 2f),
                b.size.y + triggerHeightAboveFloor,
                Mathf.Max(0.1f, b.size.z - effectiveInset * 2f)
            );
            Vector3 zoneCenter = new Vector3(
                b.center.x,
                b.min.y + zoneSize.y * 0.5f,
                b.center.z
            );

            Gizmos.color = new Color(0f, 1f, 0.8f, 0.22f);
            Gizmos.DrawCube(zoneCenter, zoneSize);
            Gizmos.color = new Color(0f, 1f, 0.8f, 0.95f);
            Gizmos.DrawWireCube(zoneCenter, zoneSize);

            if (triggerMode == TriggerMode.OnCrossCenterPlane)
            {
                Gizmos.color = Color.yellow;
                Transform refTransform = previewCol.transform;
                Vector3 flatForward = Vector3.ProjectOnPlane(refTransform.forward, Vector3.up).normalized;
                Gizmos.DrawRay(b.center + Vector3.up * 0.5f, flatForward * 1.5f);
            }
        }
    }
}
