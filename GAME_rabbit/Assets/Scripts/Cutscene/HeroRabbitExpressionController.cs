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

        [Header("Texture Switch Settings")]
        [Range(1f, 99f)] public float textureSwitchThreshold = 35f;

        private int shortTailIndex = -1;
        private int frustratedIndex = -1;
        private int smileIndex = -1;
        private int confusedIndex = -1;
        private Mesh cachedMesh;
        private MaterialPropertyBlock propertyBlock;
        private Texture2D lastAppliedTexture;

        private void OnEnable()
        {
            EnsureReferences();
            CacheBlendShapeIndices();
            ApplyExpressionState();
        }

        private void OnValidate()
        {
            EnsureReferences();
            CacheBlendShapeIndices();
            ApplyExpressionState();
        }

        private void LateUpdate()
        {
            ApplyExpressionState();
        }

        public void SetExpression(HeroExpression expression, float weight = 100f)
        {
            float clamped = Mathf.Clamp(weight, 0f, 100f);
            frustratedWeight = expression == HeroExpression.Frustrated ? clamped : 0f;
            smileWeight = expression == HeroExpression.Smile ? clamped : 0f;
            confusedWeight = expression == HeroExpression.Confused ? clamped : 0f;
            ApplyExpressionState();
        }

        public void SetShortTail(bool isShort)
        {
            shortTailWeight = isShort ? 100f : 0f;
            ApplyExpressionState();
        }

        public void ApplyExpressionState()
        {
            EnsureReferences();
            if (targetRenderer == null)
                return;

            Mesh mesh = targetRenderer.sharedMesh;
            if (mesh != cachedMesh)
            {
                CacheBlendShapeIndices();
            }

            if (shortTailIndex >= 0)
                targetRenderer.SetBlendShapeWeight(shortTailIndex, Mathf.Clamp(shortTailWeight, 0f, 100f));
            if (frustratedIndex >= 0)
                targetRenderer.SetBlendShapeWeight(frustratedIndex, Mathf.Clamp(frustratedWeight, 0f, 100f));
            if (smileIndex >= 0)
                targetRenderer.SetBlendShapeWeight(smileIndex, Mathf.Clamp(smileWeight, 0f, 100f));
            if (confusedIndex >= 0)
                targetRenderer.SetBlendShapeWeight(confusedIndex, Mathf.Clamp(confusedWeight, 0f, 100f));

            Texture2D desiredTexture = ResolveDesiredTexture();
            if (desiredTexture == null)
                return;

            if (propertyBlock == null)
                propertyBlock = new MaterialPropertyBlock();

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
