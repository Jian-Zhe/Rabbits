using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using MiniProject.Player;

namespace MiniProject.Village
{
    /// <summary>
    /// Drivable wooden rowboat for RabbitKingdom_Night.
    /// - Board near shoreline with [E], disembark onto nearby land/dock with [E].
    /// - While riding, Arrow Keys / WASD steer the boat directly (rabbit sits inside; camera look stays free).
    /// - Strictly water-only navigation: checks hull sample points & solid obstacles against land/shoreline
    ///   and stops cleanly when touching land.
    /// - Audio clips are intentionally left unassigned for future sound assignment.
    /// </summary>
    public class VillageBoatController : MonoBehaviour
    {
        public static readonly List<VillageBoatController> AllBoats = new List<VillageBoatController>();

        [Header("Boat Driving")]
        [SerializeField] private float maxForwardSpeed = 11.0f;
        [SerializeField] private float maxReverseSpeed = 4.5f;
        [SerializeField] private float acceleration = 9.5f;
        [SerializeField] private float waterBrakeDrag = 4.2f;
        [SerializeField] private float turnSpeedDegrees = 78f;

        [Header("Water & Shoreline Collision")]
        [SerializeField] private float floatHeightOffset = 0.56f;
        [SerializeField] private float hullWaterClearance = 0.44f;
        [SerializeField] private float minWaterDepth = 0.25f;
        [SerializeField] private float hullHalfLength = 2.05f;
        [SerializeField] private float hullHalfWidth = 1.05f;
        [SerializeField] private float boardMaxDistance = 5.4f;
        [SerializeField] private float disembarkSearchMaxRadius = 8.2f;

        [Header("Seat & Visuals")]
        [SerializeField] private Transform seatAnchor;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private float bobAmplitude = 0.06f;
        [SerializeField] private float bobFrequency = 1.55f;

        [Header("Optional Future SFX (Leave Empty For Now)")]
        [SerializeField] private AudioClip boardSfxClip;
        [SerializeField] private AudioClip disembarkSfxClip;
        [SerializeField] private AudioClip rowingLoopSfxClip;

        private PlayerController rider;
        private float currentSpeed = 0f;
        private float currentSteer = 0f;
        private float currentRoll = 0f;
        private float currentPitch = 0f;
        private float waterSlopePitch = 0f;
        private float waterSlopeRoll = 0f;
        private float bobPhase;

        private ParticleSystem wakeParticles;
        private Material wakeMat;
        private Texture2D wakeTex;
        private readonly Collider[] overlapBuffer = new Collider[24];

        public bool IsOccupied => rider != null;
        public float BoardMaxDistance => boardMaxDistance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            AllBoats.Clear();
        }

        private void OnEnable()
        {
            if (!AllBoats.Contains(this)) AllBoats.Add(this);
        }

        private void OnDisable()
        {
            AllBoats.Remove(this);
        }

        private void Awake()
        {
            bobPhase = Random.Range(0f, Mathf.PI * 2f);

            if (seatAnchor == null)
            {
                Transform found = transform.Find("Seat_Anchor");
                if (found != null) seatAnchor = found;
            }
            if (visualRoot == null)
            {
                Transform found = transform.Find("Boat_Visual");
                if (found != null) visualRoot = found;
            }

            BuildWakeParticles();
        }

        private void Start()
        {
            SnapToWaterSurface(immediate: true);
        }

        private void OnDestroy()
        {
            if (wakeMat != null) Destroy(wakeMat);
            if (wakeTex != null) Destroy(wakeTex);
        }

        public bool CanPlayerBoard(Vector3 playerPos)
        {
            if (rider != null) return false;
            Vector3 d = transform.position - playerPos;
            float horizDist = new Vector2(d.x, d.z).magnitude;
            return horizDist <= boardMaxDistance && Mathf.Abs(d.y) <= 4.8f;
        }

        public void Board(PlayerController player)
        {
            if (player == null || rider != null) return;
            rider = player;
            currentSpeed = 0f;

            rider.SetSwimmingState(false, 0f, 1f);
            rider.MovementLocked = true;
            if (rider.CharacterController != null)
                rider.CharacterController.enabled = false;

            var vis = rider.GetComponent<PlayerRabbitVisualController>();
            if (vis != null) vis.SetBoatCameraMode(true);

            SyncRiderTransform();
            // Slight downward pitch (8 deg) frames the boat's wooden bow nicely in first-person!
            rider.SetLookAngles(transform.eulerAngles.y, 8f);

            if (boardSfxClip != null)
                AudioSource.PlayClipAtPoint(boardSfxClip, transform.position, 0.65f);
        }

