using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif
using MiniProject.Audio;
using MiniProject.Player;
using MiniProject.Portals;
using MiniProject.UI;

namespace MiniProject.GameFlow
{
    /// <summary>
    /// 雙場景遊戲總流程與極簡 UI 總控管理器：
    /// - 場景一（BrokenPortalScene）：開頭 Game Menu → 第二幕開場劇情 → 第一關「破碎傳送門」→ 黑屏載入第二關場景。
    /// - 場景二（InfiniteStairsScene）：黑屏淡入 → 第二關「無限階梯」自由探索 → 凝視足跡觸發老國王劇情 →
    ///   空洞緩慢散發微弱光粒 → 跳下空洞進入星際宇宙長墜落並淡出純黑 → 通關文字 → 第三幕身分抉擇與結局。
    /// - 全程維持極簡無劇透介面，不提供多餘解謎提示；隨時按 ESC 可開啟暫停與重新開始選單。
    /// </summary>
    public class GameFlowManager : MonoBehaviour
    {
        public enum SceneRole
        {
            AutoDetect,
            Level1BrokenPortal,
            Level2InfiniteStairs
        }

        public enum GameState
        {
            MainMenu,
            StoryCutscene,
            PlayingLevel1,
            PlayingLevel2,
            Paused,
            Dead,
            VoidFinalePlaying,
            ClearScreen,
            Act3RoleSelect,
            Act3Ending
        }

        [Header("1. 場景角色與跨場景名稱")]
        [SerializeField] private SceneRole sceneRole = SceneRole.AutoDetect;
        [SerializeField] private string level1SceneName = "BrokenPortalScene";
        [SerializeField] private string level2SceneName = "InfiniteStairsScene";

        [Header("2. 場景核心元件參照（留空會自動偵測）")]
        [SerializeField] private PlayerController playerController;
        [SerializeField] private PerspectivePortalTestLogic portalPuzzle;
        [SerializeField] private PenroseFootprintPuzzle footprintPuzzle;
        [SerializeField] private PenroseVoidFinale voidFinale;

        [Header("3. 關卡出生點 Anchor（留空會自動建立/計算）")]
        [SerializeField] private Transform level1SpawnAnchor;
        [SerializeField] private Transform level2SpawnAnchor;

        [Header("4. 開頭選單與劇情設定")]
        [SerializeField] private bool framePortalOnMenu = true;
        [SerializeField] private bool showAct2IntroBeforeLevel1 = true;

        [Header("5. 開發測試 God Keys")]
        [Tooltip("啟用 F1~F5 開發測試快捷鍵（上線前可於 Inspector 取消勾選）")]
        [SerializeField] private bool enableGodKeys = true;
        [Tooltip("高牆裂縫躍出場景墜落時播放的飛越音效（flame.wav）")]
        [SerializeField] private AudioClip wallEscapeFallClip;
        [Tooltip("場景畫面慢慢龜裂並於 5 秒左右徹底碎裂的音效（broken_world.wav）")]
        [SerializeField] private AudioClip brokenWorldClip;

        private class SaveSlotUI
        {
            public Text labelText;
            public Text infoText;
            public Button actionBtn;
            public Text actionBtnText;
            public Button deleteBtn;
        }

        // 跨場景狀態旗標
        private static bool s_skipMenuOnNextLoad = false;
        private static bool s_skipIntroOnNextLoad = false;
        private static bool s_transitioningFromLevel1 = false;
        private static bool s_pendingOldKingStoryAfterCutscene = false;
        private static bool s_hasSavedTransformBeforeOldKingCutscene = false;
        private static Vector3 s_savedPosBeforeOldKingCutscene = Vector3.zero;
        private static Quaternion s_savedRotBeforeOldKingCutscene = Quaternion.identity;
        private static float s_savedYawBeforeOldKingCutscene = 0f;
        private static float s_savedPitchBeforeOldKingCutscene = 0f;
        private static bool s_launchingOldKingCutscene = false;

        /// <summary>
        /// Called by EndingCutsceneDirector right before returning to InfiniteStairsScene
        /// so the player seamlessly fades back in and reads the Old King truth story text.
        /// </summary>
        public static void MarkOldKingStoryPendingAfterCutscene()
        {
            s_pendingOldKingStoryAfterCutscene = true;
            s_launchingOldKingCutscene = false;
        }
        private static GameSaveData s_pendingLoadData = null;

        // 執行期狀態
        private SceneRole resolvedRole = SceneRole.Level1BrokenPortal;
        private GameState currentState = GameState.MainMenu;
        private GameState stateBeforePause = GameState.PlayingLevel1;
        private Vector3 initialPlayerPos;
        private float menuCameraBaseYaw;

        // 劇情頁狀態
        private StoryPage[] activeStoryPages;
        private int activeStoryPageIndex = 0;
        private Action onStorySequenceComplete;
        private bool storyCanSkip = true;

        // Runtime UI 參照
        private Canvas masterCanvas;
        private Font uiFont;

        // 各介面面板
        private GameObject mainMenuPanel;
        private GameObject controlsPanel;
        private GameObject pausePanel;
        private GameObject saveLoadPanel;
        private GameObject deathPanel;
        private GameObject hudPanel;
        private GameObject storyPanel;
        private GameObject clearScreenPanel;
        private GameObject kingModeRow;
        private GameObject kingNotReadyPanel;
        private RectTransform kingNotReadyCardRT;

        // 存檔 / 載入 / 死亡畫面 UI 元件
        private Button mainMenuLoadBtn;
        private Button pauseSaveBtn;
        private Button pauseLoadBtn;
        private Button deathLoadBtn;
        private RectTransform deathCardRT;
        private RectTransform saveLoadCardRT;
        private Text saveLoadTitleText;
        private Text saveLoadFeedbackText;
        private SaveSlotUI[] saveSlotUIs;
        private bool saveLoadIsSaveMode = false;
        private int saveLoadReturnTarget = 0; // 0 = MainMenu, 1 = Pause, 2 = Death

        // 極簡 HUD
        private GameObject crosshairObj;

        // 劇情視窗元素
        private RectTransform storyCardRT;
        private Text storyChapterTagText;
        private Text storyTitleText;
        private Text storyBodyText;
        private Text storyPageIndicatorText;
        private Text storyNextBtnText;
        private GameObject storyFooterNormalRow;
        private GameObject storySkipBtnObj;
        private GameObject storyEndButtonsContainer;

        // 通關畫面元素
        private CanvasGroup clearScreenGroup;
        private RectTransform clearContentRT;
        private Text clearChapterText;
        private Text clearTitleText;
        private Text clearBodyText;
        private Coroutine clearFadeCoroutine;

        private bool controlsOpenedFromPause = false;

