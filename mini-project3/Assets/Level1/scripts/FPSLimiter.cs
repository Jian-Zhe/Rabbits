using UnityEngine;

public class FPSLimiter : MonoBehaviour
{
    [Header("幀率設定")]
    [Tooltip("目標鎖定的 FPS (例如 60)")]
    [SerializeField] private int targetFPS = 60;

    void Awake()
    {
        // 1. 關閉垂直同步 (VSync)
        // 若開啟垂直同步，targetFrameRate 會被螢幕更新率覆蓋而失效
        QualitySettings.vSyncCount = 0;

        // 2. 設定目標幀率
        Application.targetFrameRate = targetFPS;

        Debug.Log($"[系統] 遊戲幀率已鎖定為: {targetFPS} FPS");
    }
}