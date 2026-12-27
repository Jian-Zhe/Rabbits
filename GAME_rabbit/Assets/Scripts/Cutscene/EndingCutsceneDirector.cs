using UnityEngine;
using UnityEngine.UI;

namespace MiniProject.Cutscene
{
    /// <summary>
    /// Master cutscene director for Ending_OldKing_Cutscene.unity:
    ///   Act 1  (0s - 8s):    Boundless Armillary cosmic floor in starry river -> Old King -> Thought Bubble -> Zoom In
    ///   Act 2A (8s - 20.5s): Rabbit Life-Cycle smooth continuous run & aging morph on boundless Armillary cosmic floor (harmonized coat, zero animation pop!)
    ///   Act 2B (20.5s - 28.5s): Clean Endless Cycle Ring (4 Thumbnails + 0:00 / 3:00 / 15:00 / 20:00)
    ///   Act 3  (28.5s - 37.5s): Dusk-approaching-night Rabbit Kingdom Ceremony Island (Island_1) -> Old King Speech -> Diverse Crowd Reactions
    ///   Act 4  (37.5s - 63.5s): Widely separated Dusk Rabbit Kingdom Tragedy Vignettes:
    ///        4A (0..6.0s):   Rock-Banging despair at Boulder Zone (SW clearing)
    ///        4B (6.0..12.0s): Hollow-Eyed despair at Lonely Clearing Zone (NW clearing, 36m away)
    ///        4C (12.0..26.0s): Mad Chase -> Clip-free Pounce Attack on Top + Belly-Up 4-Legs-In-Air Struggling Victim (SE clearing, 42-57m away!)
    /// </summary>
    public class EndingCutsceneDirector : MonoBehaviour
    {
        [Header("Main Camera, Lighting & World Roots")]
        public Camera mainCamera;
        public Light directionalLight;
        public GameObject setADreamRoot;
        public GameObject setBLifeCycleRoot;
        public GameObject rabbitKingdomDuskEnv;
        public Material duskSkyboxMaterial;

        [Header("Act 1: Dream Subspace & Old King (Boundless Armillary Floor in Starry River)")]
        public Transform dreamCamStart;
        public Transform dreamCamBubbleZoom;
        public Transform oldKingDream;
        public Transform thoughtBubbleRoot;
        public Transform[] thoughtTrailSpheres;

        [Header("Act 2A: Running Life-Cycle Smooth Morph (Boundless Armillary Floor in Starry River)")]
        public Transform runwayStart;
        public Transform runwayEnd;
        public GameObject stageBabyRunner;
        public GameObject stageAdultRunner;
        public GameObject stageSickRunner;
        public GameObject stageFallenActor;
        public ParticleSystem morphRippleParticles;
        public ParticleSystem fallenDissolveParticles;

        [Header("Act 2B: Endless Cycle Ring UI (No Text Subtitle)")]
        public CanvasGroup fadeOverlay;
        public Image fadeImage;
        public CanvasGroup runningClockGroup;
        public Text runningClockText;
        public CanvasGroup cycleDiagramGroup;
        public RectTransform[] cycleNodes;      // 0=Baby(0:00), 1=Adult(3:00), 2=Sick(15:00), 3=Fallen(20:00)
        public Image[] cycleNodeRings;
        public Image[] cycleArrows;             // 0: 0->3, 1: 3->15, 2: 15->20, 3: 20->0 (distinct color!)
        public Text[] cycleTimestampTexts;

        [Header("Act 3: Old King Dusk Speech on Rabbit Kingdom Ceremony Island (Island_1)")]
        public Transform act3CamKingReveal;
        public Transform act3CamCrowdReaction;
        public Transform kingSpeechBubble;
        public CutsceneRabbitActor[] crowdRabbits;
        public Light courtyardWarmKeyLight;

        [Header("Act 4: Widely Separated Dusk Tragedy Zones (4A RockBang -> 4B Hollow -> 4C Mad Pounce & Struggle)")]
        public GameObject act3CrowdRoot;
        public GameObject act4ChaosRoot;
        public Transform act4CamHollowStart;
        public Transform act4CamHollowClose;
        public Transform act4CamWallBangStart;
        public Transform act4CamWallBangClose;
        public Transform act4CamMadBiteStart;
        public Transform act4CamMadBiteClose;
        public Transform act4CamChaosStart;
        public Transform act4CamChaosPan;
        public CutsceneRabbitActor[] act4Actors;
        public CutsceneRabbitActor pounceAttacker;
        public CutsceneRabbitActor strugglingVictim;

        [Header("Playback Controls")]
        public bool autoPlay = true;
        public float currentTime = 0f;
        public float totalDuration = 46.9f;

        private bool reactionsTriggered;
        private bool act4Activated;
        private bool act4PounceStarted;
        private bool act4KingSighStarted;
        private CutsceneRabbitActor oldKingCourtyardActor;
        private int lastMorphStage = -1;
        private Vector3 thoughtBubbleBaseLocalPos = new Vector3(0.76f, 1.40f, 0.10f);
        private bool hasCapturedBubbleBasePos;
        private Quaternion directionalLightBaseRot;

        private readonly Color dreamFogColor = new Color(0.018f, 0.022f, 0.068f, 1f);
        private readonly Color memoryFogColor = new Color(0.016f, 0.020f, 0.062f, 1f);
        private readonly Color duskSpeechFogColor = new Color(0.14f, 0.10f, 0.17f, 1f);
        private readonly Color duskTragedyFogColor = new Color(0.075f, 0.065f, 0.115f, 1f);

        private const float Act1End = 7.2f;
        private const float Act2AEnd = 17.7f;
        private const float Act2BEnd = 23.7f;
        private const float Act3End = 30.7f;

        private bool cutsceneFinished;
        private static bool s_returnToInfiniteStairsForStory;
        private static string s_returnSceneName = "InfiniteStairsScene";

        // Act 3 crowd emoji reaction bubbles ("😨😱😰🥹🥶😭🤔😈😡")
        private struct CrowdEmojiBubbleEntry
        {
            public int rabbitIndex;
            public RectTransform bubbleRt;
            public CanvasGroup group;
            public float appearTime;
            public float bobPhase;
            public bool calmEmotion;
        }

        private Canvas crowdBubbleCanvas;
        private RectTransform crowdBubbleContainer;
        private CrowdEmojiBubbleEntry[] crowdEmojiBubbles;
        private readonly System.Collections.Generic.List<Sprite> generatedEmojiSprites = new System.Collections.Generic.List<Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticFlags()
        {
            s_returnToInfiniteStairsForStory = false;
            s_returnSceneName = "InfiniteStairsScene";
        }

        /// <summary>
        /// Configure Ending_OldKing_Cutscene to return to InfiniteStairsScene and show the Old King story text once finished.
        /// </summary>
        public static void SetReturnToInfiniteStairsForStory(bool enabled, string sceneName = "InfiniteStairsScene")
        {
            s_returnToInfiniteStairsForStory = enabled;
            if (!string.IsNullOrEmpty(sceneName))
                s_returnSceneName = sceneName;
        }

