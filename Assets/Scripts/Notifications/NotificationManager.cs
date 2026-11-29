using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif
#if UGS_PUSH_NOTIFICATIONS_ENABLED
using Unity.Services.PushNotifications;
#endif

namespace DreamDungeon
{
    /// <summary>
    /// Event-driven NotificationManager (decoupled from UI, DontDestroyOnLoad).
    /// Manages In-game Notifications, Notification History (Read/Unread), Deduplication,
    /// Notification Settings persistence, Android Push/Local Notifications, and deep-link opening.
    /// </summary>
    public sealed class NotificationManager : MonoBehaviour
    {
        public static NotificationManager Instance { get; private set; }

        private const string PrefContainerKey = "DD_Notifications_Save_V1";
        private const int MaxHistoryItems = 50;

        private readonly List<NotificationEntry> history = new List<NotificationEntry>();
        private readonly HashSet<string> seenUniqueKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private NotificationSettingsData settings = new NotificationSettingsData();
        private NotificationPermissionStatus permissionStatus = NotificationPermissionStatus.Unknown;
        private bool isPushRegistered;
        private bool pendingPushRegistrationRetry;
        private string lastPushStatusDetail = "Not initialized";

        public IReadOnlyList<NotificationEntry> History => history;
        public NotificationSettingsData Settings => settings;
        public NotificationPermissionStatus PermissionStatus => permissionStatus;
        public bool IsPushRegistered => isPushRegistered;
        public string LastPushStatusDetail => lastPushStatusDetail;

