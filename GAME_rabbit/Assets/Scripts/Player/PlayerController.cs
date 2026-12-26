using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using MiniProject.Decorations;

namespace MiniProject.Player
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Movement Settings")]
        [SerializeField] private float walkSpeed = 6f;
        [SerializeField] private float sprintSpeed = 10f;
        [SerializeField] private float jumpHeight = 1.5f;
        [SerializeField] private float gravity = -20f;

        [Header("Mouse Look Settings")]
        [SerializeField] private float mouseSensitivity = 0.15f;
        [SerializeField] private float upperLookLimit = 85f;
        [SerializeField] private float lowerLookLimit = -85f;
        [SerializeField] private Transform cameraTransform;

        [Header("Teleport Effects (Assignment 4.A.3)")]
        [SerializeField] private ParticleSystem arrivalParticles;

        private CharacterController characterController;
        private CharacterVfxSfxController vfxSfxController;
        private PlayerRabbitVisualController rabbitVisualController;
        private Vector3 verticalVelocity = Vector3.zero;
        private float pitch = 0f;
        private float yaw = 0f;
        private bool inputLocked = false;
        private bool movementLocked = false;
        private bool allowEscapeCursorToggle = true;
        private bool isSwimming = false;
        private float swimSurfaceY = 0f;
        private float swimSpeedMultiplier = 1f;

        // 移動平台跟隨與起跳容錯（避免平台上下浮動時吃跳或陷入平台）
        private FloatingMotion activePlatform;
        private float lastGroundedTime = -10f;
        private const float GroundCoyoteTime = 0.14f;

        public CharacterController CharacterController => characterController;
        public ParticleSystem ArrivalParticles => arrivalParticles;
        public Transform CameraTransform => cameraTransform;
        public Vector3 VerticalVelocity => verticalVelocity;
        public float CurrentYaw => yaw;
        public float CurrentPitch => pitch;
        /// <summary>
        /// Allows interactive stations (e.g. Armillary Sphere ring manipulation) to gently dampen
        /// or pause camera look rotation for surgical precision without breaking player movement.
        /// </summary>
        public float ExternalMouseSensitivityMultiplier { get; set; } = 1f;

        /// <summary>
        /// 若場景中由 GameFlowManager 統一接管 ESC 暫停選單，將此設為 false 避免衝突。
        /// </summary>
        public bool AllowEscapeCursorToggle
        {
            get => allowEscapeCursorToggle;
            set => allowEscapeCursorToggle = value;
        }

        public bool InputLocked
        {
            get => inputLocked;
            set
            {
                inputLocked = value;
                if (value)
                {
                    verticalVelocity = Vector3.zero;
                }
            }
        }

        public bool IsSwimming => isSwimming;

        public void SetSwimmingState(bool swimming, float targetSurfaceY, float speedMult)
        {
            isSwimming = swimming;
            swimSurfaceY = targetSurfaceY;
            swimSpeedMultiplier = swimming ? Mathf.Clamp(speedMult, 0.15f, 1f) : 1f;
        }

        /// <summary>
        /// Locks walking/jumping/gravity while keeping mouse camera look active (e.g. riding a boat in Rabbit Kingdom).
        /// </summary>
        public bool MovementLocked
        {
            get => movementLocked;
            set
            {
                movementLocked = value;
                if (value)
                {
                    verticalVelocity = Vector3.zero;
                    activePlatform = null;
                }
            }
        }

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();

            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }

            if (arrivalParticles == null)
            {
                arrivalParticles = GetComponentInChildren<ParticleSystem>();
            }

            vfxSfxController = GetComponent<CharacterVfxSfxController>();
            if (vfxSfxController == null)
            {
                vfxSfxController = gameObject.AddComponent<CharacterVfxSfxController>();
            }

            rabbitVisualController = GetComponent<PlayerRabbitVisualController>();
        }

        private void Start()
        {
            yaw = transform.eulerAngles.y;
            if (cameraTransform != null)
            {
                pitch = cameraTransform.localEulerAngles.x;
                if (pitch > 180f) pitch -= 360f;
            }

            // 僅在尚未被外部流程（例如 Game Menu）鎖定輸入時才於 Start 自動鎖定游標
            if (!inputLocked)
            {
                LockCursor(true);
            }
        }

        private void Update()
        {
            if (inputLocked || Time.timeScale <= 0f) return;

            HandleCursorToggle();
            HandleMouseLook();
            if (!movementLocked)
            {
                HandleMovement();
            }
            else
            {
                verticalVelocity = Vector3.zero;
                if (rabbitVisualController != null)
                {
                    rabbitVisualController.NotifyLocomotion(0f, Vector2.zero, false, true, false, 0f);
                }
                if (vfxSfxController != null)
                {
                    vfxSfxController.NotifyMovement(0f, false, true, false, 0f);
                }
            }
        }

        private void HandleCursorToggle()
        {
#if ENABLE_INPUT_SYSTEM
            if (allowEscapeCursorToggle && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                LockCursor(Cursor.lockState != CursorLockMode.Locked);
            }
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            {
                LockCursor(true);
            }
#else
            if (allowEscapeCursorToggle && Input.GetKeyDown(KeyCode.Escape))
            {
                LockCursor(Cursor.lockState != CursorLockMode.Locked);
            }
            if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked)
            {
                LockCursor(true);
            }
