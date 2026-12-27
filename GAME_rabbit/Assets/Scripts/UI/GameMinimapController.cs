using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using MiniProject.Altar;
using MiniProject.GameFlow;
using MiniProject.Player;
using MiniProject.Portals;
using MiniProject.Village;

namespace MiniProject.UI
{
    /// <summary>
    /// Universal circular top-right Minimap for all playable scenes:
    ///   Level1_Main, BossArena, BrokenPortalScene, InfiniteStairsScene, RabbitKingdom_Night.
    /// - Live orthographic top-down camera feed masked into a sleek gold-rimmed circle
    /// - Rotating golden player arrow + North indicator
    /// - Color-coded blips for Portals (Cyan), Boss Weakpoints (Red), and Village Rabbit NPCs (Amber)
    /// - Press M anytime to toggle visibility; auto-hides during main menus / cutscenes / pause screens.
    /// </summary>
    public class GameMinimapController : MonoBehaviour
    {
        private enum MarkerKind { Portal, Boss, Npc, OldKing, Hint, Carrot, Boat }

        private struct TrackedMarker
        {
            public Transform target;
            public MarkerKind kind;
            public RectTransform uiRect;
            public Image uiImage;
        }

        private const int MapTexSize = 384;
        private const float MapUiDiameter = 248f;
        private const float MapInnerRadius = 112f;

        private Transform playerTransform;
        private Transform headingTransform;
        private Camera minimapCamera;
        private RenderTexture minimapRT;
        private Canvas minimapCanvas;
        private CanvasGroup minimapGroup;
        private RectTransform playerArrowRT;
        private RectTransform markersRootRT;
        private GameFlowManager cachedFlow;

        private bool userVisible = true;
        private float orthoSize = 20f;
        private float cameraHeightOffset = 34f;
        private float nextMarkerRefreshTime = 0f;
        private int lastSeenCarrotVersion = -1;

        private readonly List<TrackedMarker> markers = new List<TrackedMarker>();
        private Sprite circleSprite;
        private Sprite ringSprite;
        private Sprite arrowSprite;
        private Sprite diamondSprite;

        private static bool s_sceneHookRegistered = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_sceneHookRegistered = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapMinimapOnPlayableScenes()
        {
            if (!s_sceneHookRegistered)
            {
                s_sceneHookRegistered = true;
                SceneManager.sceneLoaded += HandleSceneLoaded;
            }

            TrySpawnForActiveScene();
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TrySpawnForActiveScene();
        }

        private static void TrySpawnForActiveScene()
        {
            Scene active = SceneManager.GetActiveScene();
            string sname = active.name;
            if (sname == "Ending_OldKing_Cutscene" || sname == "Flashback_Staircase_Filming")
                return;

            if (FindAnyObjectByType<GameMinimapController>() != null)
                return;

            // Only create minimap if a playable character exists in this scene
            bool hasPlayer = FindAnyObjectByType<PlayerController>() != null
                          || FindAnyObjectByType<PlayerCubeMovement>() != null
                          || GameObject.FindGameObjectWithTag("Player") != null;
            if (!hasPlayer) return;

            GameObject go = new GameObject("Game_Minimap_System");
            go.AddComponent<GameMinimapController>();
        }

        private void Awake()
        {
            ConfigureScaleForScene(SceneManager.GetActiveScene().name);
            GenerateUiSprites();
            BuildMinimapCamera();
            BuildMinimapHud();
            ResolvePlayer();
            RefreshSceneMarkers();
        }

        private void OnDestroy()
        {
            if (minimapCamera != null)
            {
                minimapCamera.targetTexture = null;
                Destroy(minimapCamera.gameObject);
            }
            if (minimapRT != null)
            {
                minimapRT.Release();
                Destroy(minimapRT);
            }
            if (minimapCanvas != null)
            {
                Destroy(minimapCanvas.gameObject);
            }
        }

        private void ConfigureScaleForScene(string sceneName)
        {
            switch (sceneName)
            {
                case "InfiniteStairsScene":
                    orthoSize = 14f;
                    cameraHeightOffset = 26f;
                    break;
                case "BrokenPortalScene":
                    orthoSize = 20f;
                    cameraHeightOffset = 36f;
                    break;
                case "Level1_Main":
                case "BossArena":
                    orthoSize = 26f;
                    cameraHeightOffset = 45f;
                    break;
                case "RabbitKingdom_Night":
                    orthoSize = 24f;
                    cameraHeightOffset = 38f;
                    break;
                case "AltarSanctuary":
                    orthoSize = 14f;
                    cameraHeightOffset = 22f;
                    break;
                default:
                    orthoSize = 20f;
                    cameraHeightOffset = 34f;
                    break;
            }
        }

