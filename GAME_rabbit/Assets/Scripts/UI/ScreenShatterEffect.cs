using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using MiniProject.Player;
using MiniProject.Portals;

namespace MiniProject.UI
{
    /// <summary>
    /// 隱藏結局「墜落 → 場景內鏡頭 → 出現裂縫 → 3D 玻璃碎裂」電影級演出控制器（URP 完整相容版）：
    /// 1. 墜落階段（類似 Level 2-2）：玩家躍出高牆裂縫後真實加速下墜，播放 flame.wav 飛越音效、
    ///    白霧沉入深空暗藍並高速掠過星光流光粒子，最後快速淡黑轉場。
    /// 2. 場景內鏡頭：暫時關閉玩家相機並啟用場景內部電影鏡頭（清晰深藍地城光感、極低霧氣），
    ///    清楚呈現破碎傳送門、火把與浮空平台全景，並緩慢推進鏡頭。
    /// 3. 真實 RenderTexture 擷取 ＋ 3D 發光裂縫蔓延：直接將內部鏡頭畫面渲染至 RenderTexture，
    ///    在鏡頭正前方建立 48 片精準填滿視錐的真實 3D 玻璃三角片（URP/Unlit 貼上場景實景圖），
    ///    分三波沿碎片接縫發出銳利冰白／青光裂痕與玻璃龜裂聲。
    /// 4. 真實 3D 爆裂墜落：48 片載有真實地城與傳送門畫面的 3D 玻璃碎片爆開、在三維空間翻滾反光並墜入純黑虛無，
    ///    隨即進入「破壞了時間循環」隱藏結局對話。
    /// </summary>
    public class ScreenShatterEffect : MonoBehaviour
    {
        private class Shard3D
        {
            public Transform transform;
            public Mesh mesh;
            public Vector3 initialLocalPos;
            public float distNorm;
            public Vector3 crackOffsetDir;
            public float sagDistance;
            public Vector3 sagTiltEuler;
            public Vector3 currentSagPos;
            public Vector3 currentSagRot;
            public Vector3 burstVelocity;
            public Vector3 angularVelocity;
            public float delay;
            public float gravityScale;
        }

        private class FallStreakParticle
        {
            public RectTransform rect;
            public Image image;
            public Vector2 dir;
            public float radius;
            public float speed;
            public float width;
            public float length;
            public Color baseColor;
        }

        private static ScreenShatterEffect activeInstance;

        private Canvas effectCanvas;
        private Image finalBlackBackdrop;
        private Image transitionFadeOverlay;
        private Image crackFlashOverlay;
        private CanvasGroup fallOverlayGroup;

        private Camera savedPlayerCam;
        private bool savedPlayerCamEnabled;
        private Camera interiorCutsceneCam;
        private GameObject shatterRigRoot;
        private RenderTexture capturedSceneRT;
        private Material shardUnlitMat;
        private Material blackBackingMat;

        private AudioSource sfxSource;
        private AudioReverbFilter sfxReverbFilter;
        private AudioClip generatedCrackClip;
        private AudioClip generatedShatterClip;
        private AudioClip generatedFallWhooshClip;

        private readonly List<Shard3D> shards3D = new List<Shard3D>();
        private readonly List<FallStreakParticle> fallStreaks = new List<FallStreakParticle>();
        private bool isRunning = false;

        public static bool IsPlaying => activeInstance != null && activeInstance.isRunning;

        public static void PlayFallAndShatter(
            PlayerController player,
            Vector3 interiorCamPos,
            Vector3 interiorLookTarget,
            AudioClip fallWhooshClip,
            AudioClip brokenWorldClip,
            Action onComplete,
            float initialVerticalVelocity = 0f)
        {
            if (activeInstance == null)
            {
                GameObject go = new GameObject("Screen_Shatter_Effect");
                activeInstance = go.AddComponent<ScreenShatterEffect>();
            }
            activeInstance.StartFullSequence(player, interiorCamPos, interiorLookTarget, fallWhooshClip, brokenWorldClip, onComplete, initialVerticalVelocity);
        }

        public static void ClearActiveOverlay()
        {
            LevelFogController.ClearCutsceneFogOverride();
            if (activeInstance != null)
            {
                Destroy(activeInstance.gameObject);
                activeInstance = null;
            }
        }

        private void OnDestroy()
        {
            if (activeInstance == this) activeInstance = null;
            LevelFogController.ClearCutsceneFogOverride();
            RestorePlayerCamera();
            Cleanup3DResources();
            if (generatedCrackClip != null) Destroy(generatedCrackClip);
            if (generatedShatterClip != null) Destroy(generatedShatterClip);
            if (generatedFallWhooshClip != null) Destroy(generatedFallWhooshClip);
            if (effectCanvas != null) Destroy(effectCanvas.gameObject);
        }

        private void RestorePlayerCamera()
        {
            if (savedPlayerCam != null)
            {
                savedPlayerCam.enabled = savedPlayerCamEnabled;
                savedPlayerCam = null;
            }
            if (interiorCutsceneCam != null)
            {
                interiorCutsceneCam.targetTexture = null;
                Destroy(interiorCutsceneCam.gameObject);
                interiorCutsceneCam = null;
            }
        }

