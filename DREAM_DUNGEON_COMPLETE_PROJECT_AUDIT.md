# DREAM DUNGEON — COMPLETE PROJECT AUDIT
## Mobile Features & Core Gameplay Analysis

- **Audit Date:** 2026-12-03
- **Audit Mode:** Read-Only Audit (Zero modifications made to any Unity project asset, script, scene, prefab, or setting)
- **Engine Version:** Unity `6000.5.8f1` (`5cb7df797b7d`)
- **Target Platform:** Android (Portrait 9:16, IL2CPP, ARM64, `minSdk 26`, `compileSdk 36`, AGP `9.0.0`)
- **Application ID:** `com.dreamdungeon.game` (`bundleVersion: 1.0`, `AndroidBundleVersionCode: 1`)

---

## 1. Executive Summary

**DREAM DUNGEON** is a substantial, feature-rich Unity 6 2D mobile dungeon-building and auto-battle game with **184 C# scripts** (167 runtime + 16 editor + 1 other), **3,664 non-meta asset files**, **8 scenes** (6 in Build Settings), **94 prefabs**, **84 ScriptableObject assets**, and **3 custom Android `.androidlib` plugins**.

### Overall Project Condition
- **Architecture & Breadth:** Strong. Core loops (Login → Main Menu → Mode Select → Dungeon Builder → Auto-Battle Raid → Rewards → Save/Cloud Save) are wired end-to-end with zero broken `m_Script` references (`0` missing scripts across all scenes and prefabs).
- **Monetization & Recent Expansions:** The **Complete Mock IAP Expansion** (5-tab Crystal Shop: Crystal Bundle, Resource Exchange, Starter Pack, Cosmetic Monster Skins, Resource Boosters) is implemented and integrated with Save/Cloud Save and Battle rewards, with all excluded features (Special/Magic/Boss/Advanced Room Packs, Boss/Rare Crystal Unlocks, Daily Login, Trap System, Real Google Play Billing) cleanly absent.
- **Key Risks Found:**
  1. **Core Gameplay Logic Bugs:** `BattleManager.OnBossDied` counts the *player's own defensive Boss* dying as `bossesDefeatedCount++`; `TreasureRoom` has zero gameplay effect in Battle; `QuestManager` / `AchievementManager` (`DontDestroyOnLoad`) do not re-subscribe to recreated scene-local managers (`RoomManager`, `CurrencyManager`, `DungeonProgressionManager`) after returning to `DungeonEditor` from `MainMenu`.
  2. **Mobile Platform Gaps:** No `Application.targetFrameRate = 60` (defaults to 30 FPS on Android), no `OnApplicationPause` auto-save/battle-pause, `AndroidMinifyRelease: 0`, zero SpriteAtlas/ObjectPool usage alongside 2,792 raw PNGs + 80 GIFs.
  3. **Unfinished Online Services:** Remote Push Notifications (`com.unity.services.push-notifications` not installed), Leaderboards (event fires with 0 subscribers), Remote Config (not installed), and Mailbox (enum/stub only).
  4. **Device Verification Needed:** Google Sign-In Web Client ID and Test Users were just aligned with Google Cloud Console (`dream-dungeon-516201`); needs fresh APK build & Android device verification alongside the new 5-tab Crystal Shop.

### System Status Rollup (34 Audited Systems)
| Status | Count |
|---|---:|
| **COMPLETE** | 8 |
| **NEEDS TESTING** | 14 |
| **PARTIAL** | 7 |
| **BROKEN** | 1 (sub-system bug in Boss death counting / scene re-subscription) |
| **NOT IMPLEMENTED** | 4 (Remote Push, Leaderboard, Remote Config, Mailbox/LiveOps Events) |

---

## 2. Project Structure

### Assets Directory Summary (3,664 non-meta files)
| Folder | File Count | Primary Contents |
|---|---:|---|
| `Assets/DREAM_DUNGEON` | 1,684 | Character sprites, 40 character prefabs, UI/art packs |
| `Assets/DREAM_DUNGEON_Animations_All` | 1,402 | Animation frames (`.png`), `.gif` previews (80), clips |
| `Assets/Scripts` | 167 | All runtime C# scripts (`namespace DreamDungeon`) |
| `Assets/Art` | 79 | Bosses, Demons, Elite, Special, Undead, UI art |
| `Assets/Prefabs` | 54 | Monsters (30), Adventurers (10), Bosses (7), UI (7) |
| `Assets/Data` | 38 | `RoomDatabase.asset`, `Rooms/` (4), `Monsters/` (30), configs |
| `Assets/DREAM_DUNGEON_Individual_Sprites` | 38 | Individual character sprites |
| `Assets/Resources` | 37 | `DreamDungeon/` runtime databases (`MonsterDatabase`, `BossDatabase`, `AdventurerDatabase`, `BattleConfiguration`, `AudioLibrary`, `UpgradeConfiguration`, `DreamDungeonUIAssetDatabase`, `Levels/DungeonLevel_1..10`) |
| `Assets/Cave_Dragon_Animations` | 37 | Dedicated Cave Dragon animation assets |
| `Assets/TextMesh Pro` | 37 | TMP shaders, fonts, resources |
| `Assets/Audio` | 36 | `.wav` BGM, SFX, Ambience clips |
| `Assets/Plugins` | 18 | `Android/` (`mainTemplate.gradle` + 3 `.androidlib` plugins: `DreamDungeonAuth`, `DreamDungeonNotifications`, `DreamDungeonShare`) |
| `Assets/Editor` | 16 | Scene builders, verification & automated test scripts |
| `Assets/Settings` | 8 | URP 2D renderer, pipeline assets, template scene |
| `Assets/Scenes` | 7 | 6 active build scenes + `DREAM_DUNGEON_AnimationTest.unity` |
| `Assets/Animations` / `Controllers` | 6 | `CaveDragon` `.anim` & `.controller` |

