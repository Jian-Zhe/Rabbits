using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace MiniProject.Cutscene
{
    /// <summary>
    /// Act 3 King Speech Cutscene (Assets/Scenes/Ending_KingSpeech_Cutscene.unity):
    /// Takes place directly on the synced Rabbit Kingdom Central Island plaza (matching RabbitKingdom_Night.unity).
    /// 1. (0.0  - 4.5s)  Open-air gaze at the golden crown on the ornate pedestal near Portal; subtitle: 「這次肯定會不一樣。」
    /// 2. (4.5  - 9.5s)  Protagonist puts on the crown and holds the microphone ready.
    /// 3. (9.5  - 14.8s) Sweeping aerial shot over the real Rabbit Kingdom sea & Ceremony Island with 24 rabbits gathered.
    /// 4. (14.8 - 18.1s) Clip-free step-by-step climb up the left stairway onto the Royal Stage (banner naturally visible behind).
    /// 5. (18.1 - 23.4s) Protagonist raises microphone & delivers an expressive animated speech while the crowd cheers.
    /// 6. (23.4 - 29.2s) Crowd reaction shot with staggered floating emoji mood bubbles.
    /// 7. (29.2 - 31.0s) Soft fade out and transition seamlessly into Ending_MeadowRace_Cutscene.
    /// Press [Esc] to skip directly to the next scene, or [R] to replay.
    /// </summary>
    public class KingSpeechCutsceneDirector : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private Camera mainCamera;
        [SerializeField] private string nextSceneName = "Ending_MeadowRace_Cutscene";

        [Header("Audio")]
        [SerializeField] private AudioClip endingMusicClip;
        [Range(0f, 1f)] [SerializeField] private float endingMusicVolume = 0.75f;

        [Header("Set A — Backstage Crown & Hero")]
        [SerializeField] private Transform backstageCrown;
        [SerializeField] private Transform backstageHero;
        [SerializeField] private HeroRabbitExpressionController backstageHeroExpr;
        [SerializeField] private Transform backstageHeroCrown;
        [SerializeField] private Transform backstageHeroMic;

        [Header("Set B — Rabbit Kingdom Island Plaza & Stage Hero")]
        [SerializeField] private Transform stageHero;
        [SerializeField] private HeroRabbitExpressionController stageHeroExpr;
        [SerializeField] private Transform stageHeroCrown;
        [SerializeField] private Transform stageHeroMic;
        [SerializeField] private Transform podiumBannerTarget;
        [SerializeField] private Transform[] crowdRabbits;

        [Header("Stage Positions (Synced with RabbitKingdom_RoyalStage)")]
        [SerializeField] private Vector3 stageHeroStartPos = new Vector3(19.45f, 43.15f, -16.20f);
        [SerializeField] private Vector3 stageHeroStandPos = new Vector3(22.00f, 43.555f, -16.06f);

        private Vector3 backstageCrownRestLocalPos;
        private Vector3 stageHeroMicRestLocalPos;
        private Vector3 currentMicClearanceOffset;
        private bool hasStageMicRestPos;
        private Vector3 backstageHeroBasePos;
        private float backstageHeroBaseYaw = 90f;
        private Transform tableCrownSpinPivot;
        private Vector3 tableCrownHoverCenter;
        private Animator backstageHeroAnimator;
        private Animator stageHeroAnimator;

        // Right arm (holds microphone)
        private Transform backstageFrontHipR;
        private Transform backstageFrontKneeR;
        private Transform backstageFrontAnkleR;
        private Transform stageFrontRumpR;
        private Transform stageFrontHipR;
        private Transform stageFrontKneeR;
        private Transform stageFrontAnkleR;

        // Expressive speaking bones & animated mouth visual on Stage Hero
        private Transform stageChestBone;
        private Transform stageNeckBone;
        private Transform stageHeadBone;
        private Transform stageNoseBone;
        private Transform stageEarLBone;
        private Transform stageEarL1Bone;
        private Transform stageEarRBone;
        private Transform stageEarR1Bone;
        private Transform stageFrontRumpL;
        private Transform stageFrontHipL;
        private Transform stageFrontKneeL;
        private Transform speechMouthRoot;
        private Transform speechMouthInner;
        private Transform speechMouthTongue;

        private float backstageArmRaise;
        private float stageArmRaise;
        private float speechIntensity;
        private float speechTime;
        private bool stageHeroWasAirborne;

        // Crowd animation & mood bubble state
        private Vector3[] crowdBasePos;
        private Quaternion[] crowdBaseRot;
        private Animator[] crowdAnimators;
        private Transform[] crowdChestBones;
        private Transform[] crowdNeckBones;
        private Transform[] crowdHeadBones;
        private Transform[] crowdEarLBones;
        private Transform[] crowdEarRBones;
        private bool[] crowdWasAirborne;
        private float[] crowdLastJumpTime;
        private bool[] crowdIsThoughtful;
        private int headTiltThoughtfulRabbitIndex = -1;
        private float headTiltStartTime = CrowdReactionStart + 0.5f;

        private struct CrowdBubbleEntry
        {
            public int rabbitIndex;
            public RectTransform bubbleRt;
            public CanvasGroup group;
            public float appearTime;
            public float bobPhase;
        }

        private CrowdBubbleEntry[] crowdBubbles;
        private RectTransform bubbleContainer;
        private System.Collections.Generic.List<Sprite> generatedBubbleSprites = new System.Collections.Generic.List<Sprite>();

        private bool sceneLoadStarted;
        private float elapsed;

        private Canvas overlayCanvas;
        private Image fadeImage;
        private CanvasGroup subtitleGroup;
        private Text subtitleText;
        private Font uiFont;

        private const float StageClimbStart = 14.8f;
        private const float SpeechStart = 18.1f;
        private const float CrowdReactionStart = 23.4f;
        private const float FadeOutStart = 29.2f;
        private const float TotalDuration = 31.0f;

        // Exact stage origin derived from stageHeroStandPos (StandPos = stageOrigin + (0, 0.605, 0.14))
        private Vector3 StageOrigin => new Vector3(stageHeroStandPos.x, stageHeroStandPos.y - 0.605f, stageHeroStandPos.z - 0.14f);

        private void Awake()
        {
            if (mainCamera == null) mainCamera = Camera.main;

            if (backstageHero != null)
            {
                backstageHeroBasePos = backstageHero.position;
                backstageHeroBaseYaw = backstageHero.eulerAngles.y;
                backstageHeroAnimator = backstageHero.GetComponentInChildren<Animator>(true);
                backstageFrontHipR = FindChildByName(backstageHero, "frontHip_R_015");
                backstageFrontKneeR = FindChildByName(backstageHero, "frontKnee_R_00");
                backstageFrontAnkleR = FindChildByName(backstageHero, "frontAnkle_R_016");
                if (backstageHeroExpr == null)
                    backstageHeroExpr = backstageHero.GetComponentInChildren<HeroRabbitExpressionController>(true);
            }
            if (stageHero != null)
            {
                stageHeroAnimator = stageHero.GetComponentInChildren<Animator>(true);
                stageFrontRumpR = FindChildByName(stageHero, "frontRump_R_014");
                stageFrontHipR = FindChildByName(stageHero, "frontHip_R_015");
                stageFrontKneeR = FindChildByName(stageHero, "frontKnee_R_00");
                stageFrontAnkleR = FindChildByName(stageHero, "frontAnkle_R_016");
                stageChestBone = FindChildByName(stageHero, "Chest_M_013");
                stageNeckBone = FindChildByName(stageHero, "Neck_M_019");
                stageHeadBone = FindChildByName(stageHero, "Head_M_020");
                stageNoseBone = FindChildByName(stageHero, "Nose_M_021");
                stageEarLBone = FindChildByName(stageHero, "Ear_L_028");
                stageEarL1Bone = FindChildByName(stageHero, "Ear1_L_029");
                stageEarRBone = FindChildByName(stageHero, "Ear_R_023");
                stageEarR1Bone = FindChildByName(stageHero, "Ear1_R_024");
                stageFrontRumpL = FindChildByName(stageHero, "frontRump_L_032");
                stageFrontHipL = FindChildByName(stageHero, "frontHip_L_033");
                stageFrontKneeL = FindChildByName(stageHero, "frontKnee_L_034");
                if (stageHeroExpr == null)
                    stageHeroExpr = stageHero.GetComponentInChildren<HeroRabbitExpressionController>(true);

                BuildAnimatedSpeechMouth();
            }

            if (backstageHeroCrown != null)
                backstageCrownRestLocalPos = backstageHeroCrown.localPosition;
            if (stageHeroMic != null)
            {
                stageHeroMicRestLocalPos = stageHeroMic.localPosition;
                hasStageMicRestPos = true;
            }

            SetupCenteredHoverCrown();

            if (crowdRabbits != null)
            {
                int n = crowdRabbits.Length;
                crowdBasePos = new Vector3[n];
                crowdBaseRot = new Quaternion[n];
                crowdAnimators = new Animator[n];
                crowdChestBones = new Transform[n];
                crowdNeckBones = new Transform[n];
                crowdHeadBones = new Transform[n];
                crowdEarLBones = new Transform[n];
                crowdEarRBones = new Transform[n];
                crowdWasAirborne = new bool[n];
                crowdLastJumpTime = new float[n];
                crowdIsThoughtful = new bool[n];
                for (int i = 0; i < n; i++)
                {
                    crowdLastJumpTime[i] = -10f;
                    if (crowdRabbits[i] == null) continue;
                    crowdBasePos[i] = crowdRabbits[i].position;
                    crowdBaseRot[i] = crowdRabbits[i].rotation;
                    crowdAnimators[i] = crowdRabbits[i].GetComponentInChildren<Animator>(true);
                    crowdChestBones[i] = FindChildByName(crowdRabbits[i], "Chest_M_013");
                    crowdNeckBones[i] = FindChildByName(crowdRabbits[i], "Neck_M_019");
                    crowdHeadBones[i] = FindChildByName(crowdRabbits[i], "Head_M_020");
                    crowdEarLBones[i] = FindChildByName(crowdRabbits[i], "Ear_L_028");
                    crowdEarRBones[i] = FindChildByName(crowdRabbits[i], "Ear_R_023");
                    if (crowdAnimators[i] != null)
                    {
                        crowdAnimators[i].cullingMode = AnimatorCullingMode.AlwaysAnimate;
                        crowdAnimators[i].speed = 0.9f + (i % 3) * 0.08f;
                        SetAnimatorState(crowdAnimators[i], 0f, false, true, 0f, false);
                    }
                }
            }

            uiFont = LoadChineseFriendlyFont();
            BuildOverlayUI();
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = false;
            ResetTimeline();
            Act3EndingMusicPlayer.EnsurePlaying(endingMusicClip, endingMusicVolume, 1.0f, restartIfSameClip: false);
        }

        private void OnDestroy()
        {
            if (overlayCanvas != null)
                Destroy(overlayCanvas.gameObject);
            if (speechMouthRoot != null)
                Destroy(speechMouthRoot.gameObject);
            for (int i = 0; i < generatedBubbleSprites.Count; i++)
            {
                if (generatedBubbleSprites[i] != null)
                    Destroy(generatedBubbleSprites[i]);
            }
            generatedBubbleSprites.Clear();
        }

        private void BuildAnimatedSpeechMouth()
        {
            if (stageHeadBone == null) return;

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            Material mouthMat = new Material(litShader);
            mouthMat.SetColor("_BaseColor", new Color(0.30f, 0.08f, 0.12f, 1f));
            if (mouthMat.HasProperty("_Smoothness")) mouthMat.SetFloat("_Smoothness", 0.10f);

            Material tongueMat = new Material(litShader);
            tongueMat.SetColor("_BaseColor", new Color(0.92f, 0.48f, 0.54f, 1f));
            if (tongueMat.HasProperty("_Smoothness")) tongueMat.SetFloat("_Smoothness", 0.15f);

            // Parent directly to Head_M_020 on its exact symmetry plane (localZ == 0.000)
            // so the mouth is MATHEMATICALLY GUARANTEED to stay dead-center regardless of head nods, yaw, or tilt!
            var rootObj = new GameObject("Hero_SpeechMouth_Visual");
            speechMouthRoot = rootObj.transform;
            speechMouthRoot.SetParent(stageHeadBone, false);

            // Measured Head_M_020 local axes: HeroFwd = (-0.590, 0.807, 0), HeroUp = (-0.807, -0.590, 0), lossyScale = 2.631
            Vector3 fwdLocal = new Vector3(-0.590f, 0.807f, 0f).normalized;
            Vector3 upLocal = new Vector3(-0.807f, -0.590f, 0f).normalized;
            Vector3 noseLocal = new Vector3(-0.0267f, 0.0467f, 0f);
            float invScale = 1f / Mathf.Max(0.1f, stageHeadBone.lossyScale.x);

            // Positioned dead-center (localZ = 0) and EMBEDDED FLUSH into the curved snout surface (zero forward protrusion!)
            // so there is ZERO parallax drift when the rabbit turns left or right while speaking!
            speechMouthRoot.localPosition = noseLocal + fwdLocal * (-0.003f * invScale) - upLocal * (0.036f * invScale);
            speechMouthRoot.localRotation = Quaternion.LookRotation(fwdLocal, upLocal);

            var innerObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            innerObj.name = "Mouth_Cavity";
            Destroy(innerObj.GetComponent<Collider>());
            innerObj.transform.SetParent(speechMouthRoot, false);
            innerObj.transform.localPosition = Vector3.zero;
            innerObj.transform.localScale = new Vector3(0.030f * invScale, 0.028f * invScale, 0.026f * invScale);
            var r1 = innerObj.GetComponent<Renderer>();
            r1.sharedMaterial = mouthMat;
            r1.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            speechMouthInner = innerObj.transform;

            var tongueObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            tongueObj.name = "Mouth_Tongue";
            Destroy(tongueObj.GetComponent<Collider>());
            tongueObj.transform.SetParent(speechMouthRoot, false);
            tongueObj.transform.localPosition = new Vector3(0f, -0.006f * invScale, 0.005f * invScale);
            tongueObj.transform.localScale = new Vector3(0.019f * invScale, 0.011f * invScale, 0.018f * invScale);
            var r2 = tongueObj.GetComponent<Renderer>();
            r2.sharedMaterial = tongueMat;
            r2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            speechMouthTongue = tongueObj.transform;

            rootObj.SetActive(false);
        }

        private void Update()
        {
            if (sceneLoadStarted) return;

            if (WasEscapePressed())
            {
                LoadNextScene();
                return;
            }

            if (WasReplayPressed())
            {
                ResetTimeline();
                Act3EndingMusicPlayer.EnsurePlaying(endingMusicClip, endingMusicVolume, 0.4f, restartIfSameClip: true);
                return;
            }

            elapsed = Mathf.Min(elapsed + Time.deltaTime, TotalDuration);
            UpdateBackstage(elapsed);
            UpdatePlazaAndStage(elapsed);
            UpdateCamera(elapsed);
            UpdateOverlay(elapsed);

            if (elapsed >= TotalDuration - 0.02f)
            {
                LoadNextScene();
            }
        }

        private void LateUpdate()
        {
            if (stageHeroMic != null && hasStageMicRestPos)
                stageHeroMic.localPosition = stageHeroMicRestLocalPos;

            ApplyMicArmPose(backstageHero, backstageFrontHipR, backstageFrontKneeR, backstageFrontAnkleR, backstageArmRaise);
            ApplyMicArmPose(stageHero, stageFrontHipR, stageFrontKneeR, stageFrontAnkleR, stageArmRaise);
            ApplyStageHeroSpeakingMotion();
            EnforceMicClearanceFromMouth();
            ApplyThoughtfulCrowdHeadTilt(elapsed);
        }

        private void ApplyThoughtfulCrowdHeadTilt(float t)
        {
            if (headTiltThoughtfulRabbitIndex < 0 || crowdRabbits == null || headTiltThoughtfulRabbitIndex >= crowdRabbits.Length)
                return;

            Transform rt = crowdRabbits[headTiltThoughtfulRabbitIndex];
            if (rt == null || !rt.gameObject.activeInHierarchy) return;
            if (t < headTiltStartTime) return;

            // Single smooth pensive head tilt (0 -> 1 over 0.42s) and HOLD in the tilted pose to highlight deep thought!
            float u = Smooth01((t - headTiltStartTime) / 0.42f);
            Vector3 fAxis = rt.forward;
            Vector3 rAxis = rt.right;

            if (crowdChestBones != null && crowdChestBones[headTiltThoughtfulRabbitIndex] != null)
            {
                RotateBoneWorld(crowdChestBones[headTiltThoughtfulRabbitIndex], fAxis, 6f * u);
            }
            if (crowdNeckBones != null && crowdNeckBones[headTiltThoughtfulRabbitIndex] != null)
            {
                RotateBoneWorld(crowdNeckBones[headTiltThoughtfulRabbitIndex], fAxis, 15f * u);
                RotateBoneWorld(crowdNeckBones[headTiltThoughtfulRabbitIndex], rAxis, -3.5f * u);
            }
            if (crowdHeadBones != null && crowdHeadBones[headTiltThoughtfulRabbitIndex] != null)
            {
                RotateBoneWorld(crowdHeadBones[headTiltThoughtfulRabbitIndex], fAxis, 25f * u);
                RotateBoneWorld(crowdHeadBones[headTiltThoughtfulRabbitIndex], rAxis, -4.0f * u);
            }
            // Subtle asymmetric ear lean with gravity so the head-tilt silhouette reads super clearly even from wide shots!
            if (crowdEarLBones != null && crowdEarLBones[headTiltThoughtfulRabbitIndex] != null)
                RotateBoneWorld(crowdEarLBones[headTiltThoughtfulRabbitIndex], fAxis, 16f * u);
            if (crowdEarRBones != null && crowdEarRBones[headTiltThoughtfulRabbitIndex] != null)
                RotateBoneWorld(crowdEarRBones[headTiltThoughtfulRabbitIndex], fAxis, 10f * u);
        }

        private void EnforceMicClearanceFromMouth()
        {
            if (stageHeroMic == null || stageHero == null || stageHeadBone == null || stageNoseBone == null) return;
            if (!stageHero.gameObject.activeInHierarchy) return;

            // Smooth activation weight (ZERO hard threshold jump!)
            float activeWeight = Smooth01((stageArmRaise - 0.35f) / 0.60f);

            Vector3 targetPush = Vector3.zero;
            if (activeWeight > 0.001f)
            {
                Vector3 headFwd = stageNoseBone.position - stageHeadBone.position;
                headFwd = headFwd.sqrMagnitude > 0.0001f ? headFwd.normalized : stageHero.forward;
                Vector3 mouthCenter = stageNoseBone.position - stageHero.up * 0.030f;

                Vector3 micCenter = stageHeroMic.position;
                var micRend = stageHeroMic.GetComponentInChildren<Renderer>();
                if (micRend != null) micCenter = micRend.bounds.center;

                // Gentle, tight safety clearance only if mic actually approaches the muzzle — capped so mic stays naturally gripped in paw!
                const float minDistFromMouth = 0.105f;
                Vector3 delta = micCenter - mouthCenter;
                float dist = delta.magnitude;
                if (dist < minDistFromMouth)
                {
                    Vector3 pushDir = (dist > 0.001f) ? Vector3.Lerp(delta / dist, headFwd, 0.60f).normalized : headFwd;
                    targetPush += pushDir * (minDistFromMouth - dist);
                }

                float fwdProj = Vector3.Dot((micCenter + targetPush) - mouthCenter, headFwd);
                const float minForwardClearance = 0.055f;
                if (fwdProj < minForwardClearance)
                {
                    targetPush += headFwd * (minForwardClearance - fwdProj);
                }

                // Cap maximum grip slide so the mic never visibly detaches from the paw, weighted smoothly by activeWeight
                targetPush = Vector3.ClampMagnitude(targetPush, 0.040f) * activeWeight;
            }

            // Smooth exponential damping across frames so there is NEVER a sudden snap or pop!
            float blend = 1f - Mathf.Exp(-10f * Time.deltaTime);
            currentMicClearanceOffset = Vector3.Lerp(currentMicClearanceOffset, targetPush, blend);

            if (currentMicClearanceOffset.sqrMagnitude > 0.0000001f)
                stageHeroMic.position += currentMicClearanceOffset;
        }

        public void ResetTimeline()
        {
            elapsed = 0f;
            sceneLoadStarted = false;
            stageHeroWasAirborne = false;
            speechIntensity = 0f;
            speechTime = 0f;
            currentMicClearanceOffset = Vector3.zero;

            if (crowdLastJumpTime != null)
            {
                for (int i = 0; i < crowdLastJumpTime.Length; i++)
                {
                    crowdLastJumpTime[i] = -10f;
                    crowdWasAirborne[i] = false;
                }
            }

            if (backstageHeroExpr != null)
            {
                backstageHeroExpr.SetShortTail(true);
                backstageHeroExpr.SetExpression(HeroExpression.Neutral, 0f, immediate: true);
            }
            if (stageHeroExpr != null)
            {
                stageHeroExpr.SetShortTail(true);
                stageHeroExpr.SetExpression(HeroExpression.Smile, 45f, immediate: true);
            }

            UpdateBackstage(0f);
            UpdatePlazaAndStage(0f);
            UpdateCamera(0f);
            UpdateOverlay(0f);
        }

        private void SetupCenteredHoverCrown()
        {
            if (backstageCrown == null) return;

            // Force crown completely flat/level first so we measure its true level geometric bounds center
            backstageCrown.rotation = Quaternion.identity;

            Renderer[] rends = backstageCrown.GetComponentsInChildren<Renderer>(true);
            Bounds crownBounds = new Bounds(backstageCrown.position, Vector3.one * 0.16f);
            bool hasBounds = false;
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                if (!hasBounds) { crownBounds = rends[i].bounds; hasBounds = true; }
                else crownBounds.Encapsulate(rends[i].bounds);
            }
            Vector3 pivotToVisualCenter = crownBounds.center - backstageCrown.position;

            // Find the ornate pedestal & cushion center so the crown hovers dead-center right above it!
            Vector3 targetHoverCenter = crownBounds.center + Vector3.up * 0.12f;
            Transform setAParent = backstageCrown.parent;
            if (setAParent != null)
            {
                Transform ped = setAParent.Find("Cutscene_OrnateCrownPedestal");
                if (ped != null)
                {
                    Transform cushion = ped.Find("Velvet_Cushion");
                    float cushionTopY = ped.position.y + 1.05f;
                    if (cushion != null)
                    {
                        var cr = cushion.GetComponent<Renderer>();
                        if (cr != null) cushionTopY = cr.bounds.max.y;
                    }
                    // Hover cleanly 13cm above the crimson velvet cushion, dead-center over pedestal XZ!
                    targetHoverCenter = new Vector3(
                        ped.position.x,
                        cushionTopY + 0.13f + crownBounds.extents.y,
                        ped.position.z);
                }
            }

            tableCrownHoverCenter = targetHoverCenter;

            // Create a clean runtime pivot at the crown's exact visual geometric center
            var pivotObj = new GameObject("Backstage_Crown_CenterPivot");
            tableCrownSpinPivot = pivotObj.transform;
            if (setAParent != null) tableCrownSpinPivot.SetParent(setAParent, true);
            tableCrownSpinPivot.position = targetHoverCenter;
            tableCrownSpinPivot.rotation = Quaternion.identity;
            tableCrownSpinPivot.localScale = Vector3.one;

            // Attach crown so its exact visual center sits at (0,0,0) of tableCrownSpinPivot -> pure in-place center spin!
            backstageCrown.SetParent(tableCrownSpinPivot, true);
            backstageCrown.position = targetHoverCenter - pivotToVisualCenter;
            backstageCrown.rotation = Quaternion.identity;
        }

        private void UpdateBackstage(float t)
        {
            Transform crownTarget = tableCrownSpinPivot != null ? tableCrownSpinPivot : backstageCrown;
            if (crownTarget != null)
            {
                bool showTableCrown = t < 4.5f;
                if (crownTarget.gameObject.activeSelf != showTableCrown)
                    crownTarget.gameObject.SetActive(showTableCrown);
                if (showTableCrown)
                {
                    // Completely flat/level gentle hover & smooth pure center-axis spin directly over the pedestal!
                    float bob = Mathf.Sin(t * 2.1f) * 0.018f;
                    if (tableCrownSpinPivot != null)
                    {
                        tableCrownSpinPivot.position = tableCrownHoverCenter + Vector3.up * bob;
                        tableCrownSpinPivot.rotation = Quaternion.Euler(0f, t * 28f, 0f);
                    }
                    else
                    {
                        crownTarget.rotation = Quaternion.Euler(0f, t * 28f, 0f);
                    }
                }
            }

            if (backstageHero == null) return;

            bool showHero = t >= 4.5f;
            if (backstageHero.gameObject.activeSelf != showHero)
                backstageHero.gameObject.SetActive(showHero);

            if (!showHero)
            {
                backstageArmRaise = 0f;
                return;
            }

            SetAnimatorState(backstageHeroAnimator, 0f, false, true, 0f, false);

            // Beat 2 (4.5 - 9.5s): Crown lowers onto head, paw raises mic into ready pose, proud nod & slight turn
            float crownU = Smooth01((t - 4.7f) / 1.45f);
            if (backstageHeroCrown != null)
            {
                Vector3 lifted = backstageCrownRestLocalPos + Vector3.up * 0.36f;
                backstageHeroCrown.localPosition = Vector3.Lerp(lifted, backstageCrownRestLocalPos, crownU);
                backstageHeroCrown.gameObject.SetActive(t >= 4.4f);
            }

            backstageArmRaise = Smooth01((t - 6.2f) / 1.25f);

            if (backstageHeroExpr != null)
            {
                backstageHeroExpr.SetShortTail(true);
                float smileW = Smooth01((t - 5.6f) / 1.2f) * 42f;
                backstageHeroExpr.frustratedWeight = 0f;
                backstageHeroExpr.confusedWeight = 0f;
                backstageHeroExpr.smileWeight = smileW;
                backstageHeroExpr.ApplyExpressionState(immediate: false);
            }

            float nod = (t >= 6.0f && t <= 7.0f) ? Mathf.Sin(((t - 6.0f) / 1.0f) * Mathf.PI) * 7.5f : 0f;
            float turnY = backstageHeroBaseYaw + Smooth01((t - 7.8f) / 1.6f) * -28f;
            float breath = Mathf.Sin(t * 2.4f) * 0.008f;
            backstageHero.position = backstageHeroBasePos + Vector3.up * breath;
            backstageHero.rotation = Quaternion.Euler(nod, turnY, 0f);
        }

        private void UpdatePlazaAndStage(float t)
        {
            // Animate the 24 Rabbit Kingdom crowd rabbits with real Idle & cheering Jump animations!
            if (crowdRabbits != null && crowdBasePos != null)
            {
                for (int i = 0; i < crowdRabbits.Length; i++)
                {
                    var rt = crowdRabbits[i];
                    if (rt == null) continue;

                    float ph = i * 0.93f;
                    float yOff = 0f;
                    float vertVel = 0f;
                    bool grounded = true;
                    bool triggerJump = false;
                    bool thoughtful = crowdIsThoughtful != null && i < crowdIsThoughtful.Length && crowdIsThoughtful[i];
                    // Thoughtful (🤔/🧐) rabbits stay calmly grounded and still after the speech (ZERO jumping, ZERO restless rocking!)
                    float sway = thoughtful
                        ? (t < CrowdReactionStart ? Mathf.Sin(t * 1.1f + ph) * 2.5f : Mathf.Lerp(Mathf.Sin(CrowdReactionStart * 1.1f + ph) * 2.5f, 0f, Smooth01((t - CrowdReactionStart) / 0.5f)))
                        : Mathf.Sin(t * 1.9f + ph) * 4.5f;

                    // Cheering real-Jump bursts when the new King climbs the stage, speaks, and during the Crowd Reaction beat!
                    // Thoughtful (🤔/🧐) rabbits NEVER jump!
                    bool cheerWindow = (t >= StageClimbStart + 0.4f && t <= FadeOutStart + 0.8f) && !thoughtful;
                    if (cheerWindow && (i % 2 == 0 || t >= SpeechStart + 1.6f))
                    {
                        float period = (t >= CrowdReactionStart) ? (1.35f + (i % 4) * 0.28f) : (1.65f + (i % 4) * 0.35f);
                        float cycle = (t - (StageClimbStart + 0.4f) + ph * 0.6f) % period;
                        const float hopDur = 0.50f;
                        if (cycle < hopDur)
                        {
                            float ju = cycle / hopDur;
                            float h = 0.28f + (i % 3) * 0.05f;
                            yOff = 4f * ju * (1f - ju) * h;
                            vertVel = (1f - 2f * ju) * 3.0f;
                            grounded = false;
                            if (!crowdWasAirborne[i] && t - crowdLastJumpTime[i] > 0.45f)
                            {
                                triggerJump = true;
                                crowdLastJumpTime[i] = t;
                            }
                        }
                    }

                    crowdWasAirborne[i] = !grounded;
                    rt.position = crowdBasePos[i] + Vector3.up * yOff;
                    rt.rotation = crowdBaseRot[i] * Quaternion.Euler(0f, sway, 0f);

                    if (crowdAnimators != null && crowdAnimators[i] != null)
                        SetAnimatorState(crowdAnimators[i], 0f, false, grounded, vertVel, triggerJump);
                }
            }

            if (stageHero == null) return;

            Vector3 origin = StageOrigin;
            // Exact step waypoints matching PF_RabbitKingdom_RoyalStage geometry (ZERO clipping!)
            // Step 1 top = origin.y + 0.19, Step 2 top = origin.y + 0.37, Dais Top = origin.y + 0.605
            Vector3 wp0 = stageHeroStartPos;                                            // Ground beside left stairs (-2.55)
            Vector3 wp1 = new Vector3(origin.x - 1.97f, origin.y + 0.19f, origin.z);    // Center of Step 1 tread
            Vector3 wp2 = new Vector3(origin.x - 1.42f, origin.y + 0.37f, origin.z);    // Center of Step 2 tread
            Vector3 wp3 = new Vector3(origin.x - 0.80f, origin.y + 0.605f, origin.z);   // Clear onto Dais_TopDeck
            Vector3 wp4 = stageHeroStandPos;                                            // Center podium behind mic

            if (t < StageClimbStart)
            {
                // Waiting respectfully at the foot of the left stairway facing the stairs (+X = yaw 90)
                stageHero.position = wp0;
                stageHero.rotation = Quaternion.Euler(0f, 90f, 0f);
                SetAnimatorState(stageHeroAnimator, 0f, false, true, 0f, false);
                stageArmRaise = 0.68f;
                speechIntensity = 0f;
                stageHeroWasAirborne = false;
            }
            else if (t < SpeechStart)
            {
                // Beat 4a: Clip-free step-by-step climb up the left stairway onto the Royal Stage!
                float climbT = t - StageClimbStart; // 3.3s total
                Vector3 pos;
                float yaw = 90f;
                float pitch = 0f;
                float speedNorm = 0.85f;
                bool isGrounded = true;
                float vertVel = 0f;
                bool trigJump = false;

                if (climbT < 0.62f)
                {
                    // Step onto Step 1 (with clean arc clearing front edge)
                    float u = Smooth01(climbT / 0.62f);
                    pos = Vector3.Lerp(wp0, wp1, u);
                    float arc = 4f * u * (1f - u) * 0.08f;
                    pos.y = Mathf.Max(wp0.y, wp1.y) * u + wp0.y * (1f - u) + arc;
                    pitch = -6f * (1f - u);
                }
                else if (climbT < 1.32f)
                {
                    // Clean upward step onto Step 2 (riser +0.18m cleared cleanly!)
                    float u = (climbT - 0.62f) / 0.70f;
                    float eu = Smooth01(u);
                    pos = Vector3.Lerp(wp1, wp2, eu);
                    // Rapid height rise first so paws clear the riser BEFORE moving forward over the edge
                    float hU = Smooth01(Mathf.Clamp01(u * 1.45f));
                    pos.y = Mathf.Lerp(wp1.y, wp2.y, hU) + 4f * u * (1f - u) * 0.11f;
                    pitch = Mathf.Lerp(-9f, 3f, u);
                    if (u > 0.10f && u < 0.82f)
                    {
                        isGrounded = false;
                        vertVel = (1f - 2f * u) * 1.8f;
                    }
                }
                else if (climbT < 2.08f)
                {
                    // Clean upward step onto Dais_TopDeck (riser +0.235m cleared cleanly!)
                    float u = (climbT - 1.32f) / 0.76f;
                    float eu = Smooth01(u);
                    pos = Vector3.Lerp(wp2, wp3, eu);
                    float hU = Smooth01(Mathf.Clamp01(u * 1.45f));
                    pos.y = Mathf.Lerp(wp2.y, wp3.y, hU) + 4f * u * (1f - u) * 0.13f;
                    pitch = Mathf.Lerp(-10f, 3f, u);
                    if (u > 0.08f && u < 0.82f)
                    {
                        isGrounded = false;
                        vertVel = (1f - 2f * u) * 2.1f;
                        if (!stageHeroWasAirborne) trigJump = true;
                    }
                }
                else
                {
                    // Smooth royal walk across Dais_TopDeck to center podium & turn to face crowd (+Z = yaw 0)
                    float u = Smooth01((climbT - 2.08f) / 1.22f);
                    pos = Vector3.Lerp(wp3, wp4, u);
                    pos.y = wp4.y;
                    yaw = Mathf.LerpAngle(90f, 0f, Smooth01((u - 0.18f) / 0.82f));
                    speedNorm = u < 0.85f ? 0.80f : Mathf.Lerp(0.80f, 0f, (u - 0.85f) / 0.15f);
                }

                stageHeroWasAirborne = !isGrounded;
                stageHero.position = pos;
                stageHero.rotation = Quaternion.Euler(pitch, yaw, 0f);
                if (stageHeroAnimator != null) stageHeroAnimator.speed = 1.05f;
                SetAnimatorState(stageHeroAnimator, speedNorm, false, isGrounded, vertVel, trigJump);
                // Hold the mic neatly raised at chest level while climbing stairs so it NEVER clips into steps, risers, or carpet!
                stageArmRaise = 0.72f;
                speechIntensity = 0f;
            }
            else
            {
                // Beat 4b: Raise microphone smoothly from climb carry height (0.72) -> speaking height (1.00) with ZERO jump!
                float sElapsed = t - SpeechStart;
                float raiseU = Smooth01(sElapsed / 1.15f);
                stageArmRaise = Mathf.Lerp(0.72f, 1.0f, raiseU);
                speechIntensity = Smooth01((sElapsed - 0.65f) / 0.85f);
                speechTime = Mathf.Max(0f, sElapsed - 0.65f);

                // Synchronized crowd-scanning cadence so body, head & right-hand microphone move naturally together!
                float talkPulse = EvaluateSpeechEnvelope(speechTime);
                float crowdScan = Mathf.Sin(speechTime * 1.05f);
                float bodyYaw = crowdScan * 9f * speechIntensity;
                float bodyPitch = -2.5f * raiseU - talkPulse * 3.2f * speechIntensity;
                float breathY = Mathf.Sin(sElapsed * 2.6f) * 0.008f + talkPulse * 0.010f * speechIntensity;

                stageHero.position = wp4 + Vector3.up * breathY;
                stageHero.rotation = Quaternion.Euler(bodyPitch, bodyYaw, 0f);
                if (stageHeroAnimator != null) stageHeroAnimator.speed = 0.82f;
                SetAnimatorState(stageHeroAnimator, 0f, false, true, 0f, false);
            }

            if (stageHeroExpr != null && speechIntensity <= 0.01f)
            {
                stageHeroExpr.SetShortTail(true);
                stageHeroExpr.frustratedWeight = 0f;
                stageHeroExpr.confusedWeight = 0f;
                stageHeroExpr.smileWeight = 50f;
                stageHeroExpr.ApplyExpressionState(immediate: true);
            }
        }

        private void ApplyStageHeroSpeakingMotion()
        {
            if (stageHero == null || !stageHero.gameObject.activeInHierarchy || speechIntensity <= 0.01f)
            {
                if (speechMouthRoot != null && speechMouthRoot.gameObject.activeSelf)
                    speechMouthRoot.gameObject.SetActive(false);
                return;
            }

            float s = speechIntensity;
            float st = speechTime;

            // Natural multi-phrase speech cadence (clauses + crisp syllable rhythm)
            float phraseWave = Mathf.Clamp01(Mathf.Sin(st * 1.45f) * 0.65f + 0.55f); // Speaking vs brief breath pause
            float syllable = (Mathf.Sin(st * 13.5f) * 0.5f + 0.5f) * (0.65f + 0.35f * Mathf.Sin(st * 5.2f));
            float talk = phraseWave * syllable * s;
            float emphasis = Mathf.Clamp01(Mathf.Sin(st * 2.15f - 0.6f)) * s;

            Vector3 rAxis = stageHero.right;
            Vector3 uAxis = stageHero.up;
            Vector3 fAxis = stageHero.forward;

            // 1. Proud royal chest expansion & subtle lean when speaking passionately
            if (stageChestBone != null)
            {
                float cScale = 1f + (0.04f * phraseWave + 0.05f * talk) * s;
                stageChestBone.localScale = new Vector3(1f + 0.02f * talk, cScale, cScale);
                RotateBoneWorld(stageChestBone, rAxis, -4.5f * emphasis - 2.5f * talk);
            }

            // 2. Crisp speaking head nods + looking warmly across the gathered rabbit crowd (synced with bodyYaw!)
            float crowdScan = Mathf.Sin(st * 1.05f);
            float headPitch = talk * 7.5f - emphasis * 4.5f;
            float headYaw = crowdScan * 9f * s;
            float headTilt = Mathf.Sin(st * 2.3f) * 4.0f * phraseWave * s;
            if (stageNeckBone != null)
            {
                RotateBoneWorld(stageNeckBone, rAxis, headPitch * 0.40f);
                RotateBoneWorld(stageNeckBone, uAxis, headYaw * 0.45f);
                RotateBoneWorld(stageNeckBone, fAxis, headTilt * 0.40f);
            }
            if (stageHeadBone != null)
            {
                RotateBoneWorld(stageHeadBone, rAxis, headPitch * 0.60f);
                RotateBoneWorld(stageHeadBone, uAxis, headYaw * 0.55f);
                RotateBoneWorld(stageHeadBone, fAxis, headTilt * 0.60f);
            }

            // 2b. Gently guide the microphone-holding right arm to follow the mouth when turning toward EITHER side
            //     (kept moderate & paired with EnforceMicClearanceFromMouth so the mic NEVER clips into the mouth!)
            float turnLeft01 = Mathf.Clamp01(-crowdScan) * s;
            if (stageFrontRumpR != null)
            {
                RotateBoneWorld(stageFrontRumpR, uAxis, headYaw * 0.55f - 4f * turnLeft01);
                RotateBoneWorld(stageFrontRumpR, fAxis, 8f * turnLeft01);
                RotateBoneWorld(stageFrontRumpR, rAxis, -3f * s);
            }
            if (stageFrontHipR != null)
            {
                RotateBoneWorld(stageFrontHipR, uAxis, headYaw * 0.30f);
            }

            // 3. Expressive ears perking & bouncing in rhythm with spoken phrases!
            float earBounce = -10f * s - talk * 11f;
            float earSwayL = Mathf.Sin(st * 4.2f) * 7.5f * phraseWave * s;
            float earSwayR = Mathf.Sin(st * 4.2f + 0.8f) * 7.5f * phraseWave * s;
            if (stageEarLBone != null)
            {
                RotateBoneWorld(stageEarLBone, rAxis, earBounce * 0.65f);
                RotateBoneWorld(stageEarLBone, fAxis, earSwayL);
            }
            if (stageEarL1Bone != null)
                RotateBoneWorld(stageEarL1Bone, rAxis, earBounce * 0.35f);
            if (stageEarRBone != null)
            {
                RotateBoneWorld(stageEarRBone, rAxis, earBounce * 0.65f);
                RotateBoneWorld(stageEarRBone, fAxis, -earSwayR);
            }
            if (stageEarR1Bone != null)
                RotateBoneWorld(stageEarR1Bone, rAxis, earBounce * 0.35f);

            // 4. Expressive Left-Paw Speaking Gesture! (Right paw holds mic steadily; Left paw gestures passionately!)
            float gestureLift = (0.35f * phraseWave + 0.65f * emphasis) * s;
            float gesturePulse = Mathf.Sin(st * 6.5f) * 10f * phraseWave * s;
            if (stageFrontRumpL != null)
            {
                RotateBoneWorld(stageFrontRumpL, rAxis, -26f * gestureLift - gesturePulse * 0.6f);
                RotateBoneWorld(stageFrontRumpL, fAxis, 14f * gestureLift);
            }
            if (stageFrontHipL != null)
                RotateBoneWorld(stageFrontHipL, rAxis, -22f * gestureLift - gesturePulse * 0.5f);
            if (stageFrontKneeL != null)
                RotateBoneWorld(stageFrontKneeL, rAxis, -14f * gestureLift);

            // 5. Dead-center Animated Speaking Mouth locked to Head_M_020's localZ = 0 symmetry plane!
            //    Instantly swaps off the painted ':3' curved smile line on the exact frame the mouth opens (zero ghosting/overlap!).
            float mouthOpen = Mathf.Clamp01(Mathf.Pow(talk, 0.72f) * 1.15f);
            bool showMouth = mouthOpen > 0.14f;

            if (speechMouthRoot != null)
            {
                if (speechMouthRoot.gameObject.activeSelf != showMouth)
                    speechMouthRoot.gameObject.SetActive(showMouth);

                if (showMouth)
                {
                    float widthFactor = Mathf.Lerp(0.55f, 1.00f, mouthOpen) + Mathf.Sin(st * 8.2f) * 0.08f * mouthOpen;
                    float heightFactor = Mathf.Lerp(0.22f, 1.12f, mouthOpen);
                    speechMouthRoot.localScale = new Vector3(widthFactor, heightFactor, 1f);
                }
            }

            if (stageHeroExpr != null)
            {
                stageHeroExpr.SetShortTail(true);
                stageHeroExpr.frustratedWeight = 0f;
                stageHeroExpr.confusedWeight = 0f;
                stageHeroExpr.smileWeight = showMouth ? 0f : 50f;
                stageHeroExpr.ApplyExpressionState(immediate: true);
            }
        }

        private static float EvaluateSpeechEnvelope(float st)
        {
            float phrase = Mathf.Clamp01(Mathf.Sin(st * 1.45f) * 0.65f + 0.55f);
            float syllable = Mathf.Sin(st * 13.5f) * 0.5f + 0.5f;
            return phrase * syllable;
        }

        private void UpdateCamera(float t)
        {
            if (mainCamera == null) return;

            Vector3 camPos;
            Vector3 lookAt;
            float fov = 44f;

            Vector3 origin = StageOrigin;

            if (t < 4.5f)
            {
                // Beat 1: Open-air sunlit gaze at the level hovering golden crown centered over the ornate marble-and-gold pedestal!
                float u = Smooth01(t / 4.5f);
                Vector3 cBase = tableCrownSpinPivot != null
                    ? tableCrownHoverCenter
                    : (backstageCrown != null ? backstageCrown.position : new Vector3(14.4f, 44.54f, 0.30f));
                camPos = Vector3.Lerp(cBase + new Vector3(1.62f, 0.36f, 0.32f), cBase + new Vector3(1.05f, 0.20f, 0.14f), u);
                lookAt = cBase + new Vector3(-0.04f, -0.10f, 0f);
                fov = 44f;
            }
            else if (t < 9.5f)
            {
                // Beat 2: Open-air front-3/4 shot of protagonist putting on crown beside the ornate pedestal & Portal!
                float u = Smooth01((t - 4.5f) / 5.0f);
                Vector3 hBase = backstageHeroBasePos;
                camPos = Vector3.Lerp(hBase + new Vector3(1.58f, 0.72f, 0.62f), hBase + new Vector3(1.22f, 0.58f, 0.38f), u);
                lookAt = hBase + new Vector3(-0.15f, 0.46f, 0f);
                fov = 40f;
            }
            else if (t < StageClimbStart)
            {
                // Beat 3: Sweeping aerial shot over the turquoise ocean descending onto the Ceremony Island (Island_1)!
                float u = Smooth01((t - 9.5f) / (StageClimbStart - 9.5f));
                camPos = Vector3.Lerp(origin + new Vector3(22.0f, 19.0f, 24.0f), origin + new Vector3(6.8f, 6.8f, 13.0f), u);
                lookAt = Vector3.Lerp(origin + new Vector3(0f, 0.6f, 4.0f), origin + new Vector3(0f, 0.9f, 2.5f), u);
                fov = 48f;
            }
            else if (t < SpeechStart)
            {
                // Beat 4a: Heroic front-left shot showing protagonist climbing onto the stage with the banner naturally visible behind!
                float u = Smooth01((t - StageClimbStart) / (SpeechStart - StageClimbStart));
                camPos = Vector3.Lerp(origin + new Vector3(-2.15f, 1.48f, 4.15f), origin + new Vector3(-0.88f, 1.24f, 2.65f), u);
                Vector3 heroPos = stageHero != null ? stageHero.position : stageHeroStandPos;
                lookAt = Vector3.Lerp(origin + new Vector3(-0.35f, 1.35f, -0.35f), stageHeroStandPos + new Vector3(0f, 0.68f, -0.25f), u);
                fov = Mathf.Lerp(45f, 38f, u);
            }
            else if (t < CrowdReactionStart)
            {
                // Beat 4b: Warm close front-3/4 portrait of the Rabbit King speaking (mouth clearly visible!) with banner naturally behind!
                float u = Smooth01((t - SpeechStart) / (CrowdReactionStart - SpeechStart));
                camPos = Vector3.Lerp(origin + new Vector3(-0.88f, 1.24f, 2.65f), origin + new Vector3(0.48f, 1.12f, 1.88f), u);
                lookAt = Vector3.Lerp(stageHeroStandPos + new Vector3(0f, 0.62f, -0.20f), stageHeroStandPos + new Vector3(0f, 0.44f, 0f), u);
                fov = Mathf.Lerp(38f, 32f, u);
            }
            else
            {
                // Beat 5 & 6: Wider elevated shot framing ALL 24 densely gathered rabbit listeners & their emoji mood bubbles!
                float u = Smooth01((t - CrowdReactionStart) / (TotalDuration - CrowdReactionStart));
                camPos = Vector3.Lerp(origin + new Vector3(-2.65f, 2.75f, 0.25f), origin + new Vector3(2.65f, 2.90f, 0.45f), u);
                lookAt = Vector3.Lerp(origin + new Vector3(-0.25f, 0.48f, 4.05f), origin + new Vector3(0.25f, 0.48f, 4.15f), u);
                fov = 54f;
            }

            mainCamera.fieldOfView = fov;
            mainCamera.transform.position = camPos;
            Vector3 dir = lookAt - camPos;
            if (dir.sqrMagnitude > 0.0001f)
                mainCamera.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        private void BuildOverlayUI()
        {
            var cObj = new GameObject("KingSpeech_OverlayCanvas");
            overlayCanvas = cObj.AddComponent<Canvas>();
            overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            overlayCanvas.sortingOrder = 200;

            var scaler = cObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Container for floating crowd emoji speech bubbles (rendered beneath Fade_Overlay)
            var bContObj = new GameObject("Crowd_MoodBubbles_Container", typeof(RectTransform));
            bContObj.transform.SetParent(cObj.transform, false);
            bubbleContainer = bContObj.GetComponent<RectTransform>();
            bubbleContainer.anchorMin = Vector2.zero;
            bubbleContainer.anchorMax = Vector2.one;
            bubbleContainer.offsetMin = Vector2.zero;
            bubbleContainer.offsetMax = Vector2.zero;
            BuildCrowdMoodBubbles();

            var fObj = new GameObject("Fade_Overlay", typeof(RectTransform));
            fObj.transform.SetParent(cObj.transform, false);
            fadeImage = fObj.AddComponent<Image>();
            fadeImage.color = Color.black;
            fadeImage.raycastTarget = false;
            var fRt = fObj.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;

            var sObj = new GameObject("Subtitle_Bar", typeof(RectTransform));
            sObj.transform.SetParent(cObj.transform, false);
            subtitleGroup = sObj.AddComponent<CanvasGroup>();
            subtitleGroup.alpha = 0f;
            var sBg = sObj.AddComponent<Image>();
            sBg.color = new Color(0.04f, 0.05f, 0.08f, 0.78f);
            sBg.raycastTarget = false;
            var sOutline = sObj.AddComponent<Outline>();
            sOutline.effectColor = new Color(0.92f, 0.78f, 0.42f, 0.72f);
            sOutline.effectDistance = new Vector2(2f, -2f);
            var sRt = sObj.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0.5f, 0f);
            sRt.anchorMax = new Vector2(0.5f, 0f);
            sRt.pivot = new Vector2(0.5f, 0f);
            sRt.anchoredPosition = new Vector2(0f, 68f);
            sRt.sizeDelta = new Vector2(760f, 84f);

            var tObj = new GameObject("Subtitle_Text", typeof(RectTransform));
            tObj.transform.SetParent(sObj.transform, false);
            subtitleText = tObj.AddComponent<Text>();
            subtitleText.font = uiFont;
            subtitleText.fontSize = 34;
            subtitleText.fontStyle = FontStyle.Bold;
            subtitleText.alignment = TextAnchor.MiddleCenter;
            subtitleText.color = new Color(1.0f, 0.94f, 0.76f, 1f);
            subtitleText.text = "「這次肯定會不一樣。」";
            subtitleText.raycastTarget = false;
            var tRt = tObj.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.offsetMin = Vector2.zero;
            tRt.offsetMax = Vector2.zero;
        }

        private void BuildCrowdMoodBubbles()
        {
            if (bubbleContainer == null || crowdRabbits == null || crowdRabbits.Length == 0)
            {
                crowdBubbles = new CrowdBubbleEntry[0];
                return;
            }

            Sprite bubbleSprite = LoadEmojiSprite("CutsceneEmojis/speech_bubble");
            // All 9 requested mood emojis: 😆 🔥 ❤️‍🔥 😁 🌟 👏 💪 🤔 🧐
            string[] emojiKeys = new[]
            {
                "emoji_laugh",     // 😆
                "emoji_fire",      // 🔥
                "emoji_heartfire", // ❤️‍🔥
                "emoji_grin",      // 😁
                "emoji_star",      // 🌟
                "emoji_clap",      // 👏
                "emoji_muscle",    // 💪
                "emoji_think",     // 🤔
                "emoji_monocle",   // 🧐
            };

            Sprite[] emojiSprites = new Sprite[emojiKeys.Length];
            for (int i = 0; i < emojiKeys.Length; i++)
                emojiSprites[i] = LoadEmojiSprite("CutsceneEmojis/" + emojiKeys[i]);

            // Pick 11 well-spaced rabbits across the 4 rows (not every rabbit has a bubble!)
            int[] selectedIndices = new[] { 0, 2, 4, 6, 8, 10, 12, 14, 16, 19, 22 };
            // Assign emojis ensuring all 9 appear, with 2 extra lively ones, shuffled cleanly per play,
            // while ensuring 🤔 (mood 7) lands on a prominently visible front/mid-row rabbit (slots 0..4) so its single held head-tilt is unmistakable!
            int[] assignedMoods = new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 2, 4 };
            for (int i = assignedMoods.Length - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                int tmp = assignedMoods[i];
                assignedMoods[i] = assignedMoods[j];
                assignedMoods[j] = tmp;
            }
            int thinkSlot = System.Array.IndexOf(assignedMoods, 7);
            if (thinkSlot > 4)
            {
                int frontSlot = Random.Range(0, 5);
                if (assignedMoods[frontSlot] == 8) frontSlot = (frontSlot + 1) % 5;
                int tmp = assignedMoods[frontSlot];
                assignedMoods[frontSlot] = assignedMoods[thinkSlot];
                assignedMoods[thinkSlot] = tmp;
            }

            headTiltThoughtfulRabbitIndex = -1;
            var list = new System.Collections.Generic.List<CrowdBubbleEntry>();
            for (int k = 0; k < selectedIndices.Length; k++)
            {
                int rIdx = selectedIndices[k];
                if (rIdx >= crowdRabbits.Length || crowdRabbits[rIdx] == null) continue;

                int moodIdx = assignedMoods[k % assignedMoods.Length];
                bool isThought = (moodIdx == 7 || moodIdx == 8); // 🤔 or 🧐
                if (crowdIsThoughtful != null && rIdx < crowdIsThoughtful.Length)
                    crowdIsThoughtful[rIdx] = isThought;

                float bubbleAppear = CrowdReactionStart + 0.25f + k * 0.24f;
                // Choose ONE thoughtful rabbit (specifically 🤔) for the single held pensive head-tilt!
                if (moodIdx == 7 && headTiltThoughtfulRabbitIndex < 0)
                {
                    headTiltThoughtfulRabbitIndex = rIdx;
                    headTiltStartTime = bubbleAppear + 0.12f;
                }

                var bObj = new GameObject("MoodBubble_" + rIdx, typeof(RectTransform));
                bObj.transform.SetParent(bubbleContainer, false);
                var bRt = bObj.GetComponent<RectTransform>();
                bRt.anchorMin = new Vector2(0.5f, 0.5f);
                bRt.anchorMax = new Vector2(0.5f, 0.5f);
                bRt.pivot = new Vector2(0.5f, 0f);
                bRt.sizeDelta = new Vector2(118f, 118f);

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
                iRt.anchoredPosition = new Vector2(0f, 11f);
                iRt.sizeDelta = new Vector2(68f, 68f);

                var iconImg = iconObj.AddComponent<Image>();
                iconImg.sprite = emojiSprites[moodIdx];
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;

                bObj.SetActive(false);

                list.Add(new CrowdBubbleEntry
                {
                    rabbitIndex = rIdx,
                    bubbleRt = bRt,
                    group = cg,
                    appearTime = bubbleAppear,
                    bobPhase = k * 1.15f
                });
            }

            crowdBubbles = list.ToArray();
        }

        private Sprite LoadEmojiSprite(string resourcePath)
        {
            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return null;
            Sprite sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            generatedBubbleSprites.Add(sp);
            return sp;
        }

        private void UpdateCrowdMoodBubbles(float t)
        {
            if (crowdBubbles == null || mainCamera == null || bubbleContainer == null) return;

            bool inReactionShot = (t >= CrowdReactionStart && t < TotalDuration);
            Rect canvasRect = bubbleContainer.rect;

            for (int i = 0; i < crowdBubbles.Length; i++)
            {
                var entry = crowdBubbles[i];
                if (entry.bubbleRt == null || entry.rabbitIndex >= crowdRabbits.Length || crowdRabbits[entry.rabbitIndex] == null)
                    continue;

                float dt = t - entry.appearTime;
                if (!inReactionShot || dt < 0f)
                {
                    if (entry.bubbleRt.gameObject.activeSelf)
                        entry.bubbleRt.gameObject.SetActive(false);
                    continue;
                }

                Vector3 worldAnchor = crowdRabbits[entry.rabbitIndex].position + Vector3.up * 0.72f;
                Vector3 screenPos = mainCamera.WorldToScreenPoint(worldAnchor);
                if (screenPos.z <= 0.1f)
                {
                    if (entry.bubbleRt.gameObject.activeSelf)
                        entry.bubbleRt.gameObject.SetActive(false);
                    continue;
                }

                if (!entry.bubbleRt.gameObject.activeSelf)
                    entry.bubbleRt.gameObject.SetActive(true);

                // Convert screen pixel coordinates to reference canvas coordinates
                float nx = (screenPos.x / Mathf.Max(1f, Screen.width)) - 0.5f;
                float ny = (screenPos.y / Mathf.Max(1f, Screen.height)) - 0.5f;
                float floatBob = Mathf.Sin(t * 3.4f + entry.bobPhase) * 6.5f;
                entry.bubbleRt.anchoredPosition = new Vector2(nx * canvasRect.width, ny * canvasRect.height + floatBob);

                // Playful elastic pop-in scale + natural depth sizing by distance from camera
                float popU = Mathf.Clamp01(dt / 0.36f);
                float elastic = popU < 1f
                    ? (1f + Mathf.Sin(popU * Mathf.PI) * 0.24f) * Smooth01(Mathf.Clamp01(popU * 1.45f))
                    : 1f;
                float depthScale = Mathf.Clamp(5.8f / Mathf.Max(2.2f, screenPos.z), 0.64f, 1.12f);
                entry.bubbleRt.localScale = Vector3.one * (elastic * depthScale);
                entry.group.alpha = Mathf.Clamp01(dt / 0.18f);
            }
        }

        private void UpdateOverlay(float t)
        {
            UpdateCrowdMoodBubbles(t);

            if (fadeImage != null)
            {
                float alpha = 0f;
                if (t < 0.85f)
                    alpha = 1f - Smooth01(t / 0.85f);
                else if (t >= FadeOutStart)
                    alpha = Smooth01((t - FadeOutStart) / (TotalDuration - FadeOutStart - 0.15f));
                Color c = fadeImage.color;
                c.a = alpha;
                fadeImage.color = c;
            }

            if (subtitleGroup != null)
            {
                float a = 0f;
                if (t >= 0.8f && t <= 4.3f)
                {
                    if (t < 1.3f) a = Smooth01((t - 0.8f) / 0.5f);
                    else if (t > 3.7f) a = 1f - Smooth01((t - 3.7f) / 0.6f);
                    else a = 1f;
                }
                subtitleGroup.alpha = a;
            }
        }

        private void LoadNextScene()
        {
            if (sceneLoadStarted) return;
            sceneLoadStarted = true;
            if (!string.IsNullOrEmpty(nextSceneName))
                SceneManager.LoadScene(nextSceneName);
        }

        private static bool WasEscapePressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                return true;
