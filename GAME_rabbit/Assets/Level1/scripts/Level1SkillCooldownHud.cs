using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using MiniProject.UI;

public class Level1SkillCooldownHud : MonoBehaviour
{
    [Header("技能圖示 (Assets/Level1/picture)")]
    [SerializeField] private Sprite dashIcon;
    [SerializeField] private Sprite attackIcon;

    [Header("版面與外觀設定 (左下角)")]
    [SerializeField] private Vector2 bottomLeftOffset = new Vector2(28f, 28f);
    [SerializeField] private float slotSize = 76f;
    [SerializeField] private float slotSpacing = 14f;

    private PlayerCubeMovement playerMovement;
    private GameObject canvasObj;
    private GameObject hudRoot;

    private SkillSlotUi dashSlot;
    private SkillSlotUi attackSlot;
    private Sprite whiteSquareSprite;
    private Font uiFont;

    private class SkillSlotUi
    {
        public Image iconImage;
        public Image cooldownMask;
        public Outline borderOutline;
        public Text cooldownText;
    }

    private void Awake()
    {
        playerMovement = GetComponent<PlayerCubeMovement>();
        if (playerMovement == null)
        {
            playerMovement = FindFirstObjectByType<PlayerCubeMovement>();
        }
    }

    private void Start()
    {
        BuildCooldownHud();
    }

    private void Update()
    {
        if (hudRoot != null)
        {
            bool shouldShow = !UnifiedLevelUiManager.IsOverlayOpen;
            if (hudRoot.activeSelf != shouldShow)
            {
                hudRoot.SetActive(shouldShow);
            }
        }

        if (playerMovement == null) return;

        UpdateSlot(dashSlot, playerMovement.DashCooldownRemaining, playerMovement.DashCooldownRatio);
        UpdateSlot(attackSlot, playerMovement.AttackCooldownRemaining, playerMovement.AttackCooldownRatio);
    }

    private void UpdateSlot(SkillSlotUi slot, float remaining, float ratio)
    {
        if (slot == null) return;

        bool onCooldown = remaining > 0.01f;
        if (slot.cooldownMask != null)
        {
            slot.cooldownMask.fillAmount = onCooldown ? ratio : 0f;
            slot.cooldownMask.enabled = onCooldown;
        }

        if (slot.iconImage != null)
        {
            slot.iconImage.color = onCooldown ? new Color(0.55f, 0.55f, 0.62f, 1f) : Color.white;
        }

        if (slot.borderOutline != null)
        {
            slot.borderOutline.effectColor = onCooldown
                ? new Color(0.45f, 0.42f, 0.36f, 0.55f)
                : new Color(0.92f, 0.78f, 0.42f, 0.90f);
        }

        if (slot.cooldownText != null)
        {
            slot.cooldownText.enabled = onCooldown;
            if (onCooldown)
            {
                slot.cooldownText.text = remaining >= 1f ? $"{remaining:F1}" : $"{remaining:F1}s";
            }
        }
    }

    private void OnEnable()
    {
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        if (hudRoot != null)
        {
            hudRoot.SetActive(false);
        }
    }

    private void OnSceneUnloaded(Scene unloadedScene)
    {
        DestroyCooldownCanvas();
    }

    private void OnDestroy()
    {
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        DestroyCooldownCanvas();
    }

    private void DestroyCooldownCanvas()
    {
        if (canvasObj != null)
        {
            Destroy(canvasObj);
            canvasObj = null;
            hudRoot = null;
        }
    }

    private void BuildCooldownHud()
    {
        uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (uiFont == null) uiFont = Font.CreateDynamicFontFromOSFont("Arial", 16);

        whiteSquareSprite = CreateWhiteSquareSprite();

        canvasObj = new GameObject("Level1_SkillCooldown_Canvas",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));

        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 95;

        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        hudRoot = new GameObject("SkillCooldown_BottomLeft", typeof(RectTransform));
        hudRoot.transform.SetParent(canvasObj.transform, false);

        RectTransform rootRt = hudRoot.GetComponent<RectTransform>();
        rootRt.anchorMin = new Vector2(0f, 0f);
        rootRt.anchorMax = new Vector2(0f, 0f);
        rootRt.pivot = new Vector2(0f, 0f);
        rootRt.anchoredPosition = bottomLeftOffset;
        rootRt.sizeDelta = new Vector2(slotSize * 2f + slotSpacing, slotSize + 24f);

