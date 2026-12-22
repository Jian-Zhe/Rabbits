using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using MiniProject.GameFlow;
using MiniProject.Player;

namespace MiniProject.Portals
{
    /// <summary>
    /// 符文石碑互動元件：
    /// 1. 在 Edit Mode 與 Play Mode 自動將指定 URP 材質套用到子模型上。
    /// 2. 支援平滑上下懸浮（可同步相位，確保無限階梯傳送時高度完全無縫）。
    /// 3. 玩家靠近並將準心對準石碑（忽略玩家自身、Trigger 與隱形空氣牆遮擋，並支援準心寬容與最近石碑裁決）時，
    ///    符文微光增強，點擊滑鼠左鍵穩定開啟劇情方塊閱讀碑文。
    /// </summary>
    [ExecuteAlways]
    public class RuneStoneInteractable : MonoBehaviour
    {
        [Header("外觀與材質")]
        [SerializeField] private Material runeStoneMaterial = null;
        [SerializeField] private Color baseEmissionColor = new Color(1.5f, 1.6f, 1.8f, 1f);
        [SerializeField] private Color hoverEmissionColor = new Color(2.6f, 2.9f, 3.4f, 1f);

        [Header("靠近點擊互動設定")]
        [SerializeField] private float maxInteractDistance = 4.8f;
        [SerializeField] private float aimAssistAngleDegrees = 11.5f;

        [Header("懸浮上下浮動")]
        [SerializeField] private bool enableFloating = true;
        [SerializeField] private float floatAmplitude = 0.10f;
        [SerializeField] private float floatSpeed = 1.6f;
        [SerializeField] private bool useSynchronizedFloat = true;

        [Header("碑文劇情內容")]
        [SerializeField] private string chapterTag = "RUNE STONE · 符文石碑";
        [SerializeField] private string inscriptionTitle = "刻於石碑上的話語";
        [TextArea(2, 6)]
        [SerializeField] private string inscriptionBody =
            "物理將對深信它的實體生效，\n除非已經深知——一切不曾真正存在。";

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly List<RuneStoneInteractable> s_activeStones = new List<RuneStoneInteractable>();
        private static int s_lastEvaluatedFrame = -1;
        private static RuneStoneInteractable s_bestHoveredStone = null;
        private static float s_lastCloseTime = -10f;

        private Collider _collider;
        private Renderer[] _renderers;
        private MaterialPropertyBlock _mpb;
        private float _hoverBlend = 0f;
        private Vector3 _baseLocalPos;
        private bool _hasBaseLocalPos = false;
        private float _floatPhase = 0f;

        private static PlayerController s_cachedPlayer;
        private static GameFlowManager s_cachedFlowManager;

        private void OnEnable()
        {
            if (Application.isPlaying && !s_activeStones.Contains(this))
            {
                s_activeStones.Add(this);
            }
            CacheAndApplyMaterial();
        }

        private void OnDisable()
        {
            s_activeStones.Remove(this);
            if (s_bestHoveredStone == this) s_bestHoveredStone = null;
        }

        private void Start()
        {
            CacheAndApplyMaterial();
            if (Application.isPlaying)
            {
                _baseLocalPos = transform.localPosition;
                _hasBaseLocalPos = true;
                _floatPhase = useSynchronizedFloat
                    ? 0f
                    : (transform.position.x * 1.7f + transform.position.z * 2.3f);
            }
        }

        private void CacheAndApplyMaterial()
        {
            if (_collider == null) _collider = GetComponent<Collider>();
            _renderers = GetComponentsInChildren<Renderer>(true);

            if (runeStoneMaterial != null && _renderers != null)
            {
                for (int i = 0; i < _renderers.Length; i++)
                {
                    if (_renderers[i] != null && _renderers[i].sharedMaterial != runeStoneMaterial)
                    {
                        _renderers[i].sharedMaterial = runeStoneMaterial;
                    }
                }
            }
        }

        private void Update()
        {
            if (!Application.isPlaying)
            {
                if (_renderers == null || _renderers.Length == 0) CacheAndApplyMaterial();
                return;
            }

            if (Time.timeScale <= 0f)
            {
                UpdateHoverVisual(false);
                return;
            }

            if (enableFloating && _hasBaseLocalPos)
            {
                float offsetY = Mathf.Sin(Time.time * floatSpeed + _floatPhase) * floatAmplitude;
                transform.localPosition = _baseLocalPos + new Vector3(0f, offsetY, 0f);
            }

            if (_renderers == null || _renderers.Length == 0) CacheAndApplyMaterial();

            // 每幀統一從所有符文石碑中選出「準心最精準對準且未被實體樓梯遮擋」的那一座，避免多座石碑互搶判定
            if (s_lastEvaluatedFrame != Time.frameCount)
            {
                s_lastEvaluatedFrame = Time.frameCount;
                EvaluateBestHoveredStoneAndClick();
            }

            UpdateHoverVisual(s_bestHoveredStone == this);
        }