        public int UnreadCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < history.Count; i++)
                {
                    if (history[i] != null && !history[i].isRead) count++;
                }
                return count;
            }
        }

        public event Action<NotificationEntry> OnNotificationReceived;
        public event Action OnNotificationHistoryChanged;
        public event Action<int> OnUnreadCountChanged;
        public event Action<NotificationSettingsData> OnSettingsChanged;
        public event Action<NotificationPermissionStatus> OnPermissionStatusChanged;
        public event Action<NotificationTargetScreen, string> OnDeepLinkRequested;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoEnsure()
        {
            EnsureInstance();
        }

        public static NotificationManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            NotificationManager existing = FindAnyObjectByType<NotificationManager>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }
            GameObject go = new GameObject("NotificationManager");
            return go.AddComponent<NotificationManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            LoadFromLocalPrefs();
            RefreshPermissionStatus();

            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void Start()
        {
            SubscribeGameSystems();
            CheckAndroidLaunchIntent();
            if (settings.pushNotificationsEnabled)
            {
                _ = InitializePushNotificationsAsync();
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) return;
            RefreshPermissionStatus();
            CheckAndroidLaunchIntent();
            if (pendingPushRegistrationRetry && settings.pushNotificationsEnabled && HasInternet())
            {
                _ = InitializePushNotificationsAsync();
            }
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            UnsubscribeGameSystems();
            if (Instance == this) Instance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            SubscribeGameSystems();
        }

        // ==================== GAME SYSTEM SUBSCRIPTIONS ====================

        private void SubscribeGameSystems()
        {
            if (AchievementManager.Instance != null)
            {
                AchievementManager.Instance.OnAchievementUnlocked -= HandleAchievementUnlocked;
                AchievementManager.Instance.OnAchievementUnlocked += HandleAchievementUnlocked;
                AchievementManager.Instance.OnAchievementRewardClaimed -= HandleAchievementRewardClaimed;
                AchievementManager.Instance.OnAchievementRewardClaimed += HandleAchievementRewardClaimed;
            }

            if (QuestManager.Instance != null)
            {
                QuestManager.Instance.OnQuestRewardClaimed -= HandleQuestRewardClaimed;
                QuestManager.Instance.OnQuestRewardClaimed += HandleQuestRewardClaimed;
            }

            if (CrystalTransactionManager.Instance != null)
            {
                CrystalTransactionManager.Instance.OnPurchaseCompleted -= HandlePurchaseCompleted;
                CrystalTransactionManager.Instance.OnPurchaseCompleted += HandlePurchaseCompleted;
            }
        }

        private void UnsubscribeGameSystems()
        {
            if (AchievementManager.Instance != null)
            {
                AchievementManager.Instance.OnAchievementUnlocked -= HandleAchievementUnlocked;
                AchievementManager.Instance.OnAchievementRewardClaimed -= HandleAchievementRewardClaimed;
            }
            if (QuestManager.Instance != null)
            {
                QuestManager.Instance.OnQuestRewardClaimed -= HandleQuestRewardClaimed;
            }
            if (CrystalTransactionManager.Instance != null)
            {
                CrystalTransactionManager.Instance.OnPurchaseCompleted -= HandlePurchaseCompleted;
            }
        }

        private void HandleAchievementUnlocked(AchievementData achievement)
        {
            if (achievement == null) return;
            NotifyAchievementUnlocked(achievement);
        }

        private void HandleAchievementRewardClaimed(AchievementData achievement, int gold, int soul, int exp)
        {
            if (achievement == null) return;
            NotifyRewardReceived(
                $"ach_reward_{achievement.achievementId}",
                "Achievement Reward Claimed",
                $"{achievement.achievementName}: +{gold:N0} Gold, +{soul:N0} Soul, +{exp:N0} EXP",
                NotificationTargetScreen.Achievements);
        }

        private void HandleQuestRewardClaimed(QuestData quest, int gold, int soul, int exp)
        {
            if (quest == null) return;
            NotifyRewardReceived(
                $"quest_reward_{quest.questId}_{DateTime.UtcNow:yyyyMMddHHmm}",
                "Quest Reward Received",
                $"{quest.questName}: +{gold:N0} Gold, +{soul:N0} Soul, +{exp:N0} EXP",
                NotificationTargetScreen.Quests);
        }

        private void HandlePurchaseCompleted(PurchaseTransactionResult res)
        {
            if (!res.Success || res.Record == null) return;
            NotifyRewardReceived(
                $"purchase_{res.Record.transactionId}",
                "Crystals Received",
                $"+{res.Record.crystalAmount:N0} Crystals added to your account.",
                NotificationTargetScreen.Shop);
        }

        // ==================== PUBLIC NOTIFICATION TRIGGERS ====================

        public NotificationEntry NotifyAchievementUnlocked(AchievementData achievement)
        {
            if (achievement == null || !settings.achievementNotificationsEnabled) return null;
            return PublishNotification(
                uniqueKey: $"ach_unlock_{achievement.achievementId}",
                category: NotificationCategory.AchievementUnlocked,
                title: "Achievement Unlocked!",
                message: $"{achievement.achievementName} - {achievement.description}",
                targetScreen: NotificationTargetScreen.Achievements,
                payload: achievement.achievementId,
                alsoPostAndroidLocal: false);
        }

        public NotificationEntry NotifyRewardReceived(
            string uniqueKey,
            string title,
            string message,
            NotificationTargetScreen targetScreen = NotificationTargetScreen.Profile)
        {
            if (!settings.rewardNotificationsEnabled) return null;
            return PublishNotification(
                uniqueKey: uniqueKey,
                category: NotificationCategory.RewardReceived,
                title: string.IsNullOrWhiteSpace(title) ? "Reward Received" : title,
                message: message,
                targetScreen: targetScreen,
                payload: string.Empty,
                alsoPostAndroidLocal: false);
        }

        public NotificationEntry NotifyNewEventAvailable(string eventId, string title, string message)
        {
            if (!settings.eventNotificationsEnabled) return null;
            return PublishNotification(
                uniqueKey: string.IsNullOrWhiteSpace(eventId) ? string.Empty : $"event_{eventId}",
                category: NotificationCategory.NewEventAvailable,
                title: string.IsNullOrWhiteSpace(title) ? "New Event Available" : title,
                message: message,
                targetScreen: NotificationTargetScreen.Events,
                payload: eventId ?? string.Empty,
                alsoPostAndroidLocal: settings.pushNotificationsEnabled);
        }

        public NotificationEntry NotifyNewMailboxMessage(string mailId, string title, string message)
        {
            return PublishNotification(
                uniqueKey: string.IsNullOrWhiteSpace(mailId) ? string.Empty : $"mail_{mailId}",
                category: NotificationCategory.NewMailboxMessage,
                title: string.IsNullOrWhiteSpace(title) ? "New Mailbox Message" : title,
                message: message,
                targetScreen: NotificationTargetScreen.Mailbox,
                payload: mailId ?? string.Empty,
                alsoPostAndroidLocal: settings.pushNotificationsEnabled);
        }

        public NotificationEntry NotifySpecialAnnouncement(string announcementId, string title, string message)
        {
            return PublishNotification(
                uniqueKey: string.IsNullOrWhiteSpace(announcementId) ? string.Empty : $"announce_{announcementId}",
                category: NotificationCategory.SpecialAnnouncement,
                title: string.IsNullOrWhiteSpace(title) ? "Special Announcement" : title,
                message: message,
                targetScreen: NotificationTargetScreen.None,
                payload: announcementId ?? string.Empty,
                alsoPostAndroidLocal: settings.pushNotificationsEnabled);
        }

        public NotificationEntry PublishNotification(
            string uniqueKey,
            NotificationCategory category,
            string title,
            string message,
            NotificationTargetScreen targetScreen = NotificationTargetScreen.None,
            string payload = "",
            bool alsoPostAndroidLocal = false)
        {
            string cleanKey = string.IsNullOrWhiteSpace(uniqueKey) ? string.Empty : uniqueKey.Trim();
            if (!string.IsNullOrEmpty(cleanKey) && !seenUniqueKeys.Add(cleanKey))
            {
                return null; // Duplicate notification prevented
            }

            var entry = new NotificationEntry
            {
                id = Guid.NewGuid().ToString("N").Substring(0, 12),
                uniqueKey = cleanKey,
                category = category,
                title = string.IsNullOrWhiteSpace(title) ? "Notification" : title.Trim(),
                message = message ?? string.Empty,
                createdAtUtc = DateTime.UtcNow.ToString("o"),
                isRead = false,
                targetScreen = targetScreen,
                payload = payload ?? string.Empty
            };

            history.Insert(0, entry);
            if (history.Count > MaxHistoryItems)
            {
                history.RemoveRange(MaxHistoryItems, history.Count - MaxHistoryItems);
            }

            SaveState(syncToCloud: true);
            OnNotificationReceived?.Invoke(entry);
            OnNotificationHistoryChanged?.Invoke();
            OnUnreadCountChanged?.Invoke(UnreadCount);

            if (alsoPostAndroidLocal && settings.pushNotificationsEnabled)
            {
                PostRealAndroidNotification(entry.title, entry.message, entry.targetScreen.ToString(), entry.payload);
            }

            return entry;
        }

        // ==================== READ / UNREAD & NAVIGATION ====================

        public void MarkAsRead(string notificationId)
        {
            if (string.IsNullOrWhiteSpace(notificationId)) return;
            bool changed = false;
            for (int i = 0; i < history.Count; i++)
            {
                if (history[i] != null && string.Equals(history[i].id, notificationId, StringComparison.OrdinalIgnoreCase))
                {
                    if (!history[i].isRead)
                    {
                        history[i].isRead = true;
                        changed = true;
                    }
                    break;
                }
            }

            if (changed)
            {
                SaveState(syncToCloud: true);
                OnNotificationHistoryChanged?.Invoke();
                OnUnreadCountChanged?.Invoke(UnreadCount);
            }
        }

        public void MarkAllAsRead()
        {
            bool changed = false;
            for (int i = 0; i < history.Count; i++)
            {
                if (history[i] != null && !history[i].isRead)
                {
                    history[i].isRead = true;
                    changed = true;
                }
            }

            if (changed)
            {
                SaveState(syncToCloud: true);
                OnNotificationHistoryChanged?.Invoke();
                OnUnreadCountChanged?.Invoke(UnreadCount);
            }
        }

        public void HandleNotificationTapped(NotificationEntry entry)
        {
            if (entry == null) return;
            MarkAsRead(entry.id);
            if (entry.targetScreen != NotificationTargetScreen.None)
            {
                OnDeepLinkRequested?.Invoke(entry.targetScreen, entry.payload);
                NavigateToTargetScreen(entry.targetScreen);
            }
        }

        public void NavigateToTargetScreen(NotificationTargetScreen target)
        {
            switch (target)
            {
                case NotificationTargetScreen.Shop:
                    SceneLoader.Load("ShopScene");
                    break;
                case NotificationTargetScreen.Profile:
                    PlayerProfileUI.Instance?.Open();
                    break;
                case NotificationTargetScreen.Achievements:
                    AchievementUIManager achUi = FindAnyObjectByType<AchievementUIManager>();
                    if (achUi != null) achUi.Open();
                    else SceneLoader.Load("DungeonEditor");
                    break;
                case NotificationTargetScreen.Quests:
                    QuestUIManager questUi = FindAnyObjectByType<QuestUIManager>();
                    if (questUi != null) questUi.Open();
                    else SceneLoader.Load("DungeonEditor");
                    break;
                case NotificationTargetScreen.WorldMap:
                    WorldMapUI mapUi = FindAnyObjectByType<WorldMapUI>();
                    if (mapUi != null) mapUi.Open();
                    else SceneLoader.Load("DungeonEditor");
                    break;
            }
        }

        // ==================== SETTINGS ====================

        public void SetPushNotificationsEnabled(bool enabled)
        {
            settings.pushNotificationsEnabled = enabled;
            SaveState(syncToCloud: true);
            OnSettingsChanged?.Invoke(settings);

            if (enabled)
            {
                _ = InitializePushNotificationsAsync();
            }
            else
            {
                lastPushStatusDetail = "Disabled by player";
            }
        }

        public void SetAchievementNotificationsEnabled(bool enabled)
        {
            settings.achievementNotificationsEnabled = enabled;
            SaveState(syncToCloud: true);
            OnSettingsChanged?.Invoke(settings);
        }

        public void SetEventNotificationsEnabled(bool enabled)
        {
            settings.eventNotificationsEnabled = enabled;
            SaveState(syncToCloud: true);
            OnSettingsChanged?.Invoke(settings);
        }

        public void SetRewardNotificationsEnabled(bool enabled)
        {
            settings.rewardNotificationsEnabled = enabled;
            SaveState(syncToCloud: true);
            OnSettingsChanged?.Invoke(settings);
        }

        public string TriggerTestNotification()
        {
            string uniqueKey = $"test_notif_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
            PublishNotification(
                uniqueKey: uniqueKey,
                category: NotificationCategory.SpecialAnnouncement,
                title: "DREAM DUNGEON Alert",
                message: "Your dungeon notifications are working properly!",
                targetScreen: NotificationTargetScreen.Profile,
                payload: "test",
                alsoPostAndroidLocal: false);

#if UNITY_ANDROID && !UNITY_EDITOR
            if (settings.pushNotificationsEnabled && permissionStatus == NotificationPermissionStatus.Granted)
            {
                bool posted = PostRealAndroidNotification(
                    "DREAM DUNGEON",
                    "Test Push/Local Notification on Android succeeded!",
                    NotificationTargetScreen.Profile.ToString(),
                    "test");
                return posted
                    ? "In-game & Android system notification sent!"
                    : "In-game notification sent (Android notification channel unavailable).";
            }
            return "In-game notification sent (Android Push disabled or permission denied).";
#else
            return "In-game notification sent! (Real Android Push runs on Android device.)";
#endif
        }

        // ==================== PUSH NOTIFICATIONS & PERMISSIONS ====================

        public async Task<bool> InitializePushNotificationsAsync()
        {
            if (!settings.pushNotificationsEnabled)
            {
                lastPushStatusDetail = "Push Notifications disabled in Settings.";
                return false;
            }

            if (!HasInternet())
            {
                pendingPushRegistrationRetry = true;
                lastPushStatusDetail = "Offline - will register Push when online.";
                return false;
            }

            pendingPushRegistrationRetry = false;
            await RequestAndroidPermissionIfNeededAsync();
            RefreshPermissionStatus();

            if (permissionStatus == NotificationPermissionStatus.Denied)
            {
                lastPushStatusDetail = "Permission denied by user.";
                return false;
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            EnsureAndroidChannel();
#endif

#if UGS_PUSH_NOTIFICATIONS_ENABLED
            try
            {
                if (UGSInitializationManager.Instance != null && !UGSInitializationManager.Instance.IsInitialized)
                {
                    await UGSInitializationManager.Instance.InitializeAsync();
                }

                string token = await PushNotificationsService.Instance.RegisterForPushNotificationsAsync();
                PushNotificationsService.Instance.OnNotificationReceived -= HandleUgsPushReceived;
                PushNotificationsService.Instance.OnNotificationReceived += HandleUgsPushReceived;
                isPushRegistered = !string.IsNullOrEmpty(token);
                lastPushStatusDetail = isPushRegistered ? "Registered with UGS Push Notifications" : "Registration returned empty token";
                return isPushRegistered;
            }
            catch (Exception ex)
            {
                isPushRegistered = false;
                lastPushStatusDetail = $"UGS Push error: {ex.Message}";
                return false;
            }
#else
            await Task.Yield();
#if UNITY_ANDROID && !UNITY_EDITOR
            isPushRegistered = permissionStatus == NotificationPermissionStatus.Granted;
            lastPushStatusDetail = isPushRegistered
                ? "Android Notification Channel ready (install UGS Push package for remote FCM)"
                : "Android permission required";
            return isPushRegistered;
#else
            isPushRegistered = false;
            lastPushStatusDetail = "Editor mode (Android Push runs on Android device)";
            return false;
#endif
#endif
        }

#if UGS_PUSH_NOTIFICATIONS_ENABLED
        private void HandleUgsPushReceived(Dictionary<string, object> notificationData)
        {
            if (notificationData == null) return;
            string title = notificationData.TryGetValue("title", out object t) ? Convert.ToString(t) : "DREAM DUNGEON";
            string body = notificationData.TryGetValue("body", out object b) ? Convert.ToString(b) : "New notification received.";
            string targetStr = notificationData.TryGetValue("target", out object tg) ? Convert.ToString(tg) : "";
            NotificationTargetScreen target = Enum.TryParse(targetStr, true, out NotificationTargetScreen parsed)
                ? parsed
                : NotificationTargetScreen.None;

            PublishNotification(
                uniqueKey: $"ugs_push_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}",
                category: NotificationCategory.SpecialAnnouncement,
                title: title,
                message: body,
                targetScreen: target,
                payload: targetStr,
                alsoPostAndroidLocal: false);
        }
#endif

        public void RefreshPermissionStatus()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var bridge = new AndroidJavaClass("com.dreamdungeon.notifications.DreamDungeonNotificationBridge"))
                {
                    bool enabled = bridge.CallStatic<bool>("areNotificationsEnabled", activity);
                    SetPermissionStatus(enabled ? NotificationPermissionStatus.Granted : NotificationPermissionStatus.Denied);
                }
            }
            catch
            {
                SetPermissionStatus(NotificationPermissionStatus.Unknown);
            }
