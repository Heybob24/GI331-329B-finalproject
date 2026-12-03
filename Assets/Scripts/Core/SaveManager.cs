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
        public const string SharedCurrencySaveKey = "DreamDungeon_SharedCurrency";
        public const string PermanentAchievementSaveKey = "DreamDungeon_AchievementData";
        public const string PermanentQuestSaveKey = "DreamDungeon_QuestData";
        private const string PermanentCampaignSaveKey = "DreamDungeon_CampaignData";
        private const string PermanentEndlessChallengeSaveKey = "DreamDungeon_EndlessChallengeData";
        public const string PermanentCrystalShopSaveKey = "DreamDungeon_CrystalShopState";

        [Serializable]
        private sealed class SharedCurrencySaveData
        {
            public int gold = 1000;
            public int soul = 200;
            public int crystal = 0;
            public long saveTimestamp = 0;
        }

        public static bool TryGetSharedCurrency(out int gold, out int soul, out int crystal)
        {
            gold = 1000;
            soul = 200;
            crystal = 0;

            string key = ScopedKey(SharedCurrencySaveKey);
            if (PlayerPrefs.HasKey(key))
            {
                string json = PlayerPrefs.GetString(key, string.Empty);
                if (!string.IsNullOrEmpty(json))
                {
                    try
                    {
                        var shared = JsonUtility.FromJson<SharedCurrencySaveData>(json);
                        if (shared != null)
                        {
                            gold = Mathf.Max(0, shared.gold);
                            soul = Mathf.Max(0, shared.soul);
                            crystal = Mathf.Max(0, shared.crystal);
                            return true;
                        }
                    }
                    catch { }
                }
            }

            // One-time migration fallback from existing per-mode saves or cloud currencyData
            bool found = false;
            long bestTs = long.MinValue;
            SelectedGameMode[] modes = { SelectedGameMode.Campaign, SelectedGameMode.Endless, SelectedGameMode.Challenge, SelectedGameMode.Custom };
            for (int i = 0; i < modes.Length; i++)
            {
                if (TryPeekModeSave(modes[i], out DungeonSaveData modeSave) && modeSave != null)
                {
                    if (!found || modeSave.saveTimestamp > bestTs)
                    {
                        bestTs = modeSave.saveTimestamp;
                        gold = Mathf.Max(0, modeSave.gold);
                        soul = Mathf.Max(0, modeSave.soul);
                        crystal = Mathf.Max(0, modeSave.crystal);
                        found = true;
                    }
                }
            }

            if (PlayerDatabaseManager.Instance?.CurrentData?.currencyData != null)
            {
                var cloudCur = PlayerDatabaseManager.Instance.CurrentData.currencyData;
                long cloudTs = PlayerDatabaseManager.Instance.CurrentData.lastModifiedTimestampUtc;
                if (!found || cloudTs > bestTs)
                {
                    gold = Mathf.Max(0, cloudCur.gold);
                    soul = Mathf.Max(0, cloudCur.soul);
                    crystal = Mathf.Max(0, cloudCur.crystalBalance);
                    found = true;
                }
            }

            if (found)
            {
                SaveSharedCurrency(gold, soul, crystal);
            }
            return found;
        }

        public static void SaveSharedCurrency(int gold, int soul, int crystal)
        {
            var data = new SharedCurrencySaveData
            {
                gold = Mathf.Max(0, gold),
                soul = Mathf.Max(0, soul),
                crystal = Mathf.Max(0, crystal),
                saveTimestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            };
            PlayerPrefs.SetString(ScopedKey(SharedCurrencySaveKey), JsonUtility.ToJson(data, false));

            if (PlayerDatabaseManager.Instance?.CurrentData?.currencyData != null)
            {
                PlayerDatabaseManager.Instance.CurrentData.currencyData.gold = data.gold;
                PlayerDatabaseManager.Instance.CurrentData.currencyData.soul = data.soul;
            }
        }

        public static void ApplySharedCurrencyToActiveCurrencyManager()
        {
            if (CurrencyManager.Instance == null) return;
            if (!TryGetSharedCurrency(out int sharedGold, out int sharedSoul, out int sharedCrystal)) return;

            CurrencyManager.Instance.SetGold(sharedGold);
            CurrencyManager.Instance.SetSoul(sharedSoul);
            int authCrystal = CrystalManager.Instance != null && AuthenticationManager.Instance != null && AuthenticationManager.Instance.IsSignedIn
                ? CrystalManager.Instance.CrystalBalance
                : sharedCrystal;
            CurrencyManager.Instance.SetCrystal(authCrystal);
        }

        public static string GetScopedKey(string baseKey) => ScopedKey(baseKey);

        public static SelectedGameMode ActiveSaveMode
        {
            get
            {
                if (SelectedGameModeManager.Instance != null)
                    return SelectedGameModeManager.Instance.CurrentMode;
                int saved = PlayerPrefs.GetInt("DD_SelectedGameMode", (int)SelectedGameMode.Campaign);
                return Enum.IsDefined(typeof(SelectedGameMode), saved) ? (SelectedGameMode)saved : SelectedGameMode.Campaign;
            }
        }

        public static string GetModeSaveKey(SelectedGameMode mode)
        {
            return ScopedKey($"{SaveKey}_{mode}");
        }

        public static bool TryPeekModeSave(SelectedGameMode mode, out DungeonSaveData data)
        {
            data = null;
            string modeKey = GetModeSaveKey(mode);
            string json = PlayerPrefs.HasKey(modeKey) ? PlayerPrefs.GetString(modeKey, string.Empty) : string.Empty;

            // Legacy migration fallback: old single-slot save belongs to Campaign only
            if (string.IsNullOrEmpty(json) && mode == SelectedGameMode.Campaign)
            {
                string legacyKey = ScopedKey(SaveKey);
                if (PlayerPrefs.HasKey(legacyKey))
                {
                    json = PlayerPrefs.GetString(legacyKey, string.Empty);
                }
            }

            if (string.IsNullOrEmpty(json)) return false;
            try
            {
                data = JsonUtility.FromJson<DungeonSaveData>(json);
                return data != null;
            }
            catch
            {
                data = null;
                return false;
            }
        }

        /// <summary>
        /// Persists Gold/Soul deltas directly into the shared wallet and active mode save when CurrencyManager
        /// is not present in the current scene (e.g. ShopScene).
        /// </summary>
        public static bool AddCurrencyToActiveModeSave(int goldDelta, int soulDelta)
        {
            try
            {
                SelectedGameMode mode = ActiveSaveMode;
                if (!TryPeekModeSave(mode, out DungeonSaveData data) || data == null)
                {
                    data = new DungeonSaveData();
                }

                int baseGold = data.gold;
                int baseSoul = data.soul;
                int baseCrystal = data.crystal;
                if (TryGetSharedCurrency(out int sharedGold, out int sharedSoul, out int sharedCrystal))
                {
                    baseGold = sharedGold;
                    baseSoul = sharedSoul;
                    baseCrystal = sharedCrystal;
                }

                long nextGold = Math.Max(0L, Math.Min((long)int.MaxValue, (long)baseGold + goldDelta));
                long nextSoul = Math.Max(0L, Math.Min((long)int.MaxValue, (long)baseSoul + soulDelta));
                data.gold = (int)nextGold;
                data.soul = (int)nextSoul;
                data.crystal = baseCrystal;
                data.saveTimestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

                SaveSharedCurrency(data.gold, data.soul, data.crystal);

                string json = JsonUtility.ToJson(data, false);
                PlayerPrefs.SetString(GetModeSaveKey(mode), json);
                PlayerPrefs.Save();

                if (PlayerDatabaseManager.Instance?.CurrentData != null)
                {
                    var model = PlayerDatabaseManager.Instance.CurrentData;
                    model.SetModeSaveSlot(mode, data.saveTimestamp, json);
                    if (model.currencyData != null)
                    {
                        model.currencyData.gold = data.gold;
                        model.currencyData.soul = data.soul;
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveManager] Failed to add currency to active mode save: {ex.Message}");
                return false;
            }
        }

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
        private int loadDepth;
        private bool hasCompletedInitialLoad;
        private float lastBackgroundSaveRealtime = -10f;
        private RoomInventoryManager cachedRoomInventory;
        private MonsterInventoryManager cachedMonsterInventory;
        private bool IsLoading => loadDepth > 0;
        public bool IsBusyLoading => IsLoading;

        private RoomInventoryManager GetRoomInventory()
        {
            if (cachedRoomInventory == null)
            {
                cachedRoomInventory = FindAnyObjectByType<RoomInventoryManager>();
            }
            return cachedRoomInventory;
        }

        private MonsterInventoryManager GetMonsterInventory()
        {
            if (cachedMonsterInventory == null)
            {
                cachedMonsterInventory = FindAnyObjectByType<MonsterInventoryManager>();
            }
            return cachedMonsterInventory;
        }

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
            hasCompletedInitialLoad = false;
            loadDepth = 0;
            if (transform.parent == null && gameObject.GetComponents<Component>().Length <= 2)
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
            {
                SaveOnBackground();
            }
        }

        private void OnApplicationQuit()
        {
            SaveOnBackground();
        }

        /// <summary>
        /// Saves active mode & permanent data when the app enters background or exits,
        /// strictly respecting loadDepth, re-entrancy, and debounce guards so Cloud Save is not spammed.
        /// </summary>
        public void SaveOnBackground()
        {
            if (isSaving || IsLoading || !hasCompletedInitialLoad) return;
            float now = Time.realtimeSinceStartup;
            if (now - lastBackgroundSaveRealtime < 0.5f) return;
            lastBackgroundSaveRealtime = now;
            SaveGame();
        }

        private void Start()
        {
            if (GameManager.IsNewGameRequested)
            {
                GameManager.ClearNewGameRequest();
                hasCompletedInitialLoad = true;
                ResetGame();
                return;
            }

            loadDepth++;
            try
            {
                // When signed in with Cloud Save loaded, prefer whichever of Cloud or Local is newer/more complete FOR THIS MODE
                if (!BattleSession.ReturnPending && !BattleSession.ConsumeRestoredThisSceneLoad())
                {
                    SelectedGameMode mode = ActiveSaveMode;
                    if (AuthenticationManager.Instance != null && AuthenticationManager.Instance.IsSignedIn &&
                        PlayerDatabaseManager.Instance?.CurrentData != null)
                    {
                        var cloudData = PlayerDatabaseManager.Instance.CurrentData;
                        var cloudSlot = cloudData.GetModeSaveSlot(mode);
                        bool hasLocal = TryPeekModeSave(mode, out DungeonSaveData localData);

                        bool cloudHasModeData = (cloudSlot != null && !string.IsNullOrEmpty(cloudSlot.dungeonSaveJson)) ||
                                                (mode == SelectedGameMode.Campaign && !string.IsNullOrEmpty(cloudData.dungeonData?.dungeonLayoutJson));
                        long cloudSlotTs = cloudSlot != null ? cloudSlot.saveTimestamp : (mode == SelectedGameMode.Campaign ? cloudData.lastModifiedTimestampUtc : 0);

                        bool useLocalInstead = hasLocal && (!cloudHasModeData || localData.saveTimestamp > cloudSlotTs);
                        if (useLocalInstead)
                        {
                            LoadPermanentState();
                            LoadGame();
                            PlayerDatabaseManager.Instance.CaptureActiveGameStateIntoModel(cloudData);
                            return;
                        }

                        PlayerDatabaseManager.Instance.ApplyModelToActiveGameSystems(cloudData);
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
            finally
            {
                loadDepth = Mathf.Max(0, loadDepth - 1);
                hasCompletedInitialLoad = true;
            }
        }

        public static bool HasLocalSave()
        {
            return HasLocalSave(ActiveSaveMode);
        }

        public static bool HasLocalSave(SelectedGameMode mode)
        {
            if (PlayerPrefs.HasKey(GetModeSaveKey(mode))) return true;
            return mode == SelectedGameMode.Campaign && PlayerPrefs.HasKey(ScopedKey(SaveKey));
        }

        public bool HasSave()
        {
            return HasLocalSave(ActiveSaveMode);
        }

        /// <summary>
        /// Restores Dungeon Progression, Core Level, Grid Expansion, Facilities, and Permanent Quest/Achievement/Campaign state
        /// without overwriting currencies or dungeon layout (used when returning from Battle so nothing resets to Level 1).
        /// </summary>
        public void RestoreProgressionAndUpgradesBeforeBattleSave()
        {
            loadDepth++;
            try
            {
                LoadPermanentState();

            DungeonProgressionManager progMgr = DungeonProgressionManager.Instance ?? FindAnyObjectByType<DungeonProgressionManager>();
            DungeonProgressionData bestProg = null;
            SelectedGameMode mode = ActiveSaveMode;

            // 1. Check authoritative Cloud Save in memory for this mode first
            if (PlayerDatabaseManager.Instance?.CurrentData != null)
            {
                var cloudData = PlayerDatabaseManager.Instance.CurrentData;
                var cloudSlot = cloudData.GetModeSaveSlot(mode);
                if (cloudSlot != null && !string.IsNullOrEmpty(cloudSlot.dungeonSaveJson))
                {
                    var slotSave = JsonUtility.FromJson<DungeonSaveData>(cloudSlot.dungeonSaveJson);
                    if (slotSave != null)
                    {
                        bestProg = slotSave.progression;
                        if (DungeonCoreUpgradeManager.Instance != null && slotSave.coreLevel > DungeonCoreUpgradeManager.Instance.CoreLevel)
                            DungeonCoreUpgradeManager.Instance.SetLevel(slotSave.coreLevel);
                        if (DungeonExpansionManager.Instance != null && slotSave.gridDimension > DungeonExpansionManager.Instance.CurrentDimension)
                            DungeonExpansionManager.Instance.SetDimension(slotSave.gridDimension);
                        if (DungeonFacilityManager.Instance != null)
                        {
                            DungeonFacilityManager.Instance.SetLevels(
                                Mathf.Max(DungeonFacilityManager.Instance.GoldFacilityLevel, slotSave.facilityGoldLevel),
                                Mathf.Max(DungeonFacilityManager.Instance.SoulFacilityLevel, slotSave.facilitySoulLevel),
                                Mathf.Max(DungeonFacilityManager.Instance.CapacityFacilityLevel, slotSave.facilityCapacityLevel));
                        }
                    }
                }
                else if (mode == SelectedGameMode.Campaign && cloudData.progressionData != null)
                {
                    var cloudProg = cloudData.progressionData;
                    if (!string.IsNullOrEmpty(cloudProg.dungeonProgressionJson))
                    {
                        bestProg = JsonUtility.FromJson<DungeonProgressionData>(cloudProg.dungeonProgressionJson);
                    }
                    if (bestProg == null && (cloudProg.playerLevel > 1 || cloudProg.exp > 0))
                    {
                        var stats = cloudData.statisticsData;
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
            }

            if (TryPeekModeSave(mode, out DungeonSaveData saveData) && saveData != null)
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
            finally
            {
                loadDepth = Mathf.Max(0, loadDepth - 1);
                hasCompletedInitialLoad = true;
            }
        }

        public void SaveAchievements()
        {
            if (isSaving || IsLoading) return;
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
                if (CrystalShopManager.Instance != null)
                {
                    CrystalShopManager.Instance.SaveStateToLocal();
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
            loadDepth++;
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
                if (CrystalShopManager.Instance != null && PlayerPrefs.HasKey(ScopedKey(PermanentCrystalShopSaveKey)))
                {
                    CrystalShopManager.Instance.LoadStateFromLocal();
                    loadedAny = true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveManager] Failed to load permanent state: {ex.Message}");
            }
            finally
            {
                loadDepth = Mathf.Max(0, loadDepth - 1);
            }
            return loadedAny;
        }

        public DungeonSaveData BuildCurrentModeSaveData()
        {
            var saveData = new DungeonSaveData
            {
                saveVersion = 4,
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

            var roomInv = GetRoomInventory();
            if (roomInv != null) saveData.roomInventoryJson = roomInv.ToJson();
            var monsterInv = GetMonsterInventory();
            if (monsterInv != null) saveData.monsterInventoryJson = monsterInv.ToJson();

            return saveData;
        }

        public void ApplyModeSaveData(DungeonSaveData saveData)
        {
            if (saveData == null) return;
            loadDepth++;
            try
            {
                if (CurrencyManager.Instance != null)
                {
                    int goldToApply = saveData.gold;
                    int soulToApply = saveData.soul;
                    int crystalToApply = saveData.crystal;
                    if (TryGetSharedCurrency(out int sharedGold, out int sharedSoul, out int sharedCrystal))
                    {
                        goldToApply = sharedGold;
                        soulToApply = sharedSoul;
                        crystalToApply = sharedCrystal;
                    }
                    else
                    {
                        SaveSharedCurrency(goldToApply, soulToApply, crystalToApply);
                    }

                    CurrencyManager.Instance.SetGold(goldToApply);
                    CurrencyManager.Instance.SetSoul(soulToApply);
                    int authCrystal = CrystalManager.Instance != null && AuthenticationManager.Instance != null && AuthenticationManager.Instance.IsSignedIn
                        ? CrystalManager.Instance.CrystalBalance
                        : crystalToApply;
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
                    GetRoomInventory()?.LoadFromJson(saveData.roomInventoryJson, out _);
                }
                if (!string.IsNullOrEmpty(saveData.monsterInventoryJson))
                {
                    GetMonsterInventory()?.LoadFromJson(saveData.monsterInventoryJson, out _);
                }
            }
            finally
            {
                loadDepth = Mathf.Max(0, loadDepth - 1);
            }
        }

        public void SaveGame()
        {
            if (isSaving || IsLoading || !hasCompletedInitialLoad) return;
            isSaving = true;
            try
            {
                SelectedGameMode mode = ActiveSaveMode;
                var saveData = BuildCurrentModeSaveData();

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

                if (CrystalShopManager.Instance != null)
                {
                    CrystalShopManager.Instance.SaveStateToLocal();
                }

                SaveSharedCurrency(saveData.gold, saveData.soul, saveData.crystal);

                string json = JsonUtility.ToJson(saveData, false);
                PlayerPrefs.SetString(GetModeSaveKey(mode), json);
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
            loadDepth++;
            try
            {
                LoadPermanentState();
                SelectedGameMode mode = ActiveSaveMode;
                if (!TryPeekModeSave(mode, out DungeonSaveData saveData) || saveData == null)
                {
                    ApplySharedCurrencyToActiveCurrencyManager();
                    return false;
                }

                ApplyModeSaveData(saveData);

                if (!PlayerPrefs.HasKey(ScopedKey(PermanentQuestSaveKey)) &&
                    QuestManager.Instance != null && saveData.questSaveState != null &&
                    (saveData.questSaveState.entries.Count > 0 || saveData.questSaveState.activeDailyQuestIds.Count > 0))
                {
                    QuestManager.Instance.ImportSaveState(saveData.questSaveState);
                }

                if (!PlayerPrefs.HasKey(ScopedKey(PermanentAchievementSaveKey)) &&
                    AchievementManager.Instance != null && saveData.achievementSaveState != null && saveData.achievementSaveState.entries.Count > 0)
                {
                    AchievementManager.Instance.ImportSaveState(saveData.achievementSaveState);
                }

                if (!PlayerPrefs.HasKey(ScopedKey(PermanentCampaignSaveKey)) &&
                    CampaignManager.Instance != null && saveData.campaignSaveState != null &&
                    (saveData.campaignSaveState.unlockedRegionIds.Count > 0 || saveData.campaignSaveState.stageRecords.Count > 0))
                {
                    CampaignManager.Instance.ImportSaveState(saveData.campaignSaveState);
                }

                if (!PlayerPrefs.HasKey(ScopedKey(PermanentEndlessChallengeSaveKey)) &&
                    EndlessChallengeManager.Instance != null && saveData.endlessChallengeSaveState != null)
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
            finally
            {
                loadDepth = Mathf.Max(0, loadDepth - 1);
            }
        }

        public void ResetGame()
        {
            // Preserve permanent Achievements & Quest progress across New Game / Play Again resets
            SaveAchievements();

            SelectedGameMode mode = ActiveSaveMode;
            PlayerPrefs.DeleteKey(GetModeSaveKey(mode));
            if (mode == SelectedGameMode.Campaign)
            {
                PlayerPrefs.DeleteKey(ScopedKey(SaveKey));
            }
            PlayerPrefs.Save();

            BattleSession.Reset();
            GameManager.Instance?.ResetExperience();
            CurrencyManager.Instance?.ResetCurrencies();
            DungeonProgressionManager.Instance?.ResetProgression();
            DungeonCoreUpgradeManager.Instance?.ResetUpgrade();
            DungeonExpansionManager.Instance?.ResetExpansion();
            DungeonFacilityManager.Instance?.ResetFacilities();
            RoomManager.Instance?.ResetToInitialState();

            if (CurrencyManager.Instance != null)
            {
                ApplySharedCurrencyToActiveCurrencyManager();
            }

            LoadPermanentState();

            OnGameLoaded?.Invoke();
        }
    }
}
