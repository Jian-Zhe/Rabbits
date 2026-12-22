using UnityEngine;

namespace MiniProject.Village
{
    public enum VillageNpcBehavior
    {
        RoadsidePatrol,
        ChattingPair,
        IdleLookAround
    }

    /// <summary>
    /// Lively roadside Rabbit NPC controller for the nighttime Rabbit Kingdom scene.
    /// Supports gentle moonlit strolling along village paths (with ground snapping & pauses),
    /// cozy chatting pairs near lanterns, and relaxed idle breathing.
    /// </summary>
    public class VillageRabbitNpc : MonoBehaviour
    {
        public VillageNpcBehavior behavior = VillageNpcBehavior.IdleLookAround;
        public Vector3 waypointA;
        public Vector3 waypointB;
        public float strollSpeed = 1.15f;
        public float pauseDuration = 2.2f;
        public Transform chatPartner;
        public float phaseOffset = 0f;

        private Animator cachedAnimator;
        private Vector3 basePos;
        private Quaternion baseRot;
        private Vector3 baseScale;
        private bool headingToB = true;
        private float pauseTimer = 0f;
        private float localTime = 0f;
        private Transform dialogueListener;

        public void SetDialogueFocus(Transform listener)
        {
            dialogueListener = listener;
        }

        private void Awake()
        {
            cachedAnimator = GetComponentInChildren<Animator>(true);
            basePos = transform.position;
            baseRot = transform.rotation;
            baseScale = transform.localScale;
        }

        private void Update()
        {
            localTime += Time.deltaTime;
            float t = localTime + phaseOffset;

            if (dialogueListener != null)
            {
                SetAnimSpeed(0f);
                Vector3 toListener = dialogueListener.position - transform.position;
                toListener.y = 0f;
                if (toListener.sqrMagnitude > 0.005f)
                {
                    Quaternion lookRot = Quaternion.LookRotation(toListener.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, Time.unscaledDeltaTime * 7f);
                }
                float talkBreath = Mathf.Sin(t * 3.2f) * 0.016f;
                transform.localScale = new Vector3(baseScale.x, baseScale.y * (1f + talkBreath), baseScale.z);
                return;
            }

            switch (behavior)
            {
                case VillageNpcBehavior.RoadsidePatrol:
                    UpdatePatrol(t);
                    break;

                case VillageNpcBehavior.ChattingPair:
                    UpdateChatting(t);
                    break;

                case VillageNpcBehavior.IdleLookAround:
                    UpdateIdleLook(t);
                    break;
            }
        }

        private void UpdatePatrol(float t)
        {
            if (pauseTimer > 0f)
            {
                pauseTimer -= Time.deltaTime;
                SetAnimSpeed(0f);
                float breath = Mathf.Sin(t * 2.4f) * 0.015f;
                transform.localScale = new Vector3(baseScale.x, baseScale.y * (1f + breath), baseScale.z);
                return;
            }

            Vector3 target = headingToB ? waypointB : waypointA;
            Vector3 cur = transform.position;
            Vector3 flatDelta = new Vector3(target.x - cur.x, 0f, target.z - cur.z);
            float dist = flatDelta.magnitude;

            if (dist < 0.25f)
            {
                headingToB = !headingToB;
                pauseTimer = pauseDuration;
                SetAnimSpeed(0f);
                return;
            }

            Vector3 dir = flatDelta / dist;
            Vector3 next = cur + dir * (strollSpeed * Time.deltaTime);

            // Snap smoothly to village road / terrain surface beneath the rabbit
            if (Physics.Raycast(new Vector3(next.x, cur.y + 1.8f, next.z), Vector3.down, out RaycastHit hit, 5f, ~0, QueryTriggerInteraction.Ignore))
            {
                next.y = hit.point.y;
            }

            transform.position = next;
            Quaternion goalRot = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, goalRot, Time.deltaTime * 6f);
            transform.localScale = baseScale;
            SetAnimSpeed(0.95f);
        }

        private void UpdateChatting(float t)
        {
            SetAnimSpeed(0f);
            Quaternion targetRot = baseRot;
            if (chatPartner != null)
            {
                Vector3 toP = chatPartner.position - basePos;
                toP.y = 0f;
                if (toP.sqrMagnitude > 0.01f)
                    targetRot = Quaternion.LookRotation(toP.normalized, Vector3.up);
            }

            float nod = Mathf.Sin(t * 4.2f) * 5.5f;
            float sway = Mathf.Sin(t * 2.1f) * 4.0f;
            float breath = Mathf.Sin(t * 2.3f) * 0.016f;
            transform.rotation = targetRot * Quaternion.Euler(nod, sway, 0f);
            transform.localScale = new Vector3(baseScale.x, baseScale.y * (1f + breath), baseScale.z);
        }

        private void UpdateIdleLook(float t)
        {
            SetAnimSpeed(0f);
            float glanceYaw = Mathf.Sin(t * 1.15f) * 22f;
            float breath = Mathf.Sin(t * 2.2f) * 0.018f;
            transform.rotation = baseRot * Quaternion.Euler(0f, glanceYaw, 0f);
            transform.localScale = new Vector3(baseScale.x, baseScale.y * (1f + breath), baseScale.z);
        }

        private void SetAnimSpeed(float spd)
        {
            if (cachedAnimator != null && cachedAnimator.runtimeAnimatorController != null)
            {
                cachedAnimator.speed = spd;
            }
        }
    }
}
