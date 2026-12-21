using UnityEngine;

namespace MiniProject.Player
{
    /// <summary>
    /// 4.D.3 Character Particle Effects & Sound Effects Controller (synced with Level 1 audio style):
    ///   1. Walking / Running -> RunDust_Particles + looping Level 1 walk/run clips (no repetitive thud!)
    ///   2. Jumping           -> JumpBurst_Particles + Level 1 Jump2 clip
    ///   3. Landing           -> LandShock_Particles (visual shockwave on real jumps/drops; noisy landing SFX muted by default!)
    /// </summary>
    public class CharacterVfxSfxController : MonoBehaviour
    {
        [Header("Level 1 Synced Movement Audio Clips")]
        [SerializeField] private AudioClip walkAudioClip;
        [SerializeField] private AudioClip runAudioClip;
        [SerializeField] private AudioClip jumpClip;
        [SerializeField] private AudioClip landClip;

        [Header("Volumes & Timing")]
        [Range(0f, 1f)] [SerializeField] private float walkVolume = 0.50f;
        [Range(0f, 1f)] [SerializeField] private float runVolume = 0.72f;
        [SerializeField] private float runPitchFallback = 1.35f;
        [Range(0f, 1f)] [SerializeField] private float jumpVolume = 0.75f;
        [SerializeField] private bool playLandingSfx = false;
        [Range(0f, 1f)] [SerializeField] private float landVolume = 0.35f;
        [SerializeField] private float walkDustInterval = 0.38f;
        [SerializeField] private float sprintDustInterval = 0.24f;

        [Header("Particle Systems (Auto-created at feet if empty)")]
        [SerializeField] private ParticleSystem runDustParticles;
        [SerializeField] private ParticleSystem jumpBurstParticles;
        [SerializeField] private ParticleSystem landShockParticles;

        private AudioSource movementAudioSource;
        private AudioSource sfxSource;
        private CharacterController cc;
        private Material sharedSoftParticleMat;
        private Texture2D softCircleTex;
        private float dustTimer;
        private bool wasEffectivelyGrounded = true;
        private bool jumpedWhileAirborne = false;
        private float airborneTime = 0f;
        private float peakFallSpeed;
        private float airborneStartY;

        public void ConfigureSyncedAudio(AudioClip walk, AudioClip run, AudioClip jump, bool enableLandSfx = false)
        {
            walkAudioClip = walk;
            runAudioClip = run;
            jumpClip = jump;
            playLandingSfx = enableLandSfx;
            if (!enableLandSfx) landClip = null;
        }

        private void Awake()
        {
            cc = GetComponent<CharacterController>();
            EnsureAudioSetup();
            EnsureParticleSystems();
        }

        private void OnDisable()
        {
            if (movementAudioSource != null && movementAudioSource.isPlaying)
                movementAudioSource.Stop();
        }

        private void EnsureAudioSetup()
        {
            float footOffsetY = cc != null ? (cc.center.y - cc.height * 0.5f) + 0.08f : 0.08f;
            Transform feetAudio = transform.Find("Character_Feet_Audio");
            GameObject audioHost = feetAudio != null ? feetAudio.gameObject : new GameObject("Character_Feet_Audio");
            if (feetAudio == null) audioHost.transform.SetParent(transform, false);
            audioHost.transform.localPosition = new Vector3(0f, footOffsetY, 0f);

            AudioSource[] existing = audioHost.GetComponents<AudioSource>();
            if (existing.Length >= 2)
            {
                sfxSource = existing[0];
                movementAudioSource = existing[1];
            }
            else if (existing.Length == 1)
            {
                sfxSource = existing[0];
                movementAudioSource = audioHost.AddComponent<AudioSource>();
            }
            else
            {
                sfxSource = audioHost.AddComponent<AudioSource>();
                movementAudioSource = audioHost.AddComponent<AudioSource>();
            }

            Configure3DFootAudio(sfxSource, loop: false);
            Configure3DFootAudio(movementAudioSource, loop: true);

            // Fallbacks only if scene inspector slots were left empty
            if (jumpClip == null) jumpClip = Resources.Load<AudioClip>("SFX/SFX_Jump_Whoosh");
            if (walkAudioClip == null) walkAudioClip = Resources.Load<AudioClip>("SFX/SFX_Footstep_Stone");
        }

        private static void Configure3DFootAudio(AudioSource src, bool loop)
        {
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 1.0f; // 3D positional audio originating at feet
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 1.0f;
            src.maxDistance = 18f;
            src.spread = 22f;
            src.dopplerLevel = 0f;
            src.bypassReverbZones = false;
            src.reverbZoneMix = 1.0f;
        }

