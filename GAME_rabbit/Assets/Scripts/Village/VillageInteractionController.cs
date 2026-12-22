using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using MiniProject.Player;
using MiniProject.UI;

namespace MiniProject.Village
{
    /// <summary>
    /// Unified interactive prop & boat controller for RabbitKingdom_Night:
    /// - Stone: [E] Pick up -> [E] Put down gently OR [Q] Throw forward (splashes in water!)
    /// - Boat:  [E] Board near shoreline -> Arrow Keys / WASD steer boat -> [E] Disembark near land
    /// - Clean Level 2 obsidian & antique-gold HUD prompt card; coordinates cleanly with VillageDialogueManager.
    /// </summary>
    public class VillageInteractionController : MonoBehaviour
    {
        public static VillageInteractionController Instance { get; private set; }

        [Header("Stone Pickup & Throw Settings")]
        [SerializeField] private float stonePickupRange = 2.25f;
        [SerializeField] private float stoneGazeCenterRadius = 0.14f;
        [SerializeField] private float throwForwardSpeed = 13.5f;
        [SerializeField] private float throwUpwardBoost = 4.2f;
        [SerializeField] private float holdForwardDistance = 0.85f;
        [SerializeField] private float holdHeightOffset = 0.48f;

        private PlayerController playerController;
        private PlayerRabbitVisualController rabbitVisual;
        private Camera mainCam;

        private VillageBoatController activeBoat;
        private InteractiveStone heldStone;
        private InteractiveStone focusedStone;
        private VillageBoatController focusedBoat;

        private float noticeUntilTime = -10f;
        private string noticeText = "";

        // Minimal Level 2 obsidian & gold HUD prompt
        private Canvas hudCanvas;
        private GameObject promptPill;
        private Text promptLabel;

        /// <summary>
        /// True when the player is riding a boat, holding a stone, or focused on a boat/stone
        /// so VillageDialogueManager yields [E] cleanly without duplicate prompts.
        /// </summary>
        public static bool IsHandlingInteraction =>
            Instance != null && (Instance.activeBoat != null || Instance.heldStone != null || Instance.focusedBoat != null || Instance.focusedStone != null);

        public static bool IsRidingBoat => Instance != null && Instance.activeBoat != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (SceneManager.GetActiveScene().name != "RabbitKingdom_Night") return;
            if (FindAnyObjectByType<VillageInteractionController>() != null) return;

            GameObject go = new GameObject("Village_Interaction_Controller");
            go.AddComponent<VillageInteractionController>();
        }

        private void Awake()
        {
            Instance = this;
            BuildPromptHud();
        }

        private void Start()
        {
            ResolveReferences();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (hudCanvas != null) Destroy(hudCanvas.gameObject);
        }

        private void ResolveReferences()
        {
            if (playerController == null) playerController = FindAnyObjectByType<PlayerController>();
            if (rabbitVisual == null && playerController != null) rabbitVisual = playerController.GetComponent<PlayerRabbitVisualController>();
            if (mainCam == null) mainCam = Camera.main;
        }

        private void Update()
        {
            if (playerController == null || mainCam == null)
                ResolveReferences();

            if (Time.timeScale <= 0f || UnifiedLevelUiManager.IsOverlayOpen || VillageDialogueManager.IsDialogueOpen || AncientBookInteractable.IsBookOpen || AncientBookInteractable.IsBookFocused || playerController == null || playerController.InputLocked)
            {
                ClearFocusedHighlight();
                SetPromptVisible(false, "");
                return;
            }

            // 1. Currently riding a boat
            if (activeBoat != null)
            {
                ClearFocusedHighlight();
                focusedBoat = null;

                if (WasEKeyPressed())
                {
                    if (activeBoat.TryDisembark(out string reason))
                    {
                        activeBoat = null;
                        noticeUntilTime = -10f;
                    }
                    else if (!string.IsNullOrEmpty(reason))
                    {
                        ShowTemporaryNotice(reason, 1.8f);
                    }
                }

                if (activeBoat != null)
                {
                    SetPromptVisible(true, "[E]  下船");
                }
                else
                {
                    SetPromptVisible(false, "");
                }
                return;
            }

            // 2. Currently holding a stone
            if (heldStone != null)
            {
                ClearFocusedHighlight();
                focusedBoat = null;
                UpdateHeldStonePose();

                if (WasQKeyPressed())
                {
                    ThrowHeldStone();
                }
                else if (WasEKeyPressed())
                {
                    PutDownHeldStone();
                }

                if (heldStone != null)
                {
                    SetPromptVisible(true, "[E]  放下　[Q]  丟出");
                }
                else
                {
                    SetPromptVisible(false, "");
                }
                return;
            }

            // 3. On foot with empty hands: detect nearby Boat or Stone (don't pick up stones while carrying the Ancient Book!)
            focusedBoat = FindNearestBoardableBoat();
            InteractiveStone bestStone = AncientBookInteractable.IsCarryingBook ? null : FindBestPickableStone();

            // If standing right next to a stone AND a boat, pick whichever the player is closer to / looking at
            if (focusedBoat != null && bestStone != null)
            {
                float dBoat = Vector3.Distance(playerController.transform.position, focusedBoat.transform.position);
                float dStone = Vector3.Distance(playerController.transform.position, bestStone.transform.position);
                if (dStone < 2.2f && dBoat > 3.2f)
                    focusedBoat = null;
                else
                    bestStone = null;
            }

            UpdateFocusedStoneHighlight(bestStone);

            if (focusedBoat != null)
            {
                SetPromptVisible(true, "[E]  上船");
                if (WasEKeyPressed())
                {
                    activeBoat = focusedBoat;
                    focusedBoat = null;
                    activeBoat.Board(playerController);
                }
                return;
            }

            if (focusedStone != null)
            {
                SetPromptVisible(true, "[E]  拿起");
                if (WasEKeyPressed())
                {
                    heldStone = focusedStone;
                    ClearFocusedHighlight();
                    heldStone.PickUp();
                    UpdateHeldStonePose(immediate: true);
                }
                return;
            }

            if (Time.unscaledTime < noticeUntilTime)
            {
                SetPromptVisible(true, noticeText);
            }
            else
            {
                SetPromptVisible(false, "");
            }
        }

