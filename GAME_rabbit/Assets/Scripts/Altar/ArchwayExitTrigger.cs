using UnityEngine;
using MiniProject.Player;

namespace MiniProject.Altar
{
    /// <summary>
    /// Smooth BoxCollider trigger placed just beyond Entrance_Arch in AltarSanctuary.unity.
    /// Allows the player to walk cleanly through the archway without stopping/snagging,
    /// notifying ArmillarySphereController to either remind them to shorten the tail (Act 1)
    /// or fade smoothly out into the epilogue while they continue walking forward.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class ArchwayExitTrigger : MonoBehaviour
    {
        [SerializeField] private ArmillarySphereController sphereController;

        private void Awake()
        {
            BoxCollider col = GetComponent<BoxCollider>();
            if (col != null) col.isTrigger = true;
            if (sphereController == null)
                sphereController = FindAnyObjectByType<ArmillarySphereController>();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other == null || other.isTrigger) return;
            PlayerController pc = other.GetComponentInParent<PlayerController>();
            if (pc == null) return;

            if (sphereController == null)
                sphereController = FindAnyObjectByType<ArmillarySphereController>();
            if (sphereController != null)
            {
                sphereController.HandleArchwayExitTriggerEntered(pc);
            }
        }
    }
}
