using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif
using MiniProject.Audio;
using MiniProject.Player;

namespace MiniProject.Portals
{
    /// <summary>
    /// 潘洛斯無限樓梯「閉合足跡」解謎系統：
    /// 1. 角色走在無限樓梯上時會左右腳交替留下足跡，並與 PenroseStairTeleporter 無縫同步位移與旋轉。
    /// 2. 足跡僅保留固定長度（預設略長於樓梯最內圈，短於中圈與外圈），尾端會自然淡出。
    /// 3. 樓梯一圈為四個邊：當玩家貼近內圈走完四個邊，使最新足跡與最早尚存足跡閉合時，整圈足跡會觸發發光。
    /// 4. 足跡發光後，當視線內的足跡進入畫面中央區域時，會浮現鼠標提示；點擊滑鼠左鍵即可開啟劇情視窗。
    /// </summary>
    public class PenroseFootprintPuzzle : MonoBehaviour
    {
        private class FootprintEntry
        {
            public Vector3 position;
            public Quaternion rotation;
            public Vector3 moveDirection;
            public float distanceFromPrev;
            public float elevationDeltaFromPrev;
            public bool isRightFoot;
            public readonly List<GameObject> layerObjs = new List<GameObject>();
            public readonly List<Renderer> layerRenderers = new List<Renderer>();
            public readonly List<int> layerOffsets = new List<int>();
        }

        [Header("1. 角色與樓梯辨識設定")]
        [Tooltip("玩家控制器（留空會自動尋找 PlayerController）")]
        [SerializeField] private PlayerController playerController;

        [Tooltip("玩家主相機（留空會自動抓取 Camera.main）")]
        [SerializeField] private Camera playerCamera;

        [Tooltip("可選：指定屬於無限樓梯的父物件（留空時會自動偵測名稱包含 Stair Root Keyword 的物件）")]
        [SerializeField] private Transform[] stairSurfaceRoots;

        [Tooltip("未手動指定 stairSurfaceRoots 時，自動辨識無限樓梯根物件名稱的關鍵字")]
        [SerializeField] private string stairRootNameKeyword = "Penrose";

        [Header("1.5. 主動放置胡蘿蔔模式（取代自動足跡）")]
        [Tooltip("啟用後關閉自動足跡，改由玩家主動放置胡蘿蔔（CarrotMarkerSystem）圍成內圈閉合並發輪廓光互動")]
        [SerializeField] private bool useActiveCarrotMode = true;

        private CarrotMarkerSystem carrotSystem;
        private readonly List<GameObject> activeCarrotLoopObjects = new List<GameObject>();

        public float LoopVerticalHeight => loopVerticalHeight;

        public void BindCarrotSystem(CarrotMarkerSystem system)
        {
            carrotSystem = system;
        }

        public void NotifyCarrotLoopClosed(List<GameObject> loopVisualObjects, List<Vector3> sparkleWorldPositions)
        {
            if (isLoopClosed) return;
            isLoopClosed = true;
            glowProgress = 0f;
            activeCarrotLoopObjects.Clear();
            if (loopVisualObjects != null)
                activeCarrotLoopObjects.AddRange(loopVisualObjects);

            Debug.Log("<color=yellow>★ [PenroseFootprintPuzzle] 胡蘿蔔內圈已閉合！發射輪廓光，對準發光胡蘿蔔即可互動。</color>");
            PlayLoopClosedAudioAndParticles(sparkleWorldPositions);
            OnLoopClosed?.Invoke();
        }

        /// <summary>
        /// 繞行無限階梯後在前方再次看見自己放下的紅蘿蔔時，播放靈感音樂漸進轉換與金色星芒粒子。
        /// </summary>
        public void PlayRevisitInspirationEffects(List<Vector3> sparkleWorldPositions)
        {
            PlayLoopClosedAudioAndParticles(sparkleWorldPositions);
        }

        /// <summary>
        /// 不再要求紅蘿蔔圍成一圈：看見前方再次出現的紅蘿蔔並短暫停頓顯示自言自語後，直接揭露老國王對話並解鎖中央空洞。
        /// </summary>
        public void TriggerTruthFromRevisitedCarrot(List<GameObject> highlightedCarrots)
        {
            if (hasCompletedGaze) return;

            isLoopClosed = true;
            glowProgress = 1f;
            activeCarrotLoopObjects.Clear();
            if (highlightedCarrots != null)
                activeCarrotLoopObjects.AddRange(highlightedCarrots);

            OnLoopClosed?.Invoke();
            CompleteFootprintGaze();
        }

        [Header("2. 足跡生成與保留長度")]
        [Tooltip("相鄰兩步足跡之間的步距（公尺）")]
        [SerializeField] private float stepDistance = 0.52f;

        [Tooltip("左右腳橫向偏移距離（公尺）")]
        [SerializeField] private float footLateralOffset = 0.13f;

        [Tooltip("足跡貼圖尺寸（寬 x 長，公尺）")]
        [SerializeField] private Vector2 footprintSize = new Vector2(0.22f, 0.36f);

        [Tooltip("足跡離地高度微調，避免與階梯表面 Z-Fighting")]
        [SerializeField] private float surfaceHeightOffset = 0.02f;

        [Tooltip("足跡最大保留路徑長度（公尺）。Penrose_Stair 內圈約 10~11.5m、中圈約 14.2m，設 12.2m 剛好略長於最內圈")]
        [SerializeField] private float maxTrailLength = 12.2f;

        [Tooltip("足跡尾端淡出過渡長度（公尺）")]
        [SerializeField] private float tailFadeLength = 2.0f;

        [Tooltip("可選：自訂足跡貼圖（留空會自動程式生成足跡輪廓貼圖）")]
        [SerializeField] private Texture2D customFootprintTexture;

        [Tooltip("玩家離開無限樓梯一段時間後是否自動清除足跡")]
        [SerializeField] private bool clearWhenLeavingStairs = true;

        [Tooltip("離開樓梯後經過幾秒清除足跡")]
        [Min(0.5f)]
        [SerializeField] private float leaveStairsClearDelay = 5.0f;

        [Tooltip("若足跡已閉合發光，離開樓梯超過時間後是否一併清除")]
        [SerializeField] private bool clearClosedLoopOnLeave = true;

        [Header("3. 四邊閉合與潘洛斯層高設定")]
        [Tooltip("構成一圈最少需要走過的路徑長度（公尺），防止原地繞小圈誤觸")]
        [SerializeField] private float minLoopLength = 8.0f;

        [Tooltip("走完四個邊所需的累計轉向角度門檻（度，四邊一圈為 360°，設 265° 確保四個邊皆有走到）")]
        [Range(180f, 350f)]
        [SerializeField] private float requiredTurnDegrees = 265f;

        [Tooltip("首尾閉合時的行進方向一致性門檻（Dot 值，0.5 代表夾角需小於 60°，防止回頭踩到來時路誤判閉合）")]
        [Range(0.1f, 0.95f)]
        [SerializeField] private float closureDirectionMinDot = 0.5f;

        [Tooltip("走完一圈至少需累計上升或下降的高度差（公尺），防止上樓後回頭下樓上下抵消誤判閉合")]
        [SerializeField] private float minLoopElevationChange = 3.0f;

        [Tooltip("判定足跡首尾閉合的水平距離半徑（公尺）")]
        [SerializeField] private float closureHorizontalRadius = 1.15f;

        [Tooltip("判定足跡首尾閉合的垂直容許誤差（公尺）")]
        [SerializeField] private float closureVerticalTolerance = 1.35f;

        [Tooltip("潘洛斯樓梯單圈（四個邊）的垂直高度差（公尺）。Penrose_Stair 與 base 相差約 5.16m")]
        [SerializeField] private float loopVerticalHeight = 5.16f;

