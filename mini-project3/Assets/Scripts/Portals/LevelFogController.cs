using System.Collections.Generic;
using UnityEngine;
using MiniProject.GameFlow;
using MiniProject.Player;

namespace MiniProject.Portals
{
    /// <summary>
    /// 關卡霧氣總控管理器（Level 2-1 專用，亦可掛於任何場景）：
    /// - 在 Inspector 直接控制全域霧氣模式（ExponentialSquared / Exponential / Linear）、顏色、密度與起訖距離。
    /// - 自動整合場景中所有局部霧氣區（FogDensityZone）與隱密傳送平台（StealthPlatformTeleporter）的加霧／散霧權重，
    ///   隨玩家靠近自動平滑濃化霧氣，離開後柔和恢復。
    /// - 同步將主相機背景色與霧氣顏色融合，讓遠處平台自然沒入濃霧中無硬邊破綻。
    /// </summary>
    public class LevelFogController : MonoBehaviour
    {
        public interface IFogModifier
        {
            /// <summary>
            /// 計算此區域在玩家目前位置下的影響權重 (0 = 無影響, 1 = 最大影響) 與目標霧氣參數。
            /// </summary>
            bool EvaluateFog(
                Vector3 playerPos,
                out float weight,
                out float targetDensity,
                out float targetStartDist,
                out float targetEndDist,
                out bool overrideColor,
                out Color targetColor,
                out int priority);
        }

        [Header("1. 全域基礎霧氣設定（可視範圍約 1~2 個平台）")]
        [SerializeField] private bool enableFog = true;
        [SerializeField] private FogMode fogMode = FogMode.ExponentialSquared;
        [ColorUsage(false, true)]
        [SerializeField] private Color baseFogColor = new Color(0.86f, 0.90f, 0.96f, 1f);

        [Tooltip("環境漫射光（搭配亮白霧氣，讓平台表面柔和受光不發黑）")]
        [SerializeField] private bool syncAmbientLight = true;
        [SerializeField] private Color mistyAmbientColor = new Color(0.32f, 0.36f, 0.42f, 1f);

        [Tooltip("是否啟用環繞玩家的漂浮微粒（預設關閉，維持最純淨平滑的亮白霧氣，不會出現方塊）")]
        [SerializeField] private bool enableFloatingMistParticles = false;
        [Range(0f, 0.5f)]
        [SerializeField] private float mistParticleAlpha = 0.14f;

        [Tooltip("Exponential / ExponentialSquared 模式下的基礎密度（約 0.115 對應 1~2 個平台可視距離）")]
        [Range(0.005f, 0.5f)]
        [SerializeField] private float baseFogDensity = 0.115f;

        [Tooltip("Linear 模式下的霧氣起始距離（公尺）")]
        [Min(0f)]
        [SerializeField] private float baseFogStartDistance = 2.5f;

        [Tooltip("Linear 模式下的霧氣完全遮蔽距離（公尺，約 12~14m 對應 1~2 個平台）")]
        [Min(1f)]
        [SerializeField] private float baseFogEndDistance = 13.0f;

        [Header("2. 動態過渡與主選單設定")]
        [Tooltip("霧氣隨位置變化時的平滑過渡速度（越大變化越快）")]
        [Range(0.5f, 15f)]
        [SerializeField] private float transitionSpeed = 3.2f;

        [Tooltip("是否同步將 Camera.main 背景色設為目前霧氣色（避免遠方出現突兀黑塊）")]
        [SerializeField] private bool syncCameraBackgroundColor = true;

        [Tooltip("在開頭主選單與劇情對話畫面時放寬霧氣，讓背景保持清晰有層次（避免灰矇矇一片）")]
        [SerializeField] private bool relaxFogOnMainMenu = true;
        [Range(0.005f, 0.2f)]
        [SerializeField] private float mainMenuFogDensity = 0.024f;
        [Min(5f)]
        [SerializeField] private float mainMenuFogEndDistance = 42f;

        private static readonly List<IFogModifier> RegisteredModifiers = new List<IFogModifier>();
        private static LevelFogController activeInstance;

        private Transform playerTransform;
        private Camera mainCamera;
        private GameFlowManager cachedFlow;
        private ParticleSystem mistParticles;
        private Material mistParticleMat;
        private Texture2D mistParticleTex;

        private float currentDensity;
        private float currentStartDist;
        private float currentEndDist;
        private Color currentColor;