        public GameState CurrentState => currentState;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrapIfMissing()
        {
            string activeName = SceneManager.GetActiveScene().name;
            if (activeName != "BrokenPortalScene" && activeName != "InfiniteStairsScene") return;

            if (FindAnyObjectByType<GameFlowManager>() != null) return;
            if (FindAnyObjectByType<PlayerController>() == null) return;

            GameObject go = new GameObject("Game_Flow_Manager");
            go.AddComponent<GameFlowManager>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticFlags()
        {
            s_skipMenuOnNextLoad = false;
            s_skipIntroOnNextLoad = false;
            s_transitioningFromLevel1 = false;
            s_pendingLoadData = null;
        }

        /// <summary>
        /// Called by Level 1 / BossArena exit portals when transitioning directly into the Broken Portal level (BrokenPortalScene)
        /// so gameplay continues seamlessly without re-showing the title menu.
        /// </summary>
        public static void SkipMainMenuOnNextSceneLoad()
        {
            s_skipMenuOnNextLoad = true;
        }

        public static void ResumeGameplayDirectlyOnNextSceneLoad()
        {
            s_skipMenuOnNextLoad = true;
            s_skipIntroOnNextLoad = true;
        }

        private void Awake()
        {
            Time.timeScale = 1f;
            ResolveSceneReferences();
            ResolveSceneRole();
            EnsurePlayerCameraExclusive();

            if (playerController != null)
            {
                playerController.AllowEscapeCursorToggle = false;
                playerController.InputLocked = true;
                initialPlayerPos = playerController.transform.position;
            }
        }

        private void Start()
        {
            ResolveSceneReferences();
            ResolveSceneRole();
            EnsurePlayerCameraExclusive();
            SetupAnchorsAndLevelLinks();
            SubscribePuzzleEvents();
            EnsureEventSystem();
            BuildAllUI();

            if (s_pendingLoadData != null)
            {
                GameSaveData loaded = s_pendingLoadData;
                s_pendingLoadData = null;
                ApplyLoadedSaveData(loaded);
            }
            else if (resolvedRole == SceneRole.Level2InfiniteStairs)
            {
                EnterLevel2Scene();
            }
            else if (s_skipMenuOnNextLoad)
            {
                s_skipMenuOnNextLoad = false;
                bool playIntro = showAct2IntroBeforeLevel1 && !s_skipIntroOnNextLoad;
                s_skipIntroOnNextLoad = false;
                BeginNewGameFlow(playIntro);
            }
            else
            {
                EnterMainMenu();
            }
        }

        private void OnDestroy()
        {
            UnsubscribePuzzleEvents();
            if (masterCanvas != null) Destroy(masterCanvas.gameObject);
        }

        private void Update()
        {
            HandleEscapeKey();
            HandleStoryHotkeys();
            HandleGodKeys();
            UpdateMainMenuCameraDrift();
            UpdateMinimalCrosshair();
            MonitorDungeonBoundsAndEasterEgg();
        }

        #region 場景角色與元件串接

        private void ResolveSceneReferences()
        {
            if (playerController == null)
                playerController = FindAnyObjectByType<PlayerController>();

            if (portalPuzzle == null)
                portalPuzzle = FindAnyObjectByType<PerspectivePortalTestLogic>();

            if (footprintPuzzle == null)
                footprintPuzzle = FindAnyObjectByType<PenroseFootprintPuzzle>();

            if (voidFinale == null)
                voidFinale = FindAnyObjectByType<PenroseVoidFinale>();
        }

        private void ResolveSceneRole()
        {
            if (sceneRole != SceneRole.AutoDetect)
            {
                resolvedRole = sceneRole;
                return;
            }

            if (footprintPuzzle != null && portalPuzzle == null)
            {
                resolvedRole = SceneRole.Level2InfiniteStairs;
            }
            else if (SceneManager.GetActiveScene().name.Equals(level2SceneName, StringComparison.OrdinalIgnoreCase))
            {
                resolvedRole = SceneRole.Level2InfiniteStairs;
            }
            else
            {
                resolvedRole = SceneRole.Level1BrokenPortal;
            }
        }

        private void SetupAnchorsAndLevelLinks()
        {
            if (resolvedRole == SceneRole.Level1BrokenPortal)
            {
                if (level1SpawnAnchor == null)
                {
                    GameObject existingL1 = GameObject.Find("Level1_Start_Anchor");
                    if (existingL1 != null)
                    {
                        level1SpawnAnchor = existingL1.transform;
                    }
                    else
                    {
                        GameObject l1Obj = new GameObject("Level1_Start_Anchor");
                        l1Obj.transform.position = initialPlayerPos;
                        l1Obj.transform.rotation = ComputeLookAtPortalRotation(initialPlayerPos);
                        level1SpawnAnchor = l1Obj.transform;
                    }
                }

                // 第一關傳送門啟用後直接切換至獨立的第二關場景
                if (portalPuzzle != null && !string.IsNullOrEmpty(level2SceneName))
                {
                    portalPuzzle.targetSceneName = level2SceneName;
                }

                // 第一關亦啟用 PenroseVoidFinale（僅供牆外墜亡與隱藏彩蛋牆星際穿越呼叫）
                if (voidFinale == null)
                {
                    GameObject voidObj = new GameObject("Level1_Void_Finale");
                    voidFinale = voidObj.AddComponent<PenroseVoidFinale>();
                }
                voidFinale.SetExternalTriggerOnly(true);
                voidFinale.SetSafeRespawnAnchor(level1SpawnAnchor);
            }
            else
            {
                // 第二關出生點設於 Penrose_Stair/floor 中間轉角平台（上下皆無傳送點干擾，
                // 往前走上 stair2 往上循環，往左走下 stair 往下循環，兩方向皆為無縫無限階梯）
                Vector3 safeFloorPos = ComputeSafePenroseLandingSpawn("floor", new Vector3(-15.034f, 7.50f, -39.260f));
                if (level2SpawnAnchor == null)
                {
                    GameObject existingL2 = GameObject.Find("Level2_Penrose_SpawnAnchor");
                    if (existingL2 != null)
                    {
                        level2SpawnAnchor = existingL2.transform;
                    }
                    else
                    {
                        GameObject l2Obj = new GameObject("Level2_Penrose_SpawnAnchor");
                        l2Obj.transform.position = safeFloorPos;
                        l2Obj.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                        level2SpawnAnchor = l2Obj.transform;
                    }
                }
                else
                {
                    level2SpawnAnchor.position = safeFloorPos;
                    level2SpawnAnchor.rotation = Quaternion.Euler(0f, 90f, 0f);
                }

                EnsureBidirectionalPenroseTeleporters();

                if (footprintPuzzle != null)
                {
                    footprintPuzzle.UseExternalStoryHandler = true;
                }

                if (voidFinale == null)
                {
                    GameObject voidObj = new GameObject("Penrose_Central_Void");
                    voidFinale = voidObj.AddComponent<PenroseVoidFinale>();
                }
                voidFinale.SetSafeRespawnAnchor(level2SpawnAnchor);
            }
        }

        /// <summary>
        /// 確保潘洛斯無限階梯支援雙向（往上與往下）無縫循環：
        /// - 往上走：Penrose_Stair/floor3 → Penrose_Stair/floor0 (-90°)
        /// - 往下走：Penrose_Stair/floor0 → Penrose_Stair/floor3 (+90°)
        /// - 折返保險：Penrose_Stair_base/floor3 → Penrose_Stair/floor3 (0°)、
        ///             Penrose_Stair_base (1)/floor0 → Penrose_Stair/floor0 (0°)
        /// 讓玩家無論選擇往上、往下或中途回頭，上下永遠有一層完整階梯，呈現真實無限循環。
        /// </summary>
        private void EnsureBidirectionalPenroseTeleporters()
        {
            GameObject midStair = GameObject.Find("Penrose_Stair");
            if (midStair == null) return;

            Transform midFloor0 = midStair.transform.Find("floor0");
            Transform midFloor3 = midStair.transform.Find("floor3");
            if (midFloor0 == null || midFloor3 == null) return;

            // 1. 往上走循環：floor3 -> floor0 (-90°)
            PenroseStairTeleporter upTp = midFloor3.GetComponent<PenroseStairTeleporter>();
            if (upTp == null)
            {
                upTp = midFloor3.gameObject.AddComponent<PenroseStairTeleporter>();
                upTp.Configure(midFloor0, -90f, 2.0f);
            }

            // 2. 往下走循環：floor0 -> floor3 (+90°)
            PenroseStairTeleporter downTp = midFloor0.GetComponent<PenroseStairTeleporter>();
            if (downTp == null)
            {
                downTp = midFloor0.gameObject.AddComponent<PenroseStairTeleporter>();
                downTp.Configure(midFloor3, 90f, 2.0f);
            }

            // 3. 下層折返安全網：Penrose_Stair_base/floor3 -> Penrose_Stair/floor3 (0°)
            GameObject lowerStair = GameObject.Find("Penrose_Stair_base");
            if (lowerStair != null)
            {
                Transform lowerFloor3 = lowerStair.transform.Find("floor3");
                if (lowerFloor3 != null && lowerFloor3.GetComponent<PenroseStairTeleporter>() == null)
                {
                    PenroseStairTeleporter lowerCatch = lowerFloor3.gameObject.AddComponent<PenroseStairTeleporter>();
                    lowerCatch.Configure(midFloor3, 0f, 2.0f);
                }
            }

            // 4. 上層折返安全網：Penrose_Stair_base (1)/floor0 -> Penrose_Stair/floor0 (0°)
            GameObject upperStair = GameObject.Find("Penrose_Stair_base (1)");
            if (upperStair != null)
            {
                Transform upperFloor0 = upperStair.transform.Find("floor0");
                if (upperFloor0 != null && upperFloor0.GetComponent<PenroseStairTeleporter>() == null)
                {
                    PenroseStairTeleporter upperCatch = upperFloor0.gameObject.AddComponent<PenroseStairTeleporter>();
                    upperCatch.Configure(midFloor0, 0f, 2.0f);
                }
            }
        }

        private static void RegisterPlayerAtAnyPenroseTeleporter(PlayerController player)
        {
            if (player == null) return;
            PenroseStairTeleporter[] teleporters = FindObjectsByType<PenroseStairTeleporter>(FindObjectsInactive.Exclude);
            for (int i = 0; i < teleporters.Length; i++)
            {
                if (teleporters[i] != null)
                {
                    teleporters[i].RegisterIncomingIfInside(player);
                }
            }
        }

        private Quaternion ComputeLookAtPortalRotation(Vector3 fromPos)
        {
            if (portalPuzzle != null)
            {
                Vector3 dir = portalPuzzle.transform.position - fromPos;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                {
                    return Quaternion.LookRotation(dir.normalized, Vector3.up);
                }
            }
            return Quaternion.Euler(0f, 175f, 0f);
        }

        private Vector3 ComputeSafePenroseLandingSpawn(string floorChildName, Vector3 fallbackPos)
        {
            GameObject stairRoot = GameObject.Find("Penrose_Stair");
            if (stairRoot != null)
            {
                Transform floorT = stairRoot.transform.Find(floorChildName);
                if (floorT != null)
                {
                    Collider col = floorT.GetComponentInChildren<Collider>();
                    if (col != null)
                    {
                        Bounds b = col.bounds;
                        return new Vector3(b.center.x, b.max.y + 0.18f, b.center.z);
                    }
                    return floorT.position + Vector3.up * 0.85f;
                }
            }
            return fallbackPos;
        }

        private void SubscribePuzzleEvents()
        {
            if (portalPuzzle != null)
            {
                portalPuzzle.OnPortalClicked.AddListener(HandleLevel1PortalClicked);
            }

            if (footprintPuzzle != null)
            {
                footprintPuzzle.OnGazeTruthTriggered += HandleFootprintGazeTruthTriggered;
            }

            if (voidFinale != null)
            {
                voidFinale.OnPrematureVoidFall += HandlePrematureVoidDeath;
                voidFinale.OnVoidPlungeStarted += HandleVoidPlungeStarted;
                voidFinale.OnVoidBlackoutFinished += HandleVoidBlackoutFinished;
            }
        }

        private void UnsubscribePuzzleEvents()
        {
            if (portalPuzzle != null)
            {
                portalPuzzle.OnPortalClicked.RemoveListener(HandleLevel1PortalClicked);
            }

            if (footprintPuzzle != null)
            {
                footprintPuzzle.OnGazeTruthTriggered -= HandleFootprintGazeTruthTriggered;
            }

            if (voidFinale != null)
            {
                voidFinale.OnPrematureVoidFall -= HandlePrematureVoidDeath;
                voidFinale.OnVoidPlungeStarted -= HandleVoidPlungeStarted;
                voidFinale.OnVoidBlackoutFinished -= HandleVoidBlackoutFinished;
            }
        }

        #endregion

        #region 關卡事件回呼

        private void HandleLevel1PortalClicked()
        {
            s_transitioningFromLevel1 = true;
            HideAllPanels();
        }

        private void HandleFootprintGazeTruthTriggered()
        {
            // 看到紅蘿蔔並自言自語「……為什麼你在這裡？」3 秒後 → 先播放老國王動畫（Ending_OldKing_Cutscene），
            // 動畫結束後自動切回無限階梯並接上老國王真相劇情文字！
            if (s_launchingOldKingCutscene) return;
            s_launchingOldKingCutscene = true;

            if (playerController != null)
            {
                s_hasSavedTransformBeforeOldKingCutscene = true;
                s_savedPosBeforeOldKingCutscene = playerController.transform.position;
                s_savedRotBeforeOldKingCutscene = playerController.transform.rotation;
                s_savedYawBeforeOldKingCutscene = playerController.transform.eulerAngles.y;
                s_savedPitchBeforeOldKingCutscene = 0f;
                if (playerController.CameraTransform != null)
                {
                    float pitch = playerController.CameraTransform.localEulerAngles.x;
                    if (pitch > 180f) pitch -= 360f;
                    s_savedPitchBeforeOldKingCutscene = pitch;
                }
            }

            StartCoroutine(FadeAndLaunchOldKingCutsceneCoroutine());
        }

        private IEnumerator FadeAndLaunchOldKingCutsceneCoroutine()
        {
            SetGameplayControlActive(false, showCursor: false);
            if (hudPanel != null) hudPanel.SetActive(false);

            // Keep InfiniteStairsScene's active BGM / inspiration track playing seamlessly into Ending_OldKing_Cutscene and back!
            var bgm = FindAnyObjectByType<MiniProject.Audio.LevelBgmPlayer>();
            if (bgm != null)
            {
                bgm.PersistAcrossCutscene("Ending_OldKing_Cutscene", SceneManager.GetActiveScene().name);
            }

            // Fade smoothly to black before entering Ending_OldKing_Cutscene
            CanvasGroup fadeCg = null;
            GameObject fadeGo = GameObject.Find("Screen_Fade_Overlay");
            if (fadeGo != null) fadeCg = fadeGo.GetComponent<CanvasGroup>();
            if (fadeCg == null && clearScreenGroup != null) fadeCg = clearScreenGroup;

            if (fadeCg != null)
            {
                fadeCg.gameObject.SetActive(true);
                yield return FadeCanvasGroupRoutine(fadeCg, fadeCg.alpha, 1f, 0.75f);
            }
            else
            {
                yield return new WaitForSeconds(0.35f);
            }

            MiniProject.Cutscene.EndingCutsceneDirector.SetReturnToInfiniteStairsForStory(
                true,
                SceneManager.GetActiveScene().name);
            SceneManager.LoadScene("Ending_OldKing_Cutscene");
        }

        private void ShowOldKingTruthStoryAfterCutscene()
        {
            OpenStorySequence(
                StoryContentData.OldKingTruthPages,
                canSkip: true,
                onComplete: () =>
                {
                    currentState = GameState.PlayingLevel2;
                    if (voidFinale != null)
                    {
                        voidFinale.UnlockVoid();
                    }
                    if (hudPanel != null) hudPanel.SetActive(true);
                    SetGameplayControlActive(true);
                }
            );
        }

        private void HandlePrematureVoidDeath()
        {
            ShowDeathScreen();
        }

        private void ShowDeathScreen()
        {
            currentState = GameState.Dead;
            Time.timeScale = 1f;
            SetGameplayControlActive(false, showCursor: true);
            HideAllPanels();
            RefreshMenuSaveLoadButtons();

            if (deathPanel != null)
            {
                deathPanel.SetActive(true);
                RebuildCardLayout(deathCardRT);
            }
        }

        private void HandleVoidPlungeStarted()
        {
            currentState = GameState.VoidFinalePlaying;
            HideAllPanels();
            // 保持游標鎖定隱藏，讓玩家在墜落前半段仍可自然轉動視角觀察遠去的階梯與星空
            if (playerController != null)
            {
                playerController.InputLocked = true;
                playerController.SetCursorLocked(true);
            }
        }

        private void HandleVoidBlackoutFinished()
        {
            // 從 Level 2-2 墜落動畫黑屏直接無縫淡入渾天儀場景，不跳出通關 Game UI
            EnterAltarAfterLevel2(keepBlackoutUntilLoad: true);
        }

        #endregion

        #region 核心流程切換（主選單 / 關卡一 / 關卡二 / 暫停 / 重啟 / 通關 / 第三幕）

        public void EnterMainMenu()
        {
            Time.timeScale = 1f;
            ClearPersistentScreenFade();
            ScreenShatterEffect.ClearActiveOverlay();
            LevelBgmPlayer bgm = FindAnyObjectByType<LevelBgmPlayer>();
            if (bgm != null && !bgm.IsPlayingAny) bgm.StartBgm();
            currentState = GameState.MainMenu;

            if (portalPuzzle != null) portalPuzzle.ResetPuzzleState();
            if (voidFinale != null) voidFinale.ResetVoidState();

            if (playerController != null && level1SpawnAnchor != null)
            {
                Quaternion rot = framePortalOnMenu
                    ? ComputeLookAtPortalRotation(level1SpawnAnchor.position)
                    : level1SpawnAnchor.rotation;
                playerController.Teleport(level1SpawnAnchor.position, rot);
                playerController.SetLookAngles(rot.eulerAngles.y, -4f);
                menuCameraBaseYaw = rot.eulerAngles.y;
            }

            SetGameplayControlActive(false, showCursor: true);
            HideAllPanels();
            RefreshMenuSaveLoadButtons();
            if (kingModeRow != null)
            {
                kingModeRow.SetActive(GameProgressState.KingModeUnlocked);
            }
            if (mainMenuPanel != null)
            {
                mainMenuPanel.SetActive(true);
                RebuildCardLayout(mainMenuPanel.transform.Find("Menu_Card"));
            }
        }

        public void OnStartGameButtonClicked()
        {
            // Both before Level 1 (spawns on SE Small Island -> sail boat to central portal -> Level1_Main)
            // and before Level 2 (TailSetToShort == true, spawns on Central Island -> portal -> BrokenPortalScene Level 2-1)
            // begin in RabbitKingdom_Night!
            CleanupBeforeSceneReload();
            SceneManager.LoadScene("RabbitKingdom_Night");
        }

        private void ShowKingNotReadyPopup()
        {
            if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
            if (kingNotReadyPanel != null)
            {
                kingNotReadyPanel.SetActive(true);
                RebuildCardLayout(kingNotReadyCardRT);
            }
        }

        private void CloseKingNotReadyPopup()
        {
            if (kingNotReadyPanel != null) kingNotReadyPanel.SetActive(false);
            if (mainMenuPanel != null)
            {
                mainMenuPanel.SetActive(true);
                RebuildCardLayout(mainMenuPanel.transform.Find("Menu_Card"));
            }
        }

        private void BeginNewGameFlow(bool playIntro)
        {
            Time.timeScale = 1f;
            ClearPersistentScreenFade();
            ScreenShatterEffect.ClearActiveOverlay();

            if (portalPuzzle != null)
            {
                portalPuzzle.ResetPuzzleState();
                portalPuzzle.PuzzleEnabled = true;
            }
            if (voidFinale != null) voidFinale.ResetVoidState();

            if (playerController != null && level1SpawnAnchor != null)
            {
                Quaternion rot = ComputeLookAtPortalRotation(level1SpawnAnchor.position);
                playerController.Teleport(level1SpawnAnchor.position, rot);
                playerController.SetLookAngles(rot.eulerAngles.y, 0f);
            }

            if (playIntro)
            {
                OpenStorySequence(
                    StoryContentData.Act2IntroPages,
                    canSkip: true,
                    onComplete: StartLevel1Gameplay
                );
            }
            else
            {
                StartLevel1Gameplay();
            }
        }

        private void StartLevel1Gameplay()
        {
            currentState = GameState.PlayingLevel1;
            HideAllPanels();
            if (hudPanel != null) hudPanel.SetActive(true);
            SetGameplayControlActive(true);
        }

        private void EnterLevel2Scene()
        {
            Time.timeScale = 1f;
            currentState = GameState.PlayingLevel2;

            if (footprintPuzzle != null) footprintPuzzle.ResetFootprints();
            if (voidFinale != null) voidFinale.ResetVoidState();

            bool returningFromOldKing = s_pendingOldKingStoryAfterCutscene;
            s_pendingOldKingStoryAfterCutscene = false;

            if (returningFromOldKing && playerController != null && s_hasSavedTransformBeforeOldKingCutscene)
            {
                s_hasSavedTransformBeforeOldKingCutscene = false;
                playerController.Teleport(s_savedPosBeforeOldKingCutscene, s_savedRotBeforeOldKingCutscene);
                playerController.SetLookAngles(s_savedYawBeforeOldKingCutscene, s_savedPitchBeforeOldKingCutscene);
            }
            else if (playerController != null && level2SpawnAnchor != null)
            {
                playerController.Teleport(level2SpawnAnchor.position, level2SpawnAnchor.rotation);
                playerController.SetLookAngles(level2SpawnAnchor.eulerAngles.y, 0f);
            }

            HideAllPanels();
            if (hudPanel != null) hudPanel.SetActive(true);

            bool cameFromLevel1 = s_transitioningFromLevel1;
            s_transitioningFromLevel1 = false;

            if (returningFromOldKing)
            {
                StartCoroutine(FadeInAndShowOldKingStoryCoroutine());
            }
            else if (cameFromLevel1)
            {
                StartCoroutine(FadeInFromLevel1BlackoutCoroutine());
            }
            else
            {
                ClearPersistentScreenFade();
                SetGameplayControlActive(true);
            }
        }

        private IEnumerator FadeInAndShowOldKingStoryCoroutine()
        {
            SetGameplayControlActive(false, showCursor: false);
            if (hudPanel != null) hudPanel.SetActive(false);

            GameObject fadeGo = GameObject.Find("Screen_Fade_Overlay");
            CanvasGroup cg = fadeGo != null ? fadeGo.GetComponent<CanvasGroup>() : null;
            if (cg != null && cg.alpha > 0.01f)
            {
                yield return new WaitForSeconds(0.12f);
                yield return FadeCanvasGroupRoutine(cg, cg.alpha, 0f, 0.70f);
            }

            ShowOldKingTruthStoryAfterCutscene();
        }

        private IEnumerator FadeInFromLevel1BlackoutCoroutine()
        {
            SetGameplayControlActive(false, showCursor: false);

            GameObject fadeOverlay = GameObject.Find("Screen_Fade_Overlay");
            CanvasGroup cg = fadeOverlay != null ? fadeOverlay.GetComponent<CanvasGroup>() : null;

            if (cg != null && cg.alpha > 0.01f)
            {
                yield return new WaitForSeconds(0.18f);
                yield return FadeCanvasGroupRoutine(cg, cg.alpha, 0f, 0.95f);
            }

            SetGameplayControlActive(true);
        }

        public void TogglePauseMenu()
        {
            if (currentState == GameState.Paused)
            {
                ResumeGame();
            }
            else if (CanPauseInCurrentState())
            {
                PauseGame();
            }
        }

        private bool CanPauseInCurrentState()
        {
            return currentState == GameState.PlayingLevel1 ||
                   currentState == GameState.PlayingLevel2 ||
                   currentState == GameState.StoryCutscene;
        }

        public void PauseGame()
        {
            if (currentState == GameState.Paused) return;

            stateBeforePause = currentState;
            currentState = GameState.Paused;
            Time.timeScale = 0f;

            SetGameplayControlActive(false, showCursor: true);
            if (controlsPanel != null) controlsPanel.SetActive(false);
            if (saveLoadPanel != null) saveLoadPanel.SetActive(false);
            RefreshMenuSaveLoadButtons();
            if (pausePanel != null)
            {
                pausePanel.SetActive(true);
                RebuildCardLayout(pausePanel.transform.Find("Pause_Box"));
            }
        }

        public void ResumeGame()
        {
            if (currentState != GameState.Paused) return;

            Time.timeScale = 1f;
            if (pausePanel != null) pausePanel.SetActive(false);
            if (controlsPanel != null) controlsPanel.SetActive(false);
            if (saveLoadPanel != null) saveLoadPanel.SetActive(false);

            currentState = stateBeforePause;
            if (currentState == GameState.StoryCutscene)
            {
                SetGameplayControlActive(false, showCursor: true);
            }
            else
            {
                if (hudPanel != null) hudPanel.SetActive(true);
                SetGameplayControlActive(true);
            }
        }

        public void RestartCurrentLevel()
        {
            Time.timeScale = 1f;
            ScreenShatterEffect.ClearActiveOverlay();
            LevelBgmPlayer bgm = FindAnyObjectByType<LevelBgmPlayer>();
            if (bgm != null && !bgm.IsPlayingAny) bgm.StartBgm();
            if (pausePanel != null) pausePanel.SetActive(false);
            if (controlsPanel != null) controlsPanel.SetActive(false);

            if (resolvedRole == SceneRole.Level1BrokenPortal)
            {
                CarrotMarkerSystem.ActiveInstance?.ResetAllCarrots();
                if (voidFinale != null) voidFinale.ResetVoidState();
                if (portalPuzzle != null)
                {
                    portalPuzzle.ResetPuzzleState();
                    portalPuzzle.PuzzleEnabled = true;
                }
                if (playerController != null && level1SpawnAnchor != null)
                {
                    Quaternion rot = ComputeLookAtPortalRotation(level1SpawnAnchor.position);
                    playerController.Teleport(level1SpawnAnchor.position, rot);
                    playerController.SetLookAngles(rot.eulerAngles.y, 0f);
                }
                StartLevel1Gameplay();
            }
            else
            {
                if (footprintPuzzle != null) footprintPuzzle.ResetFootprints();
                if (voidFinale != null) voidFinale.ResetVoidState();
                if (playerController != null && level2SpawnAnchor != null)
                {
                    playerController.Teleport(level2SpawnAnchor.position, level2SpawnAnchor.rotation);
                    playerController.SetLookAngles(level2SpawnAnchor.eulerAngles.y, 0f);
                }

                currentState = GameState.PlayingLevel2;
                HideAllPanels();
                if (hudPanel != null) hudPanel.SetActive(true);
                SetGameplayControlActive(true);
            }
        }

        public void RestartEntireGame()
        {
            CleanupBeforeSceneReload();
            s_skipMenuOnNextLoad = true;
            s_transitioningFromLevel1 = false;
            LoadLevel1Scene();
        }

        public void ReturnToMainMenuWithReload()
        {
            CleanupBeforeSceneReload();
            s_skipMenuOnNextLoad = false;
            s_skipIntroOnNextLoad = false;
            s_transitioningFromLevel1 = false;
            GameProgressState.RecordCurrentPlayableScene(SceneManager.GetActiveScene().name);
            SceneManager.LoadScene("TitleScene");
        }

        private void LoadLevel1Scene()
        {
            if (!string.IsNullOrEmpty(level1SceneName))
            {
                SceneManager.LoadScene(level1SceneName);
            }
            else
            {
                SceneManager.LoadScene(0);
            }
        }

        private void CleanupBeforeSceneReload()
        {
            Time.timeScale = 1f;
            if (portalPuzzle != null) portalPuzzle.ClearFadeOverlay();
            if (voidFinale != null) voidFinale.ClearBlackoutOverlay();
            ClearPersistentScreenFade();
        }

        private static void ClearPersistentScreenFade()
        {
            GameObject fadeOverlay = GameObject.Find("Screen_Fade_Overlay");
            if (fadeOverlay != null)
            {
                CanvasGroup cg = fadeOverlay.GetComponent<CanvasGroup>();
                if (cg != null) cg.alpha = 0f;
            }
        }

        public void QuitGame()
        {
            Time.timeScale = 1f;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        #endregion

        #region 劇情演出、通關畫面與第三幕結局

        private void OpenStorySequence(StoryPage[] pages, bool canSkip, Action onComplete, bool isEndingSequence = false)
        {
            if (pages == null || pages.Length == 0)
            {
                onComplete?.Invoke();
                return;
            }

            activeStoryPages = pages;
            activeStoryPageIndex = 0;
            storyCanSkip = canSkip;
            onStorySequenceComplete = onComplete;

            currentState = isEndingSequence ? GameState.Act3Ending : GameState.StoryCutscene;
            SetGameplayControlActive(false, showCursor: true);
            HideAllPanels();
            if (storyPanel != null) storyPanel.SetActive(true);
            RefreshStoryPageUI();
        }

        private void RefreshStoryPageUI()
        {
            if (activeStoryPages == null || activeStoryPageIndex >= activeStoryPages.Length) return;

            StoryPage page = activeStoryPages[activeStoryPageIndex];
            bool isLastPage = activeStoryPageIndex == activeStoryPages.Length - 1;
            bool isAct3EndingLast = currentState == GameState.Act3Ending && isLastPage;

            if (storyChapterTagText != null) storyChapterTagText.text = page.chapterTag;
            if (storyTitleText != null)
            {
                storyTitleText.text = page.title;
                storyTitleText.fontSize = page.emphasizeHeadline ? 40 : 32;
                storyTitleText.alignment = page.emphasizeHeadline ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            }
            if (storyBodyText != null)
            {
                storyBodyText.text = page.body;
                storyBodyText.alignment = page.emphasizeHeadline ? TextAnchor.UpperCenter : TextAnchor.UpperLeft;
            }
            if (storyPageIndicatorText != null)
            {
                storyPageIndicatorText.text = $"{activeStoryPageIndex + 1} / {activeStoryPages.Length}";
            }

            if (storySkipBtnObj != null)
            {
                storySkipBtnObj.SetActive(storyCanSkip && !isLastPage);
            }
            if (storyFooterNormalRow != null)
            {
                storyFooterNormalRow.SetActive(!isAct3EndingLast);
            }
            if (storyEndButtonsContainer != null)
            {
                storyEndButtonsContainer.SetActive(isAct3EndingLast);
            }
            if (storyNextBtnText != null)
            {
                storyNextBtnText.text = isLastPage ? "繼續" : "下一頁 →";
            }

            if (storyCardRT != null)
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(storyCardRT);
            }
        }

        private void AdvanceStoryPage()
        {
            if (activeStoryPages == null) return;

            if (activeStoryPageIndex < activeStoryPages.Length - 1)
            {
                activeStoryPageIndex++;
                RefreshStoryPageUI();
            }
            else if (currentState != GameState.Act3Ending)
            {
                FinishStorySequence();
            }
        }

        private void SkipStorySequence()
        {
            if (!storyCanSkip) return;
            FinishStorySequence();
        }

        private void FinishStorySequence()
        {
            if (storyPanel != null) storyPanel.SetActive(false);
            Action callback = onStorySequenceComplete;
            activeStoryPages = null;
            onStorySequenceComplete = null;
            callback?.Invoke();
        }

        private void ShowClearScreen()
        {
            currentState = GameState.ClearScreen;
            SetGameplayControlActive(false, showCursor: true);
            HideAllPanels();

            if (clearChapterText != null) clearChapterText.text = StoryContentData.ClearFinaleSummary.chapterTag;
            if (clearTitleText != null) clearTitleText.text = StoryContentData.ClearFinaleSummary.title;
            if (clearBodyText != null) clearBodyText.text = StoryContentData.ClearFinaleSummary.body;

            if (clearScreenPanel != null) clearScreenPanel.SetActive(true);
            if (clearContentRT != null)
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(clearContentRT);
            }
            if (clearFadeCoroutine != null) StopCoroutine(clearFadeCoroutine);
            clearFadeCoroutine = StartCoroutine(FadeCanvasGroupRoutine(clearScreenGroup, 0f, 1f, 1.4f));
        }