        private void ResolvePlayer()
        {
            var pc = FindAnyObjectByType<PlayerController>();
            if (pc != null)
            {
                playerTransform = pc.transform;
                headingTransform = pc.CameraTransform != null ? pc.CameraTransform : pc.transform;
                return;
            }

            var l1 = FindAnyObjectByType<PlayerCubeMovement>();
            if (l1 != null)
            {
                playerTransform = l1.transform;
                headingTransform = l1.transform;
                return;
            }

            GameObject tagged = GameObject.FindGameObjectWithTag("Player");
            if (tagged != null)
            {
                playerTransform = tagged.transform;
                headingTransform = tagged.transform;
            }
        }

        private void BuildMinimapCamera()
        {
            minimapRT = new RenderTexture(MapTexSize, MapTexSize, 16, RenderTextureFormat.ARGB32);
            minimapRT.name = "RT_GameMinimap";
            minimapRT.Create();

            GameObject camObj = new GameObject("Minimap_OrthoCamera");
            camObj.transform.SetParent(transform, false);
            minimapCamera = camObj.AddComponent<Camera>();
            minimapCamera.orthographic = true;
            minimapCamera.orthographicSize = orthoSize;
            minimapCamera.nearClipPlane = 0.5f;
            minimapCamera.farClipPlane = 140f;
            minimapCamera.clearFlags = CameraClearFlags.SolidColor;
            minimapCamera.backgroundColor = new Color(0.04f, 0.055f, 0.10f, 1f);
            minimapCamera.targetTexture = minimapRT;
            minimapCamera.depth = -10f;
            minimapCamera.cullingMask = ~(1 << LayerMask.NameToLayer("UI"));
            minimapCamera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        }

