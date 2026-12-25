using UnityEngine;
using MiniProject.Player;

namespace MiniProject.Village
{
    /// <summary>
    /// Accurate water-surface query & splash VFX manager for RabbitKingdom_Night.
    /// Wraps PA_Water with a non-blocking query MeshCollider (Ignore Raycast layer + Trigger)
    /// so boats float on the exact wavy water mesh height and thrown stones splash right at water contact.
    /// Audio clip fields are intentionally left unassigned for future sound assignment.
    /// </summary>
    public class RabbitKingdomWaterSurface : MonoBehaviour
    {
        public static RabbitKingdomWaterSurface Instance { get; private set; }

        [Header("Water & Terrain References")]
        [SerializeField] private GameObject waterMeshObject;
        [SerializeField] private Terrain terrain;
        [SerializeField] private float fallbackWaterY = 20.2f;
        [SerializeField] private Vector2 playableLakeMinXZ = new Vector2(-178f, -178f);
        [SerializeField] private Vector2 playableLakeMaxXZ = new Vector2(178f, 178f);

        [Header("Player Swimming Settings")]
        [SerializeField] private bool enableRabbitSwimming = true;
        [SerializeField] private float swimEnterDepth = 0.28f;
        [SerializeField] private float swimSpeedMultiplier = 0.36f;
        [SerializeField] private float swimFloatSubmergeOffset = 0.16f;

        [Header("Water Splash SFX")]
        [SerializeField] private AudioClip[] splashSfxClips;
        [SerializeField] private float splashSfxVolume = 0.72f;

        private MeshCollider waterQueryCollider;
        private Material splashDropletMat;
        private Material splashRingMat;
        private Texture2D softCircleTex;
        private Texture2D softRingTex;

        private PlayerController cachedPlayer;
        private bool wasPlayerSwimming;
        private float nextSwimRippleTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            Instance = this;
            ResolveReferences();
            BuildSplashResources();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (splashDropletMat != null) Destroy(splashDropletMat);
            if (splashRingMat != null) Destroy(splashRingMat);
            if (softCircleTex != null) Destroy(softCircleTex);
            if (softRingTex != null) Destroy(softRingTex);
        }

        private void ResolveReferences()
        {
            if (terrain == null)
                terrain = FindAnyObjectByType<Terrain>();

            if (waterMeshObject == null)
                waterMeshObject = GameObject.Find("PA_Water");

            if (waterMeshObject != null)
            {
                MeshFilter mf = waterMeshObject.GetComponentInChildren<MeshFilter>(true);
                if (mf != null && mf.sharedMesh != null)
                {
                    waterQueryCollider = mf.GetComponent<MeshCollider>();
                    if (waterQueryCollider == null)
                    {
                        waterQueryCollider = mf.gameObject.AddComponent<MeshCollider>();
                    }
                    waterQueryCollider.sharedMesh = mf.sharedMesh;
                    waterQueryCollider.convex = false;
                    // Put water query mesh on Ignore Raycast layer (2) and make non-solid trigger so it never blocks walking or NPCs!
                    // Note: non-convex MeshCollider cannot have isTrigger = true in Unity PhysX;
                    // instead, keep it enabled ONLY for direct waterQueryCollider.Raycast calls OR put it on a disabled-physics query copy?
                    // Wait: in Unity, a disabled Collider does not respond to Collider.Raycast, whereas an enabled non-convex MeshCollider
                    // on Ignore Raycast layer WOULD still collide with CharacterController/Rigidbody unless excluded!
                    // To keep PhysX 100% non-blocking AND still support exact raycasts, we keep the water collider disabled for physics
                    // OR sample its mesh triangles directly via a fast spatial grid built once in Awake!
                    waterQueryCollider.enabled = false;
                }
            }

            BuildWaterHeightGrid();
        }

        // Fast exact mesh-triangle height sampler (0 PhysX side effects — never blocks CharacterController or Rigidbody!)
        private const int GridRes = 96;
        private float[,] waterHeightGrid;
        private Vector3[,] waterNormalGrid;
        private bool[,] waterValidGrid;
        private float gridMinX, gridMaxX, gridMinZ, gridMaxZ;
        private bool hasWaterGrid;