### Runtime Scripts by Namespace Folder (`Assets/Scripts/`, 167 `.cs` files)
- `UI` (37), `Core` (23), `Account` (13), `Battle` (11), `Data` (11), `Quest` (8), `Boss` (7), `Campaign` (6), `Screenshot` (6), `Economy` (5), `Achievement` (4), `Adventurer` (4), `Combat` (4), `Endless` (4), `Progression` (4), `Upgrade` (4), `WorldMap` (4), `Analytics` (3), `Notifications` (3), `Audio` (2), `Challenge` (2), `Difficulty` (2).

### Packages & Project Configuration
- **Packages (`Packages/manifest.json`):** URP `17.6.0`, Input System `1.20.0`, 2D Animation `15.1.0`, UGUI `2.5.0`, Unity Purchasing `5.5.1`, UGS Core `1.19.0`, Auth `3.9.0`, Cloud Save `3.4.2`, Cloud Code `2.10.4`, Analytics `6.1.1`, Android Logcat `1.4.7`, NativeGallery (GitHub), Visual Scripting `1.9.12` (unused), AI Assistant/Inference (`2.22.0-pre.1`/`2.6.1`), Microsoft GDK (`1.7.1`, unused on Android).
- **Project Settings (`ProjectSettings/ProjectSettings.asset`):**
  - Orientation: Portrait only (`defaultScreenOrientation: 0`, `allowedAutorotateToPortrait: 1`, Landscape disabled).
  - Input: New Input System only (`activeInputHandler: 1`).
  - Android: IL2CPP (`scriptingBackend.Android: 1`), ARM64 (`AndroidTargetArchitectures: 2`), `minSdk 26`, `targetSdk Auto (36)`, `useCustomMainGradleTemplate: 1`, `AndroidMinifyRelease: 0`, Custom Keystore configured (`D:/Gitproject/key/user.keystore`, alias `dreamdungeon`).
  - Scripting Defines (Android): `UGS_CORE_ENABLED;UGS_AUTH_ENABLED;UGS_CLOUDSAVE_ENABLED;UGS_CLOUDCODE_ENABLED;UGS_ANALYTICS_ENABLED;UNITY_IAP_ENABLED;UNITY_ANALYTICS_EVENT_LOGS;SENTIS_ANALYTICS_ENABLED;APP_UI_EDITOR_ONLY`.

---

## 3. Complete Core Gameplay Inventory

### System Status Table — Core Gameplay
| System | Status | Main Files | Integration | Evidence | Remaining Work |
|---|---|---|---|---|---|
| **Main Game Flow & Scene Nav** | COMPLETE | `BootLoader.cs`, `LoginSceneController.cs`, `MainMenuUI.cs`, `SelectGameModeUI.cs`, `SceneLoader.cs` | Connected across all 6 build scenes | `EditorBuildSettings.asset` lists `Boot -> LoginScene -> MainMenu -> ShopScene / DungeonEditor -> Battle` | Remove unused `GameModeSelectionUI` overlap |
| **Game Modes (Campaign / Endless / Challenge / Custom)** | NEEDS TESTING | `SelectedGameModeManager.cs`, `CampaignManager.cs`, `EndlessChallengeManager.cs`, `BattleManager.cs` | All 4 modes configure `BattleSession` and have separate per-mode save slots | `SaveManager.GetModeSaveKey(mode)` + `BattleManager.Finish()` handles all 4 branches | Verify mode switching & Campaign/Challenge defeat flows on device |
| **Dungeon Builder & Grid** | COMPLETE | `DungeonGrid.cs`, `DungeonCell.cs`, `RoomManager.cs`, `RoomPlacement.cs`, `DungeonPathfinder.cs`, `DungeonValidator.cs` | Full placement, rotation, move, remove, undo/redo, BFS pathfinding | `RoomManager.cs` validates bounds, overlap, Entrance-to-Core path, and JSON serialization | Optional: connect `TreasureRoom` gameplay bonus |
| **Room Shop & Upgrades** | PARTIAL | `RoomDatabase.asset`, `RoomShopManager.cs`, `RoomUpgradeManager.cs`, `RoomDetailsUI.cs` | Purchase & upgrade deduct Gold/Soul and persist `upgradeLevel` | `BattleManager.cs:225` only reads `coreRoom.upgradeLevel`; `TreasureRoom` & `MonsterRoom` `upgradeLevel` have no battle bonus | Give `TreasureRoom` & room upgrades tangible battle effects |
| **Dungeon Core & Facility Upgrades** | COMPLETE | `DungeonCoreUpgradeManager.cs`, `DungeonExpansionManager.cs`, `DungeonFacilityManager.cs`, `DungeonUpgradeUI.cs` | Scales Core HP/DEF, Grid size (9x9→17x17), Gold/Soul multipliers & capacity | `BattleManager.cs:213-225` & `:679-680` apply Core stats & Facility multipliers | Verify expansion grid reload across all 4 modes |
| **Monster System (Data, Placement, AI, Combat)** | COMPLETE | `MonsterDatabase.asset` (30), `MonsterInventoryManager.cs`, `MonsterPlacementManager.cs`, `MonsterBattleActor.cs` | Placed in Monster Rooms, serialized to `BattleSession`, attacks adventurers in Battle | `BattleManager.cs:499-506` ticks `MonsterBattleActor`; stats scale by level (`MaxHPAtLevel`, `AttackAtLevel`) | Consider Object Pooling for damage numbers/VFX |
| **Exclusive Monster Skins (Cosmetic)** | NEEDS TESTING | `CrystalShopManager.cs`, `MonsterBattleActor.cs`, `BossBattleActor.cs`, `DungeonBuilderRedesignUI.cs` | 8 cosmetic skins (zero stat impact), persisted locally & Cloud Save, applied in Battle & UI | `TryApplyEquippedSkinVisual()` tints `SpriteRenderer` only; stats untouched | Run Editor test suite & verify visual appearance in Battle on Android |
| **Adventurer & Wave System** | COMPLETE | `AdventurerDatabase.asset`, `AdventurerActor.cs`, `AdventurerAttack.cs`, `AdventurerMovement.cs`, `WaveManager.cs` | Spawns scaled waves (Standard, Campaign, Endless Elites/Bosses, Challenge), pathfinds to Core, fights defenders | `WaveManager.OnActorDied` fires `AdventurerDied` with unique `InstanceId` | Verify Endless wave scaling balance at wave 10+ |
| **Battle / Raid System** | PARTIAL | `BattleManager.cs`, `BattleSession.cs`, `BattleRewardCalculator.cs`, `BattleHUD.cs`, `BattleSpeedController.cs` | Transfers layout JSON, runs combat loop, calculates rewards (with Facilities & Boosters), restores Editor | **Bug:** `BattleManager.OnBossDied` (`:530-535`) increments `bossesDefeatedCount` when the *player's* Boss dies | Fix `bossesDefeatedCount` vs enemy boss tracking; add `OnApplicationPause` auto-pause |
| **Boss System** | PARTIAL | `BossDatabase.asset` (7), `BossPlacementManager.cs`, `BossSelectionUI.cs`, `BossBattleActor.cs`, `BossPhaseController.cs`, `BossSkillController.cs` | 7 bosses (`cave_dragon`..`demon_lord`), unlocked by Dungeon Level, placed in Boss Room, 2-phase combat + skills | `BossBattleActor.cs` runs phase 2 enrage & skills; `OnBossDied` stat attribution bug noted above | Fix `bossesDefeatedCount` attribution in `BattleManager.cs` |
| **Economy & Save System** | NEEDS TESTING | `CurrencyManager.cs`, `SaveManager.cs`, `DungeonProgressionManager.cs` | Per-mode local `PlayerPrefs` save slots + account-wide permanent state + `loadDepth` re-entrancy guard | Recent fixes prevent Back-button reset and separate saves for Campaign/Endless/Challenge/Custom | Test Back-button & mode-switching persistence on device; add `OnApplicationPause` save |
| **Quest & Achievement Systems** | PARTIAL | `QuestManager.cs`, `MainQuestManager.cs`, `DailyQuestManager.cs`, `WeeklyQuestManager.cs`, `AchievementManager.cs`, `QuestUIManager.cs`, `AchievementUIManager.cs` | Real-time kill tracking (`OnAdventurerDied`), battle result reporting, daily/weekly resets, permanent persistence | **Bug:** `DontDestroyOnLoad` `QuestManager`/`AchievementManager` guard `SubscribeToGameEvents()` with `if (subscribed) return;`, missing recreated scene-local managers after reload | Re-subscribe on `SceneManager.sceneLoaded` |

