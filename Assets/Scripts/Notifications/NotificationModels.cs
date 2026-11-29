using System;
using System.Collections.Generic;

namespace DreamDungeon
{
    public enum NotificationCategory
    {
        AchievementUnlocked = 0,
        RewardReceived = 1,
        NewEventAvailable = 2,
        NewMailboxMessage = 3,
        SpecialAnnouncement = 4
    }

    public enum NotificationTargetScreen
    {
        None = 0,
        Achievements = 1,
        Quests = 2,
        Shop = 3,
        WorldMap = 4,
        Profile = 5,
        Mailbox = 6,
        Events = 7
    }

    public enum NotificationPermissionStatus
    {
        Unknown = 0,
        NotRequested = 1,
        Granted = 2,
        Denied = 3,
        UnsupportedPlatform = 4
    }

    [Serializable]
    public sealed class NotificationEntry
    {
        public string id = string.Empty;
        public string uniqueKey = string.Empty;
        public NotificationCategory category = NotificationCategory.SpecialAnnouncement;
        public string title = string.Empty;
        public string message = string.Empty;
        public string createdAtUtc = string.Empty;
        public bool isRead = false;
        public NotificationTargetScreen targetScreen = NotificationTargetScreen.None;
        public string payload = string.Empty;
    }

    [Serializable]
    public sealed class NotificationSettingsData
    {
        public bool pushNotificationsEnabled = true;
        public bool achievementNotificationsEnabled = true;
        public bool eventNotificationsEnabled = true;
        public bool rewardNotificationsEnabled = true;
    }

    [Serializable]
    public sealed class NotificationSaveContainer
    {
        public NotificationSettingsData settings = new NotificationSettingsData();
        public List<NotificationEntry> history = new List<NotificationEntry>();
    }
}
