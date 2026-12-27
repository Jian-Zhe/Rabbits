using System.Collections;
using UnityEngine;
using MiniProject.GameFlow;

namespace MiniProject.Audio
{
    /// <summary>
    /// Loops a level BGM clip cleanly with atmospheric Music Reverb, and supports
    /// smooth equal-power crossfade into a one-shot musical track (e.g., inspiration.wav
    /// when the footprint loop closes in Level 2-2).
    /// - When loopGapSeconds <= 0: seamless standard AudioSource loop (level2-1 in BrokenPortalScene).
    /// - When loopGapSeconds > 0: plays once, fades out smoothly, waits loopGapSeconds of silence,
    ///   then fades in the next repetition (level2-2 in InfiniteStairsScene).
    /// </summary>
    public class LevelBgmPlayer : MonoBehaviour
    {
        [Header("BGM Clip & Volume")]
        [SerializeField] private AudioClip bgmClip;
        [Range(0f, 5f)] [SerializeField] private float volume = 0.42f;
        [SerializeField] private bool playOnStart = true;

        [Header("Loop Gap Settings (set > 0 to leave silence between loops)")]
        [Tooltip("Silent pause duration (seconds) between loop repetitions (or min random gap if loopGapMaxSeconds > loopGapSeconds). 0 = continuous seamless loop.")]
        [SerializeField] private float loopGapSeconds = 0f;
        [Tooltip("Optional max silent pause duration (seconds). When > loopGapSeconds, waits a random interval between loopGapSeconds and loopGapMaxSeconds.")]
        [SerializeField] private float loopGapMaxSeconds = 0f;
        [Tooltip("Smooth fade-in / fade-out duration around the silent gap.")]
        [SerializeField] private float fadeDuration = 1.0f;

        [Header("Atmospheric Music Reverb")]
        [SerializeField] private bool enableMusicReverb = true;
        [SerializeField] private AudioReverbPreset reverbPreset = AudioReverbPreset.User;
        [Range(-10000f, 0f)] [SerializeField] private float reverbRoom = -750f;
        [Range(-10000f, 0f)] [SerializeField] private float reverbRoomHF = -480f;
        [Range(0.1f, 20f)] [SerializeField] private float reverbDecayTime = 2.35f;
        [Range(-10000f, 2000f)] [SerializeField] private float reverbReflectionsLevel = -620f;
        [Range(-10000f, 2000f)] [SerializeField] private float reverbLevel = -180f;
        [Range(0f, 100f)] [SerializeField] private float reverbDiffusion = 92f;
        [Range(0f, 100f)] [SerializeField] private float reverbDensity = 95f;

        private AudioSource bgmSource;
        private AudioSource transitionSource;
        private AudioReverbFilter bgmReverbFilter;
        private AudioReverbFilter transitionReverbFilter;

        private Coroutine gapLoopRoutine;
        private Coroutine transitionRoutine;
        private bool hasPlayedOneShotTransition = false;
        private bool isPersistedForCutscene = false;

        private static LevelBgmPlayer s_persistedInstance;
        private static string s_persistedReturnScene;
        private static string s_persistedCutsceneScene;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_persistedInstance = null;
            s_persistedReturnScene = null;
            s_persistedCutsceneScene = null;
        }

        /// <summary>
        /// Keeps this currently playing LevelBgmPlayer alive across a cutscene round-trip
        /// (e.g. InfiniteStairsScene -> Ending_OldKing_Cutscene -> InfiniteStairsScene)
        /// with zero music interruption, and auto-destroys it once leaving to any other scene.
        /// </summary>
        public void PersistAcrossCutscene(string cutsceneSceneName, string returnSceneName)
        {
            if (s_persistedInstance != null && s_persistedInstance != this)
            {
                s_persistedInstance.ReleasePersistenceAndDestroy();
            }

            s_persistedInstance = this;
            s_persistedCutsceneScene = cutsceneSceneName;
            s_persistedReturnScene = returnSceneName;
            isPersistedForCutscene = true;

            transform.SetParent(null, true);
            DontDestroyOnLoad(gameObject);
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoadedForPersistence;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += HandleSceneLoadedForPersistence;
        }