        private void EnterAltarAfterLevel2()
        {
            EnterAltarAfterLevel2(keepBlackoutUntilLoad: false);
        }

        private void EnterAltarAfterLevel2(bool keepBlackoutUntilLoad)
        {
            Time.timeScale = 1f;
            if (!keepBlackoutUntilLoad)
            {
                CleanupBeforeSceneReload();
            }
            GameProgressState.Level2Cleared = true;
            GameProgressState.NextAltarVisitStage = AltarVisitStage.Act2_WorldRules;
            GameProgressState.HasExplicitAltarVisitStage = true;
            MiniProject.Altar.ArmillarySphereController.RequestFadeInFromBlack();
            SceneManager.LoadScene("AltarSanctuary");
        }

        #endregion

        #region 輸入與極簡狀態更新

        /// <summary>
        /// 閱讀場景中的符文石碑：以與主線劇情一致的劇情方塊顯示碑文，
        /// 關閉後平滑恢復原本關卡操作與游標鎖定，不影響任何解謎狀態。
        /// </summary>
        public void ShowRuneStoneInscription(string chapterTag, string title, string body, Action onClosed = null)
        {
            if (currentState != GameState.PlayingLevel1 && currentState != GameState.PlayingLevel2) return;

            GameState returnState = currentState;
            StoryPage[] pages = new[]
            {
                new StoryPage(chapterTag, title, body, emphasizeHeadline: false)
            };

            OpenStorySequence(
                pages,
                canSkip: false,
                onComplete: () =>
                {
                    currentState = returnState;
                    HideAllPanels();
                    if (hudPanel != null) hudPanel.SetActive(true);
                    EnsurePlayerCameraExclusive();
                    SetGameplayControlActive(true, showCursor: false);
                    onClosed?.Invoke();
                });
        }

