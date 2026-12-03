# DREAM DUNGEON — EXISTING SYSTEMS FIX REPORT

**Project:** DREAM DUNGEON (`d:\Gitproject\GI331-329B-finalproject`)  
**Engine:** Unity 6 (`6000.5.8f1`)  
**Target Platform:** Android (Portrait 9:16, Safe Area)  
**Scope:** Fix bugs, complete existing core/Android systems, and optimize existing performance **without adding any new features** (no Leaderboards, Remote Config, Remote Push, Mailbox/LiveOps, Daily Login, Trap System, or Real IAP).

> **Verification Policy:** In strict compliance with Rule 20, no item is marked `PASS` based solely on static code inspection. Runtime compilation, Unity Editor MenuItem tests, Play Mode flows, and Android device tests are marked `NOT TESTED` or `BLOCKED` until executed by the developer in Unity 6 Editor / Android device.

---

## 1. ปัญหาก่อนแก้ไข (Issues Before Fix)

1. **P0 — Boss Death Counting:** `BattleManager.OnBossDied` นับ `BossBattleActor` (บอสฝั่งป้องกันของผู้เล่น) เป็น Boss ที่ถูกกำจัด และ `QuestManager`/`AchievementManager` ใช้เงื่อนไข fallback `HasPlacedBossInCurrentLayout()` ทำให้เควส/ความสำเร็จ `DefeatBoss` เพิ่มผิดพลาดแม้ไม่ได้ฆ่าบอสศัตรู
2. **P0 — Quest & Achievement Event Subscription:** `QuestManager` และ `AchievementManager` ที่เป็น `DontDestroyOnLoad` หยุดรับ Event จาก scene-local managers (`RoomManager`, `CurrencyManager`, `DungeonProgressionManager` ฯลฯ) หลังสลับฉากกลับเข้า `DungeonEditor`
3. **P0 — Google Login & UGS:** แอป Android แสดง error `[28444] Developer console is not set up correctly` เมื่อกด Sign In with Google เนื่องจากต้องตรวจจับคู่ SHA-1 / Package Name / Test Users บน Google Cloud Console & UGS Dashboard
4. **P0 — Crystal Shop Expansion Verification:** ต้องยืนยันการรันชุดทดสอบ `Dream Dungeon > Run Crystal Shop Expansion Tests` ทั้ง 12 เคสใน Unity Editor
5. **P1 — Application Pause & Auto Save:** `SaveManager` ไม่มี `OnApplicationPause` / `OnApplicationQuit`, `BattleManager` ไม่ pause อัตโนมัติเมื่อแอปเข้า Background, และ `RoomManager` (`TryPlace`, `TryRemove`, `TryMove`, `TryRotate`, `TryPlaceMonster`, `TryRemoveMonster`, `TryPlaceBoss`, `TryRemoveBoss`) ไม่เรียก Auto-Save หลังแก้ไข Layout สำเร็จ
6. **P1 — Room Upgrade Gameplay Effects:** การอัปเกรด `TreasureRoom`, `MonsterRoom` และ `BossRoom` หัก Gold/Soul ได้ แต่ไม่มีผลต่อ Battle และ `RoomDetailsUI` ไม่แสดงเปอร์เซ็นต์โบนัส
7. **P2 — Target Frame Rate:** ไม่มีการตั้งค่า `Application.targetFrameRate` ในโปรเจกต์ ทำให้ Android ทำงานที่ค่า default 30 FPS
8. **P3 — Object Pooling & Find Call Optimization:** `DamageNumber.Spawn` สร้าง `new GameObject` + `AddComponent<TextMesh>` + `Resources.GetBuiltinResource<Font>` และ `Destroy()` ทุกครั้งที่โจมตี และ `SaveManager` เรียก `FindAnyObjectByType<RoomInventoryManager>()` / `FindAnyObjectByType<MonsterInventoryManager>()` ทุกครั้งที่ Save
9. **P3 — SpriteAtlas / Packages / Legacy UI / R8:** ยังไม่มี `.spriteatlasv2`, มีแพ็กเกจที่อาจไม่จำเป็นใน `Packages/manifest.json`, และต้องตรวจสอบความเสี่ยงของ Legacy UI และ R8 Minification ก่อนลบ/เปิดใช้

