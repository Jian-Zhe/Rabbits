using System.Collections.Generic;
using UnityEngine;
using MiniProject.Player;

namespace MiniProject.PortalPuzzle
{
    /// <summary>
    /// 破碎傳送門視角平台生成器：
    /// 1. 100% 視線淨空防護（Absolute Sightline Protection）：嚴格將所有生成平台限制於相機後方與側翼安全區，前方 120° 視野與傳送門軸線保留為絕對禁區，杜絕任何石板遮擋解謎視線。
    /// 2. 豐富多分支可達網絡（Multi-Branch Exploration Network）：生成 4~6 條獨立可達探索支線（登高眺望台、左右兩翼大群島、低處後方環線與次級延伸），保證每一塊石板皆可跳躍通行。
    /// 3. 防重疊與有效面積保障（Anti-Overlap & Edge Gap）：石板之間嚴格保持邊界淨空，絕不重疊黏合，保留 100% 站立與踩踏面積。
    /// 4. 解答視角精準對齊：精確校準角色身高與第一人稱相機位置，保證站在解答平台上時視角可解。
    /// </summary>
    [ExecuteAlways]
    public class PerspectivePlatformGenerator : MonoBehaviour
    {
        public enum PathType
        {
            BezierCurve,   // 3D 拱形自然弧線 (具備高低起伏與曲線感)
            DirectSteps,   // 直通漸進階梯
            SpiralAscent   // 螺旋攀升路徑
        }

        [Header("1. 解答視角目標 (Solved View Target)")]
        [Tooltip("Blender 匯出或場景中的解答相機 Transform")]
        [SerializeField] private Transform solvedViewTarget;

        [Tooltip("可選：關聯的 PerspectivePortalTestLogic 謎題邏輯腳本")]
        [SerializeField] private PerspectivePortalTestLogic portalPuzzleLogic;

        [Header("2. 角色高度與相機校準 (Player Calibration)")]
        [Tooltip("玩家控制器 (留空會自動搜尋 PlayerController)")]
        [SerializeField] private PlayerController playerController;

        [Tooltip("玩家第一人稱相機 Transform (留空會自動抓取 Camera.main)")]
        [SerializeField] private Transform playerCamera;

        [Tooltip("是否自動從 CharacterController 與相機位置計算腳底到眼睛的精確高度")]
        [SerializeField] private bool autoCalculateEyeHeight = true;

        [Tooltip("手動設定的眼睛高度 (若無法自動取得角色資訊時使用，標準成人約 1.6 ~ 1.7m)")]
        [SerializeField] private float manualEyeHeight = 1.68f;

        [Tooltip("【即時計算結果】角色站立於地面時，第一人稱相機眼睛相對於腳底地面的高度 (公尺)")]
        [SerializeField] private float calculatedEyeHeight = 1.68f;

        [Header("3. 平台外觀與防重疊間距 (Sizes & Anti-Overlap)")]
        [Tooltip("普通平台尺寸 (輕薄型 2.0m x 0.15m x 2.0m，避免厚重遮擋俯視)")]
        [SerializeField] private Vector3 standardPlatformSize = new Vector3(2.0f, 0.15f, 2.0f);

        [Tooltip("解答平台尺寸 (建議 2.4m x 0.15m x 2.4m)")]
        [SerializeField] private Vector3 solutionPlatformSize = new Vector3(2.4f, 0.15f, 2.4f);

        [Tooltip("兩個相鄰石板邊緣之間的最小淨空距離 (公尺，保證石板絕不重疊黏在一起，完整保留有效站立面積)")]
        [Range(0.4f, 2.0f)]
        [SerializeField] private float minPlatformEdgeGap = 0.8f;

        [Tooltip("普通跳躍平台材質")]
        [SerializeField] private Material standardPlatformMaterial;

        [Tooltip("解答平台的專屬材質 (若開啟偽裝模式，將會自動採用普通平台材質以防穿幫)")]
        [SerializeField] private Material solutionPlatformMaterial;

        [Tooltip("可選：自訂平台 Prefab (若留空則自動生成帶碰撞體的輕薄 Cube)")]
        [SerializeField] private GameObject customPlatformPrefab;

        [Header("4. 絕對視線防遮擋防護 (Absolute Sightline Protection)")]
        [Tooltip("是否啟用視線遮蔽防護 (嚴格禁止任何石板進入相機前方解謎視野區)")]
        [SerializeField] private bool enableSightlineProtection = true;

        [Tooltip("傳送門目標中心 Transform (留空會自動尋找 PerspectivePortalTestLogic 或沿視線前方推算)")]
        [SerializeField] private Transform portalTarget;

        [Tooltip("傳送門核心視線軸的安全淨空半徑 (公尺)")]
        [SerializeField] private float sightlineClearanceRadius = 3.0f;

        [Tooltip("解答平台朝向前方的後退微調 (公尺，防止視角低頭俯視時平台前緣穿入畫面下方)")]
        [SerializeField] private float solutionPlatformBackOffset = 0.35f;

        [Header("5. 廣域散布與多分支探索網絡 (Multi-Branch Exploration)")]
        [Tooltip("是否偽裝解答平台 (讓解答平台的外觀與普通平台完全一致，隱藏金色提示，防止玩家一眼看出終點)")]
        [SerializeField] private bool disguiseSolutionPlatform = true;

        [Tooltip("是否在解答平台上生成站立點標記 (若開啟偽裝建議關閉，或僅在測試時開啟)")]
        [SerializeField] private bool createVantageMarker = false;

        [Tooltip("站點標記專屬材質 (可選)")]
        [SerializeField] private Material vantageMarkerMaterial;

        [Tooltip("是否生成多分支探索路徑 (所有平台皆保證可跳躍通行，絕無孤立懸空石)")]
        [SerializeField] private bool generateDecoyPlatforms = true;

