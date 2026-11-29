using System;
using System.Collections.Generic;
using UnityEngine;

namespace DreamDungeon
{
    [Serializable]
    public sealed class DungeonSaveData
    {
        public int saveVersion = 1;
        public long saveTimestamp = 0;

        [Header("Currencies")]
        public int gold = 1000;
        public int soul = 200;
        public int crystal = 0;

        [Header("Progression")]
        public DungeonProgressionData progression;

        [Header("Upgrades")]
        public int coreLevel = 1;
        public int gridDimension = 9;
        public int facilityGoldLevel = 1;
        public int facilitySoulLevel = 1;
        public int facilityCapacityLevel = 1;

        [Header("Layout")]
        public string dungeonLayoutJson = string.Empty;

        [Header("Inventories")]
        public string roomInventoryJson = string.Empty;
        public string monsterInventoryJson = string.Empty;
        public string trapInventoryJson = string.Empty;

        [Header("Milestone 7: Quests & Achievements")]
        public QuestSaveState questSaveState;
        public AchievementSaveState achievementSaveState;

        [Header("Milestone 8: World Map & Campaign")]
        public CampaignSaveState campaignSaveState;

        [Header("Milestone 9: Endless Dungeon & Challenge Mode")]
        public EndlessChallengeSaveState endlessChallengeSaveState;

        public DungeonSaveData()
        {
            saveVersion = 4;
            saveTimestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            gold = 1000;
            soul = 200;
            crystal = 0;
            progression = new DungeonProgressionData();
            coreLevel = 1;
            gridDimension = 9;
            facilityGoldLevel = 1;
            facilitySoulLevel = 1;
            facilityCapacityLevel = 1;
            dungeonLayoutJson = string.Empty;
            roomInventoryJson = string.Empty;
            monsterInventoryJson = string.Empty;
            trapInventoryJson = string.Empty;
            questSaveState = new QuestSaveState();
            achievementSaveState = new AchievementSaveState();
            campaignSaveState = new CampaignSaveState();
            endlessChallengeSaveState = new EndlessChallengeSaveState();
        }
    }

    [DefaultExecutionOrder(-50)]
    public sealed class SaveManager : MonoBehaviour
    {
        public static SaveManager Instance { get; private set; }

        private const string SaveKey = "DreamDungeon_SaveData";
        private const string PermanentAchievementSaveKey = "DreamDungeon_AchievementData";
        private const string PermanentQuestSaveKey = "DreamDungeon_QuestData";
        private const string PermanentCampaignSaveKey = "DreamDungeon_CampaignData";
        private const string PermanentEndlessChallengeSaveKey = "DreamDungeon_EndlessChallengeData";

        private static string ScopedKey(string baseKey)
        {
            string pid = AuthenticationManager.Instance != null && AuthenticationManager.Instance.IsSignedIn
                ? AuthenticationManager.Instance.PlayerId
                : string.Empty;
            if (string.IsNullOrWhiteSpace(pid)) return baseKey;
            return $"{baseKey}_{pid}";
        }

        public event Action OnGameSaved;
        public event Action OnGameLoaded;
        private bool isSaving;
        private bool isLoading;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                if (transform.parent == null && gameObject.GetComponents<Component>().Length <= 2)
                {
                    Destroy(gameObject);
                }
                else
                {
                    Destroy(this);
                }
                return;
            }
            Instance = this;
            if (transform.parent == null && gameObject.GetComponents<Component>().Length <= 2)
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            if (GameManager.IsNewGameRequested)
            {
                GameManager.ClearNewGameRequest();
                ResetGame();
                return;
            }

