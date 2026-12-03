# DREAM DUNGEON — CORE GAMEPLAY FIX REPORT (4 MILESTONES)

**Project:** DREAM DUNGEON (`d:\Gitproject\GI331-329B-finalproject`)  
**Engine:** Unity 6 (`6000.5.8f1`)  
**Target Platform:** Android (2D Portrait 9:16, Safe Area)  
**Scope:** Fix 4 core gameplay systems while preserving all existing managers, databases, UI screens, Game Modes (`Campaign`, `Endless`, `Challenge`, `Custom`), and Save / Cloud Save architecture.

---

## 1. Executive Summary

| Milestone | System | Root Cause | Implementation Status | Runtime Verification |
|---|---|---|---|---|
| **Milestone 1** | Boss Death Counting | `BattleManager.OnBossDied` counted `BossBattleActor` (player's defensive boss, `CombatTeam.Monster`) as a defeated boss, and `QuestManager` / `AchievementManager` fell back to checking `HasPlacedBossInCurrentLayout()` on victory. | **Implemented** | **NOT TESTED** (Unity Editor / Android runtime pending) |
| **Milestone 2** | Quest & Achievement Event Subscription | `DontDestroyOnLoad` `QuestManager` and `AchievementManager` subscribed once to scene-local managers (`RoomManager`, `CurrencyManager`, etc.) without unsubscribing destroyed references or re-subscribing when returning to Dungeon Editor. | **Implemented** | **NOT TESTED** (Unity Editor / Android runtime pending) |
| **Milestone 3** | Treasure Room Battle Effect | Placed `TreasureRoom`s had no effect on battle Gold rewards and no reward breakdown in `BattleHUD`. | **Implemented** | **NOT TESTED** (Unity Editor / Android runtime pending) |
| **Milestone 4** | Monster Room Upgrade Battle Effect | `MonsterRoom.upgradeLevel` was saved and upgradeable but never passed to `MonsterBattleActor.Initialize`, and `RoomDetailsUI` did not show room bonus percentages. | **Implemented** | **NOT TESTED** (Unity Editor / Android runtime pending) |

---

## 2. Milestone 1 — Fix Boss Death Counting

### Root Cause
1. In `Assets/Scripts/Battle/BattleManager.cs`, `OnBossDied(BossBattleActor)` incremented `bossesDefeatedCount` whenever a player's defensive `BossBattleActor` (`CombatTeam.Monster`) died.
2. In `Assets/Scripts/Quest/QuestManager.cs` and `Assets/Scripts/Achievement/AchievementManager.cs`, `NotifyBattleResult` checked `if (bossesDefeated > 0 || (victory && HasPlacedBossInCurrentLayout()))`, causing `DefeatBoss` quests/achievements to advance even when no enemy boss was defeated.

### Changes Made
- **`Assets/Scripts/Battle/BattleManager.cs`**
  - Replaced `bossesDefeatedCount` with `enemyBossesDefeatedCount`, a deduplication `HashSet<string> countedEnemyBossIds`, and property `public int EnemyBossesDefeatedCount => enemyBossesDefeatedCount + (waveManager != null ? waveManager.BossUnitDefeatedCount : 0);`.
  - Updated `OnBossDied(BossBattleActor)` → `public void HandleBossActorDied(BossBattleActor)` to only count actors whose `Team == CombatTeam.Adventurer` (player defensive bosses belong to `CombatTeam.Monster` and are strictly ignored).
  - Added `public bool RecordEnemyBossDefeated(string enemyBossInstanceId)` with deduplication so the same enemy boss cannot be counted twice.
  - Updated `RefreshLiveScore()`, `Finish(bool victory)`, and `ResetBattleState()` to use `EnemyBossesDefeatedCount` / `enemyBossesDefeatedCount`.
- **`Assets/Scripts/Quest/QuestManager.cs` & `Assets/Scripts/Achievement/AchievementManager.cs`**
  - Removed the `HasPlacedBossInCurrentLayout()` fallback in `NotifyBattleResult`, advancing `DefeatBoss` strictly when `bossesDefeated > 0`.

---

## 3. Milestone 2 — Fix Quest & Achievement Event Subscription

### Root Cause
`QuestManager` and `AchievementManager` persist across scenes via `DontDestroyOnLoad`, whereas `RoomManager`, `CurrencyManager`, `DungeonProgressionManager`, `DungeonCoreUpgradeManager`, `DungeonExpansionManager`, `DungeonFacilityManager`, `RoomShopManager`, and `MonsterShopManager` are scene-local. After returning from Battle to Dungeon Editor, old references became destroyed/null and new scene-local managers were never subscribed.

### Changes Made
- **`Assets/Scripts/Quest/QuestManager.cs`**
  - Added `using UnityEngine.SceneManagement;` and registered `SceneManager.sceneLoaded += OnSceneLoaded` in `OnEnable` (unregistered in `OnDisable` / `OnDestroy`).
  - Added tracked instance fields (`subscribedCurrency`, `subscribedProgression`, `subscribedCoreUpgrade`, `subscribedExpansion`, `subscribedFacility`, `subscribedRoom`, `subscribedRoomShop`, `subscribedMonsterShop`).
  - Added `public void RefreshSceneEventSubscriptions()` which cleanly unsubscribes previous references (guarded against destroyed Unity objects) and subscribes to current scene-local managers without duplicating handlers.
- **`Assets/Scripts/Achievement/AchievementManager.cs`**
  - Applied the identical tracked-reference + `SceneManager.sceneLoaded` + `RefreshSceneEventSubscriptions()` lifecycle pattern.
- **`Assets/Scripts/UI/DungeonEditorUI.cs`**
  - Invoked `QuestManager.Instance?.RefreshSceneEventSubscriptions()` and `AchievementManager.Instance?.RefreshSceneEventSubscriptions()` inside `EnsureMilestone7Systems()` when Dungeon Editor initializes.

---

## 4. Milestone 3 — Implement Treasure Room Battle Effect

### Design & Balance Formula
- **Per-Room Bonus (`BattleRewardCalculator.GetTreasureRoomGoldBonusRateForLevel`):**
  - Level 1: `+5%`
  - Level 2: `+10%`
  - Level 3: `+15%`
  - Level 4: `+20%`
  - Level 5: `+25%`
- **Multi-Room Stacking & Cap (`BattleRewardCalculator.CalculateTreasureRoomGoldBonusRate`):**
  - Additive across all placed Treasure Rooms (`room != null && room.isPlaced && room.roomType == DungeonRoomType.TreasureRoom`).
  - Capped at `+100%` (`MaxTreasureRoomGoldBonusRate = 1.0f`).
- **Booster Stacking Without Double-Counting (`BattleRewardCalculator.ComputeGoldWithTreasureAndBooster`):**
  - `treasureBonusGold = Round(baseGold * clampedTreasureRate)`
  - `afterTreasure = baseGold + treasureBonusGold`
  - `finalGold = Round(afterTreasure * Max(1f, boosterMultiplier))`
  - `boosterBonusGold = Max(0, finalGold - afterTreasure)`

### Changes Made
- **`Assets/Scripts/Battle/BattleRewardCalculator.cs`**: Added constants and pure static helpers above.
- **`Assets/Scripts/Battle/BattleManager.cs`**: Computed `treasureGoldBonusRate` once in `Finish(bool victory)` and applied `ComputeGoldWithTreasureAndBooster` once across all 4 modes (**Endless**, **Challenge**, **Campaign**, and **Standard Raid / Custom**). Final Gold flows through `BattleSession.SetResult(...)` into existing `CurrencyManager` + `SaveManager` / Cloud Save.
- **`Assets/Scripts/Battle/BattleHUD.cs`**: Extended `ShowResult(...)` with optional `baseGold`, `treasureBonusGold`, and `boosterBonusGold` parameters; displays `Base Gold`, `Treasure Room Bonus`, `Booster Bonus` (when active), and `Total Gold` inside the existing `RewardBox` with `resizeTextForBestFit` enabled for 9:16 portrait mobile safety.
- **`Assets/Scripts/UI/RoomDetailsUI.cs`**: Displays current and next-level `Battle Gold Bonus` for `TreasureRoom`.

---

## 5. Milestone 4 — Implement Monster Room Upgrade Battle Effect

### Design & Balance Formula
- **Per-Room Stat Bonus (`MonsterBattleActor.GetMonsterRoomStatBonusRate`):**
  - Level 1: `0%`
  - Level 2: `+5%` HP & Attack
  - Level 3: `+10%` HP & Attack
  - Level 4: `+15%` HP & Attack
  - Level 5: `+20%` HP & Attack
- **Safety Guarantees:**
  - Calculated as **effective stats** (`ComputeEffectiveMaxHP`, `ComputeEffectiveAttack`) — `MonsterData` ScriptableObject base stats (`maxHP`, `attack`, `defense`) are **never mutated**.
  - Re-initializing an actor (respawn/retry) recomputes from base stats — **never compounds or double-applies**.
  - Monsters outside placed `MonsterRoom`s receive `hostMonsterRoomLevel = 1` (`0%` bonus).
  - Monster Skins (`CrystalShopManager.TryApplyEquippedSkinVisual`) remain 100% cosmetic.

### Changes Made
- **`Assets/Scripts/Battle/MonsterBattleActor.cs`**: Added static calculation helpers, read-only inspection properties (`AttackStat`, `HostRoomLevel`, `AppliedRoomBonusRate`), and backward-compatible optional parameter `int hostMonsterRoomLevel = 1` on `Initialize(...)`.
- **`Assets/Scripts/Battle/BattleManager.cs`**: Passes `(room.roomType == DungeonRoomType.MonsterRoom && room.isPlaced) ? Mathf.Max(1, room.upgradeLevel) : 1` when spawning each defender monster.
- **`Assets/Scripts/UI/RoomDetailsUI.cs`**: Displays Current Level, `Monster Buff: +X% HP & ATK`, `Next Level Buff: +Y% HP & ATK`, and Upgrade Cost inside the existing Room Details window.

---

## 6. Files Modified & Created

| File Path | Action | Summary |
|---|---|---|
| `Assets/Scripts/Battle/BattleManager.cs` | Modified | M1 enemy boss counting + deduplication; M3 Treasure Room Gold bonus across all 4 modes; M4 passes `hostMonsterRoomLevel` to `MonsterBattleActor.Initialize`. |
| `Assets/Scripts/Battle/BattleRewardCalculator.cs` | Modified | M3 Treasure Room bonus calculation, `+100%` cap, and `ComputeGoldWithTreasureAndBooster`. |
| `Assets/Scripts/Battle/BattleHUD.cs` | Modified | M3 Gold breakdown display (`Base Gold`, `Treasure Room Bonus`, `Booster Bonus`, `Total Gold`) in existing `RewardBox`. |
| `Assets/Scripts/Battle/MonsterBattleActor.cs` | Modified | M4 effective HP/ATK calculation from Monster Room upgrade level without mutating `MonsterData`. |
| `Assets/Scripts/Quest/QuestManager.cs` | Modified | M1 removed `HasPlacedBossInCurrentLayout()` fallback; M2 tracked scene-local subscriptions + `SceneManager.sceneLoaded` + `RefreshSceneEventSubscriptions()`. |
| `Assets/Scripts/Achievement/AchievementManager.cs` | Modified | M1 removed `HasPlacedBossInCurrentLayout()` fallback; M2 tracked scene-local subscriptions + `SceneManager.sceneLoaded` + `RefreshSceneEventSubscriptions()`. |
| `Assets/Scripts/UI/DungeonEditorUI.cs` | Modified | M2 invokes `RefreshSceneEventSubscriptions()` on `QuestManager` and `AchievementManager` on editor init. |
| `Assets/Scripts/UI/RoomDetailsUI.cs` | Modified | M3 & M4 displays current & next-level bonuses for `MonsterRoom` and `TreasureRoom`. |
| `Assets/Editor/CoreGameplayFixTests.cs` | Created | Automated Unity Editor test suite (`Dream Dungeon/Run Core Gameplay Fix Tests`) covering M1–M4. |

---

## 7. Automated Test Suite

An NUnit-free Unity Editor test runner was added at `Assets/Editor/CoreGameplayFixTests.cs`.  
To execute inside Unity 6 Editor:
1. Open the project in Unity `6000.5.8f1`.
2. Wait for script compilation to finish with 0 errors.
3. Click **`Dream Dungeon -> Run Core Gameplay Fix Tests`** from the top menu bar.
4. Inspect the Console for `[CoreGameplayFixTests] Completed: 27 PASSED, 0 FAILED.`

---

## 8. Verification Matrix (Honest Status)

| Check | Status | Notes |
|---|---|---|
| Static code & API signature verification | **PASS** | Verified all referenced classes, fields (`MonsterData.maxHP`/`attack`, `DungeonRoomInstanceData.isPlaced`/`upgradeLevel`/`roomType`), and method signatures. |
| Delimiter / brace / parenthesis balance check | **PASS** | All modified and created `.cs` files checked for balanced `{}` and `()`. |
| No duplicate managers / UI / Trap / MagicRoom added | **PASS** | Reused existing managers, UI panels, and save architecture exclusively. |
| Unity 6 Editor C# Compilation | **NOT TESTED** | Unity Editor was not launched in this environment; verify in Unity Editor. |
| `CoreGameplayFixTests.RunAll()` execution | **NOT TESTED** | Requires running `Dream Dungeon -> Run Core Gameplay Fix Tests` in Unity Editor. |
| Unity Play Mode (Editor → Battle → Editor loop) | **NOT TESTED** | Requires interactive Play Mode verification in Unity Editor. |
| Android APK Build & Device Runtime Test | **NOT TESTED** | Requires Android build & device testing. |

---

## 9. Regression Protection & Preserved Systems

- **Save / Cloud Save / Per-Mode Slots (`Campaign`, `Endless`, `Challenge`, `Custom`):** No SaveData schema changes were required because `DungeonRoomInstanceData.upgradeLevel` and `isPlaced` are already persisted by `SaveManager` and `PlayerDatabaseManager`.
- **Crystal Shop & Monster Skins:** Active Gold/Soul Boosters stack cleanly with Treasure Room bonus without double-counting; Monster Skins remain strictly cosmetic.
- **Room Systems:** `RoomDatabase`, `RoomUpgradeManager`, `DungeonCoreUpgradeManager`, `RoomPlacement`, and `DungeonFacilityManager` were preserved intact.
- **No Removed Systems Reintroduced:** Zero Trap System or Magic Room code added.

---

## 10. Recommended Manual Verification Checklist (Unity Editor & Android)

1. **M1 (Boss Death Counting):** Place Cave Dragon in Boss Room → enter Battle where Cave Dragon dies (no enemy boss killed) → verify `DefeatBoss` Quest/Achievement does **not** advance. Then defeat an enemy Wave Boss → verify it advances by exactly `+1`.
2. **M2 (Quest/Achievement Re-subscription):** Play a Battle → return to Dungeon Editor → build/upgrade a room or spend/earn Gold → verify Quest & Achievement progress updates immediately once (no duplicate increments, no `MissingReferenceException`).
3. **M3 (Treasure Room Gold Bonus):** Run a Battle with 0 Treasure Rooms vs 1 Lv1 (`+5%`) vs Lv5 (`+25%`) Treasure Room (and optionally with 2x Gold Booster) → verify `BattleHUD` displays `Base Gold`, `Treasure Room Bonus`, `Booster Bonus`, and `Total Gold`, and that Gold persists after restarting the game.
4. **M4 (Monster Room Upgrade Buff):** Inspect a Monster Room in `RoomDetailsUI` → verify `+0%` to `+20%` HP & ATK bonus text → upgrade room → enter Battle → verify monsters inside that room spawn with higher HP & ATK while monsters outside Monster Rooms and `MonsterData` asset values remain unchanged.