---

## 4. Complete Mobile Features Inventory

### System Status Table — Mobile Features & Online Services
| System | Status | Main Files | Integration | Evidence | Remaining Work |
|---|---|---|---|---|---|
| **Portrait 9:16 & Safe Area UI** | COMPLETE | `SafeAreaController.cs`, `ProjectSettings.asset`, all UI builders | Portrait locked; `SafeAreaController` adjusts `anchorMin`/`anchorMax` to `Screen.safeArea` | Used in `MainMenu`, `ShopSceneController`, `DungeonEditor`, `BattleHUD` | Test on notched / punch-hole & tall 20:9 Android screens |
| **Touch Input & Camera** | COMPLETE | `DungeonCameraController.cs`, `BattleCameraController.cs`, `RoomPlacement.cs` | New Input System (`activeInputHandler: 1`), drag threshold, zoom, tap-to-place | `ProjectSettings.asset:793` | Verify pinch-zoom responsiveness on Android |
| **Screenshot Capture & Gallery** | NEEDS TESTING | `ScreenshotManager.cs`, `GalleryManager.cs`, `ScreenshotOverlayUI.cs`, `ScreenshotPreviewUI.cs` | `WaitForEndOfFrame` capture, PNG encode, `NativeGallery` Android album `"DREAM DUNGEON"` | Reuses `com.yasirkula.nativegallery` + main-thread callback queue | Verify Android 13+ scoped storage permission on device |
| **Native Android Share** | NEEDS TESTING | `NativeShareManager.cs`, `DreamDungeonShare.androidlib` (`DreamDungeonFileProvider.java`, `DreamDungeonShareBridge.java`) | Zero-dependency `ContentProvider` + `ACTION_SEND` + `ClipData` URI permissions + ProGuard rules | Fixed `src/main/java`, `build.gradle`, `consumer-rules.pro` | Verify Share Sheet opens with PNG preview on Android |
| **Haptic Feedback / Vibration** | COMPLETE | `HapticManager.cs`, `AccountSettingsUI.cs`, `RoomManager.cs`, `DungeonCoreActor.cs`, `AudioManager.cs` | Android `Vibrator` / `VibrationEffect` JNI with 40ms rate-limit & user toggle | `HapticManager.cs:64-96` | Test toggle persistence on Android |
| **In-Game & Local Notifications** | NEEDS TESTING | `NotificationManager.cs`, `NotificationUI.cs`, `DreamDungeonNotifications.androidlib` (`DreamDungeonNotificationBridge.java`) | In-game banner, 50-item read/unread inbox, Android API 26+ `NotificationChannel`, API 33 `POST_NOTIFICATIONS` | `DreamDungeonNotificationBridge.java` compiled via `build.gradle` | Verify notification tap deep-link on Android |
| **Remote Push Notifications** | NOT IMPLEMENTED | `NotificationManager.cs` (`#if UGS_PUSH_NOTIFICATIONS_ENABLED`) | Guarded by `#if`; package `com.unity.services.push-notifications` not installed & define not set | `Packages/manifest.json` & `ProjectSettings.asset:694` | Install UGS Push package & configure FCM if remote push is needed |
| **UGS Init & Guest/Google Auth** | NEEDS TESTING | `UGSInitializationManager.cs`, `AuthenticationManager.cs`, `GuestLoginManager.cs`, `GoogleLoginManager.cs`, `AccountLinkManager.cs`, `DreamDungeonAuth.androidlib` | Anonymous auth, Credential Manager `GetSignInWithGoogleOption` + `GetGoogleIdOption` fallback, Guest→Google linking | Web Client ID updated to `401921726373-b0t5sbe3b1mt8lo3mtknnkc0mg526g6e...`; `wut2641za@gmail.com` added to Test Users | Build fresh APK & verify Google Sign-In + UGS token exchange on Android |
| **Player Database & Cloud Save** | NEEDS TESTING | `PlayerDatabaseManager.cs`, `PlayerDataModel.cs`, `SaveManager.cs` | UGS Cloud Save (`com.unity.services.cloudsave`), revision conflict check, retry backoff, per-mode `modeSaveSlots`, `crystalShopStateJson` union/max merge | `PlayerDatabaseManager.cs:316-365`, `:543-660` | Test multi-device sync & account linking on Android |
| **Mock IAP — Crystal Bundle** | NEEDS TESTING | `CrystalTransactionManager.cs`, `CrystalManager.cs`, `ShopSceneController.cs` | 5 Crystal packs (`crystal_100`..`crystal_5500`), fake purchase confirmation, dedup history | Preserved unchanged in Tab 1 of `ShopSceneController` | Verify end-to-end in Unity Editor & Android |
| **Mock IAP — Resource Exchange** | NEEDS TESTING | `CrystalShopManager.cs`, `CrystalShopProduct.cs`, `ShopSceneController.cs` | 6 Gold/Soul packs (`exchange_gold/soul_small/medium/large`), validation, atomic refund-on-fail | Exact catalog verified in static audit; Editor tests written | Run `Dream Dungeon > Run Crystal Shop Expansion Tests` in Unity |
| **Mock IAP — Starter Pack** | NEEDS TESTING | `CrystalShopManager.cs`, `ShopSceneController.cs` | One-time `starter_pack_new_player` (300 Crystal, 5,000 Gold, 200 Soul, `skin_cave_dragon_ember`) | Permanent `OWNED` lock + Cloud Save merge | Run Editor tests & verify restart persistence |
| **Mock IAP — Resource Boosters** | NEEDS TESTING | `CrystalShopManager.cs`, `BattleManager.cs`, `ShopSceneController.cs` | 4 boosters (`booster_gold/soul_2x_30m/2h`), duration-extension stacking capped at 2.0x, live `HH:MM:SS` timer, applied once to Raid rewards | Uses device UTC Unix timestamps (documented limitation vs server time) | Verify countdown & Raid 2x payout in Editor/Android |
| **Unity Analytics** | NEEDS TESTING | `AnalyticsManager.cs`, `DreamDungeonAnalyticsEvents.cs`, `AnalyticsTestPanelUI.cs` | UGS Analytics `6.1.1`, consent handling, dedup window, offline protection, event history | `UGS_ANALYTICS_ENABLED` active; tracks raids, builds, crystals | Verify events arrive in Unity Cloud Analytics dashboard |
| **Audio System** | COMPLETE | `AudioManager.cs`, `AudioLibrary.cs` | Scene-based BGM, SFX pooling/throttling, Ambience, persisted volume/mute settings | `AudioLibrary.asset` + 36 `.wav` clips | Verify audio compression settings for Android APK size |
| **Leaderboards** | NOT IMPLEMENTED | `EndlessChallengeManager.cs:100` (`OnLeaderboardScoreSubmitted`) | Event invoked on Endless/Challenge finish, **0 subscribers**, package not installed | `Packages/manifest.json` has no `com.unity.services.leaderboards` | Install UGS Leaderboards if ranked boards are desired |
| **Remote Config** | NOT IMPLEMENTED | None | Package not installed; zero code references | `Packages/manifest.json` | Optional P3 addition if live tuning is needed |
| **Mailbox / LiveOps Events** | NOT IMPLEMENTED | `NotificationManager.cs:255` (`NotifyNewMailboxMessage`), `NotificationModels.cs` | Enum/stub only; no Mailbox backend or UI | `NotificationTargetScreen.Mailbox` has no target screen | Optional P3 feature |
| **App Lifecycle (Pause/Resume)** | PARTIAL | `NotificationManager.cs:109` (`OnApplicationFocus`) | Only `NotificationManager` handles focus; `SaveManager` & `BattleManager` do not handle `OnApplicationPause` | 0 occurrences of `OnApplicationPause` in `Assets/Scripts/` | Add `OnApplicationPause(true)` auto-save & battle pause |
| **Mobile Performance & FPS** | PARTIAL | `ProjectSettings.asset`, all scripts | No `targetFrameRate = 60`, no `SpriteAtlas`, no `ObjectPool`, 230 `Find*` calls | Static scan results | Set 60 FPS, add SpriteAtlas, pool `DamageNumber`, enable R8 minify |

