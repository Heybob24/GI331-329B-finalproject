using System;
using System.Collections.Generic;

namespace DreamDungeon
{
    public enum PurchaseVerificationStatus
    {
        Pending = 0,
        Verified = 1,
        Fulfilled = 2,
        Failed = 3,
        Duplicate = 4
    }

    [Serializable]
    public sealed class AccountDataRecord
    {
        public string playerId = string.Empty;
        public string playerName = "Dungeon Master";
        public int avatarId = 0;
        public string authenticationProvider = "Anonymous";
        public AuthLoginType loginType = AuthLoginType.Guest;
        public string linkedGoogleSubjectHash = string.Empty;
        public string createdAtUtc = string.Empty;
        public string lastLoginUtc = string.Empty;
        public AccountStatus accountStatus = AccountStatus.Active;
    }

    [Serializable]
    public sealed class CurrencyDataRecord
    {
        public int crystalBalance = 0;
        public int totalCrystalPurchased = 0;
        public int totalCrystalSpent = 0;
        public int gold = 1000;
        public int soul = 200;
    }

    [Serializable]
    public sealed class DungeonDataRecord
    {
        public int dungeonLevel = 1;
        public string dungeonLayoutJson = string.Empty;
        public List<string> unlockedRooms = new List<string>();
        public List<string> placedMonsters = new List<string>();
        public int dungeonCoreLevel = 1;
        public int gridDimension = 9;
        public int facilityGoldLevel = 1;
        public int facilitySoulLevel = 1;
        public int facilityCapacityLevel = 1;
        public string roomInventoryJson = string.Empty;
        public string monsterInventoryJson = string.Empty;
    }

    [Serializable]
    public sealed class ProgressionDataRecord
    {
        public int playerLevel = 1;
        public int exp = 0;
        public List<string> unlockedMonsters = new List<string>();
        public List<string> completedCampaignStages = new List<string>();
        public string dungeonProgressionJson = string.Empty;
        public string campaignSaveJson = string.Empty;
        public string questSaveJson = string.Empty;
        public string achievementSaveJson = string.Empty;
        public string endlessChallengeSaveJson = string.Empty;
        public string crystalShopStateJson = string.Empty;
    }

    [Serializable]
    public sealed class PlayerStatisticsRecord
    {
        public int totalRaids = 0;
        public int totalVictories = 0;
        public int totalDefeats = 0;
        public int totalBossesDefeated = 0;
        public int highestWaveCleared = 0;
        public int totalExpEarned = 0;
    }

    [Serializable]
    public sealed class GameSettingsRecord
    {
        public bool soundEnabled = true;
        public bool musicEnabled = true;
        public int graphicsQualityIndex = -1;
        public float masterVolume = 0.85f;
        public float musicVolume = 0.55f;
        public float sfxVolume = 0.85f;
        public float ambienceVolume = 0.45f;
        public bool isMuted = false;
    }

    [Serializable]
    public sealed class CrystalPurchaseRecord
    {
        public string productId = string.Empty;
        public string transactionId = string.Empty;
        public string store = "GooglePlay";
        public string purchaseDateUtc = string.Empty;
        public int crystalAmount = 0;
        public PurchaseVerificationStatus purchaseStatus = PurchaseVerificationStatus.Pending;
        public string receiptHash = string.Empty;
    }

    [Serializable]
    public sealed class ModeSaveSlotRecord
    {
        public string modeKey = string.Empty;
        public long saveTimestamp = 0;
        public string dungeonSaveJson = string.Empty;
    }

    [Serializable]
    public sealed class PlayerDataModel
    {
        public int schemaVersion = 2;
        public long revision = 1;
        public long lastModifiedTimestampUtc = 0;
        public string lastDeviceId = string.Empty;

