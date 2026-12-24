using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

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
    [SerializeField] private AudioClip slowTimeHeartbeatClip; // 慢動作期間循環播放的心跳音效
    [Range(0f, 5f)] [SerializeField] private float slowTimeSfxVolume = 1.0f;
    [Range(0f, 5f)] [SerializeField] private float heartbeatVolume = 0.7f;
    [Tooltip("勾選後，時間變慢時此音效依然維持原本的正常速度與音高播放")]
    [SerializeField] private bool ignoreTimeScale = true;

    [Header("URP 子彈時間畫面特效")]
    [SerializeField] private bool enableBulletTimeVfx = true;
    [SerializeField] private float vfxFadeSpeed = 10f;
    [Range(0f, 1f)] [SerializeField] private float maxVignetteIntensity = 0.45f;
    [Range(0f, 1f)] [SerializeField] private float maxChromaticAberration = 0.65f;
    [SerializeField] private Color slowMoTintColor = new Color(0.72f, 0.86f, 1.0f, 1f);
    [Range(-100f, 0f)] [SerializeField] private float slowMoSaturation = -35f;

    private float targetTimeScale = 1.0f;
    private float defaultFixedDeltaTime;
    private bool isSlowing = false;
    private bool wasSlowingLastFrame = false; // 記錄上一幀是否處於時緩狀態
    private AudioSource heartbeatSource;
    private Volume bulletTimeVolume;
    private VolumeProfile bulletTimeProfile;

    void Awake()
    {
        defaultFixedDeltaTime = Time.fixedDeltaTime;
        if (playerStamina == null)
        {
            playerStamina = FindFirstObjectByType<PlayerStamina>();
        }

        EnsureHeartbeatAudioSource();
        EnsureBulletTimeVolume();
    }

    private void EnsureHeartbeatAudioSource()
    {
        if (heartbeatSource != null) return;
        GameObject hbObj = new GameObject("BulletTime_HeartbeatAudio");
        hbObj.transform.SetParent(transform, false);
        heartbeatSource = hbObj.AddComponent<AudioSource>();
        heartbeatSource.playOnAwake = false;
        heartbeatSource.loop = true;
        heartbeatSource.spatialBlend = 0f;
        heartbeatSource.dopplerLevel = 0f;
    }

    private void EnsureBulletTimeVolume()
    {
        if (!enableBulletTimeVfx || bulletTimeVolume != null) return;

        GameObject volObj = new GameObject("BulletTime_URP_Volume");
        volObj.transform.SetParent(transform, false);
        bulletTimeVolume = volObj.AddComponent<Volume>();
        bulletTimeVolume.isGlobal = true;
        bulletTimeVolume.priority = 50f;
        bulletTimeVolume.weight = 0f;

        bulletTimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();

        Vignette vignette = bulletTimeProfile.Add<Vignette>(true);
        vignette.color.Override(Color.black);
        vignette.intensity.Override(maxVignetteIntensity);
        vignette.smoothness.Override(0.35f);

        ChromaticAberration chromatic = bulletTimeProfile.Add<ChromaticAberration>(true);
        chromatic.intensity.Override(maxChromaticAberration);

        ColorAdjustments colorAdj = bulletTimeProfile.Add<ColorAdjustments>(true);
        colorAdj.colorFilter.Override(slowMoTintColor);
        colorAdj.saturation.Override(slowMoSaturation);

        bulletTimeVolume.profile = bulletTimeProfile;
    }

    void Update()
    {
        // 若暫停選單或死亡畫面開啟中，交由 UnifiedLevelUiManager 控制 Time.timeScale = 0，不要覆寫回來
        if (MiniProject.UI.UnifiedLevelUiManager.IsOverlayOpen)
        {
            SetHeartbeatPlaying(false);
            return;
        }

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
            SetHeartbeatPlaying(true);
        }
        else if (!isSlowing && wasSlowingLastFrame)
        {
            PlaySlowTimeEndSound();
            SetHeartbeatPlaying(false);
        }
        wasSlowingLastFrame = isSlowing;

        if (bulletTimeVolume != null)
        {
            float targetWeight = (enableBulletTimeVfx && isSlowing) ? 1f : 0f;
            bulletTimeVolume.weight = Mathf.MoveTowards(bulletTimeVolume.weight, targetWeight, vfxFadeSpeed * Time.unscaledDeltaTime);
        }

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

    private void SetHeartbeatPlaying(bool shouldPlay)
    {
        if (heartbeatSource == null) return;
        if (shouldPlay && slowTimeHeartbeatClip != null)
        {
            heartbeatSource.clip = slowTimeHeartbeatClip;
            heartbeatSource.volume = Mathf.Clamp01(heartbeatVolume);
            if (!heartbeatSource.isPlaying)
            {
                heartbeatSource.Play();
            }
        }
        else if (!shouldPlay && heartbeatSource.isPlaying)
        {
            heartbeatSource.Stop();
        }
    }

    private void PlaySlowTimeStartSound()
    {
        if (slowTimeStartClip == null) return;

        if (ignoreTimeScale)
        {
            PlayUnscaledOneShot(slowTimeStartClip, slowTimeSfxVolume);
        }
        else if (sfxAudioSource != null)
        {
            sfxAudioSource.PlayOneShot(slowTimeStartClip, slowTimeSfxVolume);
        }
    }

    private void PlaySlowTimeEndSound()
    {
        if (slowTimeEndClip == null) return;

        if (ignoreTimeScale)
        {
            PlayUnscaledOneShot(slowTimeEndClip, slowTimeSfxVolume);
        }
        else if (sfxAudioSource != null)
        {
            sfxAudioSource.PlayOneShot(slowTimeEndClip, slowTimeSfxVolume);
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
        SetHeartbeatPlaying(false);
        if (bulletTimeProfile != null)
        {
            Destroy(bulletTimeProfile);
        }
    }
}