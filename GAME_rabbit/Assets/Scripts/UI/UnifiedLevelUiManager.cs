using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif
using MiniProject.Altar;
using MiniProject.GameFlow;
using MiniProject.Player;
using MiniProject.Village;

namespace MiniProject.UI
{
    /// <summary>
    /// Unifies ALL non-GameFlowManager playable scenes (Level1_Main, BossArena, RabbitKingdom_Night)
    /// to Level 2's exact obsidian-indigo & antique-gold visual design language:
    /// - Restyled Level 2-aesthetic HP & Stamina HUD (replaces plain default Unity sliders in Level 1)
    /// - Exact Level 2-styled ESC Pause Menu & Controls Panel (no abrupt ESC quit!)
    /// - Exact Level 2-styled Death Screen when PlayerHealth reaches 0 in Level 1 / BossArena
    /// </summary>
    public class UnifiedLevelUiManager : MonoBehaviour
    {
        public static bool IsOverlayOpen { get; private set; }

        // Level 2 (GameFlowManager) exact design tokens
        private static readonly Color DimOverlayColor    = new Color(0.02f, 0.03f, 0.06f, 0.74f);
        private static readonly Color CardFillColor      = new Color(0.06f, 0.07f, 0.11f, 0.95f);
        private static readonly Color GoldBorderColor    = new Color(0.92f, 0.78f, 0.42f, 0.68f);
        private static readonly Color CyanBorderColor    = new Color(0.55f, 0.82f, 0.95f, 0.65f);
        private static readonly Color CrimsonBorderColor = new Color(0.85f, 0.30f, 0.30f, 0.78f);
        private static readonly Color GoldTitleColor     = new Color(1.0f, 0.91f, 0.62f, 1f);
        private static readonly Color BodyTextColor      = new Color(0.90f, 0.93f, 0.97f, 1f);

        private static readonly Color BtnGoldNormal      = new Color(0.82f, 0.66f, 0.28f, 0.96f);
        private static readonly Color BtnGoldHighlight   = new Color(0.95f, 0.80f, 0.40f, 1f);
        private static readonly Color BtnGoldText        = new Color(0.08f, 0.08f, 0.10f, 1f);

        private static readonly Color BtnSlateNormal     = new Color(0.18f, 0.24f, 0.34f, 0.95f);
        private static readonly Color BtnSlateHighlight  = new Color(0.28f, 0.37f, 0.52f, 1f);

        private static readonly Color BtnDangerNormal    = new Color(0.20f, 0.14f, 0.16f, 0.95f);
        private static readonly Color BtnDangerHighlight = new Color(0.38f, 0.20f, 0.22f, 1f);
        private static readonly Color BtnDangerText      = new Color(0.96f, 0.90f, 0.90f, 1f);

        private Font uiFont;
        private Canvas masterCanvas;

        // Scene references
        private PlayerHealth playerHealth;
        private PlayerStamina playerStamina;
        private PlayerCubeMovement level1Movement;
        private CameraController level1Camera;
        private PlayerController level2Controller;

        // HUD elements
        private GameObject hudRoot;
        private Image hpFillImg;
        private Text hpValueText;
        private Image spFillImg;
        private Text spValueText;
        private float displayHpRatio = 1f;
        private float displaySpRatio = 1f;

        // Overlay panels
        private GameObject pausePanel;
        private GameObject controlsPanel;
        private GameObject deathPanel;

        private bool isPaused;
        private bool isDead;
        private bool hasCombatStats;
        private bool prevMoveEnabled = true;
        private bool prevCamEnabled = true;
        private CursorLockMode prevCursorLock = CursorLockMode.Locked;
        private bool prevCursorVisible = false;

