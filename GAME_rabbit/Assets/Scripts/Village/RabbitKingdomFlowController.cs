using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using MiniProject.GameFlow;
using MiniProject.Player;

namespace MiniProject.Village
{
    /// <summary>
    /// Controls protagonist spawn & central portal destination in RabbitKingdom_Night:
    /// - Both Before Level 1 & Before Level 2:
    ///     Spawns protagonist on the SE Small Island (beside sick family), ensuring Long Tail appearance
    ///     and optional smooth fade-in from black, while routing central portal -> Level1_Main or BrokenPortalScene.
    /// </summary>
    public class RabbitKingdomFlowController : MonoBehaviour
    {
        [Header("Spawn Anchors")]
        [SerializeField] private Transform smallIslandSpawnAnchor;
        [SerializeField] private Transform centralIslandSpawnAnchor;

        [Header("Central Portal Reference")]
        [SerializeField] private GamePortal centralPortal;

        [Header("Cutscene References")]
        [SerializeField] private GameObject heroExpressionsPrefab;
        public GameObject HeroExpressionsPrefab => heroExpressionsPrefab;

        private static bool s_fadeInFromBlackOnLoad = false;
        private Canvas entryFadeCanvas;
        private Image entryFadeImage;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticTransitionFlags()
        {
            s_fadeInFromBlackOnLoad = false;
        }

        public static void RequestFadeInFromBlack()
        {
            s_fadeInFromBlackOnLoad = true;
        }

        private void Awake()
        {
            if (s_fadeInFromBlackOnLoad)
            {
                s_fadeInFromBlackOnLoad = false;
                CreateImmediateBlackEntryOverlay();
            }
        }

        private void Start()
        {
            ApplyStageSpawnAndPortal();
            if (entryFadeCanvas != null)
            {
                StartCoroutine(FadeInFromBlackRoutine(1.4f));
            }
        }

        private void OnDestroy()
        {
            if (entryFadeCanvas != null)
                Destroy(entryFadeCanvas.gameObject);
        }

        private void CreateImmediateBlackEntryOverlay()
        {
            GameObject cObj = new GameObject("Village_EntryFade_Canvas");
            entryFadeCanvas = cObj.AddComponent<Canvas>();
            entryFadeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            entryFadeCanvas.sortingOrder = 270;

            GameObject bgObj = new GameObject("BlackOverlay", typeof(RectTransform));
            bgObj.transform.SetParent(cObj.transform, false);
            entryFadeImage = bgObj.AddComponent<Image>();
            entryFadeImage.color = Color.black;
            entryFadeImage.raycastTarget = false;
            RectTransform rt = bgObj.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private IEnumerator FadeInFromBlackRoutine(float duration)
        {
            yield return new WaitForSecondsRealtime(0.16f);
            float elapsed = 0f;
            float dur = Mathf.Max(0.2f, duration);
            while (elapsed < dur && entryFadeImage != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                float a = 1f - (u * u * (3f - 2f * u));
                entryFadeImage.color = new Color(0f, 0f, 0f, a);
                yield return null;
            }
            if (entryFadeCanvas != null)
            {
                Destroy(entryFadeCanvas.gameObject);
                entryFadeCanvas = null;
                entryFadeImage = null;
            }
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

                // Ensure protagonist remains Long-Tailed throughout Act 1 & Act 2 (only King Mode uses Short Tail)
                if (!GameProgressState.KingModeUnlocked)
                {
                    HeroRabbitTailMorphController.ClearLiveOverride();
                    HeroRabbitTailMorphController morph = pc.GetComponentInChildren<HeroRabbitTailMorphController>(true);
                    if (morph != null) morph.ApplyMorphImmediate(1.0f);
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
                string destScene = isBeforeLevel2 ? "BrokenPortalScene" : "Level1_Main";
                centralPortal.ConfigureLoadScene(destScene);
            }

            Debug.Log(isBeforeLevel2
                ? "[RabbitKingdomFlowController] Level 2 前進度：主角出生於東南小島（長尾狀態），中央傳送門通往 Level 2-1 (BrokenPortalScene)。"
                : "[RabbitKingdomFlowController] Level 1 前進度：主角出生於東南小島，需開船前往中央島使用傳送門進入 Level 1 (Level1_Main)。");
        }
    }
}
