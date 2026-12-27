using UnityEngine;

namespace MiniProject.Cutscene
{
    public enum HeroExpression
    {
        Neutral,
        Frustrated,
        Smile,
        Confused
    }

    /// <summary>
    /// Syncs HeroRabbit_Expressions BlendShapes with the matching expression BaseColor texture
    /// via MaterialPropertyBlock (no material instance leaks in Edit or Play Mode).
    /// Works seamlessly with scripts, Inspector sliders, and Unity Timeline/Animator curves.
    /// </summary>
    [ExecuteAlways]
    public class HeroRabbitExpressionController : MonoBehaviour
    {
        private const string ShortTailShapeName = "ShortTail";
        private const string FrustratedShapeName = "Expr_Frustrated";
        private const string SmileShapeName = "Expr_Smile";
        private const string ConfusedShapeName = "Expr_Confused";

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int SmileMapId = Shader.PropertyToID("_SmileMap");
        private static readonly int ConfusedMapId = Shader.PropertyToID("_ConfusedMap");
        private static readonly int SmileBlendId = Shader.PropertyToID("_SmileBlend");
        private static readonly int ConfusedBlendId = Shader.PropertyToID("_ConfusedBlend");

        [Header("Target Mesh & Expression Textures")]
        public SkinnedMeshRenderer targetRenderer;
        public Texture2D neutralTexture;
        public Texture2D smileTexture;
        public Texture2D confusedTexture;

        [Header("BlendShape Weights (0 - 100)")]
        [Range(0f, 100f)] public float shortTailWeight;
        [Range(0f, 100f)] public float frustratedWeight;
        [Range(0f, 100f)] public float smileWeight;
        [Range(0f, 100f)] public float confusedWeight;

        [Header("Smooth Expression Blending")]
        [SerializeField] private float blendSmoothSpeed = 7.5f;
        [Range(1f, 99f)] public float textureSwitchThreshold = 35f;

        private float currentFrustratedWeight;
        private float currentSmileWeight;
        private float currentConfusedWeight;
        private bool hasInitializedSmoothWeights;

        private int shortTailIndex = -1;
        private int frustratedIndex = -1;
        private int smileIndex = -1;
        private int confusedIndex = -1;
        private Mesh cachedMesh;
        private MaterialPropertyBlock propertyBlock;
        private Texture2D lastAppliedTexture;
        private Material runtimeBlendMaterial;

        private void OnEnable()
        {
            EnsureReferences();
            CacheBlendShapeIndices();
            EnsureSmoothBlendMaterial();
            SnapCurrentWeightsToTargets();
            ApplyExpressionState(immediate: true);
        }

        private void OnDestroy()
        {
            if (runtimeBlendMaterial != null)
            {
                if (Application.isPlaying) Destroy(runtimeBlendMaterial);
                else DestroyImmediate(runtimeBlendMaterial);
                runtimeBlendMaterial = null;
            }
        }

        private void OnValidate()
        {
            EnsureReferences();
            CacheBlendShapeIndices();
            SnapCurrentWeightsToTargets();
            ApplyExpressionState(immediate: true);
        }

        private void LateUpdate()
        {
            ApplyExpressionState(immediate: !Application.isPlaying);
        }

        public void SetExpression(HeroExpression expression, float weight = 100f, bool immediate = false)
        {
            float clamped = Mathf.Clamp(weight, 0f, 100f);
            frustratedWeight = expression == HeroExpression.Frustrated ? clamped : 0f;
            smileWeight = expression == HeroExpression.Smile ? clamped : 0f;
            confusedWeight = expression == HeroExpression.Confused ? clamped : 0f;
            if (immediate) SnapCurrentWeightsToTargets();
            ApplyExpressionState(immediate);
        }

        public void SetShortTail(bool isShort)
        {
            shortTailWeight = isShort ? 100f : 0f;
            ApplyExpressionState(immediate: !Application.isPlaying);
        }

        public void SnapCurrentWeightsToTargets()
        {
            currentFrustratedWeight = Mathf.Clamp(frustratedWeight, 0f, 100f);
            currentSmileWeight = Mathf.Clamp(smileWeight, 0f, 100f);
            currentConfusedWeight = Mathf.Clamp(confusedWeight, 0f, 100f);
            hasInitializedSmoothWeights = true;
        }

        private void EnsureSmoothBlendMaterial()
        {
            if (!Application.isPlaying || targetRenderer == null) return;
            Shader blendShader = Shader.Find("Custom/URP_HeroRabbitExpressionBlend");
            if (blendShader == null) return;

            if (runtimeBlendMaterial == null)
            {
                runtimeBlendMaterial = new Material(blendShader);
                runtimeBlendMaterial.name = "Mat_HeroRabbit_Expressions_RuntimeBlend";
                if (neutralTexture != null) runtimeBlendMaterial.SetTexture(BaseMapId, neutralTexture);
                if (smileTexture != null) runtimeBlendMaterial.SetTexture(SmileMapId, smileTexture);
                if (confusedTexture != null) runtimeBlendMaterial.SetTexture(ConfusedMapId, confusedTexture);
                runtimeBlendMaterial.SetFloat("_Smoothness", 0.25f);
                targetRenderer.sharedMaterial = runtimeBlendMaterial;
            }
        }