        private static bool sceneHookRegistered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsOverlayOpen = false;
            sceneHookRegistered = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapOnNonFlowPlayableScenes()
        {
            if (!sceneHookRegistered)
            {
                sceneHookRegistered = true;
                SceneManager.sceneLoaded += OnSceneLoaded;
            }

            EnsureManagerForScene(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureManagerForScene(scene);
        }

        private static void EnsureManagerForScene(Scene active)
        {
            IsOverlayOpen = false;

            string sname = active.name;

            // Level 2 scenes (BrokenPortalScene & InfiniteStairsScene) already use GameFlowManager directly;
            // cutscene scenes should remain clean without gameplay HUD.
            if (sname == "BrokenPortalScene" ||
                sname == "InfiniteStairsScene" ||
                sname == "Ending_OldKing_Cutscene" ||
                sname == "Flashback_Staircase_Filming")
                return;

            if (FindAnyObjectByType<GameFlowManager>() != null) return;
            if (FindAnyObjectByType<UnifiedLevelUiManager>() != null) return;

            bool hasPlayer = FindAnyObjectByType<PlayerCubeMovement>() != null
                          || FindAnyObjectByType<PlayerController>() != null;
            if (!hasPlayer) return;

            GameObject go = new GameObject("Unified_Level_UI_Manager");
            go.AddComponent<UnifiedLevelUiManager>();
        }

        private void Awake()
        {
            Time.timeScale = 1f;
            IsOverlayOpen = false;
            uiFont = LoadChineseFriendlyFont();

            ResolveSceneComponents();
            HideLegacyDefaultSliders();
            EnsureEventSystem();
            BuildAllUI();
        }

        private void OnDestroy()
        {
            IsOverlayOpen = false;
            if (masterCanvas != null) Destroy(masterCanvas.gameObject);
        }

        private void ResolveSceneComponents()
        {
            playerHealth = FindAnyObjectByType<PlayerHealth>();
            playerStamina = FindAnyObjectByType<PlayerStamina>();
            level1Movement = FindAnyObjectByType<PlayerCubeMovement>();
            level1Camera = FindAnyObjectByType<CameraController>();
            level2Controller = FindAnyObjectByType<PlayerController>();

            if (level2Controller != null)
                level2Controller.AllowEscapeCursorToggle = false;

            hasCombatStats = (playerHealth != null || playerStamina != null);
        }

        private void HideLegacyDefaultSliders()
        {
            // Hide plain default Unity Sliders from PlayerUIController so our unified Level 2-style HUD replaces them cleanly
            PlayerUIController[] legacyUis = FindObjectsByType<PlayerUIController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < legacyUis.Length; i++)
            {
                if (legacyUis[i] != null)
                {
                    Canvas parentCanvas = legacyUis[i].GetComponentInParent<Canvas>();
                    if (parentCanvas != null)
                        parentCanvas.gameObject.SetActive(false);
                    else
                        legacyUis[i].gameObject.SetActive(false);
                }
            }
        }

        private void Update()
        {
            if (hasCombatStats)
            {
                UpdateCombatHudBars();

                if (!isDead && playerHealth != null && playerHealth.CurrentHealth <= 0f)
                {
                    TriggerDeathScreen();
                }
            }

            bool externalModalOpen =
                AltarSanctuaryController.IsUiOpen ||
                VillageDialogueManager.IsDialogueOpen ||
                AncientBookInteractable.IsBookOpen ||
                MiniProject.Portals.RuneStoneInteractable.IsStandaloneModalOpen ||
                ArmillarySphereController.IsReminderDialogueOpen;
            if (hudRoot != null && !isPaused && !isDead)
            {
                bool shouldShowHud = !externalModalOpen;
                if (hudRoot.activeSelf != shouldShowHud)
                    hudRoot.SetActive(shouldShowHud);
            }

            bool cutsceneBlocking = OpeningCutsceneTour.IsCutscenePlaying
                || OpeningCutsceneTour.LastSkipFrame == Time.frameCount
                || MiniProject.Cutscene.AltarSanctuaryIntroCutscene.IsPlaying
                || MiniProject.Cutscene.AltarSanctuaryIntroCutscene.LastSkipFrame == Time.frameCount
                || ArmillarySphereController.IsCutscenePlaying
                || ArmillarySphereController.LastSkipFrame == Time.frameCount
                || MiniProject.Portals.RuneStoneInteractable.LastStandaloneCloseFrame == Time.frameCount
                || ArmillarySphereController.LastReminderCloseFrame == Time.frameCount;
            if (!isDead && !externalModalOpen && !cutsceneBlocking && WasEscapePressed())
            {
                if (controlsPanel != null && controlsPanel.activeSelf)
                {
                    CloseControls();
                }
                else if (isPaused)
                {
                    ResumeGame();
                }
                else
                {
                    PauseGame();
                }
            }
        }

