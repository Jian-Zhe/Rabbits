using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using MiniProject.Player;
using MiniProject.UI;
using MiniProject.Village;

namespace MiniProject.GameFlow
{
    /// <summary>
    /// Global stage & transition test God Keys (keys 1-9, 0 — EVERY key jumps directly to the final step before clearing!):
    ///   0 : 重置進度並返回初始主畫面（點「開始遊戲」進入 Level 1 前兔子王國小島）
    ///   1 : RabbitKingdom_Night 老國王旁邊（可與老國王對話及拿取身旁古籍）
    ///   2 : 將 Level1_Main 玩家血量調到 1000（若不在 Level1_Main 會先載入場景再套用）
    ///   3 : AltarSanctuary 第一階段（調短尾巴並走出拱門回主畫面）
    ///   4 : 第二輪開頭（從 AltarSanctuary 第一次出來後，RabbitKingdom_Night 小島自動與三位家人對話）
    ///   5 : RabbitKingdom_Night 中央廣場傳送門前（走一步即進下一關；已在王國時保留當前階段目標）
    ///   6 : Level 2-1 破碎傳送門解答視角前（點左鍵即進 Level 2-2）
    ///   7 : Level 2-2 無限階梯中央空洞已解鎖（跳下即觸發通關過場；再按一次 7 直達通關畫面）
    ///   8 : AltarSanctuary 第二階段（掉落圓環在樹上 + 隱藏拱門）
    ///   9 : 主畫面（已解鎖國王角色）
    /// </summary>
    public class GlobalFlowGodKeys : MonoBehaviour
    {
        private enum PendingPostLoadAction
        {
            None,
            TeleportNearBossExitPortal,
            TeleportNearOldKing,
            SetLevel1PlayerHealth1000,
            TeleportNearVillagePortal,
            AlignLevel2_1Portal,
            UnlockLevel2_2FinalJump
        }

        private static GlobalFlowGodKeys instance;
        private PendingPostLoadAction pendingAction = PendingPostLoadAction.None;

        // Lightweight top-center toast UI
        private Canvas toastCanvas;
        private CanvasGroup toastGroup;
        private Text toastText;
        private Coroutine toastCoroutine;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInstance()
        {
#if DISABLE_GOD_KEYS
            return;
#else
            if (instance != null) return;
            GameObject go = new GameObject("Global_Flow_GodKeys");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<GlobalFlowGodKeys>();
#endif
        }

        private void Awake()
        {
#if DISABLE_GOD_KEYS
            Destroy(gameObject);
            return;
#else
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            DontDestroyOnLoad(gameObject);
            BuildToastUI();
            SceneManager.sceneLoaded += OnSceneLoaded;

            Debug.Log(
                "<color=cyan>[GodKeys 1-9, 0 已啟用]</color> " +
                "1:兔子王國老國王旁 | 2:Level1玩家血量1000 | 3:祭壇1(短尾) | 4:第二輪開頭(家人對話) | " +
                "5:兔子王國(再按到傳送門) | 6:Level2-1(再按對齊傳送門) | 7:Level2-2(再按直達通關) | " +
                "8:祭壇2(修改世界規則) | 9:主畫面(已解鎖國王) | 0:重置進度回主畫面");
#endif
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                SceneManager.sceneLoaded -= OnSceneLoaded;
                instance = null;
            }
        }

        private void Update()
        {
#if DISABLE_GOD_KEYS
            return;
#else
            if (WasDigitPressed(1)) HandleKey1();
            else if (WasDigitPressed(2)) HandleKey2();
            else if (WasDigitPressed(3)) HandleKey3();
            else if (WasDigitPressed(4)) HandleKey4();
            else if (WasDigitPressed(5)) HandleKey5();
            else if (WasDigitPressed(6)) HandleKey6();
            else if (WasDigitPressed(7)) HandleKey7();
            else if (WasDigitPressed(8)) HandleKey8();
            else if (WasDigitPressed(9)) HandleKey9();
            else if (WasDigitPressed(0)) HandleKey0();
#endif
        }

        private void HandleKey1()
        {
            string active = SceneManager.GetActiveScene().name;
            if (active == "RabbitKingdom_Night")
            {
                TeleportPlayerNearOldKing();
            }
            else
            {
                PrepareTransition();
                GameProgressState.TailSetToShort = false;
                pendingAction = PendingPostLoadAction.TeleportNearOldKing;
                ShowToast("[GodKey 1] 兔子王國老國王旁");
                SceneManager.LoadScene("RabbitKingdom_Night");
            }
        }