        private void Cleanup3DResources()
        {
            for (int i = 0; i < shards3D.Count; i++)
            {
                if (shards3D[i].mesh != null) Destroy(shards3D[i].mesh);
            }
            shards3D.Clear();

            if (shatterRigRoot != null) { Destroy(shatterRigRoot); shatterRigRoot = null; }
            if (shardUnlitMat != null) { Destroy(shardUnlitMat); shardUnlitMat = null; }
            if (blackBackingMat != null) { Destroy(blackBackingMat); blackBackingMat = null; }
            if (capturedSceneRT != null)
            {
                capturedSceneRT.Release();
                Destroy(capturedSceneRT);
                capturedSceneRT = null;
            }
        }

        private void StartFullSequence(
            PlayerController player,
            Vector3 interiorCamPos,
            Vector3 interiorLookTarget,
            AudioClip fallWhooshClip,
            AudioClip brokenWorldClip,
            Action onComplete,
            float initialVerticalVelocity)
        {
            if (isRunning) return;
            isRunning = true;
            StartCoroutine(FullFallAndShatterCoroutine(player, interiorCamPos, interiorLookTarget, fallWhooshClip, brokenWorldClip, onComplete, initialVerticalVelocity));
        }

        private IEnumerator FullFallAndShatterCoroutine(
            PlayerController player,
            Vector3 interiorCamPos,
            Vector3 interiorLookTarget,
            AudioClip fallWhooshClip,
            AudioClip brokenWorldClip,
            Action onComplete,
            float initialVerticalVelocity)
        {
            BuildBaseOverlayCanvas();
            EnsureProceduralAudio();

            Camera playerCam = player != null && player.CameraTransform != null
                ? player.CameraTransform.GetComponent<Camera>()
                : Camera.main;
            savedPlayerCam = playerCam;
            savedPlayerCamEnabled = playerCam != null && playerCam.enabled;

            float origFov = playerCam != null ? playerCam.fieldOfView : 60f;
            Transform playerCamT = playerCam != null ? playerCam.transform : null;
            Vector3 origCamLocalPos = playerCamT != null ? playerCamT.localPosition : Vector3.zero;

            // =========================================================================
            // 階段 1：真實延續起跳慣性的跳下墜落演出（保留自由轉頭觀察遠去的高牆＋外圈柔和速度流光）
            // =========================================================================
            Color startFogCol = RenderSettings.fogColor;
            float startFogDens = RenderSettings.fogDensity;
            Color startAmbient = RenderSettings.ambientLight;
            Color cosmicFogCol = new Color(0.008f, 0.012f, 0.028f, 1f);
            Color cosmicAmbient = new Color(0.04f, 0.05f, 0.09f, 1f);

            AudioClip whoosh = fallWhooshClip != null ? fallWhooshClip : generatedFallWhooshClip;
            bool whooshPlayed = false;

            BuildFallStreakParticles();

            float fallDuration = 4.40f;
            float elapsed = 0f;
            float currentYaw = player != null ? player.CurrentYaw : 90f;
            float currentPitch = player != null ? player.CurrentPitch : 0f;

            // 延續玩家原本跳出牆縫時的真實水平拋物線與垂直速度，不要突兀中斷起跳手感
            Vector3 horizVel = player != null
                ? new Vector3(Mathf.Max(3.6f, player.transform.forward.x * 5.2f), 0f, player.transform.forward.z * 3.5f)
                : new Vector3(4.2f, 0f, 0f);
            float vy = Mathf.Clamp(initialVerticalVelocity, -3f, 8.5f);
            if (vy > -1f) vy = Mathf.Max(vy, 1.4f); // 確保躍出邊緣時有一小段失重拋物線弧度

            while (elapsed < fallDuration)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                float t = Mathf.Clamp01(elapsed / fallDuration);

                // 真實重力加速下墜（先拋出弧線、失重下傾，接著越來越快地墜入深淵）
                vy = Mathf.Max(-46f, vy - 22.0f * dt);
                horizVel *= Mathf.Exp(-0.85f * dt);

                if (player != null)
                {
                    Vector3 move = (horizVel + Vector3.up * vy) * dt;
                    CharacterController cc = player.CharacterController;
                    if (cc != null && cc.enabled) cc.Move(move);
                    else player.transform.position += move;

                    // 允許玩家在墜落過程中自然轉動滑鼠（可低頭看無底深淵，或抬頭望見牆壁迅速遠去）
                    ApplyFreeFallLook(ref currentYaw, ref currentPitch, Mathf.Lerp(0.9f, 0.35f, t));
                    player.SetLookAngles(currentYaw, currentPitch);
                }

                // 在角色翻過跳躍頂點、真正開始加速下墜的瞬間才觸發 flame.wav 飛越風聲
                if (!whooshPlayed && (vy < -5.5f || elapsed >= 0.42f))
                {
                    whooshPlayed = true;
                    if (sfxSource != null && whoosh != null)
                    {
                        sfxSource.PlayOneShot(whoosh, 0.85f);
                    }
                }

                // 前段維持原場景白霧讓玩家真實看見自己躍出石牆，隨後隨墜落深度漸沉入深暗虛空
                float fallSpeedNorm = Mathf.Clamp01((-vy - 4f) / 34f);
                float darkT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.14f, 0.62f, t));
                LevelFogController.SetCutsceneFogOverride(
                    true,
                    Color.Lerp(startFogCol, cosmicFogCol, darkT),
                    Mathf.Lerp(startFogDens, 0.018f, darkT),
                    Color.Lerp(startAmbient, cosmicAmbient, darkT));

