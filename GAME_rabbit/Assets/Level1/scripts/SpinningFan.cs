using UnityEngine;

public class SpinningFan : MonoBehaviour
{
    [Header("旋轉設定")]
    [Tooltip("每秒旋轉角度（正數順時針、負數逆時針，例如 180 或 -240）")]
    [SerializeField] private float rotationSpeed = 180f;

    [Tooltip("是否一開始就旋轉（若要等圓柱升起後再啟動，可先設 false）")]
    [SerializeField] private bool isSpinning = false;

    [Tooltip("啟動加速到全速所需的秒數（給玩家反應時間）")]
    [SerializeField] private float spinUpDuration = 1.2f;

    private float currentSpeed = 0f;
    private float spinTimer = 0f;

    public void Configure(float speed, bool startImmediately)
    {
        rotationSpeed = speed;
        isSpinning = startImmediately;
        currentSpeed = startImmediately ? speed : 0f;
    }

    public void StartSpinning()
    {
        isSpinning = true;
        spinTimer = 0f;
    }

    private void Update()
    {
        if (!isSpinning) return;

        if (spinUpDuration > 0f && spinTimer < spinUpDuration)
        {
            spinTimer += Time.deltaTime;
            float t = Mathf.Clamp01(spinTimer / spinUpDuration);
            currentSpeed = Mathf.Lerp(0f, rotationSpeed, t);
        }
        else
        {
            currentSpeed = rotationSpeed;
        }

        transform.Rotate(0f, currentSpeed * Time.deltaTime, 0f, Space.Self);
    }
}