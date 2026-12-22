using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using MiniProject.GameFlow;
using MiniProject.Player;
using MiniProject.UI;

namespace MiniProject.Altar
{
    /// <summary>
    /// Interactive Armillary Sphere world-control & loose King Ring controller for AltarSanctuary.unity.
    /// - 4 gaze-hovered, gaze-direction-rotated inner rings (with magnetic stickiness so crossing other rings
    ///   doesn't accidentally switch target, and NO progress bar clutter):
    ///     1. Ring_TailLength    -> Hero Rabbit tail length (smooth continuous BlendShape morph 0..1)
    ///     2. Ring_SkyBrightness -> Sanctuary lighting, fog, directional/torch brightness (0..1)
    ///     3. Ring_Decorations   -> Progressive sanctuary flora & floating sacred orbs (0..1)
    ///     4. Ring_BgmVolume     -> Live sanctuary & global BGM volume (0..1)
    /// - Detached small polar ring on the floor ONLY spawns after clearing Level 2-2 (Level2Cleared / Act2_WorldRules):
    ///     - Only shows pickup/insert prompts when the player walks right up close!
    ///     - Inserting it into the Armillary Sphere unlocks "Play as King" on Main Menu.
    /// - Press [F] anytime to save current world parameters and return to Main Menu (SampleScene).
    /// </summary>
    public class ArmillarySphereController : MonoBehaviour
    {
        public enum RingControlKind
        {
            TailLength = 0,
            SkyBrightness = 1,
            Decorations = 2,
            BgmVolume = 3
        }

        private class InteractiveRing
        {
            public RingControlKind kind;
            public Transform ringTransform;
            public Collider ringCollider;
            public Material rimGlowMaterial;
            public Vector3 fixedAxisInParent;   // Immutable fixed axle in ringTransform.parent space!
            public Quaternion baseLocalRotation;
            public Color glowColor;
            public float value01;
            public float spinAngleDeg;
            public float currentGlow;
        }

        [Header("Armillary Sphere Parts")]
        [SerializeField] private Transform ringTailLength;
        [SerializeField] private Transform ringSkyBrightness;
        [SerializeField] private Transform ringDecorations;
        [SerializeField] private Transform ringBgmVolume;
        [SerializeField] private Transform ringKingSocket;
        [SerializeField] private GameObject looseKingRingPickup;
        [SerializeField] private Light looseRingFloorLight;
        [SerializeField] private Transform kingRingTree;
        [SerializeField] private float looseRingGroundY = 0.08f;

        [Header("Archway Stage Visuals (Act 1 Open vs Act 2 Solid Wall)")]
        [SerializeField] private GameObject[] archwaySolidWallObjects;
        [SerializeField] private GameObject archwayOpenFrameGroup;

        [Header("World Effect Targets")]
        [SerializeField] private Light directionalLight;
        [SerializeField] private Light sphereSpotlight;
        [SerializeField] private Light sphereHaloLight;
        [SerializeField] private Light[] sanctuaryTorchLights;
        [SerializeField] private GameObject[] sanctuaryTorchObjects;
        [SerializeField] private Transform decorTier1Root;
        [SerializeField] private Transform decorTier2Root;
        [SerializeField] private Transform decorTier3Root;
        [SerializeField] private AudioClip sanctuaryBgmClip;
        [SerializeField] private AudioClip pickupSfxClip;
        [SerializeField] private AudioClip insertSfxClip;
        [SerializeField] private AudioClip selectRingSfxClip;
        [Range(0f, 1f)] [SerializeField] private float selectRingSfxVolume = 0.85f;

        [Header("黃銅摩擦旋轉音效 (Loop)")]
        [SerializeField] private AudioSource ringFrictionAudioSource;
        [SerializeField] private AudioClip ringFrictionClip;
        [Range(0f, 1f)] [SerializeField] private float maxFrictionVolume = 0.7f;
        [SerializeField] private float minFrictionPitch = 0.85f;
        [SerializeField] private float maxFrictionPitch = 1.25f;
        [SerializeField] private float maxSpinSpeedForFullAudio = 180f;
        [SerializeField] private float frictionAudioLerpSpeed = 10f;

        [Header("Interaction Tuning")]
        [SerializeField] private float gazeMaxDistance = 8.0f;
        [SerializeField] private float maxLockDistance = 5.8f;
        [SerializeField] private float gazeSphereRadius = 0.16f;
        [SerializeField] private float pickupDistance = 1.65f;
        [SerializeField] private float insertDistance = 2.45f;
        [SerializeField] private float valuePerDegree = 0.0042f;
        [SerializeField] private float maxFollowDegPerSec = 68f;
        [SerializeField] private float followSpringGain = 5.5f;
        [SerializeField] private float lockedCameraSensMultiplier = 0.72f;

        private class TorchUnit
        {
            public Light lightComp;
            public GameObject flameVisual;
            public ParticleSystem[] particles;
            public float baseIntensity;
            public float baseRange;
            public float igniteThreshold;
        }

        private readonly List<InteractiveRing> rings = new List<InteractiveRing>();
        private readonly List<TorchUnit> torchUnits = new List<TorchUnit>();
        private readonly List<(Transform tr, Vector3 baseScale, Vector3 baseLocalPos, float phase)> tier1Items = new List<(Transform, Vector3, Vector3, float)>();
        private readonly List<(Transform tr, Vector3 baseScale, Vector3 baseLocalPos, float phase)> tier2Items = new List<(Transform, Vector3, Vector3, float)>();
        private readonly List<(Transform tr, Vector3 baseScale, Vector3 baseLocalPos, float phase)> tier3Items = new List<(Transform, Vector3, Vector3, float)>();

        private PlayerController playerController;
        private Camera mainCam;
        private AudioSource bgmSource;
        private AudioSource sfxSource;
        private AudioClip pickupChimeClip;
        private AudioClip insertChordClip;
        private Material kingSocketMat;

        // Click-to-lock ring manipulation state (tracks exact 3D grabbed point on the ring!)
        private InteractiveRing hoveredRing;
        private Vector3 hoveredHitWorldPos;
        private InteractiveRing lockedRing;
        private Vector3 lockedGrabLocalPos;
        private Vector2 lastValidGrabScreenDir;
        private GameObject grabMarkerObj;
        private float frameSpinSpeedDegPerSec;

        private bool isAct1FromLevel1;
        private bool isLooseRingEligible;
        private bool isCarryingKingRing;
        private bool isKingRingInserted;
        private bool isArchwayEndingPlaying;
        private Canvas endingCanvas;
        private Vector3 kingRingTreeBaseScale = Vector3.one;
        private Vector3 looseRingPerchPos;
        private Quaternion looseRingPerchRot;
        private Vector3 looseRingGroundPos;
        private Rigidbody looseRingRb;
        private bool isRingOnGround;
        private bool isRingFalling;
        private bool ringHasClinked;
        private Quaternion kingSocketBaseLocalRot;
        private float kingInsertFlashTimer;

        // Minimal non-intrusive HUD (clear crisp center reticle + close-range pickup/insert prompt)
        private Font uiFont;
        private Canvas hudCanvas;
        private RectTransform reticleRingRT;
        private Image reticleRingImg;
        private Image reticleDotImg;
        private GameObject actionPromptPill;
        private Text actionPromptLabel;
        private CanvasGroup toastGroup;
        private Text toastLabel;
        private Coroutine toastRoutine;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int GlowColorId     = Shader.PropertyToID("_GlowColor");
        private static readonly int GlowIntensityId = Shader.PropertyToID("_GlowIntensity");
        private static readonly Color GoldBorder    = new Color(0.92f, 0.78f, 0.42f, 0.78f);
        private static readonly Color GoldTitle     = new Color(1.0f, 0.91f, 0.62f, 1f);

        private void Awake()
        {
            uiFont = LoadChineseFriendlyFont();
            if (GameProgressState.HasExplicitAltarVisitStage)
            {
                isAct1FromLevel1 = GameProgressState.NextAltarVisitStage == AltarVisitStage.Act1_TailOnly;
            }
            else
            {
                isAct1FromLevel1 = !GameProgressState.Level2Cleared;
            }

            // Entering from Level 1 NEVER spawns the dropped King Ring and does not allow inserting/extracting it
            isLooseRingEligible = !isAct1FromLevel1;
            isKingRingInserted = isLooseRingEligible && GameProgressState.KingRingInserted;
            isCarryingKingRing = false;

            SetupAudio();
            SetupInteractiveRings();
            SetupKingRingVisuals();
            SetupArchwayVisualForStage();
            CacheSanctuaryTorches();
            CacheDecorationTiers();
            BuildMinimalHud();
        }

        private void Start()
        {
            playerController = FindAnyObjectByType<PlayerController>();
            mainCam = Camera.main;
            if (playerController != null)
            {
                playerController.AllowEscapeCursorToggle = false;
                playerController.InputLocked = false;
                playerController.SetCursorLocked(true);

                PlayerRabbitVisualController vis = playerController.GetComponent<PlayerRabbitVisualController>();
                if (vis != null) vis.SetThirdPerson(true);
            }

            ApplyTailLength(GetRingValue(RingControlKind.TailLength), savePref: false);
            ApplySkyBrightness(GetRingValue(RingControlKind.SkyBrightness), savePref: false);
            ApplyDecorations(GetRingValue(RingControlKind.Decorations), savePref: false);
            ApplyBgmVolume(GetRingValue(RingControlKind.BgmVolume), savePref: false);
        }

