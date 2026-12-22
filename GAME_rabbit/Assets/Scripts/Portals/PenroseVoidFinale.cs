using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using MiniProject.Player;

namespace MiniProject.Portals
{
    /// <summary>
    /// 第二關（潘洛斯無限階梯）中央深淵與星際宇宙穿越系統：
    /// 1. 階梯中央的空洞平常為深不見底的純黑深淵（無任何發光物件或提示）。
    /// 2. 僅在玩家凝視閉合足跡並看完老國王劇情後，空洞深處才開始輕輕、慢慢地散發出微弱細小的星塵粒子。
    /// 3. 若尚未解鎖便跳入空洞，會墜入黑暗片刻後靜靜輪迴回到階梯上。
    /// 4. 解鎖後跳入中央空洞：真實向下墜落一段時間，看著無限階梯沒入上方黑暗，
    ///    接著進入深邃的星際宇宙（3D 銳利星野、多層有機星雲、細緻星際流光與全螢幕星塵視差），
    ///    最後平滑淡出成純黑畫面並通知顯示通關文字。
    /// </summary>
    public class PenroseVoidFinale : MonoBehaviour
    {
        private class CosmicOverlayParticle
        {
            public RectTransform rect;
            public RawImage image;
            public Vector2 dir;
            public float radius;
            public float speed;
            public float baseWidth;
            public float baseLength;
            public float life;
            public float maxLife;
            public bool isStreak;
            public Color baseColor;
        }

        [Header("1. 場景與角色參照")]
        [SerializeField] private PlayerController playerController;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private Transform penroseStairRoot;
        [SerializeField] private Transform safeRespawnAnchor;

        [Header("2. 中央空洞範圍設定")]
        [Tooltip("中央空洞水平半徑（公尺）")]
        [SerializeField] private float voidHorizontalRadius = 1.45f;

        [Tooltip("空洞解鎖後：玩家在中央空洞內往下墜落低於此高度即進入深淵墜落序列")]
        [SerializeField] private float plungeStartY = 4.6f;

        [Tooltip("判斷是否位於階梯塔範圍內的最大水平距離")]
        [SerializeField] private float stairwellOuterRadius = 5.0f;

        [Tooltip("若為 true（例如第一關彩蛋／邊界墜落），不自動生成潘洛斯階梯深淵遮罩與中央空洞偵測，改由外部呼叫觸發")]
        [SerializeField] private bool externalTriggerOnly = false;

        [Header("3. 凝視後空洞微弱小粒子設定")]
        [Tooltip("微弱粒子緩慢浮現的漸強秒數")]
        [SerializeField] private float faintMoteRampDuration = 4.5f;

        [Tooltip("微弱粒子的最大每秒生成數（保持稀疏輕柔）")]
        [SerializeField] private float faintMoteMaxRate = 11f;

        [Header("4. 星際宇宙墜落與穿越時間軸")]
        [Tooltip("階段 1：在純黑深淵中真實下墜、階梯遠去的秒數")]
        [SerializeField] private float abyssFallDuration = 2.2f;

        [Tooltip("階段 2：進入星際星海、星雲與星際流光穿梭的秒數")]
        [SerializeField] private float interstellarCruiseDuration = 3.4f;

        [Tooltip("階段 3：星際穿越高潮並平滑淡出成純黑畫面的秒數")]
        [SerializeField] private float cosmicFadeToBlackDuration = 1.9f;

        [Tooltip("全螢幕銳利星點與細緻星際流光數量")]
        [SerializeField] private int overlayCosmicParticleCount = 110;

        [Header("5. 音效設定 (4.D.3 — 3D 立體空間音效)")]
        [SerializeField] private AudioClip voidUnlockClip;
        [Tooltip("跳下深淵時播放的飛越感音效（flame.wav）")]
        [SerializeField] private AudioClip cosmicPlungeClip;
        [Range(0f, 5f)] [SerializeField] private float voidSfxVolume = 0.88f;
        private AudioSource voidAudioSource;
        private Transform voidAudioAnchor;
        private AudioSource flybyAudioSource;
        private Transform flybyAudioAnchor;
        private Coroutine flybyAudioCoroutine;

        public void ConfigureVoidAudio(AudioClip plungeClip, float volume = 0.88f)
        {
            cosmicPlungeClip = plungeClip;
            voidSfxVolume = Mathf.Clamp01(volume);
        }

        [Header("5. 事件回呼")]
        public UnityEvent OnVoidUnlocked;
        public UnityEvent OnPlungeStarted;
        public UnityEvent OnFinaleBlackoutCompleted;

        public event Action OnPrematureVoidFall;
        public event Action OnVoidPlungeStarted;
        public event Action OnVoidBlackoutFinished;

        // 狀態
        private bool isVoidUnlocked = false;
        private bool isFinaleRunning = false;
        private bool isFinaleCompleted = false;
        private bool isPrematureResetting = false;
        private Vector3 resolvedVoidCenter;

        // 深不見底的純黑深淵遮罩（位於階梯最下方，墜落穿過後自動關閉以免擋住星空）
        private GameObject abyssDarknessRoot;
        private Material pureBlackUnlitMat;
        private Material abyssVeilMat;

        // 凝視後才出現的微弱小粒子
        private GameObject faintMotesRoot;
        private ParticleSystem faintAbyssMotes;
        private Coroutine moteRampCoroutine;

        // 星際宇宙 3D 粒子系統（掛在相機周圍）
        private GameObject cosmic3DRoot;
        private ParticleSystem cosmicDistantStars;
        private ParticleSystem cosmicNebulaClouds;
        private ParticleSystem cosmicWarpStreaks;

        // 程序化高質感宇宙貼圖與材質
        private Texture2D starPinpointTex;
        private Texture2D nebulaCloudTex;
        private Texture2D warpStreakTex;
        private Material starAdditiveMat;
        private Material nebulaAdditiveMat;
        private Material streakAdditiveMat;

        // 全螢幕宇宙視差層與黑屏淡出層
        private Canvas finaleCanvas;
        private CanvasGroup cosmicOverlayGroup;
        private RawImage cosmicHorizonGlow;
        private CanvasGroup blackFadeGroup;
        private readonly List<CosmicOverlayParticle> overlayParticles = new List<CosmicOverlayParticle>();
        private Coroutine finaleCoroutine;
        private Coroutine prematureCoroutine;

        public bool IsVoidUnlocked => isVoidUnlocked;
        public bool IsFinaleRunning => isFinaleRunning;
        public bool IsFinaleCompleted => isFinaleCompleted;
        public bool IsExternalTriggerOnly => externalTriggerOnly;
        public Vector3 VoidCenter => resolvedVoidCenter;

        private void Awake()
        {
            ResolveReferences();
            ResolveVoidCenter();
        }

        private void Start()
        {
            ResolveReferences();
            if (!externalTriggerOnly) ResolveVoidCenter();
            GenerateCosmicTexturesAndMaterials();
            if (!externalTriggerOnly)
            {
                BuildBottomlessAbyssDarkness();
                BuildFaintPostGazeMotes();
            }
            BuildFinaleOverlayUI();
            if (!externalTriggerOnly) SetFaintMotesActive(isVoidUnlocked);
        }

