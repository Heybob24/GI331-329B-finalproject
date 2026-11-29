# DREAM DUNGEON — COMPLETE PROJECT AUDIT REPORT (CURRENT VERSION)

**วันที่ตรวจสอบ:** 2026-11-29  
**โหมดการตรวจสอบ:** AUDIT ONLY (ไม่มีการแก้ไข Script, Prefab, Scene, Save, Build Settings หรือ Packages)  
**Unity Version:** `6000.5.8f1 (5cb7df797b7d)`  
**Platform เป้าหมาย:** Android Mobile (2D URP, Portrait 9:16)

---

## A. Project Overview

### 1. ข้อมูลโปรเจกต์และโครงสร้าง
- **Product Name:** `DREAM DUNGEON` (`bundleVersion: 1.0`, `AndroidBundleVersionCode: 1`)
- **UGS Project:** `cloudProjectId: b5e79264-149b-42f8-ac0a-1a1c092d1524`, `organizationId: heywut`
- **Render Pipeline:** URP 2D (`com.unity.render-pipelines.universal: 17.6.0`)
- **Input System:** New Input System Only (`activeInputHandler: 1`, `com.unity.inputsystem: 1.20.0`, 0 Legacy Input API calls)
- **จำนวนไฟล์ใน `Assets/` (ไม่รวม `.meta`):** 3,690 ไฟล์
  - **Scenes (`.unity`):** 9 ไฟล์ (7 ฉากอยู่ใน Build Settings + 2 ฉากไม่อยู่ใน Build Settings คือ `DREAM_DUNGEON_AnimationTest.unity` และ `Assets/Settings/Scenes/URP2DSceneTemplate.unity`)
  - **C# Scripts (`.cs`):** 179 ไฟล์ (Runtime `Assets/Scripts/`: 164 ไฟล์, Editor: 15 ไฟล์, Duplicate Public Types: 0)
  - **Prefabs (`.prefab`):** 94 ไฟล์ (Monsters: 30, Bosses: 7, Adventurers: 10, UI/อื่นๆ: 47)
  - **ScriptableObjects / Assets (`.asset`):** 84 ไฟล์
  - **Animation Clips (`.anim`):** 205 ไฟล์ | **Animator Controllers (`.controller`):** 42 ไฟล์
  - **Audio Files (`.wav/.mp3/.ogg`):** 36 ไฟล์ | **AudioMixers (`.mixer`):** 0 ไฟล์
  - **Images (`.png/.jpg`):** 2,828 ไฟล์ | **Materials:** 2 ไฟล์ | **SpriteAtlases:** 0 ไฟล์ | **StreamingAssets:** ไม่มี
- **Native Android Plugins (`Assets/Plugins/Android/`):**
  1. `DreamDungeonAuth.androidlib` (`DreamDungeonGoogleSignInBridge.java`)
  2. `DreamDungeonNotifications.androidlib` (`DreamDungeonNotificationBridge.java`, ขอสิทธิ์ `POST_NOTIFICATIONS`)
  3. `DreamDungeonShare.androidlib` (`DreamDungeonShareBridge.java` + `DreamDungeonFileProvider.java`)

### 2. Packages ที่ติดตั้ง (`Packages/manifest.json`)
- **UGS:** `com.unity.services.core` (1.19.0), `com.unity.services.authentication` (3.9.0), `com.unity.services.cloudsave` (3.4.2), `com.unity.services.cloudcode` (2.10.4), `com.unity.services.analytics` (6.1.1)
- **Commerce / Mobile:** `com.unity.purchasing` (5.5.1), `com.yasirkula.nativegallery` (Git URL)
- **2D / UI:** `com.unity.2d.animation`, `aseprite`, `psdimporter`, `sprite`, `spriteshape`, `tilemap`, `tilemap.extras`, `com.unity.ugui`, `com.unity.inputsystem`
- **Packages ที่ไม่ได้ติดตั้ง:** `com.unity.services.remote-config`, `com.unity.services.push-notifications`, `com.unity.mobile.notifications`, และ **Google Play Games Plugin** (ไม่พบทั้งใน `manifest.json` และ `Assets/Plugins`)

### 3. Build Settings (`ProjectSettings/EditorBuildSettings.asset`)
1. `Assets/Scenes/Boot.unity` (enabled)
2. `Assets/Scenes/LoginScene.unity` (enabled)
3. `Assets/Scenes/MainMenu.unity` (enabled)
4. `Assets/Scenes/ShopScene.unity` (enabled)
5. `Assets/Scenes/DungeonEditor.unity` (enabled)
6. `Assets/Scenes/Battle.unity` (enabled)
7. `Assets/Scenes/SampleScene.unity` (enabled — ฉากตัวอย่างเริ่มต้นที่ควรเอาออกก่อน Release)

### 4. การตรวจสอบ Compilation และ Integrity (หลักฐานปัจจุบัน)
- Roslyn `csc.dll` (`6000.5.8f1`):
  - `Assembly-CSharp` (Editor/Standalone, 164 ไฟล์): **0 Errors**
  - `Assembly-CSharp` (`UNITY_ANDROID`, 164 ไฟล์): **0 Errors**
  - `Assembly-CSharp-Editor` (15 ไฟล์): **0 Errors**
