using UnityEngine;

namespace MiniProject.Player
{
    /// <summary>
    /// Non-invasively bridges Level 1's Rigidbody-based PlayerCubeMovement (in Level1_Main & BossArena)
    /// to our patterned HeroRabbit_Visual Animator (Idle / Walk / Sprint / Jump) without altering
    /// any of Level 1's dash, tackle attack, stamina, or health mechanics.
    /// </summary>
    public class Level1HeroRabbitBridge : MonoBehaviour
    {
        [SerializeField] private Transform rabbitVisualRoot;
        [SerializeField] private Animator rabbitAnimator;
        [SerializeField] private float walkThreshold = 0.25f;
        [SerializeField] private float walkSpeedRef = 6.0f;
        [SerializeField] private float sprintThreshold = 7.2f;
        [SerializeField] private float groundCheckExtra = 0.16f;
        [SerializeField] private float animBlendDampTime = 0.11f;

        private Rigidbody rb;
        private CapsuleCollider capsuleCol;
        private bool wasGrounded = true;
        private float smoothedSpeed;
        private float currentPitchTilt;
        private float currentBank;

        private static readonly int HashSpeed = Animator.StringToHash("Speed");
        private static readonly int HashMoveX = Animator.StringToHash("MoveX");
        private static readonly int HashMoveY = Animator.StringToHash("MoveY");
        private static readonly int HashVerticalVelocity = Animator.StringToHash("VerticalVelocity");
        private static readonly int HashIsGrounded = Animator.StringToHash("IsGrounded");
        private static readonly int HashIsSprinting = Animator.StringToHash("IsSprinting");
        private static readonly int HashJump = Animator.StringToHash("Jump");

        public void Configure(Transform visualRoot, Animator animator)
        {
            rabbitVisualRoot = visualRoot;
            rabbitAnimator = animator;
        }

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            capsuleCol = GetComponent<CapsuleCollider>();

            if (rabbitVisualRoot == null)
            {
                Transform found = transform.Find("HeroRabbit_Visual");
                if (found != null) rabbitVisualRoot = found;
            }
            if (rabbitAnimator == null && rabbitVisualRoot != null)
            {
                rabbitAnimator = rabbitVisualRoot.GetComponentInChildren<Animator>(true);
            }
            if (GetComponent<HeroRabbitTailMorphController>() == null)
            {
                gameObject.AddComponent<HeroRabbitTailMorphController>();
            }
        }

        private void Update()
        {
            if (rb == null || rabbitAnimator == null || rabbitAnimator.runtimeAnimatorController == null)
                return;

            float dt = Time.deltaTime;
            Vector3 vel = rb.linearVelocity;
            Vector3 horizVel = new Vector3(vel.x, 0f, vel.z);
            float horizSpeed = horizVel.magnitude;
            smoothedSpeed = Mathf.Lerp(smoothedSpeed, horizSpeed, 1f - Mathf.Exp(-dt * 12f));

            float denom = Mathf.Max(0.1f, walkSpeedRef);
            float moveX = horizSpeed > walkThreshold ? Mathf.Clamp(Vector3.Dot(horizVel, transform.right) / denom, -1.6f, 1.6f) : 0f;
            float moveY = horizSpeed > walkThreshold ? Mathf.Clamp(Vector3.Dot(horizVel, transform.forward) / denom, -1.2f, 1.6f) : 0f;

            bool isGrounded = CheckGrounded();
            bool justJumped = wasGrounded && !isGrounded && vel.y > 1.2f;
            wasGrounded = isGrounded;

            rabbitAnimator.SetFloat(HashSpeed, smoothedSpeed > walkThreshold ? smoothedSpeed : 0f, animBlendDampTime, dt);
            rabbitAnimator.SetFloat(HashMoveX, moveX, animBlendDampTime, dt);
            rabbitAnimator.SetFloat(HashMoveY, moveY, animBlendDampTime, dt);
            rabbitAnimator.SetFloat(HashVerticalVelocity, vel.y, 0.06f, dt);
            rabbitAnimator.SetBool(HashIsGrounded, isGrounded);
            rabbitAnimator.SetBool(HashIsSprinting, smoothedSpeed >= sprintThreshold);

            if (justJumped)
            {
                rabbitAnimator.ResetTrigger(HashJump);
                rabbitAnimator.SetTrigger(HashJump);
            }

            if (rabbitVisualRoot != null)
            {
                float targetPitch = isGrounded ? 0f : Mathf.Clamp(-vel.y * 1.5f, -12f, 12f);
                float targetBank = Mathf.Clamp(-moveX * 5.5f, -6f, 6f);
                float rotSmooth = 1f - Mathf.Exp(-dt * 10f);
                currentPitchTilt = Mathf.Lerp(currentPitchTilt, targetPitch, rotSmooth);
                currentBank = Mathf.Lerp(currentBank, targetBank, rotSmooth);
                rabbitVisualRoot.localRotation = Quaternion.Euler(currentPitchTilt, 0f, currentBank);
            }
        }

        private bool CheckGrounded()
        {
            if (capsuleCol == null)
            {
                return Physics.Raycast(transform.position + Vector3.up * 0.15f, Vector3.down, 0.35f, ~0, QueryTriggerInteraction.Ignore);
            }

            float radius = Mathf.Max(0.1f, capsuleCol.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.z) * 0.85f);
            float halfH = capsuleCol.height * 0.5f * transform.lossyScale.y;
            Vector3 centerWorld = transform.TransformPoint(capsuleCol.center);
            Vector3 bottomOrigin = new Vector3(centerWorld.x, centerWorld.y - halfH + radius + 0.04f, centerWorld.z);

            RaycastHit[] hits = Physics.SphereCastAll(bottomOrigin, radius * 0.75f, Vector3.down, groundCheckExtra, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider != null && !hits[i].collider.transform.IsChildOf(transform) && hits[i].normal.y > 0.45f)
                    return true;
            }
            return false;
        }
    }
}
