using System;
using System.Reflection;
using UnityEngine;

namespace MiniProject.Flashback
{
    /// <summary>
    /// Controls the "Old King's Game Loop Flashback" filming camera choreography:
    /// - Phase 1 (0s .. trackDuration = 8s): Smoothly glides VCam_CloseTrack along the hero flight
    ///   (Baby -> Healthy -> Sick -> Fallen + glowing dissolution).
    /// - Phase 2 (8s .. 12s, pullOutDuration = 4s): Smoothly pulls back and tilts into VCam_LoopOverview
    ///   for a wide top-down reveal of the entire looping staircase crowd.
    ///
    /// Automatically integrates with Cinemachine if installed (updating VCam priorities),
    /// and drives Main Camera directly with smooth cubic Hermite blending when Cinemachine is absent.
    /// </summary>
    public class FlashbackCameraDirector : MonoBehaviour
    {
        [Header("Cameras")]
        public Camera mainCamera;
        public Transform vCamCloseTrack;
        public Transform vCamLoopOverview;

        [Header("Close-Track Path (Hero Flight)")]
        public Transform trackStartPoint;
        public Transform trackEndPoint;
        public Transform lookAtStartPoint;
        public Transform lookAtEndPoint;

        [Header("Timing (Seconds)")]
        [Min(0.5f)] public float trackDuration = 8.0f;
        [Min(0.5f)] public float pullOutDuration = 4.0f;
        public float closeTrackFov = 42f;
        public float overviewFov = 50f;

        [Header("Subtle Living Motion")]
        public bool enableSubtleCameraDrift = true;
        public float driftAmplitude = 0.04f;
        public float driftFrequency = 0.45f;

        [Header("Clean Filming Guard")]
        public bool hideAllCanvasesOnPlay = true;

        private float elapsed;
        private bool switchedToOverview;
        private bool usingCinemachineBrain;
        private Component closeCinemachineComp;
        private Component overviewCinemachineComp;

        private void Awake()
        {
            if (mainCamera == null)
                mainCamera = Camera.main;

            if (hideAllCanvasesOnPlay)
                HideAllCanvases();

            DetectCinemachine();
        }

        private void Start()
        {
            elapsed = 0f;
            switchedToOverview = false;

            if (hideAllCanvasesOnPlay)
                HideAllCanvases();

            UpdateCloseTrackRig(0f);

            if (usingCinemachineBrain)
            {
                SetCinemachinePriority(closeCinemachineComp, 20);
                SetCinemachinePriority(overviewCinemachineComp, 10);
            }
            else if (mainCamera != null && vCamCloseTrack != null)
            {
                mainCamera.transform.SetPositionAndRotation(vCamCloseTrack.position, vCamCloseTrack.rotation);
                mainCamera.fieldOfView = closeTrackFov;
            }
        }

        private void LateUpdate()
        {
            elapsed += Time.deltaTime;

            if (elapsed <= trackDuration)
            {
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, trackDuration));
                float easedT = SmoothStep(t);
                UpdateCloseTrackRig(easedT);

