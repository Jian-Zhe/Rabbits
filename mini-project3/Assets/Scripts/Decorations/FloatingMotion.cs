using UnityEngine;

namespace MiniProject.Decorations
{
    /// <summary>
    /// 為場景物件或浮空平台提供平滑的上下浮動或水平往復移動效果。
    /// 使用 DefaultExecutionOrder(-100) 確保平台在 PlayerController 之前更新位置與 FrameDelta，
    /// 讓玩家在上升與下降平台都能穩定站立、不陷入地板、且隨時可以流暢起跳。
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class FloatingMotion : MonoBehaviour
    {
        [Header("Motion Settings")]
        [SerializeField] private Vector3 moveAxis = Vector3.up;
        [SerializeField] private float amplitude = 0.35f;
        [SerializeField] private float speed = 1.2f;
        [SerializeField] private float phaseOffset = 0f;

        [Header("Player Carry (For Moving Platforms)")]
        [SerializeField] private bool carryPlayer = false;

        private static int s_lastMovedFrame = -1;
        public static bool MovedThisFrame => s_lastMovedFrame == Time.frameCount;

        private Vector3 _startPosition;
        private Vector3 _lastPosition;
        private Collider _platformCollider;
        private BoxCollider _boxCollider;

        public Vector3 FrameDelta { get; private set; }
        public bool CarryPlayer => carryPlayer;
        public Collider PlatformCollider => _platformCollider;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_lastMovedFrame = -1;
        }

        public void Configure(Vector3 axis, float amp, float spd, float phase, bool carry)
        {
            moveAxis = axis.sqrMagnitude > 0.0001f ? axis.normalized : Vector3.up;
            amplitude = amp;
            speed = spd;
            phaseOffset = phase;
            carryPlayer = carry;
        }

        /// <summary>
        /// 取得平台目前的頂面世界 Y 座標（不依賴 Physics.SyncTransforms，更新位置後立即精準）。
        /// </summary>
        public float GetCurrentTopY()
        {
            if (_boxCollider != null)
            {
                Vector3 centerWorld = transform.TransformPoint(_boxCollider.center);
                float halfHeight = Mathf.Abs(_boxCollider.size.y * 0.5f * transform.lossyScale.y);
                return centerWorld.y + halfHeight;
            }
            if (_platformCollider != null)
            {
                return _platformCollider.bounds.max.y;
            }
            return transform.position.y;
        }

        /// <summary>
        /// 檢查玩家世界座標是否仍位於此平台的水平投影範圍內（含容許邊距），
        /// 避免玩家已走離平台邊緣時仍被強制吸附回舊平台高度而產生抖動。
        /// </summary>
        public bool ContainsHorizontalPoint(Vector3 worldPos, float margin = 0.15f)
        {
            if (_boxCollider != null)
            {
                Vector3 local = transform.InverseTransformPoint(worldPos) - _boxCollider.center;
                float scaleX = Mathf.Max(0.001f, Mathf.Abs(transform.lossyScale.x));
                float scaleZ = Mathf.Max(0.001f, Mathf.Abs(transform.lossyScale.z));
                float halfX = _boxCollider.size.x * 0.5f + margin / scaleX;
                float halfZ = _boxCollider.size.z * 0.5f + margin / scaleZ;
                return Mathf.Abs(local.x) <= halfX && Mathf.Abs(local.z) <= halfZ;
            }
            if (_platformCollider != null)
            {
                Bounds b = _platformCollider.bounds;
                return worldPos.x >= b.min.x - margin && worldPos.x <= b.max.x + margin &&
                       worldPos.z >= b.min.z - margin && worldPos.z <= b.max.z + margin;
            }
            return false;
        }

        private void Awake()
        {
            _startPosition = transform.position;
            _lastPosition = _startPosition;
            _platformCollider = GetComponent<Collider>();
            _boxCollider = GetComponent<BoxCollider>();
            FrameDelta = Vector3.zero;
        }

        private void OnEnable()
        {
            _lastPosition = transform.position;
            FrameDelta = Vector3.zero;
        }

        private void Update()
        {
            if (Time.timeScale <= 0f || amplitude <= 0.0001f)
            {
                FrameDelta = Vector3.zero;
                return;
            }

            Vector3 axis = moveAxis.sqrMagnitude > 0.0001f ? moveAxis.normalized : Vector3.up;
            float offset = Mathf.Sin(Time.time * speed + phaseOffset) * amplitude;
            Vector3 targetPos = _startPosition + axis * offset;
            FrameDelta = targetPos - _lastPosition;

            transform.position = targetPos;
            _lastPosition = targetPos;
            if (FrameDelta.sqrMagnitude > 1e-10f)
            {
                s_lastMovedFrame = Time.frameCount;
            }
        }
    }
}
