using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif
using MiniProject.Cutscene;
using MiniProject.GameFlow;
using MiniProject.Player;
using MiniProject.UI;

namespace MiniProject.Village
{
    /// <summary>
    /// Interactive dialogue controller for RabbitKingdom_Night.unity.
    /// Lets the player walk up to any roadside rabbit NPC and ask why they still have long tails;
    /// each rabbit responds with a distinct line conveying "一直以來都是這樣" and complete confusion
    /// about what the protagonist means.
    /// </summary>
    public class VillageDialogueManager : MonoBehaviour
    {
        public static bool IsDialogueOpen { get; private set; }

        [SerializeField] private float talkRadius = 2.25f;
        [SerializeField] private float maxViewportCenterRadius = 0.15f;

        private static readonly Color CardBg         = new Color(0.06f, 0.07f, 0.11f, 0.95f);
        private static readonly Color GoldBorder     = new Color(0.92f, 0.78f, 0.42f, 0.76f);
        private static readonly Color GoldTitle      = new Color(1.0f, 0.91f, 0.62f, 1f);
        private static readonly Color CyanTag        = new Color(0.62f, 0.88f, 1.0f, 0.95f);
        private static readonly Color BodyColor      = new Color(0.92f, 0.94f, 0.98f, 1f);
        private static readonly Color GoldBtnNormal  = new Color(0.84f, 0.68f, 0.28f, 0.98f);
        private static readonly Color GoldBtnHover   = new Color(0.96f, 0.82f, 0.42f, 1f);
        private static readonly Color GoldBtnText    = new Color(0.08f, 0.08f, 0.10f, 1f);

        private struct AssignedDialogue
        {
            public string question;
            public string speaker;
            public string reply;
        }

        private PlayerController playerController;
        private VillageRabbitNpc[] allNpcs;
        private VillageRabbitNpc nearestNpc;
        private VillageRabbitNpc talkingNpc;
        private float openCooldownUntil;

        // Per-rabbit persistent dialogue assignment:
        // 1. Every unique dialogue line appears once before any line repeats.
        // 2. Different rabbits get distinct dialogues (no hash collisions).
        // 3. Talking to the same rabbit repeatedly always shows its exact same dialogue!
        private bool? assignedStageBeforeLevel2;
        private readonly Dictionary<VillageRabbitNpc, AssignedDialogue> assignedDialogues = new Dictionary<VillageRabbitNpc, AssignedDialogue>();
        private readonly List<int> villagerReplyDeck = new List<int>();
        private readonly List<int> villagerQuestionDeck = new List<int>();
        private readonly List<int> familyReplyDeck = new List<int>();
        private readonly List<int> familyQuestionDeck = new List<int>();
        private int lastVillagerReplyIndex = -1;
        private int lastFamilyReplyIndex = -1;

        private Font uiFont;
        private Canvas dialogueCanvas;
        private GameObject promptObj;
        private Text promptLabel;
        private GameObject dialoguePanel;
        private RectTransform cardRT;
        private Text playerQuestionTxt;
        private Text npcNameTxt;
        private Text npcReplyTxt;
        private Text closeBtnLabel;
        private bool isPlayingOpeningSequence;
        private bool isPlayingIntroCutscene;
        private bool openingStepAdvanceRequested;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsDialogueOpen = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrapInRabbitKingdom()
        {
            IsDialogueOpen = false;
            if (SceneManager.GetActiveScene().name != "RabbitKingdom_Night") return;
            if (FindAnyObjectByType<VillageDialogueManager>() != null) return;
            if (FindObjectsByType<VillageRabbitNpc>(FindObjectsInactive.Exclude).Length == 0) return;

            GameObject go = new GameObject("Village_Dialogue_Manager");
            go.AddComponent<VillageDialogueManager>();
        }

        private void Awake()
        {
            IsDialogueOpen = false;
            uiFont = LoadChineseFriendlyFont();
            EnsureEventSystem();
            BuildUI();
        }

        private void Start()
        {
            playerController = FindAnyObjectByType<PlayerController>();
            allNpcs = FindObjectsByType<VillageRabbitNpc>(FindObjectsInactive.Exclude);

            if (GameProgressState.PendingOpeningFamilyDialogue)
            {
                GameProgressState.PendingOpeningFamilyDialogue = false;
                isPlayingOpeningSequence = true;
                IsDialogueOpen = true;
                StartCoroutine(PlayOpeningFamilyDialogueSequenceRoutine());
            }
        }

