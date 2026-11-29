using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace DreamDungeon
{
    /// <summary>
    /// Controller for ShopScene (Fake IAP / Demo Shop — No Real Payment).
    /// Reuses existing CrystalManager, CurrencyManager, CrystalTransactionManager,
    /// PlayerDatabaseManager, SaveManager, and DreamDungeonUITheme without duplicating any system.
    /// </summary>
    public sealed class ShopSceneController : MonoBehaviour
    {
        private RectTransform safeAreaRoot;

        // Header Currency Displays
        private TextMeshProUGUI crystalBalanceText;
        private TextMeshProUGUI goldBalanceText;
        private TextMeshProUGUI statusBannerText;

        // Package Buy Buttons (disabled during processing to prevent double-click)
        private readonly List<Button> buyButtons = new List<Button>();

        // Purchase History
        private TextMeshProUGUI purchaseHistoryText;

        // Confirmation Popup
        private GameObject confirmPopup;
        private TextMeshProUGUI confirmTitleText;
        private TextMeshProUGUI confirmBodyText;
        private Button confirmButton;
        private Button cancelButton;
        private CrystalProductDefinition pendingProduct;

        // Result Popup
        private GameObject resultPopup;
        private Image resultPopupGraphic;
        private TextMeshProUGUI resultPopupMessageText;

        private bool isSubmitting;

        private void Start()
        {
            EnsureCameraAndEventSystem();
            EnsureExistingManagersPresent();
            safeAreaRoot = EnsureCanvasAndSafeArea();
            BuildShopUI();
            SubscribeEvents();
            RefreshAllDisplays();
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
        }

        private void EnsureExistingManagersPresent()
        {
            // Never create a new Player Session or duplicate CurrencyManager;
            // only ensure CrystalTransactionManager exists if ShopScene is launched directly in Editor.
            if (CrystalTransactionManager.Instance == null)
            {
                if (AuthenticationManager.Instance != null)
                {
                    AuthenticationManager.Instance.EnsureCompanionManagers();
                }
                else
                {
                    gameObject.AddComponent<CrystalTransactionManager>();
                }
            }

            if (CrystalManager.Instance == null)
            {
                if (AuthenticationManager.Instance != null)
                {
                    AuthenticationManager.Instance.EnsureCompanionManagers();
                }
                else
                {
                    gameObject.AddComponent<CrystalManager>();
                }
            }
        }

        private void SubscribeEvents()
        {
            if (CrystalManager.Instance != null)
            {
                CrystalManager.Instance.OnCrystalBalanceChanged -= HandleCrystalBalanceChanged;
                CrystalManager.Instance.OnCrystalBalanceChanged += HandleCrystalBalanceChanged;
            }
            if (CurrencyManager.Instance != null)
            {
                CurrencyManager.Instance.CurrencyChanged -= HandleCurrencyChanged;
                CurrencyManager.Instance.CurrencyChanged += HandleCurrencyChanged;
            }
            if (PlayerDatabaseManager.Instance != null)
            {
                PlayerDatabaseManager.Instance.OnPlayerDataLoaded -= HandlePlayerDataUpdated;
                PlayerDatabaseManager.Instance.OnPlayerDataLoaded += HandlePlayerDataUpdated;
                PlayerDatabaseManager.Instance.OnPlayerDataSaved -= HandlePlayerDataUpdated;
                PlayerDatabaseManager.Instance.OnPlayerDataSaved += HandlePlayerDataUpdated;
            }
        }

        private void UnsubscribeEvents()
        {
            if (CrystalManager.Instance != null)
                CrystalManager.Instance.OnCrystalBalanceChanged -= HandleCrystalBalanceChanged;
            if (CurrencyManager.Instance != null)
                CurrencyManager.Instance.CurrencyChanged -= HandleCurrencyChanged;
            if (PlayerDatabaseManager.Instance != null)
            {
                PlayerDatabaseManager.Instance.OnPlayerDataLoaded -= HandlePlayerDataUpdated;
                PlayerDatabaseManager.Instance.OnPlayerDataSaved -= HandlePlayerDataUpdated;
            }
        }

        private void HandleCrystalBalanceChanged(int _) => RefreshAllDisplays();
        private void HandleCurrencyChanged(int _, int __, int ___) => RefreshAllDisplays();
        private void HandlePlayerDataUpdated(PlayerDataModel _) => RefreshAllDisplays();

        private void OnBackClicked()
        {
            if (isSubmitting) return;
            AudioManager.Instance?.PlayUISFX(AudioId.UI_Button_Click);
            // Return to MainMenu preserving existing Player Session & balances
            SceneLoader.Load("MainMenu");
        }

        private void OnBuyPackageClicked(CrystalProductDefinition product)
        {
            if (product == null || isSubmitting) return;
            if (CrystalTransactionManager.Instance != null && CrystalTransactionManager.Instance.IsProcessingPurchase) return;

            AudioManager.Instance?.PlayUISFX(AudioId.UI_Popup_Open);
            pendingProduct = product;
            if (confirmTitleText != null)
                confirmTitleText.text = "CONFIRM DEMO PURCHASE";
            if (confirmBodyText != null)
            {
                string bonusLine = !string.IsNullOrWhiteSpace(product.bonusLabel)
                    ? $"\n<color=#FFD76A>({product.bonusLabel})</color>"
                    : string.Empty;
                confirmBodyText.text =
                    $"<b>{product.displayName}</b>{bonusLine}\n\n" +
                    $"<color=#C47CFF>+{product.crystalAmount:N0} Crystals</color>   •   <color=#FFD76A>{product.displayPrice}</color>\n\n" +
                    "<color=#AEB3C9>DEMO SHOP: Fake Purchase — No real payment will be charged.</color>";
            }

            if (confirmButton != null) confirmButton.interactable = true;
            if (cancelButton != null) cancelButton.interactable = true;
            if (confirmPopup != null)
            {
                confirmPopup.SetActive(true);
                confirmPopup.transform.SetAsLastSibling();
            }
        }

        private void OnCancelConfirmClicked()
        {
            if (isSubmitting) return;
            AudioManager.Instance?.PlayUISFX(AudioId.UI_Cancel);
            pendingProduct = null;
            if (confirmPopup != null) confirmPopup.SetActive(false);
            SetStatus("Purchase cancelled.");
        }

        private async void OnConfirmPurchaseClicked()
        {
            if (isSubmitting || pendingProduct == null) return;
            if (CrystalTransactionManager.Instance == null)
            {
                AudioManager.Instance?.PlaySFX(AudioId.Shop_Purchase_Failed);
                ShowResultPopup(false, "CrystalTransactionManager is unavailable.");
                return;
            }

            AudioManager.Instance?.PlayUISFX(AudioId.UI_Confirm);
            CrystalProductDefinition productToBuy = pendingProduct;
            pendingProduct = null;
            isSubmitting = true;
            SetButtonsInteractable(false);
            if (confirmButton != null) confirmButton.interactable = false;
            if (cancelButton != null) cancelButton.interactable = false;
            SetStatus($"Processing demo purchase ({productToBuy.displayName})...");

            try
            {
                PurchaseTransactionResult result = await CrystalTransactionManager.Instance.ProcessFakePurchaseAsync(
                    productToBuy.productId,
                    confirmedByUser: true);

                if (confirmPopup != null) confirmPopup.SetActive(false);
                RefreshAllDisplays();

                if (result.Success)
                {
                    AudioManager.Instance?.PlaySFX(AudioId.Shop_Purchase_Success);
                    SetStatus($"<color=#66F088>Added +{productToBuy.crystalAmount:N0} Crystals!</color>");
                    ShowResultPopup(true, result.Message);
                }
                else
                {
                    AudioManager.Instance?.PlaySFX(AudioId.Shop_Purchase_Failed);
                    SetStatus($"<color=#FF7777>{result.Message}</color>");
                    ShowResultPopup(false, result.Message);
                }
            }
            finally
            {
                isSubmitting = false;
                SetButtonsInteractable(true);
            }
        }

        private void ShowResultPopup(bool success, string message)
        {
            if (resultPopup == null) return;
            var assets = UIThemeManager.Assets;
            var theme = UIThemeManager.Theme;
            if (resultPopupGraphic != null && assets != null)
            {
                resultPopupGraphic.sprite = success ? assets.popupPurchaseSuccess : assets.popupPurchaseFailed;
                resultPopupGraphic.preserveAspect = true;
            }
            if (resultPopupMessageText != null)
            {
                int currentCrystals = GetCurrentCrystalBalance();
                resultPopupMessageText.text = $"{message}\n\n<color=#C47CFF>Current Balance: {currentCrystals:N0} Crystals</color>";
                resultPopupMessageText.color = success ? theme.normalText : new Color(1f, 0.60f, 0.60f);
            }
            resultPopup.SetActive(true);
            resultPopup.transform.SetAsLastSibling();
        }

        private void SetButtonsInteractable(bool interactable)
        {
            for (int i = 0; i < buyButtons.Count; i++)
            {
                if (buyButtons[i] != null) buyButtons[i].interactable = interactable;
            }
        }

        private void SetStatus(string msg)
        {
            if (statusBannerText != null) statusBannerText.text = msg;
        }

        private int GetCurrentCrystalBalance()
        {
            if (CrystalManager.Instance != null && (AuthenticationManager.Instance == null || AuthenticationManager.Instance.IsSignedIn || CrystalManager.Instance.CrystalBalance > 0))
            {
                return Mathf.Max(0, CrystalManager.Instance.CrystalBalance);
            }
            if (PlayerDatabaseManager.Instance?.CurrentData?.currencyData != null)
            {
                return Mathf.Max(0, PlayerDatabaseManager.Instance.CurrentData.currencyData.crystalBalance);
            }
            if (CurrencyManager.Instance != null)
            {
                return Mathf.Max(0, CurrencyManager.Instance.Crystal);
            }
            return 0;
        }

        private int GetCurrentGoldBalance()
        {
            if (CurrencyManager.Instance != null)
            {
                return Mathf.Max(0, CurrencyManager.Instance.Gold);
            }
            if (PlayerDatabaseManager.Instance?.CurrentData?.currencyData != null)
            {
                return Mathf.Max(0, PlayerDatabaseManager.Instance.CurrentData.currencyData.gold);
            }
            return 1000;
        }

        private void RefreshAllDisplays()
        {
            if (crystalBalanceText != null)
                crystalBalanceText.text = GetCurrentCrystalBalance().ToString("N0");

            if (goldBalanceText != null)
                goldBalanceText.text = GetCurrentGoldBalance().ToString("N0");

            RefreshPurchaseHistory();
        }

        private void RefreshPurchaseHistory()
        {
            if (purchaseHistoryText == null) return;
            var history = CrystalTransactionManager.Instance != null
                ? CrystalTransactionManager.Instance.GetPurchaseHistory()
                : null;

            if (history == null || history.Count == 0)
            {
                purchaseHistoryText.text = "<color=#AEB3C9>No demo purchases yet. Select a Crystal package above.</color>";
                return;
            }

            var sb = new StringBuilder();
            int shown = 0;
            for (int i = history.Count - 1; i >= 0 && shown < 10; i--)
            {
                CrystalPurchaseRecord rec = history[i];
                if (rec == null) continue;
                CrystalProductDefinition prod = CrystalTransactionManager.FindProduct(rec.productId);
                string packName = prod != null ? prod.displayName : rec.productId;
                string timeLabel = FormatTimestamp(rec.purchaseDateUtc);
                sb.Append("• <b>").Append(packName).Append("</b>  ")
                  .Append("<color=#C47CFF>+").Append(rec.crystalAmount.ToString("N0")).Append(" Crystals</color>  ")
                  .Append("<color=#AEB3C9>(").Append(timeLabel).Append(")</color>")
                  .AppendLine();
                shown++;
            }

            purchaseHistoryText.text = sb.ToString().TrimEnd();
        }

        private static string FormatTimestamp(string isoUtc)
        {
            if (DateTime.TryParse(isoUtc, out DateTime parsed))
            {
                return parsed.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
            }
            return string.IsNullOrEmpty(isoUtc) ? "—" : isoUtc;
        }

        private void BuildShopUI()
        {
            var theme = UIThemeManager.Theme;
            var assets = UIThemeManager.Assets;

            // Full-screen Dark Fantasy Background
            GameObject bgObj = new GameObject("ShopBackground", typeof(RectTransform), typeof(Image));
            bgObj.transform.SetParent(safeAreaRoot, false);
            UIStyleHelper.Stretch(bgObj, 0f, 0f, 0f, 0f);
            bgObj.GetComponent<Image>().color = theme.mainBackground;

            // Main Vertical Container
            GameObject root = new GameObject("ShopRoot", typeof(RectTransform), typeof(VerticalLayoutGroup));
            root.transform.SetParent(safeAreaRoot, false);
            UIStyleHelper.Stretch(root, 24f, 20f, 24f, 20f);
            VerticalLayoutGroup rootVlg = root.GetComponent<VerticalLayoutGroup>();
            rootVlg.spacing = 14f;
            rootVlg.childAlignment = TextAnchor.UpperCenter;
            rootVlg.childControlWidth = true;
            rootVlg.childControlHeight = true;
            rootVlg.childForceExpandWidth = true;
            rootVlg.childForceExpandHeight = false;

            // ================= 1. HEADER =================
            BuildHeader(root.transform, theme, assets);

            // ================= 2. SHOP TITLE =================
            BuildShopTitleSection(root.transform, theme);

            // ================= SCROLLABLE CONTENT (PACKAGES + HISTORY) =================
            GameObject scrollObj = new GameObject("ShopScrollView", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(LayoutElement));
            scrollObj.transform.SetParent(root.transform, false);
            scrollObj.GetComponent<LayoutElement>().flexibleHeight = 1f;
            scrollObj.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f);

            GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
            viewport.transform.SetParent(scrollObj.transform, false);
            UIStyleHelper.Stretch(viewport, 0f, 0f, 0f, 0f);
            viewport.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.01f);
            viewport.GetComponent<Mask>().showMaskGraphic = false;

            GameObject scrollContent = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            scrollContent.transform.SetParent(viewport.transform, false);
            RectTransform scRt = scrollContent.GetComponent<RectTransform>();
            scRt.anchorMin = new Vector2(0f, 1f);
            scRt.anchorMax = new Vector2(1f, 1f);
            scRt.pivot = new Vector2(0.5f, 1f);
            scRt.offsetMin = Vector2.zero;
            scRt.offsetMax = Vector2.zero;

            VerticalLayoutGroup scVlg = scrollContent.GetComponent<VerticalLayoutGroup>();
            scVlg.spacing = 14f;
            scVlg.padding = new RectOffset(4, 4, 4, 16);
            scVlg.childControlWidth = true;
            scVlg.childControlHeight = true;
            scVlg.childForceExpandWidth = true;
            scVlg.childForceExpandHeight = false;

            ContentSizeFitter csf = scrollContent.GetComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scrollRect = scrollObj.GetComponent<ScrollRect>();
            scrollRect.viewport = viewport.GetComponent<RectTransform>();
            scrollRect.content = scRt;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Elastic;
            scrollRect.scrollSensitivity = 30f;

            // ================= 3. CRYSTAL PACKAGES (5 CARDS) =================
            BuildCrystalPackages(scrollContent.transform, theme, assets);

            // ================= 4. PURCHASE HISTORY =================
            BuildPurchaseHistorySection(scrollContent.transform, theme);

            // ================= 5. FOOTER =================
            BuildFooter(root.transform, theme);

            // ================= POPUPS =================
            BuildConfirmationPopup(safeAreaRoot, theme);
            BuildResultPopup(safeAreaRoot, theme, assets);
        }

        private void BuildHeader(Transform parent, DreamDungeonUITheme theme, DreamDungeonUIAssetDatabase assets)
        {
            GameObject headerCard = new GameObject("ShopHeader", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            headerCard.transform.SetParent(parent, false);
            LayoutElement headerLe = headerCard.GetComponent<LayoutElement>();
            headerLe.minHeight = 186f;
            headerLe.preferredHeight = 186f;
            headerCard.GetComponent<Image>().color = new Color(0.085f, 0.065f, 0.175f, 0.98f);

            // Subtle Gold Bottom Accent Line
            CreateAccentLine(headerCard.transform, "HeaderBottomLine", new Vector2(0f, 0f), new Vector2(1f, 0f), 3f, new Color(0.84f, 0.64f, 0.24f, 0.85f));
            // Subtle Purple Top Accent Line
            CreateAccentLine(headerCard.transform, "HeaderTopLine", new Vector2(0f, 1f), new Vector2(1f, 1f), 3f, new Color(0.56f, 0.30f, 0.86f, 0.85f));

            // Top Row: Back Button (Left) + SHOP Title (Center)
            GameObject topRow = new GameObject("HeaderTopRow", typeof(RectTransform));
            topRow.transform.SetParent(headerCard.transform, false);
            RectTransform topRt = topRow.GetComponent<RectTransform>();
            topRt.anchorMin = new Vector2(0.03f, 0.52f);
            topRt.anchorMax = new Vector2(0.97f, 0.94f);
            topRt.offsetMin = Vector2.zero;
            topRt.offsetMax = Vector2.zero;

            // Back Button
            GameObject backGo = new GameObject("BackButton", typeof(RectTransform), typeof(Image), typeof(Button));
            backGo.transform.SetParent(topRow.transform, false);
            RectTransform backRt = backGo.GetComponent<RectTransform>();
            backRt.anchorMin = new Vector2(0f, 0.10f);
            backRt.anchorMax = new Vector2(0.24f, 0.90f);
            backRt.offsetMin = Vector2.zero;
            backRt.offsetMax = Vector2.zero;
            Image backImg = backGo.GetComponent<Image>();
            Button backBtn = backGo.GetComponent<Button>();
            backBtn.targetGraphic = backImg;
            if (assets != null && assets.buttonBack != null)
            {
                backImg.sprite = assets.buttonBack;
                backImg.preserveAspect = true;
                backImg.color = Color.white;
                UIStyleHelper.ApplyButtonStates(backBtn, Color.white);
            }
            else
            {
                backImg.color = theme.secondaryButton;
                UIStyleHelper.ApplyButtonStates(backBtn, theme.secondaryButton);
                TextMeshProUGUI backLbl = UIStyleHelper.CreateTmp(backGo.transform, "Label", "< BACK", 22, Color.white);
                backLbl.textWrappingMode = TextWrappingModes.NoWrap;
            }
            backBtn.onClick.AddListener(OnBackClicked);

            // Centered SHOP Title (NoWrap!)
            GameObject titleHolder = new GameObject("ShopTitleText", typeof(RectTransform));
            titleHolder.transform.SetParent(topRow.transform, false);
            RectTransform titleRt = titleHolder.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0.25f, 0f);
            titleRt.anchorMax = new Vector2(0.75f, 1f);
            titleRt.offsetMin = Vector2.zero;
            titleRt.offsetMax = Vector2.zero;
            TextMeshProUGUI shopTitleTmp = UIStyleHelper.CreateTmp(titleHolder.transform, "Txt", "SHOP", 44, theme.primaryText, TextAlignmentOptions.Center);
            shopTitleTmp.textWrappingMode = TextWrappingModes.NoWrap;

            // Bottom Row: Crystal Balance & Gold Balance Pill Counters
            GameObject curRow = new GameObject("CurrencyRow", typeof(RectTransform));
            curRow.transform.SetParent(headerCard.transform, false);
            RectTransform curRt = curRow.GetComponent<RectTransform>();
            curRt.anchorMin = new Vector2(0.04f, 0.08f);
            curRt.anchorMax = new Vector2(0.96f, 0.48f);
            curRt.offsetMin = Vector2.zero;
            curRt.offsetMax = Vector2.zero;

            crystalBalanceText = CreateCleanCurrencyPill(
                curRow.transform,
                "CrystalPill",
                new Vector2(0f, 0f),
                new Vector2(0.48f, 1f),
                assets != null ? assets.iconGemPurple : null,
                new Color(0.18f, 0.11f, 0.30f, 0.96f),
                new Color(0.68f, 0.40f, 0.98f, 0.90f),
                "CRYSTAL",
                theme.premiumCurrency);

            goldBalanceText = CreateCleanCurrencyPill(
                curRow.transform,
                "GoldPill",
                new Vector2(0.52f, 0f),
                new Vector2(1f, 1f),
                assets != null ? assets.iconGemGold : null,
                new Color(0.22f, 0.16f, 0.08f, 0.96f),
                new Color(0.88f, 0.68f, 0.24f, 0.90f),
                "GOLD",
                theme.primaryText);
        }

        private static TextMeshProUGUI CreateCleanCurrencyPill(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Sprite iconSprite,
            Color bgColor,
            Color accentColor,
            string caption,
            Color valueColor)
        {
            GameObject pill = new GameObject(name, typeof(RectTransform), typeof(Image));
            pill.transform.SetParent(parent, false);
            RectTransform rt = pill.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            pill.GetComponent<Image>().color = bgColor;

            // Left accent strip
            GameObject strip = new GameObject("Accent", typeof(RectTransform), typeof(Image));
            strip.transform.SetParent(pill.transform, false);
            RectTransform sRt = strip.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(0f, 1f);
            sRt.pivot = new Vector2(0f, 0.5f);
            sRt.sizeDelta = new Vector2(6f, 0f);
            strip.GetComponent<Image>().color = accentColor;

            // Icon
            GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(pill.transform, false);
            RectTransform iRt = iconObj.GetComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0.05f, 0.14f);
            iRt.anchorMax = new Vector2(0.22f, 0.86f);
            iRt.offsetMin = Vector2.zero;
            iRt.offsetMax = Vector2.zero;
            Image iconImg = iconObj.GetComponent<Image>();
            if (iconSprite != null)
            {
                iconImg.sprite = iconSprite;
                iconImg.preserveAspect = true;
                iconImg.color = Color.white;
            }
            else
            {
                iconImg.color = accentColor;
            }

            // Label (CRYSTAL / GOLD)
            GameObject capObj = new GameObject("Caption", typeof(RectTransform));
            capObj.transform.SetParent(pill.transform, false);
            RectTransform cRt = capObj.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.24f, 0.55f);
            cRt.anchorMax = new Vector2(0.96f, 0.94f);
            cRt.offsetMin = Vector2.zero;
            cRt.offsetMax = Vector2.zero;
            TextMeshProUGUI capTmp = UIStyleHelper.CreateTmp(capObj.transform, "Txt", caption, 13, new Color(0.75f, 0.77f, 0.86f, 1f), TextAlignmentOptions.Left, FontStyles.Bold);
            capTmp.textWrappingMode = TextWrappingModes.NoWrap;

            // Value (e.g. 1,000)
            GameObject valObj = new GameObject("Value", typeof(RectTransform));
            valObj.transform.SetParent(pill.transform, false);
            RectTransform vRt = valObj.GetComponent<RectTransform>();
            vRt.anchorMin = new Vector2(0.24f, 0.06f);
            vRt.anchorMax = new Vector2(0.96f, 0.62f);
            vRt.offsetMin = Vector2.zero;
            vRt.offsetMax = Vector2.zero;
            TextMeshProUGUI valTmp = UIStyleHelper.CreateTmp(valObj.transform, "Txt", "0", 26, valueColor, TextAlignmentOptions.Left, FontStyles.Bold);
            valTmp.textWrappingMode = TextWrappingModes.NoWrap;
            return valTmp;
        }

        private void BuildShopTitleSection(Transform parent, DreamDungeonUITheme theme)
        {
            GameObject section = new GameObject("ShopTitleSection", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            section.transform.SetParent(parent, false);
            LayoutElement secLe = section.GetComponent<LayoutElement>();
            secLe.minHeight = 104f;
            secLe.preferredHeight = 104f;
            VerticalLayoutGroup vlg = section.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 4f;
            vlg.padding = new RectOffset(8, 8, 4, 4);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            GameObject mainTitle = new GameObject("PremiumCrystalsTitle", typeof(RectTransform), typeof(LayoutElement));
            mainTitle.transform.SetParent(section.transform, false);
            mainTitle.GetComponent<LayoutElement>().preferredHeight = 38f;
            TextMeshProUGUI titleTmp = UIStyleHelper.CreateTmp(mainTitle.transform, "Txt", "PREMIUM CRYSTALS", 30, theme.premiumCurrency);
            titleTmp.textWrappingMode = TextWrappingModes.NoWrap;

            GameObject descObj = new GameObject("PremiumCrystalsDesc", typeof(RectTransform), typeof(LayoutElement));
            descObj.transform.SetParent(section.transform, false);
            descObj.GetComponent<LayoutElement>().preferredHeight = 26f;
            UIStyleHelper.CreateTmp(descObj.transform, "Txt", "Premium Currency for Dungeon Upgrades & Special Items", 17, theme.mutedText, TextAlignmentOptions.Center, FontStyles.Normal);

            GameObject statusObj = new GameObject("StatusBanner", typeof(RectTransform), typeof(LayoutElement));
            statusObj.transform.SetParent(section.transform, false);
            statusObj.GetComponent<LayoutElement>().preferredHeight = 26f;
            statusBannerText = UIStyleHelper.CreateTmp(statusObj.transform, "Txt", "Select a Crystal package below.", 16, theme.normalText, TextAlignmentOptions.Center, FontStyles.Normal);
        }

        private void BuildCrystalPackages(Transform parent, DreamDungeonUITheme theme, DreamDungeonUIAssetDatabase assets)
        {
            buyButtons.Clear();
            Sprite[] badges = assets != null
                ? new[] { null, assets.badgeNew, assets.badgeSale, assets.badgeHot, assets.badgeBestValue }
                : new Sprite[5];

            for (int i = 0; i < CrystalTransactionManager.Catalog.Length; i++)
            {
                CrystalProductDefinition prod = CrystalTransactionManager.Catalog[i];
                Sprite badgeSprite = i < badges.Length ? badges[i] : null;
                CreatePackageCard(parent, prod, badgeSprite, theme, assets, isFeatured: i == CrystalTransactionManager.Catalog.Length - 1);
            }
        }

        private void CreatePackageCard(
            Transform parent,
            CrystalProductDefinition prod,
            Sprite badgeSprite,
            DreamDungeonUITheme theme,
            DreamDungeonUIAssetDatabase assets,
            bool isFeatured)
        {
            GameObject card = new GameObject($"Card_{prod.productId}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            card.transform.SetParent(parent, false);
            LayoutElement cardLe = card.GetComponent<LayoutElement>();
            cardLe.minHeight = 148f;
            cardLe.preferredHeight = 148f;
            card.GetComponent<Image>().color = isFeatured
                ? new Color(0.15f, 0.10f, 0.28f, 0.98f)
                : new Color(0.10f, 0.08f, 0.20f, 0.96f);

            // Top & Left Accent Borders (Gold for Featured, Purple for Standard)
            Color accentColor = isFeatured ? new Color(0.95f, 0.75f, 0.26f, 0.95f) : new Color(0.62f, 0.36f, 0.94f, 0.85f);
            CreateAccentLine(card.transform, "TopBorder", new Vector2(0f, 1f), new Vector2(1f, 1f), 2f, accentColor);
            CreateAccentLine(card.transform, "BottomBorder", new Vector2(0f, 0f), new Vector2(1f, 0f), 2f, new Color(0.24f, 0.18f, 0.42f, 0.80f));

            GameObject leftBar = new GameObject("LeftAccent", typeof(RectTransform), typeof(Image));
            leftBar.transform.SetParent(card.transform, false);
            RectTransform lbRt = leftBar.GetComponent<RectTransform>();
            lbRt.anchorMin = new Vector2(0f, 0f);
            lbRt.anchorMax = new Vector2(0f, 1f);
            lbRt.pivot = new Vector2(0f, 0.5f);
            lbRt.sizeDelta = new Vector2(8f, 0f);
            leftBar.GetComponent<Image>().color = accentColor;

            // 1. Crystal Icon (Left Column: 0.03 .. 0.18)
            GameObject iconBg = new GameObject("IconBg", typeof(RectTransform), typeof(Image));
            iconBg.transform.SetParent(card.transform, false);
            RectTransform ibRt = iconBg.GetComponent<RectTransform>();
            ibRt.anchorMin = new Vector2(0.03f, 0.14f);
            ibRt.anchorMax = new Vector2(0.18f, 0.86f);
            ibRt.offsetMin = Vector2.zero;
            ibRt.offsetMax = Vector2.zero;
            iconBg.GetComponent<Image>().color = new Color(0.06f, 0.04f, 0.13f, 0.85f);

            GameObject iconObj = new GameObject("CrystalIcon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(iconBg.transform, false);
            UIStyleHelper.Stretch(iconObj, 10f, 10f, 10f, 10f);
            Image iconImg = iconObj.GetComponent<Image>();
            if (assets != null && assets.iconGemPurple != null)
            {
                iconImg.sprite = assets.iconGemPurple;
                iconImg.preserveAspect = true;
                iconImg.color = Color.white;
            }
            else
            {
                iconImg.color = theme.premiumCurrency;
            }

            // 2. Package Details (Middle Column: 0.20 .. 0.65)
            GameObject amtObj = new GameObject("Amount", typeof(RectTransform));
            amtObj.transform.SetParent(card.transform, false);
            RectTransform amtRt = amtObj.GetComponent<RectTransform>();
            amtRt.anchorMin = new Vector2(0.20f, 0.54f);
            amtRt.anchorMax = new Vector2(0.65f, 0.90f);
            amtRt.offsetMin = Vector2.zero;
            amtRt.offsetMax = Vector2.zero;
            TextMeshProUGUI amtTmp = UIStyleHelper.CreateTmp(amtObj.transform, "Txt", $"{prod.crystalAmount:N0} Crystals", 28, theme.premiumCurrency, TextAlignmentOptions.Left);
            amtTmp.textWrappingMode = TextWrappingModes.NoWrap;

            GameObject nameObj = new GameObject("Name", typeof(RectTransform));
            nameObj.transform.SetParent(card.transform, false);
            RectTransform nameRt = nameObj.GetComponent<RectTransform>();
            nameRt.anchorMin = new Vector2(0.20f, 0.30f);
            nameRt.anchorMax = new Vector2(0.65f, 0.56f);
            nameRt.offsetMin = Vector2.zero;
            nameRt.offsetMax = Vector2.zero;
            TextMeshProUGUI nameTmp = UIStyleHelper.CreateTmp(nameObj.transform, "Txt", prod.displayName, 19, theme.normalText, TextAlignmentOptions.Left, FontStyles.Normal);
            nameTmp.textWrappingMode = TextWrappingModes.NoWrap;

            if (!string.IsNullOrWhiteSpace(prod.bonusLabel))
            {
                GameObject bonusPill = new GameObject("BonusPill", typeof(RectTransform), typeof(Image));
                bonusPill.transform.SetParent(card.transform, false);
                RectTransform bpRt = bonusPill.GetComponent<RectTransform>();
                bpRt.anchorMin = new Vector2(0.20f, 0.08f);
                bpRt.anchorMax = new Vector2(0.46f, 0.28f);
                bpRt.offsetMin = Vector2.zero;
                bpRt.offsetMax = Vector2.zero;
                bonusPill.GetComponent<Image>().color = isFeatured
                    ? new Color(0.42f, 0.30f, 0.08f, 0.95f)
                    : new Color(0.26f, 0.14f, 0.44f, 0.95f);

                TextMeshProUGUI bonusTmp = UIStyleHelper.CreateTmp(bonusPill.transform, "Txt", prod.bonusLabel, 14, theme.primaryText, TextAlignmentOptions.Center, FontStyles.Bold);
                bonusTmp.textWrappingMode = TextWrappingModes.NoWrap;
            }

            // 3. Price + Buy Button (Right Column: 0.67 .. 0.97)
            GameObject priceObj = new GameObject("Price", typeof(RectTransform));
            priceObj.transform.SetParent(card.transform, false);
            RectTransform priceRt = priceObj.GetComponent<RectTransform>();
            priceRt.anchorMin = new Vector2(0.67f, 0.58f);
            priceRt.anchorMax = new Vector2(0.97f, 0.90f);
            priceRt.offsetMin = Vector2.zero;
            priceRt.offsetMax = Vector2.zero;
            TextMeshProUGUI priceTmp = UIStyleHelper.CreateTmp(priceObj.transform, "Txt", prod.displayPrice, 23, theme.primaryText, TextAlignmentOptions.Center);
            priceTmp.textWrappingMode = TextWrappingModes.NoWrap;

            CrystalProductDefinition capturedProd = prod;
            GameObject buyGo = new GameObject($"Buy_{prod.productId}", typeof(RectTransform), typeof(Image), typeof(Button));
            buyGo.transform.SetParent(card.transform, false);
            RectTransform buyRt = buyGo.GetComponent<RectTransform>();
            buyRt.anchorMin = new Vector2(0.67f, 0.12f);
            buyRt.anchorMax = new Vector2(0.97f, 0.54f);
            buyRt.offsetMin = Vector2.zero;
            buyRt.offsetMax = Vector2.zero;
            Image buyImg = buyGo.GetComponent<Image>();
            Color buyColor = isFeatured ? theme.primaryButton : new Color(0.44f, 0.22f, 0.72f, 1f);
            buyImg.color = buyColor;
            Button buyBtn = buyGo.GetComponent<Button>();
            buyBtn.targetGraphic = buyImg;
            UIStyleHelper.ApplyButtonStates(buyBtn, buyColor);
            buyBtn.onClick.AddListener(() => OnBuyPackageClicked(capturedProd));
            TextMeshProUGUI buyLbl = UIStyleHelper.CreateTmp(buyGo.transform, "Label", "BUY", 23, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            buyLbl.textWrappingMode = TextWrappingModes.NoWrap;
            buyButtons.Add(buyBtn);

            // Optional Corner Badge Sprite (cleanly placed in middle-right top without covering price or title)
            if (badgeSprite != null)
            {
                GameObject badgeObj = new GameObject("BadgeSprite", typeof(RectTransform), typeof(Image));
                badgeObj.transform.SetParent(card.transform, false);
                RectTransform bRt = badgeObj.GetComponent<RectTransform>();
                bRt.anchorMin = new Vector2(0.48f, 0.66f);
                bRt.anchorMax = new Vector2(0.65f, 0.96f);
                bRt.offsetMin = Vector2.zero;
                bRt.offsetMax = Vector2.zero;
                Image bImg = badgeObj.GetComponent<Image>();
                bImg.sprite = badgeSprite;
                bImg.preserveAspect = true;
                bImg.raycastTarget = false;
            }
        }

        private static void CreateAccentLine(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, float height, Color color)
        {
            GameObject line = new GameObject(name, typeof(RectTransform), typeof(Image));
            line.transform.SetParent(parent, false);
            RectTransform rt = line.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, anchorMin.y > 0.5f ? 1f : 0f);
            rt.sizeDelta = new Vector2(0f, height);
            Image img = line.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
        }

        private void BuildPurchaseHistorySection(Transform parent, DreamDungeonUITheme theme)
        {
            GameObject histCard = new GameObject("PurchaseHistoryCard", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            histCard.transform.SetParent(parent, false);
            LayoutElement histLe = histCard.GetComponent<LayoutElement>();
            histLe.minHeight = 200f;
            histCard.GetComponent<Image>().color = new Color(0.08f, 0.06f, 0.16f, 0.96f);

            VerticalLayoutGroup hVlg = histCard.GetComponent<VerticalLayoutGroup>();
            hVlg.padding = new RectOffset(22, 22, 16, 16);
            hVlg.spacing = 10f;
            hVlg.childControlWidth = true;
            hVlg.childControlHeight = true;
            hVlg.childForceExpandWidth = true;
            hVlg.childForceExpandHeight = false;

            GameObject titleObj = new GameObject("HistoryTitle", typeof(RectTransform), typeof(LayoutElement));
            titleObj.transform.SetParent(histCard.transform, false);
            titleObj.GetComponent<LayoutElement>().preferredHeight = 32f;
            TextMeshProUGUI hTitle = UIStyleHelper.CreateTmp(titleObj.transform, "Txt", "PURCHASE HISTORY (DEMO)", 21, theme.primaryText, TextAlignmentOptions.Left);
            hTitle.textWrappingMode = TextWrappingModes.NoWrap;

            GameObject listObj = new GameObject("HistoryList", typeof(RectTransform), typeof(LayoutElement));
            listObj.transform.SetParent(histCard.transform, false);
            listObj.GetComponent<LayoutElement>().minHeight = 120f;
            purchaseHistoryText = UIStyleHelper.CreateTmp(listObj.transform, "Txt", "No demo purchases yet.", 17, theme.normalText, TextAlignmentOptions.TopLeft, FontStyles.Normal);
            purchaseHistoryText.textWrappingMode = TextWrappingModes.Normal;
        }

        private void BuildFooter(Transform parent, DreamDungeonUITheme theme)
        {
            GameObject footer = new GameObject("ShopFooter", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            footer.transform.SetParent(parent, false);
            LayoutElement fLe = footer.GetComponent<LayoutElement>();
            fLe.minHeight = 76f;
            fLe.preferredHeight = 76f;
            footer.GetComponent<Image>().color = new Color(0.07f, 0.05f, 0.14f, 0.98f);

            VerticalLayoutGroup fVlg = footer.GetComponent<VerticalLayoutGroup>();
            fVlg.padding = new RectOffset(14, 14, 10, 10);
            fVlg.spacing = 2f;
            fVlg.childControlWidth = true;
            fVlg.childControlHeight = true;
            fVlg.childForceExpandWidth = true;
            fVlg.childForceExpandHeight = false;

            GameObject line1 = new GameObject("FooterTitle", typeof(RectTransform), typeof(LayoutElement));
            line1.transform.SetParent(footer.transform, false);
            line1.GetComponent<LayoutElement>().preferredHeight = 28f;
            TextMeshProUGUI l1 = UIStyleHelper.CreateTmp(line1.transform, "Txt", "DEMO SHOP", 20, theme.primaryText);
            l1.textWrappingMode = TextWrappingModes.NoWrap;

            GameObject line2 = new GameObject("FooterSub", typeof(RectTransform), typeof(LayoutElement));
            line2.transform.SetParent(footer.transform, false);
            line2.GetComponent<LayoutElement>().preferredHeight = 24f;
            TextMeshProUGUI l2 = UIStyleHelper.CreateTmp(line2.transform, "Txt", "Fake Purchase - No Real Payment", 16, theme.mutedText, TextAlignmentOptions.Center, FontStyles.Normal);
            l2.textWrappingMode = TextWrappingModes.NoWrap;
        }

        private void BuildConfirmationPopup(Transform parent, DreamDungeonUITheme theme)
        {
            confirmPopup = new GameObject("ConfirmPurchasePopup", typeof(RectTransform), typeof(Image));
            confirmPopup.transform.SetParent(parent, false);
            UIStyleHelper.Stretch(confirmPopup, 0f, 0f, 0f, 0f);
            confirmPopup.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.80f);

            GameObject box = new GameObject("ConfirmBox", typeof(RectTransform), typeof(Image));
            box.transform.SetParent(confirmPopup.transform, false);
            RectTransform rt = box.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.09f, 0.28f);
            rt.anchorMax = new Vector2(0.91f, 0.72f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            UIStyleHelper.ApplyGothicPanel(box.GetComponent<Image>());

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup));
            content.transform.SetParent(box.transform, false);
            UIStyleHelper.Stretch(content, 34f, 30f, 34f, 44f);
            VerticalLayoutGroup vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 16f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            GameObject titleObj = new GameObject("Title", typeof(RectTransform), typeof(LayoutElement));
            titleObj.transform.SetParent(content.transform, false);
            titleObj.GetComponent<LayoutElement>().preferredHeight = 44f;
            confirmTitleText = UIStyleHelper.CreateTmp(titleObj.transform, "Txt", "CONFIRM DEMO PURCHASE", 28, theme.primaryText);

            GameObject bodyObj = new GameObject("Body", typeof(RectTransform), typeof(LayoutElement));
            bodyObj.transform.SetParent(content.transform, false);
            bodyObj.GetComponent<LayoutElement>().preferredHeight = 180f;
            confirmBodyText = UIStyleHelper.CreateTmp(bodyObj.transform, "Txt", "", 21, theme.normalText, TextAlignmentOptions.Center, FontStyles.Normal);
            confirmBodyText.textWrappingMode = TextWrappingModes.Normal;

            GameObject btnRow = new GameObject("BtnRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            btnRow.transform.SetParent(content.transform, false);
            btnRow.GetComponent<LayoutElement>().preferredHeight = 76f;
            HorizontalLayoutGroup bHlg = btnRow.GetComponent<HorizontalLayoutGroup>();
            bHlg.spacing = 16f;
            bHlg.childControlWidth = true;
            bHlg.childControlHeight = true;
            bHlg.childForceExpandWidth = true;

            cancelButton = CreateCleanSolidButton(btnRow.transform, "CancelBtn", "CANCEL", theme.secondaryButton, 72f, OnCancelConfirmClicked);
            confirmButton = CreateCleanSolidButton(btnRow.transform, "ConfirmBtn", "CONFIRM", theme.success, 72f, OnConfirmPurchaseClicked);

            confirmPopup.SetActive(false);
        }

        private static Button CreateCleanSolidButton(
            Transform parent,
            string name,
            string label,
            Color baseColor,
            float height,
            UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
            Image img = go.GetComponent<Image>();
            img.color = baseColor;
            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            UIStyleHelper.ApplyButtonStates(btn, baseColor);
            if (onClick != null) btn.onClick.AddListener(onClick);
            TextMeshProUGUI lbl = UIStyleHelper.CreateTmp(go.transform, "Label", label, 23, Color.white);
            lbl.textWrappingMode = TextWrappingModes.NoWrap;
            return btn;
        }

        private void BuildResultPopup(Transform parent, DreamDungeonUITheme theme, DreamDungeonUIAssetDatabase assets)
        {
            resultPopup = new GameObject("PurchaseResultPopup", typeof(RectTransform), typeof(Image));
            resultPopup.transform.SetParent(parent, false);
            UIStyleHelper.Stretch(resultPopup, 0f, 0f, 0f, 0f);
            resultPopup.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.80f);

            GameObject box = new GameObject("ResultBox", typeof(RectTransform), typeof(Image));
            box.transform.SetParent(resultPopup.transform, false);
            RectTransform rt = box.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.10f, 0.28f);
            rt.anchorMax = new Vector2(0.90f, 0.72f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            UIStyleHelper.ApplyGothicPanel(box.GetComponent<Image>());

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup));
            content.transform.SetParent(box.transform, false);
            UIStyleHelper.Stretch(content, 34f, 30f, 34f, 44f);
            VerticalLayoutGroup vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 14f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            GameObject imgObj = new GameObject("Graphic", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            imgObj.transform.SetParent(content.transform, false);
            imgObj.GetComponent<LayoutElement>().preferredHeight = 160f;
            resultPopupGraphic = imgObj.GetComponent<Image>();
            if (assets != null && assets.popupPurchaseSuccess != null)
            {
                resultPopupGraphic.sprite = assets.popupPurchaseSuccess;
                resultPopupGraphic.preserveAspect = true;
            }

            GameObject msgObj = new GameObject("Message", typeof(RectTransform), typeof(LayoutElement));
            msgObj.transform.SetParent(content.transform, false);
            msgObj.GetComponent<LayoutElement>().preferredHeight = 110f;
            resultPopupMessageText = UIStyleHelper.CreateTmp(msgObj.transform, "Txt", "", 20, theme.normalText);
            resultPopupMessageText.textWrappingMode = TextWrappingModes.Normal;

            CreateCleanSolidButton(content.transform, "OkBtn", "OK", theme.primaryButton, 70f, () =>
            {
                AudioManager.Instance?.PlayUISFX(AudioId.UI_Popup_Close);
                resultPopup.SetActive(false);
            });

            resultPopup.SetActive(false);
        }

        private static void EnsureCameraAndEventSystem()
        {
            if (Camera.main == null)
            {
                GameObject camObj = new GameObject("Main Camera", typeof(Camera));
                camObj.tag = "MainCamera";
                Camera cam = camObj.GetComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.039f, 0.039f, 0.090f, 1f);
                cam.orthographic = true;
            }

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                GameObject esObj = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
                esObj.AddComponent<InputSystemUIInputModule>();
#else
                esObj.AddComponent<StandaloneInputModule>();
#endif
            }
        }

        private static RectTransform EnsureCanvasAndSafeArea()
        {
            GameObject existingSafe = GameObject.Find("SafeAreaRoot");
            if (existingSafe != null)
            {
                return existingSafe.GetComponent<RectTransform>();
            }

            GameObject canvasObj = new GameObject("ShopCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            GameObject safeObj = new GameObject("SafeAreaRoot", typeof(RectTransform), typeof(SafeAreaController));
            safeObj.transform.SetParent(canvasObj.transform, false);
            RectTransform rt = safeObj.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }
    }
}