        // 傳送後短暫維持濃霧（避免傳送瞬間霧氣突然變淡露餡）
        private float forcedBoostTimer = 0f;
        private float forcedBoostDensity = 0.28f;
        private float forcedBoostStart = 0.5f;
        private float forcedBoostEnd = 5.5f;
        private bool forcedBoostOverrideColor = false;
        private Color forcedBoostColor;

        public static LevelFogController Instance => activeInstance;
        public FogMode CurrentFogMode => fogMode;
        public float BaseFogDensity => baseFogDensity;
        public float BaseFogStartDistance => baseFogStartDistance;
        public float BaseFogEndDistance => baseFogEndDistance;
        public Color BaseFogColor => baseFogColor;

        // 劇情過場／畫面碎裂動畫專用霧氣覆寫（讓墜落宇宙與場景內碎裂鏡頭不被白霧蓋掉）
        private static bool s_cutsceneFogOverride = false;
        private static Color s_cutsceneFogColor = new Color(0.02f, 0.03f, 0.06f, 1f);
        private static float s_cutsceneFogDensity = 0.015f;
        private static Color s_cutsceneAmbientColor = new Color(0.18f, 0.21f, 0.28f, 1f);

        public static void SetCutsceneFogOverride(bool active, Color fogColor, float density, Color ambientColor)
        {
            s_cutsceneFogOverride = active;
            s_cutsceneFogColor = fogColor;
            s_cutsceneFogDensity = Mathf.Max(0.001f, density);
            s_cutsceneAmbientColor = ambientColor;
            if (activeInstance != null)
            {
                activeInstance.ApplyCutsceneOverrideImmediate();
            }
        }

        public static void ClearCutsceneFogOverride()
        {
            s_cutsceneFogOverride = false;
        }

        private void ApplyCutsceneOverrideImmediate()
        {
            if (!s_cutsceneFogOverride) return;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = s_cutsceneFogColor;
            RenderSettings.fogDensity = s_cutsceneFogDensity;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = s_cutsceneAmbientColor;
            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera != null && mainCamera.clearFlags == CameraClearFlags.SolidColor)
                mainCamera.backgroundColor = s_cutsceneFogColor;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            RegisteredModifiers.Clear();
            activeInstance = null;
            s_cutsceneFogOverride = false;
        }

        public static void RegisterModifier(IFogModifier mod)
        {
            if (mod != null && !RegisteredModifiers.Contains(mod))
                RegisteredModifiers.Add(mod);
        }

        public static void UnregisterModifier(IFogModifier mod)
        {
            if (mod != null)
                RegisteredModifiers.Remove(mod);
        }

        public void ConfigureBaseFog(
            FogMode mode,
            Color color,
            float density,
            float startDistance = 2.5f,
            float endDistance = 13.0f,
            float blendSpeed = 3.2f)
        {
            enableFog = true;
            fogMode = mode;
            baseFogColor = color;
            baseFogDensity = Mathf.Clamp(density, 0.005f, 0.5f);
            baseFogStartDistance = Mathf.Max(0f, startDistance);
            baseFogEndDistance = Mathf.Max(baseFogStartDistance + 1f, endDistance);
            transitionSpeed = Mathf.Clamp(blendSpeed, 0.5f, 15f);
            ApplyImmediateToRenderSettings();
        }

        /// <summary>
        /// 供隱密傳送平台在傳送完成當下呼叫，於目的地短暫維持濃霧，讓玩家難以察覺位移。
        /// </summary>
        public void HoldDenseFogAfterTeleport(
            float durationSeconds,
            float density,
            float startDist,
            float endDist,
            bool overrideColor,
            Color color)
        {
            if (durationSeconds <= 0f) return;
            forcedBoostTimer = Mathf.Max(forcedBoostTimer, durationSeconds);
            forcedBoostDensity = density;
            forcedBoostStart = startDist;
            forcedBoostEnd = endDist;
            forcedBoostOverrideColor = overrideColor;
            forcedBoostColor = color;
        }

        private void OnEnable()
        {
            activeInstance = this;
        }

        private void OnDisable()
        {
            if (activeInstance == this) activeInstance = null;
        }

        private void Start()
        {
            currentDensity = baseFogDensity;
            currentStartDist = baseFogStartDistance;
            currentEndDist = baseFogEndDistance;
            currentColor = baseFogColor;
            ApplyImmediateToRenderSettings();
            if (enableFloatingMistParticles)
            {
                BuildFloatingMistParticles();
            }
        }

        private void OnDestroy()
        {
            if (mistParticles != null) Destroy(mistParticles.gameObject);
            if (mistParticleMat != null) Destroy(mistParticleMat);
            if (mistParticleTex != null) Destroy(mistParticleTex);
        }

