using System.Collections;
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

namespace MiniProject.Village
{
    /// <summary>
    /// Interactive ancient book & portal-activation pedestal puzzle in RabbitKingdom_Night:
    /// - Before Level 1 (!GameProgressState.TailSetToShort):
    ///     1. Central portal starts dormant/inactive.
    ///     2. Player finds the ancient book tucked behind the Old King's bamboo lantern, looks at it up close,
    ///        presses [E] to read the story from StoryTexts.json, and automatically takes/carries the book.
    ///     3. Player carries the book to the carved stone pedestal beside the portal and presses [E] to place it,
    ///        awakening the portal with a luminous burst so they can enter Level 1!
    /// - Before Level 2 (GameProgressState.TailSetToShort == true):
    ///     Book is already placed on the pedestal (still readable if desired) and the portal is already active.
    /// </summary>
    public class AncientBookInteractable : MonoBehaviour
    {
        public enum BookState
        {
            OnGround,
            Carried,
            PlacedOnPedestal
        }

        public static AncientBookInteractable Instance { get; private set; }
        public static bool IsBookOpen { get; private set; }
        public static bool IsBookFocused { get; private set; }
        public static bool IsCarryingBook => Instance != null && Instance.bookState == BookState.Carried;

        [Header("Interaction Range & Gaze")]
        [SerializeField] private float interactRange = 2.25f;
        [SerializeField] private float pedestalInteractRange = 3.8f;
        [SerializeField] private float gazeCenterRadius = 0.15f;

        [Header("Pedestal & Portal Targets")]
        [SerializeField] private Transform pedestalTransform;
        [SerializeField] private Transform pedestalBookAnchor;
        [SerializeField] private GameObject portalRootObject;
        [SerializeField] private GameObject portalSphereFxObject;
        [SerializeField] private Light bookSoftLight;
        [SerializeField] private Light pedestalAuraLight;

        [Header("Highlight")]
        [SerializeField] private Color glowColor = new Color(1.0f, 0.88f, 0.44f, 1f);

        private static readonly Color CardBg        = new Color(0.06f, 0.07f, 0.11f, 0.96f);
        private static readonly Color GoldBorder    = new Color(0.92f, 0.78f, 0.42f, 0.80f);
        private static readonly Color GoldTitle     = new Color(1.0f, 0.91f, 0.62f, 1f);
        private static readonly Color CyanTag       = new Color(0.62f, 0.88f, 1.0f, 0.95f);
        private static readonly Color BodyColor     = new Color(0.93f, 0.94f, 0.98f, 1f);
        private static readonly Color GoldBtnNormal = new Color(0.84f, 0.68f, 0.28f, 0.98f);
        private static readonly Color GoldBtnHover  = new Color(0.96f, 0.82f, 0.42f, 1f);
        private static readonly Color GoldBtnText   = new Color(0.08f, 0.08f, 0.10f, 1f);

        private BookState bookState = BookState.OnGround;
        private bool takeBookOnClose;
        private bool isViewingPedestalHint;
        private bool isPlacingAnimation;

        private PlayerController playerController;
        private PlayerRabbitVisualController rabbitVisual;
        private Camera mainCam;
        private readonly List<Material> rimMats = new List<Material>();
        private float hoverGlow;
        private float openCooldownUntil;
        private Vector3 placedBasePos;

        private StoryPage[] pages;
        private int pageIndex;

        private Font uiFont;
        private Canvas bookCanvas;
        private GameObject promptObj;
        private Text promptLabel;
        private GameObject readerPanel;
        private RectTransform cardRT;
        private Text tagTxt;
        private Text titleTxt;
        private Text bodyTxt;
        private Text pageCountTxt;
        private Text nextBtnTxt;

        private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        private static readonly int GlowIntensityId = Shader.PropertyToID("_GlowIntensity");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            IsBookOpen = false;
            IsBookFocused = false;
            IsFKeyClaimedByPedestal = false;
        }