        public void ApplyExpressionState(bool immediate = false)
        {
            EnsureReferences();
            if (targetRenderer == null)
                return;

            Mesh mesh = targetRenderer.sharedMesh;
            if (mesh != cachedMesh)
            {
                CacheBlendShapeIndices();
            }

            if (Application.isPlaying && runtimeBlendMaterial == null)
            {
                EnsureSmoothBlendMaterial();
            }

            if (immediate || !hasInitializedSmoothWeights)
            {
                SnapCurrentWeightsToTargets();
            }
            else
            {
                float k = 1f - Mathf.Exp(-Mathf.Max(0.0001f, Time.deltaTime) * Mathf.Max(1f, blendSmoothSpeed));
                currentFrustratedWeight = Mathf.Lerp(currentFrustratedWeight, Mathf.Clamp(frustratedWeight, 0f, 100f), k);
                currentSmileWeight = Mathf.Lerp(currentSmileWeight, Mathf.Clamp(smileWeight, 0f, 100f), k);
                currentConfusedWeight = Mathf.Lerp(currentConfusedWeight, Mathf.Clamp(confusedWeight, 0f, 100f), k);
            }

            if (shortTailIndex >= 0)
                targetRenderer.SetBlendShapeWeight(shortTailIndex, Mathf.Clamp(shortTailWeight, 0f, 100f));
            if (frustratedIndex >= 0)
                targetRenderer.SetBlendShapeWeight(frustratedIndex, currentFrustratedWeight);
            if (smileIndex >= 0)
                targetRenderer.SetBlendShapeWeight(smileIndex, currentSmileWeight);
            if (confusedIndex >= 0)
                targetRenderer.SetBlendShapeWeight(confusedIndex, currentConfusedWeight);

            if (propertyBlock == null)
                propertyBlock = new MaterialPropertyBlock();

            // Smooth crossfade shader path: continuously blends Neutral <-> Confused <-> Smile textures with zero pop!
            Material activeMat = targetRenderer.sharedMaterial;
            if (activeMat != null && activeMat.HasProperty(SmileBlendId) && activeMat.HasProperty(ConfusedBlendId))
            {
                float smile01 = Mathf.SmoothStep(0f, 1f, currentSmileWeight / 100f);
                float confused01 = Mathf.SmoothStep(0f, 1f, currentConfusedWeight / 100f);
                targetRenderer.GetPropertyBlock(propertyBlock);
                if (neutralTexture != null) propertyBlock.SetTexture(BaseMapId, neutralTexture);
                if (smileTexture != null) propertyBlock.SetTexture(SmileMapId, smileTexture);
                if (confusedTexture != null) propertyBlock.SetTexture(ConfusedMapId, confusedTexture);
                propertyBlock.SetFloat(SmileBlendId, smile01);
                propertyBlock.SetFloat(ConfusedBlendId, confused01);
                targetRenderer.SetPropertyBlock(propertyBlock);
                return;
            }

            // Fallback for Edit Mode / non-blend material
            Texture2D desiredTexture = ResolveDesiredTexture();
            if (desiredTexture == null)
                return;

            if (desiredTexture != lastAppliedTexture || !HasAppliedTexture(desiredTexture))
            {
                targetRenderer.GetPropertyBlock(propertyBlock);
                propertyBlock.SetTexture(BaseMapId, desiredTexture);
                propertyBlock.SetTexture(MainTexId, desiredTexture);
                targetRenderer.SetPropertyBlock(propertyBlock);
                lastAppliedTexture = desiredTexture;
            }
        }

        private bool HasAppliedTexture(Texture2D expected)
        {
            if (propertyBlock == null || targetRenderer == null)
                return false;
            targetRenderer.GetPropertyBlock(propertyBlock);
            return propertyBlock.GetTexture(BaseMapId) == expected;
        }

        private Texture2D ResolveDesiredTexture()
        {
            if (smileWeight >= textureSwitchThreshold && smileWeight >= confusedWeight && smileTexture != null)
                return smileTexture;

            if (confusedWeight >= textureSwitchThreshold && confusedTexture != null)
                return confusedTexture;

            return neutralTexture;
        }

        private void EnsureReferences()
        {
            if (targetRenderer == null)
                targetRenderer = GetComponentInChildren<SkinnedMeshRenderer>(true);
        }

        private void CacheBlendShapeIndices()
        {
            shortTailIndex = -1;
            frustratedIndex = -1;
            smileIndex = -1;
            confusedIndex = -1;
            cachedMesh = null;

            if (targetRenderer == null || targetRenderer.sharedMesh == null)
                return;

            cachedMesh = targetRenderer.sharedMesh;
            shortTailIndex = cachedMesh.GetBlendShapeIndex(ShortTailShapeName);
            frustratedIndex = cachedMesh.GetBlendShapeIndex(FrustratedShapeName);
            smileIndex = cachedMesh.GetBlendShapeIndex(SmileShapeName);
            confusedIndex = cachedMesh.GetBlendShapeIndex(ConfusedShapeName);
        }
    }
}