        private void OnDestroy()
        {
            isPlayingOpeningSequence = false;
            IsDialogueOpen = false;
            if (talkingNpc != null) talkingNpc.SetDialogueFocus(null);
            if (dialogueCanvas != null) Destroy(dialogueCanvas.gameObject);
        }

        private void Update()
        {
            if (playerController == null)
                playerController = FindAnyObjectByType<PlayerController>();
            if (allNpcs == null || allNpcs.Length == 0)
                allNpcs = FindObjectsByType<VillageRabbitNpc>(FindObjectsInactive.Exclude);

            if (IsDialogueOpen)
            {
                if (isPlayingIntroCutscene)
                    return;
                if (Time.unscaledTime >= openCooldownUntil && WasCloseDialoguePressed())
                {
                    CloseDialogue();
                }
                return;
            }

            if (UnifiedLevelUiManager.IsOverlayOpen || Time.timeScale <= 0f || VillageInteractionController.IsHandlingInteraction || AncientBookInteractable.IsBookOpen || AncientBookInteractable.IsBookFocused)
            {
                if (promptObj != null && promptObj.activeSelf) promptObj.SetActive(false);
                return;
            }

            nearestNpc = FindNearestNpc();
            bool hasTarget = nearestNpc != null;
            if (promptObj != null)
            {
                promptObj.SetActive(hasTarget);
                if (hasTarget && promptLabel != null)
                {
                    promptLabel.text = "[E]  對話";
                }
            }

            if (hasTarget && Time.unscaledTime >= openCooldownUntil && WasInteractPressed())
            {
                OpenDialogue(nearestNpc);
            }
        }

        private VillageRabbitNpc FindNearestNpc()
        {
            if (playerController == null || allNpcs == null) return null;
            Camera cam = Camera.main;
            Ray centerRay = cam != null ? cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)) : default;
            Vector3 p = playerController.transform.position;
            VillageRabbitNpc best = null;
            float bestScore = float.MaxValue;
            float maxDistSq = talkRadius * talkRadius;

