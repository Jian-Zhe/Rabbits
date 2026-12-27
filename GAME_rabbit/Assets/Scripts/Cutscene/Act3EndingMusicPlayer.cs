using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MiniProject.Cutscene
{
    /// <summary>
    /// Persistent cross-scene 2D music player shared across Ending_KingSpeech_Cutscene
    /// and Ending_MeadowRace_Cutscene so the ending track plays continuously as one piece.
    /// Automatically stops & cleans itself up when leaving those two scenes.
    /// </summary>
    public class Act3EndingMusicPlayer : MonoBehaviour
    {
        private const string KingSpeechSceneName = "Ending_KingSpeech_Cutscene";
        private const string MeadowRaceSceneName = "Ending_MeadowRace_Cutscene";

        private static Act3EndingMusicPlayer instance;

        private AudioSource audioSource;
        private Coroutine fadeCoroutine;
        private float targetVolume = 0.75f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            instance = null;
        }

        public static void EnsurePlaying(
            AudioClip clip,
            float volume = 0.75f,
            float fadeInDuration = 1.0f,
            bool restartIfSameClip = false)
        {
            if (clip == null) return;

            if (instance == null)
            {
                GameObject go = new GameObject("Act3_Ending_MusicPlayer");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<Act3EndingMusicPlayer>();
            }

            instance.PlayClipInternal(clip, Mathf.Clamp01(volume), Mathf.Max(0f, fadeInDuration), restartIfSameClip);
        }

        public static void FadeOutAndStop(float duration = 1.6f)
        {
            if (instance == null) return;
            instance.StartFadeOutAndDestroy(Mathf.Max(0f, duration));
        }

        public static void StopImmediate()
        {
            if (instance == null) return;
            Act3EndingMusicPlayer toDestroy = instance;
            instance = null;
            if (toDestroy.fadeCoroutine != null)
                toDestroy.StopCoroutine(toDestroy.fadeCoroutine);
            if (toDestroy.audioSource != null)
                toDestroy.audioSource.Stop();
            Destroy(toDestroy.gameObject);
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            DontDestroyOnLoad(gameObject);

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.loop = true;
            audioSource.spatialBlend = 0f;
            audioSource.priority = 0;

            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (instance == this)
                instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != KingSpeechSceneName && scene.name != MeadowRaceSceneName)
            {
                StopImmediate();
            }
        }

        private void PlayClipInternal(AudioClip clip, float volume, float fadeInDuration, bool restartIfSameClip)
        {
            targetVolume = volume;

            bool samePlaying = audioSource.clip == clip && audioSource.isPlaying;
            if (samePlaying && !restartIfSameClip)
            {
                // Continue seamlessly from current playback position; cancel any pending fade-out.
                if (fadeCoroutine != null)
                {
                    StopCoroutine(fadeCoroutine);
                    fadeCoroutine = null;
                }
                audioSource.volume = targetVolume;
                return;
            }

            if (fadeCoroutine != null)
            {
                StopCoroutine(fadeCoroutine);
                fadeCoroutine = null;
            }

            audioSource.clip = clip;
            audioSource.loop = true;
            audioSource.time = 0f;
            audioSource.volume = fadeInDuration > 0.01f ? 0f : targetVolume;
            audioSource.Play();

            if (fadeInDuration > 0.01f)
            {
                fadeCoroutine = StartCoroutine(FadeVolumeRoutine(0f, targetVolume, fadeInDuration, destroyOnComplete: false));
            }
        }

        private void StartFadeOutAndDestroy(float duration)
        {
            if (fadeCoroutine != null)
            {
                StopCoroutine(fadeCoroutine);
                fadeCoroutine = null;
            }

            if (audioSource == null || !audioSource.isPlaying || duration <= 0.01f)
            {
                StopImmediate();
                return;
            }

            fadeCoroutine = StartCoroutine(FadeVolumeRoutine(audioSource.volume, 0f, duration, destroyOnComplete: true));
        }

        private IEnumerator FadeVolumeRoutine(float fromVol, float toVol, float duration, bool destroyOnComplete)
        {
            float elapsed = 0f;
            while (elapsed < duration && audioSource != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / duration);
                audioSource.volume = Mathf.Lerp(fromVol, toVol, u);
                yield return null;
            }

            if (audioSource != null)
                audioSource.volume = toVol;

            fadeCoroutine = null;
            if (destroyOnComplete)
                StopImmediate();
        }
    }
}