#endif
            return Input.GetKeyDown(KeyCode.Escape);
        }

        private static bool WasReplayPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                return true;
#endif
            return Input.GetKeyDown(KeyCode.R);
        }

        private static Font LoadChineseFriendlyFont()
        {
            try
            {
                Font osFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft JhengHei", "Microsoft YaHei", "PingFang TC", "Noto Sans TC", "Arial" },
                    28);
                if (osFont != null) return osFont;
            }
            catch { }
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private static void SetAnimatorState(
            Animator anim,
            float speed,
            bool isSprinting,
            bool isGrounded,
            float verticalVel,
            bool triggerJump)
        {
            if (anim == null || anim.runtimeAnimatorController == null) return;
            foreach (var p in anim.parameters)
            {
                if (p.type == AnimatorControllerParameterType.Float)
                {
                    if (p.name == "Speed") anim.SetFloat(p.name, speed);
                    else if (p.name == "MoveY") anim.SetFloat(p.name, speed);
                    else if (p.name == "MoveX") anim.SetFloat(p.name, 0f);
                    else if (p.name == "VerticalVelocity") anim.SetFloat(p.name, verticalVel);
                }
                else if (p.type == AnimatorControllerParameterType.Bool)
                {
                    if (p.name == "IsGrounded") anim.SetBool(p.name, isGrounded);
                    else if (p.name == "IsSprinting") anim.SetBool(p.name, isSprinting);
                }
                else if (p.type == AnimatorControllerParameterType.Trigger && triggerJump && p.name == "Jump")
                {
                    anim.SetTrigger(p.name);
                }
            }
        }

        private static void ApplyMicArmPose(Transform heroRoot, Transform hipR, Transform kneeR, Transform ankleR, float raise01)
        {
            if (heroRoot == null || !heroRoot.gameObject.activeInHierarchy || raise01 <= 0.001f) return;
            Vector3 rightAxis = heroRoot.right;
            if (hipR != null)
                hipR.Rotate(rightAxis, -20f * raise01, Space.World);
            if (kneeR != null)
                kneeR.Rotate(rightAxis, -28f * raise01, Space.World);
            if (ankleR != null)
                ankleR.Rotate(rightAxis, 25f * raise01, Space.World);
        }

        private static void RotateBoneWorld(Transform bone, Vector3 worldAxis, float degrees)
        {
            if (bone == null || Mathf.Abs(degrees) < 0.01f) return;
            bone.rotation = Quaternion.AngleAxis(degrees, worldAxis) * bone.rotation;
        }

        private static Transform FindChildByName(Transform root, string targetName)
        {
            if (root == null) return null;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == targetName) return all[i];
            }
            return null;
        }

        private static float Smooth01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