---

## 5. System Integration Map

1. **Login → Player Database → Cloud Save**
   - *Entry:* `BootLoader` → `LoginSceneController` → `AccountUIManager` → `AuthenticationManager` (`SignInAnonymouslyAsync` / `GoogleLoginManager.SignInWithGoogleAsync`).
   - *Data & Save:* `PlayerDatabaseManager.LoadOrCreatePlayerDataAsync()` loads `PlayerDataModel` from UGS Cloud Save (`com.unity.services.cloudsave`) and calls `ApplyModelToActiveGameSystems()`.
   - *Failure Points:* UGS Auth Google Provider Client ID must match `401921726373-b0t5sbe3b1mt8lo3mtknnkc0mg526g6e...`; offline login returns `NoInternet` cleanly.
2. **Main Menu → Game Mode Selection**
   - *Entry:* `MainMenuUI.Play()` → `SelectGameModeUI` → `SelectedGameModeManager.SelectMode(mode)` → `SceneLoader.Load("DungeonEditor")`.
   - *Data:* `SelectGameModeUI.RefreshAll()` peeks each mode's saved Gold & Level via `SaveManager.TryPeekModeSave(mode, out data)`.
3. **Dungeon Builder → Room Placement → Save Data**
   - *Entry:* `DungeonBuilderRedesignUI` / `RoomPlacement` → `RoomManager.TryPlace()` → `DungeonGrid` / `DungeonCell`.
   - *Save:* Persisted via `SaveManager.SaveGame()` to per-mode key `DreamDungeon_SaveData_<Mode>[_<PlayerId>]` and synced to `PlayerDatabaseManager.CurrentData.modeSaveSlots`.
   - *Risk:* `RoomManager.TryPlace` does not auto-save on every tile placement (only on Back/Raid/Inventory/Upgrade), so force-closing mid-build without pressing Back loses unsaved edits.
