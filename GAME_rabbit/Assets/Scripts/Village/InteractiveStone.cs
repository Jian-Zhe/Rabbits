using System.Collections.Generic;
using UnityEngine;

namespace MiniProject.Village
{
    /// <summary>
    /// Pickable & throwable stone in RabbitKingdom_Night.
    /// - [E] Pick up / Put down gently
    /// - [Q] Throw forward in an arc
    /// - Triggers a moonlit water splash particle effect when landing in the lake!
    /// - Audio clips are intentionally left unassigned for future sound assignment.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class InteractiveStone : MonoBehaviour
    {
        public static readonly List<InteractiveStone> AllStones = new List<InteractiveStone>();

        [Header("Stone Physics")]
        [SerializeField] private float stoneMass = 6.0f;
        [SerializeField] private float airDrag = 0.08f;
        [SerializeField] private float airAngularDrag = 0.45f;
        [SerializeField] private float groundDrag = 2.4f;
        [SerializeField] private float groundAngularDrag = 7.5f;
        [SerializeField] private float waterDrag = 4.8f;
        [SerializeField] private float waterAngularDrag = 4.2f;
        [SerializeField] private float minSplashSpeed = 0.25f;
        [SerializeField] private bool startSettledKinematic = true;
        [SerializeField] private float settleLinearThreshold = 0.18f;
        [SerializeField] private float settleAngularThreshold = 0.45f;
        [SerializeField] private float settleHoldSeconds = 0.55f;

        [Header("Hover Highlight")]
        [SerializeField] private Color highlightGlowColor = new Color(1.0f, 0.90f, 0.45f, 1f);

        [Header("Optional Future SFX (Leave Empty For Now)")]
        [SerializeField] private AudioClip pickupSfxClip;
        [SerializeField] private AudioClip dropSfxClip;
        [SerializeField] private AudioClip throwSfxClip;

        private Rigidbody rb;
        private Collider[] allColliders;
        private Vector3 initialSpawnPos;
        private Quaternion initialSpawnRot;
        private bool isHeld;
        private bool wasAboveWater = true;
        private bool isInWater = false;
        private float lastSplashTime = -10f;
        private Vector3 prevPhysicsPos;
        private bool hasPrevPhysicsPos;

        private float lastGroundContactTime = -10f;
        private float lowSpeedSettleTimer = 0f;

        private static PhysicsMaterial s_heavyStonePhysMat;

        private readonly List<Material> rimHighlightMats = new List<Material>();
        private float highlightAmount;
        private bool isHighlighted;

        private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        private static readonly int GlowIntensityId = Shader.PropertyToID("_GlowIntensity");

        public bool IsHeld => isHeld;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            AllStones.Clear();
            s_heavyStonePhysMat = null;
        }

        private void OnEnable()
        {
            if (!AllStones.Contains(this)) AllStones.Add(this);
        }

        private void OnDisable()
        {
            AllStones.Remove(this);
        }

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.mass = Mathf.Max(stoneMass, 1.0f);
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.linearDamping = groundDrag;
            rb.angularDamping = groundAngularDrag;
            rb.sleepThreshold = 0.08f;

            allColliders = GetComponentsInChildren<Collider>(true);
            ApplyHeavyStonePhysicsMaterial();

            initialSpawnPos = transform.position;
            initialSpawnRot = transform.rotation;

            if (startSettledKinematic)
            {
                if (!rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                rb.isKinematic = true;
            }
            else
            {
                rb.Sleep();
            }

            AttachHighlightRimShells();
        }

        private void ApplyHeavyStonePhysicsMaterial()
        {
            if (s_heavyStonePhysMat == null)
            {
                s_heavyStonePhysMat = new PhysicsMaterial("HeavyStone_PhysMat")
                {
                    dynamicFriction = 0.95f,
                    staticFriction = 1.0f,
                    bounciness = 0.04f,
                    frictionCombine = PhysicsMaterialCombine.Maximum,
                    bounceCombine = PhysicsMaterialCombine.Minimum
                };
            }

            if (allColliders == null) return;
            for (int i = 0; i < allColliders.Length; i++)
            {
                if (allColliders[i] != null)
                    allColliders[i].sharedMaterial = s_heavyStonePhysMat;
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < rimHighlightMats.Count; i++)
            {
                if (rimHighlightMats[i] != null) Destroy(rimHighlightMats[i]);
            }
            rimHighlightMats.Clear();
        }

        public void SetHighlighted(bool highlighted)
        {
            isHighlighted = highlighted && !isHeld;
        }

