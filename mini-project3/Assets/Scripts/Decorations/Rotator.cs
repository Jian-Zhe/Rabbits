using UnityEngine;

namespace MiniProject.Decorations
{
    public class Rotator : MonoBehaviour
    {
        [Header("Rotation Settings")]
        [SerializeField] private Vector3 rotationSpeed = new Vector3(0f, 60f, 0f);

        [Header("Floating / Bobbing Motion")]
        [SerializeField] private bool floatBobbing = true;

        [SerializeField] private float bobHeight = 0.2f;

        [SerializeField] private float bobSpeed = 2f;

        private Vector3 startPosition;

        private void Start()
        {
            startPosition = transform.position;
        }

        private void Update()
        {
            transform.Rotate(rotationSpeed * Time.deltaTime, Space.Self);

            if (floatBobbing)
            {
                float newY = startPosition.y + Mathf.Sin(Time.time * bobSpeed) * bobHeight;
                transform.position = new Vector3(transform.position.x, newY, transform.position.z);
            }
        }
    }
}

