using UnityEngine;
using MiniProject.GameFlow;
using MiniProject.Player;

namespace MiniProject.Village
{
    /// <summary>
    /// Controls protagonist spawn & central portal destination in RabbitKingdom_Night:
    /// - Before Level 1 (!GameProgressState.TailSetToShort):
    ///     Spawns protagonist on the SE Small Island so the player must board the lakeside boat
    ///     and sail across the lake to the Central Island to use the central portal (-> Level1_Main).
    /// - Before Level 2 (GameProgressState.TailSetToShort == true):
    ///     Spawns protagonist on the Central Island (same as before) and routes the central portal -> SampleScene (Level 2-1).
    /// </summary>
    public class RabbitKingdomFlowController : MonoBehaviour
    {
        [Header("Spawn Anchors")]
        [SerializeField] private Transform smallIslandSpawnAnchor;
        [SerializeField] private Transform centralIslandSpawnAnchor;

        [Header("Central Portal Reference")]
        [SerializeField] private GamePortal centralPortal;

        private void Start()
        {
            ApplyStageSpawnAndPortal();
        }

        public void ApplyStageSpawnAndPortal()
        {
            bool isBeforeLevel2 = GameProgressState.TailSetToShort;

            PlayerController pc = FindAnyObjectByType<PlayerController>();
            if (pc != null)
            {
                Transform targetSpawn = smallIslandSpawnAnchor != null ? smallIslandSpawnAnchor : centralIslandSpawnAnchor;
                if (targetSpawn != null)
                {
                    pc.Teleport(targetSpawn.position, targetSpawn.rotation);
                    pc.SetLookAngles(targetSpawn.eulerAngles.y, 4f);
                }
            }

            if (centralPortal == null)
            {
                GameObject pObj = GameObject.Find("RabbitKingdom_Portal_To_Level2_1");
                if (pObj != null) centralPortal = pObj.GetComponent<GamePortal>();
                if (centralPortal == null) centralPortal = FindAnyObjectByType<GamePortal>();
            }

            if (centralPortal != null)
            {
                string destScene = isBeforeLevel2 ? "SampleScene" : "Level1_Main";
                centralPortal.ConfigureLoadScene(destScene);
            }

            Debug.Log(isBeforeLevel2
                ? "[RabbitKingdomFlowController] Level 2 前進度：主角出生於東南小島（家裡），中央傳送門通往 Level 2-1 (SampleScene)。"
                : "[RabbitKingdomFlowController] Level 1 前進度：主角出生於東南小島，需開船前往中央島使用傳送門進入 Level 1 (Level1_Main)。");
        }
    }
}