4. **Monster Placement → Monster Database → Battle**
   - *Entry:* `MonsterShopManager` → `MonsterInventoryManager` → `MonsterPlacementManager` → `RoomManager.TryPlaceMonster()`.
   - *Transfer:* `BattleSession.Begin*()` serializes `RoomManager.LayoutToJson()` + inventories; `BattleManager.SpawnMonsters()` instantiates `MonsterBattleActor` and calls `CrystalShopManager.TryApplyEquippedSkinVisual()`.
5. **Start Raid → Validation → Battle Scene**
   - *Entry:* `DungeonBuilderRedesignUI.OnStartDungeonClicked()` → `DungeonEditorUI.StartRaid()` / `CampaignManager` / `EndlessChallengeManager`.
   - *Validation:* Checks Entrance + Core + BFS path (`DungeonPathfinder.TryFindRoute`) before calling `BattleSession.Begin*()` and loading `Battle.unity`.
6. **Battle → Wave System → Rewards → Currency → Save**
   - *Flow:* `WaveManager` spawns `AdventurerActor`s → `AdventurerDied` fires real-time `DefeatAdventurer` to `QuestManager`/`AchievementManager` → `BattleManager.Finish()` computes `BattleRewardCalculator.Calculate()` (applying `DungeonFacilityManager` + `CrystalShopManager` 2x Gold/Soul boosters ONCE) → `BattleSession.SetResult()` → on return to `DungeonEditor`, `BattleSession.RestoreEditor()` restores progression, grants Gold/Soul/EXP, and saves via `SaveManager`.
7. **Room Upgrade → Currency Deduction → Room Stats**
   - *Flow:* `RoomDetailsUI` → `RoomUpgradeManager.TryUpgrade()` → `CurrencyManager.TrySpend()` → `RoomManager.TrySetUpgradeLevel()`.
   - *Gap:* `upgradeLevel` is saved and displayed, but only `coreRoom.upgradeLevel` is read in `BattleManager.cs`; `TreasureRoom` and `MonsterRoom` upgrades do not alter battle rewards or defender stats.
8. **Crystal Shop (Mock IAP) → Rewards / Skins / Boosters → Save**
   - *Flow:* `ShopSceneController` (5 tabs) → Confirmation Popup → `CrystalTransactionManager.ProcessFakePurchaseAsync()` (Tab 1) or `CrystalShopManager.TryPurchase*Async()` (Tabs 2–5) → `CrystalManager.TrySpendCrystalAsync()` → grant reward (with rollback on failure) → `SaveManager` + `PlayerDatabaseManager.RequestAutoSave()` → UI refresh + Result Popup.
9. **Achievement & Quest → Gameplay Events → Claim**
   - *Flow:* `BattleManager` / `QuestManager` / `AchievementManager` → `ReportObjectiveProgress()` / `ReportProgress()` → `Persist*Immediately()` → `QuestUIManager` / `AchievementUIManager` → `TryClaimReward()`.
   - *Gap:* `QuestManager`/`AchievementManager` event subscriptions to scene-local managers break after `DungeonEditor` scene reload (`if (subscribed) return;`).
10. **Screenshot → Save → Native Share**
    - *Flow:* `ScreenshotOverlayUI` → `ScreenshotManager.CaptureScreenshot()` → `ScreenshotPreviewUI` → `GalleryManager.SavePng()` (`NativeGallery`) / `NativeShareManager.SharePng()` → `DreamDungeonShareBridge.shareImage()` + `DreamDungeonFileProvider`.

---

## 6. Scene and Prefab Analysis

- **Build Scenes (6 enabled in `EditorBuildSettings.asset`):**
  1. `Assets/Scenes/Boot.unity` — Entry bootstrap (`BootLoader` → `LoginScene`).
  2. `Assets/Scenes/LoginScene.unity` — Dedicated UGS Guest/Google sign-in (`LoginSceneController`).
  3. `Assets/Scenes/MainMenu.unity` — Main menu, `SelectGameModeUI`, `MonsterCollectionUI`, `AccountUIManager`, `AccountSettingsUI`.
  4. `Assets/Scenes/ShopScene.unity` — 5-tab Crystal Shop (`ShopSceneController`).
  5. `Assets/Scenes/DungeonEditor.unity` — Dungeon Builder (`DungeonBuilder` GameObject hosts `RoomManager`, `CurrencyManager`, `SaveManager`, `DungeonProgressionManager`, `CampaignManager`, etc.; `DungeonEditorUI` + `DungeonBuilderRedesignUI`).
  6. `Assets/Scenes/Battle.unity` — Auto-battle scene (`BattleManager`, `WaveManager`, `BattleHUD`).
- **Non-Build Scenes (2):**
  - `Assets/Scenes/DREAM_DUNGEON_AnimationTest.unity` (developer animation sandbox; harmless, excluded from build).
  - `Assets/Settings/Scenes/URP2DSceneTemplate.unity` (Unity URP template scene).
