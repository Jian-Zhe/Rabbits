using UnityEngine;
using UnityEngine.Rendering;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace MiniProject.Player
{
    /// <summary>
    /// Drives the Hero Rabbit protagonist's Animator (Idle / Walk / Sprint / Jump)
    /// and supports toggling between First-Person (rabbit eye height, default for forced-perspective puzzles)
    /// and Third-Person follow camera (press V to admire the patterned rabbit & animations).
    /// </summary>
    public class PlayerRabbitVisualController : MonoBehaviour
    {
        [Header("Hero Rabbit References")]
        [SerializeField] private Transform rabbitVisualRoot;
        [SerializeField] private Animator rabbitAnimator;
        [SerializeField] private Transform cameraTransform;

        [Header("First-Person & Third-Person Camera")]
        [SerializeField] private Vector3 firstPersonCamLocalPos = new Vector3(0f, 0.38f, 0f);
        [SerializeField] private bool startInThirdPerson = false;
        [SerializeField] private Vector3 thirdPersonPivotOffset = new Vector3(0f, 0.48f, 0f);
        [SerializeField] private float thirdPersonDistance = 2.15f;
        [SerializeField] private float thirdPersonHeightBias = 0.14f;
        [SerializeField] private float cameraCollisionRadius = 0.16f;
        [SerializeField] private float cameraTransitionSpeed = 12f;

        [Header("Procedural Polish")]
        [SerializeField] private float maxAirPitchTilt = 10f;
        [SerializeField] private float maxTurnBank = 7f;

        private PlayerController playerController;
        private Renderer[] visualRenderers;
        private bool isThirdPerson;
        private float currentBlend; // 0 = First-Person, 1 = Third-Person
        private float smoothedSpeed;
        private float lastYaw;
        private float currentBank;
        private float currentPitchTilt;

        private static readonly int HashSpeed = Animator.StringToHash("Speed");
        private static readonly int HashIsGrounded = Animator.StringToHash("IsGrounded");
        private static readonly int HashIsSprinting = Animator.StringToHash("IsSprinting");
        private static readonly int HashJump = Animator.StringToHash("Jump");

        public bool IsThirdPerson => isThirdPerson;
        public Vector3 FirstPersonCamLocalPos => firstPersonCamLocalPos;

        public void ConfigureReferences(Transform visualRoot, Animator animator, Transform camTransform, Vector3 fpLocalPos)
        {
            rabbitVisualRoot = visualRoot;
            rabbitAnimator = animator;
            cameraTransform = camTransform;
            firstPersonCamLocalPos = fpLocalPos;
        }

        private void Awake()
        {
            playerController = GetComponent<PlayerController>();

            if (rabbitVisualRoot == null)
            {
                Transform found = transform.Find("HeroRabbit_Visual");
                if (found != null) rabbitVisualRoot = found;
            }

            if (rabbitAnimator == null && rabbitVisualRoot != null)
                rabbitAnimator = rabbitVisualRoot.GetComponentInChildren<Animator>(true);

            if (cameraTransform == null)
            {
                if (playerController != null && playerController.CameraTransform != null)
                    cameraTransform = playerController.CameraTransform;
                else if (Camera.main != null)
                    cameraTransform = Camera.main.transform;
            }

            if (rabbitVisualRoot != null)
                visualRenderers = rabbitVisualRoot.GetComponentsInChildren<Renderer>(true);

            isThirdPerson = startInThirdPerson;
            currentBlend = isThirdPerson ? 1f : 0f;
            lastYaw = transform.eulerAngles.y;

            ApplyBodyVisibility(isThirdPerson);

            if (cameraTransform != null && !isThirdPerson)
                cameraTransform.localPosition = firstPersonCamLocalPos;
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;
            if (playerController != null && playerController.InputLocked)
            {
                NotifyLocomotion(0f, false, true, false, 0f);
                return;
            }

            bool togglePressed = false;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
                togglePressed = Keyboard.current.vKey.wasPressedThisFrame;
#else
            togglePressed = Input.GetKeyDown(KeyCode.V);
#endif
            if (togglePressed)
            {
                SetThirdPerson(!isThirdPerson);
            }
        }

        public void SetThirdPerson(bool enableThirdPerson)
        {
            if (isThirdPerson == enableThirdPerson) return;
            isThirdPerson = enableThirdPerson;
            ApplyBodyVisibility(isThirdPerson);

            if (!isThirdPerson && cameraTransform != null)
            {
                // Snap cleanly when returning to first-person so forced-perspective alignment is immediate
                currentBlend = 0f;
                cameraTransform.localPosition = firstPersonCamLocalPos;
            }
        }

        private void ApplyBodyVisibility(bool showFullBody)
        {
            if (visualRenderers == null || visualRenderers.Length == 0) return;

            ShadowCastingMode mode = showFullBody ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
            for (int i = 0; i < visualRenderers.Length; i++)
            {
                if (visualRenderers[i] != null)
                    visualRenderers[i].shadowCastingMode = mode;
            }
        }

        public void NotifyLocomotion(float horizontalSpeed, bool isSprinting, bool isGrounded, bool justJumped, float verticalVelocity)
        {
            float dt = Time.deltaTime;
            smoothedSpeed = Mathf.Lerp(smoothedSpeed, horizontalSpeed, dt * 14f);

            if (rabbitAnimator != null && rabbitAnimator.runtimeAnimatorController != null)
            {
                rabbitAnimator.SetFloat(HashSpeed, smoothedSpeed);
                rabbitAnimator.SetBool(HashIsGrounded, isGrounded);
                rabbitAnimator.SetBool(HashIsSprinting, isSprinting && smoothedSpeed > 0.3f);

                if (justJumped)
                {
                    rabbitAnimator.ResetTrigger(HashJump);
                    rabbitAnimator.SetTrigger(HashJump);
                }
            }

            // Subtle responsive lean/tilt on the rabbit body during turns and jumps
            if (rabbitVisualRoot != null && dt > 0.0001f)
            {
                float curYaw = transform.eulerAngles.y;
                float yawDelta = Mathf.DeltaAngle(lastYaw, curYaw);
                lastYaw = curYaw;

                float targetBank = Mathf.Clamp(-yawDelta * 0.65f, -maxTurnBank, maxTurnBank) * Mathf.Clamp01(smoothedSpeed / 3f);
                float targetPitch = isGrounded ? 0f : Mathf.Clamp(-verticalVelocity * 1.4f, -maxAirPitchTilt, maxAirPitchTilt);

                currentBank = Mathf.Lerp(currentBank, targetBank, dt * 10f);
                currentPitchTilt = Mathf.Lerp(currentPitchTilt, targetPitch, dt * 10f);
                rabbitVisualRoot.localRotation = Quaternion.Euler(currentPitchTilt, 0f, currentBank);
            }
        }

        private void LateUpdate()
        {
            if (cameraTransform == null) return;

            float targetBlend = isThirdPerson ? 1f : 0f;
            if (!isThirdPerson && currentBlend <= 0.001f)
            {
                // Leave cameraTransform.localPosition untouched in settled First-Person
                // so PerspectivePortalTestLogic / PenroseVoidFinale camera shakes work cleanly!
                return;
            }

            currentBlend = Mathf.MoveTowards(currentBlend, targetBlend, Time.deltaTime * cameraTransitionSpeed);

            if (currentBlend <= 0.001f)
            {
                cameraTransform.localPosition = firstPersonCamLocalPos;
                return;
            }

            // Compute collision-safe Third-Person camera position behind & above the Hero Rabbit
            Vector3 pivotWorld = transform.TransformPoint(thirdPersonPivotOffset);
            Vector3 lookBackDir = -(cameraTransform.rotation * Vector3.forward);
            Vector3 desiredWorld = pivotWorld + lookBackDir * thirdPersonDistance + Vector3.up * thirdPersonHeightBias;

            Vector3 toCam = desiredWorld - pivotWorld;
            float dist = toCam.magnitude;
            Vector3 safeWorld = desiredWorld;

            if (dist > 0.05f)
            {
                Vector3 dir = toCam / dist;
                RaycastHit[] hits = Physics.SphereCastAll(pivotWorld, cameraCollisionRadius, dir, dist, ~0, QueryTriggerInteraction.Ignore);
                float nearestDist = dist;
                for (int i = 0; i < hits.Length; i++)
                {
                    Collider col = hits[i].collider;
                    if (col == null || col.transform.IsChildOf(transform)) continue;
                    if (hits[i].distance < nearestDist)
                        nearestDist = hits[i].distance;
                }
                safeWorld = pivotWorld + dir * Mathf.Max(0.35f, nearestDist - 0.06f);
            }

            Vector3 fpWorld = transform.TransformPoint(firstPersonCamLocalPos);
            cameraTransform.position = Vector3.Lerp(fpWorld, safeWorld, Mathf.SmoothStep(0f, 1f, currentBlend));
        }
    }
}