#else
            SetPermissionStatus(NotificationPermissionStatus.UnsupportedPlatform);
#endif
        }

        private async Task RequestAndroidPermissionIfNeededAsync()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            const string postNotifPerm = "android.permission.POST_NOTIFICATIONS";
            if (!Permission.HasUserAuthorizedPermission(postNotifPerm))
            {
                var tcs = new TaskCompletionSource<bool>();
                var callbacks = new PermissionCallbacks();
                callbacks.PermissionGranted += _ => tcs.TrySetResult(true);
                callbacks.PermissionDenied += _ => tcs.TrySetResult(false);
                Permission.RequestUserPermission(postNotifPerm, callbacks);
                await tcs.Task;
            }
#else
            await Task.Yield();
#endif
        }

        private void SetPermissionStatus(NotificationPermissionStatus status)
        {
            if (permissionStatus == status) return;
            permissionStatus = status;
            OnPermissionStatusChanged?.Invoke(permissionStatus);
        }

        private static bool HasInternet()
        {
            if (PlayerDatabaseManager.Instance != null)
            {
                return PlayerDatabaseManager.Instance.HasNetworkConnection();
            }
            return Application.internetReachability != NetworkReachability.NotReachable;
        }

        private static void EnsureAndroidChannel()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var bridge = new AndroidJavaClass("com.dreamdungeon.notifications.DreamDungeonNotificationBridge"))
                {
                    bridge.CallStatic("ensureChannel", activity);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[NotificationManager] Android channel init warning: {ex.Message}");
            }