- **Prefabs (94 total, 0 missing scripts):**
  - `Assets/Prefabs/Monsters/` (30), `Assets/Prefabs/Adventurers/` (10), `Assets/Prefabs/Bosses/` (7), `Assets/Prefabs/UI/` (7).
  - `Assets/DREAM_DUNGEON/Characters/Prefabs/` (40) — potential duplicate/unused art-pack prefabs alongside `Assets/Prefabs/Monsters` & `Adventurers` (verify before pruning).

---

## 7. Database and Save System Analysis

- **ScriptableObject Databases (all valid, 0 broken refs):**
  - `Assets/Data/RoomDatabase.asset` (6 rooms: Entrance, Core, MonsterRoom, TreasureRoom, BossRoom, Path — `MagicRoom` cleanly removed).
  - `Assets/Resources/DreamDungeon/MonsterDatabase.asset` (30 monsters).
  - `Assets/Resources/DreamDungeon/BossDatabase.asset` (7 bosses).
  - `Assets/Resources/DreamDungeon/AdventurerDatabase.asset`, `BattleConfiguration.asset`, `UpgradeConfiguration.asset`, `AudioLibrary.asset`, `DreamDungeonUIAssetDatabase.asset`, `Levels/DungeonLevel_1..10.asset`.
- **Save Architecture (`SaveManager.cs` + `PlayerDatabaseManager.cs`):**
  - **Per-mode local saves:** `DreamDungeon_SaveData_<Mode>[_<PlayerId>]` (4 independent slots: Campaign, Endless, Challenge, Custom, with legacy Campaign migration).
  - **Account-wide permanent keys:** `DreamDungeon_QuestData`, `DreamDungeon_AchievementData`, `DreamDungeon_CampaignData`, `DreamDungeon_EndlessChallengeData`, `DreamDungeon_CrystalShopState` (all player-ID scoped).
  - **Re-entrancy Protection:** `loadDepth` counter + `hasCompletedInitialLoad` prevents mid-load `SaveGame()` overwrites.
  - **Cloud Save:** `PlayerDataModel` (schema v2) stores `modeSaveSlots`, `currencyData`, `progressionData` (including `questSaveJson`, `achievementSaveJson`, `campaignSaveJson`, `endlessChallengeSaveJson`, `crystalShopStateJson`), `settingsData`, `notificationData`, `purchaseHistory`.

---

## 8. UGS Integration Analysis

- **Active & Compiled SDKs:** `Unity.Services.Core`, `Authentication`, `CloudSave`, `CloudCode`, `Analytics` (all defines active for Android & Standalone).
- **Initialization:** Centralized in `UGSInitializationManager` (single `UnityServices.InitializeAsync()`, reused by `AuthenticationManager`, `PlayerDatabaseManager`, `AnalyticsManager`).
- **Google Sign-In:** Uses `DreamDungeonAuth.androidlib` (`GetSignInWithGoogleOption` + `GetGoogleIdOption` fallback) + `androidx.credentials:1.3.0` + `googleid:1.1.1` in `Assets/Plugins/Android/mainTemplate.gradle`. Web Client ID now matches Google Cloud Console (`dream-dungeon-516201`), Test User added, Android Client SHA-1 configured.
- **Not Installed / Inactive:** `com.unity.services.push-notifications`, `com.unity.services.leaderboards`, `com.unity.services.remote-config`.

---

## 9. Monetization Analysis

- **Mock IAP Only (Zero real Google Play Billing):** `UnityIAPStoreBridge.cs` exists for `com.unity.purchasing`, while all active Shop flows use `CrystalTransactionManager.ProcessFakePurchaseAsync()` and `CrystalShopManager` (`TryPurchaseResourceExchangeAsync`, `TryPurchaseStarterPackAsync`, `TryPurchaseSkinAsync`, `TryPurchaseBoosterAsync`).
- **5-Tab Crystal Shop (`ShopSceneController.cs`):**
  1. `CRYSTAL`: 5 existing Crystal Bundles (`crystal_100`..`crystal_5500`) preserved unchanged + Purchase History.
  2. `EXCHANGE`: 6 Gold & Soul packs (`exchange_gold/soul_small/medium/large`).
  3. `STARTER`: One-time `starter_pack_new_player` (300 Crystal, 5,000 Gold, 200 Soul + `skin_cave_dragon_ember`).
  4. `SKINS`: 8 cosmetic-only Monster/Boss skins across Rare/Epic/Legendary/Limited Edition with preview tint, Buy/Equip/Unequip.
  5. `BOOSTERS`: 4 temporary 2x Gold / 2x Soul boosters (30m / 2h) with duration-extension stacking, live `HH:MM:SS` countdown, and UTC expiration persistence.
- **Limitations:** Booster timers rely on local device UTC clock (no server time endpoint yet); `ShopScene` updates Gold/Soul via `SaveManager.AddCurrencyToActiveModeSave` when `CurrencyManager` is not in scene.

---

## 10. Performance and Android Readiness

- **Strengths:** IL2CPP + ARM64, `minSdk 26`, `compileSdk 36`, AGP `9.0.0`, Java 17, 3 properly structured `.androidlib` plugins with `src/main/java`, `build.gradle`, and `consumer-rules.pro`; lightweight `Update()` count (only 12 `Update`/`FixedUpdate`/`LateUpdate` methods across 167 scripts).
- **Bottlenecks & Readiness Risks:**
  1. **30 FPS Default Cap:** `Application.targetFrameRate` is never set → Android defaults to 30 FPS.
  2. **No `SpriteAtlas` (0 files) & 2,792 raw `.png`s + 80 `.gif`s:** High draw-call and texture memory risk; `.gif` files in `Assets/DREAM_DUNGEON_Animations_All` should be audited to ensure they aren't packed into builds.
  3. **No Object Pooling (0 refs):** `DamageNumber.Spawn()` and adventurers/projectiles instantiate/destroy objects during intense Endless waves, risking GC spikes on low-end Android devices.
  4. **230 `FindAnyObjectByType` / `GameObject.Find` calls:** Mostly during `Awake`/`Start`/UI open (acceptable), but caching references reduces frame hitching when opening panels.
  5. **`AndroidMinifyRelease: 0`:** R8 code shrinking is disabled for Release builds (larger APK, unoptimized DEX).
  6. **No `OnApplicationPause` handling:** Backgrounding the app during Battle does not auto-pause or flush `SaveManager.SaveGame()`.

