using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Collider))]
public class FanKillHazard : MonoBehaviour
{
    [Header("致命傷害設定")]
    [SerializeField] private float lethalDamage = 99999f;
    [Tooltip("勾選後，就算玩家正在 Space 衝刺無敵幀中，被打到一樣會死")]
    [SerializeField] private bool ignoreInvincibility = true;

    [Header("死亡後處理")]
    [SerializeField] private bool reloadSceneOnDeath = true;
    [SerializeField] private float reloadDelay = 1.0f;

    private bool hasKilled = false;

    private void Awake()
    {
        Collider col = GetComponent<Collider>();
        col.isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (hasKilled || other.isTrigger) return;

        PlayerHealth health = other.GetComponentInParent<PlayerHealth>();
        if (health == null) return;

        if (ignoreInvincibility)
        {
            health.SetInvincible(false);
        }

        bool tookDamage = health.TakeDamage(lethalDamage);
        if (tookDamage && health.CurrentHealth <= 0f)
        {
            hasKilled = true;
            Debug.LogError("[FanKillHazard] 玩家被風扇葉片擊中死亡！");

            if (reloadSceneOnDeath)
            {
                StartCoroutine(ReloadAfterDelay());
            }
        }
    }

    private IEnumerator ReloadAfterDelay()
    {
        // 暫時停用玩家移動，避免死後還能繼續跑
        PlayerCubeMovement movement = FindFirstObjectByType<PlayerCubeMovement>();
        if (movement != null)
        {
            movement.enabled = false;
        }

        yield return new WaitForSeconds(reloadDelay);
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}