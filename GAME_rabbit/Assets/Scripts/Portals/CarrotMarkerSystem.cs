using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using MiniProject.GameFlow;
using MiniProject.Player;
using MiniProject.UI;

namespace MiniProject.Portals
{
    /// <summary>
    /// Active Carrot Breadcrumb & Level 2-2 Closed-Loop Puzzle System:
    /// - Level 2-1 (BrokenPortalScene): 15 carrots to mark explored foggy platforms (shown on Minimap).
    /// - Level 2-2 (InfiniteStairsScene): 10 carrots (calibrated at 0.98m spacing to wrap ONLY the ~10.6-11.6m inner stair ring),
    ///   seamlessly synced across PenroseStairTeleporter warps & mirrored across upper/lower stair flights.
    ///   Closing the inner ring triggers golden Fresnel outline glow on all loop carrots, inspiration.wav, and gaze/click interaction!
    /// - Controls:
    ///     [Q] (tap or hold): Place a carrot on the ground beneath the player (enforces minPlaceSpacing so holding Q places evenly;
    ///                        when quota is 0, relocates the oldest placed carrot to the new spot).
    ///     [E]: Recall / pick up the closest nearby carrot within the camera's forward field of view.
    /// - HUD: Clean bottom-left icon + remaining count ONLY (zero text).
    /// </summary>
    public class CarrotMarkerSystem : MonoBehaviour
    {
        public class PlacedCarrot
        {
            public Vector3 worldPosition;
            public Quaternion worldRotation;
            public Vector3 forwardDir;
            public bool isOnPenroseStairs;

            // Optional dynamic platform anchor (for moving platforms in Level 2-1)
            public Transform surfaceParent;
            public Vector3 localSurfacePos;
            public Quaternion localSurfaceRot;

            public readonly List<GameObject> layerObjs = new List<GameObject>();
            public readonly List<int> layerOffsets = new List<int>();
            public readonly List<Material> outlineGlowMaterials = new List<Material>();
            public bool isInClosedLoop;

            // Loop-revisit tracking (Level 2-2): once the player walks a full loop around the stairs after placing this carrot,
            // gazing at it highlights THIS single carrot with outline glow and clicking triggers self-talk ("為什麼你在這裡")!
            public float placedAtCumulativeTravel;
            public int placedAtTeleportCount;
            public float placedAtSignedOrbitAngle;
            public bool hasBeenLoopedAround;
            public float individualHoverGlow;
        }

        [Header("Carrot Prefab & Visuals")]
        [SerializeField] private GameObject carrotPrefab;
        [SerializeField] private float carrotScale = 1.0f;
        [SerializeField] private float surfaceHeightOffset = 0.01f;

        [Header("Quota & Spacing")]
        [SerializeField] private int maxCarrots = 15;
        [SerializeField] private float minPlaceSpacing = 0.85f;
        [SerializeField] private float pickupMaxDistance = 3.5f;

        [Header("Level 2-2 Penrose Loop Settings")]
        [SerializeField] private bool enablePenroseLoopMode = false;
        [SerializeField] private float loopVerticalHeight = 5.164f;
        [SerializeField] private int mirrorLayersBelow = 1;
        [SerializeField] private int mirrorLayersAbove = 1;
        [SerializeField] private float maxLinkDistance = 1.72f;
        [SerializeField] private int minLoopCarrots = 8;
        [SerializeField] private float minLoopLength = 8.5f;
        [SerializeField] private float maxLoopLength = 12.6f;
        [SerializeField] private float minLoopElevationChange = 2.6f;
        [SerializeField] private float requiredTurnDegrees = 255f;
        [SerializeField] private string stairRootNameKeyword = "Penrose";

        [Header("Level 2-2 Revisited Carrot Self-Talk")]
        [SerializeField] private float revisitedInteractRange = 6.5f;
        [SerializeField] private float revisitedLoopTravelThreshold = 7.5f;
        [SerializeField] private float revisitedLoopOrbitDegThreshold = 240f;
        [SerializeField] private float revisitedGazeTriggerDelay = 0.55f;
        [SerializeField] private float revisitDialoguePauseSeconds = 3.0f;

        [Header("Outline Glow (Closed Loop)")]
        [SerializeField] private Color outlineGlowColor = new Color(1.0f, 0.86f, 0.28f, 1f);
        [SerializeField] private float outlineGlowIntensity = 2.2f;
        [SerializeField] private float outlinePulseSpeed = 2.6f;

        [Header("SFX (Optional)")]
        [SerializeField] private AudioClip placeSfxClip;
        [SerializeField] private AudioClip pickupSfxClip;

        private readonly List<PlacedCarrot> placedCarrots = new List<PlacedCarrot>();
        private readonly List<Transform> activePrimaryTransforms = new List<Transform>();
        private readonly List<GameObject> closedLoopVisualObjects = new List<GameObject>();

        private PlayerController playerController;
        private Camera mainCam;
        private PenroseFootprintPuzzle footprintPuzzle;
        private GameFlowManager cachedFlow;
        private Transform carrotContainer;
        private AudioSource sfxSource;

        private bool isLoopClosed = false;
        private float glowFadeProgress = 0f;

        // Player loop-progress tracking for Level 2-2 carrot revisit detection
        private float cumulativePlayerTravel = 0f;
        private int penroseTeleportCount = 0;
        private float cumulativeSignedOrbitDeg = 0f;
        private bool hasLastPlayerTrackPos = false;
        private Vector3 lastPlayerTrackPos;
        private float lastOrbitAngleDeg;
        private bool hasLastOrbitAngle;
        private Vector3 stairCenterXZ = new Vector3(-13.385f, 0f, -37.62f);

        private PlacedCarrot hoveredRevisitedCarrot;
        private float revisitedGazeHoldTimer = 0f;
        private bool isRevisitDialogueSequenceRunning = false;
        private bool lockedMovementForRevisitPause = false;
        private CanvasGroup monologueGroup;
        private Text monologueLabel;
        private Coroutine monologueRoutine;
        private Coroutine revisitTruthRoutine;
        private Shader cachedRimShader;

        // Icon + Number ONLY HUD (zero text!)
        private Canvas hudCanvas;
        private CanvasGroup hudGroup;
        private Text countLabel;
        private Image carrotIconImg;
        private Sprite generatedCarrotIconSprite;
        private Sprite generatedPillSprite;

        private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        private static readonly int GlowIntensityId = Shader.PropertyToID("_GlowIntensity");

        public static CarrotMarkerSystem ActiveInstance { get; private set; }
        public static int MarkersVersion { get; private set; }

        public int MaxCarrots => maxCarrots;
        public int RemainingCarrots => Mathf.Max(0, maxCarrots - placedCarrots.Count);
        public bool IsLoopClosed => isLoopClosed;
        public IReadOnlyList<Transform> ActivePrimaryTransforms => activePrimaryTransforms;
        public IReadOnlyList<GameObject> ClosedLoopVisualObjects => closedLoopVisualObjects;

        private static bool s_sceneHookRegistered = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ActiveInstance = null;
            MarkersVersion = 0;
            s_sceneHookRegistered = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrapOnLevel2Scenes()
        {
            if (!s_sceneHookRegistered)
            {
                s_sceneHookRegistered = true;
                SceneManager.sceneLoaded += HandleSceneLoaded;
            }
            TryEnsureOnActiveScene();
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TryEnsureOnActiveScene();
        }

        private static void TryEnsureOnActiveScene()
        {
            string sname = SceneManager.GetActiveScene().name;
            if (sname != "BrokenPortalScene" && sname != "InfiniteStairsScene")
                return;

            CarrotMarkerSystem existing = FindAnyObjectByType<CarrotMarkerSystem>();
            if (existing != null)
            {
                existing.ResetAllCarrots();
                return;
            }

            if (FindAnyObjectByType<PlayerController>() == null)
                return;

            GameObject go = new GameObject("Carrot_Marker_System");
            CarrotMarkerSystem sys = go.AddComponent<CarrotMarkerSystem>();
            sys.ConfigureForScene(sname);
        }

