using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using MiniProject.Player;

public class PerspectivePortalTestLogic : MonoBehaviour
{
    [Header("1. 視角判定目標")]
    [Tooltip("Blender 匯出的解答相機位置與旋轉角度")]
    public Transform solvedViewTarget;

    [Tooltip("鎖定解答錨點為開局時的世界座標（即使目標位於會移動的物件下也不隨平台漂移）")]
    public bool lockTargetToInitialWorldPose = true;

    [Tooltip("玩家相機 (若留空，Start 會自動抓 Camera.main)")]
    public Transform playerCamera;

    [Header("2. 對齊容許範圍與淡入漸變")]
    [Tooltip("角度偏差門檻 (度，此範圍內視角判定為完全對齊)")]
    public float maxAngleThreshold = 3.0f;

    [Tooltip("距離偏差門檻 (單位，此範圍內判定為完全對齊)")]
    public float maxDistanceThreshold = 1.0f;

    [Tooltip("容許邊界淡入倍率 (例如 2.0 代表在 2 倍門檻範圍內就開始預先平滑淡入，進入門檻時達到 100% 完全顯現)")]
    [Range(1.0f, 3.5f)]
    public float outerToleranceMultiplier = 2.0f;

    [Header("3. 微幅浮動效果")]
    public bool enableFloating = true;
    public float floatSpeed = 1.5f;
    public float floatAmount = 0.05f;

    [Header("4. 中央 Portal 特效與平滑淡入")]
    [Tooltip("拖入中央傳送門特效 GameObject")]
    public GameObject portalFXObject;

    [Tooltip("傳送門主要 Renderer (若留空，會自動抓取 portalFXObject 上的所有 Renderer)")]
    public Renderer portalFXRenderer;

    [ColorUsage(true, true)]
    [Tooltip("完全對齊時的 HDR 自發光色彩")]
    public Color portalEmissionColor = Color.cyan;

    [Tooltip("完全對齊時的最大發光強度 (Intensity)")]
    public float maxEmissionIntensity = 3.5f;

    [Tooltip("是否隨對齊程度動態縮放尺寸")]
    public bool scaleWithProgress = true;
    public Vector3 minFXScale = new Vector3(0.2f, 0.05f, 0.2f);
    public Vector3 maxFXScale = new Vector3(2.2f, 0.05f, 2.2f);

    [Header("5. 畫面震動 (Camera Shake)")]
    [Tooltip("是否啟用畫面震動")]
    public bool enableCameraShake = true;

    [Tooltip("是否僅在『第一次』找到正確視角時觸發震撼震動 (避免進進出出反覆震動疲勞)")]
    public bool shakeOnlyFirstTime = true;

    [Tooltip("震動持續時間 (秒)")]
    public float shakeDuration = 0.4f;

    [Tooltip("震動幅度")]
    public float shakeMagnitude = 0.08f;

    [Header("6. 點擊黑屏轉場與傳送目標 (Screen Fade & Scene / Teleport)")]
    [Tooltip("若填寫場景名稱（例如 InfiniteStairsScene），黑屏後將直接載入該場景；留空則使用同場景的 Teleport Anchor")]
    public string targetSceneName = "";

    [Tooltip("同場景傳送抵達的目標 Anchor Transform (當 targetSceneName 為空時使用)")]
    public Transform teleportAnchor;

    [Tooltip("點擊後畫面淡入黑屏的秒數")]
    public float fadeToBlackDuration = 0.8f;

    [Tooltip("全黑畫面短暫停留秒數 (確保新場景與相機就緒)")]
    public float blackScreenHoldDuration = 0.25f;

    [Tooltip("抵達新視角後畫面淡出黑屏的秒數")]
    public float fadeInNewViewDuration = 0.8f;

    [Tooltip("可選：自訂的全螢幕黑屏 CanvasGroup (留空會自動在場景中建立無縫黑屏 Canvas)")]
    public CanvasGroup customFadeCanvasGroup;