        [Tooltip("往下額外同步顯示足跡的圈數（每圈四邊，預設 1 代表同時顯示於下方那一圈）")]
        [Range(0, 4)]
        [SerializeField] private int mirrorLayersBelow = 1;

        [Tooltip("往上額外同步顯示足跡的圈數（每圈四邊，預設 1 代表同時顯示於上方那一圈）")]
        [Range(0, 4)]
        [SerializeField] private int mirrorLayersAbove = 1;

        [Header("4. 足跡外觀與發光設定")]
        [Tooltip("一般足跡顏色")]
        [SerializeField] private Color normalFootprintColor = new Color(0.85f, 0.92f, 1.0f, 0.72f);

        [ColorUsage(true, true)]
        [Tooltip("足跡閉合後的發光顏色（HDR）")]
        [SerializeField] private Color glowFootprintColor = new Color(1.0f, 0.85f, 0.35f, 1.0f);

        [Tooltip("閉合後發光亮度倍率（配合 URP Bloom 產生明顯光暈）")]
        [SerializeField] private float glowIntensity = 3.2f;

        [Tooltip("閉合後發光淡入秒數")]
        [SerializeField] private float glowFadeInDuration = 0.8f;

        [Tooltip("閉合後發光呼吸頻率")]
        [SerializeField] private float glowPulseSpeed = 2.5f;

        [Header("5. 凝視足跡與畫面中央提示")]
        [Tooltip("畫面中央判定半徑（標準化 Viewport 比例，0.16 約為畫面中央 32% 區域）")]
        [Range(0.05f, 0.4f)]
        [SerializeField] private float centerScreenRadius = 0.18f;

        [Tooltip("可與發光足跡互動的最大視線距離（公尺）")]
        [SerializeField] private float maxInteractDistance = 16f;

        [Tooltip("是否啟用凝視發光足跡自動充能觸發劇情（預設關閉，須由玩家對準發光足跡主動點擊左鍵開啟）")]
        [SerializeField] private bool enableGazeActivation = false;

        [Tooltip("凝視發光足跡所需秒數")]
        [SerializeField] private float gazeDuration = 1.5f;

        [Tooltip("視線移開時凝視進度的消退速度倍率")]
        [SerializeField] private float gazeDecayRate = 1.4f;

        [Tooltip("凝視提示文字（留空保持極簡探索感，不劇透解謎方式）")]
        [SerializeField] private string hoverPromptText = "";

        [Header("6. 劇情視窗文字（獨立測試備援）")]
        [SerializeField] private string storyTitle = "【老國王的真相】";

        [TextArea(4, 10)]
        [SerializeField] private string storyContent =
            "你的足跡在無盡延伸的石階上首尾相連，發光的軌跡映出老國王的身影。\n\n" +
            "「這個世界是虛擬的。小兔子爬樓梯、成年兔子爬樓梯、生病、死去、輪迴……但在這場輪迴之中，也能長出翅膀。」";

        [SerializeField] private string closeButtonText = "繼續";

        [Header("6.5. 足跡發光閉合音樂／粒子設定 (4.D.3)")]
        [Tooltip("足跡閉合時從原 BGM 漸進轉換並播放一次的靈感音樂（inspiration.wav）")]
        [SerializeField] private AudioClip inspirationBgmClip;
        [SerializeField] private float inspirationCrossfadeSeconds = 3.0f;
        [Range(0f, 5f)] [SerializeField] private float inspirationBgmVolume = 0.48f;
        private ParticleSystem loopGlowSparkleParticles;

        public void ConfigureInspirationBgm(AudioClip clip, float crossfadeSeconds = 3.0f, float targetVolume = 0.48f)
        {
            inspirationBgmClip = clip;
            inspirationCrossfadeSeconds = Mathf.Max(0.4f, crossfadeSeconds);
            inspirationBgmVolume = Mathf.Clamp01(targetVolume);
        }

        [Header("7. 事件回呼")]
        public UnityEvent OnLoopClosed;
        public UnityEvent OnGazeCompleted;
        public UnityEvent OnStoryOpened;
        public UnityEvent OnStoryClosed;

        public event Action OnGazeTruthTriggered;

        // 內部狀態
        private readonly List<FootprintEntry> footprints = new List<FootprintEntry>();
        private float totalTrailLength = 0f;
        private float pendingTravelDist = 0f;
        private bool hasLastStepPos = false;
        private Vector3 lastStepPos;
        private bool hasLastTrackedPlayerPos = false;
        private Vector3 lastTrackedPlayerPos;
        private bool nextIsRightFoot = false;

        private bool isLoopClosed = false;
        private float glowProgress = 0f;
        private bool isAimingAtGlowFootprint = false;
        private bool isStoryOpen = false;
        private float offStairsTimer = 0f;
        private float gazeProgress = 0f;
        private bool hasCompletedGaze = false;

        // 視覺資源與容器
        private Transform footprintContainer;
        private Material sharedFootprintMaterial;
        private Texture2D generatedFootprintTex;
        private Mesh quadMesh;
        private MaterialPropertyBlock propBlock;
        private static readonly int BaseColorID = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorID = Shader.PropertyToID("_Color");

        // UI 元件（浮現鼠標、凝視進度條 & 劇情視窗）
        private Canvas uiCanvas;
        private CanvasGroup cursorGroup;
        private Image gazeFillBar;
        private CanvasGroup storyWindowGroup;
        private Texture2D generatedCursorTex;

        public bool IsLoopClosed => isLoopClosed;
        public bool IsStoryOpen => isStoryOpen;
        public float CurrentTrailLength => totalTrailLength + pendingTravelDist;
        public float GazeProgress => gazeProgress;
        public bool HasCompletedGaze => hasCompletedGaze;
        public bool IsAimingAtGlowFootprint => isAimingAtGlowFootprint;

        /// <summary>
        /// 當由 GameFlowManager 統一呈現老國王多頁劇情時設為 true，避免重複跳出內建簡易視窗。
        /// </summary>
        public bool UseExternalStoryHandler { get; set; } = false;

        private void OnEnable()
        {
            PenroseStairTeleporter.OnAnyPlayerTeleported += HandlePlayerTeleported;
        }

        private void OnDisable()
        {
            PenroseStairTeleporter.OnAnyPlayerTeleported -= HandlePlayerTeleported;
        }

        private void Start()
        {
            if (playerController == null)
                playerController = FindAnyObjectByType<PlayerController>();

            if (playerCamera == null)
                playerCamera = Camera.main;

            propBlock = new MaterialPropertyBlock();
            InitFootprintResources();
            BuildRuntimeUI();
        }

