using UnityEngine;
using UnityEngine.SceneManagement;
using MiniProject.GameFlow;

namespace MiniProject.Player
{
    /// <summary>
    /// Smoothly morphs the Hero Rabbit protagonist's tail length between Long Tail (1.0, default)
    /// and Short Tail (0.0) using the 'ShortTail' SkinnedMeshRenderer BlendShape + subtle tail bone scaling.
    /// Automatically syncs with GameProgressState.TailLength01 and supports real-time live overrides
    /// when rotating the Armillary Sphere's Tail Length ring.
    /// </summary>
    public class HeroRabbitTailMorphController : MonoBehaviour
    {
        private static float? s_liveOverrideTailLength01 = null;

        [SerializeField] private float smoothSpeed = 12f;

        private SkinnedMeshRenderer skinnedMesh;
        private int shortTailBlendIndex = -1;
        private Transform tail1Bone;
        private Transform tail2Bone;
        private float currentTailLength01 = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            s_liveOverrideTailLength01 = null;
        }

        public static void SetLiveTailLength(float length01)
        {
            s_liveOverrideTailLength01 = Mathf.Clamp01(length01);
        }

        public static void ClearLiveOverride()
        {
            s_liveOverrideTailLength01 = null;
        }

        public float CurrentTailLength01 => currentTailLength01;

        private float ResolveDesiredTailLength01()
        {
            if (s_liveOverrideTailLength01.HasValue)
                return s_liveOverrideTailLength01.Value;

            // In Rabbit Kingdom, all rabbits remain long-tailed until Level 2 is cleared!
            if (SceneManager.GetActiveScene().name == "RabbitKingdom_Night" && !GameProgressState.Level2Cleared)
                return 1.0f;

            return GameProgressState.TailLength01;
        }

        private void Awake()
        {
            ResolveReferences();
            currentTailLength01 = ResolveDesiredTailLength01();
            ApplyMorphImmediate(currentTailLength01);
        }

        private void OnEnable()
        {
            ResolveReferences();
            currentTailLength01 = ResolveDesiredTailLength01();
            ApplyMorphImmediate(currentTailLength01);
        }

        private void ResolveReferences()
        {
            if (skinnedMesh == null)
            {
                skinnedMesh = GetComponentInChildren<SkinnedMeshRenderer>(true);
            }

            if (skinnedMesh != null && skinnedMesh.sharedMesh != null && shortTailBlendIndex < 0)
            {
                shortTailBlendIndex = skinnedMesh.sharedMesh.GetBlendShapeIndex("ShortTail");
            }

            if (tail1Bone == null || tail2Bone == null)
            {
                Transform[] all = GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i].name == "Tail1_M_09") tail1Bone = all[i];
                    else if (all[i].name == "Tail2_M_010") tail2Bone = all[i];
                }
            }
        }

        private void LateUpdate()
        {
            if (skinnedMesh == null)
            {
                ResolveReferences();
                if (skinnedMesh == null) return;
            }

            float target = ResolveDesiredTailLength01();
            float t = 1f - Mathf.Exp(-Time.unscaledDeltaTime * smoothSpeed);
            currentTailLength01 = Mathf.Lerp(currentTailLength01, target, t);
            ApplyMorphImmediate(currentTailLength01);
        }

        public void ApplyMorphImmediate(float length01)
        {
            float clamped = Mathf.Clamp01(length01);
            if (skinnedMesh != null && shortTailBlendIndex >= 0)
            {
                // Basis = Long Tail (weight 0), ShortTail = Short Tail (weight 100)
                skinnedMesh.SetBlendShapeWeight(shortTailBlendIndex, (1f - clamped) * 100f);
            }

            // Gently scale secondary tail bones so tail animation amplitude matches current tail length
            float boneScale = Mathf.Lerp(0.42f, 1.0f, clamped);
            if (tail1Bone != null) tail1Bone.localScale = Vector3.one * boneScale;
            if (tail2Bone != null) tail2Bone.localScale = Vector3.one * boneScale;
        }
    }
}
