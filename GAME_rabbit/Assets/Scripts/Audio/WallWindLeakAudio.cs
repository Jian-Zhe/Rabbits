using System.Collections;
using UnityEngine;

namespace MiniProject.Audio
{
    /// <summary>
    /// 3D 空間「牆縫漏風」音效控制器：
    /// 掛在無碰撞體的高牆縫隙中心，於隨機間隔播放 wind.wav（附柔和淡入／淡出與隨機切入點），
    /// 採 Linear 距離衰減，讓玩家走到附近平台時能清晰辨識風聲來自牆壁裂縫方向。
    /// </summary>
    public class WallWindLeakAudio : MonoBehaviour
    {
        [Header("Wind Leak Clip & 3D Range")]
        [SerializeField] private AudioClip windClip;
        [Range(0f, 1f)] [SerializeField] private float peakVolume = 0.78f;
        [SerializeField] private float minDistance = 2.2f;
        [SerializeField] private float maxDistance = 14.5f;

        [Header("Random Gust Timing (Seconds)")]
        [SerializeField] private float minIntervalSeconds = 2.5f;
        [SerializeField] private float maxIntervalSeconds = 6.8f;
        [SerializeField] private float minGustDuration = 3.6f;
        [SerializeField] private float maxGustDuration = 6.2f;
        [SerializeField] private float fadeInSeconds = 0.75f;
        [SerializeField] private float fadeOutSeconds = 1.25f;

        private AudioSource windSource;
        private Transform cachedListener;
        private Coroutine gustLoopRoutine;

        public void Configure(
            AudioClip clip,
            float volume = 0.78f,
            float minDist = 2.2f,
            float maxDist = 14.5f,
            float minInterval = 2.5f,
            float maxInterval = 6.8f)
        {
            windClip = clip;
            peakVolume = Mathf.Clamp01(volume);
            minDistance = Mathf.Max(0.5f, minDist);
            maxDistance = Mathf.Max(minDistance + 1f, maxDist);
            minIntervalSeconds = Mathf.Max(0.5f, minInterval);
            maxIntervalSeconds = Mathf.Max(minIntervalSeconds + 0.5f, maxInterval);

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
            if (windClip != null)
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
            windSource.clip = windClip;
            windSource.playOnAwake = false;
            windSource.loop = true;
            windSource.volume = 0f;
            windSource.spatialBlend = 1.0f; // Full 3D positional audio
            windSource.rolloffMode = AudioRolloffMode.Linear;
            windSource.minDistance = minDistance;
            windSource.maxDistance = maxDistance;
            windSource.spread = 20f;
            windSource.dopplerLevel = 0f;
            windSource.bypassReverbZones = false;
            windSource.reverbZoneMix = 1.05f;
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
            // Short initial delay so approaching players hear a gust promptly
            yield return new WaitForSeconds(Random.Range(0.8f, 2.2f));

            while (true)
            {
                if (windClip == null || windSource == null)
                {
                    yield return new WaitForSeconds(1.0f);
                    continue;
                }

                // Wait until listener is reasonably close before starting a gust
                while (!IsListenerInRange())
                {
                    if (windSource.isPlaying) windSource.Stop();
                    yield return new WaitForSeconds(0.4f);
                }

                float gustDur = Random.Range(minGustDuration, maxGustDuration);
                float actualFadeIn = Mathf.Min(fadeInSeconds, gustDur * 0.35f);
                float actualFadeOut = Mathf.Min(fadeOutSeconds, gustDur * 0.40f);
                float holdDur = Mathf.Max(0.2f, gustDur - actualFadeIn - actualFadeOut);
                float gustPeakVol = peakVolume * Random.Range(0.82f, 1.0f);

                windSource.clip = windClip;
                windSource.pitch = Random.Range(0.92f, 1.08f);
                if (windClip.length > 1.0f)
                {
                    windSource.time = Random.Range(0f, windClip.length * 0.65f);
                }
                windSource.volume = 0f;
                windSource.Play();

                // Smooth fade in
                float t = 0f;
                while (t < actualFadeIn)
                {
                    t += Time.deltaTime;
                    windSource.volume = Mathf.Lerp(0f, gustPeakVol, Mathf.Clamp01(t / actualFadeIn));
                    yield return null;
                }
                windSource.volume = gustPeakVol;

                // Hold gust
                yield return new WaitForSeconds(holdDur);

                // Smooth fade out
                t = 0f;
                float startVol = windSource.volume;
                while (t < actualFadeOut)
                {
                    t += Time.deltaTime;
                    windSource.volume = Mathf.Lerp(startVol, 0f, Mathf.Clamp01(t / actualFadeOut));
                    yield return null;
                }

                windSource.volume = 0f;
                windSource.Stop();

                // Random silent gap before the next eerie gust
                float waitGap = Random.Range(minIntervalSeconds, maxIntervalSeconds);
                yield return new WaitForSeconds(waitGap);
            }
        }
    }
}