---

## 2. สาเหตุของแต่ละปัญหา (Root Causes)

- **Boss Death Counting:** `BossBattleActor` มี `Team => CombatTeam.Monster` (ฝั่งผู้เล่น) แต่ `BattleManager.OnBossDied` ไม่ได้ตรวจ `actor.Team == CombatTeam.Adventurer` และไม่มี deduplication `HashSet<string>`
- **Quest & Achievement Subscriptions:** ไม่มี `SceneManager.sceneLoaded` listener และไม่เก็บ reference ของ manager เดิมเพื่อ unsubscribe ก่อน re-subscribe ตัวใหม่
- **Application Pause & Auto Save:** ไม่มี lifecycle hook `OnApplicationPause` ใน `SaveManager` และ `BattleManager`; `RoomManager` เรียกเพียง `RefreshLayout()` โดยไม่ได้ trigger `SaveManager.Instance?.SaveGame()`
- **Room Upgrade Effects:** `BattleManager.Finish()` ไม่ได้อ่าน `TreasureRoom.upgradeLevel` จาก `layout.rooms`; `BattleManager` ไม่ได้ส่ง `room.upgradeLevel` เข้า `MonsterBattleActor.Initialize()` และ `BossBattleActor.Initialize()`
- **30 FPS Default:** `BootLoader` ไม่ได้ตั้ง `QualitySettings.vSyncCount = 0` และ `Application.targetFrameRate = 60`
- **GC Spikes & Find Calls:** `DamageNumber` ไม่ใช้ Object Pool และไม่ cache `Font`; `SaveManager` ค้นหา Inventory Manager ใหม่ทุกครั้งที่ Save

---

## 3. รายการไฟล์ที่แก้ไข / สร้าง (Modified & Created Files)

| File | Action | Priority |
|---|---|---|
| `Assets/Scripts/Battle/BattleManager.cs` | Modified | P0, P1 |
| `Assets/Scripts/Battle/BattleRewardCalculator.cs` | Modified | P1 |
| `Assets/Scripts/Battle/BattleHUD.cs` | Modified | P1 |
| `Assets/Scripts/Battle/MonsterBattleActor.cs` | Modified | P1 |
| `Assets/Scripts/Boss/BossBattleActor.cs` | Modified | P1 |
| `Assets/Scripts/Quest/QuestManager.cs` | Modified | P0 |
| `Assets/Scripts/Achievement/AchievementManager.cs` | Modified | P0 |
| `Assets/Scripts/UI/DungeonEditorUI.cs` | Modified | P0 |
| `Assets/Scripts/UI/RoomDetailsUI.cs` | Modified | P1 |
| `Assets/Scripts/Core/SaveManager.cs` | Modified | P1, P3 |
| `Assets/Scripts/Core/RoomManager.cs` | Modified | P1 |
| `Assets/Scripts/Core/BootLoader.cs` | Modified | P2 |
| `Assets/Scripts/Combat/DamageNumber.cs` | Modified | P3 |
| `Assets/Editor/CoreGameplayFixTests.cs` | Created / Updated | P0–P3 |

---

## 4. รายละเอียดการแก้ไข (Fix Details)

