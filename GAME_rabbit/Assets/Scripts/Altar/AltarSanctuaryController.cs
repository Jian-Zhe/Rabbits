using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif
using MiniProject.GameFlow;
using MiniProject.Player;
using MiniProject.UI;

namespace MiniProject.Altar
{
    /// <summary>
    /// Interactive Sanctuary Altar controller for Assets/Scenes/AltarSanctuary.unity.
    /// - Act1_TailOnly (after BossArena): lets the player set tail length to Short Tail, then returns to Main Menu.
    /// - Act2_WorldRules (after Level 2-2 Infinite Stairs): adds the "修改世界運行規則" option; enabling it
    ///   persists GameProgressState.KingModeUnlocked = true so Main Menu reveals "以國王角色遊玩".
    /// </summary>
    public class AltarSanctuaryController : MonoBehaviour
    {
        public static bool IsUiOpen { get; private set; }

        [Header("Interaction")]
        [SerializeField] private float interactDistance = 5.4f;
        [SerializeField] private string mainMenuSceneName = "BrokenPortalScene";
        [SerializeField] private Light altarAccentLight;

        // Shared obsidian-gold design tokens matching Level 2 UI
        private static readonly Color DimColor          = new Color(0.02f, 0.03f, 0.06f, 0.76f);
        private static readonly Color CardBg            = new Color(0.06f, 0.07f, 0.11f, 0.96f);
        private static readonly Color GoldBorder        = new Color(0.92f, 0.78f, 0.42f, 0.76f);
        private static readonly Color GoldTitle         = new Color(1.0f, 0.91f, 0.62f, 1f);
        private static readonly Color CyanTag           = new Color(0.62f, 0.88f, 1.0f, 0.95f);
        private static readonly Color BodyColor         = new Color(0.90f, 0.93f, 0.97f, 1f);
        private static readonly Color MutedColor        = new Color(0.68f, 0.73f, 0.82f, 0.90f);

        private static readonly Color GoldBtnNormal     = new Color(0.84f, 0.68f, 0.28f, 0.98f);
        private static readonly Color GoldBtnHover      = new Color(0.96f, 0.82f, 0.42f, 1f);
        private static readonly Color GoldBtnText       = new Color(0.08f, 0.08f, 0.10f, 1f);
        private static readonly Color SlateBtnNormal    = new Color(0.16f, 0.21f, 0.30f, 0.95f);
        private static readonly Color SlateBtnHover     = new Color(0.25f, 0.33f, 0.46f, 1f);
        private static readonly Color ActiveToggleBg    = new Color(0.84f, 0.68f, 0.28f, 0.98f);
        private static readonly Color InactiveToggleBg  = new Color(0.13f, 0.16f, 0.23f, 0.95f);

        private AltarVisitStage activeStage;
        private bool selectedShortTail;
        private bool selectedModifyWorldRules;
        private bool isSubmitting;

        private PlayerController playerController;
        private AudioSource sfxSource;
        private AudioClip chimeClip;
        private float baseLightIntensity = 18f;

        // Runtime UI references
        private Font uiFont;
        private Canvas altarCanvas;
        private GameObject promptObj;
        private GameObject modalPanel;
        private RectTransform cardRT;

        private Button longTailBtn;
        private Image longTailImg;
        private Text longTailTxt;
        private Button shortTailBtn;
        private Image shortTailImg;
        private Text shortTailTxt;

        private GameObject worldRulesSection;
        private Button worldRulesToggleBtn;
        private Image worldRulesToggleImg;
        private Text worldRulesToggleTxt;

        private Text statusFeedbackTxt;
        private Button confirmBtn;
        private Text confirmBtnTxt;
        private Button cancelBtn;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsUiOpen = false;
        }

        private void Awake()
        {
            IsUiOpen = false;
            activeStage = GameProgressState.NextAltarVisitStage;

            // Stage 1 begins at Long Tail so the player intentionally changes it to Short Tail;
            // Stage 2 remembers the already-set Short Tail and introduces "修改世界運行規則".
            selectedShortTail = (activeStage == AltarVisitStage.Act2_WorldRules) && GameProgressState.TailSetToShort;
            selectedModifyWorldRules = false;

            uiFont = LoadChineseFriendlyFont();
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;
            chimeClip = BuildSacredChimeClip();

            if (altarAccentLight != null)
                baseLightIntensity = altarAccentLight.intensity;

            EnsureEventSystem();
            BuildUI();
        }

