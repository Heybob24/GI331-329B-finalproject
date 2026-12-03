using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
#if UGS_CLOUDSAVE_ENABLED
using Unity.Services.CloudSave;
#endif

namespace DreamDungeon
{
    public struct DatabaseOperationResult
    {
        public bool Success;
        public AuthErrorCode ErrorCode;
        public string Message;
        public PlayerDataModel Data;
    }

    public sealed class PlayerDatabaseManager : MonoBehaviour
    {
        public static PlayerDatabaseManager Instance { get; private set; }

        private const string CloudKeyAccount = "dd_account_data";
        private const string CloudKeyCurrency = "dd_currency_data";
        private const string CloudKeyDungeon = "dd_dungeon_data";
        private const string CloudKeyProgression = "dd_progression_data";
        private const string CloudKeyStatistics = "dd_statistics_data";
        private const string CloudKeySettings = "dd_settings_data";
        private const string CloudKeyNotifications = "dd_notification_data";
        private const string CloudKeyPurchases = "dd_purchase_history";
        private const string CloudKeyMeta = "dd_meta_revision";

        private const string PrefSoundEnabled = "DD_Setting_Sound";
        private const string PrefMusicEnabled = "DD_Setting_Music";
        private const int MaxCloudRetries = 3;

        [Serializable]
        private sealed class MetaRevisionRecord
        {
            public int schemaVersion = 2;
            public long revision = 1;
            public long lastModifiedTimestampUtc = 0;
            public string lastDeviceId = string.Empty;
        }

        [Serializable]
        private sealed class PurchaseListWrapper
        {
            public List<CrystalPurchaseRecord> items = new List<CrystalPurchaseRecord>();
        }

        private PlayerDataModel currentPlayerData;
        private DataSyncState syncState = DataSyncState.Idle;
        private bool isBusy;
        private bool pendingAutoSave;
        private bool pendingAutoSaveCapture = true;
        private string simulatedOfflineReason = string.Empty;

        public PlayerDataModel CurrentData => currentPlayerData;
        public DataSyncState SyncState => syncState;
        public bool IsBusy => isBusy;
        public bool SimulateNetworkOffline { get; set; }

        public event Action<DataSyncState, string> OnSyncStateChanged;
        public event Action<PlayerDataModel> OnPlayerDataLoaded;
        public event Action<PlayerDataModel> OnPlayerDataSaved;

        private string LocalCloudFolder => Path.Combine(Application.persistentDataPath, "DreamDungeonCloudDB");

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                if (transform.parent == null && gameObject.GetComponents<Component>().Length <= 2)
                    Destroy(gameObject);
                else
                    Destroy(this);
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

        public bool HasNetworkConnection()
        {
            if (SimulateNetworkOffline)
            {
                simulatedOfflineReason = "No internet connection detected.";
                return false;
            }
            return Application.internetReachability != NetworkReachability.NotReachable;
        }

        public void ClearActivePlayerDataInMemory()
        {
            currentPlayerData = null;
            SetSyncState(DataSyncState.Idle, "Signed out.");
        }

        public void RequestAutoSave(bool captureFromGameSystems = true)
        {
            if (currentPlayerData == null || string.IsNullOrWhiteSpace(currentPlayerData.accountData?.playerId))
                return;

            if (isBusy)
            {
                pendingAutoSave = true;
                pendingAutoSaveCapture = pendingAutoSaveCapture || captureFromGameSystems;
                return;
            }

            _ = SaveCurrentPlayerDataAsync(captureFromGameSystems);
        }

        public async Task<DatabaseOperationResult> UpdatePlayerNameAsync(string newName)
        {
            if (currentPlayerData?.accountData == null)
            {
                return new DatabaseOperationResult { Success = false, ErrorCode = AuthErrorCode.CloudSaveFailed, Message = "No active profile." };
            }

            string clean = string.IsNullOrWhiteSpace(newName) ? string.Empty : newName.Trim();
            if (clean.Length < 2 || clean.Length > 24)
            {
                return new DatabaseOperationResult { Success = false, ErrorCode = AuthErrorCode.CloudSaveFailed, Message = "Player Name must be 2–24 characters." };
            }

            currentPlayerData.accountData.playerName = clean;
            if (AuthenticationManager.Instance?.ActiveProfile != null)
            {
                AuthenticationManager.Instance.ActiveProfile.playerName = clean;
            }

            return await SaveCurrentPlayerDataAsync(captureFromGameSystems: false);
        }