### P0 — Critical Bugs
- **2.1 Boss Death Counting:** เปลี่ยนไปใช้ `enemyBossesDefeatedCount` + `countedEnemyBossIds` (`HashSet<string>`), ให้ `HandleBossActorDied(BossBattleActor)` นับเฉพาะ `CombatTeam.Adventurer`, เพิ่ม `RecordEnemyBossDefeated(string)` กันนับซ้ำ และลบ fallback `HasPlacedBossInCurrentLayout()` ใน `QuestManager` / `AchievementManager`
- **2.2 Quest & Achievement Event Subscription:** เพิ่ม `SceneManager.sceneLoaded`, เก็บ tracked reference ของ scene-local managers ทุกตัว, และเพิ่ม `RefreshSceneEventSubscriptions()` (เรียกอัตโนมัติเมื่อโหลดฉากและใน `DungeonEditorUI.EnsureMilestone7Systems()`) เพื่อ unsubscribe ตัวเก่าและ re-subscribe ตัวใหม่โดยไม่ซ้ำซ้อน
- **2.3 Google Login & UGS Verification:** ยืนยันว่า `GoogleLoginManager.cs` ใช้ Web Client ID `401921726373-b0t5sbe3b1mt8lo3mtknnkc0mg526g6e.apps.googleusercontent.com`, `mainTemplate.gradle` มี `androidx.credentials:1.3.0`, `credentials-play-services-auth:1.3.0`, `googleid:1.1.1`, และ `DreamDungeonGoogleSignInBridge.java` ใช้ `GetSignInWithGoogleOption` (ดูหัวข้อ 12 สำหรับขั้นตอนตรวจ SHA-1 / Package Name / UGS Dashboard บนเครื่องผู้พัฒนา)
- **2.4 Crystal Shop Verification:** ยืนยันว่า `Assets/Editor/CrystalShopExpansionTests.cs` มีครบ 12 เคสครอบคลุมทั้ง 5 Tabs, Crystal Deduction, Reward, Duplicate Purchase, Rollback, Save/Cloud Save และ Booster Duration พร้อมรันผ่านเมนู `Dream Dungeon > Run Crystal Shop Expansion Tests`

### P1 — Core Gameplay & Save
- **3.1 Application Pause & Auto Save:**
  - `SaveManager.cs`: เพิ่ม `OnApplicationPause(bool)`, `OnApplicationQuit()`, และ `SaveOnBackground()` พร้อม debounce `0.5s`, เคารพ `isSaving`, `loadDepth` (`IsLoading`) และ `hasCompletedInitialLoad` เพื่อป้องกัน Save ระหว่าง Load และป้องกัน Cloud Save ซ้ำซ้อน
  - `BattleManager.cs`: เพิ่ม `OnApplicationPause(bool)` / `HandleApplicationPause(bool)` เพื่อ Pause Battle เมื่อเข้า Background และ Resume เมื่อกลับมา (เคารพสถานะ Manual Pause เดิม และไม่ Reset Wave/HP/Reward)
  - `RoomManager.cs`: เพิ่ม `TriggerAutoSaveAfterEdit()` ใน `TryPlace`, `TryPlacePath`, `TryMove`, `TryRotate`, `TryRemove`, `TryPlaceMonster`, `TryRemoveMonster`, `TryMoveMonster`, `TryPlaceBoss`, `TryRemoveBoss` (บันทึกเฉพาะเมื่อแก้ไขสำเร็จ ไม่บันทึกทุก Frame)
- **3.2 Room Upgrade Gameplay Effects:**
  - **Treasure Room:** `Lv1: +5%` ถึง `Lv5: +25%` Gold Bonus สะสมสูงสุด `+100%` คำนวณใน `BattleRewardCalculator.ComputeGoldWithTreasureAndBooster` ครั้งเดียวครบทั้ง 4 โหมด (`Campaign`, `Endless`, `Challenge`, `Custom`) และแสดง breakdown (`Base Gold`, `Treasure Room Bonus`, `Booster Bonus`, `Total Gold`) ใน `BattleHUD`
  - **Monster Room:** `Lv1: 0%` ถึง `Lv5: +20%` Effective HP & Attack ใน `MonsterBattleActor` ไม่แก้ `MonsterData`, ไม่คิดซ้ำเมื่อ respawn, มอนสเตอร์นอกห้องได้ `0%`, Skin คงสถานะ Cosmetic Only
  - **Boss Room:** `Lv1: 0%` ถึง `Lv5: +20%` Effective HP & Attack ใน `BossBattleActor` ไม่แก้ `BossData` และเชื่อมต่อผ่าน `RoomUpgradeManager` เดิมโดยไม่สร้างระบบ Boss Upgrade ใหม่
  - **Core Room:** คงการทำงานของ `DungeonCoreUpgradeManager` เดิมไว้ครบถ้วน
  - **RoomDetailsUI:** แสดง Current Level, Current Effect, Next Level Effect และ Upgrade Cost สำหรับ `MonsterRoom`, `TreasureRoom` และ `BossRoom`