        public void PickUp()
        {
            isHeld = true;
            isHighlighted = false;
            highlightAmount = 0f;
            SetRimIntensityImmediate(0f);
            isInWater = false;
            wasAboveWater = true;
            hasPrevPhysicsPos = false;

            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.isKinematic = true;
            rb.linearDamping = airDrag;
            rb.angularDamping = airAngularDrag;
            lowSpeedSettleTimer = 0f;
            SetCollidersEnabled(false);

            if (pickupSfxClip != null)
                AudioSource.PlayClipAtPoint(pickupSfxClip, transform.position, 0.6f);
        }

        public void PutDown(Vector3 worldPos, Quaternion worldRot)
        {
            isHeld = false;
            isHighlighted = false;
            highlightAmount = 0f;
            SetRimIntensityImmediate(0f);
            transform.SetParent(null, true);
            transform.position = worldPos;
            transform.rotation = worldRot;
            prevPhysicsPos = worldPos;
            hasPrevPhysicsPos = true;

            SetCollidersEnabled(true);
            rb.isKinematic = false;
            rb.mass = Mathf.Max(stoneMass, 1.0f);
            rb.linearDamping = groundDrag;
            rb.angularDamping = groundAngularDrag;
            rb.linearVelocity = Vector3.down * 0.25f;
            rb.angularVelocity = Vector3.zero;
            lowSpeedSettleTimer = 0f;
            lastGroundContactTime = -10f;
            rb.WakeUp();

            CheckInitialWaterFlag();

            if (dropSfxClip != null)
                AudioSource.PlayClipAtPoint(dropSfxClip, worldPos, 0.55f);
        }

        public void Throw(Vector3 launchPos, Vector3 launchVelocity, Vector3 angularSpin)
        {
            isHeld = false;
            isHighlighted = false;
            highlightAmount = 0f;
            SetRimIntensityImmediate(0f);
            transform.SetParent(null, true);
            transform.position = launchPos;
            prevPhysicsPos = launchPos;
            hasPrevPhysicsPos = true;

            SetCollidersEnabled(true);
            rb.isKinematic = false;
            rb.mass = Mathf.Max(stoneMass, 1.0f);
            rb.linearDamping = airDrag;
            rb.angularDamping = airAngularDrag;
            rb.linearVelocity = launchVelocity;
            rb.angularVelocity = angularSpin;
            lowSpeedSettleTimer = 0f;
            lastGroundContactTime = -10f;
            rb.WakeUp();

            wasAboveWater = true;
            isInWater = false;

            if (throwSfxClip != null)
                AudioSource.PlayClipAtPoint(throwSfxClip, launchPos, 0.65f);
        }

        private void SetRimIntensityImmediate(float val)
        {
            for (int i = 0; i < rimHighlightMats.Count; i++)
            {
                if (rimHighlightMats[i] != null)
                    rimHighlightMats[i].SetFloat(GlowIntensityId, val);
            }
        }

        private void CheckInitialWaterFlag()
        {
            var water = RabbitKingdomWaterSurface.Instance;
            if (water != null && water.TrySampleWaterHeight(transform.position, out float wy, out _))
            {
                wasAboveWater = transform.position.y > wy;
            }
            else
            {
                wasAboveWater = true;
            }
        }

        private void SetCollidersEnabled(bool enabledState)
        {
            if (allColliders == null) return;
            for (int i = 0; i < allColliders.Length; i++)
            {
                if (allColliders[i] != null)
                    allColliders[i].enabled = enabledState;
            }
        }

        private void Update()
        {
            float target = isHighlighted ? 1f : 0f;
            highlightAmount = Mathf.MoveTowards(highlightAmount, target, Time.deltaTime * 7f);
            if (rimHighlightMats.Count > 0)
            {
                float pulse = 0.85f + Mathf.Sin(Time.time * 3.4f) * 0.15f;
                float val = highlightAmount * 1.45f * pulse;
                for (int i = 0; i < rimHighlightMats.Count; i++)
                {
                    if (rimHighlightMats[i] != null)
                        rimHighlightMats[i].SetFloat(GlowIntensityId, val);
                }
            }
        }

        private void OnCollisionStay(Collision collision)
        {
            if (isHeld || rb == null || rb.isKinematic) return;
            lastGroundContactTime = Time.time;
            if (!isInWater)
            {
                rb.linearDamping = groundDrag;
                rb.angularDamping = groundAngularDrag;
            }
        }

        private void FixedUpdate()
        {
            if (isHeld || rb == null || rb.isKinematic) return;

            Vector3 currPos = transform.position;
            if (!hasPrevPhysicsPos)
            {
                prevPhysicsPos = currPos;
                hasPrevPhysicsPos = true;
            }

            // Safety reset only if stone falls out of the world entirely
            if (currPos.y < -12f)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.isKinematic = startSettledKinematic;
                transform.position = initialSpawnPos;
                transform.rotation = initialSpawnRot;
                prevPhysicsPos = initialSpawnPos;
                isInWater = false;
                wasAboveWater = true;
                lowSpeedSettleTimer = 0f;
                return;
            }