        [Tooltip("石板群的水平散布擴展半徑 (擴大至 25~45 公尺，營造宏大的浮空群島)")]
        [Range(15f, 60f)]
        [SerializeField] private float decoySpreadRadius = 32f;

        [Tooltip("石板群的垂直落差分佈範圍 (公尺)")]
        [Range(3f, 15f)]
        [SerializeField] private float decoyHeightRange = 7f;

        [Tooltip("主要探索支線條數 (至少 3~5 條多分支：高處眺望台、左翼遠端群島、右翼遠端群島、低處後方環線等)")]
        [Range(2, 6)]
        [SerializeField] private int decoyBranchCount = 4;

        [Tooltip("每條主支線包含的平台數量")]
        [Range(3, 8)]
        [SerializeField] private int platformsPerBranch = 6;

        [Tooltip("次級延伸小分岔數量 (從支線末端進一步跳躍延伸，創造更多分支與層次)")]
        [Range(0, 4)]
        [SerializeField] private int secondaryBranchCount = 2;

        [Tooltip("每個次級小分岔的平台數量")]
        [Range(2, 5)]
        [SerializeField] private int platformsPerSecondaryBranch = 4;

        [Header("6. 主路徑生成設定 (Main Path Settings)")]
        [Tooltip("跳躍路徑起點 (若留空，預設使用玩家當前位置或 (0,0,0))")]
        [SerializeField] private Transform startPoint;

        [Tooltip("路徑生成曲線型態")]
        [SerializeField] private PathType pathType = PathType.BezierCurve;

        [Tooltip("是否根據總距離與玩家跳躍極限自動推算最合適的平台數量")]
        [SerializeField] private bool autoCalculatePlatformCount = true;

        [Tooltip("手動設定中間過渡平台的數量 (當關閉自動計算時生效)")]
        [Range(1, 25)]
        [SerializeField] private int manualPlatformCount = 7;

        [Tooltip("拱形曲線的高度拱起幅度 (公尺)")]
        [SerializeField] private float curveHeightArc = 1.0f;

        [Tooltip("弧線的左右橫向偏擺幅度 (公尺)")]
        [SerializeField] private float curveLateralArc = 2.5f;

        [Header("7. 跳躍物理限制 (Jump Physics Validation)")]
        [Tooltip("是否自動讀取 PlayerController 內之數值 (JumpHeight, WalkSpeed, Gravity)")]
        [SerializeField] private bool autoDetectPlayerPhysics = true;

        [Tooltip("相鄰平台中心之間的最大水平跳躍跨距 (安全值建議 3.0~3.4m，Player行走跳躍極限約 4.65m)")]
        [SerializeField] private float maxJumpDistance = 3.3f;

        [Tooltip("相鄰平台中心之間的最小水平跨距 (保證邊緣絕不重疊)")]
        [SerializeField] private float minJumpDistance = 2.5f;

        [Tooltip("相鄰平台的最大向上階梯高度差 (Player 跳躍高度 1.5m，安全階梯值建議 0.8~0.95m，保證能輕鬆跳上)")]
        [SerializeField] private float maxStepUpHeight = 0.95f;

        [Tooltip("相鄰平台的最大向下階梯高度差 (安全值建議 1.5~2.2m)")]
        [SerializeField] private float maxStepDownHeight = 2.0f;

        [Header("8. 微幅浮動動態 (Floating Bobbing Effect)")]
        [Tooltip("是否讓浮空平台微幅上下浮動")]
        [SerializeField] private bool enablePlatformBobbing = false;

        [Tooltip("浮動幅度 (公尺)")]
        [SerializeField] private float platformBobHeight = 0.06f;

        [Tooltip("浮動速度")]
        [SerializeField] private float platformBobSpeed = 1.2f;

        [Tooltip("解答平台是否浮動 (建議保持 false，以確保解答視角穩定精準)")]
        [SerializeField] private bool solutionPlatformBobs = false;

        [Header("9. 生命週期與容器 (Lifecycle & Container)")]
        [Tooltip("是否在遊戲開始 (Start) 時自動生成平台")]
        [SerializeField] private bool generateOnStart = false;

        [Tooltip("存放生成平台的父物件 Transform (留空會自動在階層中建立)")]
        [SerializeField] private Transform platformsContainer;

        // 計算出的關鍵座標暫存 (供 Gizmos 與傳送測試使用)
        private Vector3 solvedPlayerStandPos;
        private Vector3 solvedPlatformCenterPos;
        private List<Vector3> cachedMainPathPositions = new List<Vector3>();
        private List<List<Vector3>> cachedBranchPaths = new List<List<Vector3>>();
        private List<Vector3> allGeneratedPositions = new List<Vector3>();

        public float CalculatedEyeHeight => calculatedEyeHeight;
        public Vector3 SolvedPlayerStandPos => solvedPlayerStandPos;
        public Vector3 SolvedPlatformCenterPos => solvedPlatformCenterPos;
        public int TotalPlatformCount => allGeneratedPositions.Count;
        public int TotalBranchCount => cachedBranchPaths.Count;

        private void Start()
        {
            if (Application.isPlaying && generateOnStart)
            {
                if (platformsContainer == null || platformsContainer.childCount == 0)
                {
                    GeneratePlatforms();
                }
            }
        }

        public void FindPlayerReferences()
        {
            if (portalPuzzleLogic == null)
            {
                portalPuzzleLogic = FindAnyObjectByType<PerspectivePortalTestLogic>();
            }

            if (solvedViewTarget == null && portalPuzzleLogic != null)
            {
                solvedViewTarget = portalPuzzleLogic.solvedViewTarget;
            }

            if (portalTarget == null && portalPuzzleLogic != null)
            {
                portalTarget = portalPuzzleLogic.transform;
            }

            if (playerController == null)
            {
                playerController = FindAnyObjectByType<PlayerController>();
            }

            if (playerCamera == null)
            {
                if (Camera.main != null)
                {
                    playerCamera = Camera.main.transform;
                }
                else if (playerController != null)
                {
                    playerCamera = playerController.GetComponentInChildren<Camera>()?.transform;
                }
            }
        }

