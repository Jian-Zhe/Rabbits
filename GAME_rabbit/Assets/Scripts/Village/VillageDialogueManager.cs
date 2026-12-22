using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif
using MiniProject.Player;
using MiniProject.UI;

namespace MiniProject.Village
{
    /// <summary>
    /// Interactive dialogue controller for RabbitKingdom_Night.unity.
    /// Lets the player walk up to any roadside rabbit NPC and ask why they still have long tails;
    /// each rabbit responds with a distinct line conveying "一直以來都是這樣" and complete confusion
    /// about what the protagonist means.
    /// </summary>
    public class VillageDialogueManager : MonoBehaviour
    {
        public static bool IsDialogueOpen { get; private set; }

        [SerializeField] private float talkRadius = 3.8f;

        private static readonly string[] ProtagonistQuestions =
        {
            "「等等……我明明才剛在祭壇把大家的尾巴改成短尾，你們怎麼都還是長尾巴？」",
            "「你們不覺得奇怪嗎？為什麼大家身後依然拖著長長的尾巴？」",
            "「我剛剛才把尾巴長度設定成短尾……你們怎麼看起來跟之前完全一樣？」",
            "「請問一下，大家不應該是短尾巴嗎？為什麼還是長尾巴呢？」"
        };

        private static readonly (string speaker, string reply)[] VillagerReplies =
        {
            ("路邊的兔子", "「長尾巴？你在說什麼呀？兔子一直以來不都是長尾巴嗎？」"),
            ("散步的居民兔", "「短尾？我活了這麼久從來沒聽過有兔子是短尾巴的呢，你是不是沒睡飽？」"),
            ("提燈旁的小兔", "「咦？祭壇是什麼？大家從出生開始尾巴就是這麼長呀，有哪裡不對嗎？」"),
            ("打哈欠的兔子", "「嗯……一直以來都是這樣子啊。你講的話我完全聽不懂耶。」"),
            ("廣場旁的兔子", "「短尾巴？哈哈，沒有長尾巴的話那還像兔子嗎？你今天真愛開玩笑。」"),
            ("聊天的長尾兔", "「奇怪，你剛剛說改設定是什麼意思？王國裡每個人本來就都長這樣喔。」"),
            ("夜遊的兔子", "「我看了看大家，又看了看自己——沒有變呀，從以前到現在一直都是長尾巴嘛。」"),
            ("門廊下的兔子", "「你在找短尾兔嗎？這裡一直以來就只有我們這些長尾兔喔，是不是記錯地方了？」"),
            ("困惑的兔子", "「欸？聽不懂你在說什麼耶……總之兔子本來就有長尾巴，這不是很理所當然的事嗎？」"),
            ("揉眼睛的兔子", "「夢到大家變短尾了嗎？放輕鬆啦，一直以來都是這樣的，什麼都沒變喔。」"),
            ("街角的兔子", "「設定尾巴長度？哈哈，哪有這種事啦！我們生下來尾巴就一直這麼長呀。」"),
            ("駐足的兔子", "「你看起來好焦急……可是我們一直以來都是長尾巴呀，真的不太明白你的意思呢。」")
        };

        private const string OldKingReply =
            "「……呵。你還是記著那些事嗎？\n" +
            "對這裡的大家而言，『一直以來都是這樣』才是最安穩的日常。\n" +
            "若你仍想追尋真相，就去廣場旁的傳送門看看吧——前方的道路已經為你敞開了。」";

        private static readonly Color CardBg         = new Color(0.06f, 0.07f, 0.11f, 0.95f);
        private static readonly Color GoldBorder     = new Color(0.92f, 0.78f, 0.42f, 0.76f);
        private static readonly Color GoldTitle      = new Color(1.0f, 0.91f, 0.62f, 1f);
        private static readonly Color CyanTag        = new Color(0.62f, 0.88f, 1.0f, 0.95f);
        private static readonly Color BodyColor      = new Color(0.92f, 0.94f, 0.98f, 1f);
        private static readonly Color GoldBtnNormal  = new Color(0.84f, 0.68f, 0.28f, 0.98f);
        private static readonly Color GoldBtnHover   = new Color(0.96f, 0.82f, 0.42f, 1f);
        private static readonly Color GoldBtnText    = new Color(0.08f, 0.08f, 0.10f, 1f);

        private PlayerController playerController;
        private VillageRabbitNpc[] allNpcs;
        private VillageRabbitNpc nearestNpc;
        private VillageRabbitNpc talkingNpc;
        private float openCooldownUntil;