        private void OnDestroy()
        {
            if (sharedFootprintMaterial != null) Destroy(sharedFootprintMaterial);
            if (generatedFootprintTex != null) Destroy(generatedFootprintTex);
            if (generatedCursorTex != null) Destroy(generatedCursorTex);
            if (quadMesh != null) Destroy(quadMesh);
            if (footprintContainer != null) Destroy(footprintContainer.gameObject);
            if (uiCanvas != null) Destroy(uiCanvas.gameObject);
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;

            if (playerController == null)
                playerController = FindAnyObjectByType<PlayerController>();

            if (playerCamera == null)
                playerCamera = Camera.main;

            if (playerController == null) return;

            // 1. 若劇情視窗開啟中，偵測快捷鍵關閉
            if (isStoryOpen)
            {
                if (WasCloseStoryKeyPressed())
                {
                    CloseStoryWindow();
                }
                UpdateCursorUI(false);
                UpdateFootprintVisuals();
                return;
            }

            // 若玩家輸入被主選單或劇情對話鎖定，先隱藏游標提示並保留足跡發光動畫
            if (playerController.InputLocked)
            {
                gazeProgress = Mathf.MoveTowards(gazeProgress, 0f, Time.deltaTime * gazeDecayRate);
                UpdateCursorUI(false);
                UpdateFootprintVisuals();
                return;
            }

            // 2. 檢查是否離開樓梯一段時間並自動清除足跡（主動胡蘿蔔模式不自動清除）
            if (!useActiveCarrotMode && !hasCompletedGaze)
            {
                UpdateOffStairsClearTimer();
            }

            // 3. 尚未閉合前：自動足跡模式才自動留下足跡；主動胡蘿蔔模式由 CarrotMarkerSystem 處理
            if (!useActiveCarrotMode && !isLoopClosed)
            {
                TrackPlayerFootsteps();
            }

            // 4. 更新足跡透明度與發光效果
            UpdateFootprintVisuals();

            // 5. 足跡閉合發光且尚未揭露真相前：凝視足跡充能（或點擊左鍵）觸發老國王劇情與開啟中央空洞
            if (isLoopClosed && !hasCompletedGaze)
            {
                isAimingAtGlowFootprint = CheckGlowingFootprintNearCenter();

                if (isAimingAtGlowFootprint)
                {
                    if (enableGazeActivation)
                    {
                        gazeProgress = Mathf.MoveTowards(gazeProgress, 1f, Time.deltaTime / Mathf.Max(0.15f, gazeDuration));
                    }

                    bool gazeFinished = enableGazeActivation && gazeProgress >= 0.999f;
                    bool clicked = WasLeftClickPressed();

                    if (gazeFinished || clicked)
                    {
                        CompleteFootprintGaze();
                    }
                }
                else
                {
                    gazeProgress = Mathf.MoveTowards(gazeProgress, 0f, Time.deltaTime * gazeDecayRate);
                }

                UpdateCursorUI(isAimingAtGlowFootprint && !hasCompletedGaze);
            }
            else
            {
                gazeProgress = 0f;
                isAimingAtGlowFootprint = false;
                UpdateCursorUI(false);
            }
        }

        private void CompleteFootprintGaze()
        {
            if (hasCompletedGaze) return;

            hasCompletedGaze = true;
            gazeProgress = 1f;
            isAimingAtGlowFootprint = false;
            UpdateCursorUI(false);

            Debug.Log("<color=yellow>★ [PenroseFootprintPuzzle] 已完成凝視發光足跡！觸發老國王真相劇情並開啟中央空洞。</color>");
            OnGazeCompleted?.Invoke();
            OnGazeTruthTriggered?.Invoke();

            if (!UseExternalStoryHandler)
            {
                OpenStoryWindow();
            }
        }

        #region 足跡生成與無縫傳送同步

        private void TrackPlayerFootsteps()
        {
            CharacterController cc = playerController.CharacterController;
            if (cc == null) return;

            Vector3 playerPos = playerController.transform.position;

            // 無論是在地面行走還是空中跳躍，每一幀都累加實際水平移動距離，
            // 並即時修剪尾端足跡，防止透過跳躍白嫖移動距離來輕易閉合。
            if (hasLastStepPos)
            {
                if (!hasLastTrackedPlayerPos)
                {
                    lastTrackedPlayerPos = playerPos;
                    hasLastTrackedPlayerPos = true;
                }
                else
                {
                    float dx = playerPos.x - lastTrackedPlayerPos.x;
                    float dz = playerPos.z - lastTrackedPlayerPos.z;
                    float frameHorizDist = Mathf.Sqrt(dx * dx + dz * dz);

                    // 排除非潘洛斯傳送造成的極端單幀跨區瞬移
                    if (frameHorizDist < 8.0f)
                    {
                        pendingTravelDist += frameHorizDist;
                    }
                    lastTrackedPlayerPos = playerPos;

                    if (pendingTravelDist > 0.001f)
                    {
                        TrimTrailToMaxLength();
                    }
                }
            }

            if (!cc.isGrounded) return;

            // 向下射線偵測腳下是否為潘洛斯無限樓梯
            Vector3 rayOrigin = playerPos + Vector3.up * 0.6f;
            if (!Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit groundHit, 1.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                return;
            }

            if (!IsPenroseStairCollider(groundHit.collider))
            {
                return;
            }

            if (!hasLastStepPos)
            {
                lastStepPos = groundHit.point;
                hasLastStepPos = true;
                lastTrackedPlayerPos = playerPos;
                hasLastTrackedPlayerPos = true;
                pendingTravelDist = 0f;
                SpawnFootprintAt(groundHit.point, groundHit.normal, playerController.transform.forward, 0f, 0f);
                return;
            }

            Vector3 delta = groundHit.point - lastStepPos;
            float chordDist = delta.magnitude;

            // 若發生超大距離非樓梯傳送，重置足跡避免錯亂
            if (chordDist > 15.0f)
            {
                ClearFootprintsOnly();
                return;
            }

            // 取「起跳到落點的 3D 距離（含樓梯坡度）」與「逐幀實際移動距離（含空中轉彎）」兩者較大值，
            // 確保跳躍距離 100% 計入保留長度，絕不會比走路省距離。
            float effectiveStepDist = Mathf.Max(chordDist, pendingTravelDist);
            if (effectiveStepDist < stepDistance) return;

            Vector3 walkForward = Vector3.ProjectOnPlane(delta, Vector3.up);
            if (walkForward.sqrMagnitude < 0.0001f)
            {
                walkForward = Vector3.ProjectOnPlane(playerController.transform.forward, Vector3.up);
            }
            walkForward.Normalize();

            SpawnFootprintAt(groundHit.point, groundHit.normal, walkForward, effectiveStepDist, delta.y);
            lastStepPos = groundHit.point;
            lastTrackedPlayerPos = playerPos;
            pendingTravelDist = 0f;

            TrimTrailToMaxLength();
            CheckLoopClosure();
        }

        private void UpdateOffStairsClearTimer()
        {
            if (!clearWhenLeavingStairs || footprints.Count == 0)
            {
                offStairsTimer = 0f;
                return;
            }

            if (isLoopClosed && !clearClosedLoopOnLeave)
            {
                offStairsTimer = 0f;
                return;
            }

            if (IsPlayerOverPenroseStairs())
            {
                offStairsTimer = 0f;
                return;
            }

            offStairsTimer += Time.deltaTime;
            if (offStairsTimer >= leaveStairsClearDelay)
            {
                ClearFootprintsOnly();
                offStairsTimer = 0f;
                Debug.Log("<color=gray>[PenroseFootprintPuzzle] 玩家離開無限樓梯已超過設定時間，已自動清除足跡。</color>");
            }
        }