        private void BuildMinimapHud()
        {
            GameObject canvasObj = new GameObject("Canvas_MinimapHUD");
            minimapCanvas = canvasObj.AddComponent<Canvas>();
            minimapCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            minimapCanvas.sortingOrder = 45;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            minimapGroup = canvasObj.AddComponent<CanvasGroup>();
            minimapGroup.interactable = false;
            minimapGroup.blocksRaycasts = false;

            Font font = LoadChineseFriendlyFont();

            // Top-right root container
            GameObject root = new GameObject("Minimap_Container", typeof(RectTransform));
            root.transform.SetParent(canvasObj.transform, false);
            RectTransform rootRt = root.GetComponent<RectTransform>();
            rootRt.anchorMin = new Vector2(1f, 1f);
            rootRt.anchorMax = new Vector2(1f, 1f);
            rootRt.pivot = new Vector2(1f, 1f);
            rootRt.anchoredPosition = new Vector2(-28f, -28f);
            rootRt.sizeDelta = new Vector2(MapUiDiameter, MapUiDiameter);

            // Level 2 obsidian-indigo outer backing
            GameObject bgObj = new GameObject("Minimap_OuterBack", typeof(RectTransform));
            bgObj.transform.SetParent(root.transform, false);
            Image bgImg = bgObj.AddComponent<Image>();
            bgImg.sprite = circleSprite;
            bgImg.color = new Color(0.05f, 0.06f, 0.10f, 0.90f);
            RectTransform bgRt = bgObj.GetComponent<RectTransform>();
            bgRt.anchorMin = bgRt.anchorMax = new Vector2(0.5f, 0.5f);
            bgRt.sizeDelta = new Vector2(MapUiDiameter + 10f, MapUiDiameter + 10f);

            // Circular Mask holding live orthographic RawImage
            GameObject maskObj = new GameObject("Minimap_CircleMask", typeof(RectTransform));
            maskObj.transform.SetParent(root.transform, false);
            Image maskImg = maskObj.AddComponent<Image>();
            maskImg.sprite = circleSprite;
            Mask mask = maskObj.AddComponent<Mask>();
            mask.showMaskGraphic = false;
            RectTransform maskRt = maskObj.GetComponent<RectTransform>();
            maskRt.anchorMin = maskRt.anchorMax = new Vector2(0.5f, 0.5f);
            maskRt.sizeDelta = new Vector2(MapUiDiameter - 8f, MapUiDiameter - 8f);

            GameObject feedObj = new GameObject("Minimap_Feed", typeof(RectTransform));
            feedObj.transform.SetParent(maskObj.transform, false);
            RawImage raw = feedObj.AddComponent<RawImage>();
            raw.texture = minimapRT;
            raw.color = Color.white;
            RectTransform feedRt = raw.rectTransform;
            feedRt.anchorMin = Vector2.zero;
            feedRt.anchorMax = Vector2.one;
            feedRt.offsetMin = Vector2.zero;
            feedRt.offsetMax = Vector2.zero;

            // Dynamic markers layer (inside the circle)
            GameObject mkRoot = new GameObject("Minimap_Markers", typeof(RectTransform));
            mkRoot.transform.SetParent(root.transform, false);
            markersRootRT = mkRoot.GetComponent<RectTransform>();
            markersRootRT.anchorMin = markersRootRT.anchorMax = new Vector2(0.5f, 0.5f);
            markersRootRT.sizeDelta = new Vector2(MapUiDiameter, MapUiDiameter);

            // Center Golden Player Directional Arrow
            GameObject arrowObj = new GameObject("Player_Arrow", typeof(RectTransform));
            arrowObj.transform.SetParent(root.transform, false);
            Image arrowImg = arrowObj.AddComponent<Image>();
            arrowImg.sprite = arrowSprite;
            arrowImg.color = new Color(1.0f, 0.86f, 0.34f, 1f);
            playerArrowRT = arrowObj.GetComponent<RectTransform>();
            playerArrowRT.anchorMin = playerArrowRT.anchorMax = new Vector2(0.5f, 0.5f);
            playerArrowRT.sizeDelta = new Vector2(26f, 26f);

            // Crisp Level 2 Antique-Gold Outer Rim Ring
            GameObject ringObj = new GameObject("Minimap_Ring", typeof(RectTransform));
            ringObj.transform.SetParent(root.transform, false);
            Image ringImg = ringObj.AddComponent<Image>();
            ringImg.sprite = ringSprite;
            ringImg.color = new Color(0.92f, 0.78f, 0.42f, 0.78f);
            RectTransform ringRt = ringObj.GetComponent<RectTransform>();
            ringRt.anchorMin = ringRt.anchorMax = new Vector2(0.5f, 0.5f);
            ringRt.sizeDelta = new Vector2(MapUiDiameter + 4f, MapUiDiameter + 4f);

            // North Compass Badge ("N") — matching Level 2 obsidian & gold tokens
            GameObject nBadge = new GameObject("Compass_N", typeof(RectTransform));
            nBadge.transform.SetParent(root.transform, false);
            Image nBg = nBadge.AddComponent<Image>();
            nBg.sprite = circleSprite;
            nBg.color = new Color(0.06f, 0.07f, 0.11f, 0.96f);
            RectTransform nRt = nBadge.GetComponent<RectTransform>();
            nRt.anchorMin = nRt.anchorMax = new Vector2(0.5f, 1f);
            nRt.anchoredPosition = new Vector2(0f, -2f);
            nRt.sizeDelta = new Vector2(28f, 28f);

            GameObject nTxtObj = new GameObject("Label", typeof(RectTransform));
            nTxtObj.transform.SetParent(nBadge.transform, false);
            Text nTxt = nTxtObj.AddComponent<Text>();
            nTxt.font = font;
            nTxt.text = "N";
            nTxt.fontSize = 16;
            nTxt.fontStyle = FontStyle.Bold;
            nTxt.alignment = TextAnchor.MiddleCenter;
            nTxt.color = new Color(1.0f, 0.91f, 0.62f, 1f);
            nTxt.rectTransform.anchorMin = Vector2.zero;
            nTxt.rectTransform.anchorMax = Vector2.one;
            nTxt.rectTransform.offsetMin = Vector2.zero;
            nTxt.rectTransform.offsetMax = Vector2.zero;
        }

        private static bool WasToggleKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
                return Keyboard.current.mKey.wasPressedThisFrame;
#endif
            return Input.GetKeyDown(KeyCode.M);
        }

