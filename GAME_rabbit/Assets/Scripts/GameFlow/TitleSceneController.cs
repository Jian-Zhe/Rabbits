using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace MiniProject.GameFlow
{
    /// <summary>
    /// Standalone Title Screen controller for Assets/Scenes/TitleScene.unity:
    /// 1. Displays the full-screen background artwork (title_image_01) alone at start.
    /// 2. After a brief pause, smoothly fades in the game title ("How the Rabbit Lost Its Long Tail")
    ///    along with the "開始遊戲" and "結束遊戲" buttons.
    /// </summary>
    public class TitleSceneController : MonoBehaviour
    {
        [Header("Background & Title")]
        [SerializeField] private Texture2D backgroundTexture;
        [SerializeField] private string gameTitle = "How the Rabbit Lost Its Long Tail";
        [SerializeField] private string startSceneName = "RabbitKingdom_Night";
        [SerializeField] private string kingModeSceneName = "Ending_KingSpeech_Cutscene";

        [Header("Fade-In Timing")]
        [SerializeField] private float delayBeforeFadeIn = 1.4f;
        [SerializeField] private float uiFadeDuration = 1.5f;

        private static readonly Color GoldTitle = new Color(1.0f, 0.92f, 0.66f, 1f);
        private static readonly Color GoldBtnNormal = new Color(0.84f, 0.68f, 0.28f, 0.96f);
        private static readonly Color GoldBtnHover = new Color(0.96f, 0.82f, 0.42f, 1f);
        private static readonly Color GoldBtnText = new Color(0.08f, 0.08f, 0.10f, 1f);
        private static readonly Color KingBtnNormal = new Color(0.70f, 0.50f, 0.16f, 0.98f);
        private static readonly Color KingBtnHover = new Color(0.88f, 0.68f, 0.26f, 1f);
        private static readonly Color NewGameBtnNormal = new Color(0.18f, 0.25f, 0.36f, 0.95f);
        private static readonly Color NewGameBtnHover = new Color(0.28f, 0.38f, 0.54f, 1f);
        private static readonly Color QuitBtnNormal = new Color(0.12f, 0.13f, 0.18f, 0.92f);
        private static readonly Color QuitBtnHover = new Color(0.32f, 0.17f, 0.20f, 0.98f);

        private Canvas titleCanvas;
        private CanvasGroup overlayGroup;
        private CanvasGroup blackoutGroup;
        private Font uiFont;
        private bool isTransitioning;

        private void Awake()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            uiFont = LoadChineseFriendlyFont();
            EnsureEventSystem();
            BuildTitleUI();
        }

        private void Start()
        {
            StartCoroutine(FadeInTitleOverlayRoutine());
        }

        private void OnDestroy()
        {
            if (titleCanvas != null)
                Destroy(titleCanvas.gameObject);
        }

        private IEnumerator FadeInTitleOverlayRoutine()
        {
            if (overlayGroup == null) yield break;

            overlayGroup.alpha = 0f;
            overlayGroup.interactable = false;
            overlayGroup.blocksRaycasts = false;

            if (delayBeforeFadeIn > 0f)
                yield return new WaitForSecondsRealtime(delayBeforeFadeIn);

            float elapsed = 0f;
            float dur = Mathf.Max(0.1f, uiFadeDuration);
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                overlayGroup.alpha = t * t * (3f - 2f * t);
                yield return null;
            }

            overlayGroup.alpha = 1f;
            overlayGroup.interactable = true;
            overlayGroup.blocksRaycasts = true;
        }

        private void OnNewGameClicked()
        {
            if (isTransitioning) return;
            GameProgressState.ResetAllProgress();
            GameProgressState.PendingOpeningFamilyDialogue = true;
            StartCoroutine(TransitionToSceneRoutine(string.IsNullOrEmpty(startSceneName) ? "RabbitKingdom_Night" : startSceneName));
        }

        private void OnContinueGameClicked()
        {
            if (isTransitioning) return;
            if (GameProgressState.KingModeUnlocked)
            {
                GameProgressState.ClearLastPlayedScene();
                GameProgressState.PendingOpeningFamilyDialogue = false;
                StartCoroutine(TransitionToSceneRoutine(string.IsNullOrEmpty(kingModeSceneName) ? "RabbitKingdom_Night" : kingModeSceneName));
            }
            else if (!string.IsNullOrEmpty(GameProgressState.LastPlayedScene))
            {
                string resumeScene = GameProgressState.LastPlayedScene;
                AltarVisitStage savedStage = GameProgressState.LastAltarVisitStage;
                GameProgressState.ClearLastPlayedScene();
                GameProgressState.PendingOpeningFamilyDialogue = false;

                if (resumeScene == "BrokenPortalScene")
                {
                    GameFlowManager.ResumeGameplayDirectlyOnNextSceneLoad();
                }
                else if (resumeScene == "AltarSanctuary")
                {
                    GameProgressState.NextAltarVisitStage = savedStage;
                    GameProgressState.HasExplicitAltarVisitStage = true;
                }

                StartCoroutine(TransitionToSceneRoutine(resumeScene));
            }
            else if (GameProgressState.Level2Cleared)
            {
                GameProgressState.NextAltarVisitStage = AltarVisitStage.Act2_WorldRules;
                GameProgressState.HasExplicitAltarVisitStage = true;
                GameProgressState.PendingOpeningFamilyDialogue = false;
                StartCoroutine(TransitionToSceneRoutine("AltarSanctuary"));
            }
            else
            {
                GameProgressState.PendingOpeningFamilyDialogue = true;
                StartCoroutine(TransitionToSceneRoutine(string.IsNullOrEmpty(startSceneName) ? "RabbitKingdom_Night" : startSceneName));
            }
        }

        private IEnumerator TransitionToSceneRoutine(string targetScene)
        {
            isTransitioning = true;
            if (overlayGroup != null)
            {
                overlayGroup.interactable = false;
                overlayGroup.blocksRaycasts = false;
            }

            if (blackoutGroup != null)
            {
                blackoutGroup.blocksRaycasts = true;
                float elapsed = 0f;
                const float fadeOutDur = 0.55f;
                while (elapsed < fadeOutDur)
                {
                    elapsed += Time.unscaledDeltaTime;
                    blackoutGroup.alpha = Mathf.Clamp01(elapsed / fadeOutDur);
                    yield return null;
                }
                blackoutGroup.alpha = 1f;
            }

            SceneManager.LoadScene(targetScene);
        }

        private void OnQuitGameClicked()
        {
            if (isTransitioning) return;
            Time.timeScale = 1f;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void BuildTitleUI()
        {
            GameObject cObj = new GameObject("TitleScene_Canvas");
            titleCanvas = cObj.AddComponent<Canvas>();
            titleCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            titleCanvas.sortingOrder = 100;

            CanvasScaler scaler = cObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            cObj.AddComponent<GraphicRaycaster>();

            // Solid dark backdrop behind background artwork
            GameObject bgBack = new GameObject("Backdrop", typeof(RectTransform));
            bgBack.transform.SetParent(cObj.transform, false);
            Image backImg = bgBack.AddComponent<Image>();
            backImg.color = Color.black;
            backImg.raycastTarget = false;
            StretchFull(bgBack.GetComponent<RectTransform>());

            // Full-screen background artwork (title_image_01)
            GameObject artObj = new GameObject("Title_Background_Image", typeof(RectTransform));
            artObj.transform.SetParent(cObj.transform, false);
            RawImage raw = artObj.AddComponent<RawImage>();
            raw.texture = backgroundTexture;
            raw.color = backgroundTexture != null ? Color.white : new Color(0.05f, 0.06f, 0.10f, 1f);
            raw.raycastTarget = false;
            StretchFull(artObj.GetComponent<RectTransform>());

            if (backgroundTexture != null && backgroundTexture.height > 0)
            {
                AspectRatioFitter fitter = artObj.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fitter.aspectRatio = (float)backgroundTexture.width / backgroundTexture.height;
            }

            // Fade-in UI container (starts completely hidden so only the artwork is visible first)
            GameObject overlayObj = new GameObject("Title_Overlay_Group", typeof(RectTransform));
            overlayObj.transform.SetParent(cObj.transform, false);
            StretchFull(overlayObj.GetComponent<RectTransform>());
            overlayGroup = overlayObj.AddComponent<CanvasGroup>();
            overlayGroup.alpha = 0f;
            overlayGroup.interactable = false;
            overlayGroup.blocksRaycasts = false;

            // Subtle dark scrim behind bottom/upper UI for crisp readability
            GameObject topScrim = new GameObject("Top_Scrim", typeof(RectTransform));
            topScrim.transform.SetParent(overlayObj.transform, false);
            Image topImg = topScrim.AddComponent<Image>();
            topImg.color = new Color(0.02f, 0.03f, 0.06f, 0.34f);
            topImg.raycastTarget = false;
            RectTransform topRT = topScrim.GetComponent<RectTransform>();
            topRT.anchorMin = new Vector2(0f, 0.72f);
            topRT.anchorMax = new Vector2(1f, 1f);
            topRT.offsetMin = Vector2.zero;
            topRT.offsetMax = Vector2.zero;

            // Game Title at top-center
            GameObject titleObj = new GameObject("Game_Title_Text", typeof(RectTransform));
            titleObj.transform.SetParent(overlayObj.transform, false);
            Text titleTxt = titleObj.AddComponent<Text>();
            titleTxt.font = uiFont;
            titleTxt.text = gameTitle;
            titleTxt.fontSize = 62;
            titleTxt.fontStyle = FontStyle.Bold;
            titleTxt.color = GoldTitle;
            titleTxt.alignment = TextAnchor.MiddleCenter;
            titleTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            titleTxt.verticalOverflow = VerticalWrapMode.Overflow;
            titleTxt.raycastTarget = false;

            Outline titleOutline = titleObj.AddComponent<Outline>();
            titleOutline.effectColor = new Color(0.02f, 0.02f, 0.04f, 0.92f);
            titleOutline.effectDistance = new Vector2(3f, -3f);

            Shadow titleShadow = titleObj.AddComponent<Shadow>();
            titleShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            titleShadow.effectDistance = new Vector2(0f, -6f);

            RectTransform titleRT = titleObj.GetComponent<RectTransform>();
            titleRT.anchorMin = new Vector2(0.5f, 1f);
            titleRT.anchorMax = new Vector2(0.5f, 1f);
            titleRT.pivot = new Vector2(0.5f, 1f);
            titleRT.anchoredPosition = new Vector2(0f, -72f);
            titleRT.sizeDelta = new Vector2(1500f, 140f);

            // Action Buttons at bottom-center
            GameObject btnCol = new GameObject("Buttons_Container", typeof(RectTransform));
            btnCol.transform.SetParent(overlayObj.transform, false);
            RectTransform btnColRT = btnCol.GetComponent<RectTransform>();
            btnColRT.anchorMin = new Vector2(0.5f, 0f);
            btnColRT.anchorMax = new Vector2(0.5f, 0f);
            btnColRT.pivot = new Vector2(0.5f, 0f);
            btnColRT.anchoredPosition = new Vector2(0f, 56f);
            btnColRT.sizeDelta = new Vector2(380f, 220f);

            VerticalLayoutGroup vlg = btnCol.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 14f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = false;
            vlg.childForceExpandHeight = false;

            if (GameProgressState.HasSavedProgress)
            {
                if (GameProgressState.KingModeUnlocked)
                {
                    CreateButton("ContinueKingBtn", btnCol.transform, "以 國 王 角 色 遊 玩", 340f, 60f,
                        KingBtnNormal, KingBtnHover, GoldTitle, OnContinueGameClicked);
                }
                else
                {
                    CreateButton("ContinueGameBtn", btnCol.transform, "繼 續 遊 戲", 340f, 60f,
                        GoldBtnNormal, GoldBtnHover, GoldBtnText, OnContinueGameClicked);
                }
            }

            CreateButton("NewGameBtn", btnCol.transform, "新 遊 戲", 340f, 56f,
                GameProgressState.HasSavedProgress ? NewGameBtnNormal : GoldBtnNormal,
                GameProgressState.HasSavedProgress ? NewGameBtnHover : GoldBtnHover,
                GameProgressState.HasSavedProgress ? Color.white : GoldBtnText,
                OnNewGameClicked);

            CreateButton("QuitGameBtn", btnCol.transform, "結 束 遊 戲", 340f, 52f,
                QuitBtnNormal, QuitBtnHover, Color.white, OnQuitGameClicked);

            // Blackout overlay for smooth scene transition
            GameObject blackObj = new GameObject("Transition_Blackout", typeof(RectTransform));
            blackObj.transform.SetParent(cObj.transform, false);
            Image blackImg = blackObj.AddComponent<Image>();
            blackImg.color = Color.black;
            blackImg.raycastTarget = false;
            StretchFull(blackObj.GetComponent<RectTransform>());
            blackoutGroup = blackObj.AddComponent<CanvasGroup>();
            blackoutGroup.alpha = 0f;
            blackoutGroup.interactable = false;
            blackoutGroup.blocksRaycasts = false;
        }

        private void CreateButton(
            string name,
            Transform parent,
            string label,
            float width,
            float height,
            Color normalCol,
            Color hoverCol,
            Color textCol,
            UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(width, height);

            Image img = go.AddComponent<Image>();
            img.color = normalCol;

            Outline ol = go.AddComponent<Outline>();
            ol.effectColor = new Color(0.92f, 0.78f, 0.42f, 0.65f);
            ol.effectDistance = new Vector2(1.5f, -1.5f);

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(hoverCol.r / Mathf.Max(0.01f, normalCol.r),
                                            hoverCol.g / Mathf.Max(0.01f, normalCol.g),
                                            hoverCol.b / Mathf.Max(0.01f, normalCol.b), 1f);
            cb.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
            cb.fadeDuration = 0.10f;
            btn.colors = cb;
            btn.onClick.AddListener(onClick);

            GameObject lblObj = new GameObject("Label", typeof(RectTransform));
            lblObj.transform.SetParent(go.transform, false);
            Text txt = lblObj.AddComponent<Text>();
            txt.font = uiFont;
            txt.text = label;
            txt.fontSize = 25;
            txt.fontStyle = FontStyle.Bold;
            txt.color = textCol;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.raycastTarget = false;
            StretchFull(lblObj.GetComponent<RectTransform>());
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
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

        private static Font LoadChineseFriendlyFont()
        {
            try
            {
                Font osFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft JhengHei", "Microsoft YaHei", "PingFang TC", "Noto Sans TC", "Arial" },
                    26);
                if (osFont != null) return osFont;
            }
            catch { }
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
    }
}