### P2 — Existing Android Features
- **4.1 Target Frame Rate:** เพิ่ม `BootLoader.ApplyDefaultFrameRate()` ตั้ง `QualitySettings.vSyncCount = 0` และ `Application.targetFrameRate = 60` ใน `BootLoader.Awake()`
- **4.2–4.5 Android Plugins Audit:** ยืนยันโครงสร้าง `DreamDungeonAuth.androidlib`, `DreamDungeonShare.androidlib`, `DreamDungeonNotifications.androidlib` ครบถ้วน (`src/main/java`, `AndroidManifest.xml`, `build.gradle`, `consumer-rules.pro`) พร้อมทดสอบบนอุปกรณ์ Android จริง

### P3 — Performance & Cleanup Audit
- **5.1 SpriteAtlas:** ตรวจพบว่ายังไม่มี `.spriteatlas` / `.spriteatlasv2` ในโปรเจกต์ แนะนำสร้างใน Unity Editor (4 กลุ่ม: `UI`, `Monsters`, `Bosses`, `Adventurers`) เพื่อไม่ให้เสี่ยง Missing Sprite หรือ Animation พังจากการเขียนไฟล์ YAML นอก Unity Editor
- **5.2 Object Pooling:** ปรับ `Assets/Scripts/Combat/DamageNumber.cs` เป็น Object Pool (สูงสุด 64 instances) พร้อม cache `LegacyRuntime.ttf` และ reset `elapsed`, `velocity`, `startColor`, `textMesh` ทุกครั้งที่ `Spawn`/`ReleaseToPool`
- **5.3 Find Call Optimization:** เพิ่ม cached references (`GetRoomInventory()`, `GetMonsterInventory()`) ใน `SaveManager.cs` ลดการเรียก `FindAnyObjectByType` ซ้ำทุกครั้งที่ Save
- **5.4 Legacy UI & Packages Audit (No Destructive Deletion Without Evidence):**
  - `QuestNotificationUI`, `GameModeSelectionUI`, `AccountUIManager`: **ยังถูกอ้างอิงใช้งานจริง** ใน `DungeonEditorUI.cs`, `DungeonEditor.unity`, `LoginSceneController.cs`, `MainMenuUI.cs`, `NotificationUI.cs` → **เก็บรักษาไว้ทั้งหมด**
  - Packages ที่สามารถพิจารณาลบผ่าน **Unity Package Manager** (เพื่อให้ `packages-lock.json` sync อัตโนมัติ): `com.unity.microsoft.gdk`, `com.unity.microsoft.gdk.tools`, `com.unity.visualscripting`, `com.unity.ai.assistant`, `com.unity.ai.inference`
- **5.5 Android R8 Minification:** ยืนยันว่าทั้ง 3 `.androidlib` มี `consumer-rules.pro` ป้องกัน R8 ตัด JNI bridge classes แล้ว แต่ยังคง **ปิด `AndroidMinifyRelease` ใน Production** ตามข้อกำหนดจนกว่าจะทดสอบ Release R8 build บนอุปกรณ์จริง

---

## 5. ระบบที่ได้รับผลกระทบ (Affected Systems)

- Battle & Combat (`BattleManager`, `BattleRewardCalculator`, `BattleHUD`, `MonsterBattleActor`, `BossBattleActor`, `DamageNumber`)
- Dungeon Editor & Room Upgrades (`RoomManager`, `RoomDetailsUI`, `DungeonEditorUI`)
- Progression & Tracking (`QuestManager`, `AchievementManager`)
- Persistence & Lifecycle (`SaveManager`, `BootLoader`)
- Editor Verification (`CoreGameplayFixTests`)