        private void OnDestroy()
        {
            if (playerController != null)
                playerController.ExternalMouseSensitivityMultiplier = 1f;
            if (grabMarkerObj != null) Destroy(grabMarkerObj);
            HeroRabbitTailMorphController.ClearLiveOverride();
            if (hudCanvas != null) Destroy(hudCanvas.gameObject);
            if (endingCanvas != null) Destroy(endingCanvas.gameObject);
        }

        private void SetupAudio()
        {
            bgmSource = gameObject.AddComponent<AudioSource>();
            bgmSource.loop = true;
            bgmSource.priority = 0; // Prevent FMOD voice virtualization even when volume is turned down to 0!
            bgmSource.spatialBlend = 0f;
            bgmSource.playOnAwake = false;
            bgmSource.mute = false;
            bgmSource.bypassEffects = true;
            bgmSource.bypassListenerEffects = true;
            bgmSource.bypassReverbZones = true;
            bgmSource.ignoreListenerPause = true;
            if (sanctuaryBgmClip != null)
            {
                bgmSource.clip = sanctuaryBgmClip;
                bgmSource.volume = Mathf.Clamp01(GameProgressState.WorldBgmVolume01);
                bgmSource.Play();
            }

            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.loop = false;
            sfxSource.spatialBlend = 0f;
            sfxSource.playOnAwake = false;

            pickupChimeClip = pickupSfxClip != null ? pickupSfxClip : BuildChimeClip(new[] { 587.33f, 880.0f }, 0.65f);
            insertChordClip = insertSfxClip != null ? insertSfxClip : BuildChimeClip(new[] { 440.0f, 554.37f, 659.25f, 880.0f }, 1.25f);

            // 黃銅圓環無縫循環摩擦音效：Loop + PlayOnAwake，初始音量設為 0 並隨旋轉速度平滑連動
            if (ringFrictionAudioSource == null)
            {
                Transform existing = transform.Find("Ring_Friction_AudioSource");
                GameObject host = existing != null ? existing.gameObject : new GameObject("Ring_Friction_AudioSource");
                if (existing == null)
                {
                    host.transform.SetParent(transform, false);
                    host.transform.localPosition = new Vector3(0f, 0.95f, 0f);
                }
                ringFrictionAudioSource = host.GetComponent<AudioSource>();
                if (ringFrictionAudioSource == null)
                    ringFrictionAudioSource = host.AddComponent<AudioSource>();
            }

            if (ringFrictionClip != null && ringFrictionAudioSource.clip != ringFrictionClip)
            {
                ringFrictionAudioSource.clip = ringFrictionClip;
            }
            ringFrictionAudioSource.loop = true;
            ringFrictionAudioSource.playOnAwake = true;
            ringFrictionAudioSource.volume = 0f;
            ringFrictionAudioSource.pitch = minFrictionPitch;
            if (ringFrictionAudioSource.clip != null && !ringFrictionAudioSource.isPlaying)
            {
                ringFrictionAudioSource.Play();
            }
        }

        private void SetupInteractiveRings()
        {
            rings.Clear();

            // ALL 4 rings rotate cleanly IN-PLANE around their exact geometric plane normal in ArmillarySphere_Model space:
            // - Ring_TailLength:    Grand Outer Meridian Ring (Island 10) -> Rabbit Tail Length
            // - Ring_SkyBrightness: Broad Engraved Zodiac Band (Island 13) -> Sanctuary Torch Count & Brightness
            // - Ring_Decorations:   Inner Vertical Colure Ring (Island 12) -> Sanctuary Plants & Orbs
            // - Ring_BgmVolume:     Celestial Equator Ring (Island 09)     -> Background Music Volume
            RegisterRing(RingControlKind.TailLength, ringTailLength,
                ComputeMeshPlaneNormalInParent(ringTailLength, Vector3.right), new Color(0.55f, 0.92f, 1.0f), GameProgressState.TailLength01);
            RegisterRing(RingControlKind.SkyBrightness, ringSkyBrightness,
                ComputeMeshPlaneNormalInParent(ringSkyBrightness, new Vector3(-0.17936f, 0.45731f, -0.87103f).normalized), new Color(1.0f, 0.95f, 0.72f), GameProgressState.WorldSkyBrightness01);
            RegisterRing(RingControlKind.Decorations, ringDecorations,
                ComputeMeshPlaneNormalInParent(ringDecorations, Vector3.right), new Color(0.52f, 1.0f, 0.68f), GameProgressState.WorldDecorLevel01);
            RegisterRing(RingControlKind.BgmVolume, ringBgmVolume,
                ComputeMeshPlaneNormalInParent(ringBgmVolume, new Vector3(0f, 0.70711f, -0.70711f).normalized), new Color(0.88f, 0.68f, 1.0f), GameProgressState.WorldBgmVolume01);
        }

        private void RegisterRing(RingControlKind kind, Transform tr, Vector3 fixedParentAxis, Color glowCol, float initialVal)
        {
            if (tr == null) return;

            // Keep the bronze ring's own URP Lit material untouched (rich dark antique bronze, ZERO full-surface white washout!)
            // Instead, attach a dedicated outer-silhouette Fresnel Rim Glow shell so ONLY the outer perimeter softly glows!
            Material rimMat = null;
            MeshFilter mf = tr.GetComponentInChildren<MeshFilter>(true);
            if (mf != null && mf.sharedMesh != null)
            {
                Shader rimShader = Shader.Find("Custom/URP_ArmillaryRimGlow");
                if (rimShader != null)
                {
                    Transform existingShell = mf.transform.Find("Ring_RimGlow_Shell");
                    GameObject shellObj = existingShell != null ? existingShell.gameObject : new GameObject("Ring_RimGlow_Shell");
                    if (existingShell == null)
                    {
                        shellObj.transform.SetParent(mf.transform, false);
                        shellObj.transform.localPosition = Vector3.zero;
                        shellObj.transform.localRotation = Quaternion.identity;
                        shellObj.transform.localScale = Vector3.one;
                    }
                    MeshFilter smf = shellObj.GetComponent<MeshFilter>();
                    if (smf == null) smf = shellObj.AddComponent<MeshFilter>();
                    smf.sharedMesh = mf.sharedMesh;
                    MeshRenderer smr = shellObj.GetComponent<MeshRenderer>();
                    if (smr == null) smr = shellObj.AddComponent<MeshRenderer>();
                    smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    smr.receiveShadows = false;

                    rimMat = new Material(rimShader);
                    rimMat.SetColor(GlowColorId, glowCol);
                    rimMat.SetFloat(GlowIntensityId, 0f);
                    rimMat.SetFloat("_RimPower", 3.4f);
                    rimMat.SetFloat("_ShellInflate", 0.0045f);
                    smr.sharedMaterial = rimMat;
                }
            }

            Collider col = tr.GetComponentInChildren<Collider>(true);
            if (col == null && mf != null && mf.sharedMesh != null)
            {
                MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                col = mc;
            }

            Vector3 axis = fixedParentAxis.sqrMagnitude > 0.001f ? fixedParentAxis.normalized : Vector3.up;
            if (Mathf.Abs(axis.y) > 0.25f)
            {
                if (axis.y < 0f) axis = -axis;
            }
            else if (axis.x < 0f)
            {
                axis = -axis;
            }

            float clamped = Mathf.Clamp01(initialVal);
            Quaternion baseRot = tr.localRotation;

            rings.Add(new InteractiveRing
            {
                kind = kind,
                ringTransform = tr,
                ringCollider = col,
                rimGlowMaterial = rimMat,
                fixedAxisInParent = axis,
                baseLocalRotation = baseRot,
                glowColor = glowCol,
                value01 = clamped,
                spinAngleDeg = 0f,
                currentGlow = 0f
            });
        }

        /// <summary>
        /// Computes the EXACT geometric plane normal of a ring mesh in its parent's coordinate space
        /// via analytical 3x3 covariance Jacobi eigendecomposition (minimum-variance eigenvector, < 0.0001 deg error).
        /// Guarantees every ring rotates strictly IN-PLANE around its own circumference without ever shifting or tilting!
        /// </summary>
        private static Vector3 ComputeMeshPlaneNormalInParent(Transform ringTr, Vector3 fallbackAxis)
        {
            if (ringTr == null || ringTr.parent == null) return fallbackAxis.normalized;
            MeshFilter mf = ringTr.GetComponentInChildren<MeshFilter>(true);
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable || mf.sharedMesh.vertexCount < 6)
                return fallbackAxis.normalized;

            Vector3[] verts = mf.sharedMesh.vertices;
            Transform parent = ringTr.parent;
            Vector3[] pts = new Vector3[verts.Length];
            Vector3 mean = Vector3.zero;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 w = mf.transform.TransformPoint(verts[i]);
                pts[i] = parent.InverseTransformPoint(w);
                mean += pts[i];
            }
            mean /= verts.Length;

