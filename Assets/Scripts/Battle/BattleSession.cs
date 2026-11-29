using UnityEngine;
using System;

namespace DreamDungeon
{
    public enum BattleState { Preparing, Starting, InProgress, WaveCompleted, Victory, Defeat, Finished }
    public enum AdventurerState { Spawning, Moving, SearchingTarget, Attacking, TakingDamage, Dead, ReachingCore, AttackingCore }

    public static class BattleSession
    {
        public static string LayoutJson { get; private set; }
        public static string RoomInventoryJson { get; private set; }
        public static string MonsterInventoryJson { get; private set; }
        public static bool RestoredThisSceneLoad { get; private set; }
        public static bool ConsumeRestoredThisSceneLoad()
        {
            bool val = RestoredThisSceneLoad;
            RestoredThisSceneLoad = false;
            return val;
        }
        public static string DungeonScene { get; private set; } = "DungeonEditor";
        public static int Gold { get; private set; }
        public static int Soul { get; private set; }
        public static int Crystal { get; private set; }
        public static int WaveReached { get; private set; }
        public static int DefeatedCount { get; private set; }
        public static bool Won { get; private set; }
        public static int RewardGold { get; private set; }
        public static int RewardSoul { get; private set; }
        public static int RewardExp { get; private set; }
        public static bool RewardClaimed { get; private set; }
        public static bool ReturnPending { get; private set; }
        public static string CurrentBattleResultId => rewardId;
        private static string rewardId;
        public static bool IsReady => !string.IsNullOrEmpty(LayoutJson);

        // Milestone 8: Campaign & World Map Context
        public static bool IsCampaignBattle { get; private set; }
        public static string RegionId { get; private set; }
        public static string CampaignId { get; private set; }
        public static string StageId { get; private set; }
        public static StageDifficulty Difficulty { get; private set; } = StageDifficulty.Easy;
        public static string FactionId { get; private set; }
        public static string StageBossId { get; private set; }
        public static bool IsFirstClearResult { get; private set; }
        public static bool IsPerfectClearResult { get; private set; }
        public static bool ReturnToWorldMapPending { get; private set; }
        public static string NextStageToOpenPending { get; private set; }

        // Milestone 9: Endless Dungeon & Challenge Mode Context
        public static GameModeType ActiveGameMode { get; private set; } = GameModeType.StandardRaid;
        public static void SetActiveGameMode(GameModeType mode) => ActiveGameMode = mode;
        public static bool IsEndlessBattle => ActiveGameMode == GameModeType.Endless;
        public static bool IsChallengeBattle => ActiveGameMode == GameModeType.Challenge;
        public static string ChallengeId { get; private set; }
        public static int LastRunScore { get; private set; }
        public static int LastRunElitesDefeated { get; private set; }
        public static int LastRunBossesDefeated { get; private set; }
        public static int RealTimeQuestKillsReported { get; private set; }
        public static int RealTimeAchKillsReported { get; private set; }
        public static float LastRunDurationSeconds { get; private set; }

        public static void MarkRealTimeKillsReported(int questKills, int achKills)
        {
            RealTimeQuestKillsReported = Mathf.Max(0, questKills);
            RealTimeAchKillsReported = Mathf.Max(0, achKills);
        }
        public static bool IsNewRecordResult { get; private set; }
        public static bool ReturnToEndlessMenuPending { get; private set; }
        public static bool ReturnToChallengeMenuPending { get; private set; }