        private void ReleasePersistenceAndDestroy()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoadedForPersistence;
            isPersistedForCutscene = false;
            if (s_persistedInstance == this)
                s_persistedInstance = null;
            Destroy(gameObject);
        }

        private void HandleSceneLoadedForPersistence(
            UnityEngine.SceneManagement.Scene scene,
            UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (!isPersistedForCutscene) return;
            bool isAllowed =
                (!string.IsNullOrEmpty(s_persistedCutsceneScene) && scene.name == s_persistedCutsceneScene) ||
                (!string.IsNullOrEmpty(s_persistedReturnScene) && scene.name == s_persistedReturnScene);

            if (!isAllowed)
            {
                ReleasePersistenceAndDestroy();
            }
        }

        public bool HasPlayedOneShotTransition => hasPlayedOneShotTransition;
        private float EffectiveVolume => Mathf.Clamp01(volume * (GameProgressState.WorldBgmVolume01 / 0.65f));

        public void Configure(AudioClip clip, float targetVolume, float gapSeconds, float fadeSeconds = 1.0f)
        {
            bgmClip = clip;
            volume = Mathf.Clamp01(targetVolume);
            loopGapSeconds = Mathf.Max(0f, gapSeconds);
            fadeDuration = Mathf.Max(0f, fadeSeconds);
        }

        public void ConfigureReverb(
            bool enabled,
            float room = -750f,
            float roomHF = -480f,
            float decayTime = 2.35f,
            float reflectionsLevel = -620f,
            float revLevel = -180f)
        {
            enableMusicReverb = enabled;
            reverbPreset = AudioReverbPreset.User;
            reverbRoom = room;
            reverbRoomHF = roomHF;
            reverbDecayTime = decayTime;
            reverbReflectionsLevel = reflectionsLevel;
            reverbLevel = revLevel;

            ApplyReverbToFilter(bgmReverbFilter);
            ApplyReverbToFilter(transitionReverbFilter);
        }

        private void Awake()
        {
            if (s_persistedInstance != null && s_persistedInstance != this)
            {
                // A persisted BGM player from before the cutscene is already playing seamlessly; remove duplicate.
                Destroy(gameObject);
                return;
            }
            EnsureChannels();
        }

        private void OnDestroy()
        {
            if (isPersistedForCutscene)
            {
                UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoadedForPersistence;
                if (s_persistedInstance == this) s_persistedInstance = null;
            }
        }

        private void Start()
        {
            if (!playOnStart || bgmClip == null) return;
            StartBgm();
        }

        private void EnsureChannels()
        {
            if (bgmSource == null)
            {
                bgmSource = GetComponent<AudioSource>();
                if (bgmSource == null)
                    bgmSource = gameObject.AddComponent<AudioSource>();
            }
            ConfigureMusicSource(bgmSource);

            if (bgmReverbFilter == null)
            {
                bgmReverbFilter = GetComponent<AudioReverbFilter>();
                if (bgmReverbFilter == null)
                    bgmReverbFilter = gameObject.AddComponent<AudioReverbFilter>();
            }
            ApplyReverbToFilter(bgmReverbFilter);

            if (transitionSource == null)
            {
                Transform child = transform.Find("BGM_Transition_Channel");
                GameObject chObj = child != null ? child.gameObject : new GameObject("BGM_Transition_Channel");
                if (child == null) chObj.transform.SetParent(transform, false);

                transitionSource = chObj.GetComponent<AudioSource>();
                if (transitionSource == null)
                    transitionSource = chObj.AddComponent<AudioSource>();
                ConfigureMusicSource(transitionSource);

                transitionReverbFilter = chObj.GetComponent<AudioReverbFilter>();
                if (transitionReverbFilter == null)
                    transitionReverbFilter = chObj.AddComponent<AudioReverbFilter>();
                ApplyReverbToFilter(transitionReverbFilter);
            }
        }

        private void ConfigureMusicSource(AudioSource src)
        {
            src.playOnAwake = false;
            src.spatialBlend = 0f; // Stereo wide BGM (reverb provides lush space without disorienting head-turn panning)
            src.dopplerLevel = 0f;
            src.bypassReverbZones = true; // Uses dedicated clean AudioReverbFilter so it never double-reverbs
            src.volume = 0f;
        }

        private void ApplyReverbToFilter(AudioReverbFilter filter)
        {
            if (filter == null) return;
            filter.enabled = enableMusicReverb;
            if (!enableMusicReverb) return;

            filter.reverbPreset = reverbPreset;
            if (reverbPreset == AudioReverbPreset.User)
            {
                filter.dryLevel = 0f;
                filter.room = reverbRoom;
                filter.roomHF = reverbRoomHF;
                filter.roomLF = -100f;
                filter.decayTime = reverbDecayTime;
                filter.decayHFRatio = 0.72f;
                filter.reflectionsLevel = reverbReflectionsLevel;
                filter.reflectionsDelay = 0.022f;
                filter.reverbLevel = reverbLevel;
                filter.reverbDelay = 0.042f;
                filter.hfReference = 5000f;
                filter.lfReference = 250f;
                filter.diffusion = reverbDiffusion;
                filter.density = reverbDensity;
            }
        }

        public void StartBgm()
        {
            EnsureChannels();
            if (bgmClip == null || bgmSource == null) return;

            StopAllActiveRoutines();
            if (transitionSource != null && transitionSource.isPlaying)
                transitionSource.Stop();

            bgmSource.clip = bgmClip;

            if (loopGapSeconds <= 0.01f && loopGapMaxSeconds <= 0.01f)
            {
                // Seamless continuous loop (level2-1), scaled by Armillary Sphere's persisted BGM volume ring
                bgmSource.loop = true;
                bgmSource.volume = EffectiveVolume;
                bgmSource.Play();
            }
            else
            {
                // Loop with deliberate (fixed or random) silent gap between repetitions
                bgmSource.loop = false;
                gapLoopRoutine = StartCoroutine(PlayWithSilentGapRoutine());
            }
        }

        /// <summary>
        /// Smoothly crossfades from the current BGM into a one-shot musical clip (plays ONCE),
        /// then gently resumes the original BGM after the one-shot finishes.
        /// Guarded so it triggers at most once until ResetTransitionState() is called.
        /// </summary>
        public bool PlayOneShotTransitionOnce(
            AudioClip oneShotClip,
            float crossfadeSeconds = 3.0f,
            float oneShotTargetVolume = -1f,
            bool resumeMainAfter = true)
        {
            if (hasPlayedOneShotTransition || oneShotClip == null) return false;
            EnsureChannels();
            if (transitionSource == null) return false;

            hasPlayedOneShotTransition = true;
            float targetVol = oneShotTargetVolume >= 0f ? Mathf.Clamp01(oneShotTargetVolume) : Mathf.Clamp01(volume * 1.12f);

            StopAllActiveRoutines();
            transitionRoutine = StartCoroutine(
                CrossfadeToOneShotRoutine(oneShotClip, Mathf.Max(0.4f, crossfadeSeconds), targetVol, resumeMainAfter));
            return true;
        }

        public bool IsPlayingAny =>
            (bgmSource != null && bgmSource.isPlaying) ||
            (transitionSource != null && transitionSource.isPlaying);

        /// <summary>
        /// Smoothly fades out and stops all active BGM channels (e.g., when jumping out of the scene).
        /// </summary>
        public void FadeOutAndStop(float durationSeconds = 1.8f)
        {
            StopAllActiveRoutines();
            transitionRoutine = StartCoroutine(FadeOutAndStopRoutine(Mathf.Max(0.1f, durationSeconds)));
        }

        private IEnumerator FadeOutAndStopRoutine(float durationSeconds)
        {
            float bgmStart = (bgmSource != null && bgmSource.isPlaying) ? bgmSource.volume : 0f;
            float trStart = (transitionSource != null && transitionSource.isPlaying) ? transitionSource.volume : 0f;

            float elapsed = 0f;
            while (elapsed < durationSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float k = 1f - Mathf.Clamp01(elapsed / durationSeconds);
                if (bgmSource != null && bgmSource.isPlaying) bgmSource.volume = bgmStart * k;
                if (transitionSource != null && transitionSource.isPlaying) transitionSource.volume = trStart * k;
                yield return null;
            }

            if (bgmSource != null) { bgmSource.volume = 0f; bgmSource.Stop(); }
            if (transitionSource != null) { transitionSource.volume = 0f; transitionSource.Stop(); }
            transitionRoutine = null;
        }

        /// <summary>
        /// Resets the one-shot guard and smoothly restores the main level BGM (used on level restart).
        /// </summary>
        public void ResetTransitionState()
        {
            bool wasInTransition = hasPlayedOneShotTransition || (transitionSource != null && transitionSource.isPlaying) || !IsPlayingAny;
            hasPlayedOneShotTransition = false;
            if (wasInTransition)
            {
                StartBgm();
            }
        }

        private void StopAllActiveRoutines()
        {
            if (gapLoopRoutine != null)
            {
                StopCoroutine(gapLoopRoutine);
                gapLoopRoutine = null;
            }
            if (transitionRoutine != null)
            {
                StopCoroutine(transitionRoutine);
                transitionRoutine = null;
            }
        }

        private IEnumerator CrossfadeToOneShotRoutine(
            AudioClip oneShotClip,
            float crossfadeSeconds,
            float targetVol,
            bool resumeMainAfter)
        {
            float bgmStartVol = (bgmSource != null && bgmSource.isPlaying) ? bgmSource.volume : 0f;

            transitionSource.clip = oneShotClip;
            transitionSource.loop = false;
            transitionSource.time = 0f;
            transitionSource.volume = 0f;
            transitionSource.Play();

            // Equal-power smooth crossfade from original BGM -> inspiration.wav
            float elapsed = 0f;
            while (elapsed < crossfadeSeconds)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / crossfadeSeconds);
                float angle = t * Mathf.PI * 0.5f;

                if (bgmSource != null && bgmSource.isPlaying)
                    bgmSource.volume = bgmStartVol * Mathf.Cos(angle);

                transitionSource.volume = targetVol * Mathf.Sin(angle);
                yield return null;
            }

            if (bgmSource != null)
            {
                bgmSource.volume = 0f;
                bgmSource.Pause();
            }
            transitionSource.volume = targetVol;

            // Play the remainder of the one-shot track once, leaving a soft tail fade-out
            float tailFade = Mathf.Min(2.4f, oneShotClip.length * 0.15f);
            float waitBody = Mathf.Max(0f, oneShotClip.length - crossfadeSeconds - tailFade);
            if (waitBody > 0f)
            {
                yield return new WaitForSeconds(waitBody);
            }

            if (tailFade > 0.05f && transitionSource.isPlaying)
            {
                float fadeElapsed = 0f;
                float startV = transitionSource.volume;
                while (fadeElapsed < tailFade && transitionSource.isPlaying)
                {
                    fadeElapsed += Time.deltaTime;
                    transitionSource.volume = Mathf.Lerp(startV, 0f, Mathf.Clamp01(fadeElapsed / tailFade));
                    yield return null;
                }
            }

            transitionSource.Stop();
            transitionSource.volume = 0f;
            transitionRoutine = null;

            // Gently resume main level BGM after a brief serene silence
            if (resumeMainAfter && bgmClip != null)
            {
                yield return new WaitForSeconds(2.5f);
                StartBgm();
            }
        }

        private IEnumerator PlayWithSilentGapRoutine()
        {
            while (true)
            {
                bgmSource.clip = bgmClip;
                bgmSource.time = 0f;

                float clipLen = bgmClip.length;
                float actualFade = Mathf.Min(fadeDuration, clipLen * 0.2f);

                bgmSource.volume = actualFade > 0.01f ? 0f : EffectiveVolume;
                bgmSource.Play();

                // Fade in smoothly
                if (actualFade > 0.01f)
                {
                    float elapsed = 0f;
                    while (elapsed < actualFade)
                    {
                        elapsed += Time.deltaTime;
                        bgmSource.volume = Mathf.Lerp(0f, EffectiveVolume, Mathf.Clamp01(elapsed / actualFade));
                        yield return null;
                    }
                    bgmSource.volume = EffectiveVolume;
                }

                // Play body of clip until fade-out window
                float bodyWait = Mathf.Max(0f, clipLen - actualFade * 2f);
                if (bodyWait > 0f)
                {
                    yield return new WaitForSeconds(bodyWait);
                }

                // Smooth fade out before entering the silent gap
                if (actualFade > 0.01f && bgmSource.isPlaying)
                {
                    float elapsed = 0f;
                    float startVol = bgmSource.volume;
                    while (elapsed < actualFade && bgmSource.isPlaying)
                    {
                        elapsed += Time.deltaTime;
                        bgmSource.volume = Mathf.Lerp(startVol, 0f, Mathf.Clamp01(elapsed / actualFade));
                        yield return null;
                    }
                }

                bgmSource.Stop();
                bgmSource.volume = 0f;

                // Silent pause between loops (supports random interval when loopGapMaxSeconds > loopGapSeconds)!
                float pauseDur = loopGapMaxSeconds > loopGapSeconds
                    ? Random.Range(Mathf.Max(0.1f, loopGapSeconds), loopGapMaxSeconds)
                    : Mathf.Max(0.1f, loopGapSeconds);
                yield return new WaitForSeconds(pauseDur);
            }
        }
    }
}