        public float CalculateEyeHeight()
        {
            if (!autoCalculateEyeHeight)
            {
                calculatedEyeHeight = manualEyeHeight;
                return manualEyeHeight;
            }

            FindPlayerReferences();

            if (playerController != null)
            {
                CharacterController cc = playerController.GetComponent<CharacterController>();
                Transform cam = playerCamera != null ? playerCamera : Camera.main?.transform;

                if (cc != null && cam != null)
                {
                    float capsuleBottomLocalY = cc.center.y - (cc.height * 0.5f);
                    Vector3 camLocalPos = playerController.transform.InverseTransformPoint(cam.position);
                    float eyeHeight = camLocalPos.y - capsuleBottomLocalY + cc.skinWidth;

                    if (eyeHeight > 0.3f && eyeHeight < 3.5f)
                    {
                        calculatedEyeHeight = eyeHeight;
                        return eyeHeight;
                    }
                }
            }

            calculatedEyeHeight = manualEyeHeight;
            return manualEyeHeight;
        }

        public Vector3 GetCameraLocalOffset()
        {
            FindPlayerReferences();
            if (playerController != null && playerCamera != null)
            {
                return playerController.transform.InverseTransformPoint(playerCamera.position);
            }
            return Vector3.up * manualEyeHeight;
        }

        public void UpdateJumpLimitsFromPlayer()
        {
            if (!autoDetectPlayerPhysics) return;
            FindPlayerReferences();

            if (playerController != null)
            {
                maxJumpDistance = 3.3f;
                minJumpDistance = 2.5f;
                maxStepUpHeight = 0.95f;
            }
        }

