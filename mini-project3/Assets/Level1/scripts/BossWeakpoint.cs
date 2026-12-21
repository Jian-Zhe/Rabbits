using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class BossWeakpoint : MonoBehaviour
{
    [Header("弱點數值")]
    [SerializeField] private float maxHealth = 30f;
    private float currentHealth;

    [Header("材質閃爍設定")]
    [SerializeField] private Renderer targetRenderer; // 若留空會抓自身的 Renderer
    [SerializeField] private Material normalMaterial;  // 平常的材質 (例如弱點發微光或暗色)
    [SerializeField] private Material flashMaterial;   // 閃爍紅光材質 (自發光 Emission 紅色)
    [SerializeField] private float flashSpeed = 4f;    // 閃爍頻率

    [Header("關聯防護牆")]
    [SerializeField] private BarrierWall parentBarrier; // 若為空則嘗試往父層抓取

    private bool isFlashing = true;
    private Coroutine flashRoutine;

    void Awake()
    {
        currentHealth = maxHealth;
        if (targetRenderer == null) targetRenderer = GetComponent<Renderer>();
        if (parentBarrier == null) parentBarrier = GetComponentInParent<BarrierWall>();
    }

    void Start()
    {
        // 啟動弱點持續閃紅光的呼吸警示效果
        if (normalMaterial != null && flashMaterial != null)
        {
            flashRoutine = StartCoroutine(BlinkRoutine());
        }
    }

    /// <summary>
    /// 持續在 normalMaterial 與 flashMaterial 間平滑閃爍
    /// </summary>
    private IEnumerator BlinkRoutine()
    {
        while (isFlashing)
        {
            // 利用正弦波 0~1 區間呼吸閃爍
            float t = (Mathf.Sin(Time.time * flashSpeed) + 1f) * 0.5f;

            if (t > 0.5f)
            {
                targetRenderer.sharedMaterial = flashMaterial;
            }
            else
            {
                targetRenderer.sharedMaterial = normalMaterial;
            }

            yield return null;
        }
    }

    /// <summary>
    /// 弱點承受玩家普通攻擊
    /// </summary>
    public void TakeDamage(float damage)
    {
        currentHealth -= damage;
        Debug.Log($"<color=yellow>[弱點受擊] {gameObject.name} 受到 {damage} 傷害，剩餘血量: {currentHealth}</color>");

        if (currentHealth <= 0f)
        {
            Die();
        }
    }

    private void Die()
    {
        Debug.Log($"<color=green>[弱點擊破] {gameObject.name} 被摧毀！觸發防護牆瓦解！</color>");

        if (flashRoutine != null) StopCoroutine(flashRoutine);

        // 通知所屬的防護牆瓦解
        if (parentBarrier != null)
        {
            parentBarrier.BreakBarrier();
        }
        else
        {
            Destroy(gameObject);
        }
    }
}