            // Settle heavy stone firmly once it stops rolling on land (prevents SphereCollider micro-creep on slopes)
            bool touchingGround = (Time.time - lastGroundContactTime) <= 0.14f;
            if (touchingGround && !isInWater)
            {
                rb.linearDamping = groundDrag;
                rb.angularDamping = groundAngularDrag;
                if (rb.linearVelocity.magnitude < settleLinearThreshold &&
                    rb.angularVelocity.magnitude < settleAngularThreshold)
                {
                    lowSpeedSettleTimer += Time.fixedDeltaTime;
                    if (lowSpeedSettleTimer >= settleHoldSeconds)
                    {
                        rb.linearVelocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                        rb.isKinematic = true;
                        lowSpeedSettleTimer = 0f;
                        prevPhysicsPos = currPos;
                        return;
                    }
                }
                else
                {
                    lowSpeedSettleTimer = 0f;
                }
            }
            else if (!isInWater)
            {
                rb.linearDamping = airDrag;
                rb.angularDamping = airAngularDrag;
                lowSpeedSettleTimer = 0f;
            }

            var water = RabbitKingdomWaterSurface.Instance;
            if (water == null)
            {
                prevPhysicsPos = currPos;
                return;
            }

            if (water.TrySampleWaterHeight(currPos, out float waterY, out _))
            {
                bool crossedDownIntoWater = wasAboveWater && currPos.y <= waterY;
                if (crossedDownIntoWater)
                {
                    // Interpolate exact (x, waterY, z) intersection point along prev -> curr trajectory so splash appears IMMEDIATELY where stone hits!
                    float t = Mathf.InverseLerp(prevPhysicsPos.y, currPos.y, waterY);
                    Vector3 entryPos = Vector3.Lerp(prevPhysicsPos, currPos, Mathf.Clamp01(t));
                    entryPos.y = waterY;

                    float groundY = water.SampleSolidGroundHeight(entryPos, transform);
                    bool realWater = waterY > groundY + 0.06f;
                    if (realWater && Time.time - lastSplashTime > 0.30f)
                    {
                        float impactSpeed = rb.linearVelocity.magnitude;
                        if (impactSpeed >= minSplashSpeed)
                        {
                            float splashScale = Mathf.Clamp(0.65f + impactSpeed / 10.5f, 0.75f, 1.95f);
                            water.SpawnWaterSplash(entryPos, splashScale);
                            lastSplashTime = Time.time;
                        }
                    }

                    if (realWater)
                    {
                        wasAboveWater = false;
                        if (!isInWater)
                        {
                            isInWater = true;
                            rb.linearDamping = waterDrag;
                            rb.angularDamping = waterAngularDrag;
                        }
                    }
                }
                else if (currPos.y > waterY + 0.12f)
                {
                    wasAboveWater = true;
                    if (isInWater)
                    {
                        isInWater = false;
                        rb.linearDamping = touchingGround ? groundDrag : airDrag;
                        rb.angularDamping = touchingGround ? groundAngularDrag : airAngularDrag;
                    }
                }
            }

            prevPhysicsPos = currPos;
        }

        private void AttachHighlightRimShells()
        {
            Shader rimShader = Shader.Find("Custom/URP_ArmillaryRimGlow");
            if (rimShader == null) return;

            MeshFilter[] mfs = GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < mfs.Length; i++)
            {
                MeshFilter mf = mfs[i];
                if (mf == null || mf.sharedMesh == null || mf.name == "Stone_OutlineGlow_Shell") continue;

                GameObject shell = new GameObject("Stone_OutlineGlow_Shell");
                shell.transform.SetParent(mf.transform, false);
                shell.transform.localPosition = Vector3.zero;
                shell.transform.localRotation = Quaternion.identity;
                shell.transform.localScale = Vector3.one;

                MeshFilter smf = shell.AddComponent<MeshFilter>();
                smf.sharedMesh = mf.sharedMesh;
                MeshRenderer smr = shell.AddComponent<MeshRenderer>();
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                smr.receiveShadows = false;

                Material rimMat = new Material(rimShader);
                rimMat.SetColor(GlowColorId, highlightGlowColor);
                rimMat.SetFloat(GlowIntensityId, 0f);
                rimMat.SetFloat("_RimPower", 2.4f);
                rimMat.SetFloat("_ShellInflate", 0.012f);

                int subCount = Mathf.Max(1, mf.sharedMesh.subMeshCount);
                Material[] mats = new Material[subCount];
                for (int s = 0; s < subCount; s++) mats[s] = rimMat;
                smr.sharedMaterials = mats;

                rimHighlightMats.Add(rimMat);
            }
        }
    }
}