- Scene GUID Integrity ทั้ง 8 ฉากหลักใน `Assets/Scenes/`: **0 Broken GUIDs / 0 Missing Scripts**

---

## B. System Status Summary

| System | Status | Evidence | Problems | Notes |
|---|---|---|---|---|
| Project Compilation & Scene Integrity | COMPLETE | `csc.dll` 0 errors (Editor + Android + EditorTests), 0 broken GUIDs ใน 8 ฉาก | มี `SampleScene.unity` ค้างใน Build Settings | ผ่านการตรวจ Static & GUID |
| Main Menu & Game Navigation | COMPLETE - NEED DEVICE TEST | `MainMenuUI.cs`, `SelectGameModeUI.cs`, `SceneLoader.cs`, ปุ่ม Play/Monsters/Shop/Settings/Back เชื่อมจริง | ต้องทดสอบ Flow ย้อนกลับทุกหน้าใน Play Mode/Android | รองรับ Return-to-Mode-Select |
| Game Mode System (Campaign / Endless / Challenge / Custom) | COMPLETE - NEED DEVICE TEST | `CampaignManager`, `EndlessChallengeManager`, `ChallengeData` (6 ด่าน), `SelectedGameModeManager` | ไม่มีปุ่ม/ข้อมูล Trap แล้ว (Challenge 2 ปรับเป็น `challenge_lone_defender`) | Logic ครบทั้ง 4 โหมด |
| Dungeon Builder | COMPLETE - NEED DEVICE TEST | `RoomManager`, `RoomPlacement`, `DungeonGrid`, `DungeonValidator`, `DungeonBuilderRedesignUI` (2 แท็บ Rooms/Monsters) | Trap System ถูกนำออกถาวรแล้ว; ต้องตรวจ UX การลาก/ซูมบนจอจริง | ปัญหา Path/Room/Reset/Transfer ถูกแก้ในโค้ดแล้ว |
| Room System | COMPLETE - NEED DEVICE TEST | `RoomDatabase.asset` (7 ห้อง), `RoomShopManager`, `RoomInventoryManager`, `RoomUpgradeManager` | `DungeonRoomType` คงเลข Enum (`MagicRoom=5, BossRoom=6, Path=7`) | ไม่มี `trap_room` แล้ว |
| Path System | COMPLETE - NEED DEVICE TEST | `DungeonPathfinder`, `DungeonValidator`, `RoomManager.TryPlacePath` (ฟรีไม่เสีย Gold) | ต้องทดสอบ Edge Case เส้นทางซับซ้อนบนมือถือ | ตรวจ Connectivity ก่อน Start Raid |
| Monster System (30 ตัว + 7 Bosses) | COMPLETE - NEED DEVICE TEST | `MonsterDatabase` (30), `BossDatabase` (7), Prefabs 30+7 ตัวมี Animator+Controller ครบ 100%, Cave Dragon 5 คลิปจริง (32 เฟรม) | ยังไม่มี Play Mode verification หลัง re-import เฟรม Cave Dragon | 0 Missing Animator/Controller |
| Monster Skin & Cosmetic Collection | NOT IMPLEMENTED | ค้นหา `Skin`/`Cosmetic` ใน `Assets/Scripts/` พบ 0 ไฟล์ | ยังไม่มี Catalog, Ownership, Equip, Preview, Save หรือ Asset สกิน | อยู่ในแผนพัฒนา (รวม Cave Dragon Skin & Core Skin) |
| Dungeon Core | COMPLETE - NEED DEVICE TEST | `DungeonCoreActor.cs`, `DungeonCoreUpgradeManager.cs`, เสียง `Core_Damage` | ยังไม่มี Core Skin Integration | รองรับ HP/DEF/Upgrade/Victory/Defeat |
| Adventurer System | COMPLETE - NEED DEVICE TEST | `AdventurerDatabase` (10 ตัว), `AdventurerActor`, `AdventurerAttack`, `WaveManager`, Prefabs 10/10 มี Animator | ต้องทดสอบ Balance/Targeting ใน Play Mode | รองรับ Melee/Ranged/Magic + Faction Passive |
| Auto Battle & Combat | COMPLETE - NEED DEVICE TEST | `BattleManager`, `BattleDungeonRenderer`, `BattleSession`, `MonsterBattleActor`, `BossBattleActor`, `BattleHUD` | ตัด Trap Logic ออกหมดแล้ว; ตรวจ guard ไม่ให้ Start Raid ซ้ำ | คัดลอก Layout ผ่าน JSON ไม่แก้ Editor Data |
| Guest Login (UGS Anonymous Auth) | COMPLETE - NEED DEVICE TEST | `AuthenticationManager.cs`, `GuestLoginManager.cs`, `UGS_AUTH_ENABLED` active | ต้องทดสอบบนอุปกรณ์จริง + UGS Environment | ใช้ `SignInAnonymouslyAsync()` จริง |
| Google Login & Account Linking | PARTIAL | `GoogleLoginManager.cs`, `AccountLinkManager.cs`, `DreamDungeonGoogleSignInBridge.java` | `googleWebClientId` เป็นค่าว่าง `""`, ยังไม่มี Android `applicationIdentifier` จริง, ไม่มี `google-services.json`, ยังไม่ได้ยืนยัน OAuth/SHA-1 | โค้ด Bridge พร้อม แต่ Config ภายนอกยังไม่เสร็จ |
| Google Play Games Integration | NOT IMPLEMENTED | ไม่พบ Google Play Games Plugin ใน `manifest.json`, `Assets/Plugins` หรือ `Assets/Scripts` | ยังไม่ได้ติดตั้ง Plugin และยังไม่ได้ตั้งค่า Google Play Console | ขัดกับสมมติฐานเดิมว่าติดตั้ง Plugin แล้ว |
| Player Database & Local/Cloud Save | COMPLETE - NEED DEVICE TEST | `SaveManager.cs`, `PlayerDatabaseManager.cs` (CloudSave + Revision Conflict Detection), `DungeonLayoutData.FromJson` กรอง legacy `trap_room` | มีระบบ Save ซ้อน 2 ชั้น (`SaveManager` local + `PlayerDatabaseManager` cloud) ต้องทดสอบ Conflict/Sync บนเครื่องจริง | มี `StaleRevisionConflict` guard |
| Currency System (Gold / Soul / Crystal) | COMPLETE - NEED DEVICE TEST | `CurrencyManager.cs`, `CrystalManager.cs`, `CrystalTransactionManager.cs` | ต้องตรวจการ Sync Crystal ระหว่าง `ShopScene` กับ `DungeonEditor` บนเครื่องจริง | ป้องกันค่าติดลบและมี Event แจ้ง UI |
| Shop & IAP (Crystal Shop) | MOCK | `ShopSceneController.cs` (Fake IAP / Demo Shop — No Real Payment), `CrystalTransactionManager.cs` (5 แพ็กเกจ) | `UnityIAPStoreBridge.cs` มีโครงสร้างไว้แต่ `ShopSceneController` ใช้ Mock Purchase ตาม Design Decision | ตรงตามนโยบาย Mock/Fake Purchase |
| Achievement System | COMPLETE - NEED DEVICE TEST | `AchievementDatabase.cs`, `AchievementManager.cs`, `AchievementUIManager.cs`, เชื่อม `NotificationManager` & `SaveManager` | นำ `ach_trap_master` ออกแล้ว; ต้องทดสอบ Trigger & Claim Reward ใน Play Mode | ป้องกันรับรางวัลซ้ำ |
| Screenshot System | COMPLETE - NEED DEVICE TEST | `ScreenshotManager.cs`, `GalleryManager.cs`, `ScreenshotOverlayUI.cs`, `ScreenshotPreviewUI.cs`, `com.yasirkula.nativegallery` | ต้องทดสอบการบันทึกเข้า Android Gallery และ Permission บน Android 13+ จริง | ซ่อน UI ระหว่างจับภาพได้ |
| Native Sharing (Android Share Sheet) | COMPLETE - NEED DEVICE TEST | `NativeShareManager.cs`, `DreamDungeonShareBridge.java`, `DreamDungeonFileProvider.java` | Authority อ้างอิง `${applicationId}.dreamdungeon.fileprovider` — ต้องแก้ `applicationIdentifier` ก่อนทดสอบบนเครื่องจริง | แยกออกจาก Screenshot System ชัดเจน |
| Audio System | PARTIAL | `AudioManager.cs`, `AudioLibrary.cs` (36 ไฟล์เสียงจริงใน `Assets/Audio/`), เชื่อมเรียกใช้ใน 19 สคริปต์ | ไม่มี `AudioMixer` (`.mixer` = 0 ไฟล์) ใช้ควบคุม Volume ผ่าน AudioSource โดยตรง; ต้องตรวจว่าทุก Scene เปลี่ยนเพลงไม่ซ้อนกันใน Play Mode | ไฟล์เสียงจริงครบตามระบบที่เหลือ |
| Local Notifications | COMPLETE - NEED DEVICE TEST | `NotificationManager.cs`, `NotificationUI.cs`, `DreamDungeonNotificationBridge.java` (`POST_NOTIFICATIONS` + `NotificationChannel`) | ต้องทดสอบสิทธิ์ Android 13+ และการแตะเปิดเกมบนเครื่องจริง | แยก Manager ออกจาก UI |
| Push Notifications (UGS / FCM) | NOT IMPLEMENTED | `com.unity.services.push-notifications` ไม่ได้ติดตั้ง, `UGS_PUSH_NOTIFICATIONS_ENABLED` ไม่ได้เปิด, ไม่มี `google-services.json` | โค้ด `#if UGS_PUSH_NOTIFICATIONS_ENABLED` ไม่ทำงานจริงในบิลด์ปัจจุบัน | ทำงานเฉพาะ Local + In-game Notification |
| Remote Config | NOT IMPLEMENTED | `com.unity.services.remote-config` ไม่ได้ติดตั้ง, 0 references ในโค้ด | ยังไม่มีระบบ Remote Config | — |
| Unity Analytics | COMPLETE - NEED DEVICE TEST | `AnalyticsManager.cs`, `DreamDungeonAnalyticsEvents.cs` (5 Custom Events), `UGS_ANALYTICS_ENABLED` active, `StartDataCollection()` | ต้องยืนยัน Event เข้า UGS Dashboard จริงบนอุปกรณ์ | มี Validation + Deduplication |
| Mobile Features (Touch / SafeArea / Haptics) | PARTIAL | New Input System Touch/Pinch (`DungeonCameraController`, `DungeonGrid`, `RoomPlacement`), `SafeAreaController` (35 สคริปต์ UI) | **ไม่มี Haptic Feedback / Vibration** (0 hits), ต้องทดสอบ Touch/Pinch จริงบน Android | Lock Portrait 9:16 แล้ว |
| Settings | PARTIAL | `AccountSettingsUI.cs`: Master/Music/SFX/Ambience Sliders, Mute, Graphics Quality, Notification Toggles (Push/Ach/Event/Reward) | **ไม่มี Language Setting** และ **ไม่มี Vibration Toggle** | บันทึกค่าผ่าน PlayerPrefs/Save |

