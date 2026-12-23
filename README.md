# CCU Campus Life Simulator / 中正大學校園生活模擬器

A 3D life-simulation game about surviving the first 30 days at National Chung Cheng University (CCU), built with Unity.
一款以中正大學為舞台的 3D 生活模擬遊戲，玩家要撐過大學的前 30 天。使用 Unity 製作。

**[English](#english) | [中文](#中文)**

---

## English

### About the game

The player picks one of three students and must keep four stats in balance — **Money, Energy, Grade and Mood** — for 30 days. Every day follows a schedule:

| Time | Activity |
|---|---|
| 08:00 | Breakfast |
| 10:00 | Morning class (Computer Science building) |
| 12:30 | Lunch |
| 14:00 | Afternoon class (General Education building) |
| After class | Part-time work (Working Student only, NT$200/h, up to 6 h) |
| 18:00 | Dinner (after 21:00, only Big Eat Street is open) |
| 19:30 | Evening event |
| 22:00 | Sleep |

- **Three characters**: Renter (NT$22,000), Commuter (NT$17,000), Working Student (NT$5,000).
- **Three exams**: Linear Algebra (Day 10), Calculus (Day 20) and Programming (Day 30). Grade must reach 60 by each one.
- **34 event cards**, three friends, billiards, daily weather, e-bike travel and a phone with a map and other apps.
- **11 endings** (7 survival, 4 game over). Every survival ending you qualify for is unlocked at once, and a final score goes on a local leaderboard.
- The CCU campus and Big Eat Street are built in 3D entirely by code when the game starts.

### Download and play (Windows)

Download `CCU_Campus_Life_Windows.zip` from the [latest release](https://github.com/sam0627wang-hash/final-project/releases/latest), unzip it, and run `CCU Campus Life.exe` in the `CCU Campus Life` folder. No Unity installation is needed. If Windows SmartScreen appears, click **More info → Run anyway**.

### How to run in Unity

1. Install **Unity 6000.3.29f1** (Unity 6) through Unity Hub.
2. Clone the repository and switch to the `feature/ai-development` branch:
   ```
   git clone https://github.com/sam0627wang-hash/final-project.git
   cd final-project
   git checkout feature/ai-development
   git lfs pull
   ```
3. In Unity Hub, choose **Add** and select the folder. The first import takes a few minutes.
4. Open `Assets/Scenes/Campus3D.unity` and press **Play**.
5. Pick a character, customize the look, and press **Start!**

### Controls

| Key | Action |
|---|---|
| W A S D | Move |
| Shift | Run |
| Right mouse drag / Scroll | Rotate / zoom the camera |
| E | Interact (shops, friends, events, exams) |
| F | Get on / off the e-bike |
| B | Call your e-bike |
| W / S / A / D, Space (riding) | Throttle / brake / steer, hard brake |
| Tab | Open the phone |
| M | Open the map |
| K | Music on / off |
| N | Show / hide name tag |

Follow the objective panel in the top-left and the yellow markers to the next destination.

### Repository structure

| Path | Contents |
|---|---|
| `Assets/Scenes/Campus3D.unity` | Main scene |
| `Assets/Scripts/Game3D/Campus3DGame.cs` | Main game loop: days, meals, classes, work, events, exams, endings, score |
| `Assets/Scripts/Game3D/CampusWorld.cs`, `CampusBuildings.cs` | Builds the campus, roads, gate and buildings in code |
| `Assets/Scripts/Game3D/CampusCrowd.cs`, `NpcUmbrella.cs` | Walking and riding NPCs, umbrellas in the rain |
| `Assets/Scripts/Game3D/Achievements.cs` | 20 achievements and the 11 endings |
| `Assets/Scripts/Game3D/PoolGame.cs` | Billiards mini-game |
| `Assets/Scripts/Game3D/WeatherSystem.cs` | Daily weather |
| `Assets/Scripts/StatsModel.cs` | The four stats and exam checks |
| `Assets/Resources/EventCards/*.json` | **Data set**: event cards (title, story, choices and their effects on the stats) |
| `Assets/Resources/Campus3D/` | Character models and materials |
| `Assets/Scripts/Editor/WindowsBuild.cs` | Menu **Final Project → Build Windows (zip)**: builds the game and packs the release zip |
| `Tools/balance_sim.py` | Balance simulation: plays 1,000 months per character and strategy (`python Tools/balance_sim.py Assets/Resources/EventCards`) |

### Team

| Member | Main responsibilities |
|---|---|
| 馮千華 | Report, game design, 3D modeling |
| 王彥翔 | Report, game design, 3D modeling |
| 游子寬 | Report, game design |
| 林歆育 | Report, game design |

### Credits

- Engine: Unity 6 (Universal Render Pipeline, Input System)
- Character models: [Universal Base Characters](https://quaternius.com) by Quaternius (CC0)
- Developed with the help of the AI assistants ChatGPT and Claude.

---

## 中文

### 遊戲介紹

玩家從三個角色中選一個，在 30 天內維持四項數值的平衡：**金錢、體力、成績、心情**。每天的行程如下：

| 時間 | 活動 |
|---|---|
| 08:00 | 早餐 |
| 10:00 | 上午課（資工館） |
| 12:30 | 午餐 |
| 14:00 | 下午課（共同教學館） |
| 下課後 | 打工（限打工學生，時薪 NT$200，最多 6 小時） |
| 18:00 | 晚餐（超過 21:00 只剩大吃街可以吃） |
| 19:30 | 晚間事件 |
| 22:00 | 睡覺 |

- **三個角色**：租屋族（NT$22,000）、通勤族（NT$17,000）、打工學生（NT$5,000）。
- **三場考試**：第 10 天線性代數、第 20 天微積分、第 30 天程式設計，每場成績都要達到 60。
- **34 張事件卡**，還有三位朋友、撞球、每日天氣、電動車，以及有地圖等 App 的手機。
- **11 種結局**（存活 7 種、Game Over 4 種）。符合條件的存活結局會全部一起解鎖，最後的分數會記錄在排行榜。
- 中正大學校園和大吃街都是遊戲啟動時用程式碼建出來的 3D 場景。

### 下載直接玩（Windows）

到 [最新版 Release](https://github.com/sam0627wang-hash/final-project/releases/latest) 下載 `CCU_Campus_Life_Windows.zip`，解壓縮後執行 `CCU Campus Life` 資料夾裡的 `CCU Campus Life.exe`，不需要安裝 Unity。若出現 Windows SmartScreen，按「其他資訊 → 仍要執行」。

### 用 Unity 開啟專案

1. 用 Unity Hub 安裝 **Unity 6000.3.29f1**（Unity 6）。
2. 下載專案並切換到 `feature/ai-development` 分支：
   ```
   git clone https://github.com/sam0627wang-hash/final-project.git
   cd final-project
   git checkout feature/ai-development
   git lfs pull
   ```
3. 在 Unity Hub 按 **Add**，選擇專案資料夾。第一次開啟要等幾分鐘。
4. 打開 `Assets/Scenes/Campus3D.unity`，按 **Play**。
5. 選角色、調整外觀，按 **Start!** 開始。

### 操作方式

| 按鍵 | 功能 |
|---|---|
| W A S D | 移動 |
| Shift | 跑步 |
| 滑鼠右鍵拖曳 / 滾輪 | 旋轉 / 縮放鏡頭 |
| E | 互動（商店、朋友、事件、考試） |
| F | 上下電動車 |
| B | 叫電動車過來 |
| W / S / A / D、Space（騎車時） | 油門 / 煞車 / 轉向、急煞 |
| Tab | 打開手機 |
| M | 打開地圖 |
| K | 開關音樂 |
| N | 顯示 / 隱藏名字 |

跟著左上角的任務提示和黃色標記前往下一個地點。

### 檔案結構

| 路徑 | 內容 |
|---|---|
| `Assets/Scenes/Campus3D.unity` | 主場景 |
| `Assets/Scripts/Game3D/Campus3DGame.cs` | 遊戲主流程：每天行程、用餐、上課、打工、事件、考試、結局、分數 |
| `Assets/Scripts/Game3D/CampusWorld.cs`、`CampusBuildings.cs` | 用程式碼建出校園、道路、校門和建築 |
| `Assets/Scripts/Game3D/CampusCrowd.cs`、`NpcUmbrella.cs` | 走路和騎車的 NPC、下雨撐傘 |
| `Assets/Scripts/Game3D/Achievements.cs` | 20 個成就和 11 種結局 |
| `Assets/Scripts/Game3D/PoolGame.cs` | 撞球小遊戲 |
| `Assets/Scripts/Game3D/WeatherSystem.cs` | 每日天氣 |
| `Assets/Scripts/StatsModel.cs` | 四項數值與考試判定 |
| `Assets/Resources/EventCards/*.json` | **資料集**：事件卡（標題、故事、選項與對數值的影響） |
| `Assets/Resources/Campus3D/` | 角色模型與材質 |
| `Assets/Scripts/Editor/WindowsBuild.cs` | 選單 **Final Project → Build Windows (zip)**：打包遊戲並壓縮成 Release 用的 zip |
| `Tools/balance_sim.py` | 平衡模擬：每個角色、每種玩法各跑 1,000 個月（`python Tools/balance_sim.py Assets/Resources/EventCards`） |

### 組員分工

| 組員 | 主要負責 |
|---|---|
| 馮千華 | 報告、遊戲設計、3D 建模 |
| 王彥翔 | 報告、遊戲設計、3D 建模 |
| 游子寬 | 報告、遊戲設計 |
| 林歆育 | 報告、遊戲設計 |

### 致謝

- 遊戲引擎：Unity 6（Universal Render Pipeline、Input System）
- 角色模型：Quaternius 的 [Universal Base Characters](https://quaternius.com)（CC0）
- 開發過程使用 AI 助理 ChatGPT 與 Claude 協助。