                if (!usingCinemachineBrain && mainCamera != null && vCamCloseTrack != null)
                {
                    mainCamera.transform.SetPositionAndRotation(vCamCloseTrack.position, vCamCloseTrack.rotation);
                    mainCamera.fieldOfView = closeTrackFov;
                }
            }
            else
            {
                // Keep close-track settled at the end point (Fallen hero)
                UpdateCloseTrackRig(1f);

                if (usingCinemachineBrain && !switchedToOverview)
                {
                    switchedToOverview = true;
                    SetCinemachinePriority(closeCinemachineComp, 10);
                    SetCinemachinePriority(overviewCinemachineComp, 30);
                }

                if (!usingCinemachineBrain && mainCamera != null && vCamCloseTrack != null && vCamLoopOverview != null)
                {
                    float pullT = Mathf.Clamp01((elapsed - trackDuration) / Mathf.Max(0.01f, pullOutDuration));
                    float easedPull = SmoothStep(pullT);

                    // Subtle arched pullback path so the camera gracefully rises above the staircase rail
                    Vector3 basePos = Vector3.Lerp(vCamCloseTrack.position, vCamLoopOverview.position, easedPull);
                    basePos.y += Mathf.Sin(easedPull * Mathf.PI) * 1.15f;

                    Quaternion rot = Quaternion.Slerp(vCamCloseTrack.rotation, vCamLoopOverview.rotation, easedPull);

                    if (enableSubtleCameraDrift && pullT >= 1f)
                    {
                        float holdTime = elapsed - (trackDuration + pullOutDuration);
                        basePos.x += Mathf.Sin(holdTime * driftFrequency) * driftAmplitude * 2.5f;
                        basePos.z += Mathf.Cos(holdTime * driftFrequency * 0.7f) * driftAmplitude * 2.5f;
                    }

                    mainCamera.transform.SetPositionAndRotation(basePos, rot);
                    mainCamera.fieldOfView = Mathf.Lerp(closeTrackFov, overviewFov, easedPull);
                }
            }
        }

        private void UpdateCloseTrackRig(float t)
        {
            if (vCamCloseTrack == null || trackStartPoint == null || trackEndPoint == null)
                return;

            Vector3 pos = Vector3.Lerp(trackStartPoint.position, trackEndPoint.position, t);
            if (enableSubtleCameraDrift)
            {
                pos.y += Mathf.Sin(elapsed * driftFrequency * Mathf.PI) * driftAmplitude;
            }
            vCamCloseTrack.position = pos;

            if (lookAtStartPoint != null && lookAtEndPoint != null)
            {
                Vector3 lookTarget = Vector3.Lerp(lookAtStartPoint.position, lookAtEndPoint.position, t);
                Vector3 dir = lookTarget - pos;
                if (dir.sqrMagnitude > 0.0001f)
                    vCamCloseTrack.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }
        }

        private static float SmoothStep(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        private static void HideAllCanvases()
        {
            var canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var c in canvases)
            {
                if (c != null && c.gameObject.activeSelf)
                    c.gameObject.SetActive(false);
            }
        }

        private void DetectCinemachine()
        {
            usingCinemachineBrain = false;
            if (mainCamera == null) return;

            var brainType = FindType("Unity.Cinemachine.CinemachineBrain") ?? FindType("Cinemachine.CinemachineBrain");
            var vcamType = FindType("Unity.Cinemachine.CinemachineCamera") ?? FindType("Cinemachine.CinemachineVirtualCamera");

            if (brainType == null || vcamType == null)
                return;

            var brain = mainCamera.GetComponent(brainType);
            closeCinemachineComp = vCamCloseTrack != null ? vCamCloseTrack.GetComponent(vcamType) : null;
            overviewCinemachineComp = vCamLoopOverview != null ? vCamLoopOverview.GetComponent(vcamType) : null;

            if (brain != null && closeCinemachineComp != null && overviewCinemachineComp != null)
                usingCinemachineBrain = true;
        }

        private static void SetCinemachinePriority(Component vcam, int priority)
        {
            if (vcam == null) return;
            var t = vcam.GetType();
            var prop = t.GetProperty("Priority", BindingFlags.Public | BindingFlags.Instance);
            if (prop == null) return;

            if (prop.PropertyType == typeof(int))
            {
                prop.SetValue(vcam, priority);
            }
            else
            {
                // Cinemachine 3 PrioritySettings struct has Value (int) and Enabled (bool)
                object pVal = prop.GetValue(vcam);
                if (pVal != null)
                {
                    var valField = pVal.GetType().GetField("m_Value", BindingFlags.NonPublic | BindingFlags.Instance)
                                ?? pVal.GetType().GetField("Value", BindingFlags.Public | BindingFlags.Instance);
                    var enField = pVal.GetType().GetField("Enabled", BindingFlags.Public | BindingFlags.Instance);
                    if (valField != null) valField.SetValue(pVal, priority);
                    if (enField != null) enField.SetValue(pVal, true);
                    prop.SetValue(vcam, pVal);
                }
            }
        }

        private static Type FindType(string fullName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var found = asm.GetType(fullName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