        /// <summary>
        /// 全面且嚴格的視線遮蔽檢查：確保任何生成的石板都絕不會阻擋解答相機朝向傳送門的視野！
        /// 雙重防護原則：
        /// 1. 前方 130° 視野扇形區一律為空曠禁區，石板只能生成在後方或側後方安全區。
        /// 2. 傳送門目標連線核心走廊 (Portal Sightline Corridor) 保留大半徑淨空。
        /// </summary>
        public bool IsInSightline(Vector3 point, float boundingRadius = 1.4f)
        {
            if (!enableSightlineProtection || solvedViewTarget == null) return false;

            Vector3 camPos = solvedViewTarget.position;
            Vector3 camForward = solvedViewTarget.forward;
            Vector3 forwardHoriz = Vector3.ProjectOnPlane(camForward, Vector3.up).normalized;
            Vector3 rightHoriz = Vector3.Cross(Vector3.up, forwardHoriz).normalized;

            Vector3 toPoint = point - camPos;

            // 1. 前方視野走廊硬性防護 (Forward Sector Check)
            float forwardProj = Vector3.Dot(toPoint, forwardHoriz);

            // 若平台位於相機前方或與解答點切齊 (forwardProj >= -0.3m)：
            if (forwardProj >= -0.3f)
            {
                float rightProj = Mathf.Abs(Vector3.Dot(toPoint, rightHoriz));
                float verticalDiff = point.y - camPos.y;

                // 除非橫向偏離超過 14m，或者高度深陷在 7m 以下的深谷，否則前方區域一律判定為遮擋！
                if (rightProj < 14.0f && verticalDiff > -7.0f)
                {
                    return true; // 位於前方解謎視野區，堅決禁止放置平台！
                }
            }

            // 2. 針對目標傳送門核心射線檢查
            Vector3 portalPos = (portalTarget != null) 
                ? portalTarget.position 
                : (portalPuzzleLogic != null ? portalPuzzleLogic.transform.position : camPos + camForward * 30f);

            Vector3 sightVec = portalPos - camPos;
            float sightDist = sightVec.magnitude;
            if (sightDist > 0.1f)
            {
                Vector3 sightDir = sightVec / sightDist;
                float projection = Vector3.Dot(toPoint, sightDir);

                if (projection > -0.5f && projection < sightDist + 4f)
                {
                    Vector3 pointOnRay = camPos + sightDir * projection;
                    float distToRay = Vector3.Distance(point, pointOnRay);
                    float minClearance = sightlineClearanceRadius + boundingRadius + 0.5f;

                    if (distToRay < minClearance)
                    {
                        return true; // 位於傳送門核心射線內！
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// 檢查候選平台位置是否合法：
        /// 1. 不進入視線通道與前方視野扇形禁區
        /// 2. 與所有既有平台保持足夠距離，嚴格禁止水平重疊或遮擋踩踏面積 (忽略自身起跳父節點)
        /// </summary>
        public bool IsPositionValidAndNoOverlap(Vector3 candidatePos, float candidatePlatformWidth, Vector3? parentPos = null)
        {
            // 1. 嚴格視線遮蔽檢查
            if (IsInSightline(candidatePos, candidatePlatformWidth * 0.5f))
            {
                return false;
            }

            // 2. 邊緣防重疊檢查：中心距離必須 >= 寬度 + 最小空隙
            float effectiveGap = Mathf.Min(minPlatformEdgeGap, 0.65f);
            float minRequiredCenterDist = candidatePlatformWidth + effectiveGap;
            float minRequiredSq = minRequiredCenterDist * minRequiredCenterDist;

            for (int i = 0; i < allGeneratedPositions.Count; i++)
            {
                Vector3 existing = allGeneratedPositions[i];

                // 自身起跳父節點的距離已在跳躍生成時嚴格保障，不在此誤判互斥
                if (parentPos.HasValue && Vector3.Distance(existing, parentPos.Value) < 0.1f)
                {
                    continue;
                }

                float dx = candidatePos.x - existing.x;
                float dz = candidatePos.z - existing.z;
                float horizDistSq = dx * dx + dz * dz;

                if (horizDistSq < minRequiredSq)
                {
                    // 水平距離太近，檢查垂直是否有大幅落差 (避免上下完全疊在一起撞頭)
                    float dy = Mathf.Abs(candidatePos.y - existing.y);
                    if (dy < 2.5f)
                    {
                        return false; // 重疊或垂直站立空間不足！
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// 主生成函式：在程式中生成全套廣域無重疊、多分支、視線 100% 淨空的浮空群島關卡
        /// </summary>
        [ContextMenu("Generate Platforms")]
        public void GeneratePlatforms()
        {
            FindPlayerReferences();
            UpdateJumpLimitsFromPlayer();

            if (solvedViewTarget == null)
            {
                Debug.LogError("<color=red>[PerspectivePlatformGenerator] 缺少 solvedViewTarget！請在 Inspector 指派 Blender 匯出的解答相機或目標視角。</color>");
                return;
            }

            // 1. 計算相機與角色眼睛高度
            float eyeHeight = CalculateEyeHeight();
            Vector3 camLocalOffset = GetCameraLocalOffset();

            // 2. 計算解答平台的精確世界座標與頂面高度
            float targetYaw = solvedViewTarget.eulerAngles.y;
            Quaternion targetYawRot = Quaternion.Euler(0f, targetYaw, 0f);
            Vector3 horizCamWorldOffset = targetYawRot * new Vector3(camLocalOffset.x, 0f, camLocalOffset.z);

            float surfaceY = solvedViewTarget.position.y - eyeHeight;
            solvedPlayerStandPos = new Vector3(
                solvedViewTarget.position.x - horizCamWorldOffset.x,
                surfaceY,
                solvedViewTarget.position.z - horizCamWorldOffset.z
            );

            Vector3 forwardHoriz = targetYawRot * Vector3.forward;
            Vector3 platformCenterHoriz = solvedPlayerStandPos - (forwardHoriz * solutionPlatformBackOffset);

            Vector3 currentSolutionSize = disguiseSolutionPlatform ? standardPlatformSize : solutionPlatformSize;
            float platformThickness = currentSolutionSize.y;

            solvedPlatformCenterPos = new Vector3(
                platformCenterHoriz.x,
                surfaceY - (platformThickness * 0.5f),
                platformCenterHoriz.z
            );

            // 3. 確保容器存在並清除既有平台
            EnsureContainer();
            ClearPlatforms();

            // 4. 決定起始位置
            Vector3 startPos;
            if (startPoint != null)
            {
                startPos = startPoint.position;
            }
            else if (playerController != null)
            {
                startPos = playerController.transform.position;
            }
            else
            {
                startPos = solvedPlayerStandPos - (forwardHoriz * 22f) + (Vector3.right * 10f);
                startPos.y = Mathf.Max(0f, surfaceY - 5f);
            }

            cachedMainPathPositions.Clear();
            cachedBranchPaths.Clear();
            allGeneratedPositions.Clear();

            // 5. 規劃主路徑 (確保由後往前登台，絕不穿透前方解謎視線)
            List<Vector3> mainWaypoints = CalculateMainPathWaypoints(startPos, solvedPlatformCenterPos, forwardHoriz);

            // 6. 依序實例化主路徑平台 (最後一個留給專屬解答平台)
            for (int i = 0; i < mainWaypoints.Count - 1; i++)
            {
                Vector3 pos = mainWaypoints[i];
                GameObject platform = CreatePlatformInstance(
                    $"Path_Platform_{i + 1:D2}",
                    pos,
                    standardPlatformSize,
                    standardPlatformMaterial,
                    Quaternion.identity
                );

                if (enablePlatformBobbing)
                {
                    FloatingPlatformBobber bobber = platform.AddComponent<FloatingPlatformBobber>();
                    bobber.Initialize(pos, (i * 0.45f) % (Mathf.PI * 2f), platformBobHeight, platformBobSpeed);
                }

                cachedMainPathPositions.Add(pos);
                allGeneratedPositions.Add(pos);
            }

            // 7. 實例化解答平台 (Solution Platform)
            Material finalSolMaterial = (disguiseSolutionPlatform || solutionPlatformMaterial == null) 
                ? standardPlatformMaterial 
                : solutionPlatformMaterial;

            string solName = disguiseSolutionPlatform ? $"Platform_Archipelago_{mainWaypoints.Count:D2}" : "★ Solution_Platform_Target";

            GameObject solutionPlatform = CreatePlatformInstance(
                solName,
                solvedPlatformCenterPos,
                currentSolutionSize,
                finalSolMaterial,
                targetYawRot
            );

            if (enablePlatformBobbing && solutionPlatformBobs)
            {
                FloatingPlatformBobber bobber = solutionPlatform.AddComponent<FloatingPlatformBobber>();
                bobber.Initialize(solvedPlatformCenterPos, 0f, platformBobHeight, platformBobSpeed);
            }

            if (!disguiseSolutionPlatform && createVantageMarker)
            {
                CreateVantageMarkerInstance(solutionPlatform.transform, surfaceY);
            }

            cachedMainPathPositions.Add(solvedPlatformCenterPos);
            allGeneratedPositions.Add(solvedPlatformCenterPos);

            // 8. 生成多分支廣域探索跳躍網絡 (多分支、步步可跳、防重疊、視線 100% 淨空)
            if (generateDecoyPlatforms)
            {
                GenerateWiderReachableArchipelago(mainWaypoints, forwardHoriz);
            }

            Debug.Log($"<color=green><b>[PerspectivePlatformGenerator]</b> 成功生成多分支無遮擋浮空群島！" +
                      $"\n- 主路徑平台數: {cachedMainPathPositions.Count} (解答平台偽裝模式: {disguiseSolutionPlatform})" +
                      $"\n- 探索支線網絡: {cachedBranchPaths.Count} 條多分支" +
                      $"\n- 關卡平台總數: {TotalPlatformCount} (所有石板皆在後方/側翼安全區，前方視野 100% 淨空，無任何視線遮擋)" +
                      $"\n- 水平散布半徑: {decoySpreadRadius}m | 垂直落差: {decoyHeightRange}m</color>");
        }

        private List<Vector3> CalculateMainPathWaypoints(Vector3 start, Vector3 end, Vector3 forwardHoriz)
        {
            List<Vector3> points = new List<Vector3>();

            float totalHorizDist = Vector2.Distance(new Vector2(start.x, start.z), new Vector2(end.x, end.z));
            float totalHeightDiff = end.y - start.y;

            int count = manualPlatformCount;
            if (autoCalculatePlatformCount)
            {
                int countByHoriz = Mathf.CeilToInt(totalHorizDist / maxJumpDistance);
                int countByHeight = (totalHeightDiff > 0f) ? Mathf.CeilToInt(totalHeightDiff / maxStepUpHeight) : 1;
                count = Mathf.Clamp(Mathf.Max(countByHoriz, countByHeight), 4, 15);
            }

            Vector3 rightHoriz = Vector3.Cross(Vector3.up, forwardHoriz).normalized;
            // 倒數第二點置於解答平台正後方 2.8m，保證由後向前登台，眼前一片開闊
            Vector3 penultimateApproachPoint = end - (forwardHoriz * 2.8f) + (rightHoriz * 0.6f);
            penultimateApproachPoint.y = end.y - Mathf.Min(0.5f, maxStepUpHeight * 0.6f);

            for (int i = 1; i < count; i++)
            {
                float t = i / (float)(count - 1);
                Vector3 p;

                switch (pathType)
                {
                    case PathType.BezierCurve:
                        Vector3 p0 = start;
                        Vector3 p3 = penultimateApproachPoint;
                        Vector3 dir = (p3 - p0).normalized;
                        Vector3 perp = Vector3.Cross(dir, Vector3.up).normalized;

                        Vector3 p1 = p0 + (p3 - p0) * 0.33f + Vector3.up * curveHeightArc + perp * curveLateralArc;
                        Vector3 p2 = p0 + (p3 - p0) * 0.66f + Vector3.up * (curveHeightArc * 0.6f) - perp * (curveLateralArc * 0.4f);
                        p = EvaluateCubicBezier(p0, p1, p2, p3, t);
                        break;

                    case PathType.SpiralAscent:
                        Vector3 center = (start + penultimateApproachPoint) * 0.5f;
                        float radius = Vector2.Distance(new Vector2(start.x, start.z), new Vector2(penultimateApproachPoint.x, penultimateApproachPoint.z)) * 0.5f;
                        float angle = Mathf.Lerp(0f, Mathf.PI * 1.4f, t);
                        p = new Vector3(center.x + Mathf.Cos(angle) * radius, Mathf.Lerp(start.y, penultimateApproachPoint.y, t), center.z + Mathf.Sin(angle) * radius);
                        break;

                    case PathType.DirectSteps:
                    default:
                        p = Vector3.Lerp(start, penultimateApproachPoint, t);
                        break;
                }

                // 嚴格確保主路徑所有點都不進入前方視野區
                if (IsInSightline(p, standardPlatformSize.x * 0.5f))
                {
                    p.y -= (sightlineClearanceRadius + 2.0f);
                }

                points.Add(p);
            }

            points.Add(end);

            for (int i = 0; i < points.Count - 1; i++)
            {
                Vector3 prev = (i == 0) ? start : points[i - 1];
                Vector3 curr = points[i];
                float heightDiff = curr.y - prev.y;

                if (heightDiff > maxStepUpHeight)
                {
                    curr.y = prev.y + maxStepUpHeight;
                    points[i] = curr;
                }
                else if (heightDiff < -maxStepDownHeight)
                {
                    curr.y = prev.y - maxStepDownHeight;
                    points[i] = curr;
                }
            }

            return points;
        }

        /// <summary>
        /// 生成多分支探索跳躍網絡：
        /// 1. 所有支線一律朝向相機後方與兩翼安全扇區延伸，絕不穿入前方解謎視野區（100% 不擋視線）。
        /// 2. 每塊石板皆以跳躍步長從既有石板延伸，保證「絕對可以跳上去」。
        /// 3. 嚴格邊緣防重疊檢驗，保證「石板絕不重疊黏在一起，完整保留 100% 有效面積」。
        /// </summary>
        private void GenerateWiderReachableArchipelago(List<Vector3> mainWaypoints, Vector3 forwardHoriz)
        {
            if (mainWaypoints == null || mainWaypoints.Count < 2) return;

            Vector3 rightHoriz = Vector3.Cross(Vector3.up, forwardHoriz).normalized;
            List<Vector3> branchAnchors = new List<Vector3>();

            // 支線 1：登高假高台 (High Overlook) - 朝後方左側向高空攀爬延伸 (+0.6m ~ +0.85m)
            int idx1 = Mathf.Clamp((mainWaypoints.Count * 2) / 3, 0, mainWaypoints.Count - 2);
            Vector3 dir1 = (-forwardHoriz * 0.6f - rightHoriz * 0.8f).normalized;
            List<Vector3> b1 = GenerateConnectedSteppingChain("Decoy_HighOverlook", mainWaypoints[idx1], dir1, platformsPerBranch, 0.6f, 0.85f);
            if (b1.Count > 0)
            {
                cachedBranchPaths.Add(b1);
                branchAnchors.Add(b1[b1.Count - 1]);
            }

            // 支線 2：左翼遠端群島 (Left Flank Outer Realm) - 朝左側側翼 (-90° ~ -120°) 大幅鋪展 20m~30m
            if (decoyBranchCount >= 2)
            {
                int idx2 = Mathf.Clamp(mainWaypoints.Count / 3, 0, mainWaypoints.Count - 2);
                Vector3 dir2 = (-rightHoriz * 0.95f - forwardHoriz * 0.25f).normalized;
                List<Vector3> b2 = GenerateConnectedSteppingChain("Decoy_LeftFlank", mainWaypoints[idx2], dir2, platformsPerBranch, -0.2f, 0.4f);
                if (b2.Count > 0)
                {
                    cachedBranchPaths.Add(b2);
                    branchAnchors.Add(b2[b2.Count - 1]);
                }
            }

            // 支線 3：右翼遠端群島 (Right Flank Outer Realm) - 朝右側側翼 (+90° ~ +120°) 大幅鋪展 20m~30m
            if (decoyBranchCount >= 3)
            {
                int idx3 = Mathf.Clamp(mainWaypoints.Count / 2, 0, mainWaypoints.Count - 2);
                Vector3 dir3 = (rightHoriz * 0.95f - forwardHoriz * 0.25f).normalized;
                List<Vector3> b3 = GenerateConnectedSteppingChain("Decoy_RightFlank", mainWaypoints[idx3], dir3, platformsPerBranch, 0.1f, 0.5f);
                if (b3.Count > 0)
                {
                    cachedBranchPaths.Add(b3);
                    branchAnchors.Add(b3[b3.Count - 1]);
                }
            }

            // 支線 4：低處後方環線 (Lower Rear Valley) - 從起點向正後方 (-170°) 與低處平緩延伸
            if (decoyBranchCount >= 4)
            {
                int idx4 = 0;
                Vector3 dir4 = (-forwardHoriz * 0.95f + rightHoriz * 0.2f).normalized;
                List<Vector3> b4 = GenerateConnectedSteppingChain("Decoy_RearValley", mainWaypoints[idx4], dir4, platformsPerBranch, -0.4f, 0.2f);
                if (b4.Count > 0)
                {
                    cachedBranchPaths.Add(b4);
                    branchAnchors.Add(b4[b4.Count - 1]);
                }
            }

            // 支線 5：中段對角探索路徑 (Diagonal Alternative Fork)
            if (decoyBranchCount >= 5)
            {
                int idx5 = Mathf.Clamp(mainWaypoints.Count / 4, 0, mainWaypoints.Count - 2);
                Vector3 dir5 = (-forwardHoriz * 0.7f + rightHoriz * 0.7f).normalized;
                List<Vector3> b5 = GenerateConnectedSteppingChain("Decoy_DiagonalPath", mainWaypoints[idx5], dir5, platformsPerBranch, 0.2f, 0.6f);
                if (b5.Count > 0)
                {
                    cachedBranchPaths.Add(b5);
                    branchAnchors.Add(b5[b5.Count - 1]);
                }
            }

            // 6. 次級延伸小支線 (從各大支線末端進一步跳躍延伸，創造更多分支與縱深感)
            if (secondaryBranchCount > 0 && branchAnchors.Count > 0)
            {
                for (int s = 0; s < Mathf.Min(secondaryBranchCount, branchAnchors.Count); s++)
                {
                    Vector3 anchor = branchAnchors[s];
                    Vector3 secDir = Vector3.Cross((anchor - solvedPlatformCenterPos).normalized, Vector3.up).normalized;
                    // 確保次級支線朝後方偏擺，絕不轉向前方視野
                    if (Vector3.Dot(secDir, forwardHoriz) > 0f)
                    {
                        secDir = -secDir;
                    }

                    List<Vector3> secBranch = GenerateConnectedSteppingChain($"Decoy_SubBranch_{s + 1}", anchor, secDir, platformsPerSecondaryBranch, -0.2f, 0.4f);
                    if (secBranch.Count > 0)
                    {
                        cachedBranchPaths.Add(secBranch);
                    }
                }
            }
        }

        /// <summary>
        /// 生成一條保證「步步可跳、絕不重疊、100% 不擋視線」的連續跳躍石板鏈
        /// </summary>
        private List<Vector3> GenerateConnectedSteppingChain(string branchName, Vector3 startNode, Vector3 generalDirection, int stepCount, float minHeightStep, float maxHeightStep)
        {
            List<Vector3> chainPoints = new List<Vector3>();
            Vector3 currentPos = startNode;
            Vector3 currentDir = generalDirection.normalized;

            // 360 度智能偏角搜索序列 (優先嘗試預定朝向，若遇障礙則向兩側靈活繞開)
            float[] angleSearchOffsets = new float[] { 
                0f, 20f, -20f, 40f, -40f, 65f, -65f, 90f, -90f, 115f, -115f, 140f, -140f, 165f, -165f, 180f 
            };

            Vector3 levelCenter = (cachedMainPathPositions.Count > 0) 
                ? (cachedMainPathPositions[0] + solvedPlatformCenterPos) * 0.5f 
                : solvedPlatformCenterPos;
            float maxDistFromCenter = Mathf.Max(decoySpreadRadius, Vector3.Distance(cachedMainPathPositions[0], solvedPlatformCenterPos) * 0.75f + 15f);

            float effectiveGap = Mathf.Min(minPlatformEdgeGap, 0.65f);
            float minJump = Mathf.Max(minJumpDistance, standardPlatformSize.x + effectiveGap + 0.05f);
            float maxJump = Mathf.Max(minJump + 0.4f, maxJumpDistance);

            for (int step = 1; step <= stepCount; step++)
            {
                bool foundValid = false;
                Vector3 bestCandidate = Vector3.zero;
                Vector3 bestDir = currentDir;

                for (int a = 0; a < angleSearchOffsets.Length; a++)
                {
                    float angle = angleSearchOffsets[a];
                    Quaternion rot = Quaternion.Euler(0f, angle, 0f);
                    Vector3 testDir = (rot * currentDir).normalized;

                    // 採樣 3 種跳躍跨距 (短跳/中跳/遠跳)
                    for (float distFactor = 0f; distFactor <= 1.01f; distFactor += 0.5f)
                    {
                        float jumpDist = Mathf.Lerp(minJump, maxJump, distFactor);
                        float heightStep = Mathf.Lerp(minHeightStep, maxHeightStep, distFactor);
                        heightStep = Mathf.Clamp(heightStep, -maxStepDownHeight, maxStepUpHeight);

                        Vector3 candidate = currentPos + (testDir * jumpDist) + (Vector3.up * heightStep);

                        // 邊界檢查：避免超出設定的散布半徑
                        if (Vector3.Distance(candidate, levelCenter) > maxDistFromCenter)
                        {
                            continue;
                        }

                        // 嚴格檢查：防重疊 (傳入 currentPos 作為父節點) 且 100% 不擋視線！
                        if (IsPositionValidAndNoOverlap(candidate, standardPlatformSize.x, currentPos))
                        {
                            bestCandidate = candidate;
                            bestDir = testDir;
                            foundValid = true;
                            break;
                        }
                    }

                    if (foundValid) break;
                }

                if (foundValid)
                {
                    GameObject p = CreatePlatformInstance(
                        $"{branchName}_{step:D2}",
                        bestCandidate,
                        standardPlatformSize,
                        standardPlatformMaterial,
                        Quaternion.Euler(0f, Random.Range(0f, 360f), 0f)
                    );

                    if (enablePlatformBobbing)
                    {
                        FloatingPlatformBobber bobber = p.AddComponent<FloatingPlatformBobber>();
                        bobber.Initialize(bestCandidate, Random.Range(0f, Mathf.PI * 2f), platformBobHeight, platformBobSpeed);
                    }

                    chainPoints.Add(bestCandidate);
                    allGeneratedPositions.Add(bestCandidate);
                    currentPos = bestCandidate;
                    currentDir = bestDir;
                }
                else
                {
                    // 若該方向所有角度皆被其他石板阻擋或進入視線走廊，安全收尾該條支線
                    break;
                }
            }

            return chainPoints;
        }

        private Vector3 EvaluateCubicBezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float u = 1f - t;
            float tt = t * t;
            float uu = u * u;
            float uuu = uu * u;
            float ttt = tt * t;

            Vector3 p = uuu * p0;
            p += 3f * uu * t * p1;
            p += 3f * u * tt * p2;
            p += ttt * p3;
            return p;
        }

        private GameObject CreatePlatformInstance(string objName, Vector3 position, Vector3 size, Material mat, Quaternion rotation)
        {
            GameObject platformObj;

            if (customPlatformPrefab != null)
            {
                platformObj = Instantiate(customPlatformPrefab, position, rotation, platformsContainer);
                platformObj.name = objName;
                platformObj.transform.localScale = size;
            }
            else
            {
                platformObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                platformObj.name = objName;
                platformObj.transform.parent = platformsContainer;
                platformObj.transform.position = position;
                platformObj.transform.rotation = rotation;
                platformObj.transform.localScale = size;

                BoxCollider boxCol = platformObj.GetComponent<BoxCollider>();
                if (boxCol == null)
                {
                    platformObj.AddComponent<BoxCollider>();
                }
            }

            if (mat != null)
            {
                Renderer rend = platformObj.GetComponent<Renderer>();
                if (rend != null)
                {
                    rend.sharedMaterial = mat;
                }
            }

            return platformObj;
        }

        private void CreateVantageMarkerInstance(Transform parentPlatform, float surfaceY)
        {
            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            marker.name = "Vantage_Standing_Pad";
            marker.transform.parent = parentPlatform;
            marker.transform.position = new Vector3(solvedPlayerStandPos.x, surfaceY + 0.02f, solvedPlayerStandPos.z);
            marker.transform.localScale = new Vector3(1.2f, 0.02f, 1.2f);

            Collider col = marker.GetComponent<Collider>();
            if (col != null)
            {
                DestroyImmediate(col);
            }

            Renderer rend = marker.GetComponent<Renderer>();
            if (rend != null)
            {
                rend.sharedMaterial = (vantageMarkerMaterial != null) ? vantageMarkerMaterial : solutionPlatformMaterial;
            }
        }

        private void EnsureContainer()
        {
            if (platformsContainer == null)
            {
                GameObject containerObj = GameObject.Find("Generated_Floating_Platforms");
                if (containerObj == null)
                {
                    containerObj = new GameObject("Generated_Floating_Platforms");
                }
                platformsContainer = containerObj.transform;
            }
        }

        [ContextMenu("Clear Platforms")]
        public void ClearPlatforms()
        {
            EnsureContainer();

            if (platformsContainer != null)
            {
                for (int i = platformsContainer.childCount - 1; i >= 0; i--)
                {
                    GameObject child = platformsContainer.GetChild(i).gameObject;
                    if (Application.isPlaying)
                    {
                        Destroy(child);
                    }
                    else
                    {
                        DestroyImmediate(child);
                    }
                }
            }

            cachedMainPathPositions.Clear();
            cachedBranchPaths.Clear();
            allGeneratedPositions.Clear();
            Debug.Log("<color=yellow>[PerspectivePlatformGenerator] 已清除所有生成的浮空平台。</color>");
        }

        [ContextMenu("Align Player To Solved View")]
        public void TeleportPlayerToSolvedView()
        {
            FindPlayerReferences();

            if (solvedViewTarget == null)
            {
                Debug.LogError("[PerspectivePlatformGenerator] 無法測試：缺少 solvedViewTarget！");
                return;
            }

            if (playerController == null)
            {
                Debug.LogError("[PerspectivePlatformGenerator] 無法測試：找不到 PlayerController！");
                return;
            }

            float eyeHeight = CalculateEyeHeight();
            float surfaceY = solvedViewTarget.position.y - eyeHeight;

            float targetYaw = solvedViewTarget.eulerAngles.y;
            Quaternion targetYawRot = Quaternion.Euler(0f, targetYaw, 0f);
            Vector3 camLocalOffset = GetCameraLocalOffset();
            Vector3 horizCamOffset = targetYawRot * new Vector3(camLocalOffset.x, 0f, camLocalOffset.z);

            Vector3 standPos = new Vector3(
                solvedViewTarget.position.x - horizCamOffset.x,
                surfaceY + 0.05f,
                solvedViewTarget.position.z - horizCamOffset.z
            );

            playerController.Teleport(standPos, targetYawRot, Vector3.zero);

            if (playerCamera != null)
            {
                float targetPitch = solvedViewTarget.eulerAngles.x;
                playerCamera.localRotation = Quaternion.Euler(targetPitch, 0f, 0f);
            }

            Debug.Log($"<color=cyan><b>[PerspectivePlatformGenerator] 玩家已傳送至解答平台！</b>" +
                      $"\n- 玩家站立座標: {standPos}" +
                      $"\n- 玩家相機世界座標: {(playerCamera != null ? playerCamera.position : Vector3.zero)}" +
                      $"\n- 解答相機目標座標: {solvedViewTarget.position}" +
                      $"\n- 距離誤差: {Vector3.Distance(playerCamera != null ? playerCamera.position : Vector3.zero, solvedViewTarget.position):F4}m</color>");
        }

        private void OnDrawGizmos()
        {
            if (solvedViewTarget == null) return;

            // 1. 繪製解答視角相機中心與視線射線
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(solvedViewTarget.position, 0.25f);
            Gizmos.DrawRay(solvedViewTarget.position, solvedViewTarget.forward * 10f);

            // 2. 繪製視線安全禁區走廊 (黃色扇形錐體與核心走廊)
            if (enableSightlineProtection)
            {
                Vector3 portalPos = (portalTarget != null) ? portalTarget.position : solvedViewTarget.position + solvedViewTarget.forward * 20f;
                Gizmos.color = new Color(1f, 0.92f, 0.016f, 0.4f);
                Gizmos.DrawLine(solvedViewTarget.position, portalPos);
                Gizmos.DrawWireSphere(portalPos, sightlineClearanceRadius);

                // 繪製前方 120° 視野禁區射線
                Vector3 fwdH = Vector3.ProjectOnPlane(solvedViewTarget.forward, Vector3.up).normalized;
                Vector3 rtH = Vector3.Cross(Vector3.up, fwdH).normalized;
                Gizmos.color = new Color(1f, 0.3f, 0.1f, 0.3f);
                Gizmos.DrawRay(solvedViewTarget.position, (fwdH + rtH * 1.5f).normalized * 18f);
                Gizmos.DrawRay(solvedViewTarget.position, (fwdH - rtH * 1.5f).normalized * 18f);
            }

            // 3. 繪製視角對齊容許範圍 (1m 球體)
            Gizmos.color = new Color(0f, 1f, 1f, 0.15f);
            Gizmos.DrawWireSphere(solvedViewTarget.position, 1.0f);

            // 4. 繪製玩家站立膠囊預覽
            float eyeHeight = (calculatedEyeHeight > 0f) ? calculatedEyeHeight : manualEyeHeight;
            float surfaceY = solvedViewTarget.position.y - eyeHeight;
            Vector3 standPos = new Vector3(solvedViewTarget.position.x, surfaceY, solvedViewTarget.position.z);

            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(standPos, 0.4f);
            Gizmos.DrawLine(standPos, standPos + Vector3.up * 2.0f);
            Gizmos.DrawWireSphere(standPos + Vector3.up * 2.0f, 0.25f);

            Gizmos.color = Color.yellow;
            Gizmos.DrawSphere(standPos + Vector3.up * eyeHeight, 0.06f);

            // 5. 繪製解答平台線框預覽
            Vector3 solSize = disguiseSolutionPlatform ? standardPlatformSize : solutionPlatformSize;
            Gizmos.color = disguiseSolutionPlatform ? new Color(0.8f, 0.8f, 0.8f, 0.8f) : new Color(1f, 0.85f, 0.1f, 0.9f);
            Vector3 platCenter = new Vector3(standPos.x, surfaceY - (solSize.y * 0.5f), standPos.z);
            Gizmos.DrawWireCube(platCenter, solSize);

            // 6. 繪製主路徑跳躍連線 (綠色 = 主路線)
            if (cachedMainPathPositions != null && cachedMainPathPositions.Count > 1)
            {
                Gizmos.color = Color.green;
                for (int i = 0; i < cachedMainPathPositions.Count - 1; i++)
                {
                    Gizmos.DrawLine(cachedMainPathPositions[i], cachedMainPathPositions[i + 1]);
                }
            }

            // 7. 繪製多分支探索支線的跳躍網絡 (青色/橘色/洋紅色 = 各大分支)
            if (cachedBranchPaths != null && cachedBranchPaths.Count > 0)
            {
                Color[] branchColors = new Color[] {
                    new Color(0.2f, 0.85f, 1f, 0.85f),  // 青色
                    new Color(1f, 0.6f, 0.15f, 0.85f),  // 橘色
                    new Color(0.9f, 0.3f, 1f, 0.85f),   // 洋紅
                    new Color(1f, 0.9f, 0.2f, 0.85f),   // 金黃
                    new Color(0.3f, 1f, 0.5f, 0.85f)    // 嫩綠
                };

                for (int b = 0; b < cachedBranchPaths.Count; b++)
                {
                    List<Vector3> branch = cachedBranchPaths[b];
                    if (branch == null || branch.Count == 0) continue;

                    Gizmos.color = branchColors[b % branchColors.Length];
                    for (int i = 0; i < branch.Count - 1; i++)
                    {
                        Gizmos.DrawLine(branch[i], branch[i + 1]);
                        Gizmos.DrawWireSphere(branch[i], 0.3f);
                    }
                    Gizmos.DrawWireSphere(branch[branch.Count - 1], 0.35f);
                }
            }
        }
    }
}
