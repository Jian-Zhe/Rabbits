using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class BarrierWall : MonoBehaviour
{
    [Header("擊破獎勵")]
    [Tooltip("破壞此面牆時，賦予玩家額外增加的跳躍力道")]
    [SerializeField] private float jumpForceBonus = 5.0f;

    [Header("瓦解特效 (可選)")]
    [SerializeField] private GameObject breakEffectPrefab;

    [Header("磚塊碎裂物理設定 (搭配 DestructibleWallGenerator)")]
    [SerializeField] private bool freezeChildBricksOnAwake = true;
    [SerializeField] private float explosionForce = 12f;
    [SerializeField] private float explosionRadius = 150f;
    [SerializeField] private float upwardsModifier = 0f;
    [SerializeField] private float brickSpinSpeed = 6f;
    [SerializeField] private bool enableBrickCollisionAfterBreak = false;
    [SerializeField] private float destroyDelay = 0.7f;

    private Collider wallCollider;
    private bool isBroken = false;

    void Awake()
    {
        wallCollider = GetComponent<Collider>();
        wallCollider.isTrigger = false;

        if (freezeChildBricksOnAwake)
        {
            Rigidbody[] childRbs = GetComponentsInChildren<Rigidbody>(true);
            for (int i = 0; i < childRbs.Length; i++)
            {
                if (childRbs[i] != null && childRbs[i].gameObject != gameObject)
                {
                    childRbs[i].isKinematic = true;
                }
            }
        }
    }

    /// <summary>
    /// 弱點擊毀時呼叫，整面牆體解除瓦解並提升玩家跳躍力道
    /// </summary>
    public void BreakBarrier()
    {
        if (isBroken) return;
        isBroken = true;

        // 1. 尋找場景中的玩家並提升其 jumpForce
        PlayerCubeMovement playerMovement = FindFirstObjectByType<PlayerCubeMovement>();
        if (playerMovement != null)
        {
            playerMovement.AddJumpForce(jumpForceBonus);
        }

        // 2. 播放特效
        if (breakEffectPrefab != null)
        {
            Instantiate(breakEffectPrefab, transform.position, transform.rotation);
        }

        // 3. 若底下有磚塊 Rigidbody，關閉外層碰撞並讓所有磚塊炸開碎裂
        if (wallCollider != null) wallCollider.enabled = false;
        MeshRenderer selfRenderer = GetComponent<MeshRenderer>();
        if (selfRenderer != null) selfRenderer.enabled = false;

        Rigidbody[] childRbs = GetComponentsInChildren<Rigidbody>(true);
        int shatteredCount = 0;
        // 爆炸中心壓低到接近玩家視角高度，避免低處磚塊被直接往下壓進地板
        float targetY = playerMovement != null ? playerMovement.transform.position.y : (transform.position.y - 20f);
        Vector3 explosionOrigin = new Vector3(transform.position.x, targetY, transform.position.z);

        for (int i = 0; i < childRbs.Length; i++)
        {
            Rigidbody rb = childRbs[i];
            if (rb == null || rb.gameObject == gameObject) continue;

            Collider brickCol = rb.GetComponent<Collider>();
            if (brickCol != null) brickCol.enabled = enableBrickCollisionAfterBreak;

            rb.isKinematic = false;
            rb.useGravity = true;
            rb.linearDamping = 0.4f;
            rb.AddExplosionForce(explosionForce, explosionOrigin, explosionRadius, upwardsModifier, ForceMode.VelocityChange);

            Vector3 randomScatter = new Vector3(
                Random.Range(-10f, 10f),
                Random.Range(-4f, 0f),
                Random.Range(-3f, 3f));
            rb.linearVelocity += randomScatter;
            rb.angularVelocity = Random.insideUnitSphere * brickSpinSpeed;
            shatteredCount++;
        }

        // 4. 有碎塊時邊縮小邊清除，快速讓出視線；無碎塊則直接銷毀
        if (shatteredCount > 0)
        {
            StartCoroutine(ShrinkAndDestroyBricksRoutine(childRbs));
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private IEnumerator ShrinkAndDestroyBricksRoutine(Rigidbody[] childRbs)
    {
        Vector3[] initialScales = new Vector3[childRbs.Length];
        for (int i = 0; i < childRbs.Length; i++)
        {
            if (childRbs[i] != null && childRbs[i].gameObject != gameObject)
            {
                initialScales[i] = childRbs[i].transform.localScale;
            }
        }

        float duration = Mathf.Max(0.15f, destroyDelay);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float scaleFactor = 1f - (t * t);

            for (int i = 0; i < childRbs.Length; i++)
            {
                if (childRbs[i] != null && childRbs[i].gameObject != gameObject)
                {
                    childRbs[i].transform.localScale = initialScales[i] * scaleFactor;
                }
            }
            yield return null;
        }

        Destroy(gameObject);
    }
}