        public bool TryDisembark(out string failReason)
        {
            failReason = null;
            if (rider == null) return false;

            Vector3 exitPos;
            bool landedOnDryShore = TryFindDryDisembarkSpot(out exitPos);
            if (!landedOnDryShore)
            {
                // Rabbit is allowed to swim! Hop gently off the side of the boat into the water.
                var water = RabbitKingdomWaterSurface.Instance;
                Vector3 sideOffset = transform.right * (hullHalfWidth + 1.15f);
                exitPos = transform.position + sideOffset;
                if (water != null && water.TrySampleWaterHeight(exitPos, out float wy, out _))
                    exitPos.y = wy - 0.10f;
            }

            PlayerController leaving = rider;
            rider = null;
            currentSpeed = 0f;

            var vis = leaving.GetComponent<PlayerRabbitVisualController>();
            if (vis != null) vis.SetBoatCameraMode(false);

            if (leaving.CharacterController != null)
                leaving.CharacterController.enabled = true;

            Vector3 lookDir = exitPos - transform.position;
            lookDir.y = 0f;
            Quaternion targetRot = lookDir.sqrMagnitude > 0.01f
                ? Quaternion.LookRotation(lookDir.normalized, Vector3.up)
                : transform.rotation;

            leaving.Teleport(exitPos + Vector3.up * (landedOnDryShore ? 0.25f : 0.05f), targetRot);
            leaving.SetLookAngles(targetRot.eulerAngles.y, 0f);
            leaving.MovementLocked = false;

            if (disembarkSfxClip != null)
                AudioSource.PlayClipAtPoint(disembarkSfxClip, exitPos, 0.65f);

            return true;
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;

            float dt = Time.deltaTime;
            float throttleInput = 0f;
            float steerInput = 0f;

            if (rider != null && !rider.InputLocked && !VillageDialogueManager.IsDialogueOpen)
            {
                ReadBoatInput(out throttleInput, out steerInput);
            }

            // Smooth throttle & water drag
            if (Mathf.Abs(throttleInput) > 0.01f)
            {
                float targetSpeed = throttleInput > 0f ? throttleInput * maxForwardSpeed : throttleInput * maxReverseSpeed;
                currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, acceleration * dt);
            }
            else
            {
                currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, waterBrakeDrag * dt);
            }

            // Smooth rudder steering (also allows gentle turning when stationary so you never get wedged on a shore!)
            currentSteer = Mathf.Lerp(currentSteer, steerInput, 1f - Mathf.Exp(-dt * 8f));
            float reverseSign = currentSpeed < -0.25f ? -1f : 1f;
            float yawDelta = currentSteer * turnSpeedDegrees * reverseSign * dt;

            if (Mathf.Abs(yawDelta) > 0.0001f)
            {
                Quaternion candidateRot = transform.rotation * Quaternion.Euler(0f, yawDelta, 0f);
                // Allow turning as long as hull doesn't jam deeper into solid land
                if (IsHullInNavigableWater(transform.position, candidateRot) || !IsHullInNavigableWater(transform.position, transform.rotation))
                {
                    transform.rotation = candidateRot;
                    if (rider != null)
                    {
                        rider.SetLookAngles(rider.CurrentYaw + yawDelta, rider.CurrentPitch);
                    }
                }
            }

            // Horizontal movement strictly constrained to navigable water!
            if (Mathf.Abs(currentSpeed) > 0.01f)
            {
                Vector3 fwd = new Vector3(transform.forward.x, 0f, transform.forward.z).normalized;
                Vector3 desiredMove = fwd * (currentSpeed * dt);
                Vector3 candidatePos = transform.position + desiredMove;

                if (IsHullInNavigableWater(candidatePos, transform.rotation))
                {
                    transform.position = candidatePos;
                }
                else
                {
                    // Touched land / shallow shoreline / obstacle! Try subtle shoreline slide only if glancing; otherwise stop cleanly!
                    bool moved = false;
                    Vector3 right = new Vector3(transform.right.x, 0f, transform.right.z).normalized;
                    float slideMag = Mathf.Abs(currentSpeed) * dt * 0.45f;
                    Vector3 leftSlide = transform.position + (fwd * 0.35f - right * 0.65f).normalized * slideMag;
                    Vector3 rightSlide = transform.position + (fwd * 0.35f + right * 0.65f).normalized * slideMag;

                    bool canLeft = currentSpeed > 0f && IsHullInNavigableWater(leftSlide, transform.rotation);
                    bool canRight = currentSpeed > 0f && IsHullInNavigableWater(rightSlide, transform.rotation);

                    if (canLeft && !canRight)
                    {
                        transform.position = leftSlide;
                        currentSpeed *= 0.65f;
                        moved = true;
                    }
                    else if (canRight && !canLeft)
                    {
                        transform.position = rightSlide;
                        currentSpeed *= 0.65f;
                        moved = true;
                    }

                    if (!moved)
                    {
                        // Stop immediately upon touching land!
                        currentSpeed = 0f;
                    }
                }
            }

            SnapToWaterSurface(immediate: false);
            UpdateVisualTiltAndWake(dt);

            if (rider != null)
            {
                SyncRiderTransform();
            }
        }

        private void SyncRiderTransform()
        {
            if (rider == null) return;
            Vector3 targetPos = seatAnchor != null
                ? seatAnchor.position
                : transform.position + Vector3.up * 0.45f;
            rider.transform.position = targetPos;
        }

        private void SnapToWaterSurface(bool immediate)
        {
            var water = RabbitKingdomWaterSurface.Instance;
            if (water == null) return;

            Vector3 fwd = new Vector3(transform.forward.x, 0f, transform.forward.z);
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

            if (!water.TrySampleWaterHeight(transform.position, out float wyCenter, out _))
                return;

            // Sample ALL 5 hull points (center, bow, stern, port, starboard) so the hollow boat hull
            // NEVER dips below a sloped crest of PA_Water!
            float wyBow = water.TrySampleWaterHeight(transform.position + fwd * hullHalfLength, out float wb, out _) ? wb : wyCenter;
            float wyStern = water.TrySampleWaterHeight(transform.position - fwd * hullHalfLength, out float ws, out _) ? ws : wyCenter;
            float wyRight = water.TrySampleWaterHeight(transform.position + right * hullHalfWidth, out float wr, out _) ? wr : wyCenter;
            float wyLeft = water.TrySampleWaterHeight(transform.position - right * hullHalfWidth, out float wl, out _) ? wl : wyCenter;

            float avgWaterY = (wyCenter * 2f + wyBow + wyStern + wyRight + wyLeft) / 6f;
            float maxWaterY = Mathf.Max(wyCenter, Mathf.Max(Mathf.Max(wyBow, wyStern), Mathf.Max(wyRight, wyLeft)));

            // Compute gentle water-surface slope pitch & roll so bow/stern follow the lake slope cleanly!
            float rawSlopePitch = -Mathf.Atan2(wyBow - wyStern, Mathf.Max(0.5f, hullHalfLength * 2f)) * Mathf.Rad2Deg;
            float rawSlopeRoll = Mathf.Atan2(wyRight - wyLeft, Mathf.Max(0.5f, hullHalfWidth * 2f)) * Mathf.Rad2Deg;
            rawSlopePitch = Mathf.Clamp(rawSlopePitch, -14f, 14f);
            rawSlopeRoll = Mathf.Clamp(rawSlopeRoll, -12f, 12f);

            float smooth = immediate ? 1f : (1f - Mathf.Exp(-Time.deltaTime * 10f));
            waterSlopePitch = Mathf.Lerp(waterSlopePitch, rawSlopePitch, smooth);
            waterSlopeRoll = Mathf.Lerp(waterSlopeRoll, rawSlopeRoll, smooth);

            float bob = Mathf.Sin(Time.time * bobFrequency + bobPhase) * bobAmplitude;
            float targetY = Mathf.Max(avgWaterY + floatHeightOffset, maxWaterY + hullWaterClearance) + bob;

            Vector3 pos = transform.position;
            pos.y = immediate ? targetY : Mathf.Lerp(pos.y, targetY, smooth);
            transform.position = pos;
        }

        private void UpdateVisualTiltAndWake(float dt)
        {
            if (visualRoot != null)
            {
                float speedNorm = Mathf.Clamp(currentSpeed / Mathf.Max(0.1f, maxForwardSpeed), -0.5f, 1f);
                float targetPitch = waterSlopePitch - speedNorm * 3.0f + Mathf.Sin(Time.time * bobFrequency * 1.15f + bobPhase) * 1.1f;
                float targetRoll = waterSlopeRoll - currentSteer * Mathf.Clamp01(Mathf.Abs(speedNorm) + 0.25f) * 6.0f
                                 + Mathf.Cos(Time.time * bobFrequency * 0.9f + bobPhase) * 1.2f;

                currentPitch = Mathf.Lerp(currentPitch, targetPitch, 1f - Mathf.Exp(-dt * 6f));
                currentRoll = Mathf.Lerp(currentRoll, targetRoll, 1f - Mathf.Exp(-dt * 6f));

                // Preserve Boat_Visual's 180-deg Y alignment (pointy bow toward +Z)
                visualRoot.localRotation = Quaternion.Euler(currentPitch, 180f, currentRoll);
            }

            if (wakeParticles != null)
            {
                var em = wakeParticles.emission;
                float spd = Mathf.Abs(currentSpeed);
                em.rateOverTime = spd > 0.6f ? Mathf.Lerp(4f, 26f, Mathf.Clamp01(spd / maxForwardSpeed)) : 0f;
            }
        }

        private bool IsHullInNavigableWater(Vector3 centerPos, Quaternion rot)
        {
            var water = RabbitKingdomWaterSurface.Instance;
            if (water == null) return true;

            Vector3 fwd = rot * Vector3.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

            // Sample 5 hull points: center, bow, stern, port, starboard
            Vector3 pCenter = centerPos;
            Vector3 pBow = centerPos + fwd * hullHalfLength;
            Vector3 pStern = centerPos - fwd * hullHalfLength;
            Vector3 pPort = centerPos - right * hullHalfWidth;
            Vector3 pStarboard = centerPos + right * hullHalfWidth;

            if (!water.IsNavigableWater(pCenter, minWaterDepth, out float wyCenter, transform)) return false;
            if (!water.IsNavigableWater(pBow, minWaterDepth, out _, transform)) return false;
            if (!water.IsNavigableWater(pStern, minWaterDepth, out _, transform)) return false;
            if (!water.IsNavigableWater(pPort, minWaterDepth, out _, transform)) return false;
            if (!water.IsNavigableWater(pStarboard, minWaterDepth, out _, transform)) return false;

            // Also ensure hull doesn't clip into solid rocks, piers, hills, or other boats at water level
            Vector3 probeCenter = new Vector3(centerPos.x, wyCenter + 0.55f, centerPos.z);
            int mask = ~(1 << 2);
            int hits = Physics.OverlapSphereNonAlloc(probeCenter, hullHalfWidth * 1.15f, overlapBuffer, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                Collider col = overlapBuffer[i];
                if (col == null) continue;
                if (col.transform.IsChildOf(transform)) continue;
                if (col is TerrainCollider) continue; // Terrain already checked accurately via IsNavigableWater
                if (col.GetComponentInParent<PlayerController>() != null) continue;
                if (col.GetComponentInParent<InteractiveStone>() != null) continue;
                if (col.GetComponentInParent<VillageRabbitNpc>() != null) continue;
                return false;
            }

            // Extra bow obstacle check so pointy bow stops cleanly before touching a dock/rock
            Vector3 bowProbe = new Vector3(pBow.x, wyCenter + 0.55f, pBow.z);
            int bowHits = Physics.OverlapSphereNonAlloc(bowProbe, 0.65f, overlapBuffer, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < bowHits; i++)
            {
                Collider col = overlapBuffer[i];
                if (col == null) continue;
                if (col.transform.IsChildOf(transform)) continue;
                if (col is TerrainCollider) continue;
                if (col.GetComponentInParent<PlayerController>() != null) continue;
                if (col.GetComponentInParent<InteractiveStone>() != null) continue;
                if (col.GetComponentInParent<VillageRabbitNpc>() != null) continue;
                return false;
            }

            return true;
        }

        private bool TryFindDryDisembarkSpot(out Vector3 bestLandPos)
        {
            bestLandPos = Vector3.zero;
            var water = RabbitKingdomWaterSurface.Instance;
            if (water == null) return false;

            float bestScore = float.MaxValue;
            bool found = false;

            float[] radii = { 2.4f, 3.6f, 4.8f, 6.2f, disembarkSearchMaxRadius };
            int angleSteps = 24;

            for (int ri = 0; ri < radii.Length; ri++)
            {
                float r = radii[ri];
                for (int ai = 0; ai < angleSteps; ai++)
                {
                    float ang = (ai / (float)angleSteps) * Mathf.PI * 2f;
                    Vector3 offset = new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                    Vector3 candidate = transform.position + offset;

                    if (!water.TrySampleWaterHeight(candidate, out float wy, out _))
                        continue;

                    // Raycast downward to find solid walkable ground (terrain or wooden dock)
                    int mask = ~(1 << 2);
                    RaycastHit[] hits = Physics.RaycastAll(new Vector3(candidate.x, wy + 16f, candidate.z), Vector3.down, 22f, mask, QueryTriggerInteraction.Ignore);
                    float bestGroundY = -999f;
                    Vector3 bestNormal = Vector3.up;
                    bool hasGround = false;

                    for (int h = 0; h < hits.Length; h++)
                    {
                        Collider col = hits[h].collider;
                        if (col == null) continue;
                        if (col.transform.IsChildOf(transform)) continue;
                        if (col.GetComponentInParent<PlayerController>() != null) continue;
                        if (col.GetComponentInParent<VillageBoatController>() != null) continue;
                        if (col.GetComponentInParent<InteractiveStone>() != null) continue;
                        if (col.GetComponentInParent<VillageRabbitNpc>() != null) continue;
                        if (col.name.IndexOf("Tree", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;

                        if (hits[h].point.y > bestGroundY)
                        {
                            bestGroundY = hits[h].point.y;
                            bestNormal = hits[h].normal;
                            hasGround = true;
                        }
                    }

                    if (!hasGround) continue;
                    // Must be dry land or dock surface above water, not too steep, and not high cliff top
                    if (bestGroundY < wy + 0.12f) continue;
                    if (bestGroundY > wy + 5.0f) continue;
                    if (bestNormal.y < 0.65f) continue;

                    // Verify headroom for the rabbit capsule
                    Vector3 standCheck = new Vector3(candidate.x, bestGroundY + 0.55f, candidate.z);
                    if (Physics.CheckSphere(standCheck, 0.30f, mask, QueryTriggerInteraction.Ignore))
                        continue;

                    // Prefer closest shore spot gently above water
                    float score = r + Mathf.Abs(bestGroundY - (wy + 0.8f)) * 0.45f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestLandPos = new Vector3(candidate.x, bestGroundY, candidate.z);
                        found = true;
                    }
                }

                if (found && r <= 4.8f) break;
            }

            return found;
        }

        private static void ReadBoatInput(out float throttle, out float steer)
        {
            throttle = 0f;
            steer = 0f;

#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                var kb = Keyboard.current;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) throttle += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) throttle -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) steer += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) steer -= 1f;
                return;
            }
#endif
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) throttle += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) throttle -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) steer += 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) steer -= 1f;
        }

        private void BuildWakeParticles()
        {
            GameObject wakeObj = new GameObject("Boat_Wake_Particles");
            wakeObj.transform.SetParent(transform, false);
            wakeObj.transform.localPosition = new Vector3(0f, 0.05f, -hullHalfLength * 0.92f);

            wakeParticles = wakeObj.AddComponent<ParticleSystem>();
            var main = wakeParticles.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.72f);
            main.startColor = new Color(0.84f, 0.96f, 1.0f, 0.55f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = wakeParticles.emission;
            em.rateOverTime = 0f;

            var shape = wakeParticles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.95f, 0.05f, 0.25f);

            var sol = wakeParticles.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.5f),
                new Keyframe(0.5f, 1.3f),
                new Keyframe(1f, 2.0f)
            ));

            var col = wakeParticles.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.65f, 0.92f, 1f), 1f) },
                new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            col.color = g;

            wakeTex = new Texture2D(48, 48, TextureFormat.RGBA32, false);
            for (int y = 0; y < 48; y++)
            {
                float ny = (y + 0.5f) / 48f * 2f - 1f;
                for (int x = 0; x < 48; x++)
                {
                    float nx = (x + 0.5f) / 48f * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(nx * nx + ny * ny));
                    wakeTex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            }
            wakeTex.Apply();

            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Particles/Standard Unlit")
                    ?? Shader.Find("Sprites/Default");
            wakeMat = new Material(s);
            if (wakeMat.HasProperty("_BaseMap")) wakeMat.SetTexture("_BaseMap", wakeTex);
            if (wakeMat.HasProperty("_MainTex")) wakeMat.SetTexture("_MainTex", wakeTex);
            if (wakeMat.HasProperty("_Surface")) wakeMat.SetFloat("_Surface", 1f);
            if (wakeMat.HasProperty("_SrcBlend")) wakeMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (wakeMat.HasProperty("_DstBlend")) wakeMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (wakeMat.HasProperty("_ZWrite")) wakeMat.SetFloat("_ZWrite", 0f);
            wakeMat.renderQueue = 3090;

            var rend = wakeObj.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            rend.sharedMaterial = wakeMat;
        }
    }
}