        private void HandleKey2()
        {
            string active = SceneManager.GetActiveScene().name;
            if (active == "Level1_Main")
            {
                ApplyLevel1PlayerHealth1000();
            }
            else
            {
                PrepareTransition();
                GameProgressState.TailSetToShort = false;
                pendingAction = PendingPostLoadAction.SetLevel1PlayerHealth1000;
                ShowToast("[GodKey 2] 載入 Level1_Main 並將玩家血量調到 1000");
                SceneManager.LoadScene("Level1_Main");
            }
        }

        private void HandleKey3()
        {
            PrepareTransition();
            pendingAction = PendingPostLoadAction.None;
            GameProgressState.Level2Cleared = false;
            GameProgressState.NextAltarVisitStage = AltarVisitStage.Act1_TailOnly;
            GameProgressState.HasExplicitAltarVisitStage = true;
            ShowToast("[GodKey 3] 創世祭壇 · 第一階段（無掉落圓環，旋轉內環調整尾巴）");
            SceneManager.LoadScene("AltarSanctuary");
        }

        private void HandleKey4()
        {
            PrepareTransition();
            pendingAction = PendingPostLoadAction.None;
            GameProgressState.TailSetToShort = true;
            GameProgressState.Level2Cleared = false;
            GameProgressState.ResetArmillaryWorldParameters();
            GameProgressState.PendingOpeningFamilyDialogue = true;
            RabbitKingdomFlowController.RequestFadeInFromBlack();
            ShowToast("[GodKey 4] 第二輪開頭：兔子王國小島（與三位家人對話）");
            SceneManager.LoadScene("RabbitKingdom_Night");
        }

        private void HandleKey5()
        {
            string active = SceneManager.GetActiveScene().name;
            if (active == "RabbitKingdom_Night")
            {
                TeleportPlayerNearVillagePortal();
            }
            else
            {
                PrepareTransition();
                GameProgressState.TailSetToShort = true;
                pendingAction = PendingPostLoadAction.TeleportNearVillagePortal;
                ShowToast("[GodKey 5] 兔子王國廣場傳送門前");
                SceneManager.LoadScene("RabbitKingdom_Night");
            }
        }

        private void HandleKey6()
        {
            string active = SceneManager.GetActiveScene().name;
            if (active == "BrokenPortalScene")
            {
                GameFlowManager flow = FindAnyObjectByType<GameFlowManager>();
                if (flow != null)
                {
                    flow.GodAlignLevel1PortalForInstantTransition();
                    ShowToast("[GodKey 6] Level 2-1 解答傳送門前");
                    return;
                }
            }

            PrepareTransition();
            pendingAction = PendingPostLoadAction.AlignLevel2_1Portal;
            GameFlowManager.SkipMainMenuOnNextSceneLoad();
            ShowToast("[GodKey 6] Level 2-1 解答傳送門前");
            SceneManager.LoadScene("BrokenPortalScene");
        }

        private void HandleKey7()
        {
            string active = SceneManager.GetActiveScene().name;
            if (active == "InfiniteStairsScene")
            {
                GameFlowManager flow = FindAnyObjectByType<GameFlowManager>();
                if (flow != null)
                {
                    flow.GodShowLevel2ClearScreenDirectly();
                    ShowToast("[GodKey 7] Level 2-2 通關畫面");
                    return;
                }
            }

            PrepareTransition();
            pendingAction = PendingPostLoadAction.UnlockLevel2_2FinalJump;
            ShowToast("[GodKey 7] Level 2-2 中央空洞已解鎖（跳下即通關；再按 7 直達結算）");
            SceneManager.LoadScene("InfiniteStairsScene");
        }

        private void HandleKey8()
        {
            PrepareTransition();
            pendingAction = PendingPostLoadAction.None;
            GameProgressState.TailSetToShort = true;
            GameProgressState.Level2Cleared = true;
            GameProgressState.KingRingInserted = false;
            if (GameProgressState.WorldDecorLevel01 < 0.30f)
                GameProgressState.WorldDecorLevel01 = 0.35f;
            GameProgressState.NextAltarVisitStage = AltarVisitStage.Act2_WorldRules;
            GameProgressState.HasExplicitAltarVisitStage = true;
            SceneManager.LoadScene("AltarSanctuary");
        }