---

## C. Completed Systems

1. **Project Compilation & Scene/Asset Integrity (`COMPLETE`)**
   - ผ่านการคอมไพล์ C# ทั้งหมด 179 ไฟล์ (164 Runtime + 15 Editor) ด้วย Roslyn `csc.dll` ของ Unity `6000.5.8f1` ทั้งโหมด Editor/Standalone และ `UNITY_ANDROID` โดย **0 Errors**
   - Scene ทั้ง 8 ฉากใน `Assets/Scenes/` มี **0 Broken GUIDs** และ **0 Missing Scripts**
   - Trap System ถูกนำออกถาวรอย่างสมบูรณ์ (**0 Dangling Trap GUIDs**)

### ระบบที่พัฒนาครบตามโค้ดแต่ต้องยืนยันบนอุปกรณ์จริง (`COMPLETE - NEED DEVICE TEST`)
- **Main Menu & Navigation**, **Game Mode System** (Campaign/Endless/Challenge/Custom), **Dungeon Builder**, **Room System** (7 ห้อง), **Path System**, **Monster & Boss System** (30 Monsters + 7 Bosses รวม Cave Dragon 5 คลิปจริง), **Dungeon Core**, **Adventurer System** (10 ตัว), **Auto Battle & Combat**, **Guest Login (UGS Anonymous)**, **Player Database & Local/Cloud Save**, **Currency System** (Gold/Soul/Crystal), **Achievement System**, **Screenshot System**, **Native Sharing (Android)**, **Local & In-game Notifications**, **Unity Analytics**

