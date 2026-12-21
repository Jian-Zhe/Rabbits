using UnityEngine;

namespace MiniProject.Cutscene
{
    public enum RabbitBehaviorMode
    {
        IdleBreathing,
        RunningAlongTrack,
        FallenStatic,
        Shocked,
        Whispering,
        StunnedLook,
        LifelessWander,
        LifelessLyingTwitch,
        WallBanging,
        MadBitingCloseUp,
        MadChaser,
        FleeingVictim
    }

    /// <summary>
    /// Controls expressive acting behaviors for every rabbit in Ending_OldKing_Cutscene:
    /// - Running / Slow Lifeless Walking / Lying-Down Paw Twitching (drives Blender Animator clips)
    /// - Diverse Act 3 crowd reactions: Shocked (select rabbits with "!" recoil), Whispering (pairs leaning & chattering), StunnedLook (glancing nervously)
    /// - Rhythmic wall-banging despair with stone-dust impact bursts
    /// - Frenzied red-eyed chasing & lunging
    /// </summary>
    public class CutsceneRabbitActor : MonoBehaviour
    {
        [Header("Behavior")]
        public RabbitBehaviorMode mode = RabbitBehaviorMode.IdleBreathing;
        public RabbitBehaviorMode reactionModeOnReveal = RabbitBehaviorMode.Shocked;
        public float phaseOffset = 0f;
        public float animSpeedMultiplier = 1f;

        [Header("Act 3 Reactions")]
        public GameObject shockBadge; // only assigned to a subset of shocked rabbits!
        public Transform whisperPartner;

        [Header("Wall Banging")]
        public Vector3 wallImpactDirection = Vector3.forward;
        public float bangFrequency = 1.35f;
        public ParticleSystem wallDustParticles;

        [Header("Lifeless Wander Path")]
        public Vector3 wanderStart;
        public Vector3 wanderEnd;
        public float wanderSpeed = 0.28f;

        [Header("Mad Chase / Flee Loop")]
        public Vector3 chaseCenter;
        public float chaseRadiusX = 2.6f;
        public float chaseRadiusZ = 1.9f;
        public float chaseAngularSpeed = 1.65f;
        public float chaseAngleOffset = 0f;

        private Animator cachedAnimator;
        private Vector3 basePosition;
        private Quaternion baseRotation;
        private Vector3 baseScale;
        private float localTime;
        private float lastBangPhase;

        private void Awake()
        {
            cachedAnimator = GetComponentInChildren<Animator>(true);
            CacheBaseTransform();
            if (shockBadge != null)
                shockBadge.SetActive(false);
        }

        public void CacheBaseTransform()
        {
            basePosition = transform.position;
            baseRotation = transform.rotation;
            baseScale = transform.localScale;
        }

        public void TriggerCrowdReaction()
        {
            SetMode(reactionModeOnReveal, resetTimer: true);
        }

        public void SetMode(RabbitBehaviorMode newMode, bool resetTimer = true)
        {
            mode = newMode;
            if (resetTimer)
                localTime = 0f;

            if (cachedAnimator == null)
                cachedAnimator = GetComponentInChildren<Animator>(true);

            if (cachedAnimator != null)
            {
                bool shouldPlayAnim = (newMode == RabbitBehaviorMode.RunningAlongTrack ||
                                       newMode == RabbitBehaviorMode.MadChaser ||
                                       newMode == RabbitBehaviorMode.MadBitingCloseUp ||
                                       newMode == RabbitBehaviorMode.FleeingVictim ||
                                       newMode == RabbitBehaviorMode.LifelessWander ||
                                       newMode == RabbitBehaviorMode.LifelessLyingTwitch ||
                                       newMode == RabbitBehaviorMode.WallBanging);
                cachedAnimator.speed = shouldPlayAnim ? Mathf.Max(0.35f, animSpeedMultiplier) : 0f;
            }

            if (shockBadge != null)
            {
                shockBadge.SetActive(newMode == RabbitBehaviorMode.Shocked);
            }
        }