        public async Task<DatabaseOperationResult> UpdatePlayerAvatarAsync(int avatarId)
        {
            if (currentPlayerData?.accountData == null)
            {
                return new DatabaseOperationResult { Success = false, ErrorCode = AuthErrorCode.CloudSaveFailed, Message = "No active profile." };
            }

            currentPlayerData.accountData.avatarId = Mathf.Max(0, avatarId);
            if (AuthenticationManager.Instance?.ActiveProfile != null)
            {
                AuthenticationManager.Instance.ActiveProfile.avatarId = currentPlayerData.accountData.avatarId;
            }

            return await SaveCurrentPlayerDataAsync(captureFromGameSystems: false);
        }

        public async Task<DatabaseOperationResult> PullLatestFromCloudAsync()
        {
            if (currentPlayerData?.accountData == null || string.IsNullOrWhiteSpace(currentPlayerData.accountData.playerId))
            {
                return new DatabaseOperationResult { Success = false, ErrorCode = AuthErrorCode.PlayerDataLoadFailed, Message = "No signed-in account." };
            }

            return await LoadOrCreatePlayerDataAsync(currentPlayerData.ToProfile());
        }

        public async Task<DatabaseOperationResult> LoadOrCreatePlayerDataAsync(PlayerProfile profile)
        {
            if (profile == null || string.IsNullOrWhiteSpace(profile.playerId))
            {
                return new DatabaseOperationResult
                {
                    Success = false,
                    ErrorCode = AuthErrorCode.PlayerDataLoadFailed,
                    Message = "Cannot load player data: Player ID is missing."
                };
            }

            if (!HasNetworkConnection())
            {
                SetSyncState(DataSyncState.Offline, "Offline — cannot reach Player Database.");
                return new DatabaseOperationResult
                {
                    Success = false,
                    ErrorCode = AuthErrorCode.NoInternet,
                    Message = "No internet connection. Please check your network and retry."
                };
            }

            if (isBusy)
            {
                return new DatabaseOperationResult
                {
                    Success = false,
                    ErrorCode = AuthErrorCode.PlayerDataLoadFailed,
                    Message = "Another database sync operation is already in progress."
                };
            }

            isBusy = true;
            SetSyncState(DataSyncState.Syncing, "Loading player data...");

            try
            {
                PlayerDataModel loaded = await LoadFromBackendWithRetryAsync(profile.playerId);
                if (loaded == null)
                {
                    loaded = PlayerDataModel.CreateInitial(profile, SystemInfo.deviceUniqueIdentifier);
                    CaptureActiveGameStateIntoModel(loaded);
                    bool savedInitial = await SaveToBackendWithRetryAsync(loaded);
                    if (!savedInitial)
                    {
                        SetSyncState(DataSyncState.Error, "Failed to initialize cloud profile.");
                        return new DatabaseOperationResult
                        {
                            Success = false,
                            ErrorCode = AuthErrorCode.CloudSaveFailed,
                            Message = "Failed to save initial player profile to Player Database."
                        };
                    }
                }
                else
                {
                    // Ensure newer schema sub-objects exist for legacy v1 records
                    if (loaded.statisticsData == null) loaded.statisticsData = new PlayerStatisticsRecord();
                    if (loaded.settingsData == null) loaded.settingsData = new GameSettingsRecord();

                    // Refresh last login timestamp while preserving existing player identity and progress
                    loaded.accountData.lastLoginUtc = DateTime.UtcNow.ToString("o");
                    if (profile.loginType == AuthLoginType.Google || profile.loginType == AuthLoginType.GoogleLinked)
                    {
                        loaded.accountData.loginType = profile.loginType;
                        loaded.accountData.authenticationProvider = "Google";
                    }
                }

                currentPlayerData = loaded;
                ApplyModelToActiveGameSystems(currentPlayerData);
                SetSyncState(DataSyncState.Synced, $"Synced (Rev {currentPlayerData.revision})");
                OnPlayerDataLoaded?.Invoke(currentPlayerData);

                return new DatabaseOperationResult
                {
                    Success = true,
                    ErrorCode = AuthErrorCode.None,
                    Message = "Player data loaded successfully.",
                    Data = currentPlayerData
                };
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerDatabaseManager] Load failed: {ex.Message}");
                SetSyncState(DataSyncState.Error, "Load failed.");
                return new DatabaseOperationResult
                {
                    Success = false,
                    ErrorCode = AuthErrorCode.PlayerDataLoadFailed,
                    Message = $"Failed to load player data: {ex.Message}"
                };
            }
            finally
            {
                isBusy = false;
                FlushPendingAutoSaveIfNeeded();
            }
        }

