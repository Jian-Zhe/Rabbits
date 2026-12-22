using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MiniProject.Audio
{
    /// <summary>
    /// 3D spatial ambient tree-canopy bird chirp emitter for RabbitKingdom_Night.
    /// Periodically plays random bird1-bird4 clips from actual tree canopies around the player
    /// with realistic 3D logarithmic distance attenuation and subtle pitch/volume variation.
    /// </summary>
    public class VillageTreeBirdAudio : MonoBehaviour
    {
        [Header("Bird Clips (bird1 ~ bird4)")]
        [SerializeField] private AudioClip[] birdClips;

        [Header("Timing & Volume")]
        [SerializeField] private float minIntervalSeconds = 3.2f;
        [SerializeField] private float maxIntervalSeconds = 9.5f;
        [Range(0f, 1f)] [SerializeField] private float minVolume = 0.50f;
        [Range(0f, 1f)] [SerializeField] private float maxVolume = 0.78f;
        [SerializeField] private float minPitch = 0.93f;
        [SerializeField] private float maxPitch = 1.08f;

        [Header("3D Distance Attenuation")]
        [SerializeField] private float minDistance = 4.5f;
        [SerializeField] private float maxDistance = 44.0f;
        [SerializeField] private float nearbyTreeSearchRadius = 46.0f;
        [SerializeField] private int audioPoolSize = 4;

        private readonly List<Vector3> treeCanopyPositions = new List<Vector3>();
        private readonly List<AudioSource> sourcePool = new List<AudioSource>();
        private Transform listenerTransform;
        private int lastClipIndex = -1;
        private Coroutine chirpRoutine;

        private void Awake()
        {
            CollectTreeCanopies();
            BuildAudioPool();
        }

        private void OnEnable()
        {
            if (chirpRoutine != null) StopCoroutine(chirpRoutine);
            chirpRoutine = StartCoroutine(BirdChirpLoopRoutine());
        }

        private void OnDisable()
        {
            if (chirpRoutine != null)
            {
                StopCoroutine(chirpRoutine);
                chirpRoutine = null;
            }
        }

        private void CollectTreeCanopies()
        {
            treeCanopyPositions.Clear();
            GameObject treesRoot = GameObject.Find("SceneAssets/Trees");
            if (treesRoot == null) treesRoot = GameObject.Find("Trees");
            if (treesRoot == null) return;

            for (int i = 0; i < treesRoot.transform.childCount; i++)
            {
                Transform tr = treesRoot.transform.GetChild(i);
                Renderer[] rends = tr.GetComponentsInChildren<Renderer>(true);
                if (rends.Length == 0) continue;

                Bounds b = rends[0].bounds;
                for (int r = 1; r < rends.Length; r++)
                    b.Encapsulate(rends[r].bounds);

                // Ignore low bushes; pick genuine trees (height >= 2.2m)
                if (b.size.y < 2.2f) continue;

                Vector3 canopyPos = new Vector3(b.center.x, b.center.y + b.extents.y * 0.30f, b.center.z);
                treeCanopyPositions.Add(canopyPos);
            }
        }

        private void BuildAudioPool()
        {
            sourcePool.Clear();
            int count = Mathf.Clamp(audioPoolSize, 2, 8);
            for (int i = 0; i < count; i++)
            {
                GameObject go = new GameObject($"TreeBird_3DSource_{i + 1}");
                go.transform.SetParent(transform, false);
                AudioSource src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 1.0f; // Pure 3D spatialization + distance attenuation
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                src.minDistance = minDistance;
                src.maxDistance = maxDistance;
                src.dopplerLevel = 0f;
                src.reverbZoneMix = 0.80f;
                sourcePool.Add(src);
            }
        }

        private IEnumerator BirdChirpLoopRoutine()
        {
            // Initial gentle delay so opening moment feels natural
            yield return new WaitForSeconds(Random.Range(1.2f, 3.2f));

            while (true)
            {
                TryPlayRandomTreeBird();
                float wait = Random.Range(Mathf.Max(0.8f, minIntervalSeconds), Mathf.Max(minIntervalSeconds + 0.5f, maxIntervalSeconds));
                yield return new WaitForSeconds(wait);
            }
        }

        private void TryPlayRandomTreeBird()
        {
            if (birdClips == null || birdClips.Length == 0 || treeCanopyPositions.Count == 0) return;

            AudioSource freeSrc = null;
            for (int i = 0; i < sourcePool.Count; i++)
            {
                if (sourcePool[i] != null && !sourcePool[i].isPlaying)
                {
                    freeSrc = sourcePool[i];
                    break;
                }
            }
            if (freeSrc == null) return;

            if (listenerTransform == null)
            {
                AudioListener al = FindAnyObjectByType<AudioListener>();
                if (al != null) listenerTransform = al.transform;
                else if (Camera.main != null) listenerTransform = Camera.main.transform;
            }

            // Prefer trees within audible range around the player so distance attenuation is clearly perceptible
            Vector3 chosenPos;
            if (listenerTransform != null)
            {
                Vector3 lp = listenerTransform.position;
                float rSq = nearbyTreeSearchRadius * nearbyTreeSearchRadius;
                List<Vector3> nearby = new List<Vector3>();
                for (int i = 0; i < treeCanopyPositions.Count; i++)
                {
                    if ((treeCanopyPositions[i] - lp).sqrMagnitude <= rSq)
                        nearby.Add(treeCanopyPositions[i]);
                }

                if (nearby.Count > 0)
                    chosenPos = nearby[Random.Range(0, nearby.Count)];
                else
                    chosenPos = treeCanopyPositions[Random.Range(0, treeCanopyPositions.Count)];
            }
            else
            {
                chosenPos = treeCanopyPositions[Random.Range(0, treeCanopyPositions.Count)];
            }

            // Pick a non-null clip, avoiding repeating the exact same bird twice in a row
            int clipIdx = Random.Range(0, birdClips.Length);
            if (birdClips.Length > 1 && clipIdx == lastClipIndex)
                clipIdx = (clipIdx + Random.Range(1, birdClips.Length)) % birdClips.Length;

            AudioClip clip = birdClips[clipIdx];
            if (clip == null) return;
            lastClipIndex = clipIdx;

            freeSrc.transform.position = chosenPos;
            freeSrc.minDistance = minDistance;
            freeSrc.maxDistance = maxDistance;
            freeSrc.clip = clip;
            freeSrc.pitch = Random.Range(minPitch, maxPitch);
            freeSrc.volume = Random.Range(minVolume, maxVolume);
            freeSrc.Play();
        }
    }
}
