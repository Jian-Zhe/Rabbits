# 《How the Rabbit Lost Its Long Tail》— itch.io 發佈資源指南

本資料夾包含發佈至 **itch.io** 所需的全部官方建議尺寸圖片與實機截圖。

## 圖片清單與上傳位置對照

| 檔案名稱 | 尺寸 | itch.io 上傳位置 | 說明 |
| :--- | :--- | :--- | :--- |
| `01_itch_cover_630x500.png` | `630 × 500` px | **Edit Game → Cover image** | 必填！顯示於 itch.io 搜尋、分類與主頁卡片 |
| `02_itch_banner_960x400.png` | `960 × 400` px | **Edit Theme → Banner** | 遊戲頁面頂部主標題橫幅 |
| `03_itch_background_1920x1080.jpg` | `1920 × 1080` px | **Edit Theme → Background** | 遊戲頁面深藍星空背景（建議設為 Fixed / Cover） |
| `04_itch_social_card_1200x630.png` | `1200 × 630` px | **社群分享 / Discord / X 預覽圖** | 16:9 宣傳主視覺卡片 |
| `05_game_icon_512x512.png` | `512 × 512` px | **圖示 / Favicon / 個人頁頭像** | 正方形高解析遊戲圖示 |
| `screenshots/screenshot_01~06.jpg` | `1600 × 900` px | **Edit Game → Screenshots** | 6 張實機遊戲截圖（16:9 高解析度） |

## 建議 itch.io 主題配色（黑曜藍金）

在 itch.io 的 **Edit Theme** 中，建議搭配以下色碼以與圖片無縫融合：
- **Background color**: `#0B111E`
- **Page background**: `#11192B`（可搭配些許透明度）
- **Text color**: `#E6EBF5`
- **Link / Accent color**: `#E5B85B`（符文金）
- **Button color**: `#D4A145`

## 上傳安裝檔建議

將 `..\Installer\output\HowTheRabbitLostItsLongTail_Setup_v1.0.0.exe` 上傳至 **Edit Game → Uploads**，並勾選 **Windows** 平台。
> 💡 若超過 itch.io 網頁單檔上傳上限（1 GB），可使用 itch.io 官方 CLI 工具 `butler push` 上傳，支援最大 30 GB 並自動支援增量更新。