        private void HandleKey9()
        {
            PrepareTransition();
            pendingAction = PendingPostLoadAction.None;
            GameProgressState.TailSetToShort = true;
            GameProgressState.Level2Cleared = true;
            GameProgressState.KingModeUnlocked = true;
            ShowToast("[GodKey 9] 主畫面（已解鎖「以國王角色遊玩」）");
            SceneManager.LoadScene("TitleScene");
        }

        private void HandleKey0()
        {
            PrepareTransition();
            pendingAction = PendingPostLoadAction.None;
            GameProgressState.ResetAllProgress();
            ShowToast("[GodKey 0] 已重置全部進度並返回初始標題畫面");
            SceneManager.LoadScene("TitleScene");
        }

        private void PrepareTransition()
        {
            Time.timeScale = 1f;
            ScreenShatterEffect.ClearActiveOverlay();
            GameObject fadeOverlay = GameObject.Find("Screen_Fade_Overlay");
            if (fadeOverlay != null)
            {
                CanvasGroup cg = fadeOverlay.GetComponent<CanvasGroup>();
                if (cg != null) cg.alpha = 0f;
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (pendingAction == PendingPostLoadAction.None) return;
            PendingPostLoadAction act = pendingAction;
            pendingAction = PendingPostLoadAction.None;
            StartCoroutine(ExecutePostLoadActionNextFrame(act));
        }

        private IEnumerator ExecutePostLoadActionNextFrame(PendingPostLoadAction act)
        {
            yield return null;
            yield return null;

            if (act == PendingPostLoadAction.TeleportNearBossExitPortal)
            {
                TeleportLevel1PlayerToScenePortal("AltarSanctuary",
                    "[GodKey 2] 已瞬移至 BossArena 出口傳送門前（往前走入即可進入創世祭壇）");
            }
            else if (act == PendingPostLoadAction.TeleportNearOldKing)
            {
                TeleportPlayerNearOldKing();
            }
            else if (act == PendingPostLoadAction.SetLevel1PlayerHealth1000)
            {
                ApplyLevel1PlayerHealth1000();
            }
            else if (act == PendingPostLoadAction.TeleportNearVillagePortal)
            {
                TeleportPlayerNearVillagePortal();
            }
            else if (act == PendingPostLoadAction.AlignLevel2_1Portal)
            {
                GameFlowManager flow = FindAnyObjectByType<GameFlowManager>();
                if (flow != null) flow.GodAlignLevel1PortalForInstantTransition();
            }
            else if (act == PendingPostLoadAction.UnlockLevel2_2FinalJump)
            {
                GameFlowManager flow = FindAnyObjectByType<GameFlowManager>();
                if (flow != null) flow.GodUnlockLevel2VoidForFinalJump();
            }
        }

        private void TeleportLevel1PlayerToScenePortal(string expectedTargetScene, string toastMsg, bool includeInactiveAndActivate = false)
        {
            PlayerCubeMovement l1Player = FindAnyObjectByType<PlayerCubeMovement>();
            if (l1Player == null) return;

            GamePortal targetPortal = null;
            GamePortal[] portals = FindObjectsByType<GamePortal>(
                includeInactiveAndActivate ? FindObjectsInactive.Include : FindObjectsInactive.Exclude);
            for (int i = 0; i < portals.Length; i++)
            {
                if (portals[i] != null && portals[i].IsLoadSceneMode)
                {
                    if (string.IsNullOrEmpty(expectedTargetScene) || portals[i].TargetSceneName == expectedTargetScene)
                    {
                        targetPortal = portals[i];
                        break;
                    }
                    if (targetPortal == null) targetPortal = portals[i];
                }
            }

            if (targetPortal == null && includeInactiveAndActivate && portals.Length > 0)
            {
                targetPortal = portals[0];
            }

            if (targetPortal == null)
            {
                ShowToast("此場景找不到跨場景傳送門");
                return;
            }

            if (includeInactiveAndActivate)
            {
                if (!targetPortal.gameObject.activeSelf)
                    targetPortal.gameObject.SetActive(true);
                if (!string.IsNullOrEmpty(expectedTargetScene))
                    targetPortal.ConfigureLoadScene(expectedTargetScene);
            }

            Vector3 pPos = targetPortal.transform.position;
            Vector3 offset = new Vector3(0f, 0.5f, -4.0f);
            Vector3 dest = pPos + offset;
            if (Physics.Raycast(dest + Vector3.up * 8f, Vector3.down, out RaycastHit hit, 24f, ~0, QueryTriggerInteraction.Ignore))
            {
                dest.y = hit.point.y + 0.65f;
            }

            Rigidbody rb = l1Player.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.position = dest;
            }
            l1Player.transform.position = dest;

            Vector3 lookDir = pPos - dest;
            lookDir.y = 0f;
            if (lookDir.sqrMagnitude > 0.01f)
            {
                l1Player.transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
            }
            Physics.SyncTransforms();
            ShowToast(toastMsg);
        }

