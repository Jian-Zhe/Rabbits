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
    /// Simple entry cutscene for AltarSanctuary (played when entering from Level 1 Boss / Act 1):
    /// 1. Camera gazes across the sanctuary room.
    /// 2. A glowing portal opens on the ceiling above the spawn point.
    /// 3. The protagonist drops down through the ceiling portal and lands.
    /// 4. The ceiling portal closes while the camera slowly turns to focus on ArmillarySphere_Model.
    /// 5. Smoothly hands control back to the player facing the Armillary Sphere.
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
        [SerializeField] private float roomGazeDuration = 1.8f;
        [SerializeField] private float portalOpenDuration = 1.4f;
        [SerializeField] private float fallDuration = 1.15f;
        [SerializeField] private float landSettleDuration = 0.65f;
        [SerializeField] private float panToSphereDuration = 2.6f;
        [SerializeField] private float sphereHoldDuration = 0.8f;

        [Header("Portal Visual Settings")]
        [SerializeField] private float portalMaxRadius = 2.3f;
        [SerializeField] private float portalSpinSpeed = 95f;
        [SerializeField] private Color portalGlowColor = new Color(0.58f, 0.88f, 1.0f, 1f);

        private PlayerController playerController;
        private CharacterController playerCC;
        private Camera mainCamera;
        private Camera cutsceneCamera;
        private GameObject portalRoot;
        private Light portalLight;
        private readonly List<Renderer> hiddenPlayerRenderers = new List<Renderer>();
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
            spawnPos = playerController.transform.position;

            // Resolve Armillary Sphere target & bounds center
            ResolveArmillaryTarget();
            // Resolve ceiling height
            ceilingY = ResolveCeilingHeight();

            // Lock player input & temporarily hide protagonist until drop begins
            playerController.InputLocked = true;
            playerController.SetCursorLocked(true);
            if (playerCC != null) playerCC.enabled = false;
            SetPlayerRenderersVisible(false);

            // Create temporary cutscene camera copying Main Camera settings
            CreateCutsceneCamera();
            mainCamera.enabled = false;

            // Create horizontal ceiling portal facing downward
            CreateCeilingPortal();

            // Camera framing kept safely inside the sanctuary hall
            Vector3 gazeStartPos = new Vector3(spawnPos.x + 3.4f, Mathf.Min(2.4f, ceilingY - 1.2f), spawnPos.z + 4.0f);
            Vector3 gazeEndPos = new Vector3(spawnPos.x + 2.5f, Mathf.Min(2.25f, ceilingY - 1.2f), spawnPos.z + 3.1f);
            Vector3 gazeTarget = new Vector3(spawnPos.x, 2.2f, spawnPos.z);

            Vector3 portalPos = new Vector3(spawnPos.x, ceilingY - 0.12f, spawnPos.z);
            Vector3 portalCamPos = new Vector3(spawnPos.x + 2.2f, 1.85f, spawnPos.z + 2.8f);
            Vector3 landCamPos = new Vector3(spawnPos.x + 2.4f, 1.65f, spawnPos.z + 2.5f);
            Vector3 endCamPos = new Vector3(spawnPos.x, spawnPos.y + 1.55f, Mathf.Max(spawnPos.z - 2.2f, spawnPos.z - 2.4f));

            bool skipped = false;

            // ------------------------------------------------------------------
            // Beat 1: Camera gazes across the sanctuary room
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
            // Beat 2: Camera tilts up & ceiling portal opens
            // ------------------------------------------------------------------
            elapsed = 0f;
            while (elapsed < portalOpenDuration && !skipped)
            {
                if (CheckSkip()) { skipped = true; break; }
                elapsed += Time.deltaTime;
                float rawT = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, portalOpenDuration));
                float easeOut = 1f - Mathf.Pow(1f - rawT, 3f);

                SetCameraPose(Vector3.Lerp(gazeEndPos, portalCamPos, Smooth01(rawT)),
                    Vector3.Lerp(gazeTarget, portalPos, Smooth01(rawT)));

                SetPortalOpenState(easeOut);
                SpinPortal(Time.deltaTime);
                yield return null;
            }
            if (!skipped) SetPortalOpenState(1f);

            // ------------------------------------------------------------------
            // Beat 3: Protagonist drops down from the ceiling portal
            // ------------------------------------------------------------------
            Vector3 dropStart = new Vector3(spawnPos.x, ceilingY - 0.45f, spawnPos.z);
            playerController.transform.position = dropStart;
            playerController.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            SetPlayerRenderersVisible(true);

            elapsed = 0f;
            while (elapsed < fallDuration && !skipped)
            {
                if (CheckSkip()) { skipped = true; break; }
                elapsed += Time.deltaTime;
                float rawT = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, fallDuration));
                // Gravitational acceleration fall curve
                float fallT = rawT * rawT;
                Vector3 p = Vector3.Lerp(dropStart, spawnPos, fallT);
                playerController.transform.position = p;

                Vector3 lookAtPos = Vector3.Lerp(portalPos, p + Vector3.up * 0.45f, Smooth01(rawT * 1.15f));
                SetCameraPose(Vector3.Lerp(portalCamPos, landCamPos, Smooth01(rawT)), lookAtPos);
                SpinPortal(Time.deltaTime);
                yield return null;
            }

            playerController.transform.position = spawnPos;
            if (!skipped && playerController.ArrivalParticles != null)
            {
                playerController.ArrivalParticles.Play();
            }

            // Brief landing settle while portal starts closing
            elapsed = 0f;
            while (elapsed < landSettleDuration && !skipped)
            {
                if (CheckSkip()) { skipped = true; break; }
                elapsed += Time.deltaTime;
                float rawT = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, landSettleDuration));
                float bounce = Mathf.Sin(rawT * Mathf.PI) * 0.08f;
                playerController.transform.position = spawnPos;
                SetCameraPose(landCamPos - new Vector3(0f, bounce, 0f), spawnPos + Vector3.up * 0.55f);
                SetPortalOpenState(1f - Smooth01(rawT));
                SpinPortal(Time.deltaTime);
                yield return null;
            }

            DestroyPortal();

            // ------------------------------------------------------------------
            // Beat 4: Camera slowly turns to focus on ArmillarySphere_Model
            // ------------------------------------------------------------------
            Vector3 playerLookPos = spawnPos + Vector3.up * 0.6f;
            elapsed = 0f;
            while (elapsed < panToSphereDuration && !skipped)
            {
                if (CheckSkip()) { skipped = true; break; }
                elapsed += Time.deltaTime;
                float t = Smooth01(elapsed / Mathf.Max(0.01f, panToSphereDuration));
                SetCameraPose(Vector3.Lerp(landCamPos, endCamPos, t),
                    Vector3.Lerp(playerLookPos, sphereFocusPos, t));
                yield return null;
            }

            // Brief hold on ArmillarySphere_Model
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

        private void CreateCeilingPortal()
        {
            portalRoot = new GameObject("Ceiling_Arrival_Portal");
            portalRoot.transform.position = new Vector3(spawnPos.x, ceilingY - 0.12f, spawnPos.z);
            // Rotate so Quad's front (-Z) faces straight down (-Y) into the room
            portalRoot.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            portalRoot.transform.localScale = Vector3.zero;

            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "Portal_Disc";
            var col = disc.GetComponent<Collider>();
            if (col != null) Destroy(col);
            disc.transform.SetParent(portalRoot.transform, false);
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            disc.transform.localPosition = Vector3.zero;
            disc.transform.localScale = new Vector3(portalMaxRadius * 2f, 0.008f, portalMaxRadius * 2f);

            var mr = disc.GetComponent<MeshRenderer>();
            if (portalSurfaceMaterial != null)
            {
                mr.sharedMaterial = portalSurfaceMaterial;
            }
            else
            {
                Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
                if (unlit != null)
                {
                    var mat = new Material(unlit);
                    mat.SetColor("_BaseColor", portalGlowColor);
                    mr.material = mat;
                }
            }
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Thin glowing outer ring for crisp silhouette on ceiling
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Portal_OuterRing";
            var rcol = ring.GetComponent<Collider>();
            if (rcol != null) Destroy(rcol);
            ring.transform.SetParent(portalRoot.transform, false);
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ring.transform.localPosition = new Vector3(0f, 0f, 0.02f);
            ring.transform.localScale = new Vector3(portalMaxRadius * 2.12f, 0.02f, portalMaxRadius * 2.12f);
            var rmr = ring.GetComponent<MeshRenderer>();
            Shader ringShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (ringShader != null)
            {
                var rmat = new Material(ringShader);
                rmat.SetColor("_BaseColor", new Color(0.85f, 0.96f, 1f, 0.95f));
                rmr.material = rmat;
            }
            rmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var lightObj = new GameObject("Portal_GlowLight");
            lightObj.transform.SetParent(portalRoot.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, 0f, -0.45f);
            portalLight = lightObj.AddComponent<Light>();
            portalLight.type = LightType.Point;
            portalLight.color = portalGlowColor;
            portalLight.range = 8.5f;
            portalLight.intensity = 0f;
        }

        private void SetPortalOpenState(float open01)
        {
            if (portalRoot == null) return;
            float clamped = Mathf.Clamp01(open01);
            portalRoot.transform.localScale = Vector3.one * clamped;
            if (portalLight != null)
                portalLight.intensity = clamped * 14f;
        }

        private void SpinPortal(float dt)
        {
            if (portalRoot == null) return;
            portalRoot.transform.Rotate(0f, 0f, portalSpinSpeed * dt, Space.Self);
        }

        private void DestroyPortal()
        {
            if (portalRoot != null)
            {
                Destroy(portalRoot);
                portalRoot = null;
                portalLight = null;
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
                // Compute yaw/pitch looking toward ArmillarySphere_Model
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
        }
    }
}