        public void ConfigureForScene(string sceneName)
        {
            if (sceneName == "InfiniteStairsScene")
            {
                enablePenroseLoopMode = true;
                maxCarrots = 10; // Calibrated at 0.98m spacing to wrap ONLY the ~10.6-11.6m inner staircase ring
                minPlaceSpacing = 0.98f;
                maxLinkDistance = 1.72f;
            }
            else
            {
                enablePenroseLoopMode = false;
                maxCarrots = 15; // Level 2-1 provides 15 breadcrumb carrots
                minPlaceSpacing = 0.85f;
            }
        }

        public void ConfigureAssets(GameObject prefab, AudioClip placeClip, AudioClip pickupClip, int quota, bool penroseMode)
        {
            carrotPrefab = prefab;
            placeSfxClip = placeClip;
            pickupSfxClip = pickupClip;
            maxCarrots = Mathf.Max(1, quota);
            enablePenroseLoopMode = penroseMode;
        }

        private void OnEnable()
        {
            ActiveInstance = this;
            PenroseStairTeleporter.OnAnyPlayerTeleported += HandlePlayerTeleported;
        }

        private void OnDisable()
        {
            PenroseStairTeleporter.OnAnyPlayerTeleported -= HandlePlayerTeleported;
            ReleaseRevisitMovementLock();
            if (ActiveInstance == this) ActiveInstance = null;
        }

        private void Awake()
        {
            ActiveInstance = this;
            string sname = SceneManager.GetActiveScene().name;
            if (sname == "InfiniteStairsScene")
            {
                enablePenroseLoopMode = true;
                if (maxCarrots <= 0 || maxCarrots == 15) maxCarrots = 10;
            }

            GameObject cont = new GameObject("Placed_Carrots_Container");
            carrotContainer = cont.transform;

            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.loop = false;
            sfxSource.spatialBlend = 0f;
            sfxSource.bypassReverbZones = true;

            BuildMinimalCounterHud();
            RefreshCounterUi();
        }

        private void Start()
        {
            cachedRimShader = Shader.Find("Custom/URP_ArmillaryRimGlow");
            ResolveReferences();
            ResetAllCarrots();
        }

        private void OnDestroy()
        {
            if (carrotContainer != null) Destroy(carrotContainer.gameObject);
            if (hudCanvas != null) Destroy(hudCanvas.gameObject);
            if (ActiveInstance == this) ActiveInstance = null;
            MarkersVersion++;
        }

        private void ResolveReferences()
        {
            if (playerController == null) playerController = FindAnyObjectByType<PlayerController>();
            if (mainCam == null) mainCam = Camera.main;
            if (footprintPuzzle == null) footprintPuzzle = FindAnyObjectByType<PenroseFootprintPuzzle>();
            if (cachedFlow == null) cachedFlow = FindAnyObjectByType<GameFlowManager>();

            if (footprintPuzzle != null && enablePenroseLoopMode)
            {
                loopVerticalHeight = footprintPuzzle.LoopVerticalHeight;
                footprintPuzzle.BindCarrotSystem(this);
            }
        }

        private void Update()
        {
            if (playerController == null || mainCam == null)
                ResolveReferences();

            bool hudVisible = ShouldShowHud();
            if (hudGroup != null)
            {
                hudGroup.alpha = Mathf.MoveTowards(hudGroup.alpha, hudVisible ? 1f : 0f, Time.unscaledDeltaTime * 10f);
            }

            // Keep Level 2-1 carrots smoothly attached to moving platforms
            SyncPlatformAnchoredCarrots();

            // Track player's loop progress around Penrose stairs (to mark previously placed carrots as revisited after 1 loop!)
            if (enablePenroseLoopMode)
                UpdatePlayerLoopProgressAndRevisitFlags();

            // Animate Fresnel outline glow on closed loop carrots OR individually gazed revisited carrot
            UpdateCarrotOutlineGlows();

            if (!hudVisible || playerController == null || playerController.InputLocked || Cursor.lockState != CursorLockMode.Locked)
            {
                hoveredRevisitedCarrot = null;
                revisitedGazeHoldTimer = 0f;
                return;
            }

            // Level 2-2: No closed-loop ring required! Once a previously placed carrot reappears ahead after looping around,
            // gazing at it briefly (or clicking Left Click) shows "為什麼你在這裡？", pauses briefly, then opens the Old King dialogue!
            bool alreadyCompletedTruth = footprintPuzzle != null && footprintPuzzle.HasCompletedGaze;
            if (enablePenroseLoopMode && !isLoopClosed && !isRevisitDialogueSequenceRunning && !alreadyCompletedTruth)
            {
                PlacedCarrot gazed = FindGazedRevisitedCarrot();
                hoveredRevisitedCarrot = gazed;

                if (gazed != null)
                {
                    revisitedGazeHoldTimer += Time.deltaTime;
                    if (WasLeftClickPressed() || revisitedGazeHoldTimer >= revisitedGazeTriggerDelay)
                    {
                        BeginRevisitedCarrotTruthSequence(gazed);
                    }
                }
                else
                {
                    revisitedGazeHoldTimer = Mathf.MoveTowards(revisitedGazeHoldTimer, 0f, Time.deltaTime * 2.5f);
                }
            }
            else
            {
                hoveredRevisitedCarrot = null;
                revisitedGazeHoldTimer = 0f;
            }

            // [Q] Place carrot (tap or hold -> respects minPlaceSpacing so holding Q leaves evenly spaced carrots!)
            if (IsPlaceCarrotHeld() && !isLoopClosed && !isRevisitDialogueSequenceRunning)
            {
                TryPlaceCarrotAtPlayer();
            }

            // [E] Recall nearby carrot inside camera view (yield [E] to RuneStoneInteractable when reading a rune stone!)
            if (WasRecallCarrotPressed() &&
                !isLoopClosed &&
                !isRevisitDialogueSequenceRunning &&
                !RuneStoneInteractable.IsAnyStoneFocused &&
                RuneStoneInteractable.LastInteractFrame != Time.frameCount)
            {
                TryRecallCarrotInView();
            }
        }

        private bool ShouldShowHud()
        {
            if (Time.timeScale <= 0f) return false;
            if (UnifiedLevelUiManager.IsOverlayOpen) return false;
            if (playerController == null) return false;

            if (cachedFlow == null)
                cachedFlow = FindAnyObjectByType<GameFlowManager>();

            if (cachedFlow != null)
            {
                var st = cachedFlow.CurrentState;
                if (st != GameFlowManager.GameState.PlayingLevel1 && st != GameFlowManager.GameState.PlayingLevel2)
                    return false;
            }
            return true;
        }

        private void TryPlaceCarrotAtPlayer()
        {
            if (playerController == null) ResolveReferences();
            if (playerController == null) return;

            Vector3 pPos = playerController.transform.position;
            Vector3 rayOrigin = pPos + Vector3.up * 0.65f;
            int mask = ~(1 << 2); // Ignore "Ignore Raycast" layer
            RaycastHit[] hits = Physics.RaycastAll(rayOrigin, Vector3.down, 2.8f, mask, QueryTriggerInteraction.Ignore);
            bool foundHit = false;
            RaycastHit hit = default;
            float bestDist = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider == null) continue;
                if (hits[i].collider.transform.IsChildOf(playerController.transform)) continue;
                if (hits[i].distance < bestDist)
                {
                    bestDist = hits[i].distance;
                    hit = hits[i];
                    foundHit = true;
                }
            }
            if (!foundHit) return;

