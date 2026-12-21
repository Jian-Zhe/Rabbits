using UnityEngine;
using MiniProject.GameFlow;
using MiniProject.Player;

namespace MiniProject.Portals
{
    /// <summary>
    /// 彩蛋專用觸發區：掛在任何勾選 Is Trigger 的 Collider 上。
    /// 當玩家進入此區域時，會直接觸發與「第二關無限階梯跳下中央空洞」完全相同的星際穿越通關演出。
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class VoidEasterEggTrigger : MonoBehaviour
    {
        [Tooltip("是否在觸發一次後停用，避免重複觸發")]
        [SerializeField] private bool triggerOnce = true;

        private bool hasTriggered = false;

        private void Reset()
        {
            Collider col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (triggerOnce && hasTriggered) return;
            if (other == null) return;

            PlayerController player = other.GetComponentInParent<PlayerController>();
            if (player == null) return;

            GameFlowManager flow = FindAnyObjectByType<GameFlowManager>();
            if (flow != null)
            {
                hasTriggered = true;
                flow.TriggerEasterEggVoidFinale();
            }
        }
    }
}