---

## 11. Bugs and Technical Risks

| Severity | Type | Status | Location & Evidence | Impact |
|---|---|---|---|---|
| **Critical** | Gameplay Logic Bug | **Confirmed** | `Assets/Scripts/Battle/BattleManager.cs:530-535` (`OnBossDied`) & `:555` | Increments `bossesDefeatedCount++` when the *player's own defensive Boss* dies, crediting `DefeatBoss` quests/achievements/rewards when the player's boss is killed. |
| **High** | Integration Bug | **Confirmed** | `Assets/Scripts/Quest/QuestManager.cs:678` & `Assets/Scripts/Achievement/AchievementManager.cs:486` | `DontDestroyOnLoad` managers guard `SubscribeToGameEvents()` with `if (subscribed) return;`. After reloading `DungeonEditor`, they stay subscribed to destroyed `RoomManager`/`CurrencyManager` instances, missing live build/spend events until next `SyncCumulativeObjectives()`. |
| **High** | Android Verification | **Needs Device Test** | `GoogleLoginManager.cs:22`, `DreamDungeonAuth.androidlib`, `mainTemplate.gradle` | Web Client ID was just fixed to match Google Cloud Console; UGS Dashboard Google Provider Client ID must also match `...b0t5sbe3b1mt8lo3mtknnkc0mg526g6e...` or UGS token exchange will fail. |
| **High** | Lifecycle / Data Loss | **Confirmed** | Project-wide (0 `OnApplicationPause` handlers) + `RoomManager.TryPlace` | Force-closing or backgrounding mid-build (without pressing Back) can lose unsaved room edits; backgrounding during Battle does not auto-pause. |
| **Medium** | Incomplete Feature | **Confirmed** | `Assets/Scripts/Battle/BattleManager.cs:225`, `TreasureRoom` refs | `TreasureRoom` has zero gameplay effect in Battle; upgrading `MonsterRoom`/`TreasureRoom`/`BossRoom` costs Gold without changing battle stats/rewards. |
| **Medium** | Mobile Performance | **Confirmed** | Project-wide (`targetFrameRate` unset, 0 `SpriteAtlas`, 0 `ObjectPool`) | Defaults to 30 FPS on Android; GC spikes in late Endless waves; unbatched UI/character sprites. |
| **Medium** | Time Tampering Risk | **Confirmed** | `CrystalShopManager.cs` (`UtcNowUnixProvider`) | Resource Booster timers use local device UTC clock; changing device time can extend/expire boosters. |
| **Medium** | Unused/Redundant Packages | **Confirmed** | `Packages/manifest.json` (`com.unity.microsoft.gdk`, `com.unity.visualscripting`, `com.unity.ai.assistant`) | Bloats Editor import time and project dependencies unnecessarily for an Android 2D game. |
| **Low** | Legacy UI Duplication | **Confirmed** | `AccountUIManager.cs:501`, `GameModeSelectionUI.cs`, `QuestNotificationUI.cs` | Legacy overlays coexist alongside newer `ShopSceneController`, `SelectGameModeUI`, and `NotificationUI`. |
| **Low** | Release Optimization | **Confirmed** | `ProjectSettings/ProjectSettings.asset:296` (`AndroidMinifyRelease: 0`) | Release APK is larger and unminified (though `consumer-rules.pro` files are now ready for R8). |

---

## 12. Duplicate / Unused / Disconnected Components

1. **Duplicate Crystal Shop UI:** `AccountUIManager.BuildCrystalShopOverlay()` (`AccountUIManager.cs:501`) duplicates Crystal Bundle purchasing from `ShopSceneController.cs` (only used as fallback if `ShopScene` is missing from Build Settings).
2. **Duplicate Mode Selection UI:** `GameModeSelectionUI.cs` (in `DungeonEditorUI`) overlaps with `SelectGameModeUI.cs` (in `MainMenuUI`).
3. **Duplicate Toast Notification UI:** `QuestNotificationUI.cs` overlaps with global `NotificationUI.cs`.
4. **Disconnected Event:** `EndlessChallengeManager.OnLeaderboardScoreSubmitted` is invoked (`:515`, `:635`) with zero listeners anywhere in the project.
5. **Stubbed Features:** `NotificationManager.NotifyNewMailboxMessage` / `NotificationTargetScreen.Mailbox` have no Mailbox UI/backend; `#if UGS_PUSH_NOTIFICATIONS_ENABLED` is dead code without the Push package.
6. **Potential Duplicate Art Assets:** `Assets/DREAM_DUNGEON/Characters/Prefabs` (40 prefabs) vs `Assets/Prefabs/Monsters` (30) + `Bosses` (7) + `Adventurers` (10), plus 80 `.gif` files in `Assets/DREAM_DUNGEON_Animations_All` (audit references before deleting).
7. **Unused Packages:** `com.unity.microsoft.gdk`, `com.unity.microsoft.gdk.tools`, `com.unity.visualscripting`.

---

## 13. Missing or Incomplete Features (Excluding Forbidden Scope)

*(Note: Boss/Rare Monster Crystal Unlocks, Special/Magic/Boss/Advanced Room Packs, Daily Login, Trap System, and Real Google Play Billing are explicitly excluded and NOT listed here.)*

