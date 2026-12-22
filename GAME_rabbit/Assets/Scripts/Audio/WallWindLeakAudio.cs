using System.Collections;
using UnityEngine;

namespace MiniProject.Audio
{
    /// <summary>
    /// 3D 空間「牆縫漏風」音效控制器：
    /// 掛在無碰撞體的高牆縫隙中心，從多個風聲音檔（wind1 / wind2 / wind3）中隨機挑選並以隨機間隔播放，
    /// 採 Linear 3D 距離衰減＋空間 Reverb，讓玩家走到附近平台時能清晰辨識風聲來自牆壁裂縫方向。
    /// </summary>
    public class WallWindLeakAudio : MonoBehaviour
    {
        [Header("Wind Leak Clips & 3D Range")]
        [Tooltip("隨機播放的漏風音效清單（wind1, wind2, wind3）")]
        [SerializeField] private AudioClip[] windClips;
        [Range(0f, 5f)] [SerializeField] private float peakVolume = 0.38f;
        [SerializeField] private float minDistance = 2.2f;
        [SerializeField] private float maxDistance = 14.5f;
        [Range(0f, 1.1f)] [SerializeField] private float reverbZoneMix = 0.35f;

        [Header("Random Interval Timing (Seconds)")]
        [SerializeField] private float minIntervalSeconds = 2.0f;
        [SerializeField] private float maxIntervalSeconds = 6.5f;
        [SerializeField] private float edgeFadeSeconds = 0.18f;

        private AudioSource windSource;
        private Transform cachedListener;
        private Coroutine gustLoopRoutine;
        private int lastClipIndex = -1;

        public void Configure(
            AudioClip[] clips,
            float volume = 0.38f,
            float minDist = 2.2f,
            float maxDist = 14.5f,
            float minInterval = 2.0f,
            float maxInterval = 6.5f,
            float reverbMix = 0.35f)
        {
            windClips = clips;
            peakVolume = Mathf.Clamp01(volume);
            minDistance = Mathf.Max(0.5f, minDist);
            maxDistance = Mathf.Max(minDistance + 1f, maxDist);
            minIntervalSeconds = Mathf.Max(0.3f, minInterval);
            maxIntervalSeconds = Mathf.Max(minIntervalSeconds + 0.5f, maxInterval);
            reverbZoneMix = Mathf.Clamp(reverbMix, 0f, 1.1f);

            EnsureSource();
            ApplySourceSettings();
        }

        private void Awake()
        {
            EnsureSource();
            ApplySourceSettings();
        }

        private void OnEnable()
        {
            if (HasAnyValidClip())
            {
                if (gustLoopRoutine != null) StopCoroutine(gustLoopRoutine);
                gustLoopRoutine = StartCoroutine(RandomWindGustRoutine());
            }
        }

        private void OnDisable()
        {
            if (gustLoopRoutine != null)
            {
                StopCoroutine(gustLoopRoutine);
                gustLoopRoutine = null;
            }
            if (windSource != null && windSource.isPlaying)
                windSource.Stop();
        }

        private void EnsureSource()
        {
            if (windSource == null)
                windSource = GetComponent<AudioSource>();
            if (windSource == null)
                windSource = gameObject.AddComponent<AudioSource>();
        }

        private void ApplySourceSettings()
        {
            if (windSource == null) return;
            windSource.playOnAwake = false;
            windSource.loop = false;
            windSource.volume = 0f;
            windSource.spatialBlend = 1.0f; // Full 3D positional audio
            windSource.rolloffMode = AudioRolloffMode.Linear;
            windSource.minDistance = minDistance;
            windSource.maxDistance = maxDistance;
            windSource.spread = 20f;
            windSource.dopplerLevel = 0f;
            windSource.bypassReverbZones = false;
            windSource.reverbZoneMix = reverbZoneMix;
        }

        private bool HasAnyValidClip()
        {
            if (windClips == null) return false;
            for (int i = 0; i < windClips.Length; i++)
                if (windClips[i] != null) return true;
            return false;
        }

        private AudioClip PickRandomClip()
        {
            if (windClips == null || windClips.Length == 0) return null;

            int validCount = 0;
            for (int i = 0; i < windClips.Length; i++)
                if (windClips[i] != null) validCount++;
            if (validCount == 0) return null;

            // Avoid playing the exact same wind clip twice in a row when >= 2 clips exist
            for (int attempt = 0; attempt < 8; attempt++)
            {
                int idx = Random.Range(0, windClips.Length);
                if (windClips[idx] == null) continue;
                if (validCount > 1 && idx == lastClipIndex) continue;
                lastClipIndex = idx;
                return windClips[idx];
            }

            for (int i = 0; i < windClips.Length; i++)
            {
                if (windClips[i] != null)
                {
                    lastClipIndex = i;
                    return windClips[i];
                }
            }
            return null;
        }

        private bool IsListenerInRange()
        {
            if (cachedListener == null)
            {
                AudioListener l = FindAnyObjectByType<AudioListener>();
                if (l != null) cachedListener = l.transform;
                else if (Camera.main != null) cachedListener = Camera.main.transform;
            }
            if (cachedListener == null) return true;

            float activeRadius = maxDistance + 3.0f;
            return (cachedListener.position - transform.position).sqrMagnitude <= activeRadius * activeRadius;
        }

        private IEnumerator RandomWindGustRoutine()
        {
            yield return new WaitForSeconds(Random.Range(0.6f, 2.0f));

            while (true)
            {
                if (!HasAnyValidClip() || windSource == null)
                {
                    yield return new WaitForSeconds(1.0f);
                    continue;
                }

                while (!IsListenerInRange())
                {
                    if (windSource.isPlaying) windSource.Stop();
                    yield return new WaitForSeconds(0.4f);
                }

                AudioClip chosen = PickRandomClip();
                if (chosen == null)
                {
                    yield return new WaitForSeconds(1.0f);
                    continue;
                }

                float pitch = Random.Range(0.95f, 1.06f);
                float gustPeakVol = peakVolume * Random.Range(0.84f, 1.0f);
                float playDur = chosen.length / Mathf.Max(0.1f, pitch);
                float fade = Mathf.Min(edgeFadeSeconds, playDur * 0.2f);
                float holdDur = Mathf.Max(0.1f, playDur - fade * 2f);

                windSource.clip = chosen;
                windSource.time = 0f;
                windSource.pitch = pitch;
                windSource.volume = fade > 0.01f ? 0f : gustPeakVol;
                windSource.Play();

                if (fade > 0.01f)
                {
                    float t = 0f;
                    while (t < fade && windSource.isPlaying)
                    {
                        t += Time.deltaTime;
                        windSource.volume = Mathf.Lerp(0f, gustPeakVol, Mathf.Clamp01(t / fade));
                        yield return null;
                    }
                    windSource.volume = gustPeakVol;
                }

                yield return new WaitForSeconds(holdDur);

                if (fade > 0.01f && windSource.isPlaying)
                {
                    float t = 0f;
                    float startV = windSource.volume;
                    while (t < fade && windSource.isPlaying)
                    {
                        t += Time.deltaTime;
                        windSource.volume = Mathf.Lerp(startV, 0f, Mathf.Clamp01(t / fade));
                        yield return null;
                    }
                }

                windSource.volume = 0f;
                windSource.Stop();

                // Random silent gap before the next random wind clip
                yield return new WaitForSeconds(Random.Range(minIntervalSeconds, maxIntervalSeconds));
            }
        }
    }
}