    [Header("7. 觸發事件")]
    [Tooltip("第一次成功找到並對齊視角時觸發")]
    public UnityEvent OnFirstTimeAligned;

    [Tooltip("視角對齊並點擊滑鼠左鍵時觸發")]
    public UnityEvent OnPortalClicked;

    [Tooltip("黑屏轉場結束、玩家成功抵達新視角後觸發")]
    public UnityEvent OnTeleportCompleted;

    // 內部狀態記錄
    private Vector3 initialParentPos;
    private Vector3 baseCameraLocalPos;
    private Vector3 fixedSolvedWorldPos;
    private Quaternion fixedSolvedWorldRot;
    private bool hasCachedFixedTarget = false;
    private bool isViewAligned = false;
    private bool hasTriggeredFirstShake = false;
    private bool isTransitioning = false;
    private float alignmentProgress = 0f;

    private Coroutine shakeCoroutine;
    private Coroutine transitionCoroutine;
    private List<Material> fxMaterials = new List<Material>();
    private List<ParticleSystem> fxParticles = new List<ParticleSystem>();

    private static readonly int EmissionColorID = Shader.PropertyToID("_EmissionColor");
    private static readonly int BaseColorID = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorID = Shader.PropertyToID("_Color");

    public bool IsViewAligned => isViewAligned;
    public float AlignmentProgress => alignmentProgress;
    public bool HasTriggeredFirstShake => hasTriggeredFirstShake;
    public bool IsTransitioning => isTransitioning;
    public bool PuzzleEnabled { get; set; } = true;

    private void Awake()
    {
        DisableImportedReferenceCameras();
    }

    /// <summary>
    /// 停用從 Blender FBX（例如 portal.fbx）一併匯入的解答參考 Camera 與 AudioListener，
    /// 保留 Transform 作為視角對齊座標，但絕不讓它與玩家 Main Camera 搶奪畫面渲染。
    /// </summary>
    public void DisableImportedReferenceCameras()
    {
        if (solvedViewTarget != null)
        {
            foreach (Camera cam in solvedViewTarget.GetComponentsInChildren<Camera>(true))
            {
                if (cam != null) cam.enabled = false;
            }
            foreach (AudioListener listener in solvedViewTarget.GetComponentsInChildren<AudioListener>(true))
            {
                if (listener != null) listener.enabled = false;
            }
        }

        foreach (Camera cam in GetComponentsInChildren<Camera>(true))
        {
            if (cam != null && (playerCamera == null || cam.transform != playerCamera))
            {
                cam.enabled = false;
            }
        }
        foreach (AudioListener listener in GetComponentsInChildren<AudioListener>(true))
        {
            if (listener != null && (playerCamera == null || listener.transform != playerCamera))
            {
                listener.enabled = false;
            }
        }
    }

    private void Start()
    {
        DisableImportedReferenceCameras();

        if (playerCamera == null && Camera.main != null)
            playerCamera = Camera.main.transform;

        if (playerCamera != null)
            baseCameraLocalPos = playerCamera.localPosition;

        initialParentPos = transform.position;

        if (solvedViewTarget != null)
        {
            fixedSolvedWorldPos = solvedViewTarget.position;
            fixedSolvedWorldRot = solvedViewTarget.rotation;
            hasCachedFixedTarget = true;
        }

        // 快取特效 Renderer 與材質
        CacheFXComponents();

        // 確保黑屏轉場 Canvas 存在
        EnsureFadeCanvas();

        // 初始化：特效維持啟用但完全透明、縮放為最小值
        // (改用 scale 控制可見性，避免 SetActive 重置縮放導致閃爍或覆蓋)
        if (portalFXObject != null)
        {
            portalFXObject.SetActive(true);
            portalFXObject.transform.localScale = minFXScale;
        }
        UpdateFXFade(0f);
    }