        private void OnDestroy()
        {
            if (abyssDarknessRoot != null) Destroy(abyssDarknessRoot);
            if (faintMotesRoot != null) Destroy(faintMotesRoot);
            if (cosmic3DRoot != null) Destroy(cosmic3DRoot);
            if (finaleCanvas != null) Destroy(finaleCanvas.gameObject);

            if (pureBlackUnlitMat != null) Destroy(pureBlackUnlitMat);
            if (abyssVeilMat != null) Destroy(abyssVeilMat);
            if (starAdditiveMat != null) Destroy(starAdditiveMat);
            if (nebulaAdditiveMat != null) Destroy(nebulaAdditiveMat);
            if (streakAdditiveMat != null) Destroy(streakAdditiveMat);

            if (starPinpointTex != null) Destroy(starPinpointTex);
            if (nebulaCloudTex != null) Destroy(nebulaCloudTex);
            if (warpStreakTex != null) Destroy(warpStreakTex);
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;

            if (playerController == null)
                playerController = FindAnyObjectByType<PlayerController>();
            if (playerCamera == null)
                playerCamera = Camera.main;

            if (isFinaleRunning || isFinaleCompleted || isPrematureResetting || playerController == null) return;
            if (playerController.InputLocked) return;
            if (externalTriggerOnly) return;

            MonitorPlayerInCentralVoid();
        }

        private void ResolveReferences()
        {
            if (playerController == null)
                playerController = FindAnyObjectByType<PlayerController>();

            if (playerCamera == null)
                playerCamera = Camera.main;

            if (penroseStairRoot == null)
            {
                GameObject stairObj = GameObject.Find("Penrose_Stair");
                if (stairObj != null) penroseStairRoot = stairObj.transform;
            }
        }

        private void ResolveVoidCenter()
        {
            if (penroseStairRoot != null)
            {
                Transform f0 = penroseStairRoot.Find("floor0");
                Transform f1 = penroseStairRoot.Find("floor");
                Transform f2 = penroseStairRoot.Find("floor2");
                Transform f3 = penroseStairRoot.Find("floor3");

                if (f0 != null && f1 != null && f2 != null && f3 != null)
                {
                    Vector3 avg = (f0.position + f1.position + f2.position + f3.position) * 0.25f;
                    resolvedVoidCenter = new Vector3(avg.x, f0.position.y, avg.z);
                    transform.position = resolvedVoidCenter;
                    return;
                }
            }

            if (transform.position.sqrMagnitude > 0.1f)
            {
                resolvedVoidCenter = transform.position;
            }
            else
            {
                resolvedVoidCenter = new Vector3(-13.385f, 5.39f, -37.615f);
                transform.position = resolvedVoidCenter;
            }
        }

        public void SetSafeRespawnAnchor(Transform anchor)
        {
            safeRespawnAnchor = anchor;
        }

        public void SetExternalTriggerOnly(bool value)
        {
            externalTriggerOnly = value;
            if (externalTriggerOnly)
            {
                if (abyssDarknessRoot != null) abyssDarknessRoot.SetActive(false);
                SetFaintMotesActive(false);
            }
        }

        /// <summary>
        /// 外部呼叫（例如穿出牆外或墜出邊界）：執行與未思考前跳下無限階梯相同的墜落身亡演出並通知 GameFlowManager。
        /// </summary>
        public void TriggerVoidDeathFall()
        {
            if (isFinaleRunning || isFinaleCompleted || isPrematureResetting) return;
            if (prematureCoroutine != null) StopCoroutine(prematureCoroutine);
            prematureCoroutine = StartCoroutine(PrematureDeathFallCoroutine());
        }

        /// <summary>
        /// 凝視發光足跡並看完老國王劇情後呼叫：讓深不見底的中央空洞開始輕輕慢慢飄出微弱細小的光粒。
        /// </summary>
        public void UnlockVoid()
        {
            if (isVoidUnlocked) return;

            isVoidUnlocked = true;
            SetFaintMotesActive(true);
            PlayVoidSfx(ref voidUnlockClip, "SFX/SFX_Void_Unlock", voidSfxVolume * 0.75f);

            Debug.Log("<color=cyan>[PenroseVoidFinale] 中央深淵已開始散發微弱光粒。</color>");
            OnVoidUnlocked?.Invoke();
        }

        private void PlayVoidSfx(ref AudioClip clip, string resourcePath, float volume)
        {
            if (voidAudioSource == null)
            {
                GameObject audioObj = new GameObject("Void_3D_Audio");
                audioObj.transform.SetParent(transform, false);
                voidAudioAnchor = audioObj.transform;
                voidAudioSource = audioObj.AddComponent<AudioSource>();
                voidAudioSource.playOnAwake = false;
                voidAudioSource.loop = false;
                voidAudioSource.spatialBlend = 1.0f; // Full 3D positional audio from the central abyss
                voidAudioSource.rolloffMode = AudioRolloffMode.Logarithmic;
                voidAudioSource.minDistance = 2.0f;
                voidAudioSource.maxDistance = 32f;
                voidAudioSource.spread = 22f;
                voidAudioSource.dopplerLevel = 0f;
                voidAudioSource.bypassReverbZones = false;
                voidAudioSource.reverbZoneMix = 1.1f;
            }
            if (voidAudioAnchor != null)
            {
                voidAudioAnchor.position = resolvedVoidCenter + Vector3.down * 2.2f;
            }
            if (clip == null)
                clip = Resources.Load<AudioClip>(resourcePath);
            if (clip != null)
                voidAudioSource.PlayOneShot(clip, volume);
        }

        private void PlayPlungeFlybySfx(float volume)
        {
            if (cosmicPlungeClip == null)
                cosmicPlungeClip = Resources.Load<AudioClip>("SFX/SFX_Void_CosmicPlunge");
            if (cosmicPlungeClip == null) return;

            if (flybyAudioSource == null)
            {
                GameObject flyObj = new GameObject("Void_Flyby_3DAudio");
                flyObj.transform.SetParent(transform, false);
                flybyAudioAnchor = flyObj.transform;
                flybyAudioSource = flyObj.AddComponent<AudioSource>();
                flybyAudioSource.playOnAwake = false;
                flybyAudioSource.loop = false;
                flybyAudioSource.spatialBlend = 1.0f; // 3D spatial fly-by rush!
                flybyAudioSource.rolloffMode = AudioRolloffMode.Logarithmic;
                flybyAudioSource.minDistance = 1.8f;
                flybyAudioSource.maxDistance = 36f;
                flybyAudioSource.spread = 24f;
                flybyAudioSource.dopplerLevel = 0.55f; // Subtle Doppler pitch sweep for flying sensation
                flybyAudioSource.bypassReverbZones = false;
                flybyAudioSource.reverbZoneMix = 1.1f;
            }

            if (flybyAudioCoroutine != null)
                StopCoroutine(flybyAudioCoroutine);
            flybyAudioCoroutine = StartCoroutine(AnimateFlameFlybyRoutine(cosmicPlungeClip, volume));
        }

