using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using MiniProject.GameFlow;
using MiniProject.Player;

namespace MiniProject.Cutscene
{
    /// <summary>
    /// Atmospheric entry cutscene for AltarSanctuary matching the sanctuary's dark-stone,
    /// antique-brass Armillary Sphere, and pitch-black starry cosmic void aesthetic:
    /// 1. Camera softly gazes across the dim sanctuary hall.
    /// 2. A pitch-black circular cosmic rift framed by delicate counter-rotating antique-gold
    ///    celestial rings opens on the ceiling, drifting fine starlight & gold dust downward.
    /// 3. The protagonist descends through the rift playing its real falling animation and lands
    ///    with a fine moonlit dust & stardust burst.
    /// 4. The ceiling rift smoothly closes as the camera glides behind the rabbit toward the Armillary Sphere.
    /// </summary>
    public class AltarSanctuaryIntroCutscene : MonoBehaviour
    {
        public static bool IsPlaying { get; private set; }
        public static int LastSkipFrame { get; private set; } = -1;

        [Header("Trigger Condition")]
        [SerializeField] private bool playOnlyInAct1 = false;
        [SerializeField] private bool allowSkipWithSpace = true;

        [Header("Scene References")]
        [SerializeField] private Transform armillaryTarget;
        [SerializeField] private Material portalSurfaceMaterial;
        [SerializeField] private float ceilingPortalHeightOverride = 0f;

        [Header("Cutscene Timing (Seconds)")]
        [SerializeField] private float roomGazeDuration = 1.65f;
        [SerializeField] private float portalOpenDuration = 1.45f;
        [SerializeField] private float fallDuration = 1.10f;
        [SerializeField] private float landSettleDuration = 0.72f;
        [SerializeField] private float panToSphereDuration = 2.45f;
        [SerializeField] private float sphereHoldDuration = 0.75f;

        [Header("Sanctuary-Matched Rift Visuals")]
        [SerializeField] private float portalMaxRadius = 1.95f;
        [SerializeField] private float portalSpinSpeed = 24f;
        [SerializeField] private Color portalGlowColor = new Color(0.92f, 0.84f, 0.64f, 1f);

        private PlayerController playerController;
        private PlayerRabbitVisualController rabbitVisual;
        private CharacterController playerCC;
        private Camera mainCamera;
        private Camera cutsceneCamera;

        private GameObject portalRoot;
        private Transform outerRingTr;
        private Transform innerRingTr;
        private Light portalLight;
        private ParticleSystem riftStarParticles;
        private GameObject landingDustRoot;

        private readonly List<Renderer> hiddenPlayerRenderers = new List<Renderer>();
        private readonly List<Object> runtimeAssets = new List<Object>();

        private Vector3 spawnPos;
        private Vector3 sphereFocusPos;
        private float ceilingY;
        private bool cleanedUp;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsPlaying = false;
            LastSkipFrame = -1;
        }

        private void Awake()
        {
            if (!playOnlyInAct1 || ShouldPlayAct1Intro())
            {
                IsPlaying = true;
            }
        }

        private void Start()
        {
            if (playOnlyInAct1 && !ShouldPlayAct1Intro())
            {
                IsPlaying = false;
                return;
            }

            StartCoroutine(PlayIntroRoutine());
        }

        private bool ShouldPlayAct1Intro()
        {
            if (GameProgressState.HasExplicitAltarVisitStage)
                return GameProgressState.NextAltarVisitStage == AltarVisitStage.Act1_TailOnly;
            return !GameProgressState.Level2Cleared;
        }

