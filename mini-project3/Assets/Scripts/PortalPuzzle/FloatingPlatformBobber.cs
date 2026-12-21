using UnityEngine;

namespace MiniProject.PortalPuzzle
{
    /// <summary>
    /// 為浮空平台提供平滑自然的上下微幅浮動效果，增添神秘感與層次感。
    /// </summary>
    public class FloatingPlatformBobber : MonoBehaviour
    {
        [Header("浮動設定")]
        [Tooltip("上下浮動幅度 (公尺)")]
        [SerializeField] private float bobHeight = 0.08f;

        [Tooltip("浮動頻率 (速度)")]
        [SerializeField] private float bobSpeed = 1.2f;

        [Tooltip("相位偏移 (避免所有平台完全同步上下移動)")]
        [SerializeField] private float phaseOffset = 0f;

        private Vector3 basePosition;
        private bool isInitialized = false;

        private void Start()
        {
            if (!isInitialized)
            {
                Initialize(transform.position, phaseOffset);
            }
        }

        public void Initialize(Vector3 position, float offset = -1f, float height = 0.08f, float speed = 1.2f)
        {
            basePosition = position;
            phaseOffset = (offset >= 0f) ? offset : Random.Range(0f, Mathf.PI * 2f);
            bobHeight = height;
            bobSpeed = speed;
            isInitialized = true;
        }

        private void Update()
        {
            if (bobHeight <= 0.0001f) return;

            float currentYOffset = Mathf.Sin((Time.time * bobSpeed) + phaseOffset) * bobHeight;
            transform.position = new Vector3(basePosition.x, basePosition.y + currentYOffset, basePosition.z);
        }

        public void SetBasePosition(Vector3 newBasePos)
        {
            basePosition = newBasePos;
        }

        public Vector3 BasePosition => basePosition;
    }
}