        /// <summary>
        /// 公開彩蛋接口：由自訂彩蛋觸發區（例如 VoidEasterEggTrigger）呼叫，
        /// 直接執行與「第二關從無限階梯跳下中央空洞」完全相同的星際穿越通關流程。
        /// </summary>
        public void TriggerEasterEggVoidFinale()
        {
            if (voidFinale == null || voidFinale.IsFinaleRunning || voidFinale.IsFinaleCompleted) return;
            if (currentState != GameState.PlayingLevel1 && currentState != GameState.PlayingLevel2) return;

            Debug.Log("<color=cyan>★ [GameFlowManager] 觸發彩蛋！直接進入星際宇宙穿越結局。</color>");
            voidFinale.StartVoidFinale();
        }

        /// <summary>
        /// 隱藏結局：玩家從高牆無碰撞裂縫躍出場景時，播放全螢幕現實碎裂動畫，
        /// 隨後顯示「破壞了時間循環」的隱藏結局對話。
        /// </summary>
        public void TriggerTimeLoopBreakEnding()
        {
            if (ScreenShatterEffect.IsPlaying) return;
            if (currentState != GameState.PlayingLevel1 && currentState != GameState.PlayingLevel2) return;

            // 先記錄起跳當下的真實垂直速度，再鎖定玩家輸入，讓墜落演出自然延續起跳拋物線
            float launchVy = playerController != null ? playerController.VerticalVelocity.y : 0f;

            // 跳出場景後立即讓原本場景的 BGM 平滑淡出，把聽覺焦點完全留給墜落風聲與世界碎裂音效
            LevelBgmPlayer levelBgm = FindAnyObjectByType<LevelBgmPlayer>();
            if (levelBgm != null) levelBgm.FadeOutAndStop(1.8f);

            currentState = GameState.VoidFinalePlaying;
            HideAllPanels();
            if (playerController != null)
            {
                playerController.InputLocked = true;
                playerController.SetCursorLocked(true);
            }

            Debug.Log("<color=cyan>★ [GameFlowManager] 玩家從高牆裂縫躍出世界！播放墜落 → 場景內鏡頭 → 裂縫 → 碎裂演出並進入「破壞時間循環」對話。</color>");

            Vector3 interiorCamPos = new Vector3(-6.5f, 11.2f, 7.2f);
            Vector3 interiorLookTarget = portalPuzzle != null
                ? portalPuzzle.transform.position + Vector3.up * 3.0f
                : new Vector3(-1.2f, 5.0f, -15.5f);

            ScreenShatterEffect.PlayFallAndShatter(
                playerController,
                interiorCamPos,
                interiorLookTarget,
                fallWhooshClip: wallEscapeFallClip,
                brokenWorldClip: brokenWorldClip,
                onComplete: () =>
                {
                    OpenStorySequence(StoryContentData.HiddenBreakLoopPages, canSkip: false, onComplete: null, isEndingSequence: true);
                },
                initialVerticalVelocity: launchVy);
        }

        /// <summary>
        /// 監控兩關地牢四周牆壁邊界：
        /// 只要角色超出四周牆壁外（或墜出地面邊界），皆觸發與墜樓相同的「墜落身亡」判定；
        /// 若從第一關東牆高處（Wall_E_290 / Wall_E_292 交界）無碰撞裂縫跳出，則觸發「畫面碎裂＋破壞時間循環」隱藏結局。
        /// </summary>
        private void MonitorDungeonBoundsAndEasterEgg()
        {
            if (Time.timeScale <= 0f) return;
            if (currentState != GameState.PlayingLevel1 && currentState != GameState.PlayingLevel2) return;
            if (playerController == null || playerController.InputLocked || voidFinale == null) return;
            if (voidFinale.IsFinaleRunning || voidFinale.IsFinaleCompleted || ScreenShatterEffect.IsPlaying) return;

            Vector3 p = playerController.transform.position;

            if (resolvedRole == SceneRole.Level1BrokenPortal)
            {
                // 優先判斷：從東牆 Wall_E_290 / Wall_E_292 高處裂縫（Z ≈ 10, Y ≈ 16.5~20.5）躍出場景 → 觸發畫面碎裂與破壞時間循環對話！
                bool escapedThroughEastWallCrack =
                    p.x > 26.25f &&
                    p.z >= 7.2f && p.z <= 12.8f &&
                    p.y >= 14.5f;
                if (escapedThroughEastWallCrack)
                {
                    TriggerTimeLoopBreakEnding();
                    return;
                }

                // 其餘超出四周牆壁外（X ∈ [-30, +26], Z ∈ [-34, +30]）或墜出地面邊界 → 觸發墜落身亡判定
                bool outsideLevel1Walls =
                    p.x < -30.45f || p.x > 26.45f ||
                    p.z > 30.45f || p.z < -34.45f ||
                    p.y < -3.0f;
                if (outsideLevel1Walls)
                {
                    Debug.Log("<color=red>[GameFlowManager] 角色超出第一關牆壁邊界，觸發墜落身亡判定。</color>");
                    voidFinale.TriggerVoidDeathFall();
                }
            }
            else if (resolvedRole == SceneRole.Level2InfiniteStairs)
            {
                // 第二關地牢高塔（X ∈ [-17.10, -9.10], Z ∈ [-41.60, -33.60]）牆壁外 → 觸發墜落身亡判定
                bool outsideLevel2Walls =
                    p.x < -17.35f || p.x > -8.85f ||
                    p.z < -41.85f || p.z > -33.35f;
                if (outsideLevel2Walls)
                {
                    Debug.Log("<color=red>[GameFlowManager] 角色超出第二關牆壁邊界，觸發墜落身亡判定。</color>");
                    voidFinale.TriggerVoidDeathFall();
                }
            }
        }

        /// <summary>
        /// 開發測試 God Keys（可於 Inspector 取消勾選 enableGodKeys 關閉）：
        /// - F1：第一關瞬移站上解答平台並自動精準對齊視角（按完直接點左鍵即可進傳送門）
        /// - F2：第一關僅自動對齊解答視角（不移動位置）
        /// - F3：第一關僅瞬移站上解答平台（不改視角，可手動轉滑鼠對齊）
        /// - F4：快速切換第一關 ↔ 第二關
        /// - F5：第一關瞬移至高處可跳出場景的平台（Decoy_SubBranch_1_03 (9) 面向漏風裂縫）；第二關解鎖／觸發星際穿越結局
        /// </summary>
        private void HandleGodKeys()
        {
#if DISABLE_GOD_KEYS
            return;
#else
            if (!enableGodKeys || Time.timeScale <= 0f) return;
            if (currentState != GameState.PlayingLevel1 && currentState != GameState.PlayingLevel2) return;
            if (playerController == null || playerController.InputLocked) return;

            if (WasGodKeyPressed(1))
            {
                GodTeleportToSolutionPlatform(alignView: true, movePosition: true);
            }
            else if (WasGodKeyPressed(2))
            {
                GodTeleportToSolutionPlatform(alignView: true, movePosition: false);
            }
            else if (WasGodKeyPressed(3))
            {
                GodTeleportToSolutionPlatform(alignView: false, movePosition: true);
            }
            else if (WasGodKeyPressed(4))
            {
                GodToggleScene();
            }
            else if (WasGodKeyPressed(5))
            {
                if (resolvedRole == SceneRole.Level1BrokenPortal)
                {
                    GodTeleportToWallEscapePlatform();
                }
                else
                {
                    GodAdvanceVoidFinale();
                }
            }

            if (resolvedRole == SceneRole.Level1BrokenPortal && WasWallEscapeKeyPressed())
            {
                if (currentState == GameState.MainMenu || currentState == GameState.StoryCutscene || currentState == GameState.Paused)
                {
                    Time.timeScale = 1f;
                    StartLevel1Gameplay();
                }
                GodTeleportToWallEscapePlatform();
            }
#endif
        }

        private bool WasWallEscapeKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.pKey.wasPressedThisFrame)
                return true;
#endif
            return Input.GetKeyDown(KeyCode.P);
        }

        private bool WasGodKeyPressed(int fIndex)
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current == null) return false;
            switch (fIndex)
            {
                case 1: return Keyboard.current.f1Key.wasPressedThisFrame;
                case 2: return Keyboard.current.f2Key.wasPressedThisFrame;
                case 3: return Keyboard.current.f3Key.wasPressedThisFrame;
                case 4: return Keyboard.current.f4Key.wasPressedThisFrame;
                case 5: return Keyboard.current.f5Key.wasPressedThisFrame;
                default: return false;
            }
#else
            switch (fIndex)
            {
                case 1: return Input.GetKeyDown(KeyCode.F1);
                case 2: return Input.GetKeyDown(KeyCode.F2);
                case 3: return Input.GetKeyDown(KeyCode.F3);
                case 4: return Input.GetKeyDown(KeyCode.F4);
                case 5: return Input.GetKeyDown(KeyCode.F5);
                default: return false;
            }