        private IEnumerator PlayIntroRoutine()
        {
            // Wait 1 frame so PlayerController.Start() and ArmillarySphereController.Start() finish first
            yield return null;

            playerController = FindAnyObjectByType<PlayerController>();
            mainCamera = Camera.main;
            if (playerController == null || mainCamera == null)
            {
                IsPlaying = false;
                yield break;
            }

            IsPlaying = true;
            cleanedUp = false;

            playerCC = playerController.GetComponent<CharacterController>();
            rabbitVisual = playerController.GetComponent<PlayerRabbitVisualController>();
            spawnPos = playerController.transform.position;

            ResolveArmillaryTarget();
            ceilingY = ResolveCeilingHeight();

            // Lock player input & temporarily hide protagonist until drop begins
            playerController.InputLocked = true;
            playerController.SetCursorLocked(true);
            if (playerCC != null) playerCC.enabled = false;
            SetPlayerRenderersVisible(false);

            CreateCutsceneCamera();
            mainCamera.enabled = false;

            // Create dark starry ceiling rift with delicate antique-gold celestial rings
            CreateSanctuaryCeilingRift();

            Vector3 gazeStartPos = new Vector3(spawnPos.x + 3.4f, Mathf.Min(2.35f, ceilingY - 1.2f), spawnPos.z + 4.0f);
            Vector3 gazeEndPos = new Vector3(spawnPos.x + 2.5f, Mathf.Min(2.15f, ceilingY - 1.2f), spawnPos.z + 3.1f);
            Vector3 gazeTarget = new Vector3(spawnPos.x, 2.15f, spawnPos.z);

            Vector3 portalPos = new Vector3(spawnPos.x, ceilingY - 0.10f, spawnPos.z);
            Vector3 portalCamPos = new Vector3(spawnPos.x + 2.25f, 1.85f, spawnPos.z + 2.85f);
            Vector3 landCamPos = new Vector3(spawnPos.x + 2.40f, 1.60f, spawnPos.z + 2.55f);
            Vector3 endCamPos = new Vector3(spawnPos.x, spawnPos.y + 1.55f, spawnPos.z - 2.35f);

            bool skipped = false;

            // ------------------------------------------------------------------
            // Beat 1: Quiet gaze across the dim sanctuary room
            // ------------------------------------------------------------------
            float elapsed = 0f;
            while (elapsed < roomGazeDuration && !skipped)
            {
                if (CheckSkip()) { skipped = true; break; }
                elapsed += Time.deltaTime;
                float t = Smooth01(elapsed / Mathf.Max(0.01f, roomGazeDuration));
                SetCameraPose(Vector3.Lerp(gazeStartPos, gazeEndPos, t), gazeTarget);
                yield return null;
            }

            // ------------------------------------------------------------------
            // Beat 2: Camera tilts up as the black starry celestial rift blooms open
            // ------------------------------------------------------------------
            if (!skipped && riftStarParticles != null)
                riftStarParticles.Play();

            elapsed = 0f;
            while (elapsed < portalOpenDuration && !skipped)
            {
                if (CheckSkip()) { skipped = true; break; }
                elapsed += Time.deltaTime;
                float rawT = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, portalOpenDuration));
                float easeOut = 1f - Mathf.Pow(1f - rawT, 3f);

                SetCameraPose(
                    Vector3.Lerp(gazeEndPos, portalCamPos, Smooth01(rawT)),
                    Vector3.Lerp(gazeTarget, portalPos, Smooth01(rawT)));

