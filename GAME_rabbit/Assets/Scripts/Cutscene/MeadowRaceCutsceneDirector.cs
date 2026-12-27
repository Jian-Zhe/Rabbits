using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace MiniProject.Cutscene
{
    /// <summary>
    /// Act 3 Ending Cutscene — Sunny Rabbit Kingdom Meadow Run (Assets/Scenes/Ending_MeadowRace_Cutscene.unity):
    /// 1. (0.0  - 6.2s)  Warm aerial-to-low shot: rabbit friends bound ahead across the Rabbit Kingdom meadow
    ///                   with real running & Jump animations while the protagonist runs joyfully behind.
    /// 2. (6.2  - 11.2s) Protagonist grows exhausted, slows to a stumble, and collapses onto the grass panting;
    ///                   friends ahead notice, stop, and turn around toward the protagonist.
    /// 3. (11.2 - 17.6s) Close-up of the tired panting protagonist, then friends eagerly run back and gather
    ///                   in a caring circle around them (leaning in gently & doing cheerful real Jump hops).
    /// 4. (17.6 - 24.8s) Intimate close-up: surrounded by caring friends, protagonist lifts head, perks ears,
    ///                   and their tired expression smoothly crossfades into a radiant warm smile.
    /// 5. (24.8 - 30.2s) Soft fade to black, "The End", and return to TitleScene.
    /// Press [R] to replay, [ESC] to skip to ending / return to TitleScene.
    /// </summary>
    public class MeadowRaceCutsceneDirector : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private Camera mainCamera;
        [SerializeField] private Transform heroRabbit;
        [SerializeField] private HeroRabbitExpressionController heroExpression;
        [SerializeField] private Animator heroAnimator;
        [SerializeField] private Transform finishTree;
        [SerializeField] private Transform[] racerRabbits;

        [Header("Orientation & Tail")]
        [SerializeField] private float heroForwardYawOffset = 0f;
        [SerializeField] private float racerForwardYawOffset = 0f;
        [SerializeField] private bool heroShortTail = true;
        [SerializeField] private bool showTheEndCard = true;
        [SerializeField] private string titleSceneName = "TitleScene";

        [Header("Audio")]
        [SerializeField] private AudioClip endingMusicClip;
        [Range(0f, 1f)] [SerializeField] private float endingMusicVolume = 0.75f;

        private struct RacerTrack
        {
            public Transform transform;
            public Animator animator;
            public SkinnedMeshRenderer renderer;
            public Texture baseTexture;
            public Texture arriveExprTexture;
            public Texture reactExprTexture;
            public Texture currentAppliedTexture;
            public Transform neckBone;
            public Transform headBone;
            public Transform laughMouthRoot;
            public Vector3 startPos;
            public Vector3 turnaroundPos;
            public Vector3 careCirclePos;
            public float reachTurnaroundTime;
            public float startReturnTime;
            public float arriveCareTime;
            public float phase;
            public float runHopInterval;
            public float careHopStart;
            public float careHopPeriod;
            public bool doesJoyfulCareHops;
            public bool laughsWithOpenMouth;
            public float careYaw;
            public bool wasAirborne;
            public float lastJumpTriggerTime;
        }

        private RacerTrack[] tracks;
        private MaterialPropertyBlock racerPropBlock;
        private System.Collections.Generic.List<GameObject> spawnedFriendMouths = new System.Collections.Generic.List<GameObject>();
        private static readonly int BaseMapShaderId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexShaderId = Shader.PropertyToID("_MainTex");
        private float elapsed;
        private bool returningToTitle;
        private bool musicFadeOutStarted;

        // Hero trajectory: starts at z = -14.5, runs smoothly to z = 2.2 (2.78 m/s),
        // then decelerates cleanly to a FULL STOP at heroCollapsePos (z = 5.6) at t = 8.0s (ZERO sliding without animation!).
        private readonly Vector3 heroStartPos = new Vector3(0f, 0f, -14.5f);
        private readonly Vector3 heroMidPos = new Vector3(0f, 0f, 2.2f);
        private readonly Vector3 heroCollapsePos = new Vector3(0f, 0f, 5.6f);

        // Hero procedural bone overlays (applied in LateUpdate in world-space axes for exact grounded flop & smooth panting)
        private Transform heroHeadAnchor;
        private Transform heroRootBone;
        private Transform heroNoseBone;
        private Transform heroSpine1Bone;
        private Transform heroSpine2Bone;
        private Transform heroChestBone;
        private Transform heroNeckBone;
        private Transform heroHeadBone;
        private Transform heroEarLBone;
        private Transform heroEarL1Bone;
        private Transform heroEarRBone;
        private Transform heroEarR1Bone;
        private Transform heroFrontRumpL;
        private Transform heroFrontHipL;
        private Transform heroFrontKneeL;
        private Transform heroFrontAnkleL;
        private Transform heroFrontToesL;
        private Transform heroFrontRumpR;
        private Transform heroFrontHipR;
        private Transform heroFrontKneeR;
        private Transform heroFrontAnkleR;
        private Transform heroFrontToesR;
        private Transform heroBackHipL;
        private Transform heroBackKneeL;
        private Transform heroBackAnkleL;
        private Transform heroBackToesL;
        private Transform heroBackHipR;
        private Transform heroBackKneeR;
        private Transform heroBackAnkleR;
        private Transform heroBackToesR;
        private float heroFaceY = 0.44f;
        private bool heroWasAirborne;
        private bool heroIsGroundedNow = true;
        private float heroTiredBlend;
        private float heroSmileBlend;
        private float heroCollapseBlend;
        private float heroCollapseImpactBounce;
        private float heroPantIntensity;
        private float heroCurrentHeave;
        private float prevPantCycle;

        // Atmospheric particles (tiny delicate panting breath puffs + sunlit golden meadow motes)
        private ParticleSystem heroPantParticles;
        private ParticleSystem meadowAmbientParticles;
        private Texture2D generatedSoftCircleTex;

        // Runtime fade, The End UI, caring friend 👀 bubble, hero reply 😵‍💫😁✨ bubble, & 2 friends' 🤣 / 🙂 replies!
        private Canvas overlayCanvas;
        private Image fadeImage;
        private CanvasGroup endTextGroup;
        private RectTransform eyesBubbleContainer;
        private RectTransform eyesBubbleRt;
        private CanvasGroup eyesBubbleGroup;
        private RectTransform heroReplyBubbleRt;
        private CanvasGroup heroReplyBubbleGroup;
        private RectTransform roflBubbleRt;
        private CanvasGroup roflBubbleGroup;
        private RectTransform smileReplyBubbleRt;
        private CanvasGroup smileReplyBubbleGroup;
        private Sprite eyesBubbleBgSprite;
        private Sprite eyesEmojiSprite;
        private Sprite wideBubbleBgSprite;
        private Sprite dizzyEmojiSprite;
        private Sprite grinEmojiSprite;
        private Sprite sparklesEmojiSprite;
        private Sprite roflEmojiSprite;
        private Sprite slightSmileEmojiSprite;
        private Font uiFont;

        private const int EyesBubbleRacerIndex = 0;       // Closest front-left caring friend prominently in frame!
        private const int CenterRoflRacerIndex = 4;       // Friend near center behind/beside hero -> laughs 🤣!
        private const int EdgeSmileRacerIndex = 5;        // Friend toward the outer edge of frame -> smiles 🙂!
        private const float EyesBubbleAppearTime = 13.5f;
        private const float EyesBubbleFadeOutStart = 19.2f;
        private const float EyesBubbleFadeOutEnd = 20.1f;
        private const float HeroReplyAppearTime = 20.3f;  // Right after protagonist stands up & smiles at camera!
        private const float RoflReplyAppearTime = 22.0f;  // Center friend bursts out laughing 🤣!
        private const float SmileReplyAppearTime = 22.6f; // Outer-edge friend replies warmly 🙂!
        private const float FadeOutStart = 26.8f;
        private const float TotalDuration = 32.2f;

        private void Awake()
        {
            if (mainCamera == null) mainCamera = Camera.main;
            if (heroRabbit != null)
            {
                if (heroExpression == null)
                    heroExpression = heroRabbit.GetComponentInChildren<HeroRabbitExpressionController>(true);
                if (heroAnimator == null)
                    heroAnimator = heroRabbit.GetComponentInChildren<Animator>(true);

                CacheHeroBones();
                if (heroHeadAnchor != null)
                    heroFaceY = Mathf.Clamp(heroHeadAnchor.position.y - heroRabbit.position.y, 0.34f, 0.54f);
            }

            uiFont = LoadFont();
            BuildRacerTracks();
            BuildOverlayUI();
            BuildMeadowParticles();
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = false;
            ResetTimeline();
            Act3EndingMusicPlayer.EnsurePlaying(endingMusicClip, endingMusicVolume, 0.8f, restartIfSameClip: false);
        }

        private void OnDestroy()
        {
            if (overlayCanvas != null) Destroy(overlayCanvas.gameObject);
            if (heroPantParticles != null) Destroy(heroPantParticles.gameObject);
            if (meadowAmbientParticles != null) Destroy(meadowAmbientParticles.gameObject);
            if (generatedSoftCircleTex != null) Destroy(generatedSoftCircleTex);
            if (eyesBubbleBgSprite != null) Destroy(eyesBubbleBgSprite);
            if (eyesEmojiSprite != null) Destroy(eyesEmojiSprite);
            if (wideBubbleBgSprite != null) Destroy(wideBubbleBgSprite);
            if (dizzyEmojiSprite != null) Destroy(dizzyEmojiSprite);
            if (grinEmojiSprite != null) Destroy(grinEmojiSprite);
            if (sparklesEmojiSprite != null) Destroy(sparklesEmojiSprite);
            if (roflEmojiSprite != null) Destroy(roflEmojiSprite);
            if (slightSmileEmojiSprite != null) Destroy(slightSmileEmojiSprite);
            for (int i = 0; i < spawnedFriendMouths.Count; i++)
            {
                if (spawnedFriendMouths[i] != null) Destroy(spawnedFriendMouths[i]);
            }
            spawnedFriendMouths.Clear();
        }

        private void CacheHeroBones()
        {
            if (heroRabbit == null) return;
            foreach (Transform tr in heroRabbit.GetComponentsInChildren<Transform>(true))
            {
                string n = tr.name;
                if (n == "Root_M_02") heroRootBone = tr;
                else if (n == "Spine1_M_011") heroSpine1Bone = tr;
                else if (n == "Spine2_M_012") heroSpine2Bone = tr;
                else if (n == "Chest_M_013") heroChestBone = tr;
                else if (n == "Neck_M_019") heroNeckBone = tr;
                else if (n == "Head_M_020") { heroHeadBone = tr; heroHeadAnchor = tr; }
                else if (n == "Nose_M_021") heroNoseBone = tr;
                else if (n == "Ear_L_028") heroEarLBone = tr;
                else if (n == "Ear1_L_029") heroEarL1Bone = tr;
                else if (n == "Ear_R_023") heroEarRBone = tr;
                else if (n == "Ear1_R_024") heroEarR1Bone = tr;
                else if (n == "frontRump_L_032") heroFrontRumpL = tr;
                else if (n == "frontHip_L_033") heroFrontHipL = tr;
                else if (n == "frontKnee_L_034") heroFrontKneeL = tr;
                else if (n == "frontAnkle_L_035") heroFrontAnkleL = tr;
                else if (n == "frontToes1_L_037") heroFrontToesL = tr;
                else if (n == "frontRump_R_014") heroFrontRumpR = tr;
                else if (n == "frontHip_R_015") heroFrontHipR = tr;
                else if (n == "frontKnee_R_00") heroFrontKneeR = tr;
                else if (n == "frontAnkle_R_016") heroFrontAnkleR = tr;
                else if (n == "frontToes1_R_018") heroFrontToesR = tr;
                else if (n == "backHip_L_038") heroBackHipL = tr;
                else if (n == "backKnee_L_039") heroBackKneeL = tr;
                else if (n == "backAnkle_L_040") heroBackAnkleL = tr;
                else if (n == "backToes1_L_042") heroBackToesL = tr;
                else if (n == "backHip_R_03") heroBackHipR = tr;
                else if (n == "backKnee_R_04") heroBackKneeR = tr;
                else if (n == "backAnkle_R_05") heroBackAnkleR = tr;
                else if (n == "backToes1_R_07") heroBackToesR = tr;
            }
            if (heroHeadAnchor == null)
                heroHeadAnchor = FindChildByPartialName(heroRabbit, "Head");
        }

        private void Update()
        {
            if (returningToTitle) return;

            if (CheckEscapePressed())
            {
                if (elapsed < FadeOutStart)
                {
                    elapsed = FadeOutStart;
                    UpdateRacers(elapsed);
                    UpdateHero(elapsed);
                    UpdateCamera(elapsed);
                    UpdateOverlayUI(elapsed);
                }
                else
                {
                    ReturnToTitleScene();
                }
                return;
            }

            if (CheckReplayPressed())
            {
                ResetTimeline();
                return;
            }

            elapsed = Mathf.Min(elapsed + Time.deltaTime, TotalDuration);
            UpdateRacers(elapsed);
            UpdateHero(elapsed);
            UpdateCamera(elapsed);
            UpdateOverlayUI(elapsed);

            if (!musicFadeOutStarted && elapsed >= TotalDuration - 1.8f)
            {
                musicFadeOutStarted = true;
                Act3EndingMusicPlayer.FadeOutAndStop(1.7f);
            }

            if (elapsed >= TotalDuration)
            {
                ReturnToTitleScene();
            }
        }

        private void LateUpdate()
        {
            ApplyHeroExpressiveBoneLayer(elapsed);
            ApplyFriendExpressiveLayer(elapsed);
        }

        public void ResetTimeline()
        {
            elapsed = 0f;
            returningToTitle = false;
            musicFadeOutStarted = false;
            heroWasAirborne = false;
            prevPantCycle = 0f;
            heroCurrentHeave = 0f;

            if (heroExpression != null)
            {
                heroExpression.SetShortTail(heroShortTail);
                heroExpression.SetExpression(HeroExpression.Neutral, 0f, immediate: true);
            }
            if (heroAnimator != null)
            {
                heroAnimator.speed = 1.25f;
                SetAnimatorLocomotion(heroAnimator, 1f, true, true, 0f, false);
            }
            if (tracks != null)
            {
                for (int i = 0; i < tracks.Length; i++)
                {
                    tracks[i].wasAirborne = false;
                    tracks[i].lastJumpTriggerTime = -10f;
                    if (tracks[i].animator != null)
                    {
                        tracks[i].animator.speed = 1.15f + (i % 3) * 0.10f;
                        SetAnimatorLocomotion(tracks[i].animator, 1f, true, true, 0f, false);
                    }
                }
            }

            UpdateRacers(0f);
            UpdateHero(0f);
            UpdateCamera(0f);
            UpdateOverlayUI(0f);
        }

        private void BuildRacerTracks()
        {
            if (racerRabbits == null)
            {
                tracks = new RacerTrack[0];
                return;
            }

            // Staggered starting positions ahead of the protagonist
            Vector3[] startOffsets = new[]
            {
                new Vector3(-1.5f, 0f, -6.5f),
                new Vector3( 0.9f, 0f, -7.1f),
                new Vector3(-0.3f, 0f, -7.8f),
                new Vector3( 2.2f, 0f, -8.3f),
                new Vector3(-2.3f, 0f, -9.0f),
                new Vector3( 1.3f, 0f, -9.6f),
                new Vector3(-1.0f, 0f, -10.3f),
                new Vector3( 0.4f, 0f, -11.0f),
            };

            // Ahead positions where the friends clearly stop in open view, turn 180°, and run back toward hero
            Vector3[] turnaroundSpots = new[]
            {
                new Vector3(-2.3f, 0f, 13.0f),
                new Vector3( 1.5f, 0f, 14.2f),
                new Vector3(-0.5f, 0f, 14.8f),
                new Vector3( 2.8f, 0f, 13.5f),
                new Vector3(-3.0f, 0f, 12.2f),
                new Vector3( 1.9f, 0f, 12.6f),
                new Vector3(-1.2f, 0f, 11.8f),
                new Vector3( 0.6f, 0f, 12.1f),
            };

            // Warm caring circle gathered around the collapsed protagonist at (0, 0, 5.6)
            // Leaves a clean front-right (+X, +Z) camera corridor so close-ups frame the hero + friends beautifully!
            Vector3[] careCircleSpots = new[]
            {
                new Vector3(-1.15f, 0f, 6.25f), // Close left-front caring friend
                new Vector3(-0.55f, 0f, 7.05f), // Front-left friend cheering/hopping
                new Vector3(-1.65f, 0f, 5.25f), // Left side friend
                new Vector3( 1.45f, 0f, 5.15f), // Right side friend
                new Vector3(-1.25f, 0f, 4.25f), // Back-left friend
                new Vector3( 0.05f, 0f, 3.95f), // Back center friend
                new Vector3( 1.15f, 0f, 4.20f), // Back-right friend
                new Vector3(-2.10f, 0f, 6.45f), // Outer left cheering friend
            };

            tracks = new RacerTrack[racerRabbits.Length];
            racerPropBlock = new MaterialPropertyBlock();

            // Load per-rabbit facial expression textures (matching coat colors & speech bubbles!)
            // [0] 👀 -> 🙂 (Brown), [1] 😁 (Cinnamon), [2] 🙂 (Grey), [3] 🤣 (Tan),
            // [4] 😁 -> 🤣 (Healthy, center 🤣 bubble), [5] 🙂 (Dark, edge 🙂 bubble),
            // [6] 🙂 (Brown), [7] 😁 (Cinnamon)
            string[] arriveExprPaths = new[]
            {
                "CutsceneFriendExpressions/Rabbit_Brown_Curious",
                "CutsceneFriendExpressions/Rabbit_Cinnamon_BigSmile",
                "CutsceneFriendExpressions/Rabbit_Grey_Smile",
                "CutsceneFriendExpressions/Rabbit_Tan_Laugh",
                "CutsceneFriendExpressions/Rabbit_Healthy_BigSmile",
                "CutsceneFriendExpressions/Rabbit_Dark_Smile",
                "CutsceneFriendExpressions/Rabbit_Brown_Smile",
                "CutsceneFriendExpressions/Rabbit_Cinnamon_BigSmile",
            };
            string[] reactExprPaths = new[]
            {
                "CutsceneFriendExpressions/Rabbit_Brown_Smile",
                "CutsceneFriendExpressions/Rabbit_Cinnamon_BigSmile",
                "CutsceneFriendExpressions/Rabbit_Grey_Smile",
                "CutsceneFriendExpressions/Rabbit_Tan_Laugh",
                "CutsceneFriendExpressions/Rabbit_Healthy_Laugh",
                "CutsceneFriendExpressions/Rabbit_Dark_Smile",
                "CutsceneFriendExpressions/Rabbit_Brown_Smile",
                "CutsceneFriendExpressions/Rabbit_Cinnamon_BigSmile",
            };

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material laughMouthMat = new Material(litShader);
            laughMouthMat.SetColor("_BaseColor", new Color(0.32f, 0.08f, 0.12f, 1f));
            if (laughMouthMat.HasProperty("_Smoothness")) laughMouthMat.SetFloat("_Smoothness", 0.10f);
            Material laughTongueMat = new Material(litShader);
            laughTongueMat.SetColor("_BaseColor", new Color(0.94f, 0.48f, 0.56f, 1f));
            if (laughTongueMat.HasProperty("_Smoothness")) laughTongueMat.SetFloat("_Smoothness", 0.15f);

            for (int i = 0; i < racerRabbits.Length; i++)
            {
                Transform rt = racerRabbits[i];
                if (rt == null) continue;

                Vector3 sp = i < startOffsets.Length ? startOffsets[i] : new Vector3((i - 3.5f) * 0.8f, 0f, -8.5f - i * 0.4f);
                Vector3 tp = i < turnaroundSpots.Length ? turnaroundSpots[i] : new Vector3((i - 3.5f) * 0.8f, 0f, 13.0f);
                Vector3 cp = i < careCircleSpots.Length ? careCircleSpots[i] : new Vector3((i - 3.5f) * 0.7f, 0f, 4.4f);

                Vector3 toHero = heroCollapsePos - cp;
                float faceHeroYaw = Mathf.Atan2(toHero.x, toHero.z) * Mathf.Rad2Deg;

                // Carefully timed with Beat 3 camera (10.8s - 18.2s) so viewer sees EVERY friend turn around
                // and visibly sprint + jump ALL the way back from ahead across the sunny meadow!
                float reachT = 8.4f + (i % 4) * 0.30f;
                float startRet = 11.45f + (i % 4) * 0.32f;
                float arriveCare = startRet + 4.20f + (i % 3) * 0.42f;

                var smr = rt.GetComponentInChildren<SkinnedMeshRenderer>(true);
                Texture origTex = null;
                if (smr != null && smr.sharedMaterial != null)
                {
                    origTex = smr.sharedMaterial.HasProperty(BaseMapShaderId)
                        ? smr.sharedMaterial.GetTexture(BaseMapShaderId)
                        : smr.sharedMaterial.mainTexture;
                }

                Transform neckB = null, headB = null;
                foreach (var child in rt.GetComponentsInChildren<Transform>(true))
                {
                    if (child.name == "Neck_M_019") neckB = child;
                    else if (child.name == "Head_M_020") headB = child;
                }

                bool hasLaughMouth = (i == CenterRoflRacerIndex || i == 3);
                Transform laughMouth = hasLaughMouth ? BuildFriendLaughMouth(headB, laughMouthMat, laughTongueMat) : null;

                Texture arriveTex = i < arriveExprPaths.Length ? Resources.Load<Texture2D>(arriveExprPaths[i]) : null;
                Texture reactTex = i < reactExprPaths.Length ? Resources.Load<Texture2D>(reactExprPaths[i]) : null;

                tracks[i] = new RacerTrack
                {
                    transform = rt,
                    animator = rt.GetComponentInChildren<Animator>(true),
                    renderer = smr,
                    baseTexture = origTex,
                    arriveExprTexture = arriveTex != null ? arriveTex : origTex,
                    reactExprTexture = reactTex != null ? reactTex : origTex,
                    currentAppliedTexture = origTex,
                    neckBone = neckB,
                    headBone = headB,
                    laughMouthRoot = laughMouth,
                    startPos = sp,
                    turnaroundPos = tp,
                    careCirclePos = cp,
                    reachTurnaroundTime = reachT,
                    startReturnTime = startRet,
                    arriveCareTime = arriveCare,
                    phase = i * 1.17f,
                    runHopInterval = 1.85f + (i % 3) * 0.42f,
                    careHopStart = arriveCare + 0.65f + (i % 4) * 0.45f,
                    careHopPeriod = 1.65f + (i % 3) * 0.35f,
                    doesJoyfulCareHops = (i == 1 || i == 3 || i == 4 || i == 7), // Center 🤣 friend (i=4) hops joyfully; edge 🙂 friend (i=5) nods gently!
                    laughsWithOpenMouth = hasLaughMouth,
                    careYaw = faceHeroYaw,
                    wasAirborne = false,
                    lastJumpTriggerTime = -10f,
                };
            }
        }

        private Transform BuildFriendLaughMouth(Transform headBone, Material mouthMat, Material tongueMat)
        {
            if (headBone == null) return null;

            // Measured Rabbit_Run_Mesh Head_M_020 axes (lossyScale = 0.02631):
            // fwdLocal = (-0.7702, 0.6377, 0), upLocal = (-0.6377, -0.7702, 0), noseLocal = (-2.6669, 4.6660, 0)
            Vector3 fwdLocal = new Vector3(-0.7702f, 0.6377f, 0f).normalized;
            Vector3 upLocal = new Vector3(-0.6377f, -0.7702f, 0f).normalized;
            Vector3 noseLocal = new Vector3(-2.6669f, 4.6660f, 0f);
            float invScale = 1f / Mathf.Max(0.005f, headBone.lossyScale.x);

            var rootObj = new GameObject("Friend_LaughMouth_Visual");
            rootObj.transform.SetParent(headBone, false);
            rootObj.transform.localPosition = noseLocal + fwdLocal * (-0.004f * invScale) - upLocal * (0.036f * invScale);
            rootObj.transform.localRotation = Quaternion.LookRotation(fwdLocal, upLocal);

            var innerObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            innerObj.name = "Laugh_Cavity";
            Destroy(innerObj.GetComponent<Collider>());
            innerObj.transform.SetParent(rootObj.transform, false);
            innerObj.transform.localPosition = Vector3.zero;
            innerObj.transform.localScale = new Vector3(0.032f * invScale, 0.030f * invScale, 0.025f * invScale);
            var r1 = innerObj.GetComponent<Renderer>();
            r1.sharedMaterial = mouthMat;
            r1.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var tongueObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            tongueObj.name = "Laugh_Tongue";
            Destroy(tongueObj.GetComponent<Collider>());
            tongueObj.transform.SetParent(rootObj.transform, false);
            tongueObj.transform.localPosition = new Vector3(0f, -0.006f * invScale, 0.005f * invScale);
            tongueObj.transform.localScale = new Vector3(0.020f * invScale, 0.012f * invScale, 0.018f * invScale);
            var r2 = tongueObj.GetComponent<Renderer>();
            r2.sharedMaterial = tongueMat;
            r2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            rootObj.SetActive(false);
            spawnedFriendMouths.Add(rootObj);
            return rootObj.transform;
        }

        private void ApplyFriendExpressiveLayer(float t)
        {
            if (tracks == null) return;
            if (racerPropBlock == null) racerPropBlock = new MaterialPropertyBlock();

            for (int i = 0; i < tracks.Length; i++)
            {
                var tr = tracks[i];
                if (tr.transform == null) continue;

                // Determine desired facial texture matching the story beat & speech bubble!
                Texture desiredTex = tr.baseTexture;
                bool openLaughMouth = false;

                if (i == EyesBubbleRacerIndex)
                {
                    // Racer_Rabbit_01: Curious 👀 face while 👀 bubble is up -> warm smile 🙂 after hero stands & smiles!
                    if (t >= HeroReplyAppearTime - 0.1f)
                        desiredTex = tr.reactExprTexture;
                    else if (t >= EyesBubbleAppearTime - 0.35f)
                        desiredTex = tr.arriveExprTexture;
                }
                else if (i == CenterRoflRacerIndex)
                {
                    // Center friend: beaming smile on arrival -> bursts into big 🤣 laugh when 🤣 bubble appears!
                    if (t >= RoflReplyAppearTime - 0.15f)
                    {
                        desiredTex = tr.reactExprTexture;
                        openLaughMouth = true;
                    }
                    else if (t >= tr.arriveCareTime - 0.5f)
                    {
                        desiredTex = tr.arriveExprTexture;
                    }
                }
                else if (i == EdgeSmileRacerIndex)
                {
                    // Outer-edge friend: warm gentle 🙂 smile matching its 🙂 reply bubble!
                    if (t >= tr.arriveCareTime - 0.5f)
                        desiredTex = tr.reactExprTexture;
                }
                else
                {
                    // Other caring friends show varied joyful smiles & laughs once gathered around the hero!
                    if (t >= tr.arriveCareTime - 0.5f)
                    {
                        desiredTex = (t >= HeroReplyAppearTime) ? tr.reactExprTexture : tr.arriveExprTexture;
                        if (tr.laughsWithOpenMouth && t >= HeroReplyAppearTime + 0.4f)
                            openLaughMouth = true;
                    }
                }

                if (tr.renderer != null && desiredTex != null && tr.currentAppliedTexture != desiredTex)
                {
                    tr.renderer.GetPropertyBlock(racerPropBlock);
                    racerPropBlock.SetTexture(BaseMapShaderId, desiredTex);
                    racerPropBlock.SetTexture(MainTexShaderId, desiredTex);
                    tr.renderer.SetPropertyBlock(racerPropBlock);
                    tr.currentAppliedTexture = desiredTex;
                    tracks[i] = tr;
                }

                // Animated joyful laughing open mouth & subtle head expression for laughing / curious friends!
                if (tr.laughMouthRoot != null)
                {
                    if (tr.laughMouthRoot.gameObject.activeSelf != openLaughMouth)
                        tr.laughMouthRoot.gameObject.SetActive(openLaughMouth);
                    if (openLaughMouth)
                    {
                        float laughWave = 0.65f + 0.35f * Mathf.Sin(t * 14.0f + tr.phase);
                        tr.laughMouthRoot.localScale = new Vector3(0.95f, laughWave * 1.05f, 1f);
                    }
                }

                // Subtle expressive head tilts/bobs in Beat 3 & Beat 4 matching each friend's emotion
                if (tr.headBone != null)
                {
                    Vector3 fAxis = tr.transform.forward;
                    Vector3 rAxis = tr.transform.right;
                    if (i == EyesBubbleRacerIndex && t >= EyesBubbleAppearTime - 0.2f && t < HeroReplyAppearTime)
                    {
                        // Curious caring head tilt while showing 👀!
                        float u = Smooth01((t - (EyesBubbleAppearTime - 0.2f)) / 0.45f) * (1f - Smooth01((t - 19.6f) / 0.65f));
                        RotateBoneWorld(tr.neckBone, fAxis, 8f * u);
                        RotateBoneWorld(tr.headBone, fAxis, 14f * u);
                    }
                    else if (openLaughMouth)
                    {
                        // Joyful chuckling head bob for 🤣 friends!
                        float bob = Mathf.Sin(t * 12.5f + tr.phase) * 7.5f;
                        RotateBoneWorld(tr.headBone, rAxis, -6f + bob);
                    }
                    else if (i == EdgeSmileRacerIndex && t >= SmileReplyAppearTime - 0.1f)
                    {
                        // Warm gentle approving nod for 🙂 edge friend!
                        float nodU = Smooth01((t - (SmileReplyAppearTime - 0.1f)) / 0.5f);
                        float nod = Mathf.Sin((t - SmileReplyAppearTime) * 4.2f) * 5.0f * nodU;
                        RotateBoneWorld(tr.headBone, rAxis, 3f + nod);
                    }
                }
            }
        }

        private void UpdateRacers(float t)
        {
            if (tracks == null) return;

            for (int i = 0; i < tracks.Length; i++)
            {
                var tr = tracks[i];
                if (tr.transform == null) continue;

                Vector3 pos;
                float yaw;
                float pitch = 0f;
                float animSpeedNorm = 0f;
                bool isSprinting = false;
                bool isGrounded = true;
                float verticalVel = 0f;
                bool triggerJump = false;

                if (t < tr.reachTurnaroundTime)
                {
                    // Phase 1: Bounding joyfully forward across the sunny Rabbit Kingdom meadow (with periodic real Jumps!)
                    float u = Mathf.Clamp01(t / tr.reachTurnaroundTime);
                    float eased = Mathf.Lerp(u, Smooth01(u), 0.22f);
                    pos = Vector3.Lerp(tr.startPos, tr.turnaroundPos, eased);

                    Vector3 moveDir = tr.turnaroundPos - tr.startPos;
                    yaw = Mathf.Atan2(moveDir.x, moveDir.z) * Mathf.Rad2Deg;
                    animSpeedNorm = u < 0.86f ? 1.0f : Mathf.Lerp(1.0f, 0.15f, (u - 0.86f) / 0.14f);
                    isSprinting = u < 0.82f;

                    // Periodic real Jump arcs while running!
                    if (u > 0.08f && u < 0.82f)
                    {
                        float cycle = (t + tr.phase * 0.65f) % tr.runHopInterval;
                        const float jumpDur = 0.56f;
                        if (cycle < jumpDur)
                        {
                            float ju = cycle / jumpDur;
                            float jumpHeight = 0.42f + (i % 3) * 0.07f;
                            pos.y += 4f * ju * (1f - ju) * jumpHeight;
                            verticalVel = (1f - 2f * ju) * 4f * jumpHeight / jumpDur;
                            pitch = Mathf.Lerp(-12f, 10f, ju);
                            isGrounded = false;
                            if (!tr.wasAirborne && t - tr.lastJumpTriggerTime > 0.45f)
                            {
                                triggerJump = true;
                                tr.lastJumpTriggerTime = t;
                            }
                        }
                    }
                }
                else if (t < tr.startReturnTime)
                {
                    // Phase 2: Friends stop ahead, look back, and notice the protagonist collapsed!
                    float u = Smooth01((t - tr.reachTurnaroundTime) / Mathf.Max(0.01f, tr.startReturnTime - tr.reachTurnaroundTime));
                    pos = tr.turnaroundPos;
                    Vector3 forwardDir = tr.turnaroundPos - tr.startPos;
                    Vector3 backDir = heroCollapsePos - tr.turnaroundPos;
                    float fwdYaw = Mathf.Atan2(forwardDir.x, forwardDir.z) * Mathf.Rad2Deg;
                    float backYaw = Mathf.Atan2(backDir.x, backDir.z) * Mathf.Rad2Deg;
                    yaw = Mathf.LerpAngle(fwdYaw, backYaw, Smooth01(u * 1.25f));
                    animSpeedNorm = 0f;
                    isGrounded = true;

                    // Subtle surprised hop on noticing friend fell down
                    if (u > 0.45f && u < 0.82f && (i % 2 == 0))
                    {
                        float su = (u - 0.45f) / 0.37f;
                        pos.y += 4f * su * (1f - su) * 0.20f;
                        verticalVel = (1f - 2f * su) * 2.2f;
                        isGrounded = false;
                        if (!tr.wasAirborne && t - tr.lastJumpTriggerTime > 0.45f)
                        {
                            triggerJump = true;
                            tr.lastJumpTriggerTime = t;
                        }
                    }
                }
                else if (t < tr.arriveCareTime)
                {
                    // Phase 3: Friends eagerly run back to surround & check on the protagonist!
                    float u = Mathf.Clamp01((t - tr.startReturnTime) / Mathf.Max(0.01f, tr.arriveCareTime - tr.startReturnTime));
                    float ease = Smooth01(u);
                    pos = Vector3.Lerp(tr.turnaroundPos, tr.careCirclePos, ease);

                    Vector3 retDir = tr.careCirclePos - tr.turnaroundPos;
                    float retYaw = Mathf.Atan2(retDir.x, retDir.z) * Mathf.Rad2Deg;
                    yaw = u < 0.82f ? retYaw : Mathf.LerpAngle(retYaw, tr.careYaw, (u - 0.82f) / 0.18f);

                    animSpeedNorm = u < 0.85f ? 0.95f : Mathf.Lerp(0.95f, 0.1f, (u - 0.85f) / 0.15f);
                    isSprinting = u < 0.72f;

                    // Bounding eager jumps while running back across the meadow!
                    float retElapsed = t - tr.startReturnTime;
                    if (u > 0.10f && u < 0.84f)
                    {
                        float cycle = (retElapsed + tr.phase * 0.4f) % 1.45f;
                        const float jumpDur = 0.54f;
                        if (cycle < jumpDur)
                        {
                            float arc = cycle / jumpDur;
                            float h = 0.36f + (i % 2) * 0.08f;
                            pos.y += 4f * arc * (1f - arc) * h;
                            verticalVel = (1f - 2f * arc) * 3.5f;
                            pitch = Mathf.Lerp(-11f, 8f, arc);
                            isGrounded = false;
                            if (!tr.wasAirborne && t - tr.lastJumpTriggerTime > 0.45f)
                            {
                                triggerJump = true;
                                tr.lastJumpTriggerTime = t;
                            }
                        }
                    }
                }
                else
                {
                    // Phase 4: Gathered warmly around the protagonist — caring nods & cheerful real-Jump cheering hops!
                    pos = tr.careCirclePos;
                    float sway = Mathf.Sin(t * 2.2f + tr.phase) * 5.5f;
                    yaw = tr.careYaw + sway;
                    animSpeedNorm = 0f;
                    isGrounded = true;

                    if (tr.doesJoyfulCareHops && t >= tr.careHopStart)
                    {
                        float cycle = (t - tr.careHopStart) % tr.careHopPeriod;
                        const float hopDur = 0.54f;
                        if (cycle < hopDur)
                        {
                            float ju = cycle / hopDur;
                            float h = 0.34f + (i % 3) * 0.05f;
                            pos.y += 4f * ju * (1f - ju) * h;
                            verticalVel = (1f - 2f * ju) * 3.4f;
                            pitch = Mathf.Lerp(-11f, 8f, ju);
                            isGrounded = false;
                            if (!tr.wasAirborne && t - tr.lastJumpTriggerTime > 0.45f)
                            {
                                triggerJump = true;
                                tr.lastJumpTriggerTime = t;
                            }
                        }
                    }
                    else
                    {
                        // Gentle caring lean & encouraging head nod toward the fallen protagonist
                        pitch = 7.5f + Mathf.Sin(t * 3.4f + tr.phase) * 3.5f;
                    }
                }

                tr.wasAirborne = !isGrounded;
                tracks[i] = tr;

                tr.transform.position = pos;
                tr.transform.rotation = Quaternion.Euler(pitch, yaw + racerForwardYawOffset, 0f);

                if (tr.animator != null)
                {
                    tr.animator.speed = isGrounded ? (animSpeedNorm > 0.05f ? 1.18f + (i % 3) * 0.08f : 0.92f) : 1.05f;
                    SetAnimatorLocomotion(tr.animator, animSpeedNorm, isSprinting, isGrounded, verticalVel, triggerJump);
                }
            }
        }

        private void UpdateHero(float t)
        {
            if (heroRabbit == null) return;

            Vector3 pos = heroCollapsePos;
            float pitch = 0f;
            float yaw = 0f;
            float roll = 0f;
            float speedParam = 0f;
            bool isSprinting = false;
            bool isGrounded = true;
            float verticalVel = 0f;
            bool triggerJump = false;

            heroTiredBlend = 0f;
            heroSmileBlend = 0f;
            heroCollapseBlend = 0f;
            heroCollapseImpactBounce = 0f;
            heroPantIntensity = 0f;

            // Panting phase starts cleanly at t = 8.75s with EXACT heave = 0 and derivative = 0 (ZERO jump from collapse!)
            const float pantStartTime = 8.75f;
            float pantElapsed = Mathf.Max(0f, t - pantStartTime);
            float pantCycle = Mathf.Repeat(pantElapsed * 1.35f, 1f);
            float pantHeave = 0.5f * (1f - Mathf.Cos(pantCycle * Mathf.PI * 2f));
            heroCurrentHeave = pantHeave;

            if (t < 6.0f)
            {
                // Beat 1: Running joyfully behind friends, including lively real Jumps!
                float u = Mathf.Clamp01(t / 6.0f);
                pos = Vector3.Lerp(heroStartPos, heroMidPos, u);
                pos.y = 0.035f; // Keep Hero's paws cleanly above Meadow_Ground during run stride
                speedParam = 1.0f;
                isSprinting = true;

                float[] jumpStarts = { 1.40f, 3.95f };
                const float jumpDur = 0.58f;
                for (int j = 0; j < jumpStarts.Length; j++)
                {
                    if (t >= jumpStarts[j] && t < jumpStarts[j] + jumpDur)
                    {
                        float ju = (t - jumpStarts[j]) / jumpDur;
                        float h = 0.44f;
                        pos.y += 4f * ju * (1f - ju) * h;
                        verticalVel = (1f - 2f * ju) * 4f * h / jumpDur;
                        pitch = Mathf.Lerp(-12f, 9f, ju);
                        isGrounded = false;
                        if (!heroWasAirborne) triggerJump = true;
                        break;
                    }
                }
            }
            else if (t < 8.0f)
            {
                // Beat 2a: Velocity-matched deceleration straight to heroCollapsePos at t = 8.0s!
                // Initial velocity = 1.65 * 3.40 / 2.0 = 2.805 m/s (matches Beat 1's 2.78 m/s cleanly!).
                // Walk legs keep actively stepping for the ENTIRE horizontal movement -> ZERO sliding without animation!
                float u = Mathf.Clamp01((t - 6.0f) / 2.0f);
                float easeOut = 1f - Mathf.Pow(1f - u, 1.65f);
                float velNorm = Mathf.Pow(1f - u, 0.65f);
                pos = Vector3.Lerp(heroMidPos, heroCollapsePos, easeOut);
                pos.y = Mathf.Lerp(0.035f, 0.015f, Smooth01(u));

                // Keep walk cycle active (>= 0.30) whenever moving forward, easing to 0.0 right as velocity hits 0 at u=1!
                speedParam = u < 0.88f
                    ? Mathf.Lerp(0.32f, 1.0f, velNorm)
                    : Mathf.Lerp(Mathf.Lerp(0.32f, 1.0f, Mathf.Pow(0.12f, 0.65f)), 0f, Smooth01((u - 0.88f) / 0.12f));
                isSprinting = u < 0.18f;
                pitch = Mathf.Lerp(0f, 6.5f, Smooth01(u));
                // Smooth tired wobble that returns cleanly to 0 at u=1
                roll = Mathf.Sin(t * 4.8f) * 2.8f * Mathf.Sin(u * Mathf.PI);
                heroCollapseBlend = Smooth01((u - 0.86f) / 0.14f) * 0.08f;
                heroTiredBlend = Smooth01(u) * 0.78f;
                heroPantIntensity = 0f;
            }
            else if (t < 18.2f)
            {
                // Beat 2b -> 2c -> 3: SINGLE unified C1-continuous curve from fast limp collapse -> cushion settle -> gentle panting!
                // Horizontal XZ stays 100% LOCKED at heroCollapsePos (ZERO forward sliding while idle/collapsing!).
                // Ground Y stays POSITIVE (+0.015f) so paws NEVER bury into Meadow_Ground (y = 0)!
                float ct = t - 8.0f;
                const float dropDur = 0.56f;
                float collapseCurve;
                if (ct < dropDur)
                {
                    float du = ct / dropDur;
                    collapseCurve = Mathf.Lerp(0.08f, 1.0f, du * du); // Fast gravity-driven limp collapse!
                }
                else
                {
                    // Smooth critically-damped grass cushion squash & settle (value=1.0 at ct=dropDur, ZERO jump!)
                    float s = ct - dropDur;
                    float cushion = 0.08f * (s / 0.14f) * Mathf.Exp(1f - s / 0.14f);
                    collapseCurve = 1.0f + cushion;
                }

                heroCollapseBlend = collapseCurve;
                // Smooth single bell-curve head/ear follow-through peaking right at impact (ZERO piecewise jump!)
                heroCollapseImpactBounce = Mathf.Exp(-Mathf.Pow((ct - 0.58f) / 0.22f, 2f)) * Smooth01(ct / 0.24f);

                float noticeU = Smooth01((t - 16.0f) / 2.2f);
                heroTiredBlend = Mathf.Lerp(0.78f, 1.0f, Smooth01(ct / 0.56f)) * Mathf.Lerp(1.0f, 0.76f, noticeU);

                // Panting ramps smoothly from exact 0.0 at t=8.75s (when pantHeave == 0!) -> 1.0 -> 0.55f
                heroPantIntensity = Smooth01(pantElapsed / 0.85f) * Mathf.Lerp(1.0f, 0.55f, noticeU);

                pos = heroCollapsePos + new Vector3(0f, 0.012f, 0f);
                pitch = Mathf.Lerp(6.5f, 1.5f, Smooth01(ct / 0.90f)) - noticeU * 0.5f;
                roll = 0f;
                yaw = Mathf.Lerp(0f, 4f, noticeU);

                bool crossedExhale = (pantElapsed > 0.2f && prevPantCycle < 0.50f && pantCycle >= 0.50f);
                if (crossedExhale && heroPantIntensity > 0.30f)
                    EmitPantingBreathPuff(heroPantIntensity);
            }
            else
            {
                // Beat 4: Surrounded by caring friends -> stands back up naturally, turns toward the camera & smiles right at it!
                float smileU = Smooth01((t - 18.5f) / 2.1f);
                float standU = Smooth01((t - 18.4f) / 1.9f);

                heroCollapseBlend = 1f - standU;
                heroTiredBlend = Mathf.Lerp(0.76f, 0f, smileU);
                heroSmileBlend = smileU;
                heroPantIntensity = Mathf.Lerp(0.55f, 0.0f, Smooth01((t - 18.2f) / 1.3f));

                pos = heroCollapsePos + new Vector3(0f, 0.012f, 0f);
                pitch = Mathf.Lerp(1.0f, -1.5f, standU);
                roll = Mathf.Sin(t * 1.6f) * 1.5f * smileU;

                // Turn body warmly partway toward the camera so the rabbit looks right into the lens with a radiant smile!
                float targetCamYaw = 26f;
                if (mainCamera != null)
                {
                    Vector3 toCam = mainCamera.transform.position - pos;
                    toCam.y = 0f;
                    if (toCam.sqrMagnitude > 0.01f)
                        targetCamYaw = Mathf.Atan2(toCam.x, toCam.z) * Mathf.Rad2Deg;
                }
                yaw = Mathf.LerpAngle(4f, targetCamYaw * 0.72f, smileU);
            }

            prevPantCycle = pantCycle;
            heroWasAirborne = !isGrounded;
            heroIsGroundedNow = isGrounded;
            heroRabbit.position = pos;
            heroRabbit.rotation = Quaternion.Euler(pitch, yaw + heroForwardYawOffset, roll);

            if (heroAnimator != null)
            {
                // Smooth continuous animator speed (keeps legs actively stepping while decelerating, then calms during collapse so Idle doesn't fight panting!)
                float idleSpeed = Mathf.Lerp(0.75f, 0.22f, Mathf.Clamp01(heroCollapseBlend));
                heroAnimator.speed = isGrounded ? Mathf.Lerp(idleSpeed, 1.22f, Smooth01(speedParam)) : 1.05f;
                SetAnimatorLocomotion(heroAnimator, speedParam, isSprinting, isGrounded, verticalVel, triggerJump);
            }

            // Silky-smooth continuous expression blending (BlendShapes + URP shader texture crossfade — ZERO abrupt pop!)
            if (heroExpression != null)
            {
                heroExpression.SetShortTail(heroShortTail);
                heroExpression.frustratedWeight = heroTiredBlend * 76f;
                heroExpression.confusedWeight = heroTiredBlend * 38f;
                heroExpression.smileWeight = heroSmileBlend * 100f;
                heroExpression.ApplyExpressionState(immediate: false);
            }
        }

        private void ApplyHeroExpressiveBoneLayer(float t)
        {
            if (heroRabbit == null) return;

            Vector3 rAxis = heroRabbit.right;
            Vector3 fAxis = heroRabbit.forward;
            float flop = heroCollapseBlend;
            float pant = heroPantIntensity;
            float heave = heroCurrentHeave;

            // Reset scales cleanly first
            if (heroSpine2Bone != null) heroSpine2Bone.localScale = Vector3.one;
            if (heroChestBone != null) heroChestBone.localScale = Vector3.one;
            if (heroFrontRumpL != null) heroFrontRumpL.localScale = Vector3.one;
            if (heroFrontRumpR != null) heroFrontRumpR.localScale = Vector3.one;

            // 1. Grounded Low Exhausted Rest Pose — torso & belly sprawl low onto grass while ALL 4 paws rest cleanly ON TOP of y = 0!
            float armFlop = (t < 18.2f) ? flop : (flop * flop);
            if (flop > 0.005f)
            {
                // Drop pelvis/torso down into a true flat exhausted sprawl on the grass!
                if (heroRootBone != null)
                    heroRootBone.position += Vector3.down * (0.105f * flop);

                RotateBoneWorld(heroSpine1Bone, rAxis, 7.5f * flop);
                RotateBoneWorld(heroSpine2Bone, rAxis, 5.5f * flop);
                RotateBoneWorld(heroChestBone,  rAxis, 3.5f * flop);

                // Front arms stretched forward & splayed WIDE outward so paws rest FLAT ON TOP of the grass, clear of mouth!
                if (armFlop > 0.005f)
                {
                    RotateBoneWorld(heroFrontRumpL,  rAxis, -42f * armFlop);
                    RotateBoneWorld(heroFrontHipL,   rAxis,  -4f * armFlop);
                    RotateBoneWorld(heroFrontKneeL,  rAxis,  10f * armFlop);
                    RotateBoneWorld(heroFrontAnkleL, rAxis,  10f * armFlop);
                    RotateBoneWorld(heroFrontRumpL,  fAxis,  28f * armFlop);

                    RotateBoneWorld(heroFrontRumpR,  rAxis, -42f * armFlop);
                    RotateBoneWorld(heroFrontHipR,   rAxis,  -4f * armFlop);
                    RotateBoneWorld(heroFrontKneeR,  rAxis,  10f * armFlop);
                    RotateBoneWorld(heroFrontAnkleR, rAxis,  10f * armFlop);
                    RotateBoneWorld(heroFrontRumpR,  fAxis, -28f * armFlop);

                    // Hind legs tucked/folded gently outward (-rAxis lifts hind paws UP as pelvis drops so they stay ON TOP of grass, never buried!)
                    RotateBoneWorld(heroBackHipL,   rAxis, -40f * armFlop);
                    RotateBoneWorld(heroBackHipL,   fAxis,  22f * armFlop);
                    RotateBoneWorld(heroBackKneeL,  rAxis,  -4f * armFlop);
                    RotateBoneWorld(heroBackAnkleL, rAxis,  10f * armFlop);

                    RotateBoneWorld(heroBackHipR,   rAxis, -40f * armFlop);
                    RotateBoneWorld(heroBackHipR,   fAxis, -22f * armFlop);
                    RotateBoneWorld(heroBackKneeR,  rAxis,  -4f * armFlop);
                    RotateBoneWorld(heroBackAnkleR, rAxis,  10f * armFlop);
                }
            }

            // Snapshot exact planted world pose of BOTH front arms BEFORE applying chest breathing
            // so the front paws stay 100% STILL & FLAT on the grass during panting ("手不要跟著動")!
            Vector3 plantedArmPosL = heroFrontRumpL != null ? heroFrontRumpL.position : Vector3.zero;
            Quaternion plantedArmRotL = heroFrontRumpL != null ? heroFrontRumpL.rotation : Quaternion.identity;
            Vector3 plantedArmPosR = heroFrontRumpR != null ? heroFrontRumpR.position : Vector3.zero;
            Quaternion plantedArmRotR = heroFrontRumpR != null ? heroFrontRumpR.rotation : Quaternion.identity;

            // 2. Subtle, gentle panting chest/ribcage heave (starts from exact 0.0 -> ZERO jump when panting begins!)
            Vector3 chestScale = Vector3.one;
            if (pant > 0.0001f)
            {
                RotateBoneWorld(heroSpine1Bone, rAxis, -0.7f * heave * pant);

                if (heroSpine2Bone != null)
                {
                    float sExpand = 1f + heave * 0.045f * pant;
                    heroSpine2Bone.localScale = new Vector3(1f + heave * 0.015f * pant, sExpand, sExpand);
                    RotateBoneWorld(heroSpine2Bone, rAxis, -1.0f * heave * pant);
                }
                if (heroChestBone != null)
                {
                    float cExpand = 1f + heave * 0.055f * pant;
                    chestScale = new Vector3(1f + heave * 0.015f * pant, cExpand, cExpand);
                    heroChestBone.localScale = chestScale;
                    RotateBoneWorld(heroChestBone, rAxis, -1.1f * heave * pant);
                }

                // Lock BOTH front arms back to their exact planted world position/rotation & compensate chest scale!
                Vector3 invChestScale = new Vector3(
                    1f / Mathf.Max(0.01f, chestScale.x),
                    1f / Mathf.Max(0.01f, chestScale.y),
                    1f / Mathf.Max(0.01f, chestScale.z));

                if (heroFrontRumpL != null && armFlop > 0.005f)
                {
                    heroFrontRumpL.position = plantedArmPosL;
                    heroFrontRumpL.rotation = plantedArmRotL;
                    heroFrontRumpL.localScale = invChestScale;
                }
                if (heroFrontRumpR != null && armFlop > 0.005f)
                {
                    heroFrontRumpR.position = plantedArmPosR;
                    heroFrontRumpR.rotation = plantedArmRotR;
                    heroFrontRumpR.localScale = invChestScale;
                }
            }

            // Ground-floor safety clamp using actual ankle joints (NOT IK helper Toes1 bones!) so paws stay flush ON TOP of Meadow_Ground (y = 0)!
            if (heroIsGroundedNow && flop > 0.01f)
            {
                float minAnkleY = float.MaxValue;
                if (heroFrontAnkleL != null) minAnkleY = Mathf.Min(minAnkleY, heroFrontAnkleL.position.y);
                if (heroFrontAnkleR != null) minAnkleY = Mathf.Min(minAnkleY, heroFrontAnkleR.position.y);
                if (heroBackAnkleL != null) minAnkleY = Mathf.Min(minAnkleY, heroBackAnkleL.position.y);
                if (heroBackAnkleR != null) minAnkleY = Mathf.Min(minAnkleY, heroBackAnkleR.position.y);

                const float minAnkleClearanceY = 0.022f;
                if (minAnkleY < minAnkleClearanceY)
                {
                    heroRabbit.position += Vector3.up * (minAnkleClearanceY - minAnkleY);
                }
            }

            // 3. Head & Neck: tired rest kept well above paws -> in Beat 4 looks directly & warmly at the camera smiling!
            float camLookYaw = 0f;
            float camLookPitch = 0f;
            if (heroSmileBlend > 0.01f && mainCamera != null && heroHeadBone != null)
            {
                Vector3 toCam = mainCamera.transform.position - heroHeadBone.position;
                Vector3 toCamFlat = new Vector3(toCam.x, 0f, toCam.z);
                if (toCamFlat.sqrMagnitude > 0.001f)
                {
                    float bodyYaw = heroRabbit.eulerAngles.y;
                    float desiredYaw = Mathf.Atan2(toCamFlat.x, toCamFlat.z) * Mathf.Rad2Deg;
                    camLookYaw = Mathf.Clamp(Mathf.DeltaAngle(bodyYaw, desiredYaw), -32f, 32f) * heroSmileBlend;
                    float elevDeg = Mathf.Atan2(toCam.y, toCamFlat.magnitude) * Mathf.Rad2Deg;
                    camLookPitch = Mathf.Clamp(-elevDeg * 0.72f, -20f, 10f) * heroSmileBlend;
                }
            }

            float headPitchWorld = heroTiredBlend * 3.5f + heroCollapseImpactBounce * 8.5f + camLookPitch - heave * 1.4f * pant;
            float headTiltWorld = heroSmileBlend * Mathf.Sin(t * 1.8f) * 5.5f;
            if (heroNeckBone != null && (Mathf.Abs(headPitchWorld) > 0.1f || Mathf.Abs(headTiltWorld) > 0.1f || Mathf.Abs(camLookYaw) > 0.1f))
            {
                RotateBoneWorld(heroNeckBone, Vector3.up, camLookYaw * 0.45f);
                RotateBoneWorld(heroNeckBone, rAxis, headPitchWorld * 0.45f);
                RotateBoneWorld(heroNeckBone, fAxis, headTiltWorld * 0.40f);
            }
            if (heroHeadBone != null && (Mathf.Abs(headPitchWorld) > 0.1f || Mathf.Abs(headTiltWorld) > 0.1f || Mathf.Abs(camLookYaw) > 0.1f))
            {
                RotateBoneWorld(heroHeadBone, Vector3.up, camLookYaw * 0.55f);
                RotateBoneWorld(heroHeadBone, rAxis, headPitchWorld * 0.55f);
                RotateBoneWorld(heroHeadBone, fAxis, headTiltWorld * 0.60f);
            }

            // 4. Ears: flopped softly BACKWARD (+rAxis = backward!) while exhausted -> perked up when smiling!
            float earBackDroop = heroTiredBlend * 24f + heroCollapseImpactBounce * 12f - heroSmileBlend * 10f - heave * 1.6f * pant;
            float earSplay = heroTiredBlend * 14f;
            float earWiggleL = heroSmileBlend * Mathf.Sin(t * 4.8f) * 9.0f;
            float earWiggleR = heroSmileBlend * Mathf.Sin(t * 4.8f + 0.9f) * 9.0f;
            if (heroEarLBone != null)
            {
                RotateBoneWorld(heroEarLBone, rAxis, earBackDroop * 0.65f);
                RotateBoneWorld(heroEarLBone, fAxis, earSplay + earWiggleL);
            }
            if (heroEarL1Bone != null)
            {
                RotateBoneWorld(heroEarL1Bone, rAxis, earBackDroop * 0.35f);
                RotateBoneWorld(heroEarL1Bone, fAxis, earWiggleL * 0.5f);
            }
            if (heroEarRBone != null)
            {
                RotateBoneWorld(heroEarRBone, rAxis, earBackDroop * 0.65f);
                RotateBoneWorld(heroEarRBone, fAxis, -earSplay - earWiggleR);
            }
            if (heroEarR1Bone != null)
            {
                RotateBoneWorld(heroEarR1Bone, rAxis, earBackDroop * 0.35f);
                RotateBoneWorld(heroEarR1Bone, fAxis, -earWiggleR * 0.5f);
            }
        }

        private static void RotateBoneWorld(Transform bone, Vector3 worldAxis, float degrees)
        {
            if (bone == null || Mathf.Abs(degrees) < 0.01f) return;
            bone.rotation = Quaternion.AngleAxis(degrees, worldAxis) * bone.rotation;
        }

        private void EmitPantingBreathPuff(float intensity)
        {
            if (heroPantParticles == null || intensity < 0.20f) return;

            Vector3 mouthPos = heroNoseBone != null
                ? heroNoseBone.position + heroRabbit.forward * 0.045f - Vector3.up * 0.018f
                : (heroHeadAnchor != null
                    ? heroHeadAnchor.position + heroRabbit.forward * 0.14f - Vector3.up * 0.05f
                    : heroCollapsePos + new Vector3(0f, 0.22f, 0.24f));

            for (int k = 0; k < 3; k++)
            {
                Vector3 jitter = new Vector3(
                    Random.Range(-0.015f, 0.015f),
                    Random.Range(-0.010f, 0.012f),
                    Random.Range(-0.010f, 0.015f));
                var ep = new ParticleSystem.EmitParams
                {
                    position = mouthPos + jitter,
                    velocity = heroRabbit.forward * Random.Range(0.14f, 0.24f) + Vector3.up * Random.Range(0.05f, 0.12f) + jitter * 1.2f
                };
                heroPantParticles.Emit(ep, 1);
            }
        }

        private void UpdateCamera(float t)
        {
            if (mainCamera == null) return;

            Vector3 camPos;
            Vector3 lookAt;
            float fov = 46f;

            Vector3 heroCurrPos = heroRabbit != null ? heroRabbit.position : heroCollapsePos;
            Vector3 heroFace = heroCollapsePos + Vector3.up * Mathf.Max(0.24f, heroFaceY - 0.12f);

            if (t < 6.0f)
            {
                // Beat 1: Oblique rear-left tracking shot clearly showing the hero running last in the foreground
                // with a distinct gap behind the pack of 8 friends bounding ahead across the Rabbit Kingdom meadow!
                float u = Smooth01(t / 6.0f);
                camPos = Vector3.Lerp(new Vector3(-4.6f, 3.6f, -18.8f), new Vector3(-3.4f, 2.7f, -3.6f), u);
                lookAt = Vector3.Lerp(new Vector3(0.2f, 0.45f, -10.8f), new Vector3(0.1f, 0.55f, 4.2f), u);
                fov = 48f;
            }
            else if (t < 10.8f)
            {
                // Beat 2: Front-side medium-close shot watching hero stagger, FLOP FORWARD onto the grass, and visibly pant!
                float u = Smooth01((t - 6.0f) / 4.8f);
                camPos = Vector3.Lerp(new Vector3(2.45f, 1.15f, 7.95f), new Vector3(1.18f, 0.52f, 6.72f), u);
                lookAt = Vector3.Lerp(heroCurrPos + Vector3.up * 0.34f, heroCollapsePos + new Vector3(0f, 0.18f, 0.12f), Smooth01(u * 1.15f));
                fov = Mathf.Lerp(43f, 35f, u);
            }
            else if (t < 14.8f)
            {
                // Beat 3a: Over-the-shoulder two-plane shot!
                // Flopped panting hero in the foreground + ALL 8 rabbit friends ahead turning around and sprinting/jumping BACK!
                float u = Smooth01((t - 10.8f) / 4.0f);
                camPos = Vector3.Lerp(new Vector3(-1.95f, 1.18f, 3.05f), new Vector3(-2.35f, 1.48f, 2.35f), u);
                lookAt = Vector3.Lerp(new Vector3(0.05f, 0.42f, 12.6f), new Vector3(0.0f, 0.38f, 9.6f), u);
                fov = Mathf.Lerp(44f, 46f, u);
            }
            else if (t < 18.2f)
            {
                // Beat 3b: Gliding side-behind tracking shot watching friends run all the way up & form a caring circle around hero!
                float u = Smooth01((t - 14.8f) / 3.4f);
                camPos = Vector3.Lerp(new Vector3(-2.35f, 1.48f, 2.35f), new Vector3(2.15f, 1.18f, 3.75f), u);
                lookAt = Vector3.Lerp(new Vector3(0.0f, 0.38f, 9.6f), heroCollapsePos + new Vector3(-0.25f, 0.34f, 0.30f), u);
                fov = Mathf.Lerp(46f, 40f, u);
            }
            else
            {
                // Beat 4: Warm intimate front-3/4 close-up on hero surrounded by caring/hopping friends -> melts into joyful smile!
                float u = Smooth01((t - 18.2f) / 7.2f);
                Vector3 p0 = heroCollapsePos + new Vector3(0.66f, 0.48f, 1.36f);
                Vector3 p1 = heroCollapsePos + new Vector3(1.16f, 0.78f, 2.08f);
                camPos = Vector3.Lerp(p0, p1, u);
                lookAt = Vector3.Lerp(heroFace, heroCollapsePos + new Vector3(-0.18f, 0.36f, 0.08f), u);
                fov = Mathf.Lerp(34f, 40f, u);
            }

            mainCamera.fieldOfView = fov;
            mainCamera.transform.position = camPos;
            Vector3 dir = lookAt - camPos;
            if (dir.sqrMagnitude > 0.0001f)
                mainCamera.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        private void BuildMeadowParticles()
        {
            generatedSoftCircleTex = CreateSoftCircleTexture(64);
            Shader partShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");

            // 1. Very small, delicate white breath-puff particles for exhausted panting
            Material puffMat = new Material(partShader);
            if (puffMat.HasProperty("_BaseMap")) puffMat.SetTexture("_BaseMap", generatedSoftCircleTex);
            puffMat.mainTexture = generatedSoftCircleTex;
            if (puffMat.HasProperty("_BaseColor")) puffMat.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.48f));
            if (puffMat.HasProperty("_Surface")) puffMat.SetFloat("_Surface", 1f);
            if (puffMat.HasProperty("_ZWrite")) puffMat.SetFloat("_ZWrite", 0f);
            puffMat.renderQueue = 3100;

            GameObject pantObj = new GameObject("Hero_Pant_BreathPuffs");
            heroPantParticles = pantObj.AddComponent<ParticleSystem>();
            heroPantParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var pm = heroPantParticles.main;
            pm.playOnAwake = false;
            pm.loop = false;
            pm.simulationSpace = ParticleSystemSimulationSpace.World;
            pm.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.54f);
            pm.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            pm.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.032f);
            pm.startColor = new Color(1f, 0.99f, 0.97f, 0.42f);
            var pem = heroPantParticles.emission;
            pem.rateOverTime = 0f;
            var psize = heroPantParticles.sizeOverLifetime;
            psize.enabled = true;
            psize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.55f, 1f, 1.35f));
            var pcol = heroPantParticles.colorOverLifetime;
            pcol.enabled = true;
            Gradient pg = new Gradient();
            pg.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.42f, 0f), new GradientAlphaKey(0f, 1f) });
            pcol.color = pg;
            var prend = pantObj.GetComponent<ParticleSystemRenderer>();
            prend.sharedMaterial = puffMat;
            prend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 2. Warm sunlit floating meadow pollen / golden dust motes
            Material moteMat = new Material(partShader);
            if (moteMat.HasProperty("_BaseMap")) moteMat.SetTexture("_BaseMap", generatedSoftCircleTex);
            moteMat.mainTexture = generatedSoftCircleTex;
            if (moteMat.HasProperty("_BaseColor")) moteMat.SetColor("_BaseColor", new Color(1f, 0.96f, 0.78f, 0.75f));
            if (moteMat.HasProperty("_Surface")) moteMat.SetFloat("_Surface", 1f);
            if (moteMat.HasProperty("_Blend")) moteMat.SetFloat("_Blend", 2f);
            if (moteMat.HasProperty("_SrcBlend")) moteMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (moteMat.HasProperty("_DstBlend")) moteMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (moteMat.HasProperty("_ZWrite")) moteMat.SetFloat("_ZWrite", 0f);
            moteMat.renderQueue = 3110;

            GameObject moteObj = new GameObject("Meadow_Sunlit_PollenMotes");
            moteObj.transform.position = heroCollapsePos + new Vector3(0f, 1.8f, 0f);
            meadowAmbientParticles = moteObj.AddComponent<ParticleSystem>();
            meadowAmbientParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var mm = meadowAmbientParticles.main;
            mm.playOnAwake = false;
            mm.loop = true;
            mm.prewarm = true;
            mm.simulationSpace = ParticleSystemSimulationSpace.World;
            mm.maxParticles = 140;
            mm.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7.5f);
            mm.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.25f);
            mm.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.055f);
            mm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.96f, 0.76f, 0.65f),
                new Color(0.95f, 1.0f, 0.86f, 0.55f));
            var mem = meadowAmbientParticles.emission;
            mem.rateOverTime = 20f;
            var msh = meadowAmbientParticles.shape;
            msh.enabled = true;
            msh.shapeType = ParticleSystemShapeType.Box;
            msh.scale = new Vector3(16f, 3.8f, 22f);
            var mnoise = meadowAmbientParticles.noise;
            mnoise.enabled = true;
            mnoise.strength = 0.25f;
            mnoise.frequency = 0.35f;
            var mcol = meadowAmbientParticles.colorOverLifetime;
            mcol.enabled = true;
            Gradient mg = new Gradient();
            mg.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.75f, 0.25f), new GradientAlphaKey(0.75f, 0.75f), new GradientAlphaKey(0f, 1f) });
            mcol.color = mg;
            var mrend = moteObj.GetComponent<ParticleSystemRenderer>();
            mrend.sharedMaterial = moteMat;
            mrend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meadowAmbientParticles.Play();
        }

        private static Texture2D CreateSoftCircleTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Exp(-r * r * 4.5f) * Mathf.Clamp01(1f - r);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private void BuildOverlayUI()
        {
            var cObj = new GameObject("MeadowRace_OverlayCanvas");
            overlayCanvas = cObj.AddComponent<Canvas>();
            overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            overlayCanvas.sortingOrder = 200;

            var scaler = cObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Speech bubble container for caring friend's 👀 reaction (rendered beneath Fade_Overlay)
            var bContObj = new GameObject("Meadow_EyesBubble_Container", typeof(RectTransform));
            bContObj.transform.SetParent(cObj.transform, false);
            eyesBubbleContainer = bContObj.GetComponent<RectTransform>();
            eyesBubbleContainer.anchorMin = Vector2.zero;
            eyesBubbleContainer.anchorMax = Vector2.one;
            eyesBubbleContainer.offsetMin = Vector2.zero;
            eyesBubbleContainer.offsetMax = Vector2.zero;
            BuildEyesReactionBubble();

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

            var tObj = new GameObject("TheEnd_Text", typeof(RectTransform));
            tObj.transform.SetParent(cObj.transform, false);
            endTextGroup = tObj.AddComponent<CanvasGroup>();
            endTextGroup.alpha = 0f;
            var txt = tObj.AddComponent<Text>();
            txt.text = "The End";
            txt.font = uiFont;
            txt.fontSize = 96;
            txt.fontStyle = FontStyle.Italic;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = new Color(1f, 0.96f, 0.86f, 1f);
            txt.raycastTarget = false;
            var tRt = tObj.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0.5f, 0.5f);
            tRt.anchorMax = new Vector2(0.5f, 0.5f);
            tRt.sizeDelta = new Vector2(900f, 200f);
        }

        private void BuildEyesReactionBubble()
        {
            if (eyesBubbleContainer == null) return;

            Texture2D bgTex = Resources.Load<Texture2D>("CutsceneEmojis/speech_bubble");
            Texture2D eyesTex = Resources.Load<Texture2D>("CutsceneEmojis/emoji_eyes");
            if (bgTex != null)
                eyesBubbleBgSprite = Sprite.Create(bgTex, new Rect(0f, 0f, bgTex.width, bgTex.height), new Vector2(0.5f, 0.5f), 100f);
            if (eyesTex != null)
                eyesEmojiSprite = Sprite.Create(eyesTex, new Rect(0f, 0f, eyesTex.width, eyesTex.height), new Vector2(0.5f, 0.5f), 100f);

            var bObj = new GameObject("Friend_Eyes_Bubble", typeof(RectTransform));
            bObj.transform.SetParent(eyesBubbleContainer, false);
            eyesBubbleRt = bObj.GetComponent<RectTransform>();
            eyesBubbleRt.anchorMin = new Vector2(0.5f, 0.5f);
            eyesBubbleRt.anchorMax = new Vector2(0.5f, 0.5f);
            eyesBubbleRt.pivot = new Vector2(0.5f, 0f);
            eyesBubbleRt.sizeDelta = new Vector2(124f, 124f);

            eyesBubbleGroup = bObj.AddComponent<CanvasGroup>();
            eyesBubbleGroup.alpha = 0f;

            var bgImg = bObj.AddComponent<Image>();
            bgImg.sprite = eyesBubbleBgSprite;
            bgImg.preserveAspect = true;
            bgImg.raycastTarget = false;

            var iconObj = new GameObject("Eyes_Icon", typeof(RectTransform));
            iconObj.transform.SetParent(bObj.transform, false);
            var iRt = iconObj.GetComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0.5f, 0.5f);
            iRt.anchorMax = new Vector2(0.5f, 0.5f);
            iRt.anchoredPosition = new Vector2(0f, 12f);
            iRt.sizeDelta = new Vector2(72f, 72f);

            var iconImg = iconObj.AddComponent<Image>();
            iconImg.sprite = eyesEmojiSprite;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            bObj.SetActive(false);

            // Hero reply wide speech bubble: 「😵‍💫😁✨」 after standing up & smiling at camera!
            Texture2D wideTex = Resources.Load<Texture2D>("CutsceneEmojis/speech_bubble_wide");
            Texture2D dizzyTex = Resources.Load<Texture2D>("CutsceneEmojis/emoji_dizzy");
            Texture2D grinTex = Resources.Load<Texture2D>("CutsceneEmojis/emoji_grin");
            Texture2D sparkTex = Resources.Load<Texture2D>("CutsceneEmojis/emoji_sparkles");
            if (wideTex != null)
                wideBubbleBgSprite = Sprite.Create(wideTex, new Rect(0f, 0f, wideTex.width, wideTex.height), new Vector2(0.5f, 0.5f), 100f);
            if (dizzyTex != null)
                dizzyEmojiSprite = Sprite.Create(dizzyTex, new Rect(0f, 0f, dizzyTex.width, dizzyTex.height), new Vector2(0.5f, 0.5f), 100f);
            if (grinTex != null)
                grinEmojiSprite = Sprite.Create(grinTex, new Rect(0f, 0f, grinTex.width, grinTex.height), new Vector2(0.5f, 0.5f), 100f);
            if (sparkTex != null)
                sparklesEmojiSprite = Sprite.Create(sparkTex, new Rect(0f, 0f, sparkTex.width, sparkTex.height), new Vector2(0.5f, 0.5f), 100f);

            var hObj = new GameObject("Hero_Reply_Bubble", typeof(RectTransform));
            hObj.transform.SetParent(eyesBubbleContainer, false);
            heroReplyBubbleRt = hObj.GetComponent<RectTransform>();
            heroReplyBubbleRt.anchorMin = new Vector2(0.5f, 0.5f);
            heroReplyBubbleRt.anchorMax = new Vector2(0.5f, 0.5f);
            heroReplyBubbleRt.pivot = new Vector2(0.5f, 0f);
            heroReplyBubbleRt.sizeDelta = new Vector2(268f, 134f);

            heroReplyBubbleGroup = hObj.AddComponent<CanvasGroup>();
            heroReplyBubbleGroup.alpha = 0f;

            var hBg = hObj.AddComponent<Image>();
            hBg.sprite = wideBubbleBgSprite;
            hBg.preserveAspect = true;
            hBg.raycastTarget = false;

            Sprite[] replyIcons = { dizzyEmojiSprite, grinEmojiSprite, sparklesEmojiSprite };
            float[] replyOffsetsX = { -74f, 0f, 74f };
            for (int k = 0; k < 3; k++)
            {
                var eObj = new GameObject("ReplyIcon_" + k, typeof(RectTransform));
                eObj.transform.SetParent(hObj.transform, false);
                var eRt = eObj.GetComponent<RectTransform>();
                eRt.anchorMin = new Vector2(0.5f, 0.5f);
                eRt.anchorMax = new Vector2(0.5f, 0.5f);
                eRt.anchoredPosition = new Vector2(replyOffsetsX[k], 12f);
                eRt.sizeDelta = new Vector2(68f, 68f);

                var eImg = eObj.AddComponent<Image>();
                eImg.sprite = replyIcons[k];
                eImg.preserveAspect = true;
                eImg.raycastTarget = false;
            }

            hObj.SetActive(false);

            // Two friend reaction bubbles after hero's 「😵‍💫😁✨」:
            // Center friend -> 「🤣」 (laughing), Outer-edge friend -> 「🙂」 (warm slight smile)
            Texture2D roflTex = Resources.Load<Texture2D>("CutsceneEmojis/emoji_rofl");
            Texture2D slightSmileTex = Resources.Load<Texture2D>("CutsceneEmojis/emoji_slight_smile");
            if (roflTex != null)
                roflEmojiSprite = Sprite.Create(roflTex, new Rect(0f, 0f, roflTex.width, roflTex.height), new Vector2(0.5f, 0.5f), 100f);
            if (slightSmileTex != null)
                slightSmileEmojiSprite = Sprite.Create(slightSmileTex, new Rect(0f, 0f, slightSmileTex.width, slightSmileTex.height), new Vector2(0.5f, 0.5f), 100f);

            CreateSingleEmojiBubble("Friend_Rofl_Bubble", roflEmojiSprite, 118f, 68f, out roflBubbleRt, out roflBubbleGroup);
            CreateSingleEmojiBubble("Friend_SmileReply_Bubble", slightSmileEmojiSprite, 112f, 64f, out smileReplyBubbleRt, out smileReplyBubbleGroup);
        }

        private void CreateSingleEmojiBubble(
            string objName,
            Sprite emojiSprite,
            float bubbleSize,
            float iconSize,
            out RectTransform bubbleRt,
            out CanvasGroup bubbleGroup)
        {
            var obj = new GameObject(objName, typeof(RectTransform));
            obj.transform.SetParent(eyesBubbleContainer, false);
            bubbleRt = obj.GetComponent<RectTransform>();
            bubbleRt.anchorMin = new Vector2(0.5f, 0.5f);
            bubbleRt.anchorMax = new Vector2(0.5f, 0.5f);
            bubbleRt.pivot = new Vector2(0.5f, 0f);
            bubbleRt.sizeDelta = new Vector2(bubbleSize, bubbleSize);

            bubbleGroup = obj.AddComponent<CanvasGroup>();
            bubbleGroup.alpha = 0f;

            var bg = obj.AddComponent<Image>();
            bg.sprite = eyesBubbleBgSprite;
            bg.preserveAspect = true;
            bg.raycastTarget = false;

            var iconObj = new GameObject("Icon", typeof(RectTransform));
            iconObj.transform.SetParent(obj.transform, false);
            var iRt = iconObj.GetComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0.5f, 0.5f);
            iRt.anchorMax = new Vector2(0.5f, 0.5f);
            iRt.anchoredPosition = new Vector2(0f, bubbleSize * 0.10f);
            iRt.sizeDelta = new Vector2(iconSize, iconSize);

            var iImg = iconObj.AddComponent<Image>();
            iImg.sprite = emojiSprite;
            iImg.preserveAspect = true;
            iImg.raycastTarget = false;

            obj.SetActive(false);
        }

        private void UpdateEyesReactionBubble(float t)
        {
            if (eyesBubbleRt == null || eyesBubbleGroup == null || mainCamera == null || eyesBubbleContainer == null)
                return;
            if (tracks == null || EyesBubbleRacerIndex >= tracks.Length || tracks[EyesBubbleRacerIndex].transform == null)
                return;

            float dt = t - EyesBubbleAppearTime;
            if (dt < 0f || t >= EyesBubbleFadeOutEnd)
            {
                if (eyesBubbleRt.gameObject.activeSelf)
                    eyesBubbleRt.gameObject.SetActive(false);
                return;
            }

            Vector3 worldAnchor = tracks[EyesBubbleRacerIndex].transform.position + Vector3.up * 0.78f;
            Vector3 screenPos = mainCamera.WorldToScreenPoint(worldAnchor);
            if (screenPos.z <= 0.1f)
            {
                if (eyesBubbleRt.gameObject.activeSelf)
                    eyesBubbleRt.gameObject.SetActive(false);
                return;
            }

            // Keep cleanly inside visible viewport margins
            float sxNorm = screenPos.x / Mathf.Max(1f, Screen.width);
            float syNorm = screenPos.y / Mathf.Max(1f, Screen.height);
            if (sxNorm < 0.04f || sxNorm > 0.96f || syNorm < 0.04f || syNorm > 0.94f)
            {
                if (eyesBubbleRt.gameObject.activeSelf)
                    eyesBubbleRt.gameObject.SetActive(false);
                return;
            }

            if (!eyesBubbleRt.gameObject.activeSelf)
                eyesBubbleRt.gameObject.SetActive(true);

            Rect canvasRect = eyesBubbleContainer.rect;
            float floatBob = Mathf.Sin(t * 3.6f) * 6.0f;
            eyesBubbleRt.anchoredPosition = new Vector2((sxNorm - 0.5f) * canvasRect.width, (syNorm - 0.5f) * canvasRect.height + floatBob);

            float popU = Mathf.Clamp01(dt / 0.35f);
            float elastic = popU < 1f
                ? (1f + Mathf.Sin(popU * Mathf.PI) * 0.25f) * Smooth01(Mathf.Clamp01(popU * 1.45f))
                : 1f;
            float depthScale = Mathf.Clamp(5.2f / Mathf.Max(1.8f, screenPos.z), 0.72f, 1.15f);
            eyesBubbleRt.localScale = Vector3.one * (elastic * depthScale);

            float alphaIn = Mathf.Clamp01(dt / 0.18f);
            float alphaOut = t > EyesBubbleFadeOutStart
                ? 1f - Smooth01((t - EyesBubbleFadeOutStart) / (EyesBubbleFadeOutEnd - EyesBubbleFadeOutStart))
                : 1f;
            eyesBubbleGroup.alpha = alphaIn * alphaOut;
        }

        private void UpdateHeroReplyBubble(float t)
        {
            if (heroReplyBubbleRt == null || heroReplyBubbleGroup == null || mainCamera == null || eyesBubbleContainer == null || heroRabbit == null)
                return;

            float dt = t - HeroReplyAppearTime;
            if (dt < 0f || t >= FadeOutStart + 1.2f)
            {
                if (heroReplyBubbleRt.gameObject.activeSelf)
                    heroReplyBubbleRt.gameObject.SetActive(false);
                return;
            }

            Vector3 headAnchorPos = heroHeadBone != null
                ? heroHeadBone.position + Vector3.up * 0.42f
                : heroRabbit.position + Vector3.up * 0.86f;
            Vector3 screenPos = mainCamera.WorldToScreenPoint(headAnchorPos);
            if (screenPos.z <= 0.1f)
            {
                if (heroReplyBubbleRt.gameObject.activeSelf)
                    heroReplyBubbleRt.gameObject.SetActive(false);
                return;
            }

            if (!heroReplyBubbleRt.gameObject.activeSelf)
                heroReplyBubbleRt.gameObject.SetActive(true);

            Rect canvasRect = eyesBubbleContainer.rect;
            float sxNorm = Mathf.Clamp(screenPos.x / Mathf.Max(1f, Screen.width), 0.16f, 0.84f);
            float syNorm = Mathf.Clamp(screenPos.y / Mathf.Max(1f, Screen.height), 0.18f, 0.80f);
            float floatBob = Mathf.Sin(t * 3.2f) * 6.0f;
            heroReplyBubbleRt.anchoredPosition = new Vector2((sxNorm - 0.5f) * canvasRect.width, (syNorm - 0.5f) * canvasRect.height + floatBob);

            float popU = Mathf.Clamp01(dt / 0.38f);
            float elastic = popU < 1f
                ? (1f + Mathf.Sin(popU * Mathf.PI) * 0.24f) * Smooth01(Mathf.Clamp01(popU * 1.45f))
                : 1f;
            heroReplyBubbleRt.localScale = Vector3.one * elastic;
            heroReplyBubbleGroup.alpha = Mathf.Clamp01(dt / 0.20f);
        }

        private void UpdateFriendReplyBubble(RectTransform rt, CanvasGroup cg, int racerIndex, float appearTime, float bobPhase, float t)
        {
            if (rt == null || cg == null || mainCamera == null || eyesBubbleContainer == null)
                return;
            if (tracks == null || racerIndex >= tracks.Length || tracks[racerIndex].transform == null)
                return;

            float dt = t - appearTime;
            if (dt < 0f || t >= FadeOutStart + 1.2f)
            {
                if (rt.gameObject.activeSelf) rt.gameObject.SetActive(false);
                return;
            }

            Vector3 worldAnchor = tracks[racerIndex].transform.position + Vector3.up * 0.74f;
            Vector3 screenPos = mainCamera.WorldToScreenPoint(worldAnchor);
            if (screenPos.z <= 0.1f)
            {
                if (rt.gameObject.activeSelf) rt.gameObject.SetActive(false);
                return;
            }

            if (!rt.gameObject.activeSelf) rt.gameObject.SetActive(true);

            Rect canvasRect = eyesBubbleContainer.rect;
            float sxNorm = Mathf.Clamp(screenPos.x / Mathf.Max(1f, Screen.width), 0.08f, 0.92f);
            float syNorm = Mathf.Clamp(screenPos.y / Mathf.Max(1f, Screen.height), 0.12f, 0.84f);
            float floatBob = Mathf.Sin(t * 3.5f + bobPhase) * 6.0f;
            rt.anchoredPosition = new Vector2((sxNorm - 0.5f) * canvasRect.width, (syNorm - 0.5f) * canvasRect.height + floatBob);

            float popU = Mathf.Clamp01(dt / 0.36f);
            float elastic = popU < 1f
                ? (1f + Mathf.Sin(popU * Mathf.PI) * 0.26f) * Smooth01(Mathf.Clamp01(popU * 1.45f))
                : 1f;
            float depthScale = Mathf.Clamp(4.6f / Mathf.Max(2.0f, screenPos.z), 0.72f, 1.08f);
            rt.localScale = Vector3.one * (elastic * depthScale);
            cg.alpha = Mathf.Clamp01(dt / 0.18f);
        }

        private void UpdateOverlayUI(float t)
        {
            UpdateEyesReactionBubble(t);
            UpdateHeroReplyBubble(t);
            UpdateFriendReplyBubble(roflBubbleRt, roflBubbleGroup, CenterRoflRacerIndex, RoflReplyAppearTime, 0.6f, t);
            UpdateFriendReplyBubble(smileReplyBubbleRt, smileReplyBubbleGroup, EdgeSmileRacerIndex, SmileReplyAppearTime, 2.1f, t);

            if (fadeImage != null)
            {
                float alpha = 0f;
                if (t < 0.85f)
                    alpha = 1f - Smooth01(t / 0.85f);
                else if (showTheEndCard && t >= FadeOutStart)
                    alpha = Smooth01((t - FadeOutStart) / 1.6f);

                Color c = fadeImage.color;
                c.a = alpha;
                fadeImage.color = c;
            }

            if (endTextGroup != null)
            {
                if (showTheEndCard && t >= FadeOutStart + 0.8f && t < TotalDuration - 0.2f)
                {
                    float eStart = FadeOutStart + 0.8f;
                    float eHoldEnd = TotalDuration - 1.4f;
                    if (t < eStart + 1.4f)
                        endTextGroup.alpha = Smooth01((t - eStart) / 1.4f);
                    else if (t <= eHoldEnd)
                        endTextGroup.alpha = 1f;
                    else
                        endTextGroup.alpha = 1f - Smooth01((t - eHoldEnd) / 1.2f);
                }
                else
                {
                    endTextGroup.alpha = 0f;
                }
            }
        }

        private void ReturnToTitleScene()
        {
            if (returningToTitle) return;
            returningToTitle = true;
            Act3EndingMusicPlayer.StopImmediate();
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (!string.IsNullOrEmpty(titleSceneName))
                SceneManager.LoadScene(titleSceneName);
        }

        private static void SetAnimatorLocomotion(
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

        private static Transform FindChildByPartialName(Transform root, string partial)
        {
            string lower = partial.ToLowerInvariant();
            foreach (var tr in root.GetComponentsInChildren<Transform>(true))
            {
                if (tr.name.ToLowerInvariant().Contains(lower))
                    return tr;
            }
            return null;
        }

        private static Font LoadFont()
        {
            Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f == null)
                f = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return f;
        }

        private static bool CheckReplayPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.R);
#endif
        }

        private static bool CheckEscapePressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        private static float Smooth01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
