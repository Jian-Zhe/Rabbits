using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PostBossArenaEvent : MonoBehaviour
{
    [Serializable]
    public class FanLayerConfig
    {
        public string layerName = "Fan Layer";
        [Tooltip("風扇最終懸停的高度 (Y 軸)，用來做出高低差")]
        public float targetHeight = 1.0f;
        [Tooltip("旋轉速度（正=順時針，負=逆時針）")]
        public float rotationSpeed = 160f;
        [Tooltip("整體縮放倍率（預設 1 = 覆蓋半徑約 38）")]
        public float scale = 1f;
        [Tooltip("初始角度偏移 (度)")]
        public float initialAngleOffset = 0f;
    }

    [Header("圓形範圍設定（以紅色 Cover 圓為準）")]
    [SerializeField] private Vector3 circleCenter = Vector3.zero;
    [Tooltip("紅色 Cover 圍成的半徑為 40，設 41.5 可一併清除圓周上的紅色 Cover")]
    [SerializeField] private float arenaRadius = 40f;
    [SerializeField] private float clearRadius = 41.5f;

    [Header("保護名單（清除時絕對不會刪掉）")]
    [Tooltip("拖入地板物件 (MapGenerator/Generated_Custom_Arena/Floor)")]
    [SerializeField] private GameObject floorObject;
    [Tooltip("拖入不想被清掉的其他物件（例如出生點、特定 Portal 等）")]
    [SerializeField] private List<GameObject> extraProtectedObjects = new List<GameObject>();

    [Header("升起圓柱外觀設定")]
    [SerializeField] private float cylinderHeight = 20f;
    [SerializeField] private float wallThickness = 1.5f;
    [SerializeField] private int cylinderSegments = 48;
    [SerializeField] private Material cylinderMaterial;
    [SerializeField] private float riseDuration = 2.5f;

    [Header("多層風扇設定（高低差）")]
    [SerializeField] private SpinningFan threeBladeFanPrefab;
    [SerializeField] private List<FanLayerConfig> fanLayers = new List<FanLayerConfig>()
    {
        new FanLayerConfig { layerName = "Layer 1 (低層)", targetHeight = 1.0f, rotationSpeed = 140f, initialAngleOffset = 0f },
        new FanLayerConfig { layerName = "Layer 2 (中層逆轉)", targetHeight = 3.5f, rotationSpeed = -180f, initialAngleOffset = 45f },
        new FanLayerConfig { layerName = "Layer 3 (高層高速)", targetHeight = 6.5f, rotationSpeed = 220f, initialAngleOffset = 20f }
    };

    [Header("圓柱中央跨關卡傳送門 (選填)")]
    [SerializeField] private GameObject centerPortalPrefab;
    [SerializeField] private string targetSceneName = "BossArena";
    [SerializeField] private Vector3 centerPortalOffset = new Vector3(0f, 0.05f, 0f);

    [Header("擊敗 Boss 後才顯示的場景物件")]
    [SerializeField] private List<GameObject> revealAfterBossObjects = new List<GameObject>();
    [SerializeField] private List<string> revealAfterBossObjectNames = new List<string>() { "Portal (3)" };

    [Header("過場運鏡設定（比照 OpeningManager）")]
    [Tooltip("攝影機要飛過去的錨點（建議放高處俯瞰圓柱，例如 (0, 30, -65)）")]
    [SerializeField] private Transform cutsceneCameraMarker;
    [Tooltip("攝影機要注視的目標（留空會自動看向圓柱中心偏上方）")]
    [SerializeField] private Transform cutsceneLookAtTarget;
    [SerializeField] private Vector3 defaultLookAtOffset = new Vector3(0f, 5f, 0f);
    [Tooltip("運鏡飛過去的時間 (秒)")]
    [SerializeField] private float cameraMoveDuration = 1.2f;
    [Tooltip("圓柱升起且風扇啟動後，停留觀看的秒數")]
    [SerializeField] private float postRiseDwellTime = 0.8f;
    [Tooltip("運鏡飛回玩家視角的時間 (秒，設 0 代表直接切回)")]
    [SerializeField] private float cameraReturnDuration = 0.8f;

    [Header("玩家與相機引用（留空會自動抓取）")]
    [SerializeField] private Camera cutsceneCamera;
    [SerializeField] private CameraController playerCameraScript;
    [SerializeField] private PlayerCubeMovement playerMovement;

    [Header("風扇升起 / 塔樓持續音效設定 (ゴゴゴゴ)")]
    [SerializeField] private AudioClip towerRiseSoundClip;
    [Range(0f, 5f)] [SerializeField] private float towerRiseSoundVolume = 1.0f;
    [Tooltip("不勾選：轉場結束時淡出停止；勾選：轉場結束後風扇塔仍會在 3D 空間持續發出聲音")]
    [SerializeField] private bool keepPlayingOnTowerAfterTransition = false;
    [SerializeField] private float transitionFadeOutDuration = 0.6f;
    [SerializeField] private float towerAudioMinDistance = 12f;
    [SerializeField] private float towerAudioMaxDistance = 80f;

    private bool hasTriggered = false;
    private readonly List<SpinningFan> spawnedFans = new List<SpinningFan>();
    private PlayerHealth playerHealth;
    private bool wasInvincibleBeforeCutscene = false;
    private AudioSource towerAudioSource;

    private void Awake()
    {
        ResolveRevealObjects();
        SetRevealObjectsActive(false);
    }

    private void ResolveRevealObjects()
    {
        for (int i = 0; i < revealAfterBossObjectNames.Count; i++)
        {
            string objName = revealAfterBossObjectNames[i];
            if (string.IsNullOrEmpty(objName)) continue;

            GameObject found = GameObject.Find(objName);
            if (found != null && !revealAfterBossObjects.Contains(found))
            {
                revealAfterBossObjects.Add(found);
            }
        }

        for (int i = 0; i < revealAfterBossObjects.Count; i++)
        {
            GameObject obj = revealAfterBossObjects[i];
            if (obj != null && !extraProtectedObjects.Contains(obj))
            {
                extraProtectedObjects.Add(obj);
            }
        }
    }

    private void SetRevealObjectsActive(bool active)
    {
        for (int i = 0; i < revealAfterBossObjects.Count; i++)
        {
            if (revealAfterBossObjects[i] != null)
            {
                revealAfterBossObjects[i].SetActive(active);
            }
        }
    }

    [ContextMenu("測試觸發 Boss 戰後事件")]
    public void TriggerArenaEvent()
    {
        if (hasTriggered) return;
        hasTriggered = true;

        Debug.Log("<color=magenta>[PostBossArenaEvent] Boss 已被擊敗！切換運鏡並開始清理場地！</color>");
        StartCoroutine(ArenaTransitionRoutine());
    }

    private IEnumerator ArenaTransitionRoutine()
    {
        ResolveReferences();

        // 1. 鎖定玩家動作與相機控制（比照 OpeningCutsceneTour）
        SetPlayerControl(false);

        bool hasCutsceneCam = cutsceneCamera != null && cutsceneCameraMarker != null;
        Vector3 savedCamPos = Vector3.zero;
        Quaternion savedCamRot = Quaternion.identity;

        // 2. 攝影機平滑飛向俯瞰圓柱的運鏡點
        if (hasCutsceneCam)
        {
            savedCamPos = cutsceneCamera.transform.position;
            savedCamRot = cutsceneCamera.transform.rotation;

            Vector3 lookPos = cutsceneLookAtTarget != null
                ? cutsceneLookAtTarget.position
                : circleCenter + defaultLookAtOffset;

            yield return StartCoroutine(MoveCameraSmooth(
                savedCamPos,
                savedCamRot,
                cutsceneCameraMarker.position,
                lookPos,
                cameraMoveDuration
            ));
        }
        else if (cutsceneCameraMarker == null)
        {
            Debug.LogWarning("[PostBossArenaEvent] 尚未指派 Cutscene Camera Marker，將略過運鏡直接升起圓柱。");
        }

        // 3. 清除紅色圓內的所有非地板物件
        ClearObjectsInsideCircle();

        // 4. 在地底下建立空心圓柱、多層風扇與中央 Portal
        GameObject arenaContainer = BuildRisingCylinderAndFans();
        Vector3 startPos = new Vector3(0f, -cylinderHeight - 2f, 0f);
        Vector3 endPos = Vector3.zero;
        arenaContainer.transform.position = startPos;

        // 5. 平滑升起圓柱（同時開始播放升起音效）
        StartTowerRiseAudio(arenaContainer);
        float elapsed = 0f;
        while (elapsed < riseDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / riseDuration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);
            arenaContainer.transform.position = Vector3.Lerp(startPos, endPos, smoothT);
            yield return null;
        }
        arenaContainer.transform.position = endPos;

        // 顯示擊敗 Boss 後才出現的場景物件 (例如 Portal (3))
        SetRevealObjectsActive(true);

        // 6. 啟動所有風扇旋轉，停留一下讓玩家看清楚機關
        foreach (SpinningFan fan in spawnedFans)
        {
            if (fan != null) fan.StartSpinning();
        }

        if (postRiseDwellTime > 0f)
        {
            yield return new WaitForSecondsRealtime(postRiseDwellTime);
        }

        // 7. 運鏡平滑飛回原本玩家的攝影機位置
        if (hasCutsceneCam)
        {
            if (cameraReturnDuration > 0f)
            {
                yield return StartCoroutine(MoveCameraSmooth(
                    cutsceneCamera.transform.position,
                    cutsceneCamera.transform.rotation,
                    savedCamPos,
                    savedCamRot,
                    cameraReturnDuration
                ));
            }
            else
            {
                cutsceneCamera.transform.SetPositionAndRotation(savedCamPos, savedCamRot);
            }
        }

        // 8. 恢復玩家控制與攝影機追蹤，並依選項決定音效停止或轉為塔樓持續 3D 音效
        FinalizeTowerRiseAudio();
        SetPlayerControl(true);
    }

    private void StartTowerRiseAudio(GameObject arenaContainer)
    {
        if (towerRiseSoundClip == null || arenaContainer == null) return;

        GameObject audioObj = new GameObject("TowerRise_Audio");
        audioObj.transform.SetParent(arenaContainer.transform, false);
        audioObj.transform.position = circleCenter + Vector3.up * 2f;

        towerAudioSource = audioObj.AddComponent<AudioSource>();
        towerAudioSource.playOnAwake = false;
        towerAudioSource.loop = true;
        towerAudioSource.clip = towerRiseSoundClip;
        towerAudioSource.volume = Mathf.Clamp01(towerRiseSoundVolume);
        towerAudioSource.pitch = 1.0f;
        towerAudioSource.spatialBlend = 0f; // 轉場運鏡期間用 2D 播放確保清晰
        towerAudioSource.dopplerLevel = 0f;
        towerAudioSource.Play();
    }

    private void FinalizeTowerRiseAudio()
    {
        if (towerAudioSource == null) return;

        if (keepPlayingOnTowerAfterTransition)
        {
            // 轉為 3D 空間音效，讓風扇塔樓持續發出ゴゴゴゴ聲
            towerAudioSource.spatialBlend = 1.0f;
            towerAudioSource.rolloffMode = AudioRolloffMode.Logarithmic;
            towerAudioSource.minDistance = Mathf.Max(0.5f, towerAudioMinDistance);
            towerAudioSource.maxDistance = Mathf.Max(towerAudioSource.minDistance + 1f, towerAudioMaxDistance);
            towerAudioSource.volume = Mathf.Clamp01(towerRiseSoundVolume);
        }
        else
        {
            StartCoroutine(FadeOutAndStopTowerAudioRoutine());
        }
    }

    private IEnumerator FadeOutAndStopTowerAudioRoutine()
    {
        if (towerAudioSource == null) yield break;

        float startVol = towerAudioSource.volume;
        float duration = Mathf.Max(0.05f, transitionFadeOutDuration);
        float elapsed = 0f;

        while (elapsed < duration && towerAudioSource != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            towerAudioSource.volume = Mathf.Lerp(startVol, 0f, t);
            yield return null;
        }

        if (towerAudioSource != null)
        {
            towerAudioSource.Stop();
            Destroy(towerAudioSource.gameObject);
            towerAudioSource = null;
        }
    }

    private void ResolveReferences()
    {
        if (cutsceneCamera == null) cutsceneCamera = Camera.main;
        if (playerMovement == null) playerMovement = FindFirstObjectByType<PlayerCubeMovement>();
        if (playerCameraScript == null)
        {
            playerCameraScript = cutsceneCamera != null
                ? cutsceneCamera.GetComponent<CameraController>()
                : FindFirstObjectByType<CameraController>();
        }
        if (playerHealth == null && playerMovement != null)
        {
            playerHealth = playerMovement.GetComponent<PlayerHealth>();
        }
    }

    private void SetPlayerControl(bool enable)
    {
        if (playerMovement != null)
        {
            if (!enable)
            {
                // 停用腳本前先把水平速度歸零，避免玩家在過場期間繼續滑行
                Rigidbody rb = playerMovement.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
                }
            }

            playerMovement.enabled = enable;
        }

        if (playerCameraScript != null)
        {
            playerCameraScript.enabled = enable;
        }

        // 過場期間開啟暫時無敵，避免玩家無法操作時被殘留彈幕打死
        if (playerHealth != null)
        {
            if (!enable)
            {
                wasInvincibleBeforeCutscene = playerHealth.IsInvincible;
                playerHealth.SetInvincible(true);
            }
            else
            {
                playerHealth.SetInvincible(wasInvincibleBeforeCutscene);
            }
        }
    }

    private IEnumerator MoveCameraSmooth(Vector3 fromPos, Quaternion fromRot, Vector3 toPos, Vector3 lookAtPos, float duration)
    {
        Vector3 dir = lookAtPos - toPos;
        Quaternion toRot = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir) : fromRot;
        yield return MoveCameraSmooth(fromPos, fromRot, toPos, toRot, duration);
    }

    private IEnumerator MoveCameraSmooth(Vector3 fromPos, Quaternion fromRot, Vector3 toPos, Quaternion toRot, float duration)
    {
        if (duration <= 0f)
        {
            cutsceneCamera.transform.SetPositionAndRotation(toPos, toRot);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            cutsceneCamera.transform.position = Vector3.Lerp(fromPos, toPos, smoothT);
            cutsceneCamera.transform.rotation = Quaternion.Slerp(fromRot, toRot, smoothT);

            yield return null;
        }

        cutsceneCamera.transform.SetPositionAndRotation(toPos, toRot);
    }

    private void ClearObjectsInsideCircle()
    {
        HashSet<GameObject> toDestroy = new HashSet<GameObject>();

        Vector3 bottom = circleCenter + Vector3.down * 5f;
        Vector3 top = circleCenter + Vector3.up * 120f;
        Collider[] hits = Physics.OverlapCapsule(bottom, top, clearRadius, ~0, QueryTriggerInteraction.Collide);

        foreach (Collider col in hits)
        {
            GameObject target = GetTopDeletableRoot(col.transform);
            if (target == null) continue;
            if (IsProtected(target)) continue;

            Vector2 flatOffset = new Vector2(
                target.transform.position.x - circleCenter.x,
                target.transform.position.z - circleCenter.z
            );
            if (flatOffset.magnitude <= clearRadius)
            {
                toDestroy.Add(target);
            }
        }

        GameObject customBlocks = GameObject.Find("Custom_Blocks");
        if (customBlocks != null)
        {
            foreach (Transform child in customBlocks.transform)
            {
                Vector2 flatOffset = new Vector2(
                    child.position.x - circleCenter.x,
                    child.position.z - circleCenter.z
                );
                if (flatOffset.magnitude <= clearRadius && !IsProtected(child.gameObject))
                {
                    toDestroy.Add(child.gameObject);
                }
            }
        }

        // 火把通常沒有 Collider，額外透過 Renderer 與 Light 找出圓內的火把並清除
        CollectTorchesInsideCircle(toDestroy);

        foreach (GameObject obj in toDestroy)
        {
            Destroy(obj);
        }

        Debug.Log($"[PostBossArenaEvent] 已清除圓內 {toDestroy.Count} 個物件。");
    }

    private void CollectTorchesInsideCircle(HashSet<GameObject> toDestroy)
    {
        foreach (Renderer rend in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            TryCollectTorch(rend.transform, toDestroy);
        }

        foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            TryCollectTorch(light.transform, toDestroy);
        }
    }

    private void TryCollectTorch(Transform t, HashSet<GameObject> toDestroy)
    {
        GameObject target = GetTopDeletableRoot(t);
        if (target == null || !IsTorchObject(target) || IsProtected(target)) return;

        Vector2 flatOffset = new Vector2(
            target.transform.position.x - circleCenter.x,
            target.transform.position.z - circleCenter.z
        );
        if (flatOffset.magnitude <= clearRadius)
        {
            toDestroy.Add(target);
        }
    }

    private GameObject GetTopDeletableRoot(Transform t)
    {
        Transform current = t;
        while (current.parent != null)
        {
            string parentName = current.parent.name;
            if (parentName == "Custom_Blocks" || parentName == "Generated_Custom_Arena" || parentName == "Walls" || parentName == "Torches")
            {
                return current.gameObject;
            }
            current = current.parent;
        }
        return current.gameObject;
    }

    private bool IsTorchObject(GameObject obj)
    {
        if (obj.name.IndexOf("Torch", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return obj.transform.parent != null && obj.transform.parent.name == "Torches";
    }

    private bool HasProtectedLight(GameObject obj)
    {
        Light[] lights = obj.GetComponentsInChildren<Light>(true);
        foreach (Light l in lights)
        {
            if (l.type == LightType.Directional) return true;
            if (l.gameObject.name.StartsWith("CeilingLight_", StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private bool IsProtected(GameObject obj)
    {
        if (obj == gameObject) return true;
        if (floorObject != null && (obj == floorObject || obj.transform.IsChildOf(floorObject.transform))) return true;
        if (obj.name == "Floor" || obj.name == "Ceiling" || obj.name == "Plane") return true;
        if (obj.CompareTag("Player") || obj.GetComponentInParent<PlayerCubeMovement>() != null) return true;
        if (obj.GetComponentInChildren<Camera>() != null || HasProtectedLight(obj)) return true;
        if (obj.name == "MapGenerator" || obj.name == "Generated_Custom_Arena" || obj.name == "Walls" || obj.name == "Torches" || obj.name == "Ceiling_Lights") return true;

        foreach (GameObject protectedObj in extraProtectedObjects)
        {
            if (protectedObj != null && (obj == protectedObj || obj.transform.IsChildOf(protectedObj.transform)))
                return true;
        }

        return false;
    }

    private GameObject BuildRisingCylinderAndFans()
    {
        GameObject root = new GameObject("RisingFanCylinderArena");
        int groundLayer = LayerMask.NameToLayer("Ground");
        if (groundLayer == -1) groundLayer = 0;

        float angleStep = 360f / cylinderSegments;
        float segmentWidth = 2f * arenaRadius * Mathf.Tan(Mathf.PI / cylinderSegments) + 0.1f;

        GameObject wallGroup = new GameObject("CylinderWall");
        wallGroup.transform.SetParent(root.transform, false);

        for (int i = 0; i < cylinderSegments; i++)
        {
            float angleDeg = i * angleStep;
            float angleRad = angleDeg * Mathf.Deg2Rad;

            Vector3 pos = circleCenter + new Vector3(
                Mathf.Sin(angleRad) * arenaRadius,
                cylinderHeight * 0.5f,
                Mathf.Cos(angleRad) * arenaRadius
            );

            GameObject seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seg.name = $"CylinderSeg_{i}";
            seg.layer = groundLayer;
            seg.transform.SetParent(wallGroup.transform, false);
            seg.transform.position = pos;
            seg.transform.rotation = Quaternion.Euler(0f, angleDeg, 0f);
            seg.transform.localScale = new Vector3(segmentWidth, cylinderHeight, wallThickness);

            if (cylinderMaterial != null)
            {
                seg.GetComponent<Renderer>().sharedMaterial = cylinderMaterial;
            }
        }

        spawnedFans.Clear();
        if (threeBladeFanPrefab != null)
        {
            foreach (FanLayerConfig layer in fanLayers)
            {
                Vector3 fanPos = circleCenter + Vector3.up * layer.targetHeight;
                SpinningFan fan = Instantiate(
                    threeBladeFanPrefab,
                    fanPos,
                    Quaternion.Euler(0f, layer.initialAngleOffset, 0f),
                    root.transform
                );
                fan.name = layer.layerName;
                fan.transform.localScale = Vector3.one * layer.scale;
                fan.Configure(layer.rotationSpeed, false);
                spawnedFans.Add(fan);
            }
        }
        else
        {
            Debug.LogWarning("[PostBossArenaEvent] 尚未指派 Three Blade Fan Prefab！");
        }

        if (centerPortalPrefab != null)
        {
            GameObject exitPortalObj = Instantiate(
                centerPortalPrefab,
                circleCenter + centerPortalOffset,
                Quaternion.identity,
                root.transform
            );
            exitPortalObj.name = "Portal_NextScene";

            GamePortal exitPortal = exitPortalObj.GetComponentInChildren<GamePortal>();
            if (exitPortal != null && !string.IsNullOrEmpty(targetSceneName))
            {
                exitPortal.ConfigureLoadScene(targetSceneName);
            }
        }

        return root;
    }
}