---

## D. Partial Systems

1. **Google Login & Account Linking (`PARTIAL`)**
   - มี `GoogleLoginManager.cs`, `AccountLinkManager.cs`, `AuthenticationManager.SignInWithGoogleAsync/LinkWithGoogleAsync` และ `DreamDungeonGoogleSignInBridge.java` ครบแล้ว
   - **สิ่งที่ยังไม่เสร็จ:** `googleWebClientId` ใน `GoogleLoginManager` ยังว่าง (`""`), `ProjectSettings.asset` ยังไม่มี Android Package Name จริง, ไม่มี `google-services.json`, และยังไม่ได้ผูก OAuth Client ID + SHA-1 บน Google Cloud / UGS Dashboard
2. **Audio System (`PARTIAL`)**
   - มี `AudioManager.cs`, `AudioLibrary.cs`, ไฟล์เสียงจริง 36 ไฟล์ใน `Assets/Audio/` และเชื่อม `AudioManager.Instance` ใน 19 สคริปต์หลักแล้ว
   - **สิ่งที่ยังขาด:** ยังไม่มี `AudioMixer` (`.mixer` = 0 ไฟล์) จึงควบคุมระดับเสียงผ่าน AudioSource โดยตรง
3. **Mobile Features (`PARTIAL`)**
   - รองรับ Portrait Lock, `SafeAreaController` (35 UI scripts), และ Touch/Pinch Zoom ผ่าน New Input System แล้ว
   - **สิ่งที่ยังขาด:** ยังไม่มี Haptic Feedback / Vibration และยังไม่ได้ทดสอบบนเครื่อง Android จริง
4. **Settings (`PARTIAL`)**
   - มี Master/Music/SFX/Ambience Sliders, Mute, Graphics Quality และ Notification Toggles ครบแล้ว
   - **สิ่งที่ยังขาด:** ไม่มี Language Selector และไม่มี Vibration Setting

---

## E. UI Only

- ไม่พบระบบที่มีเฉพาะ UI โดยไม่มี Logic ผูกเลยในเวอร์ชันปัจจุบัน (ปุ่มใน Main Menu, Shop, Dungeon Builder, Settings, Notifications, Screenshot, Quests, Achievements ล้วนมี Controller/Manager ผูกอยู่)

---

## F. Mock Systems

1. **Shop & IAP (`ShopSceneController.cs` + `CrystalTransactionManager.cs`)**
   - ยืนยันว่าเป็น **Mock / Fake Purchase (Demo Shop — No Real Payment)** ตามนโยบายโปรเจกต์
   - มี 5 แพ็กเกจ Crystal (`crystal_100` ถึง `crystal_5500`), Confirmation Popup, Purchase History และการเพิ่มยอด Crystal ผ่าน `CrystalManager` + `PlayerDatabaseManager`
   - หมายเหตุ: `com.unity.purchasing` (5.5.1) และ `UnityIAPStoreBridge.cs` มีอยู่ในโปรเจกต์ แต่หน้า `ShopSceneController` ทำงานในโหมด Mock Purchase ไม่ได้ตัดเงินจริงผ่าน Google Play Billing

---

## G. Broken Systems

