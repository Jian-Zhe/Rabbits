using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif
using MiniProject.GameFlow;
using MiniProject.Player;
using MiniProject.UI;

namespace MiniProject.Portals
{
    /// <summary>
    /// 符文石碑互動元件：
    /// 1. 在 Edit Mode 與 Play Mode 自動將指定 URP 材質套用到子模型上。
    /// 2. 支援平滑上下懸浮（可同步相位，確保無限階梯傳送時高度完全無縫）。
    /// 3. 玩家靠近並將準心對準石碑（忽略玩家自身、Trigger 與隱形空氣牆遮擋，並支援準心寬容與最近石碑裁決）時，
    ///    符文微光增強，點擊滑鼠左鍵穩定開啟劇情方塊閱讀碑文。
    /// </summary>
    [ExecuteAlways]
    public class RuneStoneInteractable : MonoBehaviour
    {
        [Header("外觀與材質")]
        [SerializeField] private Material runeStoneMaterial = null;
        [SerializeField] private Color baseEmissionColor = new Color(1.5f, 1.6f, 1.8f, 1f);
        [SerializeField] private Color hoverEmissionColor = new Color(2.6f, 2.9f, 3.4f, 1f);

        [Header("靠近點擊互動設定")]
        [SerializeField] private float maxInteractDistance = 4.8f;
        [SerializeField] private float aimAssistAngleDegrees = 11.5f;

        [Header("懸浮上下浮動")]
        [SerializeField] private bool enableFloating = true;
        [SerializeField] private float floatAmplitude = 0.10f;
        [SerializeField] private float floatSpeed = 1.6f;
        [SerializeField] private bool useSynchronizedFloat = true;

        public enum InscriptionSource
        {
            Level2RuneStone,
            AltarAct2RuneStone,
            CustomFields
        }

        [Header("碑文劇情內容")]
        [SerializeField] private InscriptionSource inscriptionSource = InscriptionSource.Level2RuneStone;
        [SerializeField] private string chapterTag = "RUNE STONE · 符文石碑";
        [SerializeField] private string inscriptionTitle = "刻於石碑上的話語";
        [TextArea(2, 6)]
        [SerializeField] private string inscriptionBody =
            "物理將對深信它的實體生效，\n除非已經深知——一切不曾真正存在。";

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly List<RuneStoneInteractable> s_activeStones = new List<RuneStoneInteractable>();
        private static int s_lastEvaluatedFrame = -1;
        private static RuneStoneInteractable s_bestHoveredStone = null;
        private static float s_lastCloseTime = -10f;

        // 獨立碑文視窗（供無 GameFlowManager 的場景如 AltarSanctuary 使用）與靠近提示膠囊
        private static bool s_standaloneOpen = false;
        private static int s_openedStandaloneFrame = -1;
        private static int s_lastStandaloneCloseFrame = -1;
        private static int s_lastInteractFrame = -1;
        private static Canvas s_standaloneCanvas;
        private static GameObject s_standaloneRoot;
        private static Text s_standaloneTagText;
        private static Text s_standaloneTitleText;
        private static Text s_standaloneBodyText;
        private static RectTransform s_standaloneCardRT;
        private static Canvas s_promptCanvas;
        private static GameObject s_promptPillObj;

        public static bool IsAnyStoneFocused => s_bestHoveredStone != null;
        public static int LastInteractFrame => s_lastInteractFrame;
        public static bool IsStandaloneModalOpen => s_standaloneOpen;
        public static int LastStandaloneCloseFrame => s_lastStandaloneCloseFrame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_activeStones.Clear();
            s_lastEvaluatedFrame = -1;
            s_bestHoveredStone = null;
            s_lastCloseTime = -10f;
            s_standaloneOpen = false;
            s_openedStandaloneFrame = -1;
            s_lastStandaloneCloseFrame = -1;
            s_lastInteractFrame = -1;
            s_standaloneCanvas = null;
            s_standaloneRoot = null;
            s_standaloneTagText = null;
            s_standaloneTitleText = null;
            s_standaloneBodyText = null;
            s_standaloneCardRT = null;
            s_promptCanvas = null;
            s_promptPillObj = null;
            s_cachedPlayer = null;
            s_cachedFlowManager = null;
        }