- **Core Gameplay:** Meaningful battle effect for `TreasureRoom` and `RoomUpgradeManager` levels; accurate enemy-boss vs player-boss death tracking.
- **Mobile Platform:** `Application.targetFrameRate = 60`, `OnApplicationPause` auto-save & battle pause, R8 Release minification testing.
- **Online Services (Optional P3):** Remote Push Notifications (UGS Push + FCM), UGS Leaderboards for Endless/Challenge, Remote Config for live balancing, Server Time sync for Resource Boosters, Mailbox UI.

---

## 14. Recommended Fix Priority

- **P0 (Critical Bugs & Stability):**
  1. Fix `BattleManager.OnBossDied` so player's defensive boss dying does not increment `bossesDefeatedCount`.
  2. Fix `QuestManager` & `AchievementManager` to re-subscribe to scene-local managers on `SceneManager.sceneLoaded`.
  3. Build fresh APK & verify Google Sign-In + UGS Dashboard Web Client ID match (`...b0t5sbe3b1mt8lo3mtknnkc0mg526g6e...`) on Android.
  4. Run `Dream Dungeon > Run Crystal Shop Expansion Tests` in Unity Editor and verify all 12 tests pass with 0 Console errors.
- **P1 (Core Gameplay Functionality):**
  5. Implement `OnApplicationPause(true)` auto-save in `SaveManager` and auto-pause in `BattleManager` (plus auto-save on `RoomManager.TryPlace` / `TryRemove`).
  6. Give `TreasureRoom` and `RoomUpgradeManager` `upgradeLevel` real gameplay impact in `BattleManager` / `BattleRewardCalculator`.
- **P2 (Mobile Feature Completion):**
  7. Set `Application.targetFrameRate = 60` in `BootLoader` (with optional 30/60 FPS toggle in `AccountSettingsUI`).
  8. Test Screenshot Gallery save, Native Share Sheet, Local Notifications, Haptics, and 5-tab Crystal Shop on a physical Android device.
- **P3 (Player Retention & Online Services):**
  9. Connect `EndlessChallengeManager.OnLeaderboardScoreSubmitted` to UGS Leaderboards (or remove dead event); optionally add UGS Remote Config / Server Time for boosters.
- **P4 (Optimization & Polish):**
  10. Pack character/UI sprites into `SpriteAtlas`, add Object Pooling for `DamageNumber` & adventurers, remove unused packages (`microsoft.gdk`, `visualscripting`) and legacy duplicate UIs (`AccountUIManager.CrystalShopOverlay`, `GameModeSelectionUI`), and test `AndroidMinifyRelease: 1` with existing `consumer-rules.pro`.

---

## 15. Recommended Development Roadmap

1. **Sprint 1 (Stabilization & Android Verification — 2–3 days):** Complete all P0 items, run Unity Editor tests, build Android APK, test Login (Guest + Google + Linking), Per-mode Save/Back, 5-tab Crystal Shop, Screenshot/Share, and Notifications on device.
2. **Sprint 2 (Core Gameplay Depth — 3–4 days):** Complete P1 items (`TreasureRoom` Gold/Soul generation, Room Upgrade stat scaling, `OnApplicationPause` lifecycle safety, auto-save on edits).
3. **Sprint 3 (Mobile Performance & Polish — 3–4 days):** Complete P2 & P4 items (60 FPS target, SpriteAtlas, Object Pooling, R8 minification test, prune duplicate UIs & unused packages/GIFs).
4. **Sprint 4 (Online Services — Optional):** Complete P3 items (UGS Leaderboards for Endless/Challenge, Server Time for Boosters, Remote Push if desired).

---

## 16. File Inspection Coverage

| Category | Total Discovered | Inspected Directly | Coverage / Notes |
|---|---:|---:|---|
| **C# Runtime Scripts (`Assets/Scripts/`)** | 167 | ~52 read in full/key sections; all 167 scanned via regex/grep | Core, Battle, Boss, Economy, Account, Save, Quest, Achievement, Campaign, Endless, Screenshot, Notifications, Analytics, UI audited directly |
| **C# Editor Scripts (`Assets/Editor/`)** | 16 | 3 read (`CrystalShopExpansionTests.cs`, `Milestone1SceneBuilder.cs`, `ScreenshotSystemTests.cs`); all 16 inventoried | Remaining 13 are scene/test utility scripts not individually read line-by-line |
| **Scenes (`.unity`)** | 8 | `EditorBuildSettings.asset` + `DungeonEditor.unity` (key sections) + all 8 scanned for missing `m_Script` | Binary/YAML Inspector wiring of `Boot`, `LoginScene`, `MainMenu`, `ShopScene`, `Battle` not read line-by-line |
| **Prefabs (`.prefab`)** | 94 | All 94 inventoried by folder and scanned for broken `m_Script: {fileID: 0}` | Individual prefab transform/component hierarchies not opened in Unity Editor |
| **ScriptableObjects (`.asset`)** | 84 | `RoomDatabase`, `BossDatabase`, `MonsterDatabase`, all 30 Monsters & 7 Bosses metadata scanned | Individual `BattleConfiguration`, `AudioLibrary`, `DungeonLevel_1..10` values not all read individually |
| **Android Plugins (`Assets/Plugins/Android/`)** | 18 | 100% inspected (`mainTemplate.gradle` + all 3 `.androidlib` Java/Manifest/Gradle/ProGuard files) | Fully audited |
| **Configurations (`Packages/`, `ProjectSettings/`)** | 3 key files | `manifest.json`, `EditorBuildSettings.asset`, `ProjectSettings.asset`, `ProjectVersion.txt` | Fully audited |
| **Binary Art / Audio (`.png`, `.wav`, `.gif`, `.anim`)** | 3,273 | File counts & directory structure inventoried only | Binary media files cannot be semantically inspected via text CLI; runtime Unity Editor/Android Profiler required for texture/audio import compression verification |

*Note: No Unity Editor play-mode or Android device runtime tests were executed during this read-only audit; all findings are derived strictly from static inspection of project files.*