- **ไม่พบระบบที่ Compile Error หรือ Missing Script/Reference ในระดับ Static Audit**
- **ความเสี่ยงระดับใช้งานจริงที่ยังทำงานไม่ได้ทันที (Runtime Blocker บน Android):**
  - **Google Sign-In บน Android** จะคืน Error `"Google Web Client ID is not configured"` ทันทีที่กด เพราะ `googleWebClientId` เป็นค่าว่างและยังไม่ได้ตั้งค่า Android Package Name + OAuth SHA-1

---

## H. Not Implemented

1. **Monster Skin & Cosmetic Collection** (รวม Cave Dragon Skin และ Dungeon Core Skin) — 0 ไฟล์ใน `Assets/Scripts/`
2. **Google Play Games Plugin & Console Integration** — ไม่พบ Plugin ใน `Packages/manifest.json` หรือ `Assets/Plugins/`
3. **Push Notifications (UGS Push / Firebase FCM)** — ไม่ได้ติดตั้ง `com.unity.services.push-notifications` และไม่มี `google-services.json`
4. **Remote Config** — ไม่ได้ติดตั้ง `com.unity.services.remote-config` และไม่มีโค้ดรองรับ
5. **Haptic Feedback / Vibration & Language Settings** — ไม่มีในโค้ดปัจจุบัน

---

## I. Bugs & Technical Issues

| # | Bug / Issue | Severity | File / Location | Root Cause | Recommended Fix |
|---|---|---|---|---|---|
| 1 | Android `applicationIdentifier` ยังไม่ถูกตั้งค่าจริง (ค้างเป็น `Standalone: com.DefaultCompany.2D-URP`) | **CRITICAL** | `ProjectSettings/ProjectSettings.asset` | ยังไม่ได้กรอก Android Package Name เฉพาะของเกม | ตั้งค่า `applicationIdentifier` ของ Android เช่น `com.dreamdungeon.game` ก่อนทดสอบ Google Sign-In, FileProvider Share และ Build APK/AAB |
| 2 | `googleWebClientId` เป็นค่าว่าง ทำให้ Google Login ใช้งานไม่ได้ | **HIGH** | `Assets/Scripts/Account/GoogleLoginManager.cs` (L22) | ยังไม่ได้กรอก OAuth 2.0 Web Client ID จาก Google Cloud / UGS | กรอก Web Client ID, ตั้งค่า SHA-1 ใน Google Cloud Console และเปิด Google Identity Provider บน UGS Dashboard |
| 3 | `SampleScene.unity` ยังเปิดอยู่ใน Build Settings | **MEDIUM** | `ProjectSettings/EditorBuildSettings.asset` | ฉาก Template เดิมไม่ได้ถูกเอาออก | ปิดหรือลบ `SampleScene.unity` ออกจาก Build Settings |
| 4 | Duplicate UI Assets Folder (36 PNG ซ้ำกัน) | **MEDIUM** | `Assets/DREAM_DUNGEON_UI_Assets_Unity/` ซ้ำกับ `Assets/Art/UI/DREAM_DUNGEON_UI_Assets/` | นำเข้า UI Pack แล้วคัดลอกไปไว้ใน `Assets/Art/UI/` โดยไม่ได้ลบโฟลเดอร์ต้นฉบับ | ตรวจ GUID reference แล้วลบโฟลเดอร์ซ้ำเพื่อลดขนาดโปรเจกต์/APK |
| 5 | ไม่มี SpriteAtlas และ AudioMixer | **MEDIUM** | `Assets/` (0 `.spriteatlas`, 0 `.mixer`) | ยังไม่ได้จัดทำ Optimization/Routing Assets | สร้าง SpriteAtlas สำหรับ UI/Characters และสร้าง AudioMixer 4 กลุ่ม (Master/Music/SFX/Ambience) |
| 6 | โฟลเดอร์ว่าง/ค้างในโปรเจกต์ (`Assets/DREAM_DUNGEON_Audio_Pack`, `Assets/Scripts/Utilities`) | **LOW** | `Assets/` | เหลือหลังย้ายไฟล์เสียงเข้า `Assets/Audio/` | ลบโฟลเดอร์ว่างที่ไม่ใช้งานเพื่อความเป็นระเบียบ |
| 7 | `DreamDungeonUIAssetImporter.cs` L185 ยังมี Slice Rect `"Icon_SpikeTrap"` ใน Sprite Sheet | **LOW** | `Assets/Editor/DreamDungeonUIAssetImporter.cs` | ช่องภาพใน Sprite Sheet `Icon_Monsters_Set.png` เดิมมีไอคอนอยู่ (ไม่ได้ผูกเข้า Database แล้ว) | ไม่กระทบการทำงาน สามารถคงไว้หรือปรับ Sprite Sheet ในรอบ Art Cleanup |

---

## J. Data & Security Risks

1. **Dual Save Architecture (`SaveManager.cs` vs `PlayerDatabaseManager.cs`):**
   - โปรเจกต์มีทั้ง Local JSON Save (`SaveManager`) และ Cloud Save (`PlayerDatabaseManager` + `CloudSaveService`) ซึ่งแม้จะมี `revision` conflict detection (`StaleRevisionConflict`) แต่ต้องทดสอบสถานการณ์ Offline → Online, Switch Account (Guest → Google), และ Logout → Login ใหม่บนเครื่องจริงเพื่อป้องกันการเขียนทับข้อมูล