        private void Update()
        {
            if (playerTransform == null)
                ResolvePlayer();

            bool suppressed = IsSuppressedByGameState();
            if (!suppressed && WasToggleKeyPressed())
            {
                userVisible = !userVisible;
            }

            bool shouldShow = userVisible && playerTransform != null && !suppressed;
            if (minimapGroup != null)
                minimapGroup.alpha = Mathf.MoveTowards(minimapGroup.alpha, shouldShow ? 1f : 0f, Time.unscaledDeltaTime * 10f);
            if (minimapCamera != null)
                minimapCamera.enabled = shouldShow;

            if (!shouldShow) return;

            if (Time.time >= nextMarkerRefreshTime || lastSeenCarrotVersion != CarrotMarkerSystem.MarkersVersion)
            {
                nextMarkerRefreshTime = Time.time + 1.0f;
                lastSeenCarrotVersion = CarrotMarkerSystem.MarkersVersion;
                RefreshSceneMarkers();
            }
        }

        private void LateUpdate()
        {
            if (playerTransform == null || minimapCamera == null || !minimapCamera.enabled)
                return;

            Vector3 pPos = playerTransform.position;
            minimapCamera.transform.position = new Vector3(pPos.x, pPos.y + cameraHeightOffset, pPos.z);

            if (playerArrowRT != null)
            {
                Transform h = headingTransform != null ? headingTransform : playerTransform;
                float yaw = h.eulerAngles.y;
                playerArrowRT.localRotation = Quaternion.Euler(0f, 0f, -yaw);
            }

            UpdateMarkerBlips(pPos);
        }

        private bool IsSuppressedByGameState()
        {
            if (Time.timeScale <= 0f) return true;
            if (UnifiedLevelUiManager.IsOverlayOpen) return true;
            if (AltarSanctuaryController.IsUiOpen) return true;
            if (VillageDialogueManager.IsDialogueOpen || AncientBookInteractable.IsBookOpen) return true;

            if (cachedFlow == null)
                cachedFlow = FindAnyObjectByType<GameFlowManager>();

            if (cachedFlow != null)
            {
                var st = cachedFlow.CurrentState;
                if (st != GameFlowManager.GameState.PlayingLevel1 && st != GameFlowManager.GameState.PlayingLevel2)
                    return true;
            }
            return false;
        }