        private void UpdateHeldStonePose(bool immediate = false)
        {
            if (heldStone == null || playerController == null) return;

            bool isThirdPerson = rabbitVisual != null && rabbitVisual.IsThirdPerson;
            Vector3 targetPos;
            Quaternion targetRot;

            if (!isThirdPerson && mainCam != null)
            {
                // First-person: carry clearly in lower-right foreground so player sees the stone without blocking center view
                targetPos = mainCam.transform.position
                          + mainCam.transform.forward * 0.68f
                          + mainCam.transform.right * 0.24f
                          - mainCam.transform.up * 0.18f;
                targetRot = mainCam.transform.rotation;
            }
            else
            {
                // Third-person: carry cleanly right in front of the rabbit's paws!
                Transform pt = playerController.transform;
                targetPos = pt.position + pt.forward * holdForwardDistance + Vector3.up * holdHeightOffset;
                targetRot = pt.rotation;
            }

            if (immediate)
            {
                heldStone.transform.position = targetPos;
                heldStone.transform.rotation = targetRot;
            }
            else
            {
                float k = 1f - Mathf.Exp(-Time.deltaTime * 18f);
                heldStone.transform.position = Vector3.Lerp(heldStone.transform.position, targetPos, k);
                heldStone.transform.rotation = Quaternion.Slerp(heldStone.transform.rotation, targetRot, k);
            }
        }

        private void PutDownHeldStone()
        {
            if (heldStone == null || playerController == null) return;

            Transform pt = playerController.transform;
            Vector3 fwd = new Vector3(pt.forward.x, 0f, pt.forward.z).normalized;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;

            Vector3 dropXZ = pt.position + fwd * 0.95f;
            Vector3 dropPos = dropXZ + Vector3.up * 0.35f;

            int mask = ~(1 << 2);
            if (Physics.Raycast(dropXZ + Vector3.up * 1.4f, Vector3.down, out RaycastHit hit, 3.5f, mask, QueryTriggerInteraction.Ignore))
            {
                if (!hit.collider.transform.IsChildOf(pt))
                {
                    dropPos = hit.point + Vector3.up * 0.18f;
                }
            }

            InteractiveStone s = heldStone;
            heldStone = null;
            s.PutDown(dropPos, Quaternion.Euler(0f, pt.eulerAngles.y, 0f));
        }

        private void ThrowHeldStone()
        {
            if (heldStone == null || playerController == null) return;

            Vector3 aimDir;
            Vector3 launchOrigin;
            bool isThirdPerson = rabbitVisual != null && rabbitVisual.IsThirdPerson;

            if (mainCam != null)
            {
                aimDir = mainCam.transform.forward;
                if (aimDir.y < -0.35f) aimDir.y = -0.35f;
                aimDir.Normalize();
            }
            else
            {
                aimDir = playerController.transform.forward;
            }

            if (!isThirdPerson && mainCam != null)
            {
                launchOrigin = mainCam.transform.position + mainCam.transform.forward * 0.72f - mainCam.transform.up * 0.08f;
            }
            else
            {
                launchOrigin = playerController.transform.position + Vector3.up * 0.72f + playerController.transform.forward * 0.72f;
            }

            Vector3 launchVel = aimDir * throwForwardSpeed + Vector3.up * throwUpwardBoost;
            Vector3 spin = new Vector3(Random.Range(-7f, 7f), Random.Range(-7f, 7f), Random.Range(-7f, 7f));

            InteractiveStone s = heldStone;
            heldStone = null;
            s.Throw(launchOrigin, launchVel, spin);
        }