        private void ApplyLevel1PlayerHealth1000()
        {
            PlayerHealth hp = FindAnyObjectByType<PlayerHealth>();
            if (hp == null)
            {
                ShowToast("找不到 PlayerHealth 元件");
                return;
            }
            hp.SetMaxAndCurrentHealth(1000f);
            ShowToast("[GodKey 2] Level1_Main 玩家血量已調為 1000");
        }

        private void TeleportPlayerNearOldKing()
        {
            PlayerController pc = FindAnyObjectByType<PlayerController>();
            GameObject kingObj = GameObject.Find("NPC_OldKing_Rabbit");
            if (kingObj == null)
            {
                VillageRabbitNpc[] npcs = FindObjectsByType<VillageRabbitNpc>(FindObjectsInactive.Exclude);
                for (int i = 0; i < npcs.Length; i++)
                {
                    if (npcs[i] != null && npcs[i].name.Contains("OldKing"))
                    {
                        kingObj = npcs[i].gameObject;
                        break;
                    }
                }
            }
            if (pc == null || kingObj == null)
            {
                ShowToast("找不到老國王位置");
                return;
            }

            Vector3 kPos = kingObj.transform.position;
            Vector3 offset = kingObj.transform.forward * 2.6f + kingObj.transform.right * 0.8f;
            offset.y = 0f;
            if (offset.sqrMagnitude < 0.1f) offset = new Vector3(0f, 0f, 2.6f);

            Vector3 dest = kPos + offset;
            if (Physics.Raycast(dest + Vector3.up * 10f, Vector3.down, out RaycastHit hit, 25f, ~0, QueryTriggerInteraction.Ignore))
            {
                dest.y = hit.point.y + 0.12f;
            }

            Vector3 lookDir = kPos - dest;
            lookDir.y = 0f;
            float yaw = lookDir.sqrMagnitude > 0.01f ? Mathf.Atan2(lookDir.x, lookDir.z) * Mathf.Rad2Deg : 0f;
            pc.Teleport(dest, Quaternion.Euler(0f, yaw, 0f));
            pc.SetLookAngles(yaw, -4f);
            ShowToast("[GodKey 1] 已瞬移至兔子王國老國王旁");
        }

        private void TeleportPlayerNearVillagePortal()
        {
            AncientBookInteractable.ForceActivatePortalForGodKey();
            PlayerController pc = FindAnyObjectByType<PlayerController>();
            GameObject portal = GameObject.Find("RabbitKingdom_Portal_To_Level2_1");
            if (pc == null || portal == null) return;

            Vector3 pPos = portal.transform.position;
            Vector3 dest = pPos + new Vector3(4.2f, 0.4f, 0f);
            if (Physics.Raycast(dest + Vector3.up * 10f, Vector3.down, out RaycastHit hit, 25f, ~0, QueryTriggerInteraction.Ignore))
            {
                dest.y = hit.point.y + 0.12f;
            }

            Vector3 lookDir = pPos - dest;
            lookDir.y = 0f;
            float yaw = lookDir.sqrMagnitude > 0.01f ? Mathf.Atan2(lookDir.x, lookDir.z) * Mathf.Rad2Deg : 270f;
            pc.Teleport(dest, Quaternion.Euler(0f, yaw, 0f));
            pc.SetLookAngles(yaw, -4f);
            ShowToast("[GodKey 5] 已瞬移至兔子王國廣場傳送門前（往前走入即可前往 Level 2-1）");
        }