            double[,] cov = new double[3, 3];
            for (int i = 0; i < pts.Length; i++)
            {
                Vector3 d = pts[i] - mean;
                cov[0, 0] += d.x * d.x;
                cov[0, 1] += d.x * d.y;
                cov[0, 2] += d.x * d.z;
                cov[1, 1] += d.y * d.y;
                cov[1, 2] += d.y * d.z;
                cov[2, 2] += d.z * d.z;
            }
            cov[1, 0] = cov[0, 1];
            cov[2, 0] = cov[0, 2];
            cov[2, 1] = cov[1, 2];
            double invN = 1.0 / pts.Length;
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++)
                    cov[r, c] *= invN;

            double[,] eigVecs = { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, 1 } };
            for (int iter = 0; iter < 50; iter++)
            {
                int p = 0, q = 1;
                double maxOff = System.Math.Abs(cov[0, 1]);
                if (System.Math.Abs(cov[0, 2]) > maxOff) { p = 0; q = 2; maxOff = System.Math.Abs(cov[0, 2]); }
                if (System.Math.Abs(cov[1, 2]) > maxOff) { p = 1; q = 2; maxOff = System.Math.Abs(cov[1, 2]); }
                if (maxOff < 1e-12) break;

                double tau = (cov[q, q] - cov[p, p]) / (2.0 * cov[p, q]);
                double t = (tau >= 0.0 ? 1.0 : -1.0) / (System.Math.Abs(tau) + System.Math.Sqrt(1.0 + tau * tau));
                double cs = 1.0 / System.Math.Sqrt(1.0 + t * t);
                double sn = t * cs;

                double app = cov[p, p], aqq = cov[q, q], apq = cov[p, q];
                cov[p, p] = app - t * apq;
                cov[q, q] = aqq + t * apq;
                cov[p, q] = cov[q, p] = 0.0;

                for (int k = 0; k < 3; k++)
                {
                    if (k != p && k != q)
                    {
                        double akp = cov[k, p], akq = cov[k, q];
                        cov[k, p] = cov[p, k] = cs * akp - sn * akq;
                        cov[k, q] = cov[q, k] = sn * akp + cs * akq;
                    }
                    double vkp = eigVecs[k, p], vkq = eigVecs[k, q];
                    eigVecs[k, p] = cs * vkp - sn * vkq;
                    eigVecs[k, q] = sn * vkp + cs * vkq;
                }
            }

            int minIdx = 0;
            if (cov[1, 1] < cov[minIdx, minIdx]) minIdx = 1;
            if (cov[2, 2] < cov[minIdx, minIdx]) minIdx = 2;

            Vector3 exactNormal = new Vector3(
                (float)eigVecs[0, minIdx],
                (float)eigVecs[1, minIdx],
                (float)eigVecs[2, minIdx]);

            return exactNormal.sqrMagnitude > 1e-6f ? exactNormal.normalized : fallbackAxis.normalized;
        }

        private void SetupKingRingVisuals()
        {
            if (ringKingSocket != null)
            {
                kingSocketBaseLocalRot = ringKingSocket.localRotation;
                Renderer r = ringKingSocket.GetComponentInChildren<Renderer>(true);
                if (r != null && r.sharedMaterial != null)
                {
                    kingSocketMat = new Material(r.sharedMaterial);
                    kingSocketMat.EnableKeyword("_EMISSION");
                    kingSocketMat.SetColor(EmissionColorId, new Color(1.1f, 0.85f, 0.30f));
                    r.sharedMaterial = kingSocketMat;
                }
                ringKingSocket.gameObject.SetActive(isKingRingInserted);
            }

            // Loose small ring ONLY appears after clearing Level 2-2!
            // It sits completely still, wedged directly on the rear sanctuary tree's branch collider,
            // and drops cleanly via Rigidbody physics once the player removes the tree via Ring_Decorations!
            bool showLoose = isLooseRingEligible && !isKingRingInserted;

            if (kingRingTree != null)
            {
                kingRingTreeBaseScale = kingRingTree.localScale;
            }

            if (looseKingRingPickup != null)
            {
                looseRingPerchPos = looseKingRingPickup.transform.position;
                looseRingPerchRot = looseKingRingPickup.transform.rotation;
                looseRingGroundPos = new Vector3(looseRingPerchPos.x, looseRingGroundY, looseRingPerchPos.z);

                looseRingRb = looseKingRingPickup.GetComponent<Rigidbody>();
                if (looseRingRb == null)
                    looseRingRb = looseKingRingPickup.AddComponent<Rigidbody>();
                looseRingRb.mass = 2.5f;
                looseRingRb.linearDamping = 0.45f;
                looseRingRb.angularDamping = 1.4f;
                looseRingRb.useGravity = true;
                looseRingRb.collisionDetectionMode = CollisionDetectionMode.Continuous;

                if (looseKingRingPickup.GetComponentInChildren<Collider>(true) == null)
                {
                    BoxCollider bc = looseKingRingPickup.AddComponent<BoxCollider>();
                    bc.size = new Vector3(0.42f, 0.08f, 0.42f);
                    bc.center = Vector3.zero;
                }

                // If player enters when trees are already removed (decor <= 0.06), place ring straight on floor
                float startDecor = GameProgressState.WorldDecorLevel01;
                if (kingRingTree == null || startDecor <= 0.06f)
                {
                    isRingOnGround = true;
                    isRingFalling = false;
                    looseRingRb.isKinematic = true;
                    looseKingRingPickup.transform.position = looseRingGroundPos;
                    looseKingRingPickup.transform.rotation = Quaternion.identity;
                }
                else
                {
                    isRingOnGround = false;
                    isRingFalling = false;
                    looseRingRb.isKinematic = true; // Lodged firmly on the tree branch until tree is removed!
                    looseKingRingPickup.transform.position = looseRingPerchPos;
                    looseKingRingPickup.transform.rotation = looseRingPerchRot;
                }

                looseKingRingPickup.SetActive(showLoose);
                if (showLoose)
                {
                    Renderer pr = looseKingRingPickup.GetComponentInChildren<Renderer>(true);
                    if (pr != null && pr.sharedMaterial != null)
                    {
                        Material pm = new Material(pr.sharedMaterial);
                        pm.EnableKeyword("_EMISSION");
                        pm.SetColor(EmissionColorId, new Color(0.85f, 0.65f, 0.22f));
                        pr.sharedMaterial = pm;
                    }
                }
            }
            if (looseRingFloorLight != null)
            {
                looseRingFloorLight.gameObject.SetActive(showLoose);
            }
        }

        private void SetupArchwayVisualForStage()
        {
            // Auto-resolve by scene hierarchy name if Inspector slots were not explicitly assigned
            if (archwaySolidWallObjects == null || archwaySolidWallObjects.Length == 0)
            {
                var found = new List<GameObject>();
                GameObject w1 = GameObject.Find("Wall_S_0_1");
                GameObject w2 = GameObject.Find("Wall_S_0_2");
                if (w1 != null) found.Add(w1);
                if (w2 != null) found.Add(w2);
                archwaySolidWallObjects = found.ToArray();
            }

            if (archwayOpenFrameGroup == null)
            {
                foreach (Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (t.name == "Archway_OpenFrame_Group")
                    {
                        archwayOpenFrameGroup = t.gameObject;
                        break;
                    }
                }
            }

            // Act 1 (from Level 1): remove the wall inside Entrance_Arch so the player clearly sees the open exit!
            // Act 2 (after Level 2): keep the archway visually blocked by a solid brick wall (secret collider opening!).
            if (archwaySolidWallObjects != null)
            {
                for (int i = 0; i < archwaySolidWallObjects.Length; i++)
                {
                    if (archwaySolidWallObjects[i] != null)
                        archwaySolidWallObjects[i].SetActive(!isAct1FromLevel1);
                }
            }

            if (archwayOpenFrameGroup != null)
            {
                archwayOpenFrameGroup.SetActive(isAct1FromLevel1);
            }
        }

        private void CacheSanctuaryTorches()
        {
            torchUnits.Clear();

            if (sanctuaryTorchObjects != null && sanctuaryTorchObjects.Length > 0)
            {
                int count = sanctuaryTorchObjects.Length;
                // Pairwise progressive thresholds so symmetrical left/right lamps ignite together from dais outward!
                int totalPairs = Mathf.Max(1, (count + 1) / 2);
                for (int i = 0; i < count; i++)
                {
                    GameObject obj = sanctuaryTorchObjects[i];
                    if (obj == null) continue;
                    Light l = obj.GetComponentInChildren<Light>(true);
                    Transform flameTr = obj.transform.Find("Torch_FlameGlow");
                    ParticleSystem[] ps = obj.GetComponentsInChildren<ParticleSystem>(true);
                    int pairIdx = i / 2;
                    float threshold = totalPairs > 1 ? Mathf.Lerp(0.04f, 0.78f, pairIdx / (float)(totalPairs - 1)) : 0.05f;
                    torchUnits.Add(new TorchUnit
                    {
                        lightComp = l,
                        flameVisual = flameTr != null ? flameTr.gameObject : null,
                        particles = ps,
                        baseIntensity = l != null ? Mathf.Max(3.2f, l.intensity) : 4.0f,
                        baseRange = l != null ? Mathf.Max(9f, l.range) : 11f,
                        igniteThreshold = threshold
                    });
                }
            }
            else if (sanctuaryTorchLights != null && sanctuaryTorchLights.Length > 0)
            {
                int count = sanctuaryTorchLights.Length;
                int totalPairs = Mathf.Max(1, (count + 1) / 2);
                for (int i = 0; i < count; i++)
                {
                    Light l = sanctuaryTorchLights[i];
                    if (l == null) continue;
                    int pairIdx = i / 2;
                    float threshold = totalPairs > 1 ? Mathf.Lerp(0.04f, 0.78f, pairIdx / (float)(totalPairs - 1)) : 0.05f;
                    torchUnits.Add(new TorchUnit
                    {
                        lightComp = l,
                        particles = l.transform.parent != null ? l.transform.parent.GetComponentsInChildren<ParticleSystem>(true) : new ParticleSystem[0],
                        baseIntensity = Mathf.Max(2.8f, l.intensity),
                        baseRange = Mathf.Max(8f, l.range),
                        igniteThreshold = threshold
                    });
                }
            }
        }

        private void CacheDecorationTiers()
        {
            CacheTierChildren(decorTier1Root, tier1Items);
            CacheTierChildren(decorTier2Root, tier2Items);
            CacheTierChildren(decorTier3Root, tier3Items);
        }

        private static void CacheTierChildren(Transform root, List<(Transform, Vector3, Vector3, float)> list)
        {
            list.Clear();
            if (root == null) return;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform ch = root.GetChild(i);
                list.Add((ch, ch.localScale, ch.localPosition, i * 0.73f));
            }
        }

        private void Update()
        {
            if (isArchwayEndingPlaying)
            {
                frameSpinSpeedDegPerSec = 0f;
                UpdateBrassFrictionAudio();
                return;
            }

            if (Time.timeScale <= 0f || UnifiedLevelUiManager.IsOverlayOpen)
            {
                frameSpinSpeedDegPerSec = 0f;
                UpdateBrassFrictionAudio();
                return;
            }

            if (playerController == null) playerController = FindAnyObjectByType<PlayerController>();
            if (mainCam == null) mainCam = Camera.main;

            frameSpinSpeedDegPerSec = 0f;
            UpdateKingRingPickupAndInsert();
            CheckArchwaySecretPassage();
            if (isArchwayEndingPlaying) return;
            UpdateGazeRingInteraction();
            UpdateBrassFrictionAudio();
            EnsureSanctuaryBgmAlive();
            AnimateAmbientVisuals();

            if (WasReturnToMenuPressed())
            {
                PersistAllRingValues();
                HeroRabbitTailMorphController.ClearLiveOverride();
                SceneManager.LoadScene("SampleScene");
            }
        }

        private void UpdateBrassFrictionAudio()
        {
            if (ringFrictionAudioSource == null || ringFrictionAudioSource.clip == null) return;

            if (!ringFrictionAudioSource.isPlaying)
                ringFrictionAudioSource.Play();

            float speedNorm = Mathf.Clamp01(Mathf.Abs(frameSpinSpeedDegPerSec) / Mathf.Max(1f, maxSpinSpeedForFullAudio));
            float targetVolume = speedNorm * maxFrictionVolume;
            float targetPitch = Mathf.Lerp(minFrictionPitch, maxFrictionPitch, speedNorm);

            float lerpT = Mathf.Clamp01(Time.unscaledDeltaTime * frictionAudioLerpSpeed);
            ringFrictionAudioSource.volume = Mathf.Lerp(ringFrictionAudioSource.volume, targetVolume, lerpT);
            ringFrictionAudioSource.pitch = Mathf.Lerp(ringFrictionAudioSource.pitch, targetPitch, lerpT);
        }

        private void UpdateGazeRingInteraction()
        {
            if (mainCam == null || Cursor.lockState != CursorLockMode.Locked)
            {
                hoveredRing = null;
                ReleaseLockedRing();
                if (playerController != null) playerController.ExternalMouseSensitivityMultiplier = 1f;
                UpdateRingGlowsAndReticle(null, isLocked: false);
                return;
            }

            Vector3 sphereCenterWorld = ringTailLength != null
                ? ringTailLength.position
                : (transform.position + Vector3.up * 1.25f);
            Vector3 playerPos = playerController != null ? playerController.transform.position : mainCam.transform.position;
            float playerDistToSphere = Vector2.Distance(
                new Vector2(playerPos.x, playerPos.z),
                new Vector2(sphereCenterWorld.x, sphereCenterWorld.z));

            // Release locked ring automatically if player walks too far away
            if (lockedRing != null && playerDistToSphere > maxLockDistance)
            {
                ReleaseLockedRing();
            }

            // Cast center ray (ignoring IgnoreRaycast layer so player-blocker collider never blocks ring aiming!)
            Ray centerRay = mainCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (lockedRing == null)
            {
                hoveredRing = FindClosestRingAlongRay(centerRay, out hoveredHitWorldPos);
            }
            else
            {
                hoveredRing = lockedRing;
            }

            // Left Click toggles lock on/off:
            // - If unlocked & hovering a ring -> lock onto the exact 3D point hit on that ring!
            // - If locked -> clicking Left Click again unlocks cleanly!
            if (WasLeftClickPressed())
            {
                if (lockedRing != null)
                {
                    ReleaseLockedRing();
                }
                else if (hoveredRing != null && playerDistToSphere <= maxLockDistance)
                {
                    LockOntoRing(hoveredRing, hoveredHitWorldPos);
                }
            }

            // Camera sensitivity: 1.0x normally, softly damped while locked so the sphere stays framed while you drag the grabbed point
            if (playerController != null)
            {
                float targetSens = lockedRing != null ? lockedCameraSensMultiplier : 1f;
                playerController.ExternalMouseSensitivityMultiplier = Mathf.Lerp(
                    playerController.ExternalMouseSensitivityMultiplier,
                    targetSens,
                    Time.unscaledDeltaTime * 16f);
            }

            // True Gaze-Center Grab-Point Tracking:
            // The golden grab point P_grab smoothly and slowly follows wherever the center reticle ray points
            // around the ring's fixed circular orbit!
            if (lockedRing != null)
            {
                Transform ringTr = lockedRing.ringTransform;
                Transform parent = ringTr.parent;
                Vector3 worldAxis = parent != null
                    ? parent.TransformDirection(lockedRing.fixedAxisInParent).normalized
                    : lockedRing.fixedAxisInParent;

                Vector3 grabWorldPos = ringTr.TransformPoint(lockedGrabLocalPos);
                Vector3 ringCenter = ringTr.position;
                float axialProj = Vector3.Dot(grabWorldPos - ringCenter, worldAxis);
                Vector3 orbitCenter = ringCenter + worldAxis * axialProj;
                Vector3 grabRadial = grabWorldPos - orbitCenter;
                float orbitRadius = grabRadial.magnitude;

                float deltaDeg = 0f;

                if (orbitRadius > 0.02f)
                {
                    Vector3 targetRadial = Vector3.zero;
                    float rayAxisDot = Vector3.Dot(centerRay.direction, worldAxis);

                    if (Mathf.Abs(rayAxisDot) >= 0.42f)
                    {
                        // Ray intersects the ring's exact rotation plane cleanly -> P_grab tracks center reticle 360 deg!
                        float tPlane = Vector3.Dot(orbitCenter - centerRay.origin, worldAxis) / rayAxisDot;
                        if (tPlane > 0.15f && tPlane < 14f)
                        {
                            Vector3 planeHit = centerRay.origin + centerRay.direction * tPlane;
                            Vector3 rel = planeHit - orbitCenter;
                            if (rel.magnitude > 0.05f)
                                targetRadial = rel.normalized;
                        }
                    }
                    else
                    {
                        // Edge-on viewing angle: intersect centerRay with sphere around orbitCenter so P_grab still tracks reticle smoothly!
                        Vector3 oc = centerRay.origin - orbitCenter;
                        float b = Vector3.Dot(oc, centerRay.direction);
                        float c = Vector3.Dot(oc, oc) - orbitRadius * orbitRadius;
                        float disc = b * b - c;
                        Vector3 samplePt;
                        if (disc >= 0f)
                        {
                            float tHit = -b - Mathf.Sqrt(disc);
                            if (tHit < 0.15f) tHit = -b + Mathf.Sqrt(disc);
                            samplePt = centerRay.origin + centerRay.direction * Mathf.Max(0.2f, tHit);
                        }
                        else
                        {
                            float tClosest = Mathf.Max(0.2f, -b);
                            samplePt = centerRay.origin + centerRay.direction * tClosest;
                        }
                        Vector3 rel = Vector3.ProjectOnPlane(samplePt - orbitCenter, worldAxis);
                        if (rel.magnitude > 0.05f)
                            targetRadial = rel.normalized;
                    }

                    if (targetRadial.sqrMagnitude > 0.01f)
                    {
                        float angleError = Vector3.SignedAngle(grabRadial.normalized, targetRadial, worldAxis);
                        if (Mathf.Abs(angleError) > 0.35f)
                        {
                            float maxStep = maxFollowDegPerSec * Time.deltaTime;
                            deltaDeg = Mathf.Clamp(angleError * followSpringGain * Time.deltaTime, -maxStep, maxStep);
                        }
                    }
                }

                // Also allow gentle scroll wheel fine control
                float wheel = ReadMouseScroll();
                if (Mathf.Abs(wheel) > 0.01f)
                    deltaDeg += wheel * 12f;

                if (Mathf.Abs(deltaDeg) > 0.005f)
                {
                    frameSpinSpeedDegPerSec = Mathf.Abs(deltaDeg) / Mathf.Max(0.0001f, Time.deltaTime);

                    lockedRing.spinAngleDeg += deltaDeg;
                    ringTr.localRotation =
                        Quaternion.AngleAxis(lockedRing.spinAngleDeg, lockedRing.fixedAxisInParent) * lockedRing.baseLocalRotation;

                    // Opposite rotation directions increase vs decrease; once clamped at 0 or 1, ring keeps spinning freely
                    // and immediately responds the instant rotation reverses!
                    float newVal = Mathf.Clamp01(lockedRing.value01 - deltaDeg * valuePerDegree);
                    if (!Mathf.Approximately(newVal, lockedRing.value01))
                    {
                        lockedRing.value01 = newVal;
                        ApplyRingEffect(lockedRing.kind, lockedRing.value01, savePref: true);
                    }
                }

                UpdateGrabMarkerPosition();
            }

            InteractiveRing highlighted = lockedRing != null ? lockedRing : hoveredRing;
            UpdateRingGlowsAndReticle(highlighted, isLocked: lockedRing != null);
        }

        private void LockOntoRing(InteractiveRing ring, Vector3 hitWorldPos)
        {
            lockedRing = ring;
            Transform ringTr = ring.ringTransform;
            lockedGrabLocalPos = ringTr.InverseTransformPoint(hitWorldPos);

            // Seed initial screen drag direction cleanly from grabbed point
            Transform parent = ringTr.parent;
            Vector3 worldAxis = parent != null
                ? parent.TransformDirection(ring.fixedAxisInParent).normalized
                : ring.fixedAxisInParent;
            Vector3 grabRadial = Vector3.ProjectOnPlane(hitWorldPos - ringTr.position, worldAxis);
            if (grabRadial.sqrMagnitude > 0.0004f)
            {
                Vector3 posMove = Vector3.Cross(worldAxis, grabRadial.normalized).normalized;
                Vector2 sDir = new Vector2(
                    Vector3.Dot(posMove, mainCam.transform.right),
                    Vector3.Dot(posMove, mainCam.transform.up));
                lastValidGrabScreenDir = sDir.sqrMagnitude > 0.01f ? sDir.normalized : new Vector2(-1f, 0f);
            }
            else
            {
                lastValidGrabScreenDir = new Vector2(-1f, 0f);
            }

            EnsureGrabMarker();
            if (grabMarkerObj != null) grabMarkerObj.SetActive(true);
            UpdateGrabMarkerPosition();
            PlayClip(selectRingSfxClip, selectRingSfxVolume);
        }

        private void ReleaseLockedRing()
        {
            lockedRing = null;
            if (grabMarkerObj != null) grabMarkerObj.SetActive(false);
        }

        private void EnsureGrabMarker()
        {
            if (grabMarkerObj != null) return;
            grabMarkerObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            grabMarkerObj.name = "Armillary_GrabPoint_Marker";
            grabMarkerObj.layer = 2; // Ignore Raycast
            grabMarkerObj.transform.localScale = Vector3.one * 0.042f;
            Collider c = grabMarkerObj.GetComponent<Collider>();
            if (c != null) Destroy(c);

            Renderer r = grabMarkerObj.GetComponent<Renderer>();
            Shader s = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (r != null && s != null)
            {
                Material m = new Material(s);
                Color gold = new Color(1.0f, 0.90f, 0.45f, 1f);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", gold);
                if (m.HasProperty("_Color")) m.SetColor("_Color", gold);
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            grabMarkerObj.SetActive(false);
        }

        private void UpdateGrabMarkerPosition()
        {
            if (grabMarkerObj == null || lockedRing == null) return;
            grabMarkerObj.transform.position = lockedRing.ringTransform.TransformPoint(lockedGrabLocalPos);
        }

        private static Vector2 ReadRawMouseDelta()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null)
                return Mouse.current.delta.ReadValue();