        private Collider _collider;
        private Renderer[] _renderers;
        private MaterialPropertyBlock _mpb;
        private float _hoverBlend = 0f;
        private Vector3 _baseLocalPos;
        private bool _hasBaseLocalPos = false;
        private float _floatPhase = 0f;

        private static PlayerController s_cachedPlayer;
        private static GameFlowManager s_cachedFlowManager;

        private void OnEnable()
        {
            if (Application.isPlaying && !s_activeStones.Contains(this))
            {
                s_activeStones.Add(this);
            }
            CacheAndApplyMaterial();
        }

        private void OnDisable()
        {
            s_activeStones.Remove(this);
            if (s_bestHoveredStone == this) s_bestHoveredStone = null;
            if (s_activeStones.Count == 0 && s_promptPillObj != null)
            {
                s_promptPillObj.SetActive(false);
            }
        }

        private void Start()
        {
            CacheAndApplyMaterial();
            if (Application.isPlaying)
            {
                _baseLocalPos = transform.localPosition;
                _hasBaseLocalPos = true;
                _floatPhase = useSynchronizedFloat
                    ? 0f
                    : (transform.position.x * 1.7f + transform.position.z * 2.3f);
            }
        }

        private void CacheAndApplyMaterial()
        {
            if (_collider == null) _collider = GetComponent<Collider>();
            _renderers = GetComponentsInChildren<Renderer>(true);

            if (runeStoneMaterial != null && _renderers != null)
            {
                for (int i = 0; i < _renderers.Length; i++)
                {
                    if (_renderers[i] != null && _renderers[i].sharedMaterial != runeStoneMaterial)
                    {
                        _renderers[i].sharedMaterial = runeStoneMaterial;
                    }
                }
            }
        }

        private void Update()
        {
            if (!Application.isPlaying)
            {
                if (_renderers == null || _renderers.Length == 0) CacheAndApplyMaterial();
                return;
            }

            if (Time.timeScale <= 0f)
            {
                UpdateHoverVisual(false);
                if (s_promptPillObj != null && s_promptPillObj.activeSelf)
                    s_promptPillObj.SetActive(false);
                return;
            }

            if (enableFloating && _hasBaseLocalPos)
            {
                float offsetY = Mathf.Sin(Time.time * floatSpeed + _floatPhase) * floatAmplitude;
                transform.localPosition = _baseLocalPos + new Vector3(0f, offsetY, 0f);
            }

            if (_renderers == null || _renderers.Length == 0) CacheAndApplyMaterial();

            // 每幀統一從所有符文石碑中選出「準心最精準對準且未被實體樓梯遮擋」的那一座，避免多座石碑互搶判定
            if (s_lastEvaluatedFrame != Time.frameCount)
            {
                s_lastEvaluatedFrame = Time.frameCount;
                if (s_standaloneOpen)
                {
                    s_bestHoveredStone = null;
                    UpdateReadPromptVisibility(false);
                    if (s_openedStandaloneFrame != Time.frameCount && WasCloseStandaloneKeyPressed())
                        CloseStandaloneInscription();
                }
                else
                {
                    EvaluateBestHoveredStoneAndInteract();
                }
            }

            UpdateHoverVisual(s_bestHoveredStone == this);
        }