        private void Update()
        {
            localTime += Time.deltaTime;
            float t = localTime + phaseOffset;

            switch (mode)
            {
                case RabbitBehaviorMode.IdleBreathing:
                {
                    float breath = Mathf.Sin(t * 2.1f) * 0.018f;
                    transform.localScale = new Vector3(
                        baseScale.x * (1f - breath * 0.4f),
                        baseScale.y * (1f + breath),
                        baseScale.z * (1f + breath * 0.2f));
                    break;
                }

                case RabbitBehaviorMode.RunningAlongTrack:
                {
                    float hop = Mathf.Abs(Mathf.Sin(t * 7.5f * animSpeedMultiplier)) * 0.05f;
                    Vector3 p = transform.position;
                    p.y = basePosition.y + hop;
                    transform.position = p;
                    break;
                }

                case RabbitBehaviorMode.FallenStatic:
                {
                    float fade = Mathf.Clamp01(1f - localTime * 0.28f);
                    float quiver = Mathf.Sin(t * 4.8f) * 0.010f * fade;
                    transform.localScale = baseScale * (1f + quiver);
                    break;
                }

                case RabbitBehaviorMode.Shocked:
                {
                    // Startled recoil jump backward + startled upright tilt + trembling (keeps own fur color!)
                    float jumpT = Mathf.Clamp01(localTime / 0.42f);
                    float jumpArc = Mathf.Sin(jumpT * Mathf.PI) * 0.24f;
                    float stepBack = Mathf.SmoothStep(0f, 0.24f, Mathf.Clamp01(localTime / 0.35f));
                    float shiver = Mathf.Sin(t * 26f) * 0.008f;

                    Vector3 backDir = -(baseRotation * Vector3.forward);
                    transform.position = basePosition + backDir * stepBack + Vector3.up * jumpArc + Vector3.right * shiver;
                    transform.rotation = baseRotation * Quaternion.Euler(-Mathf.Sin(jumpT * Mathf.PI) * 16f, 0f, 0f);

                    if (shockBadge != null)
                    {
                        float pop = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(localTime / 0.22f));
                        shockBadge.transform.localScale = Vector3.one * (0.28f * pop * (1f + Mathf.Sin(t * 8f) * 0.08f));
                        if (Camera.main != null)
                            shockBadge.transform.rotation = Quaternion.LookRotation(shockBadge.transform.position - Camera.main.transform.position, Vector3.up);
                    }
                    break;
                }

                case RabbitBehaviorMode.Whispering:
                {
                    // Turn toward neighboring rabbit, lean in closely, and nod/bob in anxious whispered chatter!
                    float turnU = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(localTime / 0.55f));
                    Quaternion targetRot = baseRotation * Quaternion.Euler(0f, 65f, 0f);
                    Vector3 leanDir = Vector3.zero;

                    if (whisperPartner != null)
                    {
                        Vector3 toPartner = whisperPartner.position - basePosition;
                        toPartner.y = 0f;
                        if (toPartner.sqrMagnitude > 0.001f)
                        {
                            targetRot = Quaternion.LookRotation(toPartner.normalized, Vector3.up);
                            leanDir = toPartner.normalized * 0.14f;
                        }
                    }

                    // Anxious nodding & leaning chatter
                    float chatterNod = Mathf.Sin(t * 11.5f) * 7.5f;
                    float sideTilt = Mathf.Sin(t * 5.2f) * 5.0f;
                    float bob = Mathf.Abs(Mathf.Sin(t * 5.8f)) * 0.025f;

                    transform.position = Vector3.Lerp(basePosition, basePosition + leanDir, turnU) + Vector3.up * bob;
                    transform.rotation = Quaternion.Slerp(baseRotation, targetRot, turnU) * Quaternion.Euler(chatterNod, 0f, sideTilt);
                    break;
                }

                case RabbitBehaviorMode.StunnedLook:
                {
                    // Slowly backs away half a step & glances nervously left-right in disbelief
                    float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(localTime / 0.8f));
                    Vector3 backDir = -(baseRotation * Vector3.forward);
                    float glanceYaw = Mathf.Sin(t * 3.4f) * 24f * u;
                    float freezePitch = -6f * u;

                    transform.position = basePosition + backDir * (0.14f * u);
                    transform.rotation = baseRotation * Quaternion.Euler(freezePitch, glanceYaw, 0f);
                    break;
                }