#endif
        }

        private static bool PostRealAndroidNotification(string title, string message, string targetScreen, string payload)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var bridge = new AndroidJavaClass("com.dreamdungeon.notifications.DreamDungeonNotificationBridge"))
                {
                    return bridge.CallStatic<bool>("showNotification", activity, title, message, targetScreen, payload);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[NotificationManager] Android notification error: {ex.Message}");
                return false;
            }
#else
            return false;
#endif
        }

        private void CheckAndroidLaunchIntent()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var bridge = new AndroidJavaClass("com.dreamdungeon.notifications.DreamDungeonNotificationBridge"))
                {
                    string targetStr = bridge.CallStatic<string>("consumeLaunchTarget", activity);
                    string payload = bridge.CallStatic<string>("consumeLaunchPayload", activity);
                    if (!string.IsNullOrEmpty(targetStr) &&
                        Enum.TryParse(targetStr, true, out NotificationTargetScreen target) &&
                        target != NotificationTargetScreen.None)
                    {
                        OnDeepLinkRequested?.Invoke(target, payload ?? string.Empty);
                        NavigateToTargetScreen(target);
                    }
                }
            }
            catch
            {
                // Ignore if launch intent has no notification extras
            }
#endif
        }

        // ==================== CLOUD SAVE & LOCAL PERSISTENCE ====================

        public NotificationSaveContainer ExportSaveData()
        {
            return new NotificationSaveContainer
            {
                settings = settings ?? new NotificationSettingsData(),
                history = new List<NotificationEntry>(history)
            };
        }

        public void ImportSaveData(NotificationSaveContainer data)
        {
            if (data == null) return;
            if (data.settings != null) settings = data.settings;

            history.Clear();
            seenUniqueKeys.Clear();
            if (data.history != null)
            {
                for (int i = 0; i < data.history.Count && i < MaxHistoryItems; i++)
                {
                    var item = data.history[i];
                    if (item == null) continue;
                    history.Add(item);
                    if (!string.IsNullOrEmpty(item.uniqueKey)) seenUniqueKeys.Add(item.uniqueKey);
                }
            }

            SaveToLocalPrefs();
            OnSettingsChanged?.Invoke(settings);
            OnNotificationHistoryChanged?.Invoke();
            OnUnreadCountChanged?.Invoke(UnreadCount);
        }

        private string GetScopedPrefsKey()
        {
            string pid = AuthenticationManager.Instance != null && AuthenticationManager.Instance.IsSignedIn
                ? AuthenticationManager.Instance.PlayerId
                : string.Empty;
            return string.IsNullOrEmpty(pid) ? PrefContainerKey : $"{PrefContainerKey}_{pid}";
        }

        private void SaveState(bool syncToCloud)
        {
            SaveToLocalPrefs();
            if (syncToCloud && PlayerDatabaseManager.Instance != null && PlayerDatabaseManager.Instance.CurrentData != null)
            {
                PlayerDatabaseManager.Instance.CurrentData.notificationData = ExportSaveData();
                PlayerDatabaseManager.Instance.RequestAutoSave(captureFromGameSystems: false);
            }
        }

        private void SaveToLocalPrefs()
        {
            string json = JsonUtility.ToJson(ExportSaveData(), false);
            PlayerPrefs.SetString(GetScopedPrefsKey(), json);
            PlayerPrefs.Save();
        }

        private void LoadFromLocalPrefs()
        {
            string json = PlayerPrefs.GetString(GetScopedPrefsKey(), string.Empty);
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                var container = JsonUtility.FromJson<NotificationSaveContainer>(json);
                if (container != null)
                {
                    if (container.settings != null) settings = container.settings;
                    history.Clear();
                    seenUniqueKeys.Clear();
                    if (container.history != null)
                    {
                        for (int i = 0; i < container.history.Count && i < MaxHistoryItems; i++)
                        {
                            var item = container.history[i];
                            if (item == null) continue;
                            history.Add(item);
                            if (!string.IsNullOrEmpty(item.uniqueKey)) seenUniqueKeys.Add(item.uniqueKey);
                        }
                    }
                }
            }
            catch
            {
                // Keep defaults on parse error
            }
        }
    }
}
