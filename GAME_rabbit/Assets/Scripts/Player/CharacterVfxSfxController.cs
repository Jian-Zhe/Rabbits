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
        [Range(0f, 5f)] [SerializeField] private float walkVolume = 0.50f;
        [Range(0f, 5f)] [SerializeField] private float runVolume = 0.72f;
        [SerializeField] private float runPitchFallback = 1.35f;
        [SerializeField] private bool playJumpSfx = false;
        [Range(0f, 5f)] [SerializeField] private float jumpVolume = 0.42f;
        [SerializeField] private bool playLandingSfx = true;
        [Range(0f, 5f)] [SerializeField] private float landVolume = 0.42f;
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

        public void ConfigureSyncedAudio(AudioClip walk, AudioClip run, AudioClip land = null, bool enableLandSfx = true, bool enableJumpSfx = false)
        {
            walkAudioClip = walk;
            runAudioClip = run;
            playJumpSfx = enableJumpSfx;
            jumpClip = enableJumpSfx ? land : null;
            playLandingSfx = enableLandSfx && land != null;
            landClip = enableLandSfx ? land : null;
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

            Configure3DFootAudio(sfxSource, loop: false, bypassReverb: true);
            Configure3DFootAudio(movementAudioSource, loop: true, bypassReverb: false);
        }

        private static void Configure3DFootAudio(AudioSource src, bool loop, bool bypassReverb)
        {
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 1.0f; // 3D positional audio originating at feet
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 1.0f;
            src.maxDistance = 18f;
            src.spread = 22f;
            src.dopplerLevel = 0f;
            src.bypassReverbZones = bypassReverb;
            src.reverbZoneMix = bypassReverb ? 0f : 1.0f;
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
                    startLifetime: new ParticleSystem.MinMaxCurve(0.24f, 0.46f),
                    startSpeed: new ParticleSystem.MinMaxCurve(0.25f, 0.65f),
                    startSize: new ParticleSystem.MinMaxCurve(0.020f, 0.052f),
                    startColor: new Color(0.80f, 0.82f, 0.86f, 0.45f),
                    shapeType: ParticleSystemShapeType.Circle,
                    shapeRadius: 0.16f,
                    gravityMod: -0.05f,
                    shapeRotX: -90f);
            }

            if (jumpBurstParticles == null)
            {
                jumpBurstParticles = CreateCharacterParticleSystem(
                    "JumpBurst_Particles",
                    footLocalPos,
                    startLifetime: new ParticleSystem.MinMaxCurve(0.24f, 0.44f),
                    startSpeed: new ParticleSystem.MinMaxCurve(0.55f, 1.25f),
                    startSize: new ParticleSystem.MinMaxCurve(0.014f, 0.036f),
                    startColor: new Color(0.84f, 0.94f, 1.0f, 0.58f),
                    shapeType: ParticleSystemShapeType.Cone,
                    shapeRadius: 0.14f,
                    gravityMod: -0.08f,
                    shapeRotX: -90f);
            }

            if (landShockParticles == null)
            {
                landShockParticles = CreateCharacterParticleSystem(
                    "LandShock_Particles",
                    footLocalPos,
                    startLifetime: new ParticleSystem.MinMaxCurve(0.22f, 0.42f),
                    startSpeed: new ParticleSystem.MinMaxCurve(0.65f, 1.45f),
                    startSize: new ParticleSystem.MinMaxCurve(0.015f, 0.042f),
                    startColor: new Color(0.86f, 0.85f, 0.82f, 0.52f),
                    shapeType: ParticleSystemShapeType.Circle,
                    shapeRadius: 0.14f,
                    gravityMod: 0.08f,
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

            // Real landing detection: ONLY after an actual jump or genuine drop (> 1.8m) — NEVER while walking!
            if (!wasEffectivelyGrounded && effectivelyGrounded)
            {
                float dropHeight = airborneStartY - transform.position.y;
                bool realJumpLand = jumpedWhileAirborne && airborneTime > 0.12f;
                bool realHighDrop = !jumpedWhileAirborne && dropHeight > 1.8f && peakFallSpeed > 7.5f && airborneTime > 0.32f;

                if (realJumpLand || realHighDrop)
                {
                    float strength = Mathf.Clamp01((peakFallSpeed - 2.5f) / 9.0f);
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
                jumpBurstParticles.Emit(16);
            }

            if (playJumpSfx && sfxSource != null && jumpClip != null)
            {
                sfxSource.pitch = 1.0f;
                sfxSource.PlayOneShot(jumpClip, jumpVolume);
            }
        }

        public void PlayLandEffects(float impactStrength)
        {
            if (landShockParticles != null)
            {
                int count = Mathf.RoundToInt(Mathf.Lerp(10f, 18f, impactStrength));
                landShockParticles.Emit(count);
            }

            AudioClip resolvedLand = landClip != null ? landClip : jumpClip;
            if (playLandingSfx && sfxSource != null && resolvedLand != null)
            {
                sfxSource.pitch = 1.0f;
                sfxSource.PlayOneShot(resolvedLand, landVolume);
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

            int sz = 128;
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
                    a = Mathf.Pow(a, 2.8f);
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
