using UnityEngine;

namespace MiniProject.Audio
{
    /// <summary>
    /// 3D positional looping fire crackle centered on a torch.
    /// Uses Linear rolloff (exact 0 volume beyond maxDistance) and pauses playback when far away
    /// so the fire is ONLY audible when the player approaches the torch and never wastes audio voices.
    /// </summary>
    public class TorchFireAudio : MonoBehaviour
    {
        [Header("3D Torch Fire Audio")]
        [SerializeField] private AudioClip fireClip;
        [Range(0f, 1f)] [SerializeField] private float volume = 0.65f;
        [SerializeField] private float minDistance = 1.0f;
        [SerializeField] private float maxDistance = 7.5f;

        private AudioSource fireSource;
        private Transform cachedListener;
        private float nextProximityCheckTime;

        public void Configure(AudioClip clip, float targetVolume, float minDist, float maxDist)
        {
            fireClip = clip;
            volume = Mathf.Clamp01(targetVolume);
            minDistance = Mathf.Max(0.2f, minDist);
            maxDistance = Mathf.Max(minDistance + 0.5f, maxDist);

            EnsureAudioSource();
            ApplySettings();
        }

        private void Awake()
        {
            EnsureAudioSource();
            ApplySettings();
        }

        private void Start()
        {
            if (fireClip == null || fireSource == null) return;

            // Randomize start offset so neighboring torches never phase-stack
            if (fireClip.length > 0.2f)
            {
                Vector3 p = transform.position;
                float seed = Mathf.Abs(p.x * 13.7f + p.y * 29.3f + p.z * 41.1f);
                fireSource.time = (seed % 1f) * (fireClip.length * 0.9f);
            }

            // Stagger proximity checks across torches
            nextProximityCheckTime = Time.time + Random.Range(0f, 0.2f);
            UpdateProximityPlayback();
        }

        private void Update()
        {
            if (fireClip == null || fireSource == null) return;
            if (Time.time < nextProximityCheckTime) return;
            nextProximityCheckTime = Time.time + 0.18f;

            UpdateProximityPlayback();
        }

        private void UpdateProximityPlayback()
        {
            if (cachedListener == null)
            {
                AudioListener listener = FindAnyObjectByType<AudioListener>();
                if (listener != null) cachedListener = listener.transform;
                else if (Camera.main != null) cachedListener = Camera.main.transform;
            }
            if (cachedListener == null) return;

            float activeRadius = maxDistance + 2.0f;
            float sqrDist = (cachedListener.position - transform.position).sqrMagnitude;
            bool shouldBePlaying = sqrDist <= activeRadius * activeRadius;

            if (shouldBePlaying && !fireSource.isPlaying)
            {
                fireSource.Play();
            }
            else if (!shouldBePlaying && fireSource.isPlaying)
            {
                fireSource.Pause();
            }
        }

        private void EnsureAudioSource()
        {
            if (fireSource == null)
                fireSource = GetComponent<AudioSource>();
            if (fireSource == null)
                fireSource = gameObject.AddComponent<AudioSource>();
        }

        private void ApplySettings()
        {
            if (fireSource == null) return;
            fireSource.clip = fireClip;
            fireSource.loop = true;
            fireSource.playOnAwake = false;
            fireSource.volume = volume;
            fireSource.spatialBlend = 1.0f; // Full 3D positional audio!
            fireSource.rolloffMode = AudioRolloffMode.Linear; // Drops to exact 0.0 beyond maxDistance!
            fireSource.minDistance = minDistance;
            fireSource.maxDistance = maxDistance;
            fireSource.dopplerLevel = 0f;
            fireSource.spread = 18f; // Crisp directional localization
            fireSource.bypassReverbZones = false;
            fireSource.reverbZoneMix = 1.0f;
        }
    }
}
