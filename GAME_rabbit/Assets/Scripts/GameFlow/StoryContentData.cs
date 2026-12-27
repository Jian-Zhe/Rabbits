using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace MiniProject.GameFlow
{
    [Serializable]
    public struct StoryPage
    {
        public string chapterTag;
        public string title;
        public string body;
        public bool emphasizeHeadline;

        public StoryPage(string chapterTag, string title, string body, bool emphasizeHeadline = false)
        {
            this.chapterTag = chapterTag;
            this.title = title;
            this.body = body;
            this.emphasizeHeadline = emphasizeHeadline;
        }
    }

    [Serializable]
    public struct VillageDialogueReply
    {
        public string speaker;
        public string reply;

        public VillageDialogueReply(string speaker, string reply)
        {
            this.speaker = speaker;
            this.reply = reply;
        }
    }

    [Serializable]
    public class StoryTextsDocument
    {
        // 小島生病的家人對話 & 老國王附近掉落的古籍
        public string[] familySickPreLevel1Questions;
        public VillageDialogueReply[] familySickPreLevel1Replies;
        public string[] familySickPreLevel2Questions;
        public VillageDialogueReply[] familySickPreLevel2Replies;
        public StoryPage[] ancientBookPages;
        public StoryPage[] ancientBookLevel2ExtraPages;

        // 兔子王國（Level 1 之前）
        public string[] villagePreLevel1Questions;
        public VillageDialogueReply[] villagePreLevel1Replies;
        public string villagePreLevel1OldKingReply;

        // 兔子王國（Level 2 之前／短尾後）
        public string[] villagePreLevel2Questions;
        public VillageDialogueReply[] villagePreLevel2Replies;
        public string villagePreLevel2OldKingReply;

        // Level 2-1 開場 & 隱藏結局（高牆裂縫破壞時間循環）
        public StoryPage[] act2IntroPages;
        public StoryPage[] hiddenBreakLoopPages;

        // Level 2-2 符文石碑、胡蘿蔔繞圈獨白、老國王真相、跳下空洞通關結算
        public StoryPage runeStoneInscription;
        public StoryPage altarAct2RuneStoneInscription;
        public string carrotRevisitMonologue;
        public StoryPage[] oldKingTruthPages;
        public StoryPage level2ClearSummary;

        // 創世祭壇（渾天儀）提醒與走出拱門的三段結局獨白
        public string altarForgotShortTailPrompt;
        public string altarAct2WalkThroughConfirmPrompt;
        public string[] altarAct1EpilogueLines;
        public string[] altarAct2RingInsertedEpilogueLines;
        public string[] altarAct2NoRingEpilogueLines;

        // 第三幕結局與國王模式提示
        public StoryPage[] act3KingEndingPages;
        public StoryPage[] act3CitizenEndingPages;
        public string kingModeNotReadyTitle;
        public string kingModeNotReadyBody;
    }

    /// <summary>
    /// 全遊戲統一劇情文本讀取中心：
    /// 全部文字集中於 Assets/Resources/StoryTexts.json。
    /// - 在 Unity Editor 內每次 Play 皆直接從磁碟讀取 StoryTexts.json（修改儲存後直接按 Play 立刻生效！）
    /// - 打包後優先檢查 StreamingAssets/StoryTexts.json，否則自動載入內嵌的 Resources/StoryTexts.json。
    /// </summary>
    public static class StoryContentData
    {
        private static StoryTextsDocument s_doc;
        private static bool s_loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            s_doc = null;
            s_loaded = false;
        }

        public static void Reload()
        {
            s_doc = null;
            s_loaded = false;
            EnsureLoaded();
        }

        private static StoryTextsDocument Doc
        {
            get
            {
                EnsureLoaded();
                return s_doc;
            }
        }

        private static void EnsureLoaded()
        {
            if (s_loaded && s_doc != null) return;
            s_loaded = true;

            string json = null;

#if UNITY_EDITOR
            string editorPath = Path.Combine(Application.dataPath, "Resources", "StoryTexts.json");
            if (File.Exists(editorPath))
            {
                try
                {
                    json = File.ReadAllText(editorPath, Encoding.UTF8);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[StoryContentData] 無法直接讀取 {editorPath}: {ex.Message}");
                }
            }
#else
            string externalPath = Path.Combine(Application.streamingAssetsPath, "StoryTexts.json");
            if (File.Exists(externalPath))
            {
                try
                {
                    json = File.ReadAllText(externalPath, Encoding.UTF8);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[StoryContentData] 無法讀取外部 {externalPath}: {ex.Message}");
                }
            }
#endif

            if (string.IsNullOrEmpty(json))
            {
                TextAsset ta = Resources.Load<TextAsset>("StoryTexts");
                if (ta != null) json = ta.text;
            }

            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    s_doc = JsonUtility.FromJson<StoryTextsDocument>(json);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[StoryContentData] 解析 StoryTexts.json 失敗（請檢查 JSON 引號或逗號格式）: {ex.Message}");
                }
            }

            if (s_doc == null)
            {
                Debug.LogWarning("[StoryContentData] 找不到或無法解析 Assets/Resources/StoryTexts.json，改用內建預設文字。");
                s_doc = new StoryTextsDocument();
            }
        }

        // ---- 小島生病的家人 & 古籍 ----
        public static string[] FamilySickPreLevel1Questions =>
            (Doc.familySickPreLevel1Questions != null && Doc.familySickPreLevel1Questions.Length > 0)
                ? Doc.familySickPreLevel1Questions
                : new[] { "「你們現在還好嗎？」" };

        public static VillageDialogueReply[] FamilySickPreLevel1Replies =>
            (Doc.familySickPreLevel1Replies != null && Doc.familySickPreLevel1Replies.Length > 0)
                ? Doc.familySickPreLevel1Replies
                : new[] { new VillageDialogueReply("生病的家人兔", "「咳、咳……別太擔心我……」") };

        public static string[] FamilySickPreLevel2Questions =>
            (Doc.familySickPreLevel2Questions != null && Doc.familySickPreLevel2Questions.Length > 0)
                ? Doc.familySickPreLevel2Questions
                : new[] { "「你們怎麼還在生病……？」" };

        public static VillageDialogueReply[] FamilySickPreLevel2Replies =>
            (Doc.familySickPreLevel2Replies != null && Doc.familySickPreLevel2Replies.Length > 0)
                ? Doc.familySickPreLevel2Replies
                : new[] { new VillageDialogueReply("生病的家人兔", "「咳……感覺什麼都沒變……」") };

        public static StoryPage[] AncientBookPages =>
            (Doc.ancientBookPages != null && Doc.ancientBookPages.Length > 0)
                ? Doc.ancientBookPages
                : new[] { new StoryPage("古籍殘頁", "被遺忘的短尾時代", "從前的兔子尾巴更短、壽命也更長。") };

        public static StoryPage[] AncientBookLevel2ExtraPages =>
            (Doc.ancientBookLevel2ExtraPages != null && Doc.ancientBookLevel2ExtraPages.Length > 0)
                ? Doc.ancientBookLevel2ExtraPages
                : Array.Empty<StoryPage>();

        public static StoryPage[] GetAncientBookPages(bool includeLevel2Extra)
        {
            StoryPage[] basePages = AncientBookPages;
            if (!includeLevel2Extra) return basePages;

            StoryPage[] extra = AncientBookLevel2ExtraPages;
            if (extra == null || extra.Length == 0) return basePages;

            StoryPage[] combined = new StoryPage[basePages.Length + extra.Length];
            Array.Copy(basePages, 0, combined, 0, basePages.Length);
            Array.Copy(extra, 0, combined, basePages.Length, extra.Length);
            return combined;
        }

        // ---- 兔子王國對話 ----
        public static string[] VillagePreLevel1Questions =>
            (Doc.villagePreLevel1Questions != null && Doc.villagePreLevel1Questions.Length > 0)
                ? Doc.villagePreLevel1Questions
                : new[] { "「你好！請問廣場中央那道光芒是什麼？」" };

        public static VillageDialogueReply[] VillagePreLevel1Replies =>
            (Doc.villagePreLevel1Replies != null && Doc.villagePreLevel1Replies.Length > 0)
                ? Doc.villagePreLevel1Replies
                : new[] { new VillageDialogueReply("路邊的兔子", "「歡迎來到兔子王國！」") };

        public static string VillagePreLevel1OldKingReply =>
            !string.IsNullOrEmpty(Doc.villagePreLevel1OldKingReply)
                ? Doc.villagePreLevel1OldKingReply
                : "「眼前這座傳送門會帶你踏上旅程的第一步。」";

        public static string[] VillagePreLevel2Questions =>
            (Doc.villagePreLevel2Questions != null && Doc.villagePreLevel2Questions.Length > 0)
                ? Doc.villagePreLevel2Questions
                : new[] { "「等等……你們怎麼都還是長尾巴？」" };

        public static VillageDialogueReply[] VillagePreLevel2Replies =>
            (Doc.villagePreLevel2Replies != null && Doc.villagePreLevel2Replies.Length > 0)
                ? Doc.villagePreLevel2Replies
                : new[] { new VillageDialogueReply("路邊的兔子", "「兔子一直以來不都是長尾巴嗎？」") };

        public static string VillagePreLevel2OldKingReply =>
            !string.IsNullOrEmpty(Doc.villagePreLevel2OldKingReply)
                ? Doc.villagePreLevel2OldKingReply
                : "「對這裡的大家而言，『一直以來都是這樣』才是最安穩的日常。」";

        // ---- Level 2-1 & Level 2-2 劇情 ----
        public static StoryPage[] Act2IntroPages =>
            (Doc.act2IntroPages != null && Doc.act2IntroPages.Length > 0)
                ? Doc.act2IntroPages
                : new[] { new StoryPage("ACT II", "回到出發前的那一刻", "前方的傳送門碎裂成了漂浮在空中的殘片。") };

        public static StoryPage[] HiddenBreakLoopPages =>
            (Doc.hiddenBreakLoopPages != null && Doc.hiddenBreakLoopPages.Length > 0)
                ? Doc.hiddenBreakLoopPages
                : new[] { new StoryPage("HIDDEN ENDING", "被破壞的時間循環", "時間循環已被徹底破壞——這個虛擬的世界，再也無法重啟。", true) };

        public static StoryPage RuneStoneInscription =>
            !string.IsNullOrEmpty(Doc.runeStoneInscription.body)
                ? Doc.runeStoneInscription
                : new StoryPage("RUNE STONE · 符文石碑", "刻於石碑上的話語", "物理將對深信它的實體生效，\n除非已經深知——一切不曾真正存在。");

        public static StoryPage AltarAct2RuneStoneInscription =>
            !string.IsNullOrEmpty(Doc.altarAct2RuneStoneInscription.body)
                ? Doc.altarAct2RuneStoneInscription
                : new StoryPage("石碑", "刻於石碑上的話語", "從沒有路的地方來到這裡\n也得從沒有路的地方離開");

        public static string CarrotRevisitMonologue =>
            !string.IsNullOrEmpty(Doc.carrotRevisitMonologue)
                ? Doc.carrotRevisitMonologue
                : "「……為什麼你在這裡？」";

        public static StoryPage[] OldKingTruthPages =>
            (Doc.oldKingTruthPages != null && Doc.oldKingTruthPages.Length > 0)
                ? Doc.oldKingTruthPages
                : new[] { new StoryPage("ACT II", "老國王現身", "「這個世界其實是個虛擬世界。」") };

        public static StoryPage ClearFinaleSummary =>
            !string.IsNullOrEmpty(Doc.level2ClearSummary.body)
                ? Doc.level2ClearSummary
                : new StoryPage("STAGE CLEAR", "以閃爍之書改造機器", "【 遊戲結束 · 輪迴即將重啟 】");

        // ---- 創世祭壇／渾天儀提醒與結局獨白 ----
        public static string AltarForgotShortTailPrompt =>
            !string.IsNullOrEmpty(Doc.altarForgotShortTailPrompt)
                ? Doc.altarForgotShortTailPrompt
                : "「我是不是忘記什麼了？」";

        public static string AltarAct2WalkThroughConfirmPrompt =>
            !string.IsNullOrEmpty(Doc.altarAct2WalkThroughConfirmPrompt)
                ? Doc.altarAct2WalkThroughConfirmPrompt
                : "「我真的要繼續往牆壁走嗎？」";

        public static string[] AltarAct1EpilogueLines =>
            (Doc.altarAct1EpilogueLines != null && Doc.altarAct1EpilogueLines.Length > 0)
                ? Doc.altarAct1EpilogueLines
                : new[] { "回到起點吧，\n去看看你親手改變後的世界。" };

        public static string[] AltarAct2RingInsertedEpilogueLines =>
            (Doc.altarAct2RingInsertedEpilogueLines != null && Doc.altarAct2RingInsertedEpilogueLines.Length > 0)
                ? Doc.altarAct2RingInsertedEpilogueLines
                : new[] { "回到起點，以全新的視角再次踏入這場遊戲，\n由你親手改寫國王與這個世界的結局。" };

        public static string[] AltarAct2NoRingEpilogueLines =>
            (Doc.altarAct2NoRingEpilogueLines != null && Doc.altarAct2NoRingEpilogueLines.Length > 0)
                ? Doc.altarAct2NoRingEpilogueLines
                : new[] { "你沒有拾起成為國王的宿命，\n而是以自由之身，在這片虛擬世界裡親手創造屬於你的結局。" };

        // ---- 第三幕結局 & 國王模式彈窗 ----
        public static StoryPage[] Act3KingEndingPages =>
            (Doc.act3KingEndingPages != null && Doc.act3KingEndingPages.Length > 0)
                ? Doc.act3KingEndingPages
                : new[] { new StoryPage("ACT III", "戴上王冠", "— The End —") };

        public static StoryPage[] Act3CitizenEndingPages =>
            (Doc.act3CitizenEndingPages != null && Doc.act3CitizenEndingPages.Length > 0)
                ? Doc.act3CitizenEndingPages
                : new[] { new StoryPage("ACT III", "在輪迴裡享受平凡", "— The End —") };

        public static string KingModeNotReadyTitle =>
            !string.IsNullOrEmpty(Doc.kingModeNotReadyTitle)
                ? Doc.kingModeNotReadyTitle
                : "以 國 王 角 色 遊 玩";

        public static string KingModeNotReadyBody =>
            !string.IsNullOrEmpty(Doc.kingModeNotReadyBody)
                ? Doc.kingModeNotReadyBody
                : "此 模 式 尚 未 開 放";
    }
}