        private void Start()
        {
            playerController = FindAnyObjectByType<PlayerController>();
            if (playerController != null)
            {
                playerController.AllowEscapeCursorToggle = false;
                playerController.InputLocked = false;
                playerController.SetCursorLocked(true);
            }
        }

        private void OnDestroy()
        {
            IsUiOpen = false;
            if (altarCanvas != null) Destroy(altarCanvas.gameObject);
        }

        private void Update()
        {
            if (playerController == null)
                playerController = FindAnyObjectByType<PlayerController>();

            // Gentle sacred breathing pulse on Altar accent light
            if (altarAccentLight != null && !isSubmitting)
            {
                float pulse = 1f + Mathf.Sin(Time.time * 1.9f) * 0.12f;
                altarAccentLight.intensity = baseLightIntensity * pulse;
            }

            if (isSubmitting) return;

            if (IsUiOpen)
            {
                if (WasEscapePressed())
                {
                    CloseModal();
                }
                return;
            }

            if (UnifiedLevelUiManager.IsOverlayOpen || Time.timeScale <= 0f)
            {
                if (promptObj != null && promptObj.activeSelf) promptObj.SetActive(false);
                return;
            }

            bool inRange = IsPlayerInInteractRange();
            if (promptObj != null && promptObj.activeSelf != inRange)
                promptObj.SetActive(inRange);

            if (inRange && WasInteractPressed())
            {
                OpenModal();
            }
        }

        private bool IsPlayerInInteractRange()
        {
            if (playerController == null) return false;
            Vector3 p = playerController.transform.position;
            Vector3 a = transform.position;
            Vector2 flat = new Vector2(p.x - a.x, p.z - a.z);
            return flat.magnitude <= interactDistance && Mathf.Abs(p.y - a.y) <= 3.5f;
        }

        public void OpenModal()
        {
            if (IsUiOpen || isSubmitting) return;
            IsUiOpen = true;
            if (promptObj != null) promptObj.SetActive(false);

            if (playerController != null)
            {
                playerController.InputLocked = true;
                playerController.SetCursorLocked(false);
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            RefreshOptionVisuals();
            if (modalPanel != null)
            {
                modalPanel.SetActive(true);
                RebuildLayout(cardRT);
            }
        }

        public void CloseModal()
        {
            if (!IsUiOpen || isSubmitting) return;
            IsUiOpen = false;
            if (modalPanel != null) modalPanel.SetActive(false);

            if (playerController != null)
            {
                playerController.InputLocked = false;
                playerController.SetCursorLocked(true);
            }
        }

        private void OnSelectTailLength(bool isShort)
        {
            if (isSubmitting) return;
            selectedShortTail = isShort;
            PlayChime(isShort ? 1.08f : 0.92f, 0.35f);
            RefreshOptionVisuals();
        }

        private void OnToggleWorldRules()
        {
            if (isSubmitting) return;
            selectedModifyWorldRules = !selectedModifyWorldRules;
            PlayChime(selectedModifyWorldRules ? 1.24f : 0.88f, 0.45f);
            RefreshOptionVisuals();
        }

        private void OnConfirmClicked()
        {
            if (isSubmitting) return;
            if (activeStage == AltarVisitStage.Act1_TailOnly && !selectedShortTail)
                return;

            StartCoroutine(ApplyAndReturnToMainMenuRoutine());
        }

        private IEnumerator ApplyAndReturnToMainMenuRoutine()
        {
            isSubmitting = true;
            if (confirmBtn != null) confirmBtn.interactable = false;
            if (cancelBtn != null) cancelBtn.interactable = false;
            if (longTailBtn != null) longTailBtn.interactable = false;
            if (shortTailBtn != null) shortTailBtn.interactable = false;
            if (worldRulesToggleBtn != null) worldRulesToggleBtn.interactable = false;

            PlayChime(1.0f, 0.58f);

            if (selectedShortTail)
                GameProgressState.TailSetToShort = true;

            bool unlockedKingNow = false;
            if (activeStage == AltarVisitStage.Act2_WorldRules && selectedModifyWorldRules)
            {
                GameProgressState.KingModeUnlocked = true;
                unlockedKingNow = true;
            }

            if (statusFeedbackTxt != null)
            {
                statusFeedbackTxt.color = new Color(0.68f, 0.96f, 0.82f, 1f);
                if (activeStage == AltarVisitStage.Act1_TailOnly)
                    statusFeedbackTxt.text = "已將尾巴長度設定為「短尾」——正在返回主畫面……";
                else if (unlockedKingNow)
                    statusFeedbackTxt.text = "世界運行規則已改寫，主畫面已新增「以國王角色遊玩」——正在返回主畫面……";
                else
                    statusFeedbackTxt.text = "祭壇設定已保存——正在返回主畫面……";
            }

            // Luminous white pulse on Altar light while committing settings
            float elapsed = 0f;
            const float dur = 1.05f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                if (altarAccentLight != null)
                {
                    float t = Mathf.Clamp01(elapsed / dur);
                    altarAccentLight.intensity = Mathf.Lerp(baseLightIntensity, baseLightIntensity * 3.2f, Mathf.Sin(t * Mathf.PI));
                }
                yield return null;
            }

            IsUiOpen = false;
            Time.timeScale = 1f;
            SceneManager.LoadScene(mainMenuSceneName);
        }