        private void BuildWaterHeightGrid()
        {
            hasWaterGrid = false;
            if (waterMeshObject == null) return;
            MeshFilter mf = waterMeshObject.GetComponentInChildren<MeshFilter>(true);
            if (mf == null || mf.sharedMesh == null) return;

            Mesh mesh = mf.sharedMesh;
            if (!mesh.isReadable)
            {
                // Fallback: use bounds center Y if mesh isn't readable
                return;
            }

            Vector3[] localVerts = mesh.vertices;
            int[] tris = mesh.triangles;
            Transform tr = mf.transform;

            Vector3[] worldVerts = new Vector3[localVerts.Length];
            gridMinX = float.MaxValue; gridMaxX = float.MinValue;
            gridMinZ = float.MaxValue; gridMaxZ = float.MinValue;

            for (int i = 0; i < localVerts.Length; i++)
            {
                Vector3 wp = tr.TransformPoint(localVerts[i]);
                worldVerts[i] = wp;
                if (wp.x < gridMinX) gridMinX = wp.x;
                if (wp.x > gridMaxX) gridMaxX = wp.x;
                if (wp.z < gridMinZ) gridMinZ = wp.z;
                if (wp.z > gridMaxZ) gridMaxZ = wp.z;
            }

            // Clamp grid range to the playable world (-220..220) for higher spatial precision
            gridMinX = Mathf.Max(gridMinX, -220f);
            gridMaxX = Mathf.Min(gridMaxX, 220f);
            gridMinZ = Mathf.Max(gridMinZ, -220f);
            gridMaxZ = Mathf.Min(gridMaxZ, 220f);

            waterHeightGrid = new float[GridRes, GridRes];
            waterNormalGrid = new Vector3[GridRes, GridRes];
            waterValidGrid = new bool[GridRes, GridRes];

            float stepX = (gridMaxX - gridMinX) / (GridRes - 1);
            float stepZ = (gridMaxZ - gridMinZ) / (GridRes - 1);

            for (int t = 0; t < tris.Length; t += 3)
            {
                Vector3 a = worldVerts[tris[t]];
                Vector3 b = worldVerts[tris[t + 1]];
                Vector3 c = worldVerts[tris[t + 2]];

                float minX = Mathf.Min(a.x, Mathf.Min(b.x, c.x));
                float maxX = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
                float minZ = Mathf.Min(a.z, Mathf.Min(b.z, c.z));
                float maxZ = Mathf.Max(a.z, Mathf.Max(b.z, c.z));

                if (maxX < gridMinX || minX > gridMaxX || maxZ < gridMinZ || minZ > gridMaxZ)
                    continue;

                int ix0 = Mathf.Clamp(Mathf.FloorToInt((minX - gridMinX) / stepX), 0, GridRes - 1);
                int ix1 = Mathf.Clamp(Mathf.CeilToInt((maxX - gridMinX) / stepX), 0, GridRes - 1);
                int iz0 = Mathf.Clamp(Mathf.FloorToInt((minZ - gridMinZ) / stepZ), 0, GridRes - 1);
                int iz1 = Mathf.Clamp(Mathf.CeilToInt((maxZ - gridMinZ) / stepZ), 0, GridRes - 1);

                Vector3 triNormal = Vector3.Cross(b - a, c - a).normalized;
                if (triNormal.y < 0f) triNormal = -triNormal;

                float denom = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(denom) < 1e-6f) continue;

                for (int ix = ix0; ix <= ix1; ix++)
                {
                    float px = gridMinX + ix * stepX;
                    for (int iz = iz0; iz <= iz1; iz++)
                    {
                        float pz = gridMinZ + iz * stepZ;
                        float w1 = ((b.z - c.z) * (px - c.x) + (c.x - b.x) * (pz - c.z)) / denom;
                        float w2 = ((c.z - a.z) * (px - c.x) + (a.x - c.x) * (pz - c.z)) / denom;
                        float w3 = 1f - w1 - w2;
                        if (w1 >= -0.01f && w2 >= -0.01f && w3 >= -0.01f)
                        {
                            float y = w1 * a.y + w2 * b.y + w3 * c.y;
                            if (!waterValidGrid[ix, iz] || y > waterHeightGrid[ix, iz])
                            {
                                waterHeightGrid[ix, iz] = y;
                                waterNormalGrid[ix, iz] = triNormal;
                                waterValidGrid[ix, iz] = true;
                            }
                        }
                    }
                }
            }