        private void OnValidate()
        {
            if (!Application.isPlaying && enableFog)
            {
                currentDensity = baseFogDensity;
                currentStartDist = baseFogStartDistance;
                currentEndDist = baseFogEndDistance;
                currentColor = baseFogColor;
                ApplyImmediateToRenderSettings();
            }
        }

        private void LateUpdate()
        {
            if (s_cutsceneFogOverride)
            {
                ApplyCutsceneOverrideImmediate();
                return;
            }

            if (!enableFog)
            {
                if (RenderSettings.fog) RenderSettings.fog = false;
                return;
            }

            ResolveReferences();

            float targetDensity = baseFogDensity;
            float targetStart = baseFogStartDistance;
            float targetEnd = baseFogEndDistance;
            Color targetColor = baseFogColor;

            bool isMenuOrStory = relaxFogOnMainMenu &&
                                 cachedFlow != null &&
                                 (cachedFlow.CurrentState == GameFlowManager.GameState.MainMenu ||
                                  cachedFlow.CurrentState == GameFlowManager.GameState.StoryCutscene);

            if (isMenuOrStory)
            {
                targetDensity = mainMenuFogDensity;
                targetStart = baseFogStartDistance;
                targetEnd = mainMenuFogEndDistance;
            }
            else if (playerTransform != null)
            {
                Vector3 pPos = playerTransform.position;

                // 1. 評估所有註冊的局部霧氣區（包含隱密傳送平台與清晰觀景區），取最高優先權或最強權重
                float bestWeight = 0f;
                int bestPriority = int.MinValue;
                float bestDens = baseFogDensity;
                float bestStart = baseFogStartDistance;
                float bestEnd = baseFogEndDistance;
                bool bestOvCol = false;
                Color bestCol = baseFogColor;

                for (int i = RegisteredModifiers.Count - 1; i >= 0; i--)
                {
                    IFogModifier mod = RegisteredModifiers[i];
                    if (mod == null || (mod is Object uObj && uObj == null))
                    {
                        RegisteredModifiers.RemoveAt(i);
                        continue;
                    }

                    if (mod.EvaluateFog(pPos, out float w, out float d, out float s, out float e, out bool ovC, out Color c, out int prio))
                    {
                        if (w <= 0.001f) continue;

                        if (prio > bestPriority || (prio == bestPriority && w > bestWeight))
                        {
                            bestPriority = prio;
                            bestWeight = w;
                            bestDens = d;
                            bestStart = s;
                            bestEnd = e;
                            bestOvCol = ovC;
                            bestCol = c;
                        }
                    }
                }

                if (bestWeight > 0.001f)
                {
                    targetDensity = Mathf.Lerp(baseFogDensity, bestDens, bestWeight);
                    targetStart = Mathf.Lerp(baseFogStartDistance, bestStart, bestWeight);
                    targetEnd = Mathf.Lerp(baseFogEndDistance, bestEnd, bestWeight);
                    if (bestOvCol)
                        targetColor = Color.Lerp(baseFogColor, bestCol, bestWeight);
                }

                // 2. 傳送後短暫維持濃霧（取更濃的一方，不讓霧氣突降）
                if (forcedBoostTimer > 0f)
                {
                    forcedBoostTimer -= Time.deltaTime;
                    float holdAlpha = Mathf.Clamp01(forcedBoostTimer / 0.6f);
                    targetDensity = Mathf.Max(targetDensity, Mathf.Lerp(baseFogDensity, forcedBoostDensity, holdAlpha));
                    targetStart = Mathf.Min(targetStart, Mathf.Lerp(baseFogStartDistance, forcedBoostStart, holdAlpha));
                    targetEnd = Mathf.Min(targetEnd, Mathf.Lerp(baseFogEndDistance, forcedBoostEnd, holdAlpha));
                    if (forcedBoostOverrideColor)
                        targetColor = Color.Lerp(targetColor, forcedBoostColor, holdAlpha);
                }
            }

            float lerpT = 1f - Mathf.Exp(-transitionSpeed * Time.deltaTime);
            currentDensity = Mathf.Lerp(currentDensity, targetDensity, lerpT);
            currentStartDist = Mathf.Lerp(currentStartDist, targetStart, lerpT);
            currentEndDist = Mathf.Lerp(currentEndDist, targetEnd, lerpT);
            currentColor = Color.Lerp(currentColor, targetColor, lerpT);

            ApplyImmediateToRenderSettings();
            UpdateFloatingMistParticles();
        }