    private void Update()
    {
        if (playerCamera == null && Camera.main != null)
        {
            playerCamera = Camera.main.transform;
            baseCameraLocalPos = playerCamera.localPosition;
        }

        // 暫停或流程尚未進入第一關時跳過判定
        if (Time.timeScale <= 0f) return;

        // --- 1. 整體微幅浮動 ---
        if (enableFloating)
        {
            float newY = initialParentPos.y + Mathf.Sin(Time.time * floatSpeed) * floatAmount;
            transform.position = new Vector3(initialParentPos.x, newY, initialParentPos.z);
        }

        if (!PuzzleEnabled) return;

        // --- 2. 視角對齊與特效淡入檢測 (轉場期間暫停檢測) ---
        if (!isTransitioning)
        {
            CheckViewAlignmentAndEffects();
        }

        // --- 3. 對齊時點擊觸發黑屏轉場與傳送 ---
        // 必須確認 Cursor 已鎖定 (玩家在 Game View 內) 且玩家輸入未被鎖定才處理點擊，
        // 避免在主選單、劇情視窗或解鎖游標時誤觸傳送。
        PlayerController pc = FindAnyObjectByType<PlayerController>();
        bool playerCanAct = pc == null || !pc.InputLocked;
        if (isViewAligned && !isTransitioning && playerCanAct && Cursor.lockState == CursorLockMode.Locked)
        {
            bool clickPressed = false;
#if ENABLE_INPUT_SYSTEM
            clickPressed = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
            clickPressed = Input.GetMouseButtonDown(0);
#endif
            if (clickPressed)
            {
                TriggerPortalInteraction();
            }
        }
    }

    /// <summary>
    /// 快取傳送門特效的所有子材質球與粒子系統
    /// </summary>
    private void CacheFXComponents()
    {
        fxMaterials.Clear();
        fxParticles.Clear();

        if (portalFXRenderer != null)
        {
            fxMaterials.Add(portalFXRenderer.material);
        }
        else if (portalFXObject != null)
        {
            Renderer[] renderers = portalFXObject.GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers)
            {
                if (r.material != null)
                {
                    fxMaterials.Add(r.material);
                }
            }
        }

