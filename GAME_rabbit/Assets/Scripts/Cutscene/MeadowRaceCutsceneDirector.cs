using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace MiniProject.Cutscene
{
    /// <summary>
    /// Act 3 Ending Cutscene — Meadow Race (Assets/Scenes/Ending_MeadowRace_Cutscene.unity):
    /// 1. (0.0 - 7.0s)  High aerial establishing shot: pack of rabbits racing toward the finish Oak tree,
    ///                  with the protagonist trailing in last place.
    /// 2. (7.0 - 11.5s) Low front-3/4 finish shot: protagonist finally arrives while others gather happily.
    /// 3. (11.5 - 16.0s) Close-up: protagonist shows frustrated frown (Expr_Frustrated).
    /// 4. (16.0 - 19.2s) Over-the-shoulder glance toward the cheerful rabbits gathered under the tree.
    /// 5. (19.2 - 24.2s) Close-up: protagonist's frown melts into a warm smile (Expr_Smile).
    /// 6. (24.2 - 26.8s) Soft fade to black and "The End".
    /// Press [R] during Play Mode to replay from the beginning.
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

        private struct RacerTrack
        {
            public Transform transform;
            public Animator animator;
            public Vector3 startPos;
            public Vector3 gatherPos;
            public float arriveTime;
            public float phase;
            public float hopHeight;
            public float hopFreq;
            public float gatherYaw;
        }

        private RacerTrack[] tracks;
        private float elapsed;
        private bool returningToTitle;
        private Vector3 heroStartPos = new Vector3(0f, 0f, -14.5f);
        private Vector3 heroMidPos = new Vector3(0f, 0f, 2.0f);
        private Vector3 heroFinishPos = new Vector3(0f, 0f, 9.0f);
        private Transform heroHeadAnchor;
        private float heroFaceY = 0.45f;

        // Runtime fade & The End UI
        private Canvas overlayCanvas;
        private Image fadeImage;
        private CanvasGroup endTextGroup;
        private Font uiFont;

        private const float TotalDuration = 30.0f;

        private void Awake()
        {
            if (mainCamera == null) mainCamera = Camera.main;
            if (heroRabbit != null)
            {
                if (heroExpression == null)
                    heroExpression = heroRabbit.GetComponentInChildren<HeroRabbitExpressionController>(true);
                if (heroAnimator == null)
                    heroAnimator = heroRabbit.GetComponentInChildren<Animator>(true);
                heroHeadAnchor = FindChildByPartialName(heroRabbit, "Head");
                if (heroHeadAnchor != null)
                    heroFaceY = Mathf.Clamp(heroHeadAnchor.position.y - heroRabbit.position.y, 0.36f, 0.56f);
            }

            uiFont = LoadFont();
            BuildRacerTracks();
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
            if (returningToTitle) return;

            if (CheckEscapePressed())
            {
                if (elapsed < 24.2f)
                {
                    elapsed = 24.2f;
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

            if (elapsed >= TotalDuration)
            {
                ReturnToTitleScene();
            }
        }

        public void ResetTimeline()
        {
            elapsed = 0f;
            returningToTitle = false;
            if (heroExpression != null)
            {
                heroExpression.SetShortTail(heroShortTail);
                heroExpression.SetExpression(HeroExpression.Neutral, 0f);
            }
            if (heroAnimator != null)
            {
                heroAnimator.speed = 1.25f;
                SetAnimatorRun(heroAnimator, 1f, true);
            }
            if (tracks != null)
            {
                for (int i = 0; i < tracks.Length; i++)
                {
                    if (tracks[i].animator != null)
                        tracks[i].animator.speed = 1.15f + (i % 3) * 0.12f;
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

            // Staggered starting positions ahead of the protagonist (who starts at z = -14.5)
            Vector3[] startOffsets = new[]
            {
                new Vector3(-1.4f, 0f, -6.2f),
                new Vector3( 0.8f, 0f, -6.8f),
                new Vector3(-0.3f, 0f, -7.5f),
                new Vector3( 2.1f, 0f, -8.1f),
                new Vector3(-2.3f, 0f, -8.8f),
                new Vector3( 1.2f, 0f, -9.4f),
                new Vector3(-0.9f, 0f, -10.1f),
                new Vector3( 0.3f, 0f, -10.8f),
            };

            // Cheerful semicircle gathered under/in front of the finish Oak tree (z = 18.0)
            Vector3[] gatherSpots = new[]
            {
                new Vector3(-2.5f, 0f, 13.8f),
                new Vector3(-1.6f, 0f, 14.8f),
                new Vector3(-0.6f, 0f, 15.1f),
                new Vector3( 0.7f, 0f, 15.0f),
                new Vector3( 1.7f, 0f, 14.6f),
                new Vector3( 2.6f, 0f, 13.6f),
                new Vector3(-1.4f, 0f, 12.8f),
                new Vector3( 1.3f, 0f, 12.7f),
            };

            tracks = new RacerTrack[racerRabbits.Length];
            for (int i = 0; i < racerRabbits.Length; i++)
            {
                Transform rt = racerRabbits[i];
                if (rt == null) continue;
                Vector3 sp = i < startOffsets.Length ? startOffsets[i] : new Vector3((i - 3.5f) * 0.8f, 0f, -8.5f - i * 0.4f);
                Vector3 gp = i < gatherSpots.Length ? gatherSpots[i] : new Vector3((i - 3.5f) * 0.7f, 0f, 14.0f);
                Vector3 toHero = heroFinishPos - gp;
                float faceHeroYaw = Mathf.Atan2(toHero.x, toHero.z) * Mathf.Rad2Deg;

                tracks[i] = new RacerTrack
                {
                    transform = rt,
                    animator = rt.GetComponentInChildren<Animator>(true),
                    startPos = sp,
                    gatherPos = gp,
                    arriveTime = 6.2f + (i % 4) * 0.42f + (i >= 4 ? 0.35f : 0f),
                    phase = i * 1.13f,
                    hopHeight = 0.14f + (i % 3) * 0.03f,
                    hopFreq = 9.0f + (i % 3) * 0.9f,
                    gatherYaw = faceHeroYaw,
                };
            }
        }

        private void UpdateRacers(float t)
        {
            if (tracks == null) return;
            for (int i = 0; i < tracks.Length; i++)
            {
                var tr = tracks[i];
                if (tr.transform == null) continue;

                if (t < tr.arriveTime)
                {
                    float u = Mathf.Clamp01(t / tr.arriveTime);
                    // Gentle speed variation so pack spreads organically
                    float eased = Mathf.Lerp(u, Smooth01(u), 0.25f);
                    Vector3 p = Vector3.Lerp(tr.startPos, tr.gatherPos, eased);
                    float hop = Mathf.Abs(Mathf.Sin(t * tr.hopFreq + tr.phase)) * tr.hopHeight;
                    p.y += hop;

                    Vector3 moveDir = tr.gatherPos - tr.startPos;
                    float yaw = Mathf.Atan2(moveDir.x, moveDir.z) * Mathf.Rad2Deg;
                    float pitch = Mathf.Sin(t * tr.hopFreq + tr.phase) * -6f;

                    tr.transform.position = p;
                    tr.transform.rotation = Quaternion.Euler(pitch, yaw + racerForwardYawOffset, 0f);
                    if (tr.animator != null)
                        tr.animator.speed = 1.15f + (i % 3) * 0.12f;
                }
                else
                {
                    float idleT = t - tr.arriveTime;
                    // Turn smoothly inward to face the arriving protagonist & friends
                    Vector3 moveDir = tr.gatherPos - tr.startPos;
                    float runYaw = Mathf.Atan2(moveDir.x, moveDir.z) * Mathf.Rad2Deg;
                    float turnU = Smooth01(idleT / 0.7f);
                    float yaw = Mathf.LerpAngle(runYaw, tr.gatherYaw, turnU);

                    // Subtle cheerful breathing & occasional welcoming hops (especially during Beat 4a glance)
                    float baseBob = Mathf.Abs(Mathf.Sin(t * 2.8f + tr.phase)) * 0.025f;
                    float welcomeHop = 0f;
                    if (t >= 16.0f && t <= 19.6f && (i == 0 || i == 2 || i == 4 || i == 6 || i == 7))
                    {
                        welcomeHop = Mathf.Abs(Mathf.Sin((t - 16.0f) * 6.2f + tr.phase)) * 0.18f;
                    }
                    float sway = Mathf.Sin(t * 2.1f + tr.phase) * 4f;

                    Vector3 p = tr.gatherPos;
                    p.y += baseBob + welcomeHop;
                    tr.transform.position = p;
                    tr.transform.rotation = Quaternion.Euler(0f, yaw + sway + racerForwardYawOffset, 0f);

                    if (tr.animator != null)
                        tr.animator.speed = 0f;
                }
            }
        }

        private void UpdateHero(float t)
        {
            if (heroRabbit == null) return;

            Vector3 pos = heroFinishPos;
            float pitch = 0f;
            float yaw = 0f;
            float speedParam = 0f;
            bool isSprinting = false;

            if (t < 7.0f)
            {
                // Beat 1: Running hard in last place
                float u = Mathf.Clamp01(t / 7.0f);
                pos = Vector3.Lerp(heroStartPos, heroMidPos, u);
                pos.y += Mathf.Abs(Mathf.Sin(t * 9.8f)) * 0.14f;
                pitch = Mathf.Sin(t * 9.8f) * -6.5f;
                speedParam = 1f;
                isSprinting = true;
            }
            else if (t < 11.2f)
            {
                // Beat 2: Reaching the finish line and decelerating to a stop
                float u = Mathf.Clamp01((t - 7.0f) / 4.2f);
                float easeOut = 1f - Mathf.Pow(1f - u, 2.2f);
                pos = Vector3.Lerp(heroMidPos, heroFinishPos, easeOut);
                float hopAmp = (1f - Smooth01((u - 0.55f) / 0.45f)) * 0.12f;
                pos.y += Mathf.Abs(Mathf.Sin(t * 9.2f)) * hopAmp;
                pitch = Mathf.Sin(t * 9.2f) * -4f * (1f - u);
                speedParam = Mathf.Lerp(1f, 0f, Smooth01((u - 0.5f) / 0.5f));
                isSprinting = u < 0.55f;
            }
            else if (t < 16.0f)
            {
                // Beat 3: Disappointed, slight head/body droop
                float u = Smooth01((t - 11.6f) / 1.0f);
                pos = heroFinishPos;
                pos.y += Mathf.Sin(t * 2.2f) * 0.008f;
                pitch = Mathf.Lerp(0f, 5.5f, u);
            }
            else if (t < 19.2f)
            {
                // Beat 4a: Looking up toward the cheerful rabbits ahead
                float u = Smooth01((t - 16.0f) / 0.8f);
                pos = heroFinishPos;
                pos.y += Mathf.Sin(t * 2.3f) * 0.01f;
                pitch = Mathf.Lerp(5.5f, -1.5f, u);
            }
            else
            {
                // Beat 4b & 4c: Soft relieved breath and smiling upright posture
                float u = Smooth01((t - 19.4f) / 1.2f);
                pos = heroFinishPos;
                pos.y += Mathf.Sin(t * 2.5f) * 0.012f;
                pitch = Mathf.Lerp(-1.5f, -3.0f, u);
                yaw = Mathf.Sin((t - 19.2f) * 1.1f) * 3f;
            }

            heroRabbit.position = pos;
            heroRabbit.rotation = Quaternion.Euler(pitch, yaw + heroForwardYawOffset, 0f);

            if (heroAnimator != null)
            {
                SetAnimatorRun(heroAnimator, speedParam, isSprinting);
                heroAnimator.speed = speedParam > 0.05f ? 1.25f : 0.75f;
            }

            // Expression timeline (Frustrated -> Smile with automatic texture sync)
            if (heroExpression != null)
            {
                heroExpression.SetShortTail(heroShortTail);
                if (t < 11.8f)
                {
                    heroExpression.frustratedWeight = 0f;
                    heroExpression.smileWeight = 0f;
                    heroExpression.confusedWeight = 0f;
                }
                else if (t < 19.6f)
                {
                    float f = Smooth01((t - 11.8f) / 0.8f);
                    heroExpression.frustratedWeight = f * 100f;
                    heroExpression.smileWeight = 0f;
                    heroExpression.confusedWeight = 0f;
                }
                else
                {
                    float s = Smooth01((t - 19.6f) / 1.2f);
                    heroExpression.frustratedWeight = (1f - s) * 100f;
                    heroExpression.smileWeight = s * 100f;
                    heroExpression.confusedWeight = 0f;
                }
                heroExpression.ApplyExpressionState();
            }
        }

        private void UpdateCamera(float t)
        {
            if (mainCamera == null) return;

            Vector3 camPos;
            Vector3 lookAt;
            float fov = 46f;

            Vector3 heroFace = heroFinishPos + Vector3.up * heroFaceY;

            if (t < 7.0f)
            {
                // Beat 1: High aerial establishing shot showing the pack + last-place hero + finish tree
                float u = Smooth01(t / 7.0f);
                camPos = Vector3.Lerp(new Vector3(-6.5f, 11.5f, -14.0f), new Vector3(-4.2f, 8.8f, -1.0f), u);
                lookAt = Vector3.Lerp(new Vector3(0f, 0.5f, -3.0f), new Vector3(0f, 1.0f, 10.5f), u);
                fov = 48f;
            }
            else if (t < 11.5f)
            {
                // Beat 2: Low front-3/4 finish shot watching protagonist finally arrive
                float u = Smooth01((t - 7.0f) / 4.5f);
                camPos = Vector3.Lerp(new Vector3(2.5f, 1.05f, 11.8f), new Vector3(1.65f, 0.78f, 10.55f), u);
                Vector3 currentHero = heroRabbit != null ? heroRabbit.position : heroFinishPos;
                lookAt = currentHero + new Vector3(0f, 0.36f, 0.15f);
                fov = 42f;
            }
            else if (t < 16.0f)
            {
                // Beat 3: Tight front-3/4 close-up on frustrated frown (camera strictly in front +Z of hero)
                float u = Smooth01((t - 11.5f) / 4.5f);
                Vector3 p0 = heroFinishPos + new Vector3(0.38f, 0.56f, 1.12f);
                Vector3 p1 = heroFinishPos + new Vector3(0.32f, 0.53f, 0.98f);
                camPos = Vector3.Lerp(p0, p1, u);
                lookAt = heroFace;
                fov = 34f;
            }
            else if (t < 19.2f)
            {
                // Beat 4a: Over-the-shoulder glance toward the happy rabbits gathered under the Oak tree
                float u = Smooth01((t - 16.0f) / 3.2f);
                camPos = Vector3.Lerp(new Vector3(-1.15f, 0.86f, 7.65f), new Vector3(-0.85f, 0.92f, 8.15f), u);
                lookAt = new Vector3(0f, 0.50f, 13.8f);
                fov = 40f;
            }
            else
            {
                // Beat 4b & 4c: Close-up back on protagonist — frown melts into warm :3 smile
                float u = Smooth01((t - 19.2f) / 5.2f);
                Vector3 p0 = heroFinishPos + new Vector3(0.32f, 0.54f, 1.02f);
                Vector3 p1 = heroFinishPos + new Vector3(0.46f, 0.64f, 1.32f);
                camPos = Vector3.Lerp(p0, p1, u);
                lookAt = heroFace + new Vector3(0f, 0.02f * u, 0f);
                fov = Mathf.Lerp(34f, 36f, u);
            }

            mainCamera.fieldOfView = fov;
            mainCamera.transform.position = camPos;
            Vector3 dir = lookAt - camPos;
            if (dir.sqrMagnitude > 0.0001f)
                mainCamera.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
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

        private void UpdateOverlayUI(float t)
        {
            if (fadeImage != null)
            {
                float alpha = 0f;
                if (t < 0.8f)
                    alpha = 1f - Smooth01(t / 0.8f);
                else if (showTheEndCard && t >= 24.2f)
                    alpha = Smooth01((t - 24.2f) / 1.6f);

                Color c = fadeImage.color;
                c.a = alpha;
                fadeImage.color = c;
            }

            if (endTextGroup != null)
            {
                if (showTheEndCard && t >= 25.0f && t < 29.8f)
                {
                    if (t < 26.4f)
                        endTextGroup.alpha = Smooth01((t - 25.0f) / 1.4f);
                    else if (t <= 28.6f)
                        endTextGroup.alpha = 1f;
                    else
                        endTextGroup.alpha = 1f - Smooth01((t - 28.6f) / 1.2f);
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
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (!string.IsNullOrEmpty(titleSceneName))
                SceneManager.LoadScene(titleSceneName);
        }

        private static void SetAnimatorRun(Animator anim, float speed, bool isSprinting)
        {
            if (anim == null || anim.runtimeAnimatorController == null) return;
            foreach (var p in anim.parameters)
            {
                if (p.type == AnimatorControllerParameterType.Float)
                {
                    if (p.name == "Speed") anim.SetFloat(p.name, speed);
                    else if (p.name == "MoveY") anim.SetFloat(p.name, speed);
                    else if (p.name == "MoveX") anim.SetFloat(p.name, 0f);
                    else if (p.name == "VerticalVelocity") anim.SetFloat(p.name, 0f);
                }
                else if (p.type == AnimatorControllerParameterType.Bool)
                {
                    if (p.name == "IsGrounded") anim.SetBool(p.name, true);
                    else if (p.name == "IsSprinting") anim.SetBool(p.name, isSprinting);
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