        private void Start()
        {
            // Clear any DontDestroyOnLoad Screen_Fade_Overlay left at alpha=1 from the previous scene transition!
            ClearForeignPersistentFadeOverlays();

            if (mainCamera == null)
                mainCamera = Camera.main;
            if (directionalLight != null)
                directionalLightBaseRot = directionalLight.transform.rotation;

            ClearRunnerPropertyBlocks();
            currentTime = 0f;
            reactionsTriggered = false;
            act4Activated = false;
            act4PounceStarted = false;
            act4KingSighStarted = false;
            cutsceneFinished = false;
            lastMorphStage = -1;

            if (act3CrowdRoot != null)
            {
                Transform kingTr = act3CrowdRoot.transform.Find("OldKing_Courtyard");
                if (kingTr != null)
                    oldKingCourtyardActor = kingTr.GetComponent<CutsceneRabbitActor>();
            }

            if (thoughtBubbleRoot != null)
            {
                thoughtBubbleBaseLocalPos = thoughtBubbleRoot.localPosition;
                hasCapturedBubbleBasePos = true;
                thoughtBubbleRoot.localScale = Vector3.zero;
            }
            if (kingSpeechBubble != null) kingSpeechBubble.localScale = Vector3.zero;
            if (cycleDiagramGroup != null) cycleDiagramGroup.alpha = 0f;
            if (runningClockGroup != null) runningClockGroup.alpha = 0f;
            if (act3CrowdRoot != null) act3CrowdRoot.SetActive(true);
            if (act4ChaosRoot != null) act4ChaosRoot.SetActive(false);

            SetActiveStageRunner(0, syncFromPrevious: false);
            BuildAct3CrowdEmojiBubbles();
            EvaluateAtTime(0f);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < generatedEmojiSprites.Count; i++)
            {
                if (generatedEmojiSprites[i] != null)
                    Destroy(generatedEmojiSprites[i]);
            }
            generatedEmojiSprites.Clear();
        }

        private void Update()
        {
            if (cutsceneFinished) return;

            if (WasEscapePressed())
            {
                FinishCutscene();
                return;
            }

            if (!autoPlay) return;
            currentTime = Mathf.Min(totalDuration, currentTime + Time.deltaTime);
            EvaluateAtTime(currentTime);

            if (currentTime >= totalDuration - 0.02f)
            {
                FinishCutscene();
            }
        }

        private void ClearForeignPersistentFadeOverlays()
        {
            // Destroy any DontDestroyOnLoad Screen_Fade_Overlay (e.g. from PerspectivePortalPuzzle / GameFlowManager)
            // so it never blocks Ending_OldKing_Cutscene with a solid black screen!
            Canvas[] allCanvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allCanvases.Length; i++)
            {
                Canvas c = allCanvases[i];
                if (c == null) continue;
                if (c.gameObject.name == "Screen_Fade_Overlay" &&
                    (fadeOverlay == null || c.gameObject != fadeOverlay.gameObject))
                {
                    Destroy(c.gameObject);
                }
            }
        }

        private void FinishCutscene()
        {
            if (cutsceneFinished) return;
            cutsceneFinished = true;

            if (s_returnToInfiniteStairsForStory)
            {
                s_returnToInfiniteStairsForStory = false;
                string target = string.IsNullOrEmpty(s_returnSceneName) ? "InfiniteStairsScene" : s_returnSceneName;
                MiniProject.GameFlow.GameFlowManager.MarkOldKingStoryPendingAfterCutscene();
                UnityEngine.SceneManagement.SceneManager.LoadScene(target);
            }
            else
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene("TitleScene");
            }
        }

        private static bool WasEscapePressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Keyboard.current != null &&
                UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame)
                return true;