        if (portalFXObject != null)
        {
            ParticleSystem[] pSystems = portalFXObject.GetComponentsInChildren<ParticleSystem>(true);
            fxParticles.AddRange(pSystems);
        }
    }

    /// <summary>
    /// 檢驗視角偏差，並控制傳送門特效在容許範圍內平滑淡入
    /// </summary>
    private void CheckViewAlignmentAndEffects()
    {
        if (playerCamera == null || solvedViewTarget == null) return;

        Vector3 targetPos = (lockTargetToInitialWorldPose && hasCachedFixedTarget)
            ? fixedSolvedWorldPos
            : solvedViewTarget.position;
        Quaternion targetRot = (lockTargetToInitialWorldPose && hasCachedFixedTarget)
            ? fixedSolvedWorldRot
            : solvedViewTarget.rotation;

        float angleDiff = Quaternion.Angle(playerCamera.rotation, targetRot);
        float distDiff = Vector3.Distance(playerCamera.position, targetPos);

        // 容許範圍外緣界限 (超出此界限進度為 0，進入此界限平滑向 1.0 淡入)
        float outerAngle = maxAngleThreshold * outerToleranceMultiplier;
        float outerDist = maxDistanceThreshold * outerToleranceMultiplier;

        float angleFactor = Mathf.Clamp01(Mathf.InverseLerp(outerAngle, maxAngleThreshold, angleDiff));
        float distFactor = Mathf.Clamp01(Mathf.InverseLerp(outerDist, maxDistanceThreshold, distDiff));
        float targetProgress = angleFactor * distFactor;

        // 平滑漸變過渡（離開正確位置時快速淡出，避免平台移開後傳送門已破碎卻仍殘留發光）
        float lerpRate = targetProgress < alignmentProgress ? 12f : 6f;
        alignmentProgress = Mathf.Lerp(alignmentProgress, targetProgress, Time.deltaTime * lerpRate);

        // 控制中央特效物件縮放與材質自發光/透明度淡入
        // 不再使用 SetActive 開關（避免重新啟用時 Unity 重置 localScale 至 (1,1,1)）
        // 改以縮放歸零 / 淡出材質 alpha 實現消隱效果
        if (portalFXObject != null)
        {
            // 先設定縮放，再更新材質 —— 確保縮放不被 SetActive 覆蓋
            Vector3 targetScale = alignmentProgress > 0.001f
                ? Vector3.Lerp(minFXScale, maxFXScale, alignmentProgress)
                : Vector3.zero;
            portalFXObject.transform.localScale = targetScale;

            // 更新材質自發光與透明度
            UpdateFXFade(alignmentProgress);

            // 粒子系統：進度夠高才播放，否則停止
            for (int i = 0; i < fxParticles.Count; i++)
            {
                ParticleSystem ps = fxParticles[i];
                if (ps == null) continue;
                if (alignmentProgress > 0.05f && !ps.isPlaying)
                    ps.Play();
                else if (alignmentProgress <= 0.02f && ps.isPlaying)
                    ps.Stop();
            }
        }

        // 精準門檻判定：完全達到視角要求
        bool currentAligned = (angleDiff <= maxAngleThreshold) && (distDiff <= maxDistanceThreshold);

        if (currentAligned != isViewAligned)
        {
            isViewAligned = currentAligned;

            if (isViewAligned)
            {
                // 第一次找到正確視角時觸發震撼畫面震動
                if (!hasTriggeredFirstShake)
                {
                    hasTriggeredFirstShake = true;
                    TriggerCameraShake(shakeDuration, shakeMagnitude);
                    Debug.Log($"<color=yellow>★ [第一次成功對齊解答視角！] 觸發視角震動反饋！(角度差: {angleDiff:F2}°, 距離差: {distDiff:F2}m)</color>");
                    OnFirstTimeAligned?.Invoke();
                }
                else if (!shakeOnlyFirstTime)
                {
                    TriggerCameraShake(shakeDuration * 0.7f, shakeMagnitude * 0.7f);
                }

                Debug.Log($"<color=cyan>★ [視角對齊完畢] 傳送門已完全顯現！點擊滑鼠左鍵進行傳送。</color>");
            }
            else
            {
                Debug.Log($"<color=gray>✕ [視角偏離] 角度差: {angleDiff:F2}°, 距離差: {distDiff:F2}m</color>");
            }
        }
    }

    /// <summary>
    /// 即時控制特效材質的 Emission 自發光與 Alpha 透明度
    /// </summary>
    private void UpdateFXFade(float progress)
    {
        // 1. 材質自發光與 Alpha 淡入
        for (int i = 0; i < fxMaterials.Count; i++)
        {
            Material mat = fxMaterials[i];
            if (mat == null) continue;

            if (mat.HasProperty(EmissionColorID))
            {
                mat.EnableKeyword("_EMISSION");
                Color currentEmission = portalEmissionColor * (progress * maxEmissionIntensity);
                mat.SetColor(EmissionColorID, currentEmission);
            }

            if (mat.HasProperty(BaseColorID))
            {
                Color baseColor = mat.GetColor(BaseColorID);
                baseColor.a = progress;
                mat.SetColor(BaseColorID, baseColor);
            }

            if (mat.HasProperty(ColorID))
            {
                Color c = mat.GetColor(ColorID);
                c.a = progress;
                mat.SetColor(ColorID, c);
            }
        }

        // 2. 粒子系統發射速率隨進度同步（粒子控制已移至 CheckViewAlignmentAndEffects，此處僅處理材質）
        for (int i = 0; i < fxParticles.Count; i++)
        {
            ParticleSystem ps = fxParticles[i];
            if (ps == null) continue;

            var emission = ps.emission;
            emission.enabled = progress > 0.05f;
        }
    }

    /// <summary>
    /// 玩家點擊對齊後的傳送門：畫面淡入黑暗、傳送至 Anchor，再淡入全新視角畫面
    /// </summary>
    public void TriggerPortalInteraction()
    {
        if (isTransitioning) return;

        Debug.Log("<color=green><b>【傳送門互動觸發】</b> 開始黑屏轉場並傳送至目標 Anchor！</color>");
        OnPortalClicked?.Invoke();

        if (transitionCoroutine != null) StopCoroutine(transitionCoroutine);
        transitionCoroutine = StartCoroutine(PerformTeleportTransitionCoroutine());
    }

    private IEnumerator PerformTeleportTransitionCoroutine()
    {
        isTransitioning = true;
        EnsureFadeCanvas();

        PlayerController playerCtrl = FindAnyObjectByType<PlayerController>();
        if (playerCtrl != null)
        {
            playerCtrl.InputLocked = true;
        }

        // --- 階段 1：畫面平滑淡入全黑 (Fade to Black) ---
        float elapsed = 0f;
        while (elapsed < fadeToBlackDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / fadeToBlackDuration);
            if (customFadeCanvasGroup != null)
                customFadeCanvasGroup.alpha = t;
            yield return null;
        }

        if (customFadeCanvasGroup != null)
            customFadeCanvasGroup.alpha = 1f;

        // --- 階段 2：在全黑畫面中切換至目標場景，或執行同場景傳送 ---
        if (!string.IsNullOrEmpty(targetSceneName))
        {
            if (blackScreenHoldDuration > 0f)
            {
                yield return new WaitForSeconds(blackScreenHoldDuration);
            }

            OnTeleportCompleted?.Invoke();
            Debug.Log($"<color=cyan>[場景切換] 正在載入下一關場景: {targetSceneName}</color>");
            SceneManager.LoadScene(targetSceneName);
            yield break;
        }

        if (teleportAnchor != null)
        {
            Vector3 destPosition = teleportAnchor.position;
            Quaternion destRotation = teleportAnchor.rotation;

            if (playerCtrl != null)
            {
                playerCtrl.Teleport(destPosition, destRotation);
            }
            else if (playerCamera != null)
            {
                Transform playerRoot = playerCamera.root;
                playerRoot.position = destPosition;
                playerRoot.rotation = destRotation;
            }

            // 同步將相機的俯仰角度對齊 Anchor
            if (playerCamera != null)
            {
                playerCamera.localRotation = Quaternion.Euler(teleportAnchor.eulerAngles.x, 0f, 0f);
            }

            Debug.Log($"<color=cyan>[傳送成功] 角色已瞬移至 Anchor: {teleportAnchor.name} (座標: {destPosition})</color>");
        }
        else
        {
            Debug.LogWarning("[PerspectivePortalTestLogic] 尚未指派 Teleport Anchor！已完成黑屏流程，但未改變玩家座標。");
        }

        // 短暫全黑停留，讓場景光影與物理狀態平穩就緒
        if (blackScreenHoldDuration > 0f)
        {
            yield return new WaitForSeconds(blackScreenHoldDuration);
        }

        // --- 階段 3：畫面由全黑淡出，顯現新視角畫面 (Fade In New View) ---
        elapsed = 0f;
        while (elapsed < fadeInNewViewDuration)
        {
            elapsed += Time.deltaTime;
            float t = 1f - Mathf.Clamp01(elapsed / fadeInNewViewDuration);
            if (customFadeCanvasGroup != null)
                customFadeCanvasGroup.alpha = t;
            yield return null;
        }

        if (customFadeCanvasGroup != null)
            customFadeCanvasGroup.alpha = 0f;

        // 無論轉場成功或中途出錯，都必須解除輸入鎖定與轉場旗標
        if (playerCtrl != null)
            playerCtrl.InputLocked = false;

        isTransitioning = false;

        // 重新鎖定游標，確保傳送後玩家視角操作不中斷
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        OnTeleportCompleted?.Invoke();
        Debug.Log("<color=green>★ [轉場完成] 全新視角畫面已呈現！</color>");
    }

    /// <summary>
    /// 自動建立全螢幕純黑轉場 Canvas (若場景中未指定 customFadeCanvasGroup 時自動運作)
    /// </summary>
    private void EnsureFadeCanvas()
    {
        if (customFadeCanvasGroup != null) return;

        GameObject existingCanvas = GameObject.Find("Screen_Fade_Overlay");
        if (existingCanvas != null)
        {
            customFadeCanvasGroup = existingCanvas.GetComponent<CanvasGroup>();
            if (customFadeCanvasGroup != null) return;
        }

        GameObject canvasObj = new GameObject("Screen_Fade_Overlay");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 9999;
        canvasObj.AddComponent<UnityEngine.UI.CanvasScaler>();

        customFadeCanvasGroup = canvasObj.AddComponent<CanvasGroup>();
        customFadeCanvasGroup.alpha = 0f;
        customFadeCanvasGroup.blocksRaycasts = false;
        customFadeCanvasGroup.interactable = false;

        GameObject blackImgObj = new GameObject("BlackImage");
        blackImgObj.transform.SetParent(canvasObj.transform, false);
        UnityEngine.UI.Image img = blackImgObj.AddComponent<UnityEngine.UI.Image>();
        img.color = Color.black;

        RectTransform rt = blackImgObj.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.sizeDelta = Vector2.zero;

        if (Application.isPlaying)
        {
            DontDestroyOnLoad(canvasObj);
        }
    }

    /// <summary>
    /// 觸發相機畫面震動
    /// </summary>
    public void TriggerCameraShake(float duration = -1f, float magnitude = -1f)
    {
        if (!enableCameraShake || playerCamera == null) return;

        float d = (duration > 0f) ? duration : shakeDuration;
        float m = (magnitude > 0f) ? magnitude : shakeMagnitude;

        if (shakeCoroutine != null) StopCoroutine(shakeCoroutine);
        shakeCoroutine = StartCoroutine(ShakeCoroutine(d, m));
    }

    private IEnumerator ShakeCoroutine(float duration, float magnitude)
    {
        Vector3 origin = baseCameraLocalPos;
        float elapsed = 0.0f;

        while (elapsed < duration)
        {
            float percentRemaining = 1f - (elapsed / duration);
            float currentMag = magnitude * percentRemaining;

            float x = Random.Range(-1f, 1f) * currentMag;
            float y = Random.Range(-1f, 1f) * currentMag;

            playerCamera.localPosition = origin + new Vector3(x, y, 0);

            elapsed += Time.deltaTime;
            yield return null;
        }

        playerCamera.localPosition = origin;
    }

    /// <summary>
    /// 清除黑屏轉場遮罩（供重啟或返回主選單使用）
    /// </summary>
    public void ClearFadeOverlay()
    {
        if (transitionCoroutine != null)
        {
            StopCoroutine(transitionCoroutine);
            transitionCoroutine = null;
        }
        isTransitioning = false;
        if (customFadeCanvasGroup != null)
        {
            customFadeCanvasGroup.alpha = 0f;
        }
    }

    /// <summary>
    /// 重置解謎對齊紀錄 (供關卡重玩使用)
    /// </summary>
    public void ResetPuzzleState()
    {
        ClearFadeOverlay();
        PuzzleEnabled = true;
        hasTriggeredFirstShake = false;
        isViewAligned = false;
        alignmentProgress = 0f;
        UpdateFXFade(0f);
        if (portalFXObject != null)
        {
            portalFXObject.SetActive(true);
            portalFXObject.transform.localScale = Vector3.zero;
        }
    }

    private void OnDrawGizmos()
    {
        if (solvedViewTarget == null) return;

        Gizmos.color = isViewAligned ? Color.green : Color.red;
        Gizmos.DrawWireSphere(solvedViewTarget.position, maxDistanceThreshold);

        Gizmos.color = Color.cyan;
        Gizmos.DrawRay(solvedViewTarget.position, solvedViewTarget.forward * 4f);

        // 繪製目標 Anchor 連線
        if (teleportAnchor != null)
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawLine(solvedViewTarget.position, teleportAnchor.position);
            Gizmos.DrawWireSphere(teleportAnchor.position, 0.6f);
            Gizmos.DrawRay(teleportAnchor.position, teleportAnchor.forward * 2f);
        }
    }
}