        private void RefreshSceneMarkers()
        {
            HashSet<Transform> seen = new HashSet<Transform>();
            List<(Transform t, MarkerKind k)> desired = new List<(Transform, MarkerKind)>();

            foreach (var p in FindObjectsByType<GamePortal>(FindObjectsInactive.Exclude))
            {
                if (p != null && p.gameObject.activeInHierarchy && seen.Add(p.transform))
                    desired.Add((p.transform, MarkerKind.Portal));
            }
            foreach (var pp in FindObjectsByType<PerspectivePortalTestLogic>(FindObjectsInactive.Exclude))
            {
                if (pp != null && pp.gameObject.activeInHierarchy && seen.Add(pp.transform))
                    desired.Add((pp.transform, MarkerKind.Portal));
            }
            foreach (var vf in FindObjectsByType<PenroseVoidFinale>(FindObjectsInactive.Exclude))
            {
                // 排除 Level 2-1 僅供邊界墜亡用的外部觸發空物件（避免小地圖出現多餘幽靈藍點）
                if (vf != null && !vf.IsExternalTriggerOnly && vf.gameObject.activeInHierarchy && seen.Add(vf.transform))
                    desired.Add((vf.transform, MarkerKind.Portal));
            }
            foreach (var bw in FindObjectsByType<BossWeakpoint>(FindObjectsInactive.Exclude))
            {
                if (bw != null && bw.gameObject.activeInHierarchy && seen.Add(bw.transform))
                    desired.Add((bw.transform, MarkerKind.Boss));
            }
            foreach (var npc in FindObjectsByType<VillageRabbitNpc>(FindObjectsInactive.Exclude))
            {
                if (npc != null && npc.gameObject.activeInHierarchy && seen.Add(npc.transform))
                {
                    MarkerKind kind = npc.name.Contains("OldKing") ? MarkerKind.OldKing : MarkerKind.Npc;
                    desired.Add((npc.transform, kind));
                }
            }
            GameObject oldKingFallback = GameObject.Find("NPC_OldKing_Rabbit");
            if (oldKingFallback != null && oldKingFallback.activeInHierarchy && seen.Add(oldKingFallback.transform))
            {
                desired.Add((oldKingFallback.transform, MarkerKind.OldKing));
            }
            foreach (var boat in FindObjectsByType<VillageBoatController>(FindObjectsInactive.Exclude))
            {
                if (boat != null && boat.gameObject.activeInHierarchy && seen.Add(boat.transform))
                    desired.Add((boat.transform, MarkerKind.Boat));
            }

            // 投影提示神殿（TheImpossible_Hint、TheImpossible_Triangle 等）以獨立紫羅蘭色標示
            AddNamedHintMarker("TheImpossible_Hint", seen, desired);
            AddNamedHintMarker("TheImpossible_Triangle", seen, desired);

            // 玩家主動放置的胡蘿蔔標記（鮮明橘色，即時顯示於小地圖上協助辨認走過的路徑）
            CarrotMarkerSystem carrotSys = CarrotMarkerSystem.ActiveInstance;
            if (carrotSys != null)
            {
                var carrotTrs = carrotSys.ActivePrimaryTransforms;
                for (int i = 0; i < carrotTrs.Count; i++)
                {
                    Transform ct = carrotTrs[i];
                    if (ct != null && ct.gameObject.activeInHierarchy && seen.Add(ct))
                        desired.Add((ct, MarkerKind.Carrot));
                }
            }

            // Rebuild blip pool only when count changes or any tracked target was destroyed
            bool needsRebuild = desired.Count != markers.Count;
            if (!needsRebuild)
            {
                for (int i = 0; i < markers.Count; i++)
                {
                    if (markers[i].target != desired[i].t)
                    {
                        needsRebuild = true;
                        break;
                    }
                }
            }
            if (!needsRebuild) return;

            for (int i = 0; i < markers.Count; i++)
            {
                if (markers[i].uiRect != null)
                    Destroy(markers[i].uiRect.gameObject);
            }
            markers.Clear();

            for (int i = 0; i < desired.Count; i++)
            {
                var item = desired[i];
                GameObject blip = new GameObject($"Blip_{item.k}_{i}", typeof(RectTransform));
                blip.transform.SetParent(markersRootRT, false);
                Image img = blip.AddComponent<Image>();
                RectTransform rt = blip.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);

                if (item.k == MarkerKind.Portal)
                {
                    img.sprite = diamondSprite;
                    img.color = new Color(0.24f, 0.92f, 1.0f, 0.98f);
                    rt.sizeDelta = new Vector2(16f, 16f);
                }
                else if (item.k == MarkerKind.Hint)
                {
                    img.sprite = diamondSprite;
                    img.color = new Color(0.84f, 0.45f, 1.0f, 0.98f); // 鮮明紫羅蘭色：投影提示
                    rt.sizeDelta = new Vector2(14f, 14f);
                }
                else if (item.k == MarkerKind.Boss)
                {
                    img.sprite = circleSprite;
                    img.color = new Color(1.0f, 0.24f, 0.28f, 0.95f);
                    rt.sizeDelta = new Vector2(14f, 14f);
                }
                else if (item.k == MarkerKind.Carrot)
                {
                    img.sprite = circleSprite;
                    bool glowLoop = CarrotMarkerSystem.ActiveInstance != null && CarrotMarkerSystem.ActiveInstance.IsLoopClosed;
                    img.color = glowLoop
                        ? new Color(1.0f, 0.90f, 0.32f, 1.0f)
                        : new Color(1.0f, 0.50f, 0.10f, 0.98f); // 鮮明胡蘿蔔橘
                    rt.sizeDelta = new Vector2(10f, 10f);
                }
                else if (item.k == MarkerKind.Boat)
                {
                    img.sprite = diamondSprite;
                    img.color = new Color(0.55f, 0.96f, 0.80f, 0.96f); // 清爽海藍綠：可操控小船
                    rt.sizeDelta = new Vector2(14f, 14f);
                }
                else if (item.k == MarkerKind.OldKing)
                {
                    img.sprite = circleSprite;
                    img.color = new Color(1.0f, 0.20f, 0.20f, 1.0f); // 鮮明紅點：老國王目標位置
                    rt.sizeDelta = new Vector2(16f, 16f);
                    blip.transform.SetAsLastSibling();
                }
                else
                {
                    img.sprite = circleSprite;
                    img.color = new Color(1.0f, 0.84f, 0.48f, 0.90f);
                    rt.sizeDelta = new Vector2(10f, 10f);
                }

                markers.Add(new TrackedMarker
                {
                    target = item.t,
                    kind = item.k,
                    uiRect = rt,
                    uiImage = img
                });
            }
        }

        private static void AddNamedHintMarker(string objName, HashSet<Transform> seen, List<(Transform t, MarkerKind k)> desired)
        {
            GameObject go = GameObject.Find(objName);
            if (go != null && go.activeInHierarchy && seen.Add(go.transform))
            {
                desired.Add((go.transform, MarkerKind.Hint));
            }
        }

        private void UpdateMarkerBlips(Vector3 playerPos)
        {
            float scale = MapInnerRadius / Mathf.Max(1f, orthoSize);

            for (int i = 0; i < markers.Count; i++)
            {
                TrackedMarker m = markers[i];
                if (m.uiRect == null) continue;
                if (m.target == null || !m.target.gameObject.activeInHierarchy)
                {
                    m.uiRect.gameObject.SetActive(false);
                    continue;
                }

                Vector3 delta = m.target.position - playerPos;
                Vector2 mapPos = new Vector2(delta.x * scale, delta.z * scale);
                float dist = mapPos.magnitude;

                // Show NPCs and Carrots only within radar radius; clamp Portals & Bosses to rim edge so player always sees direction!
                if ((m.kind == MarkerKind.Npc || m.kind == MarkerKind.Carrot) && dist > MapInnerRadius)
                {
                    m.uiRect.gameObject.SetActive(false);
                    continue;
                }

                m.uiRect.gameObject.SetActive(true);
                if (m.kind == MarkerKind.Carrot && m.uiImage != null)
                {
                    bool glowLoop = CarrotMarkerSystem.ActiveInstance != null && CarrotMarkerSystem.ActiveInstance.IsLoopClosed;
                    m.uiImage.color = glowLoop
                        ? new Color(1.0f, 0.90f, 0.32f, 1.0f)
                        : new Color(1.0f, 0.50f, 0.10f, 0.98f);
                }
                if (dist > MapInnerRadius - 6f)
                {
                    mapPos = mapPos.normalized * (MapInnerRadius - 6f);
                }
                if (m.kind == MarkerKind.OldKing)
                {
                    float pulse = 1f + Mathf.Sin(Time.unscaledTime * 5f) * 0.16f;
                    m.uiRect.localScale = Vector3.one * pulse;
                }
                m.uiRect.anchoredPosition = mapPos;
            }
        }

        private void GenerateUiSprites()
        {
            circleSprite = CreateCircleSprite(128, filled: true);
            ringSprite = CreateCircleSprite(256, filled: false);
            arrowSprite = CreateArrowSprite(64);
            diamondSprite = CreateDiamondSprite(32);
        }

        private static Font LoadChineseFriendlyFont()
        {
            try
            {
                Font osFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft JhengHei", "Microsoft YaHei", "PingFang TC", "Noto Sans TC", "Arial" },
                    20);
                if (osFont != null) return osFont;
            }
            catch { }
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private static Sprite CreateCircleSprite(int size, bool filled)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size * 0.5f;
            float outer = half - 2f;
            float ringThickness = Mathf.Max(4.5f, size * 0.036f);
            float inner = filled ? 0f : outer - ringThickness;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - half) * (x + 0.5f - half) + (y + 0.5f - half) * (y + 0.5f - half));
                    float a = Mathf.Clamp01((outer - d) * 0.9f + 0.5f);
                    if (!filled) a *= Mathf.Clamp01((d - inner) * 0.9f + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateArrowSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color clear = new Color(1f, 1f, 1f, 0f);
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    // Sleek upward-pointing chevron/dart arrow
                    float halfW = Mathf.Lerp(0.72f, 0f, Mathf.Clamp01((ny + 0.72f) / 1.54f));
                    bool inside = ny <= 0.82f && ny >= -0.72f && Mathf.Abs(nx) <= halfW;
                    // Cut a neat notch at the bottom center
                    if (inside && ny < -0.25f && Mathf.Abs(nx) < (-0.25f - ny) * 0.72f)
                        inside = false;
                    tex.SetPixel(x, y, inside ? Color.white : clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateDiamondSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float manhattan = (Mathf.Abs(x + 0.5f - half) + Mathf.Abs(y + 0.5f - half)) / (half - 2f);
                    float a = Mathf.Clamp01((1f - manhattan) * 4f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