#endif
        }

        private void GodTeleportToSolutionPlatform(bool alignView, bool movePosition)
        {
            if (resolvedRole != SceneRole.Level1BrokenPortal)
            {
                Debug.Log("<color=yellow>[GodKey] F1~F3 解答平台對齊快捷鍵僅適用於第一關（破碎傳送門）。</color>");
                return;
            }
            if (portalPuzzle == null || portalPuzzle.solvedViewTarget == null || playerController == null)
            {
                Debug.LogWarning("[GodKey] 找不到 PortalPuzzle 或 solvedViewTarget。");
                return;
            }

            Transform target = portalPuzzle.solvedViewTarget;
            Vector3 fwd = target.forward.normalized;
            float targetYaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            float targetPitch = -Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg;

            if (movePosition)
            {
                Vector3 camOffset = playerController.CameraTransform != null
                    ? playerController.CameraTransform.localPosition
                    : new Vector3(0f, 0.68f, 0f);

                Vector3 destPos = target.position - new Vector3(0f, camOffset.y, 0f);

                // 向下偵測解答平台頂面，確保角色雙腳穩穩站在平台上而不卡進碰撞體
                if (Physics.Raycast(target.position + Vector3.up * 0.25f, Vector3.down, out RaycastHit hit, 4.5f, ~0, QueryTriggerInteraction.Ignore))
                {
                    CharacterController cc = playerController.CharacterController;
                    float feetToCenter = cc != null ? (cc.height * 0.5f - cc.center.y) : 1.0f;
                    float groundedY = hit.point.y + feetToCenter + 0.03f;
                    if (Mathf.Abs(groundedY - destPos.y) <= Mathf.Max(0.85f, portalPuzzle.maxDistanceThreshold * 0.9f))
                    {
                        destPos.y = groundedY;
                    }
                    else
                    {
                        destPos.y = Mathf.Max(destPos.y, groundedY);
                    }
                }

                float useYaw = alignView ? targetYaw : playerController.CurrentYaw;
                float usePitch = alignView ? targetPitch : playerController.CurrentPitch;
                playerController.Teleport(destPos, Quaternion.Euler(0f, useYaw, 0f));
                playerController.SetLookAngles(useYaw, usePitch);
            }
            else if (alignView)
            {
                playerController.SetLookAngles(targetYaw, targetPitch);
            }

            EnsurePlayerCameraExclusive();
            playerController.SetCursorLocked(true);

            string modeLabel = (movePosition && alignView) ? "瞬移站上解答平台 + 自動對齊視角"
                : movePosition ? "瞬移站上解答平台（保留手動視角）"
                : "自動對齊解答視角";
            Debug.Log($"<color=lime>★ [GodKey] {modeLabel} 完成！（Yaw={targetYaw:F1}°, Pitch={targetPitch:F1}°）</color>");
        }

        private void GodToggleScene()
        {
            Time.timeScale = 1f;
            if (resolvedRole == SceneRole.Level1BrokenPortal)
            {
                Debug.Log("<color=lime>★ [GodKey] F4 快速切換至第二關（無限階梯）。</color>");
                s_transitioningFromLevel1 = true;
                SceneManager.LoadScene(level2SceneName);
            }
            else
            {
                Debug.Log("<color=lime>★ [GodKey] F4 快速切換回第一關（破碎傳送門）。</color>");
                s_skipMenuOnNextLoad = true;
                SceneManager.LoadScene(level1SceneName);
            }
        }

        private void GodTeleportToWallEscapePlatform()
        {
            if (playerController == null) return;

            GameObject plat = GameObject.Find("Decoy_SubBranch_1_03 (9)");
            Vector3 topCenter = new Vector3(23.23f, 17.29f, 10.05f);
            if (plat != null)
            {
                BoxCollider box = plat.GetComponent<BoxCollider>();
                if (box != null)
                {
                    Vector3 centerWorld = box.transform.TransformPoint(box.center);
                    float halfH = box.size.y * 0.5f * Mathf.Abs(box.transform.lossyScale.y);
                    topCenter = new Vector3(centerWorld.x, centerWorld.y + halfH, centerWorld.z);
                }
                else
                {
                    Collider col = plat.GetComponentInChildren<Collider>();
                    if (col != null)
                        topCenter = new Vector3(col.bounds.center.x, col.bounds.max.y, col.bounds.center.z);
                    else
                        topCenter = plat.transform.position + Vector3.up * 0.25f;
                }
            }

            CharacterController cc = playerController.CharacterController;
            float bottomOffsetFromRoot = cc != null
                ? (cc.center.y - cc.height * 0.5f - cc.skinWidth) * Mathf.Abs(playerController.transform.lossyScale.y)
                : 0f;

            Vector3 spawnPos = new Vector3(topCenter.x, topCenter.y - bottomOffsetFromRoot + 0.06f, topCenter.z);
            const float faceEastYaw = 90f; // 面向東側 Wall_E_290 / Wall_E_292 漏風裂縫
            playerController.Teleport(spawnPos, Quaternion.Euler(0f, faceEastYaw, 0f));
            playerController.SetLookAngles(faceEastYaw, -4f);
            EnsurePlayerCameraExclusive();
            playerController.SetCursorLocked(true);

            Debug.Log($"<color=lime>★ [GodKey] F5 / P 已瞬移至可跳出場景的高處平台 Decoy_SubBranch_1_03 (9) ({spawnPos:F2})，正對東側漏風裂縫！</color>");
        }

        public void GodAlignLevel1PortalForInstantTransition()
        {
            if (resolvedRole != SceneRole.Level1BrokenPortal) return;
            if (currentState == GameState.MainMenu || currentState == GameState.StoryCutscene || currentState == GameState.Paused)
            {
                Time.timeScale = 1f;
                StartLevel1Gameplay();
            }
            if (portalPuzzle != null) portalPuzzle.PuzzleEnabled = true;
            GodTeleportToSolutionPlatform(alignView: true, movePosition: true);
        }

        public void GodUnlockLevel2VoidForFinalJump()
        {
            if (resolvedRole != SceneRole.Level2InfiniteStairs) return;
            Time.timeScale = 1f;
            HideAllPanels();
            currentState = GameState.PlayingLevel2;
            if (hudPanel != null) hudPanel.SetActive(true);
            SetGameplayControlActive(true);

            if (voidFinale != null)
            {
                voidFinale.UnlockVoid();
            }
        }

        public void GodShowLevel2ClearScreenDirectly()
        {
            if (resolvedRole != SceneRole.Level2InfiniteStairs) return;
            EnterAltarAfterLevel2(keepBlackoutUntilLoad: false);
        }

        private void GodAdvanceVoidFinale()
        {
            if (voidFinale == null) return;

            if (resolvedRole == SceneRole.Level2InfiniteStairs && !voidFinale.IsVoidUnlocked)
            {
                voidFinale.UnlockVoid();
                Debug.Log("<color=lime>★ [GodKey] F5 已直接解鎖第二關中央深淵微光粒子（再按一次 F5 可直接進入星際穿越結局）。</color>");
            }
            else
            {
                Debug.Log("<color=lime>★ [GodKey] F5 直接觸發星際穿越通關演出。</color>");
                voidFinale.StartVoidFinale();
            }
        }

        private void HandleEscapeKey()
        {
            if (!WasEscapePressed()) return;

            if (kingNotReadyPanel != null && kingNotReadyPanel.activeSelf)
            {
                CloseKingNotReadyPopup();
                return;
            }

            if (saveLoadPanel != null && saveLoadPanel.activeSelf)
            {
                CloseSaveLoadPanel();
                return;
            }

            if (controlsPanel != null && controlsPanel.activeSelf)
            {
                CloseControlsPanel();
                return;
            }

            if (currentState == GameState.Paused)
            {
                ResumeGame();
            }
            else if (CanPauseInCurrentState())
            {
                PauseGame();
            }
        }

        private void HandleStoryHotkeys()
        {
            if (currentState != GameState.StoryCutscene && currentState != GameState.Act3Ending) return;

            if (WasAdvanceStoryKeyPressed())
            {
                AdvanceStoryPage();
            }
        }

        private void UpdateMainMenuCameraDrift()
        {
            if (currentState != GameState.MainMenu || playerController == null) return;
            float sway = Mathf.Sin(Time.unscaledTime * 0.35f) * 4.5f;
            float pitchSway = -4f + Mathf.Cos(Time.unscaledTime * 0.25f) * 1.2f;
            playerController.SetLookAngles(menuCameraBaseYaw + sway, pitchSway);
        }

        private void UpdateMinimalCrosshair()
        {
            if (crosshairObj == null) return;

            bool inPlay = currentState == GameState.PlayingLevel1 || currentState == GameState.PlayingLevel2;
            bool cursorLocked = Cursor.lockState == CursorLockMode.Locked;
            bool isAimingGlow = currentState == GameState.PlayingLevel2 &&
                                footprintPuzzle != null &&
                                footprintPuzzle.IsLoopClosed &&
                                !footprintPuzzle.HasCompletedGaze &&
                                (footprintPuzzle.IsAimingAtGlowFootprint || footprintPuzzle.GazeProgress > 0.01f);

            crosshairObj.SetActive(inPlay && cursorLocked && !isAimingGlow);
        }

        private void EnsurePlayerCameraExclusive()
        {
            if (portalPuzzle != null)
            {
                portalPuzzle.DisableImportedReferenceCameras();
            }

            Camera playerCam = null;
            if (playerController != null)
            {
                if (playerController.CameraTransform != null)
                {
                    playerCam = playerController.CameraTransform.GetComponent<Camera>();
                }
                if (playerCam == null)
                {
                    playerCam = playerController.GetComponentInChildren<Camera>(true);
                }
            }

            if (playerCam == null)
            {
                playerCam = Camera.main;
            }

            if (playerCam != null)
            {
                playerCam.enabled = true;
                AudioListener playerListener = playerCam.GetComponent<AudioListener>();
                if (playerListener != null) playerListener.enabled = true;
            }

            // 停用場景中所有非玩家的主相機（例如 portal.fbx 匯入的 Blender 解答相機），避免覆蓋玩家視角
            Camera[] allCameras = FindObjectsByType<Camera>(FindObjectsInactive.Include);
            for (int i = 0; i < allCameras.Length; i++)
            {
                Camera cam = allCameras[i];
                if (cam == null || cam == playerCam) continue;
                if (cam.targetTexture != null) continue; // 保留 RenderTexture 用相機（若有）

                cam.enabled = false;
                AudioListener strayListener = cam.GetComponent<AudioListener>();
                if (strayListener != null) strayListener.enabled = false;
            }
        }

        private void SetGameplayControlActive(bool active, bool showCursor = false)
        {
            if (active)
            {
                Time.timeScale = 1f;
                EnsurePlayerCameraExclusive();
                if (EventSystem.current != null)
                {
                    EventSystem.current.SetSelectedGameObject(null);
                }
            }

            if (playerController != null)
            {
                if (active && playerController.CharacterController != null && !playerController.CharacterController.enabled)
                {
                    playerController.CharacterController.enabled = true;
                }
                playerController.InputLocked = !active;
                playerController.SetCursorLocked(active);
            }
            else
            {
                Cursor.lockState = active ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !active && showCursor;
            }

            if (!active)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = showCursor;
            }
        }

        private void HideAllPanels()
        {
            if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
            if (controlsPanel != null) controlsPanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);
            if (saveLoadPanel != null) saveLoadPanel.SetActive(false);
            if (deathPanel != null) deathPanel.SetActive(false);
            if (hudPanel != null) hudPanel.SetActive(false);
            if (storyPanel != null) storyPanel.SetActive(false);
            if (clearScreenPanel != null) clearScreenPanel.SetActive(false);
            if (kingNotReadyPanel != null) kingNotReadyPanel.SetActive(false);
        }

        #region 存檔與載入流程（支援 3 欄位跨場景存讀）

        private void ApplyLoadedSaveData(GameSaveData data)
        {
            Time.timeScale = 1f;
            s_skipMenuOnNextLoad = false;
            s_transitioningFromLevel1 = false;
            ClearPersistentScreenFade();
            EnsurePlayerCameraExclusive();

            if (playerController != null)
            {
                playerController.Teleport(data.playerPosition, Quaternion.Euler(0f, data.playerYaw, 0f));
                playerController.SetLookAngles(data.playerYaw, data.cameraPitch);
            }

            if (resolvedRole == SceneRole.Level2InfiniteStairs)
            {
                RegisterPlayerAtAnyPenroseTeleporter(playerController);

                if (data.hasGazedFootprints)
                {
                    if (footprintPuzzle != null) footprintPuzzle.RestoreGazedCompletedState();
                    if (voidFinale != null)
                    {
                        voidFinale.ResetVoidState();
                        voidFinale.UnlockVoid();
                    }
                }
                else
                {
                    if (footprintPuzzle != null) footprintPuzzle.ResetFootprints();
                    if (voidFinale != null) voidFinale.ResetVoidState();
                }

                currentState = GameState.PlayingLevel2;
            }
            else
            {
                if (portalPuzzle != null)
                {
                    portalPuzzle.ResetPuzzleState();
                    portalPuzzle.PuzzleEnabled = true;
                }

                currentState = GameState.PlayingLevel1;
            }

            HideAllPanels();
            if (hudPanel != null) hudPanel.SetActive(true);
            SetGameplayControlActive(true);
        }

        public void OpenSaveLoadPanel(bool isSaveMode, bool fromPause, bool fromDeath = false)
        {
            saveLoadIsSaveMode = isSaveMode;
            saveLoadReturnTarget = fromDeath ? 2 : (fromPause ? 1 : 0);

            if (fromDeath && deathPanel != null) deathPanel.SetActive(false);
            else if (fromPause && pausePanel != null) pausePanel.SetActive(false);
            else if (!fromPause && mainMenuPanel != null) mainMenuPanel.SetActive(false);

            if (saveLoadTitleText != null)
            {
                saveLoadTitleText.text = isSaveMode ? "儲 存 進 度" : "載 入 存 檔";
            }
            if (saveLoadFeedbackText != null)
            {
                saveLoadFeedbackText.text = "";
            }

            RefreshSaveLoadPanelUI();

            if (saveLoadPanel != null)
            {
                saveLoadPanel.SetActive(true);
                RebuildCardLayout(saveLoadCardRT);
            }
        }

        public void CloseSaveLoadPanel()
        {
            if (saveLoadPanel != null) saveLoadPanel.SetActive(false);
            RefreshMenuSaveLoadButtons();

            if (saveLoadReturnTarget == 2)
            {
                if (deathPanel != null)
                {
                    deathPanel.SetActive(true);
                    RebuildCardLayout(deathCardRT);
                }
            }
            else if (saveLoadReturnTarget == 1)
            {
                if (pausePanel != null)
                {
                    pausePanel.SetActive(true);
                    RebuildCardLayout(pausePanel.transform.Find("Pause_Box"));
                }
            }
            else
            {
                if (mainMenuPanel != null)
                {
                    mainMenuPanel.SetActive(true);
                    RebuildCardLayout(mainMenuPanel.transform.Find("Menu_Card"));
                }
            }
        }

        private void OnSlotActionClicked(int slotIndex)
        {
            if (saveLoadIsSaveMode)
            {
                if (playerController == null) return;

                int levelNum = resolvedRole == SceneRole.Level2InfiniteStairs ? 2 : 1;
                string activeScene = SceneManager.GetActiveScene().name;
                bool gazed = resolvedRole == SceneRole.Level2InfiniteStairs &&
                             ((voidFinale != null && voidFinale.IsVoidUnlocked) ||
                              (footprintPuzzle != null && footprintPuzzle.HasCompletedGaze));

                GameSaveData data = new GameSaveData
                {
                    sceneName = activeScene,
                    levelNumber = levelNum,
                    locationLabel = levelNum == 1 ? "第一關" : "第二關",
                    playerPosition = playerController.transform.position,
                    playerYaw = playerController.CurrentYaw,
                    cameraPitch = playerController.CurrentPitch,
                    hasGazedFootprints = gazed
                };

                bool ok = GameSaveSystem.SaveSlot(slotIndex, data);
                RefreshSaveLoadPanelUI();
                RefreshMenuSaveLoadButtons();
                if (saveLoadFeedbackText != null)
                {
                    saveLoadFeedbackText.color = ok
                        ? new Color(0.58f, 0.94f, 0.68f, 1f)
                        : new Color(1.0f, 0.55f, 0.55f, 1f);
                    saveLoadFeedbackText.text = ok
                        ? $"已儲存進度至欄位 {slotIndex + 1}"
                        : "存檔失敗，請稍後再試";
                }
                RebuildCardLayout(saveLoadCardRT);
            }
            else
            {
                GameSaveData data = GameSaveSystem.LoadSlot(slotIndex);
                if (data == null) return;

                CleanupBeforeSceneReload();
                s_skipMenuOnNextLoad = false;
                s_transitioningFromLevel1 = false;
                s_pendingLoadData = data;
                SceneManager.LoadScene(data.sceneName);
            }
        }

        private void OnSlotDeleteClicked(int slotIndex)
        {
            if (!GameSaveSystem.DeleteSlot(slotIndex)) return;

            RefreshSaveLoadPanelUI();
            RefreshMenuSaveLoadButtons();
            if (saveLoadFeedbackText != null)
            {
                saveLoadFeedbackText.color = new Color(0.95f, 0.80f, 0.48f, 1f);
                saveLoadFeedbackText.text = $"已刪除欄位 {slotIndex + 1} 的存檔";
            }
            RebuildCardLayout(saveLoadCardRT);
        }

        private void RefreshSaveLoadPanelUI()
        {
            if (saveSlotUIs == null) return;

            for (int i = 0; i < saveSlotUIs.Length; i++)
            {
                SaveSlotUI ui = saveSlotUIs[i];
                if (ui == null) continue;

                GameSaveData data = GameSaveSystem.LoadSlot(i);
                bool hasData = data != null;

                if (ui.labelText != null)
                {
                    ui.labelText.text = $"存檔欄位 {i + 1}";
                }
                if (ui.infoText != null)
                {
                    ui.infoText.text = hasData
                        ? $"{data.locationLabel}   ·   {data.savedTimestamp}"
                        : "（空白欄位）";
                    ui.infoText.color = hasData
                        ? new Color(0.84f, 0.90f, 0.96f, 0.95f)
                        : new Color(0.56f, 0.60f, 0.68f, 0.78f);
                }

                if (ui.actionBtn != null)
                {
                    ui.actionBtn.interactable = saveLoadIsSaveMode || hasData;
                }
                if (ui.actionBtnText != null)
                {
                    ui.actionBtnText.text = saveLoadIsSaveMode ? (hasData ? "覆 寫" : "儲 存") : "載 入";
                }
                if (ui.deleteBtn != null)
                {
                    ui.deleteBtn.gameObject.SetActive(hasData);
                }
            }
        }

        private void RefreshMenuSaveLoadButtons()
        {
            bool hasSave = GameSaveSystem.HasAnySave();

            if (mainMenuLoadBtn != null)
            {
                mainMenuLoadBtn.interactable = hasSave;
            }
            if (pauseLoadBtn != null)
            {
                pauseLoadBtn.interactable = hasSave;
            }
            if (deathLoadBtn != null)
            {
                deathLoadBtn.interactable = hasSave;
            }
            if (pauseSaveBtn != null)
            {
                bool canSave = stateBeforePause == GameState.PlayingLevel1 ||
                               stateBeforePause == GameState.PlayingLevel2;
                pauseSaveBtn.interactable = canSave;
            }
        }

        private static void RebuildCardLayout(Transform target)
        {
            if (target is RectTransform rt)
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            }
        }

        #endregion

        private void OpenControlsPanel(bool fromPause)
        {
            controlsOpenedFromPause = fromPause;
            if (fromPause && pausePanel != null) pausePanel.SetActive(false);
            if (!fromPause && mainMenuPanel != null) mainMenuPanel.SetActive(false);
            if (controlsPanel != null)
            {
                controlsPanel.SetActive(true);
                Transform box = controlsPanel.transform.Find("Controls_Box");
                if (box != null)
                {
                    Canvas.ForceUpdateCanvases();
                    LayoutRebuilder.ForceRebuildLayoutImmediate(box as RectTransform);
                }
            }
        }

        private void CloseControlsPanel()
        {
            if (controlsPanel != null) controlsPanel.SetActive(false);
            if (controlsOpenedFromPause)
            {
                if (pausePanel != null) pausePanel.SetActive(true);
            }
            else
            {
                if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
            }
        }

        private static IEnumerator FadeCanvasGroupRoutine(CanvasGroup group, float from, float to, float duration)
        {
            if (group == null) yield break;
            float elapsed = 0f;
            float safeDuration = Mathf.Max(0.05f, duration);
            group.alpha = from;
            while (elapsed < safeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / safeDuration));
                yield return null;
            }
            group.alpha = to;
        }

        private static bool WasEscapePressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        private static bool WasAdvanceStoryKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current == null) return false;
            return Keyboard.current.spaceKey.wasPressedThisFrame ||
                   Keyboard.current.enterKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return);