        public async Task<DatabaseOperationResult> SaveCurrentPlayerDataAsync(bool captureFromGameSystems = true, bool allowOverwriteOnConflict = false)
        {
            if (currentPlayerData == null || string.IsNullOrWhiteSpace(currentPlayerData.accountData?.playerId))
            {
                return new DatabaseOperationResult
                {
                    Success = false,
                    ErrorCode = AuthErrorCode.CloudSaveFailed,
                    Message = "No active player profile to save."
                };
            }

            if (!HasNetworkConnection())
            {
                SetSyncState(DataSyncState.Offline, "Offline — changes pending network.");
                return new DatabaseOperationResult
                {
                    Success = false,
                    ErrorCode = AuthErrorCode.NoInternet,
                    Message = "No internet connection. Cloud Save paused until online."
                };
            }

            if (isBusy)
            {
                pendingAutoSave = true;
                pendingAutoSaveCapture = pendingAutoSaveCapture || captureFromGameSystems;
                return new DatabaseOperationResult
                {
                    Success = false,
                    ErrorCode = AuthErrorCode.CloudSaveFailed,
                    Message = "Sync already in progress. Queued next save automatically."
                };
            }

            isBusy = true;
            SetSyncState(DataSyncState.Syncing, "Saving to Player Database...");

            try
            {
                string playerId = currentPlayerData.accountData.playerId;

                // Revision check: prevent stale local data from overwriting newer server data
                if (!allowOverwriteOnConflict)
                {
                    PlayerDataModel serverLatest = await LoadFromBackendWithRetryAsync(playerId);
                    if (serverLatest != null && serverLatest.revision > currentPlayerData.revision)
                    {
                        SetSyncState(DataSyncState.Conflict, $"Server has newer revision ({serverLatest.revision} > {currentPlayerData.revision}).");
                        return new DatabaseOperationResult
                        {
                            Success = false,
                            ErrorCode = AuthErrorCode.StaleRevisionConflict,
                            Message = $"Cloud data is newer (Server Rev {serverLatest.revision} vs Local Rev {currentPlayerData.revision}). Pull latest data before saving.",
                            Data = serverLatest
                        };
                    }
                }

                if (captureFromGameSystems)
                {
                    CaptureActiveGameStateIntoModel(currentPlayerData);
                }

                currentPlayerData.schemaVersion = 2;
                currentPlayerData.revision++;
                currentPlayerData.lastModifiedTimestampUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                currentPlayerData.lastDeviceId = SystemInfo.deviceUniqueIdentifier;

                bool ok = await SaveToBackendWithRetryAsync(currentPlayerData);
                if (!ok)
                {
                    currentPlayerData.revision = Math.Max(1, currentPlayerData.revision - 1);
                    SetSyncState(DataSyncState.Error, "Cloud save failed.");
                    return new DatabaseOperationResult
                    {
                        Success = false,
                        ErrorCode = AuthErrorCode.CloudSaveFailed,
                        Message = "Failed to write player data to Cloud Save."
                    };
                }

                SetSyncState(DataSyncState.Synced, $"Saved (Rev {currentPlayerData.revision})");
                OnPlayerDataSaved?.Invoke(currentPlayerData);

                return new DatabaseOperationResult
                {
                    Success = true,
                    ErrorCode = AuthErrorCode.None,
                    Message = "Player data saved successfully.",
                    Data = currentPlayerData
                };
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerDatabaseManager] Save failed: {ex.Message}");
                SetSyncState(DataSyncState.Error, "Cloud save failed.");
                return new DatabaseOperationResult
                {
                    Success = false,
                    ErrorCode = AuthErrorCode.CloudSaveFailed,
                    Message = $"Cloud Save failed: {ex.Message}"
                };
            }
            finally
            {
                isBusy = false;
                FlushPendingAutoSaveIfNeeded();
            }
        }

        private void FlushPendingAutoSaveIfNeeded()
        {
            if (!pendingAutoSave || currentPlayerData == null || !HasNetworkConnection()) return;
            bool capture = pendingAutoSaveCapture;
            pendingAutoSave = false;
            pendingAutoSaveCapture = false;
            _ = SaveCurrentPlayerDataAsync(capture);
        }

        public async Task<DatabaseOperationResult> DeletePlayerDataAsync(string playerId)
        {
            if (string.IsNullOrWhiteSpace(playerId))
            {
                return new DatabaseOperationResult
                {
                    Success = false,
                    ErrorCode = AuthErrorCode.CloudSaveFailed,
                    Message = "Invalid Player ID."
                };
            }

            if (!HasNetworkConnection())
            {
                return new DatabaseOperationResult
                {
                    Success = false,
                    ErrorCode = AuthErrorCode.NoInternet,
                    Message = "No internet connection. Cannot delete account data while offline."
                };
            }

            try
            {
                await DeleteFromBackendAsync(playerId);
                if (currentPlayerData != null && string.Equals(currentPlayerData.accountData.playerId, playerId, StringComparison.OrdinalIgnoreCase))
                {
                    currentPlayerData = null;
                }
                SetSyncState(DataSyncState.Idle, "Account data deleted.");
                return new DatabaseOperationResult
                {
                    Success = true,
                    ErrorCode = AuthErrorCode.None,
                    Message = "Player database records deleted."
                };
            }
            catch (Exception ex)
            {
                return new DatabaseOperationResult
                {
                    Success = false,
                    ErrorCode = AuthErrorCode.CloudSaveFailed,
                    Message = $"Failed to delete player data: {ex.Message}"
                };
            }
        }

        public void CaptureActiveGameStateIntoModel(PlayerDataModel model)
        {
            if (model == null) return;
            if (model.currencyData == null) model.currencyData = new CurrencyDataRecord();
            if (model.dungeonData == null) model.dungeonData = new DungeonDataRecord();
            if (model.progressionData == null) model.progressionData = new ProgressionDataRecord();
            if (model.statisticsData == null) model.statisticsData = new PlayerStatisticsRecord();
            if (model.settingsData == null) model.settingsData = new GameSettingsRecord();

            if (CrystalManager.Instance != null)
            {
                model.currencyData.crystalBalance = CrystalManager.Instance.CrystalBalance;
            }
            if (CurrencyManager.Instance != null)
            {
                model.currencyData.gold = CurrencyManager.Instance.Gold;
                model.currencyData.soul = CurrencyManager.Instance.Soul;
            }

            SelectedGameMode activeMode = SaveManager.ActiveSaveMode;
            if (SaveManager.Instance != null && RoomManager.Instance != null)
            {
                DungeonSaveData modeSave = SaveManager.Instance.BuildCurrentModeSaveData();
                model.SetModeSaveSlot(activeMode, modeSave.saveTimestamp, JsonUtility.ToJson(modeSave, false));
            }

            // Only mirror legacy top-level dungeon/progression fields for Campaign so modes never overwrite each other
            if (activeMode == SelectedGameMode.Campaign)
            {

                if (DungeonProgressionManager.Instance != null)
                {
                    var progData = DungeonProgressionManager.Instance.ExportData();
                    model.dungeonData.dungeonLevel = progData.dungeonLevel;
                    model.progressionData.playerLevel = progData.dungeonLevel;
                    model.progressionData.exp = progData.currentExp;
                    model.progressionData.dungeonProgressionJson = JsonUtility.ToJson(progData, false);
                    model.progressionData.unlockedMonsters = new List<string>(progData.unlockedMonsterIds);
                    model.dungeonData.unlockedRooms = new List<string>(progData.unlockedRoomIds);

                    model.statisticsData.totalRaids = progData.totalRaids;
                    model.statisticsData.totalVictories = progData.totalVictories;
                    model.statisticsData.totalDefeats = progData.totalDefeats;
                    model.statisticsData.totalBossesDefeated = progData.totalBossesDefeated;
                    model.statisticsData.highestWaveCleared = progData.highestWaveCleared;
                    model.statisticsData.totalExpEarned = progData.totalExpEarned;
                }

                if (DungeonCoreUpgradeManager.Instance != null)
                    model.dungeonData.dungeonCoreLevel = DungeonCoreUpgradeManager.Instance.CoreLevel;
                if (DungeonExpansionManager.Instance != null)
                    model.dungeonData.gridDimension = DungeonExpansionManager.Instance.CurrentDimension;
                if (DungeonFacilityManager.Instance != null)
                {
                    model.dungeonData.facilityGoldLevel = DungeonFacilityManager.Instance.GoldFacilityLevel;
                    model.dungeonData.facilitySoulLevel = DungeonFacilityManager.Instance.SoulFacilityLevel;
                    model.dungeonData.facilityCapacityLevel = DungeonFacilityManager.Instance.CapacityFacilityLevel;
                }

                if (RoomManager.Instance != null)
                {
                    model.dungeonData.dungeonLayoutJson = RoomManager.Instance.LayoutToJson();
                    model.dungeonData.placedMonsters.Clear();
                    if (RoomManager.Instance.Layout?.monsters != null)
                    {
                        foreach (var m in RoomManager.Instance.Layout.monsters)
                            if (m != null) model.dungeonData.placedMonsters.Add(m.monsterId);
                    }
                }

                var roomInv = FindAnyObjectByType<RoomInventoryManager>();
                if (roomInv != null) model.dungeonData.roomInventoryJson = roomInv.ToJson();
                var monInv = FindAnyObjectByType<MonsterInventoryManager>();
                if (monInv != null) model.dungeonData.monsterInventoryJson = monInv.ToJson();
            }

            // Capture Game Settings (Audio & Graphics)
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.WriteToGameSettings(model.settingsData);
            }
            else
            {
                model.settingsData.soundEnabled = PlayerPrefs.GetInt(PrefSoundEnabled, 1) == 1;
                model.settingsData.musicEnabled = PlayerPrefs.GetInt(PrefMusicEnabled, 1) == 1;
            }
            model.settingsData.graphicsQualityIndex = QualitySettings.GetQualityLevel();

            if (NotificationManager.Instance != null)
            {
                model.notificationData = NotificationManager.Instance.ExportSaveData();
            }

            if (CampaignManager.Instance != null)
            {
                var cState = CampaignManager.Instance.ExportSaveState();
                model.progressionData.campaignSaveJson = JsonUtility.ToJson(cState, false);
                model.progressionData.completedCampaignStages = new List<string>(cState.completedStageIds);
            }
            if (QuestManager.Instance != null)
            {
                model.progressionData.questSaveJson = JsonUtility.ToJson(QuestManager.Instance.ExportSaveState(), false);
            }
            if (AchievementManager.Instance != null)
            {
                model.progressionData.achievementSaveJson = JsonUtility.ToJson(AchievementManager.Instance.ExportSaveState(), false);
            }
            if (EndlessChallengeManager.Instance != null)
            {
                model.progressionData.endlessChallengeSaveJson = JsonUtility.ToJson(EndlessChallengeManager.Instance.ExportSaveState(), false);
            }

            if (CrystalShopManager.Instance != null)
            {
                CrystalShopManager.Instance.SyncStateToCloudModel(model);
            }
            else
            {
                string localShopKey = SaveManager.GetScopedKey(SaveManager.PermanentCrystalShopSaveKey);
                if (PlayerPrefs.HasKey(localShopKey))
                {
                    MergeCrystalShopStateIntoModel(model, PlayerPrefs.GetString(localShopKey, string.Empty));
                }
            }
        }

        public void ApplyModelToActiveGameSystems(PlayerDataModel model)
        {
            if (model == null) return;

            if (CrystalManager.Instance != null && model.currencyData != null)
            {
                CrystalManager.Instance.SyncFromPlayerDatabase(
                    model.currencyData.crystalBalance,
                    model.currencyData.totalCrystalPurchased,
                    model.currencyData.totalCrystalSpent);
            }
            if (model.currencyData != null)
            {
                SaveManager.SaveSharedCurrency(
                    model.currencyData.gold,
                    model.currencyData.soul,
                    model.currencyData.crystalBalance);
            }

            if (model.settingsData != null)
            {
                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.ApplyFromGameSettings(model.settingsData);
                }
                else
                {
                    PlayerPrefs.SetInt(PrefSoundEnabled, model.settingsData.soundEnabled ? 1 : 0);
                    PlayerPrefs.SetInt(PrefMusicEnabled, model.settingsData.musicEnabled ? 1 : 0);
                    AudioListener.volume = (model.settingsData.soundEnabled || model.settingsData.musicEnabled) ? 1f : 0f;
                }
                if (model.settingsData.graphicsQualityIndex >= 0 &&
                    QualitySettings.names != null &&
                    model.settingsData.graphicsQualityIndex < QualitySettings.names.Length)
                {
                    QualitySettings.SetQualityLevel(model.settingsData.graphicsQualityIndex, true);
                }
            }

            if (model.notificationData != null && NotificationManager.Instance != null)
            {
                NotificationManager.Instance.ImportSaveData(model.notificationData);
            }

            // Apply per-mode dungeon, progression, currency (Gold/Soul), upgrades & inventories
            SelectedGameMode activeMode = SaveManager.ActiveSaveMode;
            ModeSaveSlotRecord modeSlot = model.GetModeSaveSlot(activeMode);
            if (modeSlot != null && !string.IsNullOrEmpty(modeSlot.dungeonSaveJson))
            {
                try
                {
                    var slotSave = JsonUtility.FromJson<DungeonSaveData>(modeSlot.dungeonSaveJson);
                    if (slotSave != null)
                    {
                        if (SaveManager.Instance != null)
                        {
                            SaveManager.Instance.ApplyModeSaveData(slotSave);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[PlayerDatabaseManager] Failed to apply mode save slot '{activeMode}': {ex.Message}");
                }
            }
            else if (activeMode == SelectedGameMode.Campaign)
            {
                // Legacy Campaign fallback
                if (CurrencyManager.Instance != null && model.currencyData != null)
                {
                    CurrencyManager.Instance.SetGold(model.currencyData.gold);
                    CurrencyManager.Instance.SetSoul(model.currencyData.soul);
                    CurrencyManager.Instance.SyncAuthoritativeCrystal(model.currencyData.crystalBalance);
                }

                if (DungeonProgressionManager.Instance != null && model.progressionData != null)
                {
                    DungeonProgressionData progData = null;
                    if (!string.IsNullOrEmpty(model.progressionData.dungeonProgressionJson))
                    {
                        progData = JsonUtility.FromJson<DungeonProgressionData>(model.progressionData.dungeonProgressionJson);
                    }
                    if (progData == null)
                    {
                        progData = new DungeonProgressionData
                        {
                            dungeonLevel = Mathf.Max(1, model.progressionData.playerLevel),
                            currentExp = Mathf.Max(0, model.progressionData.exp),
                            totalExpEarned = model.statisticsData != null ? model.statisticsData.totalExpEarned : 0,
                            totalRaids = model.statisticsData != null ? model.statisticsData.totalRaids : 0,
                            totalVictories = model.statisticsData != null ? model.statisticsData.totalVictories : 0,
                            totalDefeats = model.statisticsData != null ? model.statisticsData.totalDefeats : 0,
                            totalBossesDefeated = model.statisticsData != null ? model.statisticsData.totalBossesDefeated : 0,
                            highestWaveCleared = model.statisticsData != null ? model.statisticsData.highestWaveCleared : 0
                        };
                    }
                    DungeonProgressionManager.Instance.ImportData(progData);
                }

                if (DungeonCoreUpgradeManager.Instance != null && model.dungeonData != null)
                    DungeonCoreUpgradeManager.Instance.SetLevel(Mathf.Max(1, model.dungeonData.dungeonCoreLevel));

                if (DungeonExpansionManager.Instance != null && model.dungeonData != null)
                    DungeonExpansionManager.Instance.SetDimension(Mathf.Max(9, model.dungeonData.gridDimension));

                if (DungeonFacilityManager.Instance != null && model.dungeonData != null)
                    DungeonFacilityManager.Instance.SetLevels(
                        Mathf.Max(1, model.dungeonData.facilityGoldLevel),
                        Mathf.Max(1, model.dungeonData.facilitySoulLevel),
                        Mathf.Max(1, model.dungeonData.facilityCapacityLevel));

                if (RoomManager.Instance != null && !string.IsNullOrEmpty(model.dungeonData?.dungeonLayoutJson))
                    RoomManager.Instance.LoadLayoutJson(model.dungeonData.dungeonLayoutJson, out _);

                if (!string.IsNullOrEmpty(model.dungeonData?.roomInventoryJson))
                    FindAnyObjectByType<RoomInventoryManager>()?.LoadFromJson(model.dungeonData.roomInventoryJson, out _);
                if (!string.IsNullOrEmpty(model.dungeonData?.monsterInventoryJson))
                    FindAnyObjectByType<MonsterInventoryManager>()?.LoadFromJson(model.dungeonData.monsterInventoryJson, out _);
            }
            else if (CurrencyManager.Instance != null && model.currencyData != null)
            {
                // Fresh mode without an existing save yet: sync shared currencies (Gold, Soul, Crystal)
                CurrencyManager.Instance.SetGold(model.currencyData.gold);
                CurrencyManager.Instance.SetSoul(model.currencyData.soul);
                CurrencyManager.Instance.SyncAuthoritativeCrystal(model.currencyData.crystalBalance);
            }

            if (CampaignManager.Instance != null && !string.IsNullOrEmpty(model.progressionData?.campaignSaveJson))
            {
                var cState = JsonUtility.FromJson<CampaignSaveState>(model.progressionData.campaignSaveJson);
                if (cState != null) CampaignManager.Instance.ImportSaveState(cState);
            }
            if (QuestManager.Instance != null && !string.IsNullOrEmpty(model.progressionData?.questSaveJson))
            {
                var qState = JsonUtility.FromJson<QuestSaveState>(model.progressionData.questSaveJson);
                if (qState != null) QuestManager.Instance.ImportSaveState(qState);
            }
            if (AchievementManager.Instance != null && !string.IsNullOrEmpty(model.progressionData?.achievementSaveJson))
            {
                var aState = JsonUtility.FromJson<AchievementSaveState>(model.progressionData.achievementSaveJson);
                if (aState != null) AchievementManager.Instance.ImportSaveState(aState);
            }
            if (EndlessChallengeManager.Instance != null && !string.IsNullOrEmpty(model.progressionData?.endlessChallengeSaveJson))
            {
                var ecState = JsonUtility.FromJson<EndlessChallengeSaveState>(model.progressionData.endlessChallengeSaveJson);
                if (ecState != null) EndlessChallengeManager.Instance.ImportSaveState(ecState);
            }

            if (!string.IsNullOrWhiteSpace(model.progressionData?.crystalShopStateJson))
            {
                CrystalShopManager shopMgr = CrystalShopManager.Instance ?? FindAnyObjectByType<CrystalShopManager>();
                if (shopMgr != null)
                {
                    shopMgr.LoadStateFromCloudModel(model);
                }
                else
                {
                    MergeCloudCrystalShopStateIntoLocalPrefs(model.progressionData.crystalShopStateJson);
                }
            }
        }

        /// <summary>
        /// Safely merges incoming CrystalShopSaveState JSON into a PlayerDataModel using union for
        /// owned skins, logical OR for starterPackPurchased, and max for booster UTC expiry timestamps.
        /// </summary>
        public static void MergeCrystalShopStateIntoModel(PlayerDataModel targetModel, string incomingCrystalShopStateJson)
        {
            if (targetModel == null || string.IsNullOrWhiteSpace(incomingCrystalShopStateJson)) return;
            if (targetModel.progressionData == null) targetModel.progressionData = new ProgressionDataRecord();

            try
            {
                var incoming = JsonUtility.FromJson<CrystalShopSaveState>(incomingCrystalShopStateJson);
                if (incoming == null) return;

                CrystalShopSaveState existing = null;
                if (!string.IsNullOrWhiteSpace(targetModel.progressionData.crystalShopStateJson))
                {
                    existing = JsonUtility.FromJson<CrystalShopSaveState>(targetModel.progressionData.crystalShopStateJson);
                }

                CrystalShopSaveState merged = CrystalShopManager.MergeSaveStates(existing, incoming);
                targetModel.progressionData.crystalShopStateJson = JsonUtility.ToJson(merged, false);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerDatabaseManager] Failed to merge crystalShopStateJson: {ex.Message}");
            }
        }

        private static void MergeCloudCrystalShopStateIntoLocalPrefs(string cloudJson)
        {
            if (string.IsNullOrWhiteSpace(cloudJson)) return;
            try
            {
                var cloudState = JsonUtility.FromJson<CrystalShopSaveState>(cloudJson);
                if (cloudState == null) return;

                string localKey = SaveManager.GetScopedKey(SaveManager.PermanentCrystalShopSaveKey);
                CrystalShopSaveState localState = null;
                if (PlayerPrefs.HasKey(localKey))
                {
                    string localJson = PlayerPrefs.GetString(localKey, string.Empty);
                    if (!string.IsNullOrWhiteSpace(localJson))
                    {
                        localState = JsonUtility.FromJson<CrystalShopSaveState>(localJson);
                    }
                }

                CrystalShopSaveState merged = CrystalShopManager.MergeSaveStates(localState, cloudState);
                PlayerPrefs.SetString(localKey, JsonUtility.ToJson(merged, false));
                PlayerPrefs.Save();
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerDatabaseManager] Failed to merge cloud shop state into local prefs: {ex.Message}");
            }
        }

        private async Task<PlayerDataModel> LoadFromBackendWithRetryAsync(string playerId)
        {
            Exception lastEx = null;
            for (int attempt = 0; attempt < MaxCloudRetries; attempt++)
            {
                try
                {
                    return await LoadFromBackendAsync(playerId);
                }
                catch (Exception ex)
                {
                    lastEx = ex;
                    if (attempt + 1 < MaxCloudRetries && HasNetworkConnection())
                    {
                        await Task.Delay(400 * (1 << attempt));
                    }
                }
            }
            throw lastEx ?? new Exception("Cloud Save Load failed after retries.");
        }

        private async Task<bool> SaveToBackendWithRetryAsync(PlayerDataModel model)
        {
            Exception lastEx = null;
            for (int attempt = 0; attempt < MaxCloudRetries; attempt++)
            {
                try
                {
                    return await SaveToBackendAsync(model);
                }
                catch (Exception ex)
                {
                    lastEx = ex;
                    if (attempt + 1 < MaxCloudRetries && HasNetworkConnection())
                    {
                        await Task.Delay(400 * (1 << attempt));
                    }
                }
            }
            if (lastEx != null) throw lastEx;
            return false;
        }

        private async Task<PlayerDataModel> LoadFromBackendAsync(string playerId)
        {
#if UGS_CLOUDSAVE_ENABLED
            var keys = new HashSet<string>
            {
                CloudKeyMeta, CloudKeyAccount, CloudKeyCurrency,
                CloudKeyDungeon, CloudKeyProgression, CloudKeyStatistics,
                CloudKeySettings, CloudKeyNotifications, CloudKeyPurchases
            };
            var results = await CloudSaveService.Instance.Data.Player.LoadAsync(keys);
            if (results == null || results.Count == 0 || !results.ContainsKey(CloudKeyAccount))
            {
                return null;
            }

            var model = new PlayerDataModel();
            if (results.TryGetValue(CloudKeyMeta, out var metaItem))
            {
                var meta = JsonUtility.FromJson<MetaRevisionRecord>(metaItem.Value.GetAsString());
                if (meta != null)
                {
                    model.schemaVersion = meta.schemaVersion;
                    model.revision = meta.revision;
                    model.lastModifiedTimestampUtc = meta.lastModifiedTimestampUtc;
                    model.lastDeviceId = meta.lastDeviceId;
                }
            }
            if (results.TryGetValue(CloudKeyAccount, out var accItem))
                model.accountData = JsonUtility.FromJson<AccountDataRecord>(accItem.Value.GetAsString()) ?? new AccountDataRecord();
            if (results.TryGetValue(CloudKeyCurrency, out var curItem))
                model.currencyData = JsonUtility.FromJson<CurrencyDataRecord>(curItem.Value.GetAsString()) ?? new CurrencyDataRecord();
            if (results.TryGetValue(CloudKeyDungeon, out var dunItem))
                model.dungeonData = JsonUtility.FromJson<DungeonDataRecord>(dunItem.Value.GetAsString()) ?? new DungeonDataRecord();
            if (results.TryGetValue(CloudKeyProgression, out var progItem))
                model.progressionData = JsonUtility.FromJson<ProgressionDataRecord>(progItem.Value.GetAsString()) ?? new ProgressionDataRecord();
            if (results.TryGetValue(CloudKeyStatistics, out var statItem))
                model.statisticsData = JsonUtility.FromJson<PlayerStatisticsRecord>(statItem.Value.GetAsString()) ?? new PlayerStatisticsRecord();
            if (results.TryGetValue(CloudKeySettings, out var setItem))
                model.settingsData = JsonUtility.FromJson<GameSettingsRecord>(setItem.Value.GetAsString()) ?? new GameSettingsRecord();
            if (results.TryGetValue(CloudKeyNotifications, out var notifItem))
                model.notificationData = JsonUtility.FromJson<NotificationSaveContainer>(notifItem.Value.GetAsString()) ?? new NotificationSaveContainer();
            if (results.TryGetValue(CloudKeyPurchases, out var purItem))
            {
                var wrap = JsonUtility.FromJson<PurchaseListWrapper>(purItem.Value.GetAsString());
                model.purchaseHistory = wrap?.items ?? new List<CrystalPurchaseRecord>();
            }
            return model;
#else
            await Task.Yield();
            string path = GetLocalCloudFilePath(playerId);
            if (!File.Exists(path)) return null;
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json)) return null;
            return JsonUtility.FromJson<PlayerDataModel>(json);