                // 隨真實墜落速度平滑拉開視野與細微風壓震動
                float warpT = Mathf.SmoothStep(0f, 1f, fallSpeedNorm);
                if (playerCam != null) playerCam.fieldOfView = Mathf.Lerp(origFov, origFov + 10.5f, warpT);
                if (playerCamT != null && warpT > 0.12f)
                {
                    float micro = 0.016f * warpT;
                    playerCamT.localPosition = origCamLocalPos + new Vector3(
                        UnityEngine.Random.Range(-1f, 1f) * micro,
                        UnityEngine.Random.Range(-1f, 1f) * micro,
                        0f);
                }

                // 外圈速度流光僅在真正進入高速墜落後才柔和浮現（節奏更平緩）
                if (fallOverlayGroup != null)
                {
                    float streakIn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.20f, 0.45f, t)) * warpT;
                    float streakOut = 1f - Mathf.InverseLerp(0.84f, 0.96f, t);
                    fallOverlayGroup.alpha = streakIn * streakOut;
                }
                UpdateFallStreakParticles(dt, Mathf.Lerp(0.55f, 1.65f, warpT), warpT);

                if (transitionFadeOverlay != null && t > 0.82f)
                {
                    float fadeOut = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.82f, 0.96f, t));
                    transitionFadeOverlay.color = new Color(0.006f, 0.008f, 0.015f, fadeOut);
                }

                yield return null;
            }

            // 在全黑中短暫靜默喘息 0.25 秒，讓轉場進入場景內鏡頭更自然有電影節奏
            if (transitionFadeOverlay != null)
                transitionFadeOverlay.color = new Color(0.006f, 0.008f, 0.015f, 1f);
            yield return new WaitForSecondsRealtime(0.25f);

            if (playerCam != null)
            {
                playerCam.fieldOfView = origFov;
                playerCam.enabled = false; // 暫時關閉玩家相機，完全由場景內電影鏡頭接管（避免 URP 雙 Base Camera 衝突）
            }
            if (playerCamT != null) playerCamT.localPosition = origCamLocalPos;
            if (fallOverlayGroup != null) fallOverlayGroup.gameObject.SetActive(false);

            // =========================================================================
            // 階段 2：從遠方流暢 Zoom In 推進至場景內定點（結合 18m 實體推軌 ＋ 68°→50° 鏡頭拉近）
            // =========================================================================
            Color interiorFogCol = new Color(0.030f, 0.042f, 0.078f, 1f);
            Color interiorAmbCol = new Color(0.24f, 0.28f, 0.36f, 1f);
            LevelFogController.SetCutsceneFogOverride(true, interiorFogCol, 0.008f, interiorAmbCol);

            Vector3 backDir = (interiorCamPos - interiorLookTarget).normalized;
            Vector3 farStartPos = interiorCamPos + backDir * 18.0f;
            const float startFov = 68f;
            const float finalFov = 50f;

            GameObject camObj = new GameObject("Shatter_Interior_Camera");
            interiorCutsceneCam = camObj.AddComponent<Camera>();
            interiorCutsceneCam.clearFlags = CameraClearFlags.SolidColor;
            interiorCutsceneCam.backgroundColor = interiorFogCol;
            interiorCutsceneCam.fieldOfView = startFov;
            interiorCutsceneCam.nearClipPlane = 0.1f;
            interiorCutsceneCam.farClipPlane = 240f;
            interiorCutsceneCam.cullingMask = ~(1 << LayerMask.NameToLayer("UI"));
            interiorCutsceneCam.depth = 50f;
            interiorCutsceneCam.transform.position = farStartPos;
            interiorCutsceneCam.transform.LookAt(interiorLookTarget, Vector3.up);

            float zoomInDuration = 2.15f;
            elapsed = 0f;

            while (elapsed < zoomInDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / zoomInDuration);
                // Smooth Ease-Out Cubic：由遠方流暢加速拉近，最後平穩煞停定格於目標定點
                float easeOut = 1f - Mathf.Pow(1f - t, 3f);

                interiorCutsceneCam.transform.position = Vector3.Lerp(farStartPos, interiorCamPos, easeOut);
                interiorCutsceneCam.fieldOfView = Mathf.Lerp(startFov, finalFov, easeOut);
                interiorCutsceneCam.transform.LookAt(interiorLookTarget, Vector3.up);

                if (transitionFadeOverlay != null)
                {
                    float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.26f, t));
                    transitionFadeOverlay.color = new Color(0.006f, 0.008f, 0.015f, a);
                }
                yield return null;
            }

            interiorCutsceneCam.transform.position = interiorCamPos;
            interiorCutsceneCam.fieldOfView = finalFov;
            interiorCutsceneCam.transform.LookAt(interiorLookTarget, Vector3.up);
            if (transitionFadeOverlay != null) transitionFadeOverlay.color = new Color(0f, 0f, 0f, 0f);

            // 定點短暫靜止 0.22 秒蓄勢，隨即開始龜裂碎裂
            yield return new WaitForSecondsRealtime(0.22f);

            // =========================================================================
            // 階段 3：以 RenderTexture 精準擷取場景內實景 → 將鏡頭移至純淨高空 (0, 5000, 0)
            //         杜絕任何場景平台擋在玻璃碎片前方！並與 broken_world.wav 波形毫秒級同步：
            //         0.0s~4.0s 慢慢由中心向外龜裂並自然微垂露黑縫 → 4.0s~5.0s 凝結懸停 → 5.0s 巨響徹底崩落！
            // =========================================================================
            CaptureInteriorCameraToRenderTexture();

            // 把相機移離場景所有物件到空曠高空，確保 100% 只有 48 片玻璃與後方純黑底板，不會有任何平台擋在左下角！
            interiorCutsceneCam.transform.position = new Vector3(0f, 5000f, 0f);
            interiorCutsceneCam.transform.rotation = Quaternion.identity;

            Build3DGlassShatterRigInFrontOfCamera();

            bool useBrokenWorldClip = brokenWorldClip != null;
            if (useBrokenWorldClip && sfxSource != null)
            {
                sfxSource.Stop();
                sfxSource.clip = brokenWorldClip;
                sfxSource.loop = false;
                sfxSource.pitch = 1.0f;
                sfxSource.volume = 0.92f;
                sfxSource.time = 0f;
                sfxSource.Play();
            }

            // 對應 broken_world.wav 實際波形波峰時間點：0.0s(初裂) → 1.25s → 1.75s → 2.50s → 3.25s → 3.75s → 5.00s(徹底碎裂巨響!)
            float[] waveTimes = { 0.05f, 1.25f, 1.75f, 2.50f, 3.25f, 3.75f };
            float[] waveNormRadii = { 0.22f, 0.42f, 0.62f, 0.82f, 1.05f, 1.42f };
            int nextWave = 0;

            const float bigShatterTimestamp = 5.00f;
            elapsed = 0f;
            float currentRevealNorm = 0f;
            float targetRevealNorm = 0f;
            float joltTimer = 0f;
            float joltStrength = 0.015f;
            Vector3 rigBaseLocalPos = shatterRigRoot.transform.localPosition;

            while (elapsed < bigShatterTimestamp)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed = (useBrokenWorldClip && sfxSource != null && sfxSource.isPlaying)
                    ? sfxSource.time
                    : (elapsed + dt);

                if (nextWave < waveTimes.Length && elapsed >= waveTimes[nextWave])
                {
                    targetRevealNorm = waveNormRadii[nextWave];
                    joltTimer = 0.16f;
                    joltStrength = Mathf.Lerp(0.012f, 0.032f, nextWave / (float)(waveTimes.Length - 1));

                    if (!useBrokenWorldClip && sfxSource != null && generatedCrackClip != null)
                    {
                        sfxSource.pitch = Mathf.Lerp(1.12f, 0.84f, nextWave / (float)(waveTimes.Length - 1));
                        sfxSource.PlayOneShot(generatedCrackClip, 0.72f + nextWave * 0.04f);
                    }
                    nextWave++;
                }

                // 緩慢平滑地由中心向外蔓延裂開至整個畫面（約 4.0 秒裂滿全畫面，4.0~5.0 秒屏息微垂）
                currentRevealNorm = Mathf.MoveTowards(currentRevealNorm, targetRevealNorm, dt * 0.85f);

                if (joltTimer > 0f)
                {
                    joltTimer = Mathf.Max(0f, joltTimer - dt);
                    float jNorm = joltTimer / 0.16f;
                    float shake = joltStrength * jNorm;
                    shatterRigRoot.transform.localPosition = rigBaseLocalPos + new Vector3(
                        UnityEngine.Random.Range(-1f, 1f) * shake,
                        UnityEngine.Random.Range(-1f, 1f) * shake,
                        0f);
                }
                else
                {
                    shatterRigRoot.transform.localPosition = rigBaseLocalPos;
                }

                // 4.0~5.0s 懸停前夕加入極細微的下墜張力（全畫面裂滿、靜止蓄力等待 5.00s 瞬間崩塌）
                float suspenseExtra = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4.0f, 5.0f, elapsed)) * 0.18f;
                float sagSpeed = 1f - Mathf.Exp(-5.2f * dt);

                for (int i = 0; i < shards3D.Count; i++)
                {
                    Shard3D s = shards3D[i];
                    if (s.distNorm <= currentRevealNorm)
                    {
                        float waveDepth = Mathf.Clamp01((currentRevealNorm - s.distNorm) * 1.15f + 0.25f) + suspenseExtra;
                        Vector3 targetPos = s.initialLocalPos
                                          + s.crackOffsetDir * (0.020f * waveDepth)
                                          + Vector3.down * (s.sagDistance * waveDepth);
                        Vector3 targetRot = s.sagTiltEuler * waveDepth;

                        s.currentSagPos = Vector3.Lerp(s.currentSagPos, targetPos, sagSpeed);
                        s.currentSagRot = Vector3.Lerp(s.currentSagRot, targetRot, sagSpeed);
                        s.transform.localPosition = s.currentSagPos;
                        s.transform.localRotation = Quaternion.Euler(s.currentSagRot);
                    }
                }

                yield return null;
            }

            shatterRigRoot.transform.localPosition = rigBaseLocalPos;

            // =========================================================================
            // 階段 4：5.00 秒巨響瞬間徹底碎裂 → 48 片玻璃全面脫落翻滾墜入純黑虛無！
            // =========================================================================
            if (!useBrokenWorldClip && sfxSource != null && generatedShatterClip != null)
            {
                sfxSource.pitch = 1.0f;
                sfxSource.PlayOneShot(generatedShatterClip, 0.95f);
            }

            float shatterDuration = 2.35f;
            float shatterElapsed = 0f;
            const float gravity3D = -11.5f;
            float audioFadeStart = 1.65f; // 在 5.0 + 1.65 = 6.65s 柔和淡出並停止 broken_world.wav（避開 13s 處的多餘聲響）

            while (shatterElapsed < shatterDuration)
            {
                float dt = Time.unscaledDeltaTime;
                shatterElapsed += dt;
                float t = Mathf.Clamp01(shatterElapsed / shatterDuration);

                if (useBrokenWorldClip && sfxSource != null && sfxSource.isPlaying && shatterElapsed >= audioFadeStart)
                {
                    float fadeT = Mathf.Clamp01((shatterElapsed - audioFadeStart) / (shatterDuration - audioFadeStart));
                    sfxSource.volume = Mathf.Lerp(0.92f, 0f, fadeT);
                }

                if (crackFlashOverlay != null)
                {
                    float subtleFlash = t < 0.08f ? Mathf.Lerp(0.10f, 0f, t / 0.08f) : 0f;
                    crackFlashOverlay.color = new Color(0.92f, 0.94f, 0.97f, subtleFlash);
                }

                for (int i = 0; i < shards3D.Count; i++)
                {
                    Shard3D s = shards3D[i];
                    float lt = Mathf.Max(0f, shatterElapsed - s.delay);
                    if (lt <= 0f) continue;

                    Vector3 pos = s.currentSagPos
                                + s.burstVelocity * lt
                                + new Vector3(0f, 0.5f * gravity3D * s.gravityScale * lt * lt, 0f);
                    s.transform.localPosition = pos;
                    s.transform.localRotation = Quaternion.Euler(s.currentSagRot + s.angularVelocity * lt);
                }

                // 尾段柔和淡入純黑底幕準備顯示「破壞時間循環」對話
                if (finalBlackBackdrop != null && t > 0.72f)
                {
                    float blk = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 1.0f, t));
                    finalBlackBackdrop.color = new Color(0.008f, 0.010f, 0.018f, blk);
                }

                yield return null;
            }

            if (useBrokenWorldClip && sfxSource != null && sfxSource.isPlaying)
            {
                sfxSource.Stop();
                sfxSource.volume = 1f;
            }

            if (finalBlackBackdrop != null) finalBlackBackdrop.color = new Color(0.008f, 0.010f, 0.018f, 1f);
            if (crackFlashOverlay != null) crackFlashOverlay.gameObject.SetActive(false);
            if (transitionFadeOverlay != null) transitionFadeOverlay.gameObject.SetActive(false);

            Cleanup3DResources();
            RestorePlayerCamera();

            yield return new WaitForSecondsRealtime(0.28f);

            if (effectCanvas != null)
            {
                effectCanvas.sortingOrder = 55; // 退至 GameFlowManager 主畫布 (100) 之下作純黑襯底
            }

            isRunning = false;
            onComplete?.Invoke();
        }

        private void CaptureInteriorCameraToRenderTexture()
        {
            if (capturedSceneRT != null)
            {
                capturedSceneRT.Release();
                Destroy(capturedSceneRT);
            }

            int rtW = Mathf.Clamp(Screen.width, 640, 1920);
            int rtH = Mathf.Clamp(Screen.height, 360, 1080);
            capturedSceneRT = new RenderTexture(rtW, rtH, 24, RenderTextureFormat.ARGB32);
            capturedSceneRT.name = "RT_Shatter_InteriorScene";
            capturedSceneRT.antiAliasing = 2;
            capturedSceneRT.wrapMode = TextureWrapMode.Clamp;
            capturedSceneRT.filterMode = FilterMode.Bilinear;
            capturedSceneRT.Create();

            interiorCutsceneCam.targetTexture = capturedSceneRT;
            interiorCutsceneCam.Render();
            interiorCutsceneCam.targetTexture = null;
        }

        private void Build3DGlassShatterRigInFrontOfCamera()
        {
            CleanupShardsOnly();

            shatterRigRoot = new GameObject("Shatter_3D_GlassRig");
            shatterRigRoot.transform.SetParent(interiorCutsceneCam.transform, false);
            shatterRigRoot.transform.localPosition = Vector3.zero;
            shatterRigRoot.transform.localRotation = Quaternion.identity;

            // 計算距離鏡頭 planeDist 公尺處精準填滿 100% 螢幕的視錐寬高
            const float planeDist = 2.4f;
            float halfH = planeDist * Mathf.Tan(interiorCutsceneCam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float aspect = interiorCutsceneCam.aspect > 0.1f ? interiorCutsceneCam.aspect : (16f / 9f);
            float halfW = halfH * aspect;
            float fullW = halfW * 2f;
            float fullH = halfH * 2f;

            // 建立材質（URP Unlit 並關閉霧氣干擾，確保碎片 100% 鮮明呈現剛剛擷取的場景畫面！）
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit")
                              ?? Shader.Find("Unlit/Texture")
                              ?? Shader.Find("Sprites/Default");

            shardUnlitMat = new Material(unlitShader);
            shardUnlitMat.name = "Mat_ShatterShard_SceneTex";
            if (shardUnlitMat.HasProperty("_BaseMap")) shardUnlitMat.SetTexture("_BaseMap", capturedSceneRT);
            if (shardUnlitMat.HasProperty("_MainTex")) shardUnlitMat.SetTexture("_MainTex", capturedSceneRT);
            if (shardUnlitMat.HasProperty("_BaseColor")) shardUnlitMat.SetColor("_BaseColor", Color.white);
            if (shardUnlitMat.HasProperty("_Color")) shardUnlitMat.SetColor("_Color", Color.white);
            if (shardUnlitMat.HasProperty("_Cull")) shardUnlitMat.SetFloat("_Cull", 0f); // 雙面可見，3D 翻轉不消失！
            shardUnlitMat.EnableKeyword("_FOG_OFF");

            blackBackingMat = new Material(unlitShader);
            blackBackingMat.name = "Mat_Shatter_PureBlackVoid";
            if (blackBackingMat.HasProperty("_BaseColor")) blackBackingMat.SetColor("_BaseColor", new Color(0.004f, 0.005f, 0.009f, 1f));
            if (blackBackingMat.HasProperty("_Color")) blackBackingMat.SetColor("_Color", new Color(0.004f, 0.005f, 0.009f, 1f));

            // 暫時關閉 RenderSettings.fog 以免白霧蓋掉 3D 玻璃碎片與純黑虛空底板！
            LevelFogController.SetCutsceneFogOverride(true, new Color(0.004f, 0.005f, 0.009f, 1f), 0.0001f, Color.black);
            RenderSettings.fog = false;

            // 1. 玻璃後方純黑虛空遮罩板（碎片微幅裂開下垂時直接露出純黑背景！）
            GameObject voidQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            voidQuad.name = "Shatter_BlackVoid_Backing";
            voidQuad.transform.SetParent(shatterRigRoot.transform, false);
            voidQuad.transform.localPosition = new Vector3(0f, 0f, planeDist + 4.5f);
            voidQuad.transform.localScale = new Vector3(fullW * 4.5f, fullH * 4.5f, 1f);
            Collider vc = voidQuad.GetComponent<Collider>();
            if (vc != null) Destroy(vc);
            MeshRenderer vmr = voidQuad.GetComponent<MeshRenderer>();
            vmr.sharedMaterial = blackBackingMat;
            vmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            vmr.receiveShadows = false;

            // 2. 切分 6x4 擾動網格 → 48 片真實 3D 玻璃三角碎片（UV 100% 對應 RenderTexture！）
            const int cols = 6;
            const int rows = 4;
            Vector2[,] gridUv = new Vector2[cols + 1, rows + 1];
            Vector3[,] gridPt = new Vector3[cols + 1, rows + 1];

            for (int y = 0; y <= rows; y++)
            {
                for (int x = 0; x <= cols; x++)
                {
                    float u = x / (float)cols;
                    float v = y / (float)rows;
                    if (x > 0 && x < cols) u += UnityEngine.Random.Range(-0.055f, 0.055f);
                    if (y > 0 && y < rows) v += UnityEngine.Random.Range(-0.070f, 0.070f);
                    u = Mathf.Clamp01(u);
                    v = Mathf.Clamp01(v);
                    gridUv[x, y] = new Vector2(u, v);
                    gridPt[x, y] = new Vector3((u - 0.5f) * fullW, (v - 0.5f) * fullH, planeDist);
                }
            }

            float maxDiag = Mathf.Sqrt(halfW * halfW + halfH * halfH);
            int idx = 0;
            for (int y = 0; y < rows; y++)
            {
                for (int x = 0; x < cols; x++)
                {
                    if (((x + y) & 1) == 0)
                    {
                        Create3DShard(idx++, gridPt[x, y], gridPt[x + 1, y], gridPt[x + 1, y + 1], gridUv[x, y], gridUv[x + 1, y], gridUv[x + 1, y + 1], maxDiag);
                        Create3DShard(idx++, gridPt[x, y], gridPt[x + 1, y + 1], gridPt[x, y + 1], gridUv[x, y], gridUv[x + 1, y + 1], gridUv[x, y + 1], maxDiag);
                    }
                    else
                    {
                        Create3DShard(idx++, gridPt[x, y], gridPt[x + 1, y], gridPt[x, y + 1], gridUv[x, y], gridUv[x + 1, y], gridUv[x, y + 1], maxDiag);
                        Create3DShard(idx++, gridPt[x + 1, y], gridPt[x + 1, y + 1], gridPt[x, y + 1], gridUv[x + 1, y], gridUv[x + 1, y + 1], gridUv[x, y + 1], maxDiag);
                    }
                }
            }
        }

        private void CleanupShardsOnly()
        {
            for (int i = 0; i < shards3D.Count; i++)
                if (shards3D[i].mesh != null) Destroy(shards3D[i].mesh);
            shards3D.Clear();
            if (shatterRigRoot != null) { Destroy(shatterRigRoot); shatterRigRoot = null; }
        }

        private void Create3DShard(int idx, Vector3 p0, Vector3 p1, Vector3 p2, Vector2 uv0, Vector2 uv1, Vector2 uv2, float maxDiag)
        {
            Vector3 centroid = (p0 + p1 + p2) / 3f;

            Mesh mesh = new Mesh { name = $"GlassShard3D_{idx:D2}" };
            mesh.vertices = new[] { p0 - centroid, p1 - centroid, p2 - centroid };
            mesh.uv = new[] { uv0, uv1, uv2 };
            // 正面朝向鏡頭 (-Z) 的順時針三角形索引（搭配雙面渲染）
            mesh.triangles = new[] { 0, 2, 1 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            GameObject go = new GameObject($"Shard3D_{idx:D2}");
            go.transform.SetParent(shatterRigRoot.transform, false);
            go.transform.localPosition = centroid;
            go.transform.localRotation = Quaternion.identity;

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = shardUnlitMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            Vector2 xy = new Vector2(centroid.x, centroid.y);
            float distNorm = Mathf.Clamp01(xy.magnitude / Mathf.Max(0.1f, maxDiag));
            Vector2 outDir2D = xy.sqrMagnitude > 0.0001f ? xy.normalized : UnityEngine.Random.insideUnitCircle.normalized;
            Vector3 outDir = new Vector3(outDir2D.x, outDir2D.y, UnityEngine.Random.Range(-0.12f, 0.28f)).normalized;

            shards3D.Add(new Shard3D
            {
                transform = go.transform,
                mesh = mesh,
                initialLocalPos = centroid,
                distNorm = distNorm,
                crackOffsetDir = new Vector3(outDir2D.x, outDir2D.y * 0.4f, UnityEngine.Random.Range(-0.04f, 0.06f)),
                sagDistance = UnityEngine.Random.Range(0.032f, 0.082f),
                sagTiltEuler = new Vector3(
                    UnityEngine.Random.Range(3f, 9f),
                    UnityEngine.Random.Range(-5f, 5f),
                    UnityEngine.Random.Range(-6f, 6f)),
                currentSagPos = centroid,
                currentSagRot = Vector3.zero,
                burstVelocity = new Vector3(
                    outDir.x * UnityEngine.Random.Range(0.7f, 2.0f) + UnityEngine.Random.Range(-0.4f, 0.4f),
                    outDir.y * UnityEngine.Random.Range(0.2f, 1.1f) + UnityEngine.Random.Range(0.2f, 1.0f),
                    UnityEngine.Random.Range(0.35f, 1.6f)),
                angularVelocity = new Vector3(
                    UnityEngine.Random.Range(-210f, 210f),
                    UnityEngine.Random.Range(-230f, 230f),
                    UnityEngine.Random.Range(-200f, 200f)),
                delay = distNorm * 0.14f + UnityEngine.Random.Range(0f, 0.04f),
                gravityScale = UnityEngine.Random.Range(0.88f, 1.32f)
            });
        }

        private void BuildBaseOverlayCanvas()
        {
            if (effectCanvas != null) Destroy(effectCanvas.gameObject);
            fallStreaks.Clear();

            GameObject canvasObj = new GameObject("Canvas_ScreenShatter");
            effectCanvas = canvasObj.AddComponent<Canvas>();
            effectCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            effectCanvas.sortingOrder = 550;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // 1. 墜落星光流光層
            GameObject fallObj = new GameObject("Fall_CosmicStreaks", typeof(RectTransform));
            fallObj.transform.SetParent(canvasObj.transform, false);
            fallOverlayGroup = fallObj.AddComponent<CanvasGroup>();
            fallOverlayGroup.alpha = 0f;
            fallOverlayGroup.interactable = false;
            fallOverlayGroup.blocksRaycasts = false;
            StretchFull(fallObj.GetComponent<RectTransform>());

            // 2. 過場黑幕淡入淡出層
            GameObject fadeObj = new GameObject("Transition_FadeOverlay", typeof(RectTransform));
            fadeObj.transform.SetParent(canvasObj.transform, false);
            transitionFadeOverlay = fadeObj.AddComponent<Image>();
            transitionFadeOverlay.color = new Color(0.006f, 0.008f, 0.015f, 0f);
            transitionFadeOverlay.raycastTarget = false;
            StretchFull(transitionFadeOverlay.rectTransform);

            // 3. 龜裂瞬閃微光層
            GameObject flashObj = new GameObject("Crack_FlashOverlay", typeof(RectTransform));
            flashObj.transform.SetParent(canvasObj.transform, false);
            crackFlashOverlay = flashObj.AddComponent<Image>();
            crackFlashOverlay.color = new Color(0.84f, 0.94f, 1.0f, 0f);
            crackFlashOverlay.raycastTarget = false;
            StretchFull(crackFlashOverlay.rectTransform);

            // 4. 碎裂結束後的純黑襯底層（供結局對話使用）
            GameObject bgObj = new GameObject("Final_BlackBackdrop", typeof(RectTransform));
            bgObj.transform.SetParent(canvasObj.transform, false);
            finalBlackBackdrop = bgObj.AddComponent<Image>();
            finalBlackBackdrop.color = new Color(0.008f, 0.010f, 0.018f, 0f);
            finalBlackBackdrop.raycastTarget = false;
            StretchFull(finalBlackBackdrop.rectTransform);
        }

        private void BuildFallStreakParticles()
        {
            if (fallOverlayGroup == null) return;
            fallStreaks.Clear();

            const int count = 64;
            for (int i = 0; i < count; i++)
            {
                GameObject go = new GameObject($"Streak_{i:D2}", typeof(RectTransform));
                go.transform.SetParent(fallOverlayGroup.transform, false);
                Image img = go.AddComponent<Image>();
                img.raycastTarget = false;

                float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                // 只分布於畫面外圈（避開正中央視野，讓中心保持開闊乾淨）
                float radius = UnityEngine.Random.Range(420f, 1280f);

                // 簡潔低飽和灰白／淡銀色，細緻克制、不刺眼
                float lum = UnityEngine.Random.Range(0.76f, 0.90f);
                Color baseCol = new Color(lum, lum, lum + 0.02f, UnityEngine.Random.Range(0.20f, 0.44f));

                float w = UnityEngine.Random.Range(1.2f, 2.3f);
                float len = UnityEngine.Random.Range(14f, 52f);

                RectTransform rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(w, len);
                rt.anchoredPosition = dir * radius;
                rt.localRotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg - 90f);
                img.color = baseCol;

                fallStreaks.Add(new FallStreakParticle
                {
                    rect = rt,
                    image = img,
                    dir = dir,
                    radius = radius,
                    speed = UnityEngine.Random.Range(185f, 480f),
                    width = w,
                    length = len,
                    baseColor = baseCol
                });
            }
        }

        private void UpdateFallStreakParticles(float dt, float speedMult, float stretchFactor)
        {
            for (int i = 0; i < fallStreaks.Count; i++)
            {
                FallStreakParticle p = fallStreaks[i];
                p.radius += p.speed * speedMult * dt;
                if (p.radius > 1360f)
                {
                    // 從畫面外圈開始往邊緣擴散，絕不從正中央冒出
                    p.radius = UnityEngine.Random.Range(420f, 620f);
                }
                p.rect.anchoredPosition = p.dir * p.radius;
                p.rect.sizeDelta = new Vector2(p.width, p.length * Mathf.Lerp(0.45f, 2.3f, stretchFactor));
                float edgeAlpha = Mathf.InverseLerp(420f, 700f, p.radius);
                Color c = p.baseColor;
                c.a *= edgeAlpha;
                p.image.color = c;
            }
        }

        private static void ApplyFreeFallLook(ref float yaw, ref float pitch, float sensitivityScale)
        {
            if (Cursor.lockState != CursorLockMode.Locked) return;

            Vector2 mouseDelta = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null)
            {
                mouseDelta = Mouse.current.delta.ReadValue();
            }
#else
            mouseDelta = new Vector2(Input.GetAxisRaw("Mouse X") * 10f, Input.GetAxisRaw("Mouse Y") * 10f);
#endif
            float sens = 0.12f * sensitivityScale;
            yaw += mouseDelta.x * sens;
            pitch = Mathf.Clamp(pitch - mouseDelta.y * sens, -85f, 85f);
        }

        private void EnsureProceduralAudio()
        {
            if (sfxSource == null)
            {
                sfxSource = gameObject.AddComponent<AudioSource>();
                sfxSource.playOnAwake = false;
                sfxSource.spatialBlend = 0f;
                sfxSource.bypassReverbZones = true; // 改用專屬輕微 ReverbFilter，避免與場景區重複疊加過重
            }
            if (sfxReverbFilter == null)
            {
                sfxReverbFilter = gameObject.AddComponent<AudioReverbFilter>();
                sfxReverbFilter.reverbPreset = AudioReverbPreset.User;
                sfxReverbFilter.dryLevel = 0f;
                sfxReverbFilter.room = -1150f;
                sfxReverbFilter.roomHF = -480f;
                sfxReverbFilter.roomLF = -150f;
                sfxReverbFilter.decayTime = 1.60f;
                sfxReverbFilter.decayHFRatio = 0.70f;
                sfxReverbFilter.reflectionsLevel = -920f;
                sfxReverbFilter.reflectionsDelay = 0.018f;
                sfxReverbFilter.reverbLevel = -580f;
                sfxReverbFilter.reverbDelay = 0.032f;
                sfxReverbFilter.hfReference = 5000f;
                sfxReverbFilter.lfReference = 250f;
                sfxReverbFilter.diffusion = 88f;
                sfxReverbFilter.density = 90f;
            }
            if (generatedCrackClip == null) generatedCrackClip = SynthesizeGlassCrackClip();
            if (generatedShatterClip == null) generatedShatterClip = SynthesizeGlassShatterClip();
            if (generatedFallWhooshClip == null) generatedFallWhooshClip = SynthesizeFallWhooshClip();
        }

        private static AudioClip SynthesizeFallWhooshClip()
        {
            const int sr = 44100;
            const float dur = 2.6f;
            int samples = Mathf.CeilToInt(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(2026);
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Sin(Mathf.Clamp01(t / dur) * Mathf.PI);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float alpha = Mathf.Lerp(0.04f, 0.22f, t / dur);
                lp += alpha * (white - lp);
                float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(110f, 44f, t / dur) * t) * 0.35f;
                data[i] = Mathf.Clamp((lp * 1.4f + sub) * env * 0.75f, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create("SFX_Abyss_FallWhoosh", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthesizeGlassCrackClip()
        {
            const int sr = 44100;
            const float dur = 0.55f;
            int samples = Mathf.CeilToInt(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(1337);

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * 10.5f);
                float snap = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 36f);
                float ring = Mathf.Sin(2f * Mathf.PI * 3280f * t) * 0.35f
                           + Mathf.Sin(2f * Mathf.PI * 5620f * t) * 0.25f
                           + Mathf.Sin(2f * Mathf.PI * 7940f * t) * 0.18f;
                float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(150f, 52f, t / dur) * t) * Mathf.Exp(-t * 6.0f) * 0.48f;
                data[i] = Mathf.Clamp((snap * 0.92f + ring * env * 0.58f + sub) * 0.78f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_Reality_Crack", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthesizeGlassShatterClip()
        {
            const int sr = 44100;
            const float dur = 1.75f;
            int samples = Mathf.CeilToInt(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(4242);

            float[] chimeFreqs = { 2480f, 3320f, 4190f, 5260f, 6410f, 7890f };
            float[] chimeStarts = { 0.00f, 0.04f, 0.09f, 0.15f, 0.24f, 0.34f };

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;
                float burstNoise = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 6.2f) * 0.68f;
                float subTear = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(95f, 30f, Mathf.Clamp01(t / 0.85f)) * t) * Mathf.Exp(-t * 3.0f) * 0.58f;

                float shardsSum = 0f;
                for (int k = 0; k < chimeFreqs.Length; k++)
                {
                    float lt = t - chimeStarts[k];
                    if (lt > 0f)
                        shardsSum += Mathf.Sin(2f * Mathf.PI * chimeFreqs[k] * lt) * Mathf.Exp(-lt * 6.5f) * 0.15f;
                }

                data[i] = Mathf.Clamp((burstNoise + shardsSum + subTear) * 0.82f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_Reality_Shatter", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