        private void EnsureParticleSystems()
        {
            EnsureSoftParticleMaterial();
            float footOffsetY = cc != null ? (cc.center.y - cc.height * 0.5f) + 0.05f : 0.05f;
            Vector3 footLocalPos = new Vector3(0f, footOffsetY, 0f);

            if (runDustParticles == null)
            {
                runDustParticles = CreateCharacterParticleSystem(
                    "RunDust_Particles",
                    footLocalPos,
                    startLifetime: new ParticleSystem.MinMaxCurve(0.35f, 0.65f),
                    startSpeed: new ParticleSystem.MinMaxCurve(0.35f, 0.95f),
                    startSize: new ParticleSystem.MinMaxCurve(0.08f, 0.20f),
                    startColor: new Color(0.76f, 0.78f, 0.84f, 0.55f),
                    shapeType: ParticleSystemShapeType.Circle,
                    shapeRadius: 0.22f,
                    gravityMod: -0.08f,
                    shapeRotX: -90f);
            }

            if (jumpBurstParticles == null)
            {
                jumpBurstParticles = CreateCharacterParticleSystem(
                    "JumpBurst_Particles",
                    footLocalPos,
                    startLifetime: new ParticleSystem.MinMaxCurve(0.40f, 0.75f),
                    startSpeed: new ParticleSystem.MinMaxCurve(1.1f, 2.2f),
                    startSize: new ParticleSystem.MinMaxCurve(0.06f, 0.16f),
                    startColor: new Color(0.68f, 0.88f, 1.0f, 0.78f),
                    shapeType: ParticleSystemShapeType.Cone,
                    shapeRadius: 0.26f,
                    gravityMod: -0.15f,
                    shapeRotX: -90f);
            }

            if (landShockParticles == null)
            {
                landShockParticles = CreateCharacterParticleSystem(
                    "LandShock_Particles",
                    footLocalPos,
                    startLifetime: new ParticleSystem.MinMaxCurve(0.35f, 0.60f),
                    startSpeed: new ParticleSystem.MinMaxCurve(1.4f, 2.8f),
                    startSize: new ParticleSystem.MinMaxCurve(0.10f, 0.24f),
                    startColor: new Color(0.82f, 0.80f, 0.76f, 0.68f),
                    shapeType: ParticleSystemShapeType.Circle,
                    shapeRadius: 0.18f,
                    gravityMod: 0.15f,
                    shapeRotX: 90f);
            }
        }

        private bool IsOnFloorOrStairs(bool ccGrounded)
        {
            if (ccGrounded) return true;
            if (jumpedWhileAirborne && airborneTime < 0.14f) return false;

            float halfH = cc != null ? cc.height * 0.5f : 0.45f;
            float radius = cc != null ? cc.radius * 0.85f : 0.28f;
            Vector3 origin = transform.position + (cc != null ? cc.center : Vector3.up * halfH);
            float castDist = halfH + 0.38f;

            return Physics.SphereCast(origin, radius * 0.55f, Vector3.down, out _, castDist, ~0, QueryTriggerInteraction.Ignore);
        }

        public void NotifyMovement(float horizontalSpeed, bool isSprinting, bool isGrounded, bool justJumped, float currentVerticalSpeed)
        {
            if (justJumped)
            {
                PlayJumpEffects();
                StopMovementLoop();
                jumpedWhileAirborne = true;
                airborneTime = 0f;
                airborneStartY = transform.position.y;
                dustTimer = 0f;
            }

            bool effectivelyGrounded = !justJumped && IsOnFloorOrStairs(isGrounded);

            // Real landing detection: ONLY after an actual jump or genuine high drop (> 2.6m) — NEVER while walking!
            if (!wasEffectivelyGrounded && effectivelyGrounded)
            {
                float dropHeight = airborneStartY - transform.position.y;
                bool realJumpLand = jumpedWhileAirborne && airborneTime > 0.22f;
                bool realHighDrop = !jumpedWhileAirborne && dropHeight > 2.6f && peakFallSpeed > 9.5f && airborneTime > 0.42f;

                if (realJumpLand || realHighDrop)
                {
                    float strength = Mathf.Clamp01((peakFallSpeed - 3.0f) / 9.5f);
                    PlayLandEffects(strength);
                }
                jumpedWhileAirborne = false;
                airborneTime = 0f;
                peakFallSpeed = 0f;
            }
            else if (wasEffectivelyGrounded && !effectivelyGrounded)
            {
                airborneStartY = transform.position.y;
            }

            if (!effectivelyGrounded)
            {
                StopMovementLoop();
                airborneTime += Time.deltaTime;
                if (currentVerticalSpeed < 0f)
                    peakFallSpeed = Mathf.Max(peakFallSpeed, -currentVerticalSpeed);
            }
            else
            {
                peakFallSpeed = 0f;
                airborneTime = 0f;
                jumpedWhileAirborne = false;

                bool isMoving = horizontalSpeed > 0.6f;
                UpdateMovementAudioLoop(isMoving, isSprinting);

                if (isMoving)
                {
                    dustTimer += Time.deltaTime;
                    float interval = isSprinting ? sprintDustInterval : walkDustInterval;
                    if (dustTimer >= interval)
                    {
                        dustTimer = 0f;
                        if (runDustParticles != null)
                            runDustParticles.Emit(isSprinting ? 10 : 5);
                    }
                }
                else
                {
                    dustTimer = walkDustInterval * 0.4f;
                }
            }

            wasEffectivelyGrounded = effectivelyGrounded;
        }