#endif
        }

        #endregion

        #region 程式化極簡 UI 建構（無解謎劇透、純粹沉浸體驗）

        private void BuildAllUI()
        {
            uiFont = LoadChineseFriendlyFont();

            GameObject canvasObj = new GameObject("GameFlow_Master_UI");
            masterCanvas = canvasObj.AddComponent<Canvas>();
            masterCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            masterCanvas.sortingOrder = 1000;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            BuildMinimalHudUI(canvasObj.transform);
            BuildMainMenuUI(canvasObj.transform);
            BuildControlsUI(canvasObj.transform);
            BuildPauseMenuUI(canvasObj.transform);
            BuildSaveLoadUI(canvasObj.transform);
            BuildDeathScreenUI(canvasObj.transform);
            BuildStoryCutsceneUI(canvasObj.transform);
            BuildClearScreenUI(canvasObj.transform);
            BuildKingNotReadyUI(canvasObj.transform);
        }

        private void BuildMinimalHudUI(Transform root)
        {
            hudPanel = new GameObject("HUD_Panel");
            hudPanel.transform.SetParent(root, false);
            StretchFull(hudPanel.AddComponent<RectTransform>());

            // 畫面中央極淡準星點（無文字、不干擾探索）
            crosshairObj = new GameObject("Center_Crosshair");
            crosshairObj.transform.SetParent(hudPanel.transform, false);
            Image dot = crosshairObj.AddComponent<Image>();
            dot.color = new Color(1f, 1f, 1f, 0.45f);
            dot.raycastTarget = false;
            RectTransform dotRT = crosshairObj.GetComponent<RectTransform>();
            dotRT.anchorMin = new Vector2(0.5f, 0.5f);
            dotRT.anchorMax = new Vector2(0.5f, 0.5f);
            dotRT.sizeDelta = new Vector2(5f, 5f);

            hudPanel.SetActive(false);
        }

        private void BuildMainMenuUI(Transform root)
        {
            mainMenuPanel = CreateFullscreenPanel("MainMenu_Panel", root, new Color(0.03f, 0.04f, 0.07f, 0.60f));

            GameObject card = CreatePanelBox("Menu_Card", mainMenuPanel.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600f, 560f),
                new Color(0.05f, 0.06f, 0.10f, 0.86f), new Color(0.92f, 0.78f, 0.42f, 0.68f));

            ConfigureAutoHeightVerticalLayout(card, 64, 44, 44, 18f);

            GameObject startRow = CreateHorizontalRow("StartRow", card.transform, 60f, 0f, TextAnchor.MiddleCenter);
            CreateLayoutButton("StartBtn", startRow.transform, "開 始 遊 戲", 330f, 58f,
                new Color(0.82f, 0.66f, 0.28f, 0.95f), new Color(0.95f, 0.80f, 0.38f, 1f), new Color(0.08f, 0.08f, 0.10f, 1f),
                OnStartGameButtonClicked);

            kingModeRow = CreateHorizontalRow("KingModeRow", card.transform, 56f, 0f, TextAnchor.MiddleCenter);
            CreateLayoutButton("PlayAsKingBtn", kingModeRow.transform, "以 國 王 角 色 遊 玩", 330f, 54f,
                new Color(0.46f, 0.34f, 0.14f, 0.96f), new Color(0.68f, 0.50f, 0.20f, 1f), new Color(1.0f, 0.92f, 0.65f, 1f),
                ShowKingNotReadyPopup);
            kingModeRow.SetActive(GameProgressState.KingModeUnlocked);

            GameObject loadRow = CreateHorizontalRow("LoadRow", card.transform, 54f, 0f, TextAnchor.MiddleCenter);
            GameObject loadBtnObj = CreateLayoutButton("MainMenuLoadBtn", loadRow.transform, "載 入 存 檔", 330f, 52f,
                new Color(0.18f, 0.25f, 0.36f, 0.95f), new Color(0.28f, 0.38f, 0.54f, 1f), Color.white,
                () => OpenSaveLoadPanel(isSaveMode: false, fromPause: false));
            mainMenuLoadBtn = loadBtnObj.GetComponent<Button>();

            GameObject ctrlRow = CreateHorizontalRow("ControlsRow", card.transform, 54f, 0f, TextAnchor.MiddleCenter);
            CreateLayoutButton("ControlsBtn", ctrlRow.transform, "操 作 說 明", 330f, 52f,
                new Color(0.16f, 0.20f, 0.28f, 0.95f), new Color(0.25f, 0.31f, 0.42f, 1f), Color.white,
                () => OpenControlsPanel(false));

            GameObject quitRow = CreateHorizontalRow("QuitRow", card.transform, 54f, 0f, TextAnchor.MiddleCenter);
            CreateLayoutButton("QuitBtn", quitRow.transform, "離 開 遊 戲", 330f, 52f,
                new Color(0.14f, 0.14f, 0.19f, 0.92f), new Color(0.35f, 0.18f, 0.20f, 1f), new Color(0.90f, 0.90f, 0.92f, 1f),
                QuitGame);
        }

        private void BuildControlsUI(Transform root)
        {
            controlsPanel = CreateFullscreenPanel("Controls_Panel", root, new Color(0.02f, 0.03f, 0.06f, 0.78f));

            GameObject box = CreatePanelBox("Controls_Box", controlsPanel.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 520f),
                new Color(0.06f, 0.07f, 0.11f, 0.96f), new Color(0.55f, 0.82f, 0.95f, 0.65f));

            ConfigureAutoHeightVerticalLayout(box, 56, 44, 42, 22f);

            CreateLayoutText("ControlsTitle", box.transform, "操 作 說 明", 34, FontStyle.Bold,
                new Color(1.0f, 0.90f, 0.58f, 1f), TextAnchor.MiddleCenter, 1.2f);

            CreateLayoutDivider("CtrlDiv", box.transform, 460f, new Color(1f, 1f, 1f, 0.20f));

            // 僅列出基本操作按鍵，不劇透任何關卡機制
            string instructions =
                "W / A / S / D  —  移動\n" +
                "Left Shift  —  衝刺\n" +
                "F  —  跳躍\n" +
                "V  —  切換第一 / 第三人稱視角\n" +
                "M  —  開關小地圖\n" +
                "滑鼠移動  —  轉動視角\n" +
                "滑鼠左鍵  —  互動\n" +
                "ESC  —  暫停 / 選單";

            CreateLayoutText("ControlsBody", box.transform, instructions, 23, FontStyle.Normal,
                new Color(0.90f, 0.93f, 0.97f, 1f), TextAnchor.MiddleCenter, 1.38f);

            CreateLayoutSpacer(box.transform, 10f);

            GameObject backRow = CreateHorizontalRow("ControlsBackRow", box.transform, 54f, 0f, TextAnchor.MiddleCenter);
            CreateLayoutButton("ControlsBackBtn", backRow.transform, "返 回", 220f, 52f,
                new Color(0.20f, 0.25f, 0.36f, 1f), new Color(0.32f, 0.40f, 0.56f, 1f), Color.white,
                CloseControlsPanel);

            controlsPanel.SetActive(false);
        }

        private void BuildPauseMenuUI(Transform root)
        {
            pausePanel = CreateFullscreenPanel("Pause_Panel", root, new Color(0.02f, 0.03f, 0.06f, 0.72f));

            GameObject box = CreatePanelBox("Pause_Box", pausePanel.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 580f),
                new Color(0.06f, 0.07f, 0.11f, 0.95f), new Color(0.92f, 0.78f, 0.42f, 0.68f));

            ConfigureAutoHeightVerticalLayout(box, 56, 40, 38, 14f);

            CreateLayoutText("PauseTitle", box.transform, "遊 戲 暫 停", 36, FontStyle.Bold,
                new Color(1.0f, 0.91f, 0.62f, 1f), TextAnchor.MiddleCenter, 1.2f);

            CreateLayoutDivider("PauseDiv", box.transform, 340f, new Color(1f, 1f, 1f, 0.18f));
            CreateLayoutSpacer(box.transform, 4f);

            GameObject r1 = CreateHorizontalRow("ResumeRow", box.transform, 54f, 0f, TextAnchor.MiddleCenter);
            CreateLayoutButton("ResumeBtn", r1.transform, "繼 續 遊 戲", 330f, 52f,
                new Color(0.82f, 0.66f, 0.28f, 0.96f), new Color(0.95f, 0.80f, 0.40f, 1f), new Color(0.08f, 0.08f, 0.10f, 1f),
                ResumeGame);

            // 儲存進度 / 載入存檔 並排按鈕列（保留充裕水平空間避免換行或溢出）
            GameObject saveLoadRow = CreateHorizontalRow("PauseSaveLoadRow", box.transform, 50f, 14f, TextAnchor.MiddleCenter);
            GameObject saveBtnObj = CreateLayoutButton("PauseSaveBtn", saveLoadRow.transform, "儲存進度", 158f, 48f,
                new Color(0.18f, 0.32f, 0.28f, 0.96f), new Color(0.26f, 0.46f, 0.40f, 1f), Color.white,
                () => OpenSaveLoadPanel(isSaveMode: true, fromPause: true));
            pauseSaveBtn = saveBtnObj.GetComponent<Button>();
            Text pauseSaveTxt = saveBtnObj.GetComponentInChildren<Text>();
            if (pauseSaveTxt != null) pauseSaveTxt.fontSize = 21;

            GameObject loadBtnObj = CreateLayoutButton("PauseLoadBtn", saveLoadRow.transform, "載入存檔", 158f, 48f,
                new Color(0.18f, 0.26f, 0.38f, 0.96f), new Color(0.28f, 0.38f, 0.54f, 1f), Color.white,
                () => OpenSaveLoadPanel(isSaveMode: false, fromPause: true));
            pauseLoadBtn = loadBtnObj.GetComponent<Button>();
            Text pauseLoadTxt = loadBtnObj.GetComponentInChildren<Text>();
            if (pauseLoadTxt != null) pauseLoadTxt.fontSize = 21;

            GameObject r2 = CreateHorizontalRow("RestartLevelRow", box.transform, 50f, 0f, TextAnchor.MiddleCenter);
            CreateLayoutButton("RestartLevelBtn", r2.transform, "重 新 開 始 本 關", 330f, 48f,
                new Color(0.18f, 0.24f, 0.34f, 0.95f), new Color(0.28f, 0.37f, 0.52f, 1f), Color.white,
                RestartCurrentLevel);

            GameObject r3 = CreateHorizontalRow("RestartAllRow", box.transform, 50f, 0f, TextAnchor.MiddleCenter);
            CreateLayoutButton("RestartAllBtn", r3.transform, "重 新 開 始 遊 戲", 330f, 48f,
                new Color(0.18f, 0.24f, 0.34f, 0.95f), new Color(0.28f, 0.37f, 0.52f, 1f), Color.white,
                RestartEntireGame);

            GameObject r4 = CreateHorizontalRow("PauseControlsRow", box.transform, 50f, 0f, TextAnchor.MiddleCenter);
            CreateLayoutButton("PauseControlsBtn", r4.transform, "操 作 說 明", 330f, 48f,
                new Color(0.14f, 0.17f, 0.24f, 0.95f), new Color(0.24f, 0.29f, 0.40f, 1f), Color.white,
                () => OpenControlsPanel(true));

            GameObject r5 = CreateHorizontalRow("BackToMenuRow", box.transform, 50f, 0f, TextAnchor.MiddleCenter);
            CreateLayoutButton("BackToMenuBtn", r5.transform, "返 回 主 選 單", 330f, 48f,
                new Color(0.20f, 0.14f, 0.16f, 0.95f), new Color(0.38f, 0.20f, 0.22f, 1f), new Color(0.96f, 0.90f, 0.90f, 1f),
                ReturnToMainMenuWithReload);

            pausePanel.SetActive(false);
        }

        private void BuildSaveLoadUI(Transform root)
        {
            saveLoadPanel = CreateFullscreenPanel("SaveLoad_Panel", root, new Color(0.02f, 0.03f, 0.06f, 0.80f));

            GameObject card = CreatePanelBox("SaveLoad_Card", saveLoadPanel.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780f, 560f),
                new Color(0.06f, 0.07f, 0.11f, 0.97f), new Color(0.92f, 0.78f, 0.42f, 0.72f));
            saveLoadCardRT = card.GetComponent<RectTransform>();

            ConfigureAutoHeightVerticalLayout(card, 48, 40, 38, 18f);

            saveLoadTitleText = CreateLayoutText("SaveLoadTitle", card.transform, "儲 存 進 度", 34, FontStyle.Bold,
                new Color(1.0f, 0.91f, 0.60f, 1f), TextAnchor.MiddleCenter, 1.2f);

            CreateLayoutDivider("SaveLoadDiv", card.transform, 640f, new Color(0.92f, 0.78f, 0.42f, 0.35f));

            saveSlotUIs = new SaveSlotUI[GameSaveSystem.MaxSlots];

            for (int i = 0; i < GameSaveSystem.MaxSlots; i++)
            {
                int slotIdx = i;

                GameObject slotBox = CreatePanelBox($"SaveSlot_{i + 1}", card.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(684f, 84f),
                    new Color(0.09f, 0.11f, 0.16f, 0.95f), new Color(1f, 1f, 1f, 0.14f));

                HorizontalLayoutGroup rowHlg = slotBox.AddComponent<HorizontalLayoutGroup>();
                rowHlg.padding = new RectOffset(24, 20, 14, 14);
                rowHlg.spacing = 14f;
                rowHlg.childAlignment = TextAnchor.MiddleLeft;
                rowHlg.childControlWidth = true;
                rowHlg.childControlHeight = true;
                rowHlg.childForceExpandWidth = false;
                rowHlg.childForceExpandHeight = false;

                LayoutElement slotLE = slotBox.AddComponent<LayoutElement>();
                slotLE.preferredHeight = 86f;
                slotLE.minHeight = 86f;

                // 左側文字欄（欄位名稱 + 關卡與存檔時間）
                GameObject textCol = new GameObject("TextCol");
                textCol.transform.SetParent(slotBox.transform, false);
                textCol.AddComponent<RectTransform>();
                VerticalLayoutGroup colVlg = textCol.AddComponent<VerticalLayoutGroup>();
                colVlg.spacing = 4f;
                colVlg.childAlignment = TextAnchor.MiddleLeft;
                colVlg.childControlWidth = true;
                colVlg.childControlHeight = true;
                colVlg.childForceExpandWidth = true;
                colVlg.childForceExpandHeight = false;
                LayoutElement textColLE = textCol.AddComponent<LayoutElement>();
                textColLE.flexibleWidth = 1f;

                Text labelTxt = CreateLayoutText("SlotLabel", textCol.transform, $"存檔欄位 {i + 1}", 21, FontStyle.Bold,
                    new Color(1.0f, 0.92f, 0.68f, 1f), TextAnchor.MiddleLeft, 1.15f);

                Text infoTxt = CreateLayoutText("SlotInfo", textCol.transform, "（空白欄位）", 18, FontStyle.Normal,
                    new Color(0.65f, 0.70f, 0.78f, 0.85f), TextAnchor.MiddleLeft, 1.15f);

                // 右側操作按鈕（儲存／載入 + 刪除）
                GameObject actObj = CreateLayoutButton("SlotActionBtn", slotBox.transform, "儲 存", 112f, 46f,
                    new Color(0.82f, 0.66f, 0.28f, 0.96f), new Color(0.95f, 0.80f, 0.40f, 1f), new Color(0.08f, 0.08f, 0.10f, 1f),
                    () => OnSlotActionClicked(slotIdx));
                Button actBtn = actObj.GetComponent<Button>();
                ColorBlock actColors = actBtn.colors;
                actColors.disabledColor = new Color(0.22f, 0.24f, 0.30f, 0.45f);
                actBtn.colors = actColors;
                Text actTxt = actObj.GetComponentInChildren<Text>();
                if (actTxt != null) actTxt.fontSize = 20;

                GameObject delObj = CreateLayoutButton("SlotDeleteBtn", slotBox.transform, "刪 除", 84f, 46f,
                    new Color(0.24f, 0.14f, 0.16f, 0.95f), new Color(0.45f, 0.20f, 0.22f, 1f), new Color(0.96f, 0.86f, 0.86f, 1f),
                    () => OnSlotDeleteClicked(slotIdx));
                Button delBtn = delObj.GetComponent<Button>();
                Text delTxt = delObj.GetComponentInChildren<Text>();
                if (delTxt != null) delTxt.fontSize = 18;

                saveSlotUIs[i] = new SaveSlotUI
                {
                    labelText = labelTxt,
                    infoText = infoTxt,
                    actionBtn = actBtn,
                    actionBtnText = actTxt,
                    deleteBtn = delBtn
                };
            }

            saveLoadFeedbackText = CreateLayoutText("SaveLoadFeedback", card.transform, "", 19, FontStyle.Normal,
                new Color(0.58f, 0.94f, 0.68f, 1f), TextAnchor.MiddleCenter, 1.2f);
            LayoutElement fbLE = saveLoadFeedbackText.gameObject.AddComponent<LayoutElement>();
            fbLE.minHeight = 26f;

            GameObject backRow = CreateHorizontalRow("SaveLoadBackRow", card.transform, 52f, 0f, TextAnchor.MiddleCenter);
            CreateLayoutButton("SaveLoadBackBtn", backRow.transform, "返 回", 220f, 50f,
                new Color(0.20f, 0.25f, 0.36f, 1f), new Color(0.32f, 0.40f, 0.56f, 1f), Color.white,
                CloseSaveLoadPanel);

            saveLoadPanel.SetActive(false);
        }

        private void BuildDeathScreenUI(Transform root)
        {
            deathPanel = CreateFullscreenPanel("Death_Panel", root, new Color(0.03f, 0.01f, 0.015f, 0.94f));

            GameObject card = CreatePanelBox("Death_Card", deathPanel.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 480f),
                new Color(0.07f, 0.03f, 0.04f, 0.96f), new Color(0.76f, 0.24f, 0.26f, 0.72f));
            deathCardRT = card.GetComponent<RectTransform>();

            ConfigureAutoHeightVerticalLayout(card, 56, 46, 42, 20f);

            CreateLayoutText("DeathTag", card.transform, "FALLEN INTO THE ABYSS", 19, FontStyle.Bold,
                new Color(0.86f, 0.42f, 0.42f, 0.90f), TextAnchor.MiddleCenter, 1.2f);

            CreateLayoutText("DeathTitle", card.transform, "墜 落 身 亡", 48, FontStyle.Bold,
                new Color(0.96f, 0.86f, 0.86f, 1f), TextAnchor.MiddleCenter, 1.15f);

            CreateLayoutDivider("DeathDiv", card.transform, 340f, new Color(0.80f, 0.28f, 0.30f, 0.48f));

            CreateLayoutText("DeathBody", card.transform,
                "你縱身躍入了深不見底的黑暗之中，\n在無邊的寂靜裡失去了意識……",
                22, FontStyle.Normal,
                new Color(0.86f, 0.82f, 0.84f, 0.92f), TextAnchor.MiddleCenter, 1.42f);

            CreateLayoutSpacer(card.transform, 10f);

            GameObject retryRow = CreateHorizontalRow("DeathRetryRow", card.transform, 58f, 0f, TextAnchor.MiddleCenter);
            CreateLayoutButton("DeathRetryBtn", retryRow.transform, "重 新 挑 戰 本 關", 436f, 54f,
                new Color(0.68f, 0.22f, 0.24f, 0.96f), new Color(0.84f, 0.30f, 0.32f, 1f), Color.white,
                RestartCurrentLevel);

            GameObject subRow = CreateHorizontalRow("DeathSubRow", card.transform, 50f, 16f, TextAnchor.MiddleCenter);
            GameObject loadObj = CreateLayoutButton("DeathLoadBtn", subRow.transform, "載入存檔", 210f, 48f,
                new Color(0.18f, 0.25f, 0.36f, 0.95f), new Color(0.28f, 0.38f, 0.54f, 1f), Color.white,
                () => OpenSaveLoadPanel(isSaveMode: false, fromPause: false, fromDeath: true));
            deathLoadBtn = loadObj.GetComponent<Button>();
            Text deathLoadTxt = loadObj.GetComponentInChildren<Text>();
            if (deathLoadTxt != null) deathLoadTxt.fontSize = 21;

            GameObject menuObj = CreateLayoutButton("DeathMenuBtn", subRow.transform, "返回主選單", 210f, 48f,
                new Color(0.15f, 0.15f, 0.20f, 0.95f), new Color(0.25f, 0.26f, 0.34f, 1f), Color.white,
                ReturnToMainMenuWithReload);
            Text deathMenuTxt = menuObj.GetComponentInChildren<Text>();
            if (deathMenuTxt != null) deathMenuTxt.fontSize = 21;

            deathPanel.SetActive(false);
        }

        private void BuildStoryCutsceneUI(Transform root)
        {
            storyPanel = CreateFullscreenPanel("Story_Cutscene_Panel", root, new Color(0.03f, 0.04f, 0.07f, 0.62f));

            GameObject card = CreatePanelBox("Story_Card", storyPanel.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1060f, 620f),
                new Color(0.06f, 0.07f, 0.11f, 0.96f), new Color(0.95f, 0.82f, 0.46f, 0.78f));
            storyCardRT = card.GetComponent<RectTransform>();

            ConfigureAutoHeightVerticalLayout(card, 58, 42, 38, 18f);

            storyChapterTagText = CreateLayoutText("ChapterTag", card.transform, "ACT II", 20, FontStyle.Bold,
                new Color(0.58f, 0.86f, 0.98f, 0.92f), TextAnchor.MiddleLeft, 1.2f);

            storyTitleText = CreateLayoutText("StoryTitle", card.transform, "標題", 32, FontStyle.Bold,
                new Color(1.0f, 0.90f, 0.55f, 1f), TextAnchor.MiddleLeft, 1.22f);

            CreateLayoutDivider("StoryDiv", card.transform, 944f, new Color(0.95f, 0.82f, 0.46f, 0.35f));

            storyBodyText = CreateLayoutText("StoryBody", card.transform, "", 24, FontStyle.Normal,
                new Color(0.93f, 0.95f, 0.98f, 1f), TextAnchor.UpperLeft, 1.38f);
            LayoutElement bodyLE = storyBodyText.gameObject.AddComponent<LayoutElement>();
            bodyLE.minHeight = 220f;

            CreateLayoutSpacer(card.transform, 12f);

            // 一般劇情頁底部列：左側頁碼 + 右側略過／下一頁按鈕
            storyFooterNormalRow = CreateHorizontalRow("StoryFooterNormal", card.transform, 52f, 16f, TextAnchor.MiddleRight);

            storyPageIndicatorText = CreateLayoutText("PageIndicator", storyFooterNormalRow.transform, "1 / 2", 19, FontStyle.Normal,
                new Color(0.68f, 0.72f, 0.80f, 0.85f), TextAnchor.MiddleLeft, 1.2f);
            LayoutElement pageLE = storyPageIndicatorText.gameObject.AddComponent<LayoutElement>();
            pageLE.flexibleWidth = 1f;
            pageLE.preferredHeight = 48f;

            storySkipBtnObj = CreateLayoutButton("SkipStoryBtn", storyFooterNormalRow.transform, "略過劇情", 150f, 48f,
                new Color(0.15f, 0.17f, 0.24f, 0.92f), new Color(0.24f, 0.28f, 0.38f, 1f), new Color(0.84f, 0.86f, 0.90f, 1f),
                SkipStorySequence);

            GameObject nextBtnObj = CreateLayoutButton("NextStoryBtn", storyFooterNormalRow.transform, "下一頁 →", 170f, 48f,
                new Color(0.82f, 0.66f, 0.28f, 0.96f), new Color(0.95f, 0.80f, 0.40f, 1f), new Color(0.08f, 0.08f, 0.10f, 1f),
                AdvanceStoryPage);
            storyNextBtnText = nextBtnObj.GetComponentInChildren<Text>();

            // 結局（The End）專屬按鈕列
            storyEndButtonsContainer = CreateHorizontalRow("EndButtonsRow", card.transform, 54f, 24f, TextAnchor.MiddleCenter);

            CreateLayoutButton("ReplayBtn", storyEndButtonsContainer.transform, "重新開始遊戲", 240f, 50f,
                new Color(0.82f, 0.66f, 0.28f, 0.95f), new Color(0.95f, 0.80f, 0.40f, 1f), new Color(0.08f, 0.08f, 0.10f, 1f),
                RestartEntireGame);

            CreateLayoutButton("EndMenuBtn", storyEndButtonsContainer.transform, "返回主選單", 240f, 50f,
                new Color(0.15f, 0.16f, 0.22f, 0.95f), new Color(0.26f, 0.28f, 0.38f, 1f), Color.white,
                ReturnToMainMenuWithReload);

            storyEndButtonsContainer.SetActive(false);
            storyPanel.SetActive(false);
        }

        private void BuildClearScreenUI(Transform root)
        {
            clearScreenPanel = CreateFullscreenPanel("Clear_Screen_Panel", root, new Color(0f, 0f, 0f, 0.98f));
            clearScreenGroup = clearScreenPanel.AddComponent<CanvasGroup>();
            clearScreenGroup.alpha = 0f;

            GameObject container = new GameObject("ClearContent");
            container.transform.SetParent(clearScreenPanel.transform, false);
            clearContentRT = container.AddComponent<RectTransform>();
            clearContentRT.anchorMin = new Vector2(0.5f, 0.5f);
            clearContentRT.anchorMax = new Vector2(0.5f, 0.5f);
            clearContentRT.sizeDelta = new Vector2(960f, 680f);

            ConfigureAutoHeightVerticalLayout(container, 40, 24, 24, 22f);

            clearChapterText = CreateLayoutText("ClearTag", container.transform, "STAGE CLEAR · 新的輪迴", 23, FontStyle.Bold,
                new Color(0.55f, 0.90f, 1.0f, 0.95f), TextAnchor.MiddleCenter, 1.2f);

            clearTitleText = CreateLayoutText("ClearTitle", container.transform, "以閃爍之書改造機器", 44, FontStyle.Bold,
                new Color(1.0f, 0.91f, 0.58f, 1f), TextAnchor.MiddleCenter, 1.2f);

            CreateLayoutDivider("ClearDiv", container.transform, 460f, new Color(1.0f, 0.88f, 0.45f, 0.55f));

            clearBodyText = CreateLayoutText("ClearBody", container.transform, "", 24, FontStyle.Normal,
                new Color(0.92f, 0.94f, 0.98f, 1f), TextAnchor.MiddleCenter, 1.40f);

            CreateLayoutSpacer(container.transform, 14f);

            GameObject mainBtnRow = CreateHorizontalRow("ClearMainBtnRow", container.transform, 62f, 0f, TextAnchor.MiddleCenter);
            CreateLayoutButton("EnterAltarBtn", mainBtnRow.transform, "前 往 創 世 祭 壇 →", 360f, 58f,
                new Color(0.86f, 0.70f, 0.28f, 1f), new Color(0.98f, 0.84f, 0.42f, 1f), new Color(0.08f, 0.08f, 0.10f, 1f),
                EnterAltarAfterLevel2);

            GameObject subBtnRow = CreateHorizontalRow("ClearSubBtnRow", container.transform, 50f, 24f, TextAnchor.MiddleCenter);
            CreateLayoutButton("ClearRestartBtn", subBtnRow.transform, "重新開始遊戲", 220f, 46f,
                new Color(0.16f, 0.20f, 0.28f, 0.95f), new Color(0.26f, 0.32f, 0.44f, 1f), Color.white,
                RestartEntireGame);

            CreateLayoutButton("ClearMenuBtn", subBtnRow.transform, "返回主選單", 220f, 46f,
                new Color(0.14f, 0.15f, 0.20f, 0.95f), new Color(0.24f, 0.26f, 0.34f, 1f), Color.white,
                ReturnToMainMenuWithReload);

            clearScreenPanel.SetActive(false);
        }

        private void BuildKingNotReadyUI(Transform root)
        {
            kingNotReadyPanel = CreateFullscreenPanel("KingNotReady_Panel", root, new Color(0.02f, 0.03f, 0.06f, 0.80f));

            GameObject box = CreatePanelBox("KingNotReady_Card", kingNotReadyPanel.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 320f),
                new Color(0.06f, 0.07f, 0.11f, 0.97f), new Color(0.92f, 0.78f, 0.42f, 0.78f));
            kingNotReadyCardRT = box.GetComponent<RectTransform>();

            ConfigureAutoHeightVerticalLayout(box, 52, 42, 40, 20f);

            CreateLayoutText("KingNoticeTitle", box.transform, StoryContentData.KingModeNotReadyTitle, 32, FontStyle.Bold,
                new Color(1.0f, 0.91f, 0.62f, 1f), TextAnchor.MiddleCenter, 1.2f);

            CreateLayoutDivider("KingNoticeDiv", box.transform, 380f, new Color(0.92f, 0.78f, 0.42f, 0.42f));

            CreateLayoutText("KingNoticeBody", box.transform, StoryContentData.KingModeNotReadyBody, 26, FontStyle.Bold,
                new Color(0.92f, 0.94f, 0.98f, 1f), TextAnchor.MiddleCenter, 1.35f);

            CreateLayoutSpacer(box.transform, 6f);

            GameObject okRow = CreateHorizontalRow("KingNoticeOkRow", box.transform, 54f, 0f, TextAnchor.MiddleCenter);
            CreateLayoutButton("KingNoticeOkBtn", okRow.transform, "確  定", 220f, 52f,
                new Color(0.84f, 0.68f, 0.28f, 0.96f), new Color(0.96f, 0.82f, 0.42f, 1f), new Color(0.08f, 0.08f, 0.10f, 1f),
                CloseKingNotReadyPopup);

            kingNotReadyPanel.SetActive(false);
        }

        #endregion

        #region UI 建構工具函式

        private static GameObject CreateFullscreenPanel(string name, Transform parent, Color bgColor)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = bgColor;
            StretchFull(go.GetComponent<RectTransform>());
            return go;
        }

        private static GameObject CreatePanelBox(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 anchoredPos,
            Vector2 sizeDelta,
            Color fillColor,
            Color borderColor)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = fillColor;

            Outline outline = go.AddComponent<Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(2f, -2f);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            return go;
        }

        private Text CreateText(
            string name,
            Transform parent,
            string content,
            int fontSize,
            FontStyle style,
            Color color,
            TextAnchor alignment,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 anchoredPos,
            Vector2 sizeDelta,
            float lineSpacing = 1.25f)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Text txt = go.AddComponent<Text>();
            txt.font = uiFont;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = alignment;
            txt.lineSpacing = lineSpacing;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            return txt;
        }

        private static void CreateDivider(string name, Transform parent, Vector2 anchoredPos, float width, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(width, 2f);
        }

        private GameObject CreateMenuButton(
            string name,
            Transform parent,
            string label,
            Vector2 anchoredPos,
            Vector2 sizeDelta,
            Color normalColor,
            Color highlightColor,
            Color textColor,
            UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);

            Image img = go.AddComponent<Image>();
            img.color = Color.white;

            Button btn = go.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = normalColor;
            cb.highlightedColor = highlightColor;
            cb.pressedColor = normalColor * 0.8f;
            cb.selectedColor = highlightColor;
            cb.disabledColor = new Color(normalColor.r * 0.45f, normalColor.g * 0.45f, normalColor.b * 0.45f, 0.42f);
            cb.fadeDuration = 0.12f;
            btn.colors = cb;
            btn.targetGraphic = img;
            if (onClick != null) btn.onClick.AddListener(onClick);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            Text txt = CreateText("Label", go.transform, label, 23, FontStyle.Bold,
                textColor, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-24f, -12f), 1.3f);
            txt.raycastTarget = false;

            return go;
        }

        private static void ConfigureAutoHeightVerticalLayout(GameObject container, int padH, int padTop, int padBottom, float spacing)
        {
            VerticalLayoutGroup vlg = container.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(padH, padH, padTop, padBottom);
            vlg.spacing = spacing;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = container.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        private Text CreateLayoutText(
            string name,
            Transform parent,
            string content,
            int fontSize,
            FontStyle style,
            Color color,
            TextAnchor alignment,
            float lineSpacing = 1.3f)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Text txt = go.AddComponent<Text>();
            txt.font = uiFont;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = alignment;
            txt.lineSpacing = lineSpacing;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            return txt;
        }

        private static void CreateLayoutDivider(string name, Transform parent, float maxWidth, Color color)
        {
            GameObject row = CreateHorizontalRow(name + "_Row", parent, 6f, 0f, TextAnchor.MiddleCenter);
            GameObject line = new GameObject(name);
            line.transform.SetParent(row.transform, false);
            Image img = line.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;

            LayoutElement le = line.AddComponent<LayoutElement>();
            le.preferredWidth = maxWidth;
            le.flexibleWidth = 0f;
            le.preferredHeight = 2f;
        }

        private static void CreateLayoutSpacer(Transform parent, float height)
        {
            GameObject spacer = new GameObject("Spacer");
            spacer.transform.SetParent(parent, false);
            spacer.AddComponent<RectTransform>();
            LayoutElement le = spacer.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
        }

        private static GameObject CreateHorizontalRow(string name, Transform parent, float height, float spacing, TextAnchor alignment)
        {
            GameObject row = new GameObject(name);
            row.transform.SetParent(parent, false);
            row.AddComponent<RectTransform>();

            HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = spacing;
            hlg.childAlignment = alignment;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            LayoutElement le = row.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            return row;
        }

        private GameObject CreateLayoutButton(
            string name,
            Transform parent,
            string label,
            float width,
            float height,
            Color normalColor,
            Color highlightColor,
            Color textColor,
            UnityEngine.Events.UnityAction onClick)
        {
            GameObject btnObj = CreateMenuButton(name, parent, label, Vector2.zero, new Vector2(width, height),
                normalColor, highlightColor, textColor, onClick);
            LayoutElement le = btnObj.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.minWidth = width;
            le.preferredHeight = height;
            le.minHeight = height;
            return btnObj;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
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
            }

            Font builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (builtin != null) return builtin;
            return Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        private static void EnsureEventSystem()
        {
            EventSystem existing = FindAnyObjectByType<EventSystem>();
            if (existing != null) return;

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