        private static void EvaluateBestHoveredStoneAndInteract()
        {
            s_bestHoveredStone = null;

            if (s_cachedPlayer == null) s_cachedPlayer = FindAnyObjectByType<PlayerController>();
            if (s_cachedFlowManager == null) s_cachedFlowManager = FindAnyObjectByType<GameFlowManager>();

            if (s_cachedPlayer == null ||
                s_cachedPlayer.InputLocked ||
                Cursor.lockState != CursorLockMode.Locked ||
                UnifiedLevelUiManager.IsOverlayOpen)
            {
                UpdateReadPromptVisibility(false);
                return;
            }

            Camera cam = s_cachedPlayer.CameraTransform != null
                ? s_cachedPlayer.CameraTransform.GetComponent<Camera>()
                : Camera.main;
            if (cam == null) cam = Camera.main;
            if (cam == null)
            {
                UpdateReadPromptVisibility(false);
                return;
            }

            Vector3 camPos = cam.transform.position;
            Vector3 camFwd = cam.transform.forward;
            Ray aimRay = new Ray(camPos, camFwd);

            RuneStoneInteractable best = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < s_activeStones.Count; i++)
            {
                RuneStoneInteractable stone = s_activeStones[i];
                if (stone == null || !stone.isActiveAndEnabled) continue;

                if (stone.EvaluateAimScore(aimRay, camPos, camFwd, s_cachedPlayer.transform, out float score))
                {
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = stone;
                    }
                }
            }

            s_bestHoveredStone = best;
            bool showPrompt = s_bestHoveredStone != null && (Time.unscaledTime - s_lastCloseTime > 0.12f);
            UpdateReadPromptVisibility(showPrompt);

            if (s_bestHoveredStone != null &&
                Time.unscaledTime - s_lastCloseTime > 0.20f &&
                WasEKeyPressed())
            {
                s_lastInteractFrame = Time.frameCount;
                UpdateReadPromptVisibility(false);
                StoryPage insc = s_bestHoveredStone.ResolveInscription();
                if (s_cachedFlowManager != null)
                {
                    s_cachedFlowManager.ShowRuneStoneInscription(
                        insc.chapterTag,
                        insc.title,
                        insc.body,
                        onClosed: () => s_lastCloseTime = Time.unscaledTime);
                }
                else
                {
                    ShowStandaloneInscription(insc);
                }
            }
        }

        private static void UpdateReadPromptVisibility(bool visible)
        {
            if (visible)
            {
                EnsureReadPromptUi();
                if (s_promptPillObj != null && !s_promptPillObj.activeSelf)
                    s_promptPillObj.SetActive(true);
            }
            else if (s_promptPillObj != null && s_promptPillObj.activeSelf)
            {
                s_promptPillObj.SetActive(false);
            }
        }

        private static void EnsureReadPromptUi()
        {
            if (s_promptCanvas != null && s_promptPillObj != null) return;

            Font uiFont = null;
            try
            {
                uiFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft JhengHei", "Microsoft YaHei", "PingFang TC", "Noto Sans TC", "Arial" }, 22);
            }
            catch { }
            if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            GameObject cObj = new GameObject("RuneStone_ReadPrompt_UI");
            s_promptCanvas = cObj.AddComponent<Canvas>();
            s_promptCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            s_promptCanvas.sortingOrder = 510;

            CanvasScaler scaler = cObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            s_promptPillObj = new GameObject("Read_Prompt_Pill", typeof(RectTransform));
            s_promptPillObj.transform.SetParent(cObj.transform, false);
            Image bg = s_promptPillObj.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.06f, 0.10f, 0.88f);
            bg.raycastTarget = false;
            Outline ol = s_promptPillObj.AddComponent<Outline>();
            ol.effectColor = new Color(0.92f, 0.78f, 0.42f, 0.76f);
            ol.effectDistance = new Vector2(2f, -2f);

            RectTransform rt = s_promptPillObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, 96f);
            rt.sizeDelta = new Vector2(180f, 44f);

            GameObject txtObj = new GameObject("PromptText", typeof(RectTransform));
            txtObj.transform.SetParent(s_promptPillObj.transform, false);
            Text txt = txtObj.AddComponent<Text>();
            txt.font = uiFont;
            txt.text = "[E]  閱讀";
            txt.fontSize = 20;
            txt.fontStyle = FontStyle.Bold;
            txt.color = new Color(1.0f, 0.91f, 0.62f, 1f);
            txt.alignment = TextAnchor.MiddleCenter;
            txt.raycastTarget = false;
            RectTransform trt = txtObj.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;

            s_promptPillObj.SetActive(false);
        }

        private StoryPage ResolveInscription()
        {
            switch (inscriptionSource)
            {
                case InscriptionSource.AltarAct2RuneStone:
                    return StoryContentData.AltarAct2RuneStoneInscription;
                case InscriptionSource.CustomFields:
                    return new StoryPage(chapterTag, inscriptionTitle, inscriptionBody);
                default:
                    return StoryContentData.RuneStoneInscription;
            }
        }

        private bool EvaluateAimScore(Ray aimRay, Vector3 camPos, Vector3 camFwd, Transform playerRoot, out float score)
        {
            score = float.MaxValue;

            // 使用實際位置計算寬容包圍盒（就算浮動剛更新也立即準確）
            Bounds hitBounds = _collider != null
                ? _collider.bounds
                : new Bounds(transform.position + Vector3.up * 0.64f, new Vector3(0.6f, 1.35f, 0.6f));
            hitBounds.Expand(0.24f);

            float effectiveRange = Mathf.Max(maxInteractDistance, 4.5f);
            Vector3 closestPoint = hitBounds.ClosestPoint(camPos);
            float camToPlayerDist = playerRoot != null ? Vector3.Distance(camPos, playerRoot.position) : 0f;
            float playerDist = playerRoot != null
                ? Vector3.Distance(playerRoot.position, hitBounds.ClosestPoint(playerRoot.position))
                : Vector3.Distance(camPos, closestPoint);
            float maxRayDist = effectiveRange + (camToPlayerDist > 1.2f ? camToPlayerDist + 0.8f : 0f);
            float dist = Vector3.Distance(camPos, closestPoint);
            if (playerDist > effectiveRange || dist > maxRayDist) return false;

            // 1) 直接命中寬容包圍盒或自身 Collider（最優先）
            bool directHit = hitBounds.IntersectRay(aimRay, out float hitDist) && hitDist <= maxRayDist;
            float angleDeg = 0f;

            if (!directHit)
            {
                // 2) 準心角度寬容：計算視線射線距離石碑中心 / 最近點的夾角
                Vector3 toCenter = hitBounds.center - camPos;
                float centerDist = toCenter.magnitude;
                if (centerDist < 0.001f || centerDist > maxRayDist + 0.6f) return false;

                angleDeg = Vector3.Angle(camFwd, toCenter / centerDist);
                if (angleDeg > aimAssistAngleDegrees) return false;
                hitDist = centerDist;
            }

            // 3) 視線遮擋檢測：僅阻擋「真正可見的實體障礙物」，完全忽略玩家自身、Trigger 與隱形空氣牆
            Vector3 targetPt = directHit ? aimRay.GetPoint(hitDist) : hitBounds.center;
            if (IsBlockedByVisibleObstacle(camPos, targetPt, playerRoot))
            {
                return false;
            }

            // 分數越低越優先（直接命中優先於角度寬容，同為直接命中則越近越優先）
            score = (directHit ? 0f : 10f + angleDeg) + dist * 0.25f;
            return true;
        }

        private bool IsBlockedByVisibleObstacle(Vector3 origin, Vector3 targetPoint, Transform playerRoot)
        {
            Vector3 dir = targetPoint - origin;
            float dist = dir.magnitude;
            if (dist <= 0.15f) return false;

            RaycastHit[] hits = Physics.RaycastAll(origin, dir / dist, dist - 0.12f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;

                // 忽略自身石碑與玩家自身（包含 CharacterController 與角色模型）
                if (col == _collider || col.transform.IsChildOf(transform)) continue;
                if (playerRoot != null && (col.transform == playerRoot || col.transform.IsChildOf(playerRoot))) continue;

                // 忽略隱形空氣牆（例如 wall1..4 或 Tower_Collider_*：沒有啟用的 MeshRenderer）
                Renderer rend = col.GetComponent<Renderer>();
                if (rend == null || !rend.enabled) continue;

                // 碰到其他可見的實體（例如樓梯主體或實牆），才視為被遮擋
                return true;
            }
            return false;
        }

        private void UpdateHoverVisual(bool hovered)
        {
            float target = hovered ? 1f : 0f;
            float next = Mathf.MoveTowards(_hoverBlend, target, Time.deltaTime * 8f);
            if (Mathf.Approximately(next, _hoverBlend) && _mpb != null) return;

            _hoverBlend = next;
            if (_renderers == null || _renderers.Length == 0) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();

            Color col = Color.Lerp(baseEmissionColor, hoverEmissionColor, _hoverBlend);
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] == null) continue;
                _renderers[i].GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionColorId, col);
                _renderers[i].SetPropertyBlock(_mpb);
            }
        }

        private static void ShowStandaloneInscription(StoryPage insc)
        {
            if (s_standaloneOpen) return;
            EnsureStandaloneUi();

            s_standaloneOpen = true;
            s_openedStandaloneFrame = Time.frameCount;
            if (s_cachedPlayer != null)
            {
                s_cachedPlayer.InputLocked = true;
                s_cachedPlayer.SetCursorLocked(false);
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (s_standaloneTagText != null) s_standaloneTagText.text = insc.chapterTag;
            if (s_standaloneTitleText != null) s_standaloneTitleText.text = insc.title;
            if (s_standaloneBodyText != null) s_standaloneBodyText.text = insc.body;
            if (s_standaloneRoot != null) s_standaloneRoot.SetActive(true);

            if (s_standaloneCardRT != null)
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(s_standaloneCardRT);
            }
        }

        private static void CloseStandaloneInscription()
        {
            if (!s_standaloneOpen) return;
            s_standaloneOpen = false;
            s_lastCloseTime = Time.unscaledTime;
            s_lastStandaloneCloseFrame = Time.frameCount;

            if (s_standaloneRoot != null) s_standaloneRoot.SetActive(false);

            if (s_cachedPlayer != null)
            {
                s_cachedPlayer.InputLocked = false;
                s_cachedPlayer.SetCursorLocked(true);
            }
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private static void EnsureStandaloneUi()
        {
            if (s_standaloneCanvas != null && s_standaloneRoot != null) return;

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                esObj.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
                esObj.AddComponent<InputSystemUIInputModule>();
#else
                esObj.AddComponent<StandaloneInputModule>();
#endif
            }

            Font uiFont = null;
            try
            {
                uiFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft JhengHei", "Microsoft YaHei", "PingFang TC", "Noto Sans TC", "Arial" }, 24);
            }
            catch { }
            if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            GameObject canvasObj = new GameObject("RuneStone_Standalone_UI");
            s_standaloneCanvas = canvasObj.AddComponent<Canvas>();
            s_standaloneCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            s_standaloneCanvas.sortingOrder = 520;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObj.AddComponent<GraphicRaycaster>();

            GameObject overlay = new GameObject("Overlay", typeof(RectTransform));
            overlay.transform.SetParent(canvasObj.transform, false);
            Image dim = overlay.AddComponent<Image>();
            dim.color = new Color(0.02f, 0.03f, 0.06f, 0.58f);
            RectTransform ovRt = overlay.GetComponent<RectTransform>();
            ovRt.anchorMin = Vector2.zero;
            ovRt.anchorMax = Vector2.one;
            ovRt.offsetMin = Vector2.zero;
            ovRt.offsetMax = Vector2.zero;

            GameObject card = new GameObject("Inscription_Card", typeof(RectTransform));
            card.transform.SetParent(overlay.transform, false);
            Image cardBg = card.AddComponent<Image>();
            cardBg.color = new Color(0.06f, 0.07f, 0.11f, 0.94f);
            Outline cardBorder = card.AddComponent<Outline>();
            cardBorder.effectColor = new Color(0.92f, 0.78f, 0.42f, 0.78f);
            cardBorder.effectDistance = new Vector2(2f, -2f);

            s_standaloneCardRT = card.GetComponent<RectTransform>();
            s_standaloneCardRT.anchorMin = new Vector2(0.5f, 0.5f);
            s_standaloneCardRT.anchorMax = new Vector2(0.5f, 0.5f);
            s_standaloneCardRT.sizeDelta = new Vector2(820f, 0f);

            VerticalLayoutGroup vlg = card.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(46, 46, 36, 34);
            vlg.spacing = 18f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = card.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Chapter tag
            GameObject tagObj = new GameObject("ChapterTag", typeof(RectTransform));
            tagObj.transform.SetParent(card.transform, false);
            s_standaloneTagText = tagObj.AddComponent<Text>();
            s_standaloneTagText.font = uiFont;
            s_standaloneTagText.fontSize = 18;
            s_standaloneTagText.color = new Color(0.86f, 0.74f, 0.44f, 0.92f);
            s_standaloneTagText.alignment = TextAnchor.MiddleLeft;

            // Title
            GameObject titleObj = new GameObject("TitleText", typeof(RectTransform));
            titleObj.transform.SetParent(card.transform, false);
            s_standaloneTitleText = titleObj.AddComponent<Text>();
            s_standaloneTitleText.font = uiFont;
            s_standaloneTitleText.fontSize = 32;
            s_standaloneTitleText.fontStyle = FontStyle.Bold;
            s_standaloneTitleText.color = new Color(1.0f, 0.91f, 0.62f, 1f);
            s_standaloneTitleText.alignment = TextAnchor.MiddleLeft;

            // Thin gold divider
            GameObject divObj = new GameObject("Divider", typeof(RectTransform));
            divObj.transform.SetParent(card.transform, false);
            Image divImg = divObj.AddComponent<Image>();
            divImg.color = new Color(0.92f, 0.78f, 0.42f, 0.35f);
            LayoutElement divLe = divObj.AddComponent<LayoutElement>();
            divLe.preferredHeight = 2f;

            // Body
            GameObject bodyObj = new GameObject("BodyText", typeof(RectTransform));
            bodyObj.transform.SetParent(card.transform, false);
            s_standaloneBodyText = bodyObj.AddComponent<Text>();
            s_standaloneBodyText.font = uiFont;
            s_standaloneBodyText.fontSize = 26;
            s_standaloneBodyText.lineSpacing = 1.55f;
            s_standaloneBodyText.color = new Color(0.93f, 0.94f, 0.98f, 1f);
            s_standaloneBodyText.alignment = TextAnchor.UpperLeft;
            LayoutElement bodyLe = bodyObj.AddComponent<LayoutElement>();
            bodyLe.minHeight = 96f;

            // Footer button row
            GameObject footer = new GameObject("FooterRow", typeof(RectTransform));
            footer.transform.SetParent(card.transform, false);
            HorizontalLayoutGroup hlg = footer.AddComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleRight;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            LayoutElement footerLe = footer.AddComponent<LayoutElement>();
            footerLe.preferredHeight = 52f;

            GameObject btnObj = new GameObject("CloseButton", typeof(RectTransform));
            btnObj.transform.SetParent(footer.transform, false);
            Image btnBg = btnObj.AddComponent<Image>();
            btnBg.color = new Color(0.18f, 0.21f, 0.30f, 1f);
            Outline btnOl = btnObj.AddComponent<Outline>();
            btnOl.effectColor = new Color(0.92f, 0.78f, 0.42f, 0.72f);
            btnOl.effectDistance = new Vector2(1.5f, -1.5f);
            RectTransform btnRt = btnObj.GetComponent<RectTransform>();
            btnRt.sizeDelta = new Vector2(168f, 46f);

            Button btn = btnObj.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.highlightedColor = new Color(0.30f, 0.34f, 0.46f, 1f);
            cb.pressedColor = new Color(0.13f, 0.15f, 0.22f, 1f);
            btn.colors = cb;
            btn.onClick.AddListener(CloseStandaloneInscription);

            GameObject btnTxtObj = new GameObject("Label", typeof(RectTransform));
            btnTxtObj.transform.SetParent(btnObj.transform, false);
            Text btnTxt = btnTxtObj.AddComponent<Text>();
            btnTxt.font = uiFont;
            btnTxt.text = "繼續";
            btnTxt.fontSize = 22;
            btnTxt.alignment = TextAnchor.MiddleCenter;
            btnTxt.color = new Color(1f, 0.95f, 0.82f, 1f);
            RectTransform btnTxtRt = btnTxtObj.GetComponent<RectTransform>();
            btnTxtRt.anchorMin = Vector2.zero;
            btnTxtRt.anchorMax = Vector2.one;
            btnTxtRt.offsetMin = Vector2.zero;
            btnTxtRt.offsetMax = Vector2.zero;

            s_standaloneRoot = overlay;
            s_standaloneRoot.SetActive(false);
        }

        private static bool WasCloseStandaloneKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null &&
                (Keyboard.current.escapeKey.wasPressedThisFrame ||
                 Keyboard.current.spaceKey.wasPressedThisFrame ||
                 Keyboard.current.enterKey.wasPressedThisFrame ||
                 Keyboard.current.eKey.wasPressedThisFrame))
                return true;
#endif
            return Input.GetKeyDown(KeyCode.Escape) ||
                   Input.GetKeyDown(KeyCode.Space) ||
                   Input.GetKeyDown(KeyCode.Return) ||
                   Input.GetKeyDown(KeyCode.E);
        }

        private static bool WasEKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                return true;
#endif
            return Input.GetKeyDown(KeyCode.E);
        }
    }
}