        private void UpdateMovementAudioLoop(bool isMoving, bool isSprinting)
        {
            if (movementAudioSource == null) return;

            if (!isMoving)
            {
                StopMovementLoop();
                return;
            }

            AudioClip targetClip;
            float targetPitch;
            float targetVolume;

            if (isSprinting)
            {
                targetClip = runAudioClip != null ? runAudioClip : walkAudioClip;
                targetPitch = runAudioClip == null ? runPitchFallback : 1.0f;
                targetVolume = runVolume;
            }
            else
            {
                targetClip = walkAudioClip;
                targetPitch = 1.0f;
                targetVolume = walkVolume;
            }

            if (targetClip == null)
            {
                StopMovementLoop();
                return;
            }

            if (movementAudioSource.clip != targetClip)
            {
                movementAudioSource.clip = targetClip;
                movementAudioSource.Play();
            }

            movementAudioSource.pitch = targetPitch;
            movementAudioSource.volume = targetVolume;

            if (!movementAudioSource.isPlaying)
            {
                movementAudioSource.Play();
            }
        }

        private void StopMovementLoop()
        {
            if (movementAudioSource != null && movementAudioSource.isPlaying)
            {
                movementAudioSource.Stop();
            }
        }

        public void PlayJumpEffects()
        {
            if (jumpBurstParticles != null)
            {
                jumpBurstParticles.Emit(18);
            }

            if (sfxSource != null && jumpClip != null)
            {
                sfxSource.pitch = 1.0f;
                sfxSource.PlayOneShot(jumpClip, jumpVolume);
            }
        }

        public void PlayLandEffects(float impactStrength)
        {
            if (landShockParticles != null)
            {
                int count = Mathf.RoundToInt(Mathf.Lerp(12f, 24f, impactStrength));
                landShockParticles.Emit(count);
            }

            // Disabled by default (matching Level 1) so walking/hopping never produces loud noisy landing thuds!
            if (playLandingSfx && sfxSource != null && landClip != null)
            {
                sfxSource.pitch = Mathf.Lerp(1.02f, 0.88f, impactStrength);
                sfxSource.PlayOneShot(landClip, landVolume * Mathf.Lerp(0.6f, 1.0f, impactStrength));
            }
        }

        private ParticleSystem CreateCharacterParticleSystem(
            string goName,
            Vector3 localPos,
            ParticleSystem.MinMaxCurve startLifetime,
            ParticleSystem.MinMaxCurve startSpeed,
            ParticleSystem.MinMaxCurve startSize,
            Color startColor,
            ParticleSystemShapeType shapeType,
            float shapeRadius,
            float gravityMod,
            float shapeRotX)
        {
            GameObject go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(shapeRotX, 0f, 0f);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = startLifetime;
            main.startSpeed = startSpeed;
            main.startSize = startSize;
            main.startColor = startColor;
            main.gravityModifier = gravityMod;
            main.maxParticles = 120;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = shapeType;
            shape.radius = shapeRadius;
            if (shapeType == ParticleSystemShapeType.Cone)
                shape.angle = 32f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 0f));

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = new ParticleSystem.MinMaxGradient(g);

            var rend = go.GetComponent<ParticleSystemRenderer>();
            if (rend != null && sharedSoftParticleMat != null)
            {
                rend.sharedMaterial = sharedSoftParticleMat;
                rend.renderMode = ParticleSystemRenderMode.Billboard;
            }

            return ps;
        }

        private void EnsureSoftParticleMaterial()
        {
            if (sharedSoftParticleMat != null) return;

            int sz = 64;
            softCircleTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            float half = sz * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a;
                    softCircleTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            softCircleTex.Apply();

            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Particles/Standard Unlit")
                    ?? Shader.Find("Sprites/Default");
            if (s != null)
            {
                sharedSoftParticleMat = new Material(s);
                if (sharedSoftParticleMat.HasProperty("_BaseMap"))
                    sharedSoftParticleMat.SetTexture("_BaseMap", softCircleTex);
                else if (sharedSoftParticleMat.HasProperty("_MainTex"))
                    sharedSoftParticleMat.SetTexture("_MainTex", softCircleTex);
                if (sharedSoftParticleMat.HasProperty("_Surface"))
                    sharedSoftParticleMat.SetFloat("_Surface", 1f);
                sharedSoftParticleMat.renderQueue = 3000;
            }
        }
    }
}