        private static bool WasEscapePressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) return true;
#endif
            return Input.GetKeyDown(KeyCode.Escape);
        }

        private void UpdateCombatHudBars()
        {
            float dt = Time.unscaledDeltaTime;

            if (playerHealth != null && hpFillImg != null)
            {
                float targetHp = Mathf.Clamp01(playerHealth.CurrentHealth / 100f);
                displayHpRatio = Mathf.Lerp(displayHpRatio, targetHp, dt * 12f);
                hpFillImg.fillAmount = displayHpRatio;
                if (hpValueText != null)
                    hpValueText.text = $"{Mathf.CeilToInt(Mathf.Max(0f, playerHealth.CurrentHealth))} / 100";
            }

            if (playerStamina != null && spFillImg != null)
            {
                float targetSp = Mathf.Clamp01(playerStamina.StaminaPercentage);
                displaySpRatio = Mathf.Lerp(displaySpRatio, targetSp, dt * 12f);
                spFillImg.fillAmount = displaySpRatio;
                if (spValueText != null)
                    spValueText.text = $"{Mathf.RoundToInt(targetSp * 100f)}%";
            }
        }

        #region Pause / Death / Controls State

        public void PauseGame()
        {
            if (isPaused || isDead) return;
            isPaused = true;
            IsOverlayOpen = true;

            prevCursorLock = Cursor.lockState;
            prevCursorVisible = Cursor.visible;

            Time.timeScale = 0f;
            SetGameplayControl(false);

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (hudRoot != null) hudRoot.SetActive(false);
            if (controlsPanel != null) controlsPanel.SetActive(false);
            if (pausePanel != null)
            {
                pausePanel.SetActive(true);
                RebuildLayout(pausePanel.transform.Find("Pause_Box"));
            }
        }

        public void ResumeGame()
        {
            if (!isPaused) return;
            isPaused = false;
            IsOverlayOpen = false;

            if (pausePanel != null) pausePanel.SetActive(false);
            if (controlsPanel != null) controlsPanel.SetActive(false);
            if (hudRoot != null) hudRoot.SetActive(true);

            Time.timeScale = 1f;
            SetGameplayControl(true);

            Cursor.lockState = prevCursorLock;
            Cursor.visible = prevCursorVisible;
            if (level2Controller != null)
                level2Controller.SetCursorLocked(true);
        }

        private void TriggerDeathScreen()
        {
            isDead = true;
            isPaused = false;
            IsOverlayOpen = true;

            Time.timeScale = 0f;
            SetGameplayControl(false);

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (hudRoot != null) hudRoot.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);
            if (controlsPanel != null) controlsPanel.SetActive(false);
            if (deathPanel != null)
            {
                deathPanel.SetActive(true);
                RebuildLayout(deathPanel.transform.Find("Death_Box"));
            }
        }

        private void OpenControls()
        {
            if (pausePanel != null) pausePanel.SetActive(false);
            if (controlsPanel != null)
            {
                controlsPanel.SetActive(true);
                RebuildLayout(controlsPanel.transform.Find("Controls_Box"));
            }
        }

        private void CloseControls()
        {
            if (controlsPanel != null) controlsPanel.SetActive(false);
            if (pausePanel != null)
            {
                pausePanel.SetActive(true);
                RebuildLayout(pausePanel.transform.Find("Pause_Box"));
            }
        }

        private void RestartCurrentScene()
        {
            Time.timeScale = 1f;
            IsOverlayOpen = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        private void ReturnToMainMenu()
        {
            Time.timeScale = 1f;
            IsOverlayOpen = false;
            GameProgressState.RecordCurrentPlayableScene(SceneManager.GetActiveScene().name);
            SceneManager.LoadScene("TitleScene");
        }

        private void QuitGame()
        {
            Time.timeScale = 1f;
            IsOverlayOpen = false;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void SetGameplayControl(bool enable)
        {
            if (!enable)
            {
                if (level1Movement != null)
                {
                    prevMoveEnabled = level1Movement.enabled;
                    level1Movement.enabled = false;
                }
                if (level1Camera != null)
                {
                    prevCamEnabled = level1Camera.enabled;
                    level1Camera.enabled = false;
                }
                if (level2Controller != null)
                {
                    level2Controller.InputLocked = true;
                }
            }
            else
            {
                if (level1Movement != null)
                    level1Movement.enabled = prevMoveEnabled;
                if (level1Camera != null)
                    level1Camera.enabled = prevCamEnabled;
                if (level2Controller != null)
                    level2Controller.InputLocked = false;
            }
        }

        #endregion

        #region Level 2 Unified UI Construction

        private void BuildAllUI()
        {
            GameObject canvasObj = new GameObject("Unified_Master_UI");
            masterCanvas = canvasObj.AddComponent<Canvas>();
            masterCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            masterCanvas.sortingOrder = 950;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            BuildHudUI(canvasObj.transform);
            BuildPauseUI(canvasObj.transform);
            BuildControlsUI(canvasObj.transform);
            BuildDeathUI(canvasObj.transform);
        }

        private void BuildHudUI(Transform root)
        {
            hudRoot = new GameObject("Unified_HUD_Root", typeof(RectTransform));
            hudRoot.transform.SetParent(root, false);
            StretchFull(hudRoot.GetComponent<RectTransform>());

            if (hasCombatStats)
            {
                // Sleek Level 2 obsidian-glass + antique-gold-rimmed status card at Top-Left!
                GameObject statusCard = CreatePanelBox("Status_Card", hudRoot.transform,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -28f), new Vector2(316f, 114f),
                    new Color(0.05f, 0.06f, 0.10f, 0.84f), new Color(0.92f, 0.78f, 0.42f, 0.62f));
                RectTransform scRt = statusCard.GetComponent<RectTransform>();
                scRt.pivot = new Vector2(0f, 1f);

                // HP Bar Row
                BuildStatusBarRow(statusCard.transform, "HP", new Vector2(18f, -18f), 280f,
                    new Color(0.84f, 0.24f, 0.26f, 0.96f), new Color(1.0f, 0.76f, 0.76f, 1f),
                    out hpFillImg, out hpValueText, "100 / 100");

                // SP Bar Row
                BuildStatusBarRow(statusCard.transform, "SP", new Vector2(18f, -64f), 280f,
                    new Color(0.88f, 0.72f, 0.32f, 0.96f), GoldTitleColor,
                    out spFillImg, out spValueText, "100%");
            }
            else
            {
                // Minimalist HUD for exploration scenes (skip crosshair in AltarSanctuary where ArmillarySphereController draws the dynamic reticle)
                if (SceneManager.GetActiveScene().name != "AltarSanctuary")
                {
                    GameObject dotObj = new GameObject("Center_Crosshair", typeof(RectTransform));
                    dotObj.transform.SetParent(hudRoot.transform, false);
                    Image dot = dotObj.AddComponent<Image>();
                    dot.color = new Color(1f, 1f, 1f, 0.80f);
                    dot.raycastTarget = false;
                    Outline dotOl = dotObj.AddComponent<Outline>();
                    dotOl.effectColor = new Color(0f, 0f, 0f, 0.70f);
                    dotOl.effectDistance = new Vector2(1.2f, -1.2f);
                    RectTransform dRt = dotObj.GetComponent<RectTransform>();
                    dRt.anchorMin = dRt.anchorMax = new Vector2(0.5f, 0.5f);
                    dRt.sizeDelta = new Vector2(7f, 7f);
                }
            }
        }

        private void BuildStatusBarRow(
            Transform parent,
            string label,
            Vector2 topLeftPos,
            float width,
            Color fillColor,
            Color labelColor,
            out Image fillImg,
            out Text valueTxt,
            string defaultVal)
        {
            GameObject row = new GameObject($"Bar_{label}", typeof(RectTransform));
            row.transform.SetParent(parent, false);
            RectTransform rt = row.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeftPos;
            rt.sizeDelta = new Vector2(width, 36f);

            // Header label + value
            CreateText("Tag", row.transform, label, 15, FontStyle.Bold, labelColor, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(60f, 18f), pivotTopLeft: true);

            valueTxt = CreateText("Val", row.transform, defaultVal, 14, FontStyle.Normal,
                new Color(0.86f, 0.90f, 0.95f, 0.88f), TextAnchor.MiddleRight,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(120f, 18f), pivotTopRight: true);

            // Dark recessed trough with thin border
            GameObject trough = CreatePanelBox("Trough", row.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 12f),
                new Color(0.02f, 0.025f, 0.045f, 0.94f), new Color(0.92f, 0.78f, 0.42f, 0.30f));
            RectTransform tRt = trough.GetComponent<RectTransform>();
            tRt.pivot = new Vector2(0.5f, 0f);
            tRt.offsetMin = new Vector2(0f, 0f);
            tRt.offsetMax = new Vector2(0f, 12f);

            // Filled bar (Image.Type.Filled Horizontal)
            GameObject fill = new GameObject("Fill", typeof(RectTransform));
            fill.transform.SetParent(trough.transform, false);
            fillImg = fill.AddComponent<Image>();
            fillImg.sprite = CreateSolidSprite();
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImg.fillAmount = 1f;
            fillImg.color = fillColor;
            fillImg.raycastTarget = false;
            RectTransform fRt = fill.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = new Vector2(1f, 1f);
            fRt.offsetMax = new Vector2(-1f, -1f);
        }

        private void BuildPauseUI(Transform root)
        {
            pausePanel = CreateFullscreenPanel("Pause_Panel", root, DimOverlayColor);

            GameObject box = CreatePanelBox("Pause_Box", pausePanel.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 440f),
                CardFillColor, GoldBorderColor);
            ConfigureAutoHeightVerticalLayout(box, 56, 42, 40, 14f);

            CreateLayoutText("PauseTitle", box.transform, "遊 戲 暫 停", 36, FontStyle.Bold, GoldTitleColor, TextAnchor.MiddleCenter);
            CreateLayoutDivider("PauseDiv", box.transform, 340f, new Color(1f, 1f, 1f, 0.18f));
            CreateLayoutSpacer(box.transform, 4f);

            GameObject r1 = CreateHorizontalRow("ResumeRow", box.transform, 54f, 0f);
            CreateLayoutButton("ResumeBtn", r1.transform, "繼 續 遊 戲", 330f, 52f, BtnGoldNormal, BtnGoldHighlight, BtnGoldText, ResumeGame);

            GameObject r2 = CreateHorizontalRow("RestartRow", box.transform, 50f, 0f);
            CreateLayoutButton("RestartBtn", r2.transform, "重 新 開 始 本 關", 330f, 48f, BtnSlateNormal, BtnSlateHighlight, Color.white, RestartCurrentScene);

            GameObject r3 = CreateHorizontalRow("ControlsRow", box.transform, 50f, 0f);
            CreateLayoutButton("ControlsBtn", r3.transform, "操 作 說 明", 330f, 48f, BtnSlateNormal, BtnSlateHighlight, Color.white, OpenControls);

            GameObject rMenu = CreateHorizontalRow("MainMenuRow", box.transform, 50f, 0f);
            CreateLayoutButton("MainMenuBtn", rMenu.transform, "返 回 主 選 單", 330f, 48f, BtnSlateNormal, BtnSlateHighlight, Color.white, ReturnToMainMenu);

            GameObject r4 = CreateHorizontalRow("QuitRow", box.transform, 50f, 0f);
            CreateLayoutButton("QuitBtn", r4.transform, "離 開 遊 戲", 330f, 48f, BtnDangerNormal, BtnDangerHighlight, BtnDangerText, QuitGame);

            pausePanel.SetActive(false);
        }

        private void BuildControlsUI(Transform root)
        {
            controlsPanel = CreateFullscreenPanel("Controls_Panel", root, new Color(0.02f, 0.03f, 0.06f, 0.78f));

            GameObject box = CreatePanelBox("Controls_Box", controlsPanel.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 520f),
                new Color(0.06f, 0.07f, 0.11f, 0.96f), CyanBorderColor);
            ConfigureAutoHeightVerticalLayout(box, 56, 44, 42, 22f);

            CreateLayoutText("ControlsTitle", box.transform, "操 作 說 明", 34, FontStyle.Bold, GoldTitleColor, TextAnchor.MiddleCenter);
            CreateLayoutDivider("CtrlDiv", box.transform, 460f, new Color(1f, 1f, 1f, 0.20f));

            string instructions = hasCombatStats
                ? "W / A / S / D  —  移動\n" +
                  "Left Shift  —  跑步\n" +
                  "Space  —  閃避衝刺\n" +
                  "F  —  跳躍\n" +
                  "滑鼠左鍵  —  衝撞攻擊\n" +
                  "M  —  開關小地圖\n" +
                  "ESC  —  暫停 / 選單"
                : "W / A / S / D  —  移動\n" +
                  "Left Shift  —  奔跑\n" +
                  "F  —  跳躍\n" +
                  "E  —  與祭壇 / 兔子對話互動\n" +
                  "V  —  切換第一 / 第三人稱視角\n" +
                  "M  —  開關小地圖\n" +
                  "ESC  —  暫停 / 選單";

            CreateLayoutText("ControlsBody", box.transform, instructions, 23, FontStyle.Normal, BodyTextColor, TextAnchor.MiddleCenter, 1.38f);
            CreateLayoutSpacer(box.transform, 8f);

            GameObject backRow = CreateHorizontalRow("BackRow", box.transform, 54f, 0f);
            CreateLayoutButton("BackBtn", backRow.transform, "返 回", 220f, 52f, BtnSlateNormal, BtnSlateHighlight, Color.white, CloseControls);

            controlsPanel.SetActive(false);
        }

        private void BuildDeathUI(Transform root)
        {
            deathPanel = CreateFullscreenPanel("Death_Panel", root, new Color(0.05f, 0.015f, 0.02f, 0.82f));

            GameObject box = CreatePanelBox("Death_Box", deathPanel.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540f, 360f),
                CardFillColor, CrimsonBorderColor);
            ConfigureAutoHeightVerticalLayout(box, 56, 46, 42, 18f);

            CreateLayoutText("DeathTitle", box.transform, "你 倒 下 了", 40, FontStyle.Bold,
                new Color(1.0f, 0.48f, 0.48f, 1f), TextAnchor.MiddleCenter);
            CreateLayoutDivider("DeathDiv", box.transform, 340f, new Color(0.85f, 0.30f, 0.30f, 0.45f));
            CreateLayoutSpacer(box.transform, 6f);

            GameObject r1 = CreateHorizontalRow("RetryRow", box.transform, 56f, 0f);
            CreateLayoutButton("RetryBtn", r1.transform, "重 新 挑 戰 本 關", 330f, 54f, BtnGoldNormal, BtnGoldHighlight, BtnGoldText, RestartCurrentScene);

            GameObject r2 = CreateHorizontalRow("QuitDeathRow", box.transform, 50f, 0f);
            CreateLayoutButton("QuitDeathBtn", r2.transform, "離 開 遊 戲", 330f, 48f, BtnDangerNormal, BtnDangerHighlight, BtnDangerText, QuitGame);

            deathPanel.SetActive(false);
        }

        #endregion

        #region UI Helpers (1:1 Match with GameFlowManager)

        private static GameObject CreateFullscreenPanel(string name, Transform parent, Color bgColor)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = bgColor;
            StretchFull(go.GetComponent<RectTransform>());
            return go;
        }

        private static GameObject CreatePanelBox(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 anchoredPos, Vector2 sizeDelta, Color fillColor, Color borderColor)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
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

        private Text CreateText(string name, Transform parent, string content, int fontSize, FontStyle style, Color color,
            TextAnchor alignment, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta,
            bool pivotTopLeft = false, bool pivotTopRight = false)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Text txt = go.AddComponent<Text>();
            txt.font = uiFont;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = alignment;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            if (pivotTopLeft) rt.pivot = new Vector2(0f, 1f);
            else if (pivotTopRight) rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            return txt;
        }

        private Text CreateLayoutText(string name, Transform parent, string content, int fontSize, FontStyle style,
            Color color, TextAnchor alignment, float lineSpacing = 1.25f)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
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

        private static GameObject CreateHorizontalRow(string name, Transform parent, float height, float spacing)
        {
            GameObject row = new GameObject(name, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = spacing;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            LayoutElement le = row.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            return row;
        }

        private static void CreateLayoutDivider(string name, Transform parent, float width, Color color)
        {
            GameObject row = CreateHorizontalRow(name + "_Row", parent, 6f, 0f);
            GameObject line = new GameObject(name, typeof(RectTransform));
            line.transform.SetParent(row.transform, false);
            Image img = line.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            LayoutElement le = line.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = 2f;
        }

        private static void CreateLayoutSpacer(Transform parent, float height)
        {
            GameObject sp = new GameObject("Spacer", typeof(RectTransform));
            sp.transform.SetParent(parent, false);
            LayoutElement le = sp.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
        }

        private GameObject CreateLayoutButton(string name, Transform parent, string label, float width, float height,
            Color normalColor, Color highlightColor, Color textColor, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            Image img = go.AddComponent<Image>();
            img.color = Color.white;

            Button btn = go.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = normalColor;
            cb.highlightedColor = highlightColor;
            cb.pressedColor = normalColor * 0.8f;
            cb.selectedColor = highlightColor;
            cb.fadeDuration = 0.12f;
            btn.colors = cb;
            btn.targetGraphic = img;
            if (onClick != null) btn.onClick.AddListener(onClick);

            LayoutElement le = go.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.minWidth = width;
            le.preferredHeight = height;
            le.minHeight = height;

            GameObject lblObj = new GameObject("Label", typeof(RectTransform));
            lblObj.transform.SetParent(go.transform, false);
            Text txt = lblObj.AddComponent<Text>();
            txt.font = uiFont;
            txt.text = label;
            txt.fontSize = 23;
            txt.fontStyle = FontStyle.Bold;
            txt.color = textColor;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.raycastTarget = false;
            StretchFull(lblObj.GetComponent<RectTransform>());
            return go;
        }

        private static Sprite CreateSolidSprite()
        {
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++)
                    tex.SetPixel(x, y, Color.white);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 100f);
        }

        private static void RebuildLayout(Transform target)
        {
            if (target is RectTransform rt)
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            }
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
                    24);
                if (osFont != null) return osFont;
            }
            catch { }
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            es.AddComponent<InputSystemUIInputModule>();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }

        #endregion
    }
}