        private Font uiFont;
        private Canvas dialogueCanvas;
        private GameObject promptObj;
        private Text promptLabel;
        private GameObject dialoguePanel;
        private RectTransform cardRT;
        private Text playerQuestionTxt;
        private Text npcNameTxt;
        private Text npcReplyTxt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsDialogueOpen = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrapInRabbitKingdom()
        {
            IsDialogueOpen = false;
            if (SceneManager.GetActiveScene().name != "RabbitKingdom_Night") return;
            if (FindAnyObjectByType<VillageDialogueManager>() != null) return;
            if (FindObjectsByType<VillageRabbitNpc>(FindObjectsInactive.Exclude).Length == 0) return;

            GameObject go = new GameObject("Village_Dialogue_Manager");
            go.AddComponent<VillageDialogueManager>();
        }

        private void Awake()
        {
            IsDialogueOpen = false;
            uiFont = LoadChineseFriendlyFont();
            EnsureEventSystem();
            BuildUI();
        }

        private void Start()
        {
            playerController = FindAnyObjectByType<PlayerController>();
            allNpcs = FindObjectsByType<VillageRabbitNpc>(FindObjectsInactive.Exclude);
        }

        private void OnDestroy()
        {
            IsDialogueOpen = false;
            if (talkingNpc != null) talkingNpc.SetDialogueFocus(null);
            if (dialogueCanvas != null) Destroy(dialogueCanvas.gameObject);
        }

        private void Update()
        {
            if (playerController == null)
                playerController = FindAnyObjectByType<PlayerController>();
            if (allNpcs == null || allNpcs.Length == 0)
                allNpcs = FindObjectsByType<VillageRabbitNpc>(FindObjectsInactive.Exclude);

            if (IsDialogueOpen)
            {
                if (Time.unscaledTime >= openCooldownUntil && WasCloseDialoguePressed())
                {
                    CloseDialogue();
                }
                return;
            }

            if (UnifiedLevelUiManager.IsOverlayOpen || Time.timeScale <= 0f)
            {
                if (promptObj != null && promptObj.activeSelf) promptObj.SetActive(false);
                return;
            }

            nearestNpc = FindNearestNpc();
            bool hasTarget = nearestNpc != null;
            if (promptObj != null)
            {
                promptObj.SetActive(hasTarget);
                if (hasTarget && promptLabel != null)
                {
                    bool isKing = nearestNpc.name.Contains("OldKing");
                    promptLabel.text = isKing
                        ? "[E]   與 老 國 王 對 話"
                        : "[E]   與 路 邊 的 兔 子 對 話";
                }
            }

            if (hasTarget && Time.unscaledTime >= openCooldownUntil && WasInteractPressed())
            {
                OpenDialogue(nearestNpc);
            }
        }

        private VillageRabbitNpc FindNearestNpc()
        {
            if (playerController == null || allNpcs == null) return null;
            Vector3 p = playerController.transform.position;
            VillageRabbitNpc best = null;
            float bestDistSq = talkRadius * talkRadius;

            for (int i = 0; i < allNpcs.Length; i++)
            {
                VillageRabbitNpc npc = allNpcs[i];
                if (npc == null || !npc.gameObject.activeInHierarchy) continue;
                Vector3 d = npc.transform.position - p;
                if (Mathf.Abs(d.y) > 2.8f) continue;
                float dSq = d.x * d.x + d.z * d.z;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = npc;
                }
            }
            return best;
        }

