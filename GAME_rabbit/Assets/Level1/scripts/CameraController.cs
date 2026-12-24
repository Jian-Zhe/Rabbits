using UnityEngine;

public enum CameraMode
{
    FirstPerson,
    ThirdPerson
}

public class CameraController : MonoBehaviour
{
    [Header("目標對象")]
    [SerializeField] private Transform target; // 玩家 (Cube)
    [SerializeField] private Vector3 firstPersonOffset = new Vector3(0f, 0.6f, 0f);
    [SerializeField] private Vector3 thirdPersonPivotOffset = new Vector3(0f, 1f, 0f);

    [Header("模式設定")]
    [SerializeField] private CameraMode currentMode = CameraMode.ThirdPerson;
    [SerializeField] private KeyCode switchModeKey = KeyCode.V;

    [Header("視角旋轉 (Pitch & Yaw)")]
    [SerializeField] private float mouseSensitivity = 120f;
    [SerializeField] private float minPitch = -30f;
    [SerializeField] private float maxPitch = 70f;

    [Header("第三人稱距離調整 (Zoom)")]
    [SerializeField] private float distance = 5f;
    [SerializeField] private float minDistance = 1.5f;
    [SerializeField] private float maxDistance = 10f;
    [SerializeField] private float zoomSensitivity = 3f;

    [Header("鏡頭震動設定 (CameraShakeFX)")]
    [SerializeField] private StressReceiver stressReceiver;
    [SerializeField] private float shakeTraumaExponent = 1.5f;
    [SerializeField] private Vector3 maxAngularShake = new Vector3(3f, 3f, 2f);
    [SerializeField] private Vector3 maxTranslationShake = new Vector3(0.35f, 0.35f, 0.25f);

    private float yaw = 0f;
    private float pitch = 15f;

    // 提供給外部腳本讀取當前相機模式
    public CameraMode CurrentMode => currentMode;

    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (target == null)
        {
            GameObject playerObj = GameObject.FindWithTag("Player");
            if (playerObj != null) target = playerObj.transform;
        }

        Vector3 angles = transform.eulerAngles;
        yaw = angles.y;
        pitch = angles.x;

        EnsureShakeReceiver();
    }

    private void EnsureShakeReceiver()
    {
        if (stressReceiver == null || stressReceiver.transform == transform)
        {
            Transform existingRig = transform.Find("CameraShakeRig");
            GameObject rigObj = existingRig != null ? existingRig.gameObject : new GameObject("CameraShakeRig");
            if (existingRig == null)
            {
                rigObj.transform.SetParent(transform, false);
                rigObj.transform.localPosition = Vector3.zero;
                rigObj.transform.localRotation = Quaternion.identity;
            }

            stressReceiver = rigObj.GetComponent<StressReceiver>();
            if (stressReceiver == null)
            {
                stressReceiver = rigObj.AddComponent<StressReceiver>();
            }

            stressReceiver.TraumaExponent = shakeTraumaExponent;
            stressReceiver.MaximumAngularShake = maxAngularShake;
            stressReceiver.MaximumTranslationShake = maxTranslationShake;
        }
    }

    void Update()
    {
        // 1. 切換模式
        if (Input.GetKeyDown(switchModeKey))
        {
            currentMode = (currentMode == CameraMode.FirstPerson) ? CameraMode.ThirdPerson : CameraMode.FirstPerson;
            
            // 若切換到第一人稱，立即將相機 yaw 與角色的當前朝向同步
            if (currentMode == CameraMode.FirstPerson && target != null)
            {
                yaw = target.eulerAngles.y;
            }
        }

        // 2. 視角旋轉輸入
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity * Time.unscaledDeltaTime;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity * Time.unscaledDeltaTime;

        yaw += mouseX;
        pitch -= mouseY;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

        // 3. 第三人稱滾輪縮放
        if (currentMode == CameraMode.ThirdPerson)
        {
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            distance = Mathf.Clamp(distance - scroll * zoomSensitivity, minDistance, maxDistance);
        }
    }

    void LateUpdate()
    {
        if (target == null) return;

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 basePosition;

        if (currentMode == CameraMode.FirstPerson)
        {
            // 第一人稱：同步玩家的 Y 軸旋轉 (Yaw)
            target.rotation = Quaternion.Euler(0f, yaw, 0f);

            // 相機固定在玩家眼部位置，朝向帶有俯仰 (Pitch) 與偏航 (Yaw)
            basePosition = target.position + firstPersonOffset;
        }
        else
        {
            // 第三人稱：相機圍繞玩家基準點旋轉，不干涉玩家本體旋轉
            Vector3 pivot = target.position + thirdPersonPivotOffset;
            basePosition = pivot - (rotation * Vector3.forward * distance);
        }

        if (stressReceiver != null && stressReceiver.transform != transform)
        {
            transform.position = basePosition + (rotation * stressReceiver.transform.localPosition);
            transform.rotation = rotation * stressReceiver.transform.localRotation;
        }
        else
        {
            transform.position = basePosition;
            transform.rotation = rotation;
        }
    }
}