        public static bool IsFKeyClaimedByPedestal { get; private set; }

        public static void ForceActivatePortalForGodKey()
        {
            if (Instance != null)
            {
                Instance.SnapBookOntoPedestalAndActivatePortal(playBurst: false);
            }
        }

        private void Awake()
        {
            Instance = this;
            IsBookOpen = false;
            IsBookFocused = false;
            uiFont = LoadChineseFont();
            EnsureEventSystem();
            ResolveSceneTargets();
            AttachRimGlowShells();
            BuildUI();
        }

        private void Start()
        {
            playerController = FindAnyObjectByType<PlayerController>();
            if (playerController != null)
                rabbitVisual = playerController.GetComponent<PlayerRabbitVisualController>();
            mainCam = Camera.main;

            // Pre-Level 2 (already returned from Act 1 Altar): book is already on pedestal & portal already active!
            // Pre-Level 1 (fresh start): book stays hidden near Old King & portal starts dormant until book is placed!
            if (GameProgressState.TailSetToShort)
            {
                SnapBookOntoPedestalAndActivatePortal(playBurst: false);
            }
            else
            {
                bookState = BookState.OnGround;
                SetPortalActiveState(false);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            IsBookOpen = false;
            IsBookFocused = false;
            IsFKeyClaimedByPedestal = false;
            if (bookCanvas != null) Destroy(bookCanvas.gameObject);
            for (int i = 0; i < rimMats.Count; i++)
            {
                if (rimMats[i] != null) Destroy(rimMats[i]);
            }
            rimMats.Clear();
        }

        private void ResolveSceneTargets()
        {
            if (portalRootObject == null)
                portalRootObject = GameObject.Find("RabbitKingdom_Portal_To_Level2_1");
            if (portalSphereFxObject == null)
                portalSphereFxObject = GameObject.Find("FX/PortalSphere");
            if (pedestalTransform == null)
            {
                GameObject p = GameObject.Find("Portal_Book_Pedestal");
                if (p != null) pedestalTransform = p.transform;
            }
            if (pedestalBookAnchor == null && pedestalTransform != null)
                pedestalBookAnchor = pedestalTransform.Find("Book_Place_Anchor");
            if (bookSoftLight == null)
            {
                Transform l = transform.Find("Book_SoftGlow");
                if (l != null) bookSoftLight = l.GetComponent<Light>();
            }
            if (pedestalAuraLight == null && pedestalTransform != null)
            {
                Transform l = pedestalTransform.Find("Pedestal_Aura_Light");
                if (l != null) pedestalAuraLight = l.GetComponent<Light>();
            }
        }

        private void Update()
        {
            if (playerController == null)
            {
                playerController = FindAnyObjectByType<PlayerController>();
                if (playerController != null) rabbitVisual = playerController.GetComponent<PlayerRabbitVisualController>();
            }
            if (mainCam == null) mainCam = Camera.main;

            if (bookState == BookState.Carried && !isPlacingAnimation)
            {
                UpdateCarriedPose(immediate: false);
            }
            else if (bookState == BookState.PlacedOnPedestal && !isPlacingAnimation)
            {
                // Gentle serene hover over the stone pedestal
                float bob = Mathf.Sin(Time.time * 1.9f) * 0.025f;
                transform.position = placedBasePos + Vector3.up * bob;
            }

            if (IsBookOpen)
            {
                IsBookFocused = false;
                IsFKeyClaimedByPedestal = false;
                UpdateRimGlow(0f);
                if (Time.unscaledTime >= openCooldownUntil)
                {
                    if (WasAdvancePressed()) AdvanceOrClose();
                    else if (WasEscapePressed()) CloseBook();
                }
                return;
            }

            bool blocked = Time.timeScale <= 0f
                        || isPlacingAnimation
                        || UnifiedLevelUiManager.IsOverlayOpen
                        || VillageDialogueManager.IsDialogueOpen
                        || VillageInteractionController.IsRidingBoat
                        || playerController == null
                        || playerController.InputLocked;

            if (blocked)
            {
                IsBookFocused = false;
                IsFKeyClaimedByPedestal = false;
                SetPrompt(false, "");
                UpdateRimGlow(bookState == BookState.PlacedOnPedestal ? 0.45f : 0f);
                return;
            }

            IsFKeyClaimedByPedestal = false;

            if (bookState == BookState.OnGround)
            {
                bool focusedBook = CheckTargetGaze(transform.position + Vector3.up * 0.12f, interactRange);
                bool lookingAtPedestal = !focusedBook && CheckPedestalGaze();

                IsBookFocused = focusedBook || lookingAtPedestal;
                UpdateRimGlow(focusedBook ? 1.35f : 0f);

                if (focusedBook)
                {
                    SetPrompt(true, "[E]  翻閱並帶走");
                    if (Time.unscaledTime >= openCooldownUntil && WasEKeyPressed())
                    {
                        takeBookOnClose = true;
                        isViewingPedestalHint = false;
                        OpenBook();
                    }
                }
                else if (lookingAtPedestal)
                {
                    SetPrompt(true, "[E]  查看祭壇");
                    if (Time.unscaledTime >= openCooldownUntil && WasEKeyPressed())
                    {
                        takeBookOnClose = false;
                        isViewingPedestalHint = true;
                        OpenPedestalHint();
                    }
                }
                else
                {
                    SetPrompt(false, "");
                }
            }
            else if (bookState == BookState.Carried)
            {
                UpdateRimGlow(0.35f);
                bool lookingAtPedestal = CheckPedestalGaze();
                IsBookFocused = lookingAtPedestal;
                IsFKeyClaimedByPedestal = lookingAtPedestal;
                SetPrompt(lookingAtPedestal, "[E] 查看祭壇   [F] 放上古籍");

                if (lookingAtPedestal && Time.unscaledTime >= openCooldownUntil)
                {
                    if (WasEKeyPressed())
                    {
                        takeBookOnClose = false;
                        isViewingPedestalHint = true;
                        OpenPedestalHint();
                    }
                    else if (WasFKeyPressed())
                    {
                        StartCoroutine(PlaceBookOnPedestalRoutine());
                    }
                }
            }
            else // PlacedOnPedestal (readable when looking anywhere at the book or pedestal!)
            {
                bool focused = CheckTargetGaze(transform.position + Vector3.up * 0.08f, Mathf.Max(interactRange, 3.2f))
                            || CheckPedestalGaze();
                IsBookFocused = focused;
                UpdateRimGlow(focused ? 1.45f : 0.45f);
                SetPrompt(focused, "[E]  翻閱");

                if (focused && Time.unscaledTime >= openCooldownUntil && WasEKeyPressed())
                {
                    takeBookOnClose = false;
                    isViewingPedestalHint = false;
                    OpenBook();
                }
            }
        }

        private bool CheckPedestalGaze()
        {
            if (pedestalTransform == null || playerController == null || mainCam == null)
                return false;

            // Gather full world bounds covering the ENTIRE pedestal (base, body, rim, ornaments)
            Bounds fullBounds = new Bounds(pedestalTransform.position + Vector3.up * 0.55f, new Vector3(1.2f, 1.3f, 1.2f));
            bool hasBounds = false;

            Renderer[] rends = pedestalTransform.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null || !rends[i].enabled) continue;
                if (!hasBounds) { fullBounds = rends[i].bounds; hasBounds = true; }
                else fullBounds.Encapsulate(rends[i].bounds);
            }
            Collider[] cols = pedestalTransform.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] == null || !cols[i].enabled) continue;
                if (!hasBounds) { fullBounds = cols[i].bounds; hasBounds = true; }
                else fullBounds.Encapsulate(cols[i].bounds);
            }

            float effectiveRange = Mathf.Max(pedestalInteractRange, 3.6f);
            Vector3 playerPos = playerController.transform.position;
            Vector3 closestEdge = fullBounds.ClosestPoint(playerPos);
            Vector3 delta = closestEdge - playerPos;
            if (Mathf.Abs(delta.y) > 3.0f) return false;
            if (new Vector2(delta.x, delta.z).sqrMagnitude > effectiveRange * effectiveRange) return false;

            Ray centerRay = mainCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            float camToPlayer = Vector3.Distance(mainCam.transform.position, playerPos);
            float maxRayDist = effectiveRange + camToPlayer + 1.8f;

            // 1. Direct physics ray hit on ANY collider belonging to the pedestal
            RaycastHit[] hits = Physics.RaycastAll(centerRay, maxRayDist, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider != null && hits[i].collider.transform.IsChildOf(pedestalTransform))
                    return true;
            }

            // 2. Sight ray intersects the pedestal's expanded full bounding box (works anywhere on base, sides, top, corners!)
            Bounds hitBounds = fullBounds;
            hitBounds.Expand(0.28f);
            if (hitBounds.IntersectRay(centerRay, out float hitDist) && hitDist <= maxRayDist)
                return true;

            // 3. Generous multi-point screen proximity fallback across the pedestal's body
            Vector3 c = fullBounds.center;
            Vector3 e = fullBounds.extents;
            Vector3[] samplePts =
            {
                c,
                c + Vector3.up * (e.y * 0.85f),
                c - Vector3.up * (e.y * 0.70f),
                c + Vector3.right * (e.x * 0.85f),
                c - Vector3.right * (e.x * 0.85f),
                c + Vector3.forward * (e.z * 0.85f),
                c - Vector3.forward * (e.z * 0.85f)
            };
            float generousViewportRadius = Mathf.Max(gazeCenterRadius * 1.45f, 0.20f);
            for (int i = 0; i < samplePts.Length; i++)
            {
                Vector3 vp = mainCam.WorldToViewportPoint(samplePts[i]);
                if (vp.z <= 0.1f) continue;
                if (Vector2.Distance(new Vector2(vp.x, vp.y), new Vector2(0.5f, 0.5f)) <= generousViewportRadius)
                    return true;
            }

            return false;
        }

        private bool CheckTargetGaze(Vector3 worldTarget, float maxRange)
        {
            if (playerController == null || mainCam == null) return false;
            Vector3 d = worldTarget - playerController.transform.position;
            if (Mathf.Abs(d.y) > 2.4f) return false;
            if (new Vector2(d.x, d.z).sqrMagnitude > maxRange * maxRange) return false;

            Vector3 vp = mainCam.WorldToViewportPoint(worldTarget);
            if (vp.z <= 0.1f) return false;

            float centerErr = Vector2.Distance(new Vector2(vp.x, vp.y), new Vector2(0.5f, 0.5f));
            return centerErr <= gazeCenterRadius;
        }

        private void UpdateCarriedPose(bool immediate)
        {
            if (playerController == null) return;
            bool isThirdPerson = rabbitVisual != null && rabbitVisual.IsThirdPerson;
            Vector3 targetPos;
            Quaternion targetRot;

            if (!isThirdPerson && mainCam != null)
            {
                targetPos = mainCam.transform.position
                          + mainCam.transform.forward * 0.64f
                          + mainCam.transform.right * 0.26f
                          - mainCam.transform.up * 0.22f;
                targetRot = mainCam.transform.rotation * Quaternion.Euler(14f, -20f, 0f);
            }
            else
            {
                Transform pt = playerController.transform;
                targetPos = pt.position + pt.forward * 0.72f + Vector3.up * 0.50f;
                targetRot = pt.rotation * Quaternion.Euler(12f, 0f, 0f);
            }

            if (immediate)
            {
                transform.position = targetPos;
                transform.rotation = targetRot;
            }
            else
            {
                float k = 1f - Mathf.Exp(-Time.deltaTime * 16f);
                transform.position = Vector3.Lerp(transform.position, targetPos, k);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, k);
            }
        }

        private IEnumerator PlaceBookOnPedestalRoutine()
        {
            isPlacingAnimation = true;
            IsBookFocused = false;
            SetPrompt(false, "");

            Vector3 startPos = transform.position;
            Quaternion startRot = transform.rotation;

            Vector3 destPos = pedestalBookAnchor != null
                ? pedestalBookAnchor.position
                : (pedestalTransform != null ? pedestalTransform.position + Vector3.up * 0.86f : startPos);
            Quaternion destRot = pedestalBookAnchor != null
                ? pedestalBookAnchor.rotation
                : Quaternion.Euler(0f, 90f, 0f);

            float dur = 0.75f;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                float eased = u * u * (3f - 2f * u);
                Vector3 arcPos = Vector3.Lerp(startPos, destPos, eased) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * 0.25f);
                transform.position = arcPos;
                transform.rotation = Quaternion.Slerp(startRot, destRot, eased);
                yield return null;
            }

            transform.position = destPos;
            transform.rotation = destRot;
            placedBasePos = destPos;
            bookState = BookState.PlacedOnPedestal;

            if (bookSoftLight != null)
            {
                bookSoftLight.intensity = 1.6f;
                bookSoftLight.range = 4.2f;
            }
            if (pedestalAuraLight != null)
            {
                pedestalAuraLight.enabled = true;
                pedestalAuraLight.intensity = 3.2f;
            }

            // Awaken the central portal with a luminous particle burst!
            SetPortalActiveState(true);
            SpawnPortalAwakenBurst(destPos);
            if (portalRootObject != null)
                SpawnPortalAwakenBurst(portalRootObject.transform.position + Vector3.up * 1.4f);

            isPlacingAnimation = false;
        }

        private void SnapBookOntoPedestalAndActivatePortal(bool playBurst)
        {
            ResolveSceneTargets();
            if (pedestalBookAnchor != null)
            {
                transform.position = pedestalBookAnchor.position;
                transform.rotation = pedestalBookAnchor.rotation;
            }
            else if (pedestalTransform != null)
            {
                transform.position = pedestalTransform.position + Vector3.up * 0.86f;
                transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            }
            placedBasePos = transform.position;
            bookState = BookState.PlacedOnPedestal;

            if (bookSoftLight != null)
            {
                bookSoftLight.intensity = 1.4f;
                bookSoftLight.range = 3.8f;
            }
            if (pedestalAuraLight != null)
            {
                pedestalAuraLight.enabled = true;
                pedestalAuraLight.intensity = 2.8f;
            }

            SetPortalActiveState(true);
            if (playBurst) SpawnPortalAwakenBurst(placedBasePos);
        }

        private void SetPortalActiveState(bool active)
        {
            if (portalRootObject != null)
                portalRootObject.SetActive(active);
            if (portalSphereFxObject != null)
                portalSphereFxObject.SetActive(active);
            if (pedestalAuraLight != null)
                pedestalAuraLight.enabled = active;
        }

        private void SpawnPortalAwakenBurst(Vector3 pos)
        {
            GameObject fx = new GameObject("Portal_Awaken_Burst");
            fx.transform.position = pos;
            ParticleSystem ps = fx.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main;
            m.playOnAwake = false;
            m.loop = false;
            m.duration = 1.4f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.8f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.065f);
            m.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.92f, 0.56f, 0.95f),
                new Color(0.45f, 0.92f, 1.0f, 0.90f)
            );
            m.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 48) });

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.25f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.55f, 0.92f, 1f), 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            col.color = g;

            var rend = fx.GetComponent<ParticleSystemRenderer>();
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            Material mat = new Material(s);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = 3150;
            rend.sharedMaterial = mat;

            ps.Play();
            Destroy(fx, 2.2f);
        }

        private void OpenPedestalHint()
        {
            if (IsBookOpen) return;
            pages = new[]
            {
                new StoryPage(
                    "中 央 祭 壇",
                    "封印傳送門的石台",
                    "傳說中這個祭壇封印著前往月球的傳送門，並且月球上有著能實現任何願望的機器，只是誰都不知道如何啟動這個祭壇...",
                    emphasizeHeadline: false)
            };
            OpenModalWithCurrentPages();
        }

        private void OpenBook()
        {
            if (IsBookOpen) return;
            StoryContentData.Reload();
            pages = StoryContentData.GetAncientBookPages(includeLevel2Extra: GameProgressState.TailSetToShort);
            if (pages == null || pages.Length == 0) return;
            OpenModalWithCurrentPages();
        }

        private void OpenModalWithCurrentPages()
        {
            IsBookOpen = true;
            IsBookFocused = false;
            pageIndex = 0;
            openCooldownUntil = Time.unscaledTime + 0.22f;

            SetPrompt(false, "");

            if (playerController != null)
            {
                playerController.InputLocked = true;
                playerController.SetCursorLocked(false);
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            RefreshPageUI();
            if (readerPanel != null)
            {
                readerPanel.SetActive(true);
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(cardRT);
            }
        }

        private void RefreshPageUI()
        {
            if (pages == null || pageIndex < 0 || pageIndex >= pages.Length) return;
            StoryPage p = pages[pageIndex];
            if (tagTxt != null) tagTxt.text = p.chapterTag ?? "";
            if (titleTxt != null) titleTxt.text = p.title ?? "";
            if (bodyTxt != null) bodyTxt.text = p.body ?? "";
            if (pageCountTxt != null) pageCountTxt.text = $"{pageIndex + 1} / {pages.Length}";
            bool isLast = pageIndex >= pages.Length - 1;
            if (nextBtnTxt != null)
                nextBtnTxt.text = isLast ? (isViewingPedestalHint ? "離 開" : (takeBookOnClose ? "帶 走 古 籍" : "闔 上 書 本")) : "下 一 頁";

            if (cardRT != null)
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(cardRT);
            }
        }

        public void AdvanceOrClose()
        {
            if (!IsBookOpen) return;
            openCooldownUntil = Time.unscaledTime + 0.18f;

            if (pages != null && pageIndex < pages.Length - 1)
            {
                pageIndex++;
                RefreshPageUI();
            }
            else
            {
                CloseBook();
            }
        }

        public void CloseBook()
        {
            if (!IsBookOpen) return;
            IsBookOpen = false;
            openCooldownUntil = Time.unscaledTime + 0.20f;

            if (readerPanel != null) readerPanel.SetActive(false);
            isViewingPedestalHint = false;

            if (takeBookOnClose && bookState == BookState.OnGround)
            {
                takeBookOnClose = false;
                bookState = BookState.Carried;
                UpdateCarriedPose(immediate: true);
            }

            if (playerController != null)
            {
                playerController.InputLocked = false;
                playerController.SetCursorLocked(true);
            }
        }

        private void SetPrompt(bool visible, string text)
        {
            if (promptObj == null) return;
            if (promptObj.activeSelf != visible) promptObj.SetActive(visible);
            if (visible && promptLabel != null && promptLabel.text != text)
            {
                promptLabel.text = text;
                RectTransform rt = promptObj.GetComponent<RectTransform>();
                if (rt != null)
                {
                    float w = Mathf.Max(220f, promptLabel.preferredWidth + 44f);
                    rt.sizeDelta = new Vector2(w, rt.sizeDelta.y);
                }
            }
        }

        private void UpdateRimGlow(float targetIntensity)
        {
            hoverGlow = Mathf.MoveTowards(hoverGlow, targetIntensity, Time.deltaTime * 5.5f);
            float pulse = 0.88f + Mathf.Sin(Time.time * 2.4f) * 0.14f;
            float val = hoverGlow * pulse;
            for (int i = 0; i < rimMats.Count; i++)
            {
                if (rimMats[i] != null) rimMats[i].SetFloat(GlowIntensityId, val);
            }
        }

        private void AttachRimGlowShells()
        {
            Shader rimShader = Shader.Find("Custom/URP_ArmillaryRimGlow");
            if (rimShader == null) return;

            MeshFilter[] mfs = GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < mfs.Length; i++)
            {
                MeshFilter mf = mfs[i];
                if (mf == null || mf.sharedMesh == null || mf.name == "Book_OutlineGlow_Shell") continue;

                GameObject shell = new GameObject("Book_OutlineGlow_Shell");
                shell.transform.SetParent(mf.transform, false);
                shell.transform.localPosition = Vector3.zero;
                shell.transform.localRotation = Quaternion.identity;
                shell.transform.localScale = Vector3.one;

                MeshFilter smf = shell.AddComponent<MeshFilter>();
                smf.sharedMesh = mf.sharedMesh;
                MeshRenderer smr = shell.AddComponent<MeshRenderer>();
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                smr.receiveShadows = false;

                Material rimMat = new Material(rimShader);
                rimMat.SetColor(GlowColorId, glowColor);
                rimMat.SetFloat(GlowIntensityId, 0f);
                rimMat.SetFloat("_RimPower", 2.4f);
                rimMat.SetFloat("_ShellInflate", 0.010f);

                int subCount = Mathf.Max(1, mf.sharedMesh.subMeshCount);
                Material[] mats = new Material[subCount];
                for (int s = 0; s < subCount; s++) mats[s] = rimMat;
                smr.sharedMaterials = mats;
                rimMats.Add(rimMat);
            }
        }

        private void BuildUI()
        {
            GameObject cObj = new GameObject("AncientBook_Reader_UI");
            bookCanvas = cObj.AddComponent<Canvas>();
            bookCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            bookCanvas.sortingOrder = 950;

            CanvasScaler scaler = cObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            cObj.AddComponent<GraphicRaycaster>();

            // Minimal prompt pill
            promptObj = CreatePanelBox("Book_Prompt", cObj.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(220f, 44f),
                new Color(0.05f, 0.06f, 0.10f, 0.88f), GoldBorder);
            promptLabel = CreateText("Label", promptObj.transform, "[E]  翻閱", 20, FontStyle.Bold, GoldTitle, TextAnchor.MiddleCenter);
            promptLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            StretchFull(promptLabel.rectTransform);
            promptObj.SetActive(false);

            // Reader overlay
            readerPanel = new GameObject("Book_Reader_Panel", typeof(RectTransform));
            readerPanel.transform.SetParent(cObj.transform, false);
            Image dim = readerPanel.AddComponent<Image>();
            dim.color = new Color(0.01f, 0.02f, 0.04f, 0.62f);
            StretchFull(readerPanel.GetComponent<RectTransform>());

            GameObject card = CreatePanelBox("Book_Card", readerPanel.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(920f, 420f),
                CardBg, GoldBorder);
            cardRT = card.GetComponent<RectTransform>();

            VerticalLayoutGroup vlg = card.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(52, 52, 36, 32);
            vlg.spacing = 14f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = card.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            tagTxt = CreateLayoutText("Tag", card.transform, "", 17, FontStyle.Bold, CyanTag, TextAnchor.MiddleLeft);
            titleTxt = CreateLayoutText("Title", card.transform, "", 32, FontStyle.Bold, GoldTitle, TextAnchor.MiddleLeft);

            GameObject div = new GameObject("Div", typeof(RectTransform));
            div.transform.SetParent(card.transform, false);
            Image dImg = div.AddComponent<Image>();
            dImg.color = new Color(0.92f, 0.78f, 0.42f, 0.35f);
            LayoutElement dLe = div.AddComponent<LayoutElement>();
            dLe.preferredHeight = 2f;

            bodyTxt = CreateLayoutText("Body", card.transform, "", 23, FontStyle.Normal, BodyColor, TextAnchor.UpperLeft);
            bodyTxt.lineSpacing = 1.45f;

            GameObject footer = new GameObject("Footer", typeof(RectTransform));
            footer.transform.SetParent(card.transform, false);
            HorizontalLayoutGroup hlg = footer.AddComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleRight;
            hlg.spacing = 24f;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            LayoutElement fLe = footer.AddComponent<LayoutElement>();
            fLe.preferredHeight = 52f;

            GameObject pgObj = new GameObject("PageNum", typeof(RectTransform));
            pgObj.transform.SetParent(footer.transform, false);
            pageCountTxt = pgObj.AddComponent<Text>();
            pageCountTxt.font = uiFont;
            pageCountTxt.fontSize = 18;
            pageCountTxt.color = new Color(0.75f, 0.80f, 0.90f, 0.85f);
            pageCountTxt.alignment = TextAnchor.MiddleRight;
            pageCountTxt.rectTransform.sizeDelta = new Vector2(90f, 44f);

            GameObject btnObj = new GameObject("NextBtn", typeof(RectTransform));
            btnObj.transform.SetParent(footer.transform, false);
            Image bImg = btnObj.AddComponent<Image>();
            bImg.color = GoldBtnNormal;
            Button btn = btnObj.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = GoldBtnNormal;
            cb.highlightedColor = GoldBtnHover;
            cb.pressedColor = GoldBtnNormal;
            btn.colors = cb;
            btn.onClick.AddListener(AdvanceOrClose);
            btnObj.GetComponent<RectTransform>().sizeDelta = new Vector2(180f, 46f);

            nextBtnTxt = CreateText("BtnTxt", btnObj.transform, "下 一 頁", 20, FontStyle.Bold, GoldBtnText, TextAnchor.MiddleCenter);
            StretchFull(nextBtnTxt.rectTransform);

            readerPanel.SetActive(false);
        }

        private GameObject CreatePanelBox(string nm, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Color bg, Color border)
        {
            GameObject go = new GameObject(nm, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = bg;
            Outline ol = go.AddComponent<Outline>();
            ol.effectColor = border;
            ol.effectDistance = new Vector2(2f, -2f);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return go;
        }

        private Text CreateText(string nm, Transform parent, string text, int size, FontStyle style, Color col, TextAnchor align)
        {
            GameObject go = new GameObject(nm, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Text t = go.AddComponent<Text>();
            t.font = uiFont;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = col;
            t.alignment = align;
            return t;
        }

        private Text CreateLayoutText(string nm, Transform parent, string text, int size, FontStyle style, Color col, TextAnchor align)
        {
            Text t = CreateText(nm, parent, text, size, style, col, align);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            ContentSizeFitter f = t.gameObject.AddComponent<ContentSizeFitter>();
            f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return t;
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

        private static Font LoadChineseFont()
        {
            try
            {
                Font f = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft JhengHei", "Microsoft YaHei", "PingFang TC", "Noto Sans TC", "Arial" }, 22);
                if (f != null) return f;
            }
            catch { }
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private static bool WasEKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) return true;
#endif
            return Input.GetKeyDown(KeyCode.E);
        }

        private static bool WasFKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame) return true;
#endif
            return Input.GetKeyDown(KeyCode.F);
        }

        private static bool WasAdvancePressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && (Keyboard.current.eKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame))
                return true;
#endif
            return Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return);
        }

        private static bool WasEscapePressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) return true;
#endif
            return Input.GetKeyDown(KeyCode.Escape);
        }
    }
}