#endif
            return Input.GetKeyDown(KeyCode.Escape);
        }

        public void EvaluateAtTime(float t)
        {
            if (t < Act1End)
            {
                HideAct3CrowdEmojiBubbles();
                UpdateAct1Dream(t);
            }
            else if (t < Act2AEnd)
            {
                HideAct3CrowdEmojiBubbles();
                UpdateAct2ARunningCycle(t - Act1End);
            }
            else if (t < Act2BEnd)
            {
                HideAct3CrowdEmojiBubbles();
                UpdateAct2BCycleDiagram(t - Act2AEnd);
            }
            else if (t < Act3End)
            {
                UpdateAct3Revelation(t - Act2BEnd);
            }
            else
            {
                HideAct3CrowdEmojiBubbles();
                UpdateAct4DespairAndMadness(t - Act3End);
            }
        }

        private void SetWorldRoots(bool dreamOn, bool runwayOn, bool islandOn, bool useDuskSky)
        {
            if (setADreamRoot != null && setADreamRoot.activeSelf != dreamOn)
                setADreamRoot.SetActive(dreamOn);
            if (setBLifeCycleRoot != null && setBLifeCycleRoot.activeSelf != runwayOn)
                setBLifeCycleRoot.SetActive(runwayOn);
            if (rabbitKingdomDuskEnv != null && rabbitKingdomDuskEnv.activeSelf != islandOn)
                rabbitKingdomDuskEnv.SetActive(islandOn);

            if (mainCamera != null)
            {
                mainCamera.clearFlags = (useDuskSky && duskSkyboxMaterial != null)
                    ? CameraClearFlags.Skybox
                    : CameraClearFlags.SolidColor;
            }
            RenderSettings.skybox = (useDuskSky && duskSkyboxMaterial != null) ? duskSkyboxMaterial : null;
        }

        // =====================================================================
        // ACT 1 (0s - 7.2s): Boundless Armillary Cosmic Floor in Starry River -> Old King -> Thought Bubble -> Rock-Steady Zoom
        // =====================================================================
        private void UpdateAct1Dream(float t)
        {
            SetWorldRoots(dreamOn: true, runwayOn: false, islandOn: false, useDuskSky: false);
            SetAtmosphere(dreamFogColor, 0.022f, new Color(0.62f, 0.70f, 0.98f), 0.80f,
                          new Color(0.14f, 0.14f, 0.28f), new Color(0.05f, 0.05f, 0.12f));
            if (directionalLight != null)
                directionalLight.transform.rotation = directionalLightBaseRot;

            if (cycleDiagramGroup != null) cycleDiagramGroup.alpha = 0f;
            if (runningClockGroup != null) runningClockGroup.alpha = 0f;

            if (fadeOverlay != null && fadeImage != null)
            {
                if (t < 1.0f)
                {
                    fadeImage.color = new Color(0.84f, 0.91f, 1.0f, 1f);
                    fadeOverlay.alpha = 1f - SmoothStep(t / 1.0f);
                }
                else if (t > 6.3f)
                {
                    fadeImage.color = new Color(0.86f, 0.93f, 1.0f, 1f);
                    fadeOverlay.alpha = SmoothStep((t - 6.3f) / 0.9f);
                }
                else
                {
                    fadeOverlay.alpha = 0f;
                }
            }

            float zoomT = SmootherStep((t - 3.9f) / 2.6f);

            if (thoughtTrailSpheres != null)
            {
                float trailFadeOut = 1f - SmoothStep((t - 4.0f) / 0.95f);
                for (int i = 0; i < thoughtTrailSpheres.Length; i++)
                {
                    if (thoughtTrailSpheres[i] == null) continue;
                    float startT = 1.4f + i * 0.30f;
                    float s = SmoothStep((t - startT) / 0.38f) * trailFadeOut;
                    float baseR = 0.045f + i * 0.023f;
                    thoughtTrailSpheres[i].localScale = Vector3.one * (baseR * s);
                }
            }

            Vector3 staticBubbleCenter = dreamCamBubbleZoom != null
                ? dreamCamBubbleZoom.position + Vector3.forward * 0.52f
                : new Vector3(0.76f, 1.40f, 0.10f);

            if (thoughtBubbleRoot != null)
            {
                if (!hasCapturedBubbleBasePos)
                {
                    thoughtBubbleBaseLocalPos = thoughtBubbleRoot.localPosition;
                    hasCapturedBubbleBasePos = true;
                }
                float bScale = SmoothStep((t - 2.2f) / 0.75f);
                // Smoothly damp idle bobbing to 0 BEFORE zoom begins so the bubble is 100% stationary during zoom-in!
                float bobFade = 1f - SmoothStep((t - 3.0f) / 0.75f);
                float bob = Mathf.Sin(t * 2.1f) * 0.016f * bobFade;
                thoughtBubbleRoot.localScale = Vector3.one * bScale;
                thoughtBubbleRoot.localPosition = new Vector3(
                    thoughtBubbleBaseLocalPos.x,
                    thoughtBubbleBaseLocalPos.y + bob,
                    thoughtBubbleBaseLocalPos.z);

                staticBubbleCenter = thoughtBubbleRoot.parent != null
                    ? thoughtBubbleRoot.parent.TransformPoint(thoughtBubbleBaseLocalPos)
                    : thoughtBubbleBaseLocalPos;
            }

            if (mainCamera != null && dreamCamStart != null && dreamCamBubbleZoom != null)
            {
                // Rock-steady straight push directly toward the static bubble center (zero lateral sway snap, zero moving target jitter!)
                Vector3 startPos = dreamCamStart.position;
                Vector3 endPos = staticBubbleCenter + new Vector3(0f, 0f, -0.52f);
                Vector3 camPos = Vector3.Lerp(startPos, endPos, zoomT);

                Vector3 startLook = dreamCamStart.position + dreamCamStart.forward * 2.9f;
                float aimT = SmootherStep((t - 3.55f) / 1.85f);
                Vector3 lookTarget = Vector3.Lerp(startLook, staticBubbleCenter, aimT);

                mainCamera.transform.position = camPos;
                mainCamera.transform.LookAt(lookTarget, Vector3.up);
                mainCamera.fieldOfView = Mathf.Lerp(45f, 32f, zoomT);
            }

            if (thoughtBubbleRoot != null && mainCamera != null)
            {
                Vector3 toBubble = thoughtBubbleRoot.position - mainCamera.transform.position;
                if (toBubble.sqrMagnitude > 0.0001f)
                    thoughtBubbleRoot.rotation = Quaternion.LookRotation(toBubble, Vector3.up);
            }
        }

        // =====================================================================
        // ACT 2A (8s - 20.5s, local t = 0..12.5s): Smooth Continuous Rabbit Life-Cycle on Boundless Armillary Cosmic Floor!
        //   - Continuous Baby -> Adult growth on SAME runner (ZERO swap pop!)
        //   - Stride-synced & tint-blended Adult -> Aging/Sick handoff (harmonized warm cream coat!)
        //   - Smooth weary deceleration -> gentle in-place collapse -> Fallen (ZERO sudden rotation or teleport!)
        // =====================================================================
        private void UpdateAct2ARunningCycle(float t)
        {
            SetWorldRoots(dreamOn: false, runwayOn: true, islandOn: false, useDuskSky: false);
            SetAtmosphere(memoryFogColor, 0.014f, new Color(0.76f, 0.83f, 1.0f), 0.96f,
                          new Color(0.17f, 0.20f, 0.34f), new Color(0.06f, 0.07f, 0.14f));

            if (cycleDiagramGroup != null) cycleDiagramGroup.alpha = 0f;
            if (runningClockGroup != null) runningClockGroup.alpha = SmoothStep(t / 0.6f);

            if (fadeOverlay != null && fadeImage != null)
            {
                if (t < 0.7f)
                {
                    fadeImage.color = new Color(0.86f, 0.93f, 1.0f, 1f);
                    fadeOverlay.alpha = 1f - SmoothStep(t / 0.7f);
                }
                else
                {
                    fadeOverlay.alpha = 0f;
                }
            }

            if (runwayStart == null || runwayEnd == null) return;

            // Smooth C1-continuous progress curve across 0..8.6s so velocity NEVER snaps between stages!
            float distProgress;
            int stage;
            float displayMinutes;
            float currentAnimSpeed;

            if (t < 5.4f)
            {
                // Stage 0/1 unified smooth healthy growth run (0..2.7s Baby -> 2.7..5.4s Adult on same seamless stride!)
                distProgress = Mathf.Lerp(0.0f, 0.66f, t / 5.4f);
                stage = (t < 2.7f) ? 0 : 1;
                displayMinutes = (t < 2.7f)
                    ? Mathf.Lerp(0f, 3f, t / 2.7f)
                    : Mathf.Lerp(3f, 15f, (t - 2.7f) / 2.7f);
                currentAnimSpeed = (t < 2.7f) ? Mathf.Lerp(1.22f, 1.08f, t / 2.7f) : Mathf.Lerp(1.08f, 0.92f, (t - 2.7f) / 2.7f);
            }
            else if (t < 8.6f)
            {
                // Stage 2: Aging/Sick runner moves noticeably slower to match the weary sick running animation, tapering smoothly to a halt
                float u = (t - 5.4f) / 3.2f;
                float decel = 1f - Mathf.Pow(1f - u, 1.60f);
                distProgress = Mathf.Lerp(0.66f, 0.80f, decel);
                stage = 2;
                displayMinutes = Mathf.Lerp(15f, 20f, u);
                // Smoothly slow gait as rabbit grows weary & comes to a stop before collapsing
                currentAnimSpeed = Mathf.Lerp(0.92f, 0.14f, SmoothStep(u));
            }
            else
            {
                distProgress = 0.80f;
                stage = 3;
                displayMinutes = 20f;
                currentAnimSpeed = 0f;
            }

            Vector3 runnerPos = Vector3.Lerp(runwayStart.position, runwayEnd.position, distProgress);
            Vector3 runDir = (runwayEnd.position - runwayStart.position).normalized;
            Quaternion runRot = Quaternion.LookRotation(runDir, Vector3.up);

            if (stage != lastMorphStage)
            {
                int prevStage = lastMorphStage;
                lastMorphStage = stage;
                // Keep Stage 0 & 1 on stageAdultRunner AND keep Stage 2 & 3 on stageSickRunner (ZERO swap pop into Fallen!)
                bool needsSwap = (prevStage < 0) || (stage == 2 && prevStage < 2);
                if (needsSwap)
                    SetActiveStageRunner(stage, syncFromPrevious: prevStage >= 0);

                if (morphRippleParticles != null && stage == 2)
                {
                    morphRippleParticles.transform.position = runnerPos + Vector3.up * 0.24f;
                    morphRippleParticles.Play();
                }
                if (stage == 3 && fallenDissolveParticles != null)
                {
                    fallenDissolveParticles.transform.position = runnerPos + Vector3.up * 0.16f;
                    fallenDissolveParticles.Play();
                }
            }

            if (stage <= 1 && stageAdultRunner != null)
            {
                stageAdultRunner.transform.SetPositionAndRotation(runnerPos, runRot);
                // Smooth organic growth from baby (0.52) to full adult (1.00) across 0.35s -> 3.6s
                float growU = SmoothStep((t - 0.35f) / 3.25f);
                stageAdultRunner.transform.localScale = Vector3.one * Mathf.Lerp(0.52f, 1.00f, growU);
                ApplyRunnerAnimSpeed(stageAdultRunner, currentAnimSpeed);
            }
            else if (stage >= 2 && stageSickRunner != null)
            {
                // Seamless single-model Sick -> Weary Halt -> Organic Side Collapse -> Fallen Stillness (ZERO mesh swap, ZERO bone accumulation!)
                // 5.4..7.55s: weary deceleration; 7.55..9.10s: smooth gravity-eased tip & collapse onto side; 9.10..10.5s: still
                float wearyU = SmoothStep((t - 5.4f) / 2.15f);
                float collapseU = SmootherStep((t - 7.55f) / 1.55f);
                float postFallT = Mathf.Max(0f, t - 9.10f);

                // Smoothly taper animator speed to 0 as strength fades so limbs settle naturally without snapping
                float sickAnimSpd = (t < 7.55f)
                    ? Mathf.Lerp(0.92f, 0.14f, wearyU)
                    : Mathf.Lerp(0.14f, 0.0f, SmoothStep((t - 7.55f) / 0.65f));
                ApplyRunnerAnimSpeed(stageSickRunner, sickAnimSpd);

                // Slight final forward coast as strength fades (7.55..8.25s)
                Vector3 extraCoast = runDir * (0.12f * SmoothStep((t - 7.55f) / 0.70f));
                // Original Rabbit_Sick_Run.fbx lowest paw is -0.0498m -> lift +0.052m upright so paws never clip floor, blending to +0.135m side-rest!
                float uprightGroundOffset = 0.052f;
                float sideLiftY = Mathf.Lerp(uprightGroundOffset, 0.135f, SmoothStep((collapseU - 0.12f) / 0.88f));
                // Subtle knee-buckling dip right before tipping over
                float buckleDip = Mathf.Sin(Mathf.Clamp01(collapseU * 1.4f) * Mathf.PI) * 0.018f;

                float rollDeg = Mathf.Lerp(0f, 84f, collapseU);
                float pitchDeg = Mathf.Lerp(0f, 7f, collapseU);
                float yawDeg = Mathf.Lerp(0f, 6f, collapseU);

                Quaternion collapseRot = runRot * Quaternion.Euler(pitchDeg, yawDeg, rollDeg);
                stageSickRunner.transform.SetPositionAndRotation(
                    runnerPos + extraCoast + Vector3.up * (sideLiftY - buckleDip),
                    collapseRot);

                // Gentle fading last-breath quiver once fallen
                float breathFade = 1f - SmoothStep(postFallT / 1.25f);
                float quiver = collapseU > 0.85f ? Mathf.Sin(t * 3.8f) * 0.009f * breathFade : 0f;
                stageSickRunner.transform.localScale = Vector3.one * (1f + quiver);
            }

            if (runningClockText != null)
            {
                int mins = Mathf.FloorToInt(displayMinutes);
                int secs = Mathf.FloorToInt((displayMinutes - mins) * 60f);
                if (stage == 3) { mins = 20; secs = 0; }
                runningClockText.text = $"{mins}:{secs:00}";
            }

            if (mainCamera != null)
            {
                Vector3 side = Vector3.Cross(Vector3.up, runDir).normalized;
                Vector3 camOffset = side * 1.95f + runDir * 0.45f + Vector3.up * 0.72f;
                if (stage == 3)
                {
                    float holdU = SmoothStep((t - 8.6f) / 1.7f);
                    camOffset = Vector3.Lerp(camOffset, side * 1.48f + runDir * 0.12f + Vector3.up * 0.92f, holdU);
                }
                mainCamera.transform.position = runnerPos + camOffset;
                mainCamera.transform.LookAt(runnerPos + Vector3.up * 0.26f);
                mainCamera.fieldOfView = 42f;
            }
        }

        // =====================================================================
        // ACT 2B (17.7s - 23.7s, local t = 0..6.0s): Clean Cycle Ring
        // =====================================================================
        private void UpdateAct2BCycleDiagram(float t)
        {
            SetWorldRoots(dreamOn: false, runwayOn: true, islandOn: false, useDuskSky: false);

            if (runningClockGroup != null) runningClockGroup.alpha = 1f - SmoothStep(t / 0.35f);

            if (cycleDiagramGroup != null)
            {
                float fadeIn = SmoothStep(t / 0.55f);
                float fadeOut = t > 5.3f ? (1f - SmoothStep((t - 5.3f) / 0.7f)) : 1f;
                cycleDiagramGroup.alpha = fadeIn * fadeOut;
            }

            float[] nodeTimes = { 0.25f, 1.15f, 2.05f, 2.95f };
            float[] arrowTimes = { 0.75f, 1.65f, 2.55f, 3.65f };

            if (cycleNodes != null)
            {
                for (int i = 0; i < cycleNodes.Length; i++)
                {
                    if (cycleNodes[i] == null) continue;
                    float appear = SmoothStep((t - nodeTimes[i]) / 0.42f);
                    cycleNodes[i].localScale = Vector3.one * appear;

                    if (cycleNodeRings != null && i < cycleNodeRings.Length && cycleNodeRings[i] != null)
                    {
                        cycleNodeRings[i].color = new Color(0.62f, 0.84f, 0.98f, 0.92f);
                    }
                }
            }

            if (cycleArrows != null)
            {
                for (int i = 0; i < cycleArrows.Length; i++)
                {
                    if (cycleArrows[i] == null) continue;
                    float a = SmoothStep((t - arrowTimes[i]) / 0.40f);
                    if (i == 3)
                        cycleArrows[i].color = new Color(0.98f, 0.44f, 0.32f, a);
                    else
                        cycleArrows[i].color = new Color(0.68f, 0.84f, 1.0f, a * 0.90f);
                }
            }

            if (fadeOverlay != null && fadeImage != null)
            {
                fadeImage.color = Color.black;
                fadeOverlay.alpha = t > 5.35f ? SmoothStep((t - 5.35f) / 0.65f) : 0f;
            }
        }

        // =====================================================================
        // ACT 3 (23.7s - 30.7s, local t = 0..7.0s): Old King Speech on Dusk Rabbit Kingdom Ceremony Island (Island_1)!
        // =====================================================================
        private void UpdateAct3Revelation(float t)
        {
            SetWorldRoots(dreamOn: false, runwayOn: false, islandOn: true, useDuskSky: true);

            if (cycleDiagramGroup != null) cycleDiagramGroup.alpha = 0f;
            if (runningClockGroup != null) runningClockGroup.alpha = 0f;
            if (act3CrowdRoot != null && !act3CrowdRoot.activeSelf) act3CrowdRoot.SetActive(true);
            if (act4ChaosRoot != null && act4ChaosRoot.activeSelf) act4ChaosRoot.SetActive(false);

            // Dusk approaching night ("黃昏接近晚上"): warm low sunset amber fading into deep twilight indigo!
            float chill = SmoothStep((t - 4.4f) / 2.4f);
            Color fogC = Color.Lerp(duskSpeechFogColor, duskTragedyFogColor, chill * 0.65f);
            Color sunC = Color.Lerp(new Color(0.98f, 0.56f, 0.34f), new Color(0.48f, 0.44f, 0.68f), chill * 0.65f);
            SetAtmosphere(fogC, Mathf.Lerp(0.0045f, 0.0085f, chill), sunC, Mathf.Lerp(0.85f, 0.48f, chill),
                          Color.Lerp(new Color(0.24f, 0.17f, 0.30f), new Color(0.13f, 0.12f, 0.22f), chill),
                          new Color(0.09f, 0.07f, 0.11f));

            // Low dusk sun angle near the horizon!
            if (directionalLight != null)
                directionalLight.transform.rotation = Quaternion.Euler(11f, 215f, 0f);

            if (courtyardWarmKeyLight != null)
                courtyardWarmKeyLight.intensity = Mathf.Lerp(10f, 4.5f, chill);

            if (fadeOverlay != null && fadeImage != null)
            {
                fadeImage.color = Color.black;
                if (t < 0.55f)
                    fadeOverlay.alpha = 1f - SmoothStep(t / 0.55f);
                else if (t > 6.45f)
                    fadeOverlay.alpha = SmoothStep((t - 6.45f) / 0.55f);
                else
                    fadeOverlay.alpha = 0f;
            }

            if (t >= 2.7f && !reactionsTriggered)
            {
                reactionsTriggered = true;
                if (crowdRabbits != null)
                {
                    foreach (var r in crowdRabbits)
                    {
                        if (r != null)
                            r.TriggerCrowdReaction();
                    }
                }
            }

            if (mainCamera != null && act3CamKingReveal != null && act3CamCrowdReaction != null)
            {
                float panT = SmoothStep((t - 2.5f) / 2.0f);
                mainCamera.transform.position = Vector3.Lerp(act3CamKingReveal.position, act3CamCrowdReaction.position, panT);
                mainCamera.transform.rotation = Quaternion.Slerp(act3CamKingReveal.rotation, act3CamCrowdReaction.rotation, panT);
                mainCamera.fieldOfView = Mathf.Lerp(44f, 48f, panT);
            }

            // Update billboard orientation AFTER camera moves so the speech bubble always faces the camera cleanly on frame 1!
            if (kingSpeechBubble != null)
            {
                float pop = SmoothStep((t - 0.75f) / 0.55f);
                kingSpeechBubble.localScale = Vector3.one * pop;
                if (mainCamera != null)
                    kingSpeechBubble.rotation = Quaternion.LookRotation(kingSpeechBubble.position - mainCamera.transform.position, Vector3.up);
            }

            UpdateAct3CrowdEmojiBubbles(t);
        }

        // =====================================================================
        // ACT 4 (30.7s - 46.9s, local t = 0..16.2s): Tight, Punchy Separated Dusk Tragedy Zones + Old King Closing Sigh!
        //   4A (0.0..3.2s):  撞石頭 (Single despairing rabbit slamming head into boulder at SW Zone)
        //   4B (3.2..6.2s):  沮喪 (Brief somber hollow-eyed despair at NW Zone, 61m away)
        //   4C (6.2..11.4s): 追逐並撲倒攻擊 (Chase -> Pounce on Top -> Brief Belly-Up Struggle)
        //   4D (11.4..16.2s): 老國王嘆氣搖頭 (Solemn dusk close-up of Old King sighing & shaking his head -> Fade Out)
        // =====================================================================
        private void UpdateAct4DespairAndMadness(float t)
        {
            SetWorldRoots(dreamOn: false, runwayOn: false, islandOn: true, useDuskSky: true);

            if (cycleDiagramGroup != null) cycleDiagramGroup.alpha = 0f;
            if (runningClockGroup != null) runningClockGroup.alpha = 0f;

            if (!act4Activated)
            {
                act4Activated = true;
                act4PounceStarted = false;
                act4KingSighStarted = false;
                if (act3CrowdRoot != null) act3CrowdRoot.SetActive(false);
                if (act4ChaosRoot != null) act4ChaosRoot.SetActive(true);
                if (act4Actors != null)
                {
                    foreach (var a in act4Actors)
                    {
                        if (a != null && a.gameObject.activeInHierarchy)
                            a.SetMode(a.mode, resetTimer: true);
                    }
                }
            }

            // Crisp, moody late-dusk / twilight lighting across the Rabbit Kingdom islands (dark dusk mood yet clearly readable!)
            SetAtmosphere(duskTragedyFogColor, 0.0075f, new Color(0.76f, 0.56f, 0.68f), 0.82f,
                          new Color(0.32f, 0.28f, 0.42f), new Color(0.16f, 0.14f, 0.20f));
            if (directionalLight != null)
                directionalLight.transform.rotation = Quaternion.Euler(15f, 225f, 0f);
            if (courtyardWarmKeyLight != null)
                courtyardWarmKeyLight.intensity = t >= 11.4f ? 5.2f : 2.2f;

            // Smooth dark dip transitions between 4A -> 4B (3.2s), 4B -> 4C (6.2s), 4C -> 4D (11.4s), and final fade out (15.15..16.2s)
            if (fadeOverlay != null && fadeImage != null)
            {
                fadeImage.color = Color.black;
                float a = 0f;
                if (t < 0.35f)
                    a = 1f - SmoothStep(t / 0.35f);
                else if (t >= 2.95f && t < 3.45f)
                    a = t < 3.20f ? SmoothStep((t - 2.95f) / 0.25f) : (1f - SmoothStep((t - 3.20f) / 0.25f));
                else if (t >= 5.95f && t < 6.45f)
                    a = t < 6.20f ? SmoothStep((t - 5.95f) / 0.25f) : (1f - SmoothStep((t - 6.20f) / 0.25f));
                else if (t >= 11.15f && t < 11.75f)
                    a = t < 11.40f ? SmoothStep((t - 11.15f) / 0.25f) : (1f - SmoothStep((t - 11.40f) / 0.35f));
                else if (t > 15.15f)
                    a = SmoothStep((t - 15.15f) / 1.05f);
                fadeOverlay.alpha = a;
            }

            // Start the Chase -> Pounce -> Belly-Up Struggle timer right when Shot 4C begins (t = 6.2s)!
            if (t >= 6.2f && !act4PounceStarted)
            {
                act4PounceStarted = true;
                if (pounceAttacker != null)
                    pounceAttacker.SetMode(RabbitBehaviorMode.MadPounceAttacker, resetTimer: true);
                if (strugglingVictim != null)
                    strugglingVictim.SetMode(RabbitBehaviorMode.StrugglingVictimBellyUp, resetTimer: true);
            }

            // Transition to Shot 4D: Old King sighing & shaking his head sadly on the dusk stage (t = 11.4s)!
            if (t >= 11.4f && !act4KingSighStarted)
            {
                act4KingSighStarted = true;
                if (act4ChaosRoot != null) act4ChaosRoot.SetActive(false);
                if (act3CrowdRoot != null) act3CrowdRoot.SetActive(true);
                if (kingSpeechBubble != null) kingSpeechBubble.localScale = Vector3.zero;
                HideAct3CrowdEmojiBubbles();

                if (oldKingCourtyardActor == null && act3CrowdRoot != null)
                {
                    Transform kingTr = act3CrowdRoot.transform.Find("OldKing_Courtyard");
                    if (kingTr != null)
                        oldKingCourtyardActor = kingTr.GetComponent<CutsceneRabbitActor>();
                }
                if (oldKingCourtyardActor != null)
                    oldKingCourtyardActor.SetMode(RabbitBehaviorMode.KingSighHeadShake, resetTimer: true);
            }

            if (mainCamera == null) return;

            if (t < 3.2f && act4CamWallBangStart != null && act4CamWallBangClose != null)
            {
                // Shot 4A (3.2s): 撞石頭 — Single despairing rabbit slamming head into boulder at SW clearing!
                float u = SmoothStep(t / 3.2f);
                mainCamera.transform.position = Vector3.Lerp(act4CamWallBangStart.position, act4CamWallBangClose.position, u);
                mainCamera.transform.rotation = Quaternion.Slerp(act4CamWallBangStart.rotation, act4CamWallBangClose.rotation, u);
                mainCamera.fieldOfView = Mathf.Lerp(42f, 34f, u);
            }
            else if (t < 6.2f && act4CamHollowStart != null && act4CamHollowClose != null)
            {
                // Shot 4B (3.0s): 沮喪 — Brief, impactful hollow-eyed despair at NW clearing!
                float u = SmoothStep((t - 3.2f) / 3.0f);
                mainCamera.transform.position = Vector3.Lerp(act4CamHollowStart.position, act4CamHollowClose.position, u);
                mainCamera.transform.rotation = Quaternion.Slerp(act4CamHollowStart.rotation, act4CamHollowClose.rotation, u);
                mainCamera.fieldOfView = Mathf.Lerp(40f, 33f, u);
            }
            else if (t < 11.4f && act4CamMadBiteStart != null && act4CamMadBiteClose != null)
            {
                // Shot 4C (5.2s): 追逐並撲倒攻擊 — Smooth, hop-free tracking keeping BOTH attacker & victim centered in frame!
                float localC = t - 6.2f;
                float catchDur = pounceAttacker != null ? Mathf.Max(0.1f, pounceAttacker.pounceCatchTime) : 2.4f;
                float pounceDur = pounceAttacker != null ? Mathf.Max(0.1f, pounceAttacker.pounceDuration) : 0.42f;
                float camU = SmoothStep((localC - 0.30f) / (catchDur + pounceDur + 0.35f));

                Vector3 camPos = Vector3.Lerp(act4CamMadBiteStart.position, act4CamMadBiteClose.position, camU);
                Terrain ter = Terrain.activeTerrain;
                if (ter != null && ter.gameObject.activeInHierarchy)
                {
                    float groundY = ter.SampleHeight(new Vector3(camPos.x, 0f, camPos.z)) + ter.transform.position.y;
                    camPos.y = Mathf.Max(camPos.y, groundY + 0.95f);
                }
                mainCamera.transform.position = camPos;
                if (pounceAttacker != null && strugglingVictim != null)
                {
                    // Exact hop-free analytical XZ positions matching CutsceneRabbitActor's chase & pounce curves!
                    Vector3 tgt = strugglingVictim.pounceTargetPos;
                    Vector3 aTakeoff = Vector3.Lerp(pounceAttacker.pounceStartPos, tgt, 0.72f);
                    Vector3 aPos = localC < catchDur
                        ? Vector3.Lerp(pounceAttacker.pounceStartPos, aTakeoff, Mathf.Clamp01(localC / catchDur))
                        : Vector3.Lerp(aTakeoff, tgt, SmoothStep((localC - catchDur) / pounceDur));
                    Vector3 vPos = Vector3.Lerp(strugglingVictim.pounceStartPos, tgt, Mathf.Clamp01(localC / catchDur));

                    Vector3 smoothMid = (aPos + vPos) * 0.5f;
                    if (ter != null && ter.gameObject.activeInHierarchy)
                        smoothMid.y = ter.SampleHeight(new Vector3(smoothMid.x, 0f, smoothMid.z)) + ter.transform.position.y;
                    mainCamera.transform.LookAt(smoothMid + Vector3.up * 0.34f, Vector3.up);
                }
                else
                {
                    mainCamera.transform.rotation = Quaternion.Slerp(act4CamMadBiteStart.rotation, act4CamMadBiteClose.rotation, camU);
                }
                mainCamera.fieldOfView = Mathf.Lerp(48f, 36f, camU);
            }
            else if (oldKingCourtyardActor != null)
            {
                // Shot 4D (4.8s): 老國王嘆氣搖頭 — Frontal eye-level dusk close-up on the Royal Stage as Old King sighs & shakes his head sadly
                if (kingSpeechBubble != null) kingSpeechBubble.localScale = Vector3.zero;
                float localD = t - 11.4f;
                float u = SmoothStep(localD / 4.8f);
                Vector3 kp = oldKingCourtyardActor.transform.position;
                Vector3 camStart = kp + new Vector3(0.08f, 0.48f, 1.50f);
                Vector3 camEnd = kp + new Vector3(-0.04f, 0.45f, 1.38f);
                mainCamera.transform.position = Vector3.Lerp(camStart, camEnd, u);
                mainCamera.transform.LookAt(kp + new Vector3(0f, 0.36f, 0.06f), Vector3.up);
                mainCamera.fieldOfView = Mathf.Lerp(35f, 32f, u);
            }
        }

        private void SetActiveStageRunner(int stage, bool syncFromPrevious)
        {
            // Capture outgoing stride normalizedTime so Stage 1 -> Stage 2 continues mid-stride with ZERO reset pop!
            float prevNormTime = 0f;
            if (syncFromPrevious && stage == 2 && stageAdultRunner != null)
            {
                var prevAnim = stageAdultRunner.GetComponentInChildren<Animator>(true);
                if (prevAnim != null && prevAnim.runtimeAnimatorController != null)
                    prevNormTime = prevAnim.GetCurrentAnimatorStateInfo(0).normalizedTime % 1.0f;
            }

            // Stage 0 & 1 both use stageAdultRunner (smooth continuous growth from 0.52 -> 1.00, zero swap pop!)
            // Stage 2 & 3 both use stageSickRunner (smooth continuous collapse onto side, zero swap pop!)
            if (stageBabyRunner != null) stageBabyRunner.SetActive(false);
            if (stageAdultRunner != null) stageAdultRunner.SetActive(stage <= 1);
            if (stageSickRunner != null) stageSickRunner.SetActive(stage >= 2);
            if (stageFallenActor != null) stageFallenActor.SetActive(false);

            if (stage >= 2 && stageSickRunner != null)
            {
                var actor = stageSickRunner.GetComponent<CutsceneRabbitActor>();
                if (actor != null) actor.enabled = false;
                var sickAnim = stageSickRunner.GetComponentInChildren<Animator>(true);
                if (sickAnim != null) sickAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            GameObject active = stage <= 1 ? stageAdultRunner :
                                stage == 2 ? stageSickRunner : stageFallenActor;
            if (active != null)
            {
                var actor = active.GetComponent<CutsceneRabbitActor>();
                if (actor != null)
                {
                    actor.CacheBaseTransform();
                    actor.SetMode(stage == 3 ? RabbitBehaviorMode.FallenStatic : RabbitBehaviorMode.RunningAlongTrack, true);
                }
                if (syncFromPrevious && stage == 2)
                {
                    var nextAnim = active.GetComponentInChildren<Animator>(true);
                    if (nextAnim != null && nextAnim.runtimeAnimatorController != null)
                    {
                        var st = nextAnim.GetCurrentAnimatorStateInfo(0);
                        nextAnim.Play(st.fullPathHash, 0, prevNormTime);
                    }
                }
            }
        }

        private static void ApplyRunnerAnimSpeed(GameObject runner, float spd)
        {
            if (runner == null) return;
            var actor = runner.GetComponent<CutsceneRabbitActor>();
            if (actor != null) actor.animSpeedMultiplier = spd;
            var anim = runner.GetComponentInChildren<Animator>(true);
            if (anim != null) anim.speed = Mathf.Max(0f, spd);
        }

        private void ClearRunnerPropertyBlocks()
        {
            GameObject[] runners = { stageBabyRunner, stageAdultRunner, stageSickRunner, stageFallenActor };
            for (int i = 0; i < runners.Length; i++)
            {
                if (runners[i] == null) continue;
                foreach (var rend in runners[i].GetComponentsInChildren<Renderer>(true))
                {
                    if (rend != null)
                        rend.SetPropertyBlock(null);
                }
            }
        }

        private void SetAtmosphere(Color fogColor, float fogDensity, Color sunColor, float sunIntensity, Color ambSky, Color ambGround)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambSky;
            RenderSettings.ambientEquatorColor = Color.Lerp(ambSky, ambGround, 0.5f);
            RenderSettings.ambientGroundColor = ambGround;

            if (mainCamera != null)
                mainCamera.backgroundColor = fogColor;

            if (directionalLight != null)
            {
                directionalLight.color = sunColor;
                directionalLight.intensity = sunIntensity;
            }
        }

        private static float SmoothStep(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        private void BuildAct3CrowdEmojiBubbles()
        {
            if (crowdRabbits == null || crowdRabbits.Length == 0) return;

            Sprite bubbleSprite = LoadEmojiSprite("CutsceneEmojis/speech_bubble");
            if (bubbleSprite == null) return;

            // Exact 9 reactions requested: 😨 😱 😰 🥹 🥶 😭 🤔 😈 😡
            string[] emojiKeys = new[]
            {
                "emoji_fearful", // 0: 😨
                "emoji_scream",  // 1: 😱
                "emoji_anxious", // 2: 😰
                "emoji_teary",   // 3: 🥹
                "emoji_cold",    // 4: 🥶
                "emoji_cry",     // 5: 😭 (crying action, NO surprised jitter)
                "emoji_think",   // 6: 🤔 (head-tilt thinking action, NO surprised jitter)
                "emoji_devil",   // 7: 😈 (sly sinister crouch/glance)
                "emoji_angry"    // 8: 😡 (angry stomp/lean, NO surprised jitter)
            };
            RabbitBehaviorMode[] emojiBehaviors = new[]
            {
                RabbitBehaviorMode.Shocked,
                RabbitBehaviorMode.Shocked,
                RabbitBehaviorMode.Shocked,
                RabbitBehaviorMode.CrowdTeary,
                RabbitBehaviorMode.Shocked,
                RabbitBehaviorMode.CrowdCrying,
                RabbitBehaviorMode.CrowdThinking,
                RabbitBehaviorMode.CrowdSinister,
                RabbitBehaviorMode.CrowdAngry
            };

            Sprite[] emojiSprites = new Sprite[emojiKeys.Length];
            for (int i = 0; i < emojiKeys.Length; i++)
                emojiSprites[i] = LoadEmojiSprite("CutsceneEmojis/" + emojiKeys[i]);

            var canvasGo = new GameObject("Act3_CrowdEmojiCanvas");
            crowdBubbleCanvas = canvasGo.AddComponent<Canvas>();
            crowdBubbleCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            crowdBubbleCanvas.sortingOrder = 50; // Below black fade overlay so transitions cleanly cover bubbles
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var containerGo = new GameObject("CrowdBubbleContainer", typeof(RectTransform));
            containerGo.transform.SetParent(canvasGo.transform, false);
            crowdBubbleContainer = containerGo.GetComponent<RectTransform>();
            crowdBubbleContainer.anchorMin = Vector2.zero;
            crowdBubbleContainer.anchorMax = Vector2.one;
            crowdBubbleContainer.offsetMin = Vector2.zero;
            crowdBubbleContainer.offsetMax = Vector2.zero;

            // Pick 11 well-spaced rabbits across the 3 rows so all 9 emotions are prominently visible without overcrowding
            int[] selectedIndices = new[] { 1, 2, 3, 4, 5, 7, 8, 9, 10, 14, 15 };
            int[] assignedMoods = new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 5, 8 };

            for (int i = assignedMoods.Length - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                int tmp = assignedMoods[i];
                assignedMoods[i] = assignedMoods[j];
                assignedMoods[j] = tmp;
            }

            var list = new System.Collections.Generic.List<CrowdEmojiBubbleEntry>();
            for (int k = 0; k < selectedIndices.Length; k++)
            {
                int rIdx = selectedIndices[k];
                if (rIdx >= crowdRabbits.Length || crowdRabbits[rIdx] == null) continue;

                int moodIdx = assignedMoods[k % assignedMoods.Length];
                if (emojiSprites[moodIdx] == null) continue;

                // Match each rabbit's reaction behavior strictly to its emoji!
                crowdRabbits[rIdx].reactionModeOnReveal = emojiBehaviors[moodIdx];
                if (crowdRabbits[rIdx].shockBadge != null)
                    crowdRabbits[rIdx].shockBadge.SetActive(false);

                var bObj = new GameObject("Act3MoodBubble_" + rIdx, typeof(RectTransform));
                bObj.transform.SetParent(crowdBubbleContainer, false);
                var bRt = bObj.GetComponent<RectTransform>();
                bRt.anchorMin = new Vector2(0.5f, 0.5f);
                bRt.anchorMax = new Vector2(0.5f, 0.5f);
                bRt.pivot = new Vector2(0.5f, 0f);
                bRt.sizeDelta = new Vector2(114f, 114f);

                var cg = bObj.AddComponent<CanvasGroup>();
                cg.alpha = 0f;

                var bgImg = bObj.AddComponent<Image>();
                bgImg.sprite = bubbleSprite;
                bgImg.preserveAspect = true;
                bgImg.raycastTarget = false;

                var iconObj = new GameObject("Emoji_Icon", typeof(RectTransform));
                iconObj.transform.SetParent(bObj.transform, false);
                var iRt = iconObj.GetComponent<RectTransform>();
                iRt.anchorMin = new Vector2(0.5f, 0.5f);
                iRt.anchorMax = new Vector2(0.5f, 0.5f);
                iRt.anchoredPosition = new Vector2(0f, 10f);
                iRt.sizeDelta = new Vector2(66f, 66f);

                var iconImg = iconObj.AddComponent<Image>();
                iconImg.sprite = emojiSprites[moodIdx];
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;

                bObj.SetActive(false);

                bool isCalm = (moodIdx == 5 || moodIdx == 6 || moodIdx == 8 || moodIdx == 3 || moodIdx == 7);
                list.Add(new CrowdEmojiBubbleEntry
                {
                    rabbitIndex = rIdx,
                    bubbleRt = bRt,
                    group = cg,
                    appearTime = 2.85f + k * 0.14f,
                    bobPhase = k * 1.1f,
                    calmEmotion = isCalm
                });
            }

            crowdEmojiBubbles = list.ToArray();
        }

        private void UpdateAct3CrowdEmojiBubbles(float act3Time)
        {
            if (crowdEmojiBubbles == null || mainCamera == null || crowdBubbleContainer == null) return;

            bool showWindow = (act3Time >= 2.75f && act3Time < 6.95f);
            Rect canvasRect = crowdBubbleContainer.rect;
            float fadeOut = act3Time > 6.35f ? (1f - SmoothStep((act3Time - 6.35f) / 0.50f)) : 1f;

            for (int i = 0; i < crowdEmojiBubbles.Length; i++)
            {
                var entry = crowdEmojiBubbles[i];
                if (entry.bubbleRt == null || entry.rabbitIndex >= crowdRabbits.Length || crowdRabbits[entry.rabbitIndex] == null)
                    continue;

                float dt = act3Time - entry.appearTime;
                if (!showWindow || dt < 0f)
                {
                    if (entry.bubbleRt.gameObject.activeSelf)
                        entry.bubbleRt.gameObject.SetActive(false);
                    continue;
                }

                Vector3 worldAnchor = crowdRabbits[entry.rabbitIndex].transform.position + Vector3.up * 0.66f;
                Vector3 screenPos = mainCamera.WorldToScreenPoint(worldAnchor);
                if (screenPos.z <= 0.1f)
                {
                    if (entry.bubbleRt.gameObject.activeSelf)
                        entry.bubbleRt.gameObject.SetActive(false);
                    continue;
                }

                if (!entry.bubbleRt.gameObject.activeSelf)
                    entry.bubbleRt.gameObject.SetActive(true);

                float nx = (screenPos.x / Mathf.Max(1f, Screen.width)) - 0.5f;
                float ny = (screenPos.y / Mathf.Max(1f, Screen.height)) - 0.5f;
                float bobAmp = entry.calmEmotion ? 3.5f : 6.0f;
                float bobFreq = entry.calmEmotion ? 2.2f : 4.2f;
                float floatBob = Mathf.Sin(act3Time * bobFreq + entry.bobPhase) * bobAmp;
                entry.bubbleRt.anchoredPosition = new Vector2(nx * canvasRect.width, ny * canvasRect.height + floatBob);

                float popU = Mathf.Clamp01(dt / 0.32f);
                float elastic = popU < 1f
                    ? (1f + Mathf.Sin(popU * Mathf.PI) * 0.22f) * SmoothStep(Mathf.Clamp01(popU * 1.4f))
                    : 1f;
                float depthScale = Mathf.Clamp(4.6f / Mathf.Max(1.8f, screenPos.z), 0.65f, 1.12f);
                entry.bubbleRt.localScale = Vector3.one * (elastic * depthScale);
                entry.group.alpha = Mathf.Clamp01(dt / 0.18f) * fadeOut;
            }
        }

        private void HideAct3CrowdEmojiBubbles()
        {
            if (crowdEmojiBubbles == null) return;
            for (int i = 0; i < crowdEmojiBubbles.Length; i++)
            {
                if (crowdEmojiBubbles[i].bubbleRt != null && crowdEmojiBubbles[i].bubbleRt.gameObject.activeSelf)
                    crowdEmojiBubbles[i].bubbleRt.gameObject.SetActive(false);
            }
        }

        private Sprite LoadEmojiSprite(string resourcePath)
        {
            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return null;
            Sprite sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            generatedEmojiSprites.Add(sp);
            return sp;
        }

        private static float SmootherStep(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * x * (x * (x * 6f - 15f) + 10f);
        }
    }
}
