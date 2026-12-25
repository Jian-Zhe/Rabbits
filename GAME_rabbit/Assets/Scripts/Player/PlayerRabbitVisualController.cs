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
        [SerializeField] private bool rotateModelToMoveDirection = true;
        [SerializeField] private float modelTurnSpeed = 14f;
        [SerializeField] private float maxAirPitchTilt = 10f;
        [SerializeField] private float maxTurnBank = 7f;
        [SerializeField] private float maxStrafeBank = 5.5f;
        [SerializeField] private float animBlendDampTime = 0.11f;

        private PlayerController playerController;
        private Renderer[] visualRenderers;
        private bool isThirdPerson;
        private bool isBoatCameraMode;
        private float boatCamBlend;
        private float currentBlend; // 0 = First-Person, 1 = Third-Person
        private float smoothedSpeed;
        private float smoothedMoveX;
        private float smoothedMoveY;
        private float lastYaw;
        private float lastWorldY;
        private float currentModelLocalYaw;
        private float currentBank;
        private float currentPitchTilt;

        private static readonly int HashSpeed = Animator.StringToHash("Speed");
        private static readonly int HashMoveX = Animator.StringToHash("MoveX");
        private static readonly int HashMoveY = Animator.StringToHash("MoveY");
        private static readonly int HashVerticalVelocity = Animator.StringToHash("VerticalVelocity");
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

            // Ensure continuous tail-length morphing works automatically on every Hero Rabbit scene
            if (GetComponent<HeroRabbitTailMorphController>() == null)
                gameObject.AddComponent<HeroRabbitTailMorphController>();

            isThirdPerson = startInThirdPerson;
            currentBlend = isThirdPerson ? 1f : 0f;
            lastYaw = transform.eulerAngles.y;
            lastWorldY = transform.position.y;

            ApplyBodyVisibility(isThirdPerson);

            if (cameraTransform != null && !isThirdPerson)
                cameraTransform.localPosition = firstPersonCamLocalPos;
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;
            if (playerController != null && playerController.InputLocked)
            {
                // Preserve airborne Fall animation even when InputLocked (e.g. Penrose Void Finale / wall-escape freefall in 3rd person!)
                float dt = Mathf.Max(0.0001f, Time.deltaTime);
                float estVy = (transform.position.y - lastWorldY) / dt;
                lastWorldY = transform.position.y;
                float vy = Mathf.Min(playerController.VerticalVelocity.y, estVy);
                bool ccGrounded = playerController.CharacterController != null && playerController.CharacterController.enabled && playerController.CharacterController.isGrounded;
                bool isFallingLocked = !ccGrounded && vy < -1.2f;
                NotifyLocomotion(0f, Vector2.zero, false, !isFallingLocked, false, isFallingLocked ? vy : 0f);
                return;
            }
            lastWorldY = transform.position.y;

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

        public void SetBoatCameraMode(bool ridingBoat)
        {
            isBoatCameraMode = ridingBoat;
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
            float fwdNorm = horizontalSpeed > 0.05f ? Mathf.Clamp(horizontalSpeed / 6f, 0f, 1.6f) : 0f;
            NotifyLocomotion(horizontalSpeed, new Vector2(0f, fwdNorm), isSprinting, isGrounded, justJumped, verticalVelocity);
        }

        public void NotifyLocomotion(float horizontalSpeed, Vector2 localMoveDir, bool isSprinting, bool isGrounded, bool justJumped, float verticalVelocity)
        {
            float dt = Time.deltaTime;
            float smoothRate = 1f - Mathf.Exp(-dt * 12f);
            smoothedSpeed = Mathf.Lerp(smoothedSpeed, horizontalSpeed, smoothRate);

            float targetX = Mathf.Clamp(localMoveDir.x, -1.6f, 1.6f);
            float targetY = Mathf.Clamp(localMoveDir.y, -1.2f, 1.6f);
            if (Mathf.Abs(targetX) < 0.03f) targetX = 0f;
            if (Mathf.Abs(targetY) < 0.03f) targetY = 0f;

            // When the rabbit model rotates to face the movement direction (matching Level1_Main),
            // drive the Animator with forward speed rather than strafe/backpedal blend axes.
            bool turnModelTowardMove = rotateModelToMoveDirection && !isBoatCameraMode;
            float animMoveX = turnModelTowardMove ? 0f : targetX;
            float animMoveY = turnModelTowardMove
                ? (horizontalSpeed > 0.05f ? Mathf.Clamp(horizontalSpeed / 6f, 0f, 1.6f) : 0f)
                : targetY;

            smoothedMoveX = Mathf.Lerp(smoothedMoveX, animMoveX, smoothRate);
            smoothedMoveY = Mathf.Lerp(smoothedMoveY, animMoveY, smoothRate);

            if (rabbitAnimator != null && rabbitAnimator.runtimeAnimatorController != null)
            {
                rabbitAnimator.SetFloat(HashSpeed, smoothedSpeed, animBlendDampTime, dt);
                rabbitAnimator.SetFloat(HashMoveX, animMoveX, animBlendDampTime, dt);
                rabbitAnimator.SetFloat(HashMoveY, animMoveY, animBlendDampTime, dt);
                rabbitAnimator.SetFloat(HashVerticalVelocity, verticalVelocity, 0.06f, dt);
                rabbitAnimator.SetBool(HashIsGrounded, isGrounded);
                rabbitAnimator.SetBool(HashIsSprinting, isSprinting && smoothedSpeed > 0.3f);

                if (justJumped)
                {
                    rabbitAnimator.ResetTrigger(HashJump);
                    rabbitAnimator.SetTrigger(HashJump);
                }
            }

            // Subtle responsive lean/tilt on the rabbit body during turns, strafing, and jumps
            if (rabbitVisualRoot != null && dt > 0.0001f)
            {
                float curYaw = transform.eulerAngles.y;
                float yawDelta = Mathf.DeltaAngle(lastYaw, curYaw);
                lastYaw = curYaw;

                float modelYawDelta = 0f;
                if (turnModelTowardMove)
                {
                    if (!isThirdPerson)
                    {
                        currentModelLocalYaw = Mathf.LerpAngle(currentModelLocalYaw, 0f, 1f - Mathf.Exp(-dt * modelTurnSpeed));
                    }
                    else if (localMoveDir.sqrMagnitude > 0.01f && horizontalSpeed > 0.05f)
                    {
                        float targetLocalYaw = Mathf.Atan2(localMoveDir.x, localMoveDir.y) * Mathf.Rad2Deg;
                        float nextYaw = Mathf.LerpAngle(currentModelLocalYaw, targetLocalYaw, 1f - Mathf.Exp(-dt * modelTurnSpeed));
                        modelYawDelta = Mathf.DeltaAngle(currentModelLocalYaw, nextYaw);
                        currentModelLocalYaw = nextYaw;
                    }
                }
                else
                {
                    currentModelLocalYaw = Mathf.LerpAngle(currentModelLocalYaw, 0f, 1f - Mathf.Exp(-dt * modelTurnSpeed));
                }

                float turnBank = Mathf.Clamp(-(yawDelta + modelYawDelta) * 0.65f, -maxTurnBank, maxTurnBank) * Mathf.Clamp01(smoothedSpeed / 3f);
                float strafeBank = turnModelTowardMove ? 0f : Mathf.Clamp(-smoothedMoveX * maxStrafeBank, -maxStrafeBank, maxStrafeBank);
                float targetBank = Mathf.Clamp(turnBank + strafeBank, -(maxTurnBank + 2f), maxTurnBank + 2f);
                float targetPitch = isGrounded ? 0f : Mathf.Clamp(-verticalVelocity * 1.4f, -maxAirPitchTilt, maxAirPitchTilt);

                float rotSmooth = 1f - Mathf.Exp(-dt * 10f);
                currentBank = Mathf.Lerp(currentBank, targetBank, rotSmooth);
                currentPitchTilt = Mathf.Lerp(currentPitchTilt, targetPitch, rotSmooth);
                rabbitVisualRoot.localRotation = Quaternion.Euler(currentPitchTilt, currentModelLocalYaw, currentBank);
            }
        }

        private void LateUpdate()
        {
            if (cameraTransform == null) return;

            boatCamBlend = Mathf.MoveTowards(boatCamBlend, isBoatCameraMode ? 1f : 0f, Time.deltaTime * 6f);
            Vector3 activeFpLocalPos = firstPersonCamLocalPos + new Vector3(0f, 0.20f * boatCamBlend, 0f);

            float targetBlend = isThirdPerson ? 1f : 0f;
            if (!isThirdPerson && currentBlend <= 0.001f)
            {
                // In boat 1st-person mode, keep elevated seat height so the wooden bow & oars stay clearly visible!
                if (boatCamBlend > 0.001f)
                {
                    cameraTransform.localPosition = activeFpLocalPos;
                }
                else if (isBoatCameraMode == false && Vector3.SqrMagnitude(cameraTransform.localPosition - firstPersonCamLocalPos) < 0.09f)
                {
                    // Return cleanly to normal eye height right after disembarking, without fighting camera shakes
                    cameraTransform.localPosition = Vector3.MoveTowards(cameraTransform.localPosition, firstPersonCamLocalPos, Time.deltaTime * 3f);
                }
                return;
            }

            currentBlend = Mathf.MoveTowards(currentBlend, targetBlend, Time.deltaTime * cameraTransitionSpeed);

            if (currentBlend <= 0.001f)
            {
                cameraTransform.localPosition = activeFpLocalPos;
                return;
            }

            // Compute collision-safe Third-Person camera position behind & above the Hero Rabbit (pulled back cleanly when sailing so the entire boat is visible!)
            Vector3 pivotOffset = Vector3.Lerp(thirdPersonPivotOffset, new Vector3(0f, 0.95f, 0.25f), boatCamBlend);
            float desiredDist = Mathf.Lerp(thirdPersonDistance, 6.2f, boatCamBlend);
            float heightBias = Mathf.Lerp(thirdPersonHeightBias, 1.55f, boatCamBlend);

            Vector3 pivotWorld = transform.TransformPoint(pivotOffset);
            Vector3 lookBackDir = -(cameraTransform.rotation * Vector3.forward);
            Vector3 desiredWorld = pivotWorld + lookBackDir * desiredDist + Vector3.up * heightBias;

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

            Vector3 fpWorld = transform.TransformPoint(activeFpLocalPos);
            cameraTransform.position = Vector3.Lerp(fpWorld, safeWorld, Mathf.SmoothStep(0f, 1f, currentBlend));
        }
    }
}