2. **Client-Side Currency & Mock IAP:**
   - ในโหมด Mock IAP ยอด Crystal ถูกเพิ่มจากฝั่ง Client (เหมาะสมสำหรับการ Demo/นำเสนอ แต่ห้ามนำโหมด Mock ขึ้น Production Store)
3. **Player ID & Account Linking:**
   - ใช้ UGS Authentication (`AuthenticationService.Instance.PlayerId`) จริง มีการป้องกันข้อมูลหายตอน Link Guest → Google ในโค้ด แต่ยังไม่ผ่านการทดสอบจริงบนเครื่อง Android
4. **Save Backward Compatibility (Trap Removal):**
   - `DungeonRoomType` คงเลข Enum เดิมไว้ และ `DungeonLayoutData.FromJson()` กรอง `trap_room` เก่าออกแล้ว ลดความเสี่ยง Save เก่าพังได้อย่างดี

---

## K. Mobile Features

- **มีจริงและเชื่อมแล้ว (ต้องทดสอบบนเครื่องจริง):**
  - Portrait 9:16 Orientation Lock (`allowedAutorotateToPortrait: 1`, ปิด Landscape)
  - `SafeAreaController` รองรับ Notch/Cutout ครอบคลุม 35 UI Scripts
  - New Input System Touch / Drag / Pan / Pinch Zoom (`DungeonCameraController`, `DungeonGrid`, `RoomPlacement`)
  - Screenshot Capture + Save to Android Gallery (`com.yasirkula.nativegallery`)
  - Android Native Share Sheet (`DreamDungeonShare.androidlib` + `ACTION_SEND` + `FileProvider`)
  - Android Local Notifications (`DreamDungeonNotifications.androidlib` + `POST_NOTIFICATIONS`)
- **ยังไม่มี:** Haptic Feedback / Vibration, Push Notifications (FCM/UGS), Google Play Games

---

## L. Android Build Readiness

- **พร้อมแล้ว:**
  - `UNITY_ANDROID` Compile Check ผ่าน **0 Errors**
  - `AndroidMinSdkVersion: 26` (Android 8.0+), `scriptingBackend: 1` (IL2CPP), `AndroidTargetArchitectures: 2` (ARM64)
  - `POST_NOTIFICATIONS` permission และ `DreamDungeonFileProvider` ประกาศใน `.androidlib` แล้ว
  - UGS Define Symbols เปิดครบ (`UGS_CORE_ENABLED;UGS_AUTH_ENABLED;UGS_CLOUDSAVE_ENABLED;UGS_CLOUDCODE_ENABLED;UGS_ANALYTICS_ENABLED;UNITY_IAP_ENABLED`)
- **ยังไม่พร้อมก่อน Build APK/AAB จริง:**
  1. ต้องตั้งค่า **Android `applicationIdentifier`** (Package Name จริง)
  2. ต้องตั้งค่า **Keystore / Signing** และ **SHA-1** สำหรับ Google Sign-In
  3. ต้องยืนยัน **Android SDK / NDK / JDK / Gradle Build** ผ่าน Unity Editor บนเครื่องจริง (CLI Sandbox ไม่สามารถรัน Gradle Build ได้ — สถานะการ Build APK จริงคือ **UNVERIFIED**)

---

## M. Missing Assets

1. **Monster Skin & Cosmetic Assets:** ยังไม่มี Sprite/Animation/Prefab ของสกินเสริม (เช่น Cave Dragon Skins, Dungeon Core Skins)
2. **AudioMixer Asset:** ยังไม่มี `.mixer` สำหรับเชื่อมช่อง `audioMixer` / `musicGroup` / `sfxGroup` / `ambienceGroup` / `uiGroup` ใน `AudioLibrary.asset`
3. **SpriteAtlas Assets:** ยังไม่มี `.spriteatlas` สำหรับลด Draw Calls บนมือถือ
4. **Android Config Files:** ไม่มี `google-services.json` (จำเป็นหากจะเปิด Push Notifications / Firebase)

---

## N. Missing Integration

1. **Google Identity Provider (OAuth + Web Client ID + SHA-1)** → ยังไม่ได้กรอกและทดสอบกับ UGS Dashboard
2. **Google Play Games Services** → ยังไม่ได้ติดตั้ง Plugin และยังไม่เชื่อม Google Play Console
3. **Push Notifications (UGS Push / FCM)** → ยังไม่ได้ติดตั้ง Package และยังไม่เชื่อม Token/Delivery
4. **Monster Skin & Cosmetic System** → ยังไม่มีระบบและยังไม่ได้เชื่อมกับ Shop / Inventory / Battle / Save
5. **Remote Config** → ยังไม่ได้ติดตั้งและยังไม่เชื่อม

---

## O. Duplicate Systems & Assets

1. **Duplicate UI Asset Folder:** `Assets/DREAM_DUNGEON_UI_Assets_Unity/` (36 PNGs) ซ้ำกับ `Assets/Art/UI/DREAM_DUNGEON_UI_Assets/` (36 PNGs)
2. **Dual Database Copy:** `Assets/Data/MonsterDatabase.asset` กับ `Assets/Resources/DreamDungeon/MonsterDatabase.asset` (ใช้เป็น Resources fallback แต่ต้องระวังข้อมูลไม่ตรงกันเวลาแก้ไฟล์เดียว)
3. **Duplicate C# Classes:** **0** (ไม่มีชื่อคลาสซ้ำ)
4. **Dual Save Layer:** `SaveManager` (Local) + `PlayerDatabaseManager` (Cloud) — ทำงานร่วมกันได้แต่ต้องทดสอบลำดับการ Sync ให้ชัดเจน

