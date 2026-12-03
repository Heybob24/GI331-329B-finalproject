using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DreamDungeon
{
    public sealed class AchievementManager : MonoBehaviour
    {
        public static AchievementManager Instance { get; private set; }

        [SerializeField] private AchievementDatabase database;

        private readonly Dictionary<string, AchievementProgressEntry> entries = new Dictionary<string, AchievementProgressEntry>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> claimedRewardIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> processedEventIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private bool isClaiming;
        private bool suppressTracking;
        private bool sceneHooked;

        // Tracked scene-local manager references so DontDestroyOnLoad AchievementManager cleanly rebinds on scene loads
        private CurrencyManager subscribedCurrency;
        private DungeonProgressionManager subscribedProgression;
        private DungeonCoreUpgradeManager subscribedCoreUpgrade;
        private DungeonExpansionManager subscribedExpansion;
        private DungeonFacilityManager subscribedFacility;
        private RoomManager subscribedRoom;

        public AchievementDatabase Database => database;

        public event Action OnAchievementsUpdated;
        public event Action<AchievementData, AchievementProgressEntry> OnAchievementProgressChanged;
        public event Action<AchievementData> OnAchievementUnlocked;
        public event Action<AchievementData, int, int, int> OnAchievementRewardClaimed;

        public void Configure(AchievementDatabase achievementDb)
        {
            database = achievementDb;
        }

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

            EnsureDatabase();
            InitializeAchievements();
        }

        private void Start()
        {
            RefreshSceneEventSubscriptions();
            SyncCumulativeObjectives();
        }

        private void OnEnable()
        {
            if (!sceneHooked)
            {
                SceneManager.sceneLoaded += OnSceneLoaded;
                sceneHooked = true;
            }
            RefreshSceneEventSubscriptions();
        }

        private void OnDisable()
        {
            if (sceneHooked)
            {
                SceneManager.sceneLoaded -= OnSceneLoaded;
                sceneHooked = false;
            }
            UnsubscribeFromGameEvents();
        }

        private void OnDestroy()
        {
            if (sceneHooked)
            {
                SceneManager.sceneLoaded -= OnSceneLoaded;
                sceneHooked = false;
            }
            UnsubscribeFromGameEvents();
            if (Instance == this) Instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            RefreshSceneEventSubscriptions();
        }

        public void EnsureDatabase()
        {
            if (database == null)
            {
                database = Resources.Load<AchievementDatabase>("DreamDungeon/AchievementDatabase");
                if (database == null)
                {
                    database = AchievementDatabase.CreateRuntimeDefaultDatabase();
                }
            }
        }

        public void InitializeAchievements()
        {
            EnsureDatabase();
            if (database == null) return;

            foreach (AchievementData a in database.AllAchievements)
            {
                if (a == null || string.IsNullOrWhiteSpace(a.achievementId)) continue;
                GetOrCreateEntry(a);
            }
        }

        public AchievementProgressEntry GetProgressEntry(string achievementId)
        {
            if (string.IsNullOrWhiteSpace(achievementId)) return null;
            return entries.TryGetValue(achievementId.Trim(), out AchievementProgressEntry entry) ? entry : null;
        }

        public AchievementProgressEntry GetOrCreateEntry(AchievementData achievement)
        {
            if (achievement == null || string.IsNullOrWhiteSpace(achievement.achievementId)) return null;
            string id = achievement.achievementId.Trim();
            if (!entries.TryGetValue(id, out AchievementProgressEntry entry))
            {
                entry = new AchievementProgressEntry
                {
                    achievementId = id,
                    currentProgress = 0,
                    isUnlocked = false,
                    isRewardClaimed = false,
                    rewardClaimId = string.Empty,
                    unlockedTimestamp = 0
                };
                entries[id] = entry;
            }
            return entry;
        }

        public List<AchievementData> GetAchievementsByCategory(AchievementCategory category)
        {
            EnsureDatabase();
            var list = new List<AchievementData>();
            if (database == null) return list;
            foreach (AchievementData a in database.GetByCategory(category))
            {
                if (a != null) list.Add(a);
            }
            return list;
        }

        public bool ReportProgress(QuestObjectiveType objective, int amount = 1, string eventId = null, bool isAbsoluteValue = false)
        {
            if (amount <= 0) return false;
            EnsureDatabase();
            if (database == null) return false;

            if (!string.IsNullOrWhiteSpace(eventId))
            {
                if (!processedEventIds.Add(eventId.Trim()))
                    return false;
            }

            bool anyChanged = false;
            foreach (AchievementData ach in database.AllAchievements)
            {
                if (ach == null || ach.objectiveType != objective) continue;
                AchievementProgressEntry entry = GetOrCreateEntry(ach);
                if (entry == null) continue;

                int prev = entry.currentProgress;
                int next = isAbsoluteValue
                    ? Mathf.Clamp(amount, entry.currentProgress, ach.targetAmount)
                    : Mathf.Clamp(entry.currentProgress + amount, 0, ach.targetAmount);

                if (next != prev || (!entry.isUnlocked && next >= ach.targetAmount))
                {
                    entry.currentProgress = next;
                    ach.currentProgress = next;
                    anyChanged = true;

                    if (!entry.isUnlocked && entry.currentProgress >= ach.targetAmount)
                    {
                        entry.currentProgress = ach.targetAmount;
                        entry.isUnlocked = true;
                        entry.unlockedTimestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                        ach.isUnlocked = true;
                        OnAchievementProgressChanged?.Invoke(ach, entry);
                        OnAchievementUnlocked?.Invoke(ach);
                    }
                    else
                    {
                        OnAchievementProgressChanged?.Invoke(ach, entry);
                    }
                }
            }

            if (anyChanged)
            {
                OnAchievementsUpdated?.Invoke();
                PersistAchievementProgressImmediately();
            }

            return anyChanged;
        }

        private void PersistAchievementProgressImmediately()
        {
            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.SaveAchievements();
                return;
            }
            try
            {
                var state = ExportSaveState();
                PlayerPrefs.SetString(SaveManager.GetScopedKey(SaveManager.PermanentAchievementSaveKey), JsonUtility.ToJson(state, false));
                PlayerPrefs.Save();
            }
            catch (Exception ex)
            {
                Debug.LogError($"[AchievementManager] Failed to persist achievement progress: {ex.Message}");
            }
        }

        public void NotifyBattleResult(string battleResultId, bool victory, int wavesCompleted, int adventurersDefeated, int bossesDefeated)
        {
            string baseId = string.IsNullOrWhiteSpace(battleResultId) ? Guid.NewGuid().ToString("N") : battleResultId.Trim();
            if (!processedEventIds.Add("BATTLE_ACH_" + baseId)) return;

            ReportProgress(QuestObjectiveType.CompleteRaid, 1);
            if (wavesCompleted > 0)
            {
                ReportProgress(QuestObjectiveType.CompleteWave, wavesCompleted);
            }
            if (adventurersDefeated > 0)
            {
                ReportProgress(QuestObjectiveType.DefeatAdventurer, adventurersDefeated);
            }
            if (bossesDefeated > 0)
            {
                ReportProgress(QuestObjectiveType.DefeatBoss, bossesDefeated);
            }
            PersistAchievementProgressImmediately();
        }

        private static bool HasPlacedBoss()
        {
            if (RoomManager.Instance?.Layout?.bosses != null && RoomManager.Instance.Layout.bosses.Count > 0)
                return true;
            if (!string.IsNullOrEmpty(BattleSession.LayoutJson))
            {
                try
                {
                    var layout = DungeonLayoutData.FromJson(BattleSession.LayoutJson);
                    return layout?.bosses != null && layout.bosses.Count > 0;
                }
                catch { }
            }
            return false;
        }

        public bool CanClaimReward(string achievementId, out string error)
        {
            EnsureDatabase();
            AchievementData ach = database != null ? database.FindById(achievementId) : null;
            if (ach == null)
            {
                error = $"Achievement '{achievementId}' does not exist.";
                return false;
            }

            AchievementProgressEntry entry = GetOrCreateEntry(ach);
            if (entry == null || !entry.isUnlocked)
            {
                error = "Achievement is not unlocked yet.";
                return false;
            }
            string claimId = $"ACH_CLAIM_{ach.achievementId}";
            if (entry.isRewardClaimed || claimedRewardIds.Contains(claimId))
            {
                error = "Achievement reward has already been claimed.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        public bool TryClaimReward(string achievementId, out string message)
        {
            if (isClaiming)
            {
                message = "A reward claim is already in progress.";
                return false;
            }

            isClaiming = true;
            try
            {
                if (!CanClaimReward(achievementId, out message))
                {
                    return false;
                }

                AchievementData ach = database.FindById(achievementId);
                AchievementProgressEntry entry = GetOrCreateEntry(ach);
                string claimId = $"ACH_CLAIM_{ach.achievementId}";

                entry.isRewardClaimed = true;
                entry.rewardClaimId = claimId;
                ach.isRewardClaimed = true;
                claimedRewardIds.Add(claimId);

                CurrencyManager currency = CurrencyManager.Instance ?? FindAnyObjectByType<CurrencyManager>();
                if (currency != null && (ach.rewardGold > 0 || ach.rewardSoul > 0))
                {
                    currency.TryAdd(ach.rewardGold, ach.rewardSoul, 0, out _);
                }

                DungeonProgressionManager progression = DungeonProgressionManager.Instance ?? FindAnyObjectByType<DungeonProgressionManager>();
                if (progression != null && ach.rewardDungeonEXP > 0)
                {
                    progression.AddExp(ach.rewardDungeonEXP);
                }

                message = $"Claimed '{ach.achievementName}' rewards: +{ach.rewardGold} Gold, +{ach.rewardSoul} Soul, +{ach.rewardDungeonEXP} EXP!";
                OnAchievementRewardClaimed?.Invoke(ach, ach.rewardGold, ach.rewardSoul, ach.rewardDungeonEXP);
                OnAchievementsUpdated?.Invoke();
                SaveManager.Instance?.SaveAchievements();
                SaveManager.Instance?.SaveGame();
                return true;
            }
            finally
            {
                isClaiming = false;
            }
        }

        public void SyncCumulativeObjectives()
        {
            int currentLevel = DungeonProgressionManager.Instance != null ? DungeonProgressionManager.Instance.CurrentLevel : 1;
            if (currentLevel > 1)
            {
                ReportProgress(QuestObjectiveType.ReachDungeonLevel, currentLevel, isAbsoluteValue: true);
            }
            int coreLevel = DungeonCoreUpgradeManager.Instance != null ? DungeonCoreUpgradeManager.Instance.CoreLevel : 1;
            if (coreLevel > 1)
            {
                ReportProgress(QuestObjectiveType.UpgradeCore, coreLevel, isAbsoluteValue: true);
            }
            if (DungeonFacilityManager.Instance != null)
            {
                var fac = DungeonFacilityManager.Instance;
                if (fac.GoldFacilityLevel >= DungeonFacilityManager.MaxFacilityLevel ||
                    fac.SoulFacilityLevel >= DungeonFacilityManager.MaxFacilityLevel ||
                    fac.CapacityFacilityLevel >= DungeonFacilityManager.MaxCapacityLevel)
                {
                    ReportProgress(QuestObjectiveType.MaximizeFacility, 1, isAbsoluteValue: true);
                }
            }
            if (RoomManager.Instance?.Layout != null)
            {
                int builtRooms = 0;
                if (RoomManager.Instance.Layout.rooms != null)
                {
                    foreach (var r in RoomManager.Instance.Layout.rooms)
                    {
                        if (r != null && r.isPlaced && r.roomType != DungeonRoomType.Entrance && r.roomType != DungeonRoomType.DungeonCore && r.roomType != DungeonRoomType.Path)
                            builtRooms++;
                    }
                }
                if (builtRooms > 0) ReportProgress(QuestObjectiveType.PlaceRoom, builtRooms, isAbsoluteValue: true);

                int placedMonsters = RoomManager.Instance.Layout.monsters != null ? RoomManager.Instance.Layout.monsters.Count : 0;
                if (placedMonsters > 0) ReportProgress(QuestObjectiveType.PlaceMonster, placedMonsters, isAbsoluteValue: true);
            }
            if (DungeonProgressionManager.Instance != null && DungeonProgressionManager.Instance.TotalRaids > 0)
            {
                ReportProgress(QuestObjectiveType.CompleteRaid, DungeonProgressionManager.Instance.TotalRaids, isAbsoluteValue: true);
            }
            if (CampaignManager.Instance != null && CampaignManager.Instance.TotalVictories > 0)
            {
                ReportProgress(QuestObjectiveType.CompleteRaid, CampaignManager.Instance.TotalVictories, isAbsoluteValue: true);
            }
        }

        public AchievementSaveState ExportSaveState()
        {
            EnsureDatabase();
            var save = new AchievementSaveState { saveVersion = 1 };
            foreach (var kvp in entries)
            {
                if (kvp.Value != null)
                {
                    save.entries.Add(new AchievementProgressEntry
                    {
                        achievementId = kvp.Value.achievementId,
                        currentProgress = kvp.Value.currentProgress,
                        isUnlocked = kvp.Value.isUnlocked,
                        isRewardClaimed = kvp.Value.isRewardClaimed,
                        rewardClaimId = kvp.Value.rewardClaimId,
                        unlockedTimestamp = kvp.Value.unlockedTimestamp
                    });
                }
            }
            save.claimedRewardIds.AddRange(claimedRewardIds);
            save.processedEventIds.AddRange(processedEventIds);
            return save;
        }

        public void ImportSaveState(AchievementSaveState save)
        {
            EnsureDatabase();
            if (save == null) return;

            suppressTracking = true;
            try
            {
                if (save.claimedRewardIds != null)
                {
                    foreach (string id in save.claimedRewardIds)
                        if (!string.IsNullOrWhiteSpace(id)) claimedRewardIds.Add(id.Trim());
                }

                if (save.processedEventIds != null)
                {
                    foreach (string id in save.processedEventIds)
                        if (!string.IsNullOrWhiteSpace(id)) processedEventIds.Add(id.Trim());
                }

                if (save.entries != null)
                {
                    foreach (AchievementProgressEntry incoming in save.entries)
                    {
                        if (incoming == null || string.IsNullOrWhiteSpace(incoming.achievementId)) continue;
                        string id = incoming.achievementId.Trim();
                        AchievementData def = database != null ? database.FindById(id) : null;
                        int target = def != null ? def.targetAmount : Mathf.Max(1, incoming.currentProgress);

                        // Never downgrade permanent achievement progress
                        entries.TryGetValue(id, out AchievementProgressEntry existing);
                        int mergedProgress = Mathf.Clamp(
                            Mathf.Max(existing != null ? existing.currentProgress : 0, incoming.currentProgress),
                            0, target);
                        bool mergedUnlocked = (existing != null && existing.isUnlocked) || incoming.isUnlocked || mergedProgress >= target;
                        bool mergedClaimed = (existing != null && existing.isRewardClaimed) || incoming.isRewardClaimed || claimedRewardIds.Contains($"ACH_CLAIM_{id}");

                        var merged = new AchievementProgressEntry
                        {
                            achievementId = id,
                            currentProgress = mergedProgress,
                            isUnlocked = mergedUnlocked,
                            isRewardClaimed = mergedClaimed,
                            rewardClaimId = !string.IsNullOrEmpty(incoming.rewardClaimId) ? incoming.rewardClaimId : (existing?.rewardClaimId ?? string.Empty),
                            unlockedTimestamp = incoming.unlockedTimestamp > 0 ? incoming.unlockedTimestamp : (existing?.unlockedTimestamp ?? 0)
                        };
                        entries[id] = merged;

                        if (def != null)
                        {
                            def.currentProgress = merged.currentProgress;
                            def.isUnlocked = merged.isUnlocked;
                            def.isRewardClaimed = merged.isRewardClaimed;
                        }
                    }
                }

                if (database != null)
                {
                    foreach (AchievementData a in database.AllAchievements)
                    {
                        if (a != null) GetOrCreateEntry(a);
                    }
                }

                OnAchievementsUpdated?.Invoke();
            }
            finally
            {
                suppressTracking = false;
            }
        }

        public void RefreshSceneEventSubscriptions()
        {
            SubscribeToGameEvents();
        }

        private void SubscribeToGameEvents()
        {
            CurrencyManager currentCurrency = CurrencyManager.Instance != null ? CurrencyManager.Instance : FindAnyObjectByType<CurrencyManager>();
            if (subscribedCurrency != currentCurrency)
            {
                if (subscribedCurrency != null) subscribedCurrency.CurrencyAdded -= OnCurrencyAdded;
                subscribedCurrency = currentCurrency;
            }
            if (subscribedCurrency != null)
            {
                subscribedCurrency.CurrencyAdded -= OnCurrencyAdded;
                subscribedCurrency.CurrencyAdded += OnCurrencyAdded;
            }

            DungeonProgressionManager currentProg = DungeonProgressionManager.Instance != null ? DungeonProgressionManager.Instance : FindAnyObjectByType<DungeonProgressionManager>();
            if (subscribedProgression != currentProg)
            {
                if (subscribedProgression != null) subscribedProgression.OnLevelUp -= OnDungeonLevelUp;
                subscribedProgression = currentProg;
            }
            if (subscribedProgression != null)
            {
                subscribedProgression.OnLevelUp -= OnDungeonLevelUp;
                subscribedProgression.OnLevelUp += OnDungeonLevelUp;
            }

            DungeonCoreUpgradeManager currentCore = DungeonCoreUpgradeManager.Instance != null ? DungeonCoreUpgradeManager.Instance : FindAnyObjectByType<DungeonCoreUpgradeManager>();
            if (subscribedCoreUpgrade != currentCore)
            {
                if (subscribedCoreUpgrade != null) subscribedCoreUpgrade.OnCoreUpgraded -= OnCoreUpgraded;
                subscribedCoreUpgrade = currentCore;
            }
            if (subscribedCoreUpgrade != null)
            {
                subscribedCoreUpgrade.OnCoreUpgraded -= OnCoreUpgraded;
                subscribedCoreUpgrade.OnCoreUpgraded += OnCoreUpgraded;
            }

            DungeonExpansionManager currentExp = DungeonExpansionManager.Instance != null ? DungeonExpansionManager.Instance : FindAnyObjectByType<DungeonExpansionManager>();
            if (subscribedExpansion != currentExp)
            {
                if (subscribedExpansion != null) subscribedExpansion.OnGridExpanded -= OnGridExpanded;
                subscribedExpansion = currentExp;
            }
            if (subscribedExpansion != null)
            {
                subscribedExpansion.OnGridExpanded -= OnGridExpanded;
                subscribedExpansion.OnGridExpanded += OnGridExpanded;
            }

            DungeonFacilityManager currentFac = DungeonFacilityManager.Instance != null ? DungeonFacilityManager.Instance : FindAnyObjectByType<DungeonFacilityManager>();
            if (subscribedFacility != currentFac)
            {
                if (subscribedFacility != null) subscribedFacility.OnFacilityUpgraded -= OnFacilityUpgraded;
                subscribedFacility = currentFac;
            }
            if (subscribedFacility != null)
            {
                subscribedFacility.OnFacilityUpgraded -= OnFacilityUpgraded;
                subscribedFacility.OnFacilityUpgraded += OnFacilityUpgraded;
            }

            RoomManager currentRoom = RoomManager.Instance != null ? RoomManager.Instance : FindAnyObjectByType<RoomManager>();
            if (subscribedRoom != currentRoom)
            {
                if (subscribedRoom != null)
                {
                    subscribedRoom.RoomPlaced -= OnRoomPlaced;
                    subscribedRoom.MonsterPlaced -= OnMonsterPlaced;
                }
                subscribedRoom = currentRoom;
            }
            if (subscribedRoom != null)
            {
                subscribedRoom.RoomPlaced -= OnRoomPlaced;
                subscribedRoom.RoomPlaced += OnRoomPlaced;
                subscribedRoom.MonsterPlaced -= OnMonsterPlaced;
                subscribedRoom.MonsterPlaced += OnMonsterPlaced;
            }
        }

        private void UnsubscribeFromGameEvents()
        {
            if (subscribedCurrency != null) subscribedCurrency.CurrencyAdded -= OnCurrencyAdded;
            if (subscribedProgression != null) subscribedProgression.OnLevelUp -= OnDungeonLevelUp;
            if (subscribedCoreUpgrade != null) subscribedCoreUpgrade.OnCoreUpgraded -= OnCoreUpgraded;
            if (subscribedExpansion != null) subscribedExpansion.OnGridExpanded -= OnGridExpanded;
            if (subscribedFacility != null) subscribedFacility.OnFacilityUpgraded -= OnFacilityUpgraded;
            if (subscribedRoom != null)
            {
                subscribedRoom.RoomPlaced -= OnRoomPlaced;
                subscribedRoom.MonsterPlaced -= OnMonsterPlaced;
            }

            subscribedCurrency = null;
            subscribedProgression = null;
            subscribedCoreUpgrade = null;
            subscribedExpansion = null;
            subscribedFacility = null;
            subscribedRoom = null;
        }

        private void OnCurrencyAdded(int goldAmount, int soulAmount, int crystalAmount)
        {
            if (suppressTracking) return;
            if (goldAmount > 0) ReportProgress(QuestObjectiveType.EarnGold, goldAmount);
            if (soulAmount > 0) ReportProgress(QuestObjectiveType.EarnSoul, soulAmount);
        }

        private void OnDungeonLevelUp(int newLevel)
        {
            if (suppressTracking) return;
            ReportProgress(QuestObjectiveType.ReachDungeonLevel, newLevel, isAbsoluteValue: true);
        }

        private void OnCoreUpgraded(int newLevel, int maxHp, int defense)
        {
            if (suppressTracking) return;
            if (newLevel > 1)
            {
                ReportProgress(QuestObjectiveType.UpgradeCore, newLevel, isAbsoluteValue: true);
            }
        }

        private void OnGridExpanded(int width, int height)
        {
            if (suppressTracking) return;
            if (width > 9 || height > 9)
            {
                ReportProgress(QuestObjectiveType.ExpandDungeon, 1);
            }
        }

        private void OnFacilityUpgraded(string facilityName, int newLevel)
        {
            if (suppressTracking) return;
            bool isMax = false;
            if (DungeonFacilityManager.Instance != null)
            {
                var fac = DungeonFacilityManager.Instance;
                isMax = fac.GoldFacilityLevel >= DungeonFacilityManager.MaxFacilityLevel ||
                        fac.SoulFacilityLevel >= DungeonFacilityManager.MaxFacilityLevel ||
                        fac.CapacityFacilityLevel >= DungeonFacilityManager.MaxCapacityLevel;
            }
            else
            {
                isMax = newLevel >= DungeonFacilityManager.MaxFacilityLevel;
            }

            if (isMax)
            {
                ReportProgress(QuestObjectiveType.MaximizeFacility, 1, isAbsoluteValue: true);
            }
        }

        private void OnRoomPlaced(DungeonRoomInstanceData room)
        {
            if (suppressTracking || room == null) return;
            ReportProgress(QuestObjectiveType.PlaceRoom, 1, eventId: "ACH_PLACE_ROOM_" + room.instanceId);
        }

        private void OnMonsterPlaced(MonsterInstanceData monster)
        {
            if (suppressTracking || monster == null) return;
            ReportProgress(QuestObjectiveType.PlaceMonster, 1, eventId: "ACH_PLACE_MONSTER_" + monster.instanceId);
        }
    }
}
