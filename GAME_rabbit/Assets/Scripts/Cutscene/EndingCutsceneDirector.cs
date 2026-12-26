using UnityEngine;
using UnityEngine.UI;

namespace MiniProject.Cutscene
{
    /// <summary>
    /// Master cutscene director for Ending_OldKing_Cutscene.unity:
    ///   Act 1 (0s - 8s):     Dream/Subspace Starfield -> Old King -> Smooth Thought Bubble -> Zoom In
    ///   Act 2A (8s - 20s):   Rabbit Life-Cycle Running Morph (Baby 0:00 -> Adult 3:00 -> Sick 15:00 -> Fallen 20:00) with fine stardust
    ///   Act 2B (20s - 28s):  Clean Endless Cycle Ring (4 Thumbnails + 0:00 / 3:00 / 15:00 / 20:00, NO text subtitle, distinct color ONLY on 20:00 -> 0:00 arrow)
    ///   Act 3 (28s - 36s):   Old King's Refined Speech Bubble -> Colorful Diverse Crowd with mixed reactions (shocked / whispering / stunned)
    ///   Act 4 (36s - 56s):   Bleak Grey Despair -> 4A: Hollow-Eyed Moving & Lying-Twitching Close-Up -> 4B: Wall-Banging Close-Up -> 4C: Red-Eyed Frenzied Chases
    /// </summary>
    public class EndingCutsceneDirector : MonoBehaviour
    {
        [Header("Main Camera & Lighting")]
        public Camera mainCamera;
        public Light directionalLight;

        [Header("Act 1: Dream Subspace & Old King")]
        public Transform dreamCamStart;
        public Transform dreamCamBubbleZoom;
        public Transform oldKingDream;
        public Transform thoughtBubbleRoot;
        public Transform[] thoughtTrailSpheres;

        [Header("Act 2A: Running Life-Cycle Morph")]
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

        [Header("Act 3: Old King Revelation to Kingdom Crowd")]
        public Transform act3CamKingReveal;
        public Transform act3CamCrowdReaction;
        public Transform kingSpeechBubble;
        public CutsceneRabbitActor[] crowdRabbits;
        public Light courtyardWarmKeyLight;

        [Header("Act 4: Bleak Despair, Wall-Banging Close-Up, Red-Eyed Bite Close-Up & Madness")]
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

        [Header("Playback Controls")]
        public bool autoPlay = true;
        public float currentTime = 0f;
        public float totalDuration = 59.5f;

        private bool reactionsTriggered;
        private bool act4Activated;
        private int lastMorphStage = -1;
        private float thoughtBubbleBaseY = 1.40f;
        private bool hasCapturedBubbleBaseY;

        private readonly Color dreamFogColor = new Color(0.03f, 0.035f, 0.11f, 1f);
        private readonly Color memoryFogColor = new Color(0.025f, 0.03f, 0.095f, 1f);
        private readonly Color plazaWarmFogColor = new Color(0.14f, 0.12f, 0.15f, 1f);
        private readonly Color despairBleakFogColor = new Color(0.065f, 0.07f, 0.08f, 1f);

        private void Start()
        {
            if (mainCamera == null)
                mainCamera = Camera.main;

            currentTime = 0f;
            reactionsTriggered = false;
            act4Activated = false;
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

            SetActiveStageRunner(0);
            EvaluateAtTime(0f);
        }

        private void Update()
        {
            if (WasEscapePressed())
            {
                if (currentTime < totalDuration - 0.05f)
                {
                    currentTime = totalDuration;
                    EvaluateAtTime(currentTime);
                }
                else
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene("TitleScene");
                }
                return;
            }

            if (!autoPlay) return;
            currentTime = Mathf.Min(totalDuration, currentTime + Time.deltaTime);
            EvaluateAtTime(currentTime);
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
            if (t < 8.0f)
                UpdateAct1Dream(t);
            else if (t < 20.0f)
                UpdateAct2ARunningCycle(t - 8.0f);
            else if (t < 28.0f)
                UpdateAct2BCycleDiagram(t - 20.0f);
            else if (t < 36.0f)
                UpdateAct3Revelation(t - 28.0f);
            else
                UpdateAct4DespairAndMadness(t - 36.0f);
        }