#endif
            return new Vector2(Input.GetAxisRaw("Mouse X") * 12f, Input.GetAxisRaw("Mouse Y") * 12f);
        }

        private static bool WasLeftClickPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                return true;
#endif
            return Input.GetMouseButtonDown(0);
        }

        private static float ReadMouseScroll()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null)
                return Mouse.current.scroll.ReadValue().y * 0.01f;
#endif
            return Input.mouseScrollDelta.y;
        }

        private InteractiveRing FindClosestRingAlongRay(Ray ray, out Vector3 bestHitPoint)
        {
            bestHitPoint = Vector3.zero;
            int mask = ~(1 << 2); // Ignore "Ignore Raycast" layer (used by player-blocker collider)
            RaycastHit[] hits = Physics.SphereCastAll(ray, gazeSphereRadius, gazeMaxDistance, mask, QueryTriggerInteraction.Ignore);
            InteractiveRing best = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;
                for (int r = 0; r < rings.Count; r++)
                {
                    if (rings[r].ringCollider == col)
                    {
                        Vector3 toHit = hits[i].point - ray.origin;
                        float along = Vector3.Dot(toHit, ray.direction);
                        Vector3 closestOnRay = ray.origin + ray.direction * along;
                        float radialErr = Vector3.Distance(hits[i].point, closestOnRay);
                        float score = radialErr * 4.5f + hits[i].distance * 0.12f;
                        if (score < bestScore)
                        {
                            bestScore = score;
                            best = rings[r];
                            bestHitPoint = hits[i].point;
                        }
                        break;
                    }
                }
            }

            return best;
        }

        private void UpdateRingGlowsAndReticle(InteractiveRing highlighted, bool isLocked)
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < rings.Count; i++)
            {
                InteractiveRing r = rings[i];
                bool isTarget = (r == highlighted);
                float targetGlow = isTarget ? (isLocked ? 1.50f : 0.85f) : 0f;
                r.currentGlow = Mathf.MoveTowards(r.currentGlow, targetGlow, dt * (isTarget ? 7.0f : 4.2f));

                if (r.rimGlowMaterial != null)
                {
                    float pulse = isTarget ? (0.94f + Mathf.Sin(Time.time * 4.0f) * 0.14f) : 1.0f;
                    r.rimGlowMaterial.SetFloat(GlowIntensityId, r.currentGlow * pulse);
                }
            }

            // Animate clear high-contrast center reticle
            bool showReticle = Cursor.lockState == CursorLockMode.Locked && !UnifiedLevelUiManager.IsOverlayOpen;
            if (reticleRingRT != null)
            {
                if (reticleRingRT.gameObject.activeSelf != showReticle)
                    reticleRingRT.gameObject.SetActive(showReticle);
                if (showReticle)
                {
                    float targetSize = isLocked ? 42f : (highlighted != null ? 32f : 22f);
                    Vector2 curSz = reticleRingRT.sizeDelta;
                    reticleRingRT.sizeDelta = Vector2.Lerp(curSz, new Vector2(targetSize, targetSize), dt * 14f);

                    Color targetCol = isLocked
                        ? new Color(1.0f, 0.86f, 0.30f, 1.0f)
                        : (highlighted != null ? new Color(1.0f, 0.94f, 0.72f, 0.94f) : new Color(0.95f, 0.97f, 1.0f, 0.82f));
                    if (reticleRingImg != null)
                        reticleRingImg.color = Color.Lerp(reticleRingImg.color, targetCol, dt * 14f);
                    if (reticleDotImg != null)
                        reticleDotImg.color = Color.Lerp(reticleDotImg.color, highlighted != null ? GoldTitle : Color.white, dt * 14f);
                }
            }
        }

        private void ApplyRingEffect(RingControlKind kind, float value01, bool savePref)
        {
            switch (kind)
            {
                case RingControlKind.TailLength:
                    ApplyTailLength(value01, savePref);
                    break;
                case RingControlKind.SkyBrightness:
                    ApplySkyBrightness(value01, savePref);
                    break;
                case RingControlKind.Decorations:
                    ApplyDecorations(value01, savePref);
                    break;
                case RingControlKind.BgmVolume:
                    ApplyBgmVolume(value01, savePref);
                    break;
            }
        }

        private void ApplyTailLength(float v, bool savePref)
        {
            HeroRabbitTailMorphController.SetLiveTailLength(v);
            if (savePref) GameProgressState.TailLength01 = v;
        }

        private void ApplySkyBrightness(float v, bool savePref)
        {
            if (savePref) GameProgressState.WorldSkyBrightness01 = v;

            // Control BOTH the NUMBER of lit sanctuary lamps (cascading pair-by-pair) AND their real-time brightness!
            for (int i = 0; i < torchUnits.Count; i++)
            {
                TorchUnit tu = torchUnits[i];
                // Smooth local ramp once v crosses this lamp pair's ignition threshold
                float localLit = Mathf.Clamp01((v - tu.igniteThreshold) / 0.22f);
                bool isLit = localLit > 0.01f;

                if (tu.lightComp != null)
                {
                    tu.lightComp.enabled = isLit;
                    if (isLit)
                    {
                        // Brightness scales both on ignition and overall global brightness up to max!
                        float boost = Mathf.Lerp(0.75f, 1.85f, v);
                        tu.lightComp.intensity = tu.baseIntensity * localLit * boost;
                        tu.lightComp.range = Mathf.Lerp(tu.baseRange * 0.65f, tu.baseRange * 1.35f, v);
                    }
                    else
                    {
                        tu.lightComp.intensity = 0f;
                    }
                }

                if (tu.flameVisual != null)
                {
                    if (tu.flameVisual.activeSelf != isLit)
                        tu.flameVisual.SetActive(isLit);
                    if (isLit)
                    {
                        float fScale = Mathf.Lerp(0.45f, 1.30f, localLit * Mathf.Lerp(0.6f, 1.0f, v));
                        tu.flameVisual.transform.localScale = new Vector3(0.095f * fScale, 0.155f * fScale, 0.095f * fScale);
                    }
                }

                if (tu.particles != null)
                {
                    for (int p = 0; p < tu.particles.Length; p++)
                    {
                        ParticleSystem ps = tu.particles[p];
                        if (ps == null) continue;
                        if (isLit && !ps.isPlaying) ps.Play();
                        else if (!isLit && ps.isPlaying) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    }
                }
            }

            // Dramatic lamp-driven room contrast (0% = pitch-shadowy sanctuary with all flames out -> 100% = all 14 lamps blazing!)
            RenderSettings.ambientSkyColor     = Color.Lerp(new Color(0.025f, 0.03f, 0.045f), new Color(0.36f, 0.40f, 0.46f), v);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.016f, 0.02f, 0.03f), new Color(0.26f, 0.29f, 0.34f), v);
            RenderSettings.ambientGroundColor  = Color.Lerp(new Color(0.01f, 0.012f, 0.018f), new Color(0.14f, 0.16f, 0.20f), v);
            RenderSettings.fogColor            = Color.Lerp(new Color(0.012f, 0.015f, 0.024f), new Color(0.15f, 0.18f, 0.22f), v);
            RenderSettings.fogDensity          = Mathf.Lerp(0.046f, 0.016f, v);

            if (mainCam != null)
                mainCam.backgroundColor = RenderSettings.fogColor;

            if (directionalLight != null)
                directionalLight.intensity = Mathf.Lerp(0.03f, 0.55f, v);

            if (sphereSpotlight != null)
                sphereSpotlight.intensity = Mathf.Lerp(3.5f, 34f, v);

            if (sphereHaloLight != null)
                sphereHaloLight.intensity = Mathf.Lerp(0.7f, 7.5f, v);
        }

        private void ApplyDecorations(float v, bool savePref)
        {
            if (savePref) GameProgressState.WorldDecorLevel01 = v;

            UpdateDecorTier(tier1Items, Mathf.InverseLerp(0.06f, 0.42f, v), floatVertical: false);
            UpdateDecorTier(tier2Items, Mathf.InverseLerp(0.35f, 0.75f, v), floatVertical: false);
            UpdateDecorTier(tier3Items, Mathf.InverseLerp(0.64f, 0.98f, v), floatVertical: true);

            // Rear sanctuary puzzle tree holding the loose King Ring wedged on its branch collider!
            if (kingRingTree != null)
            {
                float treeFactor = Mathf.InverseLerp(0.05f, 0.24f, v);
                float easedTree = treeFactor * treeFactor * (3f - 2f * treeFactor);
                bool treeActive = easedTree > 0.01f;
                if (kingRingTree.gameObject.activeSelf != treeActive)
                    kingRingTree.gameObject.SetActive(treeActive);

                if (treeActive)
                {
                    kingRingTree.localScale = kingRingTreeBaseScale * easedTree;
                    // While tree exists at decent size, keep ring wedged stationary on the branch (no floating!)
                    if (!isRingOnGround && !isRingFalling && looseKingRingPickup != null && looseKingRingPickup.activeSelf)
                    {
                        if (easedTree < 0.22f)
                        {
                            // Tree shrunk below the ring -> release to real Rigidbody gravity!
                            ReleaseLooseRingToPhysics();
                        }
                        else
                        {
                            // Keep ring lodged cleanly on the tree's scaled branch position
                            Vector3 treeBase = kingRingTree.position;
                            Vector3 offsetFromTree = looseRingPerchPos - treeBase;
                            looseKingRingPickup.transform.position = treeBase + offsetFromTree * easedTree;
                            looseKingRingPickup.transform.rotation = looseRingPerchRot;
                        }
                    }
                }
                else
                {
                    // Tree has been removed -> release ring to real Rigidbody gravity!
                    if (isLooseRingEligible && !isKingRingInserted && !isCarryingKingRing && !isRingOnGround && !isRingFalling && looseKingRingPickup != null && looseKingRingPickup.activeSelf)
                    {
                        ReleaseLooseRingToPhysics();
                    }
                }
            }
        }

        private void ReleaseLooseRingToPhysics()
        {
            isRingFalling = true;
            ringHasClinked = false;
            if (looseRingRb != null)
            {
                looseRingRb.isKinematic = false;
                looseRingRb.useGravity = true;
                looseRingRb.linearVelocity = Vector3.zero;
                looseRingRb.angularVelocity = new Vector3(1.2f, 0.8f, -0.9f);
                looseRingRb.WakeUp();
            }
        }

        private static void UpdateDecorTier(List<(Transform tr, Vector3 baseScale, Vector3 baseLocalPos, float phase)> items, float factor, bool floatVertical)
        {
            float eased = factor * factor * (3f - 2f * factor);
            bool active = eased > 0.01f;
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item.tr == null) continue;
                if (item.tr.gameObject.activeSelf != active)
                    item.tr.gameObject.SetActive(active);
                if (active)
                {
                    item.tr.localScale = item.baseScale * eased;
                    if (floatVertical && item.tr.name.Contains("SpiritOrb"))
                    {
                        float bob = Mathf.Sin(Time.time * 1.6f + item.phase) * 0.14f * eased;
                        item.tr.localPosition = item.baseLocalPos + Vector3.up * (bob - (1f - eased) * 0.9f);
                    }
                }
            }
        }

        private void EnsureSanctuaryBgmAlive()
        {
            if (bgmSource == null || sanctuaryBgmClip == null) return;
            float vol = GetRingValue(RingControlKind.BgmVolume);
            if (bgmSource.clip != sanctuaryBgmClip)
                bgmSource.clip = sanctuaryBgmClip;

            bgmSource.mute = false;
            bgmSource.loop = true;
            bgmSource.volume = Mathf.Clamp01(vol);

            if (vol > 0.005f && !bgmSource.isPlaying)
            {
                bgmSource.UnPause();
                bgmSource.Play();
            }
        }

        private void ApplyBgmVolume(float v, bool savePref)
        {
            float clamped = Mathf.Clamp01(v);
            if (savePref) GameProgressState.WorldBgmVolume01 = clamped;
            if (bgmSource != null)
            {
                if (bgmSource.clip == null && sanctuaryBgmClip != null)
                    bgmSource.clip = sanctuaryBgmClip;
                bgmSource.mute = false;
                bgmSource.loop = true;
                bgmSource.volume = clamped;
                if (clamped > 0.005f && !bgmSource.isPlaying && bgmSource.clip != null)
                {
                    bgmSource.UnPause();
                    bgmSource.Play();
                }
            }
        }

        private void UpdateKingRingPickupAndInsert()
        {
            if (playerController == null) return;

            string promptMsg = null;
            Vector3 pPos = playerController.transform.position;

            // Only allow pickup when Level 2-2 has been cleared, the tree has been removed so the ring fell to the floor,
            // AND player is right next to the fallen ring! (No text hints — let players explore naturally!)
            if (isLooseRingEligible && !isKingRingInserted && !isCarryingKingRing && isRingOnGround && looseKingRingPickup != null && looseKingRingPickup.activeSelf)
            {
                float d = Vector3.Distance(pPos, looseKingRingPickup.transform.position);
                if (d <= pickupDistance)
                {
                    promptMsg = "[E]  撿起圓環";
                    if (WasInteractKeyPressed())
                    {
                        isCarryingKingRing = true;
                        looseKingRingPickup.SetActive(false);
                        if (looseRingFloorLight != null) looseRingFloorLight.gameObject.SetActive(false);
                        PlayClip(pickupChimeClip, 0.85f);
                    }
                }
            }
            // Only allow insert when standing close to the Armillary Sphere on the dais!
            else if (isLooseRingEligible && !isKingRingInserted && isCarryingKingRing)
            {
                Vector3 sphereBase = transform.position;
                float flatD = Vector2.Distance(new Vector2(pPos.x, pPos.z), new Vector2(sphereBase.x, sphereBase.z));
                float dy = Mathf.Abs(pPos.y - sphereBase.y);
                if (flatD <= insertDistance && dy <= 1.2f)
                {
                    promptMsg = "[E]  插入圓環";
                    if (WasInteractKeyPressed())
                    {
                        isCarryingKingRing = false;
                        isKingRingInserted = true;
                        kingInsertFlashTimer = 1.6f;

                        if (ringKingSocket != null)
                        {
                            ringKingSocket.localRotation = kingSocketBaseLocalRot;
                            ringKingSocket.gameObject.SetActive(true);
                        }

                        GameProgressState.KingRingInserted = true;
                        PlayClip(insertChordClip, 0.90f);
                    }
                }
            }
            // Allow extracting the inserted King Ring back out anytime when standing close to the Armillary Sphere!
            else if (isKingRingInserted)
            {
                Vector3 sphereBase = transform.position;
                float flatD = Vector2.Distance(new Vector2(pPos.x, pPos.z), new Vector2(sphereBase.x, sphereBase.z));
                float dy = Mathf.Abs(pPos.y - sphereBase.y);
                if (flatD <= insertDistance && dy <= 1.2f)
                {
                    promptMsg = "[E]  抽出圓環";
                    if (WasInteractKeyPressed())
                    {
                        isKingRingInserted = false;
                        isCarryingKingRing = true;
                        isLooseRingEligible = true;
                        kingInsertFlashTimer = 0f;

                        if (ringKingSocket != null)
                            ringKingSocket.gameObject.SetActive(false);

                        GameProgressState.KingRingInserted = false;
                        PlayClip(pickupChimeClip, 0.85f);
                    }
                }
            }

            if (actionPromptPill != null)
            {
                bool show = !string.IsNullOrEmpty(promptMsg);
                if (actionPromptPill.activeSelf != show) actionPromptPill.SetActive(show);
                if (show && actionPromptLabel != null)
                    actionPromptLabel.text = promptMsg;
            }
        }

        private void CheckArchwaySecretPassage()
        {
            if (isArchwayEndingPlaying || playerController == null) return;
            Vector3 pPos = playerController.transform.position;
            // Player walked through the seemingly solid wall inside Entrance_Arch (Z = -12.0)!
            if (pPos.z < -12.05f && Mathf.Abs(pPos.x) < 1.85f)
            {
                StartCoroutine(PlayArchwayEndingRoutine());
            }
        }

        private IEnumerator PlayArchwayEndingRoutine()
        {
            isArchwayEndingPlaying = true;
            ReleaseLockedRing();
            PersistAllRingValues();

            if (playerController != null)
            {
                playerController.ExternalMouseSensitivityMultiplier = 1f;
                playerController.InputLocked = true;
            }
            if (actionPromptPill != null) actionPromptPill.SetActive(false);
            if (reticleRingRT != null) reticleRingRT.gameObject.SetActive(false);

            // Create full-screen fade-to-black & serene epilogue overlay
            GameObject cObj = new GameObject("Archway_Ending_Canvas");
            endingCanvas = cObj.AddComponent<Canvas>();
            endingCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            endingCanvas.sortingOrder = 260;

            CanvasScaler scaler = cObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            GameObject bgObj = new GameObject("FadeBlack", typeof(RectTransform));
            bgObj.transform.SetParent(cObj.transform, false);
            Image bgImg = bgObj.AddComponent<Image>();
            bgImg.color = new Color(0f, 0f, 0f, 0f);
            bgImg.raycastTarget = true;
            RectTransform bgRt = bgObj.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;

            GameObject txtObj = new GameObject("EpilogueText", typeof(RectTransform));
            txtObj.transform.SetParent(cObj.transform, false);
            Text epText = txtObj.AddComponent<Text>();
            epText.font = uiFont;
            epText.fontSize = 32;
            epText.fontStyle = FontStyle.Normal;
            epText.alignment = TextAnchor.MiddleCenter;
            epText.lineSpacing = 1.55f;
            epText.color = new Color(0.95f, 0.94f, 0.90f, 0f);
            epText.raycastTarget = false;
            RectTransform txtRt = txtObj.GetComponent<RectTransform>();
            txtRt.anchorMin = new Vector2(0.12f, 0.25f);
            txtRt.anchorMax = new Vector2(0.88f, 0.75f);
            txtRt.offsetMin = Vector2.zero;
            txtRt.offsetMax = Vector2.zero;

            // Step 1: Slowly fade screen to deep black while gently hushing sanctuary BGM
            float startBgmVol = bgmSource != null ? bgmSource.volume : 0f;
            const float fadeToBlackDur = 2.4f;
            float elapsed = 0f;
            while (elapsed < fadeToBlackDur)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / fadeToBlackDur);
                float eased = u * u * (3f - 2f * u);
                bgImg.color = new Color(0f, 0f, 0f, eased);
                if (bgmSource != null)
                    bgmSource.volume = Mathf.Lerp(startBgmVol, startBgmVol * 0.22f, eased);
                yield return null;
            }
            bgImg.color = Color.black;

            yield return new WaitForSecondsRealtime(0.55f);

            // Step 2: Present distinct reflective epilogue lines based on stage & King Ring insertion state
            string[] lines;
            if (isAct1FromLevel1)
            {
                // Act 1 (entered from Level 1 / BossArena): awakening to having altered a rule & returning to Rabbit Kingdom
                lines = new[]
                {
                    "你穿過石殿的拱門，柔和的微光在前方展開。\n方才在渾天儀前觸碰的一切，似乎悄悄改寫了這個世界的規則。",
                    "遠方隱約傳來兔子王國夜裡的低語——\n那些熟悉的身影，是否還會記得原本的模樣？",
                    "回到起點吧，\n去看看你親手改變後的世界。"
                };
            }
            else if (isKingRingInserted)
            {
                // Act 2 (after Level 2-2) WITH King Ring inserted: embracing the virtual world + choosing to rewrite the King's story
                lines = new[]
                {
                    "當你真正了解自己身處於一場遊戲之中，\n眼前看似封閉的高牆，再也無法困住你的腳步。",
                    "儘管這個世界是虛擬的，\n你在旅程中體會到的喜悅與快樂，依然真實而珍貴。",
                    "與其像老國王過去那樣為「存在的意義」苦惱，\n你選擇將遺落的圓環歸位，為自己訂下了新的目標——",
                    "回到起點，以全新的視角再次踏入這場遊戲，\n由你親手改寫國王與這個世界的結局。"
                };
            }
            else
            {
                // Act 2 (after Level 2-2) WITHOUT King Ring inserted: true freedom ending, enjoying the game & creating one's own ending
                lines = new[]
                {
                    "當你真正了解自己身處於一場遊戲之中，\n便不再被眼前所見的高牆與表象束縛。",
                    "儘管這個世界是虛擬的，\n但你在這之中獲得的喜悅與快樂，依然真實無比。",
                    "與其為「存在的意義」而苦惱，\n不如試著在遊戲裡，訂下自己希望達成的目標——",
                    "你沒有拾起成為國王的宿命，\n而是以自由之身，在這片虛擬世界裡親手創造屬於你的結局。"
                };
            }

            for (int i = 0; i < lines.Length; i++)
            {
                epText.text = lines[i];

                // Fade text in
                float t = 0f;
                while (t < 1.05f)
                {
                    t += Time.unscaledDeltaTime;
                    float a = Mathf.Clamp01(t / 1.05f);
                    epText.color = new Color(0.95f, 0.94f, 0.90f, a * a * (3f - 2f * a));
                    yield return null;
                }
                epText.color = new Color(0.95f, 0.94f, 0.90f, 1f);

                // Hold smoothly (player may also click / press Space / Enter after 1.1s to advance)
                float hold = 0f;
                const float maxHold = 4.2f;
                while (hold < maxHold)
                {
                    hold += Time.unscaledDeltaTime;
                    if (hold >= 1.1f && WasEndingAdvancePressed())
                        break;
                    yield return null;
                }

                // Fade text out
                t = 0f;
                while (t < 0.85f)
                {
                    t += Time.unscaledDeltaTime;
                    float a = 1f - Mathf.Clamp01(t / 0.85f);
                    epText.color = new Color(0.95f, 0.94f, 0.90f, a * a * (3f - 2f * a));
                    yield return null;
                }
                epText.color = new Color(0.95f, 0.94f, 0.90f, 0f);
                yield return new WaitForSecondsRealtime(0.35f);
            }

            // Step 3: Gently fade remaining BGM out and return to Main Menu (SampleScene)
            float bgmEndStart = bgmSource != null ? bgmSource.volume : 0f;
            float outT = 0f;
            while (outT < 0.7f)
            {
                outT += Time.unscaledDeltaTime;
                if (bgmSource != null)
                    bgmSource.volume = Mathf.Lerp(bgmEndStart, 0f, Mathf.Clamp01(outT / 0.7f));
                yield return null;
            }

            HeroRabbitTailMorphController.ClearLiveOverride();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SceneManager.LoadScene("SampleScene");
        }

        private static bool WasEndingAdvancePressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.eKey.wasPressedThisFrame))
                return true;
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                return true;
#endif
            return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.E) || Input.GetMouseButtonDown(0);
        }

        private void AnimateAmbientVisuals()
        {
            if (isLooseRingEligible && !isKingRingInserted && !isCarryingKingRing && looseKingRingPickup != null && looseKingRingPickup.activeSelf)
            {
                if (isRingFalling && looseRingRb != null)
                {
                    Vector3 pos = looseKingRingPickup.transform.position;
                    if (pos.y <= looseRingGroundY + 0.22f)
                    {
                        if (!ringHasClinked)
                        {
                            ringHasClinked = true;
                            PlayClip(selectRingSfxClip != null ? selectRingSfxClip : pickupChimeClip, 0.65f);
                        }
                        if (looseRingRb.linearVelocity.sqrMagnitude < 0.08f)
                        {
                            isRingFalling = false;
                            isRingOnGround = true;
                            looseRingRb.isKinematic = true;
                        }
                    }
                    // Safety clamp in case ring ever falls below floor height
                    if (pos.y < looseRingGroundY - 0.15f)
                    {
                        looseKingRingPickup.transform.position = new Vector3(pos.x, looseRingGroundY, pos.z);
                        isRingFalling = false;
                        isRingOnGround = true;
                        looseRingRb.isKinematic = true;
                    }
                }

                // Ring stays completely still on the tree branch or on the stone floor — never floats or orbits!
                if (looseRingFloorLight != null)
                    looseRingFloorLight.intensity = 3.2f + Mathf.Sin(Time.time * 3.0f) * 0.8f;
            }

            // Once inserted, the King Ring stays 100% FIXED at its exact original socket position & rotation!
            if (isKingRingInserted && ringKingSocket != null)
            {
                ringKingSocket.localRotation = kingSocketBaseLocalRot;
                if (kingInsertFlashTimer > 0f)
                    kingInsertFlashTimer -= Time.deltaTime;
                if (kingSocketMat != null)
                {
                    float glow = kingInsertFlashTimer > 0f ? 2.4f : (0.95f + Mathf.Sin(Time.time * 2.5f) * 0.20f);
                    kingSocketMat.SetColor(EmissionColorId, new Color(1.0f, 0.82f, 0.30f) * glow);
                }
            }

            float decorVal = GetRingValue(RingControlKind.Decorations);
            if (decorVal > 0.64f)
            {
                float t3 = Mathf.InverseLerp(0.64f, 0.98f, decorVal);
                float eased = t3 * t3 * (3f - 2f * t3);
                for (int i = 0; i < tier3Items.Count; i++)
                {
                    var item = tier3Items[i];
                    if (item.tr == null || !item.tr.gameObject.activeSelf || !item.tr.name.Contains("SpiritOrb")) continue;
                    float bob = Mathf.Sin(Time.time * 1.6f + item.phase) * 0.14f * eased;
                    item.tr.localPosition = item.baseLocalPos + Vector3.up * bob;
                    item.tr.Rotate(Vector3.up, 22f * Time.deltaTime, Space.Self);
                }
            }
        }

        private float GetRingValue(RingControlKind kind)
        {
            for (int i = 0; i < rings.Count; i++)
                if (rings[i].kind == kind) return rings[i].value01;
            return 0.5f;
        }

        private void PersistAllRingValues()
        {
            for (int i = 0; i < rings.Count; i++)
                ApplyRingEffect(rings[i].kind, rings[i].value01, savePref: true);
        }

        private void PlayClip(AudioClip clip, float vol)
        {
            if (sfxSource != null && clip != null)
                sfxSource.PlayOneShot(clip, vol);
        }

        private static AudioClip BuildChimeClip(float[] freqs, float dur)
        {
            const int sr = 44100;
            int samples = Mathf.RoundToInt(sr * dur);
            float[] data = new float[samples];
            float invN = 1f / Mathf.Max(1, freqs.Length);
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * (4.2f / dur)) * Mathf.Clamp01(t / 0.015f);
                float sum = 0f;
                for (int f = 0; f < freqs.Length; f++)
                    sum += Mathf.Sin(2f * Mathf.PI * freqs[f] * t);
                data[i] = sum * invN * env * 0.55f;
            }
            AudioClip c = AudioClip.Create("Armillary_Chime", samples, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private void ShowToast(string msg)
        {
            if (toastLabel == null || toastGroup == null) return;
            toastLabel.text = msg;
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toastRoutine = StartCoroutine(ToastFadeRoutine());
        }

        private IEnumerator ToastFadeRoutine()
        {
            toastGroup.alpha = 1f;
            yield return new WaitForSecondsRealtime(2.8f);
            float t = 0f;
            while (t < 0.45f)
            {
                t += Time.unscaledDeltaTime;
                toastGroup.alpha = Mathf.Lerp(1f, 0f, t / 0.45f);
                yield return null;
            }
            toastGroup.alpha = 0f;
        }

        private void BuildMinimalHud()
        {
            GameObject cObj = new GameObject("Armillary_HUD_Canvas");
            hudCanvas = cObj.AddComponent<Canvas>();
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hudCanvas.sortingOrder = 120;

            CanvasScaler scaler = cObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Clear, crisp high-contrast Center Reticle (outlined dot + clean ring that highlights gold on ring hover!)
            Sprite ringSprite = CreateReticleRingSprite(64);
            Sprite dotSprite = CreateReticleDotSprite(32);

            GameObject retObj = new GameObject("Center_Reticle_Ring", typeof(RectTransform));
            retObj.transform.SetParent(cObj.transform, false);
            reticleRingImg = retObj.AddComponent<Image>();
            reticleRingImg.sprite = ringSprite;
            reticleRingImg.color = new Color(0.95f, 0.97f, 1.0f, 0.82f);
            reticleRingImg.raycastTarget = false;
            Outline retOutline = retObj.AddComponent<Outline>();
            retOutline.effectColor = new Color(0f, 0f, 0f, 0.65f);
            retOutline.effectDistance = new Vector2(1.5f, -1.5f);
            reticleRingRT = retObj.GetComponent<RectTransform>();
            reticleRingRT.anchorMin = reticleRingRT.anchorMax = new Vector2(0.5f, 0.5f);
            reticleRingRT.sizeDelta = new Vector2(22f, 22f);

            GameObject dotObj = new GameObject("Center_Reticle_Dot", typeof(RectTransform));
            dotObj.transform.SetParent(retObj.transform, false);
            reticleDotImg = dotObj.AddComponent<Image>();
            reticleDotImg.sprite = dotSprite;
            reticleDotImg.color = Color.white;
            reticleDotImg.raycastTarget = false;
            Outline dotOutline = dotObj.AddComponent<Outline>();
            dotOutline.effectColor = new Color(0f, 0f, 0f, 0.78f);
            dotOutline.effectDistance = new Vector2(1.2f, -1.2f);
            RectTransform dotRt = dotObj.GetComponent<RectTransform>();
            dotRt.anchorMin = dotRt.anchorMax = new Vector2(0.5f, 0.5f);
            dotRt.sizeDelta = new Vector2(7f, 7f);

            // Close-range Pickup / Insert Prompt Pill ONLY
            actionPromptPill = CreatePill("KingRing_Action_Prompt", cObj.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 118f), new Vector2(220f, 48f),
                new Color(0.06f, 0.06f, 0.09f, 0.86f), GoldBorder);
            actionPromptLabel = CreateText("ActionLabel", actionPromptPill.transform, "", 20, FontStyle.Bold,
                GoldTitle, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            actionPromptPill.SetActive(false);
        }

        private static Sprite CreateReticleRingSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size * 0.5f;
            float outer = half - 2f;
            float inner = outer - 4.2f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - half) * (x + 0.5f - half) + (y + 0.5f - half) * (y + 0.5f - half));
                    float a = Mathf.Clamp01((outer - d) * 1.1f + 0.5f) * Mathf.Clamp01((d - inner) * 1.1f + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateReticleDotSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size * 0.5f;
            float radius = half - 2f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - half) * (x + 0.5f - half) + (y + 0.5f - half) * (y + 0.5f - half));
                    float a = Mathf.Clamp01((radius - d) * 1.2f + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static bool WasInteractKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) return true;
#endif
            return Input.GetKeyDown(KeyCode.E);
        }

        private static bool WasReturnToMenuPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame) return true;
#endif
            return Input.GetKeyDown(KeyCode.F);
        }

        private static GameObject CreatePill(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Color bg, Color border)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = bg;
            img.raycastTarget = false;
            Outline ol = go.AddComponent<Outline>();
            ol.effectColor = border;
            ol.effectDistance = new Vector2(2f, -2f);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return go;
        }

        private Text CreateText(string name, Transform parent, string content, int fontSize, FontStyle style, Color col,
            TextAnchor align, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Text txt = go.AddComponent<Text>();
            txt.font = uiFont;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = col;
            txt.alignment = align;
            txt.raycastTarget = false;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return txt;
        }

        private static Font LoadChineseFriendlyFont()
        {
            try
            {
                Font osFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft JhengHei", "Microsoft YaHei", "PingFang TC", "Noto Sans TC", "Arial" },
                    22);
                if (osFont != null) return osFont;
            }
            catch { }
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
    }
}