        private static void EvaluateBestHoveredStoneAndClick()
        {
            s_bestHoveredStone = null;

            if (s_cachedPlayer == null) s_cachedPlayer = FindAnyObjectByType<PlayerController>();
            if (s_cachedFlowManager == null) s_cachedFlowManager = FindAnyObjectByType<GameFlowManager>();

            if (s_cachedPlayer == null || s_cachedPlayer.InputLocked || Cursor.lockState != CursorLockMode.Locked)
            {
                return;
            }

            Camera cam = s_cachedPlayer.CameraTransform != null
                ? s_cachedPlayer.CameraTransform.GetComponent<Camera>()
                : Camera.main;
            if (cam == null) cam = Camera.main;
            if (cam == null) return;

            Vector3 camPos = cam.transform.position;
            Vector3 camFwd = cam.transform.forward;
            Ray aimRay = new Ray(camPos, camFwd);

            RuneStoneInteractable best = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < s_activeStones.Count; i++)
            {
                RuneStoneInteractable stone = s_activeStones[i];
                if (stone == null || !stone.isActiveAndEnabled) continue;

                if (stone.EvaluateAimScore(aimRay, camPos, camFwd, s_cachedPlayer.transform, out float score))
                {
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = stone;
                    }
                }
            }

            s_bestHoveredStone = best;

            if (s_bestHoveredStone != null &&
                Time.unscaledTime - s_lastCloseTime > 0.15f &&
                WasLeftClickPressed())
            {
                if (s_cachedFlowManager != null)
                {
                    StoryPage insc = StoryContentData.RuneStoneInscription;
                    s_cachedFlowManager.ShowRuneStoneInscription(
                        insc.chapterTag,
                        insc.title,
                        insc.body,
                        onClosed: () => s_lastCloseTime = Time.unscaledTime);
                }
            }
        }

        private bool EvaluateAimScore(Ray aimRay, Vector3 camPos, Vector3 camFwd, Transform playerRoot, out float score)
        {
            score = float.MaxValue;

            // 使用實際位置計算寬容包圍盒（就算浮動剛更新也立即準確）
            Bounds hitBounds = _collider != null
                ? _collider.bounds
                : new Bounds(transform.position + Vector3.up * 0.64f, new Vector3(0.6f, 1.35f, 0.6f));
            hitBounds.Expand(0.24f);

            float effectiveRange = Mathf.Max(maxInteractDistance, 4.5f);
            Vector3 closestPoint = hitBounds.ClosestPoint(camPos);
            float dist = Vector3.Distance(camPos, closestPoint);
            if (dist > effectiveRange) return false;

            // 1) 直接命中寬容包圍盒或自身 Collider（最優先）
            bool directHit = hitBounds.IntersectRay(aimRay, out float hitDist) && hitDist <= effectiveRange;
            float angleDeg = 0f;

            if (!directHit)
            {
                // 2) 準心角度寬容：計算視線射線距離石碑中心 / 最近點的夾角
                Vector3 toCenter = hitBounds.center - camPos;
                float centerDist = toCenter.magnitude;
                if (centerDist < 0.001f || centerDist > effectiveRange + 0.6f) return false;

                angleDeg = Vector3.Angle(camFwd, toCenter / centerDist);
                if (angleDeg > aimAssistAngleDegrees) return false;
                hitDist = centerDist;
            }

            // 3) 視線遮擋檢測：僅阻擋「真正可見的實體障礙物」，完全忽略玩家自身、Trigger 與隱形空氣牆
            Vector3 targetPt = directHit ? aimRay.GetPoint(hitDist) : hitBounds.center;
            if (IsBlockedByVisibleObstacle(camPos, targetPt, playerRoot))
            {
                return false;
            }

            // 分數越低越優先（直接命中優先於角度寬容，同為直接命中則越近越優先）
            score = (directHit ? 0f : 10f + angleDeg) + dist * 0.25f;
            return true;
        }

        private bool IsBlockedByVisibleObstacle(Vector3 origin, Vector3 targetPoint, Transform playerRoot)
        {
            Vector3 dir = targetPoint - origin;
            float dist = dir.magnitude;
            if (dist <= 0.15f) return false;

            RaycastHit[] hits = Physics.RaycastAll(origin, dir / dist, dist - 0.12f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;

                // 忽略自身石碑與玩家自身（包含 CharacterController 與角色模型）
                if (col == _collider || col.transform.IsChildOf(transform)) continue;
                if (playerRoot != null && (col.transform == playerRoot || col.transform.IsChildOf(playerRoot))) continue;

                // 忽略隱形空氣牆（例如 wall1..4 或 Tower_Collider_*：沒有啟用的 MeshRenderer）
                Renderer rend = col.GetComponent<Renderer>();
                if (rend == null || !rend.enabled) continue;

                // 碰到其他可見的實體（例如樓梯主體或實牆），才視為被遮擋
                return true;
            }
            return false;
        }

        private void UpdateHoverVisual(bool hovered)
        {
            float target = hovered ? 1f : 0f;
            float next = Mathf.MoveTowards(_hoverBlend, target, Time.deltaTime * 8f);
            if (Mathf.Approximately(next, _hoverBlend) && _mpb != null) return;

            _hoverBlend = next;
            if (_renderers == null || _renderers.Length == 0) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();

            Color col = Color.Lerp(baseEmissionColor, hoverEmissionColor, _hoverBlend);
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] == null) continue;
                _renderers[i].GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionColorId, col);
                _renderers[i].SetPropertyBlock(_mpb);
            }
        }

        private static bool WasLeftClickPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown(0);
#endif
        }
    }
}