            for (int i = 0; i < allNpcs.Length; i++)
            {
                VillageRabbitNpc npc = allNpcs[i];
                if (npc == null || !npc.gameObject.activeInHierarchy) continue;

                // Gather full world bounding box covering the ENTIRE rabbit (head, ears, body, paws, and tail!)
                Renderer[] rends = npc.GetComponentsInChildren<Renderer>(true);
                Bounds fullBounds;
                if (rends != null && rends.Length > 0)
                {
                    fullBounds = rends[0].bounds;
                    for (int r = 1; r < rends.Length; r++)
                    {
                        if (rends[r] != null) fullBounds.Encapsulate(rends[r].bounds);
                    }
                }
                else
                {
                    fullBounds = new Bounds(npc.transform.position + Vector3.up * 0.42f, new Vector3(0.6f, 0.8f, 0.8f));
                }

                Vector3 closestPt = fullBounds.ClosestPoint(p);
                Vector3 d = closestPt - p;
                if (Mathf.Abs(d.y) > 2.2f) continue;
                float dSq = d.x * d.x + d.z * d.z;
                if (dSq > maxDistSq) continue;

                // Must be centered on ANY part of the rabbit's body!
                float centerErr = 0f;
                if (cam != null)
                {
                    Bounds hitBounds = fullBounds;
                    hitBounds.Expand(0.16f);

                    bool directRayHit = hitBounds.IntersectRay(centerRay, out float hitDist) && hitDist <= (talkRadius + 3.5f);
                    if (directRayHit)
                    {
                        centerErr = 0f;
                    }
                    else
                    {
                        // Also sample 5 body points (center, head/ears, front chest, back/tail, lower torso)
                        Vector3 ext = fullBounds.extents;
                        Vector3 ctr = fullBounds.center;
                        Vector3[] samplePts =
                        {
                            ctr,
                            ctr + Vector3.up * (ext.y * 0.55f),
                            ctr + npc.transform.forward * (ext.z * 0.55f) + Vector3.up * (ext.y * 0.25f),
                            ctr - npc.transform.forward * (ext.z * 0.55f),
                            ctr - Vector3.up * (ext.y * 0.35f)
                        };

                        float bestErr = float.MaxValue;
                        for (int s = 0; s < samplePts.Length; s++)
                        {
                            Vector3 vp = cam.WorldToViewportPoint(samplePts[s]);
                            if (vp.z <= 0.1f) continue;
                            float err = Vector2.Distance(new Vector2(vp.x, vp.y), new Vector2(0.5f, 0.5f));
                            if (err < bestErr) bestErr = err;
                        }

                        if (bestErr > maxViewportCenterRadius) continue;
                        centerErr = bestErr;
                    }
                }

                float score = centerErr * 3.0f + Mathf.Sqrt(dSq) * 0.35f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = npc;
                }
            }
            return best;
        }

        private void OpenDialogue(VillageRabbitNpc npc)
        {
            if (npc == null) return;
            IsDialogueOpen = true;
            talkingNpc = npc;
            openCooldownUntil = Time.unscaledTime + 0.20f;

            if (promptObj != null) promptObj.SetActive(false);

            if (playerController != null)
            {
                playerController.InputLocked = true;
                playerController.SetCursorLocked(false);
                npc.SetDialogueFocus(playerController.transform);
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            bool isBeforeLevel2 = GameProgressState.TailSetToShort;
            AssignedDialogue assigned = GetOrAssignDialogueForNpc(npc, isBeforeLevel2);

            if (playerQuestionTxt != null) playerQuestionTxt.text = assigned.question;
            if (npcNameTxt != null) npcNameTxt.text = assigned.speaker;
            if (npcReplyTxt != null) npcReplyTxt.text = assigned.reply;

            if (dialoguePanel != null)
            {
                dialoguePanel.SetActive(true);
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(cardRT);
            }
        }

        private void EnsureDeckStage(bool isBeforeLevel2)
        {
            if (!assignedStageBeforeLevel2.HasValue || assignedStageBeforeLevel2.Value != isBeforeLevel2)
            {
                assignedStageBeforeLevel2 = isBeforeLevel2;
                assignedDialogues.Clear();
                villagerReplyDeck.Clear();
                villagerQuestionDeck.Clear();
                familyReplyDeck.Clear();
                familyQuestionDeck.Clear();
                lastVillagerReplyIndex = -1;
                lastFamilyReplyIndex = -1;
            }
        }

        private AssignedDialogue GetOrAssignDialogueForNpc(VillageRabbitNpc npc, bool isBeforeLevel2)
        {
            EnsureDeckStage(isBeforeLevel2);

            if (assignedDialogues.TryGetValue(npc, out AssignedDialogue existing))
            {
                return existing;
            }

            bool isKing = npc.name.Contains("OldKing");
            bool isSickFamily = npc.name.Contains("Family_Sick");

            AssignedDialogue result;

            if (isSickFamily)
            {
                string[] qs = isBeforeLevel2
                    ? StoryContentData.FamilySickPreLevel2Questions
                    : StoryContentData.FamilySickPreLevel1Questions;
                var rs = isBeforeLevel2
                    ? StoryContentData.FamilySickPreLevel2Replies
                    : StoryContentData.FamilySickPreLevel1Replies;

                int qIdx = DrawNextNonRepeatingIndex(familyQuestionDeck, qs.Length, -1);
                int rIdx = DrawNextNonRepeatingIndex(familyReplyDeck, rs.Length, lastFamilyReplyIndex);
                lastFamilyReplyIndex = rIdx;

                result = new AssignedDialogue
                {
                    question = qs[qIdx],
                    speaker = rs[rIdx].speaker,
                    reply = rs[rIdx].reply
                };
            }
            else if (isKing)
            {
                string[] qs = isBeforeLevel2
                    ? StoryContentData.VillagePreLevel2Questions
                    : StoryContentData.VillagePreLevel1Questions;
                int qIdx = DrawNextNonRepeatingIndex(villagerQuestionDeck, qs.Length, -1);

                result = new AssignedDialogue
                {
                    question = qs[qIdx],
                    speaker = "老國王",
                    reply = isBeforeLevel2
                        ? StoryContentData.VillagePreLevel2OldKingReply
                        : StoryContentData.VillagePreLevel1OldKingReply
                };
            }
            else
            {
                string[] qs = isBeforeLevel2
                    ? StoryContentData.VillagePreLevel2Questions
                    : StoryContentData.VillagePreLevel1Questions;
                var rs = isBeforeLevel2
                    ? StoryContentData.VillagePreLevel2Replies
                    : StoryContentData.VillagePreLevel1Replies;

                int qIdx = DrawNextNonRepeatingIndex(villagerQuestionDeck, qs.Length, -1);
                int rIdx = DrawNextNonRepeatingIndex(villagerReplyDeck, rs.Length, lastVillagerReplyIndex);
                lastVillagerReplyIndex = rIdx;

                result = new AssignedDialogue
                {
                    question = qs[qIdx],
                    speaker = rs[rIdx].speaker,
                    reply = rs[rIdx].reply
                };
            }

            assignedDialogues[npc] = result;
            return result;
        }

        private static int DrawNextNonRepeatingIndex(List<int> deck, int count, int avoidFirstIndex)
        {
            if (count <= 1) return 0;

            if (deck.Count == 0)
            {
                for (int i = 0; i < count; i++) deck.Add(i);
                for (int i = deck.Count - 1; i > 0; i--)
                {
                    int j = Random.Range(0, i + 1);
                    int tmp = deck[i];
                    deck[i] = deck[j];
                    deck[j] = tmp;
                }
                if (avoidFirstIndex >= 0 && deck.Count > 1 && deck[0] == avoidFirstIndex)
                {
                    int swapIdx = Random.Range(1, deck.Count);
                    int tmp = deck[0];
                    deck[0] = deck[swapIdx];
                    deck[swapIdx] = tmp;
                }
            }

            int chosen = deck[0];
            deck.RemoveAt(0);
            return chosen;
        }

        public void CloseDialogue()
        {
            if (isPlayingOpeningSequence)
            {
                if (Time.unscaledTime >= openCooldownUntil)
                {
                    openingStepAdvanceRequested = true;
                    openCooldownUntil = Time.unscaledTime + 0.22f;
                }
                return;
            }

            if (!IsDialogueOpen) return;
            IsDialogueOpen = false;
            openCooldownUntil = Time.unscaledTime + 0.18f;

            if (talkingNpc != null)
            {
                talkingNpc.SetDialogueFocus(null);
                talkingNpc = null;
            }

            if (dialoguePanel != null) dialoguePanel.SetActive(false);

            if (playerController != null)
            {
                playerController.InputLocked = false;
                playerController.SetCursorLocked(true);
            }
        }

        private IEnumerator PlayOpeningFamilyDialogueSequenceRoutine()
        {
            // Wait 1 frame so RabbitKingdomFlowController.Start() finishes teleporting the player to the small island spawn
            yield return null;

            if (playerController == null)
                playerController = FindAnyObjectByType<PlayerController>();
            if (allNpcs == null || allNpcs.Length == 0)
                allNpcs = FindObjectsByType<VillageRabbitNpc>(FindObjectsInactive.Exclude);

            var familyNpcs = new List<VillageRabbitNpc>();
            if (allNpcs != null)
            {
                foreach (var npc in allNpcs)
                {
                    if (npc != null && npc.name.Contains("Family_Sick"))
                        familyNpcs.Add(npc);
                }
                familyNpcs.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            }

            if (promptObj != null) promptObj.SetActive(false);
            if (playerController != null)
            {
                playerController.InputLocked = true;
                playerController.SetCursorLocked(false);
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            bool isBeforeLevel2 = GameProgressState.TailSetToShort;
            if (isBeforeLevel2 && familyNpcs.Count > 0 && playerController != null)
            {
                yield return StartCoroutine(PlayRound2TailAndConfusedIntroRoutine(familyNpcs[0]));
            }

            string[] questions = isBeforeLevel2
                ? StoryContentData.FamilySickPreLevel2Questions
                : StoryContentData.FamilySickPreLevel1Questions;
            VillageDialogueReply[] replies = isBeforeLevel2
                ? StoryContentData.FamilySickPreLevel2Replies
                : StoryContentData.FamilySickPreLevel1Replies;

            if (replies != null && replies.Length > 0)
            {
                EnsureDeckStage(isBeforeLevel2);
                for (int i = 0; i < replies.Length; i++)
                {
                    VillageRabbitNpc npc = i < familyNpcs.Count ? familyNpcs[i] : null;
                    string qLine = (questions != null && questions.Length > 0)
                        ? questions[i % questions.Length]
                        : "";
                    if (npc != null)
                    {
                        assignedDialogues[npc] = new AssignedDialogue
                        {
                            question = qLine,
                            speaker = replies[i].speaker,
                            reply = replies[i].reply
                        };
                    }
                    if (npc != null && playerController != null)
                    {
                        talkingNpc = npc;
                        npc.SetDialogueFocus(playerController.transform);

                        Vector3 toNpc = npc.transform.position - playerController.transform.position;
                        toNpc.y = 0f;
                        if (toNpc.sqrMagnitude > 0.001f)
                        {
                            float yawToNpc = Mathf.Atan2(toNpc.x, toNpc.z) * Mathf.Rad2Deg;
                            playerController.SetLookAngles(yawToNpc, 6f);
                        }
                    }

                    if (playerQuestionTxt != null)
                    {
                        playerQuestionTxt.text = qLine;
                    }
                    if (npcNameTxt != null) npcNameTxt.text = replies[i].speaker;
                    if (npcReplyTxt != null) npcReplyTxt.text = replies[i].reply;
                    if (closeBtnLabel != null)
                    {
                        closeBtnLabel.text = (i < replies.Length - 1)
                            ? "下 一 位 家 人  [E / Space]"
                            : "開 始 探 索  [E / Space]";
                    }

                    if (dialoguePanel != null)
                    {
                        dialoguePanel.SetActive(true);
                        Canvas.ForceUpdateCanvases();
                        LayoutRebuilder.ForceRebuildLayoutImmediate(cardRT);
                    }

                    openCooldownUntil = Time.unscaledTime + 0.25f;
                    openingStepAdvanceRequested = false;
                    while (!openingStepAdvanceRequested)
                        yield return null;

                    if (npc != null)
                        npc.SetDialogueFocus(null);
                }
            }

            isPlayingOpeningSequence = false;
            talkingNpc = null;
            IsDialogueOpen = false;
            if (closeBtnLabel != null) closeBtnLabel.text = "結 束 對 話  [E / Space]";
            if (dialoguePanel != null) dialoguePanel.SetActive(false);

            openCooldownUntil = Time.unscaledTime + 0.22f;
            if (playerController != null)
            {
                playerController.InputLocked = false;
                playerController.SetCursorLocked(true);
            }
        }

        private IEnumerator PlayRound2TailAndConfusedIntroRoutine(VillageRabbitNpc focusFamily)
        {
            if (focusFamily == null || playerController == null) yield break;

            Camera mainCam = Camera.main;
            if (mainCam == null) yield break;

            isPlayingIntroCutscene = true;
            if (dialoguePanel != null) dialoguePanel.SetActive(false);
            if (promptObj != null) promptObj.SetActive(false);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            GameObject camObj = new GameObject("Round2_Opening_CutsceneCam");
            Camera cutCam = camObj.AddComponent<Camera>();
            cutCam.clearFlags = mainCam.clearFlags;
            cutCam.backgroundColor = mainCam.backgroundColor;
            cutCam.cullingMask = mainCam.cullingMask;
            cutCam.nearClipPlane = 0.05f;
            cutCam.farClipPlane = mainCam.farClipPlane;
            cutCam.depth = mainCam.depth + 5f;
            cutCam.fieldOfView = 34f;
            bool prevMainEnabled = mainCam.enabled;
            mainCam.enabled = false;

            GameObject standIn = null;
            Transform hiddenPlayerVisual = null;
            bool prevVisualActive = true;
            bool skipped = false;

            // --- Shot 1 (~2.8s): Close-up on the sick family rabbit's long tail ---
            Transform tailBone = FindChildByExactName(focusFamily.transform, "Tail1_M_09");
            if (tailBone == null) tailBone = FindChildByExactName(focusFamily.transform, "Tail0_M_08");
            if (tailBone == null) tailBone = FindChildByExactName(focusFamily.transform, "Tail2_M_010");

            Vector3 famFwd = focusFamily.transform.forward;
            famFwd.y = 0f;
            if (famFwd.sqrMagnitude < 0.0001f) famFwd = Vector3.forward;
            famFwd.Normalize();
            Vector3 famRight = Vector3.Cross(Vector3.up, famFwd).normalized;
            Vector3 startDir = (-famFwd * 0.65f + famRight * 0.35f + Vector3.up * 1.4f).normalized;
            Vector3 endDir = (-famFwd * 0.70f + famRight * 0.32f + Vector3.up * 0.65f).normalized;

            const float shot1Dur = 2.8f;
            float elapsed = 0f;
            while (elapsed < shot1Dur)
            {
                if (WasEscapePressed())
                {
                    skipped = true;
                    break;
                }

                float u = Mathf.Clamp01(elapsed / shot1Dur);
                float smooth = u * u * (3f - 2f * u);
                Vector3 camOffset = Vector3.Lerp(startDir * 1.55f, endDir * 5.0f, smooth);
                Vector3 tailPos = tailBone != null
                    ? tailBone.position
                    : (focusFamily.transform.position - famFwd * 0.34f + Vector3.up * 0.16f);

                cutCam.fieldOfView = Mathf.Lerp(38f, 30f, smooth);
                cutCam.transform.position = tailPos + camOffset;
                Vector3 lookDir = tailPos - cutCam.transform.position;
                if (lookDir.sqrMagnitude > 0.0001f)
                    cutCam.transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);

                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            // --- Shot 2 (~2.8s): Close-up on the protagonist's confused expression ---
            if (!skipped && playerController != null)
            {
                Vector3 toFam = focusFamily.transform.position - playerController.transform.position;
                toFam.y = 0f;
                if (toFam.sqrMagnitude > 0.001f)
                {
                    float yawToFam = Mathf.Atan2(toFam.x, toFam.z) * Mathf.Rad2Deg;
                    playerController.SetLookAngles(yawToFam, 4f);
                }

                // Locate player visual to replace cleanly with HeroRabbit_Expressions stand-in
                hiddenPlayerVisual = FindChildByExactName(playerController.transform, "HeroRabbit_Visual");
                if (hiddenPlayerVisual == null)
                {
                    HeroRabbitTailMorphController morph = playerController.GetComponentInChildren<HeroRabbitTailMorphController>(true);
                    if (morph != null) hiddenPlayerVisual = morph.transform;
                }

                GameObject exprPrefab = null;
                RabbitKingdomFlowController flowCtrl = FindAnyObjectByType<RabbitKingdomFlowController>();
                if (flowCtrl != null && flowCtrl.HeroExpressionsPrefab != null)
                    exprPrefab = flowCtrl.HeroExpressionsPrefab;
#if UNITY_EDITOR
                if (exprPrefab == null)
                    exprPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CutsceneAssets/Prefabs/HeroRabbit_Expressions.prefab");
#endif

                Vector3 heroPos = hiddenPlayerVisual != null ? hiddenPlayerVisual.position : playerController.transform.position;
                Vector3 heroScale = hiddenPlayerVisual != null ? hiddenPlayerVisual.lossyScale : Vector3.one;
                Quaternion heroRot = Quaternion.Euler(0f, playerController.CurrentYaw, 0f);

                HeroRabbitExpressionController exprCtrl = null;
                if (exprPrefab != null)
                {
                    if (hiddenPlayerVisual != null)
                    {
                        prevVisualActive = hiddenPlayerVisual.gameObject.activeSelf;
                        hiddenPlayerVisual.gameObject.SetActive(false);
                    }

                    standIn = Instantiate(exprPrefab, heroPos, heroRot);
                    standIn.name = "Round2_Hero_ConfusedStandIn";
                    standIn.transform.localScale = heroScale;
                    Animator anim = standIn.GetComponentInChildren<Animator>(true);
                    if (anim != null) anim.applyRootMotion = false;

                    exprCtrl = standIn.GetComponentInChildren<HeroRabbitExpressionController>(true);
                    if (exprCtrl != null)
                    {
                        exprCtrl.SetShortTail(false);
                        exprCtrl.SetExpression(HeroExpression.Neutral, 0f, immediate: true);
                    }
                }

                Vector3 heroFwd = heroRot * Vector3.forward;
                Vector3 heroRight = heroRot * Vector3.right;
                Vector3 heroFace = heroPos + Vector3.up * 0.44f;
                Vector3 camStart = heroPos + heroFwd * 0.92f + heroRight * 0.24f + Vector3.up * 0.52f;
                Vector3 camEnd = heroPos + heroFwd * 0.72f + heroRight * 0.18f + Vector3.up * 0.49f;

                const float shot2Dur = 2.8f;
                elapsed = 0f;
                bool confusedTriggered = false;
                while (elapsed < shot2Dur)
                {
                    if (WasEscapePressed())
                    {
                        skipped = true;
                        break;
                    }

                    if (!confusedTriggered && elapsed >= 0.35f && exprCtrl != null)
                    {
                        confusedTriggered = true;
                        exprCtrl.SetExpression(HeroExpression.Confused, 100f);
                    }

                    float u = Mathf.Clamp01(elapsed / shot2Dur);
                    float smooth = u * u * (3f - 2f * u);
                    cutCam.fieldOfView = 32f;
                    cutCam.transform.position = Vector3.Lerp(camStart, camEnd, smooth);
                    Vector3 lookDir = heroFace - cutCam.transform.position;
                    if (lookDir.sqrMagnitude > 0.0001f)
                        cutCam.transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);

                    elapsed += Time.unscaledDeltaTime;
                    yield return null;
                }
            }

            // Cleanup always runs (even on Esc skip)
            if (standIn != null) Destroy(standIn);
            if (hiddenPlayerVisual != null) hiddenPlayerVisual.gameObject.SetActive(prevVisualActive);
            if (cutCam != null) Destroy(cutCam.gameObject);
            if (mainCam != null) mainCam.enabled = prevMainEnabled;

            isPlayingIntroCutscene = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (skipped)
                yield return null;
        }

        private static Transform FindChildByExactName(Transform root, string targetName)
        {
            if (root == null) return null;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == targetName)
                    return all[i];
            }
            return null;
        }

        private static bool WasEscapePressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                return true;
