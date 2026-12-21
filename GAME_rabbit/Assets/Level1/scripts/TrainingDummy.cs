using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public class TrainingDummy : MonoBehaviour
{
    [Header("木人樁設定")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private Color hitColor = Color.red; // 受擊閃爍顏色

    [Header("死亡觸發事件 (選填)")]
    public UnityEvent onDeath; // ★ 新增：在 Inspector 指定死後要呼叫的函式

    [Header("死亡音效設定")]
    [SerializeField] private AudioClip deathSoundClip;
    [Range(0f, 1f)] [SerializeField] private float deathSoundVolume = 1.0f;
    private float currentHealth;
    private bool isDead = false; // ★ 新增：避免連續攻擊重複觸發 Die()
    private MeshRenderer meshRenderer;
    private Color originalColor;
    private Rigidbody rb;

    void Awake()
    {
        currentHealth = maxHealth;
        meshRenderer = GetComponent<MeshRenderer>();
        rb = GetComponent<Rigidbody>();

        if (meshRenderer != null)
        {
            originalColor = meshRenderer.material.color;
        }
    }

    /// <summary>
    /// 供外部攻擊來源呼叫的受擊介面
    /// </summary>
    public void TakeDamage(float damage, Vector3 knockbackForce)
    {
        currentHealth -= damage;
        Debug.Log($"<color=orange>[受擊] {gameObject.name} 受到 {damage} 點傷害！剩餘血量: {currentHealth}</color>");

        // 受擊擊退物理效果
        if (rb != null && !rb.isKinematic)
        {
            rb.AddForce(knockbackForce, ForceMode.Impulse);
        }

        // 受擊短暫閃爍紅光
        if (meshRenderer != null)
        {
            StopAllCoroutines();
            StartCoroutine(FlashHitColor());
        }

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    private IEnumerator FlashHitColor()
    {
        meshRenderer.material.color = hitColor;
        yield return new WaitForSeconds(0.15f);
        meshRenderer.material.color = originalColor;
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;

        Debug.Log($"<color=red>[擊破] {gameObject.name} 已被摧毀！</color>");

        onDeath?.Invoke(); // ★ 觸發死亡事件
        PlayDeathSound();

        Destroy(gameObject, 0.05f);
    }

    private void PlayDeathSound()
    {
        if (deathSoundClip == null) return;

        Camera cam = Camera.main;
        if (cam != null)
        {
            AudioSource camAudio = cam.GetComponent<AudioSource>();
            if (camAudio == null)
            {
                camAudio = cam.gameObject.AddComponent<AudioSource>();
                camAudio.playOnAwake = false;
                camAudio.spatialBlend = 0f;
                camAudio.dopplerLevel = 0f;
            }
            camAudio.pitch = 1.0f;
            camAudio.PlayOneShot(deathSoundClip, deathSoundVolume);
        }
        else
        {
            AudioSource.PlayClipAtPoint(deathSoundClip, transform.position, deathSoundVolume);
        }
    }
}