        // =====================================================================
        // ACT 1 (0s - 8s): Dream Starfield -> Old King -> Smooth Thought Bubble -> Zoom In
        // =====================================================================
        private void UpdateAct1Dream(float t)
        {
            SetAtmosphere(dreamFogColor, 0.024f, new Color(0.55f, 0.64f, 0.96f), 0.72f,
                          new Color(0.13f, 0.12f, 0.26f), new Color(0.05f, 0.04f, 0.10f));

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
                // Smoothly damp out vertical bob during zoom-in so circle stays rock-steady at exact screen center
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

                // Lock camera aim onto exact circle center early in the zoom so the circle stays dead-center!
                Vector3 startLook = dreamCamStart.position + dreamCamStart.forward * 2.9f;
                float aimT = SmoothStep(Mathf.Clamp01(zoomT * 1.6f));
                Vector3 lookTarget = Vector3.Lerp(startLook, bubbleCenter, aimT);

                mainCamera.transform.position = camPos;
                mainCamera.transform.LookAt(lookTarget, Vector3.up);
                mainCamera.fieldOfView = Mathf.Lerp(45f, 32f, zoomT);
            }

            // Update billboard orientation AFTER camera moves so the diagram is always 100% square & centered with zero 1-frame lag
            if (thoughtBubbleRoot != null && mainCamera != null)
            {
                thoughtBubbleRoot.rotation = Quaternion.LookRotation(thoughtBubbleRoot.position - mainCamera.transform.position, Vector3.up);
            }
        }

        // =====================================================================
        // ACT 2A (8s - 20s, local t = 0..12s): Running Life-Cycle Smooth Morph + Fine Particles
        // =====================================================================
        private void UpdateAct2ARunningCycle(float t)
        {
            // Deep cosmic starfield atmosphere matching Act 1's dream sky so background stars shine crisply!
            SetAtmosphere(memoryFogColor, 0.011f, new Color(0.75f, 0.82f, 1.0f), 0.92f,
                          new Color(0.16f, 0.19f, 0.32f), new Color(0.06f, 0.07f, 0.14f));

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

            float distProgress;
            int stage;
            float displayMinutes;

            if (t < 3.2f)
            {
                float u = t / 3.2f;
                distProgress = Mathf.Lerp(0.0f, 0.28f, u);
                stage = 0;
                displayMinutes = Mathf.Lerp(0f, 3f, u);
            }
            else if (t < 6.8f)
            {
                float u = (t - 3.2f) / 3.6f;
                distProgress = Mathf.Lerp(0.28f, 0.68f, u);
                stage = 1;
                displayMinutes = Mathf.Lerp(3f, 15f, u);
            }
            else if (t < 9.8f)
            {
                float u = (t - 6.8f) / 3.0f;
                float decel = 1f - (1f - u) * (1f - u);
                distProgress = Mathf.Lerp(0.68f, 0.94f, decel);
                stage = 2;
                displayMinutes = Mathf.Lerp(15f, 20f, u);
            }
            else
            {
                distProgress = 0.95f;
                stage = 3;
                displayMinutes = 20f;
            }

            Vector3 runnerPos = Vector3.Lerp(runwayStart.position, runwayEnd.position, distProgress);
            Vector3 runDir = (runwayEnd.position - runwayStart.position).normalized;
            Quaternion runRot = Quaternion.LookRotation(runDir, Vector3.up);

            if (stage != lastMorphStage)
            {
                lastMorphStage = stage;
                SetActiveStageRunner(stage);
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

            if (stage == 0 && stageBabyRunner != null)
            {
                stageBabyRunner.transform.SetPositionAndRotation(runnerPos, runRot);
                float growU = SmoothStep((t - 2.3f) / 0.9f);
                stageBabyRunner.transform.localScale = Vector3.one * Mathf.Lerp(0.50f, 0.82f, growU);
            }
            else if (stage == 1 && stageAdultRunner != null)
            {
                stageAdultRunner.transform.SetPositionAndRotation(runnerPos, runRot);
                float settleU = SmoothStep((t - 3.2f) / 0.45f);
                stageAdultRunner.transform.localScale = Vector3.one * Mathf.Lerp(0.84f, 1.0f, settleU);
            }
            else if (stage == 2 && stageSickRunner != null)
            {
                stageSickRunner.transform.SetPositionAndRotation(runnerPos, runRot);
                stageSickRunner.transform.localScale = Vector3.one;
            }
            else if (stage == 3 && stageFallenActor != null)
            {
                float fallT = SmoothStep((t - 9.8f) / 0.65f);
                stageFallenActor.transform.position = runnerPos;
                stageFallenActor.transform.rotation = runRot * Quaternion.Euler(0f, 25f, 0f);
                stageFallenActor.transform.localScale = Vector3.one * Mathf.Lerp(0.95f, 1.0f, fallT);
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
                    float holdU = SmoothStep((t - 9.8f) / 2.2f);
                    camOffset = Vector3.Lerp(camOffset, side * 1.45f + runDir * 0.1f + Vector3.up * 0.95f, holdU);
                }
                mainCamera.transform.position = runnerPos + camOffset;
                mainCamera.transform.LookAt(runnerPos + Vector3.up * 0.26f);
                mainCamera.fieldOfView = 42f;
            }
        }

        // =====================================================================
        // ACT 2B (20s - 28s, local t = 0..8s): Clean Cycle Ring (NO subtitle, NO yellow enlarging ring, distinct color ONLY on 20:00 -> 0:00 arrow!)
        // =====================================================================
        private void UpdateAct2BCycleDiagram(float t)
        {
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
                    cycleNodes[i].localScale = Vector3.one * appear; // Uniform clean scale — no enlarging yellow circle!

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
                    // ONLY the Death (20:00) -> Baby (0:00) arrow (index 3) uses a distinct warm coral-crimson color!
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
        // ACT 3 (28s - 36s, local t = 0..8s): Old King Speech Bubble -> Diverse Crowd Reactions (Whispering / Shocked / Stunned)
        // =====================================================================
        private void UpdateAct3Revelation(float t)
        {
            if (cycleDiagramGroup != null) cycleDiagramGroup.alpha = 0f;
            if (runningClockGroup != null) runningClockGroup.alpha = 0f;
            if (act3CrowdRoot != null && !act3CrowdRoot.activeSelf) act3CrowdRoot.SetActive(true);
            if (act4ChaosRoot != null && act4ChaosRoot.activeSelf) act4ChaosRoot.SetActive(false);

            float chill = SmoothStep((t - 5.5f) / 2.5f);
            Color fogC = Color.Lerp(plazaWarmFogColor, despairBleakFogColor, chill * 0.5f);
            Color sunC = Color.Lerp(new Color(1.0f, 0.90f, 0.76f), new Color(0.62f, 0.68f, 0.82f), chill * 0.6f);
            SetAtmosphere(fogC, Mathf.Lerp(0.012f, 0.022f, chill), sunC, Mathf.Lerp(1.15f, 0.75f, chill),
                          Color.Lerp(new Color(0.32f, 0.28f, 0.26f), new Color(0.16f, 0.18f, 0.24f), chill),
                          new Color(0.10f, 0.09f, 0.11f));

            if (courtyardWarmKeyLight != null)
                courtyardWarmKeyLight.intensity = Mathf.Lerp(18f, 6f, chill);

            if (fadeOverlay != null && fadeImage != null)
            {
                fadeImage.color = Color.black;
                fadeOverlay.alpha = t < 0.6f ? (1f - SmoothStep(t / 0.6f)) : 0f;
            }

            if (kingSpeechBubble != null)
            {
                float pop = SmoothStep((t - 1.1f) / 0.65f);
                kingSpeechBubble.localScale = Vector3.one * pop;
                if (mainCamera != null)
                    kingSpeechBubble.rotation = Quaternion.LookRotation(kingSpeechBubble.position - mainCamera.transform.position, Vector3.up);
            }

            // Trigger diverse crowd reactions (some whisper in pairs, some jump shocked with "!", some freeze stunned!)
            if (t >= 3.0f && !reactionsTriggered)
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
                float panT = SmoothStep((t - 2.7f) / 2.2f);
                mainCamera.transform.position = Vector3.Lerp(act3CamKingReveal.position, act3CamCrowdReaction.position, panT);
                mainCamera.transform.rotation = Quaternion.Slerp(act3CamKingReveal.rotation, act3CamCrowdReaction.rotation, panT);
                mainCamera.fieldOfView = Mathf.Lerp(45f, 40f, panT);
            }
        }

        // =====================================================================
        // ACT 4 (36s - 56s, local t = 0..20s):
        //   4A (0..6s):   Hollow-eyed moving & lying-twitching rabbits close-up
        //   4B (6..12s):  Dedicated Wall-Banging despair close-up!
        //   4C (12..20s): Sweeping reveal of red-eyed frenzied chases & madness
        // =====================================================================
        private void UpdateAct4DespairAndMadness(float t)
        {
            if (cycleDiagramGroup != null) cycleDiagramGroup.alpha = 0f;
            if (runningClockGroup != null) runningClockGroup.alpha = 0f;

            if (!act4Activated)
            {
                act4Activated = true;
                if (act3CrowdRoot != null) act3CrowdRoot.SetActive(false);
                if (act4ChaosRoot != null) act4ChaosRoot.SetActive(true);
                if (act4Actors != null)
                {
                    foreach (var a in act4Actors)
                    {
                        if (a != null)
                            a.SetMode(a.mode, resetTimer: true);
                    }
                }
            }

            SetAtmosphere(despairBleakFogColor, 0.032f, new Color(0.45f, 0.48f, 0.54f), 0.52f,
                          new Color(0.12f, 0.13f, 0.15f), new Color(0.04f, 0.045f, 0.055f));

            if (courtyardWarmKeyLight != null)
                courtyardWarmKeyLight.intensity = 1.4f;

            if (fadeOverlay != null && fadeImage != null)
            {
                fadeImage.color = Color.black;
                if (t < 0.5f)
                    fadeOverlay.alpha = 1f - SmoothStep(t / 0.5f);
                else if (t > 22.5f)
                    fadeOverlay.alpha = SmoothStep((t - 22.5f) / 1.0f);
                else
                    fadeOverlay.alpha = 0f;
            }

            if (mainCamera == null) return;

            if (t < 6.0f && act4CamHollowStart != null && act4CamHollowClose != null)
            {
                // Shot 4A: Close-up on hollow grey-white-eyed lying-twitching & slowly walking rabbits!
                float u = SmoothStep(t / 6.0f);
                mainCamera.transform.position = Vector3.Lerp(act4CamHollowStart.position, act4CamHollowClose.position, u);
                mainCamera.transform.rotation = Quaternion.Slerp(act4CamHollowStart.rotation, act4CamHollowClose.rotation, u);
                mainCamera.fieldOfView = Mathf.Lerp(40f, 33f, u);
            }
            else if (t < 11.8f && act4CamWallBangStart != null && act4CamWallBangClose != null)
            {
                // Shot 4B: Dedicated close-up on the rigged wall-banging despairing rabbits!
                float u = SmoothStep((t - 6.0f) / 5.8f);
                mainCamera.transform.position = Vector3.Lerp(act4CamWallBangStart.position, act4CamWallBangClose.position, u);
                mainCamera.transform.rotation = Quaternion.Slerp(act4CamWallBangStart.rotation, act4CamWallBangClose.rotation, u);
                mainCamera.fieldOfView = Mathf.Lerp(40f, 34f, u);
            }
            else if (t < 16.6f && act4CamMadBiteStart != null && act4CamMadBiteClose != null)
            {
                // Shot 4C-1: Dramatic close-up of red-eyed rabbit snarling & snapping its jaws trying to bite!
                float u = SmoothStep((t - 11.8f) / 4.8f);
                mainCamera.transform.position = Vector3.Lerp(act4CamMadBiteStart.position, act4CamMadBiteClose.position, u);
                mainCamera.transform.rotation = Quaternion.Slerp(act4CamMadBiteStart.rotation, act4CamMadBiteClose.rotation, u);
                mainCamera.fieldOfView = Mathf.Lerp(36f, 28f, u);
            }
            else if (act4CamChaosStart != null && act4CamChaosPan != null)
            {
                // Shot 4C-2: Sweeping courtyard reveal of red-eyed frenzied chases + wall-bangers!
                float u = SmoothStep((t - 16.6f) / 6.9f);
                mainCamera.transform.position = Vector3.Lerp(act4CamChaosStart.position, act4CamChaosPan.position, u);
                mainCamera.transform.rotation = Quaternion.Slerp(act4CamChaosStart.rotation, act4CamChaosPan.rotation, u);
                mainCamera.fieldOfView = Mathf.Lerp(46f, 50f, u);
            }
        }

        private void SetActiveStageRunner(int stage)
        {
            if (stageBabyRunner != null) stageBabyRunner.SetActive(stage == 0);
            if (stageAdultRunner != null) stageAdultRunner.SetActive(stage == 1);
            if (stageSickRunner != null) stageSickRunner.SetActive(stage == 2);
            if (stageFallenActor != null) stageFallenActor.SetActive(stage == 3);

            GameObject active = stage == 0 ? stageBabyRunner :
                                stage == 1 ? stageAdultRunner :
                                stage == 2 ? stageSickRunner : stageFallenActor;
            if (active != null)
            {
                var actor = active.GetComponent<CutsceneRabbitActor>();
                if (actor != null)
                {
                    actor.CacheBaseTransform();
                    actor.SetMode(stage == 3 ? RabbitBehaviorMode.FallenStatic : RabbitBehaviorMode.RunningAlongTrack, true);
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
    }
}