---

## 6. Compile Results

| Check | Status | Notes |
|---|---|---|
| Static C# syntax & delimiter (`{}`, `()`) balance across all 14 files | **NOT TESTED** (Static check OK; requires Unity C# compiler) | All modified files passed brace/paren balance (`0` mismatches), but `csc` / Unity 6 Editor compilation was not executed in this environment. |
| Unity 6 (`6000.5.8f1`) Editor Script Compilation | **NOT TESTED** | Must be verified by opening the project in Unity 6 Editor. |

---

## 7. Runtime Test Results

| Test Suite / Scenario | Status | Notes |
|---|---|---|
| `Dream Dungeon > Run Crystal Shop Expansion Tests` (12 Tests) | **NOT TESTED** | Requires Unity Editor execution. |
| `Dream Dungeon > Run Core Gameplay Fix Tests` (34 Assertions: M1–M4, Boss Room, 60 FPS, DamageNumber Pool) | **NOT TESTED** | Requires Unity Editor execution. |
| Unity Play Mode (MainMenu ↔ DungeonEditor ↔ Battle ↔ Result loop) | **NOT TESTED** | Requires interactive Play Mode test. |
| Application Pause / Background Auto-Save & Battle Resume | **NOT TESTED** | Requires Play Mode / Android device test. |

---

## 8. Android Build Results

| Build / Device Check | Status | Notes |
|---|---|---|
| Android APK / AAB Debug Build | **NOT TESTED** | Unity Android Build Pipeline not executed in this environment. |
| Android R8 Minification (`AndroidMinifyRelease`) Test Build | **NOT TESTED** | Kept disabled for production until runtime-verified on Android device. |
| Google Sign-In on Android Device (`[28444]` check) | **BLOCKED** | Requires developer to verify Android OAuth Client SHA-1 (Debug/Release keystore) & exact Package Name in Google Cloud Console and UGS Dashboard, then test on physical Android device. |
| Screenshot / Gallery / Native Share / Local Notifications / Haptics on Android | **NOT TESTED** | Requires physical Android device (Android 13+ recommended). |

---

## 9. Performance Before / After

| Metric | Before | After (Code Implementation) | Runtime Measurement Status |
|---|---|---|---|
| Target Frame Rate (Android) | Unset (30 FPS default) | `60 FPS` (`vSyncCount = 0`) in `BootLoader` | **NOT TESTED** (verify via Profiler / Android Logcat) |
| DamageNumber Allocations | `new GameObject` + `AddComponent<TextMesh>` + `Resources.GetBuiltinResource<Font>` + `Destroy` per hit | Pooled (up to 64 instances) + cached `Font` | **NOT TESTED** (verify GC Alloc in Unity Profiler) |
| SaveManager Inventory Lookup | `FindAnyObjectByType` ×2 on every `SaveGame()` | Cached references with null re-lookup | **NOT TESTED** |
| SpriteAtlas Draw Calls & Texture Memory | 0 SpriteAtlases | Creation deferred to Unity Editor Sprite Packer to avoid breaking animations | **NOT TESTED** |

---

## 10. Regression Test Results

| Category | Status | Notes |
|---|---|---|
| Core Gameplay (4 Modes: Campaign, Endless, Challenge, Custom, Rooms, Monsters, Bosses, Battle, Currency) | **NOT TESTED** | Code preserves all 4 modes and existing managers; verify in Unity Play Mode. |
| Account & Save (Guest, Google, Linking, Player Database, Cloud Save, Per-mode Save) | **NOT TESTED** | No SaveData schema breaking changes; verify in Play Mode + Android. |
| Progression (Quest, Achievement, Boss, Campaign, Endless) | **NOT TESTED** | Verify after Editor ↔ Battle scene transitions. |
| Existing Mobile Features (9:16, Safe Area, Touch, Screenshot, Gallery, Share, Haptics, Notifications, Audio, Pause/Resume) | **NOT TESTED** | Verify on Android device. |
| Existing Shop (All 5 Tabs) | **NOT TESTED** | Verify via `Run Crystal Shop Expansion Tests` + Play Mode. |