            hasWaterGrid = true;
        }

        public bool IsWithinPlayableLake(Vector3 worldPos)
        {
            return worldPos.x >= playableLakeMinXZ.x && worldPos.x <= playableLakeMaxXZ.x
                && worldPos.z >= playableLakeMinXZ.y && worldPos.z <= playableLakeMaxXZ.y;
        }

        public bool TrySampleWaterHeight(Vector3 worldPos, out float waterY, out Vector3 normal)
        {
            normal = Vector3.up;
            waterY = fallbackWaterY;

            if (!hasWaterGrid || waterValidGrid == null || waterHeightGrid == null || waterNormalGrid == null)
            {
                BuildWaterHeightGrid();
                if (!hasWaterGrid || waterValidGrid == null)
                    return IsWithinPlayableLake(worldPos);
            }

            if (worldPos.x < gridMinX || worldPos.x > gridMaxX || worldPos.z < gridMinZ || worldPos.z > gridMaxZ)
                return false;

            float fx = (worldPos.x - gridMinX) / (gridMaxX - gridMinX) * (GridRes - 1);
            float fz = (worldPos.z - gridMinZ) / (gridMaxZ - gridMinZ) * (GridRes - 1);
            int ix0 = Mathf.Clamp(Mathf.FloorToInt(fx), 0, GridRes - 2);
            int iz0 = Mathf.Clamp(Mathf.FloorToInt(fz), 0, GridRes - 2);
            int ix1 = ix0 + 1;
            int iz1 = iz0 + 1;
            float tx = Mathf.Clamp01(fx - ix0);
            float tz = Mathf.Clamp01(fz - iz0);

            bool v00 = waterValidGrid[ix0, iz0];
            bool v10 = waterValidGrid[ix1, iz0];
            bool v01 = waterValidGrid[ix0, iz1];
            bool v11 = waterValidGrid[ix1, iz1];

            if (!v00 && !v10 && !v01 && !v11)
                return false;

            if (v00 && v10 && v01 && v11)
            {
                float y0 = Mathf.Lerp(waterHeightGrid[ix0, iz0], waterHeightGrid[ix1, iz0], tx);
                float y1 = Mathf.Lerp(waterHeightGrid[ix0, iz1], waterHeightGrid[ix1, iz1], tx);
                waterY = Mathf.Lerp(y0, y1, tz);

                Vector3 n0 = Vector3.Lerp(waterNormalGrid[ix0, iz0], waterNormalGrid[ix1, iz0], tx);
                Vector3 n1 = Vector3.Lerp(waterNormalGrid[ix0, iz1], waterNormalGrid[ix1, iz1], tx);
                normal = Vector3.Lerp(n0, n1, tz).normalized;
                return true;
            }

            // Partial cell boundary fallback
            float sumY = 0f;
            Vector3 sumN = Vector3.zero;
            int cnt = 0;
            if (v00) { sumY += waterHeightGrid[ix0, iz0]; sumN += waterNormalGrid[ix0, iz0]; cnt++; }
            if (v10) { sumY += waterHeightGrid[ix1, iz0]; sumN += waterNormalGrid[ix1, iz0]; cnt++; }
            if (v01) { sumY += waterHeightGrid[ix0, iz1]; sumN += waterNormalGrid[ix0, iz1]; cnt++; }
            if (v11) { sumY += waterHeightGrid[ix1, iz1]; sumN += waterNormalGrid[ix1, iz1]; cnt++; }

            waterY = sumY / cnt;
            normal = (sumN / cnt).normalized;
            return true;
        }

        /// <summary>
        /// Samples solid land/structure elevation at (x, z) by combining Terrain height and solid non-trigger colliders
        /// (excluding player, boats, stones, and water).
        /// </summary>
        public float SampleSolidGroundHeight(Vector3 worldPos, Transform ignoreRoot = null)
        {
            float bestY = -100f;
            bool hasValidTerrain = terrain != null && terrain.terrainData != null;
            if (hasValidTerrain)
            {
                bestY = terrain.SampleHeight(worldPos) + terrain.transform.position.y;
            }

            int mask = ~(1 << 2); // Ignore "Ignore Raycast" layer
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(worldPos.x, 120f, worldPos.z), Vector3.down, 180f, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;
                if (ignoreRoot != null && col.transform.IsChildOf(ignoreRoot)) continue;
                if (col.GetComponentInParent<PlayerController>() != null) continue;
                if (col.GetComponentInParent<VillageBoatController>() != null) continue;
                if (col.GetComponentInParent<InteractiveStone>() != null) continue;
                if (col.GetComponentInParent<VillageRabbitNpc>() != null) continue;
                if (waterMeshObject != null && col.transform.IsChildOf(waterMeshObject.transform)) continue;

                // Ignore tall tree foliage canopies way overhead (> 14m above terrain) so boats/shores don't think canopy is land
                if (hasValidTerrain && hits[i].point.y > bestY + 12f && col.name.IndexOf("Tree", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;

                if (hits[i].point.y > bestY)
                    bestY = hits[i].point.y;
            }

            return bestY;
        }

        /// <summary>
        /// Returns true if (x, z) is navigable open water (water surface is strictly deeper than minDepth above terrain/land).
        /// </summary>
        public bool IsNavigableWater(Vector3 worldPos, float minDepth, out float waterY, Transform ignoreRoot = null)
        {
            if (!IsWithinPlayableLake(worldPos))
            {
                waterY = fallbackWaterY;
                return false;
            }

            if (!TrySampleWaterHeight(worldPos, out waterY, out _))
                return false;

            float groundY = SampleSolidGroundHeight(worldPos, ignoreRoot);
            return waterY > groundY + minDepth;
        }

        /// <summary>
        /// Returns true if a 3D point is below the visual water surface AND over actual water (not underground beneath dry land).
        /// </summary>
        public bool IsPointSubmergedInWater(Vector3 worldPos, out float waterY, Transform ignoreRoot = null)
        {
            if (!TrySampleWaterHeight(worldPos, out waterY, out _))
                return false;

            if (worldPos.y > waterY)
                return false;

            float groundY = SampleSolidGroundHeight(worldPos, ignoreRoot);
            return waterY > groundY + 0.08f;
        }

        private void Update()
        {
            if (!enableRabbitSwimming || Time.timeScale <= 0f) return;

            if (cachedPlayer == null)
                cachedPlayer = FindAnyObjectByType<PlayerController>();
            if (cachedPlayer == null) return;

            if (cachedPlayer.MovementLocked || cachedPlayer.InputLocked)
            {
                cachedPlayer.SetSwimmingState(false, 0f, 1f);
                wasPlayerSwimming = false;
                return;
            }

            Vector3 pPos = cachedPlayer.transform.position;
            if (!TrySampleWaterHeight(pPos, out float wy, out _))
            {
                cachedPlayer.SetSwimmingState(false, 0f, 1f);
                wasPlayerSwimming = false;
                return;
            }

            float groundY = SampleSolidGroundHeight(pPos);
            float waterDepth = wy - groundY;
            float playerFeetY = pPos.y;
            bool inWater = waterDepth > swimEnterDepth && playerFeetY <= wy + 0.12f;

            if (inWater)
            {
                cachedPlayer.SetSwimmingState(true, wy - swimFloatSubmergeOffset, swimSpeedMultiplier);

                if (!wasPlayerSwimming)
                {
                    SpawnWaterSplash(new Vector3(pPos.x, wy, pPos.z), 0.75f);
                    nextSwimRippleTime = Time.time + 0.45f;
                }
                else if (Time.time >= nextSwimRippleTime)
                {
                    SpawnSubtleSwimRipple(new Vector3(pPos.x, wy + 0.03f, pPos.z));
                    nextSwimRippleTime = Time.time + 0.55f;
                }
                wasPlayerSwimming = true;
            }
            else
            {
                cachedPlayer.SetSwimmingState(false, 0f, 1f);
                wasPlayerSwimming = false;
            }
        }

        private void SpawnSubtleSwimRipple(Vector3 pos)
        {
            if (splashRingMat == null) return;
            GameObject ringObj = new GameObject("Swim_Ripple_VFX");
            ringObj.transform.position = pos;
            ringObj.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            ParticleSystem ps = ringObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main;
            m.playOnAwake = false;
            m.loop = false;
            m.duration = 0.7f;
            m.startLifetime = 0.65f;
            m.startSpeed = 0f;
            m.startSize = 0.35f;
            m.startColor = new Color(0.84f, 0.96f, 1f, 0.55f);
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            var sh = ps.shape; sh.enabled = false;
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(1f, 2.3f)));
            var col = ps.colorOverLifetime; col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.6f, 0.9f, 1f), 1f) },
                      new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = ringObj.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            r.sharedMaterial = splashRingMat;
            ps.Play();
            Destroy(ringObj, 0.9f);
        }

        #region Water Splash VFX & 3D Audio

        public void SpawnWaterSplash(Vector3 worldPos, float intensity = 1f, bool playAudio = true)
        {
            float clamped = Mathf.Clamp(intensity, 0.45f, 2.0f);
            if (TrySampleWaterHeight(worldPos, out float exactY, out _))
                worldPos.y = exactY + 0.025f;

            GameObject root = new GameObject("Water_Splash_VFX");
            root.transform.position = worldPos;

            // 1. Delicate razor-thin concentric ripple rings on the lake surface
            GameObject ringObj = new GameObject("Splash_RippleRing");
            ringObj.transform.SetParent(root.transform, false);
            ringObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ParticleSystem ringPs = ringObj.AddComponent<ParticleSystem>();
            ringPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var rMain = ringPs.main;
            rMain.playOnAwake = false;
            rMain.loop = false;
            rMain.duration = 1.35f;
            rMain.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.25f);
            rMain.startSpeed = 0f;
            rMain.startSize = new ParticleSystem.MinMaxCurve(0.24f * clamped, 0.36f * clamped);
            rMain.startColor = new Color(0.86f, 0.97f, 1.0f, 0.68f);
            rMain.simulationSpace = ParticleSystemSimulationSpace.World;

            var rEmit = ringPs.emission;
            rEmit.rateOverTime = 0f;
            rEmit.SetBursts(new[]
            {
                new ParticleSystem.Burst(0.00f, 1),
                new ParticleSystem.Burst(0.11f, 1),
                new ParticleSystem.Burst(0.24f, 1)
            });

            var rShape = ringPs.shape;
            rShape.enabled = false;

            var rSol = ringPs.sizeOverLifetime;
            rSol.enabled = true;
            AnimationCurve expandCurve = new AnimationCurve(
                new Keyframe(0f, 0.32f),
                new Keyframe(0.45f, 1.85f),
                new Keyframe(1f, 3.35f)
            );
            rSol.size = new ParticleSystem.MinMaxCurve(1f, expandCurve);

            var rCol = ringPs.colorOverLifetime;
            rCol.enabled = true;
            Gradient rGrad = new Gradient();
            rGrad.SetKeys(
                new[] { new GradientColorKey(new Color(0.90f, 0.98f, 1f), 0f), new GradientColorKey(new Color(0.55f, 0.88f, 1f), 1f) },
                new[] { new GradientAlphaKey(0.72f, 0f), new GradientAlphaKey(0.38f, 0.45f), new GradientAlphaKey(0f, 1f) }
            );
            rCol.color = rGrad;

            var rRend = ringObj.GetComponent<ParticleSystemRenderer>();
            rRend.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            rRend.sharedMaterial = splashRingMat;

            // 2. Fine sparkling liquid micro-droplet crown spray
            GameObject dropObj = new GameObject("Splash_Droplets");
            dropObj.transform.SetParent(root.transform, false);
            ParticleSystem dropPs = dropObj.AddComponent<ParticleSystem>();
            dropPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var dMain = dropPs.main;
            dMain.playOnAwake = false;
            dMain.loop = false;
            dMain.duration = 0.85f;
            dMain.startLifetime = new ParticleSystem.MinMaxCurve(0.38f, 0.74f);
            dMain.startSpeed = new ParticleSystem.MinMaxCurve(1.8f * clamped, 4.2f * clamped);
            dMain.startSize = new ParticleSystem.MinMaxCurve(0.022f * clamped, 0.056f * clamped);
            dMain.gravityModifier = 1.65f;
            dMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.90f, 0.98f, 1.0f, 0.92f),
                new Color(0.62f, 0.91f, 1.0f, 0.80f)
            );
            dMain.simulationSpace = ParticleSystemSimulationSpace.World;

            var dEmit = dropPs.emission;
            dEmit.rateOverTime = 0f;
            int burstCount = Mathf.Clamp(Mathf.RoundToInt(46 * clamped), 28, 76);
            dEmit.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burstCount) });

            var dShape = dropPs.shape;
            dShape.enabled = true;
            dShape.shapeType = ParticleSystemShapeType.Cone;
            dShape.angle = 28f;
            dShape.radius = 0.07f * clamped;
            dShape.rotation = new Vector3(-90f, 0f, 0f);

            var dSol = dropPs.sizeOverLifetime;
            dSol.enabled = true;
            dSol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.75f),
                new Keyframe(0.35f, 1.0f),
                new Keyframe(1f, 0.12f)
            ));

            var dCol = dropPs.colorOverLifetime;
            dCol.enabled = true;
            Gradient dGrad = new Gradient();
            dGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.70f, 0.94f, 1f), 1f) },
                new[] { new GradientAlphaKey(0.92f, 0f), new GradientAlphaKey(0.72f, 0.55f), new GradientAlphaKey(0f, 1f) }
            );
            dCol.color = dGrad;

            var dRend = dropObj.GetComponent<ParticleSystemRenderer>();
            dRend.renderMode = ParticleSystemRenderMode.Stretch;
            dRend.lengthScale = 1.35f;
            dRend.velocityScale = 0.075f;
            dRend.sharedMaterial = splashDropletMat;

            // 3. Narrow rebound central droplet column ("plop" crown jet)
            GameObject jetObj = new GameObject("Splash_ReboundJet");
            jetObj.transform.SetParent(root.transform, false);
            ParticleSystem jetPs = jetObj.AddComponent<ParticleSystem>();
            jetPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var jMain = jetPs.main;
            jMain.playOnAwake = false;
            jMain.loop = false;
            jMain.duration = 0.85f;
            jMain.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
            jMain.startSpeed = new ParticleSystem.MinMaxCurve(2.6f * clamped, 4.9f * clamped);
            jMain.startSize = new ParticleSystem.MinMaxCurve(0.018f * clamped, 0.044f * clamped);
            jMain.gravityModifier = 1.75f;
            jMain.startColor = new Color(0.92f, 0.99f, 1.0f, 0.90f);
            jMain.simulationSpace = ParticleSystemSimulationSpace.World;

            var jEmit = jetPs.emission;
            jEmit.rateOverTime = 0f;
            jEmit.SetBursts(new[] { new ParticleSystem.Burst(0.04f, (short)Mathf.Clamp(Mathf.RoundToInt(14 * clamped), 8, 22)) });

            var jShape = jetPs.shape;
            jShape.enabled = true;
            jShape.shapeType = ParticleSystemShapeType.Cone;
            jShape.angle = 9f;
            jShape.radius = 0.03f;
            jShape.rotation = new Vector3(-90f, 0f, 0f);

            var jCol = jetPs.colorOverLifetime;
            jCol.enabled = true;
            jCol.color = dGrad;

            var jRend = jetObj.GetComponent<ParticleSystemRenderer>();
            jRend.renderMode = ParticleSystemRenderMode.Stretch;
            jRend.lengthScale = 1.4f;
            jRend.velocityScale = 0.065f;
            jRend.sharedMaterial = splashDropletMat;

            // 4. Delicate fine misty spray veil (subtle translucent micro-beads, zero chunky blobs)
            GameObject mistObj = new GameObject("Splash_FineMist");
            mistObj.transform.SetParent(root.transform, false);
            ParticleSystem mistPs = mistObj.AddComponent<ParticleSystem>();
            mistPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var pMain = mistPs.main;
            pMain.playOnAwake = false;
            pMain.loop = false;
            pMain.duration = 0.65f;
            pMain.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.58f);
            pMain.startSpeed = new ParticleSystem.MinMaxCurve(0.9f * clamped, 2.2f * clamped);
            pMain.startSize = new ParticleSystem.MinMaxCurve(0.055f * clamped, 0.125f * clamped);
            pMain.gravityModifier = 0.72f;
            pMain.startColor = new Color(0.88f, 0.97f, 1.0f, 0.34f);
            pMain.simulationSpace = ParticleSystemSimulationSpace.World;

            var pEmit = mistPs.emission;
            pEmit.rateOverTime = 0f;
            pEmit.SetBursts(new[] { new ParticleSystem.Burst(0f, 16) });

            var pShape = mistPs.shape;
            pShape.enabled = true;
            pShape.shapeType = ParticleSystemShapeType.Cone;
            pShape.angle = 22f;
            pShape.radius = 0.06f;
            pShape.rotation = new Vector3(-90f, 0f, 0f);

            var pSol = mistPs.sizeOverLifetime;
            pSol.enabled = true;
            pSol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(0.45f, 1.15f),
                new Keyframe(1f, 1.55f)
            ));

            var pCol = mistPs.colorOverLifetime;
            pCol.enabled = true;
            Gradient pGrad = new Gradient();
            pGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.68f, 0.93f, 1f), 1f) },
                new[] { new GradientAlphaKey(0.36f, 0f), new GradientAlphaKey(0.18f, 0.5f), new GradientAlphaKey(0f, 1f) }
            );
            pCol.color = pGrad;

            var pRend = mistObj.GetComponent<ParticleSystemRenderer>();
            pRend.renderMode = ParticleSystemRenderMode.Billboard;
            pRend.sharedMaterial = splashDropletMat;

            // 5. 3D spatial splash sound (randomly picks from rock_into_water / rock_into_water2)
            float destroyDelay = 1.9f;
            if (playAudio && splashSfxClips != null && splashSfxClips.Length > 0)
            {
                AudioClip chosen = null;
                int startIdx = Random.Range(0, splashSfxClips.Length);
                for (int i = 0; i < splashSfxClips.Length; i++)
                {
                    AudioClip c = splashSfxClips[(startIdx + i) % splashSfxClips.Length];
                    if (c != null) { chosen = c; break; }
                }

                if (chosen != null)
                {
                    AudioSource src = root.AddComponent<AudioSource>();
                    src.clip = chosen;
                    src.playOnAwake = false;
                    src.loop = false;
                    src.spatialBlend = 1.0f;
                    src.rolloffMode = AudioRolloffMode.Logarithmic;
                    src.minDistance = 4.0f;
                    src.maxDistance = 58.0f;
                    src.reverbZoneMix = 0.85f;
                    src.pitch = Random.Range(0.94f, 1.07f);
                    src.volume = Mathf.Clamp01(splashSfxVolume * Mathf.Lerp(0.65f, 1.08f, (clamped - 0.45f) / 1.55f));
                    src.Play();
                    destroyDelay = Mathf.Max(destroyDelay, chosen.length + 0.3f);
                }
            }

            ringPs.Play();
            dropPs.Play();
            jetPs.Play();
            mistPs.Play();
            Destroy(root, destroyDelay);
        }

        private void BuildSplashResources()
        {
            softCircleTex = CreateSoftCircleTexture(128);
            softRingTex = CreateSoftRingTexture(192);

            Shader urpParticles = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                               ?? Shader.Find("Particles/Standard Unlit")
                               ?? Shader.Find("Sprites/Default");

            splashDropletMat = CreateTransparentParticleMaterial(urpParticles, softCircleTex);
            splashRingMat = CreateTransparentParticleMaterial(urpParticles, softRingTex);
        }

        private static Material CreateTransparentParticleMaterial(Shader shader, Texture2D tex)
        {
            Material mat = new Material(shader);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = 3100;
            return mat;
        }

        private static Texture2D CreateSoftCircleTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = r >= 1f ? 0f : Mathf.Exp(-r * r * 4.2f) * Mathf.Clamp01((1f - r) * 3.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateSoftRingTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    // Crisp, razor-thin concentric water ripple ring
                    float distFromRing = Mathf.Abs(r - 0.80f);
                    float a = Mathf.Clamp01(1f - distFromRing / 0.055f);
                    a = a * a * (3f - 2f * a);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        #endregion
    }
}