#endif
            return Input.GetKeyDown(KeyCode.Escape);
        }

        private void BuildUI()
        {
            GameObject canvasObj = new GameObject("Village_Dialogue_UI");
            dialogueCanvas = canvasObj.AddComponent<Canvas>();
            dialogueCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            dialogueCanvas.sortingOrder = 940;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObj.AddComponent<GraphicRaycaster>();

            // Proximity prompt pill
            promptObj = CreatePanelBox("Talk_Prompt", canvasObj.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(180f, 44f),
                new Color(0.05f, 0.06f, 0.10f, 0.88f), GoldBorder);
            promptLabel = CreateFixedText("PromptTxt", promptObj.transform,
                "[E]  對話", 20, FontStyle.Bold, GoldTitle, TextAnchor.MiddleCenter);
            StretchFull(promptLabel.rectTransform);
            promptObj.SetActive(false);

            // Bottom dialogue box overlay (keeps village visible in background)
            dialoguePanel = new GameObject("Dialogue_Panel", typeof(RectTransform));
            dialoguePanel.transform.SetParent(canvasObj.transform, false);
            Image dim = dialoguePanel.AddComponent<Image>();
            dim.color = new Color(0.01f, 0.02f, 0.04f, 0.42f);
            StretchFull(dialoguePanel.GetComponent<RectTransform>());

            GameObject card = CreatePanelBox("Dialogue_Card", dialoguePanel.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 64f), new Vector2(960f, 340f),
                CardBg, GoldBorder);
            cardRT = card.GetComponent<RectTransform>();
            cardRT.pivot = new Vector2(0.5f, 0f);

            VerticalLayoutGroup vlg = card.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(44, 44, 28, 26);
            vlg.spacing = 12f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = card.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            CreateLayoutText("YouTag", card.transform, "你（主角）", 19, FontStyle.Bold, CyanTag, TextAnchor.MiddleLeft);
            playerQuestionTxt = CreateLayoutText("YouLine", card.transform, "", 22, FontStyle.Normal,
                new Color(0.82f, 0.90f, 0.98f, 0.95f), TextAnchor.UpperLeft, 1.32f);

            // Thin gold divider
            GameObject div = new GameObject("DialogueDiv", typeof(RectTransform));
            div.transform.SetParent(card.transform, false);
            Image dImg = div.AddComponent<Image>();
            dImg.color = new Color(0.92f, 0.78f, 0.42f, 0.35f);
            dImg.raycastTarget = false;
            LayoutElement dLe = div.AddComponent<LayoutElement>();
            dLe.preferredHeight = 2f;
            dLe.minHeight = 2f;

            npcNameTxt = CreateLayoutText("NpcTag", card.transform, "路邊的兔子", 22, FontStyle.Bold,
                GoldTitle, TextAnchor.MiddleLeft);
            npcReplyTxt = CreateLayoutText("NpcLine", card.transform, "", 24, FontStyle.Normal,
                BodyColor, TextAnchor.UpperLeft, 1.38f);

            // Footer button row
            GameObject footRow = new GameObject("FooterRow", typeof(RectTransform));
            footRow.transform.SetParent(card.transform, false);
            HorizontalLayoutGroup hlg = footRow.AddComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleRight;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            LayoutElement fLe = footRow.AddComponent<LayoutElement>();
            fLe.preferredHeight = 48f;
            fLe.minHeight = 48f;

            GameObject closeBtnObj = CreateLayoutButton("CloseTalkBtn", footRow.transform, "結 束 對 話  [E / Space]", 250f, 46f,
                GoldBtnNormal, GoldBtnHover, GoldBtnText, CloseDialogue);
            closeBtnLabel = closeBtnObj.GetComponentInChildren<Text>(true);

            dialoguePanel.SetActive(false);
        }

        private static bool WasInteractPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) return true;