                SetPortalOpenState(easeOut);
                SpinPortal(Time.deltaTime);
                yield return null;
            }
            if (!skipped) SetPortalOpenState(1f);

            // ------------------------------------------------------------------
            // Beat 3: Protagonist descends from the dark starry rift with real falling animation
            // ------------------------------------------------------------------
            Vector3 dropStart = new Vector3(spawnPos.x, ceilingY - 0.35f, spawnPos.z);
            playerController.transform.position = dropStart;
            playerController.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            SetPlayerRenderersVisible(true);

            float prevY = dropStart.y;
            elapsed = 0f;
            while (elapsed < fallDuration && !skipped)
            {
                if (CheckSkip()) { skipped = true; break; }
                float dt = Mathf.Max(0.0001f, Time.deltaTime);
                elapsed += dt;
                float rawT = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, fallDuration));
                // Natural gravitational acceleration curve
                float fallT = rawT * rawT;
                Vector3 p = Vector3.Lerp(dropStart, spawnPos, fallT);
                float estVelY = (p.y - prevY) / dt;
                prevY = p.y;

                playerController.transform.position = p;
                if (rabbitVisual != null)
                {
                    rabbitVisual.NotifyLocomotion(0f, Vector2.zero, false, isGrounded: false, justJumped: false, verticalVelocity: Mathf.Min(estVelY, -2.5f));
                }

                Vector3 lookAtPos = Vector3.Lerp(portalPos, p + Vector3.up * 0.45f, Smooth01(rawT * 1.15f));
                SetCameraPose(Vector3.Lerp(portalCamPos, landCamPos, Smooth01(rawT)), lookAtPos);
                SpinPortal(dt);
                yield return null;
            }

            playerController.transform.position = spawnPos;
            if (rabbitVisual != null)
            {
                rabbitVisual.NotifyLocomotion(0f, Vector2.zero, false, isGrounded: true, justJumped: false, verticalVelocity: 0f);
            }
            if (!skipped)
            {
                SpawnFineLandingStarDust(spawnPos + Vector3.up * 0.04f);
                if (riftStarParticles != null)
                    riftStarParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }

            // Brief grounded settle while the ceiling rift contracts gracefully
            elapsed = 0f;
            while (elapsed < landSettleDuration && !skipped)
            {
                if (CheckSkip()) { skipped = true; break; }
                elapsed += Time.deltaTime;
                float rawT = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, landSettleDuration));
                float damp = Mathf.Sin(rawT * Mathf.PI) * (1f - rawT) * 0.05f;
                playerController.transform.position = spawnPos;
                SetCameraPose(landCamPos - new Vector3(0f, damp, 0f), spawnPos + Vector3.up * 0.55f);
                SetPortalOpenState(1f - Smooth01(rawT));
                SpinPortal(Time.deltaTime);
                yield return null;
            }

            DestroyPortal();

            // ------------------------------------------------------------------
            // Beat 4: Camera glides smoothly behind the rabbit to reveal the Armillary Sphere
            // ------------------------------------------------------------------
            Vector3 playerLookPos = spawnPos + Vector3.up * 0.6f;
            elapsed = 0f;
            while (elapsed < panToSphereDuration && !skipped)
            {
                if (CheckSkip()) { skipped = true; break; }
                elapsed += Time.deltaTime;
                float t = Smooth01(elapsed / Mathf.Max(0.01f, panToSphereDuration));
                SetCameraPose(
                    Vector3.Lerp(landCamPos, endCamPos, t),
                    Vector3.Lerp(playerLookPos, sphereFocusPos, t));
                yield return null;
            }

            elapsed = 0f;
            while (elapsed < sphereHoldDuration && !skipped)
            {
                if (CheckSkip()) { skipped = true; break; }
                elapsed += Time.deltaTime;
                SetCameraPose(endCamPos, sphereFocusPos);
                yield return null;
            }

            CleanupAndHandOff();
        }

        private void ResolveArmillaryTarget()
        {
            if (armillaryTarget == null)
            {
                var found = GameObject.Find("ArmillarySphere_Model");
                if (found == null) found = GameObject.Find("Armillary_Sphere_Station");
                if (found != null) armillaryTarget = found.transform;
            }

            if (armillaryTarget != null)
            {
                var rs = armillaryTarget.GetComponentsInChildren<Renderer>(true);
                if (rs.Length > 0)
                {
                    Bounds b = rs[0].bounds;
                    for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                    sphereFocusPos = b.center;
                }
                else
                {
                    sphereFocusPos = armillaryTarget.position + Vector3.up * 1.6f;
                }
            }
            else
            {
                sphereFocusPos = new Vector3(0f, 2.2f, 6.2f);
            }
        }

        private float ResolveCeilingHeight()
        {
            if (ceilingPortalHeightOverride > 0f)
                return ceilingPortalHeightOverride;

            if (Physics.Raycast(spawnPos + Vector3.up * 0.5f, Vector3.up, out RaycastHit hit, 14f))
            {
                return Mathf.Clamp(hit.point.y, 4.5f, 9.5f);
            }

            var ceil = GameObject.Find("Ceiling_Tiles");
            if (ceil != null)
            {
                var rs = ceil.GetComponentsInChildren<Renderer>(true);
                if (rs.Length > 0)
                {
                    Bounds b = rs[0].bounds;
                    for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                    return Mathf.Clamp(b.min.y, 4.5f, 9.5f);
                }
            }

            return 6.0f;
        }

        private void CreateCutsceneCamera()
        {
            var camObj = new GameObject("IntroCutsceneCamera");
            cutsceneCamera = camObj.AddComponent<Camera>();
            cutsceneCamera.fieldOfView = mainCamera.fieldOfView;
            cutsceneCamera.nearClipPlane = mainCamera.nearClipPlane;
            cutsceneCamera.farClipPlane = mainCamera.farClipPlane;
            cutsceneCamera.clearFlags = mainCamera.clearFlags;
            cutsceneCamera.backgroundColor = mainCamera.backgroundColor;
            cutsceneCamera.cullingMask = mainCamera.cullingMask;
            cutsceneCamera.depth = mainCamera.depth + 5f;
        }

        private void SetCameraPose(Vector3 pos, Vector3 lookTarget)
        {
            if (cutsceneCamera == null) return;
            cutsceneCamera.transform.position = pos;
            Vector3 dir = lookTarget - pos;
            if (dir.sqrMagnitude > 0.0001f)
                cutsceneCamera.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        /// <summary>
        /// Builds a sacred obsidian-black cosmic rift with delicate counter-rotating antique-gold
        /// celestial rings and fine falling starlight particles matching AltarSanctuary's style.
        /// </summary>
        private void CreateSanctuaryCeilingRift()
        {
            portalRoot = new GameObject("Ceiling_Celestial_Rift");
            portalRoot.transform.position = new Vector3(spawnPos.x, ceilingY - 0.10f, spawnPos.z);
            // Local +Z faces straight down (-Y) into the hall
            portalRoot.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            portalRoot.transform.localScale = Vector3.zero;

            Shader transparentUnlit = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");

            float diameter = portalMaxRadius * 2f;

            // 1. Soft-feathered pitch-black starry cosmic rift disc (alpha blended, zero harsh edges!)
            Texture2D voidTex = CreateCosmicVoidRiftTexture(256);
            runtimeAssets.Add(voidTex);
            Material voidMat = CreateTransparentMaterial(transparentUnlit, voidTex, Color.white, additive: false, renderQueue: 3050);
            runtimeAssets.Add(voidMat);
            CreateRiftQuad("Rift_ObsidianVoid", portalRoot.transform, Vector3.zero, diameter * 1.12f, voidMat);

            // 2. Outer antique-gold engraved celestial ring (slowly rotates clockwise)
            Texture2D outerRingTex = CreateCelestialBrassRingTexture(256, ringRadius: 0.78f, ringWidth: 0.036f, tickCount: 24,
                primaryCol: new Color(0.92f, 0.78f, 0.44f, 0.92f),
                glowCol: new Color(1.00f, 0.92f, 0.68f, 0.45f));
            runtimeAssets.Add(outerRingTex);
            Material outerRingMat = CreateTransparentMaterial(transparentUnlit, outerRingTex, Color.white, additive: true, renderQueue: 3060);
            runtimeAssets.Add(outerRingMat);
            outerRingTr = CreateRiftQuad("Rift_OuterGoldRing", portalRoot.transform, new Vector3(0f, 0f, 0.02f), diameter * 1.16f, outerRingMat).transform;

            // 3. Inner finer pale-moonlight & gold ring (counter-rotates like the Armillary Sphere!)
            Texture2D innerRingTex = CreateCelestialBrassRingTexture(256, ringRadius: 0.56f, ringWidth: 0.022f, tickCount: 12,
                primaryCol: new Color(0.96f, 0.92f, 0.80f, 0.78f),
                glowCol: new Color(0.76f, 0.86f, 1.00f, 0.35f));
            runtimeAssets.Add(innerRingTex);
            Material innerRingMat = CreateTransparentMaterial(transparentUnlit, innerRingTex, Color.white, additive: true, renderQueue: 3065);
            runtimeAssets.Add(innerRingMat);
            innerRingTr = CreateRiftQuad("Rift_InnerMoonRing", portalRoot.transform, new Vector3(0f, 0f, 0.035f), diameter * 1.10f, innerRingMat).transform;

            // 4. Delicate falling starlight & fine antique-gold stardust particles drifting down from the rift
            Texture2D starTex = CreateStarSparkTexture(64);
            runtimeAssets.Add(starTex);
            Material starMat = CreateTransparentMaterial(transparentUnlit, starTex, Color.white, additive: true, renderQueue: 3120);
            runtimeAssets.Add(starMat);

            GameObject psObj = new GameObject("Rift_Starlight_Particles");
            psObj.transform.position = new Vector3(spawnPos.x, ceilingY - 0.16f, spawnPos.z);
            riftStarParticles = psObj.AddComponent<ParticleSystem>();
            riftStarParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = riftStarParticles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 240;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.85f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.036f);
            main.gravityModifier = 0.08f;

            Gradient starCols = new Gradient();
            starCols.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.96f, 0.86f), 0.0f),
                    new GradientColorKey(new Color(0.95f, 0.82f, 0.48f), 0.5f),
                    new GradientColorKey(new Color(0.80f, 0.90f, 1.00f), 1.0f)
                },
                new[] { new GradientAlphaKey(0.92f, 0f), new GradientAlphaKey(0.92f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(starCols);

            var em = riftStarParticles.emission;
            em.rateOverTime = 52f;

            var sh = riftStarParticles.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = portalMaxRadius * 0.82f;
            sh.rotation = new Vector3(90f, 0f, 0f);

            var vel = riftStarParticles.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
            vel.y = new ParticleSystem.MinMaxCurve(-1.45f, -0.45f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);

            var colOver = riftStarParticles.colorOverLifetime;
            colOver.enabled = true;
            Gradient fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0.0f, 0.0f),
                    new GradientAlphaKey(0.95f, 0.22f),
                    new GradientAlphaKey(0.65f, 0.70f),
                    new GradientAlphaKey(0.0f, 1.0f)
                });
            colOver.color = fade;

            var rend = psObj.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = starMat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;

            // 5. Soft sanctuary-matched warm-moonlight glow (never harsh neon cyan!)
            var lightObj = new GameObject("Rift_Moonlight");
            lightObj.transform.SetParent(portalRoot.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, 0f, 0.45f);
            portalLight = lightObj.AddComponent<Light>();
            portalLight.type = LightType.Point;
            portalLight.color = new Color(0.92f, 0.85f, 0.68f);
            portalLight.range = 8.0f;
            portalLight.intensity = 0f;
            portalLight.shadows = LightShadows.None;
        }

        private void SpawnFineLandingStarDust(Vector3 pos)
        {
            landingDustRoot = new GameObject("Intro_Landing_FineDust");
            landingDustRoot.transform.position = pos;

            Shader partShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            Texture2D tex = CreateStarSparkTexture(64);
            runtimeAssets.Add(tex);
            Material mat = CreateTransparentMaterial(partShader, tex, Color.white, additive: true, renderQueue: 3125);
            runtimeAssets.Add(mat);

            ParticleSystem ps = landingDustRoot.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1.4f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 1.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.034f);
            main.gravityModifier = -0.06f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.96f, 0.93f, 0.84f, 0.85f),
                new Color(0.92f, 0.78f, 0.44f, 0.78f));

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 28) });

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = 0.22f;
            sh.rotation = new Vector3(-90f, 0f, 0f);

            var colOver = ps.colorOverLifetime;
            colOver.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            colOver.color = g;

            var rend = landingDustRoot.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = mat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;

            ps.Play();
            Destroy(landingDustRoot, 2.2f);
        }

        private static GameObject CreateRiftQuad(string name, Transform parent, Vector3 localPos, float size, Material mat)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Collider c = q.GetComponent<Collider>();
            if (c != null) Destroy(c);
            q.transform.SetParent(parent, false);
            q.transform.localPosition = localPos;
            q.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // Face along local +Z (straight downward into room)
            q.transform.localScale = new Vector3(size, size, 1f);
            MeshRenderer mr = q.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return q;
        }

        private static Material CreateTransparentMaterial(Shader shader, Texture2D tex, Color tint, bool additive, int renderQueue)
        {
            Material m = new Material(shader);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", additive ? 2f : 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            m.renderQueue = renderQueue;
            return m;
        }

        private static Texture2D CreateCosmicVoidRiftTexture(int size)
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
                    // Pitch-black cosmic interior with soft feathered rim
                    float alpha = Mathf.Clamp01(1f - Mathf.InverseLerp(0.68f, 0.96f, r));
                    // Subtle faint starlight specks baked inside the dark depth
                    float ang = Mathf.Atan2(ny, nx);
                    float swirl = Mathf.Sin(r * 18f - ang * 3f) * 0.5f + 0.5f;
                    float edgeHalo = Mathf.Exp(-Mathf.Pow((r - 0.74f) / 0.08f, 2f)) * 0.16f * (0.65f + 0.35f * swirl);
                    Color c = new Color(
                        0.01f + edgeHalo * 0.92f,
                        0.012f + edgeHalo * 0.80f,
                        0.02f + edgeHalo * 0.52f,
                        alpha);
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateCelestialBrassRingTexture(int size, float ringRadius, float ringWidth, int tickCount, Color primaryCol, Color glowCol)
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
                    float dist = Mathf.Abs(r - ringRadius);

                    float coreBand = Mathf.Clamp01(1f - dist / ringWidth);
                    float softHalo = Mathf.Exp(-Mathf.Pow(dist / (ringWidth * 3.4f), 2f));

                    // Subtle armillary graduation ticks along the ring
                    float ang = Mathf.Atan2(ny, nx);
                    float tickWave = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * tickCount * 0.5f)), 14f);
                    float tickMask = (r >= ringRadius - ringWidth * 2.2f && r <= ringRadius + ringWidth * 2.2f) ? tickWave * 0.65f : 0f;

                    float a = Mathf.Clamp01(coreBand * primaryCol.a + softHalo * glowCol.a + tickMask * 0.7f);
                    Color col = Color.Lerp(glowCol, primaryCol, Mathf.Clamp01(coreBand + tickMask));
                    col.a = a * Mathf.Clamp01(1f - Mathf.InverseLerp(0.92f, 1.0f, r));
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateStarSparkTexture(int size)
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
                    float core = Mathf.Exp(-r * r * 14f);
                    float halo = Mathf.Exp(-r * r * 3.8f) * 0.42f;
                    float cross = (Mathf.Exp(-Mathf.Abs(nx) * 14f) * Mathf.Exp(-Mathf.Abs(ny) * 2.6f)
                                 + Mathf.Exp(-Mathf.Abs(ny) * 14f) * Mathf.Exp(-Mathf.Abs(nx) * 2.6f)) * 0.30f;
                    float a = Mathf.Clamp01(core + halo + cross) * Mathf.Clamp01(1f - r);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private void SetPortalOpenState(float open01)
        {
            if (portalRoot == null) return;
            float clamped = Mathf.Clamp01(open01);
            portalRoot.transform.localScale = Vector3.one * clamped;
            if (portalLight != null)
                portalLight.intensity = clamped * 5.2f;
        }

        private void SpinPortal(float dt)
        {
            float calmSpin = Mathf.Clamp(portalSpinSpeed, 14f, 30f);
            if (outerRingTr != null)
                outerRingTr.Rotate(0f, 0f, calmSpin * dt, Space.Self);
            if (innerRingTr != null)
                innerRingTr.Rotate(0f, 0f, -calmSpin * 0.72f * dt, Space.Self);
        }

        private void DestroyPortal()
        {
            if (portalRoot != null)
            {
                Destroy(portalRoot);
                portalRoot = null;
                outerRingTr = null;
                innerRingTr = null;
                portalLight = null;
            }
            if (riftStarParticles != null)
            {
                riftStarParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                Destroy(riftStarParticles.gameObject, 2.5f);
                riftStarParticles = null;
            }
        }

        private void SetPlayerRenderersVisible(bool visible)
        {
            if (playerController == null) return;
            if (!visible)
            {
                hiddenPlayerRenderers.Clear();
                foreach (var r in playerController.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.enabled)
                    {
                        r.enabled = false;
                        hiddenPlayerRenderers.Add(r);
                    }
                }
            }
            else
            {
                foreach (var r in hiddenPlayerRenderers)
                {
                    if (r != null) r.enabled = true;
                }
                hiddenPlayerRenderers.Clear();
            }
        }

        private bool CheckSkip()
        {
            bool pressed = false;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                if (Keyboard.current.escapeKey.wasPressedThisFrame) pressed = true;
                else if (allowSkipWithSpace && Keyboard.current.spaceKey.wasPressedThisFrame) pressed = true;
            }
