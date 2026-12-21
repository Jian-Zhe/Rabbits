using System;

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

    /// <summary>
    /// 集中管理本遊戲（自第一次通關後進入第二幕，直到第三幕結局）的所有劇情文本。
    /// </summary>
    public static class StoryContentData
    {
        public static readonly StoryPage[] Act2IntroPages = new[]
        {
            new StoryPage(
                "ACT II · 異常的重返",
                "回到出發前的那一刻",
                "月球上的機器發出低沉運轉聲，你按下確定鍵，讓所有兔子變回聰明的短尾兔，以為終於拯救了大家。\n\n" +
                "然而穿越傳送門回到家時，眼前的天空卻籠罩著一片暗沉的色調——\n" +
                "時間倒退回了出發之前，家人們身後依然拖著長長的尾巴。"
            ),
            new StoryPage(
                "ACT II · 孤立與決意",
                "無人理解的記憶",
                "你急切地向家人說起月球、機器與短尾兔的事，但他們只是露出困惑的神情，完全無法理解你的話。\n\n" +
                "不安與孤立感襲上心頭，世界彷彿被誰悄悄重置了。\n" +
                "即便帶著滿腹疑問，為了真正拯救家人，你仍握緊手中閃爍的書，再次離開家踏上旅程——\n" +
                "這一次，前方的傳送門碎裂成了漂浮在空中的殘片。"
            )
        };

        public static readonly StoryPage[] OldKingTruthPages = new[]
        {
            new StoryPage(
                "ACT II · 無限階梯的盡頭",
                "老國王現身",
                "發光的足跡在腳下首尾相連，一道蒼老的身影自光暈中浮現——那是比你更早抵達月球的老國王。\n\n" +
                "「你終於停下來看清腳下的軌跡了嗎？這座永遠走不到盡頭的階梯，正是所有長尾兔命運的縮影。」"
            ),
            new StoryPage(
                "ACT II · 虛擬世界的真相",
                "『Why we live?』",
                "「我最早發現，我們所處的這個世界其實是個虛擬世界。當消息傳回地球，聰明的短尾兔們全都震驚了。」\n\n" +
                "「有人陷入虛無，不斷追問『Why we live?』；有人徹底迷失、甚至走火入魔。讓大家知道真相，並沒有帶來幸福。」"
            ),
            new StoryPage(
                "ACT II · 輪迴的秘密",
                "長尾巴與重啟的遊戲",
                "「於是我修改了月球上的機器——讓大家變笨、在發現真相前就提早結束遊戲；變笨的副作用，就是尾巴變長。」\n\n" +
                "「遊戲開始、小兔子爬樓梯、成年兔子爬樓梯、生病兔子爬樓梯、死在樓梯上、遊戲結束、輪迴。\n" +
                "你在上一輪操作機器破關時，其實只是觸發了世界重新啟動。」"
            ),
            new StoryPage(
                "ACT II · 長出翅膀的兔子",
                "不願耽溺於虛假的幸福",
                "「小兔子爬樓梯、成年兔子爬樓梯……兔子長出翅膀，飛越樓梯。」\n\n" +
                "你緊緊握住手中仍微微閃爍的書。\n" +
                "你不願再耽溺於虛假的幸福，也不願讓家人永遠停留在沒有盡頭的石階上。\n\n" +
                "老國王的身影緩緩消散於寂靜之中，四周再度歸於沉暗……"
            )
        };

        public static readonly StoryPage ClearFinaleSummary = new StoryPage(
            "STAGE CLEAR · 新的輪迴",
            "以閃爍之書改造機器",
            "你縱身躍下無限階梯中央的空洞，穿越漫天星河與宇宙微光，最終一切歸於沉靜的漆黑。\n\n" +
            "在機器核心之前，你舉起手中閃爍的書，將它深深插進月球機器——\n" +
            "耀眼的光芒迸發而出。輪迴並未終止，卻不再是令人絕望的牢籠，而是得以自由選擇、細細享受的嶄新循環。\n\n" +
            "【 遊戲結束 · 輪迴即將重啟 】"
        );

        public static readonly StoryPage[] Act3KingEndingPages = new[]
        {
            new StoryPage(
                "ACT III · 角色體驗：國王",
                "戴上王冠",
                "你在新一輪的輪迴裡選擇了「國王」。\n\n" +
                "你戴上王冠走上高台，望向台下重新睜開雙眼、找回清醒的短尾兔們，深吸一口氣，開始了演講。"
            ),
            new StoryPage(
                "ACT III · 國王的演講",
                "『這個世界是虛擬的，但是……』",
                "你的聲音迴盪在整片天空之下。\n\n" +
                "即使世界是虛擬的，即使一切終將在輪迴中重啟——\n" +
                "這一次，大家都能在輪迴裡選擇不同的角色、盡情享受每一次體驗。\n" +
                "後半句的答案，留給每一個聆聽的生命自己去思索。",
                true
            ),
            new StoryPage(
                "ACT III · 尾聲",
                "草原上的奔跑",
                "畫面轉向陽光灑落的寬廣草原。一群兔子在微風裡肆意奔跑、追逐著彼此的身影。\n\n" +
                "你奮力衝向終點，卻還是輸給了大家。你先是露出了不甘的表情——\n" +
                "但隨後望著身旁笑鬧的家人與夥伴，你的臉上馬上露出了燦爛的笑容。\n" +
                "在輪迴之中盡情奔跑與感受本身，就是這趟旅程最美的意義。\n\n" +
                "— The End —"
            )
        };

        public static readonly StoryPage[] Act3CitizenEndingPages = new[]
        {
            new StoryPage(
                "ACT III · 角色體驗：平民",
                "在輪迴裡享受平凡",
                "你在新一輪的輪迴裡選擇了「平民」，以一隻普通兔子的身分回到家人身旁。\n\n" +
                "輪迴仍在溫柔地運轉，但這一次不再有被迫蒙蔽與早逝的宿命。\n" +
                "無論選擇哪一種角色，只要能並肩奔跑在草原的微風裡，每一輪的體驗都無比真實而珍貴。\n\n" +
                "— The End —"
            )
        };
    }
}