        private void ApplyImmediateToRenderSettings()
        {
            RenderSettings.fog = enableFog;
            RenderSettings.fogMode = fogMode;
            RenderSettings.fogColor = currentColor;
            RenderSettings.fogDensity = currentDensity;
            RenderSettings.fogStartDistance = currentStartDist;
            RenderSettings.fogEndDistance = currentEndDist;

            if (syncAmbientLight)
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = mistyAmbientColor;
            }

            if (syncCameraBackgroundColor)
            {
                if (mainCamera == null) mainCamera = Camera.main;
                if (mainCamera != null && mainCamera.clearFlags == CameraClearFlags.SolidColor)
                {
                    mainCamera.backgroundColor = currentColor;
                }
            }
        }

        private void BuildFloatingMistParticles()
        {
            if (mistParticles != null) return;

            int sz = 64;
            mistParticleTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            float half = sz * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    mistParticleTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            mistParticleTex.Apply();

            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Particles/Standard Unlit")
                    ?? Shader.Find("Sprites/Default");
            if (s != null)
            {
                mistParticleMat = new Material(s);
                if (mistParticleMat.HasProperty("_BaseMap")) mistParticleMat.SetTexture("_BaseMap", mistParticleTex);
                else if (mistParticleMat.HasProperty("_MainTex")) mistParticleMat.SetTexture("_MainTex", mistParticleTex);
                if (mistParticleMat.HasProperty("_Surface")) mistParticleMat.SetFloat("_Surface", 1f);
                if (mistParticleMat.HasProperty("_Blend")) mistParticleMat.SetFloat("_Blend", 0f);
                if (mistParticleMat.HasProperty("_SrcBlend")) mistParticleMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mistParticleMat.HasProperty("_DstBlend")) mistParticleMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (mistParticleMat.HasProperty("_ZWrite")) mistParticleMat.SetFloat("_ZWrite", 0f);
                mistParticleMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mistParticleMat.SetOverrideTag("RenderType", "Transparent");
                mistParticleMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }

            GameObject go = new GameObject("BrightWhiteMist_Particles");
            go.transform.SetParent(transform, false);
            mistParticles = go.AddComponent<ParticleSystem>();

            var main = mistParticles.main;
            main.playOnAwake = true;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(3.2f, 6.2f);
            main.maxParticles = 65;
            main.startColor = new Color(0.95f, 0.97f, 1.0f, mistParticleAlpha);

            var em = mistParticles.emission;
            em.rateOverTime = 10f;

            var shape = mistParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 11f;

            var colOverLife = mistParticles.colorOverLifetime;
            colOverLife.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.35f), new GradientAlphaKey(1f, 0.65f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = new ParticleSystem.MinMaxGradient(g);

            var rend = go.GetComponent<ParticleSystemRenderer>();
            if (rend != null && mistParticleMat != null)
            {
                rend.sharedMaterial = mistParticleMat;
                rend.renderMode = ParticleSystemRenderMode.Billboard;
            }
        }

        private void UpdateFloatingMistParticles()
        {
            if (mistParticles == null) return;
            if (!enableFloatingMistParticles)
            {
                if (mistParticles.isPlaying) mistParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                return;
            }
            if (!mistParticles.isPlaying) mistParticles.Play();

            if (playerTransform != null)
            {
                mistParticles.transform.position = playerTransform.position + Vector3.up * 0.5f;
            }

            // 霧越濃（例如在隱密傳送平台上），漂浮白霧微粒也越厚實明亮
            float boostRatio = Mathf.Clamp01((currentDensity - baseFogDensity) / Mathf.Max(0.05f, baseFogDensity));
            var main = mistParticles.main;
            Color c = Color.Lerp(currentColor, Color.white, 0.35f);
            c.a = Mathf.Lerp(mistParticleAlpha, Mathf.Min(0.55f, mistParticleAlpha * 2.1f), boostRatio);
            main.startColor = c;

            var em = mistParticles.emission;
            em.rateOverTime = Mathf.Lerp(9f, 22f, boostRatio);
        }

        private void ResolveReferences()
        {
            if (playerTransform == null)
            {
                PlayerController pc = FindAnyObjectByType<PlayerController>();
                if (pc != null) playerTransform = pc.transform;
                else
                {
                    GameObject tagged = GameObject.FindGameObjectWithTag("Player");
                    if (tagged != null) playerTransform = tagged.transform;
                }
            }
            if (mainCamera == null) mainCamera = Camera.main;
            if (cachedFlow == null) cachedFlow = FindAnyObjectByType<GameFlowManager>();
        }
    }
}
