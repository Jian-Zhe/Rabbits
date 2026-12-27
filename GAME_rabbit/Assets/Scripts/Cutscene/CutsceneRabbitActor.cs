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
        FleeingVictim,
        MadPounceAttacker,
        StrugglingVictimBellyUp,
        CrowdThinking,
        CrowdCrying,
        CrowdAngry,
        CrowdTeary,
        CrowdSinister,
        KingSighHeadShake
    }

    /// <summary>
    /// Controls expressive acting behaviors for every rabbit in Ending_OldKing_Cutscene:
    /// - Running / Slow Lifeless Walking / Lying-Down Paw Twitching (drives Blender Animator clips + Terrain height snapping)
    /// - Diverse Act 3 crowd reactions: Shocked (select rabbits with "!" recoil), Whispering (pairs leaning & chattering), StunnedLook
    /// - Rhythmic rock/wall-banging despair with stone-dust impact bursts
    /// - Frenzied red-eyed chasing & dramatic clip-free Pounce Attack + Belly-Up 4-Legs-In-Air Struggling Victim!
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

        [Header("Wall / Rock Banging")]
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

        [Header("Mad Pounce & Belly-Up Struggle Sequence")]
        public Vector3 pounceStartPos;
        public Vector3 pounceTargetPos;
        public float pounceCatchTime = 3.2f;
        public float pounceDuration = 0.48f;
        public float pounceTopClearanceY = 0.29f;   // Keeps attacker cleanly ABOVE belly-up victim with ZERO clipping!
        public float victimBellyUpHeightY = 0.24f;  // Keeps rolled-over victim's back resting cleanly ON TOP of grass!

        private Animator cachedAnimator;
        private Vector3 basePosition;
        private Quaternion baseRotation;
        private Vector3 baseScale;
        private float localTime;
        private float lastBangPhase;

        // Cached skeletal bones for expressive LateUpdate overlays (belly-up kicking struggle & on-top pounce biting!)
        private Transform spine1Bone;
        private Transform chestBone;
        private Transform neckBone;
        private Transform headBone;
        private Transform earLBone;
        private Transform earRBone;
        private Transform frontRumpL;
        private Transform frontHipL;
        private Transform frontKneeL;
        private Transform frontRumpR;
        private Transform frontHipR;
        private Transform frontKneeR;
        private Transform backHipL;
        private Transform backKneeL;
        private Transform backAnkleL;
        private Transform backHipR;
        private Transform backKneeR;
        private Transform backAnkleR;
        private bool bonesCached;

        private float pounceAttackWeight;
        private float pounceChaseHeadLockWeight;
        private float pounceAttackTime;
        private float struggleBellyUpWeight;

        // Cached rest local rotations so bone overlays on non-animated crowd rigs never accumulate across frames
        private Quaternion restSpine1Rot, restChestRot, restNeckRot, restHeadRot, restEarLRot, restEarRRot, restFrontRumpLRot, restFrontRumpRRot;
        private bool hasRestBoneRots;
        private ParticleSystem sighMistParticles;
        private bool sighPuffPlayed;

        private void Awake()
        {
            cachedAnimator = GetComponentInChildren<Animator>(true);
            CacheBones();
            CacheBaseTransform();
            if (shockBadge != null)
                shockBadge.SetActive(false);
        }

        private void CacheBones()
        {
            if (bonesCached) return;
            bonesCached = true;
            foreach (Transform tr in GetComponentsInChildren<Transform>(true))
            {
                string n = tr.name;
                if (n == "Spine1_M_011") spine1Bone = tr;
                else if (n == "Chest_M_013") chestBone = tr;
                else if (n == "Neck_M_019") neckBone = tr;
                else if (n == "Head_M_020") headBone = tr;
                else if (n == "Ear_L_028") earLBone = tr;
                else if (n == "Ear_R_023") earRBone = tr;
                else if (n == "frontRump_L_032") frontRumpL = tr;
                else if (n == "frontHip_L_033") frontHipL = tr;
                else if (n == "frontKnee_L_034") frontKneeL = tr;
                else if (n == "frontRump_R_014") frontRumpR = tr;
                else if (n == "frontHip_R_015") frontHipR = tr;
                else if (n == "frontKnee_R_00") frontKneeR = tr;
                else if (n == "backHip_L_038") backHipL = tr;
                else if (n == "backKnee_L_039") backKneeL = tr;
                else if (n == "backAnkle_L_040") backAnkleL = tr;
                else if (n == "backHip_R_03") backHipR = tr;
                else if (n == "backKnee_R_04") backKneeR = tr;
                else if (n == "backAnkle_R_05") backAnkleR = tr;
            }
            if (spine1Bone != null) restSpine1Rot = spine1Bone.localRotation;
            if (chestBone != null) restChestRot = chestBone.localRotation;
            if (neckBone != null) restNeckRot = neckBone.localRotation;
            if (headBone != null) restHeadRot = headBone.localRotation;
            if (earLBone != null) restEarLRot = earLBone.localRotation;
            if (earRBone != null) restEarRRot = earRBone.localRotation;
            if (frontRumpL != null) restFrontRumpLRot = frontRumpL.localRotation;
            if (frontRumpR != null) restFrontRumpRRot = frontRumpR.localRotation;
            hasRestBoneRots = true;
        }

        private void RestoreCrowdUpperBodyRestPose()
        {
            if (!hasRestBoneRots) return;
            if (spine1Bone != null) spine1Bone.localRotation = restSpine1Rot;
            if (chestBone != null) chestBone.localRotation = restChestRot;
            if (neckBone != null) neckBone.localRotation = restNeckRot;
            if (headBone != null) headBone.localRotation = restHeadRot;
            if (earLBone != null) earLBone.localRotation = restEarLRot;
            if (earRBone != null) earRBone.localRotation = restEarRRot;
            if (frontRumpL != null) frontRumpL.localRotation = restFrontRumpLRot;
            if (frontRumpR != null) frontRumpR.localRotation = restFrontRumpRRot;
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
            {
                localTime = 0f;
                pounceAttackWeight = 0f;
                pounceChaseHeadLockWeight = 0f;
                pounceAttackTime = 0f;
                struggleBellyUpWeight = 0f;
                sighPuffPlayed = false;
            }

            if (cachedAnimator == null)
                cachedAnimator = GetComponentInChildren<Animator>(true);
            if (!bonesCached)
                CacheBones();

            if (cachedAnimator != null)
            {
                bool shouldPlayAnim = (newMode == RabbitBehaviorMode.RunningAlongTrack ||
                                       newMode == RabbitBehaviorMode.MadChaser ||
                                       newMode == RabbitBehaviorMode.MadBitingCloseUp ||
                                       newMode == RabbitBehaviorMode.FleeingVictim ||
                                       newMode == RabbitBehaviorMode.LifelessWander ||
                                       newMode == RabbitBehaviorMode.LifelessLyingTwitch ||
                                       newMode == RabbitBehaviorMode.WallBanging ||
                                       newMode == RabbitBehaviorMode.MadPounceAttacker ||
                                       newMode == RabbitBehaviorMode.StrugglingVictimBellyUp);
                cachedAnimator.speed = shouldPlayAnim ? Mathf.Max(0.35f, animSpeedMultiplier) : 0f;
            }

            if (shockBadge != null)
            {
                // Replaced by Act 3 emoji speech bubbles in EndingCutsceneDirector
                shockBadge.SetActive(false);
            }
        }

        public void SetExternalLocalTime(float t)
        {
            localTime = Mathf.Max(0f, t);
            EvaluatePose();
        }

        private void Update()
        {
            localTime += Time.deltaTime;
            EvaluatePose();
        }

        private void EvaluatePose()
        {
            float t = localTime + phaseOffset;
            pounceAttackWeight = 0f;
            pounceChaseHeadLockWeight = 0f;
            struggleBellyUpWeight = 0f;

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
                    // Gentle natural running bounce (scaled down smoothly with animSpeedMultiplier so slowing down never bobs unnaturally!)
                    float spd = Mathf.Clamp01(animSpeedMultiplier);
                    float hop = Mathf.Abs(Mathf.Sin(t * 7.2f)) * 0.032f * spd;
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
                    float jumpT = Mathf.Clamp01(localTime / 0.42f);
                    float jumpArc = Mathf.Sin(jumpT * Mathf.PI) * 0.24f;
                    float stepBack = Mathf.SmoothStep(0f, 0.24f, Mathf.Clamp01(localTime / 0.35f));
                    float shiver = Mathf.Sin(t * 26f) * 0.008f;

                    Vector3 backDir = -(baseRotation * Vector3.forward);
                    Vector3 targetXZ = basePosition + backDir * stepBack + Vector3.right * shiver;
                    float groundY = SampleGroundY(targetXZ.x, targetXZ.z, basePosition.y);
                    transform.position = new Vector3(targetXZ.x, groundY + jumpArc, targetXZ.z);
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
                    // Smoothly turn once toward neighbor (NO rigid whole-body rocking!); skeletal bones drive expressive whispering!
                    float turnU = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(localTime / 0.55f));
                    Quaternion targetRot = baseRotation * Quaternion.Euler(0f, 55f, 0f);
                    Vector3 leanDir = Vector3.zero;

                    if (whisperPartner != null)
                    {
                        Vector3 toPartner = whisperPartner.position - basePosition;
                        toPartner.y = 0f;
                        if (toPartner.sqrMagnitude > 0.001f)
                        {
                            targetRot = Quaternion.LookRotation(toPartner.normalized, Vector3.up);
                            leanDir = toPartner.normalized * 0.12f;
                        }
                    }

                    Vector3 xz = Vector3.Lerp(basePosition, basePosition + leanDir, turnU);
                    float groundY = SampleGroundY(xz.x, xz.z, basePosition.y);
                    transform.position = new Vector3(xz.x, groundY, xz.z);
                    transform.rotation = Quaternion.Slerp(baseRotation, targetRot, turnU);
                    break;
                }

                case RabbitBehaviorMode.StunnedLook:
                {
                    // Keep body grounded & steady (NO whole-body left-right swaying!); LateUpdate drives expressive disbelief head-shake!
                    float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(localTime / 0.65f));
                    Vector3 backDir = -(baseRotation * Vector3.forward);
                    Vector3 xz = basePosition + backDir * (0.10f * u);
                    float groundY = SampleGroundY(xz.x, xz.z, basePosition.y);
                    transform.position = new Vector3(xz.x, groundY, xz.z);
                    transform.rotation = baseRotation;
                    break;
                }

                case RabbitBehaviorMode.CrowdThinking:
                {
                    // Calm, pensive stance (NO startle jump or jitter!) — stays grounded with gentle breathing
                    float breath = Mathf.Sin(t * 1.8f) * 0.012f;
                    transform.position = basePosition;
                    transform.rotation = baseRotation;
                    transform.localScale = new Vector3(baseScale.x, baseScale.y * (1f + breath), baseScale.z);
                    break;
                }

                case RabbitBehaviorMode.CrowdCrying:
                {
                    // Sorrowful slumped sobbing (NO startle jump or surprised jitter!) — slow rhythmic crying heave
                    float settle = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(localTime / 0.55f));
                    float sob = Mathf.Sin(t * 4.2f);
                    float heave = Mathf.Max(0f, sob) * 0.032f * settle;
                    transform.position = basePosition;
                    transform.rotation = baseRotation * Quaternion.Euler(5f * settle + heave * 55f, 0f, Mathf.Sin(t * 2.1f) * 2.5f * settle);
                    transform.localScale = new Vector3(
                        baseScale.x * (1f + heave * 0.35f),
                        baseScale.y * (1f - 0.045f * settle - heave * 0.65f),
                        baseScale.z * (1f + heave * 0.25f));
                    break;
                }

                case RabbitBehaviorMode.CrowdAngry:
                {
                    // Aggressive leaning & rhythmic angry stomping (NO startle jump or surprised jitter!)
                    float settle = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(localTime / 0.38f));
                    float stompCycle = Mathf.Repeat(localTime * 1.45f + phaseOffset * 0.2f, 1f);
                    float stompPunch = stompCycle < 0.28f ? Mathf.Sin((stompCycle / 0.28f) * Mathf.PI) : 0f;
                    Vector3 fwd = baseRotation * Vector3.forward;
                    Vector3 xz = basePosition + fwd * (0.10f * settle + stompPunch * 0.03f);
                    float groundY = SampleGroundY(xz.x, xz.z, basePosition.y);
                    transform.position = new Vector3(xz.x, groundY + stompPunch * 0.035f, xz.z);
                    transform.rotation = baseRotation * Quaternion.Euler(9f * settle + stompPunch * 7f, 0f, 0f);
                    transform.localScale = new Vector3(
                        baseScale.x * (1f + 0.04f * settle),
                        baseScale.y * (1f - stompPunch * 0.05f),
                        baseScale.z * (1f + 0.03f * settle));
                    break;
                }

                case RabbitBehaviorMode.CrowdTeary:
                {
                    // Grounded sympathetic posture (NO body swaying — head & ears express gentle emotion in LateUpdate!)
                    float breath = Mathf.Sin(t * 2.2f) * 0.015f;
                    transform.position = basePosition;
                    transform.rotation = baseRotation;
                    transform.localScale = new Vector3(baseScale.x, baseScale.y * (1f + breath), baseScale.z);
                    break;
                }

                case RabbitBehaviorMode.CrowdSinister:
                {
                    // Low sly crouch leaning slightly forward with slow scheming head turn
                    float settle = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(localTime / 0.6f));
                    Vector3 fwd = baseRotation * Vector3.forward;
                    Vector3 xz = basePosition + fwd * (0.08f * settle);
                    float groundY = SampleGroundY(xz.x, xz.z, basePosition.y);
                    transform.position = new Vector3(xz.x, groundY, xz.z);
                    transform.rotation = baseRotation * Quaternion.Euler(6f * settle, Mathf.Sin(t * 1.35f) * 10f * settle, 0f);
                    transform.localScale = new Vector3(baseScale.x, baseScale.y * (1f - 0.04f * settle), baseScale.z);
                    break;
                }

                case RabbitBehaviorMode.KingSighHeadShake:
                {
                    // Deep sorrowful inhale (0..0.55s) -> heavy exhale/sigh slump (0.55..1.55s) -> slow resigned head-shake (1.55..4.1s)
                    float inhale = Mathf.Sin(Mathf.Clamp01(localTime / 0.55f) * Mathf.PI);
                    float slump = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((localTime - 0.45f) / 0.95f));
                    transform.position = basePosition;
                    transform.rotation = baseRotation;
                    transform.localScale = new Vector3(
                        baseScale.x * (1f + inhale * 0.025f - slump * 0.015f),
                        baseScale.y * (1f + inhale * 0.045f - slump * 0.035f),
                        baseScale.z * (1f + inhale * 0.020f));

                    if (!sighPuffPlayed && localTime >= 0.52f)
                    {
                        sighPuffPlayed = true;
                        TriggerSighMist();
                    }
                    break;
                }

                case RabbitBehaviorMode.LifelessWander:
                {
                    float dist = Vector3.Distance(wanderStart, wanderEnd);
                    if (dist > 0.05f)
                    {
                        float cycle = Mathf.PingPong((localTime + phaseOffset) * wanderSpeed, dist) / dist;
                        float nextCycle = Mathf.PingPong((localTime + phaseOffset + 0.05f) * wanderSpeed, dist) / dist;
                        Vector3 cur = Vector3.Lerp(wanderStart, wanderEnd, cycle);
                        Vector3 nxt = Vector3.Lerp(wanderStart, wanderEnd, nextCycle);
                        float dragBob = Mathf.Abs(Mathf.Sin(t * 3.2f)) * 0.020f;
                        float groundY = SampleGroundY(cur.x, cur.z, basePosition.y);
                        transform.position = new Vector3(cur.x, groundY + dragBob, cur.z);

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
                    float sigh = Mathf.Sin(t * 1.4f) * 0.015f;
                    transform.localScale = new Vector3(baseScale.x * (1f + sigh), baseScale.y, baseScale.z * (1f + sigh * 0.5f));
                    break;
                }

                case RabbitBehaviorMode.WallBanging:
                {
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

                    float groundY = SampleGroundY(cur.x, cur.z, basePosition.y);
                    transform.position = new Vector3(cur.x, groundY + hopH, cur.z);
                    Vector3 moveDir = nxt - cur;
                    moveDir.y = 0f;
                    if (moveDir.sqrMagnitude > 0.0001f)
                        transform.rotation = Quaternion.LookRotation(moveDir.normalized, Vector3.up) * Quaternion.Euler(lungePitch, 0f, 0f);
                    break;
                }

                case RabbitBehaviorMode.StrugglingVictimBellyUp:
                {
                    // Phase 1: Desperately fleeing toward pounceTargetPos
                    // Phase 2: Caught -> tumbles smoothly onto its back (roll = 180°) cleanly ON TOP of the grass
                    // Phase 3: Belly-up with all 4 legs kicking frantically in the air ("四腳朝天掙扎")!
                    Vector3 runVec = pounceTargetPos - pounceStartPos;
                    runVec.y = 0f;
                    Vector3 runDir = runVec.sqrMagnitude > 0.001f ? runVec.normalized : Vector3.right;
                    Quaternion runRot = Quaternion.LookRotation(runDir, Vector3.up);

                    float flipStart = pounceCatchTime + 0.10f;
                    float flipDur = 0.42f;

                    if (localTime < flipStart)
                    {
                        float u = Mathf.Clamp01(localTime / Mathf.Max(0.01f, flipStart));
                        float ease = 1f - Mathf.Pow(1f - u, 1.35f);
                        Vector3 pos = Vector3.Lerp(pounceStartPos, pounceTargetPos, ease);
                        float hop = Mathf.Abs(Mathf.Sin(t * 13.5f)) * 0.11f * (1f - Mathf.Clamp01((u - 0.85f) / 0.15f));
                        float gy = SampleGroundY(pos.x, pos.z, pounceTargetPos.y);
                        transform.position = new Vector3(pos.x, gy + hop, pos.z);
                        float panicSwerve = Mathf.Sin(t * 7.5f) * 10f * (1f - u);
                        transform.rotation = runRot * Quaternion.Euler(0f, panicSwerve, 0f);
                        if (cachedAnimator != null) cachedAnimator.speed = 1.35f;
                    }
                    else
                    {
                        float fu = Mathf.Clamp01((localTime - flipStart) / flipDur);
                        float rollU = fu * fu * (3f - 2f * fu);
                        struggleBellyUpWeight = rollU;

                        float gy = SampleGroundY(pounceTargetPos.x, pounceTargetPos.z, pounceTargetPos.y);
                        // Slight panicked squirming on the grass while rolled belly-up (back stays cleanly ON TOP of grass!)
                        float squirm = Mathf.Sin((localTime - flipStart) * 14f) * 6.5f * rollU;
                        float yawSquirm = Mathf.Sin((localTime - flipStart) * 9.5f) * 5.0f * rollU;
                        // Roll smoothly to 180° (belly facing straight up!) and lift pivot to victimBellyUpHeightY so back sits flush on grass!
                        float liftY = Mathf.Lerp(0.01f, victimBellyUpHeightY, rollU) + Mathf.Sin(rollU * Mathf.PI) * 0.08f;
                        transform.position = new Vector3(pounceTargetPos.x, gy + liftY, pounceTargetPos.z);
                        transform.rotation = runRot * Quaternion.Euler(0f, 15f * rollU + yawSquirm, 180f * rollU + squirm);

                        // Freeze running Animator once flipped so LateUpdate drives clean, vigorous 4-legs-in-air kicking!
                        if (cachedAnimator != null)
                            cachedAnimator.speed = Mathf.Lerp(1.0f, 0.08f, rollU);
                    }
                    break;
                }

                case RabbitBehaviorMode.MadPounceAttacker:
                {
                    // Phase 1: Frenzied sprint chasing the fleeing victim
                    // Phase 2: Dynamic predator leap/pounce onto the victim
                    // Phase 3: Perched CLEANLY ON TOP of victim (exact vertical clearance -> ZERO clipping!), lunging down to bite!
                    Vector3 runVec = pounceTargetPos - pounceStartPos;
                    runVec.y = 0f;
                    Vector3 runDir = runVec.sqrMagnitude > 0.001f ? runVec.normalized : Vector3.right;
                    Quaternion runRot = Quaternion.LookRotation(runDir, Vector3.up);

                    float landTime = pounceCatchTime + pounceDuration;
                    // Position attacker slightly behind-and-centered over victim's upper torso so jaws align cleanly above chest/neck without intersecting!
                    Vector3 attackPerchXZ = pounceTargetPos - runDir * 0.16f;
                    float targetGroundY = SampleGroundY(attackPerchXZ.x, attackPerchXZ.z, pounceTargetPos.y);

                    if (localTime < pounceCatchTime)
                    {
                        float u = Mathf.Clamp01(localTime / Mathf.Max(0.01f, pounceCatchTime));
                        // Normal, focused straight-ahead sprint (head held straight, NO attacking or shaking while running!)
                        Vector3 leapTakeoff = Vector3.Lerp(pounceStartPos, attackPerchXZ, 0.72f);
                        Vector3 pos = Vector3.Lerp(pounceStartPos, leapTakeoff, u);
                        float hop = Mathf.Abs(Mathf.Sin(t * 11.0f)) * 0.035f;
                        float gy = SampleGroundY(pos.x, pos.z, pounceTargetPos.y);
                        transform.position = new Vector3(pos.x, gy + hop, pos.z);
                        transform.rotation = runRot * Quaternion.Euler(3f, 0f, 0f);
                        pounceChaseHeadLockWeight = 1f;
                        if (cachedAnimator != null) cachedAnimator.speed = 1.35f;
                    }
                    else if (localTime < landTime)
                    {
                        // Predator leap arc cleanly onto the top of the victim!
                        float lu = Mathf.Clamp01((localTime - pounceCatchTime) / Mathf.Max(0.01f, pounceDuration));
                        float eu = lu * lu * (3f - 2f * lu);
                        Vector3 leapTakeoff = Vector3.Lerp(pounceStartPos, attackPerchXZ, 0.72f);
                        Vector3 pos = Vector3.Lerp(leapTakeoff, attackPerchXZ, eu);
                        float startGy = SampleGroundY(leapTakeoff.x, leapTakeoff.z, targetGroundY);
                        float baseY = Mathf.Lerp(startGy, targetGroundY + pounceTopClearanceY, eu);
                        float arcY = 4f * lu * (1f - lu) * 0.44f;
                        transform.position = new Vector3(pos.x, baseY + arcY, pos.z);
                        float pitch = Mathf.Lerp(-20f, 16f, eu);
                        transform.rotation = runRot * Quaternion.Euler(pitch, 0f, 0f);
                        pounceChaseHeadLockWeight = 1f - eu;
                        pounceAttackWeight = eu * 0.55f;
                        pounceAttackTime = 0f;
                        if (cachedAnimator != null) cachedAnimator.speed = 1.10f;
                    }
                    else
                    {
                        // Perched cleanly ON TOP of struggling victim — deliberate bite strikes with clear pauses & slower head turn!
                        float at = localTime - landTime;
                        pounceAttackTime = at;
                        pounceAttackWeight = Mathf.Lerp(0.55f, 1.0f, Mathf.Clamp01(at / 0.25f));

                        // 1.15s bite rhythm: 0.0..0.32s decisive strike, 0.32..1.15s tense pause before next bite
                        float biteCycle = Mathf.Repeat(at, 1.15f);
                        float biteStrike = biteCycle < 0.32f ? Mathf.Sin((biteCycle / 0.32f) * Mathf.PI) : 0f;
                        float lungeDip = biteStrike * 0.024f;

                        transform.position = new Vector3(
                            attackPerchXZ.x,
                            targetGroundY + pounceTopClearanceY - lungeDip,
                            attackPerchXZ.z);

                        float attackPitch = 14f + biteStrike * 10f;
                        float slowHeadYaw = Mathf.Sin(at * 3.2f) * 5.0f;
                        transform.rotation = runRot * Quaternion.Euler(attackPitch, slowHeadYaw, Mathf.Sin(at * 2.6f) * 2.2f);

                        if (cachedAnimator != null) cachedAnimator.speed = 0.12f;
                    }
                    break;
                }
            }
        }

        private void LateUpdate()
        {
            if (struggleBellyUpWeight > 0.01f)
            {
                ApplyBellyUpStruggleBones(struggleBellyUpWeight, localTime + phaseOffset);
            }
            else if (pounceChaseHeadLockWeight > 0.01f || pounceAttackWeight > 0.01f)
            {
                if (pounceChaseHeadLockWeight > 0.01f && hasRestBoneRots)
                {
                    // Keep neck & head aligned cleanly straight ahead while running/chasing!
                    if (neckBone != null) neckBone.localRotation = Quaternion.Slerp(neckBone.localRotation, restNeckRot, pounceChaseHeadLockWeight);
                    if (headBone != null) headBone.localRotation = Quaternion.Slerp(headBone.localRotation, restHeadRot, pounceChaseHeadLockWeight);
                }
                if (pounceAttackWeight > 0.01f)
                {
                    ApplyPounceAttackBones(pounceAttackWeight, pounceAttackTime);
                }
            }
            else if (mode == RabbitBehaviorMode.Shocked ||
                     mode == RabbitBehaviorMode.Whispering ||
                     mode == RabbitBehaviorMode.StunnedLook ||
                     mode == RabbitBehaviorMode.CrowdThinking ||
                     mode == RabbitBehaviorMode.CrowdCrying ||
                     mode == RabbitBehaviorMode.CrowdAngry ||
                     mode == RabbitBehaviorMode.CrowdTeary ||
                     mode == RabbitBehaviorMode.CrowdSinister ||
                     mode == RabbitBehaviorMode.KingSighHeadShake)
            {
                ApplyCrowdEmotionBones();
            }
        }

        private void ApplyCrowdEmotionBones()
        {
            if (!hasRestBoneRots) return;
            RestoreCrowdUpperBodyRestPose();

            Vector3 rAxis = transform.right;
            Vector3 fAxis = transform.forward;
            Vector3 uAxis = transform.up;
            float t = localTime + phaseOffset;

            if (mode == RabbitBehaviorMode.Shocked)
            {
                // Detailed skeletal alarm: ears flare up & paws tuck during startle hop, then crouched tremble & nervous head darts!
                float jumpT = Mathf.Clamp01(localTime / 0.42f);
                float airPeak = Mathf.Sin(jumpT * Mathf.PI);
                float postW = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((localTime - 0.35f) / 0.35f));
                float earTremble = Mathf.Sin(t * 24f) * 6f * postW;
                float nervousGlance = Mathf.Sin(t * 4.8f) * 14f * postW;

                RotateBoneWorld(chestBone, rAxis, -10f * airPeak + 8f * postW);
                RotateBoneWorld(neckBone, rAxis, -12f * airPeak + 5f * postW);
                RotateBoneWorld(neckBone, uAxis, nervousGlance * 0.4f);
                RotateBoneWorld(headBone, rAxis, -10f * airPeak + 4f * postW);
                RotateBoneWorld(headBone, uAxis, nervousGlance * 0.6f);

                // Ears shoot straight up in alarm on hop, then pin back trembling in fear
                RotateBoneWorld(earLBone, rAxis, -18f * airPeak + (30f + earTremble) * postW);
                RotateBoneWorld(earRBone, rAxis, -18f * airPeak + (30f - earTremble) * postW);
                RotateBoneWorld(earLBone, fAxis, -14f * airPeak);
                RotateBoneWorld(earRBone, fAxis, 14f * airPeak);

                // Front paws tuck up during hop, then brace tensely with shiver
                RotateBoneWorld(frontRumpL, rAxis, -34f * airPeak - Mathf.Abs(Mathf.Sin(t * 18f)) * 6f * postW);
                RotateBoneWorld(frontRumpR, rAxis, -34f * airPeak - Mathf.Abs(Mathf.Sin(t * 18f + 1.2f)) * 6f * postW);
            }
            else if (mode == RabbitBehaviorMode.Whispering)
            {
                // Expressive skeletal whispering: lean neck in, lively murmuring nods, ears swiveling, subtle paw gesture!
                float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(localTime / 0.45f));
                float talkNod = Mathf.Sin(t * 9.5f) * 9f * w;
                float talkTilt = Mathf.Sin(t * 4.2f) * 7f * w;
                float earTwitch = Mathf.Sin(t * 6.5f) * 8f * w;
                float pawGesture = Mathf.Max(0f, Mathf.Sin(t * 5.2f)) * 22f * w;

                RotateBoneWorld(chestBone, rAxis, 8f * w);
                RotateBoneWorld(neckBone, rAxis, (9f + talkNod * 0.4f) * w);
                RotateBoneWorld(headBone, rAxis, (6f + talkNod * 0.6f) * w);
                RotateBoneWorld(headBone, fAxis, talkTilt);
                RotateBoneWorld(earLBone, rAxis, (12f + earTwitch) * w);
                RotateBoneWorld(earRBone, rAxis, (12f - earTwitch) * w);
                RotateBoneWorld(frontRumpL, rAxis, -pawGesture);
            }
            else if (mode == RabbitBehaviorMode.StunnedLook)
            {
                // Genuine skeletal disbelief head-shake (replacing rigid whole-body left-right swaying!)
                float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(localTime / 0.45f));
                // Smooth rhythmic head-shake bursts with brief pauses so it feels natural & alive
                float burst = Mathf.Clamp01(Mathf.Sin(t * 1.15f) * 0.65f + 0.55f);
                float shakeYaw = Mathf.Sin(t * 5.6f) * 24f * w * burst;
                float earLag = Mathf.Sin(t * 5.6f - 0.55f) * 14f * w * burst;

                RotateBoneWorld(chestBone, rAxis, 5f * w);
                RotateBoneWorld(neckBone, rAxis, 6f * w);
                RotateBoneWorld(neckBone, uAxis, shakeYaw * 0.42f);
                RotateBoneWorld(headBone, rAxis, 8f * w);
                RotateBoneWorld(headBone, uAxis, shakeYaw * 0.58f);
                RotateBoneWorld(headBone, fAxis, -shakeYaw * 0.14f);

                // Ears droop slightly in disbelief and sway with soft secondary lag
                RotateBoneWorld(earLBone, rAxis, 20f * w);
                RotateBoneWorld(earRBone, rAxis, 20f * w);
                RotateBoneWorld(earLBone, fAxis, -8f * w + earLag);
                RotateBoneWorld(earRBone, fAxis, 8f * w + earLag);
            }
            else if (mode == RabbitBehaviorMode.CrowdThinking)
            {
                // Single smooth head-tilt that holds pensively + subtle contemplative ear flick & slight paw lift!
                float tilt = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(localTime / 0.52f));
                float earFlick = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 1.9f)), 6f) * 12f * tilt;
                RotateBoneWorld(neckBone, fAxis, 10f * tilt);
                RotateBoneWorld(headBone, fAxis, 16f * tilt);
                RotateBoneWorld(headBone, rAxis, -5f * tilt);
                RotateBoneWorld(earLBone, fAxis, 10f * tilt);
                RotateBoneWorld(earRBone, rAxis, -8f * tilt - earFlick);
                RotateBoneWorld(frontRumpL, rAxis, -14f * tilt);
            }
            else if (mode == RabbitBehaviorMode.CrowdCrying)
            {
                // Head bowed down, ears drooping & quivering, rhythmic sobbing nods + front paws tucked near face!
                float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(localTime / 0.55f));
                float sob = Mathf.Max(0f, Mathf.Sin(t * 4.2f)) * w;
                float wipe = Mathf.Sin(t * 4.2f + 0.6f) * 8f * w;
                RotateBoneWorld(chestBone, rAxis, (8f + sob * 5f) * w);
                RotateBoneWorld(neckBone, rAxis, (12f + sob * 6f) * w);
                RotateBoneWorld(headBone, rAxis, (16f + sob * 8f) * w);
                RotateBoneWorld(headBone, fAxis, Mathf.Sin(t * 2.1f) * 5f * w);
                RotateBoneWorld(earLBone, rAxis, (34f + sob * 6f) * w);
                RotateBoneWorld(earRBone, rAxis, (34f + sob * 6f) * w);
                RotateBoneWorld(earLBone, fAxis, -14f * w);
                RotateBoneWorld(earRBone, fAxis, 14f * w);
                RotateBoneWorld(frontRumpL, rAxis, (-22f - wipe) * w);
                RotateBoneWorld(frontRumpR, rAxis, (-22f + wipe * 0.6f) * w);
            }
            else if (mode == RabbitBehaviorMode.CrowdAngry)
            {
                // Tense forward glare, ears pinned sharply back, alternating left/right angry paw stomps & head thrust!
                float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(localTime / 0.38f));
                float stompCycle = Mathf.Repeat(localTime * 1.45f + phaseOffset * 0.2f, 1f);
                float stomp = stompCycle < 0.28f ? Mathf.Sin((stompCycle / 0.28f) * Mathf.PI) : 0f;
                float altCycle = Mathf.Repeat(localTime * 1.45f + phaseOffset * 0.2f + 0.5f, 1f);
                float altStomp = altCycle < 0.28f ? Mathf.Sin((altCycle / 0.28f) * Mathf.PI) : 0f;

                RotateBoneWorld(chestBone, rAxis, (10f + stomp * 7f) * w);
                RotateBoneWorld(neckBone, rAxis, (8f + stomp * 9f) * w);
                RotateBoneWorld(headBone, rAxis, (-6f + stomp * 12f) * w);
                RotateBoneWorld(headBone, uAxis, Mathf.Sin(t * 3.8f) * 6f * w);
                RotateBoneWorld(earLBone, rAxis, 46f * w);
                RotateBoneWorld(earRBone, rAxis, 46f * w);
                RotateBoneWorld(frontRumpL, rAxis, -30f * stomp * w);
                RotateBoneWorld(frontRumpR, rAxis, -26f * altStomp * w);
            }
            else if (mode == RabbitBehaviorMode.CrowdTeary)
            {
                // Gentle upward gaze with soft sympathetic head tilt, subtle nod & quivering drooped ears
                float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(localTime / 0.65f));
                float nod = Mathf.Sin(t * 2.4f) * 4.5f * w;
                RotateBoneWorld(neckBone, rAxis, (-7f + nod * 0.4f) * w);
                RotateBoneWorld(headBone, rAxis, (-9f + nod * 0.6f) * w);
                RotateBoneWorld(headBone, fAxis, 7f * w + Mathf.Sin(t * 1.8f) * 4f * w);
                RotateBoneWorld(earLBone, rAxis, (18f + Mathf.Sin(t * 3.0f) * 4f) * w);
                RotateBoneWorld(earRBone, rAxis, (18f - Mathf.Sin(t * 3.0f) * 4f) * w);
            }
            else if (mode == RabbitBehaviorMode.CrowdSinister)
            {
                // Sly lowered brow, slow scheming side-to-side glance, perked twitching ears & tense low crouch
                float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(localTime / 0.6f));
                float glance = Mathf.Sin(t * 1.35f) * 18f * w;
                float earPerk = Mathf.Sin(t * 2.7f) * 5f * w;
                RotateBoneWorld(chestBone, rAxis, 8f * w);
                RotateBoneWorld(neckBone, uAxis, glance * 0.45f);
                RotateBoneWorld(headBone, uAxis, glance * 0.55f);
                RotateBoneWorld(headBone, rAxis, 9f * w);
                RotateBoneWorld(earLBone, rAxis, (-12f + earPerk) * w);
                RotateBoneWorld(earRBone, rAxis, (-12f - earPerk) * w);
                RotateBoneWorld(frontRumpL, rAxis, 10f * w);
                RotateBoneWorld(frontRumpR, rAxis, 10f * w);
            }
            else if (mode == RabbitBehaviorMode.KingSighHeadShake)
            {
                // Phase 1 (0..0.55s): subtle weary inhale lift; Phase 2 (0.45..1.45s): heavy sigh bow + drooping ears
                float inhale = Mathf.Sin(Mathf.Clamp01(localTime / 0.55f) * Mathf.PI);
                float slump = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((localTime - 0.45f) / 0.95f));

                // Phase 3 (1.35..3.95s): slow, solemn 1.5-cycle head shake (left -> right -> left -> weary center)
                float shakeEnv = 0f;
                float shakeYaw = 0f;
                if (localTime > 1.35f)
                {
                    float su = Mathf.Clamp01((localTime - 1.35f) / 2.60f);
                    shakeEnv = Mathf.Sin(su * Mathf.PI); // Smooth ease-in and ease-out
                    shakeYaw = Mathf.Sin(su * Mathf.PI * 3.0f) * 24f * shakeEnv;
                }

                float chestPitch = -4f * inhale + 9f * slump;
                float neckPitch = -4f * inhale + 11f * slump;
                float headPitch = -3f * inhale + 14f * slump;
                float headRoll = -shakeYaw * 0.16f;

                RotateBoneWorld(chestBone, rAxis, chestPitch);
                RotateBoneWorld(neckBone, rAxis, neckPitch);
                RotateBoneWorld(neckBone, uAxis, shakeYaw * 0.42f);
                RotateBoneWorld(headBone, rAxis, headPitch);
                RotateBoneWorld(headBone, uAxis, shakeYaw * 0.58f);
                RotateBoneWorld(headBone, fAxis, headRoll);

                // Ears droop gently in sorrowful resignation and sway softly with the head shake
                RotateBoneWorld(earLBone, rAxis, 28f * slump);
                RotateBoneWorld(earRBone, rAxis, 28f * slump);
                RotateBoneWorld(earLBone, fAxis, (-10f * slump) + shakeYaw * 0.14f);
                RotateBoneWorld(earRBone, fAxis, (10f * slump) + shakeYaw * 0.14f);
            }
        }

        private void TriggerSighMist()
        {
            if (sighMistParticles == null)
            {
                var go = new GameObject("KingSighMist_FX");
                Transform anchor = headBone != null ? headBone : transform;
                go.transform.SetParent(anchor, false);
                go.transform.position = transform.position + transform.forward * 0.34f + Vector3.up * 0.42f;
                go.transform.rotation = Quaternion.LookRotation((transform.forward + Vector3.down * 0.18f).normalized, Vector3.up);

                sighMistParticles = go.AddComponent<ParticleSystem>();
                sighMistParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = sighMistParticles.main;
                main.playOnAwake = false;
                main.loop = false;
                main.duration = 0.9f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.35f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.13f);
                main.startColor = new Color(0.86f, 0.90f, 0.98f, 0.34f);
                main.gravityModifier = -0.04f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;

                var emission = sighMistParticles.emission;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 12, 16, 1, 0.1f) });

                var shape = sighMistParticles.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 16f;
                shape.radius = 0.025f;

                var sol = sighMistParticles.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));

                var col = sighMistParticles.colorOverLifetime;
                col.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(new Color(0.90f, 0.94f, 1f), 0f), new GradientColorKey(new Color(0.76f, 0.82f, 0.94f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.36f, 0.22f), new GradientAlphaKey(0f, 1f) });
                col.color = grad;

                var r = go.GetComponent<ParticleSystemRenderer>();
                Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (sh == null) sh = Shader.Find("Sprites/Default");
                if (sh != null)
                {
                    var mat = new Material(sh);
                    Texture2D softTex = BuildSoftPuffTexture();
                    mat.SetTexture("_BaseMap", softTex);
                    mat.mainTexture = softTex;
                    mat.SetFloat("_Surface", 1f);
                    mat.SetFloat("_Blend", 0f);
                    mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
                    mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    mat.SetFloat("_ZWrite", 0f);
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.SetOverrideTag("RenderType", "Transparent");
                    mat.SetShaderPassEnabled("DepthOnly", false);
                    mat.SetShaderPassEnabled("ShadowCaster", false);
                    mat.renderQueue = 3000;
                    r.sharedMaterial = mat;
                }
            }
            sighMistParticles.Play();
        }

        private static Texture2D BuildSoftPuffTexture()
        {
            const int sz = 64;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private void ApplyBellyUpStruggleBones(float w, float t)
        {
            // Victim is rolled 180° (belly facing UP): kick ALL FOUR LEGS frantically upward & slightly outward so they never clip attacker!
            Vector3 rAxis = transform.right;
            Vector3 fAxis = transform.forward;
            Vector3 uAxis = transform.up; // Points DOWN into ground when rolled 180°!

            float kickFL = Mathf.Sin(t * 20.0f) * 34f;
            float kickFR = Mathf.Sin(t * 20.0f + 2.6f) * 34f;
            float kickBL = Mathf.Sin(t * 17.5f + 1.2f) * 38f;
            float kickBR = Mathf.Sin(t * 17.5f + 4.1f) * 38f;

            // Front legs splayed outward (±36°) and kicking wildly up in the air!
            RotateBoneWorld(frontRumpL, fAxis,  38f * w);
            RotateBoneWorld(frontRumpL, rAxis, (-22f + kickFL * 0.6f) * w);
            RotateBoneWorld(frontHipL,  rAxis, (kickFL * 0.5f) * w);
            RotateBoneWorld(frontKneeL, rAxis, (16f - kickFL * 0.4f) * w);

            RotateBoneWorld(frontRumpR, fAxis, -38f * w);
            RotateBoneWorld(frontRumpR, rAxis, (-22f + kickFR * 0.6f) * w);
            RotateBoneWorld(frontHipR,  rAxis, (kickFR * 0.5f) * w);
            RotateBoneWorld(frontKneeR, rAxis, (16f - kickFR * 0.4f) * w);

            // Hind legs splayed wide (±32°) and pedaling/kicking desperately in the air!
            RotateBoneWorld(backHipL,   fAxis,  32f * w);
            RotateBoneWorld(backHipL,   rAxis, (-18f + kickBL * 0.7f) * w);
            RotateBoneWorld(backKneeL,  rAxis, (-12f - kickBL * 0.5f) * w);
            RotateBoneWorld(backAnkleL, rAxis, (kickBL * 0.35f) * w);

            RotateBoneWorld(backHipR,   fAxis, -32f * w);
            RotateBoneWorld(backHipR,   rAxis, (-18f + kickBR * 0.7f) * w);
            RotateBoneWorld(backKneeR,  rAxis, (-12f - kickBR * 0.5f) * w);
            RotateBoneWorld(backAnkleR, rAxis, (kickBR * 0.35f) * w);

            // Panicked head thrashing side to side & ears pinned back
            float headThrash = Mathf.Sin(t * 15.0f) * 24f * w;
            RotateBoneWorld(neckBone, uAxis, headThrash * 0.45f);
            RotateBoneWorld(headBone, uAxis, headThrash * 0.55f);
            RotateBoneWorld(earLBone, rAxis, 26f * w);
            RotateBoneWorld(earRBone, rAxis, 26f * w);
        }

        private void ApplyPounceAttackBones(float w, float at)
        {
            // Attacker perched cleanly ON TOP: slower menacing head turns + distinct pause between each bite strike!
            if (hasRestBoneRots)
            {
                if (neckBone != null) neckBone.localRotation = restNeckRot;
                if (headBone != null) headBone.localRotation = restHeadRot;
            }

            Vector3 rAxis = transform.right;
            Vector3 fAxis = transform.forward;
            Vector3 uAxis = transform.up;

            // 1.15s bite cycle: 0.0..0.32s sharp downward bite, 0.32..1.15s deliberate tense pause
            float biteCycle = Mathf.Repeat(at, 1.15f);
            float biteSnap = biteCycle < 0.32f ? Mathf.Sin((biteCycle / 0.32f) * Mathf.PI) : 0f;
            float slowHeadTurn = Mathf.Sin(at * 3.4f) * 10f;

            // Forward crouch & deliberate biting strikes with clear pauses
            RotateBoneWorld(spine1Bone, rAxis, 8f * w);
            RotateBoneWorld(chestBone,  rAxis, (7f + biteSnap * 9f) * w);
            RotateBoneWorld(neckBone,   rAxis, (10f + biteSnap * 15f) * w);
            RotateBoneWorld(headBone,   rAxis, (12f + biteSnap * 22f) * w);
            RotateBoneWorld(headBone,   uAxis, slowHeadTurn * w);

            // Ears pinned backward during attack
            RotateBoneWorld(earLBone, rAxis, 38f * w);
            RotateBoneWorld(earRBone, rAxis, 38f * w);

            // Front paws splayed outward (±30°) bracing down over victim's sides without intersecting torso!
            RotateBoneWorld(frontRumpL, fAxis,  30f * w);
            RotateBoneWorld(frontRumpL, rAxis, (-18f + biteSnap * 10f) * w);
            RotateBoneWorld(frontRumpR, fAxis, -30f * w);
            RotateBoneWorld(frontRumpR, rAxis, (-18f - biteSnap * 10f) * w);

            // Hind legs braced firmly wide behind
            RotateBoneWorld(backHipL, fAxis,  22f * w);
            RotateBoneWorld(backHipR, fAxis, -22f * w);
        }

        private static void RotateBoneWorld(Transform bone, Vector3 worldAxis, float degrees)
        {
            if (bone == null || Mathf.Abs(degrees) < 0.01f) return;
            bone.rotation = Quaternion.AngleAxis(degrees, worldAxis) * bone.rotation;
        }

        private static float SampleGroundY(float x, float z, float fallbackY)
        {
            Terrain ter = Terrain.activeTerrain;
            if (ter != null && ter.gameObject.activeInHierarchy)
            {
                Vector3 tp = ter.transform.position;
                Vector3 sz = ter.terrainData.size;
                if (x >= tp.x && x <= tp.x + sz.x && z >= tp.z && z <= tp.z + sz.z)
                {
                    return ter.SampleHeight(new Vector3(x, 0f, z)) + tp.y;
                }
            }
            return fallbackY;
        }

        private Vector3 EvalChasePoint(float a)
        {
            float x = chaseCenter.x + Mathf.Cos(a) * chaseRadiusX;
            float z = chaseCenter.z + Mathf.Sin(a) * chaseRadiusZ + Mathf.Sin(a * 2f) * (chaseRadiusZ * 0.25f);
            return new Vector3(x, basePosition.y, z);
        }
    }
}