---

## 11. ปัญหาที่แก้ไม่สำเร็จ / ข้อจำกัดสภาพแวดล้อม (Unresolved / Environment Limits)

1. **Git Backup Commit (`BLOCKED`):** ไม่สามารถรัน `git commit` ภายใต้ sandbox ได้ (`fatal: Unable to create .git/index.lock: Permission denied`) — ผู้พัฒนาควรรัน `git commit` บนเครื่องโดยตรง
2. **Google Sign-In Error `[28444]` (`BLOCKED`):** โค้ด Android bridge และ `mainTemplate.gradle` ครบถ้วนแล้ว แต่ error `[28444] Developer console is not set up correctly` เกิดจากการตั้งค่าฝั่ง Google Cloud Console / UGS Dashboard (SHA-1 ของ keystore ที่ใช้ build APK ต้องตรงกับ Android OAuth Client ID และ Package Name)
3. **SpriteAtlas Creation (`NOT TESTED`):** ไม่ได้สร้างไฟล์ `.spriteatlasv2` แบบ manual นอก Unity Editor เพื่อป้องกัน Missing Sprite / Animation พัง ตามข้อกำหนดข้อ 5.1

---

## 12. รายการที่ยังไม่ได้ทดสอบ (Developer Action Checklist)

1. **Git Backup:** รัน `git status` และ `git commit` เก็บ snapshot ก่อนเริ่มทดสอบใน Unity
2. **Unity 6 Editor Compilation & Automated Tests:**
   - เปิดโปรเจกต์ใน Unity `6000.5.8f1` ตรวจว่า Compile ผ่าน `0 errors`
   - รัน **`Dream Dungeon > Run Crystal Shop Expansion Tests`** (ตรวจ 12/12 PASS)
   - รัน **`Dream Dungeon > Run Core Gameplay Fix Tests`** (ตรวจ 34/34 PASS)
3. **Google Cloud Console & UGS Dashboard (แก้ `[28444]`):**
   - ตรวจ `Package Name` ใน Unity (`Project Settings > Player > Android > Identification`)
   - ดึง `SHA-1` จาก keystore ที่ใช้ build (Debug/Release) แล้วตรวจว่ามี Android OAuth 2.0 Client ID ที่ตรงทั้ง Package Name และ SHA-1 ในโปรเจกต์ Google Cloud เดียวกับ Web Client ID `401921726373-b0t5sbe3b1mt8lo3mtknnkc0mg526g6e.apps.googleusercontent.com`
   - ตรวจ UGS Dashboard > Authentication > Identity Providers > Google ให้ใช้ Web Client ID เดียวกัน
4. **Unity Editor Optional Cleanup & Atlas:**
   - ลบแพ็กเกจที่ไม่ได้ใช้ (`Microsoft GDK`, `Visual Scripting`, `AI Assistant`) ผ่าน **Unity Package Manager** (หากไม่ใช้งาน)
   - สร้าง SpriteAtlas ใน Unity Editor (`UI`, `Monsters`, `Bosses`, `Adventurers`) และทดสอบ Animation ทุกตัว
5. **Android Device Runtime Test:**
   - ทดสอบ 60 FPS, App Pause/Resume ระหว่าง Battle, วางห้อง/มอนสเตอร์แล้วปิดแอปเปิดใหม่
   - ทดสอบ Guest Login, Google Login, Guest → Google Linking, Cloud Save
   - ทดสอบ Screenshot/Gallery, Native Share, Local Notifications (Android 13+), Haptics
   - ทดสอบ Release Build แบบเปิด `AndroidMinifyRelease` แยกต่างหากก่อนใช้จริงใน Production