            bool onStairs = IsPenroseStairCollider(hit.collider);
            Vector3 targetPos = hit.point + hit.normal * surfaceHeightOffset;

            // Spacing guard: do NOT place if another carrot is already within minPlaceSpacing!
            if (IsTooCloseToExistingCarrot(targetPos))
                return;

            Vector3 fwd = Vector3.ProjectOnPlane(playerController.transform.forward, Vector3.up);
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();

            Vector3 projectedFwd = Vector3.ProjectOnPlane(fwd, hit.normal);
            if (projectedFwd.sqrMagnitude < 0.001f) projectedFwd = fwd;
            Quaternion targetRot = Quaternion.LookRotation(projectedFwd.normalized, hit.normal);

            // Check if surface is a moving/dynamic platform (Level 2-1)
            Transform surfaceTr = !enablePenroseLoopMode ? hit.collider.transform : null;

            PlacedCarrot entry;
            if (placedCarrots.Count >= maxCarrots)
            {
                // Quota exhausted: relocate the oldest placed carrot to the new spot (FIFO)
                entry = placedCarrots[0];
                placedCarrots.RemoveAt(0);
                RelocateCarrotEntry(entry, targetPos, targetRot, fwd, onStairs, surfaceTr);
                placedCarrots.Add(entry);
            }
            else
            {
                entry = CreateCarrotEntry(targetPos, targetRot, fwd, onStairs, surfaceTr);
                placedCarrots.Add(entry);
            }