        public static void Begin(string layoutJson, string scene, int gold, int soul, int crystal)
        {
            LayoutJson = layoutJson; DungeonScene = scene; Gold = gold; Soul = soul; Crystal = crystal;
            RoomInventoryJson = UnityEngine.Object.FindAnyObjectByType<RoomInventoryManager>()?.ToJson();
            MonsterInventoryJson = UnityEngine.Object.FindAnyObjectByType<MonsterInventoryManager>()?.ToJson();
            RestoredThisSceneLoad = false;
            WaveReached = 0; DefeatedCount = 0; Won = false; RewardGold = RewardSoul = RewardExp = 0;
            RewardClaimed = false; ReturnPending = false;
            IsCampaignBattle = false; RegionId = null; CampaignId = null; StageId = null;
            Difficulty = StageDifficulty.Easy; FactionId = null; StageBossId = null;
            IsFirstClearResult = false; IsPerfectClearResult = false;
            ReturnToWorldMapPending = false; NextStageToOpenPending = null;
            ActiveGameMode = GameModeType.StandardRaid;
            ChallengeId = null;
            LastRunScore = 0; LastRunElitesDefeated = 0; LastRunBossesDefeated = 0; LastRunDurationSeconds = 0f;
            RealTimeQuestKillsReported = 0; RealTimeAchKillsReported = 0;
            IsNewRecordResult = false;
            ReturnToEndlessMenuPending = false;
            ReturnToChallengeMenuPending = false;
            rewardId = Guid.NewGuid().ToString("N");
        }

        public static void BeginCampaign(string layoutJson, string scene, int gold, int soul, int crystal,
            string regionId, string campaignId, string stageId, StageDifficulty difficulty, string factionId, string bossId)
        {
            Begin(layoutJson, scene, gold, soul, crystal);
            ActiveGameMode = GameModeType.Campaign;
            IsCampaignBattle = true;
            RegionId = regionId;
            CampaignId = campaignId;
            StageId = stageId;
            Difficulty = difficulty;
            FactionId = factionId;
            StageBossId = bossId;
        }

        public static void BeginEndless(string layoutJson, string scene, int gold, int soul, int crystal)
        {
            Begin(layoutJson, scene, gold, soul, crystal);
            ActiveGameMode = GameModeType.Endless;
        }

        public static void BeginChallenge(string layoutJson, string scene, int gold, int soul, int crystal, string challengeId)
        {
            Begin(layoutJson, scene, gold, soul, crystal);
            ActiveGameMode = GameModeType.Challenge;
            ChallengeId = challengeId;
        }

        public static void SetResult(bool won, int waveReached, int defeated, int gold, int soul, int exp,
            bool isFirstClear = false, bool isPerfectClear = false, int score = 0, int elitesDefeated = 0,
            int bossesDefeated = 0, float durationSeconds = 0f, bool isNewRecord = false)
        {
            if (RewardGold + RewardSoul + RewardExp > 0 || Won || RewardClaimed) return;
            Won = won; WaveReached = waveReached; DefeatedCount = defeated;
            RewardGold = Mathf.Max(0, gold); RewardSoul = Mathf.Max(0, soul); RewardExp = Mathf.Max(0, exp);
            IsFirstClearResult = isFirstClear;
            IsPerfectClearResult = isPerfectClear;
            LastRunScore = Mathf.Max(0, score);
            LastRunElitesDefeated = Mathf.Max(0, elitesDefeated);
            LastRunBossesDefeated = Mathf.Max(0, bossesDefeated);
            LastRunDurationSeconds = Mathf.Max(0f, durationSeconds);
            IsNewRecordResult = isNewRecord;
        }

        public static void RequestReturn() => ReturnPending = true;

        public static void RequestReturnToWorldMap(string nextStageId = null)
        {
            ReturnPending = true;
            ReturnToWorldMapPending = true;
            NextStageToOpenPending = nextStageId;
        }

        public static void RequestReturnToEndlessMenu()
        {
            ReturnPending = true;
            ReturnToEndlessMenuPending = true;
        }

        public static void RequestReturnToChallengeMenu()
        {
            ReturnPending = true;
            ReturnToChallengeMenuPending = true;
        }

        public static void ClearWorldMapNavigationRequests()
        {
            ReturnToWorldMapPending = false;
            NextStageToOpenPending = null;
            ReturnToEndlessMenuPending = false;
            ReturnToChallengeMenuPending = false;
        }