        private bool IsPlayerOverPenroseStairs()
        {
            Vector3 rayOrigin = playerController.transform.position + Vector3.up * 0.6f;
            if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 3.0f, ~0, QueryTriggerInteraction.Ignore))
            {
                return IsPenroseStairCollider(hit.collider);
            }
            return false;
        }

        private void ClearFootprintsOnly()
        {
            for (int i = 0; i < footprints.Count; i++)
            {
                DestroyFootprintVisuals(footprints[i]);
            }
            footprints.Clear();
            totalTrailLength = 0f;
            pendingTravelDist = 0f;
            hasLastStepPos = false;
            hasLastTrackedPlayerPos = false;
            isLoopClosed = false;
            glowProgress = 0f;
            gazeProgress = 0f;
            hasCompletedGaze = false;
            isAimingAtGlowFootprint = false;
            UpdateCursorUI(false);
        }

        private void SpawnFootprintAt(Vector3 centerPoint, Vector3 fallbackNormal, Vector3 walkForward, float distFromPrev, float elevationDeltaFromPrev)
        {
            Vector3 rightDir = Vector3.Cross(Vector3.up, walkForward).normalized;
            float sideSign = nextIsRightFoot ? 1f : -1f;
            Vector3 footSamplePos = centerPoint + rightDir * (footLateralOffset * sideSign);

            // 對左右腳偏移後的實際落點再做一次精準射線，讓足跡貼合階梯踏面
            Vector3 finalPos = footSamplePos + fallbackNormal * surfaceHeightOffset;
            Vector3 finalNormal = fallbackNormal;

            if (Physics.Raycast(footSamplePos + Vector3.up * 0.45f, Vector3.down, out RaycastHit footHit, 1.1f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (IsPenroseStairCollider(footHit.collider))
                {
                    finalPos = footHit.point + footHit.normal * surfaceHeightOffset;
                    finalNormal = footHit.normal;
                }
            }

            Vector3 projectedForward = Vector3.ProjectOnPlane(walkForward, finalNormal);
            if (projectedForward.sqrMagnitude < 0.0001f)
            {
                projectedForward = walkForward;
            }
            Quaternion rot = Quaternion.LookRotation(projectedForward.normalized, finalNormal);

            FootprintEntry entry = new FootprintEntry
            {
                position = finalPos,
                rotation = rot,
                moveDirection = walkForward,
                distanceFromPrev = distFromPrev,
                elevationDeltaFromPrev = elevationDeltaFromPrev,
                isRightFoot = nextIsRightFoot
            };

            // 在每一圈（下方 mirrorLayersBelow 圈 ～ 目前圈 ～ 上方 mirrorLayersAbove 圈）同步生成足跡
            int minLayer = loopVerticalHeight > 0.1f ? -mirrorLayersBelow : 0;
            int maxLayer = loopVerticalHeight > 0.1f ? mirrorLayersAbove : 0;

            for (int layer = minLayer; layer <= maxLayer; layer++)
            {
                Vector3 layerPos = finalPos + Vector3.up * (layer * loopVerticalHeight);
                string suffix = layer == 0 ? "" : $"_L{(layer > 0 ? "+" : "")}{layer}";
                GameObject obj = CreateFootprintQuad(
                    $"Footprint_{footprints.Count:D3}{suffix}",
                    layerPos,
                    rot,
                    nextIsRightFoot,
                    out Renderer rend
                );
                entry.layerObjs.Add(obj);
                entry.layerRenderers.Add(rend);
                entry.layerOffsets.Add(layer);
            }

            footprints.Add(entry);
            totalTrailLength += distFromPrev;
            nextIsRightFoot = !nextIsRightFoot;
        }

        private GameObject CreateFootprintQuad(string objName, Vector3 pos, Quaternion rot, bool isRightFoot, out Renderer rend)
        {
            GameObject obj = new GameObject(objName);
            obj.transform.SetParent(footprintContainer, false);
            obj.transform.position = pos;
            obj.transform.rotation = rot;
            obj.transform.localScale = new Vector3(
                isRightFoot ? footprintSize.x : -footprintSize.x,
                1f,
                footprintSize.y
            );

            MeshFilter mf = obj.AddComponent<MeshFilter>();
            mf.sharedMesh = quadMesh;

            MeshRenderer mr = obj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = sharedFootprintMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            rend = mr;
            return obj;
        }

        private void TrimTrailToMaxLength()
        {
            while (footprints.Count > 1 && (totalTrailLength + pendingTravelDist) > maxTrailLength)
            {
                FootprintEntry oldest = footprints[0];
                DestroyFootprintVisuals(oldest);
                footprints.RemoveAt(0);

                // 移除最舊節點後，新的第 0 個節點不再有前驅距離與高度差
                totalTrailLength -= footprints[0].distanceFromPrev;
                footprints[0].distanceFromPrev = 0f;
                footprints[0].elevationDeltaFromPrev = 0f;
            }

            if (totalTrailLength < 0f) totalTrailLength = 0f;
        }

        private static void DestroyFootprintVisuals(FootprintEntry entry)
        {
            for (int i = 0; i < entry.layerObjs.Count; i++)
            {
                if (entry.layerObjs[i] != null)
                {
                    Destroy(entry.layerObjs[i]);
                }
            }
            entry.layerObjs.Clear();
            entry.layerRenderers.Clear();
            entry.layerOffsets.Clear();
        }

        /// <summary>
        /// 當 PenroseStairTeleporter 無縫傳送玩家時，將所有現存足跡同步套用相同的平移與 Yaw 旋轉，
        /// 並以單圈高度折回目前樓梯層，讓每一圈（四邊）上的足跡永遠同步且 100% 連續無斷層。
        /// </summary>
        private void HandlePlayerTeleported(PlayerController player, Vector3 sourceRefPoint, Vector3 destRefPoint, float yawDeltaDegrees)
        {
            if (player == null || player != playerController) return;

            Quaternion yawRot = Quaternion.Euler(0f, yawDeltaDegrees, 0f);

            if (hasLastStepPos)
            {
                lastStepPos = destRefPoint + yawRot * (lastStepPos - sourceRefPoint);
            }

            if (hasLastTrackedPlayerPos)
            {
                lastTrackedPlayerPos = destRefPoint + yawRot * (lastTrackedPlayerPos - sourceRefPoint);
            }

            float playerY = player.transform.position.y;

            for (int i = 0; i < footprints.Count; i++)
            {
                FootprintEntry fp = footprints[i];
                fp.position = destRefPoint + yawRot * (fp.position - sourceRefPoint);
                fp.rotation = yawRot * fp.rotation;
                fp.moveDirection = (yawRot * fp.moveDirection).normalized;

                // 永遠將基準位置折回玩家所在樓梯層，再同步投射到所有上下圈層，確保每一圈都即時顯示
                if (loopVerticalHeight > 0.1f)
                {
                    float halfLoop = loopVerticalHeight * 0.5f;
                    while (fp.position.y < playerY - halfLoop)
                    {
                        fp.position.y += loopVerticalHeight;
                    }
                    while (fp.position.y > playerY + halfLoop)
                    {
                        fp.position.y -= loopVerticalHeight;
                    }
                }

                for (int k = 0; k < fp.layerObjs.Count; k++)
                {
                    GameObject obj = fp.layerObjs[k];
                    if (obj == null) continue;
                    obj.transform.position = fp.position + Vector3.up * (fp.layerOffsets[k] * loopVerticalHeight);
                    obj.transform.rotation = fp.rotation;
                }
            }
        }

        private bool IsPenroseStairCollider(Collider col)
        {
            if (col == null) return false;

            if (stairSurfaceRoots != null && stairSurfaceRoots.Length > 0)
            {
                for (int i = 0; i < stairSurfaceRoots.Length; i++)
                {
                    if (stairSurfaceRoots[i] != null && col.transform.IsChildOf(stairSurfaceRoots[i]))
                    {
                        return true;
                    }
                }
                return false;
            }

            if (string.IsNullOrEmpty(stairRootNameKeyword)) return true;

            Transform root = col.transform.root;
            if (root != null && root.name.IndexOf(stairRootNameKeyword, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            return col.name.IndexOf(stairRootNameKeyword, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        #endregion

        #region 四邊走完與足跡閉合判定

        private void CheckLoopClosure()
        {
            if (isLoopClosed || footprints.Count < 8) return;

            FootprintEntry newest = footprints[footprints.Count - 1];

            float accumulatedDist = 0f;
            float accumulatedSignedTurn = 0f;
            float accumulatedElevationChange = 0f;
            int visitedQuadrants = GetDirectionQuadrantBit(newest.moveDirection);

            for (int i = footprints.Count - 1; i >= 1; i--)
            {
                FootprintEntry curr = footprints[i];
                FootprintEntry prev = footprints[i - 1];

                accumulatedDist += curr.distanceFromPrev;
                accumulatedSignedTurn += Vector3.SignedAngle(prev.moveDirection, curr.moveDirection, Vector3.up);
                accumulatedElevationChange += curr.elevationDeltaFromPrev;
                visitedQuadrants |= GetDirectionQuadrantBit(prev.moveDirection);

                // 1. 必須走過足夠長度，且同一方向累計轉向達門檻並確實走完四個方位（防止來回折返誤湊四方位）
                bool walkedAllFourSides = Mathf.Abs(accumulatedSignedTurn) >= requiredTurnDegrees && visitedQuadrants == 0b1111;
                if (accumulatedDist < minLoopLength || !walkedAllFourSides)
                {
                    continue;
                }

                // 2. 必須有實際單向爬升或下降一圈的高度差（防止上樓後回頭下樓上下抵消）
                if (Mathf.Abs(accumulatedElevationChange) < minLoopElevationChange)
                {
                    continue;
                }

                // 3. 抵達舊足跡時的行進方向必須與當初同向（防止回頭逆向踩到來時路誤判閉合）
                if (Vector3.Dot(newest.moveDirection, prev.moveDirection) < closureDirectionMinDot)
                {
                    continue;
                }

                // 4. 檢查首尾水平距離與（含潘洛斯單圈高度摺疊的）垂直距離
                float dx = newest.position.x - prev.position.x;
                float dz = newest.position.z - prev.position.z;
                float horizDist = Mathf.Sqrt(dx * dx + dz * dz);

                if (horizDist <= closureHorizontalRadius)
                {
                    float dy = Mathf.Abs(newest.position.y - prev.position.y);
                    bool verticalClosed = dy <= closureVerticalTolerance ||
                                          (loopVerticalHeight > 0.1f && Mathf.Abs(dy - loopVerticalHeight) <= closureVerticalTolerance);

                    if (verticalClosed)
                    {
                        TriggerLoopClosed(i - 1);
                        return;
                    }
                }
            }
        }

        private static int GetDirectionQuadrantBit(Vector3 horizontalDir)
        {
            if (horizontalDir.sqrMagnitude < 0.0001f) return 0;
            float angle = Mathf.Atan2(horizontalDir.x, horizontalDir.z) * Mathf.Rad2Deg;
            if (angle < 0f) angle += 360f;
            int quadrant = Mathf.FloorToInt(((angle + 45f) % 360f) / 90f);
            return 1 << quadrant;
        }

        private void TriggerLoopClosed(int closureStartIndex)
        {
            isLoopClosed = true;
            glowProgress = 0f;

            // 移除閉合起點之前多餘的尾端足跡，讓整圈發光足跡乾淨俐落
            for (int i = 0; i < closureStartIndex; i++)
            {
                DestroyFootprintVisuals(footprints[i]);
            }
            if (closureStartIndex > 0)
            {
                footprints.RemoveRange(0, closureStartIndex);
                if (footprints.Count > 0)
                {
                    footprints[0].distanceFromPrev = 0f;
                    footprints[0].elevationDeltaFromPrev = 0f;
                }
            }

            Debug.Log("<color=yellow>★ [PenroseFootprintPuzzle] 足跡已走完四邊並成功閉合！觸發足跡發光，注視發光足跡即可點擊開啟劇情。</color>");
            PlayLoopClosedAudioAndParticles();
            OnLoopClosed?.Invoke();
        }

        private void PlayLoopClosedAudioAndParticles(List<Vector3> customSparklePositions = null)
        {
            // 漸進轉換 BGM 至 inspiration.wav（播放一次）
            if (inspirationBgmClip != null)
            {
                LevelBgmPlayer bgm = FindAnyObjectByType<LevelBgmPlayer>();
                if (bgm != null)
                {
                    bgm.PlayOneShotTransitionOnce(
                        inspirationBgmClip,
                        inspirationCrossfadeSeconds,
                        inspirationBgmVolume,
                        resumeMainAfter: true);
                }
            }

            // 沿著閉合足跡／胡蘿蔔發射金色星芒粒子系統 (ParticleSystem)
            if (loopGlowSparkleParticles == null)
            {
                GameObject psObj = new GameObject("FootprintLoop_GlowSparkles");
                psObj.transform.SetParent(transform, false);
                loopGlowSparkleParticles = psObj.AddComponent<ParticleSystem>();
                loopGlowSparkleParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = loopGlowSparkleParticles.main;
                main.playOnAwake = false;
                main.loop = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2.2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.85f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.065f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.88f, 0.38f, 0.95f), new Color(1f, 0.96f, 0.75f, 0.85f));
                main.gravityModifier = -0.18f;
                var em = loopGlowSparkleParticles.emission;
                em.rateOverTime = 0f;
                var rend = psObj.GetComponent<ParticleSystemRenderer>();
                Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                if (rend != null && s != null)
                {
                    Material m = new Material(s);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(1f, 0.90f, 0.45f, 1f));
                    if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
                    if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f);
                    rend.sharedMaterial = m;
                }
            }

            if (loopGlowSparkleParticles != null)
            {
                var emitParams = new ParticleSystem.EmitParams();
                if (customSparklePositions != null && customSparklePositions.Count > 0)
                {
                    for (int i = 0; i < customSparklePositions.Count; i++)
                    {
                        emitParams.position = customSparklePositions[i] + Vector3.up * 0.14f;
                        loopGlowSparkleParticles.Emit(emitParams, 6);
                    }
                }
                else
                {
                    for (int i = 0; i < footprints.Count; i++)
                    {
                        emitParams.position = footprints[i].position + Vector3.up * 0.08f;
                        loopGlowSparkleParticles.Emit(emitParams, 4);
                    }
                }
            }
        }

        #endregion

        #region 足跡視覺與發光更新

        private void UpdateFootprintVisuals()
        {
            if (footprints.Count == 0) return;

            if (isLoopClosed)
            {
                glowProgress = Mathf.MoveTowards(glowProgress, 1f, Time.deltaTime / Mathf.Max(0.05f, glowFadeInDuration));
                float pulse = 1f + Mathf.Sin(Time.time * glowPulseSpeed) * 0.25f;
                Color targetGlow = glowFootprintColor * (glowIntensity * pulse);
                targetGlow.a = 1f;
                Color currentColor = Color.Lerp(normalFootprintColor, targetGlow, glowProgress);

                for (int i = 0; i < footprints.Count; i++)
                {
                    ApplyColorToFootprint(footprints[i], currentColor);
                }
                return;
            }

            // 未閉合時：越靠近尾端的足跡越透明（包含空中跳躍尚未落地的移動距離），讓玩家直覺察覺保留長度限制
            float distFromNewest = pendingTravelDist;
            for (int i = footprints.Count - 1; i >= 0; i--)
            {
                float remainingLife = maxTrailLength - distFromNewest;
                float alphaFactor = tailFadeLength > 0.01f
                    ? Mathf.Clamp01(remainingLife / tailFadeLength)
                    : 1f;

                Color c = normalFootprintColor;
                c.a = normalFootprintColor.a * alphaFactor;
                ApplyColorToFootprint(footprints[i], c);

                distFromNewest += footprints[i].distanceFromPrev;
            }
        }

        private void ApplyColorToFootprint(FootprintEntry fp, Color color)
        {
            propBlock.SetColor(BaseColorID, color);
            propBlock.SetColor(ColorID, color);

            for (int i = 0; i < fp.layerRenderers.Count; i++)
            {
                if (fp.layerRenderers[i] != null)
                {
                    fp.layerRenderers[i].SetPropertyBlock(propBlock);
                }
            }
        }

        #endregion

        #region 畫面中央偵測、鼠標浮現與劇情視窗

        private bool CheckGlowingFootprintNearCenter()
        {
            if (playerCamera == null) return false;
            bool hasCarrots = useActiveCarrotMode && activeCarrotLoopObjects.Count > 0;
            if (!hasCarrots && footprints.Count == 0) return false;

            // 支援第三人稱視角互動：第三人稱相機位於兔子身後上方，足跡／胡蘿蔔常落在畫面中下方且距離較遠，
            // 因此放寬判定半徑、略微下移判定中心並延伸距離，同時允許站在發光標記旁直接互動！
            PlayerRabbitVisualController vis = playerController != null
                ? playerController.GetComponent<PlayerRabbitVisualController>()
                : null;
            bool isThirdPerson = vis != null && vis.IsThirdPerson;

            Vector2 screenTarget = isThirdPerson ? new Vector2(0.5f, 0.43f) : new Vector2(0.5f, 0.5f);
            float effectiveRadius = isThirdPerson ? Mathf.Max(centerScreenRadius * 1.9f, 0.34f) : centerScreenRadius;
            float radiusSq = effectiveRadius * effectiveRadius;
            float effectiveMaxDist = isThirdPerson ? (maxInteractDistance + 6.5f) : maxInteractDistance;
            Vector3 playerPos = playerController != null ? playerController.transform.position : playerCamera.transform.position;

            if (hasCarrots)
            {
                for (int i = 0; i < activeCarrotLoopObjects.Count; i++)
                {
                    GameObject obj = activeCarrotLoopObjects[i];
                    if (obj == null || !obj.activeInHierarchy) continue;

                    Vector3 worldPos = obj.transform.position + Vector3.up * 0.14f;
                    if (IsWorldPointNearScreenCenter(worldPos, screenTarget, radiusSq, effectiveMaxDist))
                        return true;

                    if (isThirdPerson && (worldPos - playerPos).sqrMagnitude <= 2.6f * 2.6f)
                    {
                        Vector3 vp = playerCamera.WorldToViewportPoint(worldPos);
                        if (vp.z > 0.1f && vp.x >= 0.08f && vp.x <= 0.92f && vp.y >= 0.05f && vp.y <= 0.92f)
                            return true;
                    }
                }
                return false;
            }

            for (int i = 0; i < footprints.Count; i++)
            {
                FootprintEntry fp = footprints[i];
                for (int k = 0; k < fp.layerObjs.Count; k++)
                {
                    GameObject obj = fp.layerObjs[k];
                    if (obj == null || !obj.activeInHierarchy) continue;

                    Vector3 worldPos = obj.transform.position;
                    if (IsWorldPointNearScreenCenter(worldPos, screenTarget, radiusSq, effectiveMaxDist))
                    {
                        return true;
                    }

                    // 第三人稱近距離備援：只要玩家就在發光足跡 2.4m 內且該足跡位於鏡頭畫面內即可互動
                    if (isThirdPerson && (worldPos - playerPos).sqrMagnitude <= 2.4f * 2.4f)
                    {
                        Vector3 vp = playerCamera.WorldToViewportPoint(worldPos);
                        if (vp.z > 0.1f && vp.x >= 0.08f && vp.x <= 0.92f && vp.y >= 0.05f && vp.y <= 0.92f)
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private bool IsWorldPointNearScreenCenter(Vector3 worldPos, Vector2 screenCenter, float radiusSq, float maxDist)
        {
            Vector3 vp = playerCamera.WorldToViewportPoint(worldPos);
            if (vp.z <= 0.15f || vp.z > maxDist) return false;

            float dx = vp.x - screenCenter.x;
            float dy = vp.y - screenCenter.y;
            return (dx * dx + dy * dy) <= radiusSq;
        }

        private void UpdateCursorUI(bool shouldShow)
        {
            if (cursorGroup == null) return;
            float targetAlpha = shouldShow
                ? (enableGazeActivation ? Mathf.Lerp(0.32f, 0.92f, gazeProgress) : 0.88f)
                : 0f;
            cursorGroup.alpha = Mathf.MoveTowards(cursorGroup.alpha, targetAlpha, Time.deltaTime * 6f);
            if (gazeFillBar != null)
            {
                RectTransform rt = gazeFillBar.rectTransform;
                rt.anchorMax = new Vector2(Mathf.Clamp01(gazeProgress), 1f);
            }
        }

        public void OpenStoryWindow()
        {
            if (isStoryOpen) return;

            isStoryOpen = true;
            EnsureEventSystem();

            if (playerController != null)
                playerController.InputLocked = true;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (storyWindowGroup != null)
            {
                storyWindowGroup.gameObject.SetActive(true);
                storyWindowGroup.alpha = 1f;
                storyWindowGroup.interactable = true;
                storyWindowGroup.blocksRaycasts = true;
            }

            Debug.Log("<color=cyan>[PenroseFootprintPuzzle] 開啟劇情視窗。</color>");
            OnStoryOpened?.Invoke();
        }

        public void CloseStoryWindow()
        {
            if (!isStoryOpen) return;

            isStoryOpen = false;

            if (storyWindowGroup != null)
            {
                storyWindowGroup.alpha = 0f;
                storyWindowGroup.interactable = false;
                storyWindowGroup.blocksRaycasts = false;
                storyWindowGroup.gameObject.SetActive(false);
            }

            if (playerController != null)
                playerController.InputLocked = false;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            OnStoryClosed?.Invoke();
        }

        /// <summary>
        /// 載入存檔時還原「已完成凝視足跡」狀態，避免重複觸發老國王劇情
        /// </summary>
        public void RestoreGazedCompletedState()
        {
            ClearFootprintsOnly();
            isLoopClosed = true;
            hasCompletedGaze = true;
            gazeProgress = 1f;
            glowProgress = 1f;
            UpdateCursorUI(false);
        }

        /// <summary>
        /// 重置足跡與解謎狀態（供測試或重玩關卡使用）
        /// </summary>
        [ContextMenu("Reset Footprints")]
        public void ResetFootprints()
        {
            ClearFootprintsOnly();
            activeCarrotLoopObjects.Clear();
            if (carrotSystem != null) carrotSystem.ResetAllCarrots();
            offStairsTimer = 0f;
            CloseStoryWindow();

            LevelBgmPlayer bgm = FindAnyObjectByType<LevelBgmPlayer>();
            if (bgm != null) bgm.ResetTransitionState();
        }

        private static bool WasLeftClickPressed()
        {
            if (Cursor.lockState != CursorLockMode.Locked) return false;
#if ENABLE_INPUT_SYSTEM
            bool lmb = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            bool eKey = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
            return lmb || eKey;
#else
            return Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.E);
#endif
        }

        private static bool WasCloseStoryKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current == null) return false;
            return Keyboard.current.escapeKey.wasPressedThisFrame ||
                   Keyboard.current.spaceKey.wasPressedThisFrame ||
                   Keyboard.current.enterKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape) ||
                   Input.GetKeyDown(KeyCode.Space) ||
                   Input.GetKeyDown(KeyCode.Return);
#endif
        }

        #endregion

        #region 程式化貼圖、材質與 UI 建立（零手動前置設定）

        private void InitFootprintResources()
        {
            GameObject containerObj = new GameObject("Penrose_Footprints_Container");
            footprintContainer = containerObj.transform;

            quadMesh = BuildHorizontalQuadMesh();

            Texture2D tex = customFootprintTexture != null ? customFootprintTexture : GenerateFootprintTexture(128, 128);

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Unlit/Transparent");

            sharedFootprintMaterial = new Material(shader);
            sharedFootprintMaterial.name = "M_PenroseFootprint_Runtime";
            sharedFootprintMaterial.SetTexture("_BaseMap", tex);
            sharedFootprintMaterial.mainTexture = tex;
            sharedFootprintMaterial.SetColor(BaseColorID, normalFootprintColor);
            sharedFootprintMaterial.SetColor(ColorID, normalFootprintColor);

            // URP Unlit 透明混合設定
            sharedFootprintMaterial.SetFloat("_Surface", 1f);
            sharedFootprintMaterial.SetFloat("_Blend", 0f);
            sharedFootprintMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            sharedFootprintMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            sharedFootprintMaterial.SetInt("_ZWrite", 0);
            sharedFootprintMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            sharedFootprintMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        private static Mesh BuildHorizontalQuadMesh()
        {
            Mesh mesh = new Mesh { name = "FootprintQuad" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f, -0.5f),
                new Vector3(-0.5f, 0f,  0.5f),
                new Vector3( 0.5f, 0f,  0.5f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f)
            };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// 程式生成乾淨的鞋印/足跡輪廓 Alpha 貼圖（朝向 +Z）
        /// </summary>
        private Texture2D GenerateFootprintTexture(int width, int height)
        {
            generatedFootprintTex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            generatedFootprintTex.wrapMode = TextureWrapMode.Clamp;

            Color[] pixels = new Color[width * height];

            for (int y = 0; y < height; y++)
            {
                float v = (y / (float)(height - 1)) * 2f - 1f; // -1 (腳跟) ~ +1 (腳尖)
                for (int x = 0; x < width; x++)
                {
                    float u = (x / (float)(width - 1)) * 2f - 1f;

                    // 前腳掌橢圓
                    float forefoot = EllipseSDF(u - 0.04f, v - 0.34f, 0.44f, 0.50f);
                    // 腳跟橢圓
                    float heel = EllipseSDF(u + 0.06f, v + 0.50f, 0.33f, 0.34f);
                    // 足弓微縮連接
                    float arch = EllipseSDF(u - 0.14f, v - 0.02f, 0.25f, 0.28f);

                    float sdf = Mathf.Min(forefoot, Mathf.Min(heel, arch));
                    float alpha = Mathf.Clamp01(1f - Mathf.InverseLerp(-0.08f, 0.06f, sdf));

                    pixels[y * width + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            generatedFootprintTex.SetPixels(pixels);
            generatedFootprintTex.Apply();
            return generatedFootprintTex;
        }

        private static float EllipseSDF(float x, float y, float rx, float ry)
        {
            float nx = x / rx;
            float ny = y / ry;
            return Mathf.Sqrt(nx * nx + ny * ny) - 1f;
        }

        /// <summary>
        /// 程式生成極簡柔光圓環貼圖（凝視足跡時於中央細微浮現）
        /// </summary>
        private Texture2D GenerateGazeRingTexture(int size)
        {
            generatedCursorTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            generatedCursorTex.wrapMode = TextureWrapMode.Clamp;

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);

                    float ring = Mathf.Clamp01(1f - Mathf.Abs(r - 0.74f) / 0.11f);
                    float dot = Mathf.Clamp01(1f - r / 0.16f) * 0.7f;
                    float alpha = Mathf.Clamp01(Mathf.Max(ring, dot));

                    pixels[y * size + x] = new Color(1f, 0.96f, 0.84f, alpha);
                }
            }

            generatedCursorTex.SetPixels(pixels);
            generatedCursorTex.Apply();
            return generatedCursorTex;
        }

        /// <summary>
        /// 程式生成白色帶黑邊的鼠標指標貼圖（保留備用）
        /// </summary>
        private Texture2D GeneratePointerCursorTexture(int size)
        {
            generatedCursorTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            generatedCursorTex.wrapMode = TextureWrapMode.Clamp;

            Color[] pixels = new Color[size * size];

            // 鼠標三角形頂點（標準化 0~1，左上角為尖端 (0.15, 0.90)）
            Vector2 tip = new Vector2(0.15f, 0.90f);
            Vector2 leftBase = new Vector2(0.15f, 0.20f);
            Vector2 notch = new Vector2(0.36f, 0.38f);
            Vector2 rightWing = new Vector2(0.72f, 0.38f);

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    Vector2 p = new Vector2(u, v);

                    bool inArrow = PointInTriangle(p, tip, leftBase, notch) ||
                                   PointInTriangle(p, tip, notch, rightWing);

                    // 簡易尾柄
                    Vector2 tailA = new Vector2(0.32f, 0.40f);
                    Vector2 tailB = new Vector2(0.46f, 0.12f);
                    bool inTail = DistanceToSegment(p, tailA, tailB) < 0.055f;

                    bool inside = inArrow || inTail;
                    if (inside)
                    {
                        pixels[y * size + x] = new Color(1f, 0.96f, 0.82f, 1f);
                    }
                    else
                    {
                        // 柔和暗色外框讓鼠標在亮背景也清晰可見
                        float dEdge = Mathf.Min(
                            Mathf.Min(DistanceToSegment(p, tip, leftBase), DistanceToSegment(p, leftBase, notch)),
                            Mathf.Min(DistanceToSegment(p, notch, rightWing), DistanceToSegment(p, rightWing, tip))
                        );
                        float outline = Mathf.Clamp01(1f - Mathf.InverseLerp(0.015f, 0.045f, dEdge));
                        pixels[y * size + x] = new Color(0.05f, 0.05f, 0.08f, outline * 0.85f);
                    }
                }
            }

            generatedCursorTex.SetPixels(pixels);
            generatedCursorTex.Apply();
            return generatedCursorTex;
        }

        private static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Sign(p, a, b);
            float d2 = Sign(p, b, c);
            float d3 = Sign(p, c, a);
            bool hasNeg = (d1 < 0f) || (d2 < 0f) || (d3 < 0f);
            bool hasPos = (d1 > 0f) || (d2 > 0f) || (d3 > 0f);
            return !(hasNeg && hasPos);
        }

        private static float Sign(Vector2 p1, Vector2 p2, Vector2 p3)
        {
            return (p1.x - p3.x) * (p2.y - p3.y) - (p2.x - p3.x) * (p1.y - p3.y);
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.00001f, ab.sqrMagnitude));
            return Vector2.Distance(p, a + ab * t);
        }

        private void BuildRuntimeUI()
        {
            Font uiFont = LoadChineseFriendlyFont();

            GameObject canvasObj = new GameObject("Penrose_Footprint_UI");
            uiCanvas = canvasObj.AddComponent<Canvas>();
            uiCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            uiCanvas.sortingOrder = 500;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            // --- 1. 畫面中央極簡凝視光環與微弱進度線（無侵入性教學文字） ---
            GameObject cursorRoot = new GameObject("Floating_Cursor_Indicator");
            cursorRoot.transform.SetParent(canvasObj.transform, false);
            RectTransform cursorRootRT = cursorRoot.AddComponent<RectTransform>();
            cursorRootRT.anchorMin = new Vector2(0.5f, 0.5f);
            cursorRootRT.anchorMax = new Vector2(0.5f, 0.5f);
            cursorRootRT.sizeDelta = new Vector2(180f, 90f);

            cursorGroup = cursorRoot.AddComponent<CanvasGroup>();
            cursorGroup.alpha = 0f;
            cursorGroup.interactable = false;
            cursorGroup.blocksRaycasts = false;

            GameObject pointerObj = new GameObject("GazeRingIcon");
            pointerObj.transform.SetParent(cursorRoot.transform, false);
            RawImage pointerImg = pointerObj.AddComponent<RawImage>();
            pointerImg.texture = GenerateGazeRingTexture(64);
            pointerImg.color = new Color(1f, 0.94f, 0.78f, 0.85f);
            RectTransform pointerRT = pointerObj.GetComponent<RectTransform>();
            pointerRT.anchorMin = new Vector2(0.5f, 0.5f);
            pointerRT.anchorMax = new Vector2(0.5f, 0.5f);
            pointerRT.anchoredPosition = Vector2.zero;
            pointerRT.sizeDelta = new Vector2(34f, 34f);

            if (!string.IsNullOrEmpty(hoverPromptText))
            {
                GameObject promptObj = new GameObject("PromptText");
                promptObj.transform.SetParent(cursorRoot.transform, false);
                Text promptTxt = promptObj.AddComponent<Text>();
                promptTxt.font = uiFont;
                promptTxt.text = hoverPromptText;
                promptTxt.fontSize = 20;
                promptTxt.alignment = TextAnchor.MiddleCenter;
                promptTxt.color = new Color(1f, 0.94f, 0.76f, 0.9f);

                Outline outline = promptObj.AddComponent<Outline>();
                outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
                outline.effectDistance = new Vector2(1.5f, -1.5f);

                RectTransform promptRT = promptObj.GetComponent<RectTransform>();
                promptRT.anchorMin = new Vector2(0.5f, 0.5f);
                promptRT.anchorMax = new Vector2(0.5f, 0.5f);
                promptRT.anchoredPosition = new Vector2(0f, -34f);
                promptRT.sizeDelta = new Vector2(320f, 32f);
            }

            // 僅在啟用自動凝視充能時才顯示底部細進度條；主動點擊模式維持純淨圓環游標
            if (enableGazeActivation)
            {
                GameObject gazeBgObj = new GameObject("GazeBarBg");
                gazeBgObj.transform.SetParent(cursorRoot.transform, false);
                Image gazeBgImg = gazeBgObj.AddComponent<Image>();
                gazeBgImg.color = new Color(1f, 1f, 1f, 0.16f);
                RectTransform gazeBgRT = gazeBgObj.GetComponent<RectTransform>();
                gazeBgRT.anchorMin = new Vector2(0.5f, 0.5f);
                gazeBgRT.anchorMax = new Vector2(0.5f, 0.5f);
                gazeBgRT.anchoredPosition = new Vector2(0f, -28f);
                gazeBgRT.sizeDelta = new Vector2(64f, 3f);

                GameObject gazeFillObj = new GameObject("GazeBarFill");
                gazeFillObj.transform.SetParent(gazeBgObj.transform, false);
                gazeFillBar = gazeFillObj.AddComponent<Image>();
                gazeFillBar.color = new Color(1.0f, 0.92f, 0.65f, 0.95f);
                RectTransform gazeFillRT = gazeFillObj.GetComponent<RectTransform>();
                gazeFillRT.anchorMin = new Vector2(0f, 0f);
                gazeFillRT.anchorMax = new Vector2(0f, 1f);
                gazeFillRT.offsetMin = Vector2.zero;
                gazeFillRT.offsetMax = Vector2.zero;
            }

            // --- 2. 劇情視窗（預設隱藏） ---
            GameObject storyOverlay = new GameObject("Story_Window_Overlay");
            storyOverlay.transform.SetParent(canvasObj.transform, false);
            RectTransform overlayRT = storyOverlay.AddComponent<RectTransform>();
            overlayRT.anchorMin = Vector2.zero;
            overlayRT.anchorMax = Vector2.one;
            overlayRT.sizeDelta = Vector2.zero;

            Image dimBg = storyOverlay.AddComponent<Image>();
            dimBg.color = new Color(0f, 0f, 0f, 0.45f);

            storyWindowGroup = storyOverlay.AddComponent<CanvasGroup>();
            storyWindowGroup.alpha = 0f;
            storyWindowGroup.interactable = false;
            storyWindowGroup.blocksRaycasts = false;

            // 中央/下方劇情卡片
            GameObject panelObj = new GameObject("Story_Panel");
            panelObj.transform.SetParent(storyOverlay.transform, false);
            Image panelImg = panelObj.AddComponent<Image>();
            panelImg.color = new Color(0.08f, 0.09f, 0.13f, 0.92f);

            Outline panelBorder = panelObj.AddComponent<Outline>();
            panelBorder.effectColor = new Color(0.95f, 0.82f, 0.45f, 0.75f);
            panelBorder.effectDistance = new Vector2(2f, -2f);

            RectTransform panelRT = panelObj.GetComponent<RectTransform>();
            panelRT.anchorMin = new Vector2(0.5f, 0.5f);
            panelRT.anchorMax = new Vector2(0.5f, 0.5f);
            panelRT.sizeDelta = new Vector2(820f, 380f);

            // 標題
            GameObject titleObj = new GameObject("TitleText");
            titleObj.transform.SetParent(panelObj.transform, false);
            Text titleTxt = titleObj.AddComponent<Text>();
            titleTxt.font = uiFont;
            titleTxt.text = storyTitle;
            titleTxt.fontSize = 32;
            titleTxt.fontStyle = FontStyle.Bold;
            titleTxt.alignment = TextAnchor.MiddleLeft;
            titleTxt.color = new Color(1f, 0.88f, 0.5f, 1f);
            RectTransform titleRT = titleObj.GetComponent<RectTransform>();
            titleRT.anchorMin = new Vector2(0f, 1f);
            titleRT.anchorMax = new Vector2(1f, 1f);
            titleRT.offsetMin = new Vector2(40f, -80f);
            titleRT.offsetMax = new Vector2(-40f, -24f);

            // 內文
            GameObject bodyObj = new GameObject("BodyText");
            bodyObj.transform.SetParent(panelObj.transform, false);
            Text bodyTxt = bodyObj.AddComponent<Text>();
            bodyTxt.font = uiFont;
            bodyTxt.text = storyContent;
            bodyTxt.fontSize = 24;
            bodyTxt.lineSpacing = 1.35f;
            bodyTxt.alignment = TextAnchor.UpperLeft;
            bodyTxt.color = new Color(0.92f, 0.94f, 0.98f, 1f);
            RectTransform bodyRT = bodyObj.GetComponent<RectTransform>();
            bodyRT.anchorMin = new Vector2(0f, 0f);
            bodyRT.anchorMax = new Vector2(1f, 1f);
            bodyRT.offsetMin = new Vector2(40f, 92f);
            bodyRT.offsetMax = new Vector2(-40f, -92f);

            // 關閉按鈕
            GameObject btnObj = new GameObject("CloseButton");
            btnObj.transform.SetParent(panelObj.transform, false);
            Image btnImg = btnObj.AddComponent<Image>();
            btnImg.color = new Color(0.22f, 0.25f, 0.34f, 1f);

            Button btn = btnObj.AddComponent<Button>();
            ColorBlock colors = btn.colors;
            colors.highlightedColor = new Color(0.35f, 0.39f, 0.52f, 1f);
            colors.pressedColor = new Color(0.16f, 0.18f, 0.25f, 1f);
            btn.colors = colors;
            btn.onClick.AddListener(CloseStoryWindow);

            RectTransform btnRT = btnObj.GetComponent<RectTransform>();
            btnRT.anchorMin = new Vector2(1f, 0f);
            btnRT.anchorMax = new Vector2(1f, 0f);
            btnRT.anchoredPosition = new Vector2(-115f, 44f);
            btnRT.sizeDelta = new Vector2(160f, 48f);

            GameObject btnTextObj = new GameObject("ButtonText");
            btnTextObj.transform.SetParent(btnObj.transform, false);
            Text btnTxt = btnTextObj.AddComponent<Text>();
            btnTxt.font = uiFont;
            btnTxt.text = closeButtonText;
            btnTxt.fontSize = 22;
            btnTxt.alignment = TextAnchor.MiddleCenter;
            btnTxt.color = Color.white;
            RectTransform btnTxtRT = btnTextObj.GetComponent<RectTransform>();
            btnTxtRT.anchorMin = Vector2.zero;
            btnTxtRT.anchorMax = Vector2.one;
            btnTxtRT.sizeDelta = Vector2.zero;

            storyOverlay.SetActive(false);
        }

        private static Font LoadChineseFriendlyFont()
        {
            try
            {
                Font osFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft JhengHei", "Microsoft YaHei", "PingFang TC", "Noto Sans TC", "Arial" },
                    24
                );
                if (osFont != null) return osFont;
            }
            catch
            {
                // 若平台不支援動態 OS 字型，退回內建字型
            }

            Font builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (builtin != null) return builtin;
            return Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        private static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;

            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            esObj.AddComponent<InputSystemUIInputModule>();
#else
            esObj.AddComponent<StandaloneInputModule>();
#endif
        }

        #endregion
    }
}
