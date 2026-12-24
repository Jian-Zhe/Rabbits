using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class OpeningCutsceneTour : MonoBehaviour
{
    [System.Serializable]
    public class TourWaypoint
    {
        public string stepName = "Waypoint";
        [Tooltip("運鏡經過的空間位置 (可建立空物件當座標錨點)")]
        public Transform cameraPositionMarker;
        [Tooltip("攝影機在此航點要注視的目標 (例如 Boss、各弱點、玩家)")]
        public Transform lookAtTarget;
        [Tooltip("抵達此航點所需的飛行時間 (秒)")]
        public float travelDuration = 2.5f;
        [Tooltip("在此目標停留觀望的時間 (秒)")]
        public float dwellTime = 0.5f;
    }

    [Header("航點設置 (依序：Boss -> 弱點3 -> 弱點2 -> 弱點1 -> 玩家)")]
    [SerializeField] private List<TourWaypoint> waypoints = new List<TourWaypoint>();

    [Header("攝影機設定")]
    [SerializeField] private Camera cutsceneCamera;        // 導覽專用攝影機 (若留空會自動建立或抓 Main Camera)
    [SerializeField] private CameraController playerCameraScript; // 玩家原本的攝影機控制腳本
    [SerializeField] private PlayerCubeMovement playerMovement;   // 玩家移動腳本 (開場期間禁止操作)

    [Header("跳過設定")]
    [SerializeField] private bool allowSkip = true; // 允許按 ESC 或 空白鍵跳過導覽

    public static bool IsCutscenePlaying { get; private set; }
    public static int LastSkipFrame { get; private set; } = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCutsceneFlag()
    {
        IsCutscenePlaying = false;
        LastSkipFrame = -1;
    }

    private bool isPlaying = false;
    private Coroutine tourRoutine;

    void Start()
    {
        if (waypoints.Count == 0)
        {
            IsCutscenePlaying = false;
            return;
        }

        // 若無指定導覽攝影機，先暫時使用 Main Camera
        if (cutsceneCamera == null && Camera.main != null)
        {
            cutsceneCamera = Camera.main;
        }

        // 開場暫停玩家控制與原本的攝影機追蹤
        IsCutscenePlaying = true;
        SetPlayerInputState(false);

        tourRoutine = StartCoroutine(PlayTourRoutine());
    }

    void Update()
    {
        if (isPlaying && allowSkip)
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Space))
            {
                SkipTour();
            }
        }
    }

    private IEnumerator PlayTourRoutine()
    {
        isPlaying = true;

        if (waypoints.Count > 0 && waypoints[0].cameraPositionMarker != null)
        {
            // 瞬間定位至起點
            cutsceneCamera.transform.position = waypoints[0].cameraPositionMarker.position;
            if (waypoints[0].lookAtTarget != null)
            {
                cutsceneCamera.transform.LookAt(waypoints[0].lookAtTarget.position);
            }
        }

        // 依序走訪各個航點
        for (int i = 0; i < waypoints.Count; i++)
        {
            TourWaypoint wp = waypoints[i];
            if (wp.cameraPositionMarker == null) continue;

            Vector3 startPos = cutsceneCamera.transform.position;
            Quaternion startRot = cutsceneCamera.transform.rotation;

            Vector3 targetPos = wp.cameraPositionMarker.position;
            Quaternion endRot = startRot;
            if (wp.lookAtTarget != null)
            {
                Vector3 finalLookDir = wp.lookAtTarget.position - targetPos;
                if (finalLookDir.sqrMagnitude > 0.001f)
                {
                    endRot = Quaternion.LookRotation(finalLookDir.normalized, Vector3.up);
                }
            }

            Vector3 startEuler = startRot.eulerAngles;
            Vector3 endEuler = endRot.eulerAngles;
            float elapsed = 0f;

            // 1. 平滑飛行至目標航點（分開插值 Yaw 與 Pitch 並鎖定 Roll = 0，避免 180 度轉向時畫面翻轉）
            while (elapsed < wp.travelDuration)
            {
                elapsed += Time.unscaledDeltaTime; // 使用 unscaledDeltaTime，不受 timeScale 影響
                float t = Mathf.Clamp01(elapsed / wp.travelDuration);
                
                // 平滑緩動 (SmoothStep S形曲線)
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                cutsceneCamera.transform.position = Vector3.Lerp(startPos, targetPos, smoothT);

                if (wp.lookAtTarget != null)
                {
                    float yaw = Mathf.LerpAngle(startEuler.y, endEuler.y, smoothT);
                    float pitch = Mathf.LerpAngle(startEuler.x, endEuler.x, smoothT);
                    cutsceneCamera.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
                }

                yield return null;
            }

            cutsceneCamera.transform.position = targetPos;
            if (wp.lookAtTarget != null)
            {
                cutsceneCamera.transform.rotation = endRot;
            }

            // 2. 在航點稍作停留
            if (wp.dwellTime > 0f)
            {
                yield return new WaitForSecondsRealtime(wp.dwellTime);
            }
        }

        FinishTour();
    }

    private void SkipTour()
    {
        LastSkipFrame = Time.frameCount;
        if (tourRoutine != null)
        {
            StopCoroutine(tourRoutine);
        }
        FinishTour();
    }

    private void FinishTour()
    {
        isPlaying = false;
        IsCutscenePlaying = false;

        // 還原並啟用原本的玩家控制與攝影機腳本
        SetPlayerInputState(true);

        Debug.Log("<color=green>[OpeningCutscene] 開場導覽結束，戰鬥開始！</color>");
    }

    private void OnDestroy()
    {
        if (isPlaying)
        {
            IsCutscenePlaying = false;
        }
    }

    private void SetPlayerInputState(bool enable)
    {
        if (playerMovement != null)
        {
            playerMovement.enabled = enable;
        }

        if (playerCameraScript != null)
        {
            playerCameraScript.enabled = enable;
        }
    }

    private void OnDrawGizmosSelected()
    {
        // Scene 視窗畫出路徑連線
        if (waypoints == null || waypoints.Count == 0) return;

        Gizmos.color = Color.yellow;
        for (int i = 0; i < waypoints.Count; i++)
        {
            if (waypoints[i].cameraPositionMarker != null)
            {
                Gizmos.DrawWireSphere(waypoints[i].cameraPositionMarker.position, 0.8f);

                if (i < waypoints.Count - 1 && waypoints[i + 1].cameraPositionMarker != null)
                {
                    Gizmos.DrawLine(waypoints[i].cameraPositionMarker.position, waypoints[i + 1].cameraPositionMarker.position);
                }

                if (waypoints[i].lookAtTarget != null)
                {
                    Gizmos.color = Color.red;
                    Gizmos.DrawLine(waypoints[i].cameraPositionMarker.position, waypoints[i].lookAtTarget.position);
                    Gizmos.color = Color.yellow;
                }
            }
        }
    }
}