        private static bool WasDigitPressed(int digit)
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                switch (digit)
                {
                    case 0: if (Keyboard.current.digit0Key.wasPressedThisFrame || Keyboard.current.numpad0Key.wasPressedThisFrame) return true; break;
                    case 1: if (Keyboard.current.digit1Key.wasPressedThisFrame || Keyboard.current.numpad1Key.wasPressedThisFrame) return true; break;
                    case 2: if (Keyboard.current.digit2Key.wasPressedThisFrame || Keyboard.current.numpad2Key.wasPressedThisFrame) return true; break;
                    case 3: if (Keyboard.current.digit3Key.wasPressedThisFrame || Keyboard.current.numpad3Key.wasPressedThisFrame) return true; break;
                    case 4: if (Keyboard.current.digit4Key.wasPressedThisFrame || Keyboard.current.numpad4Key.wasPressedThisFrame) return true; break;
                    case 5: if (Keyboard.current.digit5Key.wasPressedThisFrame || Keyboard.current.numpad5Key.wasPressedThisFrame) return true; break;
                    case 6: if (Keyboard.current.digit6Key.wasPressedThisFrame || Keyboard.current.numpad6Key.wasPressedThisFrame) return true; break;
                    case 7: if (Keyboard.current.digit7Key.wasPressedThisFrame || Keyboard.current.numpad7Key.wasPressedThisFrame) return true; break;
                    case 8: if (Keyboard.current.digit8Key.wasPressedThisFrame || Keyboard.current.numpad8Key.wasPressedThisFrame) return true; break;
                    case 9: if (Keyboard.current.digit9Key.wasPressedThisFrame || Keyboard.current.numpad9Key.wasPressedThisFrame) return true; break;
                }
            }
#endif
            switch (digit)
            {
                case 0: return Input.GetKeyDown(KeyCode.Alpha0) || Input.GetKeyDown(KeyCode.Keypad0);
                case 1: return Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1);
                case 2: return Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2);
                case 3: return Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3);
                case 4: return Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4);
                case 5: return Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5);
                case 6: return Input.GetKeyDown(KeyCode.Alpha6) || Input.GetKeyDown(KeyCode.Keypad6);
                case 7: return Input.GetKeyDown(KeyCode.Alpha7) || Input.GetKeyDown(KeyCode.Keypad7);
                case 8: return Input.GetKeyDown(KeyCode.Alpha8) || Input.GetKeyDown(KeyCode.Keypad8);
                case 9: return Input.GetKeyDown(KeyCode.Alpha9) || Input.GetKeyDown(KeyCode.Keypad9);
                default: return false;
            }
        }

        private void ShowToast(string message)
        {
            Debug.Log($"<color=lime>{message}</color>");
            if (toastText == null || toastGroup == null) return;
            toastText.text = message;
            if (toastCoroutine != null) StopCoroutine(toastCoroutine);
            toastCoroutine = StartCoroutine(ToastRoutine());
        }

        private IEnumerator ToastRoutine()
        {
            toastGroup.alpha = 1f;
            yield return new WaitForSecondsRealtime(2.8f);
            float t = 0f;
            while (t < 0.45f)
            {
                t += Time.unscaledDeltaTime;
                toastGroup.alpha = Mathf.Lerp(1f, 0f, t / 0.45f);
                yield return null;
            }
            toastGroup.alpha = 0f;
        }

        private void BuildToastUI()
        {
            GameObject cObj = new GameObject("GodKeys_Toast_Canvas");
            cObj.transform.SetParent(transform, false);
            toastCanvas = cObj.AddComponent<Canvas>();
            toastCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            toastCanvas.sortingOrder = 1100;

            CanvasScaler scaler = cObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            GameObject box = new GameObject("ToastBox", typeof(RectTransform));
            box.transform.SetParent(cObj.transform, false);
            toastGroup = box.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0f;
            toastGroup.interactable = false;
            toastGroup.blocksRaycasts = false;

            Image bg = box.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.06f, 0.10f, 0.90f);
            bg.raycastTarget = false;
            Outline ol = box.AddComponent<Outline>();
            ol.effectColor = new Color(0.92f, 0.78f, 0.42f, 0.78f);
            ol.effectDistance = new Vector2(2f, -2f);

            RectTransform rt = box.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -24f);
            rt.sizeDelta = new Vector2(820f, 48f);

            GameObject lblObj = new GameObject("Label", typeof(RectTransform));
            lblObj.transform.SetParent(box.transform, false);
            toastText = lblObj.AddComponent<Text>();
            toastText.font = LoadChineseFriendlyFont();
            toastText.fontSize = 20;
            toastText.fontStyle = FontStyle.Bold;
            toastText.color = new Color(1.0f, 0.92f, 0.62f, 1f);
            toastText.alignment = TextAnchor.MiddleCenter;
            toastText.raycastTarget = false;

            RectTransform lrt = lblObj.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(18f, 0f);
            lrt.offsetMax = new Vector2(-18f, 0f);
        }

        private static Font LoadChineseFriendlyFont()
        {
            try
            {
                Font osFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft JhengHei", "Microsoft YaHei", "PingFang TC", "Noto Sans TC", "Arial" },
                    20);
                if (osFont != null) return osFont;
            }
            catch { }
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
    }
}
