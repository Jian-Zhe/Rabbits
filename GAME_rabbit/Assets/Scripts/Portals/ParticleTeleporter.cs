using System.Collections;
using UnityEngine;
using MiniProject.Player;

namespace MiniProject.Portals
{
    [RequireComponent(typeof(Collider))]
    public class ParticleTeleporter : MonoBehaviour
    {
        [Header("Destination")]
        [SerializeField] private Transform targetDestination;

        [SerializeField] private Vector3 spawnOffset = Vector3.up * 0.1f;

        [Header("Effects")]
        [SerializeField] private ParticleSystem ambientParticles;

        [SerializeField] private ParticleSystem teleportBurstParticles;

        [SerializeField] private ParticleSystem characterArrivalParticles;

        [SerializeField] private AudioClip teleportSound;

        [Header("Settings")]
        [SerializeField] private float cooldownTime = 1.0f;

        private float lastTeleportTime = -999f;
        private AudioSource audioSource;

        private void Awake()
        {
            Collider col = GetComponent<Collider>();
            if (col != null)
            {
                col.isTrigger = true;
            }

            audioSource = GetComponent<AudioSource>();
            if (audioSource != null)
            {
                audioSource.spatialBlend = 1.0f;
                audioSource.rolloffMode = AudioRolloffMode.Logarithmic;
                audioSource.minDistance = 1.5f;
                audioSource.maxDistance = 24f;
                audioSource.spread = 20f;
                audioSource.bypassReverbZones = false;
                audioSource.reverbZoneMix = 1.0f;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (Time.time < lastTeleportTime + cooldownTime) return;
            if (targetDestination == null)
            {
                Debug.LogWarning($"[ParticleTeleporter] {name}: No Target Destination assigned!");
                return;
            }

            PlayerController player = other.GetComponent<PlayerController>() ?? other.GetComponentInParent<PlayerController>();
            if (player == null) return;

            ExecuteTeleport(player);
        }

        private void ExecuteTeleport(PlayerController player)
        {
            lastTeleportTime = Time.time;

            if (teleportBurstParticles != null)
            {
                teleportBurstParticles.Play();
            }
            else if (ambientParticles != null)
            {
                ambientParticles.Emit(30);
            }

            if (teleportSound != null)
            {
                if (audioSource != null)
                {
                    audioSource.PlayOneShot(teleportSound);
                }
                else
                {
                    AudioSource.PlayClipAtPoint(teleportSound, transform.position);
                }
            }

            Vector3 destPosition = targetDestination.position + spawnOffset;
            Quaternion destRotation = targetDestination.rotation;

            player.Teleport(destPosition, destRotation);

            player.PlayArrivalEffect();

            if (characterArrivalParticles != null)
            {
                characterArrivalParticles.transform.position = destPosition;
                characterArrivalParticles.Play();
            }

            ParticleTeleporter destPortal = targetDestination.GetComponent<ParticleTeleporter>();
            if (destPortal != null)
            {
                destPortal.SetCooldown();
            }
        }

        public void SetCooldown()
        {
            lastTeleportTime = Time.time;
        }

        private void OnDrawGizmos()
        {
            if (targetDestination != null)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawLine(transform.position, targetDestination.position);
                Gizmos.DrawWireSphere(targetDestination.position, 0.5f);
            }
        }
    }
}

