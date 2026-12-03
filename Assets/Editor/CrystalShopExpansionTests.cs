using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace DreamDungeon.Tests
{
    /// <summary>
    /// Comprehensive NUnit-free Editor test suite for DREAM DUNGEON's Complete Mock IAP Expansion:
    /// - Catalog integrity & strict exclusion checks
    /// - System A: Resource Exchange (Gold & Soul)
    /// - System B: Starter Pack (One-time Mock IAP)
    /// - System C: Exclusive Monster Skins (Cosmetic Only — zero stat changes)
    /// - System D: Resource Boosters (2x Gold / 2x Soul, duration stacking, UTC expiry, Cloud merge)
    /// - Regression checks for RoomDatabase, RoomUpgradeManager, DungeonCoreUpgradeManager,
    ///   CurrencyManager, SaveManager, and existing Crystal Bundle catalog.
    /// </summary>
    public static class CrystalShopExpansionTests
    {
        [MenuItem("Dream Dungeon/Run Crystal Shop Expansion Tests")]
        public static async void RunAllTests()
        {
            int passed = 0;
            int total = 0;

            async Task RunAsync(string testName, Func<Task> testAction)
            {
                total++;
                try
                {
                    await testAction();
                    passed++;
                    Debug.Log($"[PASS] {testName}");
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[FAIL] {testName}: {ex.Message}\n{ex.StackTrace}");
                }
            }

            void RunSync(string testName, Action testAction)
            {
                total++;
                try
                {
                    testAction();
                    passed++;
                    Debug.Log($"[PASS] {testName}");
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[FAIL] {testName}: {ex.Message}\n{ex.StackTrace}");
                }
            }

            Debug.Log("========== STARTING CRYSTAL SHOP EXPANSION TEST SUITE ==========");

            // Snapshot any existing PlayerPrefs keys we touch so tests leave environment clean
            string scopedShopKey = SaveManager.GetScopedKey(SaveManager.PermanentCrystalShopSaveKey);
            string prevShopJson = PlayerPrefs.HasKey(scopedShopKey) ? PlayerPrefs.GetString(scopedShopKey, string.Empty) : null;

            var host = new GameObject("CrystalShopExpansionTestHost");
            var crystalMgr = host.AddComponent<CrystalManager>();
            var currencyMgr = host.AddComponent<CurrencyManager>();
            var shopMgr = host.AddComponent<CrystalShopManager>();
            var coreUpgradeMgr = host.AddComponent<DungeonCoreUpgradeManager>();
            var roomUpgradeMgr = host.AddComponent<RoomUpgradeManager>();

            long fakeNowUtc = 1_760_000_000L;
            shopMgr.UtcNowUnixProvider = () => fakeNowUtc;

            try
            {
                // =============================================================
                // 1. CATALOG INTEGRITY & EXCLUSION CHECKS
                // =============================================================

                RunSync("Test_01_Catalog_ResourceExchangeExactValues", () =>
                {
                    IReadOnlyList<ResourceExchangePackData> packs = shopMgr.GetResourceExchangePacks();
                    Assert(packs != null && packs.Count == 6, $"Expected 6 Resource Exchange packs, got {packs?.Count ?? 0}");

                    AssertExchangePack(shopMgr, "exchange_gold_small", ResourceExchangeType.Gold, 10, 1000);
                    AssertExchangePack(shopMgr, "exchange_gold_medium", ResourceExchangeType.Gold, 40, 5000);
                    AssertExchangePack(shopMgr, "exchange_gold_large", ResourceExchangeType.Gold, 100, 15000);
                    AssertExchangePack(shopMgr, "exchange_soul_small", ResourceExchangeType.Soul, 20, 50);
                    AssertExchangePack(shopMgr, "exchange_soul_medium", ResourceExchangeType.Soul, 60, 200);
                    AssertExchangePack(shopMgr, "exchange_soul_large", ResourceExchangeType.Soul, 120, 500);
                });

                RunSync("Test_02_Catalog_StarterPackExactValues", () =>
                {
                    StarterPackDefinition starter = shopMgr.GetStarterPackDefinition();
                    Assert(starter != null, "StarterPackDefinition must not be null");
                    Assert(starter.productId == "starter_pack_new_player", $"Unexpected Starter Pack ID: {starter.productId}");
                    Assert(starter.crystalReward == 300, $"Expected 300 Crystals, got {starter.crystalReward}");
                    Assert(starter.goldReward == 5000, $"Expected 5000 Gold, got {starter.goldReward}");
                    Assert(starter.soulReward == 200, $"Expected 200 Soul, got {starter.soulReward}");
                    Assert(starter.bonusSkinId == "skin_cave_dragon_ember", $"Unexpected starter skin ID: {starter.bonusSkinId}");
                });

                RunSync("Test_03_Catalog_ResourceBoostersExactValues", () =>
                {
                    IReadOnlyList<ResourceBoosterDefinition> boosters = shopMgr.GetResourceBoosters();
                    Assert(boosters != null && boosters.Count == 4, $"Expected 4 Resource Boosters, got {boosters?.Count ?? 0}");

                    AssertBooster(shopMgr, "booster_gold_2x_30m", ResourceBoosterType.Gold2x, 50, 2.0f, 30 * 60);
                    AssertBooster(shopMgr, "booster_gold_2x_2h", ResourceBoosterType.Gold2x, 120, 2.0f, 2 * 60 * 60);
                    AssertBooster(shopMgr, "booster_soul_2x_30m", ResourceBoosterType.Soul2x, 60, 2.0f, 30 * 60);
                    AssertBooster(shopMgr, "booster_soul_2x_2h", ResourceBoosterType.Soul2x, 150, 2.0f, 2 * 60 * 60);
                });

                RunSync("Test_04_Catalog_ExistingCrystalBundlesUnchanged_AndFiveTabsOnly", () =>
                {
                    Assert(CrystalTransactionManager.Catalog != null && CrystalTransactionManager.Catalog.Length == 5,
                        $"Expected 5 unchanged Crystal Bundles, got {CrystalTransactionManager.Catalog?.Length ?? 0}");
                    Assert(Enum.GetValues(typeof(CrystalShopCategory)).Length == 5,
                        "CrystalShopCategory must define exactly 5 tabs");
                    Assert(shopMgr.GetMonsterSkins().Count == 8,
                        $"Expected 8 cosmetic Monster Skins, got {shopMgr.GetMonsterSkins().Count}");
                });

                // =============================================================
                // 2. SYSTEM A — RESOURCE EXCHANGE
                // =============================================================

                await RunAsync("Test_05_SystemA_ResourceExchange_GoldAndSoulSuccess", async () =>
                {
                    shopMgr.ResetStateForTests();
                    currencyMgr.Configure(1000, 200, 0);
                    crystalMgr.SyncFromPlayerDatabase(200, 200, 0);

                    CrystalShopPurchaseResult goldRes = await shopMgr.TryPurchaseResourceExchangeAsync("exchange_gold_small");
                    Assert(goldRes.Success, $"Gold exchange should succeed: {goldRes.Message}");
                    Assert(crystalMgr.CrystalBalance == 190, $"Expected 190 Crystals, got {crystalMgr.CrystalBalance}");
                    Assert(currencyMgr.Gold == 2000, $"Expected 2000 Gold, got {currencyMgr.Gold}");
                    Assert(currencyMgr.Soul == 200, $"Soul should remain 200, got {currencyMgr.Soul}");

                    CrystalShopPurchaseResult soulRes = await shopMgr.TryPurchaseResourceExchangeAsync("exchange_soul_medium");
                    Assert(soulRes.Success, $"Soul exchange should succeed: {soulRes.Message}");
                    Assert(crystalMgr.CrystalBalance == 130, $"Expected 130 Crystals, got {crystalMgr.CrystalBalance}");
                    Assert(currencyMgr.Soul == 400, $"Expected 400 Soul, got {currencyMgr.Soul}");
                });

                await RunAsync("Test_06_SystemA_ResourceExchange_InsufficientCrystalsAndInvalidId", async () =>
                {
                    currencyMgr.Configure(1000, 200, 0);
                    crystalMgr.SyncFromPlayerDatabase(5, 5, 0);

                    CrystalShopPurchaseResult lowRes = await shopMgr.TryPurchaseResourceExchangeAsync("exchange_gold_small");
                    Assert(!lowRes.Success, "Exchange with insufficient Crystals must fail");
                    Assert(crystalMgr.CrystalBalance == 5, "Crystals must not change on failed exchange");
                    Assert(currencyMgr.Gold == 1000, "Gold must not change on failed exchange");

                    CrystalShopPurchaseResult badRes = await shopMgr.TryPurchaseResourceExchangeAsync("non_existent_pack");
                    Assert(!badRes.Success, "Exchange with invalid productId must fail");
                });

                // =============================================================
                // 3. SYSTEM B — STARTER PACK (ONE-TIME MOCK IAP)
                // =============================================================

                await RunAsync("Test_07_SystemB_StarterPack_RequiresConfirmation_AndGrantsOnce", async () =>
                {
                    shopMgr.ResetStateForTests();
                    currencyMgr.Configure(1000, 200, 0);
                    crystalMgr.SyncFromPlayerDatabase(50, 50, 0);

                    // Unconfirmed purchase rejected
                    CrystalShopPurchaseResult unconfirmed = await shopMgr.TryPurchaseStarterPackAsync(confirmedByUser: false);
                    Assert(!unconfirmed.Success, "Unconfirmed Starter Pack purchase must be rejected");
                    Assert(!shopMgr.IsStarterPackPurchased, "Starter Pack must remain unpurchased");

                    // Confirmed purchase succeeds without deducting Crystal
                    CrystalShopPurchaseResult first = await shopMgr.TryPurchaseStarterPackAsync(confirmedByUser: true);
                    Assert(first.Success, $"Confirmed Starter Pack purchase should succeed: {first.Message}");
                    Assert(shopMgr.IsStarterPackPurchased, "Starter Pack must be marked purchased");
                    Assert(crystalMgr.CrystalBalance == 350, $"Expected 350 Crystals (50+300), got {crystalMgr.CrystalBalance}");
                    Assert(currencyMgr.Gold == 6000, $"Expected 6000 Gold (1000+5000), got {currencyMgr.Gold}");
                    Assert(currencyMgr.Soul == 400, $"Expected 400 Soul (200+200), got {currencyMgr.Soul}");
                    Assert(shopMgr.IsSkinOwned("skin_cave_dragon_ember"), "Starter bonus cosmetic skin must be owned");

                    // Second purchase permanently blocked
                    CrystalShopPurchaseResult second = await shopMgr.TryPurchaseStarterPackAsync(confirmedByUser: true);
                    Assert(!second.Success, "Second Starter Pack purchase must be blocked");
                    Assert(crystalMgr.CrystalBalance == 350, "Crystals must not duplicate on blocked repeat purchase");
                    Assert(currencyMgr.Gold == 6000, "Gold must not duplicate on blocked repeat purchase");
                    Assert(currencyMgr.Soul == 400, "Soul must not duplicate on blocked repeat purchase");
                });

                // =============================================================
                // 4. SYSTEM C — MONSTER SKINS (COSMETIC ONLY)
                // =============================================================

                await RunAsync("Test_08_SystemC_MonsterSkins_PurchaseEquipUnequipAndCosmeticOnly", async () =>
                {
                    shopMgr.ResetStateForTests();
                    crystalMgr.SyncFromPlayerDatabase(500, 500, 0);

                    // Starter-exclusive skin cannot be bought directly with Crystal
                    CrystalShopPurchaseResult exclRes = await shopMgr.TryPurchaseSkinAsync("skin_cave_dragon_ember");
                    Assert(!exclRes.Success, "Starter-exclusive skin must not be purchasable directly with Crystal");

                    // Purchase Goblin Raider skin (60 Crystals)
                    string lastEventUnit = string.Empty;
                    string lastEventSkin = string.Empty;
                    Action<string, string> handler = (u, s) => { lastEventUnit = u; lastEventSkin = s; };
                    shopMgr.OnEquippedSkinChanged += handler;

                    CrystalShopPurchaseResult buyRes = await shopMgr.TryPurchaseSkinAsync("skin_goblin_raider");
                    Assert(buyRes.Success, $"Skin purchase should succeed: {buyRes.Message}");
                    Assert(crystalMgr.CrystalBalance == 440, $"Expected 440 Crystals (500-60), got {crystalMgr.CrystalBalance}");
                    Assert(shopMgr.IsSkinOwned("skin_goblin_raider"), "Purchased skin must be marked owned");
                    Assert(shopMgr.IsSkinEquipped("skin_goblin_raider"), "First owned skin for a unit should auto-equip");
                    Assert(lastEventUnit == "goblin" && lastEventSkin == "skin_goblin_raider", "OnEquippedSkinChanged event must fire");

                    // Duplicate purchase blocked
                    CrystalShopPurchaseResult dupRes = await shopMgr.TryPurchaseSkinAsync("skin_goblin_raider");
                    Assert(!dupRes.Success, "Re-purchasing owned skin must fail");
                    Assert(crystalMgr.CrystalBalance == 440, "Crystals must not be charged for already-owned skin");

                    // Cosmetic-only visual application check (SpriteRenderer tint only, zero combat stats)
                    var spriteGo = new GameObject("TestSkinSprite");
                    var sr = spriteGo.AddComponent<SpriteRenderer>();
                    sr.color = Color.white;
                    bool applied = CrystalShopManager.TryApplyEquippedSkinVisual("goblin", sr, out Color appliedColor);
                    Assert(applied, "TryApplyEquippedSkinVisual must return true for equipped skin");
                    Assert(sr.color == appliedColor && sr.color != Color.white, "SpriteRenderer color must be tinted by skin");
                    UnityEngine.Object.DestroyImmediate(spriteGo);

                    // Unequip & Re-equip
                    Assert(shopMgr.TryUnequipSkin("goblin", out string unequipErr), $"Unequip failed: {unequipErr}");
                    Assert(!shopMgr.IsSkinEquipped("skin_goblin_raider"), "Skin should be unequipped");
                    Assert(string.IsNullOrEmpty(shopMgr.GetEquippedSkinId("goblin")), "Equipped skin ID should be empty after unequip");

                    Assert(shopMgr.TryEquipSkin("skin_goblin_raider", out string equipErr), $"Re-equip failed: {equipErr}");
                    Assert(shopMgr.IsSkinEquipped("skin_goblin_raider"), "Skin should be equipped again");

                    shopMgr.OnEquippedSkinChanged -= handler;
                });

                // =============================================================
                // 5. SYSTEM D — RESOURCE BOOSTERS & CLOUD MERGE
                // =============================================================

                await RunAsync("Test_09_SystemD_ResourceBoosters_ActivateStackExpireAndIndependent", async () =>
                {
                    shopMgr.ResetStateForTests();
                    crystalMgr.SyncFromPlayerDatabase(500, 500, 0);
                    fakeNowUtc = 1_760_000_000L;

                    Assert(!shopMgr.IsGoldBoosterActive && !shopMgr.IsSoulBoosterActive, "Boosters should start inactive");
                    Assert(Mathf.Approximately(shopMgr.GetActiveGoldBoosterMultiplier(), 1.0f), "Inactive Gold multiplier must be 1.0");
                    Assert(Mathf.Approximately(shopMgr.GetActiveSoulBoosterMultiplier(), 1.0f), "Inactive Soul multiplier must be 1.0");

                    // Activate Gold 30m (50 Crystals)
                    CrystalShopPurchaseResult g1 = await shopMgr.TryPurchaseBoosterAsync("booster_gold_2x_30m");
                    Assert(g1.Success, $"Gold 30m booster failed: {g1.Message}");
                    Assert(crystalMgr.CrystalBalance == 450, $"Expected 450 Crystals, got {crystalMgr.CrystalBalance}");
                    Assert(shopMgr.IsGoldBoosterActive, "Gold booster must be active");
                    Assert(!shopMgr.IsSoulBoosterActive, "Soul booster must remain independent/inactive");
                    Assert(Mathf.Approximately(shopMgr.GetActiveGoldBoosterMultiplier(), 2.0f), "Active Gold multiplier must be 2.0");
                    Assert(shopMgr.FormatRemainingBoosterTime(ResourceBoosterType.Gold2x) == "00:30:00",
                        $"Expected 00:30:00, got {shopMgr.FormatRemainingBoosterTime(ResourceBoosterType.Gold2x)}");

                    // Extend Gold by 2h (120 Crystals) -> duration stacks to 2h30m, multiplier stays 2.0x
                    CrystalShopPurchaseResult g2 = await shopMgr.TryPurchaseBoosterAsync("booster_gold_2x_2h");
                    Assert(g2.Success, $"Gold 2h extension failed: {g2.Message}");
                    Assert(crystalMgr.CrystalBalance == 330, $"Expected 330 Crystals, got {crystalMgr.CrystalBalance}");
                    Assert(Mathf.Approximately(shopMgr.GetActiveGoldBoosterMultiplier(), 2.0f), "Stacked multiplier must stay capped at 2.0x");
                    Assert(shopMgr.FormatRemainingBoosterTime(ResourceBoosterType.Gold2x) == "02:30:00",
                        $"Expected 02:30:00 after stacking, got {shopMgr.FormatRemainingBoosterTime(ResourceBoosterType.Gold2x)}");

                    // Activate Soul 30m (60 Crystals) independently
                    CrystalShopPurchaseResult s1 = await shopMgr.TryPurchaseBoosterAsync("booster_soul_2x_30m");
                    Assert(s1.Success, $"Soul 30m booster failed: {s1.Message}");
                    Assert(shopMgr.IsSoulBoosterActive && shopMgr.IsGoldBoosterActive, "Both Gold and Soul boosters should be active");
                    Assert(Mathf.Approximately(shopMgr.GetActiveSoulBoosterMultiplier(), 2.0f), "Active Soul multiplier must be 2.0");

                    // Raid reward applied once verification
                    int baseRaidGold = 250;
                    int baseRaidSoul = 40;
                    int boostedGold = Mathf.RoundToInt(baseRaidGold * shopMgr.GetActiveGoldBoosterMultiplier());
                    int boostedSoul = Mathf.RoundToInt(baseRaidSoul * shopMgr.GetActiveSoulBoosterMultiplier());
                    Assert(boostedGold == 500 && boostedSoul == 80, $"Expected 500G/80S boosted Raid rewards, got {boostedGold}G/{boostedSoul}S");

                    // Advance UTC clock 31 minutes -> Soul expires, Gold still has 1h59m left
                    fakeNowUtc += 31 * 60;
                    Assert(!shopMgr.IsSoulBoosterActive, "Soul booster must expire after 30 minutes");
                    Assert(Mathf.Approximately(shopMgr.GetActiveSoulBoosterMultiplier(), 1.0f), "Expired Soul multiplier must revert to 1.0");
                    Assert(shopMgr.FormatRemainingBoosterTime(ResourceBoosterType.Soul2x) == "00:00:00", "Expired timer must format 00:00:00");
                    Assert(shopMgr.IsGoldBoosterActive, "Gold booster must still be active after 31 minutes");
                });

                RunSync("Test_10_Persistence_AndCloudMergeSafety", () =>
                {
                    var stateA = new CrystalShopSaveState
                    {
                        starterPackPurchased = true,
                        starterPackPurchasedAtUtc = "2026-12-03T00:00:00Z",
                        ownedSkinIds = new List<string> { "skin_cave_dragon_ember", "skin_goblin_raider" },
                        equippedSkins = new List<EquippedSkinEntry>
                        {
                            new EquippedSkinEntry { unitId = "goblin", skinId = "skin_goblin_raider" }
                        },
                        goldBoosterExpiresAtUtcUnix = 2_000_000_000L,
                        soulBoosterExpiresAtUtcUnix = 1_500_000_000L
                    };

                    var stateB = new CrystalShopSaveState
                    {
                        starterPackPurchased = false,
                        ownedSkinIds = new List<string> { "skin_slime_royal" },
                        equippedSkins = new List<EquippedSkinEntry>
                        {
                            new EquippedSkinEntry { unitId = "slime", skinId = "skin_slime_royal" }
                        },
                        goldBoosterExpiresAtUtcUnix = 1_800_000_000L,
                        soulBoosterExpiresAtUtcUnix = 2_100_000_000L
                    };

                    CrystalShopSaveState merged = CrystalShopManager.MergeSaveStates(stateA, stateB);
                    Assert(merged.starterPackPurchased, "Merged starterPackPurchased must be OR (true)");
                    Assert(merged.ownedSkinIds.Count == 3, $"Merged owned skins must union to 3, got {merged.ownedSkinIds.Count}");
                    Assert(merged.goldBoosterExpiresAtUtcUnix == 2_000_000_000L, "Gold booster expiry must take max");
                    Assert(merged.soulBoosterExpiresAtUtcUnix == 2_100_000_000L, "Soul booster expiry must take max");

                    // Local save/load round-trip
                    shopMgr.ResetStateForTests();
                    shopMgr.ImportSaveState(merged, replace: true);
                    shopMgr.SaveStateToLocal();
                    shopMgr.ImportSaveState(new CrystalShopSaveState(), replace: true);
                    Assert(!shopMgr.IsStarterPackPurchased, "In-memory reset before reload failed");
                    shopMgr.LoadStateFromLocal();
                    Assert(shopMgr.IsStarterPackPurchased, "Starter Pack flag must survive local save/load");
                    Assert(shopMgr.IsSkinOwned("skin_slime_royal"), "Owned skin must survive local save/load");
                    Assert(shopMgr.GetBoosterExpiryUtcUnix(ResourceBoosterType.Gold2x) == 2_000_000_000L, "Booster UTC expiry must survive local save/load");
                });

                // =============================================================
                // 6. EXISTING SYSTEMS REGRESSION TESTS
                // =============================================================

                RunSync("Test_11_Regression_RoomDatabase_ValidAndNoExcludedRoomPacks", () =>
                {
                    RoomDatabase roomDb = AssetDatabase.LoadAssetAtPath<RoomDatabase>("Assets/Data/RoomDatabase.asset");
                    Assert(roomDb != null, "Assets/Data/RoomDatabase.asset must load");
                    Assert(roomDb.ValidateDatabase(out string dbErr), $"RoomDatabase validation failed: {dbErr}");
                    Assert(roomDb.FindById("magic-room") == null, "Excluded magic-room must not exist in RoomDatabase");
                });

                RunSync("Test_12_Regression_CurrencyManager_RoomUpgrade_CoreUpgrade_SaveManager", () =>
                {
                    // CurrencyManager
                    currencyMgr.Configure(1000, 200, 50);
                    Assert(currencyMgr.CanAfford(500, 100, 25), "CurrencyManager.CanAfford should succeed");
                    Assert(currencyMgr.TrySpend(500, 100, 25, out _), "CurrencyManager.TrySpend should succeed");
                    Assert(currencyMgr.Gold == 500 && currencyMgr.Soul == 100 && currencyMgr.Crystal == 25,
                        "CurrencyManager balances mismatch after TrySpend");
                    var snap = currencyMgr.Capture();
                    currencyMgr.TryAdd(100, 50, 0, out _);
                    currencyMgr.RestoreForUndo(snap);
                    Assert(currencyMgr.Gold == 500 && currencyMgr.Soul == 100, "CurrencyManager undo snapshot failed");

                    // DungeonCoreUpgradeManager
                    coreUpgradeMgr.ResetUpgrade();
                    Assert(coreUpgradeMgr.CoreLevel == 1, "CoreLevel should reset to 1");
                    int baseHp = coreUpgradeMgr.MaxHP;
                    coreUpgradeMgr.SetLevel(3);
                    Assert(coreUpgradeMgr.CoreLevel == 3 && coreUpgradeMgr.MaxHP > baseHp,
                        "DungeonCoreUpgradeManager level scaling regression");
                    Assert(coreUpgradeMgr.GetUpgradeCost(3, out int gCost, out int sCost) && gCost > 0,
                        "DungeonCoreUpgradeManager.GetUpgradeCost regression");
                    coreUpgradeMgr.ResetUpgrade();

                    // RoomUpgradeManager null-safe check
                    bool costOk = roomUpgradeMgr.TryGetUpgradeCost(null, out _, out _, out _);
                    Assert(!costOk, "RoomUpgradeManager.TryGetUpgradeCost(null) should return false safely");

                    // SaveManager.AddCurrencyToActiveModeSave check
                    int beforeGold = SaveManager.TryPeekModeSave(SaveManager.ActiveSaveMode, out DungeonSaveData beforeData) && beforeData != null
                        ? beforeData.gold : 1000;
                    bool saved = SaveManager.AddCurrencyToActiveModeSave(250, 15);
                    Assert(saved, "SaveManager.AddCurrencyToActiveModeSave should succeed");
                    Assert(SaveManager.TryPeekModeSave(SaveManager.ActiveSaveMode, out DungeonSaveData afterData) && afterData != null,
                        "SaveManager.TryPeekModeSave should read updated save");
                    Assert(afterData.gold == beforeGold + 250,
                        $"Expected persisted Gold {beforeGold + 250}, got {afterData.gold}");
                    // Revert test delta
                    SaveManager.AddCurrencyToActiveModeSave(-250, -15);
                });
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                if (prevShopJson == null)
                    PlayerPrefs.DeleteKey(scopedShopKey);
                else
                    PlayerPrefs.SetString(scopedShopKey, prevShopJson);
                PlayerPrefs.Save();
            }

            Debug.Log($"========== CRYSTAL SHOP EXPANSION TESTS COMPLETE: {passed}/{total} PASSED ==========");
            if (passed < total)
            {
                Debug.LogError($"CrystalShopExpansionTests finished with {total - passed} failure(s).");
            }
        }

        private static void AssertExchangePack(
            CrystalShopManager mgr,
            string id,
            ResourceExchangeType expectedType,
            int expectedCost,
            int expectedReward)
        {
            ResourceExchangePackData p = mgr.FindExchangePack(id);
            Assert(p != null, $"Missing Resource Exchange pack: {id}");
            Assert(p.resourceType == expectedType, $"{id}: expected type {expectedType}, got {p.resourceType}");
            Assert(p.crystalCost == expectedCost, $"{id}: expected cost {expectedCost}, got {p.crystalCost}");
            Assert(p.rewardAmount == expectedReward, $"{id}: expected reward {expectedReward}, got {p.rewardAmount}");
        }

        private static void AssertBooster(
            CrystalShopManager mgr,
            string id,
            ResourceBoosterType expectedType,
            int expectedCost,
            float expectedMult,
            int expectedDurationSeconds)
        {
            ResourceBoosterDefinition b = mgr.FindBooster(id);
            Assert(b != null, $"Missing Resource Booster: {id}");
            Assert(b.boosterType == expectedType, $"{id}: expected type {expectedType}, got {b.boosterType}");
            Assert(b.crystalCost == expectedCost, $"{id}: expected cost {expectedCost}, got {b.crystalCost}");
            Assert(Mathf.Approximately(b.multiplier, expectedMult), $"{id}: expected mult {expectedMult}, got {b.multiplier}");
            Assert(b.durationSeconds == expectedDurationSeconds, $"{id}: expected duration {expectedDurationSeconds}s, got {b.durationSeconds}s");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception(message);
            }
        }
    }
}