#endif
        }

        private async Task<bool> SaveToBackendAsync(PlayerDataModel model)
        {
#if UGS_CLOUDSAVE_ENABLED
            var meta = new MetaRevisionRecord
            {
                schemaVersion = model.schemaVersion,
                revision = model.revision,
                lastModifiedTimestampUtc = model.lastModifiedTimestampUtc,
                lastDeviceId = model.lastDeviceId
            };
            var payload = new Dictionary<string, object>
            {
                { CloudKeyMeta, JsonUtility.ToJson(meta, false) },
                { CloudKeyAccount, JsonUtility.ToJson(model.accountData, false) },
                { CloudKeyCurrency, JsonUtility.ToJson(model.currencyData, false) },
                { CloudKeyDungeon, JsonUtility.ToJson(model.dungeonData, false) },
                { CloudKeyProgression, JsonUtility.ToJson(model.progressionData, false) },
                { CloudKeyStatistics, JsonUtility.ToJson(model.statisticsData ?? new PlayerStatisticsRecord(), false) },
                { CloudKeySettings, JsonUtility.ToJson(model.settingsData ?? new GameSettingsRecord(), false) },
                { CloudKeyNotifications, JsonUtility.ToJson(model.notificationData ?? new NotificationSaveContainer(), false) },
                { CloudKeyPurchases, JsonUtility.ToJson(new PurchaseListWrapper { items = model.purchaseHistory }, false) }
            };
            await CloudSaveService.Instance.Data.Player.SaveAsync(payload);
            return true;
#else
            await Task.Yield();
            Directory.CreateDirectory(LocalCloudFolder);
            string path = GetLocalCloudFilePath(model.accountData.playerId);
            string json = JsonUtility.ToJson(model, true);
            File.WriteAllText(path, json);
            return true;
#endif
        }

        private async Task DeleteFromBackendAsync(string playerId)
        {
#if UGS_CLOUDSAVE_ENABLED
            await CloudSaveService.Instance.Data.Player.DeleteAllAsync(new Unity.Services.CloudSave.Models.Data.Player.DeleteAllOptions());
#else
            await Task.Yield();
            string path = GetLocalCloudFilePath(playerId);
            if (File.Exists(path)) File.Delete(path);
#endif
        }

        private string GetLocalCloudFilePath(string playerId)
        {
            string safeId = string.IsNullOrWhiteSpace(playerId) ? "unknown" : playerId.Trim().Replace("/", "_").Replace("\\", "_").Replace(":", "_");
            return Path.Combine(LocalCloudFolder, $"player_{safeId}.json");
        }

        private void SetSyncState(DataSyncState nextState, string detail)
        {
            syncState = nextState;
            OnSyncStateChanged?.Invoke(syncState, detail);
        }
    }
}
