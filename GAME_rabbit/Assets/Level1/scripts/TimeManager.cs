using UnityEngine;

public class TimeManager : MonoBehaviour
{
    [Header("時間減緩設定")]
    [Range(0.05f, 1f)]
    [SerializeField] private float slowTimeScale = 0.25f; // 放慢倍率
    [SerializeField] private float transitionSpeed = 15f;
    [SerializeField] private PlayerStamina playerStamina; // 綁定玩家精力組件

    [Header("時間緩慢音效設定")]
    [SerializeField] private AudioSource sfxAudioSource;     // 拖入玩家身上不勾選 Loop 的那顆 sfxAudioSource
    [SerializeField] private AudioClip slowTimeStartClip;    // 按下右鍵進入緩慢時間的音效
    [SerializeField] private AudioClip slowTimeEndClip;      // (選用) 退出緩慢時間恢復正常速度的音效
    [Tooltip("勾選後，時間變慢時此音效依然維持原本的正常速度與音高播放")]
    [SerializeField] private bool ignoreTimeScale = true;

    private float targetTimeScale = 1.0f;
    private float defaultFixedDeltaTime;
    private bool isSlowing = false;
    private bool wasSlowingLastFrame = false; // 記錄上一幀是否處於時緩狀態

    void Awake()
    {
        defaultFixedDeltaTime = Time.fixedDeltaTime;
        if (playerStamina == null)
        {
            playerStamina = FindFirstObjectByType<PlayerStamina>();
        }
    }

    void Update()
    {
        // 按下滑鼠右鍵且精力足夠時啟動時緩
        if (Input.GetMouseButton(1) && playerStamina != null && playerStamina.CurrentStamina > 0f)
        {
            bool canMaintain = playerStamina.TryConsumeStaminaForSlowMo();
            if (canMaintain)
            {
                targetTimeScale = slowTimeScale;
                isSlowing = true;
            }
            else
            {
                // 精力耗盡強制彈回原速
                targetTimeScale = 1.0f;
                isSlowing = false;
            }
        }
        else
        {
            targetTimeScale = 1.0f;
            isSlowing = false;
        }

        // 狀態切換偵測：只在「剛進入時緩」或「剛退出時緩」的瞬間播放一次音效
        if (isSlowing && !wasSlowingLastFrame)
        {
            PlaySlowTimeStartSound();
        }
        else if (!isSlowing && wasSlowingLastFrame)
        {
            PlaySlowTimeEndSound();
        }
        wasSlowingLastFrame = isSlowing;

        // 平滑縮放時間與物理步長
        if (Mathf.Abs(Time.timeScale - targetTimeScale) > 0.001f)
        {
            Time.timeScale = Mathf.Lerp(Time.timeScale, targetTimeScale, transitionSpeed * Time.unscaledDeltaTime);
            Time.fixedDeltaTime = defaultFixedDeltaTime * Time.timeScale;
        }
        else
        {
            Time.timeScale = targetTimeScale;
            Time.fixedDeltaTime = defaultFixedDeltaTime * targetTimeScale;
        }
    }

    private void PlaySlowTimeStartSound()
    {
        if (slowTimeStartClip == null) return;

        if (ignoreTimeScale)
        {
            PlayUnscaledOneShot(slowTimeStartClip, 1.0f);
        }
        else if (sfxAudioSource != null)
        {
            sfxAudioSource.PlayOneShot(slowTimeStartClip);
        }
    }

    private void PlaySlowTimeEndSound()
    {
        if (slowTimeEndClip == null) return;

        if (sfxAudioSource != null)
        {
            sfxAudioSource.PlayOneShot(slowTimeEndClip);
        }
    }

    /// <summary>
    /// 播放不受 Time.timeScale 影響的原速音效
    /// </summary>
    private void PlayUnscaledOneShot(AudioClip clip, float volume)
    {
        GameObject tempAudioObj = new GameObject("TempUnscaledAudio");
        tempAudioObj.transform.position = Camera.main != null ? Camera.main.transform.position : transform.position;

        AudioSource tempSource = tempAudioObj.AddComponent<AudioSource>();
        tempSource.clip = clip;
        tempSource.volume = volume;
        tempSource.spatialBlend = 0f; // 2D 音效
        tempSource.Play();

        // 依真實時間銷毀，避免因 timeScale 變小導致物件過晚銷毀
        Destroy(tempAudioObj, clip.length);
    }

    void OnDestroy()
    {
        Time.timeScale = 1.0f;
        Time.fixedDeltaTime = defaultFixedDeltaTime;
    }
}