#endif
            return Input.GetKeyDown(KeyCode.E);
        }

        private static bool WasCloseDialoguePressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null &&
                (Keyboard.current.eKey.wasPressedThisFrame ||
                 Keyboard.current.spaceKey.wasPressedThisFrame ||
                 Keyboard.current.escapeKey.wasPressedThisFrame ||
                 Keyboard.current.enterKey.wasPressedThisFrame))
                return true;
#endif
            return Input.GetKeyDown(KeyCode.E) ||
                   Input.GetKeyDown(KeyCode.Space) ||
                   Input.GetKeyDown(KeyCode.Escape) ||
                   Input.GetKeyDown(KeyCode.Return);
        }

        #region UI Helpers

        private static GameObject CreatePanelBox(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 anchoredPos, Vector2 sizeDelta, Color fillColor, Color borderColor)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = fillColor;
            Outline outline = go.AddComponent<Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(2f, -2f);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            return go;
        }

        private Text CreateFixedText(string name, Transform parent, string content, int fontSize, FontStyle style,
            Color color, TextAnchor alignment)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Text txt = go.AddComponent<Text>();
            txt.font = uiFont;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = alignment;
            txt.raycastTarget = false;
            return txt;
        }

        private Text CreateLayoutText(string name, Transform parent, string content, int fontSize, FontStyle style,
            Color color, TextAnchor alignment, float lineSpacing = 1.25f)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Text txt = go.AddComponent<Text>();
            txt.font = uiFont;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = alignment;
            txt.lineSpacing = lineSpacing;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            return txt;
        }

        private GameObject CreateLayoutButton(string name, Transform parent, string label, float width, float height,
            Color normalColor, Color highlightColor, Color textColor, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = Color.white;

            Button btn = go.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = normalColor;
            cb.highlightedColor = highlightColor;
            cb.pressedColor = normalColor * 0.85f;
            cb.selectedColor = highlightColor;
            cb.fadeDuration = 0.1f;
            btn.colors = cb;
            btn.targetGraphic = img;
            if (onClick != null) btn.onClick.AddListener(onClick);

            LayoutElement le = go.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.minWidth = width;
            le.preferredHeight = height;
            le.minHeight = height;

            GameObject lblObj = new GameObject("Label", typeof(RectTransform));
            lblObj.transform.SetParent(go.transform, false);
            Text txt = lblObj.AddComponent<Text>();
            txt.font = uiFont;
            txt.text = label;
            txt.fontSize = 20;
            txt.fontStyle = FontStyle.Bold;
            txt.color = textColor;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.raycastTarget = false;
            StretchFull(lblObj.GetComponent<RectTransform>());
            return go;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Font LoadChineseFriendlyFont()
        {
            try
            {
                Font osFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft JhengHei", "Microsoft YaHei", "PingFang TC", "Noto Sans TC", "Arial" },
                    24);
                if (osFont != null) return osFont;
            }
            catch { }
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            es.AddComponent<InputSystemUIInputModule>();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }

        #endregion
    }
}
