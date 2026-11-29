using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DreamDungeon
{
    /// <summary>
    /// Decoupled In-game Notification Banner + Notification History Inbox UI (DontDestroyOnLoad).
    /// Subscribes to NotificationManager events, supports Safe Area on mobile,
    /// displays category icons, timestamps, Read/Unread states, unread badge, Close button,
    /// and tap-to-open navigation to the related game screen.
    /// </summary>
    public sealed class NotificationUI : MonoBehaviour
    {
        public static NotificationUI Instance { get; private set; }

        private const float BannerDisplaySeconds = 4.2f;

        private RectTransform safeAreaRoot;

        // Top In-game Banner
        private GameObject bannerRoot;
        private Image bannerAccentStrip;
        private Image bannerIcon;
        private TextMeshProUGUI bannerTitleText;
        private TextMeshProUGUI bannerMessageText;
        private TextMeshProUGUI bannerTimeText;
        private readonly Queue<NotificationEntry> bannerQueue = new Queue<NotificationEntry>();
        private NotificationEntry activeBannerEntry;
        private float bannerTimer;

        // Bell Button + Unread Badge (shown in MainMenu)
        private GameObject bellButtonRoot;
        private GameObject unreadBadgeRoot;
        private TextMeshProUGUI unreadBadgeText;

        // Notification History Modal
        private GameObject historyOverlay;
        private TextMeshProUGUI historyHeaderText;
        private Transform historyListContent;

        private bool uiBuilt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoEnsureUI()
        {
            EnsureInstance();
        }

        public static NotificationUI EnsureInstance()
        {
            if (Instance != null) return Instance;
            NotificationUI existing = FindAnyObjectByType<NotificationUI>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }
            GameObject go = new GameObject("NotificationUI");
            return go.AddComponent<NotificationUI>();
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

            BuildOverlayCanvas();
            SubscribeEvents();
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void Start()
        {
            UpdateBellVisibility(SceneManager.GetActiveScene().name);
            RefreshUnreadBadge(NotificationManager.EnsureInstance().UnreadCount);
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            UnsubscribeEvents();
            if (Instance == this) Instance = null;
        }

        private bool isMainMenuScene;
        private SelectGameModeUI cachedSelectModeUi;
        private MonsterCollectionUI cachedMonsterCollectionUi;

        private void Update()
        {
            if (isMainMenuScene && bellButtonRoot != null)
            {
                bool blockedByOverlay =
                    (historyOverlay != null && historyOverlay.activeSelf) ||
                    (AccountSettingsUI.Instance != null && AccountSettingsUI.Instance.IsOpen) ||
                    (PlayerProfileUI.Instance != null && PlayerProfileUI.Instance.IsOpen) ||
                    (AccountUIManager.Instance != null && (AccountUIManager.Instance.IsLoginOverlayOpen || AccountUIManager.Instance.IsCrystalShopOpen)) ||
                    (cachedSelectModeUi != null && cachedSelectModeUi.IsOpen) ||
                    (cachedMonsterCollectionUi != null && cachedMonsterCollectionUi.IsOpen);

                bool shouldShow = !blockedByOverlay;
                if (bellButtonRoot.activeSelf != shouldShow)
                {
                    bellButtonRoot.SetActive(shouldShow);
                }
            }

            if (activeBannerEntry != null)
            {
                bannerTimer -= Time.unscaledDeltaTime;
                if (bannerTimer <= 0f)
                {
                    DismissActiveBanner(playCloseSfx: false);
                }
            }
            else if (bannerQueue.Count > 0)
            {
                ShowNextBanner(bannerQueue.Dequeue());
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            UpdateBellVisibility(scene.name);
            if (historyOverlay != null && historyOverlay.activeSelf)
            {
                historyOverlay.SetActive(false);
            }
        }

        private void UpdateBellVisibility(string sceneName)
        {
            isMainMenuScene = string.Equals(sceneName, "MainMenu", StringComparison.OrdinalIgnoreCase);
            cachedSelectModeUi = isMainMenuScene ? FindAnyObjectByType<SelectGameModeUI>() : null;
            cachedMonsterCollectionUi = isMainMenuScene ? FindAnyObjectByType<MonsterCollectionUI>() : null;
            if (bellButtonRoot == null) return;
            bellButtonRoot.SetActive(isMainMenuScene);
        }

        private void SubscribeEvents()
        {
            NotificationManager mgr = NotificationManager.EnsureInstance();
            mgr.OnNotificationReceived -= HandleNotificationReceived;
            mgr.OnNotificationReceived += HandleNotificationReceived;
            mgr.OnUnreadCountChanged -= RefreshUnreadBadge;
            mgr.OnUnreadCountChanged += RefreshUnreadBadge;
            mgr.OnNotificationHistoryChanged -= HandleHistoryChanged;
            mgr.OnNotificationHistoryChanged += HandleHistoryChanged;
        }

        private void UnsubscribeEvents()
        {
            if (NotificationManager.Instance != null)
            {
                NotificationManager.Instance.OnNotificationReceived -= HandleNotificationReceived;
                NotificationManager.Instance.OnUnreadCountChanged -= RefreshUnreadBadge;
                NotificationManager.Instance.OnNotificationHistoryChanged -= HandleHistoryChanged;
            }
        }

        private void HandleNotificationReceived(NotificationEntry entry)
        {
            if (entry == null) return;
            bannerQueue.Enqueue(entry);
            RefreshUnreadBadge(NotificationManager.EnsureInstance().UnreadCount);
            if (historyOverlay != null && historyOverlay.activeSelf)
            {
                RebuildHistoryList();
            }
        }

        private void HandleHistoryChanged()
        {
            if (historyOverlay != null && historyOverlay.activeSelf)
            {
                RebuildHistoryList();
            }
        }

        public void OpenHistory()
        {
            if (!uiBuilt) BuildOverlayCanvas();
            if (historyOverlay == null) return;
            historyOverlay.SetActive(true);
            historyOverlay.transform.SetAsLastSibling();
            AudioManager.Instance?.PlayUISFX(AudioId.UI_Popup_Open);
            RebuildHistoryList();
        }

        public void CloseHistory()
        {
            if (historyOverlay != null && historyOverlay.activeSelf)
            {
                historyOverlay.SetActive(false);
                AudioManager.Instance?.PlayUISFX(AudioId.UI_Popup_Close);
            }
        }

        private void ShowNextBanner(NotificationEntry entry)
        {
            if (entry == null || bannerRoot == null) return;
            activeBannerEntry = entry;
            bannerTimer = BannerDisplaySeconds;

            if (bannerAccentStrip != null) bannerAccentStrip.color = GetCategoryColor(entry.category);
            if (bannerIcon != null)
            {
                Sprite s = GetCategorySprite(entry.category);
                bannerIcon.sprite = s;
                bannerIcon.color = s != null ? Color.white : GetCategoryColor(entry.category);
                bannerIcon.preserveAspect = true;
            }
            if (bannerTitleText != null) bannerTitleText.text = entry.title;
            if (bannerMessageText != null) bannerMessageText.text = entry.message;
            if (bannerTimeText != null) bannerTimeText.text = FormatShortTime(entry.createdAtUtc);

            bannerRoot.SetActive(true);
            bannerRoot.transform.SetAsLastSibling();
            AudioManager.Instance?.PlayUISFX(AudioId.UI_Popup_Open, 0.75f);
        }

        private void DismissActiveBanner(bool playCloseSfx)
        {
            activeBannerEntry = null;
            bannerTimer = 0f;
            if (bannerRoot != null) bannerRoot.SetActive(false);
            if (playCloseSfx) AudioManager.Instance?.PlayUISFX(AudioId.UI_Popup_Close, 0.7f);
        }

        private void OnBannerClicked()
        {
            if (activeBannerEntry == null) return;
            NotificationEntry tapped = activeBannerEntry;
            DismissActiveBanner(playCloseSfx: false);
            AudioManager.Instance?.PlayUISFX(AudioId.UI_Button_Click);
            NotificationManager.EnsureInstance().HandleNotificationTapped(tapped);
        }

        private void RefreshUnreadBadge(int unreadCount)
        {
            if (unreadBadgeRoot != null) unreadBadgeRoot.SetActive(unreadCount > 0);
            if (unreadBadgeText != null) unreadBadgeText.text = unreadCount > 99 ? "99+" : unreadCount.ToString();
            if (historyHeaderText != null)
            {
                historyHeaderText.text = unreadCount > 0 ? $"NOTIFICATIONS ({unreadCount} UNREAD)" : "NOTIFICATIONS";
            }
        }

        private void RebuildHistoryList()
        {
            if (historyListContent == null) return;
            for (int i = historyListContent.childCount - 1; i >= 0; i--)
            {
                Destroy(historyListContent.GetChild(i).gameObject);
            }

            var mgr = NotificationManager.EnsureInstance();
            RefreshUnreadBadge(mgr.UnreadCount);

            var items = mgr.History;
            var theme = UIThemeManager.Theme;
            if (items == null || items.Count == 0)
            {
                GameObject emptyObj = new GameObject("EmptyHistory", typeof(RectTransform), typeof(LayoutElement));
                emptyObj.transform.SetParent(historyListContent, false);
                emptyObj.GetComponent<LayoutElement>().preferredHeight = 120f;
                UIStyleHelper.CreateTmp(emptyObj.transform, "Txt", "No notifications yet.", 20, theme.mutedText, TextAlignmentOptions.Center, FontStyles.Normal);
                return;
            }

            for (int i = 0; i < items.Count; i++)
            {
                NotificationEntry entry = items[i];
                if (entry == null) continue;
                CreateHistoryRow(historyListContent, entry, theme);
            }
        }

        private void CreateHistoryRow(Transform parent, NotificationEntry entry, DreamDungeonUITheme theme)
        {
            GameObject row = new GameObject($"Notif_{entry.id}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            row.transform.SetParent(parent, false);
            LayoutElement le = row.GetComponent<LayoutElement>();
            le.minHeight = 114f;
            le.preferredHeight = 114f;

            Image bg = row.GetComponent<Image>();
            bg.color = entry.isRead
                ? new Color(0.08f, 0.07f, 0.14f, 0.90f)
                : new Color(0.14f, 0.10f, 0.26f, 0.98f);

            Button btn = row.GetComponent<Button>();
            btn.targetGraphic = bg;
            NotificationEntry captured = entry;
            btn.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlayUISFX(AudioId.UI_Button_Click);
                NotificationManager.EnsureInstance().HandleNotificationTapped(captured);
                if (captured.targetScreen != NotificationTargetScreen.None)
                {
                    CloseHistory();
                }
                else
                {
                    RebuildHistoryList();
                }
            });

            // Left category accent bar
            GameObject strip = new GameObject("Accent", typeof(RectTransform), typeof(Image));
            strip.transform.SetParent(row.transform, false);
            RectTransform sRt = strip.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(0f, 1f);
            sRt.pivot = new Vector2(0f, 0.5f);
            sRt.sizeDelta = new Vector2(8f, 0f);
            strip.GetComponent<Image>().color = entry.isRead ? theme.mutedText : GetCategoryColor(entry.category);

            // Icon
            GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(row.transform, false);
            RectTransform iRt = iconObj.GetComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0.03f, 0.20f);
            iRt.anchorMax = new Vector2(0.14f, 0.80f);
            iRt.offsetMin = Vector2.zero;
            iRt.offsetMax = Vector2.zero;
            Image iconImg = iconObj.GetComponent<Image>();
            Sprite s = GetCategorySprite(entry.category);
            iconImg.sprite = s;
            iconImg.color = s != null ? Color.white : GetCategoryColor(entry.category);
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            // Title + Unread tag
            string unreadPrefix = entry.isRead ? "" : "<color=#FFD966>[NEW] </color>";
            GameObject titleObj = new GameObject("Title", typeof(RectTransform));
            titleObj.transform.SetParent(row.transform, false);
            RectTransform tRt = titleObj.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0.16f, 0.58f);
            tRt.anchorMax = new Vector2(0.76f, 0.92f);
            tRt.offsetMin = Vector2.zero;
            tRt.offsetMax = Vector2.zero;
            TextMeshProUGUI tTmp = UIStyleHelper.CreateTmp(titleObj.transform, "Txt", $"{unreadPrefix}{entry.title}", 20, entry.isRead ? theme.mutedText : theme.primaryText, TextAlignmentOptions.Left);
            tTmp.textWrappingMode = TextWrappingModes.NoWrap;

            // Timestamp
            GameObject timeObj = new GameObject("Time", typeof(RectTransform));
            timeObj.transform.SetParent(row.transform, false);
            RectTransform tmRt = timeObj.GetComponent<RectTransform>();
            tmRt.anchorMin = new Vector2(0.76f, 0.58f);
            tmRt.anchorMax = new Vector2(0.97f, 0.92f);
            tmRt.offsetMin = Vector2.zero;
            tmRt.offsetMax = Vector2.zero;
            TextMeshProUGUI tmTmp = UIStyleHelper.CreateTmp(timeObj.transform, "Txt", FormatFullTime(entry.createdAtUtc), 14, theme.mutedText, TextAlignmentOptions.Right, FontStyles.Normal);
            tmTmp.textWrappingMode = TextWrappingModes.NoWrap;

            // Message
            GameObject msgObj = new GameObject("Message", typeof(RectTransform));
            msgObj.transform.SetParent(row.transform, false);
            RectTransform mRt = msgObj.GetComponent<RectTransform>();
            mRt.anchorMin = new Vector2(0.16f, 0.08f);
            mRt.anchorMax = new Vector2(0.97f, 0.58f);
            mRt.offsetMin = Vector2.zero;
            mRt.offsetMax = Vector2.zero;
            TextMeshProUGUI mTmp = UIStyleHelper.CreateTmp(msgObj.transform, "Txt", entry.message, 17, entry.isRead ? theme.mutedText : theme.normalText, TextAlignmentOptions.TopLeft, FontStyles.Normal);
            mTmp.textWrappingMode = TextWrappingModes.Normal;
        }

        private void BuildOverlayCanvas()
        {
            if (uiBuilt) return;
            uiBuilt = true;

            var theme = UIThemeManager.Theme;
            var assets = UIThemeManager.Assets;

            GameObject canvasObj = new GameObject("NotificationOverlayCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObj.transform.SetParent(transform, false);

            Canvas canvas = canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 600;

            CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            // Unique SafeArea name so it never collides with scene SafeAreaRoot
            GameObject safeObj = new GameObject("NotificationSafeAreaRoot", typeof(RectTransform), typeof(SafeAreaController));
            safeObj.transform.SetParent(canvasObj.transform, false);
            UIStyleHelper.Stretch(safeObj, 0f, 0f, 0f, 0f);
            safeAreaRoot = safeObj.GetComponent<RectTransform>();

            BuildBellButton(safeAreaRoot, theme, assets);
            BuildToastBanner(safeAreaRoot, theme);
            BuildHistoryModal(safeAreaRoot, theme, assets);
        }

        private void BuildBellButton(Transform parent, DreamDungeonUITheme theme, DreamDungeonUIAssetDatabase assets)
        {
            bellButtonRoot = new GameObject("NotificationBellButton", typeof(RectTransform), typeof(Image), typeof(Button));
            bellButtonRoot.transform.SetParent(parent, false);
            RectTransform rt = bellButtonRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-24f, -84f);
            rt.sizeDelta = new Vector2(78f, 78f);

            Image bg = bellButtonRoot.GetComponent<Image>();
            bg.color = new Color(0.14f, 0.10f, 0.28f, 0.94f);
            Button btn = bellButtonRoot.GetComponent<Button>();
            btn.targetGraphic = bg;
            UIStyleHelper.ApplyButtonStates(btn, new Color(0.18f, 0.12f, 0.34f, 1f));
            btn.onClick.AddListener(OpenHistory);

            GameObject iconObj = new GameObject("BellIcon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(bellButtonRoot.transform, false);
            UIStyleHelper.Stretch(iconObj, 14f, 14f, 14f, 14f);
            Image iconImg = iconObj.GetComponent<Image>();
            if (assets != null && assets.iconBell != null)
            {
                iconImg.sprite = assets.iconBell;
                iconImg.preserveAspect = true;
                iconImg.color = theme.primaryText;
            }
            else
            {
                iconImg.color = Color.clear;
                UIStyleHelper.CreateTmp(bellButtonRoot.transform, "Fallback", "!", 30, theme.primaryText);
            }
            iconImg.raycastTarget = false;

            // Unread Count Badge
            unreadBadgeRoot = new GameObject("UnreadBadge", typeof(RectTransform), typeof(Image));
            unreadBadgeRoot.transform.SetParent(bellButtonRoot.transform, false);
            RectTransform bRt = unreadBadgeRoot.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(1f, 1f);
            bRt.anchorMax = new Vector2(1f, 1f);
            bRt.pivot = new Vector2(0.5f, 0.5f);
            bRt.anchoredPosition = new Vector2(-6f, -6f);
            bRt.sizeDelta = new Vector2(34f, 34f);
            unreadBadgeRoot.GetComponent<Image>().color = new Color(0.86f, 0.18f, 0.22f, 1f);
            unreadBadgeText = UIStyleHelper.CreateTmp(unreadBadgeRoot.transform, "Txt", "0", 16, Color.white);
            unreadBadgeText.textWrappingMode = TextWrappingModes.NoWrap;
            unreadBadgeRoot.SetActive(false);
        }

        private void BuildToastBanner(Transform parent, DreamDungeonUITheme theme)
        {
            bannerRoot = new GameObject("InGameNotificationBanner", typeof(RectTransform), typeof(Image), typeof(Button));
            bannerRoot.transform.SetParent(parent, false);
            RectTransform rt = bannerRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.04f, 1f);
            rt.anchorMax = new Vector2(0.96f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -18f);
            rt.sizeDelta = new Vector2(0f, 124f);

            Image bg = bannerRoot.GetComponent<Image>();
            bg.color = new Color(0.08f, 0.06f, 0.18f, 0.97f);
            Button bannerBtn = bannerRoot.GetComponent<Button>();
            bannerBtn.targetGraphic = bg;
            bannerBtn.onClick.AddListener(OnBannerClicked);

            // Accent Strip
            GameObject strip = new GameObject("AccentStrip", typeof(RectTransform), typeof(Image));
            strip.transform.SetParent(bannerRoot.transform, false);
            RectTransform sRt = strip.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(0f, 1f);
            sRt.pivot = new Vector2(0f, 0.5f);
            sRt.sizeDelta = new Vector2(10f, 0f);
            bannerAccentStrip = strip.GetComponent<Image>();
            bannerAccentStrip.color = theme.primaryText;
            bannerAccentStrip.raycastTarget = false;

            // Icon
            GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(bannerRoot.transform, false);
            RectTransform iRt = iconObj.GetComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0.03f, 0.18f);
            iRt.anchorMax = new Vector2(0.14f, 0.82f);
            iRt.offsetMin = Vector2.zero;
            iRt.offsetMax = Vector2.zero;
            bannerIcon = iconObj.GetComponent<Image>();
            bannerIcon.raycastTarget = false;

            // Title
            GameObject tObj = new GameObject("Title", typeof(RectTransform));
            tObj.transform.SetParent(bannerRoot.transform, false);
            RectTransform tRt = tObj.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0.16f, 0.56f);
            tRt.anchorMax = new Vector2(0.76f, 0.90f);
            tRt.offsetMin = Vector2.zero;
            tRt.offsetMax = Vector2.zero;
            bannerTitleText = UIStyleHelper.CreateTmp(tObj.transform, "Txt", "Notification", 22, theme.primaryText, TextAlignmentOptions.Left);
            bannerTitleText.textWrappingMode = TextWrappingModes.NoWrap;

            // Time
            GameObject tmObj = new GameObject("Time", typeof(RectTransform));
            tmObj.transform.SetParent(bannerRoot.transform, false);
            RectTransform tmRt = tmObj.GetComponent<RectTransform>();
            tmRt.anchorMin = new Vector2(0.76f, 0.56f);
            tmRt.anchorMax = new Vector2(0.88f, 0.90f);
            tmRt.offsetMin = Vector2.zero;
            tmRt.offsetMax = Vector2.zero;
            bannerTimeText = UIStyleHelper.CreateTmp(tmObj.transform, "Txt", "", 15, theme.mutedText, TextAlignmentOptions.Right, FontStyles.Normal);
            bannerTimeText.textWrappingMode = TextWrappingModes.NoWrap;

            // Message
            GameObject mObj = new GameObject("Message", typeof(RectTransform));
            mObj.transform.SetParent(bannerRoot.transform, false);
            RectTransform mRt = mObj.GetComponent<RectTransform>();
            mRt.anchorMin = new Vector2(0.16f, 0.10f);
            mRt.anchorMax = new Vector2(0.88f, 0.56f);
            mRt.offsetMin = Vector2.zero;
            mRt.offsetMax = Vector2.zero;
            bannerMessageText = UIStyleHelper.CreateTmp(mObj.transform, "Txt", "", 17, theme.normalText, TextAlignmentOptions.TopLeft, FontStyles.Normal);
            bannerMessageText.textWrappingMode = TextWrappingModes.Normal;

            // Close Button
            GameObject closeGo = new GameObject("CloseBannerBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            closeGo.transform.SetParent(bannerRoot.transform, false);
            RectTransform cRt = closeGo.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.90f, 0.25f);
            cRt.anchorMax = new Vector2(0.98f, 0.75f);
            cRt.offsetMin = Vector2.zero;
            cRt.offsetMax = Vector2.zero;
            closeGo.GetComponent<Image>().color = new Color(0.45f, 0.14f, 0.18f, 0.92f);
            Button closeBtn = closeGo.GetComponent<Button>();
            closeBtn.targetGraphic = closeGo.GetComponent<Image>();
            closeBtn.onClick.AddListener(() => DismissActiveBanner(playCloseSfx: true));
            UIStyleHelper.CreateTmp(closeGo.transform, "X", "X", 20, Color.white);

            bannerRoot.SetActive(false);
        }

        private void BuildHistoryModal(Transform parent, DreamDungeonUITheme theme, DreamDungeonUIAssetDatabase assets)
        {
            historyOverlay = new GameObject("NotificationHistoryOverlay", typeof(RectTransform), typeof(Image));
            historyOverlay.transform.SetParent(parent, false);
            UIStyleHelper.Stretch(historyOverlay, 0f, 0f, 0f, 0f);
            historyOverlay.GetComponent<Image>().color = new Color(0.02f, 0.02f, 0.06f, 0.90f);

            GameObject card = new GameObject("HistoryCard", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
            card.transform.SetParent(historyOverlay.transform, false);
            RectTransform cRt = card.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.04f, 0.08f);
            cRt.anchorMax = new Vector2(0.96f, 0.92f);
            cRt.offsetMin = Vector2.zero;
            cRt.offsetMax = Vector2.zero;
            card.GetComponent<Image>().color = new Color(0.07f, 0.055f, 0.145f, 0.98f);

            VerticalLayoutGroup vlg = card.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(26, 26, 24, 24);
            vlg.spacing = 14f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Header Title
            GameObject headerObj = new GameObject("Header", typeof(RectTransform), typeof(LayoutElement));
            headerObj.transform.SetParent(card.transform, false);
            headerObj.GetComponent<LayoutElement>().preferredHeight = 46f;
            historyHeaderText = UIStyleHelper.CreateTmp(headerObj.transform, "Txt", "NOTIFICATIONS", 30, theme.primaryText);

            // Scrollable List
            GameObject scrollObj = new GameObject("Scroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(LayoutElement));
            scrollObj.transform.SetParent(card.transform, false);
            scrollObj.GetComponent<LayoutElement>().flexibleHeight = 1f;
            scrollObj.GetComponent<Image>().color = new Color(0.04f, 0.03f, 0.09f, 0.70f);

            GameObject vp = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
            vp.transform.SetParent(scrollObj.transform, false);
            UIStyleHelper.Stretch(vp, 6f, 6f, 6f, 6f);
            vp.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.01f);
            vp.GetComponent<Mask>().showMaskGraphic = false;

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(vp.transform, false);
            RectTransform scRt = content.GetComponent<RectTransform>();
            scRt.anchorMin = new Vector2(0f, 1f);
            scRt.anchorMax = new Vector2(1f, 1f);
            scRt.pivot = new Vector2(0.5f, 1f);
            scRt.offsetMin = Vector2.zero;
            scRt.offsetMax = Vector2.zero;
            VerticalLayoutGroup scVlg = content.GetComponent<VerticalLayoutGroup>();
            scVlg.spacing = 10f;
            scVlg.childControlWidth = true;
            scVlg.childControlHeight = true;
            scVlg.childForceExpandWidth = true;
            scVlg.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect sr = scrollObj.GetComponent<ScrollRect>();
            sr.viewport = vp.GetComponent<RectTransform>();
            sr.content = scRt;
            sr.horizontal = false;
            sr.vertical = true;
            historyListContent = content.transform;

            // Bottom Action Row (Mark All Read + Close)
            GameObject btnRow = new GameObject("FooterButtons", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            btnRow.transform.SetParent(card.transform, false);
            btnRow.GetComponent<LayoutElement>().preferredHeight = 72f;
            HorizontalLayoutGroup bHlg = btnRow.GetComponent<HorizontalLayoutGroup>();
            bHlg.spacing = 14f;
            bHlg.childControlWidth = true;
            bHlg.childControlHeight = true;
            bHlg.childForceExpandWidth = true;

            UIStyleHelper.CreateThemedButton(btnRow.transform, "MarkAllReadBtn", "MARK ALL READ", theme.secondaryButton, 68f, () =>
            {
                NotificationManager.EnsureInstance().MarkAllAsRead();
                RebuildHistoryList();
            });
            UIStyleHelper.CreateThemedButton(btnRow.transform, "CloseHistoryBtn", "CLOSE", theme.primaryButton, 68f, CloseHistory);

            historyOverlay.SetActive(false);
        }

        private static Color GetCategoryColor(NotificationCategory cat)
        {
            return cat switch
            {
                NotificationCategory.AchievementUnlocked => new Color(0.98f, 0.80f, 0.26f, 1f),
                NotificationCategory.RewardReceived => new Color(0.76f, 0.48f, 1.00f, 1f),
                NotificationCategory.NewEventAvailable => new Color(0.24f, 0.78f, 0.48f, 1f),
                NotificationCategory.NewMailboxMessage => new Color(0.32f, 0.68f, 0.98f, 1f),
                _ => new Color(0.95f, 0.56f, 0.24f, 1f)
            };
        }

        private static Sprite GetCategorySprite(NotificationCategory cat)
        {
            var assets = UIThemeManager.Assets;
            if (assets == null) return null;
            return cat switch
            {
                NotificationCategory.AchievementUnlocked => assets.iconCrown ?? assets.iconBell,
                NotificationCategory.RewardReceived => assets.iconGemPurple ?? assets.iconBell,
                NotificationCategory.NewEventAvailable => assets.iconBell,
                NotificationCategory.NewMailboxMessage => assets.decorScroll ?? assets.iconBell,
                _ => assets.iconBell
            };
        }

        private static string FormatShortTime(string isoUtc)
        {
            if (DateTime.TryParse(isoUtc, out DateTime dt))
                return dt.ToLocalTime().ToString("HH:mm");
            return string.Empty;
        }

        private static string FormatFullTime(string isoUtc)
        {
            if (DateTime.TryParse(isoUtc, out DateTime dt))
                return dt.ToLocalTime().ToString("MM/dd HH:mm");
            return string.Empty;
        }
    }
}