        dashSlot = CreateSkillSlot(hudRoot.transform, "DashSlot", dashIcon, "dash", 0f);
        attackSlot = CreateSkillSlot(hudRoot.transform, "AttackSlot", attackIcon, "attack", slotSize + slotSpacing);
    }

    private SkillSlotUi CreateSkillSlot(Transform parent, string name, Sprite icon, string keyLabel, float xOffset)
    {
        SkillSlotUi slot = new SkillSlotUi();

        // 外框底板
        GameObject frameObj = new GameObject(name, typeof(RectTransform), typeof(Image));
        frameObj.transform.SetParent(parent, false);
        RectTransform frameRt = frameObj.GetComponent<RectTransform>();
        frameRt.anchorMin = new Vector2(0f, 0f);
        frameRt.anchorMax = new Vector2(0f, 0f);
        frameRt.pivot = new Vector2(0f, 0f);
        frameRt.anchoredPosition = new Vector2(xOffset, 22f);
        frameRt.sizeDelta = new Vector2(slotSize, slotSize);

        Image frameBg = frameObj.GetComponent<Image>();
        frameBg.sprite = whiteSquareSprite;
        frameBg.color = new Color(0.05f, 0.06f, 0.10f, 0.88f);
        frameBg.raycastTarget = false;

        // 金色邊框
        slot.borderOutline = frameObj.AddComponent<Outline>();
        slot.borderOutline.effectColor = new Color(0.92f, 0.78f, 0.42f, 0.90f);
        slot.borderOutline.effectDistance = new Vector2(2f, -2f);

        // 技能圖示
        GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconObj.transform.SetParent(frameObj.transform, false);
        RectTransform iconRt = iconObj.GetComponent<RectTransform>();
        iconRt.anchorMin = Vector2.zero;
        iconRt.anchorMax = Vector2.one;
        iconRt.offsetMin = new Vector2(5f, 5f);
        iconRt.offsetMax = new Vector2(-5f, -5f);

        slot.iconImage = iconObj.GetComponent<Image>();
        slot.iconImage.sprite = icon;
        slot.iconImage.preserveAspect = true;
        slot.iconImage.raycastTarget = false;

        // 扇形冷卻遮罩 (Radial360)
        GameObject maskObj = new GameObject("CooldownMask", typeof(RectTransform), typeof(Image));
        maskObj.transform.SetParent(frameObj.transform, false);
        RectTransform maskRt = maskObj.GetComponent<RectTransform>();
        maskRt.anchorMin = Vector2.zero;
        maskRt.anchorMax = Vector2.one;
        maskRt.offsetMin = new Vector2(3f, 3f);
        maskRt.offsetMax = new Vector2(-3f, -3f);

        slot.cooldownMask = maskObj.GetComponent<Image>();
        slot.cooldownMask.sprite = whiteSquareSprite;
        slot.cooldownMask.color = new Color(0.02f, 0.03f, 0.06f, 0.76f);
        slot.cooldownMask.type = Image.Type.Filled;
        slot.cooldownMask.fillMethod = Image.FillMethod.Radial360;
        slot.cooldownMask.fillOrigin = (int)Image.Origin360.Top;
        slot.cooldownMask.fillClockwise = false;
        slot.cooldownMask.fillAmount = 0f;
        slot.cooldownMask.enabled = false;
        slot.cooldownMask.raycastTarget = false;

        // 中央剩餘秒數文字
        GameObject cdTxtObj = new GameObject("CooldownText", typeof(RectTransform), typeof(Text));
        cdTxtObj.transform.SetParent(frameObj.transform, false);
        RectTransform cdTxtRt = cdTxtObj.GetComponent<RectTransform>();
        cdTxtRt.anchorMin = Vector2.zero;
        cdTxtRt.anchorMax = Vector2.one;
        cdTxtRt.offsetMin = Vector2.zero;
        cdTxtRt.offsetMax = Vector2.zero;

        slot.cooldownText = cdTxtObj.GetComponent<Text>();
        slot.cooldownText.font = uiFont;
        slot.cooldownText.fontSize = 22;
        slot.cooldownText.fontStyle = FontStyle.Bold;
        slot.cooldownText.alignment = TextAnchor.MiddleCenter;
        slot.cooldownText.color = Color.white;
        slot.cooldownText.raycastTarget = false;
        slot.cooldownText.enabled = false;

        Outline txtOutline = cdTxtObj.AddComponent<Outline>();
        txtOutline.effectColor = new Color(0f, 0f, 0f, 0.9f);
        txtOutline.effectDistance = new Vector2(1.5f, -1.5f);

        // 下方按鍵提示標籤 (SPACE / LMB)
        GameObject keyObj = new GameObject("KeyLabel", typeof(RectTransform), typeof(Text));
        keyObj.transform.SetParent(parent, false);
        RectTransform keyRt = keyObj.GetComponent<RectTransform>();
        keyRt.anchorMin = new Vector2(0f, 0f);
        keyRt.anchorMax = new Vector2(0f, 0f);
        keyRt.pivot = new Vector2(0f, 0f);
        keyRt.anchoredPosition = new Vector2(xOffset, 0f);
        keyRt.sizeDelta = new Vector2(slotSize, 20f);

        Text keyText = keyObj.GetComponent<Text>();
        keyText.font = uiFont;
        keyText.fontSize = 13;
        keyText.fontStyle = FontStyle.Bold;
        keyText.alignment = TextAnchor.MiddleCenter;
        keyText.color = new Color(1.0f, 0.91f, 0.62f, 0.95f);
        keyText.text = keyLabel;
        keyText.raycastTarget = false;

        Outline keyOutline = keyObj.AddComponent<Outline>();
        keyOutline.effectColor = new Color(0f, 0f, 0f, 0.85f);
        keyOutline.effectDistance = new Vector2(1f, -1f);

        return slot;
    }

    private static Sprite CreateWhiteSquareSprite()
    {
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        Color[] cols = { Color.white, Color.white, Color.white, Color.white };
        tex.SetPixels(cols);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, 2f, 2f), new Vector2(0.5f, 0.5f));
    }
}
