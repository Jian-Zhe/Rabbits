using UnityEngine;

namespace MiniProject.Decorations
{
    public class SceneObjectSpawner : MonoBehaviour
    {
        [Header("Spawn Settings")]
        [SerializeField] private int objectCount = 60;

        [SerializeField] private bool spawnOnStart = true;

        [SerializeField] private float spawnRadius = 25f;

        [SerializeField] private float minRadius = 5f;

        [Header("Appearance")]
        [SerializeField] private Material objectMaterial;

        [SerializeField] private bool addRotationAnimation = true;

        private void Start()
        {
            if (spawnOnStart && transform.childCount == 0)
            {
                SpawnObjects();
            }
        }

        [ContextMenu("Spawn Objects Now")]
        public void SpawnObjects()
        {
            ClearObjects();

            for (int i = 0; i < objectCount; i++)
            {
                float angle = (i / (float)objectCount) * Mathf.PI * 2f;
                float radius = Mathf.Lerp(minRadius, spawnRadius, (i % 5) / 4.0f);
                
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius;
                float height = (i % 2 == 0) ? 0.6f : 1.2f;

                GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                obj.name = $"Decorative_Crystalline_Pillar_{i + 1}";
                obj.transform.parent = transform;
                obj.transform.localPosition = new Vector3(x, height * 0.5f, z);
                obj.transform.localScale = new Vector3(0.8f, height, 0.8f);

                if (objectMaterial != null)
                {
                    obj.GetComponent<Renderer>().sharedMaterial = objectMaterial;
                }

                if (addRotationAnimation && (i % 3 == 0))
                {
                    obj.transform.localPosition += Vector3.up * 0.8f;
                    obj.transform.localScale = new Vector3(0.6f, 0.6f, 0.6f);
                    Rotator rotator = obj.AddComponent<Rotator>();
                }
            }

            Debug.Log($"<color=green>[SceneObjectSpawner] Successfully produced {objectCount} objects via loop!</color>");
        }

        [ContextMenu("Clear Spawned Objects")]
        public void ClearObjects()
        {
            while (transform.childCount > 0)
            {
                DestroyImmediate(transform.GetChild(0).gameObject);
            }
        }
    }
}