        private IEnumerator AnimateFlameFlybyRoutine(AudioClip clip, float volume)
        {
            Transform refT = playerCamera != null ? playerCamera.transform
                : (playerController != null ? playerController.transform : transform);

            // Start slightly below & forward in the abyss, sweeping upward past the falling player for 3D fly-through feel
            Vector3 startOffset = (refT.forward * 1.4f) + (Vector3.down * 3.2f) + (refT.right * 0.45f);
            flybyAudioAnchor.position = refT.position + startOffset;
            flybyAudioSource.Stop();
            flybyAudioSource.clip = clip;
            flybyAudioSource.volume = volume;
            flybyAudioSource.Play();

            float duration = Mathf.Max(0.5f, clip.length);
            float elapsed = 0f;
            while (elapsed < duration && flybyAudioSource != null && flybyAudioSource.isPlaying)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                if (refT != null)
                {
                    Vector3 sweepOffset = Vector3.Lerp(
                        (refT.forward * 1.4f) + (Vector3.down * 3.2f) + (refT.right * 0.45f),
                        (-refT.forward * 1.2f) + (Vector3.up * 4.2f) - (refT.right * 0.45f),
                        Mathf.SmoothStep(0f, 1f, t));
                    flybyAudioAnchor.position = refT.position + sweepOffset;
                }
                yield return null;
            }
            flybyAudioCoroutine = null;
        }

        public void ResetVoidState()
        {
            if (finaleCoroutine != null)
            {
                StopCoroutine(finaleCoroutine);
                finaleCoroutine = null;
            }
            if (prematureCoroutine != null)
            {
                StopCoroutine(prematureCoroutine);
                prematureCoroutine = null;
            }
            if (moteRampCoroutine != null)
            {
                StopCoroutine(moteRampCoroutine);
                moteRampCoroutine = null;
            }

            isVoidUnlocked = false;
            isFinaleRunning = false;
            isFinaleCompleted = false;
            isPrematureResetting = false;

            if (abyssDarknessRoot != null) abyssDarknessRoot.SetActive(!externalTriggerOnly);
            SetFaintMotesActive(false);

            if (cosmicDistantStars != null) cosmicDistantStars.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (cosmicNebulaClouds != null) cosmicNebulaClouds.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (cosmicWarpStreaks != null) cosmicWarpStreaks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ClearBlackoutOverlay();
        }

        public void ClearBlackoutOverlay()
        {
            if (blackFadeGroup != null) blackFadeGroup.alpha = 0f;
            if (cosmicOverlayGroup != null) cosmicOverlayGroup.alpha = 0f;
            if (cosmicHorizonGlow != null) cosmicHorizonGlow.color = new Color(0.75f, 0.88f, 1f, 0f);

            for (int i = 0; i < overlayParticles.Count; i++)
            {
                if (overlayParticles[i].image != null)
                {
                    Color c = overlayParticles[i].baseColor;
                    c.a = 0f;
                    overlayParticles[i].image.color = c;
                }
            }
        }

        private void MonitorPlayerInCentralVoid()
        {
            Vector3 p = playerController.transform.position;
            float dx = p.x - resolvedVoidCenter.x;
            float dz = p.z - resolvedVoidCenter.z;
            float horizDist = Mathf.Sqrt(dx * dx + dz * dz);

            if (horizDist > stairwellOuterRadius) return;

            CharacterController cc = playerController.CharacterController;
            bool isAirborne = cc == null || !cc.isGrounded;
            bool isFalling = playerController.VerticalVelocity.y < -1.0f;

            if (isVoidUnlocked)
            {
                // 玩家實際跳進中央空洞並往下墜落過底層階梯邊緣後，進入深淵長墜落 → 星際宇宙穿越
                bool fellIntoAbyss = (horizDist <= voidHorizontalRadius && isAirborne && isFalling && p.y <= plungeStartY) ||
                                     (p.y <= plungeStartY - 1.4f);
                if (fellIntoAbyss)
                {
                    StartVoidFinale();
                }
            }
            else
            {
                // 尚未點擊發光足跡並思考對話前就跳入中央空洞：墜入無盡黑暗後死亡
                bool fellToDeath = (horizDist <= voidHorizontalRadius + 0.35f && isAirborne && isFalling && p.y <= 2.6f) ||
                                   (p.y <= 0.8f);
                if (fellToDeath)
                {
                    if (prematureCoroutine != null) StopCoroutine(prematureCoroutine);
                    prematureCoroutine = StartCoroutine(PrematureDeathFallCoroutine());
                }
            }
        }