            RebuildPrimaryTransformList();
            RefreshCounterUi();
            PlaySfx(placeSfxClip, 0.42f, UnityEngine.Random.Range(0.95f, 1.08f));
        }

        private bool IsTooCloseToExistingCarrot(Vector3 candidatePos)
        {
            float minDistSq = minPlaceSpacing * minPlaceSpacing;
            for (int i = 0; i < placedCarrots.Count; i++)
            {
                PlacedCarrot c = placedCarrots[i];
                if ((c.worldPosition - candidatePos).sqrMagnitude < minDistSq)
                    return true;

                // In Penrose mode, also check vertical mirror layers (upper/lower loop copies)
                if (enablePenroseLoopMode && loopVerticalHeight > 0.1f)
                {
                    for (int k = 0; k < c.layerObjs.Count; k++)
                    {
                        if (c.layerObjs[k] != null &&
                            (c.layerObjs[k].transform.position - candidatePos).sqrMagnitude < minDistSq)
                            return true;
                    }
                }
            }
            return false;
        }

        private void TryRecallCarrotInView()
        {
            if (mainCam == null || playerController == null || placedCarrots.Count == 0) return;

            Vector3 playerPos = playerController.transform.position;
            float maxDistSq = pickupMaxDistance * pickupMaxDistance;

            int bestIdx = -1;
            float bestScore = float.MaxValue;

            for (int i = 0; i < placedCarrots.Count; i++)
            {
                PlacedCarrot c = placedCarrots[i];
                for (int k = 0; k < c.layerObjs.Count; k++)
                {
                    GameObject obj = c.layerObjs[k];
                    if (obj == null || !obj.activeInHierarchy) continue;

                    Vector3 objPos = obj.transform.position;
                    float distSq = (objPos - playerPos).sqrMagnitude;
                    if (distSq > maxDistSq) continue;

                    Vector3 vp = mainCam.WorldToViewportPoint(objPos + Vector3.up * 0.12f);
                    // Must be in front of camera and inside central field of view
                    if (vp.z <= 0.1f || vp.x < 0.10f || vp.x > 0.90f || vp.y < 0.06f || vp.y > 0.94f)
                        continue;

                    float screenErr = Vector2.Distance(new Vector2(vp.x, vp.y), new Vector2(0.5f, 0.48f));
                    float score = screenErr * 2.5f + Mathf.Sqrt(distSq) * 0.35f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestIdx = i;
                    }
                }
            }

            if (bestIdx >= 0)
            {
                DestroyCarrotEntry(placedCarrots[bestIdx]);
                placedCarrots.RemoveAt(bestIdx);
                RebuildPrimaryTransformList();
                RefreshCounterUi();
                PlaySfx(pickupSfxClip, 0.50f, UnityEngine.Random.Range(1.02f, 1.12f));
            }
        }

        private PlacedCarrot CreateCarrotEntry(Vector3 pos, Quaternion rot, Vector3 fwd, bool onStairs, Transform surfaceTr)
        {
            PlacedCarrot entry = new PlacedCarrot
            {
                worldPosition = pos,
                worldRotation = rot,
                forwardDir = fwd,
                isOnPenroseStairs = onStairs,
                surfaceParent = surfaceTr,
                placedAtCumulativeTravel = cumulativePlayerTravel,
                placedAtTeleportCount = penroseTeleportCount,
                placedAtSignedOrbitAngle = cumulativeSignedOrbitDeg,
                hasBeenLoopedAround = false,
                individualHoverGlow = 0f
            };

            if (surfaceTr != null)
            {
                entry.localSurfacePos = surfaceTr.InverseTransformPoint(pos);
                entry.localSurfaceRot = Quaternion.Inverse(surfaceTr.rotation) * rot;
            }

            int minLayer = (enablePenroseLoopMode && onStairs && loopVerticalHeight > 0.1f) ? -mirrorLayersBelow : 0;
            int maxLayer = (enablePenroseLoopMode && onStairs && loopVerticalHeight > 0.1f) ? mirrorLayersAbove : 0;

            for (int layer = minLayer; layer <= maxLayer; layer++)
            {
                Vector3 layerPos = pos + Vector3.up * (layer * loopVerticalHeight);
                GameObject obj = InstantiateCarrotVisual(layerPos, rot, layer);
                entry.layerObjs.Add(obj);
                entry.layerOffsets.Add(layer);
            }

            return entry;
        }

        private void RelocateCarrotEntry(PlacedCarrot entry, Vector3 pos, Quaternion rot, Vector3 fwd, bool onStairs, Transform surfaceTr)
        {
            // Rebuild layers cleanly if stair/non-stair layer count changed
            DestroyCarrotEntry(entry);

            entry.worldPosition = pos;
            entry.worldRotation = rot;
            entry.forwardDir = fwd;
            entry.isOnPenroseStairs = onStairs;
            entry.surfaceParent = surfaceTr;
            entry.isInClosedLoop = false;
            entry.placedAtCumulativeTravel = cumulativePlayerTravel;
            entry.placedAtTeleportCount = penroseTeleportCount;
            entry.placedAtSignedOrbitAngle = cumulativeSignedOrbitDeg;
            entry.hasBeenLoopedAround = false;
            entry.individualHoverGlow = 0f;

            if (surfaceTr != null)
            {
                entry.localSurfacePos = surfaceTr.InverseTransformPoint(pos);
                entry.localSurfaceRot = Quaternion.Inverse(surfaceTr.rotation) * rot;
            }

            int minLayer = (enablePenroseLoopMode && onStairs && loopVerticalHeight > 0.1f) ? -mirrorLayersBelow : 0;
            int maxLayer = (enablePenroseLoopMode && onStairs && loopVerticalHeight > 0.1f) ? mirrorLayersAbove : 0;

            for (int layer = minLayer; layer <= maxLayer; layer++)
            {
                Vector3 layerPos = pos + Vector3.up * (layer * loopVerticalHeight);
                GameObject obj = InstantiateCarrotVisual(layerPos, rot, layer);
                entry.layerObjs.Add(obj);
                entry.layerOffsets.Add(layer);
            }
        }

        private GameObject InstantiateCarrotVisual(Vector3 pos, Quaternion rot, int layer)
        {
            GameObject go;
            if (carrotPrefab != null)
            {
                go = Instantiate(carrotPrefab, pos, rot, carrotContainer);
                go.transform.localScale = Vector3.one * carrotScale;
            }
            else
            {
                // Clean procedural fallback carrot if prefab slot was ever empty
                go = BuildFallbackCarrotVisual();
                go.transform.SetParent(carrotContainer, false);
                go.transform.position = pos;
                go.transform.rotation = rot;
                go.transform.localScale = Vector3.one * carrotScale;
            }

            go.name = layer == 0 ? "Placed_Carrot" : $"Placed_Carrot_L{(layer > 0 ? "+" : "")}{layer}";
            return go;
        }

        private static GameObject BuildFallbackCarrotVisual()
        {
            GameObject root = new GameObject("Fallback_Carrot");
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            body.transform.localRotation = Quaternion.Euler(82f, 0f, 0f);
            body.transform.localScale = new Vector3(0.11f, 0.18f, 0.11f);
            Destroy(body.GetComponent<Collider>());
            Renderer r = body.GetComponent<Renderer>();
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (r != null && s != null)
            {
                Material m = new Material(s);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.95f, 0.45f, 0.08f));
                r.sharedMaterial = m;
            }
            return root;
        }

        private void DestroyCarrotEntry(PlacedCarrot entry)
        {
            for (int i = 0; i < entry.outlineGlowMaterials.Count; i++)
            {
                if (entry.outlineGlowMaterials[i] != null)
                    Destroy(entry.outlineGlowMaterials[i]);
            }
            entry.outlineGlowMaterials.Clear();

            for (int i = 0; i < entry.layerObjs.Count; i++)
            {
                if (entry.layerObjs[i] != null)
                    Destroy(entry.layerObjs[i]);
            }
            entry.layerObjs.Clear();
            entry.layerOffsets.Clear();
        }

        private void SyncPlatformAnchoredCarrots()
        {
            if (enablePenroseLoopMode) return;
            for (int i = 0; i < placedCarrots.Count; i++)
            {
                PlacedCarrot c = placedCarrots[i];
                if (c.surfaceParent == null) continue;
                c.worldPosition = c.surfaceParent.TransformPoint(c.localSurfacePos);
                c.worldRotation = c.surfaceParent.rotation * c.localSurfaceRot;
                for (int k = 0; k < c.layerObjs.Count; k++)
                {
                    if (c.layerObjs[k] != null)
                    {
                        c.layerObjs[k].transform.position = c.worldPosition;
                        c.layerObjs[k].transform.rotation = c.worldRotation;
                    }
                }
            }
        }

        private void HandlePlayerTeleported(PlayerController player, Vector3 sourceRefPoint, Vector3 destRefPoint, float yawDeltaDegrees)
        {
            if (!enablePenroseLoopMode || player == null || player != playerController) return;

            penroseTeleportCount++;
            hasLastPlayerTrackPos = false;
            hasLastOrbitAngle = false;

            Quaternion yawRot = Quaternion.Euler(0f, yawDeltaDegrees, 0f);
            float playerY = player.transform.position.y;

            for (int i = 0; i < placedCarrots.Count; i++)
            {
                PlacedCarrot c = placedCarrots[i];
                if (!c.isOnPenroseStairs) continue;

                c.worldPosition = destRefPoint + yawRot * (c.worldPosition - sourceRefPoint);
                c.worldRotation = yawRot * c.worldRotation;
                c.forwardDir = (yawRot * c.forwardDir).normalized;

                if (loopVerticalHeight > 0.1f)
                {
                    float halfLoop = loopVerticalHeight * 0.5f;
                    while (c.worldPosition.y < playerY - halfLoop)
                        c.worldPosition.y += loopVerticalHeight;
                    while (c.worldPosition.y > playerY + halfLoop)
                        c.worldPosition.y -= loopVerticalHeight;
                }

                for (int k = 0; k < c.layerObjs.Count; k++)
                {
                    GameObject obj = c.layerObjs[k];
                    if (obj == null) continue;
                    obj.transform.position = c.worldPosition + Vector3.up * (c.layerOffsets[k] * loopVerticalHeight);
                    obj.transform.rotation = c.worldRotation;
                }
            }

            MarkersVersion++;
        }

        #region Level 2-2 Closed Inner-Ring Detection & Golden Outline Glow

        /// <summary>
        /// Checks whether placed carrots on the Penrose stairs form a complete closed inner-ring loop!
        /// Uses spatial Penrose-folded neighbor links so even if a player recalled & replaced a carrot,
        /// a valid closed inner ring (perimeter ~8..12.2m, 4 quadrants, >=250deg turn, >=2.8m elevation change)
        /// still closes reliably — while middle/outer rings (>13.5m) cannot close with 13 carrots!
        /// </summary>
        private void CheckCarrotLoopClosure()
        {
            List<PlacedCarrot> stairCarrots = new List<PlacedCarrot>();
            for (int i = 0; i < placedCarrots.Count; i++)
            {
                if (placedCarrots[i].isOnPenroseStairs)
                    stairCarrots.Add(placedCarrots[i]);
            }

            int n = stairCarrots.Count;
            if (n < minLoopCarrots) return;

            // Build adjacency list using Penrose-folded 3D link distance.
            // Never link two carrots if there is still enough room strictly between them to place another carrot
            // (which requires dist >= 2 * minPlaceSpacing)!
            float effectiveMaxLink = Mathf.Min(maxLinkDistance, minPlaceSpacing * 2f - 0.16f);
            List<int>[] adj = new List<int>[n];
            for (int i = 0; i < n; i++) adj[i] = new List<int>();

            for (int i = 0; i < n; i++)
            {
                for (int j = i + 1; j < n; j++)
                {
                    if (TryGetPenroseDelta(stairCarrots[i].worldPosition, stairCarrots[j].worldPosition, out Vector3 delta, out float dist))
                    {
                        if (dist <= effectiveMaxLink && dist >= 0.20f)
                        {
                            adj[i].Add(j);
                            adj[j].Add(i);
                        }
                    }
                }
            }

            // DFS cycle search starting from the most recently placed stair carrot (index n - 1)
            int startIdx = n - 1;
            bool[] visited = new bool[n];
            List<int> path = new List<int>(n) { startIdx };
            visited[startIdx] = true;

            if (FindValidInnerLoopDfs(startIdx, startIdx, stairCarrots, adj, visited, path, 0f))
            {
                List<PlacedCarrot> loopCarrots = new List<PlacedCarrot>(path.Count);
                for (int i = 0; i < path.Count; i++)
                    loopCarrots.Add(stairCarrots[path[i]]);

                TriggerCarrotLoopClosed(loopCarrots);
            }
        }

        private bool FindValidInnerLoopDfs(
            int startIdx,
            int currIdx,
            List<PlacedCarrot> carrots,
            List<int>[] adj,
            bool[] visited,
            List<int> path,
            float accDist)
        {
            if (accDist > maxLoopLength) return false;

            List<int> neighbors = adj[currIdx];
            for (int k = 0; k < neighbors.Count; k++)
            {
                int next = neighbors[k];
                if (!TryGetPenroseDelta(carrots[currIdx].worldPosition, carrots[next].worldPosition, out _, out float stepD))
                    continue;

                if (next == startIdx && path.Count >= minLoopCarrots)
                {
                    float totalLen = accDist + stepD;
                    if (totalLen >= minLoopLength && totalLen <= maxLoopLength && ValidateClosedCycleGeometry(carrots, path))
                    {
                        return true;
                    }
                    continue;
                }

                if (!visited[next] && path.Count < maxCarrots)
                {
                    visited[next] = true;
                    path.Add(next);
                    if (FindValidInnerLoopDfs(startIdx, next, carrots, adj, visited, path, accDist + stepD))
                        return true;
                    path.RemoveAt(path.Count - 1);
                    visited[next] = false;
                }
            }

            return false;
        }

        private bool ValidateClosedCycleGeometry(List<PlacedCarrot> carrots, List<int> cycle)
        {
            int m = cycle.Count;
            if (m < minLoopCarrots) return false;

            float signedTurn = 0f;
            float netElevation = 0f;
            int quadrantMask = 0;

            Vector3[] segDirs = new Vector3[m];
            for (int i = 0; i < m; i++)
            {
                Vector3 a = carrots[cycle[i]].worldPosition;
                Vector3 b = carrots[cycle[(i + 1) % m]].worldPosition;
                if (!TryGetPenroseDelta(a, b, out Vector3 delta, out _))
                    return false;

                netElevation += delta.y;
                Vector3 horiz = new Vector3(delta.x, 0f, delta.z);
                if (horiz.sqrMagnitude < 0.0004f) return false;
                segDirs[i] = horiz.normalized;
                quadrantMask |= GetQuadrantBit(segDirs[i]);
            }

            for (int i = 0; i < m; i++)
            {
                Vector3 d0 = segDirs[i];
                Vector3 d1 = segDirs[(i + 1) % m];
                // Reject sharp hairpin reversals (> 130 deg) inside a single loop
                if (Vector3.Dot(d0, d1) < -0.65f) return false;
                signedTurn += Vector3.SignedAngle(d0, d1, Vector3.up);
            }

            bool allFourSides = quadrantMask == 0b1111 && Mathf.Abs(signedTurn) >= requiredTurnDegrees;
            bool climbedOrDescendedLoop = Mathf.Abs(netElevation) >= minLoopElevationChange;
            return allFourSides && climbedOrDescendedLoop;
        }

        private bool TryGetPenroseDelta(Vector3 from, Vector3 to, out Vector3 bestDelta, out float bestDist)
        {
            bestDelta = to - from;
            bestDist = bestDelta.magnitude;

            if (loopVerticalHeight > 0.1f)
            {
                for (int shift = -1; shift <= 1; shift++)
                {
                    if (shift == 0) continue;
                    Vector3 d = (to + Vector3.up * (shift * loopVerticalHeight)) - from;
                    float m = d.magnitude;
                    if (m < bestDist)
                    {
                        bestDist = m;
                        bestDelta = d;
                    }
                }
            }
            return true;
        }

        private static int GetQuadrantBit(Vector3 horizDir)
        {
            float angle = Mathf.Atan2(horizDir.x, horizDir.z) * Mathf.Rad2Deg;
            if (angle < 0f) angle += 360f;
            int q = Mathf.FloorToInt(((angle + 45f) % 360f) / 90f);
            return 1 << q;
        }

        private void TriggerCarrotLoopClosed(List<PlacedCarrot> loopCarrots)
        {
            isLoopClosed = true;
            glowFadeProgress = 0f;
            closedLoopVisualObjects.Clear();

            HashSet<PlacedCarrot> inLoop = new HashSet<PlacedCarrot>(loopCarrots);

            // Remove stray carrots not belonging to the closed loop for a clean luminous ring
            for (int i = placedCarrots.Count - 1; i >= 0; i--)
            {
                if (!inLoop.Contains(placedCarrots[i]))
                {
                    DestroyCarrotEntry(placedCarrots[i]);
                    placedCarrots.RemoveAt(i);
                }
            }

            Shader rimShader = Shader.Find("Custom/URP_ArmillaryRimGlow");
            List<Vector3> sparklePositions = new List<Vector3>(placedCarrots.Count);

            for (int i = 0; i < placedCarrots.Count; i++)
            {
                PlacedCarrot c = placedCarrots[i];
                c.isInClosedLoop = true;
                sparklePositions.Add(c.worldPosition);

                for (int k = 0; k < c.layerObjs.Count; k++)
                {
                    GameObject obj = c.layerObjs[k];
                    if (obj == null) continue;
                    closedLoopVisualObjects.Add(obj);
                    EnsureOutlineGlowShells(c, rimShader);
                }
            }

            RebuildPrimaryTransformList();
            RefreshCounterUi();

            if (footprintPuzzle != null)
            {
                footprintPuzzle.NotifyCarrotLoopClosed(closedLoopVisualObjects, sparklePositions);
            }
        }

        private void EnsureOutlineGlowShells(PlacedCarrot carrot, Shader rimShader)
        {
            if (carrot == null || carrot.outlineGlowMaterials.Count > 0) return;
            if (rimShader == null) rimShader = cachedRimShader ?? Shader.Find("Custom/URP_ArmillaryRimGlow");
            if (rimShader == null) return;

            for (int k = 0; k < carrot.layerObjs.Count; k++)
            {
                GameObject carrotObj = carrot.layerObjs[k];
                if (carrotObj == null) continue;
                AttachOutlineGlowShells(carrotObj, rimShader, carrot.outlineGlowMaterials);
            }
        }

        private void AttachOutlineGlowShells(GameObject carrotObj, Shader rimShader, List<Material> outMats)
        {
            if (rimShader == null) return;
            MeshFilter[] mfs = carrotObj.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < mfs.Length; i++)
            {
                MeshFilter mf = mfs[i];
                if (mf == null || mf.sharedMesh == null || mf.name == "Carrot_OutlineGlow_Shell") continue;
                if (mf.transform.Find("Carrot_OutlineGlow_Shell") != null) continue;

                GameObject shell = new GameObject("Carrot_OutlineGlow_Shell");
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
                rimMat.SetColor(GlowColorId, outlineGlowColor);
                rimMat.SetFloat(GlowIntensityId, 0f);
                rimMat.SetFloat("_RimPower", 2.2f);
                rimMat.SetFloat("_ShellInflate", 0.014f);

                // Carrot mesh has multiple submeshes (submesh 0 = leaves, submesh 1 = carrot body);
                // assign the rim glow material to EVERY submesh slot so the whole carrot glows!
                int subMeshCount = Mathf.Max(1, mf.sharedMesh.subMeshCount);
                Material[] rimMats = new Material[subMeshCount];
                for (int s = 0; s < subMeshCount; s++)
                    rimMats[s] = rimMat;
                smr.sharedMaterials = rimMats;

                outMats.Add(rimMat);
            }
        }

        private void UpdatePlayerLoopProgressAndRevisitFlags()
        {
            if (playerController == null) return;
            Vector3 p = playerController.transform.position;

            if (!hasLastPlayerTrackPos)
            {
                lastPlayerTrackPos = p;
                hasLastPlayerTrackPos = true;
            }
            else
            {
                Vector3 delta = p - lastPlayerTrackPos;
                float step = new Vector2(delta.x, delta.z).magnitude;
                if (step < 6.0f) cumulativePlayerTravel += step;
                lastPlayerTrackPos = p;
            }

            float angleDeg = Mathf.Atan2(p.z - stairCenterXZ.z, p.x - stairCenterXZ.x) * Mathf.Rad2Deg;
            if (!hasLastOrbitAngle)
            {
                lastOrbitAngleDeg = angleDeg;
                hasLastOrbitAngle = true;
            }
            else
            {
                float dAng = Mathf.DeltaAngle(lastOrbitAngleDeg, angleDeg);
                if (Mathf.Abs(dAng) < 60f)
                    cumulativeSignedOrbitDeg += dAng;
                lastOrbitAngleDeg = angleDeg;
            }

            for (int i = 0; i < placedCarrots.Count; i++)
            {
                PlacedCarrot c = placedCarrots[i];
                if (c.hasBeenLoopedAround || !c.isOnPenroseStairs) continue;

                float traveled = cumulativePlayerTravel - c.placedAtCumulativeTravel;
                float orbited = Mathf.Abs(cumulativeSignedOrbitDeg - c.placedAtSignedOrbitAngle);
                int warps = penroseTeleportCount - c.placedAtTeleportCount;

                if ((traveled >= revisitedLoopTravelThreshold && orbited >= revisitedLoopOrbitDegThreshold) ||
                    (warps >= 1 && traveled >= revisitedLoopTravelThreshold && orbited >= 180f))
                {
                    c.hasBeenLoopedAround = true;
                }
            }
        }

        private PlacedCarrot FindGazedRevisitedCarrot()
        {
            if (mainCam == null || playerController == null || placedCarrots.Count == 0) return null;

            PlayerRabbitVisualController vis = playerController.GetComponent<PlayerRabbitVisualController>();
            bool isThirdPerson = vis != null && vis.IsThirdPerson;
            Vector2 screenCenter = isThirdPerson ? new Vector2(0.5f, 0.44f) : new Vector2(0.5f, 0.46f);
            float maxViewportRadius = isThirdPerson ? 0.22f : 0.18f;
            float maxDistSq = revisitedInteractRange * revisitedInteractRange;
            Vector3 playerPos = playerController.transform.position;

            PlacedCarrot best = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < placedCarrots.Count; i++)
            {
                PlacedCarrot c = placedCarrots[i];
                if (!c.hasBeenLoopedAround) continue;

                for (int k = 0; k < c.layerObjs.Count; k++)
                {
                    GameObject obj = c.layerObjs[k];
                    if (obj == null || !obj.activeInHierarchy) continue;

                    Vector3 targetPos = obj.transform.position + Vector3.up * 0.14f;
                    float dSq = (targetPos - playerPos).sqrMagnitude;
                    if (dSq > maxDistSq) continue;

                    Vector3 vp = mainCam.WorldToViewportPoint(targetPos);
                    if (vp.z <= 0.15f) continue;

                    float err = Vector2.Distance(new Vector2(vp.x, vp.y), screenCenter);
                    if (err > maxViewportRadius) continue;

                    if (!HasLineOfSightToCarrot(targetPos, obj) && !HasLineOfSightToCarrot(obj.transform.position + Vector3.up * 0.30f, obj))
                        continue;

                    float score = err * 3.0f + Mathf.Sqrt(dSq) * 0.08f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = c;
                    }
                }
            }

            return best;
        }

        private bool HasLineOfSightToCarrot(Vector3 targetPos, GameObject carrotObj)
        {
            if (mainCam == null) return false;
            Vector3 origin = mainCam.transform.position;
            Vector3 toTarget = targetPos - origin;
            float dist = toTarget.magnitude;
            if (dist < 0.15f) return true;

            int mask = ~(1 << 2);
            RaycastHit[] hits = Physics.RaycastAll(origin, toTarget / dist, dist - 0.18f, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;
                if (playerController != null && col.transform.IsChildOf(playerController.transform)) continue;
                if (carrotObj != null && col.transform.IsChildOf(carrotObj.transform)) continue;
                return false;
            }
            return true;
        }

        private void BeginRevisitedCarrotTruthSequence(PlacedCarrot carrot)
        {
            if (isRevisitDialogueSequenceRunning || carrot == null) return;

            isRevisitDialogueSequenceRunning = true;
            isLoopClosed = true;
            glowFadeProgress = 0.55f;
            hoveredRevisitedCarrot = null;
            revisitedGazeHoldTimer = 0f;

            carrot.isInClosedLoop = true;
            EnsureOutlineGlowShells(carrot, cachedRimShader);

            closedLoopVisualObjects.Clear();
            List<Vector3> sparklePositions = new List<Vector3>();
            for (int k = 0; k < carrot.layerObjs.Count; k++)
            {
                if (carrot.layerObjs[k] != null)
                {
                    closedLoopVisualObjects.Add(carrot.layerObjs[k]);
                    sparklePositions.Add(carrot.layerObjs[k].transform.position);
                }
            }

            if (footprintPuzzle != null)
            {
                footprintPuzzle.PlayRevisitInspirationEffects(sparklePositions);
            }

            if (revisitTruthRoutine != null) StopCoroutine(revisitTruthRoutine);
            revisitTruthRoutine = StartCoroutine(RevisitedCarrotTruthSequenceRoutine());
        }

        private System.Collections.IEnumerator RevisitedCarrotTruthSequenceRoutine()
        {
            if (playerController != null)
            {
                playerController.MovementLocked = true;
                lockedMovementForRevisitPause = true;
            }

            // Show "……為什麼你在這裡？"
            if (monologueRoutine != null) StopCoroutine(monologueRoutine);
            if (monologueLabel != null && monologueGroup != null)
            {
                monologueLabel.text = StoryContentData.CarrotRevisitMonologue;
                float fadeIn = 0f;
                while (fadeIn < 0.25f)
                {
                    fadeIn += Time.deltaTime;
                    monologueGroup.alpha = Mathf.Clamp01(fadeIn / 0.25f);
                    yield return null;
                }
                monologueGroup.alpha = 1f;
            }

            // Pause for full 3 seconds while "……為什麼你在這裡？" stays visible before Old King's dialogue opens
            float holdDur = Mathf.Max(0.5f, revisitDialoguePauseSeconds);
            float held = 0f;
            while (held < holdDur)
            {
                held += Time.deltaTime;
                yield return null;
            }

            if (monologueGroup != null)
            {
                float fadeOut = 0f;
                while (fadeOut < 0.25f)
                {
                    fadeOut += Time.deltaTime;
                    monologueGroup.alpha = 1f - Mathf.Clamp01(fadeOut / 0.25f);
                    yield return null;
                }
                monologueGroup.alpha = 0f;
            }

            ReleaseRevisitMovementLock();
            isRevisitDialogueSequenceRunning = false;
            revisitTruthRoutine = null;

            if (footprintPuzzle != null)
            {
                footprintPuzzle.TriggerTruthFromRevisitedCarrot(closedLoopVisualObjects);
            }
        }

        private void ReleaseRevisitMovementLock()
        {
            if (lockedMovementForRevisitPause && playerController != null)
            {
                playerController.MovementLocked = false;
            }
            lockedMovementForRevisitPause = false;
        }

        private void UpdateCarrotOutlineGlows()
        {
            if (isLoopClosed)
            {
                glowFadeProgress = Mathf.MoveTowards(glowFadeProgress, 1f, Time.deltaTime * 1.35f);
                float pulse = 0.88f + Mathf.Sin(Time.time * outlinePulseSpeed) * 0.24f;
                float intensity = outlineGlowIntensity * glowFadeProgress * pulse;

                for (int i = 0; i < placedCarrots.Count; i++)
                {
                    float targetVal = placedCarrots[i].isInClosedLoop ? intensity : 0f;
                    var mats = placedCarrots[i].outlineGlowMaterials;
                    for (int m = 0; m < mats.Count; m++)
                    {
                        if (mats[m] != null)
                            mats[m].SetFloat(GlowIntensityId, targetVal);
                    }
                }
                return;
            }

            // Individual Fresnel outline glow when gazing at a revisited (looped-around) carrot
            for (int i = 0; i < placedCarrots.Count; i++)
            {
                PlacedCarrot c = placedCarrots[i];
                bool isHovered = (c == hoveredRevisitedCarrot);
                if (isHovered && c.outlineGlowMaterials.Count == 0)
                    EnsureOutlineGlowShells(c, cachedRimShader);

                float target = isHovered ? 1f : 0f;
                c.individualHoverGlow = Mathf.MoveTowards(c.individualHoverGlow, target, Time.deltaTime * (isHovered ? 6.5f : 4.5f));

                if (c.outlineGlowMaterials.Count > 0)
                {
                    float pulse = 0.90f + Mathf.Sin(Time.time * 3.2f) * 0.16f;
                    float val = c.individualHoverGlow * 1.95f * pulse;
                    for (int m = 0; m < c.outlineGlowMaterials.Count; m++)
                    {
                        if (c.outlineGlowMaterials[m] != null)
                            c.outlineGlowMaterials[m].SetFloat(GlowIntensityId, val);
                    }
                }
            }
        }

        private void ShowSelfTalkMonologue(string line)
        {
            if (monologueLabel == null || monologueGroup == null) return;
            monologueLabel.text = line;
            if (monologueRoutine != null) StopCoroutine(monologueRoutine);
            monologueRoutine = StartCoroutine(MonologueFadeRoutine());
        }

        private System.Collections.IEnumerator MonologueFadeRoutine()
        {
            float t = 0f;
            while (t < 0.35f)
            {
                t += Time.unscaledDeltaTime;
                monologueGroup.alpha = Mathf.Lerp(monologueGroup.alpha, 1f, t / 0.35f);
                yield return null;
            }
            monologueGroup.alpha = 1f;
            yield return new WaitForSecondsRealtime(2.8f);
            t = 0f;
            while (t < 0.65f)
            {
                t += Time.unscaledDeltaTime;
                monologueGroup.alpha = Mathf.Lerp(1f, 0f, t / 0.65f);
                yield return null;
            }
            monologueGroup.alpha = 0f;
        }

        #endregion

        public void ResetAllCarrots()
        {
            if (revisitTruthRoutine != null)
            {
                StopCoroutine(revisitTruthRoutine);
                revisitTruthRoutine = null;
            }
            if (monologueRoutine != null)
            {
                StopCoroutine(monologueRoutine);
                monologueRoutine = null;
            }
            ReleaseRevisitMovementLock();
            isRevisitDialogueSequenceRunning = false;
            revisitedGazeHoldTimer = 0f;

            for (int i = 0; i < placedCarrots.Count; i++)
                DestroyCarrotEntry(placedCarrots[i]);
            placedCarrots.Clear();
            closedLoopVisualObjects.Clear();
            isLoopClosed = false;
            glowFadeProgress = 0f;
            hoveredRevisitedCarrot = null;
            cumulativePlayerTravel = 0f;
            penroseTeleportCount = 0;
            cumulativeSignedOrbitDeg = 0f;
            hasLastPlayerTrackPos = false;
            hasLastOrbitAngle = false;
            if (monologueGroup != null) monologueGroup.alpha = 0f;
            RebuildPrimaryTransformList();
            RefreshCounterUi();
        }

        private void RebuildPrimaryTransformList()
        {
            activePrimaryTransforms.Clear();
            for (int i = 0; i < placedCarrots.Count; i++)
            {
                var c = placedCarrots[i];
                // Find layer 0 (primary world position) for minimap display
                Transform chosen = null;
                for (int k = 0; k < c.layerObjs.Count; k++)
                {
                    if (c.layerOffsets[k] == 0 && c.layerObjs[k] != null)
                    {
                        chosen = c.layerObjs[k].transform;
                        break;
                    }
                }
                if (chosen == null && c.layerObjs.Count > 0 && c.layerObjs[0] != null)
                    chosen = c.layerObjs[0].transform;
                if (chosen != null)
                    activePrimaryTransforms.Add(chosen);
            }
            MarkersVersion++;
        }

        private bool IsPenroseStairCollider(Collider col)
        {
            if (col == null) return false;
            if (string.IsNullOrEmpty(stairRootNameKeyword)) return true;
            Transform root = col.transform.root;
            if (root != null && root.name.IndexOf(stairRootNameKeyword, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            return col.name.IndexOf(stairRootNameKeyword, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void PlaySfx(AudioClip clip, float vol, float pitch)
        {
            if (sfxSource != null && clip != null)
            {
                sfxSource.pitch = pitch;
                sfxSource.PlayOneShot(clip, vol);
            }
        }

        #region Minimal Icon + Number HUD (ZERO Text!)

        private void BuildMinimalCounterHud()
        {
            GameObject cObj = new GameObject("Canvas_CarrotCounterHUD");
            hudCanvas = cObj.AddComponent<Canvas>();
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hudCanvas.sortingOrder = 46;

            CanvasScaler scaler = cObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            hudGroup = cObj.AddComponent<CanvasGroup>();
            hudGroup.alpha = 0f;
            hudGroup.interactable = false;
            hudGroup.blocksRaycasts = false;

            generatedPillSprite = CreateRoundedPillSprite(128, 64, 28);
            generatedCarrotIconSprite = CreateCarrotIconSprite(96);

            // Clean bottom-left obsidian + gold badge containing ONLY [Carrot Icon] + [Number]
            GameObject pill = new GameObject("Carrot_Counter_Badge", typeof(RectTransform));
            pill.transform.SetParent(cObj.transform, false);
            Image pillBg = pill.AddComponent<Image>();
            pillBg.sprite = generatedPillSprite;
            pillBg.type = Image.Type.Sliced;
            pillBg.color = new Color(0.05f, 0.06f, 0.10f, 0.86f);
            Outline pillOutline = pill.AddComponent<Outline>();
            pillOutline.effectColor = new Color(0.92f, 0.78f, 0.42f, 0.75f);
            pillOutline.effectDistance = new Vector2(2f, -2f);

            RectTransform pillRt = pill.GetComponent<RectTransform>();
            pillRt.anchorMin = new Vector2(0f, 0f);
            pillRt.anchorMax = new Vector2(0f, 0f);
            pillRt.pivot = new Vector2(0f, 0f);
            pillRt.anchoredPosition = new Vector2(32f, 32f);
            pillRt.sizeDelta = new Vector2(126f, 58f);

            // Carrot icon on left
            GameObject iconObj = new GameObject("Carrot_Icon", typeof(RectTransform));
            iconObj.transform.SetParent(pill.transform, false);
            carrotIconImg = iconObj.AddComponent<Image>();
            carrotIconImg.sprite = generatedCarrotIconSprite;
            carrotIconImg.preserveAspect = true;
            RectTransform iconRt = iconObj.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0f, 0.5f);
            iconRt.anchorMax = new Vector2(0f, 0.5f);
            iconRt.pivot = new Vector2(0f, 0.5f);
            iconRt.anchoredPosition = new Vector2(14f, 0f);
            iconRt.sizeDelta = new Vector2(40f, 40f);

            // Pure numeric counter on right (NO words!)
            GameObject numObj = new GameObject("Carrot_Count_Number", typeof(RectTransform));
            numObj.transform.SetParent(pill.transform, false);
            countLabel = numObj.AddComponent<Text>();
            countLabel.font = LoadNumericFont();
            countLabel.fontSize = 30;
            countLabel.fontStyle = FontStyle.Bold;
            countLabel.alignment = TextAnchor.MiddleCenter;
            countLabel.color = new Color(1.0f, 0.94f, 0.76f, 1f);
            countLabel.text = maxCarrots.ToString();
            Outline numOutline = numObj.AddComponent<Outline>();
            numOutline.effectColor = new Color(0f, 0f, 0f, 0.75f);
            numOutline.effectDistance = new Vector2(1.4f, -1.4f);

            RectTransform numRt = numObj.GetComponent<RectTransform>();
            numRt.anchorMin = new Vector2(0f, 0f);
            numRt.anchorMax = new Vector2(1f, 1f);
            numRt.offsetMin = new Vector2(56f, 2f);
            numRt.offsetMax = new Vector2(-10f, -2f);

            // Subtle bottom-center self-talk monologue card (ONLY appears when clicking a looped-around carrot in Level 2-2!)
            GameObject monoPill = new GameObject("Carrot_Monologue_Card", typeof(RectTransform));
            monoPill.transform.SetParent(cObj.transform, false);
            Image monoBg = monoPill.AddComponent<Image>();
            monoBg.sprite = generatedPillSprite;
            monoBg.type = Image.Type.Sliced;
            monoBg.color = new Color(0.05f, 0.06f, 0.10f, 0.88f);
            Outline monoOl = monoPill.AddComponent<Outline>();
            monoOl.effectColor = new Color(0.92f, 0.78f, 0.42f, 0.72f);
            monoOl.effectDistance = new Vector2(1.8f, -1.8f);
            monologueGroup = monoPill.AddComponent<CanvasGroup>();
            monologueGroup.alpha = 0f;
            monologueGroup.interactable = false;
            monologueGroup.blocksRaycasts = false;
            RectTransform monoRt = monoPill.GetComponent<RectTransform>();
            monoRt.anchorMin = new Vector2(0.5f, 0f);
            monoRt.anchorMax = new Vector2(0.5f, 0f);
            monoRt.pivot = new Vector2(0.5f, 0f);
            monoRt.anchoredPosition = new Vector2(0f, 110f);
            monoRt.sizeDelta = new Vector2(460f, 64f);

            GameObject monoTxtObj = new GameObject("MonologueText", typeof(RectTransform));
            monoTxtObj.transform.SetParent(monoPill.transform, false);
            monologueLabel = monoTxtObj.AddComponent<Text>();
            monologueLabel.font = LoadChineseFriendlyFont();
            monologueLabel.fontSize = 24;
            monologueLabel.fontStyle = FontStyle.Normal;
            monologueLabel.alignment = TextAnchor.MiddleCenter;
            monologueLabel.color = new Color(1.0f, 0.95f, 0.82f, 1f);
            monologueLabel.text = "";
            RectTransform monoTxtRt = monoTxtObj.GetComponent<RectTransform>();
            monoTxtRt.anchorMin = Vector2.zero;
            monoTxtRt.anchorMax = Vector2.one;
            monoTxtRt.offsetMin = new Vector2(18f, 6f);
            monoTxtRt.offsetMax = new Vector2(-18f, -6f);
        }

        private static Font LoadChineseFriendlyFont()
        {
            try
            {
                Font f = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft JhengHei", "Microsoft YaHei", "PingFang TC", "Noto Sans TC", "Arial" }, 24);
                if (f != null) return f;
            }
            catch { }
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private void RefreshCounterUi()
        {
            if (countLabel == null) return;
            int rem = RemainingCarrots;
            countLabel.text = rem.ToString();
            countLabel.color = rem > 0
                ? new Color(1.0f, 0.94f, 0.76f, 1f)
                : new Color(1.0f, 0.56f, 0.32f, 1f);
        }

        private static Font LoadNumericFont()
        {
            try
            {
                Font f = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Microsoft JhengHei" }, 30);
                if (f != null) return f;
            }
            catch { }
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private static Sprite CreateRoundedPillSprite(int w, int h, int radius)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(radius - x, x - (w - 1 - radius)));
                    float dy = Mathf.Max(0f, Mathf.Max(radius - y, y - (h - 1 - radius)));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((radius - d) * 1.2f + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        /// <summary>
        /// Draws a crisp stylized Carrot icon (vibrant orange tapered body + bright green leafy top, diagonal pose).
        /// </summary>
        private static Sprite CreateCarrotIconSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color orangeMain = new Color(0.98f, 0.48f, 0.10f, 1f);
            Color orangeHighlight = new Color(1.00f, 0.66f, 0.24f, 1f);
            Color orangeShade = new Color(0.78f, 0.30f, 0.05f, 1f);
            Color leafMain = new Color(0.28f, 0.78f, 0.26f, 1f);
            Color leafBright = new Color(0.48f, 0.90f, 0.36f, 1f);
            Color outlineCol = new Color(0.14f, 0.08f, 0.04f, 0.95f);

            float angle = -38f * Mathf.Deg2Rad;
            float cosA = Mathf.Cos(angle);
            float sinA = Mathf.Sin(angle);

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;

                    // Rotate into carrot-aligned coordinates (u = width, v = tip(-0.78) to leaf(+0.82))
                    float u = nx * cosA - ny * sinA;
                    float v = nx * sinA + ny * cosA;

                    // Carrot body: tapered teardrop from v = -0.82 (tip) to v = +0.34 (crown)
                    float bodyDist = 10f;
                    if (v >= -0.86f && v <= 0.42f)
                    {
                        float t = Mathf.Clamp01((v - (-0.80f)) / 1.12f);
                        float halfW = Mathf.Pow(t, 0.72f) * 0.34f * Mathf.Sqrt(Mathf.Clamp01(1.06f - Mathf.Pow(Mathf.Max(0f, (t - 0.78f) / 0.24f), 2f)));
                        float tipCap = v < -0.80f ? (-0.80f - v) : (v > 0.32f ? (v - 0.32f) : 0f);
                        bodyDist = Mathf.Sqrt(Mathf.Pow(Mathf.Max(0f, Mathf.Abs(u) - halfW), 2f) + tipCap * tipCap);
                        if (Mathf.Abs(u) <= halfW && tipCap <= 0f)
                            bodyDist = -(halfW - Mathf.Abs(u));
                    }

                    // Three green leaves fanning upward from crown (v = +0.26 .. +0.84)
                    float leaf1 = LeafSdf(u, v - 0.54f, 0.10f, 0.28f, 0f);
                    float leaf2 = LeafSdf(u + 0.14f, v - 0.48f, 0.09f, 0.24f, 0.45f);
                    float leaf3 = LeafSdf(u - 0.14f, v - 0.48f, 0.09f, 0.24f, -0.45f);
                    float leafDist = Mathf.Min(leaf1, Mathf.Min(leaf2, leaf3));

                    Color col = clear;
                    if (bodyDist <= 0.045f)
                    {
                        if (bodyDist > 0f)
                        {
                            float oa = Mathf.Clamp01((0.045f - bodyDist) / 0.03f);
                            col = new Color(outlineCol.r, outlineCol.g, outlineCol.b, oa);
                        }
                        else
                        {
                            // Subtle shading + cute horizontal carrot ridges
                            float shadeT = Mathf.Clamp01((u + 0.28f) / 0.56f);
                            col = Color.Lerp(orangeShade, orangeHighlight, shadeT);
                            col = Color.Lerp(col, orangeMain, 0.35f);
                            if (Mathf.Sin(v * 26f) > 0.82f && u > -0.15f && u < 0.12f)
                                col = Color.Lerp(col, orangeShade, 0.45f);
                        }
                    }
                    else if (leafDist <= 0.04f)
                    {
                        if (leafDist > 0f)
                        {
                            float oa = Mathf.Clamp01((0.04f - leafDist) / 0.03f);
                            col = new Color(outlineCol.r, outlineCol.g, outlineCol.b, oa);
                        }
                        else
                        {
                            col = Color.Lerp(leafMain, leafBright, Mathf.Clamp01((v - 0.30f) / 0.45f));
                        }
                    }

                    tex.SetPixel(x, y, col);
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static float LeafSdf(float x, float y, float rx, float ry, float rotRad)
        {
            float c = Mathf.Cos(rotRad);
            float s = Mathf.Sin(rotRad);
            float lx = x * c - y * s;
            float ly = x * s + y * c;
            float d = Mathf.Sqrt((lx / rx) * (lx / rx) + (ly / ry) * (ly / ry)) - 1f;
            return d * Mathf.Min(rx, ry);
        }

        #endregion

        #region Input Helpers

        private static bool IsPlaceCarrotHeld()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.qKey.isPressed)
                return true;
#endif
            return Input.GetKey(KeyCode.Q);
        }

        private static bool WasRecallCarrotPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                return true;
#endif
            return Input.GetKeyDown(KeyCode.E);
        }

        private static bool WasLeftClickPressed()
        {
            if (Cursor.lockState != CursorLockMode.Locked) return false;
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                return true;
#endif
            return Input.GetMouseButtonDown(0);
        }

        #endregion
    }
}