        private void RefreshOptionVisuals()
        {
            ApplyToggleVisual(longTailBtn, longTailImg, longTailTxt, !selectedShortTail);
            ApplyToggleVisual(shortTailBtn, shortTailImg, shortTailTxt, selectedShortTail);

            bool isStage2 = activeStage == AltarVisitStage.Act2_WorldRules;
            if (worldRulesSection != null)
                worldRulesSection.SetActive(isStage2);

            if (isStage2 && worldRulesToggleBtn != null)
            {
                ApplyToggleVisual(worldRulesToggleBtn, worldRulesToggleImg, worldRulesToggleTxt, selectedModifyWorldRules);
                if (worldRulesToggleTxt != null)
                {
                    worldRulesToggleTxt.text = selectedModifyWorldRules
                        ? "★  已 啟 用  ·  修 改 世 界 運 行 規 則"
                        : "未 啟 用  ·  維 持 原 有 世 界 規 則";
                }
            }

            if (statusFeedbackTxt != null)
            {
                if (!isStage2)
                {
                    if (!selectedShortTail)
                    {
                        statusFeedbackTxt.color = new Color(0.95f, 0.82f, 0.48f, 0.95f);
                        statusFeedbackTxt.text = "目前設定為「長尾」——請切換為「短尾」後再套用。";
                    }
                    else
                    {
                        statusFeedbackTxt.color = new Color(0.68f, 0.95f, 0.86f, 0.98f);
                        statusFeedbackTxt.text = "已選擇「短尾」——點擊下方按鈕寫入設定並返回主畫面。";
                    }
                }
                else
                {
                    if (selectedModifyWorldRules)
                    {
                        statusFeedbackTxt.color = new Color(1.0f, 0.92f, 0.62f, 0.98f);
                        statusFeedbackTxt.text = "已啟用「修改世界運行規則」——返回主畫面後將多出以國王角色遊玩的選項。";
                    }
                    else
                    {
                        statusFeedbackTxt.color = MutedColor;
                        statusFeedbackTxt.text = "可選擇是否啟用「修改世界運行規則」，或直接返回主畫面。";
                    }
                }
            }

            if (confirmBtn != null)
            {
                bool canConfirm = isStage2 || selectedShortTail;
                confirmBtn.interactable = canConfirm;
            }
            if (confirmBtnTxt != null)
            {
                confirmBtnTxt.text = isStage2 ? "套 用 並 返 回 主 畫 面" : "套 用 設 定 並 返 回 主 畫 面";
            }

            RebuildLayout(cardRT);
        }

        private void ApplyToggleVisual(Button btn, Image img, Text txt, bool active)
        {
            if (btn == null || img == null) return;
            ColorBlock cb = btn.colors;
            cb.normalColor = active ? ActiveToggleBg : InactiveToggleBg;
            cb.highlightedColor = active ? GoldBtnHover : SlateBtnHover;
            cb.pressedColor = (active ? ActiveToggleBg : SlateBtnNormal) * 0.85f;
            cb.selectedColor = cb.normalColor;
            btn.colors = cb;
            img.color = Color.white;
            if (txt != null)
                txt.color = active ? GoldBtnText : BodyColor;
        }

