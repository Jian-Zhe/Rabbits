# 《How the Rabbit Lost Its Long Tail》系統設計與系統架構技術報告

> **專案名稱**：GAME_rabbit — *How the Rabbit Lost Its Long Tail*  
> **開發引擎**：Unity 6 (`6000.6.3f1`)  
> **渲染管線**：Universal Render Pipeline (`URP 17.6.0`)  
> **程式語言與規模**：C#，共 92 支自訂腳本、39,041 行程式碼，搭配自訂 HLSL Shader 與 JSON 敘事資料檔  
> **場景總數**：10 個 Build Scene（涵蓋標題畫面、樞紐村莊、動作戰鬥、Boss 競技場、創世祭壇、非歐幾里得解謎與三段過場結局）  
> **文件日期**：2026 年 12 月 27 日

---

## 目錄

1. [專案概述與核心理念](#第-1-章專案概述與核心理念)
2. [整體系統架構](#第-2-章整體系統架構)
3. [遊戲流程控制與狀態管理系統](#第-3-章遊戲流程控制與狀態管理系統)
4. [兔子王國樞紐系統設計](#第-4-章兔子王國樞紐系統設計)
5. [第一幕動作戰鬥與關卡系統設計](#第-5-章第一幕動作戰鬥與關卡系統設計)
6. [第二幕非歐幾里得空間與解謎系統設計](#第-6-章第二幕非歐幾里得空間與解謎系統設計)
7. [創世祭壇與渾天儀世界規則操控系統](#第-7-章創世祭壇與渾天儀世界規則操控系統)
8. [多線結局、電影級過場導演與隱藏結局系統](#第-8-章多線結局電影級過場導演與隱藏結局系統)
9. [使用者介面、小地圖與視覺設計系統](#第-9-章使用者介面小地圖與視覺設計系統)
10. [音訊架構、空間音效與氛圍渲染系統](#第-10-章音訊架構空間音效與氛圍渲染系統)
11. [編輯器自動化管線與開發工具鏈](#第-11-章編輯器自動化管線與開發工具鏈)
12. [系統效能最佳化、品質驗證與未來擴展規劃](#第-12-章系統效能最佳化品質驗證與未來擴展規劃)

---

<div style="page-break-after: always;"></div>

## 第 1 章：專案概述與核心理念

### 1.1 專案背景與敘事核心

《How the Rabbit Lost Its Long Tail》是一款以 Unity 6 與 URP 打造的 3D 敘事導向動作解謎冒險遊戲。故事圍繞著「兔子王國」中一場突如其來的集體衰弱展開：主角是一隻長著長尾巴的兔子，為了拯救小島上日漸虛弱的家人，它在老國王身旁偶然發現一本古老殘頁，得知遙遠過去的兔子其實擁有短小靈巧的尾巴與長久的壽命。為了尋找改變兔子身體規則的根源，主角踏上穿越傳送門的旅程。

遊戲的敘事張力建立於「元敘事」與「時間循環」的結構翻轉之上。當玩家在第一幕歷經動作戰鬥與 Boss 戰，終於抵達創世祭壇並透過渾天儀將尾巴長度參數調短後，滿懷希望回到村莊，卻震驚地發現世界已經重啟——家人依舊生病，居民仍拖著長尾，無人記得剛剛發生的改變。這股違和感將玩家引導至第二幕的非歐幾里得迷宮，在破碎的透視傳送門與無盡向上的潘洛斯階梯之間，逐步揭開老國王深藏的真相：整個兔子王國其實是一個會不斷重啟的虛擬世界，老國王當年因過早揭露真相導致族群陷入虛無與崩潰，才被迫縮短眾人壽命並透過長尾參數限制居民的探索年限。最終，玩家必須在「打破循環」、「以平民身分珍惜當下」或「戴上王冠開啟全新輪迴體驗」之間走出屬於自己的答案。

![圖 1-1：《How the Rabbit Lost Its Long Tail》主視覺與標題畫面背景](Report_Images/01_圖1-1_TitleScene主視覺.jpg)

*圖 1-1：TitleScene 採用的全螢幕主視覺原畫 `title_image_01.jpg`，呈現長尾主角兔手持古籍、在符文懸崖上與滿月下的老國王對望的核心意象。*

### 1.2 核心遊玩迴圈與跨類型融合

本專案在系統設計上刻意打破單一玩法的框架，將三種截然不同的 3D 互動體驗無縫編織於同一條主線流程中：

| 遊玩階段 | 核心類型 | 代表場景 | 核心機制與系統模組 |
| :--- | :--- | :--- | :--- |
| 樞紐探索階段 | 敘事互動與載具航行 | `RabbitKingdom_Night` | NPC 動態對話、古籍翻閱、木船水域駕駛、雙階段傳送門路由 |
| 第一幕試煉 | 第三人稱動作與彈幕閃避 | `Level1_Main`、`BossArena` | `Rigidbody` 衝刺無敵幀、突進攻擊、子彈時間、四種彈幕生成、弱點破牆 |
| 第二幕解謎 | 第一人稱視覺錯覺與空間悖論 | `BrokenPortalScene`、`InfiniteStairsScene` | 透視對齊傳送門、潘洛斯無縫傳送、紅蘿蔔標記與內圈閉合、中央深淵墜落 |
| 規則改寫階段 | 物理直覺式世界參數操控 | `AltarSanctuary` | 渾天儀四環凝視旋轉、即時 `BlendShape` 尾巴變形、隱藏圓環裝嵌 |
| 結局與隱藏分支 | 電影級實時過場與破壁演出 | `Ending_OldKing_Cutscene`、`Ending_KingSpeech_Cutscene`、`Ending_MeadowRace_Cutscene` | 多幕式運鏡導演、骨骼程序化表情、48 片 3D 玻璃碎裂隱藏結局 |

### 1.3 技術堆疊與套件相依

本專案建構於 Unity `6000.6.3f1`，在 `Packages/manifest.json` 中整合了以下核心模組與第三方工具鏈：

- **渲染與視覺**：`com.unity.render-pipelines.universal` (`17.6.0`) 提供前向渲染管線、Global Volume 後處理、HDR Emission 與自訂 HLSL Shader 支援。
- **輸入處理**：`com.unity.inputsystem` (`1.20.0`) 與 `ENABLE_INPUT_SYSTEM` 編譯條件整合，支援鍵鼠即時精準操控與 UI 事件系統。
- **場景導航與演出**：`com.unity.ai.navigation` (`2.0.14`)、`com.unity.timeline` (`6.6.0`)、`com.unity.ugui` (`2.6.0`)。
- **資產整合與開發輔助**：`com.unity.formats.fbx` (`5.1.7`) 用於 Blender 至 Unity 的模型與解答相機匯入；`com.coplaydev.unity-mcp` 用於編輯器自動化檢視與開發協作。

---

<div style="page-break-after: always;"></div>

## 第 2 章：整體系統架構

### 2.1 分層架構設計

為了同時支撐 39,041 行程式碼的龐大規模與跨類型玩法的高內聚低耦合，整個專案在軟體架構上分為五個邏輯層次：

1. **Persistence & Data Layer**：負責跨場景進度保存、世界參數記憶、三欄位 JSON 存檔與外部化中文劇本讀取，由 `GameProgressState`、`GameSaveSystem` 與 `StoryContentData` 組成。
2. **Core Flow & Bootstrap Layer**：負責場景生命週期管理、跨場景狀態轉移與自動啟動注入。透過 `[RuntimeInitializeOnLoadMethod]` 機制，確保 `GameFlowManager`、`UnifiedLevelUiManager` 與 `GameMinimapController` 在對應場景載入後自動就緒，降低場景設定遺漏風險。
3. **Gameplay Systems Layer**：依玩法領域切分為六個獨立子系統——Player、Level1 Action & Boss、Portals & PortalPuzzle、Village、Altar 與 Cutscene，各子系統透過明確的 C# Event 與公開介面溝通。
4. **Presentation & Feedback Layer**：涵蓋極簡 HUD、統一黑曜藍金風格選單、正交即時小地圖、3D 玻璃碎裂特效、動態霧效控制與跨場景 BGM 殘響系統。
5. **Editor Automation Layer**：包含 11 支 Editor 建構與資源整理工具，能以程式碼重現複雜場景佈局、動畫狀態機與音效配置。

```mermaid
flowchart TB
    subgraph L5["Editor Automation Layer"]
        ED1["AltarAndFlowBuilder"]
        ED2["MergeAndRabbitKingdomBuilder"]
        ED3["EndingCutsceneBuilder"]
        ED4["HeroRabbitStrafeAnimatorBuilder"]
        ED5["OrganizeAndSyncAudioTool"]
    end

    subgraph L4["Presentation & Feedback Layer"]
        UI1["UnifiedLevelUiManager"]
        UI2["GameMinimapController"]
        UI3["ScreenShatterEffect"]
        AU1["LevelBgmPlayer"]
        FX1["LevelFogController / URP Shader"]
    end

    subgraph L3["Gameplay Systems Layer"]
        GP1["PlayerController / PlayerCubeMovement"]
        GP2["BossBulletEmitter / BossWeakpoint / TimeManager"]
        GP3["PerspectivePortalTestLogic / PenroseStairTeleporter"]
        GP4["CarrotMarkerSystem / PenroseFootprintPuzzle / PenroseVoidFinale"]
        GP5["RabbitKingdomFlowController / VillageBoatController"]
        GP6["ArmillarySphereController / EndingCutsceneDirector"]
    end

    subgraph L2["Core Flow & Bootstrap Layer"]
        CF1["TitleSceneController"]
        CF2["GameFlowManager"]
        CF3["GlobalFlowGodKeys"]
    end

    subgraph L1["Persistence & Data Layer"]
        DA1["GameProgressState (PlayerPrefs)"]
        DA2["GameSaveSystem (JSON Slots)"]
        DA3["StoryContentData (StoryTexts.json)"]
    end

    L5 -.->|產製與同步場景資源| L3
    L4 <--> L3
    L4 <--> L2
    L3 <--> L2
    L2 --> L1
    L3 --> L1
```

*圖 2-1：`GAME_rabbit` 五層式系統總架構圖。*

### 2.2 命名空間與程式碼模組分佈

專案程式碼集中於 `Assets/Scripts/` 與 `Assets/Level1/` 兩大目錄，並以 `MiniProject.*` 為核心命名空間進行模組隔離：

| 目錄路徑 | 命名空間 | 腳本數量 | 核心職責 |
| :--- | :--- | :---: | :--- |
| `Assets/Scripts/GameFlow` | `MiniProject.GameFlow` | 6 | 總流程控制、跨場景進度狀態、JSON 存檔、標題畫面與敘事資料載入 |
| `Assets/Scripts/Player` | `MiniProject.Player` | 5 | 第一與第三人稱主角控制、視覺動畫橋接、尾巴 `BlendShape` 變形與角色 VFX/SFX |
| `Assets/Scripts/Portals` | `MiniProject.Portals` | 11 | 潘洛斯無限階梯傳送、紅蘿蔔標記、足跡閉合解謎、中央深淵星際墜落與動態霧效 |
| `Assets/Scripts/PortalPuzzle` | Global / Editor | 4 | 破碎傳送門透視對齊判定、浮空平台生成與上下浮動控制 |
| `Assets/Scripts/Altar` | `MiniProject.Altar` | 3 | 創世祭壇互動、渾天儀四環操控與拱門離場觸發 |
| `Assets/Scripts/Village` | `MiniProject.Village` | 8 | 兔子王國樞紐進度路由、木船駕駛、NPC 行為、古籍與石碑互動、對話系統 |
| `Assets/Scripts/Cutscene` | `MiniProject.Cutscene` | 6 | 老國王真相過場、國王登台演講、草原賽跑結局、兔臉表情控制與過場演員 |
| `Assets/Scripts/UI` | `MiniProject.UI` | 3 | 統一關卡 UI 管理器、即時圓形小地圖、3D 玻璃碎裂隱藏結局演出 |
| `Assets/Scripts/Audio` | `MiniProject.Audio` | 4 | 跨場景 BGM 殘響播放、火把、鳥鳴與高牆漏風 3D 空間音效 |
| `Assets/Scripts/Decorations` | `MiniProject.Decorations` | 4 | 地城火把閃爍、浮空運動、旋轉物件與場景裝飾生成 |
| `Assets/Scripts/Flashback` | `MiniProject.Flashback` | 1 | 回憶階梯攝影機運鏡導演 |
| `Assets/Scripts/Editor` | Editor | 9 | 場景自動建構、動畫器建置與音訊同步工具 |
| `Assets/Level1` | Global / Editor | 28 | 第一幕動作角色控制、體力血量、子彈時間、彈幕與 Boss 機制、競技場生成 |

### 2.3 Build Scene 拓撲與跨場景轉場地圖

根據 `ProjectSettings/EditorBuildSettings.asset`，遊戲共註冊 10 個正式 Build Scene，彼此透過進度旗標形成「螺旋循環」而非純線性的場景拓撲：

| Build Index | 場景名稱 | 所屬幕次 | 核心角色控制模式 | 轉場條件與下一站 |
| :---: | :--- | :--- | :--- | :--- |
| 0 | `TitleScene` | 啟動入口 | 無（UI 游標） | 開始新遊戲或繼續遊戲進入 `RabbitKingdom_Night`；解鎖國王模式後可直通 `Ending_KingSpeech_Cutscene` |
| 1 | `BrokenPortalScene` | Act 2-1 | `PlayerController` | 對齊透視傳送門進入 `InfiniteStairsScene`；由高牆裂縫躍出觸發隱藏結局 |
| 2 | `Level1_Main` | Act 1-1 | `PlayerCubeMovement` | 穿越動作試煉並進入 `BossArena` |
| 3 | `BossArena` | Act 1-2 | `PlayerCubeMovement` | 擊破 Boss 弱點並通過圓柱中心傳送門進入 `AltarSanctuary` (Act 1 階段) |
| 4 | `AltarSanctuary` | Act 1 / Act 2 終點 | `PlayerController` | Act 1 調短尾巴後穿越拱門返回 `RabbitKingdom_Night`；Act 2 穿牆後解鎖結局與國王模式 |
| 5 | `RabbitKingdom_Night` | Hub 樞紐 | `PlayerController` + `VillageBoatController` | 依 `GameProgressState.TailSetToShort` 動態路由至 `Level1_Main` 或 `BrokenPortalScene` |
| 6 | `InfiniteStairsScene` | Act 2-2 | `PlayerController` | 紅蘿蔔重逢觸發 `Ending_OldKing_Cutscene`，返回後躍入中央深淵進入 `AltarSanctuary` (Act 2 階段) |
| 7 | `Ending_OldKing_Cutscene` | Act 2 真相過場 | 自動運鏡導演 | 播畢後透過 `MarkOldKingStoryPendingAfterCutscene` 返回 `InfiniteStairsScene` |
| 8 | `Ending_KingSpeech_Cutscene` | Act 3 結局前半 | 自動運鏡導演 | 播畢後自動銜接 `Ending_MeadowRace_Cutscene` |
| 9 | `Ending_MeadowRace_Cutscene` | Act 3 結局尾聲 | 自動運鏡導演 | 顯示 The End 後返回 `TitleScene` |

```mermaid
flowchart LR
    T["0: TitleScene"] -->|開始遊戲| RK1["5: RabbitKingdom_Night<br/>(Act 1 長尾初始)"]
    T -.->|KingModeUnlocked| KS["8: Ending_KingSpeech_Cutscene"]
    RK1 -->|中央傳送門| L1["2: Level1_Main"]
    L1 -->|通關傳送門| BA["3: BossArena"]
    BA -->|擊敗 Boss| AS1["4: AltarSanctuary<br/>(Act1_TailOnly)"]
    AS1 -->|修改尾巴並過拱門<br/>TailSetToShort=true| RK2["5: RabbitKingdom_Night<br/>(Act 2 重啟異常)"]
    RK2 -->|中央傳送門| BP["1: BrokenPortalScene"]
    BP -->|高牆裂縫躍出| HE["隱藏結局<br/>ScreenShatterEffect"]
    BP -->|透視對齊點擊| IS["6: InfiniteStairsScene"]
    IS <-->|紅蘿蔔重逢 / 還原座標| OK["7: Ending_OldKing_Cutscene"]
    IS -->|躍入中央深淵<br/>Level2Cleared=true| AS2["4: AltarSanctuary<br/>(Act2_WorldRules)"]
    AS2 -->|裝嵌國王圓環<br/>KingModeUnlocked=true| T
    KS --> MR["9: Ending_MeadowRace_Cutscene"]
    MR -->|The End| T
```

*圖 2-2：全遊戲 10 場景螺旋輪迴轉場拓撲圖。*

---

<div style="page-break-after: always;"></div>

## 第 3 章：遊戲流程控制與狀態管理系統

### 3.1 `GameFlowManager` 狀態機架構

`GameFlowManager`（共 2,758 行）是第二幕核心場景 `BrokenPortalScene` 與 `InfiniteStairsScene` 的總控中樞。其採用 `SceneRole.AutoDetect` 機制於 `Awake` 與 `Start` 階段自動辨識當前場景，並透過 `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]` 執行 `AutoBootstrapIfMissing`，即使開發者直接從單一場景按 Play 也能自動補建管理器。

其內部維護完整的 `GameState` 有限狀態機，確保輸入鎖定、滑鼠游標狀態、`Time.timeScale` 與各層 UI 面板始終保持互斥與一致：

```mermaid
stateDiagram-v2
    [*] --> MainMenu: 預設入口
    [*] --> PlayingLevel1: SkipMainMenuOnNextSceneLoad
    [*] --> PlayingLevel2: 進入 InfiniteStairsScene

    MainMenu --> StoryCutscene: 開始遊戲 / 第二幕開場
    StoryCutscene --> PlayingLevel1: 劇情頁播畢 (Act 2-1)
    StoryCutscene --> PlayingLevel2: 老國王真相播畢 (Act 2-2)

    PlayingLevel1 --> Paused: 按下 ESC
    PlayingLevel2 --> Paused: 按下 ESC
    Paused --> PlayingLevel1: 繼續遊戲
    Paused --> PlayingLevel2: 繼續遊戲

    PlayingLevel1 --> Dead: 墜落或死亡條件
    Dead --> PlayingLevel1: 重新開始 / 讀取存檔

    PlayingLevel1 --> PlayingLevel2: 透視傳送門轉場
    PlayingLevel2 --> VoidFinalePlaying: 解鎖後跳入中央空洞
    VoidFinalePlaying --> ClearScreen: 星際墜落淡黑完成
    ClearScreen --> Act3RoleSelect: 進入第三幕抉擇
    Act3RoleSelect --> Act3Ending: 選擇國王或平民
    Act3Ending --> [*]
```

*圖 3-1：`GameFlowManager` 內部 `GameState` 有限狀態機轉移圖。*

為了處理「跨場景轉場但保留上下文」的複雜需求，`GameFlowManager` 設計了一組靜態跨場旗標，並搭配 `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` 在 Enter Play Mode Options 停用 Domain Reload 時自動歸零，避免殘留狀態污染：

- `s_skipMenuOnNextLoad` 與 `s_skipIntroOnNextLoad`：讓從 `RabbitKingdom_Night` 或存檔載入進入 `BrokenPortalScene` 時能略過主選單或重複的開場劇情。
- `s_pendingOldKingStoryAfterCutscene` 與 `s_savedPosBeforeOldKingCutscene`：當玩家在 `InfiniteStairsScene` 觸發 `Ending_OldKing_Cutscene` 時，系統先精確記錄玩家座標、朝向與相機 Yaw / Pitch，待過場結束回到無限階梯後原位無縫淡入並銜接老國王真相文本。
- `s_pendingLoadData`：當玩家從存檔欄位讀取不同場景的存檔時，先暫存 `GameSaveData` 並觸發 `SceneManager.LoadScene`，新場景啟動後於 `Start` 立即還原座標與解謎旗標。

### 3.2 `GameProgressState` 跨場景世界參數持久化

不同於傳統只紀錄關卡進度的遊戲，本專案的核心機制之一是「在渾天儀修改的世界參數必須跨越場景生效並持久保存」。`GameProgressState` 以靜態屬性封裝 `PlayerPrefs`，將資料分為「敘事進度旗標」與「連續世界參數」兩大群組：

| 屬性名稱 | 型別 | 預設值 | 系統作用與跨場景影響 |
| :--- | :--- | :---: | :--- |
| `LastPlayedScene` | `string` | `""` | 記錄最近遊玩的可玩場景，供 `TitleScene` 顯示「繼續遊戲」 |
| `TailSetToShort` | `bool` | `false` | 當 `TailLength01 <= 0.35f` 時自動設為 `true`，驅動 `RabbitKingdom_Night` 進入 Act 2 異常狀態 |
| `TailLength01` | `float` | `1.0f` | 連續尾巴長度（1.0 長尾至 0.0 短尾），控制 `HeroRabbitTailMorphController` |
| `WorldSkyBrightness01` | `float` | `0.22f` | 控制祭壇與全域環境光照、天空亮度與霧色 |
| `WorldDecorLevel01` | `float` | `0.35f` | 控制祭壇三層階梯式植物、結晶與浮空光球裝飾顯現 |
| `WorldBgmVolume01` | `float` | `0.65f` | 即時同步祭壇與全域 BGM 音量增益 |
| `Level2Cleared` | `bool` | `false` | 第二幕無限階梯通關旗標，決定祭壇是否開放 `Act2_WorldRules` 與掉落國王圓環 |
| `KingRingInserted` | `bool` | `false` | 記錄散落於祭壇地面之小圓環是否已裝嵌至渾天儀 |
| `KingModeUnlocked` | `bool` | `false` | 解鎖標題畫面「以國王角色遊玩」入口，並切換主角為短尾狀態 |

### 3.3 `GameSaveSystem` 多欄位 JSON 存檔架構

除了 `PlayerPrefs` 全域進度外，`GameSaveSystem` 提供 3 個獨立手動存檔欄位（`MaxSlots = 3`），使用 `JsonUtility.ToJson(data, true)` 將 `GameSaveData` 序列化至 `Application.persistentDataPath/save_slot_{i}.json`。每一筆 `GameSaveData` 封裝版本號 `version`、場景名稱 `sceneName`、關卡編號 `levelNumber`、地點標籤 `locationLabel`、時間戳 `savedTimestamp`、玩家三維座標 `playerPosition`、視角 `playerYaw` / `cameraPitch` 以及足跡凝視進度 `hasGazedFootprints`。所有檔案 I/O 皆包裹於 `try-catch` 防錯區塊中，確保磁碟權限異常或損毀 JSON 不會導致遊戲崩潰。

### 3.4 `StoryContentData` 資料驅動敘事引擎

本專案將全遊戲所有對話、古籍殘頁、石碑銘文、獨白與多幕結局文案完全抽離程式碼，集中存放於 `Assets/Resources/StoryTexts.json`。`StoryContentData` 透過 `StoryTextsDocument` 結構進行反序列化，並定義 `StoryPage`（包含 `chapterTag`、`title`、`body`、`emphasizeHeadline`）與 `VillageDialogueReply`（包含 `speaker`、`reply`）兩種標準資料結構。

此設計帶來兩項關鍵優勢：
1. **即時熱更新工作流**：企劃或編劇修改 `StoryTexts.json` 並儲存後，在 Unity 按下 Play 即可即時生效，無須重新編譯 C# Assembly。
2. **結構化 UI 渲染**：`emphasizeHeadline` 布林旗標能直接通知 UI 層將關鍵台詞（例如「更短的尾巴，更長久的生命」或「這個世界是虛擬的，但是……」等核心命題）以金色高強調字體排版，維持視覺節奏一致。

---

<div style="page-break-after: always;"></div>

## 第 4 章：兔子王國樞紐系統設計

### 4.1 雙階段進度分流與敘事反差

`RabbitKingdom_Night` 扮演全遊戲的情感樞紐與敘事參照點。玩家在整個流程中會兩度造訪此場景，但系統透過 `RabbitKingdomFlowController` 讀取 `GameProgressState.TailSetToShort` 旗標，在不複製場景的前提下實現截然不同的敘事與路由狀態：

- **Act 1 階段（`TailSetToShort == false`）**：主角出生於東南小島（`smallIslandSpawnAnchor`），身旁是咳嗽虛弱的家人兔。玩家必須乘船渡湖前往中央島，與居民交談並撿起老國王身旁滑落的古籍，得知短尾時代的秘密，最後走入中央傳送門進入 `Level1_Main`。
- **Act 2 階段（`TailSetToShort == true`）**：玩家明明剛在創世祭壇調短了尾巴，但透過 `RequestFadeInFromBlack` 淡入回到東南小島時，系統強制維持長尾外觀（`ApplyMorphImmediate(1.0f)`）並將所有家人與村民對話切換至 `PreLevel2` 語料庫。村民對「短尾」一無所知，古籍末頁卻悄然多出一段新字跡（「重置過後什麼都沒有留下嗎？至少這本書上多了幾行字」），此時中央傳送門的目標已動態改寫為 `BrokenPortalScene`，驅動玩家展開第二幕真相追尋。

![圖 4-1：RabbitKingdom_Night 夜間竹廊與中央島傳送門入口](Report_Images/02_圖4-1_RabbitKingdom竹廊與傳送門.jpg)

*圖 4-1：`RabbitKingdom_Night` 中央島竹製長廊視角，遠端為散發紅橘光暈的古代石門傳送門，兩側配置夜間發光植物與火炬照明。*

![圖 4-2：RabbitKingdom_Night 中央島廣場與 NPC 探索視野](Report_Images/03_圖4-2_RabbitKingdom廣場與NPC.png)

*圖 4-2：中央島開闊廣場區域，包含長尾居民兔 NPC、岸邊停靠木船與祭典區域導引動線。*

### 4.2 `VillageBoatController` 水域航行與岸線碰撞系統

由於東南小島與中央島之間隔著寬廣的湖面，`VillageBoatController` 實作了獨立的木船載具控制系統，並透過靜態清單 `AllBoats` 供互動系統與小地圖追蹤：

1. **登船與下船鎖定切換**：玩家在 `boardMaxDistance`（5.4m）內按下 `E` 鍵登船時，系統設定 `PlayerController.MovementLocked = true`，凍結角色步行與重力，但保留自由滑鼠轉頭觀察湖景的能力；按下 `E` 下船時則以 `disembarkSearchMaxRadius`（8.2m）掃描周邊可行走陸地或碼頭，確保玩家不會卡入水中或地形內。
2. **船體水域與岸線防穿透**：移動前系統會在船頭、船尾與兩側取樣點（依據 `hullHalfLength = 2.05f`、`hullHalfWidth = 1.05f`）檢測水深 `minWaterDepth` 與實體障礙物，並使用預配置的 `Collider[24]` 陣列 `overlapBuffer` 執行 Non-Alloc 物理重疊查詢，避免船隻衝上陸地或產生每幀 GC Allocation。
3. **視覺浮動與尾波粒子**：航行期間結合 `bobAmplitude` 與 `bobFrequency` 計算水面起伏、轉向側傾 `currentRoll` 與船身俯仰 `currentPitch`，並於程式內動態生成尾波 `ParticleSystem` 與貼圖，增強夜間划船的沉浸感。

### 4.3 `VillageInteractionController` 與對話系統

村莊內的所有可互動實體（`VillageRabbitNpc`、`AncientBookInteractable`、`InteractiveStone`、`VillageBoatController`）皆由 `VillageInteractionController` 統一排程視線與距離優先權。對話系統 `VillageDialogueManager` 支援「玩家提問池隨機輪替 + NPC 專屬回覆」雙向呈現，並針對老國王配置專屬台詞 `villagePreLevel1OldKingReply` 與 `villagePreLevel2OldKingReply`。此外，系統提供 `RabbitKingdomWaterSurface` 控制湖面微光與水體游泳回退機制（透過 `PlayerController.SetSwimmingState` 降低水中移速並維持水面浮力），確保玩家即使不慎落水也能安全游回岸邊。

---

<div style="page-break-after: always;"></div>

## 第 5 章：第一幕動作戰鬥與關卡系統設計

### 5.1 第三人稱剛體動作控制（`PlayerCubeMovement`）

第一幕 `Level1_Main` 與 `BossArena` 強調高機動閃避與節奏明快的近戰突進，因此不同於第二幕的 `CharacterController`，此階段採用 `Rigidbody` 搭配 `CapsuleCollider` 的物理驅動控制器 `PlayerCubeMovement`（728 行）：

- **多段移速與手感調校**：基礎移動 `moveSpeed = 6f`，按住 Shift 進入跑步倍率 `1.6f`，空中移動控制係數為 `0.4f`。跳躍實作了進階重力曲線——下墜階段套用 `fallMultiplier = 1.5f`，提前放開跳躍鍵套用 `lowJumpMultiplier = 2.0f`，使跳躍拋物線俐落不飄浮。
- **衝刺與無敵幀機制**：按下 Space 觸發方向性衝刺（`dashSpeed = 16f`、`dashDuration = 0.2f`、`dashCooldown = 0.8f`），同步呼叫 `PlayerHealth` 開啟 `invincibilityDuration = 0.15f` 的無敵幀，讓玩家能穿過密集彈幕，並搭配 `dashTrailRenderer` 拖尾與衝刺音效強化反饋。
- **衝撞攻擊系統**：點擊滑鼠左鍵觸發高速突進（`attackDashSpeed = 22f`、`attackCooldown = 0.5f`），經短暫延遲 `hitboxDelay = 0.02f` 後啟動 `AttackHitbox` 持續 `0.35s`，對 `BossWeakpoint` 或 `TrainingDummy` 造成傷害。
- **場景地形互動**：搭配 `SlowFloorZone`（動態修改 `speedMultiplier` 並切換減速音效）、`JumpPadZone`（高空彈射）、`FallingHazardBlock` 與 `FallingBlockSpawner` 構成立體動作試煉。

![圖 5-1：Level1_Main 動作競技場與彈幕試煉實機畫面](Report_Images/04_圖5-1_Level1動作競技場.png)

*圖 5-1：`Level1_Main` 實機截圖，展示磚造掩體、紅色減速區、綠色彈跳區、高空浮動平台與多組眼球型 `BossBulletEmitter`。*

### 5.2 子彈時間與 URP 後處理管線（`TimeManager`）

為提升玩家面對高密度彈幕時的操作上限與戲劇張力，`TimeManager` 實作了受精力條 `PlayerStamina` 約束的子彈時間系統：

1. **平滑時間縮放與物理同步**：按住滑鼠右鍵且精力充足時，系統將 `Time.timeScale` 平滑插值至 `slowTimeScale = 0.25f`，並等比例調整 `Time.fixedDeltaTime = defaultFixedDeltaTime * Time.timeScale`，確保慢動作期間物理運動不產生抖動。
2. **動態 URP Global Volume 建構**：`TimeManager` 於 `Awake` 階段在執行期動態建立 `Volume`（`priority = 50f`）與 `ScriptableObject.CreateInstance<VolumeProfile>()`，並注入三項 URP 後處理覆寫：
   - `Vignette`（`intensity = 0.45f`）：收縮周邊視野聚焦中央。
   - `ChromaticAberration`（`intensity = 0.65f`）：製造時空扭曲色散感。
   - `ColorAdjustments`（冷藍濾鏡 `slowMoTintColor` 與飽和度 `-35f`）：視覺上即時區分時間減緩狀態。
3. **不失真音訊與暫停互斥**：心跳循環音效 `heartbeatSource` 與啟動音效透過 `ignoreTimeScale` 維持原速播放；當 `UnifiedLevelUiManager.IsOverlayOpen` 為 `true` 時，`TimeManager` 主動讓出 `Time.timeScale` 控制權，防止暫停解除時誤覆寫時間倍率。

### 5.3 彈幕生成演算法與 Boss 戰機制

`BossBulletEmitter` 負責驅動場地內的眼球敵人與 Boss 本體，支援四種數學參數化的 `AttackPattern`：

| 彈幕模式 | 核心數學邏輯與參數配置 | 戰術應對設計 |
| :--- | :--- | :--- |
| `HorizontalWall` | 沿發射者右軸等距排列 `wallBulletCount = 5` 枚子彈，間距 `2.0m`、速度 `10f` | 迫使玩家利用跳躍或無敵幀衝刺正面突破 |
| `FanSpread` | 在總張角 `fanTotalAngle = 60°` 內均勻分佈 `7` 枚扇形散彈，速度 `11f` | 考驗中距離走位穿縫能力 |
| `SineWave` | 以間隔 `0.08s` 連續發射 `15` 枚子彈，偏角隨正弦函數於 `±40°` 擺盪 | 製造連續壓迫，引導玩家開啟子彈時間 |
| `ExpandingConeRing` | 分 `3` 圈發射，每圈子彈由 `12` 枚遞增 `4` 枚、傾角遞增 `10°`，並套用垂直扁平比 `coneFlattenRatio = 0.35f` | 形成立體壓迫彈幕環，需結合掩體與垂直跳躍閃避 |

在 `BossArena` 中，Boss 受到多面 `BarrierWall` 保護，每面防護牆綁定一個持續以正弦波呼吸閃爍紅光的 `BossWeakpoint`（`maxHealth = 30f`）。玩家擊破弱點後呼叫 `parentBarrier.BreakBarrier()` 瓦解防護牆。當 Boss 徹底被擊敗時，`PostBossArenaEvent` 接管鏡頭並執行電影級過場：清除半徑 `41.5m` 內的臨時掩體（保留受保護名單中的地板與出生點），從場中央動態升起高 `20m`、由 `48` 段網格構成的巨型圓柱塔，並在三個不同高度層（`1.0m`、`3.5m`、`6.5m`）啟動正逆交錯高速旋轉的 `SpinningFan`（速度分別為 `140°/s`、`-180°/s`、`220°/s`），最後於圓柱中心顯露通往 `AltarSanctuary` 的傳送門。

---

<div style="page-break-after: always;"></div>

## 第 6 章：第二幕非歐幾里得空間與解謎系統設計

第二幕是本專案最具技術特色與原創性的章節，包含 `BrokenPortalScene`（Act 2-1）與 `InfiniteStairsScene`（Act 2-2）兩大空間悖論關卡。

### 6.1 透視對齊傳送門解謎（`PerspectivePortalTestLogic`）

在 `BrokenPortalScene` 中，地城中央的傳送門呈現破碎漂浮的碎片狀態，唯有當玩家跳上特定高度的浮空平台並移動至唯一正確的觀察視角時，碎片才會在透視投影下拼合為完整的傳送門環。

![圖 6-1：BrokenPortalScene 迷霧地城與浮空平台全景](Report_Images/05_圖6-1_BrokenPortal迷霧地城全景.png)

*圖 6-1：`BrokenPortalScene` 內部全景，白霧籠罩多層高低錯落的浮空石台、燃燒火把與中央破碎的綠色傳送門碎片。*

`PerspectivePortalTestLogic` 的核心演算法如下：
1. **Blender 解答相機座標鎖定**：美術於 Blender 建立視覺錯覺碎片時一併匯出解答相機 `solvedViewTarget`。腳本於 `Awake` 執行 `DisableImportedReferenceCameras()` 停用匯入的 `Camera` 與 `AudioListener` 防止搶奪渲染，同時將其世界座標與旋轉快取為 `fixedSolvedWorldPos` 與 `fixedSolvedWorldRot`。
2. **雙門檻連續對齊度計算**：每幀計算玩家主相機與目標點之間的歐氏距離 $d$ 與視線夾角 $\theta$。系統設定核心完全對齊門檻（`maxDistanceThreshold = 1.0f`、`maxAngleThreshold = 3.0°`）以及外圍漸進淡入倍率 `outerToleranceMultiplier = 2.0f`。當玩家進入外圍容許區時，`alignmentProgress` 從 `0` 平滑過渡至 `1`，動態驅動中央傳送門的 HDR `_EmissionColor`（最高強度 `3.5f`）與尺寸縮放（由 `minFXScale` 展開至 `maxFXScale`）。
3. **首次對齊震動與黑屏轉場**：首次達成完全對齊時觸發單次 `Camera Shake`（`0.4s`、幅度 `0.08f`）與 `OnFirstTimeAligned` 事件；玩家點擊滑鼠左鍵後執行三段式淡入黑屏（`0.8s` 淡黑 → `0.25s` 停留 → 載入 `InfiniteStairsScene`）。

![圖 6-2：透視視角完全對齊後亮起的傳送門核心](Report_Images/06_圖6-2_BrokenPortal透視對齊成功.png)

*圖 6-2：玩家抵達正確浮空平台並對準角度後，破碎門框於視角中完整閉合，中央湧現高發光能量漩渦。*

此外，地城中也配置了基於幾何投影的視覺錯覺驗證裝置（如圖 6-3 的不可能三角投影），透過特定光源角度與折線幾何體在石磚地面投射出視覺矛盾的陰影，作為引導玩家思考「表象與空間真實性」的環境敘事線索。

![圖 6-3：地城內的視覺錯覺幾何體與地面投影](Report_Images/07_圖6-3_視覺錯覺幾何體投影.png)

*圖 6-3：空間中斷裂的幾何折線於火光照耀下在地面投射出完整的三角形結構，呼應本關卡的透視錯覺主題。*

### 6.2 潘洛斯無限階梯無縫傳送（`PenroseStairTeleporter` 與 `SeamlessPortal`）

在 `InfiniteStairsScene` 中，玩家沿著四邊環狀石梯不斷向上爬行，卻永遠無法抵達頂端。此非歐幾里得錯覺由 `PenroseStairTeleporter`（552 行）實作，其技術關鍵在於克服 Unity 內建 Trigger 碰撞在高速移動與 `CharacterController` SkinWidth 下的誤差：

- **世界空間 Bounds 偵測與 `LateUpdate` 同步**：腳本不依賴 `OnTriggerEnter`，而是在每幀畫面渲染前的 `LateUpdate` 中，以頂端地板 `sourceFloorCollider` 的世界空間邊界向上延伸 `triggerHeightAboveFloor = 2.5f`，並納入了 `CharacterController.radius`（防止玩家貼著階梯內角行走時漏判），在玩家尚未察覺的單幀內完成無縫傳送。
- **精準偏移與旋轉對齊**：支援 `TransformPivot` 與 `FloorTopSurface` 兩種對齊模式，計算玩家相對於頂端地板的局部位置與水平旋轉差 Yaw，並可選保留垂直跳躍速度 `preserveVerticalVelocity`，讓玩家即使在傳送點上跳躍也不會有瞬間頓挫。
- **雙向防震盪與全域冷卻**：透過 `incomingPlayers` 集合（抵達後必須完全離開底端地板才重新解鎖）與全域冷卻表 `GlobalLastTeleportTime`（`0.2s`）徹底杜絕來回彈跳。
- **全域傳送事件廣播**：每次成功傳送皆觸發靜態事件 `OnAnyPlayerTeleported(player, sourceRefPoint, destRefPoint, yawDeltaDegrees)`，讓紅蘿蔔標記系統與足跡系統能於同一幀同步平移所有世界物件，維持 100% 無破綻的無限循環錯覺。

而在需要跨面連通的傳送門場景中，`SeamlessPortal` 則透過點積 `Vector3.Dot(toPlayer, transform.forward)` 偵測玩家跨越門面法向量的瞬間，利用旋轉矩陣 `targetPortal.transform.rotation * Euler(0, 180, 0) * Inverse(transform.rotation)` 將玩家位置與朝向無縫映設至目標傳送門。

### 6.3 紅蘿蔔標記、跨層鏡像與內圈閉合解謎（`CarrotMarkerSystem` & `PenroseFootprintPuzzle`）

為了讓玩家在視覺上「親眼驗證」無限階梯的矛盾，本專案實作了主動放置紅蘿蔔的空間標記系統 `CarrotMarkerSystem`（1,626 行），並與 `PenroseFootprintPuzzle`（1,612 行）緊密協作：

1. **雙關卡模式適配**：
   - 在 `BrokenPortalScene` 中提供 `15` 根紅蘿蔔，作為白霧浮空平台的麵包屑探路標記，並能綁定移動平台的 `surfaceParent` 隨平台漂浮，同時即時同步至小地圖。
   - 在 `InfiniteStairsScene` 中切換為 `enablePenroseLoopMode = true`，限制為 `10` 根紅蘿蔔（最小放置間距 `0.85m`），按 `Q` 放置、按 `E` 回收，數量歸零時自動將最舊的紅蘿蔔移至新位置。
2. **多層鏡像與無縫傳送同步**：每當玩家在階梯上放下一根紅蘿蔔，系統除了建立主實體外，還會依照單圈垂直層高 `loopVerticalHeight = 5.164m` 在上方 `1` 層與下方 `1` 層建立鏡像實體（`layerObjs`）。當 `PenroseStairTeleporter.OnAnyPlayerTeleported` 觸發時，所有紅蘿蔔會同步平移與旋轉，確保玩家抬頭或低頭看相鄰樓層時，紅蘿蔔永遠出現在幾何上完全連貫的位置。
3. **繞行重逢偵測與真相觸發**：系統持續追蹤玩家放完紅蘿蔔後的累計移動距離 `cumulativePlayerTravel`、潘洛斯傳送次數 `penroseTeleportCount` 與有號公轉角度 `cumulativeSignedOrbitDeg`。當玩家持續上樓繞行超過 `240°` 與 `7.5m` 後，竟在「尚未走過的前方階梯」再次看到自己先前放下的紅蘿蔔！此時凝視該紅蘿蔔 `0.55s` 將點亮金色 Fresnel 輪廓光、播放靈感漸變音樂與星芒粒子，顯示自言自語「……為什麼你在這裡？」，隨即觸發老國王真相過場 `Ending_OldKing_Cutscene`。

```mermaid
sequenceDiagram
    participant P as PlayerController
    participant C as CarrotMarkerSystem
    participant T as PenroseStairTeleporter
    participant F as PenroseFootprintPuzzle
    participant G as GameFlowManager
    participant V as PenroseVoidFinale

    P->>C: 按下 [Q] 於階梯放置紅蘿蔔
    C->>C: 生成主紅蘿蔔 + 上下層鏡像 (ΔY = ±5.164m)
    P->>T: 持續爬升跨越頂端地板 Bounds
    T->>P: LateUpdate 單幀無縫傳送至底端地板
    T-->>C: 廣播 OnAnyPlayerTeleported
    C->>C: 同步平移/旋轉所有紅蘿蔔與鏡像層
    P->>C: 繞行超過 240° 並凝視前方重逢之紅蘿蔔
    C->>F: PlayRevisitInspirationEffects & TriggerTruthFromRevisitedCarrot
    F-->>G: 通知觸發老國王劇情
    G->>G: 儲存座標並載入 Ending_OldKing_Cutscene
    G-->>V: 返回後解鎖中央空洞 (微弱星塵緩慢湧現)
    P->>V: 縱身躍入中央深淵 (Y < 4.6m)
    V->>V: 2.2s 深淵墜落 → 3.4s 星際穿梭 → 1.9s 淡黑
    V-->>G: OnVoidBlackoutFinished → 進入 AltarSanctuary (Act 2)
```

*圖 6-4：`InfiniteStairsScene` 紅蘿蔔標記、潘洛斯無縫傳送與中央深淵墜落協作序列圖。*

### 6.4 中央深淵與星際宇宙墜落系統（`PenroseVoidFinale`）

無限階梯中央存在一個深不見底的純黑空洞。在解謎完成前，該空洞沒有任何視覺提示，若玩家提前跳入，系統僅會觸發 `OnPrematureVoidFall`，墜入黑暗片刻後靜靜輪迴回安全錨點 `safeRespawnAnchor`。

唯有看完老國王真相後，`PenroseVoidFinale`（1,451 行）才透過 `faintMoteRampDuration = 4.5s` 緩慢從空洞深處釋放稀疏的微弱星塵。當玩家縱身躍下並低於 `plungeStartY = 4.6f` 時，系統啟動三階段電影級墜落序列：
- **階段 1（`2.2s` 深淵真墜落）**：關閉深淵純黑遮罩，讓玩家真實加速下墜，仰望無限階梯逐漸沒入上方黑暗，同步播放 3D 飛越音效 `cosmicPlungeClip`。
- **階段 2（`3.4s` 星際星海穿梭）**：於相機周圍啟用三層程序化 3D 粒子系統——遠距銳利星野 `cosmicDistantStars`、有機星雲 `cosmicNebulaClouds` 與超空間流光 `cosmicWarpStreaks`，並疊加 `110` 顆全螢幕 2D 視差星點 `CosmicOverlayParticle`（所有貼圖皆於執行期以程式演算法動態繪製）。
- **階段 3（`1.9s` 純黑淡出）**：畫面平滑過渡至純黑，設定 `GameProgressState.Level2Cleared = true`，引導玩家進入第二階段的創世祭壇。

---

<div style="page-break-after: always;"></div>

## 第 7 章：創世祭壇與渾天儀世界規則操控系統

### 7.1 創世祭壇的雙階段敘事設計

`AltarSanctuary` 是整個世界底層參數的實體化控制室。依據 `GameProgressState.NextAltarVisitStage`，同一座石殿在第一幕終點與第二幕終點展現出截然不同的互動規則與空間解法：

- **Act 1 階段（`AltarVisitStage.Act1_TailOnly`）**：玩家擊敗 Boss 後首次踏入祭壇，目標是透過中央渾天儀將主角兔的尾巴調短（低於門檻 `act1TailShortenedThreshold = 0.50f`）。若玩家尚未調短尾巴便走向出口，系統會觸發提醒台詞「我是不是忘記什麼了？」；當尾巴縮短並轉動拱門控制環（超過 `gateOpenTriggerDegrees = 26°`）後，厚重石門在 `2.6s` 內緩緩升起 `4.35m`，並切換運鏡相機 `gateRevealCam` 展示出口，引導玩家帶著希望回到 `RabbitKingdom_Night`。
- **Act 2 階段（`AltarVisitStage.Act2_WorldRules`）**：通關無限階梯並得知世界是虛擬的真相後，玩家再次抵達祭壇。此時原本的石門已被實體高牆封閉，一旁的符文石碑刻著「從沒有路的地方來到這裡，也得從沒有路的地方離開」。玩家必須看穿表象、直接朝看似封閉的高牆走去（在確認對話「我真的要繼續往牆壁走嗎？」後穿牆離場）。此外，此階段地面樹旁會額外生成一枚脫落的微小極環 `looseKingRingPickup`，拾起並裝嵌回渾天儀極軸插槽 `ringKingSocket` 後，將永久設定 `GameProgressState.KingRingInserted = true` 與 `KingModeUnlocked = true`，解鎖第三幕的「國王模式」。

### 7.2 `ArmillarySphereController` 物理直覺式四環操控

為了避免生硬的滑桿 UI 破壞神聖感，`ArmillarySphereController`（3,022 行）將世界設定完全轉化為 3D 空間中的黃銅渾天儀實體互動：

| 互動圓環名稱 | `RingControlKind` | 綁定全域參數 | 即時世界反饋效果 |
| :--- | :--- | :--- | :--- |
| `Ring_TailLength` | `TailLength` | `TailLength01` | 即時驅動主角兔 `BlendShape` 尾巴伸縮，於第三人稱視角直接目視變化 |
| `Ring_SkyBrightness` | `SkyBrightness` | `WorldSkyBrightness01` | 即時插值調整主方向光、聚光燈、火把亮度與霧色明暗 |
| `Ring_Decorations` | `Decorations` | `WorldDecorLevel01` | 依序浮現 `decorTier1Root`、`decorTier2Root`、`decorTier3Root` 三層花草與聖光浮球 |
| `Ring_BgmVolume` | `BgmVolume` | `WorldBgmVolume01` | 透過多軌音訊源即時調節祭壇與全域背景音樂音量 |
| `Ring_GateControl` | `GateControl` | Act 1 拱門開關 | 旋轉達門檻角度後開啟出口石閘門 |

技術實作上，`ArmillarySphereController` 採用 **Click-to-Lock 精準抓點追蹤** 機制：
1. 玩家在 `gazeMaxDistance = 8.0m` 內以球形射線（`gazeSphereRadius = 0.16m`）瞄準任一圓環時，該圓環透過自訂 Shader 亮起邊緣光，且內建磁吸黏性防止視線掠過其他重疊圓環時誤切換目標。
2. 按住滑鼠點擊鎖定圓環後，腳本記錄 3D 表面局部抓取點 `lockedGrabLocalPos`，將滑鼠移動投影至該圓環於父空間的固定軸心 `fixedAxisInParent` 上，並套用彈簧追隨增益 `followSpringGain = 5.5f` 與相機靈敏度阻尼 `lockedCameraSensMultiplier = 0.72f`。
3. 旋轉角速度 `frameSpinSpeedDegPerSec` 同步驅動循環黃銅摩擦音效 `ringFrictionAudioSource` 的音量（最高 `0.95f`）與音高（`0.85` 至 `1.25` 動態插值），營造真實的金屬機械轉動手感。

### 7.3 `HeroRabbitTailMorphController` 即時連續變形

![圖 7-1：主角兔角色模型與地城即時照明表現](Report_Images/08_圖7-1_主角兔模型與地城照明.png)

*圖 7-1：主角兔模型在 URP 暖色火炬光照下的實機呈現，該模型搭載 `ShortTail` BlendShape 與雙節尾巴骨架。*

`HeroRabbitTailMorphController` 負責管理主角兔尾巴在「長尾 (`1.0`)」與「短尾 (`0.0`)」之間的平滑連續變形：
- 在 `LateUpdate` 中以指數平滑阻尼 $t = 1 - e^{-\Delta t \cdot 12}$ 逼近目標長度（支援渾天儀轉動時的靜態即時覆寫 `s_liveOverrideTailLength01`）。
- 同步設定 `SkinnedMeshRenderer.SetBlendShapeWeight(shortTailBlendIndex, (1f - clamped) * 100f)`，並將尾骨 `Tail1_M_09` 與 `Tail2_M_010` 的 `localScale` 線性縮放於 `0.42` 至 `1.0` 之間，使尾巴擺動動畫幅度隨物理長度自然收斂，避免短尾狀態下尾骨穿模。

### 7.4 自訂 URP 外緣光著色器（`URP_ArmillaryRimGlow.shader`）

為了讓渾天儀圓環在被凝視或鎖定時只於輪廓邊緣發光，而不沖淡原本的古銅金屬質感，專案撰寫了專屬的 URP HLSL Shader `Custom/URP_ArmillaryRimGlow`：

- **渲染狀態配置**：使用 `"RenderType" = "Transparent"`、`"Queue" = "Transparent+20"`、`Blend SrcAlpha One`（加法混合）、`ZWrite Off` 與 `Cull Back`，確保光暈疊加於金屬表面且不破壞深度緩衝。
- **頂點沿法線微幅外擴**：於 Vertex Shader 中沿世界法線 `normWS` 將頂點外推 `_ShellInflate`（預設 `0.004m`），避免與原金屬網格發生 Z-Fighting 並使輪廓光俐落包覆外緣。
- **Fresnel 視角衰減公式**：於 Fragment Shader 中計算：
  $$\text{rim} = \left(1 - \operatorname{saturate}(\mathbf{n} \cdot \mathbf{v})\right)^{\text{\_RimPower}}$$
  當表面法線正面朝向相機時（$\mathbf{n} \cdot \mathbf{v} \approx 1$），$\text{rim} \to 0$，中央區域完全保持透明；唯有掠射角輪廓邊緣呈現銳利的高強度輝光，且此 Shader 同樣被複用於第二幕紅蘿蔔閉合解謎的發光提示中。

---

<div style="page-break-after: always;"></div>

## 第 8 章：多線結局、電影級過場導演與隱藏結局系統

### 8.1 老國王真相過場導演（`EndingCutsceneDirector`）

`Ending_OldKing_Cutscene` 是一段全長約 `42.1s` 的實時 3D 電影級過場，由 `EndingCutsceneDirector`（1,048 行）透過精確時間軸驅動四幕場景切換、動態霧色過渡與角色群演：

```mermaid
flowchart LR
    A1["Act 1 (0.0 - 7.2s)<br/>無垠星河渾天儀地板<br/>老國王與思緒氣泡拉近"] --> A2A["Act 2A (7.2 - 17.7s)<br/>奔跑中的生命週期<br/>幼年→成年→衰老→倒下"]
    A2A --> A2B["Act 2B (17.7 - 23.7s)<br/>無盡輪迴環 UI<br/>0:00 → 3:00 → 15:00 → 20:00"]
    A2B --> A3["Act 3 (23.7 - 30.7s)<br/>黃昏兔子王國廣場<br/>老國王揭露虛擬真相"]
    A3 --> A4["Act 4 (30.7 - 42.1s)<br/>三處隔離悲劇區<br/>撞石絕望 / 空洞眼神 / 狂躁撲擊"]
```

*圖 8-1：`EndingCutsceneDirector` 四幕式實時過場時間軸流程圖。*

以下四張實機截圖完整呈現了這段過場的視覺敘事與技術細節：

![圖 8-2：Act 2A 兔子生命週期連續衰老變形序列](Report_Images/09_圖8-2_Act2A生命週期變形序列.jpg)

*圖 8-2：`Ending_OldKing_Cutscene` Act 2A 於星河石板跑道上的生命週期變形序列，展示兔子由健康奔跑逐步衰老虛弱並最終倒下消散的視覺演變。*

![圖 8-3：Act 2B 無盡輪迴環 UI 視覺化圖表](Report_Images/10_圖8-3_Act2B無盡輪迴環UI.png)

*圖 8-3：Act 2B 展示之無盡輪迴環 UI（`cycleNodes` 與 `cycleArrows`），以四個時間節點與異色重置箭頭直觀詮釋虛擬世界每 20 分鐘輪迴一次的宿命。*

![圖 8-4：Act 3 老國王於黃昏廣場對群眾揭示真相](Report_Images/11_圖8-4_Act3老國王黃昏演講.jpg)

*圖 8-4：Act 3 切換至黃昏霧色（`duskSpeechFogColor`）下的兔子王國中央島高台，老國王頭戴王冠以輪迴氣泡向族群訴說世界真相。*

![圖 8-5：Act 4 真相揭露後族群失控的悲劇衝突演出](Report_Images/12_圖8-5_Act4真相揭露後失控衝突.jpg)

*圖 8-5：Act 4C 於獨立隔離的東南空地演出之紅眼發狂兔子撲擊與四腳朝天掙扎橋段，透過精準座標偏移確保無穿模表現。*

### 8.2 第三幕國王演講與草原奔跑結局（`KingSpeechCutsceneDirector` & `MeadowRaceCutsceneDirector`）

當玩家在 Act 2 祭壇成功裝嵌國王圓環並於主選單選擇「以國王角色遊玩」後，系統會依序播放兩段高完成度的實時 3D 結局過場：

1. **`KingSpeechCutsceneDirector`（1,331 行，全長 `31.0s`）**：
   - 與 `RabbitKingdom_Night` 同步中央島廣場幾何結構。開場先於露天基座凝視旋轉中的黃金王冠並浮現字幕「這次肯定會不一樣」，接著主角戴上王冠、右手持麥克風，鏡頭高空俯瞰齊聚的 24 隻兔子居民。
   - 系統以逐階無穿模演算法讓主角沿左側石階登上皇家講台，於 `LateUpdate` 中對胸部、頸部、頭部、雙耳與右臂骨骼套用程序化揮舞與張口發聲動畫（搭配動態建立的 `speechMouthRoot`），台下 24 隻兔子群眾則依序跳躍歡呼並彈出多種 `CutsceneEmojis` 心情氣泡。
2. **`MeadowRaceCutsceneDirector`（1,807 行，全長 `30.2s`）**：
   - 轉場至陽光灑落的寬廣草原，短尾主角兔與夥伴們在草地上奔跑跳躍。系統針對主角設計了精準減速停步曲線（於 `t = 8.0s` 精準停於 `z = 5.6` 完全零滑步），呈現力竭倒地喘息的動態。
   - 前方奔跑的夥伴們透過 `RacerTrack` 結構依序察覺、急停折返，圍成關懷圓圈並輕快跳躍；各夥伴透過 `MaterialPropertyBlock` 即時切換 `CutsceneFriendExpressions` 臉部表情貼圖（無須複製材質球），最後主角抬頭豎起耳朵，在 `HeroRabbitExpressionController` 驅動下由疲憊平滑轉為燦爛微笑，伴隨「The End」淡出返回 `TitleScene`。

### 8.3 隱藏結局：48 片 3D 玻璃碎裂特效（`ScreenShatterEffect`）

在 `BrokenPortalScene` 中，開發者於高牆某處暗藏了一條極細的裂縫，並掛載 3D 空間音效 `WallWindLeakAudio` 發出若有似無的漏風呼嘯聲。若細心的玩家循聲找到裂縫並縱身躍出地城邊界，`GameFlowManager.MonitorDungeonBoundsAndEasterEgg()` 會立即接管並呼叫 `ScreenShatterEffect.PlayFallAndShatter`（975 行），執行極具衝擊力的「破壞時間循環」隱藏結局演出：

1. **邊界墜落階段**：玩家真實加速下墜，白霧退去轉為深空暗藍，高速掠過星光流光粒子 `FallStreakParticle` 並播放 `flame.wav`。
2. **場景內電影鏡頭切換**：暫時停用玩家相機，改由 `interiorCutsceneCam` 以極低霧氣（透過 `LevelFogController` 過場覆寫）拍攝地城內部、火把與破碎傳送門全景並緩慢推鏡。
3. **即時 `RenderTexture` 擷取與 48 片 3D 碎裂網格**：系統將該電影鏡頭畫面即時渲染至 `capturedSceneRT`，並在鏡頭正前方建立精準貼合視錐的 **48 片獨立 3D 三角玻璃碎片（`Shard3D`）**，每片碎片皆以 `URP/Unlit` 材質映射對應 UV 區域的實景畫面。
4. **三波裂痕蔓延與重力爆散**：伴隨 `broken_world.wav` 與程式合成的玻璃龜裂聲，裂縫分三波沿碎片接縫發出冰白青光並使碎片微幅下沉傾倒（`sagDistance`、`sagTiltEuler`），隨後 48 片載有真實地城畫面的 3D 玻璃同時向外爆裂、翻滾並墜入純黑虛無，最後顯示老國王錯愕的隱藏結局文本「時間循環已被徹底破壞——這個虛擬的世界，再也無法重啟」。

![圖 8-6：隱藏結局 48 片 3D 玻璃全畫面龜裂瞬間](Report_Images/13_圖8-6_隱藏結局全畫面龜裂.jpg)

*圖 8-6：`ScreenShatterEffect` 階段 3 實機擷圖，由 `interiorCutsceneCam` 擷取地城全景 `RenderTexture` 後映射至 48 片 3D 三角網格，裂縫蔓延全畫面並微幅下垂露出後方純黑虛空。*

![圖 8-7：隱藏結局 48 片 3D 玻璃向外爆裂翻滾墜落](Report_Images/14_圖8-7_隱藏結局3D玻璃爆裂墜落.jpg)

*圖 8-7：`ScreenShatterEffect` 階段 4 實機擷圖，48 片載有地城、火把與破碎傳送門畫面的 3D 玻璃碎片瞬間爆散、於三維空間翻滾並墜入純黑虛無。*

---

<div style="page-break-after: always;"></div>

## 第 9 章：使用者介面、小地圖與視覺設計系統

### 9.1 全域統一視覺規範與 `UnifiedLevelUiManager`

由於第一幕（動作競技場）與第二幕（非歐幾里得解謎）分屬不同開發階段建構，為了確保全遊戲具備一致的美術質感，專案設計了 `UnifiedLevelUiManager`（847 行），透過 `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]` 監聽 `SceneManager.sceneLoaded`，在所有非 `GameFlowManager` 管轄的可玩場景（`Level1_Main`、`BossArena`、`RabbitKingdom_Night`）自動啟動並隱藏舊版預設 Unity Slider。

全遊戲 UI（包含 `TitleSceneController`、`GameFlowManager`、`UnifiedLevelUiManager` 與 `AltarSanctuaryController`）嚴格共用同一套黑曜藍金風格的 Design Tokens：

| Token 用途 | RGBA 數值 | 視覺角色 |
| :--- | :--- | :--- |
| `DimOverlayColor` | `(0.02, 0.03, 0.06, 0.74)` | 暫停、存檔與對話背景壓暗遮罩 |
| `CardFillColor` | `(0.06, 0.07, 0.11, 0.95)` | 選單卡片、劇情視窗深邃底色 |
| `GoldBorderColor` | `(0.92, 0.78, 0.42, 0.68)` | 典雅古金卡片外框與裝飾線條 |
| `GoldTitleColor` | `(1.00, 0.91, 0.62, 1.00)` | 標題與核心命題強調文字 |
| `BtnGoldNormal` / `Highlight` | `(0.82, 0.66, 0.28)` → `(0.95, 0.80, 0.40)` | 主要動作按鈕（開始遊戲、繼續、確認） |
| `BtnSlateNormal` / `Highlight` | `(0.18, 0.24, 0.34)` → `(0.28, 0.37, 0.52)` | 次要功能按鈕（操作說明、存讀檔） |
| `CrimsonBorderColor` | `(0.85, 0.30, 0.30, 0.78)` | 死亡畫面與危險操作警示邊框 |

此外，全遊戲所有執行期動態建置的 UI 皆內建 `LoadChineseFriendlyFont()` 字體回退機制，並實作 `EnsureEventSystem()` 自動綁定 `InputSystemUIInputModule`，確保繁體中文在任何 Windows 環境皆能清晰渲染且無字元缺漏。

### 9.2 正交即時圓形小地圖系統（`GameMinimapController`）

`GameMinimapController`（688 行）同樣採用 `AfterSceneLoad` 自動注入模式，於所有可玩場景右上角提供直徑 `248px`、古金鑲邊的圓形即時小地圖（按 `M` 鍵隨時切換顯隱，過場與暫停時自動淡隱）：

1. **正交俯視即時攝影機**：執行期動態建立高於玩家 `34m` 的正交 `Camera`，渲染至 `384×384` 的 `RenderTexture`，並透過程式動態繪製的圓形遮罩 `circleSprite` 與金環 `ringSprite` 裁切顯示；不同場景會自動調整 `orthoSize` 以契合空間尺度。
2. **動態色碼標記追蹤**：系統定期掃描場景並維護 `TrackedMarker` 列表，依實體種類以不同色碼與圖形（圓點、菱形）即時投影至小地圖圓周內（超出視野半徑 `MapInnerRadius = 112px` 時自動釘選於邊緣導引）：
   - **傳送門 (`Portal`)**：青藍色標記。
   - **Boss 弱點 (`Boss`)**：紅色警示標記。
   - **村莊 NPC (`Npc`) / 老國王 (`OldKing`)**：琥珀金與高亮標記。
   - **已放置紅蘿蔔 (`Carrot`)**：隨 `CarrotMarkerSystem` 版本號變更自動同步更新，大幅降低白霧地城迷航挫敗感。
   - **木船 (`Boat`)**：追蹤 `VillageBoatController.AllBoats`，方便玩家隨時找回停靠岸邊的小船。

### 9.3 極簡無劇透 HUD 設計哲學

在解謎與敘事探索階段（`BrokenPortalScene`、`InfiniteStairsScene`、`AltarSanctuary`），介面刻意採取「零文字干擾」設計：畫面僅保留中央極簡準星與左下角紅蘿蔔剩餘數量圖示；在動作戰鬥場景（`Level1_Main`、`BossArena`）則額外啟用平滑插值血條、精力條與 `Level1SkillCooldownHud` 技能冷卻指示器，依玩法需求動態調整資訊密度。

---

<div style="page-break-after: always;"></div>

## 第 10 章：音訊架構、空間音效與氛圍渲染系統

### 10.1 跨場景無縫音樂系統（`LevelBgmPlayer`）

`LevelBgmPlayer`（473 行）負責統籌各關卡背景音樂播放，針對本專案的敘事結構實作了三項進階音訊工程機制：

1. **雙模式循環引擎**：
   - 當 `loopGapSeconds <= 0`（如 `BrokenPortalScene`）：採用標準無縫循環。
   - 當 `loopGapSeconds > 0`（如 `InfiniteStairsScene`）：每遍樂曲播畢後平滑淡出，靜默等待固定或隨機區間（`loopGapSeconds` 至 `loopGapMaxSeconds`）再淡入重播，營造空靈孤寂的無限階梯氛圍。
2. **大氣殘響濾鏡（`AudioReverbFilter`）**：預設啟用自訂參數 `AudioReverbPreset.User`（`reverbDecayTime = 2.35s`、`reverbDiffusion = 92%`、`reverbDensity = 95%`），讓原本乾澀的音軌融入地城石室與神聖祭壇的空間感。
3. **跨過場無間斷延續與等功率交叉淡變**：當玩家於無限階梯重逢紅蘿蔔觸發靈感音樂 `inspiration.wav` 並轉場進入 `Ending_OldKing_Cutscene` 時，呼叫 `PersistAcrossCutscene(cutsceneSceneName, returnSceneName)` 將 `LevelBgmPlayer` 移至根節點並標記 `DontDestroyOnLoad`。音樂在兩個場景來回切換期間零中斷，直到玩家離開至其他場景時由 `HandleSceneLoadedForPersistence` 自動銷毀釋放記憶體。

### 10.2 3D 空間環境音效與音訊引導設計

為了在不依賴文字提示的情況下引導玩家探索隱藏路線，專案透過多組 3D `AudioSource`（`spatialBlend = 1.0f`）建構「聽覺導航」：

| 音效元件 | 掛載場景與物件 | 空間設計與敘事功能 |
| :--- | :--- | :--- |
| `WallWindLeakAudio` | `BrokenPortalScene` 高牆隱藏裂縫 | 玩家靠近高牆特定區域時可聽見細微漏風呼嘯聲，為發現「破壞時間循環」隱藏結局的唯一線索 |
| `TorchFireAudio` | 地城與祭壇牆面火把 | 隨距離衰減的柴火劈啪聲，建立地城空間深度感 |
| `VillageTreeBirdAudio` | `RabbitKingdom_Night` 島嶼樹林 | 隨機間隔之夜間自然蟲鳥環境音，襯托村莊寧靜氛圍 |
| `CharacterVfxSfxController` | 主角 `PlayerController` | 統一管理石地腳步聲、跳躍風聲、落地衝擊聲與傳送抵達粒子 |
| `PenroseVoidFinale` 空間音訊 | 中央深淵音訊錨點 | 解鎖微弱星塵時於深淵下方發射空靈鐘聲，墜落時動態跟隨相機播放飛越風壓音效 |

### 10.3 動態霧效與區域氛圍控制（`LevelFogController` & `FogDensityZone`）

在 `BrokenPortalScene` 中，濃厚的白霧既是藝術風格，也是限制視線迫使玩家逐步探索浮空平台與放置紅蘿蔔標記的核心關卡機制。`LevelFogController` 集中管理場景的 `RenderSettings.fogColor` 與 `fogDensity`，並與 `FogDensityZone` 觸發區域協作，讓玩家攀升至不同高度層時平滑過渡霧氣濃度；同時提供靜態 API `SetCutsceneFogOverride` / `ClearCutsceneFogOverride`，使 `ScreenShatterEffect` 等電影鏡頭能暫時清除白霧呈現清晰全景，播畢後自動恢復原始霧效參數。

---

<div style="page-break-after: always;"></div>

## 第 11 章：編輯器自動化管線與開發工具鏈

### 11.1 程式化場景建構工具群

由於本專案包含 10 個結構複雜的場景（多層浮空平台、村莊島嶼與 24 隻群演兔子、渾天儀與祭壇機關、競技場與可破壞磚牆），若完全仰賴人工於 Inspector 手動拖曳極易出錯且難以重現。專案在 `Assets/Scripts/Editor/` 與 `Assets/Level1/Editor/` 建立了 **11 支專屬 Editor 自動化工具**，實現 Scene-as-Code 程式化場景定義的工作流：

| Editor 工具腳本 | 自動化建構對象與功能 |
| :--- | :--- |
| `AltarAndFlowBuilder.cs` | 一鍵組裝 `AltarSanctuary` 渾天儀圓環、照明、三層裝飾、拱門機關與 Build Settings 串接 |
| `MergeAndRabbitKingdomBuilder.cs` | 整合與建置 `RabbitKingdom_Night` 島嶼地形、NPC 配置、古籍互動點、木船與傳送門 |
| `EndingCutsceneBuilder.cs` | 自動配置 `Ending_OldKing_Cutscene` 四幕場景群組、相機錨點與輪迴環 UI 結構 |
| `FlashbackStaircaseBuilder.cs` | 建構回憶階梯拍攝場景與運鏡路徑 |
| `HeroRabbitPlayerSetup.cs` | 自動化主角兔模型掛載、碰撞體校準、`BlendShape` 與腳本組件綁定 |
| `HeroRabbitStrafeAnimatorBuilder.cs` | 程式化生成主角兔八方向移動與跳躍的 `AnimatorController` 狀態機與 Blend Tree |
| `Level2PolishBuilder.cs` | 批次調校第二幕地城照明、火把、紅蘿蔔系統與潘洛斯傳送點參數 |
| `LevelAudioSetupTool.cs` / `OrganizeAndSyncAudioTool.cs` | 批次歸檔、指派與同步各場景 BGM 與 3D 環境音效資源 |
| `BarrierWallBrickBuilder.cs` | 依尺寸參數自動生成 Boss 競技場可碎裂實體磚牆結構 |
| `EyeballSpawnerSetupTool.cs` | 批次配置 Level 1 眼球彈幕生成點與動畫修正偏移 |

### 11.2 開發除錯快捷鍵系統（`GlobalFlowGodKeys`）

為了加速跨 10 個場景與多條劇情分支的迴歸測試，專案實作了 `GlobalFlowGodKeys` 與 `GameFlowManager` 內建的 `enableGodKeys` 開關（支援於上線前在 Inspector 一鍵停用）。開發人員可於執行期透過 `F1`～`F5` 等測試快捷鍵快速跳轉關卡、重設 `GameProgressState` 進度旗標、解鎖中央空洞或直接驗證隱藏結局碎裂特效，大幅縮短每次端對端驗證的時間成本。

### 11.3 Blender 至 Unity 3D 資產管線

專案工作區整合了 Blender 模型製作與 Unity FBX 匯入流程（`com.unity.formats.fbx`）：
- **透視解謎精準對位**：破碎傳送門碎片與解答相機於 Blender 中以相同世界原點對齊後一同匯出 FBX，Unity 端由 `PerspectivePortalTestLogic.DisableImportedReferenceCameras()` 自動保留解答相機 Transform 並關閉其渲染與音訊監聽，達到零誤差透視拼合。
- **角色變形與表情管線**：主角兔模型於 Blender 製作 `ShortTail` Shape Key 匯入 Unity 為 `SkinnedMeshRenderer` BlendShape，搭配獨立骨架縮放與貼圖替換控制器，以最低記憶體開銷達成豐富的表情與形態變化。

---

<div style="page-break-after: always;"></div>

## 第 12 章：系統效能最佳化、品質驗證與未來擴展規劃

### 12.1 關鍵效能最佳化與工程實踐

在 39,041 行程式碼的開發過程中，系統針對 Unity 6 與 URP 的執行期效能與穩定性落實了多項工程最佳化：

1. **零 GC 物理偵測與緩衝區重用**：例如 `VillageBoatController` 預配置固定長度 `Collider[24]` 作為 `overlapBuffer`，於 `FixedUpdate` / `Update` 期間避免頻繁配置臨時陣列造成 Garbage Collection 卡頓。
2. **渲染批次最佳化（`MaterialPropertyBlock` & `Shader.PropertyToID`）**：在 `MeadowRaceCutsceneDirector`、`PerspectivePortalTestLogic` 等高頻更新材質參數的模組中，全面快取 `Shader.PropertyToID` 整數索引，並採用 `MaterialPropertyBlock` 切換群演表情貼圖，避免執行期呼叫 `renderer.material` 產生 Material Instancing Leak。
3. **Enter Play Mode 快速啟動相容性**：全專案所有持有靜態狀態的關鍵管理器（`GameFlowManager`、`GameProgressState`、`PenroseStairTeleporter`、`HeroRabbitTailMorphController`、`UnifiedLevelUiManager`、`GameMinimapController`、`LevelBgmPlayer`、`VillageBoatController`、`AltarSanctuaryController`）皆完整實作 `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]`，確保即使關閉 Domain Reload 也不會殘留前次測試的靜態快取或事件訂閱。
4. **執行期資源生命週期回收**：所有動態建立的 `RenderTexture`（如小地圖 `minimapRT`、3D 玻璃碎裂 `capturedSceneRT`）、程序化 `Texture2D` 與 `Material` 皆於對應元件的 `OnDestroy()` 中確實執行 `Release()` 與 `Destroy()`，杜絕跨場景切換累積 VRAM 洩漏。

### 12.2 邊界條件與防呆設計驗證

針對 3D 動作與非歐幾里得解謎最容易發生的體驗痛點，系統在設計層面已內建對應防呆機制：

| 風險場景 | 潛在問題 | 系統防呆與保護實作 |
| :--- | :--- | :--- |
| 浮空移動平台跳躍 | 平台上下浮動導致 `CharacterController` 接地狀態閃爍而吃跳 | `PlayerController` 實作 `GroundCoyoteTime = 0.14s` 土狼時間與 `FloatingMotion` 平台跟隨 |
| 潘洛斯階梯連續傳送 | 玩家位於傳送邊界來回微調導致雙向無限彈跳 | `PenroseStairTeleporter` 採用 `incomingPlayers` 離開鎖定 + `0.2s` 全域冷卻 + 世界 Bounds 判定 |
| 紅蘿蔔標記數量耗盡 | 玩家亂放紅蘿蔔導致無法完成內圈閉合而卡關 | `CarrotMarkerSystem` 支援 `[E]` 視線回收，且數量歸零時按 `[Q]` 自動將最舊紅蘿蔔移至腳下 |
| 子彈時間與暫停衝突 | 慢動作中按下 ESC 暫停，解除後 `Time.timeScale` 未恢復正確值 | `TimeManager` 偵測 `UnifiedLevelUiManager.IsOverlayOpen` 自動讓出時間控制權 |
| 跨場景音量與霧效殘留 | 過場關閉霧效或調整 BGM 後異常中斷導致後續場景失真 | `OnDestroy` 強制呼叫 `ClearCutsceneFogOverride()` 與 `ClearLiveOverride()` 還原全域狀態 |

### 12.3 未來擴展規劃與總結

展望後續版本迭代，本系統架構已預留清晰的擴充介面：
- **國王模式可遊玩關卡擴充**：目前 `StoryTexts.json` 與 `GameFlowManager` 已預留 `kingModeNotReadyTitle` 與 `KingModeUnlocked` 分支入口，未來可直接於既有 `RabbitKingdom_Night` 與祭壇架構上擴展「以國王身分治理或重新設計世界參數」的互動章節。
- **多語系 Localization 支援**：由於所有文本已完全外部化至 `StoryTexts.json`，未來僅需依語系載入對應 JSON 檔即可無痛支援英文、日文等多語系版本。
- **木船與環境音訊補完**：`VillageBoatController` 已預留 `boardSfxClip`、`disembarkSfxClip` 與 `rowingLoopSfxClip` 欄位，待音效資源到位後可直接於 Inspector 掛載生效。

**總結**：《How the Rabbit Lost Its Long Tail》透過嚴謹的五層式系統架構、資料驅動敘事設計、跨場景進度持久化，成功將第三人稱動作彈幕戰鬥、第一人稱非歐幾里得空間解謎、物理直覺式渾天儀世界操控與電影級多線過場整合於單一 Unity 6 URP 專案之中。整套系統在可維護性、沉浸體驗與技術創新度上皆展現出高度完成度，為後續內容擴展奠定了穩固的工程基礎。
