using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DreamDungeon
{
    public sealed class AccountSettingsUI : MonoBehaviour
    {
        public static AccountSettingsUI Instance { get; private set; }

        private const string PrefSoundEnabled = "DD_Setting_Sound";
        private const string PrefMusicEnabled = "DD_Setting_Music";

        private RectTransform safeAreaRoot;
        private GameObject settingsOverlay;
        private TextMeshProUGUI profileDetailsText;
        private TextMeshProUGUI statusFeedbackText;
        private Button linkGoogleButton;
        private Button syncNowButton;
        private Button logoutButton;

        // Audio & Graphics Settings
        private Slider masterVolumeSlider;
        private Slider musicVolumeSlider;
        private Slider sfxVolumeSlider;
        private Slider ambienceVolumeSlider;
        private TextMeshProUGUI masterVolumeLabel;
        private TextMeshProUGUI musicVolumeLabel;
        private TextMeshProUGUI sfxVolumeLabel;
        private TextMeshProUGUI ambienceVolumeLabel;
        private TextMeshProUGUI muteToggleLabel;
        private TextMeshProUGUI vibrationToggleLabel;
        private TextMeshProUGUI qualityLabel;
        private bool suppressSliderEvents;

        // Notification Settings
        private TextMeshProUGUI notifPushLabel;
        private TextMeshProUGUI notifAchievementLabel;
        private TextMeshProUGUI notifEventLabel;
        private TextMeshProUGUI notifRewardLabel;
        private TextMeshProUGUI notifPermissionStatusText;

        // Account Conflict Dialog (Google already linked to another Player ID)
        private GameObject conflictDialog;
        private TextMeshProUGUI conflictMessageText;

        // Logout Confirmation Dialog
        private GameObject logoutConfirmDialog;

        private bool uiBuilt;

        public bool IsOpen => settingsOverlay != null && settingsOverlay.activeSelf;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Configure(RectTransform safeRoot)
        {
            safeAreaRoot = safeRoot;
        }

        public void Open(RectTransform safeRoot = null)
        {
            if (safeRoot != null) safeAreaRoot = safeRoot;
            EnsureSafeArea();
            if (!uiBuilt) BuildUI();

            if (settingsOverlay != null)
            {
                settingsOverlay.SetActive(true);
                settingsOverlay.transform.SetAsLastSibling();
                if (conflictDialog != null) conflictDialog.SetActive(false);
                if (logoutConfirmDialog != null) logoutConfirmDialog.SetActive(false);
                AudioManager.Instance?.PlayUISFX(AudioId.UI_Popup_Open);
                Refresh();
            }
        }

        public void Close()
        {
            if (settingsOverlay != null && settingsOverlay.activeSelf)
            {
                settingsOverlay.SetActive(false);
                AudioManager.Instance?.PlayUISFX(AudioId.UI_Popup_Close);
            }
        }

        public void Refresh()
        {
            PlayerProfile profile = AuthenticationManager.Instance?.ActiveProfile;
            if (profileDetailsText != null)
            {
                if (profile == null)
                {
                    profileDetailsText.text = "No active player session.";
                }
                else
                {
                    int crystals = CrystalManager.Instance != null ? CrystalManager.Instance.CrystalBalance : profile.crystalBalance;
                    string providerName = AuthenticationManager.Instance != null
                        ? AuthenticationManager.Instance.GetAccountProviderName()
                        : profile.GetLoginTypeDisplayName();
                    string googleStatus = profile.IsGoogleLinked
                        ? "<color=#66F088>Linked to Google</color>"
                        : "<color=#FFDC6E>Guest Account (Not Linked)</color>";
                    string syncStr = PlayerDatabaseManager.Instance != null ? PlayerDatabaseManager.Instance.SyncState.ToString() : "Idle";
                    long rev = PlayerDatabaseManager.Instance?.CurrentData != null ? PlayerDatabaseManager.Instance.CurrentData.revision : 1;

                    profileDetailsText.text =
                        $"<b>Player ID:</b>  {profile.playerId}\n" +
                        $"<b>Account Provider:</b>  {providerName}\n" +
                        $"<b>Account Status:</b>  {googleStatus}\n" +
                        $"<b>Crystal Balance:</b>  <color=#C47CFF>{crystals:N0}</color>\n" +
                        $"<b>Cloud Save Status:</b>  {syncStr} (Rev {rev})";
                }
            }

            if (linkGoogleButton != null)
            {
                bool alreadyLinked = profile != null && profile.IsGoogleLinked;
                linkGoogleButton.interactable = profile != null && !alreadyLinked;
                TextMeshProUGUI lbl = linkGoogleButton.GetComponentInChildren<TextMeshProUGUI>();
                if (lbl != null)
                {
                    lbl.text = alreadyLinked ? "✓ GOOGLE ACCOUNT LINKED" : "LINK GOOGLE ACCOUNT";
                }
            }

            RefreshAudioAndQualityLabels();
        }

        private void RefreshAudioAndQualityLabels()
        {
            AudioManager audio = AudioManager.EnsureInstance();
            suppressSliderEvents = true;
            if (masterVolumeSlider != null) masterVolumeSlider.value = audio.MasterVolume;
            if (musicVolumeSlider != null) musicVolumeSlider.value = audio.MusicVolume;
            if (sfxVolumeSlider != null) sfxVolumeSlider.value = audio.SFXVolume;
            if (ambienceVolumeSlider != null) ambienceVolumeSlider.value = audio.AmbienceVolume;
            suppressSliderEvents = false;

            if (masterVolumeLabel != null) masterVolumeLabel.text = $"MASTER VOLUME: {Mathf.RoundToInt(audio.MasterVolume * 100f)}%";
            if (musicVolumeLabel != null) musicVolumeLabel.text = $"MUSIC VOLUME: {Mathf.RoundToInt(audio.MusicVolume * 100f)}%";
            if (sfxVolumeLabel != null) sfxVolumeLabel.text = $"SFX VOLUME: {Mathf.RoundToInt(audio.SFXVolume * 100f)}%";
            if (ambienceVolumeLabel != null) ambienceVolumeLabel.text = $"AMBIENCE VOLUME: {Mathf.RoundToInt(audio.AmbienceVolume * 100f)}%";
            if (muteToggleLabel != null) muteToggleLabel.text = audio.IsMuted ? "MUTE: ON (MUTED)" : "MUTE: OFF";
            if (vibrationToggleLabel != null) vibrationToggleLabel.text = HapticManager.IsEnabled ? "VIBRATION: ON" : "VIBRATION: OFF";

            if (qualityLabel != null)
            {
                string[] names = QualitySettings.names;
                int idx = Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, Mathf.Max(0, names.Length - 1));
                string qName = names != null && names.Length > 0 ? names[idx] : "Default";
                qualityLabel.text = $"GRAPHICS: {qName.ToUpperInvariant()}";
            }

            RefreshNotificationSettingsLabels();
        }

        private void RefreshNotificationSettingsLabels()
        {
            NotificationManager notif = NotificationManager.EnsureInstance();
            NotificationSettingsData ns = notif.Settings;
            if (notifPushLabel != null) notifPushLabel.text = ns.pushNotificationsEnabled ? "PUSH: ON" : "PUSH: OFF";
            if (notifAchievementLabel != null) notifAchievementLabel.text = ns.achievementNotificationsEnabled ? "ACHIEVEMENTS: ON" : "ACHIEVEMENTS: OFF";
            if (notifEventLabel != null) notifEventLabel.text = ns.eventNotificationsEnabled ? "EVENTS: ON" : "EVENTS: OFF";
            if (notifRewardLabel != null) notifRewardLabel.text = ns.rewardNotificationsEnabled ? "REWARDS: ON" : "REWARDS: OFF";
            if (notifPermissionStatusText != null)
            {
                notifPermissionStatusText.text = $"Permission: {notif.PermissionStatus}  |  {notif.LastPushStatusDetail}";
            }
        }

        private void TogglePushNotifications()
        {
            var notif = NotificationManager.EnsureInstance();
            notif.SetPushNotificationsEnabled(!notif.Settings.pushNotificationsEnabled);
            RefreshNotificationSettingsLabels();
        }

        private void ToggleAchievementNotifications()
        {
            var notif = NotificationManager.EnsureInstance();
            notif.SetAchievementNotificationsEnabled(!notif.Settings.achievementNotificationsEnabled);
            RefreshNotificationSettingsLabels();
        }

        private void ToggleEventNotifications()
        {
            var notif = NotificationManager.EnsureInstance();
            notif.SetEventNotificationsEnabled(!notif.Settings.eventNotificationsEnabled);
            RefreshNotificationSettingsLabels();
        }

        private void ToggleRewardNotifications()
        {
            var notif = NotificationManager.EnsureInstance();
            notif.SetRewardNotificationsEnabled(!notif.Settings.rewardNotificationsEnabled);
            RefreshNotificationSettingsLabels();
        }

        private void OnTestNotificationClicked()
        {
            string result = NotificationManager.EnsureInstance().TriggerTestNotification();
            SetFeedback($"<color=#66F088>{result}</color>");
            RefreshNotificationSettingsLabels();
        }

        private void OnMasterSliderChanged(float value)
        {
            if (suppressSliderEvents) return;
            AudioManager.EnsureInstance().SetMasterVolume(value);
            if (masterVolumeLabel != null) masterVolumeLabel.text = $"MASTER VOLUME: {Mathf.RoundToInt(value * 100f)}%";
        }

        private void OnMusicSliderChanged(float value)
        {
            if (suppressSliderEvents) return;
            AudioManager.EnsureInstance().SetMusicVolume(value);
            if (musicVolumeLabel != null) musicVolumeLabel.text = $"MUSIC VOLUME: {Mathf.RoundToInt(value * 100f)}%";
        }

        private void OnSfxSliderChanged(float value)
        {
            if (suppressSliderEvents) return;
            AudioManager.EnsureInstance().SetSFXVolume(value);
            if (sfxVolumeLabel != null) sfxVolumeLabel.text = $"SFX VOLUME: {Mathf.RoundToInt(value * 100f)}%";
        }

        private void OnAmbienceSliderChanged(float value)
        {
            if (suppressSliderEvents) return;
            AudioManager.EnsureInstance().SetAmbienceVolume(value);
            if (ambienceVolumeLabel != null) ambienceVolumeLabel.text = $"AMBIENCE VOLUME: {Mathf.RoundToInt(value * 100f)}%";
        }

        private void ToggleMute()
        {
            AudioManager.EnsureInstance().ToggleMute();
            RefreshAudioAndQualityLabels();
        }

        private void ToggleVibration()
        {
            HapticManager.Toggle();
            RefreshAudioAndQualityLabels();
            PlayerDatabaseManager.Instance?.RequestAutoSave(captureFromGameSystems: true);
        }

        private void OnTestSoundClicked()
        {
            AudioManager.EnsureInstance().PlayTestSound();
        }

        private void CycleGraphicsQuality()
        {
            int count = QualitySettings.names != null ? QualitySettings.names.Length : 1;
            if (count > 1)
            {
                int next = (QualitySettings.GetQualityLevel() + 1) % count;
                QualitySettings.SetQualityLevel(next, true);
            }
            RefreshAudioAndQualityLabels();
            PlayerDatabaseManager.Instance?.RequestAutoSave(captureFromGameSystems: true);
        }

        private async void OnLinkGoogleClicked()
        {
            SetFeedback("Linking Google Account to your Guest profile...");
            AccountLinkManager linkMgr = AccountLinkManager.Instance ?? FindAnyObjectByType<AccountLinkManager>();
            if (linkMgr == null)
            {
                SetFeedback("<color=#FF7777>AccountLinkManager unavailable.</color>");
                return;
            }

            AuthOperationResult res = await linkMgr.LinkGuestWithGoogleAsync();
            if (res.Success)
            {
                SetFeedback($"<color=#66F088>✓ {res.Message}</color>");
                Refresh();
            }
            else if (res.ErrorCode == AuthErrorCode.AccountAlreadyLinked)
            {
                if (conflictDialog != null)
                {
                    if (conflictMessageText != null) conflictMessageText.text = res.Message;
                    conflictDialog.SetActive(true);
                }
                SetFeedback($"<color=#FFDC6E>⚠ {res.Message}</color>");
            }
            else
            {
                SetFeedback($"<color=#FF7777>⚠ {res.Message}</color>");
            }
        }

        private void OnKeepGuestClicked()
        {
            AccountLinkManager.Instance?.CancelConflictKeepGuest();
            if (conflictDialog != null) conflictDialog.SetActive(false);
            SetFeedback("Cancelled linking. Your Guest account and data remain untouched.");
            Refresh();
        }

        private async void OnSwitchToGoogleAccountClicked()
        {
            if (conflictDialog != null) conflictDialog.SetActive(false);
            SetFeedback("Switching to existing Google Account...");
            if (AccountLinkManager.Instance != null)
            {
                AuthOperationResult res = await AccountLinkManager.Instance.SwitchToExistingGoogleAccountFromConflictAsync();
                SetFeedback(res.Success
                    ? $"<color=#66F088>✓ {res.Message}</color>"
                    : $"<color=#FF7777>⚠ {res.Message}</color>");
                Refresh();
            }
        }

        private async void OnSyncNowClicked()
        {
            if (PlayerDatabaseManager.Instance == null) return;
            SetFeedback("Synchronizing Cloud Save...");
            DatabaseOperationResult res = await PlayerDatabaseManager.Instance.SaveCurrentPlayerDataAsync(captureFromGameSystems: true);
            if (!res.Success && res.ErrorCode == AuthErrorCode.StaleRevisionConflict)
            {
                SetFeedback("<color=#FFDC6E>Cloud has newer data. Pulling latest Cloud Save...</color>");
                res = await PlayerDatabaseManager.Instance.PullLatestFromCloudAsync();
            }
            SetFeedback(res.Success
                ? $"<color=#66F088>✓ Synced (Rev {res.Data?.revision})</color>"
                : $"<color=#FF7777>⚠ {res.Message}</color>");
            Refresh();
        }

        private void OnLogoutClicked()
        {
            if (logoutConfirmDialog != null)
            {
                logoutConfirmDialog.SetActive(true);
                logoutConfirmDialog.transform.SetAsLastSibling();
            }
        }

        private async void OnConfirmLogoutClicked()
        {
            if (logoutConfirmDialog != null) logoutConfirmDialog.SetActive(false);
            SetFeedback("Saving progress and signing out...");
            if (AuthenticationManager.Instance != null)
            {
                await AuthenticationManager.Instance.LogoutAsync(clearCachedSession: true);
            }
            Close();
            // Return to dedicated LoginScene if included in Build Settings
            SceneLoader.Load("LoginScene");
        }

        private void SetFeedback(string msg)
        {
            if (statusFeedbackText != null) statusFeedbackText.text = msg;
        }

        private void EnsureSafeArea()
        {
            if (safeAreaRoot == null)
            {
                GameObject safeObj = GameObject.Find("SafeAreaRoot");
                if (safeObj != null) safeAreaRoot = safeObj.GetComponent<RectTransform>();
            }
        }

        private void BuildUI()
        {
            if (safeAreaRoot == null || uiBuilt) return;
            uiBuilt = true;

            var theme = UIThemeManager.Theme;
            var assets = UIThemeManager.Assets;

            GameObject ov = new GameObject("AccountSettingsOverlay", typeof(RectTransform), typeof(Image));
            ov.transform.SetParent(safeAreaRoot, false);
            UIStyleHelper.Stretch(ov, 0f, 0f, 0f, 0f);
            ov.GetComponent<Image>().color = new Color(0.03f, 0.03f, 0.08f, 0.96f);
            settingsOverlay = ov;

            GameObject card = new GameObject("AccountSettingsCard", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(ov.transform, false);
            RectTransform cRt = card.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.05f, 0.06f);
            cRt.anchorMax = new Vector2(0.95f, 0.94f);
            cRt.offsetMin = Vector2.zero;
            cRt.offsetMax = Vector2.zero;
            UIStyleHelper.ApplyGothicPanel(card.GetComponent<Image>());

            GameObject scrollObj = new GameObject("SettingsScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollObj.transform.SetParent(card.transform, false);
            UIStyleHelper.Stretch(scrollObj, 34f, 32f, 34f, 48f);
            scrollObj.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f);

            GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
            viewport.transform.SetParent(scrollObj.transform, false);
            UIStyleHelper.Stretch(viewport, 0f, 0f, 0f, 0f);
            viewport.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.01f);
            viewport.GetComponent<Mask>().showMaskGraphic = false;

            GameObject content = new GameObject("SettingsContent", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            RectTransform scRt = content.GetComponent<RectTransform>();
            scRt.anchorMin = new Vector2(0f, 1f);
            scRt.anchorMax = new Vector2(1f, 1f);
            scRt.pivot = new Vector2(0.5f, 1f);
            scRt.offsetMin = Vector2.zero;
            scRt.offsetMax = Vector2.zero;
            VerticalLayoutGroup vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.padding = new RectOffset(4, 4, 4, 16);
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect sr = scrollObj.GetComponent<ScrollRect>();
            sr.viewport = viewport.GetComponent<RectTransform>();
            sr.content = scRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 30f;

            // Title
            GameObject titleObj = new GameObject("SettingsTitle", typeof(RectTransform), typeof(LayoutElement));
            titleObj.transform.SetParent(content.transform, false);
            titleObj.GetComponent<LayoutElement>().preferredHeight = 48f;
            UIStyleHelper.CreateTmp(titleObj.transform, "Txt", "SETTINGS & ACCOUNT", 32, theme.primaryText);

            // Profile Box
            GameObject profBox = new GameObject("ProfileBox", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            profBox.transform.SetParent(content.transform, false);
            profBox.GetComponent<LayoutElement>().preferredHeight = 190f;
            profBox.GetComponent<Image>().color = new Color(0.08f, 0.07f, 0.16f, 0.94f);
            profileDetailsText = UIStyleHelper.CreateTmp(profBox.transform, "Txt", "", 19, theme.normalText, TextAlignmentOptions.Left, FontStyles.Normal);

            // Feedback text
            GameObject fbObj = new GameObject("Feedback", typeof(RectTransform), typeof(LayoutElement));
            fbObj.transform.SetParent(content.transform, false);
            fbObj.GetComponent<LayoutElement>().preferredHeight = 46f;
            statusFeedbackText = UIStyleHelper.CreateTmp(fbObj.transform, "Txt", "", 17, theme.normalText);

            // Account Actions
            linkGoogleButton = UIStyleHelper.CreateThemedButton(content.transform, "LinkGoogleButton", "LINK GOOGLE ACCOUNT",
                theme.primaryButton, 74f, OnLinkGoogleClicked);

            syncNowButton = UIStyleHelper.CreateThemedButton(content.transform, "SyncCloudButton", "SYNC CLOUD SAVE NOW",
                theme.secondaryButton, 68f, OnSyncNowClicked);

            logoutButton = UIStyleHelper.CreateThemedButton(content.transform, "LogoutButton", "LOGOUT",
                theme.danger, 68f, OnLogoutClicked);

            // Audio Settings Section (Master / Music / SFX / Ambience Sliders + Mute + Test Sound)
            GameObject audioBox = new GameObject("AudioSettingsBox", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            audioBox.transform.SetParent(content.transform, false);
            audioBox.GetComponent<LayoutElement>().preferredHeight = 322f;
            audioBox.GetComponent<Image>().color = new Color(0.08f, 0.07f, 0.16f, 0.94f);
            VerticalLayoutGroup aVlg = audioBox.GetComponent<VerticalLayoutGroup>();
            aVlg.padding = new RectOffset(18, 18, 12, 12);
            aVlg.spacing = 8f;
            aVlg.childControlWidth = true;
            aVlg.childControlHeight = true;
            aVlg.childForceExpandWidth = true;
            aVlg.childForceExpandHeight = false;

            masterVolumeSlider = CreateVolumeSliderRow(audioBox.transform, "MasterSlider", "MASTER VOLUME: 85%", theme, out masterVolumeLabel, OnMasterSliderChanged);
            musicVolumeSlider = CreateVolumeSliderRow(audioBox.transform, "MusicSlider", "MUSIC VOLUME: 55%", theme, out musicVolumeLabel, OnMusicSliderChanged);
            sfxVolumeSlider = CreateVolumeSliderRow(audioBox.transform, "SfxSlider", "SFX VOLUME: 85%", theme, out sfxVolumeLabel, OnSfxSliderChanged);
            ambienceVolumeSlider = CreateVolumeSliderRow(audioBox.transform, "AmbienceSlider", "AMBIENCE VOLUME: 45%", theme, out ambienceVolumeLabel, OnAmbienceSliderChanged);

            GameObject audioActionRow = new GameObject("AudioActionRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            audioActionRow.transform.SetParent(audioBox.transform, false);
            audioActionRow.GetComponent<LayoutElement>().preferredHeight = 56f;
            HorizontalLayoutGroup aaHlg = audioActionRow.GetComponent<HorizontalLayoutGroup>();
            aaHlg.spacing = 10f;
            aaHlg.childControlWidth = true;
            aaHlg.childControlHeight = true;
            aaHlg.childForceExpandWidth = true;

            Button muteBtn = UIStyleHelper.CreateThemedButton(audioActionRow.transform, "MuteToggleBtn", "MUTE: OFF", theme.secondaryButton, 54f, ToggleMute);
            muteToggleLabel = muteBtn.GetComponentInChildren<TextMeshProUGUI>();
            UIStyleHelper.CreateThemedButton(audioActionRow.transform, "TestSoundBtn", "TEST SOUND", theme.primaryButton, 54f, OnTestSoundClicked);

            // Notification Settings Section (Push / Achievement / Event / Reward + Test Notification)
            GameObject notifBox = new GameObject("NotificationSettingsBox", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            notifBox.transform.SetParent(content.transform, false);
            notifBox.GetComponent<LayoutElement>().preferredHeight = 256f;
            notifBox.GetComponent<Image>().color = new Color(0.08f, 0.07f, 0.16f, 0.94f);
            VerticalLayoutGroup nVlg = notifBox.GetComponent<VerticalLayoutGroup>();
            nVlg.padding = new RectOffset(18, 18, 12, 12);
            nVlg.spacing = 8f;
            nVlg.childControlWidth = true;
            nVlg.childControlHeight = true;
            nVlg.childForceExpandWidth = true;
            nVlg.childForceExpandHeight = false;

            GameObject nTitleObj = new GameObject("NotifHeader", typeof(RectTransform), typeof(LayoutElement));
            nTitleObj.transform.SetParent(notifBox.transform, false);
            nTitleObj.GetComponent<LayoutElement>().preferredHeight = 28f;
            UIStyleHelper.CreateTmp(nTitleObj.transform, "Txt", "NOTIFICATION SETTINGS", 20, theme.primaryText, TextAlignmentOptions.Left);

            GameObject nRow1 = CreateNotifButtonRow(notifBox.transform, "NotifRow1", 54f);
            Button pushBtn = UIStyleHelper.CreateThemedButton(nRow1.transform, "PushNotifBtn", "PUSH: ON", theme.secondaryButton, 52f, TogglePushNotifications);
            notifPushLabel = pushBtn.GetComponentInChildren<TextMeshProUGUI>();
            Button achNotifBtn = UIStyleHelper.CreateThemedButton(nRow1.transform, "AchNotifBtn", "ACHIEVEMENTS: ON", theme.secondaryButton, 52f, ToggleAchievementNotifications);
            notifAchievementLabel = achNotifBtn.GetComponentInChildren<TextMeshProUGUI>();

            GameObject nRow2 = CreateNotifButtonRow(notifBox.transform, "NotifRow2", 54f);
            Button evtNotifBtn = UIStyleHelper.CreateThemedButton(nRow2.transform, "EvtNotifBtn", "EVENTS: ON", theme.secondaryButton, 52f, ToggleEventNotifications);
            notifEventLabel = evtNotifBtn.GetComponentInChildren<TextMeshProUGUI>();
            Button rewNotifBtn = UIStyleHelper.CreateThemedButton(nRow2.transform, "RewNotifBtn", "REWARDS: ON", theme.secondaryButton, 52f, ToggleRewardNotifications);
            notifRewardLabel = rewNotifBtn.GetComponentInChildren<TextMeshProUGUI>();

            UIStyleHelper.CreateThemedButton(notifBox.transform, "TestNotifBtn", "TEST NOTIFICATION", theme.primaryButton, 52f, OnTestNotificationClicked);

            GameObject nStatusObj = new GameObject("NotifPermStatus", typeof(RectTransform), typeof(LayoutElement));
            nStatusObj.transform.SetParent(notifBox.transform, false);
            nStatusObj.GetComponent<LayoutElement>().preferredHeight = 26f;
            notifPermissionStatusText = UIStyleHelper.CreateTmp(nStatusObj.transform, "Txt", "Permission: Checking...", 14, theme.mutedText, TextAlignmentOptions.Left, FontStyles.Normal);

            GameObject gfxVibRow = CreateNotifButtonRow(content.transform, "GraphicsVibrationRow", 58f);
            Button gfxBtn = UIStyleHelper.CreateThemedButton(gfxVibRow.transform, "GraphicsBtn", "GRAPHICS: HIGH", theme.secondaryButton, 58f, CycleGraphicsQuality);
            qualityLabel = gfxBtn.GetComponentInChildren<TextMeshProUGUI>();
            Button vibBtn = UIStyleHelper.CreateThemedButton(gfxVibRow.transform, "VibrationToggleBtn", "VIBRATION: ON", theme.secondaryButton, 58f, ToggleVibration);
            vibrationToggleLabel = vibBtn.GetComponentInChildren<TextMeshProUGUI>();

            // Back Button
            GameObject backRow = new GameObject("BackRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            backRow.transform.SetParent(content.transform, false);
            backRow.GetComponent<LayoutElement>().preferredHeight = 82f;
            HorizontalLayoutGroup bHlg = backRow.GetComponent<HorizontalLayoutGroup>();
            bHlg.childAlignment = TextAnchor.MiddleCenter;
            bHlg.childControlWidth = false;
            bHlg.childControlHeight = false;
            Button closeBtn = UIStyleHelper.CreateThemedButton(backRow.transform, "CloseSettingsBtn", "BACK",
                theme.secondaryButton, 76f, Close, assets != null ? assets.buttonBack : null);
            closeBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(210f, 76f);

            BuildConflictDialog(ov.transform, theme);
            BuildLogoutConfirmDialog(ov.transform, theme);

            settingsOverlay.SetActive(false);
        }

        private void BuildConflictDialog(Transform parent, DreamDungeonUITheme theme)
        {
            conflictDialog = new GameObject("AccountConflictDialog", typeof(RectTransform), typeof(Image));
            conflictDialog.transform.SetParent(parent, false);
            UIStyleHelper.Stretch(conflictDialog, 0f, 0f, 0f, 0f);
            conflictDialog.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.80f);

            GameObject box = new GameObject("ConflictBox", typeof(RectTransform), typeof(Image));
            box.transform.SetParent(conflictDialog.transform, false);
            RectTransform rt = box.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.10f, 0.28f);
            rt.anchorMax = new Vector2(0.90f, 0.72f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            UIStyleHelper.ApplyGothicPanel(box.GetComponent<Image>());

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup));
            content.transform.SetParent(box.transform, false);
            UIStyleHelper.Stretch(content, 32f, 28f, 32f, 44f);
            VerticalLayoutGroup vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            GameObject tObj = new GameObject("Title", typeof(RectTransform), typeof(LayoutElement));
            tObj.transform.SetParent(content.transform, false);
            tObj.GetComponent<LayoutElement>().preferredHeight = 40f;
            UIStyleHelper.CreateTmp(tObj.transform, "Txt", "GOOGLE ACCOUNT ALREADY LINKED", 24, theme.primaryText);

            GameObject mObj = new GameObject("Msg", typeof(RectTransform), typeof(LayoutElement));
            mObj.transform.SetParent(content.transform, false);
            mObj.GetComponent<LayoutElement>().preferredHeight = 110f;
            conflictMessageText = UIStyleHelper.CreateTmp(mObj.transform, "Txt", "", 18, theme.normalText);
            conflictMessageText.textWrappingMode = TextWrappingModes.Normal;

            UIStyleHelper.CreateThemedButton(content.transform, "KeepGuestBtn", "CANCEL (KEEP GUEST ACCOUNT)", theme.success, 68f, OnKeepGuestClicked);
            UIStyleHelper.CreateThemedButton(content.transform, "SwitchGoogleBtn", "SWITCH TO EXISTING GOOGLE ACCOUNT", theme.primaryButton, 68f, OnSwitchToGoogleAccountClicked);

            conflictDialog.SetActive(false);
        }

        private void BuildLogoutConfirmDialog(Transform parent, DreamDungeonUITheme theme)
        {
            logoutConfirmDialog = new GameObject("LogoutConfirmDialog", typeof(RectTransform), typeof(Image));
            logoutConfirmDialog.transform.SetParent(parent, false);
            UIStyleHelper.Stretch(logoutConfirmDialog, 0f, 0f, 0f, 0f);
            logoutConfirmDialog.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.80f);

            GameObject box = new GameObject("LogoutBox", typeof(RectTransform), typeof(Image));
            box.transform.SetParent(logoutConfirmDialog.transform, false);
            RectTransform rt = box.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.12f, 0.30f);
            rt.anchorMax = new Vector2(0.88f, 0.70f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            UIStyleHelper.ApplyGothicPanel(box.GetComponent<Image>());

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup));
            content.transform.SetParent(box.transform, false);
            UIStyleHelper.Stretch(content, 32f, 28f, 32f, 44f);
            VerticalLayoutGroup vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 14f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            GameObject tObj = new GameObject("Title", typeof(RectTransform), typeof(LayoutElement));
            tObj.transform.SetParent(content.transform, false);
            tObj.GetComponent<LayoutElement>().preferredHeight = 40f;
            UIStyleHelper.CreateTmp(tObj.transform, "Txt", "CONFIRM LOGOUT", 26, theme.primaryText);

            GameObject mObj = new GameObject("Msg", typeof(RectTransform), typeof(LayoutElement));
            mObj.transform.SetParent(content.transform, false);
            mObj.GetComponent<LayoutElement>().preferredHeight = 96f;
            TextMeshProUGUI msg = UIStyleHelper.CreateTmp(mObj.transform, "Txt",
                "Sign out of this account?\nYour Cloud Save, Crystals, and Dungeon Data remain safely stored on the server.",
                18, theme.normalText);
            msg.textWrappingMode = TextWrappingModes.Normal;

            UIStyleHelper.CreateThemedButton(content.transform, "ConfirmLogoutBtn", "YES, LOGOUT", theme.danger, 68f, OnConfirmLogoutClicked);
            UIStyleHelper.CreateThemedButton(content.transform, "CancelLogoutBtn", "CANCEL", theme.secondaryButton, 68f,
                () => logoutConfirmDialog.SetActive(false));

            logoutConfirmDialog.SetActive(false);
        }

        private static Slider CreateVolumeSliderRow(
            Transform parent,
            string name,
            string initialLabel,
            DreamDungeonUITheme theme,
            out TextMeshProUGUI labelOut,
            UnityEngine.Events.UnityAction<float> onValueChanged)
        {
            GameObject row = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(parent, false);
            row.GetComponent<LayoutElement>().preferredHeight = 54f;
            VerticalLayoutGroup vlg = row.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 4f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            GameObject lblObj = new GameObject("Label", typeof(RectTransform), typeof(LayoutElement));
            lblObj.transform.SetParent(row.transform, false);
            lblObj.GetComponent<LayoutElement>().preferredHeight = 22f;
            labelOut = UIStyleHelper.CreateTmp(lblObj.transform, "Txt", initialLabel, 16, theme.normalText, TextAlignmentOptions.Left, FontStyles.Bold);
            labelOut.textWrappingMode = TextWrappingModes.NoWrap;

            GameObject sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider), typeof(LayoutElement));
            sliderGo.transform.SetParent(row.transform, false);
            sliderGo.GetComponent<LayoutElement>().preferredHeight = 26f;

            // Track background
            GameObject bgGo = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(sliderGo.transform, false);
            RectTransform bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.25f);
            bgRt.anchorMax = new Vector2(1f, 0.75f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            bgGo.GetComponent<Image>().color = new Color(0.18f, 0.14f, 0.30f, 1f);

            // Fill Area + Fill
            GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sliderGo.transform, false);
            RectTransform faRt = fillArea.GetComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.25f);
            faRt.anchorMax = new Vector2(1f, 0.75f);
            faRt.offsetMin = new Vector2(4f, 0f);
            faRt.offsetMax = new Vector2(-4f, 0f);

            GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(fillArea.transform, false);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            fillGo.GetComponent<Image>().color = theme.premiumCurrency;

            // Handle Slide Area + Handle
            GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(sliderGo.transform, false);
            RectTransform haRt = handleArea.GetComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero;
            haRt.anchorMax = Vector2.one;
            haRt.offsetMin = new Vector2(10f, 0f);
            haRt.offsetMax = new Vector2(-10f, 0f);

            GameObject handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGo.transform.SetParent(handleArea.transform, false);
            RectTransform hRt = handleGo.GetComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(24f, 24f);
            Image hImg = handleGo.GetComponent<Image>();
            hImg.color = theme.primaryText;

            Slider slider = sliderGo.GetComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            slider.fillRect = fillRt;
            slider.handleRect = hRt;
            slider.targetGraphic = hImg;
            slider.direction = Slider.Direction.LeftToRight;
            if (onValueChanged != null) slider.onValueChanged.AddListener(onValueChanged);
            return slider;
        }

        private static GameObject CreateNotifButtonRow(Transform parent, string name, float height)
        {
            GameObject row = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(parent, false);
            row.GetComponent<LayoutElement>().preferredHeight = height;
            HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            return row;
        }
    }
}