        private void BuildUI()
        {
            GameObject canvasObj = new GameObject("AltarSanctuary_UI");
            altarCanvas = canvasObj.AddComponent<Canvas>();
            altarCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            altarCanvas.sortingOrder = 960;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObj.AddComponent<GraphicRaycaster>();

            // 1. Proximity Interaction Prompt
            promptObj = CreatePanelBox("Altar_Interact_Prompt", canvasObj.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 118f), new Vector2(460f, 56f),
                new Color(0.05f, 0.06f, 0.10f, 0.88f), GoldBorder);
            Text pTxt = CreateFixedText("PromptLabel", promptObj.transform,
                "[E] 或左鍵   與 創 世 祭 壇 互 動", 22, FontStyle.Bold, GoldTitle, TextAnchor.MiddleCenter);
            StretchFull(pTxt.rectTransform);
            promptObj.SetActive(false);

            // 2. Fullscreen Altar Ritual Modal
            modalPanel = CreateFullscreenPanel("Altar_Modal_Panel", canvasObj.transform, DimColor);

            GameObject card = CreatePanelBox("Altar_Card", modalPanel.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780f, 560f),
                CardBg, GoldBorder);
            cardRT = card.GetComponent<RectTransform>();
            ConfigureVerticalLayout(card, 52, 42, 40, 18f);

            bool isStage2 = activeStage == AltarVisitStage.Act2_WorldRules;

            CreateLayoutText("AltarTag", card.transform,
                isStage2 ? "ALTAR SANCTUARY · 世界運行核心" : "ALTAR SANCTUARY · 形體參數",
                19, FontStyle.Bold, CyanTag, TextAnchor.MiddleCenter);

            CreateLayoutText("AltarTitle", card.transform, "創 世 祭 壇", 40, FontStyle.Bold,
                GoldTitle, TextAnchor.MiddleCenter);

            CreateLayoutDivider("AltarDiv", card.transform, 560f, new Color(0.92f, 0.78f, 0.42f, 0.42f));

            CreateLayoutText("AltarSubtitle", card.transform,
                isStage2
                    ? "純白光芒自祭壇石面緩緩升起。此刻你已取得世界核心的操作權限，請調整下列選項："
                    : "純白光芒自祭壇石面緩緩升起。你可以在此重新設定兔子的尾巴長度：",
                22, FontStyle.Normal, BodyColor, TextAnchor.MiddleCenter, 1.38f);

            // Section 1: Tail Length Selection
            GameObject tailBox = CreatePanelBox("TailSettingBox", card.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(676f, 118f),
                new Color(0.09f, 0.11f, 0.17f, 0.94f), new Color(1f, 1f, 1f, 0.16f));
            ConfigureVerticalLayout(tailBox, 26, 18, 18, 12f);

            CreateLayoutText("TailLabel", tailBox.transform, "尾 巴 長 度 設 定", 21, FontStyle.Bold,
                GoldTitle, TextAnchor.MiddleCenter);

            GameObject tailRow = CreateHorizontalRow("TailButtonsRow", tailBox.transform, 52f, 22f);
            GameObject longObj = CreateLayoutButton("LongTailBtn", tailRow.transform, "長  尾", 260f, 50f,
                InactiveToggleBg, SlateBtnHover, BodyColor, () => OnSelectTailLength(false));
            longTailBtn = longObj.GetComponent<Button>();
            longTailImg = longObj.GetComponent<Image>();
            longTailTxt = longObj.GetComponentInChildren<Text>();

            GameObject shortObj = CreateLayoutButton("ShortTailBtn", tailRow.transform, "短  尾", 260f, 50f,
                InactiveToggleBg, SlateBtnHover, BodyColor, () => OnSelectTailLength(true));
            shortTailBtn = shortObj.GetComponent<Button>();
            shortTailImg = shortObj.GetComponent<Image>();
            shortTailTxt = shortObj.GetComponentInChildren<Text>();

            // Section 2 (Stage 2 Only): Modify World Operating Rules
            worldRulesSection = CreatePanelBox("WorldRulesBox", card.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(676f, 134f),
                new Color(0.10f, 0.11f, 0.18f, 0.96f), new Color(0.92f, 0.78f, 0.42f, 0.48f));
            ConfigureVerticalLayout(worldRulesSection, 26, 18, 18, 12f);

            CreateLayoutText("WorldRulesLabel", worldRulesSection.transform, "世 界 運 行 規 則 權 限", 21, FontStyle.Bold,
                GoldTitle, TextAnchor.MiddleCenter);

            GameObject rulesRow = CreateHorizontalRow("WorldRulesRow", worldRulesSection.transform, 54f, 0f);
            GameObject rulesBtnObj = CreateLayoutButton("ModifyRulesBtn", rulesRow.transform,
                "未 啟 用  ·  維 持 原 有 世 界 規 則", 542f, 52f,
                InactiveToggleBg, SlateBtnHover, BodyColor, OnToggleWorldRules);
            worldRulesToggleBtn = rulesBtnObj.GetComponent<Button>();
            worldRulesToggleImg = rulesBtnObj.GetComponent<Image>();
            worldRulesToggleTxt = rulesBtnObj.GetComponentInChildren<Text>();

            // Feedback text
            statusFeedbackTxt = CreateLayoutText("AltarFeedback", card.transform, "", 20, FontStyle.Normal,
                MutedColor, TextAnchor.MiddleCenter, 1.30f);

            // Footer action buttons
            GameObject actionRow = CreateHorizontalRow("AltarActionRow", card.transform, 56f, 20f);
            GameObject confirmObj = CreateLayoutButton("ConfirmAltarBtn", actionRow.transform,
                "套 用 設 定 並 返 回 主 畫 面", 360f, 54f,
                GoldBtnNormal, GoldBtnHover, GoldBtnText, OnConfirmClicked);
            confirmBtn = confirmObj.GetComponent<Button>();
            ColorBlock ccb = confirmBtn.colors;
            ccb.disabledColor = new Color(0.24f, 0.25f, 0.30f, 0.50f);
            confirmBtn.colors = ccb;
            confirmBtnTxt = confirmObj.GetComponentInChildren<Text>();

            GameObject cancelObj = CreateLayoutButton("CancelAltarBtn", actionRow.transform,
                "稍 後 再 說", 180f, 54f,
                SlateBtnNormal, SlateBtnHover, Color.white, CloseModal);
            cancelBtn = cancelObj.GetComponent<Button>();

            modalPanel.SetActive(false);
        }

        private void PlayChime(float pitch, float volume)
        {
            if (sfxSource == null || chimeClip == null) return;
            sfxSource.pitch = pitch;
            sfxSource.PlayOneShot(chimeClip, volume);
        }

        private static AudioClip BuildSacredChimeClip()
        {
            const int sr = 44100;
            const float dur = 0.85f;
            int samples = Mathf.RoundToInt(sr * dur);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * 4.6f) * Mathf.Clamp01(t / 0.012f);
                float s = Mathf.Sin(2f * Mathf.PI * 523.25f * t) * 0.50f
                        + Mathf.Sin(2f * Mathf.PI * 783.99f * t) * 0.30f
                        + Mathf.Sin(2f * Mathf.PI * 1046.50f * t) * 0.20f;
                data[i] = s * env * 0.45f;
            }
            AudioClip clip = AudioClip.Create("Altar_SacredChime", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static bool WasInteractPressed()
        {
#if ENABLE_INPUT_SYSTEM
            bool eKey = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
            bool lmb = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            if (eKey || lmb) return true;
#endif
            return Input.GetKeyDown(KeyCode.E) || Input.GetMouseButtonDown(0);
        }

        private static bool WasEscapePressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) return true;
#endif
            return Input.GetKeyDown(KeyCode.Escape);
        }

        #region UI Helpers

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

        private Text CreateFixedText(string name, Transform parent, string content, int fontSize, FontStyle style,
            Color color, TextAnchor alignment)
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
            txt.raycastTarget = false;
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

        private static void ConfigureVerticalLayout(GameObject container, int padH, int padTop, int padBottom, float spacing)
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
            cb.pressedColor = normalColor * 0.85f;
            cb.selectedColor = normalColor;
            cb.fadeDuration = 0.1f;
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
            txt.fontSize = 22;
            txt.fontStyle = FontStyle.Bold;
            txt.color = textColor;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.raycastTarget = false;
            StretchFull(lblObj.GetComponent<RectTransform>());
            return go;
        }

        private static void RebuildLayout(RectTransform rt)
        {
            if (rt == null) return;
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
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