                case RabbitBehaviorMode.LifelessWander:
                {
                    // Slow, heavy, aimless dragging walk back and forth across the gloomy courtyard
                    float dist = Vector3.Distance(wanderStart, wanderEnd);
                    if (dist > 0.05f)
                    {
                        float cycle = Mathf.PingPong((localTime + phaseOffset) * wanderSpeed, dist) / dist;
                        float nextCycle = Mathf.PingPong((localTime + phaseOffset + 0.05f) * wanderSpeed, dist) / dist;
                        Vector3 cur = Vector3.Lerp(wanderStart, wanderEnd, cycle);
                        Vector3 nxt = Vector3.Lerp(wanderStart, wanderEnd, nextCycle);
                        // Heavy dragging step bob
                        float dragBob = Mathf.Abs(Mathf.Sin(t * 3.2f)) * 0.022f;
                        transform.position = new Vector3(cur.x, basePosition.y + dragBob, cur.z);

                        Vector3 moveDir = nxt - cur;
                        moveDir.y = 0f;
                        if (moveDir.sqrMagnitude > 0.00001f)
                        {
                            Quaternion goal = Quaternion.LookRotation(moveDir.normalized, Vector3.up);
                            transform.rotation = Quaternion.Slerp(transform.rotation, goal, Time.deltaTime * 4f);
                        }
                    }
                    break;
                }

                case RabbitBehaviorMode.LifelessLyingTwitch:
                {
                    // Blender Animator drives weak paw/leg/ear twitching; add subtle exhausted ribcage rise/fall
                    float sigh = Mathf.Sin(t * 1.4f) * 0.015f;
                    transform.localScale = new Vector3(baseScale.x * (1f + sigh), baseScale.y, baseScale.z * (1f + sigh * 0.5f));
                    break;
                }

                case RabbitBehaviorMode.WallBanging:
                {
                    // Blender skeletal Animator (Rabbit_WallBang.fbx) drives the real full-body windup, lunge, slam & recoil!
                    // Trigger stone dust burst right at the impact peak (~52% through the 40-frame loop).
                    float cycle = (cachedAnimator != null && cachedAnimator.runtimeAnimatorController != null)
                        ? (cachedAnimator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1.0f)
                        : ((t * bangFrequency) % 1.0f);

                    if (lastBangPhase < 0.50f && cycle >= 0.50f && wallDustParticles != null)
                        wallDustParticles.Play();
                    lastBangPhase = cycle;
                    break;
                }

                case RabbitBehaviorMode.MadBitingCloseUp:
                {
                    // Blender skeletal Animator (Rabbit_Mad_Bite.fbx) drives jaw snapping, pinned ears, and forward lunges.
                    // Add subtle feral micro-tremor so the close-up feels tense and unhinged.
                    float tremor = Mathf.Sin(t * 34f) * 0.004f;
                    transform.position = basePosition + (baseRotation * Vector3.right) * tremor;
                    break;
                }

                case RabbitBehaviorMode.MadChaser:
                case RabbitBehaviorMode.FleeingVictim:
                {
                    float ang = chaseAngleOffset + localTime * chaseAngularSpeed;
                    float nextAng = ang + 0.08f;

                    Vector3 cur = EvalChasePoint(ang);
                    Vector3 nxt = EvalChasePoint(nextAng);

                    float hopRate = (mode == RabbitBehaviorMode.MadChaser) ? 14f : 12.5f;
                    float hopH = Mathf.Abs(Mathf.Sin(t * hopRate)) * ((mode == RabbitBehaviorMode.MadChaser) ? 0.16f : 0.12f);

                    float lungePitch = 0f;
                    if (mode == RabbitBehaviorMode.MadChaser)
                    {
                        float lungePulse = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 3.2f)), 4f);
                        hopH += lungePulse * 0.14f;
                        lungePitch = lungePulse * 18f;
                    }

                    transform.position = new Vector3(cur.x, basePosition.y + hopH, cur.z);
                    Vector3 moveDir = nxt - cur;
                    moveDir.y = 0f;
                    if (moveDir.sqrMagnitude > 0.0001f)
                        transform.rotation = Quaternion.LookRotation(moveDir.normalized, Vector3.up) * Quaternion.Euler(lungePitch, 0f, 0f);
                    break;
                }
            }
        }

        private Vector3 EvalChasePoint(float a)
        {
            float x = chaseCenter.x + Mathf.Cos(a) * chaseRadiusX;
            float z = chaseCenter.z + Mathf.Sin(a) * chaseRadiusZ + Mathf.Sin(a * 2f) * (chaseRadiusZ * 0.25f);
            return new Vector3(x, basePosition.y, z);
        }
    }
}
