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
        public float totalDuration = 52.1f;

        private bool reactionsTriggered;
        private bool act4Activated;
        private bool act4PounceStarted;
        private int lastMorphStage = -1;
        private float thoughtBubbleBaseY = 1.40f;
        private bool hasCapturedBubbleBaseY;
        private Quaternion directionalLightBaseRot;
        private MaterialPropertyBlock lifecyclePropBlock;
        private static readonly int BaseColorShaderId = Shader.PropertyToID("_BaseColor");

        private readonly Color dreamFogColor = new Color(0.018f, 0.022f, 0.068f, 1f);
        private readonly Color memoryFogColor = new Color(0.016f, 0.020f, 0.062f, 1f);
        private readonly Color duskSpeechFogColor = new Color(0.14f, 0.10f, 0.17f, 1f);
        private readonly Color duskTragedyFogColor = new Color(0.075f, 0.065f, 0.115f, 1f);

        private const float Act1End = 8.0f;
        private const float Act2AEnd = 20.5f;
        private const float Act2BEnd = 28.5f;
        private const float Act3End = 37.5f;

        private bool cutsceneFinished;
        private static bool s_returnToInfiniteStairsForStory;
        private static string s_returnSceneName = "InfiniteStairsScene";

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

            lifecyclePropBlock = new MaterialPropertyBlock();
            currentTime = 0f;
            reactionsTriggered = false;
            act4Activated = false;
            act4PounceStarted = false;
            cutsceneFinished = false;
            lastMorphStage = -1;

            if (thoughtBubbleRoot != null)
            {
                thoughtBubbleBaseY = thoughtBubbleRoot.localPosition.y;
                hasCapturedBubbleBaseY = true;
                thoughtBubbleRoot.localScale = Vector3.zero;
            }
            if (kingSpeechBubble != null) kingSpeechBubble.localScale = Vector3.zero;
            if (cycleDiagramGroup != null) cycleDiagramGroup.alpha = 0f;
            if (runningClockGroup != null) runningClockGroup.alpha = 0f;
            if (act3CrowdRoot != null) act3CrowdRoot.SetActive(true);
            if (act4ChaosRoot != null) act4ChaosRoot.SetActive(false);

            SetActiveStageRunner(0, syncFromPrevious: false);
            EvaluateAtTime(0f);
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
                UpdateAct1Dream(t);
            else if (t < Act2AEnd)
                UpdateAct2ARunningCycle(t - Act1End);
            else if (t < Act2BEnd)
                UpdateAct2BCycleDiagram(t - Act2AEnd);
            else if (t < Act3End)
                UpdateAct3Revelation(t - Act2BEnd);
            else
                UpdateAct4DespairAndMadness(t - Act3End);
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
        // ACT 1 (0s - 8s): Boundless Armillary Cosmic Floor in Starry River -> Old King -> Thought Bubble -> Zoom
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
                if (t < 1.3f)
                {
                    fadeImage.color = new Color(0.84f, 0.91f, 1.0f, 1f);
                    fadeOverlay.alpha = 1f - SmoothStep(t / 1.3f);
                }
                else if (t > 7.1f)
                {
                    fadeImage.color = new Color(0.86f, 0.93f, 1.0f, 1f);
                    fadeOverlay.alpha = SmoothStep((t - 7.1f) / 0.9f);
                }
                else
                {
                    fadeOverlay.alpha = 0f;
                }
            }

            float zoomT = SmoothStep((t - 4.6f) / 2.7f);

            if (thoughtTrailSpheres != null)
            {
                float trailFadeOut = 1f - SmoothStep((t - 4.7f) / 1.1f);
                for (int i = 0; i < thoughtTrailSpheres.Length; i++)
                {
                    if (thoughtTrailSpheres[i] == null) continue;
                    float startT = 1.9f + i * 0.36f;
                    float s = SmoothStep((t - startT) / 0.42f) * trailFadeOut;
                    float baseR = 0.045f + i * 0.023f;
                    thoughtTrailSpheres[i].localScale = Vector3.one * (baseR * s);
                }
            }

            if (thoughtBubbleRoot != null)
            {
                if (!hasCapturedBubbleBaseY)
                {
                    thoughtBubbleBaseY = thoughtBubbleRoot.localPosition.y;
                    hasCapturedBubbleBaseY = true;
                }
                float bScale = SmoothStep((t - 2.9f) / 0.85f);
                float bob = Mathf.Sin(t * 2.1f) * 0.020f * (1f - zoomT);
                thoughtBubbleRoot.localScale = Vector3.one * bScale;
                Vector3 p = thoughtBubbleRoot.localPosition;
                thoughtBubbleRoot.localPosition = new Vector3(p.x, thoughtBubbleBaseY + bob, p.z);
            }

            if (mainCamera != null && dreamCamStart != null && dreamCamBubbleZoom != null)
            {
                Vector3 bubbleCenter = (thoughtBubbleRoot != null) ? thoughtBubbleRoot.position : dreamCamBubbleZoom.position + Vector3.forward * 0.52f;
                Vector3 startPos = dreamCamStart.position;
                if (zoomT < 0.01f)
                    startPos.x += Mathf.Sin(t * 0.55f) * 0.05f;
                Vector3 endPos = bubbleCenter + new Vector3(0f, 0f, -0.52f);
                Vector3 camPos = Vector3.Lerp(startPos, endPos, zoomT);

                Vector3 startLook = dreamCamStart.position + dreamCamStart.forward * 2.9f;
                float aimT = SmoothStep(Mathf.Clamp01(zoomT * 1.6f));
                Vector3 lookTarget = Vector3.Lerp(startLook, bubbleCenter, aimT);

                mainCamera.transform.position = camPos;
                mainCamera.transform.LookAt(lookTarget, Vector3.up);
                mainCamera.fieldOfView = Mathf.Lerp(45f, 32f, zoomT);
            }

            if (thoughtBubbleRoot != null && mainCamera != null)
            {
                thoughtBubbleRoot.rotation = Quaternion.LookRotation(thoughtBubbleRoot.position - mainCamera.transform.position, Vector3.up);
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

            // Smooth C1-continuous progress curve across 0..10.0s so velocity NEVER snaps between stages!
            float distProgress;
            int stage;
            float displayMinutes;
            float currentAnimSpeed;

            if (t < 6.4f)
            {
                // Stage 0/1 unified smooth healthy growth run (0..3.2s Baby -> 3.2..6.4s Adult on same seamless stride!)
                distProgress = Mathf.Lerp(0.0f, 0.66f, t / 6.4f);
                stage = (t < 3.2f) ? 0 : 1;
                displayMinutes = (t < 3.2f)
                    ? Mathf.Lerp(0f, 3f, t / 3.2f)
                    : Mathf.Lerp(3f, 15f, (t - 3.2f) / 3.2f);
                currentAnimSpeed = (t < 3.2f) ? Mathf.Lerp(1.22f, 1.08f, t / 3.2f) : Mathf.Lerp(1.08f, 0.92f, (t - 3.2f) / 3.2f);
            }
            else if (t < 9.9f)
            {
                // Stage 2: Aging/Sick runner smoothly decelerates from matching velocity down to a gentle halt at t = 9.9s
                float u = (t - 6.4f) / 3.5f;
                float decel = 1f - Mathf.Pow(1f - u, 1.85f);
                distProgress = Mathf.Lerp(0.66f, 0.94f, decel);
                stage = 2;
                displayMinutes = Mathf.Lerp(15f, 20f, u);
                // Smoothly slow gait as rabbit grows weary & comes to a stop before collapsing
                currentAnimSpeed = Mathf.Lerp(0.92f, 0.14f, SmoothStep(u));
            }
            else
            {
                distProgress = 0.94f;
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
                // Keep Stage 0 & 1 on stageAdultRunner (growing smoothly 0.52 -> 1.00) so there is ZERO swap pop at 3:00!
                bool needsSwap = (prevStage < 0) || (stage == 2 && prevStage < 2) || (stage == 3 && prevStage < 3);
                if (needsSwap)
                    SetActiveStageRunner(stage, syncFromPrevious: prevStage >= 0);

                if (morphRippleParticles != null && stage > 0)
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
                // Smooth organic growth from baby (0.52) to full adult (1.00) across 0.4s -> 4.2s
                float growU = SmoothStep((t - 0.4f) / 3.8f);
                stageAdultRunner.transform.localScale = Vector3.one * Mathf.Lerp(0.52f, 1.00f, growU);
                ApplyRunnerAnimSpeed(stageAdultRunner, currentAnimSpeed);

                // Pre-fade coat tint subtly across t=5.4..6.4s toward the muted aging tone for an invisible Stage 1 -> 2 handoff!
                float preFade = SmoothStep((t - 5.4f) / 1.0f);
                ApplyRunnerColorTint(stageAdultRunner, Color.Lerp(Color.white, new Color(0.92f, 0.92f, 0.93f, 1f), preFade));
            }
            else if (stage == 2 && stageSickRunner != null)
            {
                // Gentle weary slump into collapse across the final 0.7s (t = 9.2..9.9s) so handoff to Stage 3 Fallen is buttery smooth!
                float slumpU = SmoothStep((t - 9.2f) / 0.7f);
                Quaternion slumpRot = runRot * Quaternion.Euler(slumpU * 10f, 0f, slumpU * 28f);
                stageSickRunner.transform.SetPositionAndRotation(runnerPos + Vector3.down * (slumpU * 0.04f), slumpRot);
                stageSickRunner.transform.localScale = Vector3.one;
                ApplyRunnerAnimSpeed(stageSickRunner, currentAnimSpeed);
            }
            else if (stage == 3 && stageFallenActor != null)
            {
                // Settle softly in place at the exact same heading (NO sudden +25° yaw jump!)
                float settleU = SmoothStep((t - 9.9f) / 0.55f);
                stageFallenActor.transform.position = runnerPos;
                stageFallenActor.transform.rotation = runRot * Quaternion.Euler(0f, Mathf.Lerp(0f, 8f, settleU), 0f);
                stageFallenActor.transform.localScale = Vector3.one * Mathf.Lerp(0.97f, 1.0f, settleU);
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
                    float holdU = SmoothStep((t - 9.9f) / 2.2f);
                    camOffset = Vector3.Lerp(camOffset, side * 1.48f + runDir * 0.12f + Vector3.up * 0.92f, holdU);
                }
                mainCamera.transform.position = runnerPos + camOffset;
                mainCamera.transform.LookAt(runnerPos + Vector3.up * 0.26f);
                mainCamera.fieldOfView = 42f;
            }
        }

        // =====================================================================
        // ACT 2B (20.5s - 28.5s, local t = 0..8s): Clean Cycle Ring
        // =====================================================================
        private void UpdateAct2BCycleDiagram(float t)
        {
            SetWorldRoots(dreamOn: false, runwayOn: true, islandOn: false, useDuskSky: false);

            if (runningClockGroup != null) runningClockGroup.alpha = 1f - SmoothStep(t / 0.4f);

            if (cycleDiagramGroup != null)
            {
                float fadeIn = SmoothStep(t / 0.65f);
                float fadeOut = t > 7.2f ? (1f - SmoothStep((t - 7.2f) / 0.8f)) : 1f;
                cycleDiagramGroup.alpha = fadeIn * fadeOut;
            }

            float[] nodeTimes = { 0.35f, 1.55f, 2.75f, 3.95f };
            float[] arrowTimes = { 1.05f, 2.25f, 3.45f, 5.00f };

            if (cycleNodes != null)
            {
                for (int i = 0; i < cycleNodes.Length; i++)
                {
                    if (cycleNodes[i] == null) continue;
                    float appear = SmoothStep((t - nodeTimes[i]) / 0.48f);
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
                    float a = SmoothStep((t - arrowTimes[i]) / 0.45f);
                    if (i == 3)
                        cycleArrows[i].color = new Color(0.98f, 0.44f, 0.32f, a);
                    else
                        cycleArrows[i].color = new Color(0.68f, 0.84f, 1.0f, a * 0.90f);
                }
            }

            if (fadeOverlay != null && fadeImage != null)
            {
                fadeImage.color = Color.black;
                fadeOverlay.alpha = t > 7.3f ? SmoothStep((t - 7.3f) / 0.7f) : 0f;
            }
        }

        // =====================================================================
        // ACT 3 (28.5s - 37.5s, local t = 0..9s): Old King Speech on Dusk Rabbit Kingdom Ceremony Island (Island_1)!
        // =====================================================================
        private void UpdateAct3Revelation(float t)
        {
            SetWorldRoots(dreamOn: false, runwayOn: false, islandOn: true, useDuskSky: true);

            if (cycleDiagramGroup != null) cycleDiagramGroup.alpha = 0f;
            if (runningClockGroup != null) runningClockGroup.alpha = 0f;
            if (act3CrowdRoot != null && !act3CrowdRoot.activeSelf) act3CrowdRoot.SetActive(true);
            if (act4ChaosRoot != null && act4ChaosRoot.activeSelf) act4ChaosRoot.SetActive(false);

            // Dusk approaching night ("黃昏接近晚上"): warm low sunset amber fading into deep twilight indigo!
            float chill = SmoothStep((t - 5.8f) / 3.0f);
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
                if (t < 0.7f)
                    fadeOverlay.alpha = 1f - SmoothStep(t / 0.7f);
                else if (t > 8.4f)
                    fadeOverlay.alpha = SmoothStep((t - 8.4f) / 0.6f);
                else
                    fadeOverlay.alpha = 0f;
            }

            if (t >= 3.2f && !reactionsTriggered)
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
                float panT = SmoothStep((t - 2.9f) / 2.6f);
                mainCamera.transform.position = Vector3.Lerp(act3CamKingReveal.position, act3CamCrowdReaction.position, panT);
                mainCamera.transform.rotation = Quaternion.Slerp(act3CamKingReveal.rotation, act3CamCrowdReaction.rotation, panT);
                mainCamera.fieldOfView = Mathf.Lerp(44f, 48f, panT);
            }

            // Update billboard orientation AFTER camera moves so the speech bubble always faces the camera cleanly on frame 1!
            if (kingSpeechBubble != null)
            {
                float pop = SmoothStep((t - 1.1f) / 0.65f);
                kingSpeechBubble.localScale = Vector3.one * pop;
                if (mainCamera != null)
                    kingSpeechBubble.rotation = Quaternion.LookRotation(kingSpeechBubble.position - mainCamera.transform.position, Vector3.up);
            }
        }

        // =====================================================================
        // ACT 4 (37.5s - 52.1s, local t = 0..14.6s): Tight, Punchy Separated Dusk Tragedy Zones!
        //   4A (0.0..4.4s):  撞石頭 (Single despairing rabbit slamming head into boulder at SW Zone)
        //   4B (4.4..8.2s):  沮喪 (Brief somber hollow-eyed despair at NW Zone, 61m away)
        //   4C (8.2..14.6s): 追逐並撲倒攻擊 (Chase -> Pounce on Top -> Brief Belly-Up Struggle -> Fade Out, no separate chase shot!)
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
                courtyardWarmKeyLight.intensity = 2.2f;

            // Smooth dark dip transitions between 4A -> 4B (4.4s), 4B -> 4C (8.2s), and final fade out (13.4..14.6s)
            if (fadeOverlay != null && fadeImage != null)
            {
                fadeImage.color = Color.black;
                float a = 0f;
                if (t < 0.45f)
                    a = 1f - SmoothStep(t / 0.45f);
                else if (t >= 4.10f && t < 4.70f)
                    a = t < 4.40f ? SmoothStep((t - 4.10f) / 0.30f) : (1f - SmoothStep((t - 4.40f) / 0.30f));
                else if (t >= 7.90f && t < 8.50f)
                    a = t < 8.20f ? SmoothStep((t - 7.90f) / 0.30f) : (1f - SmoothStep((t - 8.20f) / 0.30f));
                else if (t > 13.45f)
                    a = SmoothStep((t - 13.45f) / 1.05f);
                fadeOverlay.alpha = a;
            }

            // Start the Chase -> Pounce -> Belly-Up Struggle timer right when Shot 4C begins (t = 8.2s)!
            if (t >= 8.2f && !act4PounceStarted)
            {
                act4PounceStarted = true;
                if (pounceAttacker != null)
                    pounceAttacker.SetMode(RabbitBehaviorMode.MadPounceAttacker, resetTimer: true);
                if (strugglingVictim != null)
                    strugglingVictim.SetMode(RabbitBehaviorMode.StrugglingVictimBellyUp, resetTimer: true);
            }

            if (mainCamera == null) return;

            if (t < 4.4f && act4CamWallBangStart != null && act4CamWallBangClose != null)
            {
                // Shot 4A (4.4s): 撞石頭 — Single despairing rabbit slamming head into boulder at SW clearing!
                float u = SmoothStep(t / 4.4f);
                mainCamera.transform.position = Vector3.Lerp(act4CamWallBangStart.position, act4CamWallBangClose.position, u);
                mainCamera.transform.rotation = Quaternion.Slerp(act4CamWallBangStart.rotation, act4CamWallBangClose.rotation, u);
                mainCamera.fieldOfView = Mathf.Lerp(42f, 34f, u);
            }
            else if (t < 8.2f && act4CamHollowStart != null && act4CamHollowClose != null)
            {
                // Shot 4B (3.8s): 沮喪 — Brief, impactful hollow-eyed despair at NW clearing!
                float u = SmoothStep((t - 4.4f) / 3.8f);
                mainCamera.transform.position = Vector3.Lerp(act4CamHollowStart.position, act4CamHollowClose.position, u);
                mainCamera.transform.rotation = Quaternion.Slerp(act4CamHollowStart.rotation, act4CamHollowClose.rotation, u);
                mainCamera.fieldOfView = Mathf.Lerp(40f, 33f, u);
            }
            else if (act4CamMadBiteStart != null && act4CamMadBiteClose != null)
            {
                // Shot 4C (6.4s): 追逐並撲倒攻擊 — Follows the chase, then pushes in for the pounce & brief belly-up struggle!
                float localC = t - 8.2f;
                float u = SmoothStep(localC / 4.0f);
                mainCamera.transform.position = Vector3.Lerp(act4CamMadBiteStart.position, act4CamMadBiteClose.position, u);
                if (pounceAttacker != null && strugglingVictim != null)
                {
                    Vector3 focusPt = Vector3.Lerp(
                        (pounceAttacker.transform.position + strugglingVictim.transform.position) * 0.5f + Vector3.up * 0.30f,
                        strugglingVictim.pounceTargetPos + Vector3.up * 0.34f,
                        SmoothStep((localC - 1.9f) / 1.4f));
                    mainCamera.transform.LookAt(focusPt, Vector3.up);
                }
                else
                {
                    mainCamera.transform.rotation = Quaternion.Slerp(act4CamMadBiteStart.rotation, act4CamMadBiteClose.rotation, u);
                }
                mainCamera.fieldOfView = Mathf.Lerp(44f, 33f, u);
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
            if (stageBabyRunner != null) stageBabyRunner.SetActive(false);
            if (stageAdultRunner != null) stageAdultRunner.SetActive(stage <= 1);
            if (stageSickRunner != null) stageSickRunner.SetActive(stage == 2);
            if (stageFallenActor != null) stageFallenActor.SetActive(stage == 3);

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
            if (anim != null) anim.speed = Mathf.Max(0.05f, spd);
        }

        private void ApplyRunnerColorTint(GameObject runner, Color tint)
        {
            if (runner == null) return;
            if (lifecyclePropBlock == null) lifecyclePropBlock = new MaterialPropertyBlock();
            var rend = runner.GetComponentInChildren<Renderer>(true);
            if (rend != null)
            {
                rend.GetPropertyBlock(lifecyclePropBlock);
                lifecyclePropBlock.SetColor(BaseColorShaderId, tint);
                rend.SetPropertyBlock(lifecyclePropBlock);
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
    }
}