---

## P. Performance (Mobile Assessment)

- **จุดแข็ง:**
  - ใช้ 2D URP + IL2CPP ARM64, ไม่มี Legacy Input API, ใช้ Event-driven Architecture ในระบบใหม่ (`AudioManager`, `NotificationManager`, `QuestManager`, `AchievementManager`)
- **ความเสี่ยงด้าน Performance บนมือถือ Android:**
  - **0 SpriteAtlases** กับรูปภาพ 2,828 ไฟล์ → เสี่ยง Draw Calls / SetPass Calls สูงในฉาก Battle และ Dungeon Builder
  - ไฟล์ Sprite เฟรม Cave Dragon และ Boss หลายตัวตั้งค่า `textureCompression: 0` (Uncompressed) → ชัดมากสำหรับ Pixel Art แต่ใช้ RAM สูงขึ้นบนมือถือระดับล่าง
  - มีโฟลเดอร์ UI Assets ซ้ำกัน 36 PNGs → เพิ่มขนาดโปรเจกต์/Build หากถูกดึงเข้า Bundle
  - **หมายเหตุ:** ยังไม่ได้วัด FPS / Memory Profiler จริงบนเครื่อง Android (**UNVERIFIED**)

---

## Q. Recommended Roadmap

*(หมายเหตุ: ไม่เสนอ Trap System และไม่เสนอ Daily Login ตามนโยบายโปรเจกต์)*

### Priority 1: Critical Fix (ต้องทำก่อน Build Android)
1. ตั้งค่า **Android `applicationIdentifier`** (Package Name จริง) และ Keystore Signing ใน `ProjectSettings`
2. ทดสอบ **Unity Editor Play Mode + Real Android APK Build** เพื่อยืนยัน Gradle Build, Safe Area, Touch/Pinch, Cave Dragon Animation 5 ท่า, และ Flow ตั้งแต่ Login → Main Menu → Dungeon Builder → Battle → Result → Shop
3. นำ `SampleScene.unity` ออกจาก Build Settings

### Priority 2: High Priority (เชื่อมต่อบริการหลักให้สมบูรณ์)
1. ตั้งค่า **Google Login & Account Linking** ให้ครบวงจร (กรอก `googleWebClientId`, ตั้งค่า OAuth SHA-1, เปิด Google Provider บน UGS Dashboard และทดสอบ Guest → Google Link บนเครื่อง Android จริง)
2. ทดสอบ **Player Database & Cloud Save Sync** (Guest/Google/Offline-Online/Conflict/Cross-device) และยืนยัน **Unity Analytics** บน UGS Dashboard
3. ทดสอบ **Screenshot, Android Gallery, Native Share Sheet และ Local Notifications** บนอุปกรณ์ Android จริง (Android 13+)

### Priority 3: Feature Completion (ระบบตามแผนที่ยังพัฒนาไม่เสร็จ)
1. พัฒนา **Monster Skin & Cosmetic System** (Skin Catalog, Ownership, Equip, Preview, Save/Load) เริ่มจาก **Cave Dragon Skin** (ใช้ `AnimatorOverrideController` ต่อยอดจาก `CaveDragon.controller`) และ **Dungeon Core Skin**
2. ติดตั้งและเชื่อม **Google Play Games Plugin + Google Play Console** (หากจำเป็นต้องใช้ในการส่งงาน/Release)
3. ติดตั้ง **UGS Push Notifications** (หากต้องการ Push ระยะไกลจากเซิร์ฟเวอร์ นอกเหนือจาก Local Notification ที่มีแล้ว)

### Priority 4: Enhancement & Optimization
1. สร้าง **AudioMixer** 4 กลุ่ม (Master/Music/SFX/Ambience) และผูกเข้า `AudioLibrary.asset`
2. สร้าง **SpriteAtlas** และลบโฟลเดอร์ Duplicate Assets (`Assets/DREAM_DUNGEON_UI_Assets_Unity/`, โฟลเดอร์ว่าง)
3. เพิ่ม **Haptic Feedback (Vibration)** และ **Language / Vibration Toggles** ใน Settings

---

## R. Overall Project Completion

สรุปจำนวนระบบจากตารางหัวข้อ B (ทั้งหมด **27 ระบบ**):