        private void OpenDialogue(VillageRabbitNpc npc)
        {
            if (npc == null) return;
            IsDialogueOpen = true;
            talkingNpc = npc;
            openCooldownUntil = Time.unscaledTime + 0.20f;

            if (promptObj != null) promptObj.SetActive(false);

            if (playerController != null)
            {
                playerController.InputLocked = true;
                playerController.SetCursorLocked(false);
                npc.SetDialogueFocus(playerController.transform);
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            int hash = Mathf.Abs(npc.name.GetHashCode());
            string question = ProtagonistQuestions[hash % ProtagonistQuestions.Length];
            bool isKing = npc.name.Contains("OldKing");

            string speaker;
            string reply;
            if (isKing)
            {
                speaker = "老國王";
                reply = OldKingReply;
            }
            else
            {
                var entry = VillagerReplies[hash % VillagerReplies.Length];
                speaker = entry.speaker;
                reply = entry.reply;
            }

            if (playerQuestionTxt != null) playerQuestionTxt.text = question;
            if (npcNameTxt != null) npcNameTxt.text = speaker;
            if (npcReplyTxt != null) npcReplyTxt.text = reply;

            if (dialoguePanel != null)
            {
                dialoguePanel.SetActive(true);
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(cardRT);
            }
        }

        public void CloseDialogue()
        {
            if (!IsDialogueOpen) return;
            IsDialogueOpen = false;
            openCooldownUntil = Time.unscaledTime + 0.18f;

            if (talkingNpc != null)
            {
                talkingNpc.SetDialogueFocus(null);
                talkingNpc = null;
            }

            if (dialoguePanel != null) dialoguePanel.SetActive(false);

            if (playerController != null)
            {
                playerController.InputLocked = false;
                playerController.SetCursorLocked(true);
            }
        }

        private void BuildUI()
        {
            GameObject canvasObj = new GameObject("Village_Dialogue_UI");
            dialogueCanvas = canvasObj.AddComponent<Canvas>();
            dialogueCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            dialogueCanvas.sortingOrder = 940;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObj.AddComponent<GraphicRaycaster>();

            // Proximity prompt pill
            promptObj = CreatePanelBox("Talk_Prompt", canvasObj.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 114f), new Vector2(360f, 52f),
                new Color(0.05f, 0.06f, 0.10f, 0.88f), GoldBorder);
            promptLabel = CreateFixedText("PromptTxt", promptObj.transform,
                "[E]   與 路 邊 的 兔 子 對 話", 21, FontStyle.Bold, GoldTitle, TextAnchor.MiddleCenter);
            StretchFull(promptLabel.rectTransform);
            promptObj.SetActive(false);

            // Bottom dialogue box overlay (keeps village visible in background)
            dialoguePanel = new GameObject("Dialogue_Panel", typeof(RectTransform));
            dialoguePanel.transform.SetParent(canvasObj.transform, false);
            Image dim = dialoguePanel.AddComponent<Image>();
            dim.color = new Color(0.01f, 0.02f, 0.04f, 0.42f);
            StretchFull(dialoguePanel.GetComponent<RectTransform>());

            GameObject card = CreatePanelBox("Dialogue_Card", dialoguePanel.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 64f), new Vector2(960f, 340f),
                CardBg, GoldBorder);
            cardRT = card.GetComponent<RectTransform>();
            cardRT.pivot = new Vector2(0.5f, 0f);

            VerticalLayoutGroup vlg = card.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(44, 44, 28, 26);
            vlg.spacing = 12f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = card.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            CreateLayoutText("YouTag", card.transform, "你（主角）", 19, FontStyle.Bold, CyanTag, TextAnchor.MiddleLeft);
            playerQuestionTxt = CreateLayoutText("YouLine", card.transform, "", 22, FontStyle.Normal,
                new Color(0.82f, 0.90f, 0.98f, 0.95f), TextAnchor.UpperLeft, 1.32f);

            // Thin gold divider
            GameObject div = new GameObject("DialogueDiv", typeof(RectTransform));
            div.transform.SetParent(card.transform, false);
            Image dImg = div.AddComponent<Image>();
            dImg.color = new Color(0.92f, 0.78f, 0.42f, 0.35f);
            dImg.raycastTarget = false;
            LayoutElement dLe = div.AddComponent<LayoutElement>();
            dLe.preferredHeight = 2f;
            dLe.minHeight = 2f;

            npcNameTxt = CreateLayoutText("NpcTag", card.transform, "路邊的兔子", 22, FontStyle.Bold,
                GoldTitle, TextAnchor.MiddleLeft);
            npcReplyTxt = CreateLayoutText("NpcLine", card.transform, "", 24, FontStyle.Normal,
                BodyColor, TextAnchor.UpperLeft, 1.38f);

            // Footer button row
            GameObject footRow = new GameObject("FooterRow", typeof(RectTransform));
            footRow.transform.SetParent(card.transform, false);
            HorizontalLayoutGroup hlg = footRow.AddComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleRight;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            LayoutElement fLe = footRow.AddComponent<LayoutElement>();
            fLe.preferredHeight = 48f;
            fLe.minHeight = 48f;

            CreateLayoutButton("CloseTalkBtn", footRow.transform, "結 束 對 話  [E / Space]", 250f, 46f,
                GoldBtnNormal, GoldBtnHover, GoldBtnText, CloseDialogue);

            dialoguePanel.SetActive(false);
        }

        private static bool WasInteractPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) return true;
#endif
            return Input.GetKeyDown(KeyCode.E);
        }

        private static bool WasCloseDialoguePressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null &&
                (Keyboard.current.eKey.wasPressedThisFrame ||
                 Keyboard.current.spaceKey.wasPressedThisFrame ||
                 Keyboard.current.escapeKey.wasPressedThisFrame ||
                 Keyboard.current.enterKey.wasPressedThisFrame))
                return true;
#endif
            return Input.GetKeyDown(KeyCode.E) ||
                   Input.GetKeyDown(KeyCode.Space) ||
                   Input.GetKeyDown(KeyCode.Escape) ||
                   Input.GetKeyDown(KeyCode.Return);
        }

        #region UI Helpers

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
            cb.selectedColor = highlightColor;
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
            txt.fontSize = 20;
            txt.fontStyle = FontStyle.Bold;
            txt.color = textColor;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.raycastTarget = false;
            StretchFull(lblObj.GetComponent<RectTransform>());
            return go;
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
