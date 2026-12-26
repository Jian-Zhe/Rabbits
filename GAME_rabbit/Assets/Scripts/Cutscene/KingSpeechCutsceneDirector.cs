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
    /// 1. (0.0 - 4.5s)   FPV gazing at the golden crown on a cushion; subtitle: 「這次肯定會不一樣。」
    /// 2. (4.5 - 9.5s)   Protagonist puts on the crown and holds the microphone ready.
    /// 3. (9.5 - 14.5s)  High aerial shot of Rabbit Kingdom plaza with 24 rabbits gathered in front of the podium.
    /// 4. (14.5 - 18.0s) Close-up dolly on the banner behind the podium: 「世界是虛擬的，但是...」
    /// 5. (18.0 - 23.0s) Protagonist walks up onto the podium and raises the microphone to begin speaking.
    /// 6. (23.0 - 24.8s) Soft fade out and transition seamlessly into Ending_MeadowRace_Cutscene.
    /// Press [Esc] to skip directly to the next scene, or [R] to replay.
    /// </summary>
    public class KingSpeechCutsceneDirector : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private Camera mainCamera;
        [SerializeField] private string nextSceneName = "Ending_MeadowRace_Cutscene";

        [Header("Set A — Backstage Crown & Hero")]
        [SerializeField] private Transform backstageCrown;
        [SerializeField] private Transform backstageHero;
        [SerializeField] private HeroRabbitExpressionController backstageHeroExpr;
        [SerializeField] private Transform backstageHeroCrown;
        [SerializeField] private Transform backstageHeroMic;

        [Header("Set B — Kingdom Plaza & Stage Hero")]
        [SerializeField] private Transform stageHero;
        [SerializeField] private HeroRabbitExpressionController stageHeroExpr;
        [SerializeField] private Transform stageHeroCrown;
        [SerializeField] private Transform stageHeroMic;
        [SerializeField] private Transform podiumBannerTarget;
        [SerializeField] private Transform[] crowdRabbits;

        [Header("Stage Positions")]
        [SerializeField] private Vector3 stageHeroStartPos = new Vector3(-1.55f, 0.20f, 4.35f);
        [SerializeField] private Vector3 stageHeroStandPos = new Vector3(0f, 0.60f, 4.35f);

        private Vector3 backstageCrownRestLocalPos;
        private Vector3 backstageHeroBasePos;
        private Animator backstageHeroAnimator;
        private Animator stageHeroAnimator;
        private Transform backstageFrontHipR;
        private Transform backstageFrontKneeR;
        private Transform backstageFrontAnkleR;
        private Transform stageFrontHipR;
        private Transform stageFrontKneeR;
        private Transform stageFrontAnkleR;
        private float backstageArmRaise;
        private float stageArmRaise;
        private Vector3[] crowdBasePos;
        private Quaternion[] crowdBaseRot;
        private bool sceneLoadStarted;
        private float elapsed;

        private Canvas overlayCanvas;
        private Image fadeImage;
        private CanvasGroup subtitleGroup;
        private Text subtitleText;
        private Font uiFont;

        private const float TotalDuration = 24.8f;

        private void Awake()
        {
            if (mainCamera == null) mainCamera = Camera.main;

            if (backstageHero != null)
            {
                backstageHeroBasePos = backstageHero.position;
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
                stageFrontHipR = FindChildByName(stageHero, "frontHip_R_015");
                stageFrontKneeR = FindChildByName(stageHero, "frontKnee_R_00");
                stageFrontAnkleR = FindChildByName(stageHero, "frontAnkle_R_016");
                if (stageHeroExpr == null)
                    stageHeroExpr = stageHero.GetComponentInChildren<HeroRabbitExpressionController>(true);
            }

            if (backstageHeroCrown != null)
                backstageCrownRestLocalPos = backstageHeroCrown.localPosition;

            if (crowdRabbits != null)
            {
                crowdBasePos = new Vector3[crowdRabbits.Length];
                crowdBaseRot = new Quaternion[crowdRabbits.Length];
                for (int i = 0; i < crowdRabbits.Length; i++)
                {
                    if (crowdRabbits[i] == null) continue;
                    crowdBasePos[i] = crowdRabbits[i].position;
                    crowdBaseRot[i] = crowdRabbits[i].rotation;
                    var anim = crowdRabbits[i].GetComponentInChildren<Animator>(true);
                    if (anim != null) anim.speed = 0f;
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
        }

        private void OnDestroy()
        {
            if (overlayCanvas != null)
                Destroy(overlayCanvas.gameObject);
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
            ApplyMicArmPose(backstageHero, backstageFrontHipR, backstageFrontKneeR, backstageFrontAnkleR, backstageArmRaise);
            ApplyMicArmPose(stageHero, stageFrontHipR, stageFrontKneeR, stageFrontAnkleR, stageArmRaise);
        }

        public void ResetTimeline()
        {
            elapsed = 0f;
            sceneLoadStarted = false;

            if (backstageHeroExpr != null)
            {
                backstageHeroExpr.SetShortTail(true);
                backstageHeroExpr.SetExpression(HeroExpression.Neutral, 0f);
            }
            if (stageHeroExpr != null)
            {
                stageHeroExpr.SetShortTail(true);
                stageHeroExpr.SetExpression(HeroExpression.Smile, 45f);
            }

            UpdateBackstage(0f);
            UpdatePlazaAndStage(0f);
            UpdateCamera(0f);
            UpdateOverlay(0f);
        }

        private void UpdateBackstage(float t)
        {
            // Show and subtly glint the table crown only during Beat 1 (0 - 4.5s)
            if (backstageCrown != null)
            {
                bool showTableCrown = t < 4.5f;
                if (backstageCrown.gameObject.activeSelf != showTableCrown)
                    backstageCrown.gameObject.SetActive(showTableCrown);
                if (showTableCrown)
                    backstageCrown.Rotate(0f, Time.deltaTime * 12f, 0f, Space.World);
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

            SetHeroLocomotion(backstageHeroAnimator, 0f, 0f);

            // Beat 2 (4.5 - 9.5s): Crown lowers onto head, paw raises mic into ready pose, proud nod & slight turn
            float crownU = Smooth01((t - 4.7f) / 1.45f);
            if (backstageHeroCrown != null)
            {
                Vector3 lifted = backstageCrownRestLocalPos + Vector3.up * 0.36f;
                backstageHeroCrown.localPosition = Vector3.Lerp(lifted, backstageCrownRestLocalPos, crownU);
                backstageHeroCrown.gameObject.SetActive(t >= 4.4f);
            }

            backstageArmRaise = Smooth01((t - 6.2f) / 1.25f);

            // Determined gentle smile after putting on the crown
            if (backstageHeroExpr != null)
            {
                backstageHeroExpr.SetShortTail(true);
                float smileW = Smooth01((t - 5.6f) / 1.2f) * 40f;
                backstageHeroExpr.frustratedWeight = 0f;
                backstageHeroExpr.confusedWeight = 0f;
                backstageHeroExpr.smileWeight = smileW;
                backstageHeroExpr.ApplyExpressionState();
            }

            // Subtle nod after crown lands, then turn slightly toward the exit/stage
            float nod = (t >= 6.0f && t <= 7.0f) ? Mathf.Sin(((t - 6.0f) / 1.0f) * Mathf.PI) * 7.5f : 0f;
            float turnY = Smooth01((t - 7.8f) / 1.6f) * -28f;
            float breath = Mathf.Sin(t * 2.4f) * 0.008f;
            backstageHero.position = backstageHeroBasePos + Vector3.up * breath;
            backstageHero.rotation = Quaternion.Euler(nod, turnY, 0f);
        }

        private void UpdatePlazaAndStage(float t)
        {
            // Gentle excited crowd breathing & swaying facing the podium
            if (crowdRabbits != null && crowdBasePos != null)
            {
                for (int i = 0; i < crowdRabbits.Length; i++)
                {
                    var rt = crowdRabbits[i];
                    if (rt == null) continue;
                    float ph = i * 0.87f;
                    float bob = Mathf.Abs(Mathf.Sin(t * (2.6f + (i % 3) * 0.45f) + ph)) * 0.045f;
                    float exciteHop = (t >= 18.0f && t <= 22.8f && (i % 3 == 0))
                        ? Mathf.Abs(Mathf.Sin((t - 18.0f) * 5.6f + ph)) * 0.14f
                        : 0f;
                    float sway = Mathf.Sin(t * 1.9f + ph) * 5f;
                    rt.position = crowdBasePos[i] + Vector3.up * (bob + exciteHop);
                    rt.rotation = crowdBaseRot[i] * Quaternion.Euler(0f, sway, 0f);
                }
            }

            if (stageHero == null) return;

            if (t < 18.0f)
            {
                // Keep hero ready at the side step of the dais
                stageHero.position = stageHeroStartPos;
                stageHero.rotation = Quaternion.Euler(0f, 105f, 0f);
                SetHeroLocomotion(stageHeroAnimator, 0f, 0f);
                stageArmRaise = 0.12f;
            }
            else if (t < 20.2f)
            {
                // Beat 5a: Walk up onto center of Royal_Dais_Top and face the crowd (-Z = yaw 180)
                float u = Smooth01((t - 18.0f) / 2.2f);
                Vector3 p = Vector3.Lerp(stageHeroStartPos, stageHeroStandPos, u);
                p.y += Mathf.Abs(Mathf.Sin(u * Mathf.PI * 3f)) * 0.05f;
                float yaw = Mathf.LerpAngle(105f, 180f, Smooth01((u - 0.15f) / 0.85f));
                stageHero.position = p;
                stageHero.rotation = Quaternion.Euler(0f, yaw, 0f);
                SetHeroLocomotion(stageHeroAnimator, 1.0f, 1.0f);
                stageArmRaise = 0.12f;
            }
            else
            {
                // Beat 5b: Raise microphone up ready to speak & calm determined breath
                float raiseU = Smooth01((t - 20.3f) / 1.55f);
                float breath = Mathf.Sin((t - 20.2f) * 2.2f) * 0.01f;
                stageHero.position = stageHeroStandPos + Vector3.up * breath;
                stageHero.rotation = Quaternion.Euler(-3f * raiseU, 180f, 0f);
                SetHeroLocomotion(stageHeroAnimator, 0f, 0f);
                stageArmRaise = Mathf.Lerp(0.12f, 1.0f, raiseU);
            }

            if (stageHeroExpr != null)
            {
                stageHeroExpr.SetShortTail(true);
                stageHeroExpr.frustratedWeight = 0f;
                stageHeroExpr.confusedWeight = 0f;
                stageHeroExpr.smileWeight = 48f;
                stageHeroExpr.ApplyExpressionState();
            }
        }

        private void UpdateCamera(float t)
        {
            if (mainCamera == null) return;

            Vector3 camPos;
            Vector3 lookAt;
            float fov = 44f;

            if (t < 4.5f)
            {
                // Beat 1: First-person gaze at the golden crown resting on the cushion
                float u = Smooth01(t / 4.5f);
                Vector3 cBase = backstageCrown != null ? backstageCrown.position : new Vector3(-80f, 0.88f, 0f);
                camPos = Vector3.Lerp(cBase + new Vector3(0f, 0.46f, -0.82f), cBase + new Vector3(0f, 0.34f, -0.58f), u);
                lookAt = cBase + Vector3.up * 0.03f;
                fov = 40f;
            }
            else if (t < 9.5f)
            {
                // Beat 2: Front-3/4 shot of protagonist putting on crown & holding microphone
                float u = Smooth01((t - 4.5f) / 5.0f);
                Vector3 hBase = backstageHeroBasePos;
                camPos = Vector3.Lerp(hBase + new Vector3(0.62f, 0.72f, 1.48f), hBase + new Vector3(0.45f, 0.66f, 1.24f), u);
                lookAt = hBase + Vector3.up * 0.48f;
                fov = 38f;
            }
            else if (t < 14.5f)
            {
                // Beat 3: High aerial shot over Rabbit Kingdom plaza & gathered crowd
                float u = Smooth01((t - 9.5f) / 5.0f);
                camPos = Vector3.Lerp(new Vector3(-9.5f, 13.5f, -13.5f), new Vector3(-4.2f, 8.8f, -6.8f), u);
                lookAt = Vector3.Lerp(new Vector3(0f, 0.6f, 2.0f), new Vector3(0f, 1.1f, 3.8f), u);
                fov = 48f;
            }
            else if (t < 18.0f)
            {
                // Beat 4: Dolly close-up on the banner ("世界是虛擬的，但是...")
                float u = Smooth01((t - 14.5f) / 3.5f);
                Vector3 bannerCenter = podiumBannerTarget != null ? podiumBannerTarget.position : new Vector3(0f, 2.02f, 5.33f);
                camPos = Vector3.Lerp(bannerCenter + new Vector3(0.55f, 0.25f, -4.15f), bannerCenter + new Vector3(0f, 0.04f, -3.15f), u);
                lookAt = bannerCenter;
                fov = 42f;
            }
            else
            {
                // Beat 5 & 6: Heroic low front-3/4 shot showing protagonist stepping up, raising mic, banner behind
                float u = Smooth01((t - 18.0f) / 6.0f);
                camPos = Vector3.Lerp(new Vector3(1.38f, 1.16f, 1.18f), new Vector3(0.52f, 1.14f, 2.02f), u);
                lookAt = Vector3.Lerp(new Vector3(-0.35f, 1.18f, 4.45f), new Vector3(0f, 1.26f, 4.65f), u);
                fov = Mathf.Lerp(40f, 36f, u);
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

            // Black fade overlay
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

            // Subtle dark-gold subtitle bar at bottom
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

        private void UpdateOverlay(float t)
        {
            if (fadeImage != null)
            {
                float alpha = 0f;
                if (t < 0.85f)
                    alpha = 1f - Smooth01(t / 0.85f);
                else if (t >= 23.0f)
                    alpha = Smooth01((t - 23.0f) / 1.55f);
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

        private static void SetHeroLocomotion(Animator anim, float speed, float moveY)
        {
            if (anim == null || anim.runtimeAnimatorController == null) return;
            anim.SetBool("IsGrounded", true);
            anim.SetBool("IsSprinting", false);
            anim.SetFloat("Speed", speed);
            anim.SetFloat("MoveY", moveY);
            anim.SetFloat("MoveX", 0f);
            anim.SetFloat("VerticalVelocity", 0f);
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