        private IEnumerator PrematureDeathFallCoroutine()
        {
            isPrematureResetting = true;
            if (playerController != null) playerController.InputLocked = true;
            if (!externalTriggerOnly)
            {
                PlayPlungeFlybySfx(voidSfxVolume * 0.78f);
            }

            Transform camT = playerCamera != null ? playerCamera.transform : null;
            Vector3 baseCamLocalPos = camT != null ? camT.localPosition : new Vector3(0f, 0.68f, 0f);

            // 失重墜入深淵片刻，畫面暗紅微震後急速沒入純黑
            float fallDuration = 0.85f;
            float elapsed = 0f;
            while (elapsed < fallDuration)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                float t = Mathf.Clamp01(elapsed / fallDuration);

                if (playerController != null && playerController.CharacterController != null)
                {
                    float speed = Mathf.Lerp(10f, 24f, t);
                    playerController.CharacterController.Move(Vector3.down * (speed * dt));
                }

                if (camT != null)
                {
                    float shake = 0.03f * (1f - t * 0.4f);
                    camT.localPosition = baseCamLocalPos + new Vector3(
                        UnityEngine.Random.Range(-1f, 1f) * shake,
                        UnityEngine.Random.Range(-1f, 1f) * shake,
                        0f
                    );
                }

                if (cosmicHorizonGlow != null)
                {
                    float redFlash = Mathf.Sin(t * Mathf.PI) * 0.28f;
                    cosmicHorizonGlow.color = new Color(0.55f, 0.06f, 0.08f, redFlash);
                }

                if (blackFadeGroup != null)
                {
                    blackFadeGroup.alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.18f, 1f, t));
                }

                yield return null;
            }

            if (camT != null) camT.localPosition = baseCamLocalPos;
            if (cosmicHorizonGlow != null) cosmicHorizonGlow.color = new Color(0.75f, 0.88f, 1f, 0f);
            if (blackFadeGroup != null) blackFadeGroup.alpha = 1f;

            yield return new WaitForSeconds(0.25f);

            Debug.Log("<color=red>[PenroseVoidFinale] 尚未思考真相便躍入深淵，角色墜落身亡。</color>");
            OnPrematureVoidFall?.Invoke();
        }

        public void StartVoidFinale()
        {
            if (isFinaleRunning || isFinaleCompleted) return;

            if (externalTriggerOnly && playerController != null)
            {
                // 第一關隱藏彩蛋牆跳出時，以當下角色位置為垂直墜落軸，避免被水平拉往第二關座標
                resolvedVoidCenter = playerController.transform.position;
            }

            if (finaleCoroutine != null) StopCoroutine(finaleCoroutine);
            finaleCoroutine = StartCoroutine(PlayInterstellarPlungeCoroutine());
        }

        private IEnumerator PlayInterstellarPlungeCoroutine()
        {
            isFinaleRunning = true;

            if (playerController != null)
            {
                playerController.InputLocked = true;
            }

            OnPlungeStarted?.Invoke();
            OnVoidPlungeStarted?.Invoke();
            PlayPlungeFlybySfx(voidSfxVolume);

            EnsureCosmic3DParticles();
            InitializeOverlayCosmicParticles();

            Transform camT = playerCamera != null ? playerCamera.transform : null;
            float baseFov = playerCamera != null ? playerCamera.fieldOfView : 33.4f;
            Vector3 baseCamLocalPos = camT != null ? camT.localPosition : new Vector3(0f, 0.68f, 0f);

            // 記錄當下玩家視角，讓墜落前半段仍能自由微調視線（可抬頭看著階梯遠去，或望向腳下宇宙）
            float freeYaw = playerController != null ? playerController.transform.eulerAngles.y : 0f;
            float freePitch = camT != null ? camT.localEulerAngles.x : 0f;
            if (freePitch > 180f) freePitch -= 360f;

            // 先暫停空洞微弱小粒子的發射，改由星際星野接手
            if (faintAbyssMotes != null) faintAbyssMotes.Stop(true, ParticleSystemStopBehavior.StopEmitting);

            // =========================================================
            // 階段 1：在深不見底的黑暗中真實下墜一段時間（階梯向高空遠去）
            // =========================================================
            float elapsed = 0f;
            float phase1Duration = Mathf.Max(1.2f, abyssFallDuration);
            float fallSpeed = 6.5f;
            bool starsStarted = false;

            while (elapsed < phase1Duration)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                float t = Mathf.Clamp01(elapsed / phase1Duration);

                // 真實下墜加速並微幅拉往空洞中心，避免擦撞下方階梯邊緣
                fallSpeed = Mathf.Lerp(6.5f, 22.0f, t * t);
                MoveFallingPlayer(dt, fallSpeed, 2.5f);
                ApplyFreeFallMouseLook(ref freeYaw, ref freePitch, 0.85f);

                // 穿過深淵暗影平面後立即隱藏它，讓深邃星空完全敞開
                if (abyssDarknessRoot != null && abyssDarknessRoot.activeSelf &&
                    playerController != null && playerController.transform.position.y < resolvedVoidCenter.y - 10.6f)
                {
                    abyssDarknessRoot.SetActive(false);
                }

                // 墜落約過半後，遠處星光在深黑宇宙中靜靜亮起
                if (!starsStarted && t >= 0.45f)
                {
                    starsStarted = true;
                    if (cosmicDistantStars != null) cosmicDistantStars.Play();
                    if (cosmicNebulaClouds != null) cosmicNebulaClouds.Play();
                }

                if (starsStarted && cosmicOverlayGroup != null)
                {
                    float starFade = Mathf.InverseLerp(0.45f, 1.0f, t);
                    cosmicOverlayGroup.alpha = starFade * 0.45f;
                    UpdateOverlayCosmicParticles(dt, 0.45f, starFade * 0.55f, 0f);
                }

                yield return null;
            }

            // =========================================================
            // 階段 2：完全進入浩瀚星際宇宙（銳利星海 + 深空星雲 + 星際流光）
            // =========================================================
            if (!starsStarted)
            {
                if (cosmicDistantStars != null) cosmicDistantStars.Play();
                if (cosmicNebulaClouds != null) cosmicNebulaClouds.Play();
            }

            elapsed = 0f;
            float phase2Duration = Mathf.Max(2.0f, interstellarCruiseDuration);
            bool warpStarted = false;

            while (elapsed < phase2Duration)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                float t = Mathf.Clamp01(elapsed / phase2Duration);

                fallSpeed = Mathf.Lerp(22.0f, 42.0f, Mathf.SmoothStep(0f, 1f, t));
                MoveFallingPlayer(dt, fallSpeed, 0.8f);
                ApplyFreeFallMouseLook(ref freeYaw, ref freePitch, Mathf.Lerp(0.75f, 0.3f, t));

                // 中後段開啟細緻星際流光與緩慢張開的宇宙視野（FOV）
                if (!warpStarted && t >= 0.30f)
                {
                    warpStarted = true;
                    if (cosmicWarpStreaks != null) cosmicWarpStreaks.Play();
                }

                float warpFactor = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.28f, 1.0f, t));

                if (playerCamera != null)
                {
                    playerCamera.fieldOfView = Mathf.Lerp(baseFov, baseFov + 10.5f, warpFactor);
                }

                // 隨穿梭加速漸強 3D 星際流光與星海發射量
                if (cosmicWarpStreaks != null)
                {
                    var em = cosmicWarpStreaks.emission;
                    em.rateOverTime = Mathf.Lerp(25f, 150f, warpFactor);
                }
                if (cosmicDistantStars != null)
                {
                    var em = cosmicDistantStars.emission;
                    em.rateOverTime = Mathf.Lerp(90f, 240f, warpFactor);
                }

                if (cosmicOverlayGroup != null)
                {
                    cosmicOverlayGroup.alpha = Mathf.Lerp(0.45f, 1.0f, Mathf.Clamp01(t * 1.4f));
                }
                UpdateOverlayCosmicParticles(dt, Mathf.Lerp(0.6f, 2.5f, warpFactor), 1f, warpFactor);

                // 細微宇宙穿梭震動
                if (camT != null && warpFactor > 0.1f)
                {
                    float microShake = 0.014f * warpFactor;
                    camT.localPosition = baseCamLocalPos + new Vector3(
                        UnityEngine.Random.Range(-1f, 1f) * microShake,
                        UnityEngine.Random.Range(-1f, 1f) * microShake,
                        0f
                    );
                }

                // 後段在深空遠方微微浮現星光地平線光暈
                if (cosmicHorizonGlow != null && t > 0.62f)
                {
                    float glowT = Mathf.InverseLerp(0.62f, 1f, t);
                    cosmicHorizonGlow.color = new Color(0.72f, 0.86f, 1.0f, glowT * 0.24f);
                }

                yield return null;
            }

            // =========================================================
            // 階段 3：穿越宇宙奇點 → 柔和星光閃現 → 沉靜淡出成純黑畫面
            // =========================================================
            elapsed = 0f;
            float phase3Duration = Mathf.Max(1.0f, cosmicFadeToBlackDuration);

            while (elapsed < phase3Duration)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                float t = Mathf.Clamp01(elapsed / phase3Duration);

                fallSpeed = Mathf.Lerp(42.0f, 8.0f, t);
                MoveFallingPlayer(dt, fallSpeed, 0.4f);

                // 短暫清澈星白與微金光暈（象徵穿越與閃爍之書），隨即隱入深黑
                if (cosmicHorizonGlow != null)
                {
                    float horizonAlpha = t < 0.24f
                        ? Mathf.Lerp(0.24f, 0.42f, t / 0.24f)
                        : Mathf.Lerp(0.42f, 0f, (t - 0.24f) / 0.76f);
                    Color glowColor = Color.Lerp(
                        new Color(0.74f, 0.88f, 1.0f, 1f),
                        new Color(1.0f, 0.96f, 0.86f, 1f),
                        Mathf.Clamp01(t * 2.5f)
                    );
                    glowColor.a = horizonAlpha;
                    cosmicHorizonGlow.color = glowColor;
                }

                // 平滑淡出至純黑畫面
                if (blackFadeGroup != null)
                {
                    float blackT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.10f, 1.0f, t));
                    blackFadeGroup.alpha = blackT;
                }

                // 星空粒子在黑幕降臨後緩慢收斂消散
                float starVisibility = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.32f, 0.96f, t));
                if (cosmicOverlayGroup != null)
                {
                    cosmicOverlayGroup.alpha = starVisibility;
                }
                UpdateOverlayCosmicParticles(dt, Mathf.Lerp(2.5f, 0.4f, t), starVisibility, 1f - t);

                if (camT != null)
                {
                    camT.localPosition = Vector3.Lerp(camT.localPosition, baseCamLocalPos, dt * 6f);
                }

                yield return null;
            }

            // 收尾並還原相機參數
            if (playerCamera != null) playerCamera.fieldOfView = baseFov;
            if (camT != null) camT.localPosition = baseCamLocalPos;
            if (cosmicHorizonGlow != null) cosmicHorizonGlow.color = new Color(0.8f, 0.9f, 1f, 0f);
            if (cosmicOverlayGroup != null) cosmicOverlayGroup.alpha = 0f;
            if (blackFadeGroup != null) blackFadeGroup.alpha = 1f;

            if (cosmicDistantStars != null) cosmicDistantStars.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (cosmicNebulaClouds != null) cosmicNebulaClouds.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (cosmicWarpStreaks != null) cosmicWarpStreaks.Stop(true, ParticleSystemStopBehavior.StopEmitting);

            // 在純黑寂靜中停頓片刻，再顯示通關文字
            yield return new WaitForSeconds(0.55f);

            isFinaleRunning = false;
            isFinaleCompleted = true;

            Debug.Log("<color=green>★ [PenroseVoidFinale] 星際宇宙墜落穿越與黑屏淡出完成。</color>");
            OnFinaleBlackoutCompleted?.Invoke();
            OnVoidBlackoutFinished?.Invoke();
        }

        private void MoveFallingPlayer(float dt, float downwardSpeed, float centerPullStrength)
        {
            if (playerController == null) return;

            Vector3 pos = playerController.transform.position;
            Vector3 toCenterHoriz = new Vector3(resolvedVoidCenter.x - pos.x, 0f, resolvedVoidCenter.z - pos.z);
            Vector3 horizMove = toCenterHoriz * Mathf.Clamp01(centerPullStrength * dt);
            Vector3 delta = horizMove + Vector3.down * (downwardSpeed * dt);

            CharacterController cc = playerController.CharacterController;
            if (cc != null && cc.enabled)
            {
                cc.Move(delta);
            }
            else
            {
                playerController.transform.position += delta;
            }
        }

        private void ApplyFreeFallMouseLook(ref float yaw, ref float pitch, float sensitivityScale)
        {
            if (playerController == null || Cursor.lockState != CursorLockMode.Locked) return;

            Vector2 mouseDelta = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null)
            {
                mouseDelta = Mouse.current.delta.ReadValue();
            }