        private VillageBoatController FindNearestBoardableBoat()
        {
            if (playerController == null) return null;
            Vector3 pPos = playerController.transform.position;

            VillageBoatController best = null;
            float bestDistSq = float.MaxValue;

            var boats = VillageBoatController.AllBoats;
            for (int i = 0; i < boats.Count; i++)
            {
                VillageBoatController b = boats[i];
                if (b == null || !b.gameObject.activeInHierarchy) continue;
                if (!b.CanPlayerBoard(pPos)) continue;

                float dSq = (b.transform.position - pPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = b;
                }
            }
            return best;
        }

        private InteractiveStone FindBestPickableStone()
        {
            if (playerController == null) return null;
            Vector3 pPos = playerController.transform.position;
            float maxDistSq = stonePickupRange * stonePickupRange;

            InteractiveStone best = null;
            float bestScore = float.MaxValue;

            var stones = InteractiveStone.AllStones;
            for (int i = 0; i < stones.Count; i++)
            {
                InteractiveStone s = stones[i];
                if (s == null || !s.gameObject.activeInHierarchy || s.IsHeld) continue;

                Vector3 d = s.transform.position - pPos;
                float dSq = d.sqrMagnitude;
                if (dSq > maxDistSq) continue;

                // Strictly require the stone to be locked near the center of the player's gaze!
                float centerErr = 0f;
                if (mainCam != null)
                {
                    Vector3 vp = mainCam.WorldToViewportPoint(s.transform.position);
                    if (vp.z <= 0.1f) continue;
                    centerErr = Vector2.Distance(new Vector2(vp.x, vp.y), new Vector2(0.5f, 0.5f));
                    if (centerErr > stoneGazeCenterRadius) continue;
                }

                float dist = Mathf.Sqrt(dSq);
                float score = centerErr * 3.0f + dist * 0.40f;

                if (score < bestScore)
                {
                    bestScore = score;
                    best = s;
                }
            }

            return best;
        }

        private void UpdateFocusedStoneHighlight(InteractiveStone next)
        {
            if (focusedStone == next) return;
            if (focusedStone != null) focusedStone.SetHighlighted(false);
            focusedStone = next;
            if (focusedStone != null) focusedStone.SetHighlighted(true);
        }

        private void ClearFocusedHighlight()
        {
            if (focusedStone != null)
            {
                focusedStone.SetHighlighted(false);
                focusedStone = null;
            }
        }

        private void ShowTemporaryNotice(string text, float duration)
        {
            noticeText = text;
            noticeUntilTime = Time.unscaledTime + duration;
        }

        private void SetPromptVisible(bool visible, string text)
        {
            if (promptPill == null) return;
            if (promptPill.activeSelf != visible) promptPill.SetActive(visible);
            if (visible && promptLabel != null && promptLabel.text != text)
                promptLabel.text = text;
        }

        private void BuildPromptHud()
        {
            GameObject cObj = new GameObject("Canvas_VillageInteractionHUD");
            hudCanvas = cObj.AddComponent<Canvas>();
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hudCanvas.sortingOrder = 54;

            CanvasScaler scaler = cObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            promptPill = new GameObject("Village_Action_Prompt", typeof(RectTransform));
            promptPill.transform.SetParent(cObj.transform, false);
            Image bg = promptPill.AddComponent<Image>();
            bg.color = new Color(0.06f, 0.07f, 0.11f, 0.88f);
            Outline ol = promptPill.AddComponent<Outline>();
            ol.effectColor = new Color(0.92f, 0.78f, 0.42f, 0.78f);
            ol.effectDistance = new Vector2(1.8f, -1.8f);

            RectTransform rt = promptPill.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 96f);
            rt.sizeDelta = new Vector2(260f, 44f);

            GameObject txtObj = new GameObject("Label", typeof(RectTransform));
            txtObj.transform.SetParent(promptPill.transform, false);
            promptLabel = txtObj.AddComponent<Text>();
            promptLabel.font = LoadChineseFont();
            promptLabel.fontSize = 22;
            promptLabel.fontStyle = FontStyle.Bold;
            promptLabel.alignment = TextAnchor.MiddleCenter;
            promptLabel.color = new Color(1.0f, 0.92f, 0.66f, 1f);
            RectTransform trt = promptLabel.rectTransform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(14f, 4f);
            trt.offsetMax = new Vector2(-14f, -4f);

            promptPill.SetActive(false);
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
            if (Keyboard.current != null)
                return Keyboard.current.eKey.wasPressedThisFrame;
#endif
            return Input.GetKeyDown(KeyCode.E);
        }

        private static bool WasQKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
                return Keyboard.current.qKey.wasPressedThisFrame;
#endif
            return Input.GetKeyDown(KeyCode.Q);
        }
    }
}