#else
            if (Input.GetKeyDown(KeyCode.Escape)) pressed = true;
            else if (allowSkipWithSpace && Input.GetKeyDown(KeyCode.Space)) pressed = true;
#endif
            if (pressed)
                LastSkipFrame = Time.frameCount;
            return pressed;
        }

        private static float Smooth01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        private void CleanupAndHandOff()
        {
            if (cleanedUp) return;
            cleanedUp = true;

            DestroyPortal();
            SetPlayerRenderersVisible(true);

            if (playerController != null)
            {
                playerController.transform.position = spawnPos;
                if (rabbitVisual != null)
                    rabbitVisual.NotifyLocomotion(0f, Vector2.zero, false, isGrounded: true, justJumped: false, verticalVelocity: 0f);

                Vector3 lookDir = sphereFocusPos - (spawnPos + Vector3.up * 0.42f);
                float yaw = Mathf.Atan2(lookDir.x, lookDir.z) * Mathf.Rad2Deg;
                float flatDist = new Vector2(lookDir.x, lookDir.z).magnitude;
                float pitch = -Mathf.Atan2(lookDir.y, Mathf.Max(0.01f, flatDist)) * Mathf.Rad2Deg;
                playerController.SetLookAngles(yaw, Mathf.Clamp(pitch, -25f, 15f));

                if (playerCC != null) playerCC.enabled = true;
                playerController.InputLocked = false;
                playerController.SetCursorLocked(true);
            }

            if (mainCamera != null) mainCamera.enabled = true;
            if (cutsceneCamera != null)
            {
                Destroy(cutsceneCamera.gameObject);
                cutsceneCamera = null;
            }

            IsPlaying = false;
        }

        private void OnDestroy()
        {
            if (!cleanedUp)
                CleanupAndHandOff();
            for (int i = 0; i < runtimeAssets.Count; i++)
            {
                if (runtimeAssets[i] != null) Destroy(runtimeAssets[i]);
            }
            runtimeAssets.Clear();
        }
    }
}