            // When signed in with Cloud Save loaded, Cloud data is authoritative over local PlayerPrefs
            if (!BattleSession.ReturnPending && !BattleSession.ConsumeRestoredThisSceneLoad())
            {
                if (AuthenticationManager.Instance != null && AuthenticationManager.Instance.IsSignedIn &&
                    PlayerDatabaseManager.Instance?.CurrentData != null)
                {
                    PlayerDatabaseManager.Instance.ApplyModelToActiveGameSystems(PlayerDatabaseManager.Instance.CurrentData);
                    OnGameLoaded?.Invoke();
                    return;
                }

                LoadPermanentState();
                LoadGame();
            }
            else
            {
                LoadPermanentState();
            }
        }

        public bool HasSave()
        {
            return PlayerPrefs.HasKey(ScopedKey(SaveKey));
        }

        /// <summary>
        /// Restores Dungeon Progression, Core Level, Grid Expansion, Facilities, and Permanent Quest/Achievement/Campaign state
        /// without overwriting currencies or dungeon layout (used when returning from Battle so nothing resets to Level 1).
        /// </summary>
        public void RestoreProgressionAndUpgradesBeforeBattleSave()
        {
            LoadPermanentState();

            DungeonProgressionManager progMgr = DungeonProgressionManager.Instance ?? FindAnyObjectByType<DungeonProgressionManager>();
            DungeonProgressionData bestProg = null;

            // 1. Check authoritative Cloud Save in memory first
            if (PlayerDatabaseManager.Instance?.CurrentData?.progressionData != null)
            {
                var cloudProg = PlayerDatabaseManager.Instance.CurrentData.progressionData;
                if (!string.IsNullOrEmpty(cloudProg.dungeonProgressionJson))
                {
                    bestProg = JsonUtility.FromJson<DungeonProgressionData>(cloudProg.dungeonProgressionJson);
                }
                if (bestProg == null && (cloudProg.playerLevel > 1 || cloudProg.exp > 0))
                {
                    var stats = PlayerDatabaseManager.Instance.CurrentData.statisticsData;
                    bestProg = new DungeonProgressionData
                    {
                        dungeonLevel = Mathf.Max(1, cloudProg.playerLevel),
                        currentExp = Mathf.Max(0, cloudProg.exp),
                        totalExpEarned = stats != null ? stats.totalExpEarned : 0,
                        totalRaids = stats != null ? stats.totalRaids : 0,
                        totalVictories = stats != null ? stats.totalVictories : 0,
                        totalDefeats = stats != null ? stats.totalDefeats : 0,
                        totalBossesDefeated = stats != null ? stats.totalBossesDefeated : 0,
                        highestWaveCleared = stats != null ? stats.highestWaveCleared : 0
                    };
                }
            }

            try
            {
                if (HasSave())
                {
                    string json = PlayerPrefs.GetString(ScopedKey(SaveKey), string.Empty);
                    if (!string.IsNullOrEmpty(json))
                    {
                        var saveData = JsonUtility.FromJson<DungeonSaveData>(json);
                        if (saveData != null)
                        {
                            if (saveData.progression != null)
                            {
                                bool localIsHigher = bestProg == null ||
                                    saveData.progression.dungeonLevel > bestProg.dungeonLevel ||
                                    (saveData.progression.dungeonLevel == bestProg.dungeonLevel && saveData.progression.totalExpEarned > bestProg.totalExpEarned) ||
                                    saveData.progression.totalRaids > bestProg.totalRaids;
                                if (localIsHigher) bestProg = saveData.progression;
                            }
                            if (DungeonCoreUpgradeManager.Instance != null && saveData.coreLevel > DungeonCoreUpgradeManager.Instance.CoreLevel)
                            {
                                DungeonCoreUpgradeManager.Instance.SetLevel(saveData.coreLevel);
                            }
                            if (DungeonExpansionManager.Instance != null && saveData.gridDimension > DungeonExpansionManager.Instance.CurrentDimension)
                            {
                                DungeonExpansionManager.Instance.SetDimension(saveData.gridDimension);
                            }
                            if (DungeonFacilityManager.Instance != null)
                            {
                                DungeonFacilityManager.Instance.SetLevels(
                                    Mathf.Max(DungeonFacilityManager.Instance.GoldFacilityLevel, saveData.facilityGoldLevel),
                                    Mathf.Max(DungeonFacilityManager.Instance.SoulFacilityLevel, saveData.facilitySoulLevel),
                                    Mathf.Max(DungeonFacilityManager.Instance.CapacityFacilityLevel, saveData.facilityCapacityLevel));
                            }
                        }
                    }
                }

                if (progMgr != null && bestProg != null)
                {
                    bool shouldImport = bestProg.dungeonLevel > progMgr.CurrentLevel ||
                        (bestProg.dungeonLevel == progMgr.CurrentLevel && bestProg.totalExpEarned > progMgr.TotalExpEarned) ||
                        bestProg.totalRaids > progMgr.TotalRaids;
                    if (shouldImport)
                    {
                        progMgr.ImportData(bestProg);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveManager] Failed to restore progression/upgrades: {ex.Message}");
            }
        }

        public void SaveAchievements()
        {
            if (isSaving || isLoading) return;
            isSaving = true;
            try
            {
                if (AchievementManager.Instance != null)
                {
                    var achState = AchievementManager.Instance.ExportSaveState();
                    PlayerPrefs.SetString(ScopedKey(PermanentAchievementSaveKey), JsonUtility.ToJson(achState, false));
                }
                if (QuestManager.Instance != null)
                {
                    var qState = QuestManager.Instance.ExportSaveState();
                    PlayerPrefs.SetString(ScopedKey(PermanentQuestSaveKey), JsonUtility.ToJson(qState, false));
                }
                if (CampaignManager.Instance != null)
                {
                    var cState = CampaignManager.Instance.ExportSaveState();
                    PlayerPrefs.SetString(ScopedKey(PermanentCampaignSaveKey), JsonUtility.ToJson(cState, false));
                }
                if (EndlessChallengeManager.Instance != null)
                {
                    var ecState = EndlessChallengeManager.Instance.ExportSaveState();
                    PlayerPrefs.SetString(ScopedKey(PermanentEndlessChallengeSaveKey), JsonUtility.ToJson(ecState, false));
                }
                PlayerPrefs.Save();
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveManager] Failed to save permanent state: {ex.Message}");
            }
            finally
            {
                isSaving = false;
            }
        }

        public bool LoadPermanentState()
        {
            if (isLoading) return false;
            isLoading = true;
            bool loadedAny = false;
            try
            {
                if (PlayerPrefs.HasKey(ScopedKey(PermanentAchievementSaveKey)) && AchievementManager.Instance != null)
                {
                    string achJson = PlayerPrefs.GetString(ScopedKey(PermanentAchievementSaveKey), string.Empty);
                    if (!string.IsNullOrEmpty(achJson))
                    {
                        var achState = JsonUtility.FromJson<AchievementSaveState>(achJson);
                        if (achState != null)
                        {
                            AchievementManager.Instance.ImportSaveState(achState);
                            loadedAny = true;
                        }
                    }
                }
                if (PlayerPrefs.HasKey(ScopedKey(PermanentQuestSaveKey)) && QuestManager.Instance != null)
                {
                    string qJson = PlayerPrefs.GetString(ScopedKey(PermanentQuestSaveKey), string.Empty);
                    if (!string.IsNullOrEmpty(qJson))
                    {
                        var qState = JsonUtility.FromJson<QuestSaveState>(qJson);
                        if (qState != null)
                        {
                            QuestManager.Instance.ImportSaveState(qState);
                            loadedAny = true;
                        }
                    }
                }
                if (PlayerPrefs.HasKey(ScopedKey(PermanentCampaignSaveKey)) && CampaignManager.Instance != null)
                {
                    string cJson = PlayerPrefs.GetString(ScopedKey(PermanentCampaignSaveKey), string.Empty);
                    if (!string.IsNullOrEmpty(cJson))
                    {
                        var cState = JsonUtility.FromJson<CampaignSaveState>(cJson);
                        if (cState != null)
                        {
                            CampaignManager.Instance.ImportSaveState(cState);
                            loadedAny = true;
                        }
                    }
                }
                if (PlayerPrefs.HasKey(ScopedKey(PermanentEndlessChallengeSaveKey)) && EndlessChallengeManager.Instance != null)
                {
                    string ecJson = PlayerPrefs.GetString(ScopedKey(PermanentEndlessChallengeSaveKey), string.Empty);
                    if (!string.IsNullOrEmpty(ecJson))
                    {
                        var ecState = JsonUtility.FromJson<EndlessChallengeSaveState>(ecJson);
                        if (ecState != null)
                        {
                            EndlessChallengeManager.Instance.ImportSaveState(ecState);
                            loadedAny = true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveManager] Failed to load permanent state: {ex.Message}");
            }
            finally
            {
                isLoading = false;
            }
            return loadedAny;
        }

        public void SaveGame()
        {
            if (isSaving || isLoading) return;
            isSaving = true;
            try
            {
                var saveData = new DungeonSaveData
                {
                    saveVersion = 3,
                    saveTimestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                };

                if (CurrencyManager.Instance != null)
                {
                    saveData.gold = CurrencyManager.Instance.Gold;
                    saveData.soul = CurrencyManager.Instance.Soul;
                    saveData.crystal = CurrencyManager.Instance.Crystal;
                }

                if (DungeonProgressionManager.Instance != null)
                {
                    saveData.progression = DungeonProgressionManager.Instance.ExportData();
                }

                if (DungeonCoreUpgradeManager.Instance != null)
                {
                    saveData.coreLevel = DungeonCoreUpgradeManager.Instance.CoreLevel;
                }

                if (DungeonExpansionManager.Instance != null)
                {
                    saveData.gridDimension = DungeonExpansionManager.Instance.CurrentDimension;
                }

                if (DungeonFacilityManager.Instance != null)
                {
                    saveData.facilityGoldLevel = DungeonFacilityManager.Instance.GoldFacilityLevel;
                    saveData.facilitySoulLevel = DungeonFacilityManager.Instance.SoulFacilityLevel;
                    saveData.facilityCapacityLevel = DungeonFacilityManager.Instance.CapacityFacilityLevel;
                }

                if (RoomManager.Instance != null)
                {
                    saveData.dungeonLayoutJson = RoomManager.Instance.LayoutToJson();
                }

                var roomInv = FindAnyObjectByType<RoomInventoryManager>();
                if (roomInv != null) saveData.roomInventoryJson = roomInv.ToJson();
                var monsterInv = FindAnyObjectByType<MonsterInventoryManager>();
                if (monsterInv != null) saveData.monsterInventoryJson = monsterInv.ToJson();
                var trapInv = FindAnyObjectByType<TrapInventoryManager>();
                if (trapInv != null) saveData.trapInventoryJson = trapInv.ToJson();

                if (QuestManager.Instance != null)
                {
                    saveData.questSaveState = QuestManager.Instance.ExportSaveState();
                    PlayerPrefs.SetString(ScopedKey(PermanentQuestSaveKey), JsonUtility.ToJson(saveData.questSaveState, false));
                }

                if (AchievementManager.Instance != null)
                {
                    saveData.achievementSaveState = AchievementManager.Instance.ExportSaveState();
                    PlayerPrefs.SetString(ScopedKey(PermanentAchievementSaveKey), JsonUtility.ToJson(saveData.achievementSaveState, false));
                }

                if (CampaignManager.Instance != null)
                {
                    saveData.campaignSaveState = CampaignManager.Instance.ExportSaveState();
                    PlayerPrefs.SetString(ScopedKey(PermanentCampaignSaveKey), JsonUtility.ToJson(saveData.campaignSaveState, false));
                }

                if (EndlessChallengeManager.Instance != null)
                {
                    saveData.endlessChallengeSaveState = EndlessChallengeManager.Instance.ExportSaveState();
                    PlayerPrefs.SetString(ScopedKey(PermanentEndlessChallengeSaveKey), JsonUtility.ToJson(saveData.endlessChallengeSaveState, false));
                }

                string json = JsonUtility.ToJson(saveData, false);
                PlayerPrefs.SetString(ScopedKey(SaveKey), json);
                PlayerPrefs.Save();

                // Sync to UGS / Player Database if signed in (capture synchronously so rapid scene switches never lose progression!)
                if (AuthenticationManager.Instance != null && AuthenticationManager.Instance.IsSignedIn &&
                    PlayerDatabaseManager.Instance != null)
                {
                    if (PlayerDatabaseManager.Instance.CurrentData != null)
                    {
                        PlayerDatabaseManager.Instance.CaptureActiveGameStateIntoModel(PlayerDatabaseManager.Instance.CurrentData);
                    }
                    PlayerDatabaseManager.Instance.RequestAutoSave(captureFromGameSystems: false);
                }

                OnGameSaved?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveManager] Failed to save game: {ex.Message}");
            }
            finally
            {
                isSaving = false;
            }
        }

        public bool LoadGame()
        {
            LoadPermanentState();
            if (!HasSave()) return false;

            try
            {
                string json = PlayerPrefs.GetString(ScopedKey(SaveKey), string.Empty);
                if (string.IsNullOrEmpty(json)) return false;

                var saveData = JsonUtility.FromJson<DungeonSaveData>(json);
                if (saveData == null) return false;

                if (CurrencyManager.Instance != null)
                {
                    CurrencyManager.Instance.SetGold(saveData.gold);
                    CurrencyManager.Instance.SetSoul(saveData.soul);
                    // Crystal Balance is authoritative from CrystalManager / PlayerDatabaseManager, never PlayerPrefs alone
                    int authCrystal = CrystalManager.Instance != null && AuthenticationManager.Instance != null && AuthenticationManager.Instance.IsSignedIn
                        ? CrystalManager.Instance.CrystalBalance
                        : saveData.crystal;
                    CurrencyManager.Instance.SetCrystal(authCrystal);
                }

                if (DungeonProgressionManager.Instance != null && saveData.progression != null)
                {
                    DungeonProgressionManager.Instance.ImportData(saveData.progression);
                }

                if (DungeonCoreUpgradeManager.Instance != null)
                {
                    DungeonCoreUpgradeManager.Instance.SetLevel(saveData.coreLevel);
                }

                if (DungeonExpansionManager.Instance != null)
                {
                    DungeonExpansionManager.Instance.SetDimension(saveData.gridDimension);
                }

                if (DungeonFacilityManager.Instance != null)
                {
                    DungeonFacilityManager.Instance.SetLevels(saveData.facilityGoldLevel, saveData.facilitySoulLevel, saveData.facilityCapacityLevel);
                }

                if (RoomManager.Instance != null && !string.IsNullOrEmpty(saveData.dungeonLayoutJson))
                {
                    RoomManager.Instance.LoadLayoutJson(saveData.dungeonLayoutJson, out _);
                }

                if (!string.IsNullOrEmpty(saveData.roomInventoryJson))
                {
                    FindAnyObjectByType<RoomInventoryManager>()?.LoadFromJson(saveData.roomInventoryJson, out _);
                }
                if (!string.IsNullOrEmpty(saveData.monsterInventoryJson))
                {
                    FindAnyObjectByType<MonsterInventoryManager>()?.LoadFromJson(saveData.monsterInventoryJson, out _);
                }
                if (!string.IsNullOrEmpty(saveData.trapInventoryJson))
                {
                    FindAnyObjectByType<TrapInventoryManager>()?.LoadFromJson(saveData.trapInventoryJson, out _);
                }

                if (QuestManager.Instance != null && saveData.questSaveState != null &&
                    (saveData.questSaveState.entries.Count > 0 || saveData.questSaveState.activeDailyQuestIds.Count > 0))
                {
                    QuestManager.Instance.ImportSaveState(saveData.questSaveState);
                }

                if (AchievementManager.Instance != null && saveData.achievementSaveState != null && saveData.achievementSaveState.entries.Count > 0)
                {
                    AchievementManager.Instance.ImportSaveState(saveData.achievementSaveState);
                }

                if (CampaignManager.Instance != null && saveData.campaignSaveState != null &&
                    (saveData.campaignSaveState.unlockedRegionIds.Count > 0 || saveData.campaignSaveState.stageRecords.Count > 0))
                {
                    CampaignManager.Instance.ImportSaveState(saveData.campaignSaveState);
                }

                if (EndlessChallengeManager.Instance != null && saveData.endlessChallengeSaveState != null)
                {
                    EndlessChallengeManager.Instance.ImportSaveState(saveData.endlessChallengeSaveState);
                }

                OnGameLoaded?.Invoke();
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveManager] Failed to load game: {ex.Message}");
                return false;
            }
        }

        public void ResetGame()
        {
            // Preserve permanent Achievements & Quest progress across New Game / Play Again resets
            SaveAchievements();

            PlayerPrefs.DeleteKey(ScopedKey(SaveKey));
            PlayerPrefs.Save();

            BattleSession.Reset();
            GameManager.Instance?.ResetExperience();
            CurrencyManager.Instance?.ResetCurrencies();
            DungeonProgressionManager.Instance?.ResetProgression();
            DungeonCoreUpgradeManager.Instance?.ResetUpgrade();
            DungeonExpansionManager.Instance?.ResetExpansion();
            DungeonFacilityManager.Instance?.ResetFacilities();
            RoomManager.Instance?.ResetToInitialState();

            LoadPermanentState();

            OnGameLoaded?.Invoke();
        }
    }
}