        public AccountDataRecord accountData = new AccountDataRecord();
        public CurrencyDataRecord currencyData = new CurrencyDataRecord();
        public DungeonDataRecord dungeonData = new DungeonDataRecord();
        public ProgressionDataRecord progressionData = new ProgressionDataRecord();
        public PlayerStatisticsRecord statisticsData = new PlayerStatisticsRecord();
        public GameSettingsRecord settingsData = new GameSettingsRecord();
        public NotificationSaveContainer notificationData = new NotificationSaveContainer();
        public List<CrystalPurchaseRecord> purchaseHistory = new List<CrystalPurchaseRecord>();
        public List<ModeSaveSlotRecord> modeSaveSlots = new List<ModeSaveSlotRecord>();

        public ModeSaveSlotRecord GetModeSaveSlot(SelectedGameMode mode)
        {
            if (modeSaveSlots == null) return null;
            string key = mode.ToString();
            for (int i = 0; i < modeSaveSlots.Count; i++)
            {
                if (modeSaveSlots[i] != null && string.Equals(modeSaveSlots[i].modeKey, key, StringComparison.OrdinalIgnoreCase))
                {
                    return modeSaveSlots[i];
                }
            }
            return null;
        }

        public void SetModeSaveSlot(SelectedGameMode mode, long timestamp, string dungeonSaveJson)
        {
            if (modeSaveSlots == null) modeSaveSlots = new List<ModeSaveSlotRecord>();
            string key = mode.ToString();
            for (int i = 0; i < modeSaveSlots.Count; i++)
            {
                if (modeSaveSlots[i] != null && string.Equals(modeSaveSlots[i].modeKey, key, StringComparison.OrdinalIgnoreCase))
                {
                    modeSaveSlots[i].saveTimestamp = timestamp;
                    modeSaveSlots[i].dungeonSaveJson = dungeonSaveJson ?? string.Empty;
                    return;
                }
            }
            modeSaveSlots.Add(new ModeSaveSlotRecord
            {
                modeKey = key,
                saveTimestamp = timestamp,
                dungeonSaveJson = dungeonSaveJson ?? string.Empty
            });
        }

        public static PlayerDataModel CreateInitial(PlayerProfile profile, string deviceId)
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var model = new PlayerDataModel
            {
                schemaVersion = 2,
                revision = 1,
                lastModifiedTimestampUtc = now,
                lastDeviceId = deviceId ?? string.Empty
            };

            if (profile != null)
            {
                model.accountData.playerId = profile.playerId;
                model.accountData.playerName = profile.playerName;
                model.accountData.avatarId = profile.avatarId;
                model.accountData.loginType = profile.loginType;
                model.accountData.authenticationProvider = profile.IsGoogleLinked ? "Google" : "Anonymous";
                model.accountData.createdAtUtc = profile.createdAtUtc;
                model.accountData.lastLoginUtc = profile.lastLoginUtc;
                model.accountData.accountStatus = profile.accountStatus;
                model.currencyData.crystalBalance = profile.crystalBalance;
                model.progressionData.playerLevel = profile.playerLevel;
                model.progressionData.exp = profile.playerExp;
            }

            return model;
        }

        public PlayerProfile ToProfile()
        {
            return new PlayerProfile
            {
                playerId = accountData != null ? accountData.playerId : string.Empty,
                playerName = accountData != null ? accountData.playerName : "Dungeon Master",
                avatarId = accountData != null ? accountData.avatarId : 0,
                loginType = accountData != null ? accountData.loginType : AuthLoginType.None,
                createdAtUtc = accountData != null ? accountData.createdAtUtc : string.Empty,
                lastLoginUtc = accountData != null ? accountData.lastLoginUtc : string.Empty,
                playerLevel = progressionData != null ? progressionData.playerLevel : 1,
                playerExp = progressionData != null ? progressionData.exp : 0,
                crystalBalance = currencyData != null ? currencyData.crystalBalance : 0,
                accountStatus = accountData != null ? accountData.accountStatus : AccountStatus.Active
            };
        }
    }
}
