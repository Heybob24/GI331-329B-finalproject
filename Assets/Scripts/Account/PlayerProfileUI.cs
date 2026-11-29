using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DreamDungeon
{
    /// <summary>
    /// Full Player Profile overlay displaying Avatar, Name, Level, EXP, Player ID,
    /// Guest/Google Account Status, Gold/Crystal/Soul, Cloud Sync Status, Total Raids, and Victory/Defeat.
    /// </summary>
    public sealed class PlayerProfileUI : MonoBehaviour
    {
        public static PlayerProfileUI Instance { get; private set; }

        private static readonly string[] AvatarTitles =
        {
            "DARK KEEPER",
            "NECRO LORD",
            "IRON WARDEN",
            "SHADOW MAGE",
            "DRAGON KNIGHT"
        };

        private static readonly Color[] AvatarColors =
        {
            new Color(0.42f, 0.22f, 0.65f, 1f),
            new Color(0.20f, 0.48f, 0.36f, 1f),
            new Color(0.54f, 0.26f, 0.22f, 1f),
            new Color(0.22f, 0.36f, 0.62f, 1f),
            new Color(0.66f, 0.48f, 0.16f, 1f)
        };

        private RectTransform safeAreaRoot;
        private GameObject profileOverlay;
        private Image avatarBgImage;
        private TextMeshProUGUI avatarInitialsText;
        private TextMeshProUGUI avatarTitleText;
        private TextMeshProUGUI playerNameText;
        private TextMeshProUGUI levelExpText;
        private Image expFillBar;
        private TextMeshProUGUI playerIdText;
        private TextMeshProUGUI accountStatusText;
        private TextMeshProUGUI currencyText;
        private TextMeshProUGUI cloudSyncText;
        private TextMeshProUGUI raidStatsText;
        private TextMeshProUGUI feedbackText;

        private bool uiBuilt;

        public bool IsOpen => profileOverlay != null && profileOverlay.activeSelf;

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
            UnsubscribeEvents();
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
            SubscribeEvents();

            if (profileOverlay != null)
            {
                profileOverlay.SetActive(true);
                profileOverlay.transform.SetAsLastSibling();
                if (feedbackText != null) feedbackText.text = string.Empty;
                AudioManager.Instance?.PlayUISFX(AudioId.UI_Popup_Open);
                Refresh();
            }
        }

        public void Close()
        {
            if (profileOverlay != null && profileOverlay.activeSelf)
            {
                profileOverlay.SetActive(false);
                AudioManager.Instance?.PlayUISFX(AudioId.UI_Popup_Close);
            }
        }

        public void Refresh()
        {
            PlayerProfile profile = AuthenticationManager.Instance?.ActiveProfile;
            PlayerDataModel data = PlayerDatabaseManager.Instance?.CurrentData;

            if (profile == null)
            {
                if (playerNameText != null) playerNameText.text = "Not Signed In";
                if (playerIdText != null) playerIdText.text = "Player ID: —";
                if (accountStatusText != null) accountStatusText.text = "Status: Not Signed In";
                return;
            }

            // 1. Avatar
            int avIdx = Mathf.Abs(profile.avatarId) % AvatarTitles.Length;
            if (avatarBgImage != null) avatarBgImage.color = AvatarColors[avIdx];
            if (avatarInitialsText != null)
            {
                string initials = !string.IsNullOrWhiteSpace(profile.playerName)
                    ? profile.playerName.Substring(0, Mathf.Min(2, profile.playerName.Length)).ToUpperInvariant()
                    : "DK";
                avatarInitialsText.text = initials;
            }
            if (avatarTitleText != null) avatarTitleText.text = AvatarTitles[avIdx];

            // 2. Player Name
            if (playerNameText != null) playerNameText.text = profile.playerName;

            // 3. Level & EXP
            int level = DungeonProgressionManager.Instance != null
                ? DungeonProgressionManager.Instance.CurrentLevel
                : (data?.progressionData != null ? data.progressionData.playerLevel : profile.playerLevel);
            int exp = DungeonProgressionManager.Instance != null
                ? DungeonProgressionManager.Instance.CurrentExp
                : (data?.progressionData != null ? data.progressionData.exp : profile.playerExp);
            int reqExp = DungeonProgressionManager.Instance != null
                ? DungeonProgressionManager.Instance.GetRequiredExpForLevel(level)
                : GetFallbackRequiredExp(level);

            if (levelExpText != null)
            {
                levelExpText.text = reqExp > 0
                    ? $"Level {level}   •   EXP: {exp:N0} / {reqExp:N0}"
                    : $"Level {level} (MAX)   •   EXP: MAX";
            }
            if (expFillBar != null)
            {
                float ratio = reqExp > 0 ? Mathf.Clamp01((float)exp / reqExp) : 1f;
                expFillBar.rectTransform.anchorMax = new Vector2(ratio, 1f);
            }

            // 4. Player ID
            if (playerIdText != null)
            {
                playerIdText.text = $"<b>Player ID:</b> {profile.playerId}";
            }

            // 5. Guest / Google Account Status
            if (accountStatusText != null)
            {
                string statusBadge = profile.IsGoogleLinked
                    ? "<color=#66F088>GOOGLE ACCOUNT (LINKED)</color>"
                    : "<color=#FFDC6E>GUEST ACCOUNT (NOT LINKED)</color>";
                accountStatusText.text = $"<b>Account Status:</b> {statusBadge}";
            }

            // 6. Gold / Crystal / Soul
            int gold = CurrencyManager.Instance != null
                ? CurrencyManager.Instance.Gold
                : (data?.currencyData != null ? data.currencyData.gold : 0);
            int soul = CurrencyManager.Instance != null
                ? CurrencyManager.Instance.Soul
                : (data?.currencyData != null ? data.currencyData.soul : 0);
            int crystal = CrystalManager.Instance != null
                ? CrystalManager.Instance.CrystalBalance
                : (data?.currencyData != null ? data.currencyData.crystalBalance : profile.crystalBalance);

            if (currencyText != null)
            {
                currencyText.text =
                    $"<color=#FFD76A>Gold: {gold:N0}</color>   •   " +
                    $"<color=#C47CFF>Crystal: {crystal:N0}</color>   •   " +
                    $"<color=#7CE8FF>Soul: {soul:N0}</color>";
            }

            // 7. Cloud Sync Status
            if (cloudSyncText != null)
            {
                DataSyncState state = PlayerDatabaseManager.Instance != null
                    ? PlayerDatabaseManager.Instance.SyncState
                    : DataSyncState.Idle;
                long rev = data != null ? data.revision : 1;
                string colorHex = state == DataSyncState.Synced ? "#66F088"
                    : (state == DataSyncState.Error || state == DataSyncState.Conflict ? "#FF7777" : "#FFDC6E");
                cloudSyncText.text = $"<b>Cloud Sync:</b> <color={colorHex}>{state}</color> (Rev {rev})";
            }

            // 8. Total Raid, Victory / Defeat
            int totalRaids = DungeonProgressionManager.Instance != null
                ? DungeonProgressionManager.Instance.TotalRaids
                : (data?.statisticsData != null ? data.statisticsData.totalRaids : 0);
            int victories = DungeonProgressionManager.Instance != null
                ? DungeonProgressionManager.Instance.TotalVictories
                : (data?.statisticsData != null ? data.statisticsData.totalVictories : 0);
            int defeats = DungeonProgressionManager.Instance != null
                ? DungeonProgressionManager.Instance.TotalDefeats
                : (data?.statisticsData != null ? data.statisticsData.totalDefeats : 0);
            int winRate = totalRaids > 0 ? Mathf.RoundToInt((float)victories / totalRaids * 100f) : 0;

            if (raidStatsText != null)
            {
                raidStatsText.text =
                    $"<b>Total Raids:</b> {totalRaids:N0}   •   <b>Win Rate:</b> {winRate}%\n" +
                    $"<color=#66F088><b>Victory:</b> {victories:N0}</color>   |   <color=#FF7777><b>Defeat:</b> {defeats:N0}</color>";
            }
        }

        private async void OnCycleAvatarClicked()
        {
            PlayerProfile profile = AuthenticationManager.Instance?.ActiveProfile;
            if (profile == null || PlayerDatabaseManager.Instance == null) return;

            int nextAvatar = (Mathf.Abs(profile.avatarId) + 1) % AvatarTitles.Length;
            SetFeedback("Updating avatar...");
            var res = await PlayerDatabaseManager.Instance.UpdatePlayerAvatarAsync(nextAvatar);
            SetFeedback(res.Success
                ? $"<color=#66F088>Avatar updated ({AvatarTitles[nextAvatar]}).</color>"
                : $"<color=#FF7777>{res.Message}</color>");
            Refresh();
        }

        private void OnCopyPlayerIdClicked()
        {
            string pid = AuthenticationManager.Instance?.PlayerId ?? string.Empty;
            if (string.IsNullOrEmpty(pid)) return;
            GUIUtility.systemCopyBuffer = pid;
            SetFeedback("<color=#66F088>Player ID copied to clipboard.</color>");
        }

        private void OnOpenAccountSettingsClicked()
        {
            Close();
            AccountSettingsUI.Instance?.Open(safeAreaRoot);
        }

        private void SetFeedback(string message)
        {
            if (feedbackText != null) feedbackText.text = message;
        }

        private void SubscribeEvents()
        {
            if (AuthenticationManager.Instance != null)
            {
                AuthenticationManager.Instance.OnProfileUpdated -= HandleProfileUpdated;
                AuthenticationManager.Instance.OnProfileUpdated += HandleProfileUpdated;
            }
            if (PlayerDatabaseManager.Instance != null)
            {
                PlayerDatabaseManager.Instance.OnSyncStateChanged -= HandleSyncChanged;
                PlayerDatabaseManager.Instance.OnSyncStateChanged += HandleSyncChanged;
            }
            if (CrystalManager.Instance != null)
            {
                CrystalManager.Instance.OnCrystalBalanceChanged -= HandleCrystalChanged;
                CrystalManager.Instance.OnCrystalBalanceChanged += HandleCrystalChanged;
            }
        }

        private void UnsubscribeEvents()
        {
            if (AuthenticationManager.Instance != null)
                AuthenticationManager.Instance.OnProfileUpdated -= HandleProfileUpdated;
            if (PlayerDatabaseManager.Instance != null)
                PlayerDatabaseManager.Instance.OnSyncStateChanged -= HandleSyncChanged;
            if (CrystalManager.Instance != null)
                CrystalManager.Instance.OnCrystalBalanceChanged -= HandleCrystalChanged;
        }

        private void HandleProfileUpdated(PlayerProfile _) { if (IsOpen) Refresh(); }
        private void HandleSyncChanged(DataSyncState _, string __) { if (IsOpen) Refresh(); }
        private void HandleCrystalChanged(int _) { if (IsOpen) Refresh(); }

        private void EnsureSafeArea()
        {
            if (safeAreaRoot == null)
            {
                GameObject safeObj = GameObject.Find("SafeAreaRoot");
                if (safeObj != null) safeAreaRoot = safeObj.GetComponent<RectTransform>();
            }
        }

        private static int GetFallbackRequiredExp(int level)
        {
            int[] table = { 100, 250, 450, 700, 1050, 1500, 2100, 2850, 3800, 0 };
            if (level < 1) return table[0];
            if (level >= table.Length) return 0;
            return table[level - 1];
        }

        private void BuildUI()
        {
            if (safeAreaRoot == null || uiBuilt) return;
            uiBuilt = true;

            var theme = UIThemeManager.Theme;
            var assets = UIThemeManager.Assets;

            GameObject ov = new GameObject("PlayerProfileOverlay", typeof(RectTransform), typeof(Image));
            ov.transform.SetParent(safeAreaRoot, false);
            UIStyleHelper.Stretch(ov, 0f, 0f, 0f, 0f);
            ov.GetComponent<Image>().color = new Color(0.03f, 0.03f, 0.08f, 0.96f);
            profileOverlay = ov;

            GameObject card = new GameObject("PlayerProfileCard", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(ov.transform, false);
            RectTransform cRt = card.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.05f, 0.06f);
            cRt.anchorMax = new Vector2(0.95f, 0.94f);
            cRt.offsetMin = Vector2.zero;
            cRt.offsetMax = Vector2.zero;
            UIStyleHelper.ApplyGothicPanel(card.GetComponent<Image>());

            GameObject content = new GameObject("ProfileContent", typeof(RectTransform), typeof(VerticalLayoutGroup));
            content.transform.SetParent(card.transform, false);
            UIStyleHelper.Stretch(content, 36f, 32f, 36f, 52f);
            VerticalLayoutGroup vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Header Title
            GameObject titleObj = new GameObject("Title", typeof(RectTransform), typeof(LayoutElement));
            titleObj.transform.SetParent(content.transform, false);
            titleObj.GetComponent<LayoutElement>().preferredHeight = 46f;
            UIStyleHelper.CreateTmp(titleObj.transform, "Txt", "PLAYER PROFILE", 32, theme.primaryText);

            // Avatar + Name Row
            GameObject topRow = new GameObject("AvatarNameRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            topRow.transform.SetParent(content.transform, false);
            topRow.GetComponent<LayoutElement>().preferredHeight = 118f;
            HorizontalLayoutGroup topHlg = topRow.GetComponent<HorizontalLayoutGroup>();
            topHlg.spacing = 16f;
            topHlg.childAlignment = TextAnchor.MiddleLeft;
            topHlg.childControlWidth = false;
            topHlg.childControlHeight = false;

            // Avatar Button (Tap to cycle avatar)
            GameObject avObj = new GameObject("AvatarButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            avObj.transform.SetParent(topRow.transform, false);
            RectTransform avRt = avObj.GetComponent<RectTransform>();
            avRt.sizeDelta = new Vector2(108f, 108f);
            avObj.GetComponent<LayoutElement>().preferredWidth = 108f;
            avObj.GetComponent<LayoutElement>().preferredHeight = 108f;
            avatarBgImage = avObj.GetComponent<Image>();
            avatarBgImage.color = AvatarColors[0];
            Button avBtn = avObj.GetComponent<Button>();
            avBtn.targetGraphic = avatarBgImage;
            avBtn.onClick.AddListener(OnCycleAvatarClicked);

            avatarInitialsText = UIStyleHelper.CreateTmp(avObj.transform, "Initials", "DK", 36, Color.white);

            // Name & Avatar Title Column
            GameObject nameCol = new GameObject("NameCol", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            nameCol.transform.SetParent(topRow.transform, false);
            LayoutElement nameLe = nameCol.GetComponent<LayoutElement>();
            nameLe.flexibleWidth = 1f;
            nameLe.preferredWidth = 520f;
            nameLe.preferredHeight = 108f;
            VerticalLayoutGroup nVlg = nameCol.GetComponent<VerticalLayoutGroup>();
            nVlg.spacing = 6f;
            nVlg.childControlWidth = true;
            nVlg.childControlHeight = true;
            nVlg.childForceExpandWidth = true;
            nVlg.childForceExpandHeight = false;

            GameObject pNameObj = new GameObject("PlayerName", typeof(RectTransform), typeof(LayoutElement));
            pNameObj.transform.SetParent(nameCol.transform, false);
            pNameObj.GetComponent<LayoutElement>().preferredHeight = 42f;
            playerNameText = UIStyleHelper.CreateTmp(pNameObj.transform, "Txt", "Dungeon Master", 28, theme.primaryText, TextAlignmentOptions.Left);

            GameObject avTitleObj = new GameObject("AvatarTitle", typeof(RectTransform), typeof(LayoutElement));
            avTitleObj.transform.SetParent(nameCol.transform, false);
            avTitleObj.GetComponent<LayoutElement>().preferredHeight = 28f;
            avatarTitleText = UIStyleHelper.CreateTmp(avTitleObj.transform, "Txt", "DARK KEEPER (Tap avatar to change)", 16, theme.mutedText, TextAlignmentOptions.Left, FontStyles.Normal);

            // Level & EXP Bar
            GameObject lvlObj = new GameObject("LevelExp", typeof(RectTransform), typeof(LayoutElement));
            lvlObj.transform.SetParent(content.transform, false);
            lvlObj.GetComponent<LayoutElement>().preferredHeight = 32f;
            levelExpText = UIStyleHelper.CreateTmp(lvlObj.transform, "Txt", "Level 1 • EXP: 0 / 100", 20, theme.normalText);

            GameObject expBarBg = new GameObject("ExpBarBg", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            expBarBg.transform.SetParent(content.transform, false);
            expBarBg.GetComponent<LayoutElement>().preferredHeight = 18f;
            expBarBg.GetComponent<Image>().color = new Color(0.12f, 0.10f, 0.22f, 1f);

            GameObject expFill = new GameObject("ExpFill", typeof(RectTransform), typeof(Image));
            expFill.transform.SetParent(expBarBg.transform, false);
            RectTransform efRt = expFill.GetComponent<RectTransform>();
            efRt.anchorMin = Vector2.zero;
            efRt.anchorMax = new Vector2(0.2f, 1f);
            efRt.offsetMin = Vector2.zero;
            efRt.offsetMax = Vector2.zero;
            expFillBar = expFill.GetComponent<Image>();
            expFillBar.color = theme.premiumCurrency;

            // Account & Sync Info Box
            GameObject infoBox = new GameObject("AccountInfoBox", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            infoBox.transform.SetParent(content.transform, false);
            infoBox.GetComponent<LayoutElement>().preferredHeight = 156f;
            infoBox.GetComponent<Image>().color = new Color(0.08f, 0.07f, 0.16f, 0.94f);
            VerticalLayoutGroup iVlg = infoBox.GetComponent<VerticalLayoutGroup>();
            iVlg.padding = new RectOffset(18, 18, 12, 12);
            iVlg.spacing = 8f;
            iVlg.childControlWidth = true;
            iVlg.childControlHeight = true;
            iVlg.childForceExpandWidth = true;
            iVlg.childForceExpandHeight = false;

            playerIdText = CreateBoxLine(infoBox.transform, "PlayerIdLine", 34f, 17, theme.normalText);
            accountStatusText = CreateBoxLine(infoBox.transform, "AccountStatusLine", 34f, 18, theme.normalText);
            cloudSyncText = CreateBoxLine(infoBox.transform, "CloudSyncLine", 34f, 18, theme.normalText);

            // Currencies Box (Gold / Crystal / Soul)
            GameObject curBox = new GameObject("CurrencyBox", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            curBox.transform.SetParent(content.transform, false);
            curBox.GetComponent<LayoutElement>().preferredHeight = 58f;
            curBox.GetComponent<Image>().color = new Color(0.10f, 0.08f, 0.20f, 0.94f);
            currencyText = UIStyleHelper.CreateTmp(curBox.transform, "Txt", "Gold: 0 • Crystal: 0 • Soul: 0", 20, theme.normalText);

            // Raid Statistics Box (Total Raid / Victory / Defeat)
            GameObject statBox = new GameObject("StatsBox", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            statBox.transform.SetParent(content.transform, false);
            statBox.GetComponent<LayoutElement>().preferredHeight = 96f;
            statBox.GetComponent<Image>().color = new Color(0.08f, 0.07f, 0.16f, 0.94f);
            raidStatsText = UIStyleHelper.CreateTmp(statBox.transform, "Txt", "Total Raids: 0\nVictory: 0 | Defeat: 0", 20, theme.normalText);

            // Feedback Line
            GameObject fbObj = new GameObject("Feedback", typeof(RectTransform), typeof(LayoutElement));
            fbObj.transform.SetParent(content.transform, false);
            fbObj.GetComponent<LayoutElement>().preferredHeight = 32f;
            feedbackText = UIStyleHelper.CreateTmp(fbObj.transform, "Txt", "", 16, theme.normalText);

            // Action Buttons Row (Copy ID + Account Settings)
            GameObject btnRow = new GameObject("ActionRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            btnRow.transform.SetParent(content.transform, false);
            btnRow.GetComponent<LayoutElement>().preferredHeight = 66f;
            HorizontalLayoutGroup bHlg = btnRow.GetComponent<HorizontalLayoutGroup>();
            bHlg.spacing = 10f;
            bHlg.childControlWidth = true;
            bHlg.childControlHeight = true;
            bHlg.childForceExpandWidth = true;

            UIStyleHelper.CreateThemedButton(btnRow.transform, "CopyIdBtn", "COPY PLAYER ID", theme.secondaryButton, 62f, OnCopyPlayerIdClicked);
            UIStyleHelper.CreateThemedButton(btnRow.transform, "AccountSettingsBtn", "ACCOUNT SETTINGS", theme.primaryButton, 62f, OnOpenAccountSettingsClicked);

            // Back Button
            GameObject backRow = new GameObject("BackRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            backRow.transform.SetParent(content.transform, false);
            backRow.GetComponent<LayoutElement>().preferredHeight = 82f;
            HorizontalLayoutGroup backHlg = backRow.GetComponent<HorizontalLayoutGroup>();
            backHlg.childAlignment = TextAnchor.MiddleCenter;
            backHlg.childControlWidth = false;
            backHlg.childControlHeight = false;

            Button backBtn = UIStyleHelper.CreateThemedButton(backRow.transform, "CloseProfileBtn", "BACK",
                theme.secondaryButton, 76f, Close, assets != null ? assets.buttonBack : null);
            backBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(210f, 76f);

            profileOverlay.SetActive(false);
        }

        private static TextMeshProUGUI CreateBoxLine(Transform parent, string name, float height, int fontSize, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().preferredHeight = height;
            TextMeshProUGUI tmp = UIStyleHelper.CreateTmp(go.transform, "Txt", "", fontSize, color, TextAlignmentOptions.Left, FontStyles.Normal);
            tmp.textWrappingMode = TextWrappingModes.Normal;
            return tmp;
        }
    }
}