| Status | Count | Systems |
|---|---:|---|
| **COMPLETE** | 1 | Project Compilation & Scene Integrity |
| **COMPLETE - NEED DEVICE TEST** | 17 | Main Menu & Navigation, Game Mode System, Dungeon Builder, Room System, Path System, Monster System (30+7), Dungeon Core, Adventurer System, Auto Battle & Combat, Guest Login, Player Database & Save, Currency System, Achievement System, Screenshot System, Native Sharing, Local Notifications, Unity Analytics |
| **PARTIAL** | 4 | Google Login & Account Linking, Audio System (ขาด AudioMixer), Mobile Features (ขาด Haptics), Settings (ขาด Language/Vibration) |
| **UI ONLY** | 0 | — |
| **MOCK** | 1 | Shop & IAP (Crystal Shop — Mock/Fake Purchase ตามนโยบาย) |
| **BROKEN** | 0 | (ไม่มี Compile/Missing Script Error; มี Runtime Config Blocker เฉพาะ Google Login ที่จัดอยู่ใน PARTIAL) |
| **NOT IMPLEMENTED** | 4 | Monster Skin & Cosmetic Collection, Google Play Games Integration, Push Notifications (UGS/FCM), Remote Config |
| **UNVERIFIED** | — | Real Android Gradle APK Build, Device FPS/Memory Profiling, Live UGS Dashboard Event Delivery (ไม่สามารถรันเครื่องจริงจากสภาพแวดล้อม CLI ได้) |

> **หมายเหตุข้อจำกัดการนับ:** การจัดสถานะอ้างอิงจากหลักฐานโค้ด, Scene YAML, Assets, Packages และ Roslyn Compilation จริงทั้งหมด ไม่มีการประมาณเปอร์เซ็นต์ที่ไม่มีหลักฐาน และระบบที่ระบุ `COMPLETE - NEED DEVICE TEST` ทั้ง 17 ระบบยังต้องผ่านการทดสอบ Play Mode และอุปกรณ์ Android จริงจึงจะปรับเป็น `COMPLETE` ได้ 100%

---

## S. Final Summary

1. **เกมมีระบบอะไรแล้ว:** มีโครงสร้างเกมครบวงจรเกือบทั้งหมด ได้แก่ Boot/Login (Guest + โครง Google), Main Menu, 4 Game Modes (Campaign/Endless/Challenge/Custom), Dungeon Builder (Room/Path/Monster/Boss), Auto Battle 2D พร้อม 30 Monsters + 7 Bosses (รวม Cave Dragon 5 คลิปจริง) + 10 Adventurers, Economy (Gold/Soul/Crystal), Mock Crystal Shop, Quests, Achievements, Progression/Upgrades, Local + Cloud Save, Audio (36 ไฟล์เสียง), Screenshot + Gallery + Android Native Share, Local/In-game Notifications และ Unity Analytics (ตัด Trap System ออกถาวรแล้ว)
2. **ระบบใดใช้งานได้จริง (ตามหลักฐานโค้ด & Compile):** Core Gameplay Loop (Builder → Save → Start Raid → Auto Battle → Rewards → Shop/Progression/Quests/Achievements), Audio, Screenshot, Local Notifications, Guest Auth, Cloud Save และ Analytics ล้วนมีโค้ดสมบูรณ์และคอมไพล์ผ่าน 0 Errors ทั้ง Editor และ Android (รอเพียงการทดสอบ Runtime จริง)
3. **ระบบใดไม่เสร็จ:** Google Login (ขาด Web Client ID + Package Name + SHA-1), Monster Skin & Cosmetic Collection (ยังไม่เริ่ม), Google Play Games (ยังไม่ได้ติดตั้ง Plugin), Push Notifications (ยังไม่ได้ติดตั้ง Package), Remote Config (ยังไม่มี), AudioMixer และ Haptics
4. **ระบบใดมีปัญหามากที่สุด:** การตั้งค่า Android & Google Identity (`applicationIdentifier` ยังเป็น `com.DefaultCompany.2D-URP` และ `googleWebClientId` ว่าง) ซึ่งกระทบโดยตรงทั้ง Google Login, FileProvider Share และ Android Build
5. **สิ่งที่ต้องแก้ก่อน:** ตั้งค่า Android Package Name + Signing/SHA-1, กรอก `googleWebClientId`, นำ `SampleScene.unity` ออกจาก Build Settings, และรันทดสอบ Play Mode + Build APK บนเครื่อง Android จริง
6. **ระบบที่ควรทำต่อ:** Monster Skin & Cosmetic System (เริ่มจาก Cave Dragon Skin & Core Skin) ตามด้วย AudioMixer/SpriteAtlas Optimization
7. **ความพร้อมสำหรับ Android:** **ยังไม่พร้อม Build Release ทันที** (โค้ดคอมไพล์ `UNITY_ANDROID` ผ่าน 0 Errors และมี `.androidlib` ครบ 3 ตัวแล้ว แต่ติดเรื่อง Package Name, Google OAuth Config และยังไม่ผ่านการ Build/Test บนเครื่องจริง)
8. **ความพร้อมสำหรับนำเสนอ (Demo/Presentation):** **ใกล้พร้อมมาก** — หากทดสอบ Play Mode ใน Unity Editor และตั้งค่า Package Name + Build APK สำเร็จ สามารถนำเสนอ Core Loop, Cave Dragon Animation, Mock Shop, Screenshot/Share, Quests/Achievements และ Guest/Cloud Save ได้ครบถ้วน
9. **ความพร้อมสำหรับ Release (Google Play Store):** **ยังไม่พร้อม** — ต้องแก้ Package Name/Signing, ทำให้ Google Login & Cloud Save ผ่านการทดสอบบนเครื่องจริง, พัฒนา Skin/Cosmetic ตามแผน, ทำ SpriteAtlas/AudioMixer Optimization, และตัดสินใจเรื่อง Real IAP / Push Notifications / GPGS ก่อนขึ้นสโตร์ครับ