#else
            mouseDelta = new Vector2(Input.GetAxisRaw("Mouse X") * 10f, Input.GetAxisRaw("Mouse Y") * 10f);
#endif
            float sens = 0.12f * sensitivityScale;
            yaw += mouseDelta.x * sens;
            pitch = Mathf.Clamp(pitch - mouseDelta.y * sens, -85f, 85f);
            playerController.SetLookAngles(yaw, pitch);
        }

        #region 深不見底的純黑深淵與凝視後微弱小粒子

        private void BuildBottomlessAbyssDarkness()
        {
            abyssDarknessRoot = new GameObject("Penrose_Abyss_Darkness");
            abyssDarknessRoot.transform.position = resolvedVoidCenter;

            // 在最底層階梯（含下方新增的 Penrose_Stair_base_lower）之下配置多層無碰撞純黑深度薄幕，
            // 避免遮擋任何下層階梯照明，同時讓中央深淵底部維持深不見底的純黑。
            float[] veilHeights = { -10.8f, -12.6f, -14.8f };
            float[] veilAlphas = { 0.45f, 0.78f, 1.0f };

            for (int i = 0; i < veilHeights.Length; i++)
            {
                GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Quad);
                plane.name = $"Abyss_Veil_{i}";
                plane.transform.SetParent(abyssDarknessRoot.transform, false);
                plane.transform.localPosition = new Vector3(0f, veilHeights[i], 0f);
                plane.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                plane.transform.localScale = new Vector3(10.5f, 10.5f, 1f);

                Collider col = plane.GetComponent<Collider>();
                if (col != null) Destroy(col);

                MeshRenderer mr = plane.GetComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;

                if (veilAlphas[i] >= 0.99f)
                {
                    mr.sharedMaterial = pureBlackUnlitMat;
                }
                else
                {
                    Material veilInstance = new Material(abyssVeilMat);
                    Color c = new Color(0.004f, 0.005f, 0.010f, veilAlphas[i]);
                    if (veilInstance.HasProperty("_BaseColor")) veilInstance.SetColor("_BaseColor", c);
                    if (veilInstance.HasProperty("_Color")) veilInstance.SetColor("_Color", c);
                    mr.material = veilInstance;
                }
            }
        }

        private void BuildFaintPostGazeMotes()
        {
            faintMotesRoot = new GameObject("Penrose_Void_FaintMotes");
            faintMotesRoot.transform.position = resolvedVoidCenter + new Vector3(0f, -6.8f, 0f);

            faintAbyssMotes = faintMotesRoot.AddComponent<ParticleSystem>();
            var main = faintAbyssMotes.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6.0f, 9.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.24f, 0.52f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.07f);
            main.maxParticles = 90;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.86f, 0.92f, 1.0f, 0.55f),
                new Color(1.0f, 0.95f, 0.80f, 0.50f)
            );

            var emission = faintAbyssMotes.emission;
            emission.rateOverTime = 0f;

            var shape = faintAbyssMotes.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.82f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            // 極輕柔的飄蕩軌跡
            var noise = faintAbyssMotes.noise;
            noise.enabled = true;
            noise.strength = 0.12f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.15f;

            var colorOverLife = faintAbyssMotes.colorOverLifetime;
            colorOverLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.75f, 0.88f, 1.0f), 0f),
                    new GradientColorKey(new Color(1.0f, 0.97f, 0.88f), 0.55f),
                    new GradientColorKey(new Color(0.70f, 0.85f, 1.0f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.55f, 0.30f),
                    new GradientAlphaKey(0.45f, 0.72f),
                    new GradientAlphaKey(0f, 1f)
                }
            );
            colorOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var sizeOverLife = faintAbyssMotes.sizeOverLifetime;
            sizeOverLife.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve(
                new Keyframe(0f, 0.4f),
                new Keyframe(0.35f, 1.0f),
                new Keyframe(1f, 0.25f)
            );
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var rend = faintMotesRoot.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = starAdditiveMat;
        }

        private void SetFaintMotesActive(bool active)
        {
            if (moteRampCoroutine != null)
            {
                StopCoroutine(moteRampCoroutine);
                moteRampCoroutine = null;
            }

            if (faintAbyssMotes == null) return;

            if (active)
            {
                var em = faintAbyssMotes.emission;
                em.rateOverTime = 0f;
                faintAbyssMotes.Play();
                moteRampCoroutine = StartCoroutine(RampFaintMotesCoroutine());
            }
            else
            {
                var em = faintAbyssMotes.emission;
                em.rateOverTime = 0f;
                faintAbyssMotes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private IEnumerator RampFaintMotesCoroutine()
        {
            float elapsed = 0f;
            float duration = Mathf.Max(0.5f, faintMoteRampDuration);
            while (elapsed < duration && faintAbyssMotes != null && isVoidUnlocked)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                var em = faintAbyssMotes.emission;
                em.rateOverTime = Mathf.Lerp(0f, faintMoteMaxRate, t);
                yield return null;
            }
        }

        #endregion

        #region 星際宇宙 3D 粒子系統（銳利星海 + 多層有機星雲 + 細緻星際流光）

        private void EnsureCosmic3DParticles()
        {
            if (playerCamera == null) playerCamera = Camera.main;
            if (playerCamera == null || cosmic3DRoot != null) return;

            cosmic3DRoot = new GameObject("Interstellar_Cosmic_3D_Particles");
            cosmic3DRoot.transform.SetParent(playerCamera.transform, false);
            cosmic3DRoot.transform.localPosition = Vector3.zero;
            cosmic3DRoot.transform.localRotation = Quaternion.identity;

            // --- 1. 浩瀚 3D 深空銳利星野（由下方湧向四周並掠過鏡頭） ---
            GameObject starsObj = new GameObject("DeepSpace_Stars");
            starsObj.transform.SetParent(cosmic3DRoot.transform, false);
            starsObj.transform.localPosition = new Vector3(0f, 0f, 14f);
            starsObj.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            cosmicDistantStars = starsObj.AddComponent<ParticleSystem>();
            var sm = cosmicDistantStars.main;
            sm.playOnAwake = false;
            sm.loop = true;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 3.2f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(6.0f, 16.0f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.14f);
            sm.maxParticles = 700;
            sm.simulationSpace = ParticleSystemSimulationSpace.Local;
            sm.startColor = BuildStarSpectralGradient();

            var se = cosmicDistantStars.emission;
            se.rateOverTime = 95f;

            var ss = cosmicDistantStars.shape;
            ss.shapeType = ParticleSystemShapeType.Box;
            ss.scale = new Vector3(22f, 16f, 10f);

            var sc = cosmicDistantStars.colorOverLifetime;
            sc.enabled = true;
            Gradient sGrad = new Gradient();
            sGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(0.9f, 0.8f), new GradientAlphaKey(0f, 1f) }
            );
            sc.color = new ParticleSystem.MinMaxGradient(sGrad);

            var sr = starsObj.GetComponent<ParticleSystemRenderer>();
            sr.sharedMaterial = starAdditiveMat;

            // --- 2. 柔美有機深空星雲（深靛藍 / 宇宙青 / 淡星紫 / 微金塵） ---
            GameObject nebulaObj = new GameObject("Cosmic_Nebulae");
            nebulaObj.transform.SetParent(cosmic3DRoot.transform, false);
            nebulaObj.transform.localPosition = new Vector3(0f, 0f, 20f);
            nebulaObj.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            cosmicNebulaClouds = nebulaObj.AddComponent<ParticleSystem>();
            var nm = cosmicNebulaClouds.main;
            nm.playOnAwake = false;
            nm.loop = true;
            nm.startLifetime = new ParticleSystem.MinMaxCurve(3.4f, 5.2f);
            nm.startSpeed = new ParticleSystem.MinMaxCurve(3.0f, 6.5f);
            nm.startSize = new ParticleSystem.MinMaxCurve(4.5f, 11.0f);
            nm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            nm.maxParticles = 45;
            nm.simulationSpace = ParticleSystemSimulationSpace.Local;
            nm.startColor = BuildNebulaColorGradient();

            var ne = cosmicNebulaClouds.emission;
            ne.rateOverTime = 7.5f;

            var ns = cosmicNebulaClouds.shape;
            ns.shapeType = ParticleSystemShapeType.Box;
            ns.scale = new Vector3(24f, 16f, 8f);

            var nRot = cosmicNebulaClouds.rotationOverLifetime;
            nRot.enabled = true;
            nRot.z = new ParticleSystem.MinMaxCurve(-0.18f, 0.18f);

            var nc = cosmicNebulaClouds.colorOverLifetime;
            nc.enabled = true;
            Gradient nGrad = new Gradient();
            nGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.16f, 0.35f), new GradientAlphaKey(0.12f, 0.7f), new GradientAlphaKey(0f, 1f) }
            );
            nc.color = new ParticleSystem.MinMaxGradient(nGrad);

            var nr = nebulaObj.GetComponent<ParticleSystemRenderer>();
            nr.sharedMaterial = nebulaAdditiveMat;

            // --- 3. 細緻星際流光絲（中後段加速穿梭感） ---
            GameObject warpObj = new GameObject("Interstellar_WarpStreaks");
            warpObj.transform.SetParent(cosmic3DRoot.transform, false);
            warpObj.transform.localPosition = new Vector3(0f, 0f, 18f);
            warpObj.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            cosmicWarpStreaks = warpObj.AddComponent<ParticleSystem>();
            var wm = cosmicWarpStreaks.main;
            wm.playOnAwake = false;
            wm.loop = true;
            wm.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
            wm.startSpeed = new ParticleSystem.MinMaxCurve(22.0f, 40.0f);
            wm.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.042f);
            wm.maxParticles = 320;
            wm.simulationSpace = ParticleSystemSimulationSpace.Local;
            wm.startColor = BuildStarSpectralGradient();

            var we = cosmicWarpStreaks.emission;
            we.rateOverTime = 30f;

            var ws = cosmicWarpStreaks.shape;
            ws.shapeType = ParticleSystemShapeType.Donut;
            ws.radius = 6.2f;
            ws.donutRadius = 4.0f;

            var wc = cosmicWarpStreaks.colorOverLifetime;
            wc.enabled = true;
            Gradient wGrad = new Gradient();
            wGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.8f, 0.92f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.25f), new GradientAlphaKey(0f, 1f) }
            );
            wc.color = new ParticleSystem.MinMaxGradient(wGrad);

            var wr = warpObj.GetComponent<ParticleSystemRenderer>();
            wr.renderMode = ParticleSystemRenderMode.Stretch;
            wr.lengthScale = 12f;
            wr.velocityScale = 0.08f;
            wr.sharedMaterial = streakAdditiveMat;
        }

        private static ParticleSystem.MinMaxGradient BuildStarSpectralGradient()
        {
            Gradient g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.68f, 0.84f, 1.00f), 0.0f), // O/B 冰藍星
                    new GradientColorKey(new Color(0.98f, 0.99f, 1.00f), 0.4f), // A 純白星
                    new GradientColorKey(new Color(1.00f, 0.94f, 0.78f), 0.75f),// G 暖白金星
                    new GradientColorKey(new Color(0.80f, 0.74f, 1.00f), 1.0f)  // 星雲紫白星
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) }
            );
            ParticleSystem.MinMaxGradient mmg = new ParticleSystem.MinMaxGradient(g);
            mmg.mode = ParticleSystemGradientMode.RandomColor;
            return mmg;
        }

        private static ParticleSystem.MinMaxGradient BuildNebulaColorGradient()
        {
            Gradient g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.10f, 0.18f, 0.45f), 0.0f), // 深靛藍星雲
                    new GradientColorKey(new Color(0.14f, 0.42f, 0.56f), 0.38f),// 深空青光
                    new GradientColorKey(new Color(0.32f, 0.20f, 0.48f), 0.72f),// 幽微宇宙紫
                    new GradientColorKey(new Color(0.52f, 0.42f, 0.26f), 1.0f)  // 極淡星塵金
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) }
            );
            ParticleSystem.MinMaxGradient mmg = new ParticleSystem.MinMaxGradient(g);
            mmg.mode = ParticleSystemGradientMode.RandomColor;
            return mmg;
        }

        #endregion

        #region 全螢幕銳利星空視差層與黑屏淡出

        private void BuildFinaleOverlayUI()
        {
            GameObject canvasObj = new GameObject("Penrose_Finale_Overlay_Canvas");
            finaleCanvas = canvasObj.AddComponent<Canvas>();
            finaleCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            finaleCanvas.sortingOrder = 850;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // 1. 純黑淡出底層
            GameObject blackObj = new GameObject("Blackout_Fade_Layer");
            blackObj.transform.SetParent(canvasObj.transform, false);
            Image blackImg = blackObj.AddComponent<Image>();
            blackImg.color = Color.black;
            blackImg.raycastTarget = false;
            blackFadeGroup = blackObj.AddComponent<CanvasGroup>();
            blackFadeGroup.alpha = 0f;
            blackFadeGroup.blocksRaycasts = false;
            blackFadeGroup.interactable = false;
            StretchFull(blackObj.GetComponent<RectTransform>());

            // 2. 全螢幕星際星點與細緻流光層（位於黑幕之上，讓星辰在黑幕漸濃時優雅隱去）
            GameObject cosmicLayer = new GameObject("Interstellar_Overlay_Stars");
            cosmicLayer.transform.SetParent(canvasObj.transform, false);
            StretchFull(cosmicLayer.AddComponent<RectTransform>());
            cosmicOverlayGroup = cosmicLayer.AddComponent<CanvasGroup>();
            cosmicOverlayGroup.alpha = 0f;
            cosmicOverlayGroup.blocksRaycasts = false;
            cosmicOverlayGroup.interactable = false;

            overlayParticles.Clear();
            int count = Mathf.Clamp(overlayCosmicParticleCount, 40, 180);
            for (int i = 0; i < count; i++)
            {
                bool isStreak = (i % 3 == 0);
                GameObject pObj = new GameObject(isStreak ? $"WarpRay_{i:D3}" : $"Star_{i:D3}");
                pObj.transform.SetParent(cosmicLayer.transform, false);

                RawImage img = pObj.AddComponent<RawImage>();
                img.texture = isStreak ? warpStreakTex : starPinpointTex;
                img.raycastTarget = false;

                RectTransform rt = pObj.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);

                Color c = PickCosmicColor(i);
                img.color = new Color(c.r, c.g, c.b, 0f);

                overlayParticles.Add(new CosmicOverlayParticle
                {
                    rect = rt,
                    image = img,
                    isStreak = isStreak,
                    baseColor = c,
                    baseWidth = isStreak ? UnityEngine.Random.Range(1.8f, 3.8f) : UnityEngine.Random.Range(4f, 15f),
                    baseLength = isStreak ? UnityEngine.Random.Range(42f, 155f) : UnityEngine.Random.Range(4f, 15f)
                });
            }

            // 3. 柔和星際地平線光暈（使用有機雲霧紋理，避免生硬平塗色塊）
            GameObject glowObj = new GameObject("Cosmic_Horizon_Glow");
            glowObj.transform.SetParent(canvasObj.transform, false);
            cosmicHorizonGlow = glowObj.AddComponent<RawImage>();
            cosmicHorizonGlow.texture = nebulaCloudTex;
            cosmicHorizonGlow.color = new Color(0.75f, 0.88f, 1f, 0f);
            cosmicHorizonGlow.raycastTarget = false;
            RectTransform glowRT = glowObj.GetComponent<RectTransform>();
            glowRT.anchorMin = new Vector2(0.5f, 0.5f);
            glowRT.anchorMax = new Vector2(0.5f, 0.5f);
            glowRT.sizeDelta = new Vector2(2200f, 1800f);
        }

        private static Color PickCosmicColor(int index)
        {
            switch (index % 5)
            {
                case 0: return new Color(0.72f, 0.87f, 1.00f, 1f); // 冰藍星
                case 1: return new Color(1.00f, 1.00f, 1.00f, 1f); // 純星白
                case 2: return new Color(1.00f, 0.94f, 0.78f, 1f); // 暖月光金
                case 3: return new Color(0.82f, 0.76f, 1.00f, 1f); // 星雲淡紫
                default: return new Color(0.62f, 0.93f, 1.00f, 1f);// 極光星青
            }
        }

        private void InitializeOverlayCosmicParticles()
        {
            for (int i = 0; i < overlayParticles.Count; i++)
            {
                RespawnOverlayParticle(overlayParticles[i], true);
            }
        }

        private void RespawnOverlayParticle(CosmicOverlayParticle p, bool randomInitialRadius)
        {
            float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            p.dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            p.radius = randomInitialRadius
                ? UnityEngine.Random.Range(45f, 1020f)
                : UnityEngine.Random.Range(25f, 220f);
            p.speed = p.isStreak
                ? UnityEngine.Random.Range(420f, 960f)
                : UnityEngine.Random.Range(95f, 340f);
            p.maxLife = p.isStreak
                ? UnityEngine.Random.Range(0.55f, 1.15f)
                : UnityEngine.Random.Range(1.2f, 2.6f);
            p.life = randomInitialRadius ? UnityEngine.Random.Range(0f, p.maxLife) : 0f;

            p.rect.anchoredPosition = p.dir * p.radius;
            if (p.isStreak)
            {
                float deg = Mathf.Atan2(p.dir.y, p.dir.x) * Mathf.Rad2Deg - 90f;
                p.rect.localRotation = Quaternion.Euler(0f, 0f, deg);
            }
            else
            {
                p.rect.localRotation = Quaternion.identity;
            }
        }

        private void UpdateOverlayCosmicParticles(float dt, float speedMultiplier, float masterAlpha, float warpIntensity)
        {
            for (int i = 0; i < overlayParticles.Count; i++)
            {
                CosmicOverlayParticle p = overlayParticles[i];
                p.life += dt;
                p.radius += p.speed * speedMultiplier * dt;

                if (p.life >= p.maxLife || p.radius > 1250f)
                {
                    RespawnOverlayParticle(p, false);
                }

                float normLife = Mathf.Clamp01(p.life / p.maxLife);
                float alphaCurve = Mathf.Sin(normLife * Mathf.PI);

                p.rect.anchoredPosition = p.dir * p.radius;

                if (p.isStreak)
                {
                    // 流光僅在開始星際加速時逐漸拉長顯現
                    float stretch = Mathf.Lerp(0.25f, 1.5f, warpIntensity) * Mathf.Lerp(0.6f, 1.3f, normLife);
                    p.rect.sizeDelta = new Vector2(p.baseWidth, p.baseLength * stretch);
                    Color c = p.baseColor;
                    c.a = alphaCurve * masterAlpha * warpIntensity * 0.82f;
                    p.image.color = c;
                }
                else
                {
                    // 銳利星點帶有自然星光閃爍
                    float twinkle = 0.78f + 0.22f * Mathf.Sin((Time.time * 4.5f) + i);
                    float size = p.baseWidth * Mathf.Lerp(0.75f, 1.25f, normLife);
                    p.rect.sizeDelta = new Vector2(size, size);
                    Color c = p.baseColor;
                    c.a = alphaCurve * masterAlpha * twinkle * 0.90f;
                    p.image.color = c;
                }
            }
        }

        #endregion

        #region 高質感程序化宇宙貼圖與材質

        private void GenerateCosmicTexturesAndMaterials()
        {
            // 1. 銳利星點貼圖（極細亮核 + 柔和十字星芒，呈現望遠鏡真實星光質感）
            starPinpointTex = CreatePinpointStarTexture(64);
            // 2. 多重分形雜訊星雲貼圖（自然有機雲霧，絕非生硬圓球）
            nebulaCloudTex = CreateNebulaCloudTexture(128);
            // 3. 細緻星際流光條紋貼圖
            warpStreakTex = CreateWarpStreakTexture(32, 128);

            starAdditiveMat = CreateAdditiveParticleMaterial("M_Cosmic_Stars_Runtime", starPinpointTex);
            nebulaAdditiveMat = CreateAdditiveParticleMaterial("M_Cosmic_Nebula_Runtime", nebulaCloudTex);
            streakAdditiveMat = CreateAdditiveParticleMaterial("M_Cosmic_Streak_Runtime", warpStreakTex);

            // 深淵純黑材質（不透明 + 半透明層）
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlitShader == null) unlitShader = Shader.Find("Unlit/Color");

            pureBlackUnlitMat = new Material(unlitShader);
            pureBlackUnlitMat.name = "M_Abyss_PureBlack_Runtime";
            Color abyssBlack = new Color(0.004f, 0.005f, 0.010f, 1f);
            if (pureBlackUnlitMat.HasProperty("_BaseColor")) pureBlackUnlitMat.SetColor("_BaseColor", abyssBlack);
            if (pureBlackUnlitMat.HasProperty("_Color")) pureBlackUnlitMat.SetColor("_Color", abyssBlack);

            abyssVeilMat = new Material(unlitShader);
            abyssVeilMat.name = "M_Abyss_Veil_Runtime";
            if (abyssVeilMat.HasProperty("_Surface")) abyssVeilMat.SetFloat("_Surface", 1f);
            if (abyssVeilMat.HasProperty("_Blend")) abyssVeilMat.SetFloat("_Blend", 0f);
            if (abyssVeilMat.HasProperty("_SrcBlend")) abyssVeilMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (abyssVeilMat.HasProperty("_DstBlend")) abyssVeilMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (abyssVeilMat.HasProperty("_ZWrite")) abyssVeilMat.SetInt("_ZWrite", 0);
            abyssVeilMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            abyssVeilMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        private static Texture2D CreatePinpointStarTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);

                    // 銳利核心 + 極柔和微暈 + 細緻四芒星衍射線
                    float core = Mathf.Exp(-r * r * 26f);
                    float halo = Mathf.Exp(-r * r * 5.5f) * 0.28f;
                    float spikeH = Mathf.Exp(-Mathf.Abs(ny) * 28f) * Mathf.Exp(-Mathf.Abs(nx) * 3.8f) * 0.42f;
                    float spikeV = Mathf.Exp(-Mathf.Abs(nx) * 28f) * Mathf.Exp(-Mathf.Abs(ny) * 3.8f) * 0.42f;
                    float edgeMask = Mathf.Clamp01(1f - Mathf.SmoothStep(0.75f, 1.0f, r));

                    float alpha = Mathf.Clamp01((core + halo + spikeH + spikeV) * edgeMask);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateNebulaCloudTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                float ny = v * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float nx = u * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);

                    // 3 層 Perlin fBm 營造自然星雲氣體層次
                    float n1 = Mathf.PerlinNoise(u * 3.2f + 1.7f, v * 3.2f + 4.3f);
                    float n2 = Mathf.PerlinNoise(u * 6.5f + 9.1f, v * 6.5f + 2.8f);
                    float n3 = Mathf.PerlinNoise(u * 13.0f + 3.4f, v * 13.0f + 7.2f);
                    float fbm = n1 * 0.55f + n2 * 0.30f + n3 * 0.15f;

                    float radialMask = Mathf.Pow(Mathf.Clamp01(1f - r), 1.9f);
                    float cloud = Mathf.Clamp01((fbm - 0.18f) * 1.45f) * radialMask;

                    pixels[y * size + x] = new Color(1f, 1f, 1f, cloud);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateWarpStreakTexture(int width, int height)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color[] pixels = new Color[width * height];

            for (int y = 0; y < height; y++)
            {
                float v = y / (float)(height - 1); // 0 = 尾端, 1 = 亮頭
                float lengthFade = Mathf.Pow(v, 1.8f) * Mathf.Clamp01(1f - Mathf.SmoothStep(0.86f, 1.0f, v));
                for (int x = 0; x < width; x++)
                {
                    float nx = (x / (float)(width - 1)) * 2f - 1f;
                    float widthCore = Mathf.Exp(-nx * nx * 10f);
                    float alpha = Mathf.Clamp01(widthCore * lengthFade);
                    pixels[y * width + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Material CreateAdditiveParticleMaterial(string matName, Texture2D tex)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            Material mat = new Material(shader);
            mat.name = matName;
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return mat;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        #endregion

        private void OnDrawGizmosSelected()
        {
            Vector3 center = Application.isPlaying ? resolvedVoidCenter : transform.position;
            Gizmos.color = isVoidUnlocked ? new Color(0.75f, 0.90f, 1f, 0.85f) : new Color(0.25f, 0.35f, 0.55f, 0.65f);
            Gizmos.DrawWireSphere(center, voidHorizontalRadius);
            Gizmos.DrawLine(center + Vector3.up * 4f, center + Vector3.down * 10f);
        }
    }
}
