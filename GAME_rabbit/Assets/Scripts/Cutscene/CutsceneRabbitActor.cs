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
        StrugglingVictimBellyUp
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
        private float struggleBellyUpWeight;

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
                struggleBellyUpWeight = 0f;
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
                shockBadge.SetActive(newMode == RabbitBehaviorMode.Shocked);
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

                    float chatterNod = Mathf.Sin(t * 11.5f) * 7.5f;
                    float sideTilt = Mathf.Sin(t * 5.2f) * 5.0f;
                    float bob = Mathf.Abs(Mathf.Sin(t * 5.8f)) * 0.025f;

                    Vector3 xz = Vector3.Lerp(basePosition, basePosition + leanDir, turnU);
                    float groundY = SampleGroundY(xz.x, xz.z, basePosition.y);
                    transform.position = new Vector3(xz.x, groundY + bob, xz.z);
                    transform.rotation = Quaternion.Slerp(baseRotation, targetRot, turnU) * Quaternion.Euler(chatterNod, 0f, sideTilt);
                    break;
                }

                case RabbitBehaviorMode.StunnedLook:
                {
                    float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(localTime / 0.8f));
                    Vector3 backDir = -(baseRotation * Vector3.forward);
                    float glanceYaw = Mathf.Sin(t * 3.4f) * 24f * u;
                    float freezePitch = -6f * u;

                    Vector3 xz = basePosition + backDir * (0.14f * u);
                    float groundY = SampleGroundY(xz.x, xz.z, basePosition.y);
                    transform.position = new Vector3(xz.x, groundY, xz.z);
                    transform.rotation = baseRotation * Quaternion.Euler(freezePitch, glanceYaw, 0f);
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
                        // Starts behind victim and rapidly closes the gap!
                        Vector3 leapTakeoff = Vector3.Lerp(pounceStartPos, attackPerchXZ, 0.72f);
                        Vector3 pos = Vector3.Lerp(pounceStartPos, leapTakeoff, u);
                        float hop = Mathf.Abs(Mathf.Sin(t * 15.0f)) * 0.15f;
                        float gy = SampleGroundY(pos.x, pos.z, pounceTargetPos.y);
                        transform.position = new Vector3(pos.x, gy + hop, pos.z);
                        transform.rotation = runRot * Quaternion.Euler(6f, 0f, 0f);
                        if (cachedAnimator != null) cachedAnimator.speed = 1.55f;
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
                        float pitch = Mathf.Lerp(-24f, 18f, eu);
                        transform.rotation = runRot * Quaternion.Euler(pitch, 0f, 0f);
                        pounceAttackWeight = eu * 0.65f;
                        if (cachedAnimator != null) cachedAnimator.speed = 1.25f;
                    }
                    else
                    {
                        // Perched cleanly ON TOP of struggling victim — fierce snapping/biting lunges with ZERO body clipping!
                        float at = localTime - landTime;
                        pounceAttackWeight = Mathf.Lerp(0.65f, 1.0f, Mathf.Clamp01(at / 0.25f));
                        float biteCycle = Mathf.Sin(at * 13.5f);
                        float lungeDip = Mathf.Max(0f, biteCycle) * 0.022f; // Subtle downward strike without ever penetrating victim!
                        float feralTremor = Mathf.Sin(at * 32f) * 0.005f;
                        Vector3 side = Vector3.Cross(Vector3.up, runDir).normalized;

                        transform.position = new Vector3(
                            attackPerchXZ.x + side.x * feralTremor,
                            targetGroundY + pounceTopClearanceY - lungeDip,
                            attackPerchXZ.z + side.z * feralTremor);

                        float attackPitch = 15f + Mathf.Max(0f, biteCycle) * 11f;
                        float headShakeYaw = Mathf.Sin(at * 16f) * 6.5f;
                        transform.rotation = runRot * Quaternion.Euler(attackPitch, headShakeYaw, Mathf.Sin(at * 11f) * 3.5f);

                        if (cachedAnimator != null) cachedAnimator.speed = 0.20f;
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
            else if (pounceAttackWeight > 0.01f)
            {
                ApplyPounceAttackBones(pounceAttackWeight, localTime + phaseOffset);
            }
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

        private void ApplyPounceAttackBones(float w, float t)
        {
            // Attacker perched cleanly ON TOP: front paws braced wide straddling victim, head snapping down aggressively, ears pinned back!
            Vector3 rAxis = transform.right;
            Vector3 fAxis = transform.forward;
            Vector3 uAxis = transform.up;

            float biteSnap = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 13.5f)), 2f);
            float headThrash = Mathf.Sin(t * 19.0f) * 14f;

            // Aggressive forward crouch & snapping neck/head strikes!
            RotateBoneWorld(spine1Bone, rAxis, 10f * w);
            RotateBoneWorld(chestBone,  rAxis, (8f + biteSnap * 10f) * w);
            RotateBoneWorld(neckBone,   rAxis, (12f + biteSnap * 16f) * w);
            RotateBoneWorld(headBone,   rAxis, (14f + biteSnap * 22f) * w);
            RotateBoneWorld(headBone,   uAxis, headThrash * w);

            // Feral ears pinned flat backward
            RotateBoneWorld(earLBone, rAxis, 42f * w);
            RotateBoneWorld(earRBone, rAxis, 42f * w);

            // Front paws splayed outward (±30°) bracing down over victim's sides without intersecting torso!
            RotateBoneWorld(frontRumpL, fAxis,  30f * w);
            RotateBoneWorld(frontRumpL, rAxis, (-18f + biteSnap * 12f) * w);
            RotateBoneWorld(frontRumpR, fAxis, -30f * w);
            RotateBoneWorld(frontRumpR, rAxis, (-18f - biteSnap * 12f) * w);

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
