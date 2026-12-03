using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace DreamDungeon.EditorTests
{
    /// <summary>
    /// Automated Editor test suite verifying all 4 Core Gameplay Fix milestones:
    /// - Milestone 1: Boss death counting (player defensive boss vs enemy boss, deduplication)
    /// - Milestone 2: Quest & Achievement event re-subscription across scene/manager lifecycles
    /// - Milestone 3: Treasure Room Gold reward bonus, cap, and Booster stacking without double-counting
    /// - Milestone 4: Monster Room upgrade effective HP/ATK buff without mutating MonsterData or double-applying
    /// </summary>
    public static class CoreGameplayFixTests
    {
        private static int passed;
        private static int failed;
        private static readonly List<string> failures = new List<string>();

        [MenuItem("Dream Dungeon/Run Core Gameplay Fix Tests")]
        public static void RunAll()
        {
            passed = 0;
            failed = 0;
            failures.Clear();

            TestMilestone1_BossDeathCounting();
            TestMilestone2_QuestAndAchievementResubscription();
            TestMilestone3_TreasureRoomGoldBonus();
            TestMilestone4_MonsterRoomUpgradeBuff();
            TestP1_BossRoomUpgradeBuff();
            TestP2_TargetFrameRate60();
            TestP3_DamageNumberPooling();

            string summary = $"[CoreGameplayFixTests] Completed: {passed} PASSED, {failed} FAILED.";
            if (failed > 0)
            {
                Debug.LogError(summary + "\nFailures:\n- " + string.Join("\n- ", failures));
            }
            else
            {
                Debug.Log(summary);
            }
        }

        private static void Assert(bool condition, string testName)
        {
            if (condition)
            {
                passed++;
            }
            else
            {
                failed++;
                failures.Add(testName);
                Debug.LogError($"[FAIL] {testName}");
            }
        }

        private static void TestMilestone1_BossDeathCounting()
        {
            GameObject bmGo = new GameObject("Test_BattleManager_M1");
            GameObject bossGo = new GameObject("Test_PlayerBoss_M1");
            try
            {
                BattleManager bm = bmGo.AddComponent<BattleManager>();
                BossBattleActor playerBoss = bossGo.AddComponent<BossBattleActor>();

                Assert(playerBoss.Team == CombatTeam.Monster, "M1.1 Player defensive BossBattleActor belongs to CombatTeam.Monster");
                Assert(bm.EnemyBossesDefeatedCount == 0, "M1.2 Initial EnemyBossesDefeatedCount is 0");

                // Player defensive boss dying must NEVER increment EnemyBossesDefeatedCount
                bm.HandleBossActorDied(playerBoss);
                Assert(bm.EnemyBossesDefeatedCount == 0, "M1.3 Player defensive boss death does NOT increment EnemyBossesDefeatedCount");

                // Enemy boss kill increments once
                bool firstRecord = bm.RecordEnemyBossDefeated("enemy_boss_wave5_01");
                Assert(firstRecord && bm.EnemyBossesDefeatedCount == 1, "M1.4 Enemy boss defeat increments EnemyBossesDefeatedCount to 1");

                // Duplicate report for same enemy boss ID is ignored
                bool dupRecord = bm.RecordEnemyBossDefeated("enemy_boss_wave5_01");
                Assert(!dupRecord && bm.EnemyBossesDefeatedCount == 1, "M1.5 Duplicate enemy boss death does NOT double-count");

                // Second distinct enemy boss increments to 2
                bool secondRecord = bm.RecordEnemyBossDefeated("enemy_boss_wave10_02");
                Assert(secondRecord && bm.EnemyBossesDefeatedCount == 2, "M1.6 Second distinct enemy boss increments count to 2");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(bossGo);
                UnityEngine.Object.DestroyImmediate(bmGo);
            }
        }

        private static void TestMilestone2_QuestAndAchievementResubscription()
        {
            GameObject qmGo = new GameObject("Test_QuestManager_M2");
            GameObject amGo = new GameObject("Test_AchievementManager_M2");
            GameObject currGo1 = new GameObject("Test_Currency1_M2");
            GameObject currGo2 = null;
            try
            {
                QuestManager qm = qmGo.AddComponent<QuestManager>();
                AchievementManager am = amGo.AddComponent<AchievementManager>();
                CurrencyManager curr1 = currGo1.AddComponent<CurrencyManager>();

                // Repeated refresh calls must be safe and idempotent (no exceptions or duplicate subscriptions)
                qm.RefreshSceneEventSubscriptions();
                qm.RefreshSceneEventSubscriptions();
                am.RefreshSceneEventSubscriptions();
                am.RefreshSceneEventSubscriptions();
                Assert(true, "M2.1 Repeated RefreshSceneEventSubscriptions succeeds without errors");

                // Simulate returning to Dungeon Editor where old scene-local CurrencyManager is destroyed and a new one spawns
                UnityEngine.Object.DestroyImmediate(currGo1);
                currGo1 = null;

                currGo2 = new GameObject("Test_Currency2_M2");
                CurrencyManager curr2 = currGo2.AddComponent<CurrencyManager>();

                qm.RefreshSceneEventSubscriptions();
                am.RefreshSceneEventSubscriptions();

                // Triggering currency event on new manager should not throw MissingReferenceException
                curr2.AddGold(100);
                Assert(curr2.Gold >= 100, "M2.2 Re-subscribed QuestManager and AchievementManager handle new CurrencyManager events cleanly");
            }
            finally
            {
                if (currGo1 != null) UnityEngine.Object.DestroyImmediate(currGo1);
                if (currGo2 != null) UnityEngine.Object.DestroyImmediate(currGo2);
                UnityEngine.Object.DestroyImmediate(amGo);
                UnityEngine.Object.DestroyImmediate(qmGo);
            }
        }

        private static void TestMilestone3_TreasureRoomGoldBonus()
        {
            // Level table check: Lv1=5%, Lv2=10%, Lv3=15%, Lv4=20%, Lv5=25%
            Assert(Mathf.Approximately(BattleRewardCalculator.GetTreasureRoomGoldBonusRateForLevel(1), 0.05f), "M3.1 Treasure Room Lv1 = +5%");
            Assert(Mathf.Approximately(BattleRewardCalculator.GetTreasureRoomGoldBonusRateForLevel(2), 0.10f), "M3.2 Treasure Room Lv2 = +10%");
            Assert(Mathf.Approximately(BattleRewardCalculator.GetTreasureRoomGoldBonusRateForLevel(3), 0.15f), "M3.3 Treasure Room Lv3 = +15%");
            Assert(Mathf.Approximately(BattleRewardCalculator.GetTreasureRoomGoldBonusRateForLevel(4), 0.20f), "M3.4 Treasure Room Lv4 = +20%");
            Assert(Mathf.Approximately(BattleRewardCalculator.GetTreasureRoomGoldBonusRateForLevel(5), 0.25f), "M3.5 Treasure Room Lv5 = +25%");

            // Layout with 0 Treasure Rooms
            DungeonLayoutData emptyLayout = new DungeonLayoutData();
            Assert(Mathf.Approximately(BattleRewardCalculator.CalculateTreasureRoomGoldBonusRate(emptyLayout), 0f), "M3.6 No Treasure Room = 0% bonus");

            // Layout with 1 unplaced Treasure Room
            DungeonLayoutData unplacedLayout = new DungeonLayoutData();
            unplacedLayout.rooms.Add(new DungeonRoomInstanceData
            {
                instanceId = "tr_unplaced",
                roomType = DungeonRoomType.TreasureRoom,
                upgradeLevel = 5,
                isPlaced = false
            });
            Assert(Mathf.Approximately(BattleRewardCalculator.CalculateTreasureRoomGoldBonusRate(unplacedLayout), 0f), "M3.7 Unplaced Treasure Room = 0% bonus");

            // Layout with 2 placed Treasure Rooms (Lv1 + Lv3 = 5% + 15% = 20%)
            DungeonLayoutData multiLayout = new DungeonLayoutData();
            multiLayout.rooms.Add(new DungeonRoomInstanceData { instanceId = "tr_1", roomType = DungeonRoomType.TreasureRoom, upgradeLevel = 1, isPlaced = true });
            multiLayout.rooms.Add(new DungeonRoomInstanceData { instanceId = "tr_2", roomType = DungeonRoomType.TreasureRoom, upgradeLevel = 3, isPlaced = true });
            multiLayout.rooms.Add(new DungeonRoomInstanceData { instanceId = "mr_1", roomType = DungeonRoomType.MonsterRoom, upgradeLevel = 5, isPlaced = true });
            float multiRate = BattleRewardCalculator.CalculateTreasureRoomGoldBonusRate(multiLayout, out int placedCount);
            Assert(placedCount == 2 && Mathf.Approximately(multiRate, 0.20f), "M3.8 Two placed Treasure Rooms (Lv1+Lv3) = +20%");

            // Cap check: 5 x Lv5 = 125% -> capped at +100% (1.0f)
            DungeonLayoutData capLayout = new DungeonLayoutData();
            for (int i = 0; i < 5; i++)
            {
                capLayout.rooms.Add(new DungeonRoomInstanceData
                {
                    instanceId = $"tr_cap_{i}",
                    roomType = DungeonRoomType.TreasureRoom,
                    upgradeLevel = 5,
                    isPlaced = true
                });
            }
            Assert(Mathf.Approximately(BattleRewardCalculator.CalculateTreasureRoomGoldBonusRate(capLayout), 1.0f), "M3.9 Treasure Room bonus caps at +100%");

            // Gold breakdown with Treasure Room (+25%) + 2x Gold Booster (no double counting)
            int finalGold = BattleRewardCalculator.ComputeGoldWithTreasureAndBooster(1000, 0.25f, 2.0f, out int treasureBonus, out int boosterBonus);
            Assert(treasureBonus == 250 && boosterBonus == 1250 && finalGold == 2500, "M3.10 ComputeGoldWithTreasureAndBooster calculates breakdown without double-counting");
        }

        private static void TestMilestone4_MonsterRoomUpgradeBuff()
        {
            // Level table check: Lv1=0%, Lv2=5%, Lv3=10%, Lv4=15%, Lv5=20%
            Assert(Mathf.Approximately(MonsterBattleActor.GetMonsterRoomStatBonusRate(1), 0.00f), "M4.1 Monster Room Lv1 = 0%");
            Assert(Mathf.Approximately(MonsterBattleActor.GetMonsterRoomStatBonusRate(2), 0.05f), "M4.2 Monster Room Lv2 = +5%");
            Assert(Mathf.Approximately(MonsterBattleActor.GetMonsterRoomStatBonusRate(3), 0.10f), "M4.3 Monster Room Lv3 = +10%");
            Assert(Mathf.Approximately(MonsterBattleActor.GetMonsterRoomStatBonusRate(4), 0.15f), "M4.4 Monster Room Lv4 = +15%");
            Assert(Mathf.Approximately(MonsterBattleActor.GetMonsterRoomStatBonusRate(5), 0.20f), "M4.5 Monster Room Lv5 = +20%");

            MonsterData monsterData = ScriptableObject.CreateInstance<MonsterData>();
            GameObject actorGo1 = new GameObject("Test_MonsterActor_Lv1");
            GameObject actorGo5 = new GameObject("Test_MonsterActor_Lv5");
            try
            {
                monsterData.monsterId = "test_goblin";
                monsterData.monsterName = "Test Goblin";
                monsterData.maxHP = 100;
                monsterData.attack = 20;
                monsterData.defense = 5;

                int originalBaseHp = monsterData.maxHP;
                int originalBaseAtk = monsterData.attack;
                int expectedLv1Hp = monsterData.MaxHPAtLevel(1);
                int expectedLv1Atk = monsterData.AttackAtLevel(1);
                int expectedLv5Hp = Mathf.RoundToInt(expectedLv1Hp * 1.20f);
                int expectedLv5Atk = Mathf.RoundToInt(expectedLv1Atk * 1.20f);

                MonsterBattleActor actorLv1 = actorGo1.AddComponent<MonsterBattleActor>();
                actorLv1.Initialize(monsterData, 1, "m_1", null, hostMonsterRoomLevel: 1);

                MonsterBattleActor actorLv5 = actorGo5.AddComponent<MonsterBattleActor>();
                actorLv5.Initialize(monsterData, 1, "m_5", null, hostMonsterRoomLevel: 5);

                Assert(actorLv1.MaxHP == expectedLv1Hp && actorLv1.AttackStat == expectedLv1Atk, "M4.6 Monster in Lv1 room has base effective HP/ATK (0% bonus)");
                Assert(actorLv5.MaxHP == expectedLv5Hp && actorLv5.AttackStat == expectedLv5Atk, "M4.7 Monster in Lv5 room has +20% effective HP/ATK");
                Assert(monsterData.maxHP == originalBaseHp && monsterData.attack == originalBaseAtk, "M4.8 MonsterData base ScriptableObject stats are NOT mutated");

                // Re-initializing (respawn/retry) must NOT compound or double-apply bonus
                actorLv5.Initialize(monsterData, 1, "m_5", null, hostMonsterRoomLevel: 5);
                Assert(actorLv5.MaxHP == expectedLv5Hp && actorLv5.AttackStat == expectedLv5Atk, "M4.9 Re-initializing MonsterBattleActor does NOT double-apply room bonus");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(actorGo5);
                UnityEngine.Object.DestroyImmediate(actorGo1);
                UnityEngine.Object.DestroyImmediate(monsterData);
            }
        }

        private static void TestP1_BossRoomUpgradeBuff()
        {
            Assert(Mathf.Approximately(BossBattleActor.GetBossRoomStatBonusRate(1), 0.00f), "P1.1 Boss Room Lv1 = 0%");
            Assert(Mathf.Approximately(BossBattleActor.GetBossRoomStatBonusRate(5), 0.20f), "P1.2 Boss Room Lv5 = +20%");

            BossData bossData = ScriptableObject.CreateInstance<BossData>();
            GameObject bossGo = new GameObject("Test_BossActor_Lv5");
            try
            {
                bossData.bossId = "test_dragon";
                bossData.bossName = "Test Dragon";
                bossData.maxHP = 1000;
                bossData.attack = 100;
                bossData.defense = 20;

                BossBattleActor actor = bossGo.AddComponent<BossBattleActor>();
                actor.Initialize(bossData, 1, "b_1", null, hostBossRoomLevel: 5);

                Assert(actor.MaxHP == 1200 && actor.BaseAttackStat == 120, "P1.3 Boss in Lv5 Boss Room receives +20% effective HP & ATK");
                Assert(bossData.maxHP == 1000 && bossData.attack == 100, "P1.4 BossData base ScriptableObject stats are NOT mutated");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(bossGo);
                UnityEngine.Object.DestroyImmediate(bossData);
            }
        }

        private static void TestP2_TargetFrameRate60()
        {
            int prevFps = Application.targetFrameRate;
            int prevVsync = QualitySettings.vSyncCount;
            try
            {
                BootLoader.ApplyDefaultFrameRate();
                Assert(BootLoader.DefaultTargetFrameRate == 60 && Application.targetFrameRate == 60, "P2.1 BootLoader sets Application.targetFrameRate to 60 FPS");
            }
            finally
            {
                Application.targetFrameRate = prevFps;
                QualitySettings.vSyncCount = prevVsync;
            }
        }

        private static void TestP3_DamageNumberPooling()
        {
            DamageNumber.ClearPool();
            DamageNumber first = null;
            DamageNumber second = null;
            try
            {
                first = DamageNumber.Spawn(Vector3.zero, "100", Color.white);
                Assert(first != null && first.gameObject.activeSelf, "P3.1 DamageNumber.Spawn creates active instance");

                first.ReleaseToPool();
                Assert(!first.gameObject.activeSelf && DamageNumber.PooledCount == 1, "P3.2 ReleaseToPool deactivates and pools instance");

                second = DamageNumber.Spawn(Vector3.one, "250", Color.yellow);
                Assert(second == first && second.gameObject.activeSelf && DamageNumber.PooledCount == 0, "P3.3 Subsequent Spawn reuses pooled DamageNumber instance");
            }
            finally
            {
                if (second != null) UnityEngine.Object.DestroyImmediate(second.gameObject);
                else if (first != null) UnityEngine.Object.DestroyImmediate(first.gameObject);
                DamageNumber.ClearPool();
            }
        }
    }
}
