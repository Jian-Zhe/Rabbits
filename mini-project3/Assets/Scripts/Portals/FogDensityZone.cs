using UnityEngine;

namespace MiniProject.Portals
{
    /// <summary>
    /// 局部霧氣密度與範圍控制區（可掛在任意平台或空物件上）：
    /// - 可用來「加大特定區域霧氣」或「在觀景解答平台適度散開霧氣」（例如 Platform_Archipelago_06）。
    /// - 透過 innerRadius（完全生效半徑）與 outerRadius（平滑過渡半徑）自由控制範圍。
    /// </summary>
    public class FogDensityZone : MonoBehaviour, LevelFogController.IFogModifier
    {
        [Header("霧氣範圍設定（公尺）")]
        [Tooltip("玩家位於此半徑內時，完全套用目標霧氣密度")]
        [Min(0.5f)]
        [SerializeField] private float innerRadius = 2.4f;

        [Tooltip("玩家進入此半徑後開始平滑過渡霧氣（須大於 innerRadius）")]
        [Min(1f)]
        [SerializeField] private float outerRadius = 5.5f;

        [Header("目標霧氣強度")]
        [Tooltip("Exponential / ExponentialSquared 模式的目標霧氣密度（數值越大越濃，越小越清澈）")]
        [Range(0.005f, 0.5f)]
        [SerializeField] private float targetFogDensity = 0.22f;

        [Tooltip("Linear 模式下的霧氣起始距離（公尺）")]
        [Min(0f)]
        [SerializeField] private float targetFogStartDistance = 1.0f;

        [Tooltip("Linear 模式下的霧氣最遠可視距離（公尺）")]
        [Min(1f)]
        [SerializeField] private float targetFogEndDistance = 7.0f;

        [Header("進階選項")]
        [SerializeField] private bool overrideFogColor = false;
        [SerializeField] private Color targetFogColor = new Color(0.86f, 0.90f, 0.96f, 1f);

        [Tooltip("優先權（數字越大越優先；解答平台散霧區可設較高值如 20）")]
        [SerializeField] private int priority = 10;

        public void Configure(
            float innerRad,
            float outerRad,
            float density,
            float startDist,
            float endDist,
            int zonePriority = 10)
        {
            innerRadius = Mathf.Max(0.5f, innerRad);
            outerRadius = Mathf.Max(innerRadius + 0.5f, outerRad);
            targetFogDensity = Mathf.Clamp(density, 0.005f, 0.5f);
            targetFogStartDistance = Mathf.Max(0f, startDist);
            targetFogEndDistance = Mathf.Max(targetFogStartDistance + 0.5f, endDist);
            priority = zonePriority;
        }

        private void OnEnable()
        {
            LevelFogController.RegisterModifier(this);
        }

        private void OnDisable()
        {
            LevelFogController.UnregisterModifier(this);
        }

        public bool EvaluateFog(
            Vector3 playerPos,
            out float weight,
            out float density,
            out float startDist,
            out float endDist,
            out bool ovColor,
            out Color color,
            out int zonePriority)
        {
            density = targetFogDensity;
            startDist = targetFogStartDistance;
            endDist = targetFogEndDistance;
            ovColor = overrideFogColor;
            color = targetFogColor;
            zonePriority = priority;

            float dist = Vector3.Distance(transform.position, playerPos);
            float safeOuter = Mathf.Max(innerRadius + 0.25f, outerRadius);
            if (dist >= safeOuter)
            {
                weight = 0f;
                return false;
            }

            if (dist <= innerRadius)
            {
                weight = 1f;
                return true;
            }

            float t = 1f - Mathf.InverseLerp(innerRadius, safeOuter, dist);
            weight = Mathf.SmoothStep(0f, 1f, t);
            return true;
        }

        private void OnDrawGizmosSelected()
        {
            Color col = targetFogDensity < 0.08f
                ? new Color(0.35f, 0.92f, 1.0f, 0.55f)  // 散霧區：青色
                : new Color(0.68f, 0.45f, 1.0f, 0.55f); // 濃霧區：紫色

            Gizmos.color = col;
            Gizmos.DrawWireSphere(transform.position, innerRadius);
            col.a = 0.24f;
            Gizmos.color = col;
            Gizmos.DrawWireSphere(transform.position, Mathf.Max(innerRadius + 0.25f, outerRadius));
        }
    }
}