#endif
        }

        public void SetCursorLocked(bool locked)
        {
            LockCursor(locked);
        }

        public void SetLookAngles(float targetYaw, float targetPitch = 0f)
        {
            yaw = targetYaw;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            pitch = Mathf.Clamp(targetPitch, lowerLookLimit, upperLookLimit);
            if (cameraTransform != null)
            {
                cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
        }

        private void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void HandleMouseLook()
        {
            if (Cursor.lockState != CursorLockMode.Locked) return;

            Vector2 mouseDelta = Vector2.zero;

#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null)
            {
                mouseDelta = Mouse.current.delta.ReadValue();
            }
#else
            mouseDelta = new Vector2(Input.GetAxisRaw("Mouse X") * 10f, Input.GetAxisRaw("Mouse Y") * 10f);
#endif

            float sensMult = Mathf.Clamp(ExternalMouseSensitivityMultiplier, 0f, 2f);
            float mouseX = mouseDelta.x * mouseSensitivity * sensMult;
            float mouseY = mouseDelta.y * mouseSensitivity * sensMult;

            yaw += mouseX;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            pitch -= mouseY;
            pitch = Mathf.Clamp(pitch, lowerLookLimit, upperLookLimit);

            if (cameraTransform != null)
            {
                cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
        }

        private void HandleMovement()
        {
            Vector2 inputDir = Vector2.zero;
            bool isSprinting = false;
            bool jumpPressed = false;

#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                var kb = Keyboard.current;
                float x = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
                float y = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
                inputDir = new Vector2(x, y);

                isSprinting = kb.leftShiftKey.isPressed;
                jumpPressed = kb.fKey.wasPressedThisFrame;
            }
#else
            float x = Input.GetAxisRaw("Horizontal");
            float y = Input.GetAxisRaw("Vertical");
            inputDir = new Vector2(x, y);

            isSprinting = Input.GetKey(KeyCode.LeftShift);
            jumpPressed = Input.GetKeyDown(KeyCode.F);
#endif

            if (MiniProject.Village.AncientBookInteractable.IsFKeyClaimedByPedestal)
            {
                jumpPressed = false;
            }

            if (inputDir.sqrMagnitude > 1f)
            {
                inputDir.Normalize();
            }

            Vector3 moveDirection = (transform.forward * inputDir.y + transform.right * inputDir.x);
            float currentSpeed = (isSprinting ? sprintSpeed : walkSpeed) * (isSwimming ? swimSpeedMultiplier : 1f);
            Vector3 horizontalMove = moveDirection * currentSpeed;

            // 計算角色膠囊底面（含 skinWidth）相對於 transform.position.y 的偏移量
            float bottomOffsetFromRoot = characterController.center.y - (characterController.height * 0.5f) - characterController.skinWidth;

            // 若目前正站在上下浮動平台上且平台本幀「上升」，先在 Physics.SyncTransforms() 之前同步將角色抬升至新頂面，
            // 讓平台碰撞體與角色膠囊同步上升、零穿插、徹底消除平台上升時的 PhysX 彈開抖動！
            bool ridingMovingPlatform = false;
            Vector3 platformHorizDelta = Vector3.zero;
            float platformFallDeltaY = 0f;

            if (activePlatform != null && activePlatform.CarryPlayer && verticalVelocity.y <= 0.1f)
            {
                bool stillOverPlatform = activePlatform.ContainsHorizontalPoint(transform.position, characterController.radius + 0.12f);
                float platformTopY = activePlatform.GetCurrentTopY();
                float currentBottomY = transform.position.y + bottomOffsetFromRoot;
                float verticalGap = currentBottomY - platformTopY;

                if (stillOverPlatform && verticalGap >= -0.45f && verticalGap <= 0.35f)
                {
                    ridingMovingPlatform = true;
                    platformHorizDelta = new Vector3(activePlatform.FrameDelta.x, 0f, activePlatform.FrameDelta.z);

                    float exactRideRootY = platformTopY - bottomOffsetFromRoot + 0.001f;
                    float riseNeeded = exactRideRootY - transform.position.y;
                    if (riseNeeded > 0.0005f && riseNeeded < 0.75f && HasHeadroomForLift(riseNeeded))
                    {
                        bool prevEnabled = characterController.enabled;
                        characterController.enabled = false;
                        Vector3 lifted = transform.position;
                        lifted.y = exactRideRootY;
                        transform.position = lifted;
                        characterController.enabled = prevEnabled;
                    }
                    else if (riseNeeded < -0.0005f)
                    {
                        // 平台正在下降：等 SyncTransforms 後隨平台平滑下移貼合頂面
                        platformFallDeltaY = Mathf.Max(riseNeeded, -0.75f);
                    }
                }
                else
                {
                    activePlatform = null;
                }
            }

            // 確保所有 FloatingMotion 移動後的平台碰撞體在同幀內與視覺 Transform 100% 同步
            if (FloatingMotion.MovedThisFrame)
            {
                Physics.SyncTransforms();
            }

            // 偵測腳下地面與移動平台（結合 CharacterController.isGrounded、短距 SphereCast 與平台跟隨狀態）
            FloatingMotion detectedPlatform;
            bool sphereGrounded = ProbeGround(out detectedPlatform);
            bool isGroundedNow = (characterController.isGrounded || sphereGrounded || ridingMovingPlatform) && verticalVelocity.y <= 0.1f;

            if (isGroundedNow)
            {
                lastGroundedTime = Time.time;
                if (detectedPlatform != null && detectedPlatform.CarryPlayer)
                {
                    if (detectedPlatform != activePlatform)
                    {
                        activePlatform = detectedPlatform;
                        platformHorizDelta = new Vector3(activePlatform.FrameDelta.x, 0f, activePlatform.FrameDelta.z);
                    }
                }
                else if (!ridingMovingPlatform)
                {
                    activePlatform = null;
                }
            }
            else if (verticalVelocity.y > 0.1f)
            {
                activePlatform = null;
                ridingMovingPlatform = false;
            }

            bool justJumped = false;
            bool canJump = isGroundedNow || isSwimming || (Time.time - lastGroundedTime <= GroundCoyoteTime);

            if (canJump && jumpPressed)
            {
                float upwardPlatformSpeed = (activePlatform != null && Time.deltaTime > 0.0001f)
                    ? Mathf.Max(0f, activePlatform.FrameDelta.y / Time.deltaTime)
                    : 0f;
                float effectiveJumpHeight = isSwimming ? jumpHeight * 0.65f : jumpHeight;
                verticalVelocity.y = Mathf.Sqrt(2f * Mathf.Abs(gravity) * effectiveJumpHeight) + upwardPlatformSpeed * 0.5f;
                justJumped = true;
                activePlatform = null;
                ridingMovingPlatform = false;
                lastGroundedTime = -10f;
                platformFallDeltaY = 0f;
            }
            else if (isSwimming)
            {
                // Buoyancy: gently hold the rabbit near the water surface (never sinking to y=0!)
                float yErr = swimSurfaceY - transform.position.y;
                verticalVelocity.y = Mathf.Clamp(yErr * 7.5f, -3.5f, 5.5f);
            }
            else if (isGroundedNow)
            {
                // 站在移動平台上時不再施加向下的 -1.8m/s 重力對抗（避免與上升平台互相推擠抖動）
                verticalVelocity.y = ridingMovingPlatform ? 0f : -1.5f;
            }
            else
            {
                verticalVelocity.y += gravity * Time.deltaTime;
            }

            // 跨平台平滑自動跨步：即使未起跳且兩平台間有微小間隙／高低差，也能流暢走上相鄰平台不卡邊
            float stepUpLift = 0f;
            bool inStepGrace = !justJumped && (isGroundedNow || (Time.time - lastGroundedTime <= 0.20f)) && verticalVelocity.y <= 0.5f;
            if (inStepGrace && horizontalMove.sqrMagnitude > 0.04f)
            {
                stepUpLift = ComputeSmoothPlatformStepUp(horizontalMove.normalized, horizontalMove.magnitude * Time.deltaTime);
                if (stepUpLift > 0f)
                {
                    verticalVelocity.y = 0f;
                    platformFallDeltaY = 0f;
                }
            }

            Vector3 finalMove = (horizontalMove + verticalVelocity) * Time.deltaTime + platformHorizDelta;
            if (ridingMovingPlatform && !justJumped && stepUpLift <= 0f)
            {
                // 上升已在前面無穿插完成；下降時平滑跟隨平台頂面（略微多壓 1mm 維持貼地）
                finalMove.y = platformFallDeltaY < 0f ? (platformFallDeltaY - 0.001f) : 0f;
            }
            if (stepUpLift > 0f)
            {
                finalMove.y = Mathf.Max(finalMove.y, stepUpLift);
            }

            if (finalMove.sqrMagnitude > 1e-10f)
            {
                characterController.Move(finalMove);
            }

            bool groundedForFx = isGroundedNow || characterController.isGrounded;
            if (vfxSfxController != null)
            {
                vfxSfxController.NotifyMovement(horizontalMove.magnitude, isSprinting, groundedForFx, justJumped, verticalVelocity.y);
            }
            if (rabbitVisualController != null)
            {
                float normDenom = Mathf.Max(0.1f, walkSpeed);
                Vector2 localMove = new Vector2(
                    Vector3.Dot(horizontalMove, transform.right) / normDenom,
                    Vector3.Dot(horizontalMove, transform.forward) / normDenom);
                rabbitVisualController.NotifyLocomotion(horizontalMove.magnitude, localMove, isSprinting, groundedForFx, justJumped, verticalVelocity.y);
            }
        }

        private bool HasHeadroomForLift(float liftAmount)
        {
            float rad = characterController.radius * 0.85f;
            float topY = transform.position.y + characterController.center.y + (characterController.height * 0.5f) - rad;
            Vector3 origin = new Vector3(transform.position.x, topY, transform.position.z);
            if (Physics.SphereCast(origin, rad, Vector3.up, out RaycastHit hit, liftAmount + 0.05f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider != null && !hit.collider.transform.IsChildOf(transform))
                    return false;
            }
            return true;
        }

        /// <summary>
        /// 偵測玩家正前方緊鄰的平台邊緣（含微小空隙與上下浮動高低差）：
        /// 若前方有一塊可站立的平面，且高度差在允許跨步範圍內（最高 0.55m）且上方無阻擋，
        /// 則回傳平滑抬升量，避免 CharacterController 離開舊平台瞬間失去 stepOffset 而卡死在相鄰平台側邊。
        /// </summary>
        private float ComputeSmoothPlatformStepUp(Vector3 horizDir, float frameStepDist)
        {
            const float maxStepUpHeight = 0.55f;
            float radius = characterController.radius;
            float skin = characterController.skinWidth;
            float bottomY = transform.position.y + characterController.center.y - (characterController.height * 0.5f) - skin;

            // 1. 先檢查腳踝高度前方是否有相鄰平台側邊阻擋（或即將跨上的平台邊緣）
            float probeDist = radius + Mathf.Max(0.18f, frameStepDist + 0.14f);
            Vector3 lowOrigin = new Vector3(transform.position.x, bottomY + 0.12f, transform.position.z);

            bool hitLowEdge = Physics.SphereCast(
                lowOrigin,
                radius * 0.72f,
                horizDir,
                out RaycastHit edgeHit,
                probeDist,
                ~0,
                QueryTriggerInteraction.Ignore);

            if (!hitLowEdge || edgeHit.collider == null || edgeHit.collider.transform.IsChildOf(transform))
                return 0f;

            // 忽略已經踩著的同一塊平台，避免在單一平台上誤抬升
            if (activePlatform != null && edgeHit.collider.transform.IsChildOf(activePlatform.transform))
                return 0f;

            // 2. 從前方邊緣略往內處由上往下找目標平台的頂面高度
            Vector3 topProbeXZ = edgeHit.point + horizDir * 0.16f;
            Vector3 topOrigin = new Vector3(topProbeXZ.x, bottomY + maxStepUpHeight + 0.18f, topProbeXZ.z);
            float topCastDist = maxStepUpHeight + 0.30f;

            if (!Physics.Raycast(topOrigin, Vector3.down, out RaycastHit topHit, topCastDist, ~0, QueryTriggerInteraction.Ignore))
                return 0f;

            if (topHit.collider == null || topHit.collider.transform.IsChildOf(transform) || topHit.normal.y < 0.65f)
                return 0f;

            float heightDiff = topHit.point.y - bottomY;
            if (heightDiff <= 0.02f || heightDiff > maxStepUpHeight)
                return 0f;

            // 3. 確認目標頂面上方有足夠淨空讓角色站立（排除玩家自身碰撞體，避免誤阻擋）
            Vector3 standCenter = new Vector3(topProbeXZ.x, topHit.point.y + characterController.height * 0.5f + 0.08f, topProbeXZ.z);
            float checkRad = radius * 0.65f;
            Vector3 p1 = standCenter - Vector3.up * Mathf.Max(0.05f, characterController.height * 0.5f - checkRad);
            Vector3 p2 = standCenter + Vector3.up * Mathf.Max(0.05f, characterController.height * 0.5f - checkRad);
            Collider[] overlaps = Physics.OverlapCapsule(p1, p2, checkRad, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < overlaps.Length; i++)
            {
                if (overlaps[i] != null && !overlaps[i].transform.IsChildOf(transform) && overlaps[i] != topHit.collider)
                    return 0f;
            }

            return heightDiff + 0.03f;
        }

        private bool ProbeGround(out FloatingMotion platform)
        {
            platform = null;
            if (characterController == null) return false;

            float radius = Mathf.Max(0.1f, characterController.radius * 0.9f);
            float feetY = transform.position.y + characterController.center.y - (characterController.height * 0.5f);
            Vector3 origin = new Vector3(transform.position.x, feetY + radius + 0.12f, transform.position.z);
            float castDist = 0.34f;

            if (Physics.SphereCast(origin, radius, Vector3.down, out RaycastHit hit, castDist, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider != null && !hit.collider.transform.IsChildOf(transform) && hit.normal.y > 0.5f)
                {
                    platform = hit.collider.GetComponent<FloatingMotion>();
                    if (platform == null)
                    {
                        platform = hit.collider.GetComponentInParent<FloatingMotion>();
                    }
                    return true;
                }
            }

            return false;
        }

        public void Teleport(Vector3 targetPosition, Quaternion targetRotation, Vector3? targetVelocity = null)
        {
            characterController.enabled = false;

            transform.position = targetPosition;

            // 保持身體直立，僅旋轉水平 Yaw
            float targetYaw = targetRotation.eulerAngles.y;
            transform.rotation = Quaternion.Euler(0f, targetYaw, 0f);
            yaw = targetYaw;

            // 若目標旋轉包含俯仰角，同步套用至相機 Pitch
            float targetPitch = targetRotation.eulerAngles.x;
            if (targetPitch > 180f) targetPitch -= 360f;
            pitch = Mathf.Clamp(targetPitch, lowerLookLimit, upperLookLimit);

            if (cameraTransform != null)
            {
                cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }

            if (targetVelocity.HasValue)
            {
                verticalVelocity.y = targetVelocity.Value.y;
            }
            else
            {
                verticalVelocity = Vector3.zero;
            }

            activePlatform = null;
            lastGroundedTime = -10f;
            characterController.enabled = true;
        }

        /// <summary>
        /// 無縫傳送（適用於潘洛斯階梯 / 無縫空間循環）：
        /// 完整保留相機俯仰角 (Pitch) 與垂直速度，僅套用水平旋轉差 (yawDeltaDegrees)，
        /// 避免傳送瞬間視角彈回水平或中斷跳躍手感。
        /// </summary>
        public void TeleportSeamless(Vector3 targetPosition, float yawDeltaDegrees = 0f, bool preserveVerticalVelocity = true)
        {
            characterController.enabled = false;

            transform.position = targetPosition;

            if (!Mathf.Approximately(yawDeltaDegrees, 0f))
            {
                yaw += yawDeltaDegrees;
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }

            if (!preserveVerticalVelocity)
            {
                verticalVelocity = Vector3.zero;
            }

            Physics.SyncTransforms();
            activePlatform = null;
            lastGroundedTime = -10f;
            characterController.enabled = true;
        }

        public void PlayArrivalEffect()
        {
            if (arrivalParticles != null)
            {
                arrivalParticles.Play();
            }
        }
    }
}