        public static void Reset()
        {
            LayoutJson = null;
            DungeonScene = "DungeonEditor";
            Gold = 0;
            Soul = 0;
            Crystal = 0;
            WaveReached = 0;
            DefeatedCount = 0;
            Won = false;
            RewardGold = 0;
            RewardSoul = 0;
            RewardExp = 0;
            RewardClaimed = false;
            ReturnPending = false;
            IsCampaignBattle = false;
            RegionId = null;
            CampaignId = null;
            StageId = null;
            Difficulty = StageDifficulty.Easy;
            FactionId = null;
            StageBossId = null;
            IsFirstClearResult = false;
            IsPerfectClearResult = false;
            ReturnToWorldMapPending = false;
            NextStageToOpenPending = null;
            ActiveGameMode = GameModeType.StandardRaid;
            ChallengeId = null;
            LastRunScore = 0;
            LastRunElitesDefeated = 0;
            LastRunBossesDefeated = 0;
            RealTimeQuestKillsReported = 0;
            RealTimeAchKillsReported = 0;
            LastRunDurationSeconds = 0f;
            IsNewRecordResult = false;
            ReturnToEndlessMenuPending = false;
            ReturnToChallengeMenuPending = false;
            rewardId = null;
        }

        public static bool RestoreEditor(RoomManager manager)
        {
            if (!ReturnPending || manager == null) return false;

            // 1. Restore saved Dungeon Level, Core Level, Expansion, Facilities, and Quests/Achievements BEFORE applying new rewards & saving!
            SaveManager saver = SaveManager.Instance ?? UnityEngine.Object.FindAnyObjectByType<SaveManager>();
            saver?.RestoreProgressionAndUpgradesBeforeBattleSave();

            if (!manager.LoadLayoutJson(LayoutJson, out string error)) Debug.LogError($"Could not restore dungeon after raid: {error}");

            RoomInventoryManager roomInv = UnityEngine.Object.FindAnyObjectByType<RoomInventoryManager>();
            if (roomInv != null)
            {
                if (!string.IsNullOrEmpty(RoomInventoryJson)) roomInv.LoadFromJson(RoomInventoryJson, out _);
                roomInv.EnsureOwnedCoversPlaced();
            }

            MonsterInventoryManager monInv = UnityEngine.Object.FindAnyObjectByType<MonsterInventoryManager>();
            if (monInv != null)
            {
                if (!string.IsNullOrEmpty(MonsterInventoryJson)) monInv.LoadFromJson(MonsterInventoryJson, out _);
                monInv.EnsureOwnedCoversPlaced();
            }

            CurrencyManager currency = manager.Currency;
            DungeonProgressionManager progression = DungeonProgressionManager.Instance ?? UnityEngine.Object.FindAnyObjectByType<DungeonProgressionManager>();
            if (currency != null)
            {
                currency.Configure(Gold, Soul, Crystal);
                if (!RewardClaimed)
                {
                    currency.TryAdd(RewardGold, RewardSoul, 0, out _);
                    if (GameManager.Instance == null) new GameObject("GameManager").AddComponent<GameManager>();
                    GameManager.Instance.GrantExperience(rewardId, RewardExp);
                    if (RewardExp > 0)
                    {
                        progression?.AddExp(RewardExp);
                    }
                    progression?.RecordRaidResult(Won, WaveReached, DefeatedCount, LastRunBossesDefeated);
                }
            }
            if (QuestManager.Instance != null)
            {
                int remainingQuestKills = Mathf.Max(0, DefeatedCount - RealTimeQuestKillsReported);
                QuestManager.Instance.NotifyBattleResult(rewardId, Won, WaveReached, remainingQuestKills, LastRunBossesDefeated);
                QuestManager.Instance.SyncCumulativeObjectives();
            }
            if (AchievementManager.Instance != null)
            {
                int remainingAchKills = Mathf.Max(0, DefeatedCount - RealTimeAchKillsReported);
                AchievementManager.Instance.NotifyBattleResult(rewardId, Won, WaveReached, remainingAchKills, LastRunBossesDefeated);
                AchievementManager.Instance.SyncCumulativeObjectives();
            }
            RewardClaimed = true; ReturnPending = false; RestoredThisSceneLoad = true; LayoutJson = null;
            saver?.SaveAchievements();
            saver?.SaveGame();
            return true;
        }
    }
}
