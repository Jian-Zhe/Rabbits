using System.Collections.Generic;
using UnityEngine;
using MiniProject.Player;

namespace MiniProject.Portals
{
    [RequireComponent(typeof(Collider))]
    public class SeamlessPortal : MonoBehaviour
    {
        [Header("Connected Portal")]
        [SerializeField] private SeamlessPortal targetPortal;

        private readonly Dictionary<PlayerController, float> playerPreviousSide = new Dictionary<PlayerController, float>();
        private readonly HashSet<PlayerController> incomingPlayers = new HashSet<PlayerController>();

        private Collider portalCollider;

        public SeamlessPortal TargetPortal => targetPortal;

        private void Awake()
        {
            portalCollider = GetComponent<Collider>();
            if (portalCollider != null)
            {
                portalCollider.isTrigger = true;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            PlayerController player = other.GetComponent<PlayerController>() ?? other.GetComponentInParent<PlayerController>();
            if (player == null) return;

            if (incomingPlayers.Contains(player))
            {
                return;
            }

            Vector3 toPlayer = player.transform.position - transform.position;
            playerPreviousSide[player] = Vector3.Dot(toPlayer, transform.forward);
        }

        private void OnTriggerStay(Collider other)
        {
            PlayerController player = other.GetComponent<PlayerController>() ?? other.GetComponentInParent<PlayerController>();
            if (player == null) return;

            Vector3 toPlayer = player.transform.position - transform.position;
            float currentSide = Vector3.Dot(toPlayer, transform.forward);

            if (incomingPlayers.Contains(player))
            {
                if (currentSide > 0.25f)
                {
                    incomingPlayers.Remove(player);
                }
                return;
            }

            if (targetPortal == null) return;

            if (!playerPreviousSide.TryGetValue(player, out float prevSide))
            {
                prevSide = currentSide;
                playerPreviousSide[player] = currentSide;
                return;
            }

    
            if (prevSide >= 0f && currentSide <= 0.05f)
            {
                ExecuteSeamlessTeleport(player);
            }
            else
            {
                playerPreviousSide[player] = currentSide;
            }
        }

        private void OnTriggerExit(Collider other)
        {
            PlayerController player = other.GetComponent<PlayerController>() ?? other.GetComponentInParent<PlayerController>();
            if (player == null) return;

            playerPreviousSide.Remove(player);
            incomingPlayers.Remove(player);
        }

        private void ExecuteSeamlessTeleport(PlayerController player)
        {
            Quaternion halfTurn = Quaternion.Euler(0f, 180f, 0f);
            Quaternion rotationDiff = targetPortal.transform.rotation * halfTurn * Quaternion.Inverse(transform.rotation);

            Vector3 localPos = transform.InverseTransformPoint(player.transform.position);
            Vector3 flippedLocalPos = halfTurn * localPos;
            Vector3 targetWorldPos = targetPortal.transform.TransformPoint(flippedLocalPos);

            Quaternion targetPlayerRot = rotationDiff * player.transform.rotation;

            targetPortal.RegisterIncomingPlayer(player);

            player.Teleport(targetWorldPos, targetPlayerRot);

            playerPreviousSide.Remove(player);
        }

        public void RegisterIncomingPlayer(PlayerController player)
        {
            incomingPlayers.Add(player);
        }

        public void LinkTarget(SeamlessPortal other)
        {
            targetPortal = other;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawRay(transform.position, transform.forward * 1.5f);

            if (targetPortal != null)
            {
                Gizmos.color = new Color(1f, 0.2f, 0.9f, 0.7f);
                Gizmos.DrawLine(transform.position, targetPortal.transform.position);
            }
        